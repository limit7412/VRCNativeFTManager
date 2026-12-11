using System.Collections.Generic;
using System.Linq;
using nadena.dev.ndmf;
using VRC.SDK3.Avatars.Components;
using NativeFTManager.Domain;
using NativeFTManager.Infra;
using Object = UnityEngine.Object;

namespace NativeFTManager.UseCase
{
    /// <summary>
    /// Transforming Phaseの処理（仕様書9章の手順5）
    ///
    /// ARKit BlendShape GeneratorとModular Avatarが終わった後に、
    /// DescriptorのSetをグループごとに分割し、マージ後のFXでトグルのステートにSetの重みを書くBehaviorを付け、
    /// DescriptorのFace Trackingの設定を整える
    /// </summary>
    internal static class ApplyUseCase
    {
        public static void Execute(BuildContext context)
        {
            var avatarRoot = context.AvatarRootObject;
            var components = ComponentSelection.CollectComponents(avatarRoot);
            var primary = ComponentSelection.SelectPrimaryComponent(avatarRoot, components);

            try
            {
                if (primary != null)
                {
                    Apply(context, primary);
                }
            }
            finally
            {
                // ビルド時にのみ意味を持つコンポーネントなので、処理の成否にかかわらず取り除く。
                // ビルド終盤で動作するAvatar Optimizer等から「未知のコンポーネント」として
                // 検出されないようにするため、Optimizing Phaseより前のここで削除する。
                ComponentSelection.RemoveComponents(components);
            }
        }

        private static void Apply(BuildContext context, NativeFTManagerComponent primary)
        {
            var descriptor = context.AvatarRootObject.GetComponent<VRCAvatarDescriptor>();
            if (descriptor == null)
            {
                return;
            }

            var state = context.GetState<BuildState>();
            var toggles = state.Toggles ?? ComponentSettings.ResolveToggles(primary);
            var plan = state.Plan ?? ToggleControllerPlanner.Build(toggles);
            var fx = FxControllerLocator.Find(descriptor);

            var mismatch = FaceTrackingDescriptorAccess.FindKeyMismatch();
            if (mismatch != null)
            {
                DiagnosticReporter.Report(new Diagnostic(DiagnosticCodes.KeyMismatch, mismatch), primary);
                RemoveLayers(fx, plan);
                return;
            }

            var sets = FaceTrackingDescriptorAccess.ReadSets(descriptor);

            if (state.GeneratorSetExpected && state.GeneratorSetName != null)
            {
                var generatorSet = sets.FirstOrDefault(set => set.Name == state.GeneratorSetName);
                if (AvatarDiagnostics.IsGeneratorSetSparse(generatorSet))
                {
                    DiagnosticReporter.Report(
                        new Diagnostic(
                            DiagnosticCodes.GeneratorSetSparse,
                            generatorSet?.AssignedKeyCount ?? 0),
                        primary);
                }
            }

            if (sets.Count == 0 && !state.GeneratorPresent && primary.autoSetShapeKeys)
            {
                // Setが1つも無く、Generatorのコンポーネントも無いときは、本製品の対応表でメッシュのシェイプからSetを作る。
                // MAのマージとGeneratorの後なので、ビルド中に加わったシェイプも読む。
                // 「ARKitをUEに変換」がオンなら、先にARKit名のシェイプキーからUE名のシェイプキーを書き足す。
                // 対応表はUE名を優先するので、左右や上下に分かれるキーにはそれぞれ別のシェイプが入る
                if (primary.convertArkitToUnifiedExpressions)
                {
                    ShapeMappedSetReader.ConvertToUnifiedExpressions(descriptor);

                    // 「UE専用シェイプキーを追加で生成する」がオンなら、ARKitに対応する名前が無いUE名のシェイプキーも足す。
                    // 対応表はそれらのキーをキー名のシェイプへ割り当てるので、足した分がそのままSetに入る
                    if (primary.generateUnifiedExpressionsOnlyShapes)
                    {
                        ShapeMappedSetReader.GenerateUnifiedExpressionsOnlyShapes(descriptor);
                    }
                }

                var mapped = ShapeMappedSetReader.Read(descriptor);
                if (mapped != null)
                {
                    ShapeMappedSetReader.AddToDescriptor(descriptor, mapped);
                    sets.Add(mapped.Set);
                }
            }

            if (sets.Count == 0)
            {
                DiagnosticReporter.Report(new Diagnostic(DiagnosticCodes.NoSets), primary);
                RemoveLayers(fx, plan);
                return;
            }

            CorrectEyeLook(descriptor, sets, primary);
            OverrideEyeLookRange(descriptor, primary);

            var excluded = new HashSet<string>(primary.excludedSetNames ?? new List<string>());
            // 既存のState Behaviorが名前で指すSetも分割しない。分割すると元の名前が消え、その制御が効かなくなる。
            // 本製品のBehaviorはこの後で付けるので、ここで見つかるのは利用者が置いたものだけである
            var referenced = FaceTrackingDescriptorAccess.GetSetNamesReferencedByBehaviors(descriptor);
            referenced.UnionWith(FaceTrackingStateBehaviorWriter.CollectReferencedSetNames(
                FaceTrackingDescriptorAccess.GetAnimatorControllers(descriptor)));
            var result = SetSplitPlanner.Split(sets, excluded, referenced, group => plan.DefaultWeights[group]);

            foreach (var kept in result.Kept.Where(kept => kept.Reason == SetKeepReason.ReferencedByBehavior))
            {
                DiagnosticReporter.Report(new Diagnostic(DiagnosticCodes.SetReferencedByBehavior, kept.Name), primary);
            }

            var corrections = PlanCorrections(descriptor, result, toggles, primary);

            // Eye SyncのBehaviorが無いのにEyeClosedをEye Syncで止めると、まばたきが出なくなる。
            // その場合はEyeと同じ条件で切り替えるので、既定の重みもEyeにそろえる
            foreach (var split in result.Created.Where(split => corrections.GetLayerGroup(split.Group) != split.Group))
            {
                split.Data.Weight = plan.DefaultWeights[corrections.GetLayerGroup(split.Group)];
            }
            // 感度の倍率は、補正の計画（Eye SyncのApplyToBlendshapeが元の倍率を読む）の後で上げる（仕様書5.6）
            toggles.Sensitivity.ScaleMultipliers(result.Created, corrections.GetLayerGroup);

            var gateSets = corrections.Gates
                .Select(gate => FaceTrackingSetData.CreateEmpty(gate.SetName, GetGateWeight(plan, gate, toggles)));

            var visemeSets = OverrideLipSync(descriptor, result.Sets, primary);

            FaceTrackingDescriptorAccess.WriteSets(descriptor, result.Sets.Concat(gateSets).Concat(visemeSets));
            FaceTrackingDescriptorAccess.AppendBehaviors(descriptor, corrections.Behaviors);
            AttachBehaviors(context, fx, plan, result, corrections, primary);
            FaceTrackingDescriptorAccess.ApplySettings(descriptor, primary);
            RemoveUnusedToggles(context, descriptor, toggles, primary);
        }

