namespace XaiverRotation.Engine;

/// <summary>Only the already selected normal low-level Vorpal Thrust combo.
/// Never choose a different combo or change existing Life Surge routes.</summary>
public static class XaiverDragoonLowLifeSurgePolicy
{
    public const uint LifeSurge=83, Vorpal=78, TrueThrust=75;
    public static bool IsEligible(uint job,int level,uint selected,uint previous,float comboSeconds,
        float cycle,float remaining,int used,float animationLock,bool area,bool buffActive,uint max,uint charges) =>
        job==22 && level is >=6 and <26 && selected==Vorpal && previous==TrueThrust &&
        !area && !buffActive && max==1 && charges==1 &&
        float.IsFinite(cycle) && cycle is >=1.5f and <=3.5f &&
        float.IsFinite(remaining) && remaining>0 && remaining<=cycle &&
        float.IsFinite(comboSeconds) && comboSeconds>remaining+.25f &&
        remaining<5f-XaiverWeaveBudget.DefaultAbilityLockSeconds &&
        XaiverWeaveBudget.CanWeave(used,remaining,XaiverWeaveBudget.IsShortCycle(cycle),animationLock);
}
