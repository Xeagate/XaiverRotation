namespace XaiverRotation.Engine;

/// <summary>Identity pinned at explicit activation. Nothing re-arms a stopped rotation.</summary>
public readonly record struct XaiverAutoRun(uint Job, ulong Actor, ulong Target, uint Territory)
{
    public bool IsValid => Job != 0 && !XaiverTargetRanking.IsNoTarget(Actor) && !XaiverTargetRanking.IsNoTarget(Target) && Actor != Target && Territory != 0;

    public bool CanContinue(XaiverAutoRun observed, bool inCombat, bool inPvP, bool controlVisible) =>
        IsValid && observed == this && inCombat && !inPvP && controlVisible;
}
