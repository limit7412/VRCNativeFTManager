using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
using NativeFTManager.Domain;

namespace NativeFTManager.Infra
{
    /// <summary>
    /// VRCAvatarDescriptorのFace Trackingの項目の読み書き
    ///
    /// SDK 3.10.6で加わった型に触れるのはここだけにし、
    /// ほかの層はSDKに依存しないFaceTrackingSetDataで扱う。
    /// SDKの更新で型が変わったときの直し先を1か所にするためである
    /// </summary>
    internal static class FaceTrackingDescriptorAccess
    {
        /// <summary>
        /// Lip SyncがViseme Blend Shape系のとき、ビゼームに割り当てたシェイプ（仕様書5.5）。
        /// ほかの方式では、残っている名前は口パクに使われないので返さない。
        /// 方式の名前で判定し、ネイティブFTで加わったViseme Blend Shapeの派生も含める
        /// </summary>
        public static IReadOnlyList<string> ReadLipSyncVisemeShapes(VRCAvatarDescriptor descriptor)
        {
            if (descriptor == null
                || descriptor.VisemeSkinnedMesh == null
                || descriptor.VisemeBlendShapes == null
                || descriptor.lipSync.ToString().IndexOf("VisemeBlendShape", StringComparison.Ordinal) < 0)
            {
                return new string[0];
            }

            return descriptor.VisemeBlendShapes.Where(name => !string.IsNullOrEmpty(name)).ToArray();
        }

        /// <summary>
        /// Lip SyncをFace Tracking経由にする上書き（仕様書5.7）の判定に使う、Descriptorの状態
        /// </summary>
        public sealed class LipSyncState
        {
            /// <summary>Lip Syncのモードの名前（VRC_AvatarDescriptor.LipSyncStyle）</summary>
            public string ModeName;

            /// <summary>SDKの列挙体にViseme Blend Shape Face Trackingがあるか。3.10.6の列挙体には無いことがある</summary>
            public bool TargetModeAvailable;

            /// <summary>Lip Syncのビゼームのうち写せるもの（ビゼームの番号順、写せないものは空）</summary>
            public string[] Visemes;

            /// <summary>Lip SyncのメッシュがFace Tracking Meshesに入っているか</summary>
            public bool MeshRegistered;

            /// <summary>Lip Syncのメッシュがあり、切り替えるときにFace Tracking Meshesへ加える必要があるか</summary>
            public bool MeshNeedsRegistration;

            /// <summary>Face Tracking Meshesの件数</summary>
            public int FaceTrackingMeshCount;

            public int CopyableVisemeCount => Visemes.Count(name => !string.IsNullOrEmpty(name));
        }

        public static LipSyncState ReadLipSyncState(VRCAvatarDescriptor descriptor)
        {
            var renderer = descriptor.VisemeSkinnedMesh;
            var mesh = renderer != null ? renderer.sharedMesh : null;
            var meshes = descriptor.faceTrackingMeshes ?? new List<SkinnedMeshRenderer>();
            return new LipSyncState
            {
                ModeName = descriptor.lipSync.ToString(),
                TargetModeAvailable = Enum.IsDefined(descriptor.lipSync.GetType(), LipSyncFaceTracking.TargetModeName),
                Visemes = LipSyncFaceTracking.SelectVisemes(
                    descriptor.VisemeBlendShapes,
                    name => mesh != null && mesh.GetBlendShapeIndex(name) >= 0),
                MeshRegistered = renderer != null && meshes.Contains(renderer),
                MeshNeedsRegistration = renderer != null && !meshes.Contains(renderer),
                FaceTrackingMeshCount = meshes.Count(item => item != null),
            };
        }

