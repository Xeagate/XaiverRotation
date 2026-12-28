namespace XaiverRotation.Engine;

[Flags]
public enum XaiverMeleeQuickOption : ulong
{
    None = 0, No120 = 1UL << 0, No60 = 1UL << 1, Opener = 1UL << 2,
    NoOvercap = 1UL << 3, Ranged = 1UL << 4, Spend = 1UL << 5, Align120 = 1UL << 6, Position = 1UL << 7,
    Bunshin = 1UL << 8, Suiton = 1UL << 9,
    Hook = 1UL << 10, HarvestMoon = 1UL << 11, SoulSlice = 1UL << 12, Enshroud = 1UL << 13,
    ReaperFiller = 1UL << 14, Gluttony = 1UL << 15, Dot = 1UL << 16,
    DualDot = 1UL << 17, Drakesbane = 1UL << 18, Straight = 1UL << 19, Blossom = 1UL << 20,
    Dragonfire = 1UL << 21, Stardiver = 1UL << 22, Piercing = 1UL << 23, NoDash = 1UL << 24, HighJump = 1UL << 25,
    NoBalance = 1UL << 27, Blitz = 1UL << 29,
    DelayReply = 1UL << 31, WindAlign = 1UL << 32,
    Solar = 1UL << 34, Lunar = 1UL << 35, Pool = 1UL << 36, FormShift = 1UL << 37, BossModPosition = 1UL << 38, NoMeditation = 1UL << 39, SoulsowReset = 1UL << 40, MonkRangedChakra = 1UL << 41,
}

public static class XaiverMeleeQuickPolicy
{
    public static bool Has(this XaiverMeleeQuickOption options, XaiverMeleeQuickOption flag) => (options & flag) != 0;

    public static XaiverMeleeQuickOption Default(uint job) => job switch
    {
        20 => XaiverMeleeQuickOption.Blitz,
        22 => XaiverMeleeQuickOption.Drakesbane | XaiverMeleeQuickOption.Opener | XaiverMeleeQuickOption.Piercing |
            XaiverMeleeQuickOption.HighJump | XaiverMeleeQuickOption.Dragonfire | XaiverMeleeQuickOption.Stardiver,
        30 => XaiverMeleeQuickOption.Bunshin | XaiverMeleeQuickOption.Suiton | XaiverMeleeQuickOption.Opener |
            XaiverMeleeQuickOption.NoOvercap | XaiverMeleeQuickOption.Ranged,
        39 => XaiverMeleeQuickOption.Hook | XaiverMeleeQuickOption.HarvestMoon | XaiverMeleeQuickOption.SoulSlice |
            XaiverMeleeQuickOption.Enshroud | XaiverMeleeQuickOption.ReaperFiller | XaiverMeleeQuickOption.Gluttony |
            XaiverMeleeQuickOption.Dot,
        _ => XaiverMeleeQuickOption.None,
    };

    public static XaiverMeleeQuickOption Selected(uint job, IReadOnlyDictionary<uint, XaiverMeleeQuickOption>? options) =>
        options is not null && options.TryGetValue(job, out var saved) ? saved : Default(job);

    public static XaiverMeleeQuickOption Toggle(XaiverMeleeQuickOption current, XaiverMeleeQuickOption flag)
    {
        var next = current ^ flag;
        if (!next.Has(flag)) return next;
        return flag switch
        {
            XaiverMeleeQuickOption.Dragonfire or XaiverMeleeQuickOption.Stardiver => next & ~XaiverMeleeQuickOption.NoDash,
            XaiverMeleeQuickOption.Straight => next & ~XaiverMeleeQuickOption.Blossom,
            XaiverMeleeQuickOption.Blossom => next & ~XaiverMeleeQuickOption.Straight,
            XaiverMeleeQuickOption.Solar => next & ~XaiverMeleeQuickOption.Lunar,
            XaiverMeleeQuickOption.Lunar => next & ~XaiverMeleeQuickOption.Solar,
            _ => next,
        };
    }
}
