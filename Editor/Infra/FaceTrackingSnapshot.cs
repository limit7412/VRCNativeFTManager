using System.Collections.Generic;
using System.Linq;
using VRC.SDK3.Avatars.Components;
using NativeFTManager.Domain;

namespace NativeFTManager.Infra
{
    /// <summary>
    /// ビルドでModular Avatarが設定を足し終えた時点の、DescriptorのFace Trackingの内容の見込み
    ///
    /// インスペクタはビルド前のシーンを見るので、MA Native Facial Trackingのコンポーネントが足す分はDescriptorにまだ無い。
    /// Modular Avatarのパスと同じ規則で、シーンのDescriptorの内容へコンポーネントの内容を足して組み立てる。
    /// 「元のアバター設定をクリア」がオンのコンポーネントがあれば、Descriptorの内容は捨ててコンポーネントの内容だけにする。
    ///
    /// ビルドのApplyはModular Avatarの後で動き、実際のDescriptorを読むので、これは使わない
    /// </summary>
    internal sealed class FaceTrackingSnapshot
    {
        private FaceTrackingSnapshot()
        {
        }

        public List<FaceTrackingSetData> Sets { get; private set; }

        /// <summary>Parameter Behaviorsの見積もり材料</summary>
        public List<BuildEstimate.ExistingBehavior> Behaviors { get; private set; }

        /// <summary>Parameter BehaviorがtargetBlendSetNameかweightBlendSetNameに持つSet名</summary>
        public HashSet<string> SetNamesReferencedByBehaviors { get; private set; }

        public FaceTrackingMeshSet Meshes { get; private set; }

        /// <summary>読んだMA Native Facial Trackingの設定</summary>
        public MaNativeFtSettings Ma { get; private set; }

        /// <summary>Face Tracking Meshesの件数（重複は除く）</summary>
        public int MeshCount => Meshes.TrackingRenderers.Distinct().Count();

        /// <summary>
        /// 複数のSetが使っている名前。MA Native Facial TrackingがSetを足すときだけ調べる。
        /// Modular Avatarはこの重複をビルド時にエラーとして知らせる
        /// </summary>
        public IReadOnlyList<string> DuplicateSetNames { get; private set; }

        public static FaceTrackingSnapshot Read(VRCAvatarDescriptor descriptor, MaNativeFtSettings ma)
        {
            ma = ma ?? new MaNativeFtSettings();
            bool keepBase = !ma.ClearBaseConfiguration;

            var sets = keepBase
                ? FaceTrackingDescriptorAccess.ReadSets(descriptor)
                : new List<FaceTrackingSetData>();
            sets.AddRange(ma.Sets);

            var behaviors = keepBase
                ? FaceTrackingDescriptorAccess.ReadExistingBehaviors(descriptor)
                : new List<BuildEstimate.ExistingBehavior>();
            behaviors.AddRange(ma.Behaviors);

            var referenced = keepBase
                ? FaceTrackingDescriptorAccess.GetSetNamesReferencedByBehaviors(descriptor)
                : new HashSet<string>();
            referenced.UnionWith(ma.SetNamesReferencedByBehaviors);

            var scene = FaceTrackingMeshSet.FromDescriptor(descriptor);
            var renderers = keepBase
                ? scene.TrackingRenderers.ToList()
                : new List<UnityEngine.SkinnedMeshRenderer>();
            renderers.AddRange(ma.Meshes.Where(renderer => !renderers.Contains(renderer)));

            return new FaceTrackingSnapshot
            {
                Sets = sets,
                Behaviors = behaviors,
                SetNamesReferencedByBehaviors = referenced,
                Meshes = new FaceTrackingMeshSet(renderers, scene.LipSyncRenderer, scene.LipSyncUsesVisemeShapes),
                Ma = ma,
                DuplicateSetNames = ma.Sets.Count > 0
                    ? sets.GroupBy(set => set.Name ?? string.Empty)
                        .Where(group => group.Count() > 1)
                        .Select(group => group.Key)
                        .ToArray()
                    : new string[0],
            };
        }
    }
}