        /// <summary>
        /// Lip SyncのモードをViseme Blend Shape Face Trackingにし、Lip SyncのメッシュをFace Tracking Meshesへ加える。
        /// Setのビゼームの対応は、Face Tracking Meshesにあるメッシュのシェイプしか動かさないためである。
        /// モードは名前から引く。列挙体に無いSDKでもコンパイルできるようにするため
        /// </summary>
        public static void SwitchLipSyncToFaceTracking(VRCAvatarDescriptor descriptor)
        {
            var renderer = descriptor.VisemeSkinnedMesh;
            if (renderer != null)
            {
                if (descriptor.faceTrackingMeshes == null)
                {
                    descriptor.faceTrackingMeshes = new List<SkinnedMeshRenderer>();
                }

                // 空きは呼び出し側がLipSyncFaceTracking.Decideで確かめている。念のため、ここでも上限は超えない
                if (!descriptor.faceTrackingMeshes.Contains(renderer)
                    && descriptor.faceTrackingMeshes.Count(item => item != null) < LipSyncFaceTracking.FaceTrackingMeshLimit)
                {
                    descriptor.faceTrackingMeshes.Add(renderer);
                }
            }

            descriptor.lipSync = (VRC.SDKBase.VRC_AvatarDescriptor.LipSyncStyle)Enum.Parse(
                descriptor.lipSync.GetType(),
                LipSyncFaceTracking.TargetModeName);
        }

        public static List<FaceTrackingSetData> ReadSets(VRCAvatarDescriptor descriptor)
        {
            var result = new List<FaceTrackingSetData>();
            if (descriptor == null || descriptor.faceTrackingBlendshapesSetList == null)
            {
                return result;
            }

            foreach (var set in descriptor.faceTrackingBlendshapesSetList)
            {
                if (set == null)
                {
                    continue;
                }

                result.Add(new FaceTrackingSetData
                {
                    Name = set.setName,
                    Weight = set.setWeight,
                    BlendShapeNames = set.faceTrackingBlendshapeNames,
                    BlendShapeMultipliers = set.faceTrackingBlendshapeMultipliers,
                    VisemeBlendShapeNames = set.visemeBlendshapeNames,
                    VisemeBlendShapeMultipliers = set.visemeBlendshapeMultipliers,
                });
            }

            return result;
        }

        public static void WriteSets(VRCAvatarDescriptor descriptor, IEnumerable<FaceTrackingSetData> sets)
        {
            descriptor.faceTrackingBlendshapesSetList = sets
                .Select(data => new VRCAvatarDescriptor.FaceTrackingBlendshapesSet
                {
                    setName = data.Name,
                    setWeight = data.Weight,
                    faceTrackingBlendshapeNames = data.BlendShapeNames,
                    faceTrackingBlendshapeMultipliers = data.BlendShapeMultipliers,
                    visemeBlendshapeNames = data.VisemeBlendShapeNames,
                    visemeBlendshapeMultipliers = data.VisemeBlendShapeMultipliers,
                })
                .ToList();
        }

        /// <summary>
        /// Descriptorのアニメーションレイヤーに設定されたコントローラ（既定のものは除く）
        /// </summary>
        public static IEnumerable<UnityEditor.Animations.AnimatorController> GetAnimatorControllers(VRCAvatarDescriptor descriptor)
        {
            if (descriptor == null)
            {
                yield break;
            }

            foreach (var layers in new[] { descriptor.baseAnimationLayers, descriptor.specialAnimationLayers })
            {
                if (layers == null)
                {
                    continue;
                }

                foreach (var layer in layers)
                {
                    if (!layer.isDefault && layer.animatorController is UnityEditor.Animations.AnimatorController controller)
                    {
                        yield return controller;
                    }
                }
            }
        }

        /// <summary>
        /// 既存のParameter BehaviorがtargetBlendSetNameかweightBlendSetNameに持つSet名
        /// </summary>
        public static HashSet<string> GetSetNamesReferencedByBehaviors(VRCAvatarDescriptor descriptor)
        {
            var names = new HashSet<string>();
            if (descriptor == null || descriptor.faceTrackingParameterBehaviors == null)
            {
                return names;
            }

            foreach (var behavior in descriptor.faceTrackingParameterBehaviors)
            {
                if (behavior == null)
                {
                    continue;
                }

                if (!string.IsNullOrEmpty(behavior.targetBlendSetName))
                {
                    names.Add(behavior.targetBlendSetName);
                }

                if (!string.IsNullOrEmpty(behavior.weightBlendSetName))
                {
                    names.Add(behavior.weightBlendSetName);
                }
            }

            return names;
        }

