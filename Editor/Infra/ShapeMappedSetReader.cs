using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
using NativeFTManager.Domain;

namespace NativeFTManager.Infra
{
    /// <summary>
    /// メッシュのシェイプ名から作った分割前のSetと、そのシェイプを読んだメッシュ
    /// </summary>
    internal sealed class ShapeMappedSetSource
    {
        public ShapeMappedSetSource(FaceTrackingSetData set, IReadOnlyList<SkinnedMeshRenderer> renderers)
        {
            Set = set;
            Renderers = renderers;
        }

        public FaceTrackingSetData Set { get; }

        /// <summary>シェイプを読んだメッシュ。DescriptorのFace Tracking Meshesに無ければ、ビルド時に加える</summary>
        public IReadOnlyList<SkinnedMeshRenderer> Renderers { get; }
    }

    /// <summary>
    /// 顔を動かすSetがDescriptorに無いときに、本製品の対応表（ShapeMappingTable）でメッシュのシェイプからSetを作る（仕様書5.1）
    ///
    /// 読むメッシュは、DescriptorのFace Tracking Meshes。そのどれにも対応表のシェイプが無いときは、
    /// リップシンクのメッシュも読む（FaceTrackingMeshSet.GetMappingSources）。
    /// どのメッシュも無い、または割り当てが1つも無いときはnullを返す
    /// </summary>
    internal static class ShapeMappedSetReader
    {
        public static ShapeMappedSetSource Read(VRCAvatarDescriptor descriptor)
        {
            return descriptor != null ? Read(FaceTrackingMeshSet.FromDescriptor(descriptor)) : null;
        }

        /// <summary>
        /// メッシュの組からSetを作る。インスペクタが、MA Native Facial Trackingのメッシュを含めた組で見込むのにも使う
        /// </summary>
        public static ShapeMappedSetSource Read(FaceTrackingMeshSet meshes)
        {
            if (meshes == null)
            {
                return null;
            }

            var renderers = meshes.GetMappingSources();
            if (renderers.Count == 0)
            {
                return null;
            }

            var shapeNames = new List<string>();
            var seen = new HashSet<string>();
            foreach (var mesh in renderers.Select(renderer => renderer.sharedMesh).Distinct())
            {
                for (int i = 0; i < mesh.blendShapeCount; i++)
                {
                    var name = mesh.GetBlendShapeName(i);
                    if (seen.Add(name))
                    {
                        shapeNames.Add(name);
                    }
                }
            }

            var set = ShapeMappedSet.Create(ShapeMappingTable.FindBlendShapeNames(shapeNames));
            return set != null ? new ShapeMappedSetSource(set, renderers) : null;
        }

        /// <summary>
        /// Setを作るのと同じメッシュで、ARKit名のシェイプキーからUE名のシェイプキーを書き足す（仕様書5.1）。
        /// 書き足したメッシュは複製に差し替わる。ビルド用の複製にだけ使う
        /// </summary>
        public static void ConvertToUnifiedExpressions(VRCAvatarDescriptor descriptor)
        {
            if (descriptor == null)
            {
                return;
            }

            foreach (var renderer in GetSourceRenderers(descriptor))
            {
                UnifiedExpressionsConverter.Convert(renderer);
            }
        }

        /// <summary>
        /// Setを作るのと同じメッシュへ、ARKitに対応する名前が無いUE名のシェイプキー（UE専用シェイプキー）を書き足す。
        /// 書き足したメッシュは複製に差し替わる。ビルド用の複製にだけ使う。
        /// GeneratorがUE専用シェイプキーの生成を公開していない版なら何もしない
        /// </summary>
        public static void GenerateUnifiedExpressionsOnlyShapes(VRCAvatarDescriptor descriptor)
        {
            if (descriptor == null || !GeneratorAccess.CanGenerateUnifiedExpressionsOnlyShapes)
            {
                return;
            }

            foreach (var renderer in GetSourceRenderers(descriptor))
            {
                GeneratorAccess.GenerateUnifiedExpressionsOnlyShapes(renderer);
            }
        }

        /// <summary>
        /// Setが動かすメッシュをDescriptorのFace Tracking Meshesへ加え、Face Trackingを有効にする。ビルド用の複製にだけ使う
        /// </summary>
        public static void AddToDescriptor(VRCAvatarDescriptor descriptor, ShapeMappedSetSource source)
        {
            if (descriptor.faceTrackingMeshes == null)
            {
                descriptor.faceTrackingMeshes = new List<SkinnedMeshRenderer>();
            }

            foreach (var renderer in source.Renderers)
            {
                if (!descriptor.faceTrackingMeshes.Contains(renderer))
                {
                    descriptor.faceTrackingMeshes.Add(renderer);
                }
            }
        }

        private static IReadOnlyList<SkinnedMeshRenderer> GetSourceRenderers(VRCAvatarDescriptor descriptor)
        {
            return FaceTrackingMeshSet.FromDescriptor(descriptor).GetMappingSources();
        }
    }
}
