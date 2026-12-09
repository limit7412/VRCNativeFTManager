using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using nadena.dev.ndmf.ui;
using NativeFTManager.Domain;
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

        private SerializedProperty _lerpSpeed;
        private SerializedProperty _excludedSetNames;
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
            _menuMode = serializedObject.FindProperty(nameof(NativeFTManagerComponent.menuMode));
        }

        private void OnDisable()
        {
            UpdateCheck.ResultChanged -= Repaint;
            _extraParameterList = null;
            _customCorrectionList = null;
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            LanguageSwitcher.DrawImmediate();
            EditorGUILayout.LabelField("Kx VRC NativeFT Manager", EditorStyles.boldLabel);

            // 更新の案内はヘッダーの直下へ置く。読み飛ばされない位置で、設定の並びは崩さない
            UpdateNotice.Draw();

            EditorGUILayout.HelpBox(S("inspector.description"), MessageType.Info);

            _report = serializedObject.isEditingMultipleObjects
                ? null
                : InspectUseCase.Inspect((NativeFTManagerComponent)target);
            if (_report != null)
            {
                DrawStatus(_report);
            }

            EditorGUILayout.Space();
            DrawInstallGeneratorButton();

            // Generatorが導入されていなければ、連携の設定は効かないのでグレーアウトする（W-20で案内する）。
            // 値は書き換えない。後からGeneratorを取り込めば、そのまま連携が有効になる
            using (new EditorGUI.DisabledScope(!GeneratorAccess.IsInstalled))
            {
                EditorGUILayout.PropertyField(_autoSetShapeKeys, G("inspector.auto_set_shape_keys"));
            }

            DrawConvertArkitToUnifiedExpressions();
            DrawGenerateUnifiedExpressionsOnlyShapes();
            DrawAttachGeneratorButton();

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
                EditorGUILayout.PropertyField(_excludedSetNames, G("inspector.excluded_set_names"), true);
                EditorGUI.indentLevel--;
            }

            serializedObject.ApplyModifiedProperties();
        }

        /// <summary>
        /// 「ARKitをUEに変換」。自動セットの下位の設定なので字下げして置く。
        /// 自動セットがオフ、Generatorが無い、または変換に必要な処理を持たない版のときはグレーアウトする。
        /// アバターにGeneratorのコンポーネントがあるときは、変換の代わりにGeneratorの出力名を切り替えるので、そのことを出す。
        /// どの場合も値は書き換えない
        /// </summary>
        private void DrawConvertArkitToUnifiedExpressions()
        {
            bool generatorComponent = _report != null && _report.Generator == GeneratorPresence.Present;
            bool supported = generatorComponent
                ? GeneratorAccess.CanSetOutputNaming
                : GeneratorAccess.CanConvertToUnifiedExpressions;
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
            else if (GeneratorAccess.IsInstalled && !supported)
            {
                // Generatorが無いときはW-20で案内するので、ここでは古い版のときだけ出す
                EditorGUILayout.HelpBox(S("inspector.convert_arkit_to_ue.outdated"), MessageType.None);
            }
        }

        /// <summary>
        /// 「UE専用シェイプキーを追加で生成する」。「ARKitをUEに変換」の下位の設定なので、さらに字下げして置く。
        /// 「ARKitをUEに変換」が使えないかオフのとき、またはGeneratorがUE専用シェイプキーの生成を持たない版のときはグレーアウトする。
        /// アバターにGeneratorのコンポーネントがあるときは、生成の代わりにGeneratorの同じ設定をオンにする。
        /// どの場合も値は書き換えない
        /// </summary>
        private void DrawGenerateUnifiedExpressionsOnlyShapes()
        {
            bool generatorComponent = _report != null && _report.Generator == GeneratorPresence.Present;
            bool convertSupported = generatorComponent
                ? GeneratorAccess.CanSetOutputNaming
                : GeneratorAccess.CanConvertToUnifiedExpressions;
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

            if (convertSupported && !supported)
            {
                // UE変換にも対応していない版のときは、「ARKitをUEに変換」の案内が更新を促すので重ねて出さない
                EditorGUILayout.HelpBox(S("inspector.generate_ue_only.outdated"), MessageType.None);
            }
        }

        /// <summary>
        /// 「VRC ARKit BlendShape GeneratorをDL&amp;インポートする」。
        /// booth版で、Generatorがまだ取り込まれていないときだけ出す。取得中はグレーアウトする
        /// </summary>
        private static void DrawInstallGeneratorButton()
        {
            if (!GeneratorInstaller.IsOffered)
            {
                return;
            }

            using (new EditorGUI.DisabledScope(GeneratorInstaller.IsRunning))
            {
                var label = GeneratorInstaller.IsRunning
                    ? new GUIContent(S("inspector.install_generator.running"))
                    : G("inspector.install_generator");
                if (!GUILayout.Button(label))
                {
                    return;
                }
            }

            // 取り込みはUndoできず、プロジェクトのファイルが増えるので、先に同意を取る
            if (EditorUtility.DisplayDialog(
                    S("dialog.title"),
                    S("inspector.install_generator.confirm", GeneratorInstallPlan.InstallRoot),
                    S("common.ok"),
                    S("common.cancel")))
            {
                GeneratorInstaller.Run();
            }

            // ダイアログで描画が途切れたので、この回は打ち切る
            GUIUtility.ExitGUI();
        }

        /// <summary>
        /// 「MMDのシェイプキーからシェイプキーを作る（プラグインをアタッチ）」。
        /// アバターにGeneratorのコンポーネントを付け、ARKitのシェイプを持たないアバターでもSetを作れるようにする。
        /// 付け先は、対応するGeneratorならアバタールートの子に作るオブジェクト、古い版ならアバタールート（GeneratorAccess.Attach）。
        /// 付いた後は、自動セットがGeneratorのSet書き込みをビルド中だけ有効にする。
        /// アバターの外、複数選択中、すでにGeneratorが付いているときは出さない。Generatorが導入されていなければグレーアウトする
        /// </summary>
        private void DrawAttachGeneratorButton()
        {
            if (_report == null || !_report.HasAvatar || _report.Descriptor == null
                || _report.Generator == GeneratorPresence.Present)
            {
                return;
            }

            using (new EditorGUI.DisabledScope(!GeneratorAccess.IsInstalled))
            {
                if (GUILayout.Button(G("inspector.attach_generator")))
                {
                    // 古い版のGeneratorはルートに付けるので、Managerがルートにあると同じインスペクタの並びが変わる。
                    // 子のオブジェクトに付ける場合も、選択中のオブジェクトの構成が変わり得るので、
                    // 保留中の変更を書き戻してから付け、この回の描画は打ち切る
                    serializedObject.ApplyModifiedProperties();
                    var generator = GeneratorAccess.Attach(
                        _report.Descriptor.gameObject, S("inspector.undo.attach_generator"));
                    if (generator != null)
                    {
                        EditorGUIUtility.PingObject(generator);
                    }

                    GUIUtility.ExitGUI();
                }
            }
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
