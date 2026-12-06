namespace XaiverRotation.Engine;

[Flags]
public enum XaiverDancerQuickOption
{
    None = 0,
    NoStandard = 1 << 0,
    NoFlourish = 1 << 1,
    NoFanDance = 1 << 2,
    PreferTechnical = 1 << 3,
    MultiTarget = 1 << 4,
    Opener = 1 << 5,
    SpendResources = 1 << 6,
    ForceTechnical = 1 << 7,
    ForceStandard = 1 << 8,
    ForceStandardFinish = 1 << 9,
}

public static class XaiverDancerQuickPolicy
{
    public static bool InOpener(long elapsedMilliseconds) => elapsedMilliseconds is >= 0 and <= 12_000;

    public static XaiverDancerQuickOption Toggle(XaiverDancerQuickOption current, XaiverDancerQuickOption flag)
    {
        var next = current ^ flag;
        if ((next & flag) == 0) return next;
        return flag switch
        {
            XaiverDancerQuickOption.NoStandard => next & ~(XaiverDancerQuickOption.ForceStandard | XaiverDancerQuickOption.ForceStandardFinish),
            XaiverDancerQuickOption.ForceStandard => next & ~(XaiverDancerQuickOption.NoStandard | XaiverDancerQuickOption.ForceStandardFinish),
            XaiverDancerQuickOption.ForceStandardFinish => next & ~(XaiverDancerQuickOption.NoStandard | XaiverDancerQuickOption.ForceStandard),
            _ => next,
        };
    }
}
