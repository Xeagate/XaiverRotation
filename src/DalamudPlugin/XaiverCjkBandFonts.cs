// SPDX-License-Identifier: AGPL-3.0-only
// Host typography adapter; preserves the original DebuffBand renderers and numeric face.
using System;
using System.Linq;
using System.Text.Unicode;
using Dalamud;
using Dalamud.Interface;
using Dalamud.Interface.GameFonts;
using Dalamud.Interface.ManagedFontAtlas;
using Dalamud.Interface.Utility;
using DebuffBand.Drawing;

namespace Xaiver.Dalamud;

internal sealed class XaiverCjkBandFonts(IUiBuilder builder, bool preferCjk) : IListFonts, IDisposable
{
    private readonly ListFonts original = new(builder);
    private IFontAtlas? atlas;
    private IFontHandle[] handles = [];
    private float scale;
    private readonly (string Path, int Index)? preferred = preferCjk ? XaiverWindowsUiFont.FindInstalled() : null;

    // Latin, Japanese kana, and the numeric role retain game-font glyphs. Only Han and
    // associated fullwidth/punctuation glyphs are supplied by the Traditional Chinese face.
    private static readonly UnicodeRange[] AxisRanges =
    [
        .. UiZhTw.FontRanges().Where(range => range.FirstCodePoint < 0x3000),
        new(0x3040, 0x00c0), new(0x31f0, 0x0010),
    ];
    private static readonly UnicodeRange[] CjkRanges =
    [
        new(0x3000, 0x0040), new(0x3100, 0x0030), new(0x31a0, 0x0050),
        new(0x3400, 0x19c0), new(0x4e00, 0x5200), new(0xf900, 0x0200),
        new(0xfe30, 0x0020), new(0xff00, 0x00f0),
    ];

    public bool Ready => !preferCjk ? original.Ready : handles.Length == 3 && handles.All(handle => handle.Available);

    public void Use(float value)
    {
        if (!preferCjk) { original.Use(value); return; }
        if (scale == value && handles.Length != 0) return;
        scale = value;
        foreach (var handle in handles) handle.Dispose();
        handles = [];
        atlas ??= builder.CreateFontAtlas(FontAtlasAutoRebuildMode.Async, false, "Xaiver CJK band text");
        using (atlas.SuppressAutoRebuild())
        {
            handles = [.. Enum.GetValues<ListFont>().Select(font =>
                font == ListFont.Number
                    ? atlas.NewGameFontHandle(new GameFontStyle(ListFontSizes.FamilyOf(font), ListFontSizes.Of(font) * value))
                    : CreateTextHandle(atlas, font, value))];
        }
    }

    private IFontHandle CreateTextHandle(IFontAtlas target, ListFont font, float value) =>
        target.NewDelegateFontHandle(e => e.OnPreBuild(toolkit =>
        {
            var size = ListFontSizes.Of(font) * value;
            var primary = toolkit.AddGameGlyphs(new GameFontStyle(GameFontFamily.Axis, size),
                ImGuiHelpers.CreateImGuiRangesFrom(AxisRanges), default);
            if (primary.IsNull)
            {
                // The game-font provider may be unavailable; retain a readable localized text lane.
                toolkit.Font = toolkit.AddDalamudAssetFont(DalamudAsset.NotoSansCjkRegular, new SafeFontConfig
                {
                    FontNo = 3, SizePx = size,
                    GlyphRanges = ImGuiHelpers.CreateImGuiRangesFrom(UiZhTw.FontRanges()),
                });
                return;
            }
            var config = new SafeFontConfig
            {
                FontNo = 3, // Noto Sans CJK TC
                SizePx = size, // Preserve the original lane's text and line-height metrics.
                GlyphRanges = ImGuiHelpers.CreateImGuiRangesFrom(CjkRanges),
                MergeFont = primary,
            };
            if (preferred is { } face)
            {
                try { toolkit.AddFontFromFile(face.Path, config with { FontNo = face.Index }); }
                catch (Exception ex) { Plugin.Log.Debug(ex, "Xaiver CJK band preferred font unavailable."); }
            }
            toolkit.AddDalamudAssetFont(DalamudAsset.NotoSansCjkRegular, config);
            toolkit.Font = primary;
        }));

    public IDisposable Push(ListFont font) => !preferCjk ? original.Push(font) : handles[(int)font].Push();

    public void Dispose()
    {
        original.Dispose();
        foreach (var handle in handles) handle.Dispose();
        handles = [];
        atlas?.Dispose();
        atlas = null;
    }
}
