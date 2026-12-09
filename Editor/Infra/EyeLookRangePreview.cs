using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
using nadena.dev.ndmf.preview;
using NativeFTManager.Domain;

namespace NativeFTManager.Infra
{
    /// <summary>
    /// 目の可動域のプレビュー
    ///
    /// インスペクタで選んだ向きへ、可動域いっぱいまで目を向けた姿勢を、NDMFのプレビューとしてシーンビューに出す。
    /// 上書きが有効なら指定した角度で、無効ならDescriptorの現在の回転で表示する。
    ///
    /// シーンの目のボーンは動かさない。プレビュー用のレンダラーが参照するボーンのうち、
    /// 目のボーンとその子孫を、回転を加えたプレビュー用のTransformへ毎フレーム差し替える。
    /// このため、目のボーンの子に置かれたスキニングの無いメッシュ（Mesh Renderer）は動かない
    /// </summary>
    internal sealed class EyeLookRangePreview : IRenderFilter
    {
        /// <summary>プレビューする向きを選んでいないときのDirectionの値</summary>
        public const int NoDirection = -1;

        /// <summary>
        /// プレビューする向き（EyeLookDirectionの値、選んでいなければNoDirection）。
        /// エディタの一時的な状態で、コンポーネントには保存しない
        /// </summary>
        private static readonly PublishedValue<int> Direction =
            new PublishedValue<int>(NoDirection, "KxNFTM/EyeLookRangePreview/Direction");

        /// <summary>プレビューするコンポーネントのインスタンスID</summary>
        private static readonly PublishedValue<int> TargetId =
            new PublishedValue<int>(0, "KxNFTM/EyeLookRangePreview/Target");

        private static readonly TogglablePreviewNode EnableNode = TogglablePreviewNode.Create(
            // NDMFは表示名を型の初期化時にも呼ぶ。その時点では翻訳を読めないことがあるので、固定の名前にする
            () => "Eye Look Range",
            qualifiedName: "com.qazx7412.kx-vrc-native-ft-manager/EyeLookRangePreview",
            initialState: true);

        /// <summary>
        /// コンポーネントでプレビュー中の向き。そのコンポーネントをプレビューしていなければnull
        /// </summary>
        public static EyeLookDirection? GetDirection(NativeFTManagerComponent component)
        {
            if (component == null || Direction.Value == NoDirection || TargetId.Value != component.GetInstanceID())
            {
                return null;
            }

            return (EyeLookDirection)Direction.Value;
        }

        /// <summary>
        /// コンポーネントのアバターで、指定した向きをプレビューする。nullならプレビューをやめる
        /// </summary>
        public static void SetDirection(NativeFTManagerComponent component, EyeLookDirection? direction)
        {
            int id = component != null && direction.HasValue ? component.GetInstanceID() : 0;
            int value = id != 0 ? (int)direction.Value : NoDirection;

            // 値が同じでも代入すると購読側が作り直されるので、変わるときだけ書く
            if (TargetId.Value != id)
            {
                TargetId.Value = id;
            }

            if (Direction.Value != value)
            {
                Direction.Value = value;
            }
        }

        /// <summary>
        /// コンポーネントのプレビューをやめる。別のコンポーネントをプレビュー中なら何もしない
        /// </summary>
        public static void Clear(NativeFTManagerComponent component)
        {
            if (component != null && TargetId.Value == component.GetInstanceID())
            {
                SetDirection(null, null);
            }
        }

        public IEnumerable<TogglablePreviewNode> GetPreviewControlNodes()
        {
            yield return EnableNode;
        }

        public bool IsEnabled(ComputeContext context)
        {
            return context.Observe(EnableNode.IsEnabled);
        }

