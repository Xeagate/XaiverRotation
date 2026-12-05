namespace XaiverRotation.Engine;

[Flags]
public enum XaiverJobCombatOption
{
    None = 0,
    HoldBurst = 1,
    AllowInterrupt = 2,
    AllowSelfProtection = 4,
}

public readonly record struct XaiverJobUtilityAction(uint Row, string Key, uint MinimumLevel);

/// <summary>Explicitly supported PvE combat preferences. Persist only opt-ins so old installs retain their behavior.</summary>
public static class XaiverJobCombatOptions
{
    private static readonly IReadOnlyDictionary<uint, uint[]> BurstRows = new Dictionary<uint, uint[]>
    {
        [19] = [20], // Fight or Flight; don't stop an active magic combo
        [21] = [38, 7389], // Berserk / Inner Release
        [32] = [16472], // Living Shadow; leave Blood Weapon / Delirium resource handling alone
        [37] = [16138], // No Mercy
        [24] = [136], [28] = [7436], [33] = [16552], [40] = [37033], // offensive healer actions only
        [20] = [7395, 7396], [22] = [85, 3557],
        [30] = [2248, 36957, 2258, 36958], // Mug/Dokumori and Trick Attack/Kunai's Bane
        [34] = [16482], [39] = [24405], [41] = [34647],
        [23] = [101, 107, 118, 25785], [31] = [2878], [38] = [15998, 16011],
        [25] = [3573], [27] = [25801], [35] = [7520], [42] = [34675], // Starry Muse (Scenic Muse is only its button root)
    };

    public static IReadOnlyList<uint> BurstActionRows(uint job) =>
        BurstRows.TryGetValue(job, out var rows) ? rows : Array.Empty<uint>();

    public static XaiverJobUtilityAction InterruptFor(uint job) => job switch
    {
        19 or 21 or 32 or 37 => new(7538, "Interject", 18),
        23 or 31 or 38 => new(7551, "Head Graze", 24),
        _ => default,
    };

    public static XaiverJobUtilityAction ProtectionFor(uint job) => job switch
    {
        20 or 22 or 30 or 34 or 39 or 41 or 23 or 31 or 38 => new(7541, "Second Wind", 8),
        _ => default,
    };

    public static XaiverJobCombatOption Supported(uint job) =>
        (BurstRows.ContainsKey(job) ? XaiverJobCombatOption.HoldBurst : XaiverJobCombatOption.None) |
        (InterruptFor(job).Row != 0 ? XaiverJobCombatOption.AllowInterrupt : XaiverJobCombatOption.None) |
        (ProtectionFor(job).Row != 0 ? XaiverJobCombatOption.AllowSelfProtection : XaiverJobCombatOption.None);

    public static XaiverJobCombatOption Selected(uint job, IReadOnlyDictionary<uint, XaiverJobCombatOption>? settings) =>
        settings is not null && settings.TryGetValue(job, out var value) ? value & Supported(job) : XaiverJobCombatOption.None;

    // The UI presents automatic burst positively; persistence retains the legacy opt-in hold bit.
    public static bool QuickToggleEnabled(uint job, XaiverJobCombatOption options, XaiverJobCombatOption option) =>
        IsQuickOptionSupported(job, option) && ((options & option) != 0) != (option == XaiverJobCombatOption.HoldBurst);

    public static XaiverJobCombatOption ToggleQuickOption(uint job, XaiverJobCombatOption options, XaiverJobCombatOption option) =>
        IsQuickOptionSupported(job, option) ? options ^ option : options;

    private static bool IsQuickOptionSupported(uint job, XaiverJobCombatOption option) =>
        (option is XaiverJobCombatOption.HoldBurst or XaiverJobCombatOption.AllowInterrupt or XaiverJobCombatOption.AllowSelfProtection) &&
        (Supported(job) & option) != 0;

    public static bool HoldsBurst(uint job, XaiverJobCombatOption options, uint row, uint adjusted = 0) =>
        (options & XaiverJobCombatOption.HoldBurst) != 0 &&
        BurstRows.TryGetValue(job, out var held) && Array.IndexOf(held, adjusted == 0 ? row : adjusted) >= 0;

    public static bool CanInterrupt(bool casting, bool interruptible) => casting && interruptible;

    public const uint LowHpPercent = 35;
    public static bool NeedsSelfProtection(uint hp, uint maxHp) =>
        hp > 0 && maxHp > 0 && hp <= maxHp && (ulong)hp * 100 <= (ulong)maxHp * LowHpPercent;
}
