using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
using nadena.dev.modular_avatar.core;
using NativeFTManager.Domain;

namespace NativeFTManager.Infra
{
    /// <summary>
    /// 警告の判定に使う事実をアバターから集める
    ///
    /// 非アクティブなオブジェクトも走査対象に含める。導入直後にオフのまま置かれたプレハブを
    /// 未導入と誤検出しないため
    /// </summary>
    internal static class AvatarScanner
    {
        /// <summary>FE-JsT Bridgeのコンポーネントの型名。型は参照しない（仕様書10.2）</summary>
        private const string JsTBridgeComponentType = "FEJsTBridge.FEJsTBridgeComponent";

        /// <summary>Avatar Optimizerのコンポーネントの名前空間。型は参照しない</summary>
        private const string AaoNamespace = "Anatawa12.AvatarOptimizer";

        /// <summary>VRCFuryのコンポーネントの型名。型は参照しない</summary>
        private const string VrcFuryComponentType = "VF.Model.VRCFury";

        public static AvatarFacts Scan(
            GameObject avatarRoot,
            NativeFTManagerComponent component,
            ToggleSet toggles,
            MenuHierarchy menu = null)
        {
            var publishedParameters = toggles.Dynamic;
            var descriptor = avatarRoot != null ? avatarRoot.GetComponent<VRCAvatarDescriptor>() : null;
            var suppression = component.faceEmoSuppression;
            var facts = new AvatarFacts
            {
                FaceEmoSuppressionEnabled = suppression != null && suppression.enabled,
                FaceEmoSuppressionNeverEngaged = suppression != null && suppression.enabled
                    && SuppressionTrigger.Build(suppression.trigger, toggles).IsNeverEngaged,
                AutoSetShapeKeys = component.autoSetShapeKeys,
                Generator = GeneratorAccess.IsInstalled ? GeneratorPresence.None : GeneratorPresence.NotInstalled,
                SetUseAllTrackingKeys = component.setUseAllTrackingKeys,
                // MA Native Facial Trackingがビルド時にオンにする分も、オンとして扱う
                DescriptorUseAllTrackingKeys = FaceTrackingDescriptorAccess.GetUseAllTrackingKeys(descriptor)
                                               || MaNativeFtReader.Read(avatarRoot).UseAllTrackingKeys,
                // 可動域の上書きが有効なら、ビルドで書き込む角度でW-07を判定する
                EyeLookAngles = EyeLookRange.GetEffectiveAngles(
                    FaceTrackingDescriptorAccess.GetEyeLookAngles(descriptor),
                    component.eyeLookRange),
                Menu = menu,
            };

            if (avatarRoot == null)
            {
                return facts;
            }

            var behaviours = avatarRoot.GetComponentsInChildren<MonoBehaviour>(true).Where(b => b != null).ToArray();

            facts.HasJsTBridge = behaviours.Any(b => b.GetType().FullName == JsTBridgeComponentType);

            if (behaviours.Any(b => IsInNamespace(b.GetType(), AaoNamespace)))
            {
                facts.Aao = GetAaoSupport();
            }

            if (GeneratorAccess.IsPresent(avatarRoot))
            {
                facts.Generator = GeneratorPresence.Present;
                facts.GeneratorSetWriteEnabled = GeneratorAccess.IsSetWriteEnabled(avatarRoot);
            }

            facts.GeneratorNeeded = facts.Generator != GeneratorPresence.Present
                                    && !HasOtherFaceTrackingSource(avatarRoot, descriptor);

            var ownHolders = avatarRoot.GetComponentsInChildren<Transform>(true)
                .Where(t => t.name == GeneratedObjectsInstaller.HolderObjectName)
                .ToArray();
            var maParameterNames = avatarRoot.GetComponentsInChildren<ModularAvatarParameters>(true)
                .Where(p => p != null && !ownHolders.Contains(p.transform))
                .SelectMany(p => p.parameters.Select(config => config.nameOrPrefix))
                .Where(name => !string.IsNullOrEmpty(name))
                .ToArray();

            var controllerParameterNames = CollectControllerParameterNames(avatarRoot, descriptor).ToArray();
            facts.HasFaceEmo = controllerParameterNames.Any(names => names.Contains(FaceEmoParameterNames.ForceBypassEnable));

            // Jerry'sにはVRCFury版があり、8.0系はVRCFury版だけなので、VRCFuryが参照するコントローラも判定に加える
            var jerrysControllerParameterNames = controllerParameterNames
                .Concat(CollectVrcFuryControllerParameterNames(behaviours))
                .ToArray();
            var objectNames = avatarRoot.GetComponentsInChildren<Transform>(true).Select(t => t.name).ToArray();
            facts.JerrysEvidence = JerrysDetection.Detect(jerrysControllerParameterNames, maParameterNames, objectNames);
            facts.JerrysNativeEvidence = JerrysDetection.DetectNative(jerrysControllerParameterNames, objectNames);

            var sensitivityParameters = toggles.Sensitivity.Channels.Select(SensitivityConfig.GetParameterName).ToArray();
            var published = new HashSet<string>(
                publishedParameters.Select(toggle => toggle.ParameterName).Concat(sensitivityParameters));
            facts.ConflictingParameters = maParameterNames.Where(published.Contains).Distinct().ToArray();

            // Floatは同期に8bitを使う
            facts.PublishedSyncedBits = publishedParameters.Count + sensitivityParameters.Length * 8;
            facts.OtherSyncedBits = EstimateOtherSyncedBits(avatarRoot, descriptor, ownHolders, published);

            return facts;
        }

