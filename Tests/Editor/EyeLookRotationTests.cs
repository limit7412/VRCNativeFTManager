using NUnit.Framework;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
using NativeFTManager.Domain;
using NativeFTManager.Infra;

namespace NativeFTManager.Tests
{
    public class EyeLookRotationTests
    {
        private const float Tolerance = 0.01f;

        private GameObject _avatar;

        [TearDown]
        public void TearDown()
        {
            if (_avatar != null)
            {
                Object.DestroyImmediate(_avatar);
            }
        }

        private static void AssertSameRotation(Quaternion actual, Quaternion expected)
        {
            Assert.That(Quaternion.Angle(actual, expected), Is.LessThan(Tolerance));
        }

        [Test]
        public void WithAngle_KeepsTheAxisOfTheOriginalRotation()
        {
            // ローカル軸がアバターの向きに揃っていないボーンでも、元の回転と同じ軸で角度だけが変わる
            var axis = new Vector3(0.3f, -0.8f, 0.5f).normalized;
            var look = Quaternion.AngleAxis(8f, axis);

            var result = EyeLookRotation.WithAngle(Quaternion.identity, look, 20f, EyeLookDirection.Up);

            AssertSameRotation(result, Quaternion.AngleAxis(20f, axis));
        }

        [Test]
        public void WithAngle_MeasuresTheAngleFromLookingStraight()
        {
            var straight = Quaternion.Euler(0f, 0f, 30f);
            var look = straight * Quaternion.AngleAxis(8f, Vector3.left);

            var result = EyeLookRotation.WithAngle(straight, look, 15f, EyeLookDirection.Up);

            Assert.That(EyeLookRotation.GetAngle(straight, result), Is.EqualTo(15f).Within(Tolerance));
            AssertSameRotation(result, straight * Quaternion.AngleAxis(15f, Vector3.left));
        }

        // internalな列挙型はpublicなテストの引数に書けないので、値で受けて写す
        [TestCase((int)EyeLookDirection.Up, 0f, 1f)]
        [TestCase((int)EyeLookDirection.Down, 0f, -1f)]
        [TestCase((int)EyeLookDirection.Left, -1f, 0f)]
        [TestCase((int)EyeLookDirection.Right, 1f, 0f)]
        public void WithAngle_NoOriginalRotation_TurnsForwardToTheDirection(
            int directionValue,
            float expectedX,
            float expectedY)
        {
            var direction = (EyeLookDirection)directionValue;

            // 元の回転が正面と同じで軸を読めないときは、Zが前、Yが上のボーンとして回す
            var result = EyeLookRotation.WithAngle(Quaternion.identity, Quaternion.identity, 10f, direction);

            var forward = result * Vector3.forward;
            Assert.That(Quaternion.Angle(Quaternion.identity, result), Is.EqualTo(10f).Within(Tolerance));
            Assert.That(Mathf.Sign(forward.x) * Mathf.Abs(expectedX), Is.EqualTo(expectedX));
            Assert.That(Mathf.Sign(forward.y) * Mathf.Abs(expectedY), Is.EqualTo(expectedY));
            Assert.That(Mathf.Abs(expectedX) > 0f ? forward.y : forward.x, Is.EqualTo(0f).Within(Tolerance));
        }

        [Test]
        public void WithAngle_UnsetRotations_AreReadAsNoRotation()
        {
            // SDKの未設定の回転は全成分が0で、そのまま掛けると壊れた回転になる
            var unset = new Quaternion(0f, 0f, 0f, 0f);

            var result = EyeLookRotation.WithAngle(unset, unset, 10f, EyeLookDirection.Right);

            AssertSameRotation(result, Quaternion.AngleAxis(10f, Vector3.up));
        }

        [Test]
        public void WithAngle_ZeroDegrees_ReturnsLookingStraight()
        {
            var straight = Quaternion.Euler(5f, 0f, 0f);
            var look = straight * Quaternion.AngleAxis(12f, Vector3.up);

            AssertSameRotation(EyeLookRotation.WithAngle(straight, look, 0f, EyeLookDirection.Right), straight);
        }

