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
    // Base/upgrade action rows which initiate each job's two-minute PvE package.
    // PLD, WAR, GNB and SGE retain their 60s actions; their 120 control gates paired medicine.
    private static readonly IReadOnlyDictionary<uint, uint[]> BurstRows = new Dictionary<uint, uint[]>
    {
        [32] = [16472], // Living Shadow
        [24] = [136], [28] = [7436], [33] = [16552], // Presence of Mind / Chain Stratagem / Divination
        [20] = [7396], // Brotherhood (Riddle of Fire is 60s)
        [22] = [96, 3557], // Dragonfire Dive / Battle Litany (Lance Charge is 60s)
        [30] = [2248, 36957, XaiverNinjaTenChiJin.ActionRow, 16489], // Mug / Dokumori, Ten Chi Jin and Meisui
        [34] = [16482], [39] = [24405], [41] = [34647], // Ikishoten / Arcane Circle / Serpent's Ire
        [23] = [101, 107, 118, 25785], // Raging Strikes, Barrage, Battle Voice; Radiant Finale (110s) is a song-cycle companion
        [31] = [2878, 7414], // Wildfire and Barrel Stabilizer
        [38] = [15998, 16011], // Technical Step and Devilment
        [25] = [3573, 25796], // Ley Lines and Amplifier
        [27] = [25801], [35] = [7520], [42] = [34675], // Searing Light / Embolden / Starry Muse
    };

    private static readonly uint[] SamuraiSyncedBurstRows = [16482, 7496, 16481];
    private static readonly uint[] BlackMageSyncedBurstRows = [3573, 25796, 158];

    public static IReadOnlyList<uint> BurstActionRows(uint job, uint level = 100) => BurstRowsFor(job, level);

    private static uint[] BurstRowsFor(uint job, uint level) => job switch
    {
        // Enhanced Hissatsu and Enhanced Manafont reduce these cooldowns out of the two-minute package.
        34 when level is >= 70 and < 94 => SamuraiSyncedBurstRows,
        25 when level is >= 30 and < 84 => BlackMageSyncedBurstRows,
        _ => BurstRows.TryGetValue(job, out var rows) ? rows : Array.Empty<uint>(),
    };

    public const uint LegSweepRow = 7863;

    public static bool UsesLegSweep(uint job) => job is 20 or 22 or 30 or 34 or 39 or 41;

    public static XaiverJobUtilityAction InterruptFor(uint job) => job switch
    {
        19 or 21 or 32 or 37 => new(7538, "Interject", 18),
        23 or 31 or 38 => new(7551, "Head Graze", 24),
        var melee when UsesLegSweep(melee) => new(LegSweepRow, "Leg Sweep", 10),
        _ => default,
    };

    public static XaiverJobUtilityAction ProtectionFor(uint job) => job switch
    {
        20 or 22 or 30 or 34 or 39 or 41 or 23 or 31 or 38 => new(7541, "Second Wind", 8),
        _ => default,
    };

    public static XaiverJobCombatOption Supported(uint job) =>
        (XaiverBurstMedicineChoice.HasAutomaticTiming(job) ? XaiverJobCombatOption.HoldBurst : XaiverJobCombatOption.None) |
        (InterruptFor(job).Row != 0 ? XaiverJobCombatOption.AllowInterrupt : XaiverJobCombatOption.None) |
        (ProtectionFor(job).Row != 0 ? XaiverJobCombatOption.AllowSelfProtection : XaiverJobCombatOption.None);

    public static XaiverJobCombatOption Selected(uint job, IReadOnlyDictionary<uint, XaiverJobCombatOption>? settings) =>
        settings is not null && settings.TryGetValue(job, out var value) ? value & Supported(job) : XaiverJobCombatOption.None;

    // The UI presents automatic burst positively; persistence retains the legacy opt-in hold bit.
    public static bool QuickToggleEnabled(uint job, XaiverJobCombatOption options, XaiverJobCombatOption option) =>
        IsQuickOptionSupported(job, option) && ((options & option) != 0) != (option == XaiverJobCombatOption.HoldBurst);

    public static XaiverJobCombatOption ToggleQuickOption(uint job, XaiverJobCombatOption options, XaiverJobCombatOption option) =>
        IsQuickOptionSupported(job, option) ? options ^ option : options;

    public static XaiverJobCombatOption SetBurstEnabled(uint job, XaiverJobCombatOption options, bool enabled) =>
        !IsQuickOptionSupported(job, XaiverJobCombatOption.HoldBurst) ? options :
        enabled ? options & ~XaiverJobCombatOption.HoldBurst : options | XaiverJobCombatOption.HoldBurst;

    private static bool IsQuickOptionSupported(uint job, XaiverJobCombatOption option) =>
        (option is XaiverJobCombatOption.HoldBurst or XaiverJobCombatOption.AllowInterrupt or XaiverJobCombatOption.AllowSelfProtection) &&
        (Supported(job) & option) != 0;

    public static bool HoldsBurst(uint job, XaiverJobCombatOption options, uint row, uint adjusted = 0, uint level = 100) =>
        (options & XaiverJobCombatOption.HoldBurst) != 0 &&
        Array.IndexOf(BurstRowsFor(job, level), adjusted == 0 ? row : adjusted) >= 0;

    public static bool CanInterrupt(bool casting, bool interruptible) => casting && interruptible;

    // Native elapsed/total cast times are not the padded AE snapshot. Leave a
    // conservative 400 ms unpadded margin before attempting an automatic interrupt.
    public static bool HasInterruptSubmissionWindow(float elapsed, float total) =>
        float.IsFinite(elapsed) && float.IsFinite(total) && elapsed >= 0 && total > 0 &&
        elapsed <= total && total - elapsed >= .4f;

    public static bool MaySweepCast(bool casting, bool interruptible, bool knownNonBoss, bool protectedFromStun, float remaining) =>
        CanInterrupt(casting, interruptible) && knownNonBoss && !protectedFromStun &&
        float.IsFinite(remaining) && remaining >= .30f;

    public const uint LowHpPercent = 35;
    public static bool NeedsSelfProtection(uint hp, uint maxHp) =>
        hp > 0 && maxHp > 0 && hp <= maxHp && (ulong)hp * 100 <= (ulong)maxHp * LowHpPercent;
}