        /// <summary>
        /// Generatorを使わずに顔を動かす手段がアバターにあるか。
        /// DescriptorにBlendshapes Setがある、本製品の対応表でARKit名・UE名のシェイプキーからSetを作れる、
        /// MA Native Facial Trackingのコンポーネントがある、のどれかで真。
        /// MAのコンポーネントは中身を見ない。利用者がMAでFTを設定すると決めたアバターとして扱う
        /// </summary>
        private static bool HasOtherFaceTrackingSource(GameObject avatarRoot, VRCAvatarDescriptor descriptor)
        {
            if (MaNativeFtReader.Read(avatarRoot).IsPresent)
            {
                return true;
            }

            return FaceTrackingDescriptorAccess.ReadSets(descriptor).Count > 0
                   || ShapeMappedSetReader.Read(descriptor) != null;
        }

        /// <summary>
        /// 本製品以外の同期パラメーターのbit数の見込み（W-13）。
        /// DescriptorのExpression Parametersと、ほかのMA Parametersの同期するものを名前で重複を除いて数える。
        /// MAの自動リネームや、他のNDMFプラグインがビルド中に足すものは数えられないので目安である
        /// </summary>
        private static int EstimateOtherSyncedBits(
            GameObject avatarRoot,
            VRCAvatarDescriptor descriptor,
            Transform[] ownHolders,
            HashSet<string> published)
        {
            var bits = new Dictionary<string, int>();

            var expressionParameters = descriptor != null ? descriptor.expressionParameters : null;
            if (expressionParameters != null && expressionParameters.parameters != null)
            {
                foreach (var parameter in expressionParameters.parameters)
                {
                    if (parameter == null || string.IsNullOrEmpty(parameter.name) || !parameter.networkSynced)
                    {
                        continue;
                    }

                    bits[parameter.name] = parameter.valueType == VRC.SDK3.Avatars.ScriptableObjects.VRCExpressionParameters.ValueType.Bool ? 1 : 8;
                }
            }

            foreach (var component in avatarRoot.GetComponentsInChildren<ModularAvatarParameters>(true))
            {
                if (component == null || ownHolders.Contains(component.transform))
                {
                    continue;
                }

                foreach (var config in component.parameters)
                {
                    if (string.IsNullOrEmpty(config.nameOrPrefix) || config.isPrefix || config.localOnly
                        || config.syncType == ParameterSyncType.NotSynced)
                    {
                        continue;
                    }

                    // 内部パラメーターはコンポーネントごとに別名へ変わるので、名前が同じでも別に数える
                    var key = config.internalParameter
                        ? config.nameOrPrefix + "#" + component.GetInstanceID()
                        : config.nameOrPrefix;
                    bits[key] = config.syncType == ParameterSyncType.Bool ? 1 : 8;
                }
            }

            return bits.Where(entry => !published.Contains(entry.Key)).Sum(entry => entry.Value);
        }

