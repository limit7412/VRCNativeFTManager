using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
using NativeFTManager.Domain;
using NativeFTManager.Infra;

namespace NativeFTManager.UseCase
{
    /// <summary>
    /// インスペクタに出す状態と警告（仕様書6.4の1と2）
    ///
    /// ビルドと同じ判定をシーンのアバターに対して行う。
    /// GeneratorのSetはビルド中にしか存在しないので、Setの有無はGeneratorの設定から見込む。
    /// MA Native Facial TrackingのコンポーネントがDescriptorへ足す分は、Modular Avatarと同じ規則で足した見込み
    /// （FaceTrackingSnapshot）を読む。シーンのDescriptorだけを読むと、ビルド結果と食い違うためである
    /// </summary>
    internal static class InspectUseCase
    {
        internal sealed class Report
        {
            public bool HasAvatar;
            public int SetCount;
            public int AssignedKeyCount;
            public bool UseAllTrackingKeys;
            public GeneratorPresence Generator;
            public bool GeneratorSetWriteEnabled;

            /// <summary>アバターがGeneratorを必要としているか（AvatarFacts.GeneratorNeeded）</summary>
            public bool GeneratorNeeded;
            public readonly List<Diagnostic> Diagnostics = new List<Diagnostic>();

            /// <summary>ビルド結果の見積もり（F-13）。アバターが無ければnull</summary>
            public BuildEstimate Estimate;

            /// <summary>表情補正の計画。見積もりと規則の一覧の表示に使う</summary>
            public CorrectionPlan Corrections = CorrectionPlan.Empty;

            /// <summary>カスタム補正を規則にした結果。一覧の各項目に状態を出すのに使う</summary>
            public CustomCorrectionSet CustomCorrections = CustomCorrectionSet.Empty;

            /// <summary>GeneratorのSetがビルド中にしか無く、見積もりに入っていないか</summary>
            public bool EstimateExcludesGenerator;

            /// <summary>ヒエラルキーから読んだメニュー。ビルド時にメニューを作るコンポーネントではnull</summary>
            public MenuHierarchy Menu;

            /// <summary>アバターのDescriptor</summary>
            public VRCAvatarDescriptor Descriptor;

            /// <summary>Eye LookをFT向けに直す内容（W-21）。直す必要が無ければnull</summary>
            public EyeLookCorrection EyeLookCorrection;

            /// <summary>MA Native Facial Trackingが足す分を含めた、Face Trackingの設定の見込み。アバターが無ければnull</summary>
            public FaceTrackingSnapshot Snapshot;

            /// <summary>
            /// DescriptorとMA Native Facial TrackingにあるSetの扱い。インスペクタの一覧に出す。
            /// ビルド中にしか無いSet（Generatorのものと、本製品が作るもの）は含まない
            /// </summary>
            public IReadOnlyList<SetTreatmentDecision> SetTreatments = new SetTreatmentDecision[0];
        }

