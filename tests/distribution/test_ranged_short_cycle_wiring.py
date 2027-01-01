from pathlib import Path
import unittest


class RangedShortCycleWiring(unittest.TestCase):
    def test_observed_paeon_and_accepted_dance_limit_real_weave_slots(self):
        src = Path(__file__).parents[2] / "src/DalamudPlugin"
        preview = (src / "PvE/RangedLivePreview.cs").read_text()
        driver = (src / "PvE/RangedAutoRotation.cs").read_text()
        self.assertIn("shortGcd || XaiverRangedAutoPolicy.IsBardFullPaeonCycle", preview)
        self.assertIn("shortGcd: policy.ShortGcd || acceptedShortDanceCycle", driver)
        submit = driver.split("private unsafe bool Submit(", 1)[1]
        self.assertLess(submit.index("manager->UseAction("), submit.index("acceptedShortDanceCycle ="))
        self.assertIn("XaiverRangedAutoPolicy.IsDancerShortDanceCycle(action.Row)", submit)

    def test_dancer_medicine_preparation_uses_exact_current_native_choice(self):
        src = Path(__file__).parents[2] / "src/DalamudPlugin/PvE"
        preview = (src / "RangedLivePreview.cs").read_text()
        driver = (src / "RangedAutoRotation.cs").read_text()
        candidate = preview.split("// Separate read-only selection", 1)[1].split("void Add(", 1)[0]
        for required in ("!gcd && weave", "!XaiverTeachingForecast.Active",
                         "ExactTechnicalPreparationReady", "TargetInDanceFinishRange",
                         "preparationReady", "EvaluateDancer(true, true, area, true, false",
                         "competingBoundary", "MayPrepareDancerTechnicalMedicine", "DancerMedicineGcd = technical"):
            self.assertIn(required, candidate)
        self.assertNotIn("ActionReadyWithin", candidate)
        self.assertIn("DancerMedicineGcd = null;", preview)
        submit = driver.split("var exactDancerStep =", 1)[1].split("if (prepare && TryBardMedicine", 1)[0]
        for required in ("policy.DancerMedicineGcd", "ExactTechnicalPreparationReady",
                         "HasActiveDancerImprovisation", "acceptedShortDanceCycle",
                         "weavesUsed", "exactRemaining", "MayPrepareSelectedWindow"):
            self.assertIn(required, submit)
        native = preview.split("internal static unsafe bool ExactTechnicalPreparationReady", 1)[1].split("private static unsafe bool ActionReadyWithin", 1)[0]
        for required in ("row != 15998", "Plugin.AllowsSkill(row)", "DanceSequenceEnabled(true)",
                         "GetAdjustedActionId", "GetActionStatus(ActionType.Action, row, target, false)",
                         "GetRecastGroup", "GetAdditionalRecastGroup", "own->IsActive", "shared->IsActive",
                         "additional != sharedGcdGroup", "primary == sharedGcdGroup",
                         "ReadDancerTechnicalPreparationWindow", "shared->Total, shared->Elapsed"):
            self.assertIn(required, native)
        self.assertIn("if (policy.GcdAction is { } gcd && Submit(m, gcd)) return;", driver)
        self.assertIn("XaiverMachinistMedicine.AcceptedWindow(job,medicineConfig,medicineWindow)", driver)
        self.assertIn("XaiverMachinistMedicine.BurstMode(job,medicineConfig,medicineWindow)", submit)
        self.assertIn("if (prepare && TryBardMedicine", driver)
        for role in ("Tank", "Healer", "Caster", "Melee", "Ranged", "Machinist"):
            live = (src / f"{role}AutoRotation.cs").read_text()
            self.assertNotIn("medicineWindow.MayAttempt(", live)
            self.assertIn("XaiverMachinistMedicine.IsAutomaticEnabled(", live)
            self.assertIn("medicineWindow.AcceptedPreparation()" if role == "Tank" else "XaiverMachinistMedicine.AcceptedWindow(", live)
            self.assertIn("XaiverMachinistMedicine.AvailableRows(", live)
        source = (src.parent / "XaiverMachinistMedicine.cs").read_text()
        self.assertIn("if(TimedMode(job,config))window.Timed.Accepted();", source)
        self.assertIn("else if(!CooldownMode(job,config)&&!window.Cooldown.CooldownAtActivation)window.AcceptedPreparation();", source)
        self.assertIn("var enabled = IsAutomaticEnabled(job, config);", source)
        self.assertIn("AllowsAutomatic(job, config.CombatOptionsFor(job), IsOverlayEnabled(job, config))", source)
        self.assertIn("AllowsAutomatic(job, Plugin.CombatOptionsFor(job), true)", source)
        self.assertNotIn("UseAction", candidate)


if __name__ == "__main__":
    unittest.main()
