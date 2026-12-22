using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
using NativeFTManager.Domain;
#if KX_MA_NATIVE_FT
using nadena.dev.modular_avatar.core;
#endif

namespace NativeFTManager.Infra
{
    /// <summary>
    /// アバターにあるMA Native Facial Trackingのコンポーネントの設定を、まとめて読んだもの
    ///
    /// 複数のコンポーネントの内容を、Modular Avatarのパスがビルド時にDescriptorへ足す順に並べて持つ。
    /// SetとBehaviorは本製品の型へ写してあり、Modular Avatarの型は持たない
    /// </summary>
    internal sealed class MaNativeFtSettings
    {
        /// <summary>有効なコンポーネントの数</summary>
        public int ComponentCount;

        /// <summary>
        /// 「元のアバター設定をクリア」がオンのコンポーネントがあるか。
        /// 1つでもあると、Modular AvatarはDescriptorのFace Tracking Meshes・Set・Parameter Behaviorを空にしてから足す
        /// </summary>
        public bool ClearBaseConfiguration;

        /// <summary>足されるFace Tracking Meshes（解決できたもの。重複は除く）</summary>
        public readonly List<SkinnedMeshRenderer> Meshes = new List<SkinnedMeshRenderer>();

        /// <summary>足されるSet</summary>
        public readonly List<FaceTrackingSetData> Sets = new List<FaceTrackingSetData>();

        /// <summary>足されるParameter Behaviorの見積もり材料</summary>
        public readonly List<BuildEstimate.ExistingBehavior> Behaviors = new List<BuildEstimate.ExistingBehavior>();

        /// <summary>足されるParameter Behaviorが名前で参照するSet</summary>
        public readonly HashSet<string> SetNamesReferencedByBehaviors = new HashSet<string>();

        /// <summary>Use All Tracking Keysをオンにするコンポーネントがあるか</summary>
        public bool UseAllTrackingKeys;

        /// <summary>Eye Gazeの上書き。どのコンポーネントも指定していなければnull</summary>
        public EyeGazeMode? EyeGaze;

        /// <summary>
        /// Viseme Dampenの上書き。どのコンポーネントも指定していなければDoNotChange。
        /// 複数が指定していれば、Modular Avatarが最後に書くもの
        /// </summary>
        public VisemeDampenOverride VisemeDampen = VisemeDampenOverride.DoNotChange;

        public float VisemeDampenAmount;

        /// <summary>Viseme Dampenを指定しているコンポーネントのオブジェクト名</summary>
        public string VisemeDampenSourceName;

        /// <summary>コンポーネントが1つでもあるか</summary>
        public bool IsPresent => ComponentCount > 0;

        /// <summary>
        /// Viseme Dampenの指定が、本製品の指定と食い違うか。
        /// 本製品が「変更しない」のとき、またはMA側が指定していないときは食い違わない。
        /// 量は、弱めるモードのときだけ比べる
        /// </summary>
        public bool ConflictsWithVisemeDampen(VisemeDampenOverride mode, float amount)
        {
            if (mode == VisemeDampenOverride.DoNotChange || VisemeDampen == VisemeDampenOverride.DoNotChange)
            {
                return false;
            }

            if (mode != VisemeDampen)
            {
                return true;
            }

            return mode != VisemeDampenOverride.None && Mathf.Abs(amount - VisemeDampenAmount) > 1e-4f;
        }
    }

    /// <summary>
    /// Modular AvatarのMA Native Facial Tracking（ModularAvatarNativeFT）を読む
    ///
    /// このコンポーネントはModular Avatar 1.20.0で加わった。本製品の依存の下限はそれより古いので、
    /// asmdefのversionDefinesで1.20.0以降が入っているときだけ KX_MA_NATIVE_FT が定義され、型に触れるのはこのクラスだけにする。
    /// 無いときは、コンポーネントが1つも無いのと同じ結果を返す。
    ///
    /// Modular Avatarはビルド時に、コンポーネントの内容をDescriptorへ足す（NativeFacialTrackingConfigurationPass）。
    /// 本製品のApplyはその後で動くので、ビルドではDescriptorを読めば足りる。
    /// ここで読むのは、足される前の内容が要る場面、つまりインスペクタの見積もりと、ビルドのPrepareである。
    /// 読み方はModular Avatar 1.20.0のパスに合わせてある。Modular Avatarの側が変わったら、ここを直す
    /// </summary>
    internal static class MaNativeFtReader
    {
        /// <summary>入力名のうち、音量を表すもの（Modular Avatarの定数と同じ）</summary>
        private const string VoiceInputName = "Voice";

