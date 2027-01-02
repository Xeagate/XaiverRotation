using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace CountdownFlare.Drawing;

/// <summary>並べた1文字。X は文字の原点の位置で、大きい文字の大きさに対する比。Small は、小数に使う小さい文字か。</summary>
internal readonly record struct Glyph(int Index, float X, bool Small)
{
    public float Scale => Small ? GlyphSheet.SmallScale : 1f;
}

/// <summary>色と濃さの付いた点。点の間は、なめらかに変わる。</summary>
internal readonly record struct Shade(Vector2 At, Rgb Color, float Opacity);

/// <summary>
/// 画面に描く筆。位置、向き、大きさ、濃さを重ねて変えられる。
/// 長さは画面のピクセルで、描く側が決めた原点から測る。
/// </summary>
internal sealed class Ink
{
    /// <summary>円を折れ線で描くときの、本当の円とのずれの上限(ピクセル)。</summary>
    private const float ArcError = 0.08f;

    private readonly Stack<(Matrix3x2 Place, float Alpha)> saved = [];
    private ImDrawListPtr list;
    private ImTextureID texture;
    private GlyphSheet sheet = null!;
    private Matrix3x2 place = Matrix3x2.Identity;
    private Matrix3x2 whitePixel;
    private float alpha = 1f;

    public bool LiveDigitsDrawn { get; private set; }

    public void Begin(ImDrawListPtr drawList, ImTextureID image, GlyphSheet glyphs, Vector2 origin, float opacity)
    {
        saved.Clear();
        LiveDigitsDrawn=false;
        (list, texture, sheet, place, alpha) = (drawList, image, glyphs, Matrix3x2.CreateTranslation(origin), opacity);
        var white = ImGui.GetFontTexUvWhitePixel();
        whitePixel = new Matrix3x2(0f, 0f, 0f, 0f, white.X, white.Y);
    }

    // ------------------------------------------------------------------
    // 位置と濃さ
    // ------------------------------------------------------------------

    public void Save() => saved.Push((place, alpha));

    public void Restore() => (place, alpha) = saved.Pop();

    public void Move(float x, float y) => place = Matrix3x2.CreateTranslation(x, y) * place;

    /// <summary>時計回りに回す。</summary>
    public void Turn(float angle) => place = Matrix3x2.CreateRotation(angle) * place;

    public void Zoom(float scale) => Zoom(scale, scale);

    public void Zoom(float x, float y) => place = Matrix3x2.CreateScale(x, y) * place;

    public void Fade(float opacity) => alpha *= Math.Clamp(opacity, 0f, 1f);

    /// <summary>この先は、四角の中だけに描く。回していないときに使う。<see cref="Unclip"/> と組にする。</summary>
    public void Clip(float left, float top, float right, float bottom)
        => list.PushClipRect(Vector2.Transform(new Vector2(left, top), place), Vector2.Transform(new Vector2(right, bottom), place), true);

    public void Unclip() => list.PopClipRect();

    // ------------------------------------------------------------------
    // 図形
    // ------------------------------------------------------------------

    /// <summary>原点を中心にした弧。角度は時計回りで、右が 0。</summary>
    public void Arc(float radius, float from, float to, float width, Rgb color, float opacity)
    {
        var strength = Strength(opacity);
        if (strength <= 0f || width <= 0f || to <= from || radius <= 0f) return;
        var scale = MathF.Sqrt((place.M11 * place.M11) + (place.M12 * place.M12));
        var step = 2f * MathF.Acos(1f - Math.Min(1f, ArcError / Math.Max(ArcError, radius * scale)));
        var whole = to - from >= Motion.Tau - 0.0001f;
        var count = Math.Clamp((int)MathF.Ceiling((to - from) / Math.Max(step, 0.01f)), 2, 720);
        for (var i = 0; i < (whole ? count : count + 1); i++)
        {
            var (sin, cos) = MathF.SinCos(from + ((to - from) * i / count));
            list.PathLineTo(Vector2.Transform(new Vector2(cos, sin) * radius, place));
        }

        Stroke(width * scale, color, strength, whole);
    }

