using DebuffBand.Drawing;

namespace DebuffBand;

/// <summary>プラグインの言語。番号は設定に保存されるので、変えない。</summary>
public enum UiLanguage
{
    /// <summary>まだ選んでいない。ゲームが日本語なら日本語、それ以外なら英語にする。</summary>
    Auto = 0,
    Japanese = 1,
    English = 2,
}

/// <summary>
/// プラグインが自分で書く文章のすべて。日本語と英語を並べて書く。
/// デバフの名前と効果はここになく、いつもゲームの言語のまま出る。
/// </summary>
internal static class Words
{
    /// <summary>言語を選ぶところの見出し。読めない言語になっていても見つけられるよう、どの言語でも同じにする。</summary>
    public const string LanguageLabel = "language";

    /// <summary>選べる言語。それぞれの言語で書く。並びは <see cref="UiLanguage"/> の Japanese から。</summary>
    public static readonly string[] LanguageNames = ["日本語", "English"];

    public static bool English { get; private set; }

    public static void Use(UiLanguage chosen, bool gameIsJapanese) => English = chosen == UiLanguage.Auto ? !gameIsJapanese : chosen == UiLanguage.English;

    private static string Say(string japanese, string english) => English ? english : japanese;

    // ------------------------------------------------------------------
    // 帯
    // ------------------------------------------------------------------

    /// <summary>名前がまだ分からないときに出す文字。</summary>
    public static string UnknownDebuff => Say("名称不明のデバフ", "Unknown debuff");

    /// <summary>残り時間の数字のあとに付ける、「分」の意味の文字。</summary>
    public static string MinuteUnit => Say("分", "m");

    public static string More(int count) => Say($"ほか{count}件", $"+{count} more");

    // ------------------------------------------------------------------
    // 設定画面の全体
    // ------------------------------------------------------------------

    public static string WindowTitle => Say("DebuffBand 設定", "DebuffBand Settings");

    public static string ShowDebuffs => Say("デバフを表示する", "Show my debuffs");

    public static string DesignPage => Say("デザイン", "Design");

    public static string ContentPage => Say("表示する内容", "Contents");

    public static string PlacePage => Say("位置と動き", "Position & motion");

    public static string HidePage => Say("隠すデバフ", "Hidden debuffs");

    public static string TryOnScreen => Say("ゲーム画面で試す", "Try it on screen");

    public static string ShowSample => Say("見本を出す", "Show a sample");

    public static string StopSample => Say("止める", "Stop");

    public static string Version(string version) => Say($"バージョン {version}", $"Version {version}");

    public static string ShrunkSample(float percent) => Say($"見本は {percent:0} % に縮めて表示しています。", $"The sample is shown at {percent:0}% of its real size.");

    public static string ResetPage => Say("このページを初期値に戻す", "Reset this page");

    public static string Percent(float value) => Say($"{value:0} %", $"{value:0}%");

    // ------------------------------------------------------------------
    // デザイン
    // ------------------------------------------------------------------

    public static string NameOf(BandDesign design) => design switch
    {
        BandDesign.Star => Say("星の光", "Starlight"),
        BandDesign.Gear => Say("時の歯車", "Clockwork"),
        BandDesign.Line => Say("シンプル", "Simple"),
        _ => Say("金の銘板", "Golden Plate"),
    };

    public static string NoteOf(BandDesign design) => design switch
    {
        BandDesign.Star => Say("光の線から帯が開き、流れ星のように抜ける", "Opens from light, leaves like a shooting star"),
        BandDesign.Gear => Say("歯車が帯を引き出し、1秒ごとに回る", "A gear draws the band and ticks every second"),
        BandDesign.Line => Say("細い光の線で縁取る、飾りの少ない帯", "A plain band with a thin edge of light"),
        _ => Say("金の枠に光が走り、下のゲージが減っていく", "A gleaming gold frame over a shrinking gauge"),
    };

    // ------------------------------------------------------------------
    // 表示する内容
    // ------------------------------------------------------------------

    public static string EffectText => Say("効果の文章", "Effect text");

    public static string LineLimit => Say("行数の上限", "Maximum lines");

    public static string[] LineNames => [Say("1行", "1 line"), Say("2行", "2 lines"), Say("3行", "3 lines")];

    public static string TimeNumber => Say("残り時間の数字", "Remaining time in numbers");

    public static string TimeNumberNote => Say("数字を消しても、線や輪の動きで残り時間が分かります。", "Without the numbers, the moving lines and rings still show how much time is left.");

    public static string HideStandard => Say("ゲーム標準の文字を消す", "Hide the game's own debuff text");

    public static string HideStandardNote => Say("自分に付いたデバフの文字だけを消します。敵や味方に付いた分は残ります。", "Hides only the flying text for debuffs on you. Text for enemies and allies stays.");

    public static string HoldLabel => Say("表示する時間", "How long to show");

    public static string[] HoldNames => [Say("消えるまで", "Until it ends"), Say("決めた秒数だけ", "For a set time")];

    public static string HoldSeconds => Say("付いてからの秒数", "Seconds after it lands");

    public static string HoldNote => Say("デバフが残っていても、この秒数で消します。付け直されると、また出ます。", "Hides a debuff after this long, even if it is still on you. It comes back when it is applied again.");

    public static string Seconds(int count) => Say($"{count} 秒", $"{count} s");

    public static string DebuffLimit => Say("同時に出す数の上限", "Most debuffs at once");