        /// <summary>
        /// 既存のParameter Behaviorsの見積もり材料（命令数の残りと、Face Tracking Operationsの見積もりに使う）
        /// </summary>
        public static List<BuildEstimate.ExistingBehavior> ReadExistingBehaviors(VRCAvatarDescriptor descriptor)
        {
            var result = new List<BuildEstimate.ExistingBehavior>();
            if (descriptor == null || descriptor.faceTrackingParameterBehaviors == null)
            {
                return result;
            }

            foreach (var behavior in descriptor.faceTrackingParameterBehaviors)
            {
                if (behavior == null)
                {
                    continue;
                }

                bool custom = behavior.combineMode == VRCAvatarDescriptor.ParameterBehaviorCombineMode.Custom;
                result.Add(new BuildEstimate.ExistingBehavior(
                    behavior.targetBlendshapeName,
                    behavior.inputTrackingKeys != null ? behavior.inputTrackingKeys.Length : 0,
                    custom ? behavior.customExpression ?? string.Empty : null));
            }

            return result;
        }

        /// <summary>
        /// 表情補正のParameter Behaviorsを、既存のものの後ろへ足す（仕様書8.1）。
        /// 入力はCustom式の中にキー名で書くので、Input Tracking Keysは空にする
        /// </summary>
        public static void AppendBehaviors(VRCAvatarDescriptor descriptor, IEnumerable<CorrectionBehaviorPlan> behaviors)
        {
            var list = descriptor.faceTrackingParameterBehaviors
                       ?? new List<VRCAvatarDescriptor.FaceTrackingParameterBehavior>();
            foreach (var plan in behaviors)
            {
                list.Add(new VRCAvatarDescriptor.FaceTrackingParameterBehavior
                {
                    targetMode = ToTargetMode(plan.Mode),
                    outputParameterName = string.Empty,
                    targetBlendSetName = string.Empty,
                    targetBlendshapeName = plan.TargetBlendShape,
                    weightBlendSetName = plan.GateSetName ?? string.Empty,
                    inputTrackingKeys = new int[0],
                    inputTrackingKeyNames = new string[0],
                    inputInverted = new bool[0],
                    combineMode = VRCAvatarDescriptor.ParameterBehaviorCombineMode.Custom,
                    customExpression = plan.Expression,
                });
            }

            descriptor.faceTrackingParameterBehaviors = list;
        }

        private static VRCAvatarDescriptor.ParameterBehaviorTargetMode ToTargetMode(CorrectionMode mode)
        {
            switch (mode)
            {
                case CorrectionMode.ApplyToBlendshape:
                    return VRCAvatarDescriptor.ParameterBehaviorTargetMode.ApplyToBlendshape;
                case CorrectionMode.LimitMax:
                    return VRCAvatarDescriptor.ParameterBehaviorTargetMode.LimitBlendshapeMax;
                case CorrectionMode.LimitMin:
                    return VRCAvatarDescriptor.ParameterBehaviorTargetMode.LimitBlendshapeMin;
                default:
                    throw new ArgumentOutOfRangeException(nameof(mode), mode, null);
            }
        }