    /// <summary>まっすぐな線。</summary>
    public void Line(Vector2 from, Vector2 to, float width, Rgb color, float opacity)
    {
        var strength = Strength(opacity);
        if (strength <= 0f || width <= 0f) return;
        var (a, b) = (Vector2.Transform(from, place), Vector2.Transform(to, place));
        var length = Vector2.Distance(a, b);
        if (length < 0.01f) return;
        list.PathLineTo(a);
        list.PathLineTo(b);

        // 縦と横で違う大きさにしているときは、線の向きによって太さが変わる。
        Stroke(width * MathF.Abs(place.GetDeterminant()) * Vector2.Distance(from, to) / length, color, strength, false);
    }

    /// <summary>点を結んで閉じた線。</summary>
    public void Outline(ReadOnlySpan<Vector2> points, float width, Rgb color, float opacity)
    {
        var strength = Strength(opacity);
        if (strength <= 0f || width <= 0f) return;
        foreach (var point in points) list.PathLineTo(Vector2.Transform(point, place));
        Stroke(width * MathF.Sqrt(MathF.Abs(place.GetDeterminant())), color, strength, true);
    }

    /// <summary>原点を中心にした、塗りつぶした円。</summary>
    public void Disc(float radius, Rgb color, float opacity)
    {
        var strength = Strength(opacity);
        if (strength <= 0f || radius <= 0f) return;
        for (var i = 0; i < 128; i++)
        {
            var (sin, cos) = MathF.SinCos(Motion.Tau * i / 128f);
            list.PathLineTo(Vector2.Transform(new Vector2(cos, sin) * radius, place));
        }

        list.PathFillConvex(color.Pack(strength));
    }

    /// <summary>左上の位置と大きさで決める、塗りつぶした四角。</summary>
    public void Box(float x, float y, float width, float height, Rgb color, float opacity)
    {
        if (width <= 0f || height <= 0f) return;
        Fill([new(new(x, y), color, opacity), new(new(x + width, y), color, opacity), new(new(x + width, y + height), color, opacity), new(new(x, y + height), color, opacity)]);
    }

    /// <summary>へこみのない形を塗る。ふちはなめらかにする。</summary>
    public void Fill(ReadOnlySpan<Shade> corners)
    {
        if (alpha <= 0f) return;
        Span<Vector2> points = stackalloc Vector2[corners.Length];
        Span<uint> colors = stackalloc uint[corners.Length];
        for (var i = 0; i < corners.Length; i++) (points[i], colors[i]) = (Vector2.Transform(corners[i].At, place), corners[i].Color.Pack(Strength(corners[i].Opacity)));
        Polygon(points, colors, whitePixel, true);
    }

    /// <summary>向かい合う点の並びの間を塗る。ふちはなめらかにならないので、線で隠れるところや、ふちが透明な形に使う。</summary>
    public void Strip(ReadOnlySpan<Shade> one, ReadOnlySpan<Shade> other)
    {
        if (alpha <= 0f) return;
        list.PrimReserve((one.Length - 1) * 6, one.Length * 2);
        var first = list.VtxCurrentIdx;
        for (var i = 0; i < one.Length; i++)
        {
            Vertex(one[i]);
            Vertex(other[i]);
            if (i > 0) Pair(first + (uint)((i - 1) * 2), first + (uint)((i - 1) * 2) + 1, first + (uint)(i * 2) + 1, first + (uint)(i * 2));
        }

        void Vertex(in Shade shade) => list.PrimWriteVtx(Vector2.Transform(shade.At, place), whitePixel.Translation, shade.Color.Pack(Strength(shade.Opacity)));
    }

    /// <summary>なめらかに薄くなる丸い光。width と height を変えると、つぶれた形になる。</summary>
    public void Blob(float x, float y, float width, float height, Rgb color, float opacity)
    {
        if (opacity <= 0f || width <= 0f || height <= 0f) return;
        Quad(sheet.Blob, new Vector2(x - (width / 2f), y - (height / 2f)), new Vector2(width, height), color, opacity);
    }

    /// <summary>横に長い光。両端と上下が、なめらかに薄くなる。half は長さの半分、thick は見た目の太さ。</summary>
    public void Beam(float x, float y, float half, float thick, Rgb color, float opacity)
    {
        if (opacity <= 0f || half <= 0f || thick <= 0f) return;
        Quad(sheet.Beam, new Vector2(x - half, y - (thick * 1.5f)), new Vector2(half * 2f, thick * 3f), color, opacity);
    }