        /// <summary>Custom以外のBehaviorが受け取る入力の上限（Modular Avatarの定数と同じ）</summary>
        private const int MaxBehaviorInputs = 32;

        public static bool IsSupported
        {
            get
            {
#if KX_MA_NATIVE_FT
                return true;
#else
                return false;
#endif
            }
        }

        /// <summary>
        /// アバターの有効なコンポーネントをすべて読む。1つも無ければ、何も足さない設定を返す
        /// </summary>
        public static MaNativeFtSettings Read(GameObject avatarRoot)
        {
            var settings = new MaNativeFtSettings();
#if KX_MA_NATIVE_FT
            if (avatarRoot == null)
            {
                return settings;
            }

            var components = avatarRoot.GetComponentsInChildren<ModularAvatarNativeFT>(true)
                .Where(component => component != null && component.enabled)
                .ToArray();
            settings.ComponentCount = components.Length;

            var keyIndices = CreateIndices(FaceTrackingGroupTable.GetKeyNames());
            var visemeIndices = CreateIndices(GetVisemeInputNames());

            foreach (var component in components)
            {
                settings.ClearBaseConfiguration |= component.ClearBaseConfiguration;
                settings.UseAllTrackingKeys |= component.UseAllTrackingKeys;

                foreach (var reference in component.FaceTrackingMeshes)
                {
                    var renderer = Resolve(component, reference, avatarRoot);
                    if (renderer != null && !settings.Meshes.Contains(renderer))
                    {
                        settings.Meshes.Add(renderer);
                    }
                }

                foreach (var set in component.BlendshapeSets)
                {
                    if (set != null)
                    {
                        settings.Sets.Add(ToSetData(set, keyIndices, visemeIndices));
                    }
                }

                foreach (var behavior in component.ParameterBehaviors)
                {
                    if (behavior == null)
                    {
                        continue;
                    }

                    settings.Behaviors.Add(ToExistingBehavior(behavior, keyIndices, visemeIndices));
                    AddIfNotEmpty(settings.SetNamesReferencedByBehaviors, behavior.TargetBlendshapeSet);
                    AddIfNotEmpty(settings.SetNamesReferencedByBehaviors, behavior.WeightBlendshapeSet);
                }

                switch (component.EyeGaze)
                {
                    case ModularAvatarNativeFT.EyeGazeOverride.FaceTracking:
                        settings.EyeGaze = EyeGazeMode.FaceTracking;
                        break;
                    case ModularAvatarNativeFT.EyeGazeOverride.Both:
                        settings.EyeGaze = EyeGazeMode.Both;
                        break;
                }

                var dampen = ToVisemeDampen(component.VisemeDampen);
                if (dampen != VisemeDampenOverride.DoNotChange)
                {
                    settings.VisemeDampen = dampen;
                    settings.VisemeDampenAmount = Mathf.Clamp01(component.VisemeDampenAmount);
                    settings.VisemeDampenSourceName = component.gameObject.name;
                }
            }
#endif
            return settings;
        }

#if KX_MA_NATIVE_FT
        /// <summary>
        /// メッシュの参照を解決する。アバターの外を指すもの、Skinned Mesh Rendererが無いもの、
        /// メッシュが割り当てられていないものは、Modular Avatarも足さないのでnullにする
        /// </summary>
        private static SkinnedMeshRenderer Resolve(
            ModularAvatarNativeFT component,
            AvatarObjectReference reference,
            GameObject avatarRoot)
        {
            if (reference == null)
            {
                return null;
            }

            var target = reference.Get(component);
            if (target == null
                || (target != avatarRoot && !target.transform.IsChildOf(avatarRoot.transform)))
            {
                return null;
            }

            var renderer = target.GetComponent<SkinnedMeshRenderer>();
            return renderer != null && renderer.sharedMesh != null ? renderer : null;
        }

