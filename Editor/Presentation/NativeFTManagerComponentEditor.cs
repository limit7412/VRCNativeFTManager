using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using nadena.dev.ndmf.ui;
using VRC.SDK3.Avatars.Components;
using NativeFTManager.Domain;
using NativeFTManager.Handler;
using NativeFTManager.Infra;
using NativeFTManager.UseCase;
using static NativeFTManager.Localization;

namespace NativeFTManager.Presentation
{
    /// <summary>
    /// NativeFTManagerComponentのインスペクタ
    ///
    /// 表示文言はNDMFのローカライズ機構から引く。
    /// 並びは仕様書6.4に沿い、状態表示、警告、Generator連携、トグル、表情補正、Descriptorの設定、見積もり、詳細の順に出す
    /// </summary>
    [CustomEditor(typeof(NativeFTManagerComponent))]
    [CanEditMultipleObjects]
    public class NativeFTManagerComponentEditor : Editor
    {
        /// <summary>並びはFaceEmoSuppressionTriggerの宣言順に一致させる (enumValueIndexで引くため)</summary>
        internal static readonly IReadOnlyList<string> TriggerLabelKeys = new[]
        {
            "prop.face_emo_trigger.eye_or_lip",
            "prop.face_emo_trigger.lip_only",
        };

        /// <summary>並びはCustomCorrectionModeの宣言順に一致させる (enumValueIndexで引くため)</summary>
        internal static readonly IReadOnlyList<string> CustomCorrectionModeLabelKeys = new[]
        {
            "prop.custom_correction.mode.apply",
            "prop.custom_correction.mode.limit_max",
            "prop.custom_correction.mode.limit_min",
        };

        /// <summary>目の可動域の向きの表示名。並びはEyeLookDirectionの宣言順に一致させる</summary>
        internal static readonly IReadOnlyList<string> EyeLookDirectionLabelKeys = new[]
        {
            "inspector.eye_look_range.direction.up",
            "inspector.eye_look_range.direction.down",
            "inspector.eye_look_range.direction.left",
            "inspector.eye_look_range.direction.right",
        };

        /// <summary>目の可動域の角度のフィールド名。並びはEyeLookDirectionの宣言順に一致させる</summary>
        private static readonly string[] EyeLookRangeAngleFields =
        {
            nameof(EyeLookRangeSettings.up),
            nameof(EyeLookRangeSettings.down),
            nameof(EyeLookRangeSettings.left),
            nameof(EyeLookRangeSettings.right),
        };

        /// <summary>Setの扱いの表示名。並びはSetTreatmentの宣言順に一致させる</summary>
        internal static readonly IReadOnlyList<string> SetTreatmentLabelKeys = new[]
        {
            "inspector.set_treatments.face",
            "inspector.set_treatments.linked_only",
            "inspector.set_treatments.kept",
        };

        /// <summary>十字に並べる入力欄1つの幅の上限と、欄どうしの間隔</summary>
        private const float EyeLookRangeCellMaxWidth = 120f;

        private const float EyeLookRangeCellSpacing = 8f;

        private static GUIStyle _centeredLabelStyle;

        private SerializedProperty _lerpSpeed;
        private SerializedProperty _excludedSetNames;
        private SerializedProperty _faceSetNames;
        private SerializedProperty _linkedOnlySetNames;
        private SerializedProperty _setUseAllTrackingKeys;
        private SerializedProperty _enableTrackingReapply;
        private SerializedProperty _visemeDampenOverride;
        private SerializedProperty _visemeDampenAmount;
        private SerializedProperty _autoSetShapeKeys;
        private SerializedProperty _convertArkitToUnifiedExpressions;
        private SerializedProperty _generateUnifiedExpressionsOnlyShapes;
        private SerializedProperty _enableEmulation;
        private SerializedProperty _enableLimits;
        private SerializedProperty _enableEyeSync;
        private SerializedProperty _customCorrections;
        private SerializedProperty _faceEmoSuppression;
        private SerializedProperty _sensitivity;
        private SerializedProperty _eyeLookRange;
        private SerializedProperty _menuMode;

        /// <summary>追加パラメーターの一覧。追加の操作を差し替えるため、標準の配列表示の代わりに使う</summary>
        private ReorderableList _extraParameterList;

        /// <summary>カスタム補正の一覧。項目ごとに式の検証結果を並べて出すため、標準の配列表示の代わりに使う</summary>
        private ReorderableList _customCorrectionList;

        private bool _showDetails;
        private bool _showRules;
        private InspectUseCase.Report _report;

        private void OnEnable()
        {
            // 更新の確認は応答が返った時点で結果が変わる。
            // インスペクタが操作されるまで古い表示のままにしない
            UpdateCheck.ResultChanged += Repaint;

            _lerpSpeed = serializedObject.FindProperty(nameof(NativeFTManagerComponent.lerpSpeed));
            _excludedSetNames = serializedObject.FindProperty(nameof(NativeFTManagerComponent.excludedSetNames));
            _faceSetNames = serializedObject.FindProperty(nameof(NativeFTManagerComponent.faceSetNames));
            _linkedOnlySetNames = serializedObject.FindProperty(nameof(NativeFTManagerComponent.linkedOnlySetNames));
            _setUseAllTrackingKeys = serializedObject.FindProperty(nameof(NativeFTManagerComponent.setUseAllTrackingKeys));
            _enableTrackingReapply = serializedObject.FindProperty(nameof(NativeFTManagerComponent.enableTrackingReapply));
            _visemeDampenOverride = serializedObject.FindProperty(nameof(NativeFTManagerComponent.visemeDampenOverride));
            _visemeDampenAmount = serializedObject.FindProperty(nameof(NativeFTManagerComponent.visemeDampenAmount));
            _autoSetShapeKeys = serializedObject.FindProperty(nameof(NativeFTManagerComponent.autoSetShapeKeys));
            _convertArkitToUnifiedExpressions = serializedObject.FindProperty(
                nameof(NativeFTManagerComponent.convertArkitToUnifiedExpressions));
            _generateUnifiedExpressionsOnlyShapes = serializedObject.FindProperty(
                nameof(NativeFTManagerComponent.generateUnifiedExpressionsOnlyShapes));
            _enableEmulation = serializedObject.FindProperty(nameof(NativeFTManagerComponent.enableEmulation));
            _enableLimits = serializedObject.FindProperty(nameof(NativeFTManagerComponent.enableLimits));
            _enableEyeSync = serializedObject.FindProperty(nameof(NativeFTManagerComponent.enableEyeSync));
            _customCorrections = serializedObject.FindProperty(nameof(NativeFTManagerComponent.customCorrections));
            _faceEmoSuppression = serializedObject.FindProperty(nameof(NativeFTManagerComponent.faceEmoSuppression));
            _sensitivity = serializedObject.FindProperty(nameof(NativeFTManagerComponent.sensitivity));
            _eyeLookRange = serializedObject.FindProperty(nameof(NativeFTManagerComponent.eyeLookRange));
            _menuMode = serializedObject.FindProperty(nameof(NativeFTManagerComponent.menuMode));
        }

        private void OnDisable()
        {
            UpdateCheck.ResultChanged -= Repaint;

            // 目の可動域のプレビューは、コンポーネントを選んでいるあいだだけ出す
            foreach (var selected in targets)
            {
                EyeLookRangePreview.Clear(selected as NativeFTManagerComponent);
            }

            _extraParameterList = null;
            _customCorrectionList = null;
        }