        /// <summary>
        /// Face Tracking Meshesにあるシェイプ名。カスタム補正の対象があるかを確かめるのに使う。
        /// Face Tracking Meshesが空ならリップシンクのメッシュを読む。「シェイプキーを自動でセット」が
        /// ビルド時にSetを作るときに読むメッシュと同じ選び方である。どちらも無ければ確かめようがないのでnullを返す
        /// </summary>
        public static HashSet<string> ReadFaceTrackingShapeNames(VRCAvatarDescriptor descriptor)
        {
            if (descriptor == null)
            {
                return null;
            }

            var meshes = (descriptor.faceTrackingMeshes ?? new List<SkinnedMeshRenderer>())
                .Where(renderer => renderer != null && renderer.sharedMesh != null)
                .Select(renderer => renderer.sharedMesh)
                .ToList();
            if (meshes.Count == 0 && descriptor.VisemeSkinnedMesh != null && descriptor.VisemeSkinnedMesh.sharedMesh != null)
            {
                meshes.Add(descriptor.VisemeSkinnedMesh.sharedMesh);
            }

            if (meshes.Count == 0)
            {
                return null;
            }

            var names = new HashSet<string>();
            foreach (var mesh in meshes.Distinct())
            {
                for (int i = 0; i < mesh.blendShapeCount; i++)
                {
                    names.Add(mesh.GetBlendShapeName(i));
                }
            }

            return names;
        }

