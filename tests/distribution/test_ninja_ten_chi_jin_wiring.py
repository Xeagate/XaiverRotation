import unittest
from pathlib import Path


ROOT = Path(__file__).resolve().parents[2]
SOURCE = (ROOT / "src/DalamudPlugin/PvE/MeleeAutoRotation.cs").read_text()


class NinjaTenChiJinWiring(unittest.TestCase):
    def test_uses_native_slots_and_keeps_target(self):
        source = SOURCE.split("if (Remaining(XaiverNinjaTenChiJin.ActiveStatus) > 0)", 1)[1].split("ActionChoice MudraInput", 1)[0]
        for slot in ("Ten", "Chi", "Jin"):
            self.assertIn(f"m->GetAdjustedActionId(XaiverNinjaTenChiJin.{slot})", source)
        self.assertIn("tcjTarget != enemy", source)
        self.assertIn("m->GetActionStatus(ActionType.Action, row, on) == 0", source)
        self.assertIn("tcjLastSubmitted = row", source)
        self.assertNotIn("IsMoving", source)

    def test_starts_pve_ability_and_waits_for_actual_status(self):
        ninja = SOURCE.split("case 30: // Ninja", 1)[1].split("case 34:", 1)[0]
        self.assertIn('Around("Ten Chi Jin")', ninja)
        self.assertIn('Target("Ten Chi Jin","Tenri Jindo")', ninja)
        self.assertIn("XaiverNinjaTenChiJin.CanStart(actor.Level", ninja)
        self.assertNotIn("IsMoving", ninja)
        self.assertIn("action.Id == XaiverNinjaTenChiJin.ActionRow", SOURCE)
        self.assertRegex(SOURCE, r"if \(tcjPendingUntil > now\)\s*\{\s*BlockNinjaPosition\(\);\s*return;")

    def test_kassatsu_gets_first_legal_weave_and_precedes_tcj(self):
        ninja = SOURCE.split("case 30: // Ninja", 1)[1].split("case 34:", 1)[0]
        self.assertIn("var startTcj = weave && !yieldTcjForStrike && !holdTcjForKassatsu", ninja)
        self.assertIn("kassatsu, openingTeam", ninja)
        self.assertLess(ninja.index("kassatsu, openingTeam"), ninja.index("startTcj, enhancedDamage"))
        self.assertIn("holdPlainMudraForKassatsu = kassatsuPending", ninja)
        self.assertIn("bool powered = usePoweredMudra", ninja)
        self.assertIn("XaiverNinjaBurstPolicy.PoweredRoute(area, actor.Level, CanBeginRoute)", ninja)
        self.assertIn("kassatsuPendingUntil = now + 1100", SOURCE)

    def test_charge_pressure_bypasses_low_priority_fillers_but_preserves_pending_and_native_gates(self):
        ninja = SOURCE.split("case 30: // Ninja", 1)[1].split("case 34:", 1)[0]
        self.assertLess(ninja.index("if (manualMudra)"), ninja.index("GetCurrentCharges(adjustedTen)"))
        self.assertIn('m->GetAdjustedActionId(tenRow)', ninja)
        self.assertIn("m->GetAdditionalRecastGroup(ActionType.Action, tenRow)", ninja)
        self.assertIn("XaiverNinjaBurstPolicy.ShouldUseRaijuBeforeMudra", ninja)
        self.assertLess(ninja.index("Submit(m, input"), ninja.index("action = First(phantomSeconds"))
        start = ninja.split("var kassatsu =", 1)[1].split("var holdTcjForKassatsu", 1)[0]
        self.assertIn("CanStartKassatsu(weave, kassatsuCanAutoStart", start)
        self.assertIn('Around("Kassatsu")', start)
        for former_gate in ("shadowWalker", "mudraPressure", "ninjaBurst", "kassatsuWindow", "trickRecast"):
            self.assertNotIn(former_gate, start)
        self.assertIn("var startTcj = weave && !yieldTcjForStrike && !holdTcjForKassatsu && (!setupSuiton || tcjOpeningPriority) && ninja120", ninja)
        self.assertIn("holdPlainMudraForKassatsu = kassatsuPending", ninja)
        self.assertIn("(!kassatsuActive || powered)", ninja)
        self.assertIn("m->GetActionStatus(ActionType.Action, input.Id, Self, false) == 0", ninja)

    def test_kassatsu_resolves_separately_and_never_takes_over_a_manual_morph(self):
        ninja = SOURCE.split("case 30: // Ninja", 1)[1].split("case 34:", 1)[0]
        self.assertIn("m->GetAdjustedActionId(neutralNinjutsu) != neutralNinjutsu", ninja)
        self.assertIn('XaiverMeleeLivePolicy.IsVerifiedMudraId("Ten", adjustedTen)', ninja)
        self.assertIn("ShouldSpendKassatsu(", ninja)
        self.assertIn("now < kassatsuSpendPendingUntil", ninja)
        self.assertIn("if (mudraPowered) kassatsuSpendPendingUntil = now + 900;", SOURCE)
        self.assertIn("gcd ? 0 : remaining, ninjaGcd)", ninja)
        self.assertIn("(!holdMudraForStrike || powered)", ninja)
        self.assertIn("!kassatsuActive && !kassatsuPending && trickRecastActive", ninja)
        self.assertRegex(SOURCE, r"if \(tcjPendingUntil > now\)\s*\{\s*BlockNinjaPosition\(\);\s*return;")

    def test_idle_preferences_must_not_block_legal_filler_or_confirmed_tcj(self):
        ninja = SOURCE.split("case 30: // Ninja", 1)[1].split("case 34:", 1)[0]
        fallback = ninja.split('if (!action.IsValid && XaiverNinjaBurstPolicy.CanUseRangedFallback(', 1)[1].split('action = Target("Throwing Dagger");', 1)[0]
        self.assertIn('manualMudra, holdPlainMudraForKassatsu', fallback)
        self.assertIn('distance, near, gcd, rangedEngaged', fallback)
        for stale_preference in ('setupSuiton', 'holdMudraForStrike', 'kassatsuActive'):
            self.assertNotIn(stale_preference, fallback)
        active = SOURCE.split('if (Remaining(XaiverNinjaTenChiJin.ActiveStatus) > 0)', 1)[1].split('if (tcjPendingUntil > now)', 1)[0]
        self.assertIn('!Enabled("Ten Chi Jin", automaticBurst: false)', active)
        self.assertIn('!TenChiJinVariantAllowed(row)', active)
        self.assertIn('m->GetActionStatus(ActionType.Action, row, on) == 0', active)
        self.assertIn('var startTcj = weave', ninja)
        self.assertIn('&& ninja120 &&', ninja)

    def test_native_first_input_and_rabbit_recovery_are_owned_bounded(self):
        owned = SOURCE.split("if (job == 30 && mudra != XaiverMudraProgress.Inactive)", 1)[1].split("var firstName", 1)[0]
        self.assertIn('mudraTarget == enemy && XaiverNinjaBurstPolicy.MayReleaseUnstartedMudra(', owned)
        self.assertIn('mudra, nativeStage, Remaining(496) > 0, mudraAge', owned)
        self.assertIn('XaiverNinjaBurstPolicy.MayClearOwnedRabbit(mudra, mudraTarget == enemy, nativeStage, mudraAge)', owned)
        self.assertIn('rabbit == XaiverNinjaBurstPolicy.RabbitMediumAction', owned)
        self.assertIn('Plugin.AllowsSkill(recoveryRoot, rabbit)', owned)
        self.assertIn('m->GetActionStatus(ActionType.Action, rabbit, Self) == 0', owned)
        self.assertIn('Submit(m, new(rabbit, Self, "Rabbit Medium")', owned)
        self.assertIn('now >= mudraRetryAfter && (!holdMudraForStrike || powered)', SOURCE)
        self.assertIn('mudraRetryAfter = now + XaiverNinjaBurstPolicy.MudraRecoveryBackoffMilliseconds', owned)

    def test_opening_windows_and_effect_confirmation_are_independent(self):
        ninja = SOURCE.split("case 30: // Ninja", 1)[1].split("case 34:", 1)[0]
        self.assertIn("ninjaOpenedAt = activation.Resuming || !activation.ObservedPull ? -1 : activation.EncounterStartedAt", SOURCE)
        self.assertIn("opener, 5000", ninja)
        self.assertIn("opener, 6000", ninja)
        self.assertIn("ninja120 && !teamOpeningDelay", ninja)
        self.assertIn("!strikeOpeningDelay && !waitingForStrikeEffect", ninja)
        self.assertIn("!waitingForTeam && !teamBeforeStrike", ninja)
        self.assertIn("waitingForStrikeEffect && ninjaBurst <= 0", ninja)
        self.assertIn("ninjaStrikePendingTarget = enemy", SOURCE)
        self.assertIn("startTcj, enhancedDamage", ninja)

    def test_ninki_drain_is_tied_to_same_target_burst_and_confirmed_gauge(self):
        ninja = SOURCE.split("case 30: // Ninja", 1)[1].split("case 34:", 1)[0]
        self.assertIn("Remaining(XaiverNinjaNinkiPolicy.DokumoriStatus, onTarget: true)", ninja)
        self.assertIn("Remaining(XaiverNinjaNinkiPolicy.MugStatus, onTarget: true)", ninja)
        self.assertIn("spendBeforeMeisui, meisui", ninja)
        self.assertIn("endingBurst ? spendInBurst : default", ninja)
        self.assertIn("ninjaNinkiDelta, now, ninjaNinkiPendingUntil", ninja)
        self.assertIn("ninjaNinkiBefore = ninjaNinkiAtDecision", SOURCE)
        self.assertIn('ninkiDamage.Name is "Zesho Meppo" or "Deathfrog Medium"', ninja)

    def test_mudra_recovery_and_burst_do_not_stall_the_whole_rotation(self):
        ninja = SOURCE.split("case 30: // Ninja", 1)[1].split("case 34:", 1)[0]
        mudra = SOURCE.split("if (job == 30 && mudra != XaiverMudraProgress.Inactive)", 1)[1].split("var firstName", 1)[0]
        self.assertIn("RecoverNinjaMudra(", mudra)
        self.assertNotIn("IsHalted = true", mudra)
        self.assertNotIn('Resolve(m, "Trick Attack"', mudra)
        self.assertNotIn("now < kassatsuSpendPendingUntil) return", ninja)
        self.assertIn("freeShadowSetup ? shadowRoute", ninja)
        self.assertIn("suitonBurstTarget = enemy; // Confirmed Shadow Walker", ninja)
        self.assertIn("spendBeforeMug ? ninkiSpend : dokumori", ninja)

    def test_mudra_and_tcj_block_previous_positional_and_synced_preview_requires_native_row(self):
        guard = SOURCE.split("void BlockNinjaPosition()", 1)[1].split("if (job == 30)", 1)[0]
        self.assertIn("!Plugin.IsTeachingProbe", guard)
        self.assertIn("Plugin.PositionalHint.Observe(job, enemy, null, now);", guard)
        for phase in ("if (Remaining(XaiverNinjaTenChiJin.ActiveStatus) > 0)",
                      "if (job == 30 && mudra != XaiverMudraProgress.Inactive)",
                      "if (manualMudra)", "if (job == 30 && action.Id == XaiverNinjaTenChiJin.ActionRow)"):
            self.assertTrue(SOURCE.split(phase, 1)[1].split("{", 1)[1].lstrip().startswith("BlockNinjaPosition();"))
        starter = SOURCE.split("Submit(m, input, XaiverNinjaBurstPolicy.AfterInputMilliseconds))", 1)[1]
        self.assertIn("BlockNinjaPosition();", starter.split("mudraRoute = route;", 1)[0])
        finisher = SOURCE.split("ActionChoice NinjaComboFinisher(bool preview)", 1)[1].split("var manualMudra", 1)[0]
        self.assertIn("if (!Known(name)) return default;", finisher)
        self.assertIn("m->GetActionStatus(ActionType.Action, upcoming.Id, enemy, false) == 0", finisher)

    def test_dream_aligns_to_confirmed_target_buffs_without_blocking_gcds(self):
        ninja = SOURCE.split("case 30: // Ninja", 1)[1].split("case 34:", 1)[0]
        weave = ninja.split("var canSpendNinki", 1)[1]
        self.assertIn('Target("Assassinate","Dream Within a Dream")', weave)
        self.assertIn("DreamWeave(ninjaBurst, teamRemaining,", weave)
        self.assertIn("suitonBurstTarget == enemy", weave)
        self.assertIn("ninjaTeamPendingTarget == enemy", weave)
        self.assertIn('CooldownLeft("Dream Within a Dream") ?? CooldownLeft("Assassinate")', weave)
        order = weave.split("action = First(", 1)[1]
        self.assertLess(order.index("FinishExpiresBeforeNextWeave"), order.index("dreamBurst"))
        self.assertLess(order.index("strikeNow"), order.index("dreamBurst"))
        self.assertLess(order.index("dreamBurst"), order.index("bunshin"))
        self.assertLess(order.index("dreamFiller"), order.index("startTcj, enhancedDamage"))
        self.assertIn('action.Name is ("Assassinate" or "Dream Within a Dream")', SOURCE)
        self.assertIn("now < ninjaStrikePendingUntil && ninjaStrikePendingTarget == enemy", ninja)
