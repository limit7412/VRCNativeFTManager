using System;
using System.Linq;
using NUnit.Framework;
using NativeFTManager.Infra;
using UnityEngine;
using Object = UnityEngine.Object;

namespace NativeFTManager.Tests
{
    /// <summary>
    /// Generatorをリフレクションで引く部分の検証
    ///
    /// CIはGeneratorを入れた構成と入れない構成の両方で回す。
    /// どちらの構成かはテストのasmdefのversionDefines（KX_TEST_GENERATOR_INSTALLED）で見分ける。
    /// Generatorを入れた構成では、型やフィールドの名前がGenerator側の変更で食い違ったときにここで落ちる
    /// </summary>
    public class GeneratorAccessTests
    {
#if KX_TEST_GENERATOR_INSTALLED
        [Test]
        public void IsInstalled_WithGenerator_IsTrue()
        {
            Assert.That(GeneratorAccess.IsInstalled, Is.True);
        }

        [Test]
        public void SetName_MatchesGeneratorConstant()
        {
            var setNames = FindType(GeneratorAccess.SetNamesTypeName);
            Assert.That(setNames, Is.Not.Null);
            var constant = (string)setNames.GetField("Generator").GetValue(null);

            Assert.That(GeneratorAccess.DefaultSetName, Is.EqualTo(constant));
            Assert.That(GeneratorAccess.SetName, Is.EqualTo(constant));
        }

