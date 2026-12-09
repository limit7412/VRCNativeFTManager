using UnityEngine;
using NativeFTManager.Domain;

namespace NativeFTManager.Infra
{
    /// <summary>
    /// Eye Lookの回転（目のボーンのローカル回転）の、角度の読み取りと置き換え
    ///
    /// 角度は、正面を向いた回転（Looking Straight）からの回転角として扱う。
    /// Looking Straightが無回転のアバターでは、回転そのものの角度と一致する
    /// </summary>
    internal static class EyeLookRotation
    {
        /// <summary>これ未満の回転角は無回転とみなし、軸を読まない（度）</summary>
        private const float AxisEpsilonDegrees = 0.01f;

        /// <summary>
        /// 正面からの回転角（度）
        /// </summary>
        public static float GetAngle(Quaternion straight, Quaternion look)
        {
            return Quaternion.Angle(Sanitize(straight), Sanitize(look));
        }

        /// <summary>
        /// 回転の軸を保ったまま、正面からの回転角だけを指定の角度にした回転を返す。
        ///
        /// 目のボーンのローカル軸の向きはアバターによって異なるので、軸は元の回転から読む。
        /// 元の回転が正面と同じで軸を決められないときに限り、ボーンの軸がアバターの向きに揃っているものとして
        /// 上下はX軸、左右はY軸で回転を作る
        /// </summary>
        public static Quaternion WithAngle(Quaternion straight, Quaternion look, float degrees, EyeLookDirection direction)
        {
            straight = Sanitize(straight);
            var delta = Quaternion.Inverse(straight) * Sanitize(look);
            delta.ToAngleAxis(out float angle, out var axis);

            // ToAngleAxisは0〜360°で返す。180°を超える回転は、逆向きの軸で短い側の回転として読む
            if (angle > 180f)
            {
                angle = 360f - angle;
                axis = -axis;
            }

            if (angle < AxisEpsilonDegrees || float.IsNaN(axis.x) || axis.sqrMagnitude < 0.5f)
            {
                axis = GetDefaultAxis(direction);
            }

            return straight * Quaternion.AngleAxis(degrees, axis.normalized);
        }

        /// <summary>
        /// ボーンの軸がアバターの向き（Zが前、Yが上）に揃っているときに、その向きへ視線を回す軸。
        /// Unityの回転は左手系で、X軸の正の回転は前を下へ、Y軸の正の回転は前を右へ向ける
        /// </summary>
        public static Vector3 GetDefaultAxis(EyeLookDirection direction)
        {
            switch (direction)
            {
                case EyeLookDirection.Up:
                    return Vector3.left;
                case EyeLookDirection.Down:
                    return Vector3.right;
                case EyeLookDirection.Left:
                    return Vector3.down;
                default:
                    return Vector3.up;
            }
        }

        /// <summary>
        /// 未設定の回転（全成分が0）を無回転として読む
        /// </summary>
        public static Quaternion Sanitize(Quaternion rotation)
        {
            float sqrMagnitude = rotation.x * rotation.x + rotation.y * rotation.y
                                 + rotation.z * rotation.z + rotation.w * rotation.w;
            if (float.IsNaN(sqrMagnitude) || sqrMagnitude < 1e-6f)
            {
                return Quaternion.identity;
            }

            return rotation.normalized;
        }
    }
}
