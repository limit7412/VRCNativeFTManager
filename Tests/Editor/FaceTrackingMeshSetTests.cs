using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using NativeFTManager.Infra;
using UnityEngine;
using Object = UnityEngine.Object;

namespace NativeFTManager.Tests
{
    /// <summary>
    /// Face Tracking Meshesとリップシンクのメッシュから、顔のメッシュとSetを作るときに読むメッシュを選ぶ部分の検証。
    /// MA Native Facial Trackingが耳のメッシュだけをFace Tracking Meshesへ足した構成を主に確かめる
    /// </summary>
    public class FaceTrackingMeshSetTests
    {
        private readonly List<Object> _created = new List<Object>();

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

        private SkinnedMeshRenderer RendererWith(string name, params string[] shapes)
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
            var gameObject = new GameObject(name);
            _created.Add(gameObject);
            var renderer = gameObject.AddComponent<SkinnedMeshRenderer>();
            renderer.sharedMesh = mesh;
            return renderer;
        }

        [Test]
        public void GetMappingSources_OnlyEarMeshTracked_AlsoReadsLipSyncMesh()
        {
            var ears = RendererWith("Ears", "EarDown");
            var face = RendererWith("Body", "jawOpen", "eyeBlinkLeft");
            var meshes = new FaceTrackingMeshSet(new[] { ears }, face, true);

            Assert.That(meshes.GetMappingSources(), Is.EqualTo(new[] { ears, face }));
            Assert.That(ShapeMappedSetReader.Read(meshes), Is.Not.Null, "顔のシェイプからSetを作れる");
        }

        [Test]
        public void GetMappingSources_TrackedMeshHasMappedShape_DoesNotAddLipSyncMesh()
        {
            var face = RendererWith("Face", "jawOpen");
            var lipSync = RendererWith("Body", "vrc.v_aa", "jawOpen");
            var meshes = new FaceTrackingMeshSet(new[] { face }, lipSync, true);

            Assert.That(meshes.GetMappingSources(), Is.EqualTo(new[] { face }));
        }

        [Test]
        public void GetMappingSources_NoTrackedMesh_ReadsLipSyncMesh()
        {
            var face = RendererWith("Body", "jawOpen");
            var meshes = new FaceTrackingMeshSet(new SkinnedMeshRenderer[0], face, false);

            Assert.That(meshes.GetMappingSources(), Is.EqualTo(new[] { face }));
        }

        [Test]
        public void FaceAndOtherShapeNames_SplitByMappedShapes()
        {
            var face = RendererWith("Face", "jawOpen", "Smile");
            var ears = RendererWith("Ears", "EarDown");
            var meshes = new FaceTrackingMeshSet(new[] { face, ears }, null, false);

            Assert.That(meshes.GetFaceRenderers(), Is.EqualTo(new[] { face }));
            Assert.That(meshes.GetFaceShapeNames(), Is.EquivalentTo(new[] { "jawOpen", "Smile" }));
            Assert.That(meshes.GetOtherShapeNames(), Is.EquivalentTo(new[] { "EarDown" }));
        }

        [Test]
        public void GetFaceRenderers_LipSyncMeshWithVisemeShapes_IsFaceEvenWithoutMappedShapes()
        {
            var ears = RendererWith("Ears", "EarDown");
            var lipSync = RendererWith("Body", "vrc.v_aa");

            Assert.That(
                new FaceTrackingMeshSet(new[] { ears }, lipSync, true).GetFaceRenderers(),
                Is.EqualTo(new[] { lipSync }));
            Assert.That(
                new FaceTrackingMeshSet(new[] { ears }, lipSync, false).GetFaceShapeNames(),
                Is.Null,
                "ビゼームをシェイプで動かさないなら、対応表のシェイプが無いメッシュを顔と見なさない");
        }

        [Test]
        public void GetRendererCounter_CountsTrackedRenderersOnly()
        {
            var face = RendererWith("Face", "jawOpen");
            var ears = RendererWith("Ears", "EarDown", "jawOpen");
            var lipSync = RendererWith("Body", "jawOpen");

            var counter = new FaceTrackingMeshSet(new[] { face, ears }, lipSync, true).GetRendererCounter();

            Assert.That(counter("jawOpen"), Is.EqualTo(2));
            Assert.That(counter("EarDown"), Is.EqualTo(1));
            Assert.That(new FaceTrackingMeshSet(new SkinnedMeshRenderer[0], lipSync, true).GetRendererCounter()("x"), Is.EqualTo(1));
        }
    }
}
