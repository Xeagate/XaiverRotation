import unittest
from pathlib import Path

P=Path(__file__).resolve().parents[2]/"src/DalamudPlugin/PvE"

class VisibleRangedEngagement(unittest.TestCase):
    def test_scope_isolated_controller_only(self):
        c=(P/"CombatAutoRotation.cs").read_text()
        s=(P/"XaiverTargetSelector.cs").read_text()
        self.assertIn("XaiverVisibleRangedEngagement.CanKeep(actor, visibleRanged)",c)
        self.assertNotIn("XaiverVisibleRangedEngagement",s)
        self.assertIn("if (liveAuto && !visibleRangedOnly && (initialTarget.Pending || needsSoftTarget))", c)
        self.assertIn("smartAuto: !visibleRangedOnly && AutomaticTargeting && area",c)
        self.assertLess(c.index("using var rangedOnly = XaiverVisibleRangedEngagement.Begin"),c.index("executor.Update(actor, target);"))
        self.assertIn("melee.KeepTargetForMudra", c)
        self.assertIn("Chakra is >= 5 and <= 10",c)
        self.assertIn("MeleeQuickOptions(20).Has(XaiverMeleeQuickOption.MonkRangedChakra)",c)
    def test_no_direct_send_or_ordinary_area_bypass(self):
        helper=(P/"XaiverVisibleRangedEngagement.cs").read_text()
        self.assertNotIn("UseAction(",helper)
        self.assertIn("observed.CurrentHp >= observed.MaxHp",helper)
        self.assertIn("selected.Address != enemy.Address",helper)
        self.assertIn("Plugin.WaitingForActionConfirmation",helper)
        self.assertIn("XaiverNativeHostileRange.Allows",helper)
        for name in ("MeleeAutoRotation.cs","TankAutoRotation.cs"):
            code=(P/name).read_text()
            submit=code.split("private unsafe bool Submit(",1)[1]
            self.assertLess(submit.index("XaiverVisibleRangedEngagement.SubmissionAllowed"),submit.index("TrainingBlocksSubmission"))
            self.assertLess(submit.index("TrainingBlocksSubmission"),submit.index("UseAction("))
        melee=(P/"MeleeAutoRotation.cs").read_text()
        self.assertIn("MayUseOuterArea(job, distance, area, engaged)",melee)
        aoe=(P/"XaiverOffensiveAoeGuard.cs").read_text()
        self.assertIn("var group = !alternateSolo && claim.AreaPermission",aoe)
        self.assertIn("alternateSolo && (other.GameObjectId != target",aoe)
    def test_independent_defense_uses_original_controller_classification(self):
        driver=(P/"CombatAutoRotation.cs").read_text()
        tank=(P/"TankAutoRotation.cs").read_text()
        self.assertIn("ordinarySelected = selected is not null && (!liveAuto || CanKeepVisible(selected))",driver)
        self.assertIn("targetlessDefense: !ordinarySelected",driver)
        self.assertIn("targetless: target is null || rangedTargetlessDefense",tank)
        self.assertIn("pullSelected:rangedTargetlessDefense?0",tank)
        self.assertIn("var pullProof=mitigationOnly||rangedTargetlessDefense?null",tank)
        self.assertEqual(tank.count("independentDefense: defense"),1)
        helper=(P/"XaiverVisibleRangedEngagement.cs").read_text()
        self.assertIn("d.Move.Row,d.Move.Target,d.Move.Name,d.Event is not null",tank)
        self.assertIn("row==verifiedRow && target==verifiedTarget && name==verifiedName",helper)
        self.assertIn("!TargetlessDefense || hasEvent",helper)
        self.assertIn("!originalDefense && !XaiverVisibleRangedEngagement.SubmissionAllowed",tank)
