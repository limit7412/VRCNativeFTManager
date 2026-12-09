using System;
using UnityEngine;

namespace NativeFTManager
{
    /// <summary>
    /// 目の可動域の上書き
    ///
    /// DescriptorのEye Lookにある視線の4方向（Looking Up / Down / Left / Right）の回転角を、
    /// ビルド用の複製にだけ書き込む。シーンのDescriptorは変えない。
    /// 既定は無効で、追加前に保存したコンポーネントの挙動を変えない
    /// </summary>
    [Serializable]
    public class EyeLookRangeSettings
    {
        /// <summary>角度の上限（度）</summary>
        public const float MaxDegrees = 90f;

        [Tooltip("Write the four angles below to Eye Look on the Avatar Descriptor at build time")]
        public bool enabled;

        // 4つの角度へDescriptorの値を読み込んだことがあるか。
        // 初めて有効にしたときにだけ読み込み、その後に利用者が入れた値を上書きしない
        [HideInInspector]
        public bool initialized;

        [Tooltip("Rotation angle of Looking Up in degrees, shared by both eyes")]
        [Range(0f, MaxDegrees)]
        public float up;

        [Tooltip("Rotation angle of Looking Down in degrees, shared by both eyes")]
        [Range(0f, MaxDegrees)]
        public float down;

        [Tooltip("Rotation angle of Looking Left in degrees, shared by both eyes")]
        [Range(0f, MaxDegrees)]
        public float left;

        [Tooltip("Rotation angle of Looking Right in degrees, shared by both eyes")]
        [Range(0f, MaxDegrees)]
        public float right;

        /// <summary>上、下、左、右の順に並べた角度（度）</summary>
        public float[] ToArray()
        {
            return new[] { up, down, left, right };
        }

        /// <summary>範囲外の角度を0〜MaxDegreesに丸める</summary>
        public void Clamp()
        {
            up = ClampDegrees(up);
            down = ClampDegrees(down);
            left = ClampDegrees(left);
            right = ClampDegrees(right);
        }

        /// <summary>角度を0〜MaxDegreesに丸める。数でない値は0にする</summary>
        public static float ClampDegrees(float degrees)
        {
            if (float.IsNaN(degrees))
            {
                return 0f;
            }

            return Mathf.Clamp(degrees, 0f, MaxDegrees);
        }
    }
}
