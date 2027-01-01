namespace XaiverRotation.Engine;

/// <summary>
/// Ordinary single-enemy, non-movement PvE GCDs verified in the pinned
/// xivapi/ffxiv-datamining Action sheet (5d45773d, Action.csv blob
/// 515b673829eedcefb61a2f1a9439393c9890ae5a). No role ability, ground,
/// movement, pet/temporary morph, committed form, or unknown row.
/// This supplements existing candidate legality; never grants an action.
/// </summary>
public static class XaiverOrdinaryHostileRangePolicy
{
    public static uint JobFor(uint row) => row switch
    {
        97 or 98 or 100 or 113 or 3560 or 7406 or 7407 or 7409 or 16495 => 23,
        2866 or 2868 or 2872 or 2873 or 7411 or 7412 or 7413 or 16498 or 16500 => 31,
        15989 or 15990 or 15991 or 15992 => 38,
        141 or 142 or 144 or 152 or 153 or 154 or 156 or 3576 or 3577 or 36986 => 25,
        163 or 172 or 3579 => 27,
        7503 or 7505 or 7507 or 7510 or 7511 or 7524 or 25855 or 25856 or 37004 => 35,
        34650 => 42, // no RGB/subtractive morphs or motifs
        119 or 121 or 127 or 132 or 3568 or 7431 or 16532 or 16533 or 25859 => 24,
        3584 or 7435 or 16540 or 16541 or 17864 or 17865 or 17869 or 17870 or 25865 => 28,
        3596 or 3598 or 3599 or 3608 or 7442 or 16554 or 16555 or 25871 => 33,
        24283 or 24306 or 24312 => 40, // no committed Eukrasia or charge AoE
        _ => 0,
    };

    public static bool ExactOrdinaryRow(uint row, uint job, uint category, int castType, int effectRange,
        bool playerAction, bool role, bool pvp, bool movement, bool hostile, bool anyFriendly,
        bool ground, bool pinnedIdentity, bool adjustedExact, bool availableLevel) =>
        job != 0 && JobFor(row) == job && pinnedIdentity && adjustedExact && availableLevel &&
        category == (job is 23 or 31 or 38 ? 3u : 2u) && castType == 1 && effectRange == 0 &&
        playerAction && !role && !pvp && !movement && hostile && !anyFriendly && !ground;

    // Pinned LogMessage.csv (xivapi 5d45773d, blob 8fcab6a2):
    // 565/566 target out of range, 562 line of sight. Unknown codes retain prior policy.
    public static bool IsConfirmedNativeVeto(uint result) => result is 565 or 566 or 562;
}
