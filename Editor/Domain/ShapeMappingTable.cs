using System;
using System.Collections.Generic;

namespace NativeFTManager.Domain
{
    /// <summary>
    /// UEキーと、メッシュのシェイプ名の対応表（仕様書5.1）
    ///
    /// Descriptorに1つもSetが無いとき、メッシュに元からあるUE名・ARKit名のシェイプをキーへ割り当てるのに使う。
    /// Kx VRC ARKit BlendShape GeneratorがSetを書くときの対応表と同じ内容を本製品の中に持つ。
    /// booth版はGeneratorを同梱しないので、Generatorが無いプロジェクトでもSetを作れるようにするためである。
    ///
    /// キーごとの候補は、先頭がキー名、続いて優先順位順の別名になる。
    /// 別名はSDKの自動入力が持つ候補のうち、UE名とARKit名に当たるものに絞っている。
    /// UEで左右や上下に分かれるがARKitでは1つのシェイプのもの（mouthFunnelなど）は、分かれたキーのそれぞれへ同じ名前を割り当てる。
    /// 統合名（BrowDownLeft、MouthSmileLeft）も同様に、まとめられている基底キーの全部へ割り当てる
    /// </summary>
    internal static class ShapeMappingTable
    {
        /// <summary>
        /// キー名以外の候補。ここに無いキーはキー名だけを候補にする
        /// </summary>
        private static readonly Dictionary<string, string[]> Aliases = new Dictionary<string, string[]>
        {
            // 視線
            { "EyeLookOutRight", new[] { "eyeLookOutRight" } },
            { "EyeLookInRight", new[] { "eyeLookInRight" } },
            { "EyeLookUpRight", new[] { "eyeLookUpRight" } },
            { "EyeLookDownRight", new[] { "eyeLookDownRight" } },
            { "EyeLookOutLeft", new[] { "eyeLookOutLeft" } },
            { "EyeLookInLeft", new[] { "eyeLookInLeft" } },
            { "EyeLookUpLeft", new[] { "eyeLookUpLeft" } },
            { "EyeLookDownLeft", new[] { "eyeLookDownLeft" } },

            // 目
            { "EyeClosedRight", new[] { "eyeBlinkRight" } },
            { "EyeClosedLeft", new[] { "eyeBlinkLeft" } },
            { "EyeSquintRight", new[] { "eyeSquintRight" } },
            { "EyeSquintLeft", new[] { "eyeSquintLeft" } },
            { "EyeWideRight", new[] { "eyeWideRight" } },
            { "EyeWideLeft", new[] { "eyeWideLeft" } },

            // 眉。BrowPinchとBrowLowererは統合名BrowDownにまとめられている
            { "BrowPinchRight", new[] { "BrowDownRight", "browDownRight" } },
            { "BrowPinchLeft", new[] { "BrowDownLeft", "browDownLeft" } },
            { "BrowLowererRight", new[] { "BrowDownRight", "browDownRight" } },
            { "BrowLowererLeft", new[] { "BrowDownLeft", "browDownLeft" } },
            { "BrowInnerUpRight", new[] { "browInnerUp" } },
            { "BrowInnerUpLeft", new[] { "browInnerUp" } },
            { "BrowOuterUpRight", new[] { "browOuterUpRight" } },
            { "BrowOuterUpLeft", new[] { "browOuterUpLeft" } },

            // 頬
            { "CheekSquintRight", new[] { "cheekSquintRight" } },
            { "CheekSquintLeft", new[] { "cheekSquintLeft" } },
            { "CheekPuffRight", new[] { "cheekPuff" } },
            { "CheekPuffLeft", new[] { "cheekPuff" } },

            // 顎
            { "JawOpen", new[] { "jawOpen" } },
            { "JawRight", new[] { "jawRight" } },
            { "JawLeft", new[] { "jawLeft" } },
            { "JawForward", new[] { "jawForward" } },
            { "MouthClosed", new[] { "mouthClose" } },

            // 唇。ARKitは左右に分けないので、左右のキーへ同じ名前を割り当てる
            { "LipSuckUpperRight", new[] { "LipSuckUpper", "mouthRollUpper" } },
            { "LipSuckUpperLeft", new[] { "LipSuckUpper", "mouthRollUpper" } },
            { "LipSuckLowerRight", new[] { "LipSuckLower", "mouthRollLower" } },
            { "LipSuckLowerLeft", new[] { "LipSuckLower", "mouthRollLower" } },
            { "LipFunnelUpperRight", new[] { "LipFunnelUpper", "mouthFunnel" } },
            { "LipFunnelUpperLeft", new[] { "LipFunnelUpper", "mouthFunnel" } },
            { "LipFunnelLowerRight", new[] { "LipFunnelLower", "mouthFunnel" } },
            { "LipFunnelLowerLeft", new[] { "LipFunnelLower", "mouthFunnel" } },
            { "LipPuckerUpperRight", new[] { "LipPucker", "mouthPucker" } },
            { "LipPuckerUpperLeft", new[] { "LipPucker", "mouthPucker" } },
            { "LipPuckerLowerRight", new[] { "LipPucker", "mouthPucker" } },
            { "LipPuckerLowerLeft", new[] { "LipPucker", "mouthPucker" } },

            // 口
            { "MouthUpperUpRight", new[] { "mouthUpperUpRight" } },
            { "MouthUpperUpLeft", new[] { "mouthUpperUpLeft" } },
            { "NoseSneerRight", new[] { "noseSneerRight" } },
            { "NoseSneerLeft", new[] { "noseSneerLeft" } },
            { "MouthLowerDownRight", new[] { "mouthLowerDownRight" } },
            { "MouthLowerDownLeft", new[] { "mouthLowerDownLeft" } },
            // ARKitのmouthLeft/Rightは上下に分かれていないので、上下のキーへ同じ名前を割り当てる
            { "MouthUpperRight", new[] { "mouthRight" } },
            { "MouthUpperLeft", new[] { "mouthLeft" } },
            { "MouthLowerRight", new[] { "mouthRight" } },
            { "MouthLowerLeft", new[] { "mouthLeft" } },
            // MouthCornerPullとMouthCornerSlantは統合名MouthSmileにまとめられている
            { "MouthCornerPullRight", new[] { "MouthSmileRight", "mouthSmileRight" } },
            { "MouthCornerPullLeft", new[] { "MouthSmileLeft", "mouthSmileLeft" } },
            { "MouthCornerSlantRight", new[] { "MouthSmileRight", "mouthSmileRight" } },
            { "MouthCornerSlantLeft", new[] { "MouthSmileLeft", "mouthSmileLeft" } },
            { "MouthFrownRight", new[] { "mouthFrownRight" } },
            { "MouthFrownLeft", new[] { "mouthFrownLeft" } },
            { "MouthStretchRight", new[] { "mouthStretchRight" } },
            { "MouthStretchLeft", new[] { "mouthStretchLeft" } },
            { "MouthDimpleRight", new[] { "mouthDimpleRight" } },
            { "MouthDimpleLeft", new[] { "mouthDimpleLeft" } },
            { "MouthRaiserUpper", new[] { "mouthShrugUpper" } },
            { "MouthRaiserLower", new[] { "mouthShrugLower" } },
            { "MouthPressRight", new[] { "mouthPress" } },
            { "MouthPressLeft", new[] { "mouthPress" } },

            // 舌
            { "TongueOut", new[] { "tongueOut" } },
        };

        /// <summary>
        /// キーの番号順の候補。先頭がキー名
        /// </summary>
        private static readonly string[][] Candidates = BuildCandidates();

        /// <summary>
        /// キーの候補（先頭がキー名、以降が優先順位順の別名）。知らないキー名なら空
        /// </summary>
        public static IReadOnlyList<string> GetCandidates(string keyName)
        {
            var keys = FaceTrackingGroupTable.GetKeyNames();
            for (int i = 0; i < keys.Count; i++)
            {
                if (keys[i] == keyName)
                {
                    return Candidates[i];
                }
            }

            return Array.Empty<string>();
        }

        /// <summary>
        /// 別名を持つキー名。表のキー名がUEキーに無い名前になっていないかをテストで確かめるのに使う
        /// </summary>
        public static IEnumerable<string> GetAliasedKeyNames()
        {
            return Aliases.Keys;
        }

        /// <summary>
        /// メッシュにあるシェイプ名から、キーごとに割り当てるシェイプ名を返す。
        /// 戻り値はキーの番号を添字にした長さ<see cref="FaceTrackingGroupTable.KeyCount"/>の配列で、割り当てが無いキーは空文字。
        ///
        /// 候補を並びの順に完全一致で探し、どれも無かったキーに限って大文字小文字を無視して探し直す。
        /// 元からARKitのシェイプを持つメッシュには、EyeBlinkLeftのように先頭を大文字にした名前もあるためである。
        /// 割り当てる名前はメッシュ上の綴りのままにする。Setの名前はメッシュのシェイプ名と完全一致で結び付くためである
        /// </summary>
        public static string[] FindBlendShapeNames(IEnumerable<string> meshBlendShapeNames)
        {
            var available = new HashSet<string>(StringComparer.Ordinal);
            var ignoringCase = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (meshBlendShapeNames != null)
            {
                foreach (var name in meshBlendShapeNames)
                {
                    if (string.IsNullOrEmpty(name))
                    {
                        continue;
                    }

                    available.Add(name);

                    // 大文字小文字だけが違う名前が複数あるときは、メッシュ上で先にあるものを使う
                    if (!ignoringCase.ContainsKey(name))
                    {
                        ignoringCase.Add(name, name);
                    }
                }
            }

            var names = new string[Candidates.Length];
            for (int i = 0; i < Candidates.Length; i++)
            {
                names[i] = FindExact(Candidates[i], available)
                           ?? FindIgnoringCase(Candidates[i], ignoringCase)
                           ?? string.Empty;
            }

            return names;
        }

        private static string[][] BuildCandidates()
        {
            var keys = FaceTrackingGroupTable.GetKeyNames();
            var candidates = new string[keys.Count][];
            for (int i = 0; i < keys.Count; i++)
            {
                var aliases = Aliases.TryGetValue(keys[i], out var found) ? found : Array.Empty<string>();
                var entry = new string[aliases.Length + 1];
                entry[0] = keys[i];
                Array.Copy(aliases, 0, entry, 1, aliases.Length);
                candidates[i] = entry;
            }

            return candidates;
        }

        private static string FindExact(string[] candidates, HashSet<string> available)
        {
            foreach (var candidate in candidates)
            {
                if (available.Contains(candidate))
                {
                    return candidate;
                }
            }

            return null;
        }

        private static string FindIgnoringCase(string[] candidates, Dictionary<string, string> ignoringCase)
        {
            foreach (var candidate in candidates)
            {
                if (ignoringCase.TryGetValue(candidate, out var meshName))
                {
                    return meshName;
                }
            }

            return null;
        }
    }
}
