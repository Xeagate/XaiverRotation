using System.Numerics;

namespace XaiverRotation.Engine;

/// <summary>Fits the job's actual option grid on open, without overriding later manual resizing.</summary>
public struct XaiverJobCombatWindowFit
{
    // The combat window follows the main UI. Only the floating control defaults
    // to 100% while honoring the user's relative global scale preference.
    public const float FontScale = 100f / 112f;
    public const float ButtonHeightEm = 1.7f;
    // All jobs share a conservative cap below the measured compact tank
    // reference; never independently enlarge a shorter job's captions.
    public const float TankLabelScale = 1.10f;
    public const float CompactWidth = 312f;
    private uint? fittedJob;
    private Vector2 previousMinimum, lastDrawn;

    public void Reopen() { fittedJob = null; previousMinimum = lastDrawn = default; }

    public void ObserveDrawnSize(Vector2 size) => lastDrawn = size;

    public bool ShouldFit(uint job, Vector2 minimum = default)
    {
        var changedJob = fittedJob != job;
        var atDefault = lastDrawn != default && Vector2.Distance(lastDrawn, previousMinimum) <= 3;
        var contentChanged = previousMinimum != minimum;
        fittedJob = job;
        previousMinimum = minimum;
        return changedJob || (atDefault && contentChanged);
    }

    // Display-only abbreviations for genuinely long, otherwise grid-shrinking
    // Traditional Chinese captions. The original label stays in the native ID,
    // settings/timeline descriptors and complete hover help.
    public static string OverlayCaption(string label) => label switch
    {
        "交劍（保留一次移轉）" => "交劍・留移轉",
        "死亡之影／死亡之渦" => "死亡易傷",
        "強制小舞和打出" => "強制小舞完成",
        "自動召喚寶石獸" => "自動召寶石獸",
        "遠離勾刃・讀條" => "遠離勾刃讀條",
        "遠離萬象鬥氣圈" => "遠離鬥氣圈",
        _ => label,
    };

    // One common, undistorted glyph size for the whole grid, constrained by
    // its longest measured text and narrowest native cell. Never resize controls.
    public static float UniformLabelScale(IEnumerable<(Vector2 Measured, Vector2 Button)> labels, float em, float allJobWidth = 0)
    {
        if (!float.IsFinite(em) || em <= 0 || !float.IsFinite(allJobWidth) || allJobWidth < 0) return 0;
        var horizontalInset = MathF.Max(2, .12f * em);
        var verticalInset = MathF.Max(1, .10f * em);
        var common = TankLabelScale;
        var count = 0;
        foreach (var (measured, button) in labels)
        {
            if (!float.IsFinite(measured.X) || !float.IsFinite(measured.Y) ||
                !float.IsFinite(button.X) || !float.IsFinite(button.Y) ||
                measured.X <= 0 || measured.Y <= 0 || button.X <= 0 || button.Y <= 0)
                return 0;
            var innerWidth = button.X - 2 * horizontalInset;
            var innerHeight = button.Y - 2 * verticalInset;
            if (innerWidth <= 0 || innerHeight <= 0) return 0;
            common = MathF.Min(common, MathF.Min(innerWidth / MathF.Max(measured.X, allJobWidth), innerHeight / measured.Y));
            count++;
        }
        return count == 0 ? 0 : common;
    }

    public static Vector2 Measure(int buttons, int columns, float buttonHeightEm, float em,
        float titleWidth, float longestLabel, float footerWidth, int footers,
        Vector2 windowPadding, Vector2 cellPadding, Vector2 framePadding,
        float itemSpacingY, float scrollbar, Vector2 windowMinSize, float globalScale, float measuredFooterHeight = -1)
    {
        var rows = (buttons + columns - 1) / columns;
        var cellWidth = longestLabel + .4f * em + 2 * (cellPadding.X + framePadding.X);
        var tableWidth = columns * cellWidth + 2 * windowPadding.X + scrollbar;
        var scale = float.IsFinite(globalScale) && globalScale > 0 ? globalScale : 1;
        var width = MathF.Max(CompactWidth * scale, MathF.Max(titleWidth + 5 * em,
            MathF.Max(tableWidth, footerWidth + 2 * windowPadding.X + scrollbar)));
        var footerHeight = measuredFooterHeight >= 0 ? measuredFooterHeight : footers * (em + itemSpacingY);
        var height = rows * (buttonHeightEm * em + 2 * cellPadding.Y) +
            em + 2 * framePadding.Y + 2 * windowPadding.Y + .5f * em + footerHeight;
        var pixels = Vector2.Max(windowMinSize, new(MathF.Ceiling(width), MathF.Ceiling(height)));
        return pixels / scale;
    }
}
