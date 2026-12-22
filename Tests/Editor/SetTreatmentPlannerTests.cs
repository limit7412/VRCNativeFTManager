using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using NativeFTManager.Domain;

namespace NativeFTManager.Tests
{
    /// <summary>
    /// Setの扱い（顔のSet・連動のみ・分割しない）を決める部分の検証
    /// </summary>
    public class SetTreatmentPlannerTests
    {
        private static readonly HashSet<string> FaceShapes = new HashSet<string> { "jawOpen", "eyeBlinkLeft", "vrc.v_aa" };
        private static readonly HashSet<string> EarShapes = new HashSet<string> { "EarDown", "EarTwitch" };
        private static readonly string[] None = new string[0];

        private static FaceTrackingSetData CreateSet(string name, params (int key, string shape)[] assignments)
        {
            var set = FaceTrackingSetData.CreateEmpty(name, 1f);
            foreach (var (key, shape) in assignments)
            {
                set.BlendShapeNames[key] = shape;
            }

            return set;
        }

        [Test]
        public void GetAutomatic_SetWithFaceShape_IsFace()
        {
            var set = CreateSet("Face", (36, "jawOpen"), (9, "EarDown"));

            Assert.That(SetTreatmentPlanner.GetAutomatic(set, FaceShapes, EarShapes), Is.EqualTo(SetTreatment.Face));
        }

        [Test]
        public void GetAutomatic_SetWithOnlyOtherMeshShapes_IsLinkedOnly()
        {
            var set = CreateSet("Ears", (9, "EarDown"), (36, "EarTwitch"));

            Assert.That(
                SetTreatmentPlanner.GetAutomatic(set, FaceShapes, EarShapes),
                Is.EqualTo(SetTreatment.LinkedOnly));
        }

        [Test]
        public void GetAutomatic_VisemeAssignmentCountsAsFaceShape()
        {
            var set = CreateSet("Visemes");
            set.VisemeBlendShapeNames[1] = "vrc.v_aa";

            Assert.That(SetTreatmentPlanner.GetAutomatic(set, FaceShapes, EarShapes), Is.EqualTo(SetTreatment.Face));
        }

        [Test]
        public void GetAutomatic_ShapesFoundOnNoMesh_StaysFace()
        {
            // ビルド中に足されるシェイプは、インスペクタの時点ではどのメッシュにも無い
            var set = CreateSet("Generated", (36, "AddedDuringBuild"));

            Assert.That(SetTreatmentPlanner.GetAutomatic(set, FaceShapes, EarShapes), Is.EqualTo(SetTreatment.Face));
        }

        [Test]
        public void GetAutomatic_UnknownFaceMesh_StaysFace()
        {
            var set = CreateSet("Ears", (9, "EarDown"));

            Assert.That(SetTreatmentPlanner.GetAutomatic(set, null, EarShapes), Is.EqualTo(SetTreatment.Face));
            Assert.That(
                SetTreatmentPlanner.GetAutomatic(set, new HashSet<string>(), EarShapes),
                Is.EqualTo(SetTreatment.Face));
        }

        [Test]
        public void GetSpecified_PrefersKeptThenFaceThenLinkedOnly()
        {
            var all = new[] { "A" };

            Assert.That(SetTreatmentPlanner.GetSpecified("A", all, all, all), Is.EqualTo(SetTreatment.Kept));
            Assert.That(SetTreatmentPlanner.GetSpecified("A", None, all, all), Is.EqualTo(SetTreatment.Face));
            Assert.That(SetTreatmentPlanner.GetSpecified("A", None, None, all), Is.EqualTo(SetTreatment.LinkedOnly));
            Assert.That(SetTreatmentPlanner.GetSpecified("A", None, None, None), Is.Null);
            Assert.That(SetTreatmentPlanner.GetSpecified("A", null, null, null), Is.Null);
        }

        [Test]
        public void Decide_SpecifiedTreatmentOverridesAutomatic()
        {
            var sets = new[]
            {
                CreateSet("Face", (36, "jawOpen")),
                CreateSet("Ears", (9, "EarDown")),
                CreateSet("Tail", (9, "EarTwitch")),
            };

            var decisions = SetTreatmentPlanner.Decide(sets, FaceShapes, EarShapes, None, new[] { "Ears" }, new[] { "Face" });

            Assert.That(decisions.Select(decision => decision.Name), Is.EqualTo(new[] { "Face", "Ears", "Tail" }));
            Assert.That(
                decisions.Select(decision => decision.Automatic),
                Is.EqualTo(new[] { SetTreatment.Face, SetTreatment.LinkedOnly, SetTreatment.LinkedOnly }));
            Assert.That(
                decisions.Select(decision => decision.Effective),
                Is.EqualTo(new[] { SetTreatment.LinkedOnly, SetTreatment.Face, SetTreatment.LinkedOnly }));
            Assert.That(
                SetTreatmentPlanner.GetLinkedOnlyNames(decisions),
                Is.EquivalentTo(new[] { "Face", "Tail" }));
        }

        [Test]
        public void HasFaceSet_IgnoresSetsThatOnlyDriveOtherMeshes()
        {
            var ears = CreateSet("Ears", (9, "EarDown"));
            var face = CreateSet("Face", (36, "jawOpen"));

            Assert.That(SetTreatmentPlanner.HasFaceSet(new[] { ears }, FaceShapes), Is.False);
            Assert.That(SetTreatmentPlanner.HasFaceSet(new[] { ears, face }, FaceShapes), Is.True);
            Assert.That(SetTreatmentPlanner.HasFaceSet(new FaceTrackingSetData[0], FaceShapes), Is.False);
        }
    }
}
