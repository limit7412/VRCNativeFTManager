using System.Collections.Generic;
using UnityEngine;
using NativeFTManager.Domain;

namespace NativeFTManager.Infra
{
    /// <summary>
    /// メッシュにあるARKit名のシェイプキーから、UE名のシェイプキーを書き足す（仕様書5.1の「ARKitをUEに変換」）
    ///
    /// Kx VRC ARKit BlendShape Generatorの出力名をUEにしたときの、元からあるARKit名のシェイプキーの変換と同じ結果になる。
    /// 変換は形を変えない複写で、全フレームをウェイトごと写す。
    /// browInnerUpのように左右で分かれるキーはX座標で、mouthFunnelのように上下で分かれるキーは唇の境界線で、変形を切り分ける。
    /// 唇の境界線は、ビゼーム（あ・う・い・お・え・ん）のシェイプキーで動く頂点の重心の高さとする
    /// </summary>
    internal static class UnifiedExpressionsConverter
    {
        /// <summary>
        /// 口領域の検出に使うシェイプキーの候補。グループごとに最初に見つかった名前を使う
        /// </summary>
        private static readonly string[][] MouthSourceCandidates =
        {
            new[] { "vrc.v_aa", "vrc_v_aa", "あ", "a", "A" },
            new[] { "vrc.v_ou", "vrc_v_ou", "う", "u", "U" },
            new[] { "vrc.v_ih", "vrc_v_ih", "い", "i", "I" },
            new[] { "vrc.v_oh", "vrc_v_oh", "お", "o", "O" },
            new[] { "vrc.v_ch", "vrc_v_ch", "え", "e", "E" },
            new[] { "vrc.v_nn", "vrc_v_nn", "ん", "n", "N" },
        };

        // 口領域とみなすウェイトの立ち上がり範囲（全頂点中の最大の移動量に対する比率）
        private const float RegionWeightLowRatio = 0.03f;
        private const float RegionWeightHighRatio = 0.25f;

        // 口領域の中心とみなすウェイトの閾値
        private const float CoreWeightThreshold = 0.5f;

        // 中心の頂点を囲む箱をこの倍率に広げ、その外の頂点を誤検出として除く
        private const float RegionBoundsExpansion = 1.5f;

        // 上唇側と下唇側を徐々に切り替える帯の幅（口領域の高さに対する比率）
        private const float LipBlendBandRatio = 0.2f;

        /// <summary>
        /// レンダラーのメッシュにあるARKit名のシェイプキーから、UE名のシェイプキーを書き足す。戻り値は書き足したシェイプキー名。
        ///
        /// 同じ名前のシェイプキーがメッシュに既にあれば、そのUE名は書き足さない。
        /// 書き足すものが無ければメッシュは差し替えず、空の配列を返す。
        /// 書き足したときは複製したメッシュをレンダラーへ差し替える。元のメッシュアセットは変えないが、
        /// レンダラーの参照は変わるので、ビルド用のアバターの複製に対して呼ぶ
        /// </summary>
        public static string[] Convert(SkinnedMeshRenderer renderer)
        {
            if (renderer == null || renderer.sharedMesh == null)
            {
                return new string[0];
            }

            var source = renderer.sharedMesh;
            var shapeIndices = new Dictionary<string, int>();
            for (int i = 0; i < source.blendShapeCount; i++)
            {
                var name = source.GetBlendShapeName(i);
                if (!string.IsNullOrEmpty(name))
                {
                    // 同じ名前が複数あれば、後ろのものを使う（Generatorと同じ）
                    shapeIndices[name] = i;
                }
            }

            var plans = new List<(int Index, ConversionOutput Output)>();
            var planned = new HashSet<string>();
            bool needsLipLine = false;
            foreach (var arkitName in UnifiedExpressionsConversionTable.ArkitNames)
            {
                if (!shapeIndices.TryGetValue(arkitName, out int index) || source.GetBlendShapeFrameCount(index) == 0)
                {
                    continue;
                }

                foreach (var output in UnifiedExpressionsConversionTable.Resolve(arkitName))
                {
                    if (shapeIndices.ContainsKey(output.Name) || !planned.Add(output.Name))
                    {
                        continue;
                    }

                    plans.Add((index, output));
                    needsLipLine |= output.LipMask != ConversionLipMask.All;
                }
            }

            if (plans.Count == 0)
            {
                return new string[0];
            }

            var vertices = source.vertices;
            var lowerRatios = needsLipLine ? FindLowerRatios(source, vertices) : null;

            var converted = Object.Instantiate(source);
            converted.name = source.name;
            var written = new List<string>();
            int vertexCount = source.vertexCount;
            foreach (var (index, output) in plans)
            {
                int frameCount = source.GetBlendShapeFrameCount(index);
                for (int frame = 0; frame < frameCount; frame++)
                {
                    var deltaVertices = new Vector3[vertexCount];
                    var deltaNormals = new Vector3[vertexCount];
                    var deltaTangents = new Vector3[vertexCount];
                    source.GetBlendShapeFrameVertices(index, frame, deltaVertices, deltaNormals, deltaTangents);
                    ApplyMask(output, vertices, lowerRatios, deltaVertices, deltaNormals, deltaTangents);
                    converted.AddBlendShapeFrame(
                        output.Name,
                        source.GetBlendShapeFrameWeight(index, frame),
                        deltaVertices,
                        deltaNormals,
                        deltaTangents);
                }

                written.Add(output.Name);
            }

            renderer.sharedMesh = converted;
            return written.ToArray();
        }