    // ------------------------------------------------------------------
    // 文字
    // ------------------------------------------------------------------

    /// <summary>並べた文字を描く。原点は、並びの左右の中央と、大きい文字の高さの中央。size は文字の大きさ(ピクセル)。</summary>
    public void Stamp(List<Glyph> glyphs, Coat coat, float size, float opacity, Rgb? tint = null)
    {
        if (opacity <= 0f) return;
        foreach (var glyph in glyphs)
        {
            var sprite = sheet.Get(glyph.Index, coat, glyph.Small);
            var (at, em) = Corner(glyph, sprite, size);
            Quad(sprite, at, sprite.Size * em, tint ?? Rgb.White, opacity);
        }
    }

    /// <summary>並べた文字のうち、へこみのない形 area の中だけを描く。soft なら、切り口をなめらかにする。</summary>
    public void StampInside(List<Glyph> glyphs, Coat coat, float size, float opacity, ReadOnlySpan<Vector2> area, bool soft, Rgb? tint = null)
    {
        foreach (var glyph in glyphs)
        {
            var sprite = sheet.Get(glyph.Index, coat, glyph.Small);
            var (at, em) = Corner(glyph, sprite, size);
            Inside(sprite, at, sprite.Size * em, area, soft, tint, opacity);
        }
    }

    /// <summary>光、本体、白い輝きを重ねて描く。</summary>
    public void Put(List<Glyph> glyphs, float size, float x, float y, float scale, float opacity, float glow, float flash = 0f, float turn = 0f)
    {
        if (opacity <= 0f) return;
        Save();
        Move(x, y);
        if (turn != 0f) Turn(turn);
        Zoom(scale);
        Stamp(glyphs, Coat.Glow, size, opacity * glow);
        Stamp(glyphs, Coat.Body, size, opacity);
        Stamp(glyphs, Coat.White, size, opacity * flash);
        Restore();
    }

    // Xaiver synchronized live digits: keep the selected number and decimals
    // legible at every native beat, independently from ornamental animation.
    // Count only actual nontransparent body glyph vertices as cover evidence.
    public void DrawLiveNumber(NumberLine number,float size,float glow,float flash=0f,
        float y=0f,float scale=1f,float turn=0f)
    {
        bool Body(List<Glyph> glyphs)
        {
            if(glyphs.Count==0)return true;
            var first=list.VtxBuffer.Size;
            Stamp(glyphs,Coat.Body,size,1f);
            var visible=0;
            for(var i=first;i<list.VtxBuffer.Size;i++)
                if((list.VtxBuffer[i].Col&0xFF000000u)!=0)visible++;
            return visible>=glyphs.Count*4;
        }
        LiveDigitsDrawn=false;
        if(number.Integers.Count==0||!float.IsFinite(size)||size<=0||!float.IsFinite(scale)||scale<=0)return;
        Save();
        Move(number.IntegerX*size,y);
        if(turn!=0f)Turn(turn);
        Zoom(scale);
        Stamp(number.Integers,Coat.Glow,size,glow);
        var body=Body(number.Integers);
        Stamp(number.Integers,Coat.White,size,flash);
        Restore();
        var fraction=Body(number.Decimals);
        LiveDigitsDrawn=body&&fraction;
    }

    /// <summary>時計盤のローマ数字。index は、0 が XII、1 が I。原点は字の中央。</summary>
    public void Numeral(int index, float size, Rgb color, float opacity) => Picture(sheet.Numerals[index], size, opacity, color);

    // ------------------------------------------------------------------
    // 1枚の絵
    // ------------------------------------------------------------------

    /// <summary>用意した絵をそのまま描く。size は文字の大きさ(ピクセル)。</summary>
    public void Picture(in Sprite sprite, float size, float opacity, Rgb? tint = null) => Quad(sprite, sprite.Offset * size, sprite.Size * size, tint ?? Rgb.White, opacity);

    /// <summary>絵のうち、へこみのない形 area の中だけを描く。area は文字の大きさに対する比。soft なら、切り口をなめらかにする。</summary>
    public void PictureInside(in Sprite sprite, float size, ReadOnlySpan<Vector2> area, bool soft, float opacity, Rgb? tint = null)
    {
        Span<Vector2> scaled = stackalloc Vector2[area.Length];
        for (var i = 0; i < area.Length; i++) scaled[i] = area[i] * size;
        Inside(sprite, sprite.Offset * size, sprite.Size * size, scaled, soft, tint, opacity);
    }

