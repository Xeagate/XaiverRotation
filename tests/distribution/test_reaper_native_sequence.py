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
        self.assertIn("m->GetActionStatus(ActionType.Action, exact, enemy) == 0", self.block)
        self.assertIn("Plugin.AllowsSkill(parent, exact)", self.block)
        self.assertIn("ShroudArcaneCircle() => !reaperNo120", self.block)

    def test_committed_finishers_and_harvest_use_native_state(self):
        self.assertIn('pendingPerfectio ? Morph("Communio", "Perfectio")', self.block)
        self.assertIn("Remaining(XaiverReaperPolicy.PerfectioParata)", self.block)
        self.assertIn("MayHarvest(sacrifice, bloodsown, idealHost > 0, pendingOcculta, pendingPerfectio)", self.block)
        self.assertIn("PreserveLastLemure(Enabled(\"Communio\"), enshroudSeconds)", self.block)
        self.assertIn("IsExpiring(parata) ||", self.block)
        self.assertIn("Remaining(XaiverReaperPolicy.ArcaneCircle) > 0 ? perfectio : default", self.block)

    def test_shroud_poll_is_faster_without_changing_the_client_lock(self):
        self.assertIn("XaiverReaperPolicy.ShroudPollMilliseconds", self.source)
        self.assertIn("XaiverReaperPolicy.AfterShroudGcdMilliseconds", self.source)
        self.assertIn("XaiverReaperPolicy.AfterShroudWeaveMilliseconds", self.source)
        self.assertIn("m->ActionQueued || Plugin.WaitingForActionConfirmation(m, now) || !float.IsFinite(m->AnimationLock) || (m->AnimationLock > 0 && !XaiverTeachingForecast.Active)", self.source)
        self.assertIn("XaiverWeaveBudget.CanWeave(weavesUsed, remaining, shortGcd", self.source)

    def test_short_weave_follows_actual_reaping_cycle(self):
        self.assertIn("if (reaperTiming) reaperObservedCycle = time;", self.source)
        self.assertIn("XaiverReaperPolicy.UseSingleWeave(reaperObservedCycle,", self.source)

    def test_final_shroud_recovers_one_native_ready_spender_without_recording_another_gcd(self):
        shroud = self.block.split("if (enshrouded)", 1)[1].split("if (hasSoulFinisher)", 1)[0]
        self.assertIn('CanRecoverShroudWeave(reaper.LemureShroud, enshroudSeconds,', self.block)
        self.assertIn("reaperWeaveAcceptedAtStack = reaperStackAtDecision", self.source)
        self.assertNotIn("reaperWeaveAcceptedAtStack = reaperStackAtDecision", self.block)
        self.assertLess(shroud.index('Target("Communio")'), shroud.index("action = RecoverShroudWeave(communioReady);"))
        self.assertIn("WaitForReapConfirmation(", self.block)
        self.assertIn("if (waitingForShroudStack) return;", shroud)
        self.assertIn("reaper.LemureShroud == 0 || waitingForShroudStack", self.block)
        self.assertIn("GetAdjustedCastTime(ActionType.Action, communio.Id) == 0", shroud)
        self.assertIn("reaperMovement.CommunioStationary(now)", shroud)
        self.assertIn("reaperRecoveryRetryAt = now + XaiverReaperPolicy.ShroudRecoveryRetryMilliseconds", self.block)
        self.assertNotIn("action = refresh", shroud)
        self.assertIn("if (gcd && !reaperLateWeave)", self.source)
        self.assertIn("reaperSpentAtStack = reaperStackAtDecision;", self.source)
        self.assertIn("reaperSpentAtStack, reaperReapedAtStack", self.block)
        self.assertIn("WaitForVoidRefresh", shroud)
        recovery = self.block.split("ActionChoice RecoverShroudWeave(bool communioReady)", 1)[1].split("if (gcd)", 1)[0]
        self.assertIn("var candidate = ShroudVoidSpender();", recovery)
        self.assertIn("CanRecoverSacrificium(", recovery)
        self.assertNotIn("ShroudArcaneCircle()", recovery)
        self.assertIn("reaperWeaveAcceptedAtStack, candidate.IsValid", recovery)
        self.assertIn("reaperInShroud && (nativeWeave || reaperLateWeave)", self.source)
        self.assertIn('if (action.Name == "Sacrificium") reaperSacrificiumAccepted = true;', self.source)

    def test_sacrificium_accepts_exact_morph_before_status_list_updates(self):
        sacr = self.block.split("ActionChoice ShroudSacrificium()", 1)[1].split("ActionChoice ShroudArcaneCircle()", 1)[0]
        self.assertLess(sacr.index('Morph("Gluttony", "Sacrificium")'), sacr.index("Remaining(XaiverReaperPolicy.Oblatio)"))
        self.assertIn("if (reaperSacrificiumAccepted || distance >", sacr)
