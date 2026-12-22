#if KX_MA_NATIVE_FT
using System.Collections.Generic;
using System.Linq;
using nadena.dev.modular_avatar.core;
using NUnit.Framework;
using NativeFTManager.Domain;
using NativeFTManager.Infra;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
using Object = UnityEngine.Object;

namespace NativeFTManager.Tests
{
    /// <summary>
    /// MA Native Facial Trackingのコンポーネントを読み、ビルド後のDescriptorの見込みを組み立てる部分の検証。
    /// Modular Avatar 1.20.0以降が入っているときだけコンパイルする
    /// </summary>
    public class MaNativeFtReaderTests
    {
        private const int JawOpenKey = 36;

        private readonly List<Object> _created = new List<Object>();
        private GameObject _root;
        private VRCAvatarDescriptor _descriptor;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("Avatar");
            _created.Add(_root);
            _descriptor = _root.AddComponent<VRCAvatarDescriptor>();
            _descriptor.faceTrackingMeshes = new List<SkinnedMeshRenderer>();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var target in _created)
            {
                if (target != null)
                {
                    Object.DestroyImmediate(target);
                }
            }

            _created.Clear();
        }

        private SkinnedMeshRenderer AddRenderer(string name, params string[] shapes)
        {
            var mesh = new Mesh
            {
                vertices = new[] { new Vector3(-1f, 0f, 0f), new Vector3(1f, 0f, 0f), new Vector3(0f, 1f, 0f) },
                triangles = new[] { 0, 1, 2 },
            };
            foreach (var shape in shapes)
            {
                mesh.AddBlendShapeFrame(shape, 100f, new[] { Vector3.up, Vector3.up, Vector3.zero }, null, null);
            }

            _created.Add(mesh);
            var child = new GameObject(name);
            child.transform.SetParent(_root.transform);
            var renderer = child.AddComponent<SkinnedMeshRenderer>();
            renderer.sharedMesh = mesh;
            return renderer;
        }

        private ModularAvatarNativeFT AddComponent(string name)
        {
            var child = new GameObject(name);
            child.transform.SetParent(_root.transform);
            return child.AddComponent<ModularAvatarNativeFT>();
        }

        private static ModularAvatarNativeFT.BlendshapeSet CreateSet(
            string name,
            params (string input, string shape, float multiplier)[] mappings)
        {
            var set = new ModularAvatarNativeFT.BlendshapeSet { Name = name };
            foreach (var (input, shape, multiplier) in mappings)
            {
                set.Mappings.Add(new ModularAvatarNativeFT.BlendshapeMapping
                {
                    InputName = input,
                    BlendshapeName = shape,
                    Multiplier = multiplier,
                });
            }

            return set;
        }

        private static string JawOpenName => FaceTrackingGroupTable.GetKeyNames()[JawOpenKey];

        [Test]
        public void Read_NoComponent_ReturnsEmptySettings()
        {
            var settings = MaNativeFtReader.Read(_root);

            Assert.That(settings.IsPresent, Is.False);
            Assert.That(settings.Sets, Is.Empty);
            Assert.That(MaNativeFtReader.Read(null).IsPresent, Is.False);
        }

        [Test]
        public void Read_CopiesSetsMeshesAndOverrides()
        {
            var ears = AddRenderer("Ears", "EarDown");
            var component = AddComponent("EarsFT");
            component.FaceTrackingMeshes.Add(new AvatarObjectReference(ears.gameObject));
            component.FaceTrackingMeshes.Add(new AvatarObjectReference(ears.gameObject));
            component.BlendshapeSets.Add(CreateSet("Ears", (JawOpenName, "EarDown", 0.5f), ("NotAKey", "Ignored", 1f)));
            component.VisemeDampen = ModularAvatarNativeFT.VisemeDampenOverride.DampenVisemes;
            component.VisemeDampenAmount = 0.25f;
            component.EyeGaze = ModularAvatarNativeFT.EyeGazeOverride.Both;
            component.UseAllTrackingKeys = true;

            var settings = MaNativeFtReader.Read(_root);

            Assert.That(settings.ComponentCount, Is.EqualTo(1));
            Assert.That(settings.Meshes, Is.EqualTo(new[] { ears }), "同じメッシュは1件にまとめる");
            Assert.That(settings.Sets.Select(set => set.Name), Is.EqualTo(new[] { "Ears" }));
            Assert.That(settings.Sets[0].GetBlendShapeName(JawOpenKey), Is.EqualTo("EarDown"));
            Assert.That(settings.Sets[0].BlendShapeMultipliers[JawOpenKey], Is.EqualTo(0.5f));
            Assert.That(settings.Sets[0].AssignedKeyCount, Is.EqualTo(1));
            Assert.That(settings.VisemeDampen, Is.EqualTo(VisemeDampenOverride.DampenVisemes));
            Assert.That(settings.VisemeDampenAmount, Is.EqualTo(0.25f));
            Assert.That(settings.VisemeDampenSourceName, Is.EqualTo("EarsFT"));
            Assert.That(settings.EyeGaze, Is.EqualTo(EyeGazeMode.Both));
            Assert.That(settings.UseAllTrackingKeys, Is.True);
            Assert.That(settings.ClearBaseConfiguration, Is.False);
        }

        [Test]
        public void Read_EmptyShapeRow_DoesNotOverrideNamedMapping()
        {
            var component = AddComponent("FT");
            component.BlendshapeSets.Add(CreateSet("Set", (JawOpenName, "EarDown", 2f), (JawOpenName, "", 3f)));

            var set = MaNativeFtReader.Read(_root).Sets.Single();

            Assert.That(set.GetBlendShapeName(JawOpenKey), Is.EqualTo("EarDown"));
            Assert.That(set.BlendShapeMultipliers[JawOpenKey], Is.EqualTo(2f));
        }

        [Test]
        public void Read_DisabledComponent_IsIgnored()
        {
            var component = AddComponent("FT");
            component.BlendshapeSets.Add(CreateSet("Set", (JawOpenName, "EarDown", 1f)));
            component.enabled = false;

            Assert.That(MaNativeFtReader.Read(_root).IsPresent, Is.False);
        }

        [Test]
        public void ConflictsWithVisemeDampen_ComparesModeAndAmount()
        {
            var component = AddComponent("FT");
            component.VisemeDampen = ModularAvatarNativeFT.VisemeDampenOverride.DampenVisemes;
            component.VisemeDampenAmount = 0.25f;
            var settings = MaNativeFtReader.Read(_root);

            Assert.That(settings.ConflictsWithVisemeDampen(VisemeDampenOverride.DoNotChange, 0.9f), Is.False);
            Assert.That(settings.ConflictsWithVisemeDampen(VisemeDampenOverride.DampenVisemes, 0.25f), Is.False);
            Assert.That(settings.ConflictsWithVisemeDampen(VisemeDampenOverride.DampenVisemes, 0.5f), Is.True);
            Assert.That(settings.ConflictsWithVisemeDampen(VisemeDampenOverride.DampenTracking, 0.25f), Is.True);
            Assert.That(new MaNativeFtSettings().ConflictsWithVisemeDampen(VisemeDampenOverride.None, 0f), Is.False);
        }

        [Test]
        public void Snapshot_AppendsMaSetsAndMeshesToDescriptor()
        {
            var face = AddRenderer("Face", "jawOpen");
            var ears = AddRenderer("Ears", "EarDown");
            _descriptor.faceTrackingMeshes.Add(face);
            var component = AddComponent("EarsFT");
            component.FaceTrackingMeshes.Add(new AvatarObjectReference(ears.gameObject));
            component.FaceTrackingMeshes.Add(new AvatarObjectReference(face.gameObject));
            component.BlendshapeSets.Add(CreateSet("Ears", (JawOpenName, "EarDown", 1f)));

            var snapshot = FaceTrackingSnapshot.Read(_descriptor, MaNativeFtReader.Read(_root));

            Assert.That(snapshot.Meshes.TrackingRenderers, Is.EqualTo(new[] { face, ears }));
            Assert.That(snapshot.MeshCount, Is.EqualTo(2));
            Assert.That(snapshot.Sets.Select(set => set.Name), Is.EqualTo(new[] { "Ears" }));
            Assert.That(snapshot.DuplicateSetNames, Is.Empty);

            var decision = SetTreatmentPlanner.Decide(
                snapshot.Sets,
                snapshot.Meshes.GetFaceShapeNames(),
                snapshot.Meshes.GetOtherShapeNames(),
                null,
                null,
                null).Single();
            Assert.That(decision.Effective, Is.EqualTo(SetTreatment.LinkedOnly));
        }

        [Test]
        public void Snapshot_ClearBaseConfiguration_DropsDescriptorMeshes()
        {
            var face = AddRenderer("Face", "jawOpen");
            var ears = AddRenderer("Ears", "EarDown");
            _descriptor.faceTrackingMeshes.Add(face);
            var component = AddComponent("EarsFT");
            component.ClearBaseConfiguration = true;
            component.FaceTrackingMeshes.Add(new AvatarObjectReference(ears.gameObject));

            var snapshot = FaceTrackingSnapshot.Read(_descriptor, MaNativeFtReader.Read(_root));

            Assert.That(snapshot.Ma.ClearBaseConfiguration, Is.True);
            Assert.That(snapshot.Meshes.TrackingRenderers, Is.EqualTo(new[] { ears }));
        }

        [Test]
        public void Snapshot_ReportsDuplicateSetNames()
        {
            var first = AddComponent("A");
            first.BlendshapeSets.Add(CreateSet("Ears", (JawOpenName, "EarDown", 1f)));
            var second = AddComponent("B");
            second.BlendshapeSets.Add(CreateSet("Ears", (JawOpenName, "EarTwitch", 1f)));

            var snapshot = FaceTrackingSnapshot.Read(_descriptor, MaNativeFtReader.Read(_root));

            Assert.That(snapshot.DuplicateSetNames, Is.EqualTo(new[] { "Ears" }));
        }
    }
}
#endif
