using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
using NativeFTManager.Domain;

namespace NativeFTManager.Infra
{
    /// <summary>
    /// ネイティブFTが動かすメッシュの組（Face Tracking Meshesとリップシンクのメッシュ）と、そこから読むシェイプ名
    ///
    /// DescriptorのFace Tracking Meshesには、顔のメッシュのほかに、耳などの顔以外のメッシュも入る。
    /// Modular AvatarのMA Native Facial Trackingがビルド中に足すこともある。
    /// どれが顔のメッシュかを1か所で決め、Setの自動作成、Setの扱いの判定、見積もりで同じ結果を使う。
    ///
    /// 組は作った時点のRendererを持つだけで、Rendererのメッシュが差し替わればその後の読み取りに反映される。
    /// シーンのDescriptorからも、インスペクタで組み立てたマージ後の一覧からも作れる
    /// </summary>
    internal sealed class FaceTrackingMeshSet
    {
        /// <param name="trackingRenderers">Face Tracking Meshes。nullの要素とメッシュの無いRendererは除く</param>
        /// <param name="lipSyncRenderer">リップシンクのメッシュ。無ければnull</param>
        /// <param name="lipSyncUsesVisemeShapes">Lip Syncがビゼームをシェイプで動かす方式か</param>
        public FaceTrackingMeshSet(
            IEnumerable<SkinnedMeshRenderer> trackingRenderers,
            SkinnedMeshRenderer lipSyncRenderer,
            bool lipSyncUsesVisemeShapes)
        {
            TrackingRenderers = (trackingRenderers ?? Enumerable.Empty<SkinnedMeshRenderer>())
                .Where(IsUsable)
                .ToArray();
            LipSyncRenderer = IsUsable(lipSyncRenderer) ? lipSyncRenderer : null;
            LipSyncUsesVisemeShapes = lipSyncUsesVisemeShapes;
        }

        /// <summary>
        /// Face Tracking Meshes。同じRendererが重ねて入っていても、まとめずに持つ（見積もりはRendererごとに数える）
        /// </summary>
        public IReadOnlyList<SkinnedMeshRenderer> TrackingRenderers { get; }

        public SkinnedMeshRenderer LipSyncRenderer { get; }

        public bool LipSyncUsesVisemeShapes { get; }

        public static FaceTrackingMeshSet FromDescriptor(VRCAvatarDescriptor descriptor)
        {
            if (descriptor == null)
            {
                return new FaceTrackingMeshSet(null, null, false);
            }

            return new FaceTrackingMeshSet(
                descriptor.faceTrackingMeshes,
                descriptor.VisemeSkinnedMesh,
                UsesVisemeShapes(descriptor));
        }

        /// <summary>
        /// Lip Syncがビゼームをシェイプで動かす方式か。
        /// 方式の名前で判定し、ネイティブFTで加わったViseme Blend Shapeの派生も含める
        /// </summary>
        public static bool UsesVisemeShapes(VRCAvatarDescriptor descriptor)
        {
            return descriptor != null
                   && descriptor.lipSync.ToString().IndexOf("VisemeBlendShape", StringComparison.Ordinal) >= 0;
        }

        /// <summary>
        /// 本製品の対応表でSetを作るときにシェイプを読むメッシュ（仕様書5.1）。
        /// Face Tracking Meshesを読み、そのどれにも対応表のシェイプが無いときは、リップシンクのメッシュも読む。
        ///
        /// Face Tracking Meshesが空のときだけリップシンクのメッシュを読む作りだと、
        /// MA Native Facial Trackingが耳のメッシュだけを足したアバターで、顔のシェイプを読めない。
        /// Face Tracking Meshesに顔のシェイプがあるときは、従来どおりリップシンクのメッシュを足さない
        /// </summary>
        public IReadOnlyList<SkinnedMeshRenderer> GetMappingSources()
        {
            var sources = TrackingRenderers.Distinct().ToList();
            if (LipSyncRenderer != null && !sources.Contains(LipSyncRenderer) && !sources.Any(HasMappedShape))
            {
                sources.Add(LipSyncRenderer);
            }

            return sources;
        }

