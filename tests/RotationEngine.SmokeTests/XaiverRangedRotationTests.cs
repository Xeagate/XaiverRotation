using XaiverRotation.Engine;

namespace XaiverRotation.SmokeTests;

internal static class XaiverRangedRotationTests
{
    public static void Run()
    {
        CheckExpiryHandoffs();
        CheckSyncedBard();
        var waitingForVoice = new XaiverBardMaintenance(
            HoldFinaleForBattleVoice: true, PoolApexForBattleVoice: true);
        var burstActions = new HashSet<XaiverBardAction> { XaiverBardAction.RadiantFinale,
            XaiverBardAction.ApexArrow, XaiverBardAction.SingleFiller };
        XaiverRangedPlan<XaiverBardAction> PartyPlan(int gauge, XaiverBardMaintenance? state) =>
            XaiverRangedRotation.EvaluateBard(true, true, false, true, true, true,
                gauge, 0, false, burstActions, state);
        if (PartyPlan(90, waitingForVoice) != new XaiverRangedPlan<XaiverBardAction>(
                XaiverBardAction.SingleFiller, XaiverBardAction.None) ||
            PartyPlan(100, waitingForVoice).Gcd != XaiverBardAction.ApexArrow)
            throw new InvalidOperationException("Bard should hold the early Finale and non-capped Apex for Voice.");
        burstActions.Add(XaiverBardAction.BattleVoice);
        if (PartyPlan(90, waitingForVoice).OffGcd != XaiverBardAction.BattleVoice)
            throw new InvalidOperationException("Bard must start the legal party weave with Battle Voice.");
        burstActions.Remove(XaiverBardAction.BattleVoice);
        if (PartyPlan(90, null) != new XaiverRangedPlan<XaiverBardAction>(
                XaiverBardAction.ApexArrow, XaiverBardAction.RadiantFinale))
            throw new InvalidOperationException("Bard should release Finale and Apex in the confirmed window.");

        var minuetWeaves = new HashSet<XaiverBardAction> { XaiverBardAction.EmpyrealArrow, XaiverBardAction.WanderersMinuet };
        var minuetDue = new XaiverBardMaintenance(SongRemainingSeconds: 17,
            NextSong: XaiverBardAction.WanderersMinuet, PrioritizeSongTransition: true);
        XaiverBardAction MinuetWeave(bool safe, int stacks = 0, XaiverBardMaintenance? state = null) =>
            XaiverRangedRotation.EvaluateBard(true, true, false, false, safe, false, 0, stacks, false,
                minuetWeaves, state ?? minuetDue).OffGcd;
        if (MinuetWeave(true) != XaiverBardAction.WanderersMinuet ||
            MinuetWeave(false) != XaiverBardAction.None ||
            MinuetWeave(true, state: minuetDue with { PrioritizeSongTransition = false }) != XaiverBardAction.EmpyrealArrow)
            throw new InvalidOperationException("Default Minuet handoff should win the next safe flexible weave only.");
        minuetWeaves.Add(XaiverBardAction.BattleVoice);
        minuetWeaves.Add(XaiverBardAction.PitchPerfect);
        if (MinuetWeave(true, stacks: 3) != XaiverBardAction.WanderersMinuet ||
            MinuetWeave(false, stacks: 3) != XaiverBardAction.None)
            throw new InvalidOperationException("Minuet should lead all contenders in a legal weave only.");
        minuetWeaves.Remove(XaiverBardAction.WanderersMinuet);
        if (MinuetWeave(true, stacks: 3) != XaiverBardAction.BattleVoice)
            throw new InvalidOperationException("Battle Voice leads capped Pitch Perfect once Minuet is no longer eligible.");
        minuetWeaves.Remove(XaiverBardAction.BattleVoice);
        if (MinuetWeave(true, stacks: 3) != XaiverBardAction.PitchPerfect ||
            MinuetWeave(true, stacks: 1) != XaiverBardAction.EmpyrealArrow ||
            MinuetWeave(true, stacks: 1, state: minuetDue with { SongRemainingSeconds = 1 }) != XaiverBardAction.PitchPerfect)
            throw new InvalidOperationException("Pitch Perfect leads Empyreal only at cap or with an expiring song.");
        var quickReady = new HashSet<XaiverBardAction>
        {
            XaiverBardAction.WindBite, XaiverBardAction.SingleProc, XaiverBardAction.SingleCharge
        };
        var quick = new XaiverBardMaintenance(0, 0, true, ClearHawksEye: true, SpendUnpooledCharges: true);
        var enabled = XaiverRangedRotation.EvaluateBard(true, true, false, true, true, false, 0, 0, false, quickReady, quick);
        var disabled = XaiverRangedRotation.EvaluateBard(true, true, false, true, true, false, 0, 0, false, quickReady,
            quick with { ClearHawksEye = false, SpendUnpooledCharges = false });
        if (enabled.Gcd != XaiverBardAction.SingleProc || enabled.OffGcd != XaiverBardAction.SingleCharge ||
            disabled.Gcd != XaiverBardAction.WindBite || disabled.OffGcd != XaiverBardAction.None ||
            !XaiverBardQuickPolicy.BenefitsFromMinne(50, 100) || XaiverBardQuickPolicy.BenefitsFromMinne(51, 100) ||
            XaiverBardQuickPolicy.BenefitsFromMinne(0, 100) || !XaiverBardQuickPolicy.CanCleanse(true, 2) ||
            XaiverBardQuickPolicy.CanCleanse(true, 1.2f) || XaiverBardQuickPolicy.CanCleanse(false, 20))
            throw new Exception("Bard quick controls must honor proc, charges, low HP and dispel eligibility.");

        var bardReady = new HashSet<XaiverBardAction>
        {
            XaiverBardAction.ApexArrow, XaiverBardAction.SingleProc, XaiverBardAction.AreaProc,
            XaiverBardAction.SingleCharge, XaiverBardAction.AreaCharge, XaiverBardAction.PitchPerfect
        };
        var bardBurst = XaiverRangedRotation.EvaluateBard(true, true, true, true, true,
            true, 80, 3, true, bardReady);
        if (bardBurst != new XaiverRangedPlan<XaiverBardAction>(XaiverBardAction.ApexArrow, XaiverBardAction.PitchPerfect))
            throw new Exception("BRD burst and capped Repertoire priorities failed.");

        var bardReserve = XaiverRangedRotation.EvaluateBard(true, true, true, true, true,
            false, 80, 2, true, bardReady);
        if (bardReserve != new XaiverRangedPlan<XaiverBardAction>(XaiverBardAction.AreaProc, XaiverBardAction.AreaCharge))
            throw new Exception("BRD reserve policy or shared-charge AoE selection failed.");

        var bardBuffs = new HashSet<XaiverBardAction>
        {
            XaiverBardAction.ResonantArrow, XaiverBardAction.RadiantEncore, XaiverBardAction.SingleProc,
            XaiverBardAction.BattleVoice, XaiverBardAction.RadiantFinale, XaiverBardAction.Barrage
        };
        if (XaiverRangedRotation.EvaluateBard(true, true, false, true, true, false, 40, 0, false, bardBuffs) !=
            new XaiverRangedPlan<XaiverBardAction>(XaiverBardAction.ResonantArrow, XaiverBardAction.BattleVoice))
            throw new Exception("BRD did not consume a ready burst proc or start a ready party buff.");
        var dancerBuffs = new HashSet<XaiverDancerAction>
        {
            XaiverDancerAction.Devilment, XaiverDancerAction.Flourish, XaiverDancerAction.FanDanceIII
        };
        if (XaiverRangedRotation.EvaluateDancer(true, true, false, false, true, true,
                50, 4, false, XaiverDancerAction.None, dancerBuffs).OffGcd != XaiverDancerAction.Devilment)
            throw new Exception("DNC did not give an eligible Devilment priority in the weave.");

        var bardLocked = XaiverRangedRotation.EvaluateBard(true, true, false, false, false,
            true, 100, 3, true, bardReady);
        if (bardLocked.Gcd != XaiverBardAction.None || bardLocked.OffGcd != XaiverBardAction.None)
            throw new Exception("BRD ignored GCD and weave availability.");

        var dancerQuickReady = new HashSet<XaiverDancerAction>
        {
            XaiverDancerAction.StandardStep, XaiverDancerAction.TechnicalStep, XaiverDancerAction.SaberDance,
            XaiverDancerAction.FanDance, XaiverDancerAction.SingleCombo
        };
        XaiverRangedPlan<XaiverDancerAction> Quick(XaiverDancerQuickOption option,
            bool technical = true, bool opening = false, XaiverDancerTiming? timing = null, bool gcd = true, int esprit = 55) =>
            XaiverRangedRotation.EvaluateDancer(true, true, false, gcd, !gcd, false, esprit, 2,
                false, XaiverDancerAction.None, dancerQuickReady, technical, timing, option, opening);
        var quickMissingStandard = new XaiverDancerTiming(StandardFinishMissingBeforeBurst: true);
        if (Quick(XaiverDancerQuickOption.Opener, technical: false, opening: true, timing: quickMissingStandard, esprit: 90).Gcd != XaiverDancerAction.StandardStep ||
            Quick(XaiverDancerQuickOption.PreferTechnical, timing: quickMissingStandard).Gcd != XaiverDancerAction.TechnicalStep ||
            Quick(XaiverDancerQuickOption.ForceTechnical, technical: false).Gcd == XaiverDancerAction.TechnicalStep ||
            Quick(XaiverDancerQuickOption.NoStandard, technical: false).Gcd == XaiverDancerAction.StandardStep ||
            Quick(XaiverDancerQuickOption.ForceStandard | XaiverDancerQuickOption.SpendResources, technical: false).Gcd != XaiverDancerAction.StandardStep ||
            Quick(XaiverDancerQuickOption.SpendResources, technical: false).Gcd != XaiverDancerAction.SaberDance ||
            Quick(XaiverDancerQuickOption.SpendResources, gcd: false).OffGcd != XaiverDancerAction.FanDance ||
            Quick(XaiverDancerQuickOption.NoFanDance | XaiverDancerQuickOption.SpendResources, gcd: false).OffGcd != XaiverDancerAction.None ||
            XaiverDancerQuickPolicy.Toggle(XaiverDancerQuickOption.NoStandard, XaiverDancerQuickOption.ForceStandardFinish)
                != XaiverDancerQuickOption.ForceStandardFinish ||
            !XaiverDancerQuickPolicy.InOpener(12_000) || XaiverDancerQuickPolicy.InOpener(12_001))
            throw new Exception("Dancer quick preferences must preserve native readiness, resource costs, and the 120 toggle.");
        dancerQuickReady.Add(XaiverDancerAction.FinishingMove);
        if (Quick(XaiverDancerQuickOption.ForceStandardFinish | XaiverDancerQuickOption.SpendResources, technical: false).Gcd
                != XaiverDancerAction.FinishingMove ||
            Quick(XaiverDancerQuickOption.NoStandard, technical: false).Gcd != XaiverDancerAction.SingleCombo)
            throw new Exception("Forced Standard Finish requires a real follow-up; disabling Standard declines new dances.");

        var dancerReady = new HashSet<XaiverDancerAction>
        {
            XaiverDancerAction.SaberDance, XaiverDancerAction.DanceOfTheDawn, XaiverDancerAction.AreaCombo,
            XaiverDancerAction.SingleCombo, XaiverDancerAction.FanDance, XaiverDancerAction.FanDanceII,
            XaiverDancerAction.NextDanceStep, XaiverDancerAction.DanceFinish
        };
        var dancerBelowCost = XaiverRangedRotation.EvaluateDancer(true, true, true, true, true,
            true, 49, 0, false, XaiverDancerAction.None, dancerReady);
        if (dancerBelowCost != new XaiverRangedPlan<XaiverDancerAction>(XaiverDancerAction.AreaCombo, XaiverDancerAction.None))
            throw new Exception("DNC spent unavailable Esprit or feathers.");

        var dancerAtCost = XaiverRangedRotation.EvaluateDancer(true, true, false, true, true,
            true, 50, 1, false, XaiverDancerAction.None, dancerReady);
        if (dancerAtCost != new XaiverRangedPlan<XaiverDancerAction>(XaiverDancerAction.DanceOfTheDawn, XaiverDancerAction.FanDance))
            throw new Exception("DNC did not select the ready action upgrades at exact resource costs.");

        var activeDance = XaiverRangedRotation.EvaluateDancer(true, true, false, true, true,
            true, 100, 4, true, XaiverDancerAction.NextDanceStep, dancerReady);
        if (activeDance != new XaiverRangedPlan<XaiverDancerAction>(XaiverDancerAction.NextDanceStep, XaiverDancerAction.None))
            throw new Exception("DNC did not restrict the active dance to the observed next step.");

        dancerReady.Add(XaiverDancerAction.TechnicalStep);
        var danceReadyNoBuff = XaiverRangedRotation.EvaluateDancer(true, true, false, true, true,
            false, 45, 1, false, XaiverDancerAction.None, dancerReady, allowTechnicalStep: true);
        if (danceReadyNoBuff.Gcd != XaiverDancerAction.TechnicalStep || danceReadyNoBuff.OffGcd != XaiverDancerAction.None)
            throw new Exception("DNC should be able to start Technical Step without spending feathers outside the buff.");
        var activeBuffNoStep = XaiverRangedRotation.EvaluateDancer(true, true, false, false, true,
            true, 45, 1, false, XaiverDancerAction.None, dancerReady, allowTechnicalStep: false);
        if (activeBuffNoStep.OffGcd != XaiverDancerAction.FanDance)
            throw new Exception("DNC must spend a feather inside an observed buff regardless of dance readiness.");
        dancerReady.Remove(XaiverDancerAction.TechnicalStep);

        var aoeFallback = XaiverRangedRotation.EvaluateDancer(true, true, true, true, false,
            false, 0, 0, false, XaiverDancerAction.None,
            new HashSet<XaiverDancerAction> { XaiverDancerAction.SingleProc, XaiverDancerAction.AreaCombo });
        if (aoeFallback.Gcd != XaiverDancerAction.AreaCombo)
            throw new Exception("DNC AoE fallback must prefer available area combo over a single-target proc.");

        dancerReady.Remove(XaiverDancerAction.NextDanceStep);
        var unavailableStep = XaiverRangedRotation.EvaluateDancer(true, true, false, true, true,
            true, 100, 4, true, XaiverDancerAction.NextDanceStep, dancerReady);
        if (unavailableStep.Gcd != XaiverDancerAction.None || unavailableStep.OffGcd != XaiverDancerAction.None)
            throw new Exception("DNC substituted a different action for an unavailable dance step.");

        bardReady.UnionWith([XaiverBardAction.IronJaws, XaiverBardAction.PoisonBite, XaiverBardAction.MagesBallad]);
        var refresh = new XaiverBardMaintenance(2, 25, true, 2, XaiverBardAction.MagesBallad);
        if (XaiverRangedRotation.EvaluateBard(true, true, false, true, true,
                false, 60, 2, false, bardReady, refresh) !=
            new XaiverRangedPlan<XaiverBardAction>(XaiverBardAction.IronJaws, XaiverBardAction.PitchPerfect))
            throw new Exception("BRD did not refresh both active DoTs or spend Repertoire before song expiry.");

        if (XaiverRangedRotation.EvaluateBard(true, true, false, true, true,
                false, 60, 0, false, bardReady, refresh with { OwnPoisonSeconds = 0, SongRemainingSeconds = 0 }) !=
            new XaiverRangedPlan<XaiverBardAction>(XaiverBardAction.PoisonBite, XaiverBardAction.MagesBallad))
            throw new Exception("BRD did not reapply the missing DoT or select the next ready song.");

        if (XaiverRangedRotation.EvaluateBard(true, true, false, true, true,
                false, 60, 4, false, bardReady, refresh with { OwnWindSeconds = null, SongRemainingSeconds = null }) !=
            new XaiverRangedPlan<XaiverBardAction>(XaiverBardAction.SingleProc, XaiverBardAction.None))
            throw new Exception("BRD guessed a missing observation or mishandled Army's Paeon Repertoire.");

        dancerReady.Remove(XaiverDancerAction.DanceOfTheDawn);
        dancerReady.UnionWith([XaiverDancerAction.Tillana, XaiverDancerAction.StarfallDance,
            XaiverDancerAction.LastDance, XaiverDancerAction.FinishingMove, XaiverDancerAction.StandardStep]);
        foreach (var (esprit, action) in new[]
        {
            (50, XaiverDancerAction.Tillana),
            (51, XaiverDancerAction.SaberDance)
        })
        {
            if (XaiverRangedRotation.EvaluateDancer(true, true, false, true, true,
                    false, esprit, 0, false, XaiverDancerAction.None, dancerReady).Gcd != action)
                throw new Exception("DNC mishandled Tillana's Esprit gain at the overcap boundary.");
        }

        var awaitingDevilment = new XaiverDancerTiming(DevilmentExpected: true);
        var afterDevilment = awaitingDevilment with { DevilmentExpected = false };
        foreach (var (timing, expected) in new[]
        {
            (awaitingDevilment, XaiverDancerAction.StarfallDance),
            (afterDevilment, XaiverDancerAction.Tillana)
        })
        {
            if (XaiverRangedRotation.EvaluateDancer(true, true, false, true, false,
                    true, 20, 0, false, XaiverDancerAction.None, dancerReady, timing: timing).Gcd != expected)
                throw new Exception("DNC did not hold Tillana for expected Devilment and release it after.");
        }
        var urgent = afterDevilment with { ProcSeconds = new Dictionary<XaiverDancerAction, double>
        {
            [XaiverDancerAction.LastDance] = 2.2,
            [XaiverDancerAction.StarfallDance] = 10,
        } };
        if (XaiverRangedRotation.EvaluateDancer(true, true, false, true, false,
                true, 80, 0, false, XaiverDancerAction.None, dancerReady, timing: urgent).Gcd != XaiverDancerAction.LastDance)
            throw new Exception("DNC let an expiring usable proc lose to generic Esprit spending.");
        var tillanaOnly = new HashSet<XaiverDancerAction>
            { XaiverDancerAction.Tillana, XaiverDancerAction.SingleCombo };
        var expiringTillana = new XaiverDancerTiming(ProcSeconds: new Dictionary<XaiverDancerAction, double>
            { [XaiverDancerAction.Tillana] = 0.8 });
        XaiverDancerAction WithEsprit(XaiverDancerTiming? timing) =>
            XaiverRangedRotation.EvaluateDancer(true, true, false, true, false, false, 80, 0, false,
                XaiverDancerAction.None, tillanaOnly, timing: timing).Gcd;
        if (WithEsprit(expiringTillana) != XaiverDancerAction.Tillana)
            throw new Exception("DNC lost a confirmed expiring Tillana with neither Esprit spender ready.");
        if (WithEsprit(null) != XaiverDancerAction.SingleCombo ||
            WithEsprit(expiringTillana with { DevilmentExpected = true }) != XaiverDancerAction.SingleCombo)
            throw new Exception("DNC must preserve normal Esprit timing and the intentional Devilment hold.");
        tillanaOnly.Add(XaiverDancerAction.SaberDance);
        if (WithEsprit(expiringTillana) != XaiverDancerAction.SaberDance)
            throw new Exception("DNC should still spend Esprit first when Saber Dance is available.");
        tillanaOnly.Add(XaiverDancerAction.DanceOfTheDawn);
        if (WithEsprit(expiringTillana) != XaiverDancerAction.DanceOfTheDawn)
            throw new Exception("DNC should still spend Esprit first when Dance of the Dawn is available.");
        // The live skill panel can explicitly enable exactly Flourish while the 60s
        // master remains disabled. The migrated NoFlourish flag stays unchanged
        // intentionally because it is a separately saved preference for master-on mode.
        var standalone = new Dictionary<uint,HashSet<uint>>();
        XaiverSixtySecondBurst.SetStandalone(standalone, 38, [16013], true);
        foreach (uint level in new uint[] {71,72,100})
        foreach (bool master in new[]{false,true})
        foreach (bool timelineMaster in new[]{false,true})
        foreach (bool noFlourish in new[]{false,true})
        foreach (bool nativeReady in new[]{false,true})
        foreach (bool weave in new[]{false,true})
        foreach (bool overwrite in new[]{false,true})
        foreach (bool techApproaching in new[]{false,true})
        foreach (bool devilmentExpected in new[]{false,true})
        {
            var member = !master && XaiverSixtySecondBurst.MemberGate(38,level,16013,master,timelineMaster,standalone) &&
                XaiverSixtySecondBurst.Contains(38,level,16013);
            var candidate = level >= 72 && nativeReady && (master || member) && (!noFlourish || member);
            var available = candidate ? new HashSet<XaiverDancerAction>{XaiverDancerAction.Flourish} : new();
            var timing = new XaiverDancerTiming(DevilmentExpected:devilmentExpected,FlourishWouldOverwrite:overwrite,
                TechnicalStepApproaching:techApproaching,FlourishStandaloneAllowed:member);
            var result = XaiverRangedRotation.EvaluateDancer(true,true,false,false,weave,false,0,0,false,
                XaiverDancerAction.None,available,timing:timing,
                quick:noFlourish?XaiverDancerQuickOption.NoFlourish:XaiverDancerQuickOption.None);
            var expected = candidate && weave && !overwrite && !techApproaching && !devilmentExpected
                ? XaiverDancerAction.Flourish : XaiverDancerAction.None;
            if (result.OffGcd != expected)
                throw new Exception($"DNC 60s standalone not honored at {level} {master} {timelineMaster} {noFlourish} {nativeReady} {weave} {overwrite} {techApproaching} {devilmentExpected}: {result.OffGcd} expected {expected}");
        }
        Console.WriteLine("PASS: 768 DNC 60-second standalone permission/level/native readiness/weave/overwrite tests.");
        var flourishOnly = new HashSet<XaiverDancerAction> { XaiverDancerAction.Flourish };
        if (XaiverRangedRotation.EvaluateDancer(true, true, false, false, true,
                true, 0, 0, false, XaiverDancerAction.None, flourishOnly,
                timing: new(FlourishWouldOverwrite: true)).OffGcd != XaiverDancerAction.None ||
            XaiverRangedRotation.EvaluateDancer(true, true, false, false, true,
                true, 0, 0, false, XaiverDancerAction.None, flourishOnly,
                timing: new()).OffGcd != XaiverDancerAction.Flourish)
            throw new Exception("DNC either overwrote a Flourish proc or never released Flourish.");

        // Hawk's Eye is positively observed and the learned spender is switched on
        // for the legal current lane, but the native readiness snapshot is transiently
        // unavailable during a weave. This must not permit Barrage to overwrite it.
        foreach (bool area in new[]{false,true})
        foreach (bool observedLegalHawk in new[]{false,true})
        foreach (bool nativeProcReady in new[]{false,true})
        foreach (bool barrageReadyNow in new[]{false,true})
        foreach (bool clearHawk in new[]{false,true})
        foreach (bool weave in new[]{false,true})
        foreach (bool inCombat in new[]{false,true})
        foreach (bool target in new[]{false,true})
        {
            var proc=area?XaiverBardAction.AreaProc:XaiverBardAction.SingleProc;
            var candidates=new HashSet<XaiverBardAction>{XaiverBardAction.Sidewinder};
            if(nativeProcReady)candidates.Add(proc);
            if(barrageReadyNow)candidates.Add(XaiverBardAction.Barrage);
            var result=XaiverRangedRotation.EvaluateBard(inCombat,target,area,false,weave,false,0,0,false,
                candidates,new XaiverBardMaintenance(ClearHawksEye:clearHawk,ObservedHawksEyeCanSpend:observedLegalHawk));
            var expected=!inCombat||!target||!weave?XaiverBardAction.None:
                barrageReadyNow&&!observedLegalHawk&&!nativeProcReady?XaiverBardAction.Barrage:XaiverBardAction.Sidewinder;
            if(result.OffGcd!=expected)
                throw new Exception("BRD observed legal Hawk proc was overwritten by Barrage or unrelated weave held: "+result.OffGcd+" expected "+expected);
        }
        // Follow through observed ordinary proc -> native absence of that proc ->
        // new Barrage -> real proc. Do not clear a proc on a mere planned GCD.
        foreach(bool area in new[]{false,true})
        {
            var proc=area?XaiverBardAction.AreaProc:XaiverBardAction.SingleProc;
            var candidates=new HashSet<XaiverBardAction>{proc,XaiverBardAction.Barrage,
                XaiverBardAction.Sidewinder,XaiverBardAction.WindBite,XaiverBardAction.PoisonBite};
            var observed=new XaiverBardMaintenance(OwnPoisonSeconds:0,OwnWindSeconds:0,TargetWillLiveForDots:true,
                ObservedHawksEyeCanSpend:true);
            var spend=XaiverRangedRotation.EvaluateBard(true,true,area,true,false,false,0,0,false,candidates,observed);
            if(spend.Gcd!=proc) throw new Exception("BRD must clear legal existing proc before starting Barrage.");
            candidates.Remove(proc);
            var pending=XaiverRangedRotation.EvaluateBard(true,true,area,false,true,false,0,0,false,candidates,observed);
            if(pending.OffGcd==XaiverBardAction.Barrage)throw new Exception("BRD consumed Hawk status before an observed effect.");
            var cleared=XaiverRangedRotation.EvaluateBard(true,true,area,false,true,false,0,0,false,candidates,
                observed with {ObservedHawksEyeCanSpend=false});
            if(cleared.OffGcd!=XaiverBardAction.Barrage)throw new Exception("BRD failed to release Barrage after observed proc gone.");
            candidates.Remove(XaiverBardAction.Barrage);candidates.Add(proc);
            var generated=XaiverRangedRotation.EvaluateBard(true,true,area,true,false,false,0,0,false,candidates,
                new XaiverBardMaintenance(SyncedBarrageActive:true));
            if(generated.Gcd!=proc)throw new Exception("BRD committed Barrage proc not consumed.");
        }
        Console.WriteLine("PASS: 256 BRD observed Hawk/Barrage ST/AoE/proc/native/weave/ownership cases and 8 sequential decisions.");

        var hawkPlan = new XaiverBardMaintenance(ClearHawksEye: true);
        var barrageReady = new HashSet<XaiverBardAction>
            { XaiverBardAction.Barrage, XaiverBardAction.SingleProc, XaiverBardAction.Sidewinder };
        XaiverBardAction BardHawkWeave(bool area, XaiverBardMaintenance? state) =>
            XaiverRangedRotation.EvaluateBard(true, true, area, false, true, false,
                0, 0, false, barrageReady, state).OffGcd;
        if (BardHawkWeave(false, hawkPlan) != XaiverBardAction.Sidewinder ||
            BardHawkWeave(true, hawkPlan) != XaiverBardAction.Sidewinder ||
            BardHawkWeave(false, null) != XaiverBardAction.Sidewinder)
            throw new Exception("BRD must preserve a ready Hawk proc before Barrage even with clear-Hawk disabled.");
        barrageReady.Remove(XaiverBardAction.SingleProc);
        if (BardHawkWeave(false, hawkPlan) != XaiverBardAction.Barrage)
            throw new Exception("BRD should not hold Barrage for a Hawk proc with no legal spender.");
        if (BardHawkWeave(false, hawkPlan with { ClearHawksEye = false, HawkSpenderAfterRecast = true }) != XaiverBardAction.Sidewinder)
            throw new Exception("BRD ignored a spender blocked only until the shared recast ends.");
        barrageReady.Add(XaiverBardAction.AreaProc);
        if (BardHawkWeave(true, hawkPlan) != XaiverBardAction.Sidewinder ||
            BardHawkWeave(false, hawkPlan) != XaiverBardAction.Barrage)
            throw new Exception("BRD must check spender availability in the active damage lane.");

        var songState = new XaiverBardMaintenance(SongRemainingSeconds: 10);
        var orderedBurst = new[] { XaiverBardAction.BattleVoice, XaiverBardAction.RadiantFinale,
            XaiverBardAction.RagingStrikes, XaiverBardAction.Barrage };
        var overlappingBardWeaves = new HashSet<XaiverBardAction>(orderedBurst)
            { XaiverBardAction.PitchPerfect, XaiverBardAction.SingleCharge };
        XaiverBardAction ChooseBardWeave(XaiverBardMaintenance state, bool canWeave = true, int repertoire = 2) =>
            XaiverRangedRotation.EvaluateBard(true, true, false, false, canWeave,
                false, 20, repertoire, true, overlappingBardWeaves, state).OffGcd;
        if (ChooseBardWeave(songState, repertoire: 3) != XaiverBardAction.BattleVoice)
            throw new Exception("Battle Voice must precede even a capped Pitch Perfect.");

        // At successive legal weave slots each ready cooldown must come through even
        // when prior buffs aren't observed and unspent proc/charge candidates are ready.
        foreach (var action in orderedBurst)
        {
            if (ChooseBardWeave(songState, canWeave: false) != XaiverBardAction.None ||
                ChooseBardWeave(songState) != action)
                throw new Exception($"Bard delayed {action} despite a safe slot and native readiness.");
            overlappingBardWeaves.Remove(action);
        }
        overlappingBardWeaves.UnionWith(orderedBurst);
        overlappingBardWeaves.Remove(XaiverBardAction.BattleVoice);
        if (ChooseBardWeave(songState with { SongRemainingSeconds = 1 }) != XaiverBardAction.PitchPerfect)
            throw new Exception("Bard must save an expiring Pitch Perfect stack before a song drops.");
        overlappingBardWeaves.Add(XaiverBardAction.WanderersMinuet);
        if (ChooseBardWeave(songState with { NextSong = XaiverBardAction.WanderersMinuet }) != XaiverBardAction.WanderersMinuet)
            throw new Exception("Bard ignored the scheduled Minuet switch at the burst boundary.");

        var bardWeaveChoices = new HashSet<XaiverBardAction>
        {
            XaiverBardAction.EmpyrealArrow, XaiverBardAction.Sidewinder, XaiverBardAction.PitchPerfect,
            XaiverBardAction.AreaCharge, XaiverBardAction.SingleCharge,
        };
        foreach (var (capped, repertoire) in new[] { (false, 0), (true, 0), (false, 3) })
        {
            if (XaiverRangedRotation.EvaluateBard(true, true, true, false, true, true, 40, repertoire,
                    capped, bardWeaveChoices).OffGcd != (repertoire == 3
                        ? XaiverBardAction.PitchPerfect : XaiverBardAction.EmpyrealArrow))
                throw new Exception("Bard must protect three stacks, and otherwise keep Empyreal ahead of flexible charges.");
        }
        overlappingBardWeaves.UnionWith(new[] { XaiverBardAction.EmpyrealArrow,
            XaiverBardAction.BattleVoice, XaiverBardAction.MagesBallad, XaiverBardAction.SingleCharge });
        var contest = songState with { NextSong = XaiverBardAction.MagesBallad, SongRemainingSeconds = 1,
            SharedChargeCappingSoon = true };
        if (ChooseBardWeave(contest) != XaiverBardAction.BattleVoice ||
            ChooseBardWeave(contest, repertoire: 3) != XaiverBardAction.BattleVoice ||
            ChooseBardWeave(contest, canWeave: false, repertoire: 3) != XaiverBardAction.None)
            throw new Exception("Battle Voice must precede Pitch Perfect and Empyreal when Minuet is not eligible.");
        overlappingBardWeaves.Remove(XaiverBardAction.BattleVoice);
        if (ChooseBardWeave(contest) != XaiverBardAction.PitchPerfect)
            throw new Exception("Expiring Pitch Perfect must precede Empyreal once Voice is unavailable.");
        overlappingBardWeaves.Remove(XaiverBardAction.EmpyrealArrow);
        if (ChooseBardWeave(contest with { SongRemainingSeconds = 10 }) != XaiverBardAction.PitchPerfect)
            throw new Exception("Pitch Perfect must finish before a custom early Minuet handoff.");

        if (!XaiverBardChargePolicy.ShouldSpendBeforeCap(2, 3, 8) ||
            !XaiverBardChargePolicy.ShouldSpendBeforeCap(1, 2, 7.5f) ||
            !XaiverBardChargePolicy.ShouldSpendBeforeCap(3, 3, null) ||
            XaiverBardChargePolicy.ShouldSpendBeforeCap(2, 3, 8.01f) ||
            XaiverBardChargePolicy.ShouldSpendBeforeCap(1, 3, 7) ||
            XaiverBardChargePolicy.ShouldSpendBeforeCap(0, 3, 0) ||
            XaiverBardChargePolicy.ShouldSpendBeforeCap(2, 3, float.NaN) ||
            XaiverBardChargePolicy.ShouldSpendBeforeCap(2, 3, null))
            throw new Exception("Bard must use the exact eight-second horizon only for the last available charge space.");
        bardWeaveChoices.Remove(XaiverBardAction.EmpyrealArrow);
        var imminentCap = new XaiverBardMaintenance(SharedChargeCappingSoon: true);
        if (XaiverRangedRotation.EvaluateBard(true, true, true, false, true, false, 40, 0, false,
                bardWeaveChoices, imminentCap).OffGcd != XaiverBardAction.AreaCharge ||
            XaiverRangedRotation.EvaluateBard(true, true, false, false, true, false, 40, 0, false,
                bardWeaveChoices, imminentCap).OffGcd != XaiverBardAction.SingleCharge ||
            XaiverRangedRotation.EvaluateBard(true, true, true, false, true, false, 40, 0, false,
                bardWeaveChoices).OffGcd != XaiverBardAction.Sidewinder)
            throw new Exception("Bard early overcap must choose the enabled single/AoE spender before routine damage.");
        bardWeaveChoices.Remove(XaiverBardAction.AreaCharge);
        bardWeaveChoices.Remove(XaiverBardAction.SingleCharge);
        if (XaiverRangedRotation.EvaluateBard(true, true, true, false, true, true, 40, 0, true,
                bardWeaveChoices).OffGcd != XaiverBardAction.Sidewinder ||
            XaiverRangedRotation.EvaluateBard(true, true, true, false, false, true, 40, 0, true,
                bardWeaveChoices).OffGcd != XaiverBardAction.None)
            throw new Exception("Bard must fall back when capped charge and Empyreal are unavailable, never bypassing weave.");

        var preTech = new HashSet<XaiverDancerAction>
        {
            XaiverDancerAction.StandardStep, XaiverDancerAction.SingleCombo, XaiverDancerAction.Flourish
        };
        var preparingTech = new XaiverDancerTiming(TechnicalStepApproaching: true);
        if (XaiverRangedRotation.EvaluateDancer(true, true, false, true, false, false, 0, 0,
                false, XaiverDancerAction.None, preTech, allowTechnicalStep: true, timing: preparingTech).Gcd != XaiverDancerAction.SingleCombo ||
            XaiverRangedRotation.EvaluateDancer(true, true, false, false, true, false, 0, 0,
                false, XaiverDancerAction.None, preTech, allowTechnicalStep: true, timing: preparingTech).OffGcd != XaiverDancerAction.None)
            throw new Exception("Dancer should continue its GCD without spending Standard or Flourish just before Technical.");
        if (XaiverRangedRotation.EvaluateDancer(true, true, false, true, false, false, 0, 0,
                false, XaiverDancerAction.None, preTech, allowTechnicalStep: true).Gcd != XaiverDancerAction.StandardStep ||
            XaiverRangedRotation.EvaluateDancer(true, true, false, false, true, true, 0, 0,
                false, XaiverDancerAction.None, preTech, allowTechnicalStep: true).OffGcd != XaiverDancerAction.Flourish)
            throw new Exception("Dancer delayed Standard or Flourish without a confirmed near Technical Step.");
        preTech.Add(XaiverDancerAction.TechnicalStep);
        if (XaiverRangedRotation.EvaluateDancer(true, true, false, true, false, false, 0, 0,
                false, XaiverDancerAction.None, preTech, allowTechnicalStep: true, timing: preparingTech).Gcd != XaiverDancerAction.TechnicalStep)
            throw new Exception("Dancer preparation must not block the Technical Step itself.");

        var missingStandard = preparingTech with { StandardFinishMissingBeforeBurst = true };
        XaiverDancerAction DancerSetup(XaiverDancerTiming timing, bool inCombat = true) =>
            XaiverRangedRotation.EvaluateDancer(inCombat, true, false, true, false,
                false, 0, 0, false, XaiverDancerAction.None, preTech, allowTechnicalStep: true, timing: timing).Gcd;
        if (DancerSetup(missingStandard) != XaiverDancerAction.StandardStep ||
            DancerSetup(missingStandard, inCombat: false) != XaiverDancerAction.None)
            throw new Exception("Dancer should restore missing Standard before Technical only during combat.");
        preTech.Add(XaiverDancerAction.FinishingMove);
        if (DancerSetup(missingStandard) != XaiverDancerAction.FinishingMove ||
            DancerSetup(preparingTech) != XaiverDancerAction.TechnicalStep)
            throw new Exception("Dancer must use ready Finishing Move for quick recovery, not delay an already buffed burst.");
        preTech.Remove(XaiverDancerAction.FinishingMove);
        preTech.Remove(XaiverDancerAction.StandardStep);
        if (DancerSetup(missingStandard) != XaiverDancerAction.TechnicalStep)
            throw new Exception("Dancer must not hold a legal Technical when there is no available Standard setup.");

        var midcycleReady = new HashSet<XaiverBardAction> { XaiverBardAction.ApexArrow, XaiverBardAction.SingleFiller };
        var midcycle = new XaiverBardMaintenance(MidcycleApexWindow: true);
        XaiverBardAction MidcycleGcd(int gauge, bool area, XaiverBardMaintenance? state) =>
            XaiverRangedRotation.EvaluateBard(true, true, area, true, false, false,
                gauge, 0, false, midcycleReady, state).Gcd;
        if (MidcycleGcd(80, false, midcycle) != XaiverBardAction.ApexArrow ||
            MidcycleGcd(80, true, midcycle) != XaiverBardAction.ApexArrow ||
            MidcycleGcd(79, false, midcycle) != XaiverBardAction.SingleFiller ||
            MidcycleGcd(80, false, null) != XaiverBardAction.SingleFiller)
            throw new Exception("Mid-cycle Apex must use the 80 threshold and keep the normal outside-window reserve.");

        var fanReady = new HashSet<XaiverDancerAction> { XaiverDancerAction.FanDance, XaiverDancerAction.FanDanceII };
        var lowLevel = new XaiverDancerTiming(DevilmentUnavailableAtLevel: true);
        XaiverDancerAction FanWeave(bool area, bool canWeave, int feathers, XaiverDancerTiming? state) =>
            XaiverRangedRotation.EvaluateDancer(true, true, area, false, canWeave, false,
                0, feathers, false, XaiverDancerAction.None, fanReady, timing: state).OffGcd;
        if (FanWeave(false, true, 1, lowLevel) != XaiverDancerAction.FanDance ||
            FanWeave(true, true, 1, lowLevel) != XaiverDancerAction.FanDanceII ||
            FanWeave(false, true, 1, null) != XaiverDancerAction.None ||
            FanWeave(false, true, 0, lowLevel) != XaiverDancerAction.None ||
            FanWeave(false, false, 1, lowLevel) != XaiverDancerAction.None)
            throw new Exception("Synced Dancer uses owned Feathers without waiting for locked Devilment; normal weave safety remains.");

        var bothDotsAndProcs = new HashSet<XaiverBardAction>
        {
            XaiverBardAction.IronJaws, XaiverBardAction.ResonantArrow, XaiverBardAction.RadiantEncore,
        };
        var droppingDot = new XaiverBardMaintenance(OwnPoisonSeconds: 1.8, OwnWindSeconds: 24,
            TargetWillLiveForDots: true, ResonantSeconds: 9, EncoreSeconds: 12, GcdSeconds: 2.5);
        XaiverBardAction ChooseRefresh(XaiverBardMaintenance state, bool area = false) =>
            XaiverRangedRotation.EvaluateBard(true, true, area, true, false, false,
                55, 0, false, bothDotsAndProcs, state).Gcd;
        if (ChooseRefresh(droppingDot) != XaiverBardAction.IronJaws ||
            ChooseRefresh(droppingDot with { ResonantSeconds = 1.0 }) != XaiverBardAction.ResonantArrow ||
            ChooseRefresh(droppingDot with { EncoreSeconds = 4.0 }) != XaiverBardAction.ResonantArrow ||
            ChooseRefresh(droppingDot with { EncoreSeconds = null }) != XaiverBardAction.ResonantArrow ||
            ChooseRefresh(droppingDot with { OwnPoisonSeconds = 10 }) != XaiverBardAction.ResonantArrow ||
            ChooseRefresh(droppingDot, area: true) != XaiverBardAction.ResonantArrow)
            throw new Exception("BRD must prevent a proven DoT drop without sacrificing a pending/unknown GCD proc.");

        var procs = droppingDot with { OwnPoisonSeconds = 10, ResonantSeconds = 4, EncoreSeconds = .8 };
        if (ChooseRefresh(procs) != XaiverBardAction.RadiantEncore ||
            ChooseRefresh(procs, area: true) != XaiverBardAction.RadiantEncore ||
            ChooseRefresh(procs with { EncoreSeconds = 2.7 }) != XaiverBardAction.RadiantEncore ||
            ChooseRefresh(procs with { EncoreSeconds = 2.71 }) != XaiverBardAction.ResonantArrow ||
            ChooseRefresh(procs with { ResonantSeconds = .8, EncoreSeconds = 4 }) != XaiverBardAction.ResonantArrow ||
            ChooseRefresh(procs with { ResonantSeconds = .8 }) != XaiverBardAction.ResonantArrow ||
            ChooseRefresh(procs with { ResonantSeconds = null }) != XaiverBardAction.ResonantArrow ||
            ChooseRefresh(procs with { EncoreSeconds = 0 }) != XaiverBardAction.ResonantArrow ||
            ChooseRefresh(procs with { GcdSeconds = null }) != XaiverBardAction.ResonantArrow)
            throw new Exception("BRD must rescue Encore only when Encore expires before the next GCD and Resonant survives.");

        if (FanWeave(false, true, 4, lowLevel with { ThreefoldFanDanceActive = true }) != XaiverDancerAction.None ||
            FanWeave(true, true, 4, lowLevel with { ThreefoldFanDanceActive = true }) != XaiverDancerAction.None ||
            FanWeave(false, true, 4, lowLevel with { ThreefoldFanDanceActive = false }) != XaiverDancerAction.FanDance)
            throw new Exception("DNC must not overwrite an observed Threefold Fan Dance while its follow-up is unavailable.");

        dancerReady.Remove(XaiverDancerAction.Tillana);
        foreach (var followUp in new[] { XaiverDancerAction.StarfallDance, XaiverDancerAction.LastDance, XaiverDancerAction.FinishingMove })
        {
            if (XaiverRangedRotation.EvaluateDancer(true, true, false, true, false,
                    false, 0, 0, false, XaiverDancerAction.None, dancerReady).Gcd != followUp)
                throw new Exception("DNC did not select the ready dance follow-up before Standard Step.");
            dancerReady.Remove(followUp);
        }
        var jawsReady = new HashSet<XaiverBardAction> { XaiverBardAction.IronJaws, XaiverBardAction.SingleFiller };
        var jawsState = new XaiverBardMaintenance(OwnPoisonSeconds: 5, OwnWindSeconds: 32, TargetWillLiveForDots: true);
        XaiverBardAction Jaws(XaiverBardMaintenance state, bool area = false) =>
            XaiverRangedRotation.EvaluateBard(true, true, area, true, false, true,
                0, 0, false, jawsReady, state).Gcd;
        if (Jaws(jawsState) != XaiverBardAction.IronJaws ||
            Jaws(jawsState with { OwnPoisonSeconds = 5.01 }) == XaiverBardAction.IronJaws ||
            Jaws(jawsState with { OwnPoisonSeconds = 32, RefreshDotsInBattleVoice = true }) != XaiverBardAction.IronJaws ||
            Jaws(jawsState with { OwnPoisonSeconds = 32, RefreshDotsInBattleVoice = false }) == XaiverBardAction.IronJaws ||
            Jaws(jawsState with { OwnPoisonSeconds = 0, RefreshDotsInBattleVoice = true }) == XaiverBardAction.IronJaws ||
            Jaws(jawsState with { RefreshDotsInBattleVoice = true }, area: true) == XaiverBardAction.IronJaws)
            throw new Exception("Bard must refresh existing DoTs at five seconds or once in Battle Voice without guessing missing DoTs.");

    }
    private static void CheckSyncedBard()
    {
        var ready = new HashSet<XaiverBardAction>
        {
            XaiverBardAction.SingleFiller, XaiverBardAction.SingleProc,
            XaiverBardAction.AreaProc, XaiverBardAction.BlastArrow, XaiverBardAction.ApexArrow,
            XaiverBardAction.PoisonBite, XaiverBardAction.WindBite
        };
        XaiverBardAction Choose(XaiverBardMaintenance timing, bool area = false, int gauge = 80) =>
            XaiverRangedRotation.EvaluateBard(true, true, area, true, false, false, gauge, 0, false, ready, timing).Gcd;
        if (Choose(new(SyncedBarrageActive: true)) != XaiverBardAction.SingleProc ||
            Choose(new(SyncedBarrageActive: true), area: true) != XaiverBardAction.AreaProc ||
            Choose(new(SyncedBarrageActive: false)) != XaiverBardAction.BlastArrow)
            throw new Exception("A real synced Barrage proc wins before flexible follow-up GCDs, without changing the 100-level route.");
        ready.Remove(XaiverBardAction.BlastArrow);
        ready.Remove(XaiverBardAction.SingleProc);
        ready.Remove(XaiverBardAction.AreaProc);
        if (Choose(new(SyncedApexWithoutBlast: true)) != XaiverBardAction.ApexArrow ||
            Choose(new(SyncedApexWithoutBlast: true), gauge: 79) != XaiverBardAction.SingleFiller ||
            Choose(new(SyncedApexWithoutBlast: true, PoolApexForBattleVoice: true)) != XaiverBardAction.SingleFiller ||
            Choose(new(SyncedApexWithoutBlast: false)) != XaiverBardAction.SingleFiller)
            throw new Exception("Level 80-85 Apex fallback must be bounded and preserve the confirmed Voice reserve.");
        if (Choose(new(.2, 2.8, true), gauge: 0) != XaiverBardAction.PoisonBite ||
            Choose(new(2.8, .2, true), gauge: 0) != XaiverBardAction.WindBite ||
            Choose(new(0, 0, true), gauge: 0) != XaiverBardAction.WindBite)
            throw new Exception("Individual synced bite refresh preserves the most urgent existing DoT and missing-DoT order.");
        ready.Add(XaiverBardAction.IronJaws);
        if (Choose(new(.2, 2.8, true), gauge: 0) != XaiverBardAction.IronJaws)
            throw new Exception("An available Iron Jaws is still preferred over individual refreshes.");
    }