        public static Report Inspect(NativeFTManagerComponent component)
        {
            var report = new Report();
            var avatarRoot = FindAvatarRoot(component);
            if (avatarRoot == null)
            {
                report.Diagnostics.Add(new Diagnostic(DiagnosticCodes.OutsideAvatar));
                return report;
            }

            report.HasAvatar = true;

            var menu = ComponentSettings.ReadMenu(component, avatarRoot);
            report.Menu = menu;
            var toggles = ComponentSettings.ResolveToggles(component, menu);
            var facts = AvatarScanner.Scan(avatarRoot, component, toggles, menu);
            report.Diagnostics.AddRange(AvatarDiagnostics.Evaluate(facts));

            var descriptor = avatarRoot.GetComponent<VRCAvatarDescriptor>();
            var snapshot = FaceTrackingSnapshot.Read(descriptor, MaNativeFtReader.Read(avatarRoot));
            report.Snapshot = snapshot;
            var sets = snapshot.Sets;

            // Setの扱いは、DescriptorとMA Native Facial TrackingにあるSetについて決める。
            // この後で足す、本製品が作るSetは顔のSetなので、一覧には出さない
            var meshes = snapshot.Meshes;
            var faceShapes = meshes.GetFaceShapeNames();
            var excluded = new HashSet<string>(component.excludedSetNames ?? new List<string>());
            report.SetTreatments = SetTreatmentPlanner.Decide(
                sets,
                faceShapes,
                meshes.GetOtherShapeNames(),
                excluded,
                component.faceSetNames,
                component.linkedOnlySetNames);
            var linkedOnly = SetTreatmentPlanner.GetLinkedOnlyNames(report.SetTreatments);

            // ビルドと同じく、顔を動かすSetもGeneratorのコンポーネントも無ければメッシュのシェイプからSetを作れるか見る（仕様書5.1）。
            // ビルド中に他のツールが加えるシェイプは、ここでは読めない。
            // 「ARKitをUEに変換」はメッシュを作るのでここではなぞらない。変換しても割り当たるキーの数は変わらない
            bool hasFaceSet = faceShapes != null
                ? SetTreatmentPlanner.HasFaceSet(sets, faceShapes)
                : sets.Count > 0;
            if (!hasFaceSet && facts.Generator != GeneratorPresence.Present && component.autoSetShapeKeys)
            {
                var mapped = ShapeMappedSetReader.Read(meshes);
                if (mapped != null)
                {
                    sets.Add(mapped.Set);

                    // ビルドは、Setを作るのに読んだメッシュをFace Tracking Meshesへ加える（ShapeMappedSetReader.AddToDescriptor）。
                    // 見積もりはRendererごとに数えるので、ここでも加えた後のメッシュで数える
                    meshes = new FaceTrackingMeshSet(
                        meshes.TrackingRenderers.Concat(
                            mapped.Renderers.Where(renderer => !meshes.TrackingRenderers.Contains(renderer))).ToArray(),
                        meshes.LipSyncRenderer,
                        meshes.LipSyncUsesVisemeShapes);
                }
            }

            // ビルドと同じ判定で、Eye LookがFTの目を使わない設定なら知らせる（W-21）。
            // ビルド時は複製で直す（I-07）。インスペクタのボタンでシーンのDescriptorも直せる。
            // MA Native Facial TrackingがEye Gazeを上書きするなら、その後の設定で判定する
            report.Descriptor = descriptor;
            report.EyeLookCorrection = EyeLookSetup.Plan(
                ReadEyeLookSettings(descriptor, snapshot.Ma),
                sets.Where(set => set.Name == null || !linkedOnly.Contains(set.Name)));
            if (report.EyeLookCorrection != null)
            {
                report.Diagnostics.Add(
                    new Diagnostic(DiagnosticCodes.EyeLookNotFaceTracking, EyeLookSetup.Describe(report.EyeLookCorrection)));
            }

            report.SetCount = sets.Count;
            foreach (var set in sets)
            {
                report.AssignedKeyCount += set.AssignedKeyCount;
            }

            report.UseAllTrackingKeys = facts.DescriptorUseAllTrackingKeys;
            report.Generator = facts.Generator;
            report.GeneratorSetWriteEnabled = facts.GeneratorSetWriteEnabled;
            report.GeneratorNeeded = facts.GeneratorNeeded;

            bool generatorWillWrite = facts.Generator == GeneratorPresence.Present
                                      && (component.autoSetShapeKeys
                                          || facts.GeneratorSetWriteEnabled);
            if (sets.Count == 0 && !generatorWillWrite)
            {
                report.Diagnostics.Insert(0, new Diagnostic(DiagnosticCodes.NoSets));
            }

            // 古い版のGeneratorはModular Avatarより前にSetを書くので、「元のアバター設定をクリア」で消える。
            // Setの書き込みをModular Avatarの後で行う版では消えないので、警告しない。
            // ビルドでは、Setが実際に無かったときに同じ警告を出す
            if (generatorWillWrite
                && snapshot.Ma.ClearBaseConfiguration
                && !GeneratorAccess.WritesSetAfterModularAvatar)
            {
                report.Diagnostics.Add(new Diagnostic(DiagnosticCodes.GeneratorSetCleared));
            }

            if (snapshot.MeshCount > DiagnosticCodes.FaceTrackingMeshLimit)
            {
                report.Diagnostics.Add(new Diagnostic(
                    DiagnosticCodes.FaceTrackingMeshLimitExceeded,
                    snapshot.MeshCount,
                    DiagnosticCodes.FaceTrackingMeshLimit));
            }

            if (snapshot.DuplicateSetNames.Count > 0)
            {
                report.Diagnostics.Add(new Diagnostic(
                    DiagnosticCodes.DuplicateSetNames,
                    string.Join(", ", snapshot.DuplicateSetNames)));
            }

            Estimate(report, descriptor, sets, toggles, component, facts, excluded, linkedOnly, meshes);
            report.EstimateExcludesGenerator = generatorWillWrite
                                               && sets.All(set => set.Name != GeneratorAccess.SetName);

            return report;
        }

