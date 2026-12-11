using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using NativeFTManager.Domain;
using NativeFTManager.Infra;
using UnityEngine;
using Object = UnityEngine.Object;

namespace NativeFTManager.Tests
{
    /// <summary>
    /// 本製品の中に持つ対応表とUE変換が、Kx VRC ARKit BlendShape Generatorの公開しているものと同じ結果になるかの検証
    ///
    /// どちらもGeneratorから移したもので、アバターにGeneratorのコンポーネントがあるときはGenerator側が同じ処理を行う。
    /// 片方だけが変わると、Generatorの有無でSetの中身やシェイプキーが変わってしまう。
    /// Generatorを入れた構成のCIでだけ走る
    /// </summary>
    public class GeneratorParityTests
    {
#if KX_TEST_GENERATOR_INSTALLED
        private const string SetMappingTypeName = "ARKitBlendShapeGenerator.FaceTrackingSetMapping";
        private const string ConversionTypeName = "ARKitBlendShapeGenerator.UnifiedExpressionsConversion";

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
        public void KeyNames_MatchTheGenerator()
        {
            var keyNames = (string[])FindType(SetMappingTypeName).GetMethod("GetKeyNames", Type.EmptyTypes).Invoke(null, null);

            Assert.That(keyNames, Is.EqualTo(FaceTrackingGroupTable.GetKeyNames()));
        }

        [Test]
        public void Candidates_MatchTheGenerator()
        {
            // キーごとに、候補を1つだけ持つメッシュで割り当てを比べる。候補の漏れと余分を見つけられる
            var candidates = FaceTrackingGroupTable.GetKeyNames()
                .SelectMany(ShapeMappingTable.GetCandidates)
                .Concat(UnifiedExpressionsConversionTable.ArkitNames)
                .Distinct();
            foreach (var name in candidates)
            {
                var shapeNames = new[] { name };
                Assert.That(ShapeMappingTable.FindBlendShapeNames(shapeNames), Is.EqualTo(GeneratorFind(shapeNames)), name);
            }
        }

        [TestCase("ARKit")]
        [TestCase("Mixed")]
        [TestCase("CaseVariants")]
        public void FindBlendShapeNames_MatchesTheGenerator(string kind)
        {
            var shapeNames = ShapeNamesFor(kind);

            Assert.That(ShapeMappingTable.FindBlendShapeNames(shapeNames), Is.EqualTo(GeneratorFind(shapeNames)));
        }

        [Test]
        public void Convert_MatchesTheGenerator_OnAFaceWithVisemes()
        {
            var shapeNames = UnifiedExpressionsConversionTable.ArkitNames
                .Concat(new[] { "vrc.v_aa", "vrc.v_ou", "EyeClosedLeft" })
                .ToArray();
            var builtIn = CreateRenderer(shapeNames);
            var generator = CreateRenderer(shapeNames);

            var builtInNames = UnifiedExpressionsConverter.Convert(builtIn);
            var generatorNames = (string[])FindType(ConversionTypeName)
                .GetMethod("ConvertArkitShapes", new[] { typeof(SkinnedMeshRenderer) })
                .Invoke(null, new object[] { generator });
            _created.Add(builtIn.sharedMesh);
            _created.Add(generator.sharedMesh);

            Assert.That(builtInNames, Is.EqualTo(generatorNames));
            AssertSameShapes(builtIn.sharedMesh, generator.sharedMesh);
        }

        [Test]
        public void Convert_MatchesTheGenerator_WithoutALipLine()
        {
            var shapeNames = new[] { "mouthFunnel", "mouthLeft", "cheekPuff", "jawOpen" };
            var builtIn = CreateRenderer(shapeNames);
            var generator = CreateRenderer(shapeNames);

            UnifiedExpressionsConverter.Convert(builtIn);
            FindType(ConversionTypeName)
                .GetMethod("ConvertArkitShapes", new[] { typeof(SkinnedMeshRenderer) })
                .Invoke(null, new object[] { generator });
            _created.Add(builtIn.sharedMesh);
            _created.Add(generator.sharedMesh);

            AssertSameShapes(builtIn.sharedMesh, generator.sharedMesh);
        }

        private static string[] ShapeNamesFor(string kind)
        {
            switch (kind)
            {
                case "ARKit":
                    return UnifiedExpressionsConversionTable.ArkitNames;
                case "Mixed":
                    return UnifiedExpressionsConversionTable.ArkitNames
                        .Concat(new[] { "LipFunnelUpper", "BrowInnerUpLeft", "MouthSmileLeft", "BrowDownRight", "TongueRoll" })
                        .ToArray();
                default:
                    return new[] { "EyeBlinkLeft", "JAWOPEN", "jawopen", "MOUTHFUNNEL", "tongueroll", "BrowDownleft" };
            }
        }

        private static string[] GeneratorFind(IEnumerable<string> shapeNames)
        {
            return (string[])FindType(SetMappingTypeName)
                .GetMethod("FindBlendShapeNames", new[] { typeof(IEnumerable<string>) })
                .Invoke(null, new object[] { shapeNames });
        }

