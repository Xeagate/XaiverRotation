using System.Numerics;

namespace XaiverRotation.Engine;

/// <summary>Fits the job's actual option grid on open, without overriding later manual resizing.</summary>
public struct XaiverJobCombatWindowFit
{
    public const float FontScale = .96f;
    public const float ButtonHeightEm = 1.82f;
    public const float CompactWidth = 326f;
    private uint? fittedJob;

    public void Reopen() => fittedJob = null;

    public bool ShouldFit(uint job)
    {
        if (fittedJob == job) return false;
        fittedJob = job;
        return true;
    }

    public static Vector2 Measure(int buttons, int columns, float buttonHeightEm, float em,
        float titleWidth, float longestLabel, float footerWidth, int footers,
        Vector2 windowPadding, Vector2 cellPadding, Vector2 framePadding,
        float itemSpacingY, float scrollbar, Vector2 windowMinSize, float globalScale)
    {
        var rows = (buttons + columns - 1) / columns;
        var cellWidth = longestLabel + .4f * em + 2 * (cellPadding.X + framePadding.X);
        var tableWidth = columns * cellWidth + 2 * windowPadding.X + scrollbar;
        var scale = float.IsFinite(globalScale) && globalScale > 0 ? globalScale : 1;
        var width = MathF.Max(CompactWidth * scale, MathF.Max(titleWidth + 5 * em,
            MathF.Max(tableWidth, footerWidth + 2 * windowPadding.X + scrollbar)));
        var height = rows * (buttonHeightEm * em + 2 * cellPadding.Y) +
            em + 2 * framePadding.Y + 2 * windowPadding.Y + .5f * em + footers * (em + itemSpacingY);
        var pixels = Vector2.Max(windowMinSize, new(MathF.Ceiling(width), MathF.Ceiling(height)));
        return pixels / scale;
    }
}
