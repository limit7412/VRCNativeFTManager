using System;
using System.Globalization;

namespace NativeFTManager.Domain
{
    /// <summary>
    /// Viseme Limitのトグル。口が開いているほど、発話による口パク（ビゼーム）を弱める
    ///
    /// 口を開けたまま話すと、トラッキングが開いた口にビゼームのシェイプが重なり、口が開きすぎる。
    /// そこで、ビゼームが動かすシェイプに、口の開き（JawOpen）に応じた上限のLimitBlendshapeMaxを置き、
    /// ゲートSetで切り替える。口を閉じて話すあいだは上限が1なので、口パクは変わらない。
    /// ゲートの条件は FT ∧ Lip ∧ VisemeLimit。式の入力はSetの重みを受けないので、
    /// FTを使っていないときや口のトラッキングが無効なときはゲートで止める。
    ///
    /// 対象のシェイプはVisemesのトグルと同じで、FTのキーにも割り当てられているシェイプは外す。
    /// 上限を掛けるとFTの口まで抑えるため。
    /// SDKのViseme Dampenと違い、Lip Syncのモードによらず、EXメニューから切り替えられる
    /// </summary>
    internal static class VisemeLimit
    {
        public const string RuleId = "VisemeLimit";

        public const string GateKey = "Gate/VisemeLimit";

        /// <summary>口の開きを読むトラッキングキー</summary>
        public const string InputKey = "JawOpen";

        public static GroupCondition Condition => GroupCondition.Of(
            NativeFTToggle.FaceTracking, NativeFTToggle.LipTracking, NativeFTToggle.VisemeLimit);

        /// <summary>補正を作る設定で、メニューに出さないトグルを畳んでも、ビゼームを弱めることがあるか</summary>
        public static bool IsPossible(ToggleSet toggles)
        {
            return toggles.Features.VisemeLimit && Condition.Simplify(toggles) != null;
        }

        /// <summary>ゲート。弱める条件が常に偽か常に真ならゲートは要らないのでnull</summary>
        public static GateSlot GetGate(ToggleSet toggles)
        {
            if (!IsPossible(toggles))
            {
                return null;
            }

            return Condition.Simplify(toggles).Literals.Count == 0 ? null : new GateSlot(GateKey, Condition);
        }

        /// <summary>
        /// 上限の式。口を閉じているときは1、全開のときは 1 - 強さ になる。強さが1なら、全開で口パクが出なくなる
        /// </summary>
        public static string GetExpression(float strength)
        {
            float clamped = Math.Max(0f, Math.Min(1f, strength));
            if (clamped >= 1f)
            {
                return "1 - " + InputKey;
            }

            return "1 - " + InputKey + " * " + clamped.ToString("0.###", CultureInfo.InvariantCulture);
        }
    }
}
