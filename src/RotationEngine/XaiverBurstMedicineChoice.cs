using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace XaiverRotation.Engine;

public enum XaiverPotionStat { Strength, Dexterity, Intelligence, Mind }

public static class XaiverBurstMedicineChoice
{
    private static readonly Regex ItemPattern = new(
        @"\AGrade ([1-9][0-9]?) (?:Gemdraught|Tincture) of (Strength|Dexterity|Intelligence|Mind)\z",
        RegexOptions.CultureInvariant);

    public static XaiverPotionStat? JobStat(uint row) => row switch
    {
        1 or 2 or 3 or 4 or 19 or 20 or 21 or 22 or 32 or 34 or 37 or 39 or 43 => XaiverPotionStat.Strength,
        5 or 23 or 29 or 30 or 31 or 38 or 41 => XaiverPotionStat.Dexterity,
        7 or 25 or 26 or 27 or 35 or 36 or 42 => XaiverPotionStat.Intelligence,
        6 or 24 or 28 or 33 or 40 => XaiverPotionStat.Mind,
        _ => null,
    };

    public static XaiverPotionStat? ItemStat(string name)
    {
        var match = ItemPattern.Match(name);
        return match.Success && Enum.TryParse<XaiverPotionStat>(match.Groups[2].Value, out var stat) ? stat : null;
    }

    private static readonly IReadOnlyList<uint> Profiles = Array.AsReadOnly<uint>(
        [19, 21, 32, 37, 24, 28, 33, 40, 20, 22, 30, 34, 39, 41, 23, 31, 38, 25, 27, 35, 42, 36, 43]);

    public static IReadOnlyList<uint> JobProfiles => Profiles;

    public static bool HasAutomaticTiming(uint job) => job is 23 or 31 || XaiverMedicineEffects.For(job) is not null;

    // Both independent controls must be ON for every general job, including
    // 60-second paired jobs which have no separate 120s offensive skill.
    public static bool AllowsAutomatic(uint job, XaiverJobCombatOption combatOptions, bool medicineEnabled) =>
        HasAutomaticTiming(job) && medicineEnabled &&
        XaiverJobCombatOptions.QuickToggleEnabled(job, combatOptions, XaiverJobCombatOption.HoldBurst);

    public static string AutomaticTimingBlockReason(uint job) => job switch
    {
        XaiverLimitedJobs.BlueMageRow => "青魔導士：需核對實際裝備的青魔法、擬態與月之笛窗口；不得推算固定兩分鐘或自行開啟月之笛。尚未驗證，不會自動用藥。",
        XaiverLimitedJobs.BeastmasterRow => "馴獸師：需核對召喚獸、雙方 TP、連段與實際終結技能；不存在已驗證的共通兩分鐘時機。尚未驗證，不會自動用藥。",
        _ => "本職業尚未驗證自動用藥時機，不會自動用藥。",
    };

    // Native item submission uses +1,000,000 for HQ; a bag with only HQ is valid.
    public static uint? AvailableItemAction(uint row, bool hq, bool nq) =>
        row is 0 or >= 1_000_000 ? null : hq ? row + 1_000_000u : nq ? row : null;

    public static uint? ResolveAutomatic(uint job, IReadOnlyDictionary<XaiverPotionStat, uint>? selections,
        bool enabled, Func<uint, string?> itemName) =>
        HasAutomaticTiming(job) ? Resolve(job, selections, enabled, itemName) : null;

    public static uint? Resolve(uint job, IReadOnlyDictionary<XaiverPotionStat, uint>? selections,
        bool enabled, Func<uint, string?> itemName) =>
        enabled && JobStat(job) is { } stat && selections is not null &&
        selections.TryGetValue(stat, out var row) && row is > 0 and < 1_000_000 &&
        itemName(row) is { } name && ItemStat(name) == stat ? row : null;
}
