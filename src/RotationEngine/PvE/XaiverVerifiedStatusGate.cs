namespace XaiverRotation.Engine;

/// <summary>Explicit, reviewed status IDs only; no encounter-watch or text-derived inference.
/// AEAssistDev/Resources InvincibleStatus.json 51ee4235 and NoCastingStatusV2.json 24a31761.
/// No runtime networking or persistence of previously observed status.</summary>
public static class XaiverVerifiedStatusGate
{
    public static bool InvulnerabilityId(uint id) => id is
        325 or 328 or 394 or 469 or 529 or 592 or 656 or 671 or 775 or 776 or 895 or
        969 or 981 or 1240 or 1302 or 1567 or 1570 or 1697 or 1829 or 1936 or 2287 or
        2654 or 2670 or 3012 or 3039 or 3052 or 3054 or 3255 or 4175 or 4410 or 4443 or 4539;

    // The V2 table explicitly distinguishes full stop from the expiry window. In the
    // latter, implement only unconditional timing; geometry and movement rules stay separate.
    public static bool FullStopId(uint id) => id is 514 or 639 or 960 or 1049 or 1133 or 1599 or 3522 or 5191;
    public static bool TimedStopId(uint id) => id is
        451 or 452 or 1072 or 1132 or 1269 or 1270 or 1384 or 2657 or 2756 or 2757 or
        2898 or 3314 or 3322 or 3387 or 3400 or 3452 or 3453 or 3793 or 3802 or
        4130 or 4140 or 4141 or 4144 or 4342 or 4343 or 4344 or 4747 or 4748 or
        4751 or 4759 or 4760 or 4976 or 5543 or 5546;

    public static bool InvulnerabilityBlocks(uint id, float remaining, bool verifiedRow, bool permanent, bool hostileNpc) =>
        hostileNpc && verifiedRow && InvulnerabilityId(id) && float.IsFinite(remaining) &&
        (remaining > 0 || permanent);

    // Explicit, verified mitigation only. Do not infer damage-free intent from a
    // hostile-target flag, the skill label, or an arbitrary caller-provided ID.
    // The party mitigation caller has already matched an actual raidwide caster,
    // exact native row, legal weave, unlock, cooldown and range; all other callers
    // keep the normal damage veto even for these three rows.
    public static bool TargetImmunityBlocksSubmission(uint row, uint job, uint level, uint category,
        bool confirmedImmunity, bool verifiedHostileMitigation)
    {
        if (!confirmedImmunity) return false;
        if (!verifiedHostileMitigation || category != 4) return true;
        return !XaiverPartyMitigationPolicy.Actions(job).Any(action =>
            action.Row == row && action.Target == XaiverPartyMitigationTarget.Hostile && level >= action.Level &&
            action.Row is 7549 or 7560 or 2887);
    }

    public static bool StopBlocks(uint id, float remaining, bool verifiedRow, bool permanent,
        bool localActor, bool inDuty, uint category, int castMilliseconds)
    {
        if (!localActor || !inDuty || !verifiedRow || !float.IsFinite(remaining) ||
            category is not (2 or 3 or 4)) return false;
        if (FullStopId(id)) return remaining > 0 || permanent;
        if (!TimedStopId(id) || remaining < 0 || castMilliseconds < 0) return false;
        return remaining * 1000 <= 1500 || castMilliseconds > remaining * 1000 - 1500;
    }
}
