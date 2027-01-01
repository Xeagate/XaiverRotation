using System;
using System.Collections.Generic;
using System.Linq;
using Dalamud.Configuration;
using DebuffBand.Drawing;

namespace DebuffBand;

/// <summary>右か左か。番号は設定に保存されるので、変えない。</summary>
public enum Side
{
    Right = 0,
    Left = 1,
}

/// <summary>行のそろえ方。番号は設定に保存されるので、変えない。</summary>
public enum RowAlign
{
    Left = 0,
    Center = 1,
}

/// <summary>保存する設定。新しい項目を足すときは、初期値を今の見た目にする。</summary>
[Serializable]
public sealed class Settings : IPluginConfiguration
{
    public const int MinSeconds = 1;
    public const int MaxSeconds = 30;

    // 帯は決まったピクセル数で描くので、同じ大きさでも、フルHDでは大きく、4Kでは小さく見える。どちらでも合わせられる範囲にする。
    public const int MinSize = 40;
    public const int MaxSize = 300;
    public const int SizeStep = 5;
    public const int MinSpeed = 50;
    public const int MaxSpeed = 200;
    public const int SpeedStep = 10;
    public const int MinLimit = 1;
    public const int MaxLimit = 15;

    /// <summary>覚えておく、最近付いたデバフの数。</summary>
    public const int MaxRecent = 40;

    public int Version { get; set; } = 1;

    public bool Enabled { get; set; } = true;

    /// <summary>設定画面などの言語。選ぶまでは、ゲームの言語に合わせる。</summary>
    public UiLanguage Language { get; set; } = UiLanguage.Auto;

    public BandDesign Design { get; set; } = BandDesign.Plate;

    /// <summary>効果の文章を出すか。</summary>
    public bool Effect { get; set; } = true;

    /// <summary>効果の行数の上限。</summary>
    public int Lines { get; set; } = BandLayout.MaxLines;

    /// <summary>残り時間の数字を出すか。</summary>
    public bool Time { get; set; } = true;

    /// <summary>デバフが残っていても、付いてから Seconds 秒で消すか。</summary>
    public bool Hold { get; set; }

    public int Seconds { get; set; } = 5;

    /// <summary>同時に出す数の上限。</summary>
    public int Limit { get; set; } = 8;

    /// <summary>自分に付いたデバフの、ゲーム標準の飛び出す文字を消すか。</summary>
    public bool HideStandard { get; set; }

    /// <summary>隠すデバフ。見た目の同じものは、代表の番号だけを入れる。</summary>
    public List<uint> Hidden { get; set; } = [];

    /// <summary>最近自分に付いたデバフ。新しい順で、代表の番号だけを入れる。</summary>
    public List<uint> Recent { get; set; } = [];

    /// <summary>一覧の中心。画面の左上が 0、右下が 1。</summary>
    public float X { get; set; } = 0.66f;

    public float Y { get; set; } = 0.42f;

    // Null preserves the original opposite timeline lane until explicitly placed.
    public float? TimelineX { get; set; }
    public float? TimelineY { get; set; }

    /// <summary>大きさ。%。</summary>
    public int Size { get; set; } = 100;

    public RowAlign Align { get; set; } = RowAlign.Left;

    /// <summary>入ってくる側。</summary>
    public Side From { get; set; } = Side.Right;

    /// <summary>出ていく側。</summary>
    public Side To { get; set; } = Side.Right;

    /// <summary>動きの速さ。%。</summary>
    public int Speed { get; set; } = 100;

    /// <summary>手で書き換えられたり壊れたりした値を、使える範囲に戻す。</summary>
    internal void Repair()
    {
        var initial = new Settings();
        if (!Enum.IsDefined(Language)) Language = initial.Language;
        if (!Enum.IsDefined(Design)) Design = initial.Design;
        if (!Enum.IsDefined(Align)) Align = initial.Align;
        if (!Enum.IsDefined(From)) From = initial.From;
        if (!Enum.IsDefined(To)) To = initial.To;
        Lines = Math.Clamp(Lines, 1, BandLayout.MaxLines);
        Seconds = Math.Clamp(Seconds, MinSeconds, MaxSeconds);
        Size = Math.Clamp(Size, MinSize, MaxSize);
        Speed = Math.Clamp(Speed, MinSpeed, MaxSpeed);
        Limit = Math.Clamp(Limit, MinLimit, MaxLimit);
        Hidden = [.. (Hidden ?? []).Distinct()];
        Recent = [.. (Recent ?? []).Distinct().Take(MaxRecent)];
        X = float.IsFinite(X) ? Math.Clamp(X, 0f, 1f) : initial.X;
        Y = float.IsFinite(Y) ? Math.Clamp(Y, 0f, 1f) : initial.Y;
        if(TimelineX is {} tx && TimelineY is {} ty && float.IsFinite(tx)&&float.IsFinite(ty))
            (TimelineX,TimelineY)=(Math.Clamp(tx,0f,1f),Math.Clamp(ty,0f,1f));
        else (TimelineX,TimelineY)=(null,null);
    }

    /// <summary>付いたデバフを、最近のものの先頭に置く。並びが変わったら true。</summary>
    internal bool Remember(uint kind)
    {
        if (Recent.Count > 0 && Recent[0] == kind) return false;
        Recent.Remove(kind);
        Recent.Insert(0, kind);
        if (Recent.Count > MaxRecent) Recent.RemoveRange(MaxRecent, Recent.Count - MaxRecent);
        return true;
    }

    /// <summary>「表示する内容」のページを初期値に戻す。</summary>
    internal void ResetContent()
    {
        var initial = new Settings();
        (Effect, Lines, Time, Hold, Seconds, Limit, HideStandard) = (initial.Effect, initial.Lines, initial.Time, initial.Hold, initial.Seconds, initial.Limit, initial.HideStandard);
    }

    /// <summary>「位置と動き」のページを初期値に戻す。</summary>
    internal void ResetPlace()
    {
        var initial = new Settings();
        (X, Y, Size, Align, From, To, Speed) = (initial.X, initial.Y, initial.Size, initial.Align, initial.From, initial.To, initial.Speed);
    }
}
