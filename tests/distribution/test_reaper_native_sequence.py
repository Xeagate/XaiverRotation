import unittest
from pathlib import Path


class ReaperNativeSequence(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        source = Path(__file__).resolve().parents[2] / "src" / "DalamudPlugin" / "PvE/MeleeAutoRotation.cs"
        cls.source = source.read_text(encoding="utf-8")
        cls.block = cls.source.split("case 39: // Reaper:", 1)[1].split("case 41: // Viper:", 1)[0]

    def test_reaping_and_lemures_reject_unadjusted_parents(self):
        self.assertIn("candidate.Name == expected ? candidate : default", self.block)
        self.assertIn('ShroudReplacement("Gibbet", "Void Reaping")', self.block)
        self.assertIn('ShroudReplacement("Blood Stalk", "Lemure\'s Slice")', self.block)
        self.assertIn("owesVoid && reaper.VoidShroud >= 2", self.block)
        self.assertIn("XaiverReaperWeave.Void => voidSpender", self.block)
        self.assertIn('ShroudReplacement("Gluttony", "Sacrificium")', self.block)
        self.assertIn("m->GetAdjustedActionId(exact) != exact", self.block)
        self.assertIn("m->GetActionStatus(ActionType.Action, exact, aim) == 0", self.block)
        self.assertIn("Plugin.AllowsSkill(parent, exact)", self.block)
        self.assertIn("ShroudArcaneCircle() => !reaperNo120", self.block)

    def test_committed_finishers_and_harvest_use_native_state(self):
        self.assertIn('pendingPerfectio ? Morph("Communio", "Perfectio")', self.block)
        self.assertIn("Remaining(XaiverReaperPolicy.PerfectioParata)", self.block)
        self.assertIn("MayHarvest(sacrifice, bloodsown, idealHost > 0, pendingOcculta, pendingPerfectio)", self.block)
        self.assertIn("PreserveLastLemure(Enabled(\"Communio\"), enshroudSeconds)", self.block)
        self.assertIn("IsExpiring(parata) ||", self.block)
        self.assertIn("Remaining(XaiverReaperPolicy.ArcaneCircle) > 0;", self.block)
        self.assertIn("First(preferPerfectio ? perfectio : default, designRefresh, perfectio, harvest)", self.block)
        self.assertIn("ordinaryEarly && !hasSoulFinisher && pendingPerfectio && !perfectio.IsValid", self.block)

    def test_shroud_poll_is_faster_without_changing_the_client_lock(self):
        self.assertIn("XaiverReaperPolicy.ShroudPollMilliseconds", self.source)
        self.assertIn("XaiverReaperPolicy.AfterShroudGcdMilliseconds", self.source)
        self.assertIn("XaiverReaperPolicy.AfterShroudWeaveMilliseconds", self.source)
        self.assertIn("m->ActionQueued || Plugin.WaitingForActionConfirmation(m, now) || !float.IsFinite(m->AnimationLock) || (m->AnimationLock > 0 && !XaiverTeachingForecast.Active)", self.source)
        self.assertIn("XaiverWeaveBudget.CanWeave(weavesUsed, remaining, shortGcd", self.source)

    def test_short_weave_follows_actual_reaping_cycle(self):
        self.assertIn("if (reaperTiming) reaperObservedCycle = time;", self.source)
        self.assertIn("XaiverReaperPolicy.UseSingleWeave(reaperObservedCycle,", self.source)

    def test_final_shroud_respects_the_native_window_and_prioritizes_communio_when_ready(self):
        shroud = self.block.split("if (enshrouded)", 1)[1].split("if (hasSoulFinisher)", 1)[0]
        self.assertNotIn("RecoverShroudWeave", self.source)
        self.assertNotIn("reaperLateWeave", self.source)
        self.assertIn("CanUseShroudWindow(gcd,", self.source)
        self.assertLess(self.source.index("CanUseShroudWindow(gcd,"), self.source.index("XaiverJobUtilityWeave.FindInterrupt"))
        self.assertIn("reaperWeaveAcceptedAtStack = reaperStackAtDecision", self.source)
        self.assertIn("WaitForReapConfirmation(", self.source)
        self.assertIn("if (waitingForShroudStack) return;", shroud)
        self.assertIn("reaper.LemureShroud == 0 || waitingForShroudStack", self.block)
        self.assertIn("GetAdjustedCastTime(ActionType.Action, communio.Id) == 0", shroud)
        self.assertIn("reaperMovement.CommunioStationary(now)", shroud)
        self.assertNotIn("WaitForVoidRefresh", shroud)
        self.assertNotIn("action = refresh", shroud)
        self.assertIn("reaperSpentAtStack = reaperStackAtDecision;", self.source)
        self.assertIn("reaperSpentAtStack, reaperReapedAtStack", self.block)
        self.assertIn("WaitForVoidRefresh", self.block)
        self.assertIn("reaperInShroud && nativeWeave", self.source)
        self.assertIn('if (action.Name == "Sacrificium") reaperSacrificiumAccepted = true;', self.source)

    def test_sacrificium_accepts_exact_morph_before_status_list_updates(self):
        sacr = self.block.split("ActionChoice ShroudSacrificium()", 1)[1].split("ActionChoice ShroudArcaneCircle()", 1)[0]
        self.assertLess(sacr.index('Morph("Gluttony", "Sacrificium")'), sacr.index("Remaining(XaiverReaperPolicy.Oblatio)"))
        self.assertIn("if (reaperSacrificiumAccepted || distance >", sacr)

    def test_perfectio_handoff_only_arms_after_communio_is_accepted(self):
        self.assertIn("reaperCommunioGrantsPerfectio = pendingOcculta;", self.block)
        self.assertIn("HasPendingPerfectio(perfectioEnabled, parata, now,", self.block)
        self.assertIn("hasSoulFinisher, pendingPerfectio)", self.block)
        submit = self.source.split("Submit(m, action, viperTiming", 1)[1]
        self.assertIn('reaperCommunioGrantsPerfectio && action.Name == "Communio"', submit)
        self.assertIn("ActionManager.GetAdjustedCastTime(ActionType.Action, action.Id)", submit)

    def test_shroud_weaves_do_not_reenter_generic_budget_at_dispatch(self):
        self.assertIn("var actionFitsWeave = reaperInShroud ? shroudWindow :", self.source)
        self.assertIn("if (action.IsValid && (gcd || nativeWeave && actionFitsWeave)", self.source)
        self.assertIn("m->GetActionStatus(ActionType.Action, exact, aim) == 0", self.block)

    def test_executioner_morph_and_delayed_status_precede_enshroud(self):
        self.assertIn("""ExactExecutionerMorph("Gibbet", "Executioner's Gibbet")""", self.block)
        self.assertIn("""ExactExecutionerMorph("Gallows", "Executioner's Gallows")""", self.block)
        self.assertIn("canEnshroud && !holdForHarvest && !waitingForExecutioner", self.block)
        self.assertIn("hasSoulFinisher, pendingPerfectio)", self.block)
        self.assertIn("if (waitingForExecutioner && !hasSoulFinisher) return;", self.block)
        accepted = self.source.split("Submit(m, action, viperTiming", 1)[1]
        self.assertIn('actor.Level >= 96 && action.Name == "Gluttony"', accepted)
