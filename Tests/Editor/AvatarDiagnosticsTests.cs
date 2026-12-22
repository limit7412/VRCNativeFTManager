using System.Linq;
using NUnit.Framework;
using NativeFTManager.Domain;

namespace NativeFTManager.Tests
{
    public class AvatarDiagnosticsTests
    {
        private static AvatarFacts CleanFacts()
        {
            return new AvatarFacts
            {
                AutoSetShapeKeys = false,
                Generator = GeneratorPresence.None,
                SetUseAllTrackingKeys = true,
                DescriptorUseAllTrackingKeys = false,
                EyeLookAngles = new[] { 12f, 12f, 18f, 18f },
            };
        }

        private static string[] Codes(AvatarFacts facts)
        {
            return AvatarDiagnostics.Evaluate(facts).Select(d => d.Code).ToArray();
        }

        [Test]
        public void Evaluate_CleanAvatar_HasNoDiagnostics()
        {
            Assert.That(Codes(CleanFacts()), Is.Empty);
        }

        [Test]
        public void Evaluate_FaceEmoWithSuppressionOff_InformsI03()
        {
            var facts = CleanFacts();
            facts.HasFaceEmo = true;

            Assert.That(Codes(facts), Is.EqualTo(new[] { DiagnosticCodes.SuppressionDisabled }));

            facts.FaceEmoSuppressionEnabled = true;
            Assert.That(Codes(facts), Is.Empty);
        }

        [Test]
        public void Evaluate_SuppressionWithoutFaceEmo_InformsI04()
        {
            var facts = CleanFacts();
            facts.FaceEmoSuppressionEnabled = true;

            Assert.That(Codes(facts), Is.EqualTo(new[] { DiagnosticCodes.FaceEmoMissing }));
        }

        [Test]
        public void Evaluate_SuppressionNeverEngaged_WarnsW16()
        {
            var facts = CleanFacts();
            facts.HasFaceEmo = true;
            facts.FaceEmoSuppressionEnabled = true;
            facts.FaceEmoSuppressionNeverEngaged = true;

            Assert.That(Codes(facts), Is.EqualTo(new[] { DiagnosticCodes.SuppressionNeverEngaged }));
        }

        [Test]
        public void Evaluate_GeneratorNotInstalled_WarnsW20OnlyWhenTheAvatarNeedsIt()
        {
            var facts = CleanFacts();
            facts.Generator = GeneratorPresence.NotInstalled;

            // Set、ARKit名・UE名のシェイプキー、MA Native Facial Trackingのどれかがあるアバターには知らせない
            Assert.That(Codes(facts), Is.Empty);

            facts.GeneratorNeeded = true;
            Assert.That(Codes(facts), Is.EqualTo(new[] { DiagnosticCodes.GeneratorNotInstalled }));
        }

        [Test]
        public void Evaluate_GeneratorInstalledButNeeded_DoesNotWarnW20()
        {
            var facts = CleanFacts();
            facts.GeneratorNeeded = true;

            Assert.That(Codes(facts), Is.Empty);
        }

        [Test]
        public void Evaluate_GeneratorWithBothSetWritesOff_WarnsW02()
        {
            var facts = CleanFacts();
            facts.Generator = GeneratorPresence.Present;

            Assert.That(Codes(facts), Is.EqualTo(new[] { DiagnosticCodes.GeneratorSetWriteOff }));

            facts.AutoSetShapeKeys = true;
            Assert.That(Codes(facts), Is.Empty);
        }

        [Test]
        public void Evaluate_UseAllTrackingKeysLeftOff_WarnsW05()
        {
            var facts = CleanFacts();
            facts.SetUseAllTrackingKeys = false;

            Assert.That(Codes(facts), Is.EqualTo(new[] { DiagnosticCodes.UseAllTrackingKeysOff }));

            facts.DescriptorUseAllTrackingKeys = true;
            Assert.That(Codes(facts), Is.Empty);
        }

        [Test]
        public void Evaluate_NarrowEyeLook_WarnsW07WithTheNarrowestAngle()
        {
            var facts = CleanFacts();
            facts.EyeLookAngles = new[] { 3f, 3.2f, 12f, 12f };

            var diagnostic = AvatarDiagnostics.Evaluate(facts).Single();
            Assert.That(diagnostic.Code, Is.EqualTo(DiagnosticCodes.EyeLookTooNarrow));
            Assert.That(diagnostic.Args, Is.EqualTo(new object[] { "3" }));
        }