        /// <summary>
        /// 「Lip SyncをFace Tracking経由にする」が有効なら、ビルド用の複製でLip Syncのモードを
        /// Viseme Blend Shape Face Trackingにする（仕様書5.7）。シーンのDescriptorは変えない。
        /// 口パクを止めないために足すSetを返す。足すものが無ければ空
        /// </summary>
        private static IEnumerable<FaceTrackingSetData> OverrideLipSync(
            VRCAvatarDescriptor descriptor,
            IReadOnlyList<FaceTrackingSetData> sets,
            NativeFTManagerComponent primary)
        {
            if (!primary.overrideLipSyncToFaceTracking)
            {
                return Enumerable.Empty<FaceTrackingSetData>();
            }

            var state = FaceTrackingDescriptorAccess.ReadLipSyncState(descriptor);
            var outcome = LipSyncFaceTracking.Decide(
                state.ModeName,
                state.TargetModeAvailable,
                sets,
                state.CopyableVisemeCount,
                state.MeshNeedsRegistration,
                state.FaceTrackingMeshCount);

            switch (outcome)
            {
                case LipSyncOverrideOutcome.NotNeeded:
                    return Enumerable.Empty<FaceTrackingSetData>();
                case LipSyncOverrideOutcome.SwitchOnly:
                    FaceTrackingDescriptorAccess.SwitchLipSyncToFaceTracking(descriptor);
                    return Enumerable.Empty<FaceTrackingSetData>();
                case LipSyncOverrideOutcome.SwitchWithSet:
                    FaceTrackingDescriptorAccess.SwitchLipSyncToFaceTracking(descriptor);
                    return new[] { LipSyncFaceTracking.CreateSet(state.Visemes) };
                default:
                    DiagnosticReporter.Report(
                        new Diagnostic(
                            DiagnosticCodes.LipSyncOverrideSkipped,
                            Localization.S("diag.W-24.reason." + outcome)),
                        primary);
                    return Enumerable.Empty<FaceTrackingSetData>();
            }
        }

