from pathlib import Path
import unittest
ROOT=Path(__file__).resolve().parents[2]/"src"
PVE=ROOT/"DalamudPlugin/PvE"

class MonkRangedChakra(unittest.TestCase):
    def test_live_monk_branch_priority_scope_and_receipt(self):
        source=(PVE/"MeleeAutoRotation.cs").read_text()
        monk=source.split("case 20: // Monk:",1)[1].split("ActionChoice SelectMonkGcd",1)[0]
        self.assertLess(monk.index("ExpiringMonkReply"),monk.index("XaiverMonkRangedChakra.MaySpend"))
        self.assertLess(monk.index("XaiverMonkRangedChakra.MaySpend"),monk.index("XaiverMonkMeditation.CanMeditate"))
        self.assertIn("using var scopedChakra = XaiverOffensiveAoeGuard.BeginMonkRangedChakra(actor, target, this.area)",monk)
        self.assertIn("if (!gcd) weavesUsed++;",monk)
        self.assertIn("monkRangedChakraBefore = chakraBefore;",monk)
        self.assertIn("return; // Ability receipt only;",monk)
        self.assertIn("Plugin.TrainingBlocksSubmission(action.Id, action.Name, action.Target)",source)
        self.assertLess(source.index("if (!gcd && !weave && !pairedViperWeave)"),source.index("case 20: // Monk:"))
        self.assertNotIn("Thunderclap",monk)
    def test_guard_only_scoped_rows_no_retarget_or_ordinary_rule_relaxation(self):
        guard=(PVE/"XaiverOffensiveAoeGuard.cs").read_text()
        scope=guard.split("private static bool AllowScopedMonk(",1)[1].split("internal static Scope Begin",1)[0]
        self.assertIn("claim.Frame != current",scope)
        self.assertIn("Plugin.MeleeQuickOptions(XaiverMonkRangedChakra.Job)",scope)
        self.assertIn("XaiverTargetSelector.CanContinueAuto",scope)
        self.assertIn("claim.AreaPermission && XaiverOffensiveAoePolicy.Allows",scope)
        self.assertIn("potentialCount == 0 && Plugin.TargetManager.Target?.GameObjectId == target",scope)
        self.assertIn("ScopedMonkRow(row) ? preferred",guard)
        self.assertIn("ScopedMonkRow(row) ? AllowScopedMonk(row, target)",guard)
        self.assertNotIn("TargetManager.Target =",scope)
        validator=(PVE/"XaiverMonkRangedChakraNative.cs").read_text()
        for token in ("Plugin.ViewingCutscene","Plugin.Transitioning","Plugin.Condition[ConditionFlag.Unconscious]",
                      "manager->ActionQueued","manager->GetAdjustedActionId","UIState.Instance()",
                      "manager->GetActionStatus","XaiverNativeHostileRange.Allows"):
            self.assertIn(token,validator)
        self.assertNotIn("UseAction(",validator)
        ui=(ROOT/"DalamudPlugin/JobCombatOptionsWindow.cs").read_text()
        self.assertEqual(ui.count("AddMelee(XaiverMeleeQuickOption.MonkRangedChakra, monkRangedLabel"),1)
        self.assertIn('floatingOverlay && !describeOnly && builtForBurstLevel is >= 40 and < 74',ui)
        self.assertIn('? "遠離空鳴拳" : "遠離萬象鬥氣圈"',ui)
        self.assertIn('Monk => monkRangedLabel,',ui)
        self.assertIn('40–73級空鳴拳／74級起萬象鬥氣圈',ui)
        self.assertIn('builtForBurstLevel != level',ui)
        self.assertIn('active.Level : 100u',ui)
        self.assertIn('controls.WidestLabel()',ui)
        self.assertIn('ImGui.CalcTextSize(button.Label',ui)
        self.assertIn('MinimumSize = minimum',ui)
        self.assertIn('Add(label, () => DrawMeleeOption(flag, label, description, invert, linked))',ui)
        self.assertIn('XaiverMeleeQuickOption.NoMeditation, "自動補鬥氣"',ui)
