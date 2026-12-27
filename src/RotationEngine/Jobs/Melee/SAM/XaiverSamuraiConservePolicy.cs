namespace XaiverRotation.Engine;

/// <summary>Conservative ordinary-duty, positively identified boss evidence; never infer a boss or trash from HP alone.</summary>
public static class XaiverSamuraiConservePolicy
{
    public readonly record struct DutyFacts(uint Id, uint Territory, uint ObservedTerritory, uint ContentType,
        bool BoundByDuty, bool HighEnd, bool Pvp, bool InDutyFinder, bool DungeonRoulette,
        bool TrialRoulette, bool NormalRaidRoulette, bool AllianceRoulette);
    public readonly record struct TargetFacts(ulong Actor, uint Base, uint Name, uint? NativeRank,
        uint Hp, uint MaxHp, bool Attackable, bool Engaged);
    public readonly record struct Decision(bool SkipHiganbana, bool HoldIkishoten)
    {
        // A built-in scripted opener presumes both skills. Fall back to the ordinary selector,
        // never skip a step and continue with a broken prerequisite.
        public bool AllowFixedOpener => !SkipHiganbana && !HoldIkishoten;
    }

    public static bool IsOrdinaryDuty(DutyFacts duty) =>
        duty.Id != 0 && duty.Territory != 0 && duty.Territory == duty.ObservedTerritory &&
        duty.BoundByDuty && !duty.HighEnd && !duty.Pvp && duty.InDutyFinder &&
        (duty.ContentType switch
        {
            2 => duty.DungeonRoulette,
            4 => duty.TrialRoulette, // Old extremes can have HighEnd=false; never infer from type alone.
            5 => duty.NormalRaidRoulette || duty.AllianceRoulette,
            _ => false,
        });

    public static bool IsRankedBoss(TargetFacts target) =>
        target.Actor != 0 && target.Base != 0 && target.Name is not (0 or 541) &&
        target.NativeRank is 2 or 6 && target.Attackable && target.Engaged;

    public static Decision Evaluate(DutyFacts duty, TargetFacts target, bool inCombat,
        bool pvp, bool training, bool timelineInUse,
        bool higanbanaAvailable, bool ikishotenAvailable)
    {
        if (!inCombat || pvp || training || timelineInUse || !IsOrdinaryDuty(duty) ||
            !IsRankedBoss(target) || target.Hp == 0 || target.MaxHp == 0 || target.Hp > target.MaxHp)
            return default;

        // Integer products preserve the exact 8%/4% boundary, even for large native HP.
        var actual = (ulong)target.Hp * 100;
        return new(higanbanaAvailable && actual <= (ulong)target.MaxHp * 8,
            ikishotenAvailable && actual <= (ulong)target.MaxHp * 4);
    }
}
