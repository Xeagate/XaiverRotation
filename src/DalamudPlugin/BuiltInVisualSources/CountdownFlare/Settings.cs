using System;
using CountdownFlare.Drawing;
using Dalamud.Configuration;

namespace CountdownFlare;

/// <summary>保存する設定。新しい項目を足すときは、初期値を今の見た目にする。</summary>
[Serializable]
public sealed class Settings : IPluginConfiguration
{
    public const int MinFrom = 1;
    public const int MaxFrom = 30;
    public const int MaxDecimals = 2;
    public const int MinSize = 40;
    public const int MaxSize = 300;
    public const int SizeStep = 5;

    public int Version { get; set; } = 1;

    public bool Enabled { get; set; } = true;

    /// <summary>設定画面などの言語。選ぶまでは、ゲームの言語に合わせる。</summary>
    public UiLanguage Language { get; set; } = UiLanguage.Auto;

    /// <summary>演出。</summary>
    public CountLook Look { get; set; } = CountLook.Core;

    /// <summary>数字の書体。</summary>
    public NumberFace Face { get; set; } = NumberFace.Auto;

    /// <summary>数字と光の色。</summary>
    public CountColor Color { get; set; } = CountColor.Auto;

    /// <summary>残り何秒から出すか。</summary>
    public int From { get; set; } = MaxFrom;

    /// <summary>小数点以下の桁数。0 なら、標準と同じ切り上げの整数だけを出す。</summary>
    public int Decimals { get; set; } = 1;

    /// <summary>6秒より前を、小さく控えめにするか。</summary>
    public bool Calm { get; set; } = true;

    /// <summary>START の演出を出すか。</summary>
    public bool Start { get; set; } = true;

    /// <summary>ゲーム標準のカウントを隠すか。</summary>
    public bool HideStandard { get; set; } = true;

    /// <summary>「戦闘開始まで○秒!」と「戦闘開始!」の文字を隠すか。</summary>
    public bool HideText { get; set; }

    /// <summary>6秒より前も、1秒ごとに音を鳴らすか。</summary>
    public bool Sound { get; set; }

    /// <summary>数字の中心。画面の左上が 0、右下が 1。</summary>
    public float X { get; set; } = 0.5f;

    public float Y { get; set; } = 0.5f;

    /// <summary>大きさ。%。画面の高さに対する割合で決まるので、解像度が違っても同じ割合に見える。</summary>
    public int Size { get; set; } = 100;

    /// <summary>手で書き換えられたり壊れたりした値を、使える範囲に戻す。</summary>
    internal void Repair()
    {
        var initial = new Settings();
        if (!Enum.IsDefined(Language)) Language = initial.Language;
        if (!Enum.IsDefined(Look)) Look = initial.Look;
        if (!Enum.IsDefined(Face)) Face = initial.Face;
        if (!Enum.IsDefined(Color)) Color = initial.Color;
        From = Math.Clamp(From, MinFrom, MaxFrom);
        Decimals = Math.Clamp(Decimals, 0, MaxDecimals);
        Size = Math.Clamp(Size, MinSize, MaxSize);
        X = float.IsFinite(X) ? Math.Clamp(X, 0f, 1f) : initial.X;
        Y = float.IsFinite(Y) ? Math.Clamp(Y, 0f, 1f) : initial.Y;
    }

    /// <summary>「文字と色」のページを初期値に戻す。</summary>
    internal void ResetFace()
    {
        var initial = new Settings();
        (Face, Color) = (initial.Face, initial.Color);
    }

    /// <summary>「表示する内容」のページを初期値に戻す。</summary>
    internal void ResetContent()
    {
        var initial = new Settings();
        (From, Decimals, Calm, Start, HideStandard, HideText, Sound) = (initial.From, initial.Decimals, initial.Calm, initial.Start, initial.HideStandard, initial.HideText, initial.Sound);
    }

    /// <summary>「位置と大きさ」のページを初期値に戻す。</summary>
    internal void ResetPlace()
    {
        var initial = new Settings();
        (X, Y, Size) = (initial.X, initial.Y, initial.Size);
    }
}