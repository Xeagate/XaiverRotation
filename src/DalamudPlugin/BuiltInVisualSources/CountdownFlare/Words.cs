using System;
using System.Linq;
using CountdownFlare.Drawing;

namespace CountdownFlare;

/// <summary>プラグインの言語。番号は設定に保存されるので、変えない。</summary>
public enum UiLanguage
{
    /// <summary>まだ選んでいない。ゲームが日本語なら日本語、それ以外なら英語にする。</summary>
    Auto = 0,
    Japanese = 1,
    English = 2,
}

/// <summary>プラグインが書く文章のすべて。日本語と英語を並べて書き、ほかの場所には直接書かない。</summary>
internal static class Words
{
    /// <summary>言語を選ぶところの見出し。読めない言語になっていても見つけられるよう、どの言語でも同じにする。</summary>
    public const string LanguageLabel = "language";

    /// <summary>選べる言語。それぞれの言語で書く。並びは <see cref="UiLanguage"/> の Japanese から。</summary>
    public static readonly string[] LanguageNames = ["日本語", "English"];

    private static readonly string[][] DecimalNamesIn = [["なし", "1桁", "2桁"], ["None", "1 digit", "2 digits"]];
    private static readonly string[][] CalmNamesIn = [["小さく控えめ", "最後と同じ強さ"], ["Small and calm", "Full strength"]];

    public static bool English { get; private set; }

    public static void Use(UiLanguage chosen, bool gameIsJapanese) => English = chosen == UiLanguage.Auto ? !gameIsJapanese : chosen == UiLanguage.English;

    // ------------------------------------------------------------------
    // 設定画面の全体
    // ------------------------------------------------------------------

    public static string WindowTitle => Say("CountdownFlare 設定", "CountdownFlare Settings");

    public static string ShowCountdown => Say("カウントを表示する", "Show the countdown");

    public static string LookPage => Say("演出", "Look");

    public static string FacePage => Say("文字と色", "Font & color");

    public static string ContentPage => Say("表示する内容", "Contents");

    public static string PlacePage => Say("位置と大きさ", "Position & size");

    public static string TryOnScreen => Say("ゲーム画面で試す", "Try it on screen");

    public static string PlaySample => Say("見本を流す", "Play a sample");

    public static string StopSample => Say("止める", "Stop");

    public static string Version(string version) => Say($"バージョン {version}", $"Version {version}");

    public static string ResetPage => Say("このページを初期値に戻す", "Reset this page");

    public static string SaveFailed => Say("設定を保存できませんでした。ゲームを終えると、変えた内容が元に戻ります。", "Could not save the settings. Your changes will be lost when the game closes.");

    // ------------------------------------------------------------------
    // 演出、文字と色
    // ------------------------------------------------------------------

    public static string NameOf(CountLook look) => look switch
    {
        CountLook.Simple => Say("シンプル", "Simple"),
        CountLook.Arcs => Say("回る弧", "Turning arcs"),
        CountLook.Core => Say("光のコア", "Light core"),
        CountLook.Dial => Say("時計盤", "Clock dial"),
        CountLook.Slam => Say("打ち込み", "Impact"),
        _ => Say("静かな光", "Quiet light"),
    };

    public static string NoteOf(CountLook look) => look switch
    {
        CountLook.Simple => Say("細い輪を、光が1周する", "A light circles a thin ring"),
        CountLook.Arcs => Say("3本の弧が素早く回る", "Three arcs turn and stop"),
        CountLook.Core => Say("光が走り、輪が灯っていく", "Rings light up one by one"),
        CountLook.Dial => Say("文字盤と歯車が進む", "A dial and gears tick on"),
        CountLook.Slam => Say("火花が散り、数字が砕ける", "Sparks fly, numbers shatter"),
        _ => Say("数字が静かに入れ替わる", "Numbers change softly"),
    };

    public static string Face => Say("数字の書体", "Number font");

    public static string Color => Say("色", "Color");

    public static string AutoNote => Say("「おまかせ」は、演出ごとに合う書体と色になります。", "\"Auto\" uses the font and color that suit each look.");

    public static string NameOf(NumberFace face) => face switch
    {
        NumberFace.Stone => Say("石碑", "Stone"),
        NumberFace.Grimoire => Say("魔導書", "Grimoire"),
        NumberFace.Angular => Say("角ばった文字", "Angular"),
        NumberFace.Round => Say("丸文字", "Rounded"),
        NumberFace.Dot => Say("ドット", "Pixel"),
        _ => Say("おまかせ", "Auto"),
    };

    public static string NameOf(CountColor color) => color switch
    {
        CountColor.Sky => Say("水色", "Sky"),
        CountColor.Violet => Say("紫", "Violet"),
        CountColor.Gold => Say("金", "Gold"),
        CountColor.Blue => Say("青", "Blue"),
        CountColor.Red => Say("紅", "Crimson"),
        CountColor.Silver => Say("銀", "Silver"),
        _ => Say("おまかせ", "Auto"),
    };

    // ------------------------------------------------------------------
    // 表示する内容
    // ------------------------------------------------------------------

    public static string From => Say("表示を始める秒数", "Start showing at");

    public static string SecondsLeft(int seconds) => Say($"残り {seconds} 秒", $"{seconds} s left");

    public static string Decimals => Say("小数点", "Decimals");

    /// <summary>並びは、小数点以下の桁数の順。</summary>
    public static string[] DecimalNames => DecimalNamesIn[English ? 1 : 0];

    public static string Early => Say("6秒より前の動き", "Motion before 6 s");