        /// <summary>
        /// 出力先の範囲（左右・上下）を頂点ごとの係数にして、変形に掛ける。範囲の指定が無ければ何もしない
        /// </summary>
        private static void ApplyMask(
            ConversionOutput output,
            Vector3[] vertices,
            float[] lowerRatios,
            Vector3[] deltaVertices,
            Vector3[] deltaNormals,
            Vector3[] deltaTangents)
        {
            if (output.Side == ConversionSide.Both && output.LipMask == ConversionLipMask.All)
            {
                return;
            }

            for (int i = 0; i < deltaVertices.Length; i++)
            {
                float multiplier = UnifiedExpressionsConversionTable.SideMultiplier(vertices[i].x, output.Side)
                                   * UnifiedExpressionsConversionTable.LipMultiplier(
                                       lowerRatios != null ? lowerRatios[i] : (float?)null,
                                       output.LipMask);
                if (Mathf.Approximately(multiplier, 1f))
                {
                    continue;
                }

                deltaVertices[i] *= multiplier;
                deltaNormals[i] *= multiplier;
                deltaTangents[i] *= multiplier;
            }
        }

        /// <summary>
        /// 頂点ごとの下唇側の割合（0〜1）。口領域を検出できなければnull。
        ///
        /// ビゼームのシェイプキーで大きく動く頂点を口領域とし、その重心の高さを唇の境界線とする。
        /// シェイプキーが顔全体を動かすアバターでの誤検出を避けるため、口領域の中心から離れた頂点は除く
        /// </summary>
        private static float[] FindLowerRatios(Mesh mesh, Vector3[] vertices)
        {
            int vertexCount = mesh.vertexCount;
            var sourceIndices = FindMouthSourceIndices(mesh);
            if (vertexCount == 0 || sourceIndices.Count == 0)
            {
                return null;
            }

            var maxDeltas = new float[vertexCount];
            var deltas = new Vector3[vertexCount];
            foreach (int shapeIndex in sourceIndices)
            {
                int frameCount = mesh.GetBlendShapeFrameCount(shapeIndex);
                if (frameCount == 0)
                {
                    continue;
                }

                mesh.GetBlendShapeFrameVertices(shapeIndex, frameCount - 1, deltas, null, null);
                for (int i = 0; i < vertexCount; i++)
                {
                    maxDeltas[i] = Mathf.Max(maxDeltas[i], deltas[i].magnitude);
                }
            }

            float globalMax = 0f;
            foreach (var delta in maxDeltas)
            {
                globalMax = Mathf.Max(globalMax, delta);
            }

            if (globalMax <= Mathf.Epsilon)
            {
                return null;
            }

            // 移動量を正規化して口領域のウェイトにする。境界はsmoothstepで滑らかに落とす
            var weights = new float[vertexCount];
            float low = globalMax * RegionWeightLowRatio;
            float range = Mathf.Max(globalMax * RegionWeightHighRatio - low, Mathf.Epsilon);
            for (int i = 0; i < vertexCount; i++)
            {
                float t = Mathf.Clamp01((maxDeltas[i] - low) / range);
                weights[i] = t * t * (3f - 2f * t);
            }

            bool hasCore = false;
            var min = Vector3.positiveInfinity;
            var max = Vector3.negativeInfinity;
            for (int i = 0; i < vertexCount; i++)
            {
                if (weights[i] < CoreWeightThreshold)
                {
                    continue;
                }

                min = Vector3.Min(min, vertices[i]);
                max = Vector3.Max(max, vertices[i]);
                hasCore = true;
            }

            if (!hasCore)
            {
                return null;
            }

            var core = new Bounds();
            core.SetMinMax(min, max);
            float mouthWidth = core.size.x;
            if (mouthWidth <= Mathf.Epsilon)
            {
                return null;
            }

            var expanded = new Bounds(core.center, core.size * RegionBoundsExpansion + Vector3.one * (mouthWidth * 0.1f));
            float weightSum = 0f;
            float weightedYSum = 0f;
            for (int i = 0; i < vertexCount; i++)
            {
                if (weights[i] <= 0f || !expanded.Contains(vertices[i]))
                {
                    continue;
                }

                weightSum += weights[i];
                weightedYSum += weights[i] * vertices[i].y;
            }

            if (weightSum <= Mathf.Epsilon)
            {
                return null;
            }

            float lipLineY = weightedYSum / weightSum;
            float blendBand = Mathf.Max(core.size.y * LipBlendBandRatio, mouthWidth * 0.01f);
            var lowerRatios = new float[vertexCount];
            for (int i = 0; i < vertexCount; i++)
            {
                lowerRatios[i] = Mathf.Clamp01((lipLineY - vertices[i].y) / blendBand * 0.5f + 0.5f);
            }

            return lowerRatios;
        }

        private static List<int> FindMouthSourceIndices(Mesh mesh)
        {
            var nameToIndex = new Dictionary<string, int>();
            for (int i = 0; i < mesh.blendShapeCount; i++)
            {
                var name = mesh.GetBlendShapeName(i);
                if (!string.IsNullOrEmpty(name) && !nameToIndex.ContainsKey(name))
                {
                    nameToIndex[name] = i;
                }
            }

            var result = new List<int>();
            foreach (var group in MouthSourceCandidates)
            {
                foreach (var name in group)
                {
                    if (nameToIndex.TryGetValue(name, out int index))
                    {
                        if (!result.Contains(index))
                        {
                            result.Add(index);
                        }

                        break;
                    }
                }
            }

            return result;
        }
    }
}
