namespace XaiverRotation.Engine;

#region PvE

public static partial class XaiverRangedRotation
{
    public static XaiverRangedPlan<XaiverDancerAction> EvaluateDancer(
        bool inCombat, bool hasTarget, bool areaMode, bool gcdReady, bool canWeave,
        bool burstWindow, int esprit, int feathers, bool dancing,
        XaiverDancerAction danceProgress, IReadOnlySet<XaiverDancerAction> ready, bool? allowTechnicalStep = null,
        XaiverDancerTiming? timing = null, XaiverDancerQuickOption quick = XaiverDancerQuickOption.None,
        bool opening = false)
    {
        ArgumentNullException.ThrowIfNull(ready);
        ArgumentOutOfRangeException.ThrowIfNegative(esprit);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(esprit, 100);
        ArgumentOutOfRangeException.ThrowIfNegative(feathers);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(feathers, 4);
        if (danceProgress is not (XaiverDancerAction.None or XaiverDancerAction.NextDanceStep or XaiverDancerAction.DanceFinish))
            throw new ArgumentOutOfRangeException(nameof(danceProgress));
        if (!inCombat || !hasTarget)
            return new(XaiverDancerAction.None, XaiverDancerAction.None);
        if (dancing)
        {
            var next = gcdReady && ready.Contains(danceProgress) ? danceProgress : XaiverDancerAction.None;
            return new(next, XaiverDancerAction.None);
        }

        bool Has(XaiverDancerQuickOption option) => (quick & option) != 0;
        var allowStandard = !Has(XaiverDancerQuickOption.NoStandard);
        var openerStandard = opening && Has(XaiverDancerQuickOption.Opener) &&
            timing?.StandardFinishMissingBeforeBurst == true;
        var forceStandardFinish = allowStandard && Has(XaiverDancerQuickOption.ForceStandardFinish);
        var forceStandard = allowStandard && (Has(XaiverDancerQuickOption.ForceStandard) || forceStandardFinish);
        var forceTechnical = Has(XaiverDancerQuickOption.ForceTechnical);
        var preferTechnical = Has(XaiverDancerQuickOption.PreferTechnical);
        var spendResources = Has(XaiverDancerQuickOption.SpendResources);

        var gcd = XaiverDancerAction.None;
        if (gcdReady)
        {
            var mayUseTillana = timing?.DevilmentExpected != true;
            var mayStartTechnical = allowTechnicalStep ?? burstWindow;
            var refreshStandard = !forceTechnical && !preferTechnical && mayStartTechnical &&
                timing is { StandardFinishMissingBeforeBurst: true } &&
                (ready.Contains(XaiverDancerAction.TechnicalStep) || timing.TechnicalStepApproaching);
            var expiring = ExpiringDancerProc(ready, timing?.ProcSeconds, esprit, areaMode, mayUseTillana, allowStandard);
            if (forceTechnical && mayStartTechnical && ready.Contains(XaiverDancerAction.TechnicalStep))
                gcd = XaiverDancerAction.TechnicalStep;
            else if (expiring != XaiverDancerAction.None)
                gcd = expiring;
            // In-combat recovery if a pre-pull Standard Finish wasn't done or fell off in downtime.
            // Don't hold Technical if neither path to the Standard buff is actually ready.
            else if ((refreshStandard || openerStandard && !forceTechnical && !preferTechnical) &&
                     allowStandard && ready.Contains(XaiverDancerAction.FinishingMove))
                gcd = XaiverDancerAction.FinishingMove;
            else if (allowStandard && (refreshStandard || openerStandard && !forceTechnical && !preferTechnical) &&
                     ready.Contains(XaiverDancerAction.StandardStep))
                gcd = XaiverDancerAction.StandardStep;
            else if (mayStartTechnical && ready.Contains(XaiverDancerAction.TechnicalStep))
                gcd = XaiverDancerAction.TechnicalStep;
            else if (esprit >= 50 && ready.Contains(XaiverDancerAction.DanceOfTheDawn))
                gcd = XaiverDancerAction.DanceOfTheDawn;
            else if (mayUseTillana && esprit <= 50 && ready.Contains(XaiverDancerAction.Tillana))
                gcd = XaiverDancerAction.Tillana;
            else if (mayUseTillana && esprit > 50 && ready.Contains(XaiverDancerAction.Tillana) && ready.Contains(XaiverDancerAction.SaberDance))
                gcd = XaiverDancerAction.SaberDance;
            else if (forceStandardFinish && ready.Contains(XaiverDancerAction.FinishingMove))
                gcd = XaiverDancerAction.FinishingMove;
            else if (forceStandard && ready.Contains(XaiverDancerAction.StandardStep))
                gcd = XaiverDancerAction.StandardStep;
            else if (esprit >= XaiverDancerSaberPolicy.Threshold(timing?.SaberDanceThreshold ?? 0, burstWindow, spendResources) && ready.Contains(XaiverDancerAction.SaberDance))
                gcd = XaiverDancerAction.SaberDance;
            else if (ready.Contains(XaiverDancerAction.StarfallDance))
                gcd = XaiverDancerAction.StarfallDance;
            else if (ready.Contains(XaiverDancerAction.LastDance))
                gcd = XaiverDancerAction.LastDance;
            else if (allowStandard && ready.Contains(XaiverDancerAction.FinishingMove))
                gcd = XaiverDancerAction.FinishingMove;
            else if (timing?.ExpiringCombo is { } combo &&
                     combo == (areaMode ? XaiverDancerAction.AreaCombo : XaiverDancerAction.SingleCombo) &&
                     ready.Contains(combo))
                gcd = combo;
            else if (allowStandard && timing?.TechnicalStepApproaching != true && ready.Contains(XaiverDancerAction.StandardStep))
                gcd = XaiverDancerAction.StandardStep;
            else
                gcd = SelectMode(ready, areaMode, XaiverDancerAction.AreaProc, XaiverDancerAction.SingleProc,
                    XaiverDancerAction.AreaCombo, XaiverDancerAction.SingleCombo);
        }

        var offGcd = XaiverDancerAction.None;
        if (canWeave && gcd is not (XaiverDancerAction.StandardStep or XaiverDancerAction.TechnicalStep))
        {
            if (ready.Contains(XaiverDancerAction.Devilment))
                offGcd = XaiverDancerAction.Devilment;
            else if (!Has(XaiverDancerQuickOption.NoFanDance) && ready.Contains(XaiverDancerAction.FanDanceIII))
                offGcd = XaiverDancerAction.FanDanceIII;
            else if (!Has(XaiverDancerQuickOption.NoFanDance) && ready.Contains(XaiverDancerAction.FanDanceIV))
                offGcd = XaiverDancerAction.FanDanceIV;
            else if (timing is not { FlourishWouldOverwrite: true } and not { TechnicalStepApproaching: true }
                          and not { DevilmentExpected: true } &&
                     (!Has(XaiverDancerQuickOption.NoFlourish) || timing?.FlourishStandaloneAllowed == true) &&
                     ready.Contains(XaiverDancerAction.Flourish))
                offGcd = XaiverDancerAction.Flourish;
            else if (!Has(XaiverDancerQuickOption.NoFanDance) && timing?.ThreefoldFanDanceActive != true &&
                (feathers == 4 || (feathers > 0 && (spendResources || burstWindow && timing?.DevilmentExpected != true || timing?.DevilmentUnavailableAtLevel == true))))
                offGcd = SelectMode(ready, areaMode, XaiverDancerAction.FanDanceII, XaiverDancerAction.FanDance);
        }
        return new(gcd, offGcd);
    }