        /// <summary>
        /// ビルドと同じ規則で分割と表情補正をなぞり、見積もりを出す（仕様書6.4の7）
        /// </summary>
        private static void Estimate(
            Report report,
            VRCAvatarDescriptor descriptor,
            IReadOnlyList<FaceTrackingSetData> sets,
            ToggleSet toggles,
            NativeFTManagerComponent component,
            AvatarFacts facts,
            ICollection<string> excluded,
            ICollection<string> linkedOnly,
            FaceTrackingMeshSet meshes)
        {
            var snapshot = report.Snapshot;
            var excludedRules = ComponentSettings.GetExcludedRules(component);
            var custom = ComponentSettings.GetCustomCorrections(component);
            report.CustomCorrections = custom;
            var plan = ToggleControllerPlanner.Build(
                toggles,
                CorrectionPlanner.GetPossibleGates(toggles, excludedRules, custom.Rules),
                component.enableTrackingReapply);

            var referenced = new HashSet<string>(snapshot.SetNamesReferencedByBehaviors);
            referenced.UnionWith(FaceTrackingStateBehaviorWriter.CollectReferencedSetNames(
                FaceTrackingDescriptorAccess.GetAnimatorControllers(descriptor)));
            var split = SetSplitPlanner.Split(
                sets,
                excluded,
                referenced,
                group => plan.DefaultWeights[group],
                linkedOnly);

            var existing = snapshot.Behaviors;
            int existingInstructions = existing
                .Where(behavior => behavior.CustomExpression != null)
                .Select(behavior => CustomExpression.Analyze(behavior.CustomExpression))
                .Where(info => info.IsValid)
                .Sum(info => info.Instructions);

            report.Corrections = CorrectionPlanner.Plan(
                split.CorrectionSources,
                toggles,
                excludedRules,
                existingInstructions,
                FaceTrackingDescriptorAccess.ReadLipSyncVisemeShapes(descriptor),
                split.Sets,
                custom.Rules,
                meshes.GetKnownShapeNames());
            report.Estimate = BuildEstimate.Calculate(
                split.Sets,
                split.Created.Count,
                report.Corrections,
                existing,
                toggles,
                plan,
                meshes.GetRendererCounter(),
                facts.OtherSyncedBits);
            report.Estimate.FxLayerCount += CountSuppressionLayers(component, facts);

            if (custom.Problems.Count > 0)
            {
                report.Diagnostics.Add(new Diagnostic(
                    DiagnosticCodes.CustomCorrectionInvalid,
                    string.Join(", ", custom.Problems.Select(problem => problem.Describe()))));
            }

            // シーンのメッシュに無いシェイプは、MAのマージやGeneratorがビルド中に足すこともある。
            // ここでは一覧の各項目に印を出すだけにし、警告はビルドで実際に無かったときに出す
            if (report.Corrections.DroppedRules.Count > 0)
            {
                report.Diagnostics.Add(new Diagnostic(
                    DiagnosticCodes.CorrectionInstructionsExceeded,
                    string.Join(", ", report.Corrections.DroppedRules),
                    existingInstructions,
                    CustomExpression.AvatarInstructionLimit));
            }
        }

        /// <summary>
        /// DescriptorのEye Lookの設定に、MA Native Facial TrackingのEye Gazeの上書きを重ねたもの。
        /// Modular Avatarは上書きするとき、Eye Lookも有効にする
        /// </summary>
        private static EyeLookSettings ReadEyeLookSettings(VRCAvatarDescriptor descriptor, MaNativeFtSettings ma)
        {
            var settings = FaceTrackingDescriptorAccess.ReadEyeLookSettings(descriptor);
            if (settings != null && ma.EyeGaze.HasValue)
            {
                settings.Enabled = true;
                settings.GazeMode = ma.EyeGaze.Value;
            }

            return settings;
        }

        /// <summary>
        /// FaceEmoの抑制で増えるFXレイヤーの数。FaceEmoを止めるレイヤーはFaceEmoが見つからなくても作る。
        /// 追加パラメーターは同期の判定にビルド中の情報が要るので、
        /// 同期するものとしないものが混ざると1つ少なく数える
        /// </summary>
        private static int CountSuppressionLayers(NativeFTManagerComponent component, AvatarFacts facts)
        {
            var settings = component.faceEmoSuppression;
            if (settings == null || !settings.enabled || facts.FaceEmoSuppressionNeverEngaged)
            {
                return 0;
            }

            int count = 1;
            if (settings.extraParameters != null && settings.extraParameters.Any(entry => entry != null))
            {
                count++;
            }

            return count;
        }

        /// <summary>
        /// 親を辿って最も外側のVRCAvatarDescriptorを持つオブジェクト（DuplicateComponentGuardと同じ規則）
        /// </summary>
        private static GameObject FindAvatarRoot(NativeFTManagerComponent component)
        {
            GameObject found = null;
            for (var cursor = component.transform; cursor != null; cursor = cursor.parent)
            {
                if (cursor.GetComponent<VRCAvatarDescriptor>() != null)
                {
                    found = cursor.gameObject;
                }
            }

            return found;
        }
    }
}