    /// <summary>絵を、原点のまわりだけ丸く抜いて描く。clear より内は透明、full より外はそのまま。どちらも文字の大きさに対する比。</summary>
    public void PictureWithHole(in Sprite sprite, float size, float clear, float full, float opacity, Rgb? tint = null)
    {
        const float step = 0.06f;
        var strength = Strength(opacity);
        if (strength <= 0f || sprite.Size.X <= 0f) return;
        var (columns, rows) = ((int)MathF.Ceiling(sprite.Size.X / step), (int)MathF.Ceiling(sprite.Size.Y / step));
        list.PushTextureID(texture);
        list.PrimReserve(columns * rows * 6, (columns + 1) * (rows + 1));
        var first = list.VtxCurrentIdx;
        for (var y = 0; y <= rows; y++)
        {
            for (var x = 0; x <= columns; x++)
            {
                var part = new Vector2(x / (float)columns, y / (float)rows);
                var at = sprite.Offset + (sprite.Size * part);
                list.PrimWriteVtx(Vector2.Transform(at * size, place), sprite.UvMin + ((sprite.UvMax - sprite.UvMin) * part), (tint ?? Rgb.White).Pack(strength * Motion.Part(at.Length(), clear, full)));
                if (x == 0 || y == 0) continue;
                var here = first + (uint)((y * (columns + 1)) + x);
                Pair(here - (uint)columns - 2, here - (uint)columns - 1, here, here - 1);
            }
        }

        list.PopTextureID();
    }

    // ------------------------------------------------------------------
    // 下回り
    // ------------------------------------------------------------------

    private float Strength(float opacity) => Math.Clamp(opacity, 0f, 1f) * alpha;

    private static (Vector2 At, float Em) Corner(in Glyph glyph, in Sprite sprite, float size)
        => (new Vector2(glyph.X * size, Outlines.Cap / 2f * size) + (sprite.Offset * size * glyph.Scale), size * glyph.Scale);

    /// <summary>ImGui は1ピクセルより細い線を1ピクセルで描くので、その分だけ薄くする。</summary>
    private void Stroke(float thickness, Rgb color, float strength, bool closed)
    {
        if (thickness < 1f) (strength, thickness) = (strength * thickness, 1f);
        list.PathStroke(color.Pack(strength), closed ? ImDrawFlags.Closed : ImDrawFlags.None, thickness);
    }

    private void Quad(in Sprite sprite, Vector2 at, Vector2 size, Rgb color, float opacity)
    {
        var strength = Strength(opacity);
        if (strength <= 0f) return;
        list.AddImageQuad(
            texture,
            Vector2.Transform(at, place), Vector2.Transform(at + new Vector2(size.X, 0f), place), Vector2.Transform(at + size, place), Vector2.Transform(at + new Vector2(0f, size.Y), place),
            sprite.UvMin, new Vector2(sprite.UvMax.X, sprite.UvMin.Y), sprite.UvMax, new Vector2(sprite.UvMin.X, sprite.UvMax.Y),
            color.Pack(strength));
    }

    /// <summary>at から span の大きさで置いた絵のうち、へこみのない形 area の中だけを描く。</summary>
    private void Inside(in Sprite sprite, Vector2 at, Vector2 span, ReadOnlySpan<Vector2> area, bool soft, Rgb? tint, float opacity)
    {
        var strength = Strength(opacity);
        if (strength <= 0f || span.X <= 0f || !Matrix3x2.Invert(place, out var back)) return;
        Span<Vector2> cut = stackalloc Vector2[area.Length + 4];
        var count = CutToBox(area, at, at + span, cut);
        if (count < 3) return;
        for (var i = 0; i < count; i++) cut[i] = Vector2.Transform(cut[i], place);
        Span<uint> colors = stackalloc uint[count];
        colors.Fill((tint ?? Rgb.White).Pack(strength));
        list.PushTextureID(texture);
        Polygon(cut[..count], colors, back * Matrix3x2.CreateTranslation(-at) * Matrix3x2.CreateScale((sprite.UvMax - sprite.UvMin) / span) * Matrix3x2.CreateTranslation(sprite.UvMin), soft);
        list.PopTextureID();
    }

