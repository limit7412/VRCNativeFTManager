using System.Collections.Generic;

namespace NativeFTManager.Domain
{
    /// <summary>
    /// ARKit名のシェイプを左右のどちら側に出すか。メッシュのローカルX &lt; 0 がアバターの左
    /// </summary>
    internal enum ConversionSide
    {
        Both,
        LeftOnly,
        RightOnly,
    }

    /// <summary>
    /// ARKit名のシェイプを唇の境界線のどちら側に出すか
    /// </summary>
    internal enum ConversionLipMask
    {
        All,
        Upper,
        Lower,
    }

    /// <summary>
    /// ARKit名のシェイプ1つから書き足すUE名のシェイプ1つ。名前と、元の変形から切り出す範囲（左右・上下）を持つ
    /// </summary>
    internal sealed class ConversionOutput
    {
        public ConversionOutput(
            string name,
            ConversionSide side = ConversionSide.Both,
            ConversionLipMask lipMask = ConversionLipMask.All)
        {
            Name = name;
            Side = side;
            LipMask = lipMask;
        }

        public string Name { get; }

        public ConversionSide Side { get; }

        public ConversionLipMask LipMask { get; }
    }

    /// <summary>
    /// 「ARKitをUEに変換」で、ARKit名のシェイプからどのUE名のシェイプを書き足すかの表（仕様書5.1）
    ///
    /// Kx VRC ARKit BlendShape Generatorの出力名をUEにしたときの、元からあるARKit名のシェイプの変換と同じ内容を本製品の中に持つ。
    /// booth版はGeneratorを同梱しないので、Generatorが無いプロジェクトでも変換できるようにするためである。
    ///
    /// ほとんどのARKit名は先頭を大文字にするとUE名になる。そうならないものだけを個別に持つ。
    /// ARKitの1シェイプがUEでは左右や上下に分かれているものは、変形を分けて複数のUE名へ出す。
    /// 統合名（BrowDownLeft、MouthSmileLeft）はUEが複数の基底キーをまとめた名前として定めており、ARKitの形がそのまま対応する
    /// </summary>
    internal static class UnifiedExpressionsConversionTable
    {
        /// <summary>
        /// 左右分割の中央付近で、変形を徐々に切り替える幅の半分（メッシュのローカル座標）。Generatorの既定値と同じ
        /// </summary>
        public const float BlendWidth = 0.02f;

        /// <summary>
        /// 変換の対象にするARKit名。並びが書き足す順になる
        /// </summary>
        public static readonly string[] ArkitNames =
        {
            // 目
            "eyeBlinkLeft", "eyeBlinkRight",
            "eyeSquintLeft", "eyeSquintRight",
            "eyeWideLeft", "eyeWideRight",

            // 視線
            "eyeLookUpLeft", "eyeLookUpRight",
            "eyeLookDownLeft", "eyeLookDownRight",
            "eyeLookInLeft", "eyeLookInRight",
            "eyeLookOutLeft", "eyeLookOutRight",

            // 眉
            "browDownLeft", "browDownRight",
            "browInnerUp",
            "browOuterUpLeft", "browOuterUpRight",

            // 口
            "jawOpen", "jawForward", "jawLeft", "jawRight",
            "mouthFunnel", "mouthPucker",
            "mouthSmileLeft", "mouthSmileRight",
            "mouthFrownLeft", "mouthFrownRight",
            "mouthLeft", "mouthRight",
            "mouthUpperUpLeft", "mouthUpperUpRight",
            "mouthLowerDownLeft", "mouthLowerDownRight",
            "mouthClose",
            "mouthShrugUpper", "mouthShrugLower",
            "mouthPress",
            "mouthStretchLeft", "mouthStretchRight",
            "mouthDimpleLeft", "mouthDimpleRight",
            "mouthRollUpper", "mouthRollLower",

            // 頬
            "cheekPuff",
            "cheekSquintLeft", "cheekSquintRight",

            // 鼻
            "noseSneerLeft", "noseSneerRight",

            // 舌
            "tongueOut",
        };