        [Test]
        public void Evaluate_DisabledEyeLook_IsNotChecked()
        {
            var facts = CleanFacts();
            facts.EyeLookAngles = null;

            Assert.That(Codes(facts), Is.Empty);
        }

        [Test]
        public void Evaluate_JerrysJsTBridgeAndConflicts_AreReported()
        {
            var facts = CleanFacts();
            facts.JerrysEvidence = new[] { "MA_UE_VRCFT" };
            facts.HasJsTBridge = true;
            facts.ConflictingParameters = new[] { NativeFTManagerParameterNames.FaceTracking };

            Assert.That(
                Codes(facts),
                Is.EqualTo(new[]
                {
                    DiagnosticCodes.JerrysDetected,
                    DiagnosticCodes.JsTBridgePresent,
                    DiagnosticCodes.ParameterConflict,
                }));
        }

        [Test]
        public void Evaluate_JerrysLegacyAndNative_AreReportedSeparately()
        {
            var facts = CleanFacts();
            facts.JerrysNativeEvidence = new[] { "VF_FT_UE" };
            Assert.That(Codes(facts), Is.EqualTo(new[] { DiagnosticCodes.JerrysNativeDetected }));

            // Deprecatedへ移った従来版と8.0系の両方が載っていれば、両方を知らせる
            facts.JerrysEvidence = new[] { "MA_UE_VRCFT - Deprecated" };
            Assert.That(
                Codes(facts),
                Is.EqualTo(new[] { DiagnosticCodes.JerrysDetected, DiagnosticCodes.JerrysNativeDetected }));
        }

        [Test]
        public void JerrysNativeDetected_IsWarning_NotError()
        {
            Assert.That(
                DiagnosticCodes.GetSeverity(DiagnosticCodes.JerrysNativeDetected),
                Is.EqualTo(DiagnosticSeverity.Warning));
        }

        [Test]
        public void JerrysDetected_IsWarning_NotError()
        {
            // Jerry'sを外すかどうかは利用者が決めるので、エラーにはしない
            Assert.That(
                DiagnosticCodes.GetSeverity(DiagnosticCodes.JerrysDetected),
                Is.EqualTo(DiagnosticSeverity.Warning));
        }

        [Test]
        public void Evaluate_SyncedBitsOverTheLimit_WarnsW13()
        {
            var facts = CleanFacts();
            facts.PublishedSyncedBits = 8;
            facts.OtherSyncedBits = 248;

            Assert.That(Codes(facts), Is.Empty, "ちょうど256bitなら収まる");

            facts.OtherSyncedBits = 249;
            var diagnostic = AvatarDiagnostics.Evaluate(facts).Single();
            Assert.That(diagnostic.Code, Is.EqualTo(DiagnosticCodes.SyncedBitsExceeded));
            Assert.That(diagnostic.Args, Is.EqualTo(new object[] { 257, 256, 8 }));
        }

        [Test]
        public void Evaluate_NoPublishedBits_DoesNotBlameOtherParameters()
        {
            // 本製品が同期パラメーターを作らないなら、超過は本製品の責任ではない
            var facts = CleanFacts();
            facts.OtherSyncedBits = 300;

            Assert.That(Codes(facts), Is.Empty);
        }

        [Test]
        public void IsGeneratorSetSparse_RequiresTenKeys()
        {
            var set = FaceTrackingSetData.CreateEmpty("Generator", 1f);
            for (int key = 0; key < 9; key++)
            {
                set.BlendShapeNames[key] = "shape" + key;
            }

            Assert.That(AvatarDiagnostics.IsGeneratorSetSparse(null), Is.True);
            Assert.That(AvatarDiagnostics.IsGeneratorSetSparse(set), Is.True);

            set.BlendShapeNames[9] = "shape9";
            Assert.That(AvatarDiagnostics.IsGeneratorSetSparse(set), Is.False);
        }

        [Test]
        public void Evaluate_AaoWithoutNativeFaceTrackingSupport_WarnsW14OrW15()
        {
            var facts = CleanFacts();

            facts.Aao = AaoPresence.Outdated;
            Assert.That(Codes(facts), Is.EqualTo(new[] { DiagnosticCodes.AaoOutdated }));

            facts.Aao = AaoPresence.SdkTooOld;
            Assert.That(Codes(facts), Is.EqualTo(new[] { DiagnosticCodes.AaoSdkTooOld }));

            facts.Aao = AaoPresence.Supported;
            Assert.That(Codes(facts), Is.Empty);
        }
    }