        public ImmutableList<RenderGroup> GetTargetGroups(ComputeContext context)
        {
            int direction = context.Observe(Direction);
            int targetId = context.Observe(TargetId);
            if (direction == NoDirection)
            {
                return ImmutableList<RenderGroup>.Empty;
            }

            var groups = ImmutableList.CreateBuilder<RenderGroup>();
            foreach (var component in context.GetComponentsByType<NativeFTManagerComponent>())
            {
                if (component == null || component.GetInstanceID() != targetId)
                {
                    continue;
                }

                var avatarRoot = context.GetAvatarRoot(component.gameObject);
                var descriptor = avatarRoot != null ? context.GetComponent<VRCAvatarDescriptor>(avatarRoot) : null;
                if (descriptor == null)
                {
                    continue;
                }

                // 目のボーンの割り当てが変わったら、対象のレンダラーを選び直す
                var eyes = context.Observe(
                    descriptor,
                    d => (d.customEyeLookSettings.leftEye, d.customEyeLookSettings.rightEye));
                if (eyes.leftEye == null && eyes.rightEye == null)
                {
                    continue;
                }

                var renderers = new List<Renderer>();
                foreach (var renderer in context.GetComponentsInChildren<SkinnedMeshRenderer>(avatarRoot, true))
                {
                    var bones = context.Observe(renderer, r => r.bones, (a, b) => a.SequenceEqual(b));
                    if (bones.Any(bone => IsUnderEye(bone, eyes.leftEye, eyes.rightEye)))
                    {
                        renderers.Add(renderer);
                    }
                }

                if (renderers.Count > 0)
                {
                    groups.Add(RenderGroup.For(renderers).WithData(component));
                }
            }

            return groups.ToImmutable();
        }

        public Task<IRenderFilterNode> Instantiate(
            RenderGroup group,
            IEnumerable<(Renderer, Renderer)> proxyPairs,
            ComputeContext context)
        {
            // 向きを変えたら、ノードを作り直す
            int direction = context.Observe(Direction);
            var component = group.GetData<NativeFTManagerComponent>();
            return Task.FromResult<IRenderFilterNode>(new Node(component, direction, proxyPairs));
        }

        private static bool IsUnderEye(Transform bone, Transform leftEye, Transform rightEye)
        {
            return GetEye(bone, leftEye, rightEye) != null;
        }

        /// <summary>ボーンが属する目のボーン（自身か祖先）。どちらの目にも属さなければnull</summary>
        private static Transform GetEye(Transform bone, Transform leftEye, Transform rightEye)
        {
            if (bone == null)
            {
                return null;
            }

            if (leftEye != null && bone.IsChildOf(leftEye))
            {
                return leftEye;
            }

            return rightEye != null && bone.IsChildOf(rightEye) ? rightEye : null;
        }

        private sealed class Node : IRenderFilterNode
        {
            private sealed class PreviewBone
            {
                public Transform Original;
                public Transform Eye;
                public Transform Preview;
            }

            private readonly NativeFTManagerComponent _component;
            private readonly VRCAvatarDescriptor _descriptor;
            private readonly int _direction;
            private readonly Transform _leftEye;
            private readonly Dictionary<Transform, PreviewBone> _bones = new Dictionary<Transform, PreviewBone>();

            /// <summary>このフレームで、プレビュー用のボーンに姿勢を入れられたか</summary>
            private bool _posed;

            public Node(NativeFTManagerComponent component, int direction, IEnumerable<(Renderer, Renderer)> proxyPairs)
            {
                _component = component;
                _direction = direction;
                _descriptor = component != null ? component.GetComponentInParent<VRCAvatarDescriptor>(true) : null;
                if (_descriptor == null)
                {
                    return;
                }

                FaceTrackingDescriptorAccess.GetEyeBones(_descriptor, out _leftEye, out var rightEye);
                foreach (var (original, _) in proxyPairs)
                {
                    if (!(original is SkinnedMeshRenderer renderer))
                    {
                        continue;
                    }

                    foreach (var bone in renderer.bones)
                    {
                        var eye = GetEye(bone, _leftEye, rightEye);
                        if (eye == null || _bones.ContainsKey(bone))
                        {
                            continue;
                        }

                        var preview = new GameObject("KxNFTM Eye Look Preview " + bone.name)
                        {
                            hideFlags = HideFlags.HideAndDontSave,
                        };
                        _bones[bone] = new PreviewBone { Original = bone, Eye = eye, Preview = preview.transform };
                    }
                }
            }