        /// <summary>
        /// AAOの版とSDKの版から、AAOのネイティブFT対応が効くかを決める。
        /// 版はasmdefのversionDefinesで判定する（仕様書11章）
        /// </summary>
        private static AaoPresence GetAaoSupport()
        {
#if !KX_AAO_NATIVE_FT
            return AaoPresence.Outdated;
#elif !KX_VRC_SDK_AAO_FT
            return AaoPresence.SdkTooOld;
#else
            return AaoPresence.Supported;
#endif
        }

        private static bool IsInNamespace(System.Type type, string name)
        {
            var ns = type.Namespace;
            return ns != null && (ns == name || ns.StartsWith(name + ".", System.StringComparison.Ordinal));
        }

        /// <summary>
        /// Merge Animatorのコントローラに加え、Descriptorに直接設定されたコントローラも集める。
        /// Jerry'sをDescriptorのFXへ直接入れる導入方法もあるため
        /// </summary>
        private static IEnumerable<IReadOnlyCollection<string>> CollectControllerParameterNames(
            GameObject avatarRoot,
            VRCAvatarDescriptor descriptor)
        {
            if (descriptor != null && descriptor.customizeAnimationLayers && descriptor.baseAnimationLayers != null)
            {
                foreach (var layer in descriptor.baseAnimationLayers)
                {
                    var controller = layer.isDefault ? null : Resolve(layer.animatorController);
                    if (controller != null)
                    {
                        yield return controller.parameters.Select(parameter => parameter.name).ToArray();
                    }
                }
            }

            foreach (var mergeAnimator in avatarRoot.GetComponentsInChildren<ModularAvatarMergeAnimator>(true))
            {
                var controller = Resolve(mergeAnimator != null ? mergeAnimator.animator : null);
                if (controller != null)
                {
                    yield return controller.parameters.Select(parameter => parameter.name).ToArray();
                }
            }
        }

        /// <summary>
        /// VRCFuryのコンポーネントが参照するコントローラのパラメーター名を集める。
        /// VRCFuryの型は参照できないので、シリアライズされたプロパティからコントローラへの参照を拾う
        /// </summary>
        private static IEnumerable<IReadOnlyCollection<string>> CollectVrcFuryControllerParameterNames(
            IEnumerable<MonoBehaviour> behaviours)
        {
            foreach (var behaviour in behaviours)
            {
                if (behaviour.GetType().FullName != VrcFuryComponentType)
                {
                    continue;
                }

                var controllers = new HashSet<AnimatorController>();
                using (var serialized = new SerializedObject(behaviour))
                {
                    var property = serialized.GetIterator();
                    var enterChildren = true;
                    while (property.Next(enterChildren))
                    {
                        // Jerry's 8.0系のFullControllerはシェイプ名や式の長い配列を持つ。参照を含まない配列には入らない
                        enterChildren = !IsPrimitiveArray(property);
                        if (property.propertyType != SerializedPropertyType.ObjectReference)
                        {
                            continue;
                        }

                        var controller = Resolve(property.objectReferenceValue as RuntimeAnimatorController);
                        if (controller != null)
                        {
                            controllers.Add(controller);
                        }
                    }
                }

                foreach (var controller in controllers)
                {
                    yield return controller.parameters.Select(parameter => parameter.name).ToArray();
                }
            }
        }

        private static bool IsPrimitiveArray(SerializedProperty property)
        {
            if (property.propertyType == SerializedPropertyType.String)
            {
                return true;
            }

            if (!property.isArray)
            {
                return false;
            }

            switch (property.arrayElementType)
            {
                case "string":
                case "int":
                case "float":
                case "bool":
                case "char":
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>Override Controllerは元のコントローラまで辿る</summary>
        private static AnimatorController Resolve(RuntimeAnimatorController runtimeController)
        {
            var visited = new HashSet<RuntimeAnimatorController>();
            while (runtimeController != null && visited.Add(runtimeController))
            {
                if (runtimeController is AnimatorController controller)
                {
                    return controller;
                }

                if (runtimeController is AnimatorOverrideController overrideController)
                {
                    runtimeController = overrideController.runtimeAnimatorController;
                    continue;
                }

                return null;
            }

            return null;
        }
    }
}
