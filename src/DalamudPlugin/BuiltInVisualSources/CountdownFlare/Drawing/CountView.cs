using System;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Textures.TextureWraps;

namespace CountdownFlare.Drawing;

/// <summary>カウントを画面に描く。</summary>
internal sealed class CountView(string fontFolder, Func<GlyphSheet, CancellationToken, Task<IDalamudTextureWrap>> upload, Action<Exception> onError) : IDisposable
{
    /// <summary>大きさ 100 % のときの、画面の高さに対する基準の長さ。数字の高さは、画面の高さの約7%になる。</summary>
    public const float ScreenShare = 0.125f;

    private readonly SheetStore sheets = new(order => GlyphPainter.Build(fontFolder, order), upload, onError);
    private readonly Ink ink = new();
    private readonly ILook[] looks = LookStyle.CreateAll();
    private readonly NumberLine number = new();

    /// <summary>画像の準備に失敗した理由。</summary>
    public Exception? Failure => sheets.Failure;

    /// <summary>頼んだ画像が、もうできているか。</summary>
    public bool Ready => !sheets.Working;

    /// <summary>画面の高さと大きさの設定から決まる、描くときの基準の長さ(ピクセル)。</summary>
    public static float UnitOf(float screenHeight, int size) => screenHeight * ScreenShare * size / 100f;

    /// <summary>unit は基準の長さ。scene が null なら、画像の準備だけをする。画像ができていて、描けたら true。</summary>
    public bool Draw(ImDrawListPtr list, Vector2 center, float unit, CountLook look, NumberFace face, CountColor color, Scene? scene)
    {
        if (Prepare(look, face, color, unit * LookStyle.Of(look).NumberSize) is not { } art || scene is not { } now) return false;
        // 演出や色を替えたすぐあとは、新しい画像ができるまで、前の演出のまま描く。
        // Xaiver compatibility: atlas readiness is not evidence of a visible draw.
        // Keep all original drawing calls. Only permit native coverage after this
        // frame has appended at least one nontransparent vertex to this draw list.
        var first = list.VtxBuffer.Size;
        ink.Begin(list, art.Texture.Handle, art.Sheet, center, now.Alpha);
        looks[(int)art.Sheet.Order.Look].Draw(ink, art.Sheet, Palette.Of(art.Sheet.Order.Color), now, unit);
        if(now.LiveCurrentOnly)return ink.LiveDigitsDrawn;
        for (var i = first; i < list.VtxBuffer.Size; i++)
            if ((list.VtxBuffer[i].Col & 0xFF000000u) != 0) return true;
        return false;
    }

    /// <summary>動かない数字だけを描く。書体を選ぶところの見本に使う。size は文字の大きさ、room は使える幅。</summary>
    public void DrawNumber(ImDrawListPtr list, Vector2 center, float size, float room, CountLook look, NumberFace face, CountColor color, string integers, string decimals)
    {
        if (Prepare(look, face, color, size) is not { } art) return;
        number.Set(art.Sheet.Widths, integers, decimals);
        ink.Begin(list, art.Texture.Handle, art.Sheet, center, 1f);
        ink.Stamp(number.All, Coat.Body, Math.Min(size, room / number.Width), 1f);
    }

    /// <summary>em は、大きい文字の大きさ(ピクセル)。</summary>
    private (GlyphSheet Sheet, IDalamudTextureWrap Texture)? Prepare(CountLook look, NumberFace face, CountColor color, float em)
    {
        var style = LookStyle.Of(look);
        return sheets.Use(new SheetOrder(look, face == NumberFace.Auto ? style.Face : face, color == CountColor.Auto ? style.Color : color, Math.Clamp((int)MathF.Round(em), 16, GlyphPainter.MaxEm)));
    }
    public void Dispose() => sheets.Dispose();
}