        private VRCAvatarDescriptor CreateDescriptor(bool enableEyeLook)
        {
            _avatar = new GameObject("Avatar");
            var descriptor = _avatar.AddComponent<VRCAvatarDescriptor>();
            descriptor.enableEyeLook = enableEyeLook;

            var settings = descriptor.customEyeLookSettings;
            settings.eyesLookingStraight = Rotations(Quaternion.identity, Quaternion.identity);
            settings.eyesLookingUp = Rotations(Quaternion.AngleAxis(8f, Vector3.left), Quaternion.AngleAxis(6f, Vector3.left));
            settings.eyesLookingDown = Rotations(Quaternion.AngleAxis(8f, Vector3.right), Quaternion.AngleAxis(8f, Vector3.right));
            settings.eyesLookingLeft = Rotations(Quaternion.AngleAxis(12f, Vector3.down), Quaternion.AngleAxis(12f, Vector3.down));
            settings.eyesLookingRight = Rotations(Quaternion.AngleAxis(12f, Vector3.up), Quaternion.AngleAxis(12f, Vector3.up));
            descriptor.customEyeLookSettings = settings;
            return descriptor;
        }

        private static VRCAvatarDescriptor.CustomEyeLookSettings.EyeRotations Rotations(Quaternion left, Quaternion right)
        {
            return new VRCAvatarDescriptor.CustomEyeLookSettings.EyeRotations { left = left, right = right };
        }

        [Test]
        public void GetEyeLookAngles_ReadsTheLargerEyeOfEachDirection()
        {
            var descriptor = CreateDescriptor(true);

            var angles = FaceTrackingDescriptorAccess.GetEyeLookAngles(descriptor);

            Assert.That(angles, Is.EqualTo(new[] { 8f, 8f, 12f, 12f }).Within(Tolerance));
        }

        [Test]
        public void GetStoredEyeLookAngles_EyeLookDisabled_StillReadsTheRotations()
        {
            // Eye Lookはビルド中の補正で有効になることがある。上書きの初期値を0°にしないよう、無効でも読む
            var descriptor = CreateDescriptor(false);

            Assert.That(FaceTrackingDescriptorAccess.GetEyeLookAngles(descriptor), Is.Null);
            Assert.That(
                FaceTrackingDescriptorAccess.GetStoredEyeLookAngles(descriptor),
                Is.EqualTo(new[] { 8f, 8f, 12f, 12f }).Within(Tolerance));
        }

        [Test]
        public void WriteEyeLookAngles_ReplacesTheAnglesOfBothEyes()
        {
            var descriptor = CreateDescriptor(true);

            FaceTrackingDescriptorAccess.WriteEyeLookAngles(descriptor, new[] { 12f, 10f, 18f, 20f });

            var settings = descriptor.customEyeLookSettings;
            Assert.That(
                FaceTrackingDescriptorAccess.GetEyeLookAngles(descriptor),
                Is.EqualTo(new[] { 12f, 10f, 18f, 20f }).Within(Tolerance));
            // 左右の目で角度が違っていても、同じ角度に揃える
            AssertSameRotation(settings.eyesLookingUp.left, Quaternion.AngleAxis(12f, Vector3.left));
            AssertSameRotation(settings.eyesLookingUp.right, Quaternion.AngleAxis(12f, Vector3.left));
            AssertSameRotation(settings.eyesLookingRight.left, Quaternion.AngleAxis(20f, Vector3.up));
            // 正面の回転は変えない
            AssertSameRotation(settings.eyesLookingStraight.left, Quaternion.identity);
        }

        [Test]
        public void GetEyeLookPose_WithoutOverride_ReturnsTheDescriptorRotations()
        {
            var descriptor = CreateDescriptor(true);

            FaceTrackingDescriptorAccess.GetEyeLookPose(
                descriptor, EyeLookDirection.Up, null, out var left, out var right);

            AssertSameRotation(left, Quaternion.AngleAxis(8f, Vector3.left));
            AssertSameRotation(right, Quaternion.AngleAxis(6f, Vector3.left));
        }

        [Test]
        public void GetEyeLookPose_WithOverride_DoesNotChangeTheDescriptor()
        {
            var descriptor = CreateDescriptor(true);

            FaceTrackingDescriptorAccess.GetEyeLookPose(
                descriptor, EyeLookDirection.Left, 18f, out var left, out var right);

            AssertSameRotation(left, Quaternion.AngleAxis(18f, Vector3.down));
            AssertSameRotation(right, Quaternion.AngleAxis(18f, Vector3.down));
            Assert.That(
                FaceTrackingDescriptorAccess.GetEyeLookAngles(descriptor),
                Is.EqualTo(new[] { 8f, 8f, 12f, 12f }).Within(Tolerance));
        }
    }
}
