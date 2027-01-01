using System;
using System.Linq;
using Dalamud.Interface;
using Dalamud.Interface.GameFonts;
using Dalamud.Interface.ManagedFontAtlas;

namespace DebuffBand.Drawing;

internal enum ListFont
{
    Name,
    Effect,
    Number,
}

/// <summary>一覧の文字。ゲームの外で確かめるときは、別のものに差し替える。</summary>
internal interface IListFonts
{
    bool Ready { get; }

    void Use(float scale);

    IDisposable Push(ListFont font);
}

/// <summary>
/// ゲーム自身の書体を使う。名前と効果は画面全体に使われている AXIS、数字はダメージの表示に使われている Jupiter の数字専用のもの。
/// 大きさは、ゲームに入っている画像をのばさずに使える値にしている(数字だけは縮めて使う)。
/// </summary>
internal static class ListFontSizes
{
    public static float Of(ListFont font) => font switch
    {
        ListFont.Name => 24f,
        ListFont.Effect => 16f,
        _ => 40f,
    };

    public static GameFontFamily FamilyOf(ListFont font) => font == ListFont.Number ? GameFontFamily.JupiterNumeric : GameFontFamily.Axis;
}

/// <summary>一覧の書体を Dalamud に用意してもらう。初めて表示するときまでは、何も作らない。</summary>
internal sealed class ListFonts(IUiBuilder builder) : IListFonts, IDisposable
{
    private IFontAtlas? atlas;
    private IFontHandle[] handles = [];
    private float scale;

    public bool Ready => handles.Length > 0 && handles.All(handle => handle.Available);

    /// <summary>用意に失敗した理由。</summary>
    public Exception? Failure => handles.Select(handle => handle.LoadException).FirstOrDefault(ex => ex is not null);

    /// <summary>画面の拡大率に合わせる。変わったときだけ用意し直す。</summary>
    public void Use(float value)
    {
        if (scale == value) return;
        scale = value;
        foreach (var handle in handles) handle.Dispose();
        atlas ??= builder.CreateFontAtlas(FontAtlasAutoRebuildMode.Async, false, "DebuffBand list");
        using (atlas.SuppressAutoRebuild())
            handles = [.. Enum.GetValues<ListFont>().Select(font => atlas.NewGameFontHandle(new GameFontStyle(ListFontSizes.FamilyOf(font), ListFontSizes.Of(font) * scale)))];
    }

    public IDisposable Push(ListFont font) => handles[(int)font].Push();

    public void Dispose()
    {
        foreach (var handle in handles) handle.Dispose();
        handles = [];
        atlas?.Dispose();
        atlas = null;
    }
}