        /// <summary>
        /// SetにEyeLookやEyeClosedのキーがあるのに、Eye LookがそれをFTで使わない設定なら、ビルド用の複製で直して知らせる（仕様書5.7、I-07）。
        /// シーンのDescriptorは変えない
        /// </summary>
        private static void CorrectEyeLook(
            VRCAvatarDescriptor descriptor,
            IEnumerable<FaceTrackingSetData> sets,
            NativeFTManagerComponent primary)
        {
            var correction = EyeLookSetup.Plan(FaceTrackingDescriptorAccess.ReadEyeLookSettings(descriptor), sets);
            if (correction == null)
            {
                return;
            }

            FaceTrackingDescriptorAccess.WriteEyeLookSettings(descriptor, correction.After);
            DiagnosticReporter.Report(
                new Diagnostic(DiagnosticCodes.EyeLookCorrected, EyeLookSetup.Describe(correction)),
                primary);
        }

        /// <summary>
        /// 目の可動域の上書きが有効なら、指定した上下左右の角度をビルド用の複製のEye Lookへ書く。
        /// Eye Lookの有効・無効はEye Gaze Modeなどの補正（I-07）で変わるので、その後の状態で判定する。
        /// シーンのDescriptorは変えない
        /// </summary>
        private static void OverrideEyeLookRange(VRCAvatarDescriptor descriptor, NativeFTManagerComponent primary)
        {
            var range = primary.eyeLookRange;
            var eyeLook = FaceTrackingDescriptorAccess.ReadEyeLookSettings(descriptor);
            switch (EyeLookRange.PlanOverride(range != null && range.enabled, eyeLook != null && eyeLook.Enabled))
            {
                case EyeLookRangeOverridePlan.EyeLookDisabled:
                    DiagnosticReporter.Report(new Diagnostic(DiagnosticCodes.EyeLookRangeNotApplied), primary);
                    break;
                case EyeLookRangeOverridePlan.Apply:
                    FaceTrackingDescriptorAccess.WriteEyeLookAngles(descriptor, EyeLookRange.ClampAll(range.ToArray()));
                    break;
            }
        }

        /// <summary>
        /// 切り替えるSetが無くレイヤーごと取り除いたトグルと、機能を無効にしたトグルを、メニューと同期パラメーターから外す。
        /// 押しても何も変わらない項目を残さず、同期bitも空ける
        /// </summary>
        private static void RemoveUnusedToggles(
            BuildContext context,
            VRCAvatarDescriptor descriptor,
            ToggleSet toggles,
            NativeFTManagerComponent primary)
        {
            var removed = UnusedToggleRemover.Remove(
                descriptor,
                FxLayerRemover.CollectAvatarControllers(context.AvatarRootObject),
                // ヒエラルキーのメニューでは、機能を無効にした表情補正のトグルもMenu Itemが残っていればメニューに出る。
                // 同期パラメーターを作らないトグルも含めて、どのレイヤーからも読まれないものを外す
                System.Enum.GetValues(typeof(NativeFTToggle))
                    .Cast<NativeFTToggle>()
                    .Select(ResolvedToggle.GetParameterName));
            if (removed.Count > 0)
            {
                DiagnosticReporter.Report(
                    new Diagnostic(DiagnosticCodes.UnusedToggleRemoved, string.Join(", ", removed)),
                    primary);
            }
        }

