using System.Linq;
using NUnit.Framework;
using NativeFTManager.Domain;

namespace NativeFTManager.Tests
{
    public class EyeLookRangeTests
    {
        private static EyeLookRangeSettings Range(bool enabled, float up, float down, float left, float right)
        {
            return new EyeLookRangeSettings { enabled = enabled, up = up, down = down, left = left, right = right };
        }

        [Test]
        public void PlanOverride_NotRequested_DoesNothingEvenWhenEyeLookIsEnabled()
        {
            Assert.That(EyeLookRange.PlanOverride(false, true), Is.EqualTo(EyeLookRangeOverridePlan.NotRequested));
            Assert.That(EyeLookRange.PlanOverride(false, false), Is.EqualTo(EyeLookRangeOverridePlan.NotRequested));
        }

        [Test]
        public void PlanOverride_RequestedWithEyeLookEnabled_Applies()
        {
            Assert.That(EyeLookRange.PlanOverride(true, true), Is.EqualTo(EyeLookRangeOverridePlan.Apply));
        }

        [Test]
        public void PlanOverride_RequestedWithEyeLookDisabled_IsSkipped()
        {
            Assert.That(EyeLookRange.PlanOverride(true, false), Is.EqualTo(EyeLookRangeOverridePlan.EyeLookDisabled));
        }

        [Test]
        public void ClampDegrees_KeepsValuesInRange()
        {
            Assert.That(EyeLookRangeSettings.ClampDegrees(0f), Is.EqualTo(0f));
            Assert.That(EyeLookRangeSettings.ClampDegrees(18f), Is.EqualTo(18f));
            Assert.That(EyeLookRangeSettings.ClampDegrees(EyeLookRangeSettings.MaxDegrees), Is.EqualTo(90f));
        }

        [Test]
        public void ClampDegrees_RoundsValuesOutOfRange()
        {
            Assert.That(EyeLookRangeSettings.ClampDegrees(-1f), Is.EqualTo(0f));
            Assert.That(EyeLookRangeSettings.ClampDegrees(120f), Is.EqualTo(90f));
            Assert.That(EyeLookRangeSettings.ClampDegrees(float.NaN), Is.EqualTo(0f));
        }

        [Test]
        public void Settings_Clamp_RoundsEveryDirection()
        {
            var range = Range(true, -5f, 100f, 12f, float.NaN);

            range.Clamp();

            Assert.That(range.ToArray(), Is.EqualTo(new[] { 0f, 90f, 12f, 0f }));
        }

        [Test]
        public void Settings_Default_DoesNotOverride()
        {
            // 追加前に保存したコンポーネントは初期化子の値で読まれる。更新しただけで視線の動きを変えない
            Assert.That(new EyeLookRangeSettings().enabled, Is.False);
        }

        [Test]
        public void GetEffectiveAngles_OverrideDisabled_UsesDescriptorAngles()
        {
            var descriptor = new[] { 8f, 8f, 12f, 12f };

            Assert.That(
                EyeLookRange.GetEffectiveAngles(descriptor, Range(false, 1f, 1f, 1f, 1f)),
                Is.EqualTo(descriptor));
            Assert.That(EyeLookRange.GetEffectiveAngles(descriptor, null), Is.EqualTo(descriptor));
        }

        [Test]
        public void GetEffectiveAngles_OverrideEnabled_UsesClampedOverrideAngles()
        {
            var descriptor = new[] { 8f, 8f, 12f, 12f };

            Assert.That(
                EyeLookRange.GetEffectiveAngles(descriptor, Range(true, 3f, 10f, 18f, 120f)),
                Is.EqualTo(new[] { 3f, 10f, 18f, 90f }));
        }

        [Test]
        public void GetEffectiveAngles_EyeLookDisabled_StaysNullEvenWhenOverriding()
        {
            // Eye Lookが無効なら上書きも書き込まれないので、W-07の判定もしない
            Assert.That(EyeLookRange.GetEffectiveAngles(null, Range(true, 3f, 3f, 3f, 3f)), Is.Null);
        }

        [Test]
        public void Evaluate_NarrowOverride_WarnsW07WithTheOverridingAngle()
        {
            var facts = new AvatarFacts
            {
                SetUseAllTrackingKeys = true,
                EyeLookAngles = EyeLookRange.GetEffectiveAngles(
                    new[] { 12f, 12f, 18f, 18f },
                    Range(true, 3f, 12f, 18f, 18f)),
            };

            var diagnostic = AvatarDiagnostics.Evaluate(facts)
                .Single(d => d.Code == DiagnosticCodes.EyeLookTooNarrow);
            Assert.That(diagnostic.Args, Is.EqualTo(new object[] { "3" }));
        }

        [Test]
        public void Evaluate_WideOverrideOnNarrowDescriptor_DoesNotWarnW07()
        {
            var facts = new AvatarFacts
            {
                SetUseAllTrackingKeys = true,
                EyeLookAngles = EyeLookRange.GetEffectiveAngles(
                    new[] { 3f, 3f, 3f, 3f },
                    Range(true, 12f, 12f, 18f, 18f)),
            };

            Assert.That(
                AvatarDiagnostics.Evaluate(facts).Select(d => d.Code),
                Has.None.EqualTo(DiagnosticCodes.EyeLookTooNarrow));
        }

        // internalな列挙型はpublicなテストの引数に書けないので、値で受けて写す
        [TestCase(true, true, (int)EyeGazeMode.BoneRotation, (int)EyeLookPreviewAvailability.Available)]
        [TestCase(true, true, (int)EyeGazeMode.Both, (int)EyeLookPreviewAvailability.Available)]
        [TestCase(true, true, (int)EyeGazeMode.FaceTracking, (int)EyeLookPreviewAvailability.FaceTrackingGaze)]
        [TestCase(false, true, (int)EyeGazeMode.BoneRotation, (int)EyeLookPreviewAvailability.EyeLookDisabled)]
        [TestCase(true, false, (int)EyeGazeMode.BoneRotation, (int)EyeLookPreviewAvailability.NoEyeBones)]
        public void GetPreviewAvailability_FollowsWhetherEyeBonesRotate(bool enabled, bool bones, int gaze, int expected)
        {
            var settings = new EyeLookSettings { Enabled = enabled, HasEyeBones = bones, GazeMode = (EyeGazeMode)gaze };

            Assert.That(
                EyeLookRange.GetPreviewAvailability(settings),
                Is.EqualTo((EyeLookPreviewAvailability)expected));
        }

        [Test]
        public void GetPreviewAvailability_NoDescriptor_IsUnavailable()
        {
            Assert.That(
                EyeLookRange.GetPreviewAvailability(null),
                Is.EqualTo(EyeLookPreviewAvailability.NoDescriptor));
        }
    }
}
