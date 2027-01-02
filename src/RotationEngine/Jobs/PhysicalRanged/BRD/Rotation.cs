namespace XaiverRotation.Engine;

#region PvE

public static partial class XaiverRangedRotation
{
    public static XaiverRangedPlan<XaiverBardAction> EvaluateBard(
        bool inCombat, bool hasTarget, bool areaMode, bool gcdReady, bool canWeave,
        bool burstWindow, int soulVoice, int repertoire, bool sharedChargesAtCap,
        IReadOnlySet<XaiverBardAction> ready, XaiverBardMaintenance? maintenance = null)
    {
        ArgumentNullException.ThrowIfNull(ready);
        ArgumentOutOfRangeException.ThrowIfNegative(soulVoice);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(soulVoice, 100);
        ArgumentOutOfRangeException.ThrowIfNegative(repertoire);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(repertoire, 4);
        if (maintenance is not null)
        {
            ValidateDuration(maintenance.OwnPoisonSeconds);
            ValidateDuration(maintenance.OwnWindSeconds);
            ValidateDuration(maintenance.SongRemainingSeconds);
            ValidateDuration(maintenance.ResonantSeconds);
            ValidateDuration(maintenance.EncoreSeconds);
            ValidateDuration(maintenance.GcdSeconds);
            if (maintenance.NextSong is not (XaiverBardAction.None or XaiverBardAction.WanderersMinuet
                or XaiverBardAction.MagesBallad or XaiverBardAction.ArmysPaeon))
                throw new ArgumentOutOfRangeException(nameof(maintenance));
        }
        if (!inCombat || !hasTarget)
            return new(XaiverBardAction.None, XaiverBardAction.None);

        var gcd = XaiverBardAction.None;
        if (gcdReady)
        {
            // At synced levels an observed Barrage must be spent with its
            // actual ready proc, independently of the optional Hawk's Eye rule.
            var barrage = maintenance?.SyncedBarrageActive == true
                ? SelectMode(ready, areaMode, XaiverBardAction.AreaProc, XaiverBardAction.SingleProc)
                : XaiverBardAction.None;
            if (barrage != XaiverBardAction.None)
                gcd = barrage;
            else if (ready.Contains(XaiverBardAction.BlastArrow))
                gcd = XaiverBardAction.BlastArrow;
            else if (ready.Contains(XaiverBardAction.ApexArrow) &&
                     (soulVoice == 100 || (soulVoice >= 80 &&
                         (maintenance?.PoolApexForBattleVoice != true &&
                             (burstWindow || maintenance?.MidcycleApexWindow == true ||
                                maintenance?.SyncedApexWithoutBlast == true)))))
                gcd = XaiverBardAction.ApexArrow;
            else if (!areaMode && (NeedsIronJawsInPartyBurst(ready, maintenance) || NeedsIronJawsBeforeFlexibleProcs(ready, maintenance)))
                gcd = XaiverBardAction.IronJaws;
            else if (ready.Contains(XaiverBardAction.RadiantEncore) &&
                     ready.Contains(XaiverBardAction.ResonantArrow) &&
                     ShouldRescueEncore(maintenance))
                gcd = XaiverBardAction.RadiantEncore;
            else if (ready.Contains(XaiverBardAction.ResonantArrow))
                gcd = XaiverBardAction.ResonantArrow;
            else if (ready.Contains(XaiverBardAction.RadiantEncore))
                gcd = XaiverBardAction.RadiantEncore;
            // When Barrage is actually ready, clear its pre-existing legal Hawk proc even
            // if the optional "clear Hawk" preference is off. Earlier expiring procs
            // and urgent DoT refresh still own their existing deadlines.
            else if (maintenance?.ClearHawksEye == true ||
                     maintenance?.ObservedHawksEyeCanSpend == true && ready.Contains(XaiverBardAction.Barrage))
                gcd = SelectMode(ready, areaMode, XaiverBardAction.AreaProc, XaiverBardAction.SingleProc);
            if (gcd == XaiverBardAction.None && !areaMode && maintenance is { TargetWillLiveForDots: true, OwnPoisonSeconds: double poison, OwnWindSeconds: double wind })
                gcd = SelectDot(ready, poison, wind);

            if (gcd == XaiverBardAction.None)
                gcd = SelectMode(ready, areaMode, XaiverBardAction.AreaProc, XaiverBardAction.SingleProc,
                    XaiverBardAction.AreaFiller, XaiverBardAction.SingleFiller);
        }

        var offGcd = XaiverBardAction.None;
        if (canWeave)
        {
            var pitchReady = ready.Contains(XaiverBardAction.PitchPerfect);
            // In a legal weave, ready Minuet leads the party burst. Preserve the
            // normal Pitch Perfect stack/expiry gate rather than spending early.
            if (maintenance is { PrioritizeSongTransition: true, NextSong: XaiverBardAction.WanderersMinuet } &&
                ready.Contains(maintenance.NextSong))
                offGcd = maintenance.NextSong;
            // Flush the last safe Pitch Perfect weave rather than carrying it past Minuet.
            // This only precedes Voice when the pitch stacks are actually about to expire.
            else if (pitchReady && repertoire > 0 &&
                     maintenance is { LastPitchWeaveBeforeSongEnds: true, SongRemainingSeconds: > 0 and <= 1.5 })
                offGcd = XaiverBardAction.PitchPerfect;
            else if (ready.Contains(XaiverBardAction.BattleVoice))
                offGcd = XaiverBardAction.BattleVoice;
            else if (pitchReady && (repertoire == 3 ||
                (repertoire is 1 or 2 &&
                 (maintenance?.SongRemainingSeconds is > 0 and <= 3 ||
                  maintenance is { SongRemainingSeconds: > 0, NextSong: XaiverBardAction.MagesBallad }))))
                offGcd = XaiverBardAction.PitchPerfect;
            else if (ready.Contains(XaiverBardAction.EmpyrealArrow))
                offGcd = XaiverBardAction.EmpyrealArrow;
            else if (maintenance is { SongRemainingSeconds: not null, NextSong: not XaiverBardAction.None } &&
                     ready.Contains(maintenance.NextSong))
                offGcd = maintenance.NextSong;
            // Battle Voice anchors party burst. Use Finale in a subsequent legal weave,
            // but don't spend it early during a known short wait for Voice.
            else if (ready.Contains(XaiverBardAction.RadiantFinale) && maintenance?.HoldFinaleForBattleVoice != true)
                offGcd = XaiverBardAction.RadiantFinale;
            else if (ready.Contains(XaiverBardAction.RagingStrikes))
                offGcd = XaiverBardAction.RagingStrikes;
            else if (ready.Contains(XaiverBardAction.Barrage) &&
                maintenance?.HawkSpenderAfterRecast != true &&
                maintenance?.ObservedHawksEyeCanSpend != true &&
                SelectMode(ready, areaMode, XaiverBardAction.AreaProc, XaiverBardAction.SingleProc) == XaiverBardAction.None)
                offGcd = XaiverBardAction.Barrage;
            if (offGcd == XaiverBardAction.None)
            {
                var charge = SelectMode(ready, areaMode, XaiverBardAction.AreaCharge, XaiverBardAction.SingleCharge);
                if ((sharedChargesAtCap || maintenance?.SharedChargeCappingSoon == true) &&
                    charge != XaiverBardAction.None)
                    offGcd = charge;
                else if (ready.Contains(XaiverBardAction.Sidewinder))
                    offGcd = XaiverBardAction.Sidewinder;
                else if (burstWindow || maintenance?.SpendUnpooledCharges == true)
                    offGcd = charge;
            }
        }
        return new(gcd, offGcd);
    }

