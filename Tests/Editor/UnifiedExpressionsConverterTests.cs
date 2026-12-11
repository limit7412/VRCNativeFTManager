using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using NativeFTManager.Domain;
using NativeFTManager.Infra;
using UnityEngine;

namespace NativeFTManager.Tests
{
    /// <summary>
    /// 「ARKitをUEに変換」でARKit名のシェイプキーからUE名のシェイプキーを書き足す処理の検証
    /// </summary>
    public class UnifiedExpressionsConverterTests
    {
        private readonly List<Object> _created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (var created in _created.Where(created => created != null))
            {
                Object.DestroyImmediate(created);
            }

            _created.Clear();
        }

        [Test]
        public void Resolve_SplitsArkitShapesThatUeSplits()
        {
            Assert.That(
                UnifiedExpressionsConversionTable.Resolve("browInnerUp").Select(output => output.Name),
                Is.EqualTo(new[] { "BrowInnerUpLeft", "BrowInnerUpRight" }));
            Assert.That(
                UnifiedExpressionsConversionTable.Resolve("mouthFunnel").Select(output => output.LipMask),
                Is.EqualTo(new[] { ConversionLipMask.Upper, ConversionLipMask.Lower }));
            Assert.That(UnifiedExpressionsConversionTable.Resolve("eyeBlinkLeft").Single().Name, Is.EqualTo("EyeClosedLeft"));
            Assert.That(UnifiedExpressionsConversionTable.Resolve("jawOpen").Single().Name, Is.EqualTo("JawOpen"));
            Assert.That(UnifiedExpressionsConversionTable.Resolve("あ"), Is.Empty);
            Assert.That(UnifiedExpressionsConversionTable.Resolve(null), Is.Empty);
        }

        [Test]
        public void Resolve_GivesNamesTheMappingTableAssigns()
        {
            // 変換で書き足した名前は、対応表でいずれかのキーへ割り当たる
            var outputs = UnifiedExpressionsConversionTable.ArkitNames
                .SelectMany(UnifiedExpressionsConversionTable.Resolve)
                .Select(output => output.Name)
                .ToList();
            var assigned = new HashSet<string>(ShapeMappingTable.FindBlendShapeNames(outputs));

            Assert.That(outputs.Where(name => !assigned.Contains(name)), Is.Empty);
        }

        [Test]
        public void SideMultiplier_BlendsAroundTheCenter()
        {
            Assert.That(UnifiedExpressionsConversionTable.SideMultiplier(-1f, ConversionSide.LeftOnly), Is.EqualTo(1f));
            Assert.That(UnifiedExpressionsConversionTable.SideMultiplier(1f, ConversionSide.LeftOnly), Is.EqualTo(0f));
            Assert.That(UnifiedExpressionsConversionTable.SideMultiplier(0f, ConversionSide.LeftOnly), Is.EqualTo(0.5f));
            Assert.That(UnifiedExpressionsConversionTable.SideMultiplier(0f, ConversionSide.RightOnly), Is.EqualTo(0.5f));
            Assert.That(UnifiedExpressionsConversionTable.SideMultiplier(1f, ConversionSide.Both), Is.EqualTo(1f));
        }

        [Test]
        public void Convert_AddsUeShapes_OnACopyOfTheMesh()
        {
            var renderer = CreateRenderer("eyeBlinkLeft", "browInnerUp", "あ");
            var original = renderer.sharedMesh;

            var converted = UnifiedExpressionsConverter.Convert(renderer);

            Assert.That(converted, Is.EqualTo(new[] { "EyeClosedLeft", "BrowInnerUpLeft", "BrowInnerUpRight" }));
            Assert.That(renderer.sharedMesh, Is.Not.SameAs(original));
            _created.Add(renderer.sharedMesh);
            Assert.That(
                ShapeNames(renderer.sharedMesh),
                Is.EqualTo(new[] { "eyeBlinkLeft", "browInnerUp", "あ", "EyeClosedLeft", "BrowInnerUpLeft", "BrowInnerUpRight" }));

            // 元のメッシュアセットは変えない
            Assert.That(ShapeNames(original), Is.EqualTo(new[] { "eyeBlinkLeft", "browInnerUp", "あ" }));
        }

        [Test]
        public void Convert_SplitsLeftAndRight_ByTheVertexX()
        {
            var renderer = CreateRenderer("browInnerUp");

            UnifiedExpressionsConverter.Convert(renderer);
            _created.Add(renderer.sharedMesh);

            // 頂点0はX=-1（左）、頂点1はX=1（右）、頂点2はX=0（中央）
            var left = Deltas(renderer.sharedMesh, "BrowInnerUpLeft");
            var right = Deltas(renderer.sharedMesh, "BrowInnerUpRight");
            Assert.That(left[0], Is.EqualTo(Vector3.up));
            Assert.That(left[1], Is.EqualTo(Vector3.zero));
            Assert.That(right[0], Is.EqualTo(Vector3.zero));
            Assert.That(right[1], Is.EqualTo(Vector3.up));
        }

