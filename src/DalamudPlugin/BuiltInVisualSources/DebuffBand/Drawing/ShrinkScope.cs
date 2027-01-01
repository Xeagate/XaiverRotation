using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace DebuffBand.Drawing;

/// <summary>
/// 作ってから破棄するまでに描いたものを、center を中心に factor 倍に縮める。min と max の外には描かない。
/// 大きさごとに書体と飾りを用意し直さずに、大きい一覧を狭い場所で見せるために使う。
/// </summary>
internal readonly unsafe ref struct ShrinkScope
{
    /// <summary>縮める前に切り取られないための、十分に広い範囲。</summary>
    private const float Far = 20_000f;

    private readonly ImDrawListPtr draw;
    private readonly Vector2 center;
    private readonly Vector2 min;
    private readonly Vector2 max;
    private readonly float factor;
    private readonly int firstVertex;
    private readonly int firstCommand;

    public ShrinkScope(ImDrawListPtr draw, Vector2 min, Vector2 max, Vector2 center, float factor)
    {
        (this.draw, this.min, this.max, this.center, this.factor) = (draw, min, max, center, factor);
        draw.PushClipRect(center - new Vector2(Far), center + new Vector2(Far), false);

        // 前に描いたものと混ざらないよう、ここから新しいまとまりにする。
        draw.AddDrawCmd();
        firstVertex = draw.VtxBuffer.Size;
        firstCommand = draw.CmdBuffer.Size - 1;
    }

    public void Dispose()
    {
        var vertices = draw.Handle->VtxBuffer;
        for (var i = firstVertex; i < vertices.Size; i++) vertices.Data[i].Pos = Move(vertices.Data[i].Pos);

        var commands = draw.Handle->CmdBuffer;
        for (var i = firstCommand; i < commands.Size; i++)
        {
            ref var clip = ref commands.Data[i].ClipRect;
            var from = Vector2.Max(min, Move(new Vector2(clip.X, clip.Y)));
            var to = Vector2.Max(from, Vector2.Min(max, Move(new Vector2(clip.Z, clip.W))));
            clip = new Vector4(from, to.X, to.Y);
        }

        draw.AddDrawCmd();
        draw.PopClipRect();
    }

    private Vector2 Move(Vector2 at) => center + ((at - center) * factor);
}