    private static bool ShouldRescueEncore(XaiverBardMaintenance? state) =>
        state is { GcdSeconds: > 0 and <= 4, EncoreSeconds: > 0, ResonantSeconds: > 0 } &&
        state.EncoreSeconds <= state.GcdSeconds + .2 && state.ResonantSeconds > state.GcdSeconds + .2;

    private static bool NeedsIronJawsInPartyBurst(IReadOnlySet<XaiverBardAction> ready, XaiverBardMaintenance? state) =>
        state is { RefreshDotsInBattleVoice: true, TargetWillLiveForDots: true,
            OwnPoisonSeconds: > 0, OwnWindSeconds: > 0 } &&
        ready.Contains(XaiverBardAction.IronJaws);

    private static bool NeedsIronJawsBeforeFlexibleProcs(IReadOnlySet<XaiverBardAction> ready, XaiverBardMaintenance? state)
    {
        if (state is not { TargetWillLiveForDots: true, OwnPoisonSeconds: > 0,
                OwnWindSeconds: > 0, GcdSeconds: > 0 and <= 4 } ||
            !ready.Contains(XaiverBardAction.IronJaws))
            return false;
        var gcd = state.GcdSeconds.Value;
        var next = gcd + .2;
        var resonantReady = ready.Contains(XaiverBardAction.ResonantArrow);
        // A ready Resonant is selected before Encore. If both are ready, make sure
        // Encore can survive through BOTH the refresh and the ensuing Resonant GCD.
        var encoreDeadline = next + (resonantReady ? gcd : 0);
        return Math.Min(state.OwnPoisonSeconds.Value, state.OwnWindSeconds.Value) <= next &&
            (!resonantReady || state.ResonantSeconds > next) &&
            (!ready.Contains(XaiverBardAction.RadiantEncore) || state.EncoreSeconds > encoreDeadline);
    }

