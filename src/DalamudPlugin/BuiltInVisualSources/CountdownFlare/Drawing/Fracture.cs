using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace CountdownFlare.Drawing;

/// <summary>
/// 割れた1片。長さは文字の大きさに対する比で、並んだ文字の中央が原点。
/// Way は飛ぶ向き、Reach は飛ぶ距離、Near は手前へ来る度合い、Loft は溜めの間の浮き上がりやすさ、Spin と Roll は奥行きと平面の回り方、Axis は奥行きに回る軸、Life は消えるまでの長さ。
/// </summary>
internal sealed record Shard(Vector2[] Corners, Vector2 Center, float Distance, Vector2 Way, float Reach, float Near, float Loft, float Spin, float Axis, float Roll, float Life);

/// <summary>ヒビの一部。両側の破片が同じ区間。From と To は、中央に近い端を 0、遠い端を 1 とした位置。</summary>
internal readonly record struct CrackPart(float From, float To, int One, int Other);

/// <summary>1本のヒビ。Start が中央に近い端で、Near と Far は両端の中央からの距離。Level は細かさで、0 がいちばん大きい。Wait は、溜めのどこで入り始めるか(0 なら、すぐ)。</summary>
internal sealed record Crack(Vector2 Start, Vector2 End, float Near, float Far, int Level, float Wait, CrackPart[] Parts);

/// <summary>
/// 並んだ文字の割れ方。中央から放射状に割り、近いところほど細かくなるように、まっすぐな線で切り続ける。
/// 乱数も含めて見本のページと同じ計算をするので、いつも同じ割れ方になる。
/// </summary>
internal sealed class Fracture
{
    /// <summary>割る範囲が、文字の外へはみ出す長さ。</summary>
    private const double Around = 0.1;
    private const int Wedges = 9;

    private readonly List<Point[]> cells = [];
    private readonly List<(Point A, Point B, int Level)> lines = [];

    /// <summary>並べ替えたあとの破片が、切ったときの何番目だったか。</summary>
    private readonly int[] order;
    private double seed = 41;

    /// <summary>形の角。Line は、この角から次の角までの辺がどの線で切られたか。外側の辺なら -1。</summary>
    private readonly record struct Point(double X, double Y, int Line)
    {
        public double Distance => Math.Sqrt((X * X) + (Y * Y));
    }

    private Fracture(double width)
    {
        var (halfWidth, halfHeight) = ((width / 2) + Around, (Outlines.Cap / 2.0) + Around);
        Half = new Vector2((float)halfWidth, (float)halfHeight);
        Point[] box = [new(-halfWidth, -halfHeight, -1), new(halfWidth, -halfHeight, -1), new(halfWidth, halfHeight, -1), new(-halfWidth, halfHeight, -1)];
        var angles = new double[Wedges];
        for (var i = 0; i < Wedges; i++)
        {
            angles[i] = (i + (0.75 * Next())) / Wedges * Math.Tau;
            var (sin, cos) = Math.SinCos(angles[i]);
            var far = Math.Min(halfWidth / Math.Abs(cos), halfHeight / Math.Abs(sin));
            lines.Add((new(0, 0, -1), new(cos * far, sin * far, -1), 0));
        }

        for (var i = 0; i < Wedges; i++)
        {
            var next = (i + 1) % Wedges;
            BreakUp(Split(Split(box, 0, 0, angles[i], i).One, 0, 0, angles[next], next).Other, 1);
        }

        Shard[] made = [.. cells.Select(Describe)];
        order = [.. Enumerable.Range(0, made.Length).OrderBy(i => made[i].Near)];
        Shards = Array.ConvertAll(order, i => made[i]);
        Cracks = [.. lines.Select(DescribeLine)];
    }

    /// <summary>割る範囲の、横と縦の半分。</summary>
    public Vector2 Half { get; }

    /// <summary>描く順(奥から手前)に並べた破片。</summary>
    public Shard[] Shards { get; }

    public Crack[] Cracks { get; }

    /// <summary>width は、並んだ文字の見えている幅。</summary>
    public static Fracture Of(double width) => new(width);

    private double Next() => Random(seed += 1.37);

    /// <summary><see cref="Motion.Scatter"/> と同じ値を、丸めずに返す。値をさらに乱数の種に使うため。</summary>
    private static double Random(double n)
    {
        var v = Math.Sin((n * 127.1) + 11.7) * 43758.5453;
        return v - Math.Floor(v);
    }

    /// <summary>(x, y) を通る angle の向きの線で、2つに分ける。line は、切り口に付ける線の番号。</summary>
    private static (List<Point> One, List<Point> Other, List<Point> Hits) Split(IReadOnlyList<Point> shape, double x, double y, double angle, int line)
    {
        var (sin, cos) = Math.SinCos(angle);
        double Side(Point p) => ((p.X - x) * -sin) + ((p.Y - y) * cos);
        var (one, other, hits) = (new List<Point>(), new List<Point>(), new List<Point>());
        for (var i = 0; i < shape.Count; i++)
        {
            var (p, q) = (shape[i], shape[(i + 1) % shape.Count]);
            var (s, t) = (Side(p), Side(q));
            (s >= 0 ? one : other).Add(p);
            if (s >= 0 == t >= 0) continue;

            // 出ていく側では、ここから先が切り口になる。入ってくる側では、元の辺が続く。
            var at = s / (s - t);
            var hit = new Point(p.X + ((q.X - p.X) * at), p.Y + ((q.Y - p.Y) * at), p.Line);
            (s >= 0 ? one : other).Add(hit with { Line = line });
            (s >= 0 ? other : one).Add(hit);
            hits.Add(hit);
        }

        return (one, other, hits);
    }