    private static void CheckExpiryHandoffs()
    {
        XaiverBardAction Bard(double songSeconds, int stacks, bool weave = true, bool lastSlot = true) =>
            XaiverRangedRotation.EvaluateBard(true, true, false, false, weave, false, 0, stacks, false,
                new HashSet<XaiverBardAction> { XaiverBardAction.BattleVoice, XaiverBardAction.PitchPerfect },
                new XaiverBardMaintenance(SongRemainingSeconds: songSeconds, LastPitchWeaveBeforeSongEnds: lastSlot)).OffGcd;
        if (Bard(1.0, 1) != XaiverBardAction.PitchPerfect ||
            Bard(1.6, 1) != XaiverBardAction.BattleVoice ||
            Bard(1.0, 1, lastSlot: false) != XaiverBardAction.BattleVoice ||
            Bard(1.0, 0) != XaiverBardAction.BattleVoice || Bard(1.0, 3, false) != XaiverBardAction.None)
            throw new InvalidOperationException("Bard must rescue expiring Pitch without broadly moving Battle Voice.");

        XaiverDancerAction Dancer(bool area, XaiverDancerAction combo, XaiverDancerQuickOption quick,
            params XaiverDancerAction[] ready) =>
            XaiverRangedRotation.EvaluateDancer(true, true, area, true, false, false, 0, 0, false,
                XaiverDancerAction.None, ready.ToHashSet(), allowTechnicalStep: true,
                timing: new(ExpiringCombo: combo), quick: quick).Gcd;
        var standard = XaiverDancerAction.StandardStep;
        var single = XaiverDancerAction.SingleCombo;
        var areaCombo = XaiverDancerAction.AreaCombo;
        var no = XaiverDancerQuickOption.None;
        if (Dancer(false, single, no, standard, single) != single ||
            Dancer(true, areaCombo, no, standard, areaCombo) != areaCombo ||
            Dancer(true, single, no, standard, single) != standard ||
            Dancer(false, single, no, standard) != standard ||
            Dancer(false, single, XaiverDancerQuickOption.ForceStandard, standard, single) != standard ||
            Dancer(false, single, no, standard, single, XaiverDancerAction.TechnicalStep) != XaiverDancerAction.TechnicalStep)
            throw new InvalidOperationException("Dancer must rescue only playable expiring combos without overriding intentional dances.");
    }

}