        /// <summary>
        /// 「入力名・シェイプ名・倍率」の行の並びを、キーとビゼームの番号を添字にした配列へ写す。
        /// 同じ入力の行が複数あれば後の行が勝つ。ただしシェイプ名が空の行は、すでに名前のある対応を上書きしない
        /// </summary>
        private static FaceTrackingSetData ToSetData(
            ModularAvatarNativeFT.BlendshapeSet source,
            Dictionary<string, int> keyIndices,
            Dictionary<string, int> visemeIndices)
        {
            var data = FaceTrackingSetData.CreateEmpty(source.Name ?? string.Empty, source.DefaultWeight);
            foreach (var mapping in source.Mappings)
            {
                if (mapping == null)
                {
                    continue;
                }

                var inputName = mapping.InputName ?? string.Empty;
                if (keyIndices.TryGetValue(inputName, out var keyIndex))
                {
                    Copy(mapping, data.BlendShapeNames, data.BlendShapeMultipliers, keyIndex);
                }
                else if (visemeIndices.TryGetValue(inputName, out var visemeIndex))
                {
                    Copy(mapping, data.VisemeBlendShapeNames, data.VisemeBlendShapeMultipliers, visemeIndex);
                }
            }

            return data;
        }

        private static void Copy(
            ModularAvatarNativeFT.BlendshapeMapping mapping,
            string[] names,
            float[] multipliers,
            int index)
        {
            var name = mapping.BlendshapeName ?? string.Empty;
            if (name.Length == 0 && (mapping.Multiplier == 1f || !string.IsNullOrEmpty(names[index])))
            {
                return;
            }

            names[index] = name;
            multipliers[index] = mapping.Multiplier;
        }

        private static BuildEstimate.ExistingBehavior ToExistingBehavior(
            ModularAvatarNativeFT.ParameterBehavior source,
            Dictionary<string, int> keyIndices,
            Dictionary<string, int> visemeIndices)
        {
            if (source.Combine == ModularAvatarNativeFT.BehaviorCombine.Custom)
            {
                return new BuildEstimate.ExistingBehavior(
                    source.TargetBlendshape ?? string.Empty, 0, source.Expression ?? string.Empty);
            }

            int inputs = source.Inputs.Count(input =>
                input != null
                && (input.InputName == VoiceInputName
                    || keyIndices.ContainsKey(input.InputName ?? string.Empty)
                    || visemeIndices.ContainsKey(input.InputName ?? string.Empty)));
            return new BuildEstimate.ExistingBehavior(
                source.TargetBlendshape ?? string.Empty, Mathf.Min(inputs, MaxBehaviorInputs), null);
        }

        private static VisemeDampenOverride ToVisemeDampen(ModularAvatarNativeFT.VisemeDampenOverride value)
        {
            switch (value)
            {
                case ModularAvatarNativeFT.VisemeDampenOverride.None:
                    return VisemeDampenOverride.None;
                case ModularAvatarNativeFT.VisemeDampenOverride.DampenVisemes:
                    return VisemeDampenOverride.DampenVisemes;
                case ModularAvatarNativeFT.VisemeDampenOverride.DampenTracking:
                    return VisemeDampenOverride.DampenTracking;
                default:
                    return VisemeDampenOverride.DoNotChange;
            }
        }

        /// <summary>
        /// ビゼームの入力名（ビゼームの番号順）。Modular AvatarがSetの行の入力名に使うのと同じ、SDKの名前
        /// </summary>
        private static IReadOnlyList<string> GetVisemeInputNames()
        {
            var names = new string[FaceTrackingGroupTable.VisemeCount];
            for (int i = 0; i < names.Length; i++)
            {
                names[i] = VRCAvatarDescriptor.GetFaceTrackingVisemeInputName((VRCAvatarDescriptor.Viseme)i);
            }

            return names;
        }

        private static Dictionary<string, int> CreateIndices(IReadOnlyList<string> names)
        {
            var indices = new Dictionary<string, int>(System.StringComparer.Ordinal);
            for (int i = 0; i < names.Count; i++)
            {
                indices[names[i]] = i;
            }

            return indices;
        }

        private static void AddIfNotEmpty(HashSet<string> names, string name)
        {
            if (!string.IsNullOrEmpty(name))
            {
                names.Add(name);
            }
        }
#endif
    }
}