    private static (double Area, double X, double Y) Measure(IReadOnlyList<Point> shape)
    {
        var (area, x, y) = (0.0, 0.0, 0.0);
        for (var i = 0; i < shape.Count; i++)
        {
            var (p, q) = (shape[i], shape[(i + 1) % shape.Count]);
            var k = (p.X * q.Y) - (q.X * p.Y);
            (area, x, y) = (area + (k / 2), x + ((p.X + q.X) * k / 6), y + ((p.Y + q.Y) * k / 6));
        }

        return (Math.Abs(area), x / area, y / area);
    }

    /// <summary>中央から遠いほど大きいところで止め、それまで切り続ける。長い向きを横切るように切るので、放射状と同心円状の線が混ざる。</summary>
    private void BreakUp(IReadOnlyList<Point> shape, int level)
    {
        if (shape.Count < 3) return;
        var (area, x, y) = Measure(shape);
        if (!(area > 1e-5)) return;
        var d = Math.Sqrt((x * x) + (y * y));
        var target = (0.062 + ((0.29 - 0.062) * Math.Pow(Math.Clamp(d / 1.9, 0, 1), 0.8))) * (0.75 + (0.5 * Next()));
        if (level > 9 || Math.Sqrt(area) < target)
        {
            cells.Add([.. shape]);
            return;
        }

        var (ux, uy) = d == 0 ? (x, y) : (x / d, y / d);
        double Span(double a, double b) => shape.Max(p => (p.X * a) + (p.Y * b)) - shape.Min(p => (p.X * a) + (p.Y * b));
        var (along, across) = (Span(ux, uy), Span(-uy, ux));
        var angle = Math.Atan2(uy, ux) + (along > across * 1.1 ? (Math.PI / 2) + ((Next() - 0.5) * 1.2) : (Next() - 0.5) * 0.8);
        var off = (Next() - 0.5) * 0.3;
        var line = lines.Count;
        var (one, other, hits) = Split(shape, x + (ux * along * off), y + (uy * along * off), angle, line);
        lines.Add(hits.Count == 2 ? (hits[0], hits[1], level) : (default, default, level));
        BreakUp(one, level + 1);
        BreakUp(other, level + 1);
    }

    private static Shard Describe(Point[] shape, int i)
    {
        var (_, x, y) = Measure(shape);
        var angle = Math.Atan2((y * 2.6) + ((Random((i * 3.1) + 5) - 0.5) * 0.5), x) + ((Random((i * 1.7) + 2) - 0.5) * 1.2);
        var reach = 1.1 + (2.1 * Random((i * 2.3) + 9));
        return new Shard(
            Array.ConvertAll(shape, p => new Vector2((float)p.X, (float)p.Y)),
            new Vector2((float)x, (float)y),
            (float)Math.Sqrt((x * x) + (y * y)),
            new Vector2((float)Math.Cos(angle), (float)Math.Sin(angle)),
            (float)reach,
            (float)Math.Pow(Random((i * 4.7) + 1), 3),
            (float)(0.4 + (0.9 * Random(reach * 91))),
            (float)((Random((i * 5.9) + 3) < 0.5 ? -1 : 1) * (2.5 + (5 * Random((i * 6.1) + 4)))),
            (float)(Random(i * 7.7) * Math.PI),
            (float)((Random(i * 8.3) - 0.5) * 5),
            (float)(0.72 + (0.28 * Random(i * 9.1))));
    }

    /// <summary>線の両側にどの破片があるかを調べ、両側が変わるところで区切る。片側の破片が離れたときに、残った側のヒビだけを描くため。</summary>
    private Crack DescribeLine((Point A, Point B, int Level) line, int index)
    {
        var (a, b) = line.A.Distance <= line.B.Distance ? (line.A, line.B) : (line.B, line.A);
        var (near, far) = (a.Distance, b.Distance + 0.001);
        var wait = line.Level < 4 ? 0 : ((line.Level - 3) * 0.13) + (0.25 * Random((near * 77) + line.Level));
        var (dx, dy) = (b.X - a.X, b.Y - a.Y);
        var length = Math.Max(1e-12, (dx * dx) + (dy * dy));
        var sides = new List<(double From, double To, int Shard, bool One)>();
        for (var i = 0; i < Shards.Length; i++)
        {
            var (shape, center) = (cells[order[i]], Shards[i].Center);
            for (var k = 0; k < shape.Length; k++)
            {
                if (shape[k].Line != index) continue;
                var next = shape[(k + 1) % shape.Length];
                double Along(Point p) => (((p.X - a.X) * dx) + ((p.Y - a.Y) * dy)) / length;
                var (from, to) = (Along(shape[k]), Along(next));
                sides.Add((Math.Min(from, to), Math.Max(from, to), i, ((center.X - a.X) * dy) - ((center.Y - a.Y) * dx) > 0));
            }
        }

        var parts = new List<CrackPart>();
        double[] stops = [.. sides.SelectMany(s => new[] { s.From, s.To }).Order()];
        for (var i = 1; i < stops.Length; i++)
        {
            var middle = (stops[i - 1] + stops[i]) / 2;
            if (stops[i] - stops[i - 1] < 1e-6) continue;
            int Beside(bool one) => sides.Where(s => s.One == one && s.From <= middle && middle <= s.To).Select(s => s.Shard).DefaultIfEmpty(-1).First();
            parts.Add(new CrackPart((float)stops[i - 1], (float)stops[i], Beside(true), Beside(false)));
        }

        return new Crack(new((float)a.X, (float)a.Y), new((float)b.X, (float)b.Y), (float)near, (float)far, line.Level, (float)wait, [.. parts]);
    }
}