            public RenderAspects WhatChanged => RenderAspects.Shapes;

            public void OnFrameGroup()
            {
                UpdatePose();
            }

            public void OnFrame(Renderer original, Renderer proxy)
            {
                // OnFrameGroupとの呼び出し順に依らないよう、ここでも姿勢を入れる
                UpdatePose();
                if (!_posed
                    || !(original is SkinnedMeshRenderer originalRenderer)
                    || !(proxy is SkinnedMeshRenderer proxyRenderer))
                {
                    return;
                }

                // プレビュー用のレンダラーのボーンは、NDMFが別のTransformへ差し替えていることがある。
                // どの要素が目のボーンかは、並びが同じ元のレンダラーの配列で引く
                var originalBones = originalRenderer.bones;
                var proxyBones = proxyRenderer.bones;
                if (originalBones.Length != proxyBones.Length)
                {
                    return;
                }

                bool replaced = false;
                for (int i = 0; i < originalBones.Length; i++)
                {
                    if (originalBones[i] != null && _bones.TryGetValue(originalBones[i], out var bone))
                    {
                        proxyBones[i] = bone.Preview;
                        replaced = true;
                    }
                }

                if (replaced)
                {
                    proxyRenderer.bones = proxyBones;
                }
            }

            /// <summary>
            /// プレビュー用のボーンへ、選んだ向きを見た姿勢を入れる。
            /// 角度は毎フレーム読むので、インスペクタで数値を変えるとそのまま追従する
            /// </summary>
            private void UpdatePose()
            {
                _posed = false;
                if (_component == null || _descriptor == null || _bones.Count == 0)
                {
                    return;
                }

                var availability = EyeLookRange.GetPreviewAvailability(
                    FaceTrackingDescriptorAccess.ReadEyeLookSettings(_descriptor));
                if (availability != EyeLookPreviewAvailability.Available)
                {
                    return;
                }

                var direction = (EyeLookDirection)_direction;
                var range = _component.eyeLookRange;
                float? overrideDegrees = range != null && range.enabled
                    ? EyeLookRangeSettings.ClampDegrees(range.ToArray()[_direction])
                    : (float?)null;
                FaceTrackingDescriptorAccess.GetEyeLookPose(
                    _descriptor, direction, overrideDegrees, out var leftRotation, out var rightRotation);

                foreach (var bone in _bones.Values)
                {
                    if (bone.Original == null || bone.Eye == null || bone.Preview == null)
                    {
                        continue;
                    }

                    // VRChatは目のボーンのローカル回転をEye Lookの回転に置き換える。
                    // その姿勢と今の姿勢の差を、目のボーンを中心に子孫のボーンへも掛ける
                    var eye = bone.Eye;
                    var parentRotation = eye.parent != null ? eye.parent.rotation : Quaternion.identity;
                    var lookRotation = eye == _leftEye ? leftRotation : rightRotation;
                    var delta = parentRotation * lookRotation * Quaternion.Inverse(eye.rotation);

                    bone.Preview.SetPositionAndRotation(
                        eye.position + delta * (bone.Original.position - eye.position),
                        delta * bone.Original.rotation);
                    bone.Preview.localScale = bone.Original.lossyScale;
                }

                _posed = true;
            }

            public void Dispose()
            {
                foreach (var bone in _bones.Values)
                {
                    if (bone.Preview != null)
                    {
                        Object.DestroyImmediate(bone.Preview.gameObject);
                    }
                }

                _bones.Clear();
            }
        }
    }
}
