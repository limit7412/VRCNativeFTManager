using System;
using System.Collections.Generic;
using System.Linq;

namespace NativeFTManager.Domain
{
    /// <summary>
    /// Lip SyncをFace Tracking経由にする上書きの結果
    /// </summary>
    internal enum LipSyncOverrideOutcome
    {
        /// <summary>Lip SyncがViseme Blend Shapeではないので、何もしない</summary>
        NotNeeded,

        /// <summary>モードを切り替える。既存のSetにビゼームの対応があるので、Setは足さない</summary>
        SwitchOnly,

        /// <summary>モードを切り替え、Lip Syncのビゼームを写したSetを足す</summary>
        SwitchWithSet,

        /// <summary>導入されているSDKにViseme Blend Shape Face Trackingが無い</summary>
        ModeUnavailable,

        /// <summary>Lip Syncに写せるビゼームが無い</summary>
        NoVisemes,

        /// <summary>Lip SyncのメッシュをFace Tracking Meshesへ加えられない（上限に達している）</summary>
        MeshLimitReached,
    }

    /// <summary>
    /// Lip SyncのモードをViseme Blend ShapeからViseme Blend Shape Face Trackingへ上書きする判定（仕様書5.7）
    ///
    /// Viseme Blend Shape Face Trackingでは、音声の口パクはDescriptorのLip Syncの欄ではなく、
    /// Blendshapes Setのビゼームの対応を通して動く。DescriptorのViseme Dampen（口のトラッキングと口パクの
    /// 重なりを弱める）はこのモードでしか働かない。モードだけを切り替えると口パクが止まるので、
    /// Lip Syncのビゼームを写したSetを一緒に足す
    /// </summary>
    internal static class LipSyncFaceTracking
    {
        /// <summary>上書きの対象にするLip Syncのモード（VRC_AvatarDescriptor.LipSyncStyleの名前）</summary>
        public const string SourceModeName = "VisemeBlendShape";

        /// <summary>上書き後のLip Syncのモード</summary>
        public const string TargetModeName = "VisemeBlendShapeFaceTracking";

        /// <summary>
        /// ビゼームを写すSetの名前。本製品の接頭辞を付け、キーの対応は持たせない。
        /// Setのビゼームの対応はSetの重みを受けない（確認項目11）ので、トグルや感度で口パクの強さは変わらない。
        /// 分割したLipのSetへ入れると感度の倍率がビゼームにも掛かるため、別のSetにする
        /// </summary>
        public const string SetName = NativeFTManagerParameterNames.SetPrefix + "Visemes";

        /// <summary>SDKの faceTrackingMeshes が有効と見なす件数の上限</summary>
        public const int FaceTrackingMeshLimit = 16;

        /// <summary>
        /// 上書きで行うことを決める
        /// </summary>
        /// <param name="lipSyncModeName">DescriptorのLip Syncのモードの名前</param>
        /// <param name="targetModeAvailable">SDKにViseme Blend Shape Face Trackingがあるか</param>
        /// <param name="sets">Descriptorへ書くSet</param>
        /// <param name="copyableVisemeCount">Lip Syncのビゼームのうち、メッシュにあって写せる数</param>
        /// <param name="meshNeedsRegistration">Lip Syncのメッシュがあり、Face Tracking Meshesにまだ入っていないか</param>
        /// <param name="faceTrackingMeshCount">Face Tracking Meshesの件数（空きの判定に使う）</param>
        public static LipSyncOverrideOutcome Decide(
            string lipSyncModeName,
            bool targetModeAvailable,
            IEnumerable<FaceTrackingSetData> sets,
            int copyableVisemeCount,
            bool meshNeedsRegistration,
            int faceTrackingMeshCount)
        {
            if (lipSyncModeName != SourceModeName)
            {
                return LipSyncOverrideOutcome.NotNeeded;
            }

            if (!targetModeAvailable)
            {
                return LipSyncOverrideOutcome.ModeUnavailable;
            }

            // 利用者かGeneratorがSetにビゼームを書いているなら、その対応を使う。重ねて足すと同じ口パクが二重に掛かる
            bool setsHaveVisemes = HasVisemes(sets);
            if (!setsHaveVisemes && copyableVisemeCount <= 0)
            {
                return LipSyncOverrideOutcome.NoVisemes;
            }

            // 切り替えるときはLip Syncのメッシュを必ず加えるので、既存の対応を使う場合も空きを確かめる
            if (meshNeedsRegistration && faceTrackingMeshCount >= FaceTrackingMeshLimit)
            {
                return LipSyncOverrideOutcome.MeshLimitReached;
            }

            return setsHaveVisemes ? LipSyncOverrideOutcome.SwitchOnly : LipSyncOverrideOutcome.SwitchWithSet;
        }

        /// <summary>Setのどれかにビゼームの対応があるか</summary>
        public static bool HasVisemes(IEnumerable<FaceTrackingSetData> sets)
        {
            return (sets ?? Enumerable.Empty<FaceTrackingSetData>())
                .Where(set => set != null)
                .Any(set => Enumerable.Range(0, FaceTrackingGroupTable.VisemeCount)
                    .Any(viseme => set.GetVisemeBlendShapeName(viseme) != null));
        }

        /// <summary>
        /// Lip Syncのビゼームのうち写せるもの。ビゼームの番号を添字にし、未設定のものとメッシュに無いものは空にする
        /// </summary>
        /// <param name="lipSyncVisemes">DescriptorのLip Syncのビゼーム（ビゼームの番号順）</param>
        /// <param name="existsOnMesh">Lip Syncのメッシュにそのシェイプがあるか</param>
        public static string[] SelectVisemes(IReadOnlyList<string> lipSyncVisemes, Func<string, bool> existsOnMesh)
        {
            var names = new string[FaceTrackingGroupTable.VisemeCount];
            for (int i = 0; i < names.Length; i++)
            {
                string name = lipSyncVisemes != null && i < lipSyncVisemes.Count ? lipSyncVisemes[i] : null;
                bool usable = !string.IsNullOrEmpty(name) && existsOnMesh != null && existsOnMesh(name);
                names[i] = usable ? name : string.Empty;
            }

            return names;
        }

        /// <summary>ビゼームだけを持つSet。重みは1で、切り替えの対象にしない</summary>
        public static FaceTrackingSetData CreateSet(string[] visemes)
        {
            var set = FaceTrackingSetData.CreateEmpty(SetName, 1f);
            for (int i = 0; i < set.VisemeBlendShapeNames.Length && i < visemes.Length; i++)
            {
                set.VisemeBlendShapeNames[i] = visemes[i] ?? string.Empty;
            }

            return set;
        }
    }
}