        /// <summary>
        /// 表情補正のParameter Behaviorsを決める（仕様書5.4）。
        /// 対象のシェイプは分割後のSetから引くので、分割の後に呼ぶ
        /// </summary>
        private static CorrectionPlan PlanCorrections(
            VRCAvatarDescriptor descriptor,
            SetSplitResult result,
            ToggleSet toggles,
            NativeFTManagerComponent primary)
        {
            int existingInstructions = FaceTrackingDescriptorAccess.ReadExistingBehaviors(descriptor)
                .Where(behavior => behavior.CustomExpression != null)
                .Select(behavior => CustomExpression.Analyze(behavior.CustomExpression))
                .Where(info => info.IsValid)
                .Sum(info => info.Instructions);

            var custom = ComponentSettings.GetCustomCorrections(primary);
            var corrections = CorrectionPlanner.Plan(
                result.CorrectionSources,
                toggles,
                ComponentSettings.GetExcludedRules(primary),
                existingInstructions,
                FaceTrackingDescriptorAccess.ReadLipSyncVisemeShapes(descriptor),
                result.Sets,
                custom.Rules,
                // MAのマージとGeneratorの後なので、ビルド中に加わったシェイプも対象にできる
                FaceTrackingDescriptorAccess.ReadFaceTrackingShapeNames(descriptor));

            if (custom.Problems.Count > 0)
            {
                DiagnosticReporter.Report(
                    new Diagnostic(
                        DiagnosticCodes.CustomCorrectionInvalid,
                        string.Join(", ", custom.Problems.Select(problem => problem.Describe()))),
                    primary);
            }

            if (corrections.MissingShapes.Count > 0)
            {
                DiagnosticReporter.Report(
                    new Diagnostic(
                        DiagnosticCodes.CustomCorrectionShapeMissing,
                        string.Join(", ", corrections.MissingShapes)),
                    primary);
            }

            if (corrections.MissingTargets.Count > 0)
            {
                DiagnosticReporter.Report(
                    new Diagnostic(DiagnosticCodes.CorrectionTargetMissing, string.Join(", ", corrections.MissingTargets)),
                    primary);
            }

            if (corrections.DroppedRules.Count > 0)
            {
                DiagnosticReporter.Report(
                    new Diagnostic(
                        DiagnosticCodes.CorrectionInstructionsExceeded,
                        string.Join(", ", corrections.DroppedRules),
                        existingInstructions,
                        CustomExpression.AvatarInstructionLimit),
                    primary);
            }

            return corrections;
        }

        private static float GetGateWeight(ToggleControllerPlan plan, GateSlot gate, ToggleSet toggles)
        {
            if (plan.GateWeights.TryGetValue(gate.Key, out var weight))
            {
                return weight;
            }

            return gate.Condition.EvaluateDefaults(toggles) ? 1f : 0f;
        }

        private static void AttachBehaviors(
            BuildContext context,
            UnityEditor.Animations.AnimatorController fx,
            ToggleControllerPlan plan,
            SetSplitResult result,
            CorrectionPlan corrections,
            NativeFTManagerComponent primary)
        {
            if (fx == null || plan.Layers.Count == 0)
            {
                return;
            }

            bool reportedUnavailable = false;
            foreach (var layer in plan.Layers)
            {
                var setNames = result.Created
                    .Where(split => layer.Groups.Contains(corrections.GetLayerGroup(split.Group)))
                    .Select(split => split.Data.Name)
                    .Concat(corrections.Gates
                        .Where(gate => layer.Gates.Any(planned => planned.Key == gate.Key))
                        .Select(gate => gate.SetName))
                    .ToArray();

                var outcome = ToggleBehaviorAttacher.Attach(
                    fx, layer, setNames, primary.lerpSpeed, asset => context.AssetSaver.SaveAsset(asset));

                if (outcome == ToggleBehaviorAttacher.Outcome.BehaviorUnavailable && !reportedUnavailable)
                {
                    FaceTrackingStateBehaviorWriter.TryResolve(out var failure);
                    DiagnosticReporter.Report(
                        new Diagnostic(DiagnosticCodes.StateBehaviorUnavailable, failure),
                        primary);
                    reportedUnavailable = true;
                }
            }
        }

        /// <summary>
        /// 切り替えるSetが無いときは、生成したレイヤーを残さない
        /// </summary>
        private static void RemoveLayers(UnityEditor.Animations.AnimatorController fx, ToggleControllerPlan plan)
        {
            if (fx == null)
            {
                return;
            }

            foreach (var layer in plan.Layers)
            {
                ToggleBehaviorAttacher.Attach(fx, layer, new string[0], 0f, null);
            }

            // FTのSetが無ければ、Tracking Controlを戻しても動くものが無い。
            // 残すとアバター側のAnimationへの切り替え（ビゼームを止める表情など）を打ち消すだけになる
            if (plan.TrackingReapply != null)
            {
                RemoveLayerByName(fx, TrackingReapplyPlan.LayerName);
            }
        }

        private static void RemoveLayerByName(UnityEditor.Animations.AnimatorController fx, string name)
        {
            int index = System.Array.FindIndex(fx.layers, layer => layer.name == name);
            if (index >= 0)
            {
                fx.RemoveLayer(index);
            }
        }
    }
}