    /// <summary>画面上の、へこみのない形を塗る。toUv は、画面の位置から画像の位置への変換。soft なら、ふちの1ピクセルを薄くしていく。</summary>
    private void Polygon(ReadOnlySpan<Vector2> points, ReadOnlySpan<uint> colors, in Matrix3x2 toUv, bool soft)
    {
        var n = points.Length;
        if (!soft)
        {
            list.PrimReserve((n - 2) * 3, n);
            var start = list.VtxCurrentIdx;
            for (var i = 0; i < n; i++) list.PrimWriteVtx(points[i], Vector2.Transform(points[i], toUv), colors[i]);
            for (var i = 2u; i < n; i++) Triangle(start, start + i - 1, start + i);
            return;
        }

        var area = 0f;
        for (var i = 0; i < n; i++) area += (points[i].X * points[(i + 1) % n].Y) - (points[(i + 1) % n].X * points[i].Y);
        if (MathF.Abs(area) < 0.01f) return;
        Span<Vector2> sides = stackalloc Vector2[n];
        for (var i = 0; i < n; i++)
        {
            var side = points[(i + 1) % n] - points[i];
            var length = side.Length();
            sides[i] = length < 0.0001f ? Vector2.Zero : new Vector2(side.Y, -side.X) / length * MathF.Sign(area);
        }

        list.PrimReserve(((n - 2) * 3) + (n * 6), n * 2);
        var first = list.VtxCurrentIdx;
        for (var i = 0; i < n; i++)
        {
            // となり合う2辺から、同じだけ内と外へずらした点。
            var outward = (sides[(i + n - 1) % n] + sides[i]) / 2f;
            var push = 0.5f / Math.Max(0.000001f, outward.LengthSquared());

            // とがった角は、内側へは辺に沿って長く入れる。先が1ピクセルより細いところを、ギザつかせずに薄くするため。外側へは抑える。
            var room = 0.45f * Math.Min(Vector2.Distance(points[i], points[(i + n - 1) % n]), Vector2.Distance(points[i], points[(i + 1) % n]));
            var length = outward.Length();
            var inner = points[i] - (outward * Math.Min(push, room / Math.Max(0.000001f, length)));
            var outer = points[i] + (outward * Math.Min(push, 50f));
            list.PrimWriteVtx(inner, Vector2.Transform(inner, toUv), colors[i]);
            list.PrimWriteVtx(outer, Vector2.Transform(outer, toUv), colors[i] & 0x00FFFFFF);
        }

        for (var i = 2u; i < n; i++) Triangle(first, first + ((i - 1) * 2), first + (i * 2));
        for (var i = 0u; i < n; i++)
        {
            var next = (i + 1) % (uint)n;
            Pair(first + (i * 2), first + (i * 2) + 1, first + (next * 2) + 1, first + (next * 2));
        }
    }

    private void Triangle(uint a, uint b, uint c)
    {
        list.PrimWriteIdx((ushort)a);
        list.PrimWriteIdx((ushort)b);
        list.PrimWriteIdx((ushort)c);
    }

    private void Pair(uint a, uint b, uint c, uint d)
    {
        Triangle(a, b, c);
        Triangle(a, c, d);
    }

    /// <summary>へこみのない形を、四角からはみ出さないように切る。返すのは、残った点の数。</summary>
    private static int CutToBox(ReadOnlySpan<Vector2> area, Vector2 min, Vector2 max, Span<Vector2> into)
    {
        Span<Vector2> from = stackalloc Vector2[into.Length];
        area.CopyTo(into);
        var count = area.Length;
        for (var edge = 0; edge < 4 && count > 0; edge++)
        {
            into[..count].CopyTo(from);
            var kept = 0;
            for (var i = 0; i < count; i++)
            {
                var (a, b) = (from[i], from[(i + 1) % count]);
                var (inA, inB) = (Inside(a, edge), Inside(b, edge));
                if (inA >= 0f && kept < into.Length) into[kept++] = a;
                if (inA >= 0f != inB >= 0f && kept < into.Length) into[kept++] = Vector2.Lerp(a, b, inA / (inA - inB));
            }

            count = kept;
        }

        return count;

        float Inside(Vector2 p, int edge) => edge switch { 0 => p.X - min.X, 1 => max.X - p.X, 2 => p.Y - min.Y, _ => max.Y - p.Y };
    }
}