    public static string DebuffLimitNote => Say("上限を超えると、新しいものを優先して出し、下に「ほか2件」のように書きます。", "Above this, only the newest are shown, with a note such as \"+2 more\" below them.");

    public static string Debuffs(int count) => Say($"{count} 個", $"{count}");

    public static string NotShownIn => Say("PvP、ムービー、撮影モードでは表示しません。", "Not shown in PvP, cutscenes, or Group Pose.");

    // ------------------------------------------------------------------
    // 位置と動き
    // ------------------------------------------------------------------

    public static string PlaceHeading => Say("位置と大きさ", "Position and size");

    public static string PlaceOnScreen => Say("画面で位置を決める", "Move on screen");

    public static string PlaceAt(float x, float y) => Say($"横 {x:0} %、縦 {y:0} %", $"X {x:0}%, Y {y:0}%");

    public static string Size => Say("大きさ", "Size");

    public static string Align => Say("行のそろえ方", "Row alignment");

    public static string[] AlignNames => [Say("左の端をそろえる", "Left edge"), Say("行ごとに中央", "Centered")];

    public static string MotionHeading => Say("動き", "Motion");

    public static string From => Say("入る向き", "Comes in");

    public static string[] FromNames => [Say("左から", "From the left"), Say("右から", "From the right")];

    public static string To => Say("出る向き", "Goes out");

    public static string[] ToNames => [Say("左へ", "To the left"), Say("右へ", "To the right")];

    public static string Speed => Say("動きの速さ", "Motion speed");

    // ------------------------------------------------------------------
    // 位置決め
    // ------------------------------------------------------------------

    public static string PlaceGuide => Say("一覧をつかんで、好きな場所へ動かしてください。", "Drag the list to where you want it.");

    public static string PlaceReset => Say("初期の位置", "Reset");

    public static string PlaceCancel => Say("やめる", "Cancel");

    public static string PlaceDone => Say("決定", "Done");

    // ------------------------------------------------------------------
    // 隠すデバフ
    // ------------------------------------------------------------------

    public static string HideNote => Say("最近自分に付いたデバフが、新しい順に並びます。隠したデバフは、いつもここに残ります。", "Debuffs you had recently, newest first. The ones you hide always stay in this list.");

    public static string HideEmpty => Say("まだ何もありません。デバフが付くと、ここに並びます。", "Nothing here yet. Debuffs will be listed here once you get them.");

    public static string[] HideNames => [Say("表示する", "Show"), Say("隠す", "Hide")];

    public static string HiddenCount(int count) => count switch
    {
        0 => Say("隠しているデバフはありません。", "No debuffs are hidden."),
        1 => Say("1件を隠しています。", "1 debuff is hidden."),
        _ => Say($"{count}件を隠しています。", $"{count} debuffs are hidden."),
    };

    public static string ShowAll => Say("すべて表示に戻す", "Show all of them again");

    // ------------------------------------------------------------------
    // 問題の知らせ
    // ------------------------------------------------------------------

    public static string SaveFailed => Say("設定を保存できませんでした。今の設定は、ゲームを終えると失われます。", "Could not save the settings. They will be lost when you close the game.");

    public static string FontsFailed(string reason) => Say($"文字を用意できませんでした: {reason}", $"Could not prepare the fonts: {reason}");

    public static string StandardStopped => Say("エラーが続いたため、標準の文字に戻しました。入れ直すと、もう一度試します。", "Errors kept happening, so the game's text is back. Turn this off and on to try again.");

    public static string StandardFailed => Say("今のゲームでは使えませんでした。標準の文字は、そのまま出ます。", "This does not work with the current game version. The game's text is still shown.");

    // ------------------------------------------------------------------
    // チャット
    // ------------------------------------------------------------------

    public static string CommandHelp => Say(
        "設定画面を開きます。「/dband on」と「/dband off」で表示の切り替え、「/dband test」で見本の表示、「/dband log」で不具合を調べるための記録の保存ができます。",
        "Opens the settings. \"/dband on\" and \"/dband off\" show or hide the list, \"/dband test\" shows a sample, and \"/dband log\" saves a record for troubleshooting.");

    public static string Stopped => Say("エラーが続いたため、表示を止めました。プラグインを読み込み直すまで、このままです。", "Stopped because errors kept happening. The list stays off until the plugin is reloaded.");

    public static string SampleStarted => Say("見本を表示しています。もう一度「/dband test」で止まります。", "Showing a sample. Use \"/dband test\" again to stop it.");

    public static string SampleStopped => Say("見本を止めました。", "The sample is off.");

    public static string DesignChanged(BandDesign design) => Say($"デザインを「{NameOf(design)}」にしました。", $"The design is now {NameOf(design)}.");

    public static string Usage(string version, bool on) => Say(
        $"バージョン {version}、表示は{(on ? "オン" : "オフ")}です。「/dband」だけで設定画面が開きます。あとに付けられるのは、on、off、test、log です。",
        $"Version {version}, the list is {(on ? "on" : "off")}. \"/dband\" alone opens the settings. You can add on, off, test, or log.");

    public static string Shown => Say("デバフの一覧を表示します。", "The debuff list is on.");

    public static string Hidden => Say("デバフの一覧を隠しました。", "The debuff list is off.");

    public static string RecordsSaved(int count) => Say($"記録 {count}件を保存しました。", $"Records saved: {count}.");

    public static string RecordsFailed(string reason) => Say($"記録を保存できませんでした: {reason}", $"Could not save the records: {reason}");
}