        [Test]
        public void EnableSetWrite_TurnsOnTheGeneratorField()
        {
            var root = new GameObject("Avatar");
            try
            {
                var child = new GameObject("Generator");
                child.transform.SetParent(root.transform);
                child.AddComponent(FindType(GeneratorAccess.ComponentTypeName));

                Assert.That(GeneratorAccess.IsPresent(root), Is.True);
                Assert.That(GeneratorAccess.IsSetWriteEnabled(root), Is.False);

                GeneratorAccess.EnableSetWrite(root);

                Assert.That(GeneratorAccess.IsSetWriteEnabled(root), Is.True);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void FindBlendShapeNames_MapsArkitShapes_WhenTheGeneratorPublishesItsTable()
        {
            // 対応表の公開はGenerator 0.2.2から。依存の下限（0.2.3）を満たす版なら必ずある
            Assert.That(FindType(GeneratorAccess.SetMappingTypeName), Is.Not.Null);
            Assert.That(GeneratorAccess.CanMapShapes, Is.True);
            var names = GeneratorAccess.FindBlendShapeNames(new[] { "eyeBlinkLeft", "jawOpen" });
            var keys = NativeFTManager.Domain.FaceTrackingGroupTable.GetKeyNames().ToList();

            Assert.That(names.Length, Is.EqualTo(NativeFTManager.Domain.FaceTrackingGroupTable.KeyCount));
            Assert.That(names[keys.IndexOf("EyeClosedLeft")], Is.EqualTo("eyeBlinkLeft"));
            Assert.That(names[keys.IndexOf("JawOpen")], Is.EqualTo("jawOpen"));
            Assert.That(names[keys.IndexOf("TongueRoll")], Is.EqualTo(string.Empty));
        }

        [Test]
        public void ConvertToUnifiedExpressions_AddsUeShapes_WhenTheGeneratorPublishesTheConversion()
        {
            // UE変換の公開はGenerator 0.2.3から。依存の下限（0.2.3）を満たす版なら必ずある
            Assert.That(FindType(GeneratorAccess.ConversionTypeName), Is.Not.Null);
            Assert.That(GeneratorAccess.CanConvertToUnifiedExpressions, Is.True);
            var mesh = new Mesh
            {
                vertices = new[] { new Vector3(-1f, 0f, 0f), new Vector3(1f, 0f, 0f), new Vector3(0f, 1f, 0f) },
                triangles = new[] { 0, 1, 2 },
            };
            mesh.AddBlendShapeFrame("browInnerUp", 100f, new[] { Vector3.up, Vector3.up, Vector3.zero }, null, null);
            var gameObject = new GameObject("Body");
            try
            {
                var renderer = gameObject.AddComponent<SkinnedMeshRenderer>();
                renderer.sharedMesh = mesh;

                var converted = GeneratorAccess.ConvertToUnifiedExpressions(renderer);

                Assert.That(converted, Is.EquivalentTo(new[] { "BrowInnerUpLeft", "BrowInnerUpRight" }));
                Assert.That(renderer.sharedMesh, Is.Not.SameAs(mesh));
                Assert.That(mesh.blendShapeCount, Is.EqualTo(1));
                Object.DestroyImmediate(renderer.sharedMesh);
            }
            finally
            {
                Object.DestroyImmediate(gameObject);
                Object.DestroyImmediate(mesh);
            }
        }

        [Test]
        public void EnableUnifiedExpressionsOutput_SwitchesArkitToBoth()
        {
            var root = new GameObject("Avatar");
            try
            {
                var generator = root.AddComponent(FindType(GeneratorAccess.ComponentTypeName));
                var field = generator.GetType().GetField(GeneratorAccess.OutputNamingFieldName);

                Assert.That(GeneratorAccess.CanSetOutputNaming, Is.True);
                Assert.That(field.GetValue(generator).ToString(), Is.EqualTo(GeneratorAccess.OutputNamingArkit));

                Assert.That(GeneratorAccess.EnableUnifiedExpressionsOutput(root), Is.True);
                Assert.That(field.GetValue(generator).ToString(), Is.EqualTo(GeneratorAccess.OutputNamingBoth));
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void EnableUnifiedExpressionsOutput_KeepsANonArkitNaming()
        {
            var root = new GameObject("Avatar");
            try
            {
                var generator = root.AddComponent(FindType(GeneratorAccess.ComponentTypeName));
                var field = generator.GetType().GetField(GeneratorAccess.OutputNamingFieldName);
                field.SetValue(generator, Enum.Parse(field.FieldType, "UnifiedExpressions"));

                Assert.That(GeneratorAccess.EnableUnifiedExpressionsOutput(root), Is.False);
                Assert.That(field.GetValue(generator).ToString(), Is.EqualTo("UnifiedExpressions"));
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void Attach_AddsGeneratorUnderTheAvatar_AccordingToTheGeneratorVersion()
        {
            var root = new GameObject("Avatar");
            try
            {
                var generator = GeneratorAccess.Attach(root, "Attach");

                Assert.That(generator, Is.Not.Null);
                Assert.That(GeneratorAccess.IsPresent(root), Is.True);
                if (GeneratorAccess.CanAttachToChild)
                {
                    // 子のオブジェクトに付けられる版では、ルートの子に作ったオブジェクトへ付ける
                    Assert.That(generator.gameObject, Is.Not.SameAs(root));
                    Assert.That(generator.transform.parent, Is.SameAs(root.transform));
                    Assert.That(generator.gameObject.name, Is.EqualTo(GeneratorAccess.GeneratorObjectName));
                }
                else
                {
                    Assert.That(generator.gameObject, Is.SameAs(root));
                }

                // すでに付いていれば何もしない
                Assert.That(GeneratorAccess.Attach(root, "Attach"), Is.Null);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void CanAttachToChild_MatchesTheResolverMethod()
        {
            var resolver = FindType(GeneratorAccess.RendererResolverTypeName);
            var method = resolver?.GetMethod(
                GeneratorAccess.GetSearchRootsMethodName,
                System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);

            Assert.That(GeneratorAccess.CanAttachToChild, Is.EqualTo(method != null));
        }

        private static Type FindType(string fullName)
        {
            return AppDomain.CurrentDomain.GetAssemblies()
                .Select(assembly => assembly.GetType(fullName, false))
                .FirstOrDefault(type => type != null);
        }
        [Test]
        public void EnableUnifiedExpressionsOnlyGeneration_TurnsOnTheGeneratorField_WhenTheGeneratorHasIt()
        {
            var root = new GameObject("Avatar");
            try
            {
                var generator = root.AddComponent(FindType(GeneratorAccess.ComponentTypeName));
                var field = generator.GetType().GetField(GeneratorAccess.GenerateUnifiedExpressionsOnlyFieldName);

                // UE専用シェイプキーの生成は、依存の下限（0.2.3）より後の版で加わった。
                // 下限の版ではフィールドが無く、何も切り替えないことを確かめる
                Assert.That(GeneratorAccess.CanEnableUnifiedExpressionsOnlyGeneration, Is.EqualTo(field != null));
                if (field == null)
                {
                    Assert.That(GeneratorAccess.EnableUnifiedExpressionsOnlyGeneration(root), Is.False);
                    return;
                }

                Assert.That(field.GetValue(generator), Is.False);

                Assert.That(GeneratorAccess.EnableUnifiedExpressionsOnlyGeneration(root), Is.True);
                Assert.That(field.GetValue(generator), Is.True);

                // すでにオンなら、そのままにして切り替えたとは報告しない
                Assert.That(GeneratorAccess.EnableUnifiedExpressionsOnlyGeneration(root), Is.False);
                Assert.That(field.GetValue(generator), Is.True);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void GenerateUnifiedExpressionsOnlyShapes_AddsUeOnlyShapes_WhenTheGeneratorPublishesIt()
        {
            var method = FindType(GeneratorAccess.ConversionTypeName).GetMethod(
                GeneratorAccess.GenerateUnifiedExpressionsOnlyShapesMethodName,
                new[] { typeof(SkinnedMeshRenderer) });
            Assert.That(GeneratorAccess.CanGenerateUnifiedExpressionsOnlyShapes, Is.EqualTo(method != null));

            var mesh = new Mesh
            {
                vertices = new[] { new Vector3(-1f, 0f, 0f), new Vector3(1f, 0f, 0f), new Vector3(0f, 1f, 0f) },
                triangles = new[] { 0, 1, 2 },
            };
            mesh.AddBlendShapeFrame("瞳小", 100f, new[] { Vector3.up, Vector3.up, Vector3.zero }, null, null);
            var gameObject = new GameObject("Body");
            try
            {
                var renderer = gameObject.AddComponent<SkinnedMeshRenderer>();
                renderer.sharedMesh = mesh;

                var generated = GeneratorAccess.GenerateUnifiedExpressionsOnlyShapes(renderer);

                if (method == null)
                {
                    // 下限の版では生成を公開していないので、メッシュに触れずnullを返す
                    Assert.That(generated, Is.Null);
                    Assert.That(renderer.sharedMesh, Is.SameAs(mesh));
                    return;
                }

                Assert.That(generated, Does.Contain("EyeConstrictLeft").And.Contain("EyeConstrictRight"));
                Assert.That(renderer.sharedMesh, Is.Not.SameAs(mesh));
                Assert.That(mesh.blendShapeCount, Is.EqualTo(1));
                Object.DestroyImmediate(renderer.sharedMesh);
            }
            finally
            {
                Object.DestroyImmediate(gameObject);
                Object.DestroyImmediate(mesh);
            }
        }

#else
        [Test]
        public void IsInstalled_WithoutGenerator_IsFalse()
        {
            Assert.That(GeneratorAccess.IsInstalled, Is.False);
        }

        [Test]
        public void WithoutGenerator_BehavesAsIfTheAvatarHasNoGenerator()
        {
            var root = new GameObject("Avatar");
            try
            {
                Assert.That(GeneratorAccess.IsPresent(root), Is.False);
                Assert.That(GeneratorAccess.IsSetWriteEnabled(root), Is.False);
                Assert.DoesNotThrow(() => GeneratorAccess.EnableSetWrite(root));
                Assert.That(GeneratorAccess.SetName, Is.EqualTo(GeneratorAccess.DefaultSetName));
                Assert.That(GeneratorAccess.CanMapShapes, Is.False);
                Assert.That(GeneratorAccess.FindBlendShapeNames(new[] { "jawOpen" }), Is.Null);
                Assert.That(GeneratorAccess.CanConvertToUnifiedExpressions, Is.False);
                Assert.That(GeneratorAccess.ConvertToUnifiedExpressions(null), Is.Null);
                Assert.That(GeneratorAccess.CanSetOutputNaming, Is.False);
                Assert.That(GeneratorAccess.EnableUnifiedExpressionsOutput(root), Is.False);
                Assert.That(GeneratorAccess.CanGenerateUnifiedExpressionsOnlyShapes, Is.False);
                Assert.That(GeneratorAccess.GenerateUnifiedExpressionsOnlyShapes(null), Is.Null);
                Assert.That(GeneratorAccess.CanEnableUnifiedExpressionsOnlyGeneration, Is.False);
                Assert.That(GeneratorAccess.EnableUnifiedExpressionsOnlyGeneration(root), Is.False);
                Assert.That(GeneratorAccess.CanAttachToChild, Is.False);
                Assert.That(GeneratorAccess.Attach(root, "Attach"), Is.Null);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }
#endif
    }
}