    private static XaiverDancerAction ExpiringDancerProc(IReadOnlySet<XaiverDancerAction> ready,
        IReadOnlyDictionary<XaiverDancerAction, double>? procSeconds, int esprit, bool area, bool mayUseTillana, bool allowStandard)
    {
        if (procSeconds is null) return XaiverDancerAction.None;
        var next = XaiverDancerAction.None;
        var shortest = 3d;
        Consider(XaiverDancerAction.DanceOfTheDawn, esprit >= 50);
        Consider(XaiverDancerAction.StarfallDance);
        Consider(XaiverDancerAction.LastDance);
        Consider(XaiverDancerAction.FinishingMove, allowStandard);
        // A confirmed expiring finish is better than losing the whole GCD proc
        // when neither native Esprit spender can make room this window.
        var canSpendEsprit = esprit >= 50 &&
            (ready.Contains(XaiverDancerAction.SaberDance) || ready.Contains(XaiverDancerAction.DanceOfTheDawn));
        Consider(XaiverDancerAction.Tillana, mayUseTillana && (esprit <= 50 || !canSpendEsprit));
        var proc = area && ready.Contains(XaiverDancerAction.AreaProc)
            ? XaiverDancerAction.AreaProc : XaiverDancerAction.SingleProc;
        Consider(proc, !area || proc == XaiverDancerAction.AreaProc || !ready.Contains(XaiverDancerAction.AreaCombo));
        return next;

        void Consider(XaiverDancerAction action, bool allowed = true)
        {
            if (allowed && ready.Contains(action) && procSeconds.TryGetValue(action, out var seconds) &&
                double.IsFinite(seconds) && seconds > 0 && seconds <= shortest &&
                (next == XaiverDancerAction.None || seconds < shortest))
            {
                shortest = seconds;
                next = action;
            }
        }
    }
}

public static partial class XaiverRotationEngine
{
    private static JobRotation BuildDNCRotation() => Job(
        38, "DNC", XaiverPveAdapterKind.Ranged, 38,
        ["Cascade"], XaiverPvpPractice.BuildDNCPvP());
}

#endregion

#region PvP Offline

public sealed partial class XaiverPvpPractice
{
    internal static JobRules BuildDNCPvP() => new(
        Job("Honing Dance", "Honing Ovation", "Starfall Dance", "Curing Waltz", "Cascade",
            Focus.Stabilize, "刃舞先累積演練節奏，再選結束技；承壓時可優先保命。", delay: 2, safety: 78),
        new("舞步能量", "刃舞終結就緒", 60, 45, 19, Slot.Gcd, Slot.Gcd, Slot.Gcd));
}

#endregion