    public class JerrysDetectionTests
    {
        [Test]
        public void Detect_FindsJerrysControllerParameters()
        {
            var evidence = JerrysDetection.Detect(
                new[] { new[] { "FacialExpressionsDisabled", "EyeTrackingActive", "Other" } },
                new string[0],
                new string[0]);

            Assert.That(evidence, Is.EqualTo(new[] { "FacialExpressionsDisabled" }));
        }

        [Test]
        public void Detect_FindsVrcftParametersAndPrefabObjects()
        {
            var evidence = JerrysDetection.Detect(
                new string[0][],
                new[] { "Unrelated", "FT/v2/EyeLeftX" },
                new[] { "Body", "MA_UE_VRCFT", "MA_EyeRotation" });

            Assert.That(evidence, Is.EqualTo(new[] { "FT/v2/EyeLeftX", "MA_UE_VRCFT", "MA_EyeRotation" }));
        }

        [Test]
        public void Detect_FindsDeprecatedAndVrcFuryPrefabObjects()
        {
            // 8.0系でDeprecatedへ移ったプレハブは名前に接尾辞が付く。VRCFury版と8.0系のプレハブは別に扱う
            var evidence = JerrysDetection.Detect(
                new string[0][],
                new string[0],
                new[]
                {
                    "MA_UE_VRCFT - Deprecated",
                    "MA_SRanipal_VRCFT",
                    "VF_ARKit_VRCFT  - Deprecated",
                    "VF_EyeRotation",
                    "VF_FT_UE",
                    "VF_FT_EyeRotation",
                });

            Assert.That(
                evidence,
                Is.EqualTo(new[]
                {
                    "MA_UE_VRCFT - Deprecated",
                    "MA_SRanipal_VRCFT",
                    "VF_ARKit_VRCFT  - Deprecated",
                    "VF_EyeRotation",
                }));
        }

        [Test]
        public void DetectNative_FindsNativePrefabObjects()
        {
            var evidence = JerrysDetection.DetectNative(
                new string[0][],
                new[] { "Body", "VF_FT_UE_TongueSteps", "VF_FT_ARKit", "VF_FT_SRanipal", "VF_FT_EyeRotation" });

            Assert.That(
                evidence,
                Is.EqualTo(new[] { "VF_FT_UE_TongueSteps", "VF_FT_ARKit", "VF_FT_SRanipal", "VF_FT_EyeRotation" }));
        }

        [Test]
        public void DetectNative_FindsNativeControllerParameters()
        {
            // 8.0系のFX_FT_Statesが宣言する組
            var evidence = JerrysDetection.DetectNative(
                new[]
                {
                    new[]
                    {
                        "UserEyeTracking", "UserFaceTracking", "FaceTrackingEmulation", "FaceTrackingLimits",
                        "FacialExpressionsDisabled",
                    },
                },
                new string[0]);

            Assert.That(evidence, Is.EqualTo(new[] { "UserFaceTracking" }));
        }

        [Test]
        public void DetectNative_IgnoresLegacy()
        {
            var evidence = JerrysDetection.DetectNative(
                new[] { new[] { "FacialExpressionsDisabled", "EyeTrackingActive", "FaceTrackingLimits" } },
                new[] { "MA_UE_VRCFT", "VF_UE_VRCFT", "VF_EyeRotation", "UserFaceTracking" });

            Assert.That(evidence, Is.Empty);
        }

        [Test]
        public void Detect_IgnoresNativeControllerParameters()
        {
            var evidence = JerrysDetection.Detect(
                new[] { new[] { "UserFaceTracking", "FacialExpressionsDisabled" } },
                new string[0],
                new string[0]);

            Assert.That(evidence, Is.Empty);
        }

        [Test]
        public void Detect_IgnoresPartialMatches()
        {
            var evidence = JerrysDetection.Detect(
                new[] { new[] { "EyeTrackingActive" } },
                new[] { "KxNFTM/EyeTracking" },
                new[] { "EyeRotation" });

            Assert.That(evidence, Is.Empty);
        }
    }
}
