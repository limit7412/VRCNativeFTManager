using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using NativeFTManager.Domain;

namespace NativeFTManager.Tests
{
    /// <summary>
    /// Lip SyncをFace Tracking経由にする上書きの判定
    /// </summary>
    public class LipSyncFaceTrackingTests
    {
        private static readonly FaceTrackingSetData[] NoSets = new FaceTrackingSetData[0];

        private static LipSyncOverrideOutcome Decide(
            string mode = LipSyncFaceTracking.SourceModeName,
            bool targetAvailable = true,
            IEnumerable<FaceTrackingSetData> sets = null,
            int copyable = 3,
            bool meshNeedsRegistration = false,
            int meshCount = 1)
        {
            return LipSyncFaceTracking.Decide(
                mode, targetAvailable, sets ?? NoSets, copyable, meshNeedsRegistration, meshCount);
        }

        [Test]
        public void Decide_SwitchesAndAddsASet_ForVisemeBlendShape()
        {
            Assert.That(Decide(), Is.EqualTo(LipSyncOverrideOutcome.SwitchWithSet));
        }

        [TestCase("Default")]
        [TestCase("JawFlapBone")]
        [TestCase("JawFlapBlendShape")]
        [TestCase("VisemeParameterOnly")]
        [TestCase(LipSyncFaceTracking.TargetModeName)]
        public void Decide_DoesNothing_ForOtherModes(string mode)
        {
            Assert.That(Decide(mode: mode), Is.EqualTo(LipSyncOverrideOutcome.NotNeeded));
        }

        [Test]
        public void Decide_ReportsModeUnavailable_WhenTheSdkLacksTheMode()
        {
            Assert.That(Decide(targetAvailable: false), Is.EqualTo(LipSyncOverrideOutcome.ModeUnavailable));
        }

        [Test]
        public void Decide_OnlySwitches_WhenASetAlreadyHasVisemes()
        {
            var set = FaceTrackingSetData.CreateEmpty("Mine", 1f);
            set.VisemeBlendShapeNames[10] = "vrc.v_aa";

            // 写せるビゼームが無くても、既存の対応があれば切り替える
            Assert.That(
                Decide(sets: new[] { set }, copyable: 0),
                Is.EqualTo(LipSyncOverrideOutcome.SwitchOnly));
        }

        [Test]
        public void Decide_ReportsNoVisemes_WhenNothingCanBeCopied()
        {
            Assert.That(Decide(copyable: 0), Is.EqualTo(LipSyncOverrideOutcome.NoVisemes));
        }

        [Test]
        public void Decide_ReportsMeshLimit_OnlyWhenTheMeshIsNotRegisteredAndTheListIsFull()
        {
            int limit = LipSyncFaceTracking.FaceTrackingMeshLimit;

            Assert.That(
                Decide(meshNeedsRegistration: true, meshCount: limit),
                Is.EqualTo(LipSyncOverrideOutcome.MeshLimitReached));
            Assert.That(
                Decide(meshNeedsRegistration: true, meshCount: limit - 1),
                Is.EqualTo(LipSyncOverrideOutcome.SwitchWithSet));
            Assert.That(
                Decide(meshNeedsRegistration: false, meshCount: limit),
                Is.EqualTo(LipSyncOverrideOutcome.SwitchWithSet));
        }

        [Test]
        public void Decide_ReportsMeshLimit_AlsoWhenASetAlreadyHasVisemes()
        {
            // 既存の対応を使う場合もLip Syncのメッシュは加えるので、空きが無ければ切り替えない
            var set = FaceTrackingSetData.CreateEmpty("Mine", 1f);
            set.VisemeBlendShapeNames[10] = "vrc.v_aa";
            int limit = LipSyncFaceTracking.FaceTrackingMeshLimit;

            Assert.That(
                Decide(sets: new[] { set }, meshNeedsRegistration: true, meshCount: limit),
                Is.EqualTo(LipSyncOverrideOutcome.MeshLimitReached));
            Assert.That(
                Decide(sets: new[] { set }, meshNeedsRegistration: false, meshCount: limit),
                Is.EqualTo(LipSyncOverrideOutcome.SwitchOnly));
        }

        [Test]
        public void HasVisemes_IgnoresSetsWithoutVisemeArrays()
        {
            // SDKの新しいSetはビゼームの配列を持たないことがある
            var bare = new FaceTrackingSetData { Name = "Bare" };

            Assert.That(LipSyncFaceTracking.HasVisemes(new[] { bare, null }), Is.False);
            Assert.That(LipSyncFaceTracking.HasVisemes(null), Is.False);
        }

        [Test]
        public void SelectVisemes_KeepsTheVisemeIndex_AndDropsMissingShapes()
        {
            var onMesh = new HashSet<string> { "vrc.v_sil", "vrc.v_aa" };
            var visemes = LipSyncFaceTracking.SelectVisemes(
                new[] { "vrc.v_sil", "", "vrc.v_gone", "vrc.v_aa" },
                onMesh.Contains);

            Assert.That(visemes.Length, Is.EqualTo(FaceTrackingGroupTable.VisemeCount));
            Assert.That(visemes.Take(4), Is.EqualTo(new[] { "vrc.v_sil", "", "", "vrc.v_aa" }));
            Assert.That(visemes.Skip(4), Is.All.EqualTo(string.Empty));
        }

        [Test]
        public void SelectVisemes_IsAllEmpty_WithoutLipSyncVisemes()
        {
            Assert.That(LipSyncFaceTracking.SelectVisemes(null, name => true), Is.All.EqualTo(string.Empty));
        }

        [Test]
        public void CreateSet_HasOnlyVisemes_UnderTheProductPrefix()
        {
            var visemes = LipSyncFaceTracking.SelectVisemes(new[] { "vrc.v_sil" }, name => true);
            var set = LipSyncFaceTracking.CreateSet(visemes);

            Assert.That(set.Name, Does.StartWith(NativeFTManagerParameterNames.SetPrefix));
            Assert.That(set.Weight, Is.EqualTo(1f));
            Assert.That(set.AssignedKeyCount, Is.EqualTo(0));
            Assert.That(set.GetVisemeBlendShapeName(0), Is.EqualTo("vrc.v_sil"));
            Assert.That(LipSyncFaceTracking.HasVisemes(new[] { set }), Is.True);
        }

        [Test]
        public void ReasonMessages_ExistForEverySkippedOutcome()
        {
            foreach (var outcome in new[]
                     {
                         LipSyncOverrideOutcome.ModeUnavailable,
                         LipSyncOverrideOutcome.NoVisemes,
                         LipSyncOverrideOutcome.MeshLimitReached,
                     })
            {
                string key = "diag.W-24.reason." + outcome;
                Assert.That(Localization.S(key), Is.Not.EqualTo(key), key);
            }
        }
    }
}
