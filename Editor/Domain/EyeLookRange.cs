using System.Collections.Generic;
using System.Linq;

namespace NativeFTManager.Domain
{
    /// <summary>
    /// Eye Lookの視線の向き。並びは角度の一覧（上、下、左、右）の添字に一致させる。
    /// 左右はアバター自身から見た向きで、DescriptorのLooking LeftとLooking Rightに対応する
    /// </summary>
    internal enum EyeLookDirection
    {
        Up = 0,
        Down = 1,
        Left = 2,
        Right = 3,
    }

    /// <summary>
    /// 目の可動域の上書きを、ビルドで行うかの判定結果
    /// </summary>
    internal enum EyeLookRangeOverridePlan
    {
        /// <summary>上書きが無効で、何もしない</summary>
        NotRequested,

        /// <summary>上書きは有効だが、Eye Lookが無効なので書き込まない（I-08）</summary>
        EyeLookDisabled,

        /// <summary>指定した角度を書き込む</summary>
        Apply,
    }

    /// <summary>
    /// 目の可動域をプレビューできるか
    /// </summary>
    internal enum EyeLookPreviewAvailability
    {
        Available,

        /// <summary>Descriptorが無い</summary>
        NoDescriptor,

        /// <summary>Eye Lookが無効で、視線が動かない</summary>
        EyeLookDisabled,

        /// <summary>目のボーンが割り当てられていない</summary>
        NoEyeBones,

        /// <summary>Eye Gaze ModeがFace Trackingで、視線はシェイプキーで動き、目のボーンは回らない</summary>
        FaceTrackingGaze,
    }

    /// <summary>
    /// DescriptorのEye Lookの回転幅（目の可動域）の判定（仕様書5.7、W-07）と、その上書き
    ///
    /// 回転幅が狭いと、視線が動いていても見た目にはほとんど動かない。
    /// 2026-10-20の目線不具合（回転幅が約±3°）で確認している
    /// </summary>
    internal static class EyeLookRange
    {
        /// <summary>これ未満の方向があれば警告する（度）</summary>
        public const float MinimumDegrees = 5f;

        /// <summary>
        /// 上下左右の回転角（度）のうち、1つでも下限を下回るか
        /// </summary>
        public static bool IsTooNarrow(IEnumerable<float> directionDegrees)
        {
            var angles = directionDegrees?.ToArray();
            if (angles == null || angles.Length == 0)
            {
                return false;
            }

            return angles.Any(angle => angle < MinimumDegrees);
        }

        /// <summary>
        /// ビルドで可動域を上書きするか。
        /// Eye Lookが無効なら視線は動かないので、可動域の上書きのためだけにEye Lookを有効にはしない
        /// </summary>
        /// <param name="requested">コンポーネントで上書きが有効か</param>
        /// <param name="eyeLookEnabled">Eye Gaze Modeなどの補正（I-07）を終えた時点で、Eye Lookが有効か</param>
        public static EyeLookRangeOverridePlan PlanOverride(bool requested, bool eyeLookEnabled)
        {
            if (!requested)
            {
                return EyeLookRangeOverridePlan.NotRequested;
            }

            return eyeLookEnabled ? EyeLookRangeOverridePlan.Apply : EyeLookRangeOverridePlan.EyeLookDisabled;
        }

        /// <summary>
        /// 警告（W-07）の判定に使う回転角。上書きが有効なら、Descriptorの値の代わりに指定した角度を使う。
        /// Eye Lookが無効でDescriptorの値が無いときは、上書きも書き込まれないのでnullのままにする
        /// </summary>
        public static IReadOnlyList<float> GetEffectiveAngles(
            IReadOnlyList<float> descriptorAngles,
            EyeLookRangeSettings range)
        {
            if (descriptorAngles == null || range == null || !range.enabled)
            {
                return descriptorAngles;
            }

            return ClampAll(range.ToArray());
        }

        /// <summary>角度の一覧を、書き込める範囲（0〜90°）に丸める</summary>
        public static IReadOnlyList<float> ClampAll(IEnumerable<float> degrees)
        {
            return degrees.Select(EyeLookRangeSettings.ClampDegrees).ToArray();
        }

        /// <summary>
        /// 目のボーンを回した姿勢をプレビューできるか。
        /// 実機で目のボーンが回らない設定では、プレビューの姿勢と実機の見た目が一致しないので使わせない
        /// </summary>
        public static EyeLookPreviewAvailability GetPreviewAvailability(EyeLookSettings settings)
        {
            if (settings == null)
            {
                return EyeLookPreviewAvailability.NoDescriptor;
            }

            if (!settings.Enabled)
            {
                return EyeLookPreviewAvailability.EyeLookDisabled;
            }

            if (!settings.HasEyeBones)
            {
                return EyeLookPreviewAvailability.NoEyeBones;
            }

            return settings.GazeMode == EyeGazeMode.FaceTracking
                ? EyeLookPreviewAvailability.FaceTrackingGaze
                : EyeLookPreviewAvailability.Available;
        }
    }
}
