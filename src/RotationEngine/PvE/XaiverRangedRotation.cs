namespace XaiverRotation.Engine;

public enum XaiverBardAction
{
    None, SingleFiller, AreaFiller, SingleProc, AreaProc, ApexArrow, BlastArrow,
    PitchPerfect, SingleCharge, AreaCharge, BattleVoice,
    PoisonBite, WindBite, IronJaws, WanderersMinuet, MagesBallad, ArmysPaeon,
    RagingStrikes, RadiantFinale, Barrage, ResonantArrow, RadiantEncore, EmpyrealArrow, Sidewinder
}

public enum XaiverDancerAction
{
    None, SingleCombo, AreaCombo, SingleProc, AreaProc, SaberDance, DanceOfTheDawn,
    StandardStep, TechnicalStep, NextDanceStep, DanceFinish,
    FanDance, FanDanceII, FanDanceIII, FanDanceIV,
    Tillana, StarfallDance, LastDance, FinishingMove, Devilment, Flourish
}

public sealed record XaiverBardMaintenance(
    double? OwnPoisonSeconds = null, double? OwnWindSeconds = null, bool TargetWillLiveForDots = false,
    double? SongRemainingSeconds = null, XaiverBardAction NextSong = XaiverBardAction.None,
    bool MidcycleApexWindow = false, bool SharedChargeCappingSoon = false,
    double? ResonantSeconds = null, double? EncoreSeconds = null, double? GcdSeconds = null,
    bool ClearHawksEye = false, bool SpendUnpooledCharges = false, bool HawkSpenderAfterRecast = false,
    bool HoldFinaleForBattleVoice = false, bool PoolApexForBattleVoice = false,
    bool RefreshDotsInBattleVoice = false, bool PrioritizeSongTransition = false,
    bool LastPitchWeaveBeforeSongEnds = false,
    bool SyncedBarrageActive = false, bool SyncedApexWithoutBlast = false,
    bool ObservedHawksEyeCanSpend = false);

public sealed record XaiverDancerTiming(
    bool DevilmentExpected = false, bool FlourishWouldOverwrite = false,
    IReadOnlyDictionary<XaiverDancerAction, double>? ProcSeconds = null, bool TechnicalStepApproaching = false,
    bool StandardFinishMissingBeforeBurst = false, bool DevilmentUnavailableAtLevel = false,
    bool ThreefoldFanDanceActive = false, XaiverDancerAction ExpiringCombo = XaiverDancerAction.None,
    int SaberDanceThreshold = 0,
    bool FlourishStandaloneAllowed = false);

public sealed record XaiverRangedPlan<TAction>(TAction Gcd, TAction OffGcd) where TAction : struct, Enum;

/// <summary>Consumes synthetic, level-adjusted readiness and emits semantic recommendations.</summary>
public static partial class XaiverRangedRotation
{
    private static TAction SelectMode<TAction>(IReadOnlySet<TAction> ready, bool areaMode,
        TAction areaPrimary, TAction singlePrimary, TAction areaFallback = default,
        TAction singleFallback = default) where TAction : struct, Enum
    {
        if (areaMode && ready.Contains(areaPrimary)) return areaPrimary;
        if (areaMode && ready.Contains(areaFallback)) return areaFallback;
        if (ready.Contains(singlePrimary)) return singlePrimary;
        return ready.Contains(singleFallback) ? singleFallback : default;
    }
}
