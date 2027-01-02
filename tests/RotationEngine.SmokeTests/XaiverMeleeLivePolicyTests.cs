using XaiverRotation.Engine;

namespace XaiverRotation.SmokeTests;

internal static class XaiverMeleeLivePolicyTests
{
    internal static void Run()
    {
        var savedMovement = new XaiverAiMovementControl(XaiverAiMovementMode.Full);
        if (savedMovement.Active != XaiverAiMovementMode.Off ||
            savedMovement.Preferred != XaiverAiMovementMode.Full ||
            savedMovement.Select(XaiverAiMovementMode.Full, fullSupported: false) ||
            savedMovement.Effective(true, true) != XaiverAiMovementMode.Off)
            throw new Exception("Saved, unsupported or unconfirmed Full must not arm movement.");
        var rightClick = new XaiverAiMovementControl();
        if (!rightClick.SetPreferenceWhileOff(XaiverAiMovementMode.Full, fullSupported: true) ||
            rightClick.Active != XaiverAiMovementMode.Off ||
            rightClick.Preferred != XaiverAiMovementMode.Full ||
            rightClick.SetPreferenceWhileOff(XaiverAiMovementMode.Full, fullSupported: false) ||
            !rightClick.Select(rightClick.Preferred, fullSupported: true) ||
            rightClick.SetPreferenceWhileOff(XaiverAiMovementMode.PositionalOnly, fullSupported: true))
            throw new Exception("Right click preference must not arm or change an active movement session.");
        var movement = new XaiverAiMovementControl();
        if (movement.Preferred != XaiverAiMovementMode.PositionalOnly ||
            !movement.Select(XaiverAiMovementMode.PositionalOnly, fullSupported: false) ||
            movement.Effective(true, false) != XaiverAiMovementMode.PositionalOnly ||
            movement.Effective(false, true) != XaiverAiMovementMode.Off ||
            !movement.Select(XaiverAiMovementMode.Off, fullSupported: false) ||
            movement.Active != XaiverAiMovementMode.Off)
            throw new Exception("Explicit positional selection can be suspended or turned off without forgetting the preference.");
        if (!savedMovement.Select(XaiverAiMovementMode.Full, fullSupported: true) ||
            savedMovement.Effective(true, false) != XaiverAiMovementMode.Off ||
            savedMovement.Effective(true, true) != XaiverAiMovementMode.Full ||
            !savedMovement.Select(XaiverAiMovementMode.Off, fullSupported: true) ||
            savedMovement.Preferred != XaiverAiMovementMode.Full ||
            XaiverAiMovementControl.OwnsFullSession(null, 7) ||
            XaiverAiMovementControl.OwnsFullSession(0, 0) ||
            XaiverAiMovementControl.OwnsFullSession(7, null) ||
            XaiverAiMovementControl.OwnsFullSession(7, 8) ||
            !XaiverAiMovementControl.OwnsFullSession(7, 7))
            throw new Exception("Full requires explicit opt-in, capability and the exact native ownership receipt.");
        foreach (var released in new[] { false, true })
        foreach (var modePending in new[] { false, true })
        foreach (var guardPending in new[] { false, true })
        foreach (var priorityPending in new[] { false, true })
            if (XaiverAiMovementControl.PositionalCleanupComplete(released, modePending, guardPending, priorityPending) !=
                (released && !modePending && !guardPending && !priorityPending))
                throw new Exception("A pending positional ownership flag must block a new full lease.");
        string? actual = "True";
        var writes = 0;
        if (XaiverAiMovementControl.RestoreOwnedBoolean(() => actual, _ => { writes++; return true; }, "True", "False") || writes != 1)
            throw new Exception("Provider write acknowledgement without readback must retain ownership.");
        if (!XaiverAiMovementControl.RestoreOwnedBoolean(() => actual, value => { actual = value; return true; }, "True", "False") || actual != "False")
            throw new Exception("Readback-confirmed boolean restoration must complete.");
        actual = null;
        if (XaiverAiMovementControl.RestoreOwnedBoolean(() => actual, _ => throw new Exception("Unknown read must not write"), "True", "False"))
            throw new Exception("Unknown provider value treated as restored.");
        actual = "False";
        if (!XaiverAiMovementControl.RestoreOwnedBoolean(() => actual, _ => throw new Exception("Already restored must not write"), "True", "False"))
            throw new Exception("Already restored field not accepted.");
        if (!XaiverAiMovementControl.ShouldRestore("PositionalOnly", "PositionalOnly", "Full") ||
            XaiverAiMovementControl.ShouldRestore("Full", "PositionalOnly", "Full") ||
            XaiverAiMovementControl.ShouldRestore("External", "PositionalOnly", "Full") ||
            XaiverAiMovementControl.ShouldRestore(null, "PositionalOnly", "Full"))
            throw new Exception("Restore only our own surviving BMR mode lease, not unrelated preferences.");

        const XaiverMonkBeastForm opo = XaiverMonkBeastForm.Opo;
        const XaiverMonkBeastForm raptor = XaiverMonkBeastForm.Raptor;
        const XaiverMonkBeastForm coeurl = XaiverMonkBeastForm.Coeurl;
        const XaiverMonkBeastForm none = XaiverMonkBeastForm.None;
        bool Solar(bool forceSolar, bool forceLunar, bool solarOpen, bool lunarOpen,
            XaiverMonkBeastForm first, XaiverMonkBeastForm second) =>
            XaiverMonkLivePolicy.ChooseSolarBalance(forceSolar, forceLunar, solarOpen, lunarOpen, first, second);
        if (XaiverMonkLivePolicy.BalanceCandidates(Solar(false, false, false, false, opo, raptor),
                opo, opo | raptor) != coeurl ||
            Solar(false, false, false, false, opo, opo) ||
            Solar(false, false, false, false, opo, none) ||
            Solar(false, false, false, false, opo | coeurl, raptor) ||
            Solar(false, false, true, false, opo, raptor) ||
            Solar(false, true, false, false, opo, raptor) ||
            !Solar(true, false, true, false, opo, raptor) ||
            !Solar(false, false, false, true, opo, none))
            throw new Exception("Monk default Balance must recover the third distinct form without overriding observed Nadi or explicit preferences.");

        if (!XaiverReaperPolicy.WhorlCoversSelected(5f, true) ||
            XaiverReaperPolicy.WhorlCoversSelected(5.01f, true) ||
            XaiverReaperPolicy.WhorlCoversSelected(4f, false) ||
            XaiverReaperPolicy.WhorlCoversSelected(float.NaN, true))
            throw new Exception("Reaper Whorl must cover the selected center and meet the pack threshold.");

        XaiverAoeEnemy[] ninjaPack =
        [
            new(1, new(4, 0)), new(2, new(-4, 0)), new(3, new(0, 4)),
        ];
        var ninjaPlayer = System.Numerics.Vector2.Zero;
        var ninjaAim = ninjaPack[0].Center;
        if (!XaiverOffensiveAoePolicy.Allows(2254, ninjaPlayer, ninjaAim, ninjaPack) ||
            XaiverOffensiveAoePolicy.Allows(7401, ninjaPlayer, ninjaAim, ninjaPack) ||
            XaiverOffensiveAoePolicy.Allows(36959, ninjaPlayer, ninjaAim, ninjaPack))
            throw new Exception("NIN self-centered combo eligibility does not prove the target-centered Ninki splash.");
        ninjaPack[1] = new(2, new(1, 0));
        if (!XaiverOffensiveAoePolicy.Allows(7401, ninjaPlayer, ninjaAim, ninjaPack) ||
            !XaiverOffensiveAoePolicy.Allows(36959, ninjaPlayer, ninjaAim, ninjaPack))
            throw new Exception("NIN Ninki splash still qualifies when all three centers are in range.");

        if (!XaiverMeleeUptime.MayUseMonkReply(1, 20, wind: false) ||
            !XaiverMeleeUptime.MayUseMonkReply(1, 10, wind: true) ||
            XaiverMeleeUptime.MayUseMonkReply(1, 10.1f, wind: true) ||
            XaiverMeleeUptime.MayUseMonkReply(0, 5, wind: false))
            throw new Exception("MNK ranged replies need their actual Rumination, and Wind has a shorter range.");
        if (!XaiverDragoonPolicy.MayUseLifeSurge("Doom Spike", 40, false) ||
            !XaiverDragoonPolicy.MayUseLifeSurge("Doom Spike", 61, false) ||
            !XaiverDragoonPolicy.MayUseLifeSurge("Sonic Thrust", 62, false) ||
            !XaiverDragoonPolicy.MayUseLifeSurge("Sonic Thrust", 71, false) ||
            !XaiverDragoonPolicy.MayUseLifeSurge("Coerthan Torment", 72, false) ||
            !XaiverDragoonPolicy.MayUseLifeSurge("Full Thrust", 50, false) ||
            XaiverDragoonPolicy.MayUseLifeSurge("Doom Spike", 39, false) ||
            XaiverDragoonPolicy.MayUseLifeSurge("Doom Spike", 62, false) ||
            XaiverDragoonPolicy.MayUseLifeSurge("Sonic Thrust", 72, false) ||
            XaiverDragoonPolicy.MayUseLifeSurge("Sonic Thrust", 70, true) ||
            XaiverDragoonPolicy.MayUseLifeSurge(null, 70, false))
            throw new Exception("Dragoon Life Surge did not follow the strongest available synced AoE combo step.");

        if (!XaiverDragoonPolicy.MayUseRangedProc("Starcross", 1, 20, true) ||
            !XaiverDragoonPolicy.MayUseRangedProc("Nastrond", 1, 15, true) ||
            XaiverDragoonPolicy.MayUseRangedProc("Nastrond", 1, 15.1f, true) ||
            XaiverDragoonPolicy.MayUseRangedProc("Rise of the Dragon", 0, 10, true) ||
            XaiverDragoonPolicy.MayUseRangedProc("Mirage Dive", 1, 10, false) ||
            XaiverDragoonPolicy.MayUseRangedProc("Stardiver", 1, 10, true) ||
            XaiverDragoonPolicy.MayUseRangedProc("Dragonfire Dive", 1, 10, true))
            throw new Exception("DRG may consume observed ranged procs, never auto-gap close or acquire an unengaged enemy.");
        if (XaiverDragoonPolicy.MayUseJump(true, .1f, false, 2, null, null, null) ||
            XaiverDragoonPolicy.MayUseJump(true, float.NaN, false, 2, null, null, null) ||
            !XaiverDragoonPolicy.MayUseJump(false, .1f, false, 2, null, null, null) ||
            !XaiverDragoonPolicy.MayUseJump(true, 0, false, 1, .5f, .5f, .5f) ||
            XaiverDragoonPolicy.MayUseJump(true, 0, true, 1, 1.5f, null, null) ||
            !XaiverDragoonPolicy.MayUseJump(true, 0, true, 1, 1.8f, null, null) ||
            XaiverDragoonPolicy.MayUseJump(true, 0, true, 2.5f, null, 2.9f, null) ||
            !XaiverDragoonPolicy.MayUseJump(true, 0, true, 2.5f, null, 3.1f, null) ||
            XaiverDragoonPolicy.MayUseJump(true, 0, true, 0, null, null, 1.1f) ||
            !XaiverDragoonPolicy.MayUseJump(true, 0, true, 0, null, null, 1.3f))
            throw new Exception("DRG Jump preserves an observed Mirage Dive and optionally aligns only within a bounded native cooldown window.");
        var dragoonDefaults = XaiverMeleeQuickPolicy.Default(22);
        if (!dragoonDefaults.Has(XaiverMeleeQuickOption.Dragonfire) ||
            !dragoonDefaults.Has(XaiverMeleeQuickOption.Stardiver) ||
            dragoonDefaults.Has(XaiverMeleeQuickOption.NoDash) ||
            XaiverMeleeQuickPolicy.Toggle(XaiverMeleeQuickOption.NoDash, XaiverMeleeQuickOption.Stardiver).Has(XaiverMeleeQuickOption.NoDash) ||
            !XaiverDragoonPolicy.CanLeap(false, true, 3.5f, 0, 1.25f, false, 0, "Dragonfire Dive") ||
            XaiverDragoonPolicy.CanLeap(false, true, 3.5f, 0, 1.25f, false, 0, "Stardiver") ||
            !XaiverDragoonPolicy.CanLeap(false, true, 3, 0, 1.55f, false, 0, "Stardiver") ||
            XaiverDragoonPolicy.CanLeap(true, true, 3, 0, 2, false, 0, "Stardiver") ||
            XaiverDragoonPolicy.CanLeap(false, true, 4, 0, 2, false, 0, "Dragonfire Dive"))
            throw new Exception("Dragoon dives should be enabled by default but still respect manual disables, melee range, and individual locks.");

        if (!XaiverNinjaTenChiJin.ShouldYieldToStrike(true, true, true, true, 7, 9, false, false) ||
            !XaiverNinjaTenChiJin.ShouldYieldToStrike(true, true, true, true, 5, 0, true, false) ||
            !XaiverNinjaTenChiJin.ShouldYieldToStrike(true, true, true, false, null, 2, false, false) ||
            XaiverNinjaTenChiJin.ShouldYieldToStrike(true, true, true, true, 7.01f, 12, false, false) ||
            XaiverNinjaTenChiJin.ShouldYieldToStrike(true, true, true, true, 6, 2, false, false) ||
            XaiverNinjaTenChiJin.ShouldYieldToStrike(true, true, true, true, float.NaN, 5, true, false) ||
            XaiverNinjaTenChiJin.ShouldYieldToStrike(true, true, true, true, 0, 5, true, false) ||
            XaiverNinjaTenChiJin.ShouldYieldToStrike(false, true, true, true, 4, 0, true, false) ||
            XaiverNinjaTenChiJin.ShouldYieldToStrike(true, false, true, true, 4, 0, true, false) ||
            XaiverNinjaTenChiJin.ShouldYieldToStrike(true, true, false, true, 4, 0, true, false) ||
            XaiverNinjaTenChiJin.ShouldYieldToStrike(true, true, true, true, 4, 0, true, true))
            throw new Exception("TCJ yields only to a close, reliable and actually preparable single-target strike window.");

        if (!XaiverNinjaTenChiJin.FinishExpiresBeforeNextWeave(2.9f, 2.5f) ||
            XaiverNinjaTenChiJin.FinishExpiresBeforeNextWeave(2.91f, 2.5f) ||
            XaiverNinjaTenChiJin.FinishExpiresBeforeNextWeave(0, 2.5f) ||
            XaiverNinjaTenChiJin.FinishExpiresBeforeNextWeave(float.NaN, 2.5f))
            throw new Exception("NIN prioritizes only a real expiring Tenri proc, not an idle transformed button.");
        if (XaiverMeleeFinisherTargets.ForIaijutsu("Iaijutsu", 3, false) != XaiverMeleeFinisherTarget.None ||
            XaiverMeleeFinisherTargets.ForIaijutsu("Tendo Setsugekka", 3, true) != XaiverMeleeFinisherTarget.Enemy ||
            XaiverMeleeFinisherTargets.ForIaijutsu("Tenka Goken", 2, true) != XaiverMeleeFinisherTarget.Self ||
            XaiverMeleeFinisherTargets.ForIaijutsu("Tendo Goken", 2, false) != XaiverMeleeFinisherTarget.None ||
            XaiverMeleeFinisherTargets.ForIaijutsu("Tendo Goken", 3, true) != XaiverMeleeFinisherTarget.None)
            throw new Exception("SAM must match the exact native finisher and the correct target to Sen.");
        if (!XaiverReaperPolicy.HasShroudHeadroomForSoul(100, 80, true, gluttony: true) ||
            XaiverReaperPolicy.HasShroudHeadroomForSoul(100, 81, true, gluttony: true) ||
            !XaiverReaperPolicy.HasShroudHeadroomForSoul(100, 90, true, gluttony: false) ||
            XaiverReaperPolicy.HasShroudHeadroomForSoul(100, 91, true, gluttony: false) ||
            !XaiverReaperPolicy.HasShroudHeadroomForSoul(79, 100, true, gluttony: true) ||
            !XaiverReaperPolicy.HasShroudHeadroomForSoul(100, 100, false, gluttony: true))
            throw new Exception("RPR reserves one or two real Shroud gains without changing synced or disabled routes.");
        if (!XaiverViperProcPolicy.CanUseRangedFiller(false, false, 0, 0) ||
            XaiverViperProcPolicy.CanUseRangedFiller(true, false, 0, 0) ||
            XaiverViperProcPolicy.CanUseRangedFiller(false, true, 0, 0) ||
            XaiverViperProcPolicy.CanUseRangedFiller(false, false, 1, 0) ||
            XaiverViperProcPolicy.CanUseRangedFiller(false, false, 0, 9))
            throw new Exception("VPR cannot lose a committed melee sequence or an Uncoiled follow-up to ranged filler.");

        static void Check(XaiverMudraProgress progress, bool area, string spell, XaiverMudraDecision expected)
        {
            if (XaiverMeleeLivePolicy.NextMudra(progress, area, spell) != expected)
                throw new Exception($"Unexpected mudra transition {progress}, {area}, {spell}.");
        }
        Check(XaiverMudraProgress.AwaitingFirst, false, "Ninjutsu", XaiverMudraDecision.Wait);
        Check(XaiverMudraProgress.AwaitingFirst, false, "Fuma Shuriken", XaiverMudraDecision.EnterChi);
        Check(XaiverMudraProgress.AwaitingFirst, true, "Fuma Shuriken", XaiverMudraDecision.EnterTen);
        Check(XaiverMudraProgress.AwaitingSecond, false, "Fuma Shuriken", XaiverMudraDecision.Wait);
        Check(XaiverMudraProgress.AwaitingSecond, false, "Raiton", XaiverMudraDecision.Cast);
        Check(XaiverMudraProgress.AwaitingSecond, true, "Katon", XaiverMudraDecision.Cast);
        Check(XaiverMudraProgress.AwaitingSecond, true, "Raiton", XaiverMudraDecision.Reject);
        Check(XaiverMudraProgress.AwaitingSecond, false, "Rabbit Medium", XaiverMudraDecision.Reject);
        Check(XaiverMudraProgress.AwaitingSingle, false, "Ninjutsu", XaiverMudraDecision.Wait);
        Check(XaiverMudraProgress.AwaitingSingle, false, "Fuma Shuriken", XaiverMudraDecision.Cast);
        Check(XaiverMudraProgress.AwaitingSingle, false, "Raiton", XaiverMudraDecision.Reject);

        if (!XaiverMeleeLivePolicy.CanGainNinkiFromMug(60) || XaiverMeleeLivePolicy.CanGainNinkiFromMug(61))
            throw new Exception("NIN must reserve 40 gauge for Mug/Dokumori without overcapping.");

        if (XaiverMeleeLivePolicy.CanStartViperReawaken(50, 0, 8, 30, 30) ||
            !XaiverMeleeLivePolicy.CanStartViperReawaken(50, 0, 8.1f, 30, 30) ||
            !XaiverMeleeLivePolicy.CanStartViperReawaken(50, 0, null, 30, 30) ||
            !XaiverMeleeLivePolicy.CanStartViperReawaken(100, 0, 5, 30, 30) ||
            XaiverMeleeLivePolicy.CanStartViperReawaken(50, 0, null, 9, 30) ||
            !XaiverMeleeLivePolicy.CanStartViperReawaken(0, 3, 5, 2, 2) ||
            !XaiverMeleeLivePolicy.CanStartViperReawaken(50, 0, null, null, null) ||
            XaiverMeleeLivePolicy.CanStartViperReawaken(49, 0, null, 30, 30))
            throw new Exception("VPR must respect live buff coverage, actual Ire cooldown, and free/overcap spends.");

        if (XaiverMeleeLivePolicy.CanStartReaperEnshroud(50, 0, 8, 0, 30, false, false) ||
            !XaiverMeleeLivePolicy.CanStartReaperEnshroud(50, 0, 8.1f, 0, 30, false, false) ||
            !XaiverMeleeLivePolicy.CanStartReaperEnshroud(50, 0, 3, 10, 30, false, false) ||
            !XaiverMeleeLivePolicy.CanStartReaperEnshroud(0, 4, 5, 0, 30, false, false) ||
            !XaiverMeleeLivePolicy.CanStartReaperEnshroud(100, 0, 3, 0, 30, false, false) ||
            !XaiverMeleeLivePolicy.CanStartReaperEnshroud(50, 0, null, 0, null, false, false) ||
            XaiverMeleeLivePolicy.CanStartReaperEnshroud(100, 0, null, 0, 8, false, false) ||
            XaiverMeleeLivePolicy.CanStartReaperEnshroud(100, 0, null, 10, 30, true, false) ||
            XaiverMeleeLivePolicy.CanStartReaperEnshroud(100, 0, null, 10, 30, false, true))
            throw new Exception("RPR must reserve shroud only for a known imminent window and not cancel existing procs.");

        if (!XaiverDragoonPolicy.WithinGcdHandoff(true, 2599, 2500) ||
            XaiverDragoonPolicy.WithinGcdHandoff(true, 2600, 2500) ||
            XaiverDragoonPolicy.WithinGcdHandoff(true, 3150, 2500) ||
            XaiverDragoonPolicy.WithinGcdHandoff(false, 2200, 2500) ||
            XaiverDragoonPolicy.WithinGcdHandoff(true, 0, 0) ||
            XaiverDragoonPolicy.WithinGcdHandoff(true, -1, 2500) ||
            !XaiverDragoonPolicy.MayWeaveMovementTrueNorth(1.05f) ||
            XaiverDragoonPolicy.MayWeaveMovementTrueNorth(1.5f) ||
            XaiverDragoonPolicy.MayWeaveMovementTrueNorth(float.NaN) ||
            XaiverDragoonPolicy.EarliestExpiringFollowup(2.5f, [2.8f, 1.1f, 0, .6f]) != 3 ||
            XaiverDragoonPolicy.EarliestExpiringFollowup(2.5f, [3, 0, float.NaN, 5]) != -1 ||
            XaiverDragoonPolicy.EarliestExpiringFollowup(2.5f, [1f, 1f, 0f]) != 0)
            throw new Exception("Dragoon should wait only briefly for the fifth hit and prioritize a ready follow-up that expires first.");

        if (!XaiverDragoonPolicy.PreferPowerRoute(28, 0, true, 2.5f) ||
            !XaiverDragoonPolicy.PreferPowerRoute(5, 18, true, 2.5f) ||
            XaiverDragoonPolicy.PreferPowerRoute(26, 13, true, 2.5f) ||
            XaiverDragoonPolicy.PreferPowerRoute(26, 0, false, 2.5f) ||
            XaiverDragoonPolicy.MayUseLifeSurge("True Thrust", 100, false) ||
            XaiverDragoonPolicy.MayUseLifeSurge("Chaotic Spring", 100, false) ||
            XaiverDragoonPolicy.MayUseLifeSurge("Drakesbane", 100, true) ||
            !XaiverDragoonPolicy.MayUseLifeSurge("Drakesbane", 100, false) ||
            !XaiverDragoonPolicy.ShouldSpendFocus(2, true, false, true) ||
            XaiverDragoonPolicy.ShouldSpendFocus(2, false, false, true) ||
            !XaiverDragoonPolicy.ShouldSpendFocus(2, false, true, true) ||
            !XaiverDragoonPolicy.MaySpendRangedFocus(90,2,15,true,true) ||
            XaiverDragoonPolicy.MaySpendRangedFocus(89,2,5,true,true) ||
            XaiverDragoonPolicy.MaySpendRangedFocus(100,2,15.01f,true,true) ||
            XaiverDragoonPolicy.MaySpendRangedFocus(100,1,5,true,true) ||
            XaiverDragoonPolicy.MaySpendRangedFocus(100,2,5,true,false) ||
            !XaiverDragoonPolicy.HasExpiringFollowup(2, 2.5f))
            throw new Exception("DRG must refresh the live DoT, protect Life Surge for the actual GCD, and avoid focus/proc waste.");
        if (!XaiverReaperPolicy.MayHarvest(true, false, false, false, false) ||
            XaiverReaperPolicy.MayHarvest(true, true, false, false, false) ||
            XaiverReaperPolicy.MayHarvest(true, false, true, false, false) ||
            XaiverReaperPolicy.MayHarvest(true, false, false, true, false) ||
            XaiverReaperPolicy.MayHarvest(true, false, false, false, true) ||
            !XaiverReaperPolicy.HoldForHarvest(true, false, true, false) ||
            XaiverReaperPolicy.HoldForHarvest(false, true, true, false) ||
            XaiverReaperPolicy.HoldForHarvest(true, true, true, true))
            throw new Exception("RPR must not overlap Harvest with Bloodsown, Ideal Host or Perfectio staging.");
        if (!XaiverReaperPolicy.UseSingleWeave(1.5f, "Cross Reaping") ||
            !XaiverReaperPolicy.UseSingleWeave(2.5f, "Cross Reaping") ||
            !XaiverReaperPolicy.UseSingleWeave(float.NaN, "Grim Reaping") ||
            XaiverReaperPolicy.UseSingleWeave(2.5f, "Communio") ||
            !XaiverReaperPolicy.PreserveLastLemure(true, 6) ||
            XaiverReaperPolicy.PreserveLastLemure(true, 1.5f) ||
            XaiverReaperPolicy.PreserveLastLemure(false, 9))
            throw new Exception("RPR should preserve the final Lemure without freezing and use the actual short GCD clock.");
        if (XaiverMeleeLivePolicy.CanUseDragoonLanceCharge(6) ||
            !XaiverMeleeLivePolicy.CanUseDragoonLanceCharge(6.1f) ||
            !XaiverMeleeLivePolicy.CanUseDragoonLanceCharge(null))
            throw new Exception("DRG must hold Lance Charge briefly only for a known near-ready Litany.");

        if (XaiverMeleeLivePolicy.SamuraiAoeFinisher(0, 30, true, false) != "Mangetsu" ||
            XaiverMeleeLivePolicy.SamuraiAoeFinisher(30, 0, false, true) != "Oka" ||
            XaiverMeleeLivePolicy.SamuraiAoeFinisher(30, 20, false, true) != "Mangetsu")
            throw new Exception("SAM AoE must maintain Fugetsu/Fuka before selecting a missing Sen.");

        foreach (var (route, second, enter, result, wrong) in new[]
        {
            (XaiverMudraRoute.Hyosho, "Jin", XaiverMudraDecision.EnterJin, "Hyosho Ranryu", "Goka Mekkyaku"),
            (XaiverMudraRoute.Goka, "Ten", XaiverMudraDecision.EnterTen, "Goka Mekkyaku", "Katon"),
        })
        {
            if (XaiverMeleeLivePolicy.MudraStarter(route) != "Chi" ||
                XaiverMeleeLivePolicy.MudraSecond(route) != second ||
                XaiverMeleeLivePolicy.MudraResult(route) != result ||
                XaiverMeleeLivePolicy.NextMudra(XaiverMudraProgress.AwaitingFirst, route, "Ninjutsu") != XaiverMudraDecision.Wait ||
                XaiverMeleeLivePolicy.NextMudra(XaiverMudraProgress.AwaitingFirst, route, result) != XaiverMudraDecision.Reject ||
                XaiverMeleeLivePolicy.NextMudra(XaiverMudraProgress.AwaitingFirst, route, "Fuma Shuriken") != enter ||
                XaiverMeleeLivePolicy.NextMudra(XaiverMudraProgress.AwaitingSecond, route, "Fuma Shuriken") != XaiverMudraDecision.Wait ||
                XaiverMeleeLivePolicy.NextMudra(XaiverMudraProgress.AwaitingSecond, route, result) != XaiverMudraDecision.Cast ||
                XaiverMeleeLivePolicy.NextMudra(XaiverMudraProgress.AwaitingSecond, route, wrong) != XaiverMudraDecision.Reject ||
                XaiverMeleeLivePolicy.NextMudra(XaiverMudraProgress.AwaitingSecond, route, "Rabbit Medium") != XaiverMudraDecision.Reject)
                throw new Exception("Kassatsu routes must confirm both observed forms and refuse substitutions.");
        }
        if (!XaiverMeleeLivePolicy.IsVerifiedMudraId("Jin", 18807) ||
            !XaiverMeleeLivePolicy.IsVerifiedMudraId("Chi", 2261) ||
            XaiverMeleeLivePolicy.IsVerifiedMudraId("Jin", 18805) ||
            XaiverMeleeLivePolicy.IsVerifiedMudraId("Ten", 0))
            throw new Exception("Mudra substitutions are limited to the verified same-name PvE rows.");

        const XaiverMudraRoute suiton = XaiverMudraRoute.Suiton;
        if (XaiverMeleeLivePolicy.MudraStarter(suiton) != "Ten" ||
            XaiverMeleeLivePolicy.MudraSecond(suiton) != "Chi" ||
            XaiverMeleeLivePolicy.MudraThird(suiton) != "Jin" ||
            XaiverMeleeLivePolicy.NextMudra(XaiverMudraProgress.AwaitingFirst, suiton, "Fuma Shuriken") != XaiverMudraDecision.EnterChi ||
            XaiverMeleeLivePolicy.NextMudra(XaiverMudraProgress.AwaitingSecond, suiton, "Fuma Shuriken") != XaiverMudraDecision.Wait ||
            XaiverMeleeLivePolicy.NextMudra(XaiverMudraProgress.AwaitingSecond, suiton, "Raiton") != XaiverMudraDecision.EnterJin ||
            XaiverMeleeLivePolicy.NextMudra(XaiverMudraProgress.AwaitingSecond, suiton, "Suiton") != XaiverMudraDecision.Reject ||
            XaiverMeleeLivePolicy.NextMudra(XaiverMudraProgress.AwaitingThird, suiton, "Raiton") != XaiverMudraDecision.Wait ||
            XaiverMeleeLivePolicy.NextMudra(XaiverMudraProgress.AwaitingThird, suiton, "Suiton") != XaiverMudraDecision.Cast ||
            XaiverMeleeLivePolicy.NextMudra(XaiverMudraProgress.AwaitingThird, suiton, "Rabbit Medium") != XaiverMudraDecision.Reject ||
            XaiverMeleeLivePolicy.NextMudra(XaiverMudraProgress.AwaitingThird, suiton, "Katon") != XaiverMudraDecision.Reject)
            throw new Exception("Suiton must confirm Ten, Chi and Jin through native Fuma, Raiton and Suiton.");

        if (!XaiverMeleeLivePolicy.CanBeginSuiton(true, true, false, false, false, null) ||
            !XaiverMeleeLivePolicy.CanBeginSuiton(true, true, false, false, true, 6) ||
            XaiverMeleeLivePolicy.CanBeginSuiton(true, true, false, false, true, 6.1f) ||
            XaiverMeleeLivePolicy.CanBeginSuiton(true, true, false, false, true, null) ||
            XaiverMeleeLivePolicy.CanBeginSuiton(true, false, false, false, false, null) ||
            XaiverMeleeLivePolicy.CanBeginSuiton(false, true, false, false, false, null) ||
            XaiverMeleeLivePolicy.CanBeginSuiton(true, true, true, false, false, null) ||
            XaiverMeleeLivePolicy.CanBeginSuiton(true, true, false, true, false, null))
            throw new Exception("Suiton must not start outside an available burst or with disabled or conflicting actions.");

        if (!XaiverMeleeLivePolicy.CanFinishSuitonBurst(true, true, true) ||
            XaiverMeleeLivePolicy.CanFinishSuitonBurst(true, false, true) ||
            XaiverMeleeLivePolicy.CanFinishSuitonBurst(true, true, false) ||
            XaiverMeleeLivePolicy.CanFinishSuitonBurst(false, true, true))
            throw new Exception("Trick Attack/Kunai must wait for the same target and observed Shadow Walker.");

        // One-minute Dream: launch after observed personal vulnerability, not just a fixed opener time.
        var dreamCases = new (string Name, float Personal, float Team, bool StrikeExpected,
            bool TeamExpected, long Age, bool Opening, XaiverNinjaBurstPolicy.DreamTiming Expected)[]
        {
            ("opener waits for confirmed debuff", 0, 0, true, true, 4100, true, XaiverNinjaBurstPolicy.DreamTiming.Hold),
            ("opener Mug alone waits for near personal", 0, 18, true, false, 5000, true, XaiverNinjaBurstPolicy.DreamTiming.Hold),
            ("opener after confirmed Kunai", 14, 18, false, false, 5100, true, XaiverNinjaBurstPolicy.DreamTiming.Burst),
            ("odd minute waits one weave for strike", 0, 0, true, false, 2250, false, XaiverNinjaBurstPolicy.DreamTiming.Hold),
            ("odd minute after confirmed Trick", 13, 0, false, false, 2400, false, XaiverNinjaBurstPolicy.DreamTiming.Burst),
            ("even minute seeks short raid window", 0, 0, false, true, 1400, false, XaiverNinjaBurstPolicy.DreamTiming.Hold),
            ("already in raid-only window", 0, 17, false, false, 1500, false, XaiverNinjaBurstPolicy.DreamTiming.Burst),
            ("last raid weave isn't lost awaiting personal", 0, 1, true, false, 1800, false, XaiverNinjaBurstPolicy.DreamTiming.Burst),
            ("new target/no viable setup", 0, 0, false, false, 1200, false, XaiverNinjaBurstPolicy.DreamTiming.Filler),
            ("opener failed to apply debuff", 0, 0, true, true, 8500, true, XaiverNinjaBurstPolicy.DreamTiming.Filler),
            ("repeat failed to apply debuff", 0, 0, true, true, 5000, false, XaiverNinjaBurstPolicy.DreamTiming.Filler),
            ("invalid native durations aren't active", float.NaN, float.PositiveInfinity, false, false, 0, false, XaiverNinjaBurstPolicy.DreamTiming.Filler),
        };
        foreach (var c in dreamCases)
            if (XaiverNinjaBurstPolicy.DreamWeave(c.Personal, c.Team, c.StrikeExpected,
                c.TeamExpected, c.Age, c.Opening, 2.5f) != c.Expected)
                throw new Exception($"Dream Within a Dream timing: {c.Name}.");
        if (!XaiverNinjaBurstPolicy.DreamPartnerImminent(5f, 2.5f) ||
            XaiverNinjaBurstPolicy.DreamPartnerImminent(5.01f, 2.5f) ||
            XaiverNinjaBurstPolicy.DreamPartnerImminent(null, 2.5f))
            throw new Exception("Dream should only delay for a finite imminent partner recast.");

        if (!XaiverNinjaBurstPolicy.OpeningDelay(100, 5099, true, 5000) ||
            XaiverNinjaBurstPolicy.OpeningDelay(100, 5100, true, 5000) ||
            !XaiverNinjaBurstPolicy.OpeningDelay(100, 5100, true, 6000) ||
            XaiverNinjaBurstPolicy.OpeningDelay(100, 6100, true, 6000) ||
            XaiverNinjaBurstPolicy.OpeningDelay(-1, 200, true, 6000) ||
            XaiverNinjaBurstPolicy.OpeningDelay(100, 200, false, 6000))
            throw new Exception("Ninja team window opens first; resume/disabled opener must not replay its timers.");
        if (!XaiverNinjaBurstPolicy.HoldOpeningStrikeForTeam(true, true, true, false, 8) ||
            !XaiverNinjaBurstPolicy.HoldOpeningStrikeForTeam(true, true, false, true, 8) ||
            XaiverNinjaBurstPolicy.HoldOpeningStrikeForTeam(true, true, false, false, 8) ||
            XaiverNinjaBurstPolicy.HoldOpeningStrikeForTeam(true, false, true, false, 8) ||
            XaiverNinjaBurstPolicy.HoldOpeningStrikeForTeam(true, true, true, false, 3) ||
            XaiverNinjaBurstPolicy.HoldOpeningStrikeForTeam(false, true, true, false, 8))
            throw new Exception("Ninja waits only within the opener, and only for an actually available team burst.");
        if (!XaiverNinjaBurstPolicy.PreferBurstOverMudraCap(true, 9, false, 55) ||
            !XaiverNinjaBurstPolicy.PreferBurstOverMudraCap(true, 0, true, 5) ||
            XaiverNinjaBurstPolicy.PreferBurstOverMudraCap(true, 0, true, 5.01f) ||
            XaiverNinjaBurstPolicy.PreferBurstOverMudraCap(true, 0, false, 0))
            throw new Exception("Mudra refill pressure yields to the opening strike and confirmed burst, not to an unknown proc.");

        if (!XaiverMeleeLivePolicy.CanLeadNinjaBurstWithDokumori(60, 8, 0, 2.0f, false) ||
            XaiverMeleeLivePolicy.CanLeadNinjaBurstWithDokumori(61, 8, 0, 2.0f, false) ||
            XaiverMeleeLivePolicy.CanLeadNinjaBurstWithDokumori(60, 2.5f, 0, 2.0f, false) ||
            XaiverMeleeLivePolicy.CanLeadNinjaBurstWithDokumori(60, 8, 1, 2.0f, false) ||
            XaiverMeleeLivePolicy.CanLeadNinjaBurstWithDokumori(60, 8, 0, 1.1f, false) ||
            XaiverMeleeLivePolicy.CanLeadNinjaBurstWithDokumori(60, 8, 0, 2.0f, true))
            throw new Exception("NIN may lead with Dokumori only when a safe second weave remains for Kunai.");

        if (XaiverMeleeLivePolicy.CanSpendSamuraiShinten(34, false) ||
            !XaiverMeleeLivePolicy.CanSpendSamuraiShinten(35, false) ||
            !XaiverMeleeLivePolicy.CanSpendSamuraiShinten(40, false) ||
            XaiverMeleeLivePolicy.CanSpendSamuraiShinten(74, true) ||
            !XaiverMeleeLivePolicy.CanSpendSamuraiShinten(75, true) ||
            XaiverMeleeLivePolicy.CanSpendSamuraiShinten(101, false))
            throw new Exception("Shinten should leave at least 10 Kenki and preserve the Zanshin reserve.");
        if (XaiverMeleeLivePolicy.CanSpendSamuraiFillerKenki(74, true) ||
            !XaiverMeleeLivePolicy.CanSpendSamuraiFillerKenki(75, true) ||
            !XaiverMeleeLivePolicy.CanSpendSamuraiFillerKenki(25, false))
            throw new Exception("SAM filler must reserve 50 Kenki while Zanshin is ready.");

        if (!XaiverMeleeLivePolicy.PreferViperSwift(18, 0) || XaiverMeleeLivePolicy.PreferViperSwift(0, 18) ||
            !XaiverMeleeLivePolicy.CanStartViperVice(false, 90, 1, 2) ||
            XaiverMeleeLivePolicy.CanStartViperVice(false, 91, 1, 2) ||
            XaiverMeleeLivePolicy.CanStartViperVice(false, 90, 2, 2) ||
            XaiverMeleeLivePolicy.CanStartViperVice(true, 90, 1, 2))
            throw new Exception("VPR prioritizes the weakest buff and never starts over a committed combo or cap.");

        if (XaiverMeleeLivePolicy.CanUseReaperArcaneCircle(0, true, false, 50, true) ||
            XaiverMeleeLivePolicy.CanUseReaperArcaneCircle(29, true, true, 10, true) ||
            !XaiverMeleeLivePolicy.CanUseReaperArcaneCircle(29, true, true, 50, true) ||
            !XaiverMeleeLivePolicy.CanUseReaperArcaneCircle(29, true, true, 10, false) ||
            !XaiverMeleeLivePolicy.CanUseReaperArcaneCircle(28, true, false, 10, true) ||
            !XaiverMeleeLivePolicy.CanUseReaperArcaneCircle(0, false, false, 0, false))
            throw new Exception("RPR can hold Arcane for one available opener builder, not disabled or missing actions.");

        if (!XaiverMeleeLivePolicy.ShouldPrioritizeMonkChakra(8, 10) ||
            XaiverMeleeLivePolicy.ShouldPrioritizeMonkChakra(7, 10) ||
            !XaiverMeleeLivePolicy.ShouldPrioritizeMonkChakra(6, 2.5f) ||
            XaiverMeleeLivePolicy.ShouldPrioritizeMonkChakra(5, 2) ||
            XaiverMeleeLivePolicy.ShouldPrioritizeMonkChakra(5, 0))
            throw new Exception("MNK should spend before crowding or losing its temporary extra Chakra slots.");

        if (XaiverMeleeLivePolicy.CanSpendReaperFillerSoul(50, 8, true) ||
            !XaiverMeleeLivePolicy.CanSpendReaperFillerSoul(50, 8.1f, true) ||
            !XaiverMeleeLivePolicy.CanSpendReaperFillerSoul(100, 5, true) ||
            !XaiverMeleeLivePolicy.CanSpendReaperFillerSoul(50, 5, false) ||
            !XaiverMeleeLivePolicy.CanSpendReaperFillerSoul(50, null, true) ||
            XaiverMeleeLivePolicy.CanSpendReaperFillerSoul(49, null, false))
            throw new Exception("RPR should reserve Soul for real near-ready Gluttony without forcing cap or a disabled cooldown.");

        if (!XaiverMeleeLivePolicy.CanUseViperSerpentIre(1, 2, true, false, false) ||
            XaiverMeleeLivePolicy.CanUseViperSerpentIre(2, 2, true, false, false) ||
            !XaiverMeleeLivePolicy.CanUseViperSerpentIre(2, 2, false, false, false) ||
            XaiverMeleeLivePolicy.CanUseViperSerpentIre(2, 3, true, true, false) ||
            XaiverMeleeLivePolicy.CanUseViperSerpentIre(0, 3, true, false, true))
            throw new Exception("VPR should not overwrite a free Reawaken or a coil at cap unless the user disabled the coil spender.");

        if (!XaiverMeleeLivePolicy.HasMeleeSpecialRecast(39, "Cross Reaping") ||
            !XaiverMeleeLivePolicy.HasMeleeSpecialRecast(41, "First Generation") ||
            !XaiverMeleeLivePolicy.HasMeleeSpecialRecast(41, "Swiftskin's Den") ||
            XaiverMeleeLivePolicy.HasMeleeSpecialRecast(41, "Vicepit") ||
            XaiverMeleeLivePolicy.HasMeleeSpecialRecast(39, "Soul Slice") ||
            XaiverMeleeLivePolicy.HasMeleeSpecialRecast(22, "Cross Reaping"))
            throw new Exception("Special GCD recast tracking must not include charged starters or other jobs.");

        if (!XaiverMeleeLivePolicy.HoldNinjaMudraForStrike(true, true, 3, false) ||
            XaiverMeleeLivePolicy.HoldNinjaMudraForStrike(false, true, 3, false) ||
            XaiverMeleeLivePolicy.HoldNinjaMudraForStrike(true, false, 3, false) ||
            XaiverMeleeLivePolicy.HoldNinjaMudraForStrike(true, true, 0, false) ||
            XaiverMeleeLivePolicy.HoldNinjaMudraForStrike(true, true, 3, true))
            throw new Exception("NIN must reserve an imminent weave only for a confirmed same-target burst strike.");

        if (!XaiverMeleeLivePolicy.CanUseSamuraiMeikyo(false, false) ||
            XaiverMeleeLivePolicy.CanUseSamuraiMeikyo(false, true) ||
            XaiverMeleeLivePolicy.CanUseSamuraiMeikyo(true, false))
            throw new Exception("SAM should not use a Meikyo stack on its naturally available combo finisher.");

        foreach (var (job, row, category, expected) in new (uint, uint, uint, string)[]
        {
            (20, 25769, 21, "Phantom Rush"), (20, 36948, 21, "Elixir Burst"),
            (22, 16479, 23, "Raiden Thrust"), (22, 36952, 23, "Drakesbane"),
            (30, 2271, 92, "Suiton"), (30, 16492, 92, "Hyosho Ranryu"), (30, 36961, 92, "Tenri Jindo"),
            (34, 7489, 111, "Higanbana"), (34, 36968, 111, "Tendo Kaeshi Setsugekka"),
            (39, 24395, 180, "Void Reaping"), (39, 36970, 180, "Executioner's Gibbet"),
            (41, 34627, 196, "First Generation"), (41, 34643, 196, "Fourth Legacy"),
        })
        {
            if (XaiverMeleeActionRows.NativeException(job, row, category, expected, false) != expected ||
                XaiverMeleeActionRows.NativeException(job, row, category, expected, true) is not null ||
                XaiverMeleeActionRows.NativeException(job, row, 0, expected, false) is not null ||
                XaiverMeleeActionRows.NativeException(job, row, category, expected + "!", false) is not null)
                throw new Exception($"Melee PvE row {row} must match the exact action, class-job category and mode.");
        }
        if (XaiverMeleeActionRows.NativeException(20, 3547, 21, "the Forbidden Chakra", false) != "The Forbidden Chakra" ||
            XaiverMeleeActionRows.NativeException(20, 8790, 0, "The Forbidden Chakra", false) is not null ||
            XaiverMeleeActionRows.NativeException(30, 18881, 92, "Suiton", false) is not null ||
            XaiverMeleeActionRows.NativeException(39, 34627, 196, "First Generation", false) is not null)
            throw new Exception("Melee identity must reject same-name NPC/TCJ rows and cross-job substitutions.");

        foreach (var (action, status) in new (string, uint)[]
        {
            ("Flanksting Strike", 3645), ("Flanksbane Fang", 3646), ("Hindsting Strike", 3647),
            ("Hindsbane Fang", 3648), ("Jagged Maw", 3649), ("Bloodied Maw", 3650),
        })
            if (XaiverViperProcPolicy.FinisherBuff(action) != status)
                throw new Exception("VPR ST/AoE finisher must use its exact observed venom.");

        if (XaiverViperProcPolicy.StarterBuff("Steel Fangs") != 3672 ||
            XaiverViperProcPolicy.StarterBuff("Steel Maw") != 3672 ||
            XaiverViperProcPolicy.StarterBuff("Reaving Fangs") != 3772 ||
            XaiverViperProcPolicy.StarterBuff("Reaving Maw") != 3772 ||
            XaiverViperProcPolicy.StarterBuff("Hunter's Sting") != 0)
            throw new Exception("VPR opener/filler starter is chosen by observed Honed Steel or Honed Reavers.");

        foreach (var (action, status, wrong) in new (string, uint, uint)[]
        {
            ("Twinfang Bite", 3657, 3659), ("Twinblood Bite", 3658, 3660),
            ("Twinfang Thresh", 3659, 3657), ("Twinblood Thresh", 3660, 3658),
            ("Uncoiled Twinfang", 3665, 3666), ("Uncoiled Twinblood", 3666, 3665),
        })
            if (!XaiverViperProcPolicy.IsTwinProcConfirmed(action, status) ||
                XaiverViperProcPolicy.IsTwinProcConfirmed(action, wrong) ||
                XaiverViperProcPolicy.IsTwinProcConfirmed(action, 0) ||
                XaiverViperProcPolicy.IsTwinProcConfirmed("Twinfang", status))
                throw new Exception("VPR twin follow-ups may not cross their native ST/AoE/Uncoiled proc families.");
        if (!XaiverMeleeLivePolicy.CanRefreshSamuraiHiganbana(1, false, 0, 10, 10) ||
            !XaiverMeleeLivePolicy.CanRefreshSamuraiHiganbana(1, false, 3, null, 10) ||
            XaiverMeleeLivePolicy.CanRefreshSamuraiHiganbana(1, false, 0, 0, 10) ||
            XaiverMeleeLivePolicy.CanRefreshSamuraiHiganbana(1, false, 0, 10, 2) ||
            XaiverMeleeLivePolicy.CanRefreshSamuraiHiganbana(1, false, 3.1f, 10, 10) ||
            XaiverMeleeLivePolicy.CanRefreshSamuraiHiganbana(2, false, 0, 10, 10) ||
            XaiverMeleeLivePolicy.CanRefreshSamuraiHiganbana(1, true, 0, 10, 10))
            throw new Exception("SAM should establish buffs before Higanbana without waiting on disabled routes.");

        if (XaiverReaperPolicy.EnhancedLane(true, true, false, true) != 1 ||
            XaiverReaperPolicy.EnhancedLane(false, true, true, true) != 2 ||
            XaiverReaperPolicy.EnhancedLane(true, false, false, true) != 0 ||
            XaiverReaperPolicy.EnhancedLane(true, false, true, true) != 2 ||
            XaiverReaperPolicy.CandidatePollMilliseconds != 16 || XaiverReaperPolicy.AfterAcceptedMilliseconds >= 100)
            throw new Exception("RPR must follow the enabled enhanced action and quickly retry its native gates.");

        var reaping = new[] {"Void Reaping", "Cross Reaping", "Void Reaping", "Cross Reaping"};
        for (var i = 0; i < reaping.Length - 1; i++)
        {
            var expected = reaping[i + 1] == "Void Reaping" ? 1 : 2;
            if (XaiverReaperPolicy.ReapingLane(false, true, false, true, reaping[i], 5 - i, 4 - i) != expected ||
                XaiverReaperPolicy.ReapingLane(false, true, false, true, reaping[i], 5 - i, 5 - i) != 0)
                throw new Exception("Reaper must alternate after the actual Lemure spend, not while the gauge lags.");
        }
        if (XaiverReaperPolicy.ReapingLane(true, true, false, true, "Void Reaping", 5, 4) != 2 ||
            XaiverReaperPolicy.ReapingLane(false, true, true, false, "Void Reaping", 5, 4) != 0 ||
            !XaiverReaperPolicy.WaitForReapConfirmation(4, 4, 750) ||
            XaiverReaperPolicy.WaitForReapConfirmation(4, 3, 750) ||
            XaiverReaperPolicy.WaitForReapConfirmation(4, 4, 751))
            throw new Exception("Reaper must honor observed buffs, disabled skills and the last Communio window.");

        // The same 0GCD slot cannot be promised to a pending Void charge and a burst button.
        if (XaiverReaperPolicy.ShroudWeave(5, false, false, true, true, true) != XaiverReaperWeave.Arcane ||
            XaiverReaperPolicy.ShroudWeave(5, false, false, false, true, true) != XaiverReaperWeave.None ||
            XaiverReaperPolicy.ShroudWeave(4, false, false, false, true, false) != XaiverReaperWeave.Sacrificium ||
            XaiverReaperPolicy.ShroudWeave(3, false, true, true, true, false) != XaiverReaperWeave.None ||
            XaiverReaperPolicy.ShroudWeave(3, true, true, true, true, false) != XaiverReaperWeave.Void ||
            XaiverReaperPolicy.ShroudWeave(3, false, false, true, true, false) != XaiverReaperWeave.Arcane ||
            XaiverReaperPolicy.ShroudWeave(1, false, false, true, true, false) != XaiverReaperWeave.Arcane ||
            XaiverReaperPolicy.ShroudWeave(1, true, false, true, true, false) != XaiverReaperWeave.Void ||
            XaiverReaperPolicy.ShroudWeave(0, true, false, true, true, false) != XaiverReaperWeave.None)
            throw new Exception("Reaper must arbitrate one native-ready Shroud oGCD candidate, then release an unconfirmed slot.");

        // Replay real 1.5 s Reaping against a longer generic recast. All
        // contenders (including defensive interrupt) use the same occupied stack.
        var nativeWindow = XaiverReaperPolicy.ReapingWeaveRemaining(1.9f, .90f, 600);
        var typical = XaiverReaperPolicy.ReapingWeaveRemaining(1.8f, .77f, 730);
        var tooLate = XaiverReaperPolicy.ReapingWeaveRemaining(1.8f, .66f, 840);
        var fallbackLate = XaiverReaperPolicy.ReapingWeaveRemaining(1.8f, float.NaN, 840);
        if (nativeWindow != .90f || typical != .77f || tooLate != .66f || fallbackLate >= .70f ||
            XaiverWeaveBudget.CanWeave(0, typical, true) ||
            !XaiverReaperPolicy.CanUseShroudWindow(false, 4, 5, false, 0, typical, 0) ||
            !XaiverReaperPolicy.CanUseShroudWindow(false, 3, 4, false, 0, typical, 0) ||
            !XaiverReaperPolicy.CanUseShroudWindow(false, 1, 2, false, 0, typical, 0) ||
            XaiverReaperPolicy.ReapingWeaveRemaining(.7f, .90f, 600) != .7f ||
            !XaiverReaperPolicy.CanUseShroudWindow(false, 3, 4, false, 0, nativeWindow, 0) ||
            XaiverReaperPolicy.CanUseShroudWindow(false, 3, 4, false, 0, tooLate, 0) ||
            XaiverReaperPolicy.CanUseShroudWindow(false, 3, 4, false, 0, fallbackLate, 0) ||
            XaiverReaperPolicy.CanUseShroudWindow(false, 3, 4, true, 0, nativeWindow, 0) ||
            XaiverReaperPolicy.CanUseShroudWindow(false, 3, 4, false, 0, nativeWindow, .10f) ||
            XaiverReaperPolicy.CanUseShroudWindow(false, 3, 3, false, 0, 1.5f, 0) ||
            XaiverReaperPolicy.CanUseShroudWindow(false, 3, 4, false, 1, 1.5f, 0) ||
            XaiverReaperPolicy.CanUseShroudWindow(false, 0, 4, false, 0, 1.5f, 0) ||
            !XaiverReaperPolicy.CanUseShroudWindow(false, 5, 0, false, 1, 1.5f, 0) ||
            XaiverReaperPolicy.CanUseShroudWindow(false, 5, 0, false, 1, 1.5f, 0, shortGcd: true) ||
            XaiverReaperPolicy.CanUseShroudWindow(true, 1, 4, false, 0, 1.5f, 0))
            throw new Exception("A stale, consumed, locked or expired Reaping window must not admit an oGCD.");

        var executionerUntil = 2000 + XaiverReaperPolicy.ExecutionerHandoffMilliseconds;
        var exactExecutioner = XaiverReaperPolicy.HasExecutioner(96, false, true);
        if (!exactExecutioner || !XaiverReaperPolicy.HasExecutioner(96, true, false) ||
            XaiverReaperPolicy.HasExecutioner(95, true, true) ||
            XaiverMeleeLivePolicy.CanStartReaperEnshroud(100, 0, null, 0, 20, exactExecutioner, false) ||
            !XaiverReaperPolicy.WaitForExecutioner(96, false, executionerUntil - 1, executionerUntil) ||
            XaiverReaperPolicy.WaitForExecutioner(96, false, executionerUntil, executionerUntil) ||
            XaiverReaperPolicy.WaitForExecutioner(96, true, executionerUntil - 1, executionerUntil) ||
            XaiverReaperPolicy.WaitForExecutioner(95, false, executionerUntil - 1, executionerUntil))
            throw new Exception("Executioner morphs take priority over Enshroud and Gluttony status lag is bounded.");

        const long communioAccepted = 1000;
        var handoffUntil = communioAccepted + XaiverReaperPolicy.PerfectioHandoffMilliseconds(1300);
        var waitingForParata = XaiverReaperPolicy.HasPendingPerfectio(true, 0, 2800, handoffUntil);
        if (!waitingForParata ||
            XaiverMeleeLivePolicy.CanStartReaperEnshroud(100, 0, null, 0, 20, false, waitingForParata) ||
            XaiverReaperPolicy.MayHarvest(true, false, false, false, waitingForParata) ||
            XaiverReaperPolicy.HasPendingPerfectio(true, 0, handoffUntil, handoffUntil) ||
            !XaiverReaperPolicy.HasPendingPerfectio(true, 10, handoffUntil + 1, handoffUntil) ||
            XaiverReaperPolicy.HasPendingPerfectio(false, 10, communioAccepted, handoffUntil) ||
            XaiverReaperPolicy.PerfectioHandoffMilliseconds(0) != 750)
            throw new Exception("Communio handoff must reserve Perfectio through cast and status delay without blocking indefinitely.");

        var occupied = 0;
        var spent = 0;
        var expectedShroudWeaves = new[] { XaiverReaperWeave.Arcane, XaiverReaperWeave.Sacrificium,
            XaiverReaperWeave.Void, XaiverReaperWeave.None, XaiverReaperWeave.Void };
        for (var stack = 5; stack >= 1; stack--)
        {
            var pair = stack is 3 or 1;
            var hasSac = stack >= 4;
            if (!XaiverReaperPolicy.CanUseShroudWindow(false, stack, occupied, false, 0, nativeWindow, 0))
                throw new Exception("Each new Lemure stack must provide its own legal window.");
            if (pair)
            {
                var pending = XaiverReaperPolicy.OwesVoidSpender(stack, 1, spent, stack + 1);
                var reserve = XaiverReaperPolicy.WaitForVoidRefresh(pending, 10, 15);
                if (XaiverReaperPolicy.ShroudWeave(stack, false, reserve, false, true, false) != XaiverReaperWeave.None)
                    throw new Exception("A predicted Void charge may reserve a window, but cannot spend.");
            }
            var action = XaiverReaperPolicy.ShroudWeave(stack, pair, false, stack == 5, hasSac, false);
            if (action != expectedShroudWeaves[5 - stack])
                throw new Exception("Shroud weave sequence must retain Arcane, Sacrificium, and both native Void pairs.");
            if (pair) spent = stack;
            if (action != XaiverReaperWeave.None) occupied = stack;
            if (action != XaiverReaperWeave.None &&
                XaiverReaperPolicy.CanUseShroudWindow(false, stack, occupied, false, 0, 1.5f, 0))
                throw new Exception("A generic weave counter reset must not reopen an accepted Lemure stack.");
        }

        // Replay two native Void pairs, including gauge propagation lag and duplicate suppression.
        for (var stack = 4; stack >= 1; stack--)
        {
            var secondOfPair = stack is 3 or 1;
            if (XaiverReaperPolicy.OwesVoidSpender(stack, 1, 0, stack + 1) != secondOfPair ||
                !XaiverReaperPolicy.OwesVoidSpender(stack, 2, 0, 0) ||
                XaiverReaperPolicy.OwesVoidSpender(stack, 2, stack, stack + 1))
                throw new Exception("RPR Void charge debt must follow the confirmed current stack and clear on acceptance.");
        }
        if (XaiverReaperPolicy.OwesVoidSpender(0, 2, 0, 1) ||
            !XaiverReaperPolicy.WaitForVoidRefresh(true, 4, 119) ||
            XaiverReaperPolicy.WaitForVoidRefresh(true, 4, 120) ||
            XaiverReaperPolicy.WaitForVoidRefresh(false, 4, 100) ||
            XaiverReaperPolicy.WaitForVoidRefresh(true, 2.6f, 100))
            throw new Exception("A missing, disabled or late spender must not stall or misfire the final weaponskill.");

        if (XaiverReaperPolicy.ShroudPollMilliseconds >= XaiverReaperPolicy.CandidatePollMilliseconds ||
            XaiverReaperPolicy.AfterShroudGcdMilliseconds >= XaiverReaperPolicy.AfterAcceptedMilliseconds ||
            XaiverReaperPolicy.AfterShroudWeaveMilliseconds >= XaiverReaperPolicy.AfterShroudGcdMilliseconds)
            throw new Exception("Reaper shroud must observe changes sooner without removing retry pacing.");
        var shortStationary = new XaiverReaperMovementObservation();
        shortStationary.Observe(new System.Numerics.Vector3(1, 0, 0), 1000);
        if (shortStationary.CommunioStationary(1119) ||
            shortStationary.Observe(new System.Numerics.Vector3(1, 0, 0), 1120) ||
            !shortStationary.CommunioStationary(1120) ||
            shortStationary.Observe(new System.Numerics.Vector3(2, 0, 0), 1121) ||
            shortStationary.CommunioStationary(1121) || shortStationary.CommunioStationary(2000))
            throw new Exception("Communio may react sooner to stopping, but movement and stale position samples still block it.");

        XaiverViperPolicyTests.Run();
        if (XaiverViperTiming.CandidatePollMilliseconds != 16 ||
            XaiverViperTiming.AfterAcceptedWeaveMilliseconds <= XaiverViperTiming.CandidatePollMilliseconds ||
            XaiverViperTiming.AfterAcceptedWeaveMilliseconds >= XaiverViperTiming.AfterAcceptedMilliseconds ||
            XaiverViperTiming.AfterAcceptedMilliseconds >= 70)
            throw new Exception("VPR fast polling must retain a separate post-accept allowance for native confirmation.");
        if (!XaiverViperTiming.UseSingleWeave(0, "Fourth Generation", null) ||
            !XaiverViperTiming.UseSingleWeave(0, "Reawaken", 1.87f) ||
            !XaiverViperTiming.UseSingleWeave(1, null, null) ||
            XaiverViperTiming.UseSingleWeave(0, "Ouroboros", 2.55f) ||
            XaiverViperTiming.UseSingleWeave(0, "Steel Fangs", null))
            throw new Exception("VPR must keep the final short Generation weave capped when Tribute drops to zero.");
        foreach (var (action, primary, alternate) in new (string, string?, string?)[]
        {
            ("First Generation", "Steel Fangs", "Steel Maw"),
            ("Second Generation", "Reaving Fangs", "Reaving Maw"),
            ("Third Generation", "Hunter's Coil", "Hunter's Den"),
            ("Fourth Generation", "Swiftskin's Coil", "Swiftskin's Den"),
            ("Ouroboros", "Reawaken", null), ("Reawaken", null, null),
        })
            if (XaiverViperTiming.GenerationRoots(action) != (primary, alternate))
                throw new Exception("VPR should query only native parents for the expected generation.");

        if (XaiverMeleeFinisherTargets.ForBlitz("Masterful Blitz") != XaiverMeleeFinisherTarget.None ||
            XaiverMeleeFinisherTargets.ForBlitz("Elixir Field") != XaiverMeleeFinisherTarget.Self ||
            XaiverMeleeFinisherTargets.ForBlitz("Rising Phoenix") != XaiverMeleeFinisherTarget.Self ||
            XaiverMeleeFinisherTargets.ForBlitz("Phantom Rush") != XaiverMeleeFinisherTarget.Enemy ||
            XaiverMeleeFinisherTargets.ForBlitz("Celestial Revolution") != XaiverMeleeFinisherTarget.Enemy ||
            XaiverMeleeFinisherTargets.ForKaeshi("Tsubame-gaeshi") != XaiverMeleeFinisherTarget.None ||
            XaiverMeleeFinisherTargets.ForKaeshi("Tendo Kaeshi Goken") != XaiverMeleeFinisherTarget.Self ||
            XaiverMeleeFinisherTargets.ForKaeshi("Kaeshi: Setsugekka") != XaiverMeleeFinisherTarget.Enemy ||
            XaiverMeleeFinisherTargets.ForKaeshi("Kaeshi: Namikiri") != XaiverMeleeFinisherTarget.None)
            throw new Exception("MNK/SAM transformed buttons must use the actual variant's target, never a placeholder.");

        if (XaiverReaperPolicy.CanStartSoulSpender(49, false) ||
            !XaiverReaperPolicy.CanStartSoulSpender(50, false) ||
            !XaiverReaperPolicy.CanStartSoulSpender(55, false) ||
            !XaiverReaperPolicy.CanStartSoulSpender(69, false) ||
            XaiverReaperPolicy.CanStartSoulSpender(70, false) ||
            !XaiverReaperPolicy.CanStartSoulSpender(70, true))
            throw new Exception("RPR can spend Soul before Enhanced Avatar; at and above 70 it needs a permitted Soul Reaver finisher.");

        if (XaiverMeleeLivePolicy.ExpiringMonkReply(10, true, 2, true) != "Wind's Reply" ||
            XaiverMeleeLivePolicy.ExpiringMonkReply(2, true, 1, false) != "Fire's Reply" ||
            XaiverMeleeLivePolicy.ExpiringMonkReply(0, true, 4, true) is not null)
            throw new Exception("MNK must protect the shorter observed, natively available Reply.");

        if (XaiverMeleeLivePolicy.CanStartSamuraiOgi(25, 0, 0) ||
            !XaiverMeleeLivePolicy.CanStartSamuraiOgi(6, 0, 0) ||
            !XaiverMeleeLivePolicy.CanStartSamuraiOgi(25, 15, 15) ||
            !XaiverMeleeLivePolicy.CanStartSamuraiOgi(25, null, 15) ||
            XaiverMeleeLivePolicy.CanStartSamuraiOgi(0, 5, 1))
            throw new Exception("SAM should establish enabled self-buffs before Ogi without forfeiting an expiring proc.");

        if (!XaiverDragoonPolicy.CanUseOuterLine(true, false, 8) ||
            !XaiverDragoonPolicy.CanUseOuterLine(true, false, 10) ||
            XaiverDragoonPolicy.CanUseOuterLine(true, false, 10.1f) ||
            XaiverDragoonPolicy.CanUseOuterLine(false, false, 8) ||
            XaiverDragoonPolicy.CanUseOuterLine(true, true, 4))
            throw new Exception("Dragoon outer reach applies only to an explicitly enabled AoE line.");

        var generations = new[] { "First Generation", "Second Generation", "Third Generation", "Fourth Generation" };
        for (int i = 0; i < generations.Length; i++)
            if (XaiverMeleeLivePolicy.ViperTributeAction(90, 4 - i) != generations[i] ||
                XaiverMeleeLivePolicy.ViperTributeAction(96, 5 - i) != generations[i])
                throw new Exception("VPR must advance only through the verified level-specific generation order.");
        if (XaiverMeleeLivePolicy.ViperTributeAction(96, 1) != "Ouroboros" ||
            XaiverMeleeLivePolicy.ViperTributeAction(90, 5) is not null)
            throw new Exception("VPR must gate Ouroboros by the higher level sequence.");
    }
}