        /// <summary>
        /// 口のあたりに頂点を散らしたメッシュ。シェイプキーごとに、頂点ごとに違う変形を持たせる
        /// </summary>
        private SkinnedMeshRenderer CreateRenderer(string[] shapeNames)
        {
            const int count = 64;
            var vertices = new Vector3[count];
            for (int i = 0; i < count; i++)
            {
                float angle = i * Mathf.PI * 2f / count;
                vertices[i] = new Vector3(Mathf.Cos(angle) * 0.05f, Mathf.Sin(angle) * 0.03f + 1.5f, 0.1f + (i % 4) * 0.01f);
            }

            var triangles = new List<int>();
            for (int i = 0; i + 2 < count; i += 3)
            {
                triangles.AddRange(new[] { i, i + 1, i + 2 });
            }

            var mesh = new Mesh { name = "Body", vertices = vertices, triangles = triangles.ToArray() };
            for (int shape = 0; shape < shapeNames.Length; shape++)
            {
                var deltas = new Vector3[count];
                var normals = new Vector3[count];
                for (int i = 0; i < count; i++)
                {
                    deltas[i] = new Vector3((i * 7 + shape) % 5 - 2f, (i * 3 + shape) % 7 - 3f, (i + shape) % 3 - 1f) * 0.001f;
                    normals[i] = new Vector3(0f, (i + shape) % 2, 0f) * 0.1f;
                }

                // ビゼームは口の頂点だけを大きく動かす
                if (shapeNames[shape].StartsWith("vrc.v_", StringComparison.Ordinal))
                {
                    for (int i = 0; i < count; i++)
                    {
                        deltas[i] = vertices[i].y > 1.5f ? Vector3.up * 0.01f : Vector3.down * 0.01f;
                    }
                }

                mesh.AddBlendShapeFrame(shapeNames[shape], 100f, deltas, normals, null);
            }

            _created.Add(mesh);
            var gameObject = new GameObject("Body");
            _created.Add(gameObject);
            var renderer = gameObject.AddComponent<SkinnedMeshRenderer>();
            renderer.sharedMesh = mesh;
            return renderer;
        }

        private static void AssertSameShapes(Mesh actual, Mesh expected)
        {
            Assert.That(actual.blendShapeCount, Is.EqualTo(expected.blendShapeCount));
            int vertexCount = expected.vertexCount;
            for (int shape = 0; shape < expected.blendShapeCount; shape++)
            {
                string name = expected.GetBlendShapeName(shape);
                Assert.That(actual.GetBlendShapeName(shape), Is.EqualTo(name));
                Assert.That(actual.GetBlendShapeFrameCount(shape), Is.EqualTo(expected.GetBlendShapeFrameCount(shape)), name);
                for (int frame = 0; frame < expected.GetBlendShapeFrameCount(shape); frame++)
                {
                    Assert.That(
                        actual.GetBlendShapeFrameWeight(shape, frame),
                        Is.EqualTo(expected.GetBlendShapeFrameWeight(shape, frame)),
                        name);
                    var actualDeltas = new Vector3[vertexCount];
                    var actualNormals = new Vector3[vertexCount];
                    var expectedDeltas = new Vector3[vertexCount];
                    var expectedNormals = new Vector3[vertexCount];
                    actual.GetBlendShapeFrameVertices(shape, frame, actualDeltas, actualNormals, null);
                    expected.GetBlendShapeFrameVertices(shape, frame, expectedDeltas, expectedNormals, null);
                    for (int i = 0; i < vertexCount; i++)
                    {
                        Assert.That(Vector3.Distance(actualDeltas[i], expectedDeltas[i]), Is.LessThan(1e-6f), $"{name} vertex {i}");
                        Assert.That(Vector3.Distance(actualNormals[i], expectedNormals[i]), Is.LessThan(1e-6f), $"{name} normal {i}");
                    }
                }
            }
        }

        private static Type FindType(string fullName)
        {
            var type = AppDomain.CurrentDomain.GetAssemblies()
                .Select(assembly => assembly.GetType(fullName, false))
                .FirstOrDefault(found => found != null);
            Assert.That(type, Is.Not.Null, fullName);
            return type;
        }
#else
        [Test]
        public void WithoutGenerator_ConvertsAndMapsWithTheBuiltInTables()
        {
            // Generatorが無い構成でも、対応表とUE変換は本製品の中だけで動く
            Assert.That(GeneratorAccess.IsInstalled, Is.False);
            var names = ShapeMappingTable.FindBlendShapeNames(new[] { "jawOpen" });
            Assert.That(names.Count(name => name.Length > 0), Is.EqualTo(1));

            var mesh = new Mesh
            {
                vertices = new[] { new Vector3(-1f, 0f, 0f), new Vector3(1f, 0f, 0f), new Vector3(0f, 1f, 0f) },
                triangles = new[] { 0, 1, 2 },
            };
            mesh.AddBlendShapeFrame("jawOpen", 100f, new[] { Vector3.up, Vector3.up, Vector3.zero }, null, null);
            var gameObject = new GameObject("Body");
            try
            {
                var renderer = gameObject.AddComponent<SkinnedMeshRenderer>();
                renderer.sharedMesh = mesh;

                Assert.That(UnifiedExpressionsConverter.Convert(renderer), Is.EqualTo(new[] { "JawOpen" }));
                Object.DestroyImmediate(renderer.sharedMesh);
            }
            finally
            {
                Object.DestroyImmediate(gameObject);
                Object.DestroyImmediate(mesh);
            }
        }
#endif
    }
}