    /// <summary>並びは、控えめ、そのまま。</summary>
    public static string[] CalmNames => CalmNamesIn[English ? 1 : 0];

    public static string StartEffect => Say("STARTの演出", "START effect");

    public static string HideStandard => Say("ゲーム標準のカウントを隠す", "Hide the game's own countdown");

    public static string HideStandardNote => Say("隠すのは、このカウントが出ている間だけです。標準の表示は、残り5秒から出ます。", "Hidden only while this countdown is showing. The game shows its own from 5 seconds.");

    public static string HideText => Say("「戦闘開始まで○秒!」を隠す", "Hide the \"Battle commencing\" text");

    public static string HideTextNote => Say("0秒のときの「戦闘開始!」も隠します。", "Also hides \"Engage!\" at zero.");

    public static string Sound => Say("6秒より前も音を鳴らす", "Play a sound before 6 s too");

    public static string SoundNote => Say("残り5秒からの標準の音は、そのまま鳴ります。", "The game's own sounds from 5 seconds stay as they are.");

    public static string NotShownIn => Say("PvP、ムービー、撮影モードでは表示しません。", "Not shown in PvP, cutscenes, or Group Pose.");

    // ------------------------------------------------------------------
    // 位置と大きさ
    // ------------------------------------------------------------------

    public static string Size => Say("大きさ", "Size");

    public static string Percent(float value) => $"{value:0} %";

    public static string SizeNote => Say("画面の高さに合わせて決まるので、解像度が変わっても同じ割合に見えます。", "Follows the height of the screen, so it looks the same at any resolution.");

    public static string Place => Say("位置", "Position");

    public static string PlaceOnScreen => Say("画面で位置を決める", "Place it on screen");

    public static string PlaceAt(float x, float y) => Say($"横 {x:0} %、縦 {y:0} %", $"X {x:0} %, Y {y:0} %");

    public static string DragNote => Say("上の小さな画面の中をつかんでも、動かせます。", "You can also drag it in the small screen above.");

    public static string PlaceGuide => Say("カウントをつかんで、好きな場所へ動かしてください。", "Drag the countdown to where you want it.");

    public static string PlaceReset => Say("画面の中央", "Center");

    public static string PlaceCancel => Say("やめる", "Cancel");

    public static string PlaceDone => Say("決定", "Done");

    // ------------------------------------------------------------------
    // コマンドと知らせ
    // ------------------------------------------------------------------
    public static string CommandHelp => Say(
        "設定画面を開きます。/cflare test で見本を流し、/cflare help で使い方を表示します。",
        "Opens the settings. /cflare test plays a sample, and /cflare help lists the other commands.");

    public static string Stopped => Say(
        "エラーが続いたので表示を止め、標準のカウントに戻しました。プラグインを読み込み直すと、また動きます。",
        "Errors kept happening, so the display has stopped and the standard countdown is back. Reload the plugin to start it again.");

    public static string Shown => Say("カウントを表示します。", "The countdown is shown.");

    public static string Hidden => Say("カウントを隠しました。標準のカウントはそのまま出ます。", "The countdown is hidden. The standard countdown appears as usual.");

    public static string CompareOn => Say(
        "比べる表示をオンにしました。標準のカウントを隠さず、このプラグインの数字を画面の上のほうに出します。",
        "Comparison is on. The standard countdown stays visible, and this plugin draws its numbers higher on the screen.");

    public static string CompareOff => Say("比べる表示をオフにしました。", "Comparison is off.");

    public static string SampleStarted(int seconds) => Say($"{seconds}秒の見本を流します。", $"Playing a {seconds}-second sample.");

    public static string SampleCancelled => Say("見本を途中で中止しました。", "The sample was cancelled.");

    public static string NoSample => Say("見本は流れていません。", "No sample is playing.");

    public static string PictureFailed(string reason) => Say($"数字の画像を作れませんでした: {reason}", $"Could not prepare the numbers: {reason}");

    public static string RecordsSaved(int count) => Say($"{count}件の記録を保存しました。", $"Saved {count} records.");

    public static string RecordsFailed(string reason) => Say($"記録を保存できませんでした: {reason}", $"Could not save the records: {reason}");

    public static string LookList(CountLook now)
    {
        var names = string.Join("\n", Enum.GetValues<CountLook>().Select((look, i) => $"{i + 1}: {NameOf(look)}{(look == now ? Say(" (今の演出)", " (in use)") : string.Empty)}"));
        return Say($"/cflare look のあとに番号を付けると、演出を替えます。\n{names}", $"Add a number to /cflare look to change the look.\n{names}");
    }

    public static string LookChanged(CountLook look) => Say($"演出を「{NameOf(look)}」にしました。", $"The look is now \"{NameOf(look)}\".");

    public static string Usage(string version, bool enabled) => Say(
        $"CountdownFlare {version} ({(enabled ? "表示中" : "非表示")})\n/cflare: 設定画面を開く\n/cflare on、/cflare off: 表示、非表示\n/cflare look 番号: 演出を替える(番号を省くと一覧)\n/cflare test 秒数: 見本を流す(1〜30秒)\n/cflare cancel: 見本を途中で中止する\n/cflare compare: 標準のカウントと並べて比べる\n/cflare log: 記録を保存する",
        $"CountdownFlare {version} ({(enabled ? "shown" : "hidden")})\n/cflare: open the settings\n/cflare on, /cflare off: show or hide\n/cflare look number: change the look (without a number, list them)\n/cflare test seconds: play a sample (1-30)\n/cflare cancel: cancel the sample\n/cflare compare: show it next to the standard countdown\n/cflare log: save the records");

    private static string Say(string japanese, string english) => English ? english : japanese;
}