namespace XaiverRotation.Engine;

[Flags]
public enum XaiverBardQuickOption
{
    None = 0,
    AlignMinuet = 1,
    AutoMinne = 2,
    AutoPaean = 4,
    ClearHawksEye = 8,
    PoolHeartbreak = 16,
    BurstMedicine = 32,
    HoldPersonalBurst = 64,
}

public static class XaiverBardQuickPolicy
{
    // Match the pre-existing default song anchor and shared-charge behavior.
    public const XaiverBardQuickOption Defaults = XaiverBardQuickOption.AlignMinuet | XaiverBardQuickOption.PoolHeartbreak;

    public static bool Has(this XaiverBardQuickOption options, XaiverBardQuickOption flag) => (options & flag) != 0;

    public static bool BenefitsFromMinne(uint hp, uint maxHp) =>
        hp > 0 && maxHp > 0 && hp <= maxHp && (ulong)hp * 2 <= maxHp;

    public static bool CanCleanse(bool canDispel, float duration) =>
        canDispel && float.IsFinite(duration) && duration > 1.25f;
}
