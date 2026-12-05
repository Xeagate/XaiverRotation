namespace XaiverRotation.Engine;

[Flags]
public enum XaiverAutoTargetOptions
{
    None = 0,
    HighHp = 1,
    LowHp = 2,
    HighPercent = 4,
    LowPercent = 8,
    All = HighHp | LowHp | HighPercent | LowPercent,
}

public static class XaiverAutoTargetPolicy
{
    private static readonly XaiverTargetPriority[] Order =
    [
        XaiverTargetPriority.HighestHp, XaiverTargetPriority.LowestHp,
        XaiverTargetPriority.HighestHpPercent, XaiverTargetPriority.LowestHpPercent,
    ];

    public static XaiverAutoTargetOptions Normalize(XaiverAutoTargetOptions options) =>
        (options & XaiverAutoTargetOptions.All) is XaiverAutoTargetOptions.None
            ? XaiverAutoTargetOptions.All : options & XaiverAutoTargetOptions.All;

    public static bool Allows(XaiverAutoTargetOptions options, XaiverTargetPriority priority) =>
        (Normalize(options) & Option(priority)) != 0;

    public static bool TryChange(XaiverAutoTargetOptions options, XaiverTargetPriority priority, bool enabled,
        out XaiverAutoTargetOptions updated)
    {
        updated = Normalize(options);
        var flag = Option(priority);
        if (flag == XaiverAutoTargetOptions.None) return false;
        var next = enabled ? updated | flag : updated & ~flag;
        if (next == XaiverAutoTargetOptions.None) return false;
        updated = next;
        return true;
    }

    public static XaiverTargetPriority Effective(XaiverAutoTargetOptions options, XaiverTargetPriority priority) =>
        Allows(options, priority) ? priority : Next(options, priority);

    public static XaiverTargetPriority Next(XaiverAutoTargetOptions options, XaiverTargetPriority current)
    {
        var start = Array.IndexOf(Order, current);
        for (var step = 1; step <= Order.Length; ++step)
        {
            var candidate = Order[(start + step) % Order.Length];
            if (Allows(options, candidate)) return candidate;
        }
        return XaiverTargetPriority.HighestHp;
    }

    private static XaiverAutoTargetOptions Option(XaiverTargetPriority priority) => priority switch
    {
        XaiverTargetPriority.HighestHp => XaiverAutoTargetOptions.HighHp,
        XaiverTargetPriority.LowestHp => XaiverAutoTargetOptions.LowHp,
        XaiverTargetPriority.HighestHpPercent => XaiverAutoTargetOptions.HighPercent,
        XaiverTargetPriority.LowestHpPercent => XaiverAutoTargetOptions.LowPercent,
        _ => XaiverAutoTargetOptions.None,
    };
}