        /// <summary>
        /// 顔のメッシュ。対応表のシェイプ（ARKit名かUE名）を持つFace Tracking Meshと、
        /// ビゼームをシェイプで動かすときのリップシンクのメッシュ
        /// </summary>
        public IReadOnlyList<SkinnedMeshRenderer> GetFaceRenderers()
        {
            var candidates = TrackingRenderers.Distinct().ToList();
            if (LipSyncRenderer != null && !candidates.Contains(LipSyncRenderer))
            {
                candidates.Add(LipSyncRenderer);
            }

            return candidates
                .Where(renderer => HasMappedShape(renderer)
                                   || (LipSyncUsesVisemeShapes && renderer == LipSyncRenderer))
                .ToArray();
        }

        /// <summary>
        /// 顔のメッシュにあるシェイプ名。顔のメッシュが1つも無ければnull
        /// </summary>
        public HashSet<string> GetFaceShapeNames()
        {
            var renderers = GetFaceRenderers();
            return renderers.Count > 0 ? CollectShapeNames(renderers) : null;
        }

        /// <summary>
        /// 顔以外のFace Tracking Meshにあるシェイプ名
        /// </summary>
        public HashSet<string> GetOtherShapeNames()
        {
            var face = GetFaceRenderers();
            return CollectShapeNames(TrackingRenderers.Distinct().Where(renderer => !face.Contains(renderer)));
        }

        /// <summary>
        /// ネイティブFTが動かせるシェイプ名。カスタム補正の対象があるかを確かめるのに使う。
        /// 読むメッシュは、Setを作るときと同じ選び方にする。どのメッシュも無ければ確かめようがないのでnullを返す
        /// </summary>
        public HashSet<string> GetKnownShapeNames()
        {
            var renderers = GetMappingSources();
            return renderers.Count > 0 ? CollectShapeNames(renderers) : null;
        }

        /// <summary>
        /// シェイプ名を持つFace Tracking MeshのRendererの数を返す関数。見積もり（F-13）に使う。
        /// SDKはRendererごとに数えるので、同じMeshを使うRendererもまとめない（issue #42）。
        /// Face Tracking Meshesが空のときは、Rendererの数を数えられないので1つとして扱う
        /// </summary>
        public Func<string, int> GetRendererCounter()
        {
            var meshes = TrackingRenderers.Select(renderer => renderer.sharedMesh).ToArray();
            if (meshes.Length == 0)
            {
                return shape => 1;
            }

            var cache = new Dictionary<string, int>();
            return shape =>
            {
                if (!cache.TryGetValue(shape, out var count))
                {
                    count = meshes.Count(mesh => mesh.GetBlendShapeIndex(shape) >= 0);
                    cache[shape] = count;
                }

                return count;
            };
        }

        private static bool IsUsable(SkinnedMeshRenderer renderer)
        {
            return renderer != null && renderer.sharedMesh != null;
        }

        /// <summary>
        /// メッシュに、対応表でキーへ割り当てられるシェイプが1つでもあるか
        /// </summary>
        private static bool HasMappedShape(SkinnedMeshRenderer renderer)
        {
            return ShapeMappingTable.FindBlendShapeNames(GetShapeNames(renderer.sharedMesh))
                .Any(name => !string.IsNullOrEmpty(name));
        }

        private static HashSet<string> CollectShapeNames(IEnumerable<SkinnedMeshRenderer> renderers)
        {
            var names = new HashSet<string>();
            foreach (var mesh in renderers.Select(renderer => renderer.sharedMesh).Distinct())
            {
                names.UnionWith(GetShapeNames(mesh));
            }

            return names;
        }

        private static IEnumerable<string> GetShapeNames(Mesh mesh)
        {
            for (int i = 0; i < mesh.blendShapeCount; i++)
            {
                yield return mesh.GetBlendShapeName(i);
            }
        }
    }
}