        /// <summary>
        /// アバターにManagerが複数あるとき、ビルドで使われるのがどれかを示す。
        /// 重複は自動では消さないので、どちらを残すかを利用者が決められるようにする
        /// </summary>
        private void DrawDuplicateWarning()
        {
            if (serializedObject.isEditingMultipleObjects)
            {
                return;
            }

            var component = (NativeFTManagerComponent)target;
            var primary = DuplicateComponentGuard.FindPrimaryOfDuplicates(component);
            if (primary == null)
            {
                return;
            }

            EditorGUILayout.HelpBox(
                primary == component
                    ? S("guard.inspector.duplicate_used")
                    : S("guard.inspector.duplicate_ignored", primary.name),
                MessageType.Warning);
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            LanguageSwitcher.DrawImmediate();
            EditorGUILayout.LabelField("Kx VRC NativeFT Manager", EditorStyles.boldLabel);

            // 更新の案内はヘッダーの直下へ置く。読み飛ばされない位置で、設定の並びは崩さない
            UpdateNotice.Draw();

            EditorGUILayout.HelpBox(S("inspector.description"), MessageType.Info);
            DrawDuplicateWarning();

            _report = serializedObject.isEditingMultipleObjects
                ? null
                : InspectUseCase.Inspect((NativeFTManagerComponent)target);
            if (_report != null)
            {
                DrawStatus(_report);
            }

            EditorGUILayout.Space();

            // Generatorが無くても、本製品の対応表でメッシュのシェイプからSetを作れるので、グレーアウトしない
            EditorGUILayout.PropertyField(_autoSetShapeKeys, G("inspector.auto_set_shape_keys"));

            DrawConvertArkitToUnifiedExpressions();
            DrawGenerateUnifiedExpressionsOnlyShapes();
            DrawGeneratorButton();

            EditorGUILayout.Space();
            DrawToggles();
            EditorGUILayout.PropertyField(_enableTrackingReapply, G("inspector.tracking_reapply"));

            EditorGUILayout.Space();
            DrawCorrections();
            DrawCustomCorrections();

            EditorGUILayout.Space();
            DrawSensitivity();

            EditorGUILayout.Space();
            EditorGUILayout.LabelField(S("inspector.section.descriptor"), EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(_setUseAllTrackingKeys, G("inspector.set_use_all_tracking_keys"));
            EditorGUILayout.PropertyField(_visemeDampenOverride, G("inspector.viseme_dampen"));
            var dampen = (VisemeDampenOverride)_visemeDampenOverride.enumValueIndex;
            if (dampen == VisemeDampenOverride.DampenTracking || dampen == VisemeDampenOverride.DampenVisemes)
            {
                EditorGUI.indentLevel++;
                EditorGUILayout.PropertyField(_visemeDampenAmount, G("inspector.viseme_dampen_amount"));
                EditorGUI.indentLevel--;
            }

            DrawMaVisemeDampen();

            EditorGUILayout.Space();
            DrawEyeLookRange();

            EditorGUILayout.Space();
            DrawFaceEmoSuppression();

            if (_report != null && _report.Estimate != null)
            {
                EditorGUILayout.Space();
                DrawEstimate(_report);
            }

            EditorGUILayout.Space();
            _showDetails = EditorGUILayout.Foldout(_showDetails, S("inspector.section.details"), true);
            if (_showDetails)
            {
                EditorGUI.indentLevel++;
                EditorGUILayout.PropertyField(_lerpSpeed, G("inspector.lerp_speed"));
                DrawSetTreatments();
                EditorGUILayout.PropertyField(_excludedSetNames, G("inspector.excluded_set_names"), true);
                EditorGUILayout.PropertyField(_faceSetNames, G("inspector.face_set_names"), true);
                EditorGUILayout.PropertyField(_linkedOnlySetNames, G("inspector.linked_only_set_names"), true);
                EditorGUI.indentLevel--;
            }

            serializedObject.ApplyModifiedProperties();
        }

        /// <summary>
        /// MA Native Facial TrackingがViseme Dampenを指定しているとき、その値を欄の下に出す。
        /// Modular Avatarより後に書く本製品の指定が優先されるので、食い違うときは警告にする。
        /// 本製品が「変更しない」なら、MA側の値がそのまま使われる
        /// </summary>
        private void DrawMaVisemeDampen()
        {
            var ma = _report?.Snapshot?.Ma;
            if (ma == null || ma.VisemeDampen == VisemeDampenOverride.DoNotChange)
            {
                return;
            }

            string value = ma.VisemeDampen == VisemeDampenOverride.None
                ? ma.VisemeDampen.ToString()
                : ma.VisemeDampen + " " + ma.VisemeDampenAmount.ToString("0.##");
            var own = (VisemeDampenOverride)_visemeDampenOverride.enumValueIndex;
            if (ma.ConflictsWithVisemeDampen(own, _visemeDampenAmount.floatValue))
            {
                EditorGUILayout.HelpBox(
                    S("inspector.viseme_dampen.ma_conflict", ma.VisemeDampenSourceName, value),
                    MessageType.Warning);
                return;
            }

            EditorGUILayout.HelpBox(
                S(
                    own == VisemeDampenOverride.DoNotChange
                        ? "inspector.viseme_dampen.ma_kept"
                        : "inspector.viseme_dampen.ma_same",
                    ma.VisemeDampenSourceName,
                    value),
                MessageType.None);
        }

        /// <summary>
        /// DescriptorとMA Native Facial TrackingにあるSetの一覧と、Setごとの扱いの選択。
        /// 「自動」はどの一覧にも名前を入れない状態で、割り当てたシェイプから決めた扱いを括弧で添える。
        /// ほかを選ぶと、その扱いの名前の一覧へSet名を入れる。
        /// ビルド中にしか無いSetは出せないので、そのSetの扱いは下の名前の一覧へ直接書く
        /// </summary>
        private void DrawSetTreatments()
        {
            EditorGUILayout.LabelField(G("inspector.set_treatments"));

            var decisions = _report != null
                ? _report.SetTreatments
                    .Where(decision => !string.IsNullOrEmpty(decision.Name))
                    .GroupBy(decision => decision.Name)
                    .Select(group => group.First())
                    .ToArray()
                : new SetTreatmentDecision[0];
            EditorGUI.indentLevel++;
            if (decisions.Length == 0)
            {
                EditorGUILayout.LabelField(S("inspector.set_treatments.none"), EditorStyles.miniLabel);
            }

            foreach (var decision in decisions)
            {
                var options = new[] { S("inspector.set_treatments.auto", S(SetTreatmentLabelKeys[(int)decision.Automatic])) }
                    .Concat(SetTreatmentLabelKeys.Select(key => S(key)))
                    .ToArray();
                int current = decision.Specified.HasValue ? 1 + (int)decision.Specified.Value : 0;
                int selected = EditorGUILayout.Popup(decision.Name, current, options);
                if (selected != current)
                {
                    SelectSetTreatment(decision.Name, selected == 0 ? (SetTreatment?)null : (SetTreatment)(selected - 1));
                }
            }

            EditorGUI.indentLevel--;
        }

        private void SelectSetTreatment(string setName, SetTreatment? treatment)
        {
            SetListMembership(_excludedSetNames, setName, treatment == SetTreatment.Kept);
            SetListMembership(_faceSetNames, setName, treatment == SetTreatment.Face);
            SetListMembership(_linkedOnlySetNames, setName, treatment == SetTreatment.LinkedOnly);
        }

        /// <summary>
        /// 文字列の配列から名前を取り除き、memberがtrueなら末尾へ1つだけ入れる
        /// </summary>
        private static void SetListMembership(SerializedProperty list, string value, bool member)
        {
            for (int i = list.arraySize - 1; i >= 0; i--)
            {
                if (list.GetArrayElementAtIndex(i).stringValue == value)
                {
                    list.DeleteArrayElementAtIndex(i);
                }
            }

            if (member)
            {
                list.arraySize++;
                list.GetArrayElementAtIndex(list.arraySize - 1).stringValue = value;
            }
        }

        /// <summary>
        /// 「ARKitをUEに変換」。自動セットの下位の設定なので字下げして置く。
        /// 自動セットがオフのとき、またはアバターのGeneratorが出力名を切り替えられない古い版のときはグレーアウトする。
        /// アバターにGeneratorのコンポーネントが無ければ、本製品の中の変換（UnifiedExpressionsConverter）を使うので、Generatorは要らない。
        /// アバターにGeneratorのコンポーネントがあるときは、変換の代わりにGeneratorの出力名を切り替えるので、そのことを出す。
        /// どの場合も値は書き換えない
        /// </summary>
        private void DrawConvertArkitToUnifiedExpressions()
        {
            bool generatorComponent = _report != null && _report.Generator == GeneratorPresence.Present;
            bool supported = !generatorComponent || GeneratorAccess.CanSetOutputNaming;
            bool usable = supported
                          && (_autoSetShapeKeys.hasMultipleDifferentValues || _autoSetShapeKeys.boolValue);

            EditorGUI.indentLevel++;
            using (new EditorGUI.DisabledScope(!usable))
            {
                EditorGUILayout.PropertyField(_convertArkitToUnifiedExpressions, G("inspector.convert_arkit_to_ue"));
            }

            EditorGUI.indentLevel--;

            if (generatorComponent && supported)
            {
                EditorGUILayout.HelpBox(S("inspector.convert_arkit_to_ue.generator_component"), MessageType.None);
            }
            else if (!supported)
            {
                // アバターのGeneratorが古い版のとき
                EditorGUILayout.HelpBox(S("inspector.convert_arkit_to_ue.outdated"), MessageType.None);
            }
        }

        /// <summary>
        /// 「UE専用シェイプキーを追加で生成する」。「ARKitをUEに変換」の下位の設定なので、さらに字下げして置く。
        /// 「ARKitをUEに変換」が使えないかオフのとき、またはGeneratorが無いかUE専用シェイプキーの生成を持たない版のときはグレーアウトする。
        /// UE専用シェイプキーの生成は本製品の中に持たず、Generatorに任せる。
        /// アバターにGeneratorのコンポーネントがあるときは、生成の代わりにGeneratorの同じ設定をオンにする。
        /// どの場合も値は書き換えない
        /// </summary>
        private void DrawGenerateUnifiedExpressionsOnlyShapes()
        {
            bool generatorComponent = _report != null && _report.Generator == GeneratorPresence.Present;
            bool convertSupported = !generatorComponent || GeneratorAccess.CanSetOutputNaming;
            bool supported = convertSupported
                             && (generatorComponent
                                 ? GeneratorAccess.CanEnableUnifiedExpressionsOnlyGeneration
                                 : GeneratorAccess.CanGenerateUnifiedExpressionsOnlyShapes);
            bool usable = supported
                          && (_autoSetShapeKeys.hasMultipleDifferentValues || _autoSetShapeKeys.boolValue)
                          && (_convertArkitToUnifiedExpressions.hasMultipleDifferentValues
                              || _convertArkitToUnifiedExpressions.boolValue);

            EditorGUI.indentLevel += 2;
            using (new EditorGUI.DisabledScope(!usable))
            {
                EditorGUILayout.PropertyField(
                    _generateUnifiedExpressionsOnlyShapes,
                    G("inspector.generate_ue_only"));
            }

            EditorGUI.indentLevel -= 2;

            if (convertSupported && !supported && GeneratorAccess.IsInstalled)
            {
                // 出力名の切り替えにも対応していない版のときは、「ARKitをUEに変換」の案内が更新を促すので重ねて出さない。
                // Generatorが無いときは、項目のツールチップがGeneratorが要ることを伝える
                EditorGUILayout.HelpBox(S("inspector.generate_ue_only.outdated"), MessageType.None);
            }
        }

        /// <summary>
        /// 「MMDのシェイプキーからシェイプキーを作る」。Generatorの導入とアバターへの取り付けを、このボタン1つで行う。
        ///
        /// アバターにGeneratorのコンポーネントを付け、ARKitのシェイプを持たないアバターでもSetを作れるようにする。
        /// booth版でGeneratorがプロジェクトに無ければ、先にGitHubのリリースから取得して取り込み、リロードの後で付ける。
        /// 付け先は、対応するGeneratorならアバタールートの子に作るオブジェクト、古い版ならアバタールート（GeneratorAccess.Attach）。
        /// 付いた後は、自動セットがGeneratorのSet書き込みをビルド中だけ有効にする。
        ///
        /// アバターがGeneratorを必要としないとき（Blendshapes Set、ARKit名・UE名のシェイプキー、MA Native Facial Tracking、
        /// Generatorのコンポーネントのどれかがある）は出さない。アバターの外と複数選択中も出さない。
        /// 連携に使えない古い版のGeneratorだけがあるときも出さない。更新はこのボタンで扱わない（GeneratorInstallPlan.DecideButton）
        /// </summary>
        private void DrawGeneratorButton()
        {
            if (_report == null || !_report.HasAvatar || _report.Descriptor == null)
            {
                return;
            }

            // 取得中はGeneratorがまだ無く、判定は「取得して付ける」のまま変わらない。押せないようにして進行を出す
            var action = GeneratorInstallPlan.DecideButton(
                PackageLocation.Location,
                GeneratorAccess.IsInstalled,
                GeneratorInstaller.IsImported,
                _report.GeneratorNeeded);
            if (action == GeneratorButtonAction.Hidden)
            {
                return;
            }

            bool running = action == GeneratorButtonAction.InstallAndAttach && GeneratorInstaller.IsRunning;
            GUIContent label;
            if (running)
            {
                label = new GUIContent(S("inspector.install_generator.running"));
            }
            else if (action == GeneratorButtonAction.InstallAndAttach)
            {
                label = G("inspector.attach_generator.install");
            }
            else
            {
                label = G("inspector.attach_generator");
            }

            using (new EditorGUI.DisabledScope(running || action == GeneratorButtonAction.Disabled))
            {
                if (!GUILayout.Button(label))
                {
                    return;
                }
            }

            // 古い版のGeneratorはルートに付けるので、Managerがルートにあると同じインスペクタの並びが変わる。
            // 子のオブジェクトに付ける場合も、選択中のオブジェクトの構成が変わり得るので、
            // 保留中の変更を書き戻してから進め、この回の描画は打ち切る
            serializedObject.ApplyModifiedProperties();
            var avatarRoot = _report.Descriptor.gameObject;

            if (action == GeneratorButtonAction.InstallAndAttach)
            {
                // 取り込みはUndoできず、プロジェクトのファイルが増えるので、先に同意を取る
                if (EditorUtility.DisplayDialog(
                        S("dialog.title"),
                        S("inspector.install_generator.confirm", GeneratorInstallPlan.InstallRoot),
                        S("common.ok"),
                        S("common.cancel")))
                {
                    GeneratorInstaller.Run(avatarRoot);
                }
            }
            else
            {
                var generator = GeneratorAccess.Attach(avatarRoot, S("inspector.undo.attach_generator"));
                if (generator != null)
                {
                    EditorGUIUtility.PingObject(generator);
                }
            }

            GUIUtility.ExitGUI();
        }

        /// <summary>
        /// SerializedObjectを通さずに書き換えた後に呼ぶ。プレハブのインスタンスでは、
        /// 変更をオーバーライドとして記録しないと、シーンを開き直したときにプレハブの値へ戻る
        /// </summary>
        private static void MarkModified(NativeFTManagerComponent component)
        {
            PrefabUtility.RecordPrefabInstancePropertyModifications(component);
            EditorUtility.SetDirty(component);
        }

        private void DrawCorrections()
        {
            EditorGUILayout.LabelField(S("inspector.section.corrections"), EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(_enableEmulation, G("inspector.enable_emulation"));
            EditorGUILayout.PropertyField(_enableLimits, G("inspector.enable_limits"));
            EditorGUILayout.PropertyField(_enableEyeSync, G("inspector.enable_eye_sync"));

            _showRules = EditorGUILayout.Foldout(_showRules, S("inspector.corrections.rules"), true);
            if (!_showRules)
            {
                return;
            }

            var components = targets.OfType<NativeFTManagerComponent>().ToArray();
            var missing = _report != null ? _report.Corrections.MissingTargets : new string[0];
            EditorGUI.indentLevel++;
            foreach (var rule in CorrectionRuleTable.All)
            {
                bool featureEnabled = components.Any(component => IsFeatureEnabled(component, rule.Feature));
                using (new EditorGUI.DisabledScope(!featureEnabled))
                using (new EditorGUILayout.HorizontalScope())
                {
                    bool excludedAll = components.All(component => IsExcluded(component, rule.Id));
                    bool excludedAny = components.Any(component => IsExcluded(component, rule.Id));
                    EditorGUI.showMixedValue = excludedAll != excludedAny;
                    EditorGUI.BeginChangeCheck();
                    var label = new GUIContent($"{rule.Id} ({rule.Feature})", rule.Source);
                    bool enabled = EditorGUILayout.ToggleLeft(label, !excludedAny);
                    if (EditorGUI.EndChangeCheck())
                    {
                        SetExcluded(components, rule.Id, !enabled);
                    }

                    EditorGUI.showMixedValue = false;
                    if (missing.Contains(rule.Id))
                    {
                        EditorGUILayout.LabelField(S("inspector.corrections.no_shape"), GUILayout.Width(120f));
                    }
                }
            }

            EditorGUI.indentLevel--;
        }

        /// <summary>
        /// カスタム補正の一覧。トラッキングキーに割り当てられないシェイプを、利用者が書いたCustom式で動かす
        /// </summary>
        private void DrawCustomCorrections()
        {
            EditorGUILayout.Space();

            // 追加パラメーターの一覧と同じ理由で、複数選択中は編集させない
            if (serializedObject.isEditingMultipleObjects)
            {
                EditorGUILayout.LabelField(G("inspector.custom_corrections"));
                EditorGUILayout.HelpBox(S("inspector.custom_corrections.multi_edit"), MessageType.Info);
            }
            else
            {
                int indent = EditorGUI.indentLevel;
                EditorGUI.indentLevel = 0;
                GetCustomCorrectionList().DoLayoutList();
                EditorGUI.indentLevel = indent;
            }

            EditorGUILayout.HelpBox(S("inspector.custom_corrections.help"), MessageType.Info);
        }

        private ReorderableList GetCustomCorrectionList()
        {
            if (_customCorrectionList != null)
            {
                return _customCorrectionList;
            }

            var property = _customCorrections;
            var list = new ReorderableList(serializedObject, property, true, true, true, true);
            float line = EditorGUIUtility.singleLineHeight;
            float spacing = EditorGUIUtility.standardVerticalSpacing;

            list.drawHeaderCallback = rect => EditorGUI.LabelField(rect, G("inspector.custom_corrections"));

            // シェイプ、反映方法、式、状態の4行
            list.elementHeightCallback = index => (line + spacing) * 4 + spacing;

            list.drawElementCallback = (rect, index, isActive, isFocused) =>
            {
                var element = property.GetArrayElementAtIndex(index);
                var enabled = element.FindPropertyRelative(nameof(CustomCorrectionRule.enabled));
                var blendShape = element.FindPropertyRelative(nameof(CustomCorrectionRule.blendShape));
                var mode = element.FindPropertyRelative(nameof(CustomCorrectionRule.mode));
                var expression = element.FindPropertyRelative(nameof(CustomCorrectionRule.expression));

                float labelWidth = EditorGUIUtility.labelWidth;
                EditorGUIUtility.labelWidth = 90f;

                const float toggleWidth = 18f;
                var row = new Rect(rect.x, rect.y + spacing, rect.width, line);
                enabled.boolValue = EditorGUI.Toggle(
                    new Rect(row.x, row.y, toggleWidth, line), enabled.boolValue);
                EditorGUI.PropertyField(
                    new Rect(row.x + toggleWidth, row.y, row.width - toggleWidth, line),
                    blendShape,
                    G("prop.custom_correction.shape"));

                using (new EditorGUI.DisabledScope(!enabled.boolValue))
                {
                    var inner = new Rect(row.x + toggleWidth, row.y, row.width - toggleWidth, line);
                    inner.y += line + spacing;
                    DrawLocalizedEnumPopup(inner, mode, "prop.custom_correction.mode", CustomCorrectionModeLabelKeys);

                    inner.y += line + spacing;
                    EditorGUI.PropertyField(inner, expression, G("prop.custom_correction.expression"));

                    inner.y += line + spacing;
                    EditorGUI.LabelField(
                        inner,
                        GetCustomCorrectionStatus(index, enabled.boolValue, blendShape.stringValue, expression.stringValue),
                        EditorStyles.miniLabel);
                }

                EditorGUIUtility.labelWidth = labelWidth;
            };

            // 標準の「+」は末尾の項目を複製する。同じシェイプを動かす項目が黙って増えないよう、空の項目を足す
            list.onAddCallback = reorderable =>
            {
                var index = property.arraySize;
                property.arraySize++;

                var element = property.GetArrayElementAtIndex(index);
                element.FindPropertyRelative(nameof(CustomCorrectionRule.enabled)).boolValue = true;
                element.FindPropertyRelative(nameof(CustomCorrectionRule.blendShape)).stringValue = string.Empty;
                element.FindPropertyRelative(nameof(CustomCorrectionRule.mode)).enumValueIndex = 0;
                element.FindPropertyRelative(nameof(CustomCorrectionRule.expression)).stringValue = string.Empty;

                reorderable.index = index;
            };

            _customCorrectionList = list;
            return list;
        }

        /// <summary>
        /// カスタム補正1件の状態。生成されない理由があればそれを、無ければ式の命令数を出す
        /// </summary>
        private string GetCustomCorrectionStatus(int index, bool enabled, string blendShape, string expression)
        {
            if (!enabled)
            {
                return S("inspector.custom_corrections.status.disabled");
            }

            // 見積もりを待たずに、入力中の誤りをその場で出す
            if (string.IsNullOrWhiteSpace(blendShape))
            {
                return S("inspector.custom_corrections.status.empty_shape");
            }

            var info = CustomExpression.Analyze(expression);
            if (!info.IsValid)
            {
                return S("inspector.custom_corrections.status.invalid", info.Error);
            }

            if (_report != null)
            {
                var id = CustomCorrections.GetId(index, blendShape.Trim());
                if (_report.Corrections.MissingShapes.Contains(id))
                {
                    return S("inspector.custom_corrections.status.no_shape");
                }

                if (_report.Corrections.DroppedRules.Contains(id))
                {
                    return S("inspector.custom_corrections.status.dropped");
                }
            }

            return S("inspector.custom_corrections.status.ok", info.Instructions);
        }

        /// <summary>
        /// 感度（仕様書5.6）。どの系統も無効のあいだは上限の倍率を出さない
        /// </summary>
        private void DrawSensitivity()
        {
            EditorGUILayout.LabelField(S("inspector.section.sensitivity"), EditorStyles.boldLabel);

            if (IsHierarchyMenu())
            {
                DrawHierarchySensitivity();
                return;
            }

            var eye = _sensitivity.FindPropertyRelative(nameof(SensitivitySettings.eye));
            var lip = _sensitivity.FindPropertyRelative(nameof(SensitivitySettings.lip));
            EditorGUILayout.PropertyField(eye, G("inspector.sensitivity.eye"));
            EditorGUILayout.PropertyField(lip, G("inspector.sensitivity.lip"));

            bool anyEnabled = eye.hasMultipleDifferentValues || lip.hasMultipleDifferentValues
                              || eye.boolValue || lip.boolValue;
            if (!anyEnabled)
            {
                return;
            }

            EditorGUI.indentLevel++;
            EditorGUILayout.PropertyField(
                _sensitivity.FindPropertyRelative(nameof(SensitivitySettings.maxMultiplier)),
                G("inspector.sensitivity.max_multiplier"));
            EditorGUILayout.PropertyField(
                _sensitivity.FindPropertyRelative(nameof(SensitivitySettings.saved)),
                G("inspector.sensitivity.saved"));
            EditorGUILayout.HelpBox(S("inspector.sensitivity.description"), MessageType.Info);
            EditorGUI.indentLevel--;
        }

        /// <summary>
        /// 目の可動域の上書き。上下左右の角度の入力欄は、目が動く向きに合わせて十字に並べる。
        /// 左右はアバター自身から見た向きで、DescriptorのLooking LeftとLooking Rightに対応する。
        /// 向きの確認はシーンビューのNDMFプレビューで行う
        /// </summary>
        private void DrawEyeLookRange()
        {
            EditorGUILayout.LabelField(S("inspector.section.eye_look_range"), EditorStyles.boldLabel);

            var enabled = _eyeLookRange.FindPropertyRelative(nameof(EyeLookRangeSettings.enabled));
            var angles = EyeLookRangeAngleFields.Select(field => _eyeLookRange.FindPropertyRelative(field)).ToArray();

            // 複数選択のあいだは、アバターごとに値が違うのでDescriptorの値を読まない
            var descriptor = _report != null ? _report.Descriptor : null;
            // Eye Lookが無効でも、保存されている回転を読む。ビルド中の補正でEye Lookが有効になると、その回転が使われる
            var current = FaceTrackingDescriptorAccess.GetStoredEyeLookAngles(descriptor);

            EditorGUI.BeginChangeCheck();

            EditorGUI.BeginChangeCheck();
            EditorGUILayout.PropertyField(enabled, G("inspector.eye_look_range.enabled"));
            if (EditorGUI.EndChangeCheck() && enabled.boolValue)
            {
                InitializeEyeLookRanges();
            }

            bool overriding = enabled.boolValue && !enabled.hasMultipleDifferentValues;
            if (overriding && _report != null && _report.HasAvatar && !WillEyeLookBeEnabled(_report))
            {
                EditorGUILayout.HelpBox(
                    S("diag." + DiagnosticCodes.EyeLookRangeNotApplied) + "\n"
                    + S("diag." + DiagnosticCodes.EyeLookRangeNotApplied + ":description"),
                    MessageType.Info);
            }

            DrawEyeLookAngleCross(angles, current, overriding);

            if (overriding)
            {
                using (new EditorGUI.DisabledScope(current == null))
                {
                    if (GUILayout.Button(S("inspector.eye_look_range.load_current")))
                    {
                        LoadEyeLookAngles(angles, current);
                    }
                }
            }

            DrawEyeLookPreviewDirection(descriptor, angles, current, overriding);
            EditorGUILayout.HelpBox(S("inspector.eye_look_range.description"), MessageType.Info);

            if (EditorGUI.EndChangeCheck())
            {
                // プレビューは角度を毎フレーム読む。値を書き込んだ後でシーンビューを描き直す
                EditorApplication.delayCall += SceneView.RepaintAll;
            }
        }

        /// <summary>
        /// 上書きを初めて有効にしたコンポーネントへ、今の可動域から調整を始められるようDescriptorの値を入れる。
        /// 複数選択ではアバターごとに値が違うので、選んでいるコンポーネントごとに自分のアバターのDescriptorから読む。
        /// 入れずに有効にすると、角度が0°のままビルドで書き込まれ、目が動かなくなる
        /// </summary>
        private void InitializeEyeLookRanges()
        {
            serializedObject.ApplyModifiedProperties();
            foreach (var selected in targets)
            {
                var component = selected as NativeFTManagerComponent;
                if (component == null)
                {
                    continue;
                }

                var single = new SerializedObject(component);
                var range = single.FindProperty(nameof(NativeFTManagerComponent.eyeLookRange));
                var initialized = range.FindPropertyRelative(nameof(EyeLookRangeSettings.initialized));
                if (initialized.boolValue)
                {
                    continue;
                }

                var descriptor = component.GetComponentInParent<VRCAvatarDescriptor>(true);
                LoadEyeLookAngles(
                    EyeLookRangeAngleFields.Select(field => range.FindPropertyRelative(field)).ToArray(),
                    FaceTrackingDescriptorAccess.GetStoredEyeLookAngles(descriptor));
                initialized.boolValue = true;
                single.ApplyModifiedProperties();
            }

            serializedObject.Update();
        }

        /// <summary>
        /// ビルドで可動域を書き込む時点で、Eye Lookが有効か。
        /// Eye Gaze Modeなどの補正（I-07）がEye Lookを有効にする場合は、補正後の状態で見る
        /// </summary>
        private static bool WillEyeLookBeEnabled(InspectUseCase.Report report)
        {
            if (report.EyeLookCorrection != null)
            {
                return report.EyeLookCorrection.After.Enabled;
            }

            var settings = FaceTrackingDescriptorAccess.ReadEyeLookSettings(report.Descriptor);
            return settings != null && settings.Enabled;
        }

        /// <summary>
        /// 4つの角度を、Descriptorの現在の回転角で置き換える。読めないときは0°を入れる
        /// </summary>
        private static void LoadEyeLookAngles(SerializedProperty[] angles, IReadOnlyList<float> current)
        {
            for (int i = 0; i < angles.Length; i++)
            {
                angles[i].floatValue = current != null ? EyeLookRangeSettings.ClampDegrees(current[i]) : 0f;
            }
        }

        /// <summary>
        /// 上下左右の角度の入力欄を十字に並べる。上書きが無効のあいだは、Descriptorの現在の値を入力できない欄で見せる
        /// </summary>
        private static void DrawEyeLookAngleCross(SerializedProperty[] angles, IReadOnlyList<float> current, bool overriding)
        {
            float line = EditorGUIUtility.singleLineHeight;
            bool showCurrent = overriding && current != null;
            float cellHeight = line * (showCurrent ? 3f : 2f) + EditorGUIUtility.standardVerticalSpacing;
            const float padding = 6f;

            var area = EditorGUI.IndentedRect(EditorGUILayout.GetControlRect(false, cellHeight * 3f + padding * 2f));
            GUI.Box(area, GUIContent.none, EditorStyles.helpBox);

            float cellWidth = Mathf.Min(
                EyeLookRangeCellMaxWidth,
                (area.width - padding * 2f - EyeLookRangeCellSpacing * 2f) / 3f);

            // 列と行は、上を(1, 0)、左を(0, 1)、右を(2, 1)、下を(1, 2)に置く
            DrawEyeLookAngleCell(area, 1, 0, cellWidth, cellHeight, EyeLookDirection.Up, angles, current, overriding);
            DrawEyeLookAngleCell(area, 0, 1, cellWidth, cellHeight, EyeLookDirection.Left, angles, current, overriding);
            DrawEyeLookAngleCell(area, 2, 1, cellWidth, cellHeight, EyeLookDirection.Right, angles, current, overriding);
            DrawEyeLookAngleCell(area, 1, 2, cellWidth, cellHeight, EyeLookDirection.Down, angles, current, overriding);
        }

        private static void DrawEyeLookAngleCell(
            Rect area,
            int column,
            int row,
            float width,
            float height,
            EyeLookDirection direction,
            SerializedProperty[] angles,
            IReadOnlyList<float> current,
            bool overriding)
        {
            const float padding = 6f;
            float line = EditorGUIUtility.singleLineHeight;
            float x = area.center.x + (column - 1) * (width + EyeLookRangeCellSpacing) - width / 2f;
            float y = area.y + padding + row * height;
            var property = angles[(int)direction];

            if (_centeredLabelStyle == null)
            {
                _centeredLabelStyle = new GUIStyle(EditorStyles.label) { alignment = TextAnchor.MiddleCenter };
            }

            GUI.Label(
                new Rect(x, y, width, line),
                S("inspector.eye_look_range.degrees", S(EyeLookDirectionLabelKeys[(int)direction])),
                _centeredLabelStyle);

            var fieldRect = new Rect(x, y + line, width, line);
            if (overriding)
            {
                EditorGUI.BeginProperty(fieldRect, GUIContent.none, property);
                EditorGUI.BeginChangeCheck();
                float value = EditorGUI.FloatField(fieldRect, property.floatValue);
                if (EditorGUI.EndChangeCheck())
                {
                    property.floatValue = EyeLookRangeSettings.ClampDegrees(value);
                }

                EditorGUI.EndProperty();
            }
            else
            {
                using (new EditorGUI.DisabledScope(true))
                {
                    EditorGUI.showMixedValue = current == null && property.hasMultipleDifferentValues;
                    EditorGUI.FloatField(fieldRect, current != null ? current[(int)direction] : property.floatValue);
                    EditorGUI.showMixedValue = false;
                }
            }

            if (overriding && current != null)
            {
                GUI.Label(
                    new Rect(x, y + line * 2f, width, line),
                    S("inspector.eye_look_range.current", current[(int)direction].ToString("0.#")),
                    EditorStyles.centeredGreyMiniLabel);
            }
        }

        /// <summary>
        /// プレビューする向きの選択。選択はエディタの一時的な状態で、コンポーネントには保存しない。
        /// 実機で目のボーンが回らない設定のときは、プレビューの姿勢と見た目が一致しないので選べなくする
        /// </summary>
        private void DrawEyeLookPreviewDirection(
            VRCAvatarDescriptor descriptor,
            SerializedProperty[] angles,
            IReadOnlyList<float> current,
            bool overriding)
        {
            var component = (NativeFTManagerComponent)target;
            var availability = _report != null && descriptor != null
                ? EyeLookRange.GetPreviewAvailability(FaceTrackingDescriptorAccess.ReadEyeLookSettings(descriptor))
                : EyeLookPreviewAvailability.NoDescriptor;
            bool available = availability == EyeLookPreviewAvailability.Available;
            if (!available && Event.current.type == EventType.Layout)
            {
                EyeLookRangePreview.Clear(component);
            }

            var direction = available ? EyeLookRangePreview.GetDirection(component) : null;
            int selected = direction.HasValue ? (int)direction.Value + 1 : 0;
            var labels = new[] { S("inspector.eye_look_range.preview.none") }
                .Concat(EyeLookDirectionLabelKeys.Select(key => S(key)))
                .ToArray();

            using (new EditorGUI.DisabledScope(!available))
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.PrefixLabel(G("inspector.eye_look_range.preview"));
                int next = GUILayout.Toolbar(selected, labels);
                if (next != selected)
                {
                    EyeLookRangePreview.SetDirection(
                        component,
                        next == 0 ? (EyeLookDirection?)null : (EyeLookDirection)(next - 1));
                    SceneView.RepaintAll();
                }
            }

            switch (availability)
            {
                case EyeLookPreviewAvailability.EyeLookDisabled:
                    EditorGUILayout.HelpBox(S("inspector.eye_look_range.preview_unavailable.eye_look_disabled"), MessageType.Info);
                    break;
                case EyeLookPreviewAvailability.NoEyeBones:
                    EditorGUILayout.HelpBox(S("inspector.eye_look_range.preview_unavailable.no_eye_bones"), MessageType.Info);
                    break;
                case EyeLookPreviewAvailability.FaceTrackingGaze:
                    EditorGUILayout.HelpBox(S("inspector.eye_look_range.preview_unavailable.face_tracking"), MessageType.Info);
                    break;
                case EyeLookPreviewAvailability.Available:
                    if (direction.HasValue)
                    {
                        int index = (int)direction.Value;
                        float degrees = overriding
                            ? angles[index].floatValue
                            : current != null ? current[index] : 0f;
                        EditorGUILayout.HelpBox(
                            S("inspector.eye_look_range.previewing", S(EyeLookDirectionLabelKeys[index]), degrees.ToString("0.#")),
                            MessageType.Info);
                    }

                    break;
            }
        }

        /// <summary>
        /// FaceEmoの抑制（仕様書10.3）。無効のあいだは詳細を出さない
        /// </summary>
        private void DrawFaceEmoSuppression()
        {
            EditorGUILayout.LabelField(S("inspector.section.face_emo"), EditorStyles.boldLabel);

            var enabled = _faceEmoSuppression.FindPropertyRelative(nameof(FaceEmoSuppressionSettings.enabled));
            EditorGUILayout.PropertyField(enabled, G("inspector.face_emo.enabled"));
            if (!enabled.hasMultipleDifferentValues && !enabled.boolValue)
            {
                return;
            }

            EditorGUI.indentLevel++;
            EditorGUILayout.HelpBox(S("inspector.face_emo.description"), MessageType.Info);

            EditorGUILayout.HelpBox(S("inspector.face_emo.expression_control"), MessageType.Info);
            EditorGUILayout.PropertyField(
                _faceEmoSuppression.FindPropertyRelative(nameof(FaceEmoSuppressionSettings.faceEmoteIndex)),
                G("prop.face_emote_index"));

            var trigger = _faceEmoSuppression.FindPropertyRelative(nameof(FaceEmoSuppressionSettings.trigger));
            DrawLocalizedEnumPopup(trigger, "prop.face_emo_trigger", TriggerLabelKeys);
            if (!trigger.hasMultipleDifferentValues && trigger.enumValueIndex == (int)FaceEmoSuppressionTrigger.LipOnly)
            {
                EditorGUILayout.HelpBox(S("inspector.face_emo.lip_only"), MessageType.Warning);
            }

            EditorGUILayout.Space();
            DrawExtraParameters();

            EditorGUILayout.Space();
            EditorGUILayout.PropertyField(
                _faceEmoSuppression.FindPropertyRelative(nameof(FaceEmoSuppressionSettings.removeFxLayers)),
                G("prop.remove_fx_layers"),
                true);
            EditorGUILayout.HelpBox(S("inspector.remove_fx_layers"), MessageType.Info);
            EditorGUI.indentLevel--;
        }

        private void DrawExtraParameters()
        {
            // ReorderableListは複数選択中の配列を扱えない。標準の配列表示へ戻すと、
            // 「+」が末尾の項目を複製して既定値の項目を作れないため、複数選択中は編集させない。
            // 一覧の中身はアバターごとに違うので、まとめて編集できても得るものは少ない
            if (serializedObject.isEditingMultipleObjects)
            {
                EditorGUILayout.LabelField(G("prop.extra_parameters"));
                EditorGUILayout.HelpBox(S("inspector.extra_parameters.multi_edit"), MessageType.Info);
            }
            else
            {
                // ReorderableListはインデントを考慮しないので、字下げを外して描く
                int indent = EditorGUI.indentLevel;
                EditorGUI.indentLevel = 0;
                GetExtraParameterList().DoLayoutList();
                EditorGUI.indentLevel = indent;
            }

            EditorGUILayout.HelpBox(S("inspector.extra_parameters"), MessageType.Info);
        }

        /// <summary>
        /// 追加パラメーターの一覧を作る
        ///
        /// 標準の配列表示の「+」は末尾の項目を複製する。複製では、解除時の扱いなどの既定値が
        /// 新しい項目へ入らず、同じメニューアイテムを指す項目もできてしまう。
        /// 追加のときは既定値の項目を作るよう差し替える
        /// </summary>
        private ReorderableList GetExtraParameterList()
        {
            // serializedObjectはエディタの生存中変わらないため、一度作った一覧を使い回す
            if (_extraParameterList != null)
            {
                return _extraParameterList;
            }

            var property = _faceEmoSuppression.FindPropertyRelative(nameof(FaceEmoSuppressionSettings.extraParameters));
            var list = new ReorderableList(serializedObject, property, true, true, true, true);

            list.drawHeaderCallback = rect => EditorGUI.LabelField(rect, G("prop.extra_parameters"));

            list.elementHeightCallback = index =>
                EditorGUI.GetPropertyHeight(property.GetArrayElementAtIndex(index), true)
                + EditorGUIUtility.standardVerticalSpacing;

            list.drawElementCallback = (rect, index, isActive, isFocused) =>
            {
                // 折りたたみの三角が一覧のつまみと重ならないよう、字下げ分だけずらす
                const float foldoutIndent = 12f;
                rect.x += foldoutIndent;
                rect.width -= foldoutIndent;
                rect.y += EditorGUIUtility.standardVerticalSpacing / 2f;
                rect.height -= EditorGUIUtility.standardVerticalSpacing;

                EditorGUI.PropertyField(rect, property.GetArrayElementAtIndex(index), true);
            };

            list.onAddCallback = reorderable =>
            {
                var index = property.arraySize;
                property.arraySize++;

                var element = property.GetArrayElementAtIndex(index);
                ExtraParameterEntryDrawer.ApplyDefaults(element);
                element.isExpanded = true;

                reorderable.index = index;
            };

            _extraParameterList = list;
            return list;
        }

        /// <summary>
        /// 訳語を当てたenumのポップアップを描く
        /// </summary>
        /// <remarks>
        /// PropertyFieldではC#の識別子がそのまま出るため、ポップアップを自前で描く。
        /// BeginPropertyで囲むと、プレハブインスタンス上での上書き表示と
        /// 右クリックのRevertが、通常のフィールドと同じように働く
        /// </remarks>
        private static void DrawLocalizedEnumPopup(
            SerializedProperty property, string labelKey, IReadOnlyList<string> optionKeys)
        {
            DrawLocalizedEnumPopup(EditorGUILayout.GetControlRect(), property, labelKey, optionKeys);
        }

        /// <summary>
        /// 一覧の項目の中など、位置が決まっている場所に訳語を当てたenumのポップアップを描く
        /// </summary>
        private static void DrawLocalizedEnumPopup(
            Rect rect, SerializedProperty property, string labelKey, IReadOnlyList<string> optionKeys)
        {
            var options = new GUIContent[optionKeys.Count];
            for (var i = 0; i < options.Length; i++)
            {
                options[i] = G(optionKeys[i]);
            }

            var label = EditorGUI.BeginProperty(rect, G(labelKey), property);

            EditorGUI.BeginChangeCheck();
            EditorGUI.showMixedValue = property.hasMultipleDifferentValues;

            // enumValueIndexは宣言順の添字なので、選択肢の並びと対応する
            var selected = EditorGUI.Popup(rect, label, property.enumValueIndex, options);

            EditorGUI.showMixedValue = false;
            if (EditorGUI.EndChangeCheck())
            {
                property.enumValueIndex = selected;
            }

            EditorGUI.EndProperty();
        }

        private static bool IsFeatureEnabled(NativeFTManagerComponent component, CorrectionFeature feature)
        {
            switch (feature)
            {
                case CorrectionFeature.Emulation:
                    return component.enableEmulation;
                case CorrectionFeature.Limits:
                    return component.enableLimits;
                default:
                    return component.enableEyeSync;
            }
        }

        private static bool IsExcluded(NativeFTManagerComponent component, string id)
        {
            return component.excludedRules != null && component.excludedRules.Contains(id);
        }

        private void SetExcluded(NativeFTManagerComponent[] components, string id, bool excluded)
        {
            // 書き換えはSerializedObjectを通さずに行うので、先に保留中の変更を書き戻し、後で読み直す
            serializedObject.ApplyModifiedProperties();
            Undo.RecordObjects(components, S("inspector.undo.rules"));
            foreach (var component in components)
            {
                if (component.excludedRules == null)
                {
                    component.excludedRules = new System.Collections.Generic.List<string>();
                }

                component.excludedRules.Remove(id);
                if (excluded)
                {
                    component.excludedRules.Add(id);
                }

                MarkModified(component);
            }

            serializedObject.Update();
        }

        private static void DrawEstimate(InspectUseCase.Report report)
        {
            var estimate = report.Estimate;
            EditorGUILayout.LabelField(S("inspector.section.estimate"), EditorStyles.boldLabel);
            EditorGUILayout.LabelField(
                S("inspector.estimate.sets"),
                S("inspector.estimate.sets_value", estimate.SplitSetCount, estimate.GateSetCount));
            EditorGUILayout.LabelField(
                S("inspector.estimate.behaviors"),
                S("inspector.estimate.behaviors_value", estimate.BehaviorCount, estimate.ExistingBehaviorCount));
            EditorGUILayout.LabelField(
                S("inspector.estimate.instructions"),
                S("inspector.estimate.instructions_value",
                    estimate.TotalInstructions,
                    CustomExpression.AvatarInstructionLimit,
                    estimate.Instructions));
            EditorGUILayout.LabelField(S("inspector.estimate.operations"), estimate.Operations.ToString());
            EditorGUILayout.LabelField(
                S("inspector.estimate.synced_bits"),
                S("inspector.estimate.synced_bits_value",
                    estimate.TotalSyncedBits,
                    BuildEstimate.SyncedBitLimit,
                    estimate.SyncedBits));
            EditorGUILayout.LabelField(S("inspector.estimate.fx_layers"), estimate.FxLayerCount.ToString());

            if (report.EstimateExcludesGenerator)
            {
                EditorGUILayout.HelpBox(S("inspector.estimate.generator_note"), MessageType.Info);
            }
        }

        private static void DrawStatus(InspectUseCase.Report report)
        {
            if (report.HasAvatar)
            {
                EditorGUILayout.LabelField(S("inspector.section.status"), EditorStyles.boldLabel);
                EditorGUILayout.LabelField(
                    S("inspector.status.sets"),
                    S("inspector.status.sets_value", report.SetCount, report.AssignedKeyCount));
                EditorGUILayout.LabelField(
                    S("inspector.status.use_all_tracking_keys"),
                    S(report.UseAllTrackingKeys ? "common.on" : "common.off"));
                EditorGUILayout.LabelField(S("inspector.status.generator"), S(GetGeneratorStatusKey(report)));

                var ma = report.Snapshot != null ? report.Snapshot.Ma : null;
                if (ma != null && ma.IsPresent)
                {
                    EditorGUILayout.LabelField(
                        S("inspector.status.ma_native_ft"),
                        S(
                            ma.ClearBaseConfiguration
                                ? "inspector.status.ma_native_ft_value_clear"
                                : "inspector.status.ma_native_ft_value",
                            ma.ComponentCount,
                            ma.Sets.Count,
                            ma.Behaviors.Count,
                            ma.Meshes.Count));
                }
            }

            foreach (var diagnostic in report.Diagnostics)
            {
                EditorGUILayout.HelpBox(
                    S(diagnostic.LocalizationKey, diagnostic.Args) + "\n"
                    + S(diagnostic.LocalizationKey + ":description", diagnostic.Args),
                    ToMessageType(diagnostic.Severity));

                if (diagnostic.Code == DiagnosticCodes.EyeLookNotFaceTracking && report.Descriptor != null)
                {
                    DrawEyeLookFixButton(report);
                }
            }
        }

        /// <summary>
        /// W-21の対処。ビルド時に複製へ書くのと同じ値を、シーンのDescriptorへUndo付きで書く（仕様書5.7）
        /// </summary>
        private static void DrawEyeLookFixButton(InspectUseCase.Report report)
        {
            if (!GUILayout.Button(S("inspector.eye_look.apply")))
            {
                return;
            }

            var descriptor = report.Descriptor;
            Undo.RecordObject(descriptor, S("inspector.undo.eye_look"));
            FaceTrackingDescriptorAccess.WriteEyeLookSettings(descriptor, report.EyeLookCorrection.After);
            PrefabUtility.RecordPrefabInstancePropertyModifications(descriptor);
            EditorUtility.SetDirty(descriptor);
        }

        private static string GetGeneratorStatusKey(InspectUseCase.Report report)
        {
            switch (report.Generator)
            {
                case GeneratorPresence.Present:
                    return report.GeneratorSetWriteEnabled
                        ? "inspector.status.generator_set_write"
                        : "inspector.status.generator_present";
                case GeneratorPresence.NotInstalled:
                    return "inspector.status.generator_not_installed";
                default:
                    return "inspector.status.generator_none";
            }
        }

        /// <summary>
        /// 選んでいるコンポーネントが、どれもメニューをヒエラルキーで持つか
        /// </summary>
        private bool IsHierarchyMenu()
        {
            return !_menuMode.hasMultipleDifferentValues && _menuMode.enumValueIndex == (int)NativeFTMenuMode.Hierarchy;
        }

        private void DrawToggles()
        {
            EditorGUILayout.LabelField(S("inspector.section.toggles"), EditorStyles.boldLabel);

            if (_menuMode.hasMultipleDifferentValues)
            {
                EditorGUILayout.HelpBox(S("inspector.menu.mixed_modes"), MessageType.Info);
                return;
            }

            if (IsHierarchyMenu())
            {
                DrawHierarchyToggles();
                return;
            }

            EditorGUILayout.HelpBox(S("inspector.menu.generated"), MessageType.Info);
            if (GUILayout.Button(S("inspector.menu.expand")))
            {
                ExpandMenus();
            }
        }

        /// <summary>
        /// ビルド時にメニューを作るコンポーネントの設定を、そのままMenu Itemの階層にする（仕様書6.1）。
        /// 0.1.0-test8までに作ったコンポーネントの移行に使う
        /// </summary>
        private void ExpandMenus()
        {
            serializedObject.ApplyModifiedProperties();
            var undoName = S("inspector.undo.expand_menu");
            foreach (var component in targets.OfType<NativeFTManagerComponent>())
            {
                if (ComponentSettings.UsesHierarchyMenu(component))
                {
                    continue;
                }

                var toggles = ComponentSettings.ResolveToggles(component);
                Undo.RecordObject(component, undoName);
                component.menuMode = NativeFTMenuMode.Hierarchy;

                // Menu Itemにしないトグルの固定の値はtogglesに残るので、古い版で保存して表に無いトグルを、
                // 持たないときと同じ値で加えておく。Menu Itemを戻すときにも、この値を既定値に使う
                if (component.toggles == null)
                {
                    component.toggles = new System.Collections.Generic.List<ToggleSettings>();
                }

                foreach (NativeFTToggle toggle in System.Enum.GetValues(typeof(NativeFTToggle)))
                {
                    if (component.toggles.All(settings => settings == null || settings.toggle != toggle))
                    {
                        component.toggles.Add(ToggleSettings.CreateMissing(toggle));
                    }
                }

                MarkModified(component);
                MenuHierarchyBuilder.Expand(component, toggles, undoName);
            }

            serializedObject.Update();
        }

        /// <summary>
        /// ヒエラルキーのメニューのトグル。有無と値はMenu Itemの側で編集するので、トグルの表は置かない。
        /// 機能を生成しない設定のトグルにMenu Itemが残っていれば、ビルド時に外れることだけを知らせる（仕様書6.4）
        /// </summary>
        private void DrawHierarchyToggles()
        {
            EditorGUILayout.HelpBox(S("inspector.menu.hierarchy"), MessageType.Info);

            // 0.1.0-test14までに展開した階層はアイコンが空で、test15までに日本語のエディタで展開した階層は表示名が日本語なので、
            // 後から既定アイコンを入れ、表示名を英語に戻せるようにする（仕様書8.3）
            if (GUILayout.Button(S("inspector.menu.fill_icons")))
            {
                var undoName = S("inspector.undo.menu_item");
                foreach (var component in targets.OfType<NativeFTManagerComponent>())
                {
                    MenuHierarchyBuilder.FillMissingIcons(component, undoName);
                    MenuHierarchyBuilder.RestoreEnglishNames(component, undoName);
                }
            }

            // Menu Itemを消したトグルを、Menu Itemが無いあいだの値で作り直す。今ある項目は変えない
            if (GUILayout.Button(S("inspector.menu.restore_toggles")))
            {
                var undoName = S("inspector.undo.menu_item");
                foreach (var component in targets.OfType<NativeFTManagerComponent>())
                {
                    MenuHierarchyBuilder.RestoreToggles(component, ComponentSettings.GetFeatures(component), undoName);
                }
            }

            if (serializedObject.isEditingMultipleObjects || _report == null || _report.Menu == null)
            {
                return;
            }

            var features = ComponentSettings.GetFeatures((NativeFTManagerComponent)target);
            foreach (NativeFTToggle toggle in System.Enum.GetValues(typeof(NativeFTToggle)))
            {
                if (_report.Menu.Contains(toggle) && !features.IsEnabled(toggle))
                {
                    EditorGUILayout.HelpBox(S("inspector.menu.feature_disabled", MenuPlan.GetLabel(toggle)), MessageType.Info);
                }
            }
        }

        /// <summary>
        /// ヒエラルキーのメニューの感度。系統はRadialのMenu Itemの有無で決まるので、足す・外すボタンを置く。
        /// 保存はMenu Itemの設定に従う
        /// </summary>
        private void DrawHierarchySensitivity()
        {
            if (serializedObject.isEditingMultipleObjects || _report == null || _report.Menu == null)
            {
                EditorGUILayout.HelpBox(S("inspector.menu.hierarchy"), MessageType.Info);
                return;
            }

            var component = (NativeFTManagerComponent)target;
            var menu = _report.Menu;
            foreach (SensitivityChannel channel in System.Enum.GetValues(typeof(SensitivityChannel)))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    var labelKey = channel == SensitivityChannel.Eye ? "inspector.sensitivity.eye" : "inspector.sensitivity.lip";
                    EditorGUILayout.LabelField(G(labelKey), GUILayout.MinWidth(100f));
                    bool present = menu.Contains(channel);
                    if (GUILayout.Button(S(present ? "inspector.menu.remove_radial" : "inspector.menu.add_radial"), GUILayout.Width(160f)))
                    {
                        var undoName = S("inspector.undo.menu_item");
                        if (present)
                        {
                            MenuHierarchyBuilder.RemoveRadial(component, channel, undoName);
                        }
                        else
                        {
                            MenuHierarchyBuilder.AddRadial(component, channel, true, undoName);
                        }

                        GUI.changed = true;
                    }
                }
            }

            if (menu.Radials.Count == 0)
            {
                return;
            }

            EditorGUI.indentLevel++;
            EditorGUILayout.PropertyField(
                _sensitivity.FindPropertyRelative(nameof(SensitivitySettings.maxMultiplier)),
                G("inspector.sensitivity.max_multiplier"));
            EditorGUILayout.HelpBox(S("inspector.sensitivity.description"), MessageType.Info);
            EditorGUI.indentLevel--;
        }

        private static MessageType ToMessageType(DiagnosticSeverity severity)
        {
            switch (severity)
            {
                case DiagnosticSeverity.Error:
                case DiagnosticSeverity.NonFatal:
                    return MessageType.Error;
                case DiagnosticSeverity.Warning:
                    return MessageType.Warning;
                default:
                    return MessageType.Info;
            }
        }
    }
}