        /// <summary>
        /// 先頭を大文字にするだけでは対応しないARKit名の、UEでの出力先
        /// </summary>
        private static readonly Dictionary<string, ConversionOutput[]> Overrides =
            new Dictionary<string, ConversionOutput[]>
            {
                // 1対1だが単語が違う
                { "eyeBlinkLeft", new[] { new ConversionOutput("EyeClosedLeft") } },
                { "eyeBlinkRight", new[] { new ConversionOutput("EyeClosedRight") } },
                { "mouthClose", new[] { new ConversionOutput("MouthClosed") } },
                { "mouthShrugUpper", new[] { new ConversionOutput("MouthRaiserUpper") } },
                { "mouthShrugLower", new[] { new ConversionOutput("MouthRaiserLower") } },
                { "mouthRollUpper", new[] { new ConversionOutput("LipSuckUpper") } },
                { "mouthRollLower", new[] { new ConversionOutput("LipSuckLower") } },
                { "mouthPucker", new[] { new ConversionOutput("LipPucker") } },

                // 左右に分ける
                {
                    "browInnerUp", new[]
                    {
                        new ConversionOutput("BrowInnerUpLeft", ConversionSide.LeftOnly),
                        new ConversionOutput("BrowInnerUpRight", ConversionSide.RightOnly),
                    }
                },
                {
                    "cheekPuff", new[]
                    {
                        new ConversionOutput("CheekPuffLeft", ConversionSide.LeftOnly),
                        new ConversionOutput("CheekPuffRight", ConversionSide.RightOnly),
                    }
                },
                {
                    "mouthPress", new[]
                    {
                        new ConversionOutput("MouthPressLeft", ConversionSide.LeftOnly),
                        new ConversionOutput("MouthPressRight", ConversionSide.RightOnly),
                    }
                },

                // 上下に分ける
                {
                    "mouthFunnel", new[]
                    {
                        new ConversionOutput("LipFunnelUpper", ConversionSide.Both, ConversionLipMask.Upper),
                        new ConversionOutput("LipFunnelLower", ConversionSide.Both, ConversionLipMask.Lower),
                    }
                },
                {
                    "mouthLeft", new[]
                    {
                        new ConversionOutput("MouthUpperLeft", ConversionSide.Both, ConversionLipMask.Upper),
                        new ConversionOutput("MouthLowerLeft", ConversionSide.Both, ConversionLipMask.Lower),
                    }
                },
                {
                    "mouthRight", new[]
                    {
                        new ConversionOutput("MouthUpperRight", ConversionSide.Both, ConversionLipMask.Upper),
                        new ConversionOutput("MouthLowerRight", ConversionSide.Both, ConversionLipMask.Lower),
                    }
                },
            };

        /// <summary>
        /// ARKit名から書き足すUE名のシェイプを返す。対象外の名前なら空
        /// </summary>
        public static IReadOnlyList<ConversionOutput> Resolve(string arkitName)
        {
            if (string.IsNullOrEmpty(arkitName) || System.Array.IndexOf(ArkitNames, arkitName) < 0)
            {
                return System.Array.Empty<ConversionOutput>();
            }

            if (Overrides.TryGetValue(arkitName, out var outputs))
            {
                return outputs;
            }

            return new[] { new ConversionOutput(char.ToUpperInvariant(arkitName[0]) + arkitName.Substring(1)) };
        }

        /// <summary>
        /// 左右分割で、頂点のX座標に掛ける係数。中央の±<see cref="BlendWidth"/>のあいだは0から1へ線形に変わる
        /// </summary>
        public static float SideMultiplier(float vertexX, ConversionSide side)
        {
            const float width = BlendWidth;
            switch (side)
            {
                case ConversionSide.LeftOnly:
                    if (vertexX > width)
                    {
                        return 0f;
                    }

                    return vertexX > -width ? (width - vertexX) / (width * 2f) : 1f;
                case ConversionSide.RightOnly:
                    if (vertexX < -width)
                    {
                        return 0f;
                    }

                    return vertexX < width ? (vertexX + width) / (width * 2f) : 1f;
                default:
                    return 1f;
            }
        }

        /// <summary>
        /// 上下分割で、頂点の下唇側の割合（0〜1）に掛ける係数。
        /// 唇の境界線が見つからないメッシュ（lowerRatioがnull）では、上下どちらにも半分の強度で出す。
        /// 上下の両方が同時に動けば元の形に戻る
        /// </summary>
        public static float LipMultiplier(float? lowerRatio, ConversionLipMask lipMask)
        {
            switch (lipMask)
            {
                case ConversionLipMask.Upper:
                    return lowerRatio.HasValue ? 1f - lowerRatio.Value : 0.5f;
                case ConversionLipMask.Lower:
                    return lowerRatio ?? 0.5f;
                default:
                    return 1f;
            }
        }
    }
}