    private static XaiverBardAction SelectDot(IReadOnlySet<XaiverBardAction> ready, double poison, double wind)
    {
        const double refreshSeconds = 3;
        if (wind == 0 && ready.Contains(XaiverBardAction.WindBite))
            return XaiverBardAction.WindBite;
        if (poison == 0 && ready.Contains(XaiverBardAction.PoisonBite))
            return XaiverBardAction.PoisonBite;
        if (poison > 0 && wind > 0 && Math.Min(poison, wind) <= 5 &&
            ready.Contains(XaiverBardAction.IronJaws))
            return XaiverBardAction.IronJaws;
        var windDue = wind <= refreshSeconds && ready.Contains(XaiverBardAction.WindBite);
        var poisonDue = poison <= refreshSeconds && ready.Contains(XaiverBardAction.PoisonBite);
        // Below Iron Jaws level (or when it is disabled), refresh the more
        // urgent known bite first instead of always overwriting the wind DoT.
        if (poisonDue && (!windDue || poison < wind))
            return XaiverBardAction.PoisonBite;
        if (windDue)
            return XaiverBardAction.WindBite;
        return XaiverBardAction.None;
    }

    private static void ValidateDuration(double? seconds)
    {
        if (seconds is double value && (!double.IsFinite(value) || value is < 0 or > 45))
            throw new ArgumentOutOfRangeException(nameof(seconds));
    }
}

public static partial class XaiverRotationEngine
{
    private static JobRotation BuildBRDRotation() => Job(
        23, "BRD", XaiverPveAdapterKind.Ranged, 5,
        ["Heavy Shot"], XaiverPvpPractice.BuildBRDPvP());
}

#endregion

#region PvP Offline

public sealed partial class XaiverPvpPractice
{
    internal static JobRules BuildBRDPvP() => new(
        Job("Apex Arrow", "Blast Arrow", "Silent Nocturne", "The Warden's Paean", "Powerful Shot",
            Focus.Intercept, "先看有沒有干擾機會，再銜接絕峰箭的後續。", delay: 1, safety: 75),
        new("靈魂之聲", "爆破箭就緒", 65, 50, 20, Slot.Gcd, Slot.Gcd, Slot.Ogcd));
}

#endregion
