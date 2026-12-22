using System;
using System.Collections.Generic;
using System.Linq;

namespace NativeFTManager.Domain
{
    /// <summary>
    /// アバターにJerry's Face Tracking Templatesが残っているかの判定（仕様書5.8、W-27、W-28）
    ///
    /// Jerry'sの型は参照せず、載っているものの名前で判定する。
    /// Jerry'sには、VRCFTのOSCで動く従来版（7系まで。8.0系ではDeprecatedへ移った）と、
    /// VRChatのネイティブFace Trackingで動く8.0系のプレハブがあり、併用したときに起きることが違うので分けて判定する。
    ///
    /// 従来版（W-27）: Use All Tracking Keysのアバターでは、VRCFTが従来のパラメーターを送らないのでJerry'sは止まり、
    /// 同期bitとFXレイヤーだけが残る。さらに保存されたEyeTrackingActiveでMA_EyeRotationが目をAnimationへ切り替え、
    /// ネイティブの視線を止める。
    ///
    /// 8.0系（W-28）: VRCFuryのFullControllerが、本製品のパスより後でBlendshapes SetとParameter BehaviorsをDescriptorへ足す。
    /// そのSetは本製品が分割した後に加わるので、本製品のトグル、感度、表情補正の対象にならない
    /// </summary>
    internal static class JerrysDetection
    {
        /// <summary>Jerry'sのFXが宣言するパラメーター（FE-JsT Bridgeの判定と同じ組）</summary>
        internal const string FacialExpressionsDisabled = "FacialExpressionsDisabled";
        internal const string EyeTrackingActive = "EyeTrackingActive";

        /// <summary>VRCFTの従来パラメーターの接頭辞</summary>
        internal const string VrcftParameterPrefix = "FT/v2/";

        /// <summary>8.0系のFX（FX_FT_States）が、FacialExpressionsDisabledと合わせて宣言するパラメーター</summary>
        internal const string UserFaceTracking = "UserFaceTracking";

        /// <summary>
        /// 従来版のプレハブと、その一部として置かれるオブジェクトの名前（前方一致）。
        /// 8.0系で付いた「 - Deprecated」の接尾辞も前方一致で拾う
        /// </summary>
        private static readonly string[] ObjectNamePrefixes =
        {
            "MA_UE_VRCFT",
            "MA_UE_TongueSteps_VRCFT",
            "MA_ARKit_VRCFT",
            "MA_SRanipal_VRCFT",
            "MA_EyeRotation",
            "VF_UE_VRCFT",
            "VF_UE_TongueSteps_VRCFT",
            "VF_ARKit_VRCFT",
            "VF_SRanipal_VRCFT",
            "VF_EyeRotation",
        };

        /// <summary>
        /// 8.0系のプレハブの名前（前方一致）。VF_FT_UEはVF_FT_UE_TongueStepsも拾う
        /// </summary>
        private static readonly string[] NativeObjectNamePrefixes =
        {
            "VF_FT_UE",
            "VF_FT_ARKit",
            "VF_FT_SRanipal",
            "VF_FT_EyeRotation",
        };

        /// <summary>
        /// 従来版の判定の根拠を返す。見つからなければ空
        /// </summary>
        /// <param name="controllerParameterNames">アバターに入るコントローラ（Descriptor、Merge Animator、VRCFury）ごとのパラメーター名</param>
        /// <param name="maParameterNames">アバターのMA Parametersに並ぶパラメーター名</param>
        /// <param name="objectNames">アバター内のGameObjectの名前</param>
        public static IReadOnlyList<string> Detect(
            IEnumerable<IReadOnlyCollection<string>> controllerParameterNames,
            IEnumerable<string> maParameterNames,
            IEnumerable<string> objectNames)
        {
            var evidence = new List<string>();

            foreach (var names in controllerParameterNames ?? Array.Empty<IReadOnlyCollection<string>>())
            {
                if (names != null && names.Contains(FacialExpressionsDisabled) && names.Contains(EyeTrackingActive))
                {
                    evidence.Add(FacialExpressionsDisabled);
                    break;
                }
            }

            var vrcft = (maParameterNames ?? Array.Empty<string>())
                .FirstOrDefault(name => name != null && name.StartsWith(VrcftParameterPrefix, StringComparison.Ordinal));
            if (vrcft != null)
            {
                evidence.Add(vrcft);
            }

            AddMatchingObjectNames(evidence, objectNames, ObjectNamePrefixes);

            return evidence;
        }

        /// <summary>
        /// 8.0系（ネイティブFace Tracking版）の判定の根拠を返す。見つからなければ空
        /// </summary>
        /// <param name="controllerParameterNames">アバターに入るコントローラ（Descriptor、Merge Animator、VRCFury）ごとのパラメーター名</param>
        /// <param name="objectNames">アバター内のGameObjectの名前</param>
        public static IReadOnlyList<string> DetectNative(
            IEnumerable<IReadOnlyCollection<string>> controllerParameterNames,
            IEnumerable<string> objectNames)
        {
            var evidence = new List<string>();

            foreach (var names in controllerParameterNames ?? Array.Empty<IReadOnlyCollection<string>>())
            {
                // 従来版のFXはUserFaceTrackingを宣言しないので、従来版とは重ならない
                if (names != null && names.Contains(FacialExpressionsDisabled) && names.Contains(UserFaceTracking))
                {
                    evidence.Add(UserFaceTracking);
                    break;
                }
            }

            AddMatchingObjectNames(evidence, objectNames, NativeObjectNamePrefixes);

            return evidence;
        }

        private static void AddMatchingObjectNames(
            List<string> evidence,
            IEnumerable<string> objectNames,
            string[] prefixes)
        {
            foreach (var name in objectNames ?? Array.Empty<string>())
            {
                if (name == null)
                {
                    continue;
                }

                if (prefixes.Any(prefix => name.StartsWith(prefix, StringComparison.Ordinal))
                    && !evidence.Contains(name))
                {
                    evidence.Add(name);
                }
            }
        }
    }
}