        [Test]
        public void Convert_SplitsUpperAndLower_ByTheLipLine()
        {
            // 頂点0は上唇、頂点1は下唇。ビゼームの「あ」で両方が動くので、その重心の高さが唇の境界線になる
            var mesh = CreateMesh(new[] { new Vector3(-0.1f, 0.1f, 0f), new Vector3(0.1f, -0.1f, 0f), new Vector3(0f, 1f, 0f) });
            mesh.AddBlendShapeFrame("vrc.v_aa", 100f, new[] { Vector3.up, Vector3.down, Vector3.zero }, null, null);
            mesh.AddBlendShapeFrame("mouthFunnel", 100f, new[] { Vector3.forward, Vector3.forward, Vector3.zero }, null, null);
            var renderer = CreateRenderer(mesh);

            var converted = UnifiedExpressionsConverter.Convert(renderer);
            _created.Add(renderer.sharedMesh);

            Assert.That(converted, Is.EqualTo(new[] { "LipFunnelUpper", "LipFunnelLower" }));
            var upper = Deltas(renderer.sharedMesh, "LipFunnelUpper");
            var lower = Deltas(renderer.sharedMesh, "LipFunnelLower");
            Assert.That(upper[0], Is.EqualTo(Vector3.forward));
            Assert.That(upper[1], Is.EqualTo(Vector3.zero));
            Assert.That(lower[0], Is.EqualTo(Vector3.zero));
            Assert.That(lower[1], Is.EqualTo(Vector3.forward));
        }

        [Test]
        public void Convert_GivesHalfToUpperAndLower_WhenTheLipLineIsNotFound()
        {
            var renderer = CreateRenderer("mouthFunnel");

            UnifiedExpressionsConverter.Convert(renderer);
            _created.Add(renderer.sharedMesh);

            Assert.That(Deltas(renderer.sharedMesh, "LipFunnelUpper")[0], Is.EqualTo(Vector3.up * 0.5f));
            Assert.That(Deltas(renderer.sharedMesh, "LipFunnelLower")[0], Is.EqualTo(Vector3.up * 0.5f));
        }

        [Test]
        public void Convert_CopiesEveryFrameWithItsWeight()
        {
            var mesh = CreateMesh(DefaultVertices);
            mesh.AddBlendShapeFrame("jawOpen", 50f, new[] { Vector3.up, Vector3.up, Vector3.zero }, null, null);
            mesh.AddBlendShapeFrame("jawOpen", 100f, new[] { Vector3.down, Vector3.down, Vector3.zero }, null, null);
            var renderer = CreateRenderer(mesh);

            UnifiedExpressionsConverter.Convert(renderer);
            _created.Add(renderer.sharedMesh);

            var converted = renderer.sharedMesh;
            int index = converted.GetBlendShapeIndex("JawOpen");
            Assert.That(converted.GetBlendShapeFrameCount(index), Is.EqualTo(2));
            Assert.That(converted.GetBlendShapeFrameWeight(index, 0), Is.EqualTo(50f));
            Assert.That(converted.GetBlendShapeFrameWeight(index, 1), Is.EqualTo(100f));
        }

        [Test]
        public void Convert_DoesNotGenerateFromNonArkitShapes()
        {
            var renderer = CreateRenderer("あ", "まばたき");
            var original = renderer.sharedMesh;

            Assert.That(UnifiedExpressionsConverter.Convert(renderer), Is.Empty);
            Assert.That(renderer.sharedMesh, Is.SameAs(original));
        }

        [Test]
        public void Convert_KeepsExistingUeShapes()
        {
            var renderer = CreateRenderer("eyeBlinkLeft", "EyeClosedLeft");
            var original = renderer.sharedMesh;

            Assert.That(UnifiedExpressionsConverter.Convert(renderer), Is.Empty);
            Assert.That(renderer.sharedMesh, Is.SameAs(original));
        }

        [Test]
        public void Convert_ReturnsEmpty_WhenRendererIsNull()
        {
            Assert.That(UnifiedExpressionsConverter.Convert(null), Is.Empty);
        }

        private static readonly Vector3[] DefaultVertices =
        {
            new Vector3(-1f, 0f, 0f), new Vector3(1f, 0f, 0f), new Vector3(0f, 1f, 0f),
        };

        private Mesh CreateMesh(Vector3[] vertices)
        {
            var mesh = new Mesh { name = "Body", vertices = vertices, triangles = new[] { 0, 1, 2 } };
            _created.Add(mesh);
            return mesh;
        }

        private SkinnedMeshRenderer CreateRenderer(params string[] shapeNames)
        {
            var mesh = CreateMesh(DefaultVertices);
            foreach (var name in shapeNames)
            {
                mesh.AddBlendShapeFrame(name, 100f, new[] { Vector3.up, Vector3.up, Vector3.zero }, null, null);
            }

            return CreateRenderer(mesh);
        }

        private SkinnedMeshRenderer CreateRenderer(Mesh mesh)
        {
            var gameObject = new GameObject("Body");
            _created.Add(gameObject);
            var renderer = gameObject.AddComponent<SkinnedMeshRenderer>();
            renderer.sharedMesh = mesh;
            return renderer;
        }

        private static List<string> ShapeNames(Mesh mesh)
        {
            return Enumerable.Range(0, mesh.blendShapeCount).Select(mesh.GetBlendShapeName).ToList();
        }

        private static Vector3[] Deltas(Mesh mesh, string shapeName)
        {
            var deltas = new Vector3[mesh.vertexCount];
            mesh.GetBlendShapeFrameVertices(mesh.GetBlendShapeIndex(shapeName), 0, deltas, null, null);
            return deltas;
        }
    }
}