        /// <summary>
        /// シェイプ名を持つFace Tracking MeshのRendererの数を返す関数。見積もり（F-13）に使う。
        /// SDKはRendererごとに数えるので、同じMeshを使うRendererもまとめない（issue #42）。
        /// Face Tracking Meshesが空のときは、Rendererの数を数えられないので1つとして扱う
        /// </summary>
        public static Func<string, int> GetRendererCounter(VRCAvatarDescriptor descriptor)
        {
            var meshes = descriptor != null && descriptor.faceTrackingMeshes != null
                ? descriptor.faceTrackingMeshes
                    .Where(renderer => renderer != null && renderer.sharedMesh != null)
                    .Select(renderer => renderer.sharedMesh)
                    .ToArray()
                : new Mesh[0];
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

        /// <summary>
        /// 対応表のキーの並びがSDKの列挙体と一致するか確かめる。
        /// Setはキーの番号を添字にした配列なので、順序が1つずれると全部の割り当てが別のグループへ行く。
        /// 一致しないときはその内容を返し、一致するときはnull
        /// </summary>
        public static string FindKeyMismatch()
        {
            int sdkCount = (int)VRCAvatarDescriptor.FaceTrackingKey.Max;
            if (sdkCount != FaceTrackingGroupTable.KeyCount)
            {
                return $"FaceTrackingKey.Max = {sdkCount}, table = {FaceTrackingGroupTable.KeyCount}";
            }

            var names = FaceTrackingGroupTable.GetKeyNames();
            for (int index = 0; index < names.Count; index++)
            {
                var sdkName = Enum.GetName(typeof(VRCAvatarDescriptor.FaceTrackingKey), index);
                if (sdkName != names[index])
                {
                    return $"[{index}] SDK = {sdkName}, table = {names[index]}";
                }
            }

            return null;
        }

        /// <summary>
        /// Descriptorの静的なFace Trackingの設定をビルド用の複製へ書く（仕様書5.7、F-10）
        /// </summary>
        public static void ApplySettings(VRCAvatarDescriptor descriptor, NativeFTManagerComponent component)
        {
            descriptor.enableFaceTracking = true;

            if (component.setUseAllTrackingKeys)
            {
                descriptor.useAllTrackingKeys = true;
            }

            switch (component.visemeDampenOverride)
            {
                case VisemeDampenOverride.DoNotChange:
                    break;
                case VisemeDampenOverride.None:
                    descriptor.visemeDampenMode = VRCAvatarDescriptor.VisemeDampenMode.None;
                    break;
                case VisemeDampenOverride.DampenTracking:
                    descriptor.visemeDampenMode = VRCAvatarDescriptor.VisemeDampenMode.DampenTracking;
                    descriptor.visemeDampenAmount = component.visemeDampenAmount;
                    break;
                case VisemeDampenOverride.DampenVisemes:
                    descriptor.visemeDampenMode = VRCAvatarDescriptor.VisemeDampenMode.DampenVisemes;
                    descriptor.visemeDampenAmount = component.visemeDampenAmount;
                    break;
            }
        }

        public static bool GetUseAllTrackingKeys(VRCAvatarDescriptor descriptor)
        {
            return descriptor != null && descriptor.useAllTrackingKeys;
        }

        /// <summary>
        /// Eye Lookの上下左右の回転角（度、左右の目の大きい方）。Eye Lookが無効ならnull。
        /// 角度は正面（Looking Straight）からの回転角で、並びはEyeLookDirectionの順
        /// </summary>
        public static IReadOnlyList<float> GetEyeLookAngles(VRCAvatarDescriptor descriptor)
        {
            return descriptor != null && descriptor.enableEyeLook ? GetStoredEyeLookAngles(descriptor) : null;
        }

        /// <summary>
        /// Descriptorに保存されている上下左右の回転角（度、左右の目の大きい方）。Eye Lookが無効でも読む。
        /// Eye Lookはビルド中の補正（I-07）で有効になることがあり、そのとき使われるのは保存されている回転である。
        /// 可動域の上書きの初期値には、Eye Lookの有効・無効に依らずこの値を使う
        /// </summary>
        public static IReadOnlyList<float> GetStoredEyeLookAngles(VRCAvatarDescriptor descriptor)
        {
            if (descriptor == null)
            {
                return null;
            }

            var settings = descriptor.customEyeLookSettings;
            return EyeLookDirections
                .Select(direction => GetAngle(settings.eyesLookingStraight, GetRotations(settings, direction)))
                .ToArray();
        }

        /// <summary>
        /// Eye Lookの上下左右の回転を、指定した角度（度、EyeLookDirectionの順）の回転に置き換える。
        /// 左右の目に同じ角度を書き、回転の軸は目ごとに元の回転のものを保つ。ビルド用の複製にだけ使う
        /// </summary>
        public static void WriteEyeLookAngles(VRCAvatarDescriptor descriptor, IReadOnlyList<float> degrees)
        {
            var settings = descriptor.customEyeLookSettings;
            foreach (var direction in EyeLookDirections)
            {
                GetEyeLookPose(settings, direction, degrees[(int)direction], out var left, out var right);
                var rotations = GetRotations(settings, direction)
                                ?? new VRCAvatarDescriptor.CustomEyeLookSettings.EyeRotations();
                rotations.left = left;
                rotations.right = right;
                SetRotations(ref settings, direction, rotations);
            }

            descriptor.customEyeLookSettings = settings;
        }

        /// <summary>
        /// 指定した向きを見たときの、左右の目のボーンのローカル回転。
        /// overrideDegreesがあれば、その角度に置き換えた回転を返す。Descriptorは変えない
        /// </summary>
        public static void GetEyeLookPose(
            VRCAvatarDescriptor descriptor,
            EyeLookDirection direction,
            float? overrideDegrees,
            out Quaternion left,
            out Quaternion right)
        {
            GetEyeLookPose(descriptor.customEyeLookSettings, direction, overrideDegrees, out left, out right);
        }

        private static void GetEyeLookPose(
            VRCAvatarDescriptor.CustomEyeLookSettings settings,
            EyeLookDirection direction,
            float? overrideDegrees,
            out Quaternion left,
            out Quaternion right)
        {
            var straight = settings.eyesLookingStraight;
            var look = GetRotations(settings, direction);
            var straightLeft = straight != null ? straight.left : Quaternion.identity;
            var straightRight = straight != null ? straight.right : Quaternion.identity;
            left = EyeLookRotation.Sanitize(look != null ? look.left : straightLeft);
            right = EyeLookRotation.Sanitize(look != null ? look.right : straightRight);
            if (overrideDegrees.HasValue)
            {
                left = EyeLookRotation.WithAngle(straightLeft, left, overrideDegrees.Value, direction);
                right = EyeLookRotation.WithAngle(straightRight, right, overrideDegrees.Value, direction);
            }
        }

        /// <summary>
        /// 左右の目のボーン。割り当てが無い側はnull
        /// </summary>
        public static void GetEyeBones(VRCAvatarDescriptor descriptor, out Transform left, out Transform right)
        {
            var settings = descriptor.customEyeLookSettings;
            left = settings.leftEye;
            right = settings.rightEye;
        }

        private static readonly EyeLookDirection[] EyeLookDirections =
        {
            EyeLookDirection.Up,
            EyeLookDirection.Down,
            EyeLookDirection.Left,
            EyeLookDirection.Right,
        };

        private static VRCAvatarDescriptor.CustomEyeLookSettings.EyeRotations GetRotations(
            VRCAvatarDescriptor.CustomEyeLookSettings settings,
            EyeLookDirection direction)
        {
            switch (direction)
            {
                case EyeLookDirection.Up:
                    return settings.eyesLookingUp;
                case EyeLookDirection.Down:
                    return settings.eyesLookingDown;
                case EyeLookDirection.Left:
                    return settings.eyesLookingLeft;
                default:
                    return settings.eyesLookingRight;
            }
        }

        private static void SetRotations(
            ref VRCAvatarDescriptor.CustomEyeLookSettings settings,
            EyeLookDirection direction,
            VRCAvatarDescriptor.CustomEyeLookSettings.EyeRotations rotations)
        {
            switch (direction)
            {
                case EyeLookDirection.Up:
                    settings.eyesLookingUp = rotations;
                    break;
                case EyeLookDirection.Down:
                    settings.eyesLookingDown = rotations;
                    break;
                case EyeLookDirection.Left:
                    settings.eyesLookingLeft = rotations;
                    break;
                default:
                    settings.eyesLookingRight = rotations;
                    break;
            }
        }

        /// <summary>
        /// Eye Lookの設定のうち、ネイティブFTで目を動かすかに関わるもの（仕様書5.7、I-07）
        /// </summary>
        public static EyeLookSettings ReadEyeLookSettings(VRCAvatarDescriptor descriptor)
        {
            if (descriptor == null)
            {
                return null;
            }

            var settings = descriptor.customEyeLookSettings;
            return new EyeLookSettings
            {
                Enabled = descriptor.enableEyeLook,
                // SDKの列挙体の型名に依らないよう、値で写す（値の並びはEyeGazeMode・EyelidTypeのコメントのとおり）
                GazeMode = (EyeGazeMode)Convert.ToInt32(settings.eyeGazeMode),
                EyelidType = (Domain.EyelidType)Convert.ToInt32(settings.eyelidType),
                HasEyeBones = settings.leftEye != null || settings.rightEye != null,
            };
        }

        /// <summary>
        /// Eye Lookの有効・無効、Eye Gaze Mode、Eyelids Typeを書く。ビルド用の複製にだけ使う
        /// </summary>
        public static void WriteEyeLookSettings(VRCAvatarDescriptor descriptor, EyeLookSettings value)
        {
            descriptor.enableEyeLook = value.Enabled;
            var settings = descriptor.customEyeLookSettings;
            settings.eyeGazeMode = ToEnum(settings.eyeGazeMode, (int)value.GazeMode);
            settings.eyelidType = ToEnum(settings.eyelidType, (int)value.EyelidType);
            descriptor.customEyeLookSettings = settings;
        }

        /// <summary>
        /// 型を書き先のフィールドから推論させて、整数を同じ列挙体の値にする
        /// </summary>
        private static T ToEnum<T>(T current, int value) where T : struct, Enum
        {
            return (T)Enum.ToObject(typeof(T), value);
        }

        private static float GetAngle(
            VRCAvatarDescriptor.CustomEyeLookSettings.EyeRotations straight,
            VRCAvatarDescriptor.CustomEyeLookSettings.EyeRotations rotations)
        {
            if (rotations == null)
            {
                return 0f;
            }

            var straightLeft = straight != null ? straight.left : Quaternion.identity;
            var straightRight = straight != null ? straight.right : Quaternion.identity;
            return Mathf.Max(
                EyeLookRotation.GetAngle(straightLeft, rotations.left),
                EyeLookRotation.GetAngle(straightRight, rotations.right));
        }
    }
}
