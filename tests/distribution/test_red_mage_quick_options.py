import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
SOURCE = (ROOT / "src/DalamudPlugin/PvE/CasterAutoRotation.cs").read_text(encoding="utf-8")


class RedMageQuickOptions(unittest.TestCase):
    def test_only_new_melee_is_opted_out(self):
        red = SOURCE.split("            case 35:", 1)[1].split("            case 42:", 1)[0]
        self.assertIn('choice = Exact("Resolution"', red)
        self.assertIn('choice = Exact("Scorch"', red)
        self.assertIn('After("Enchanted Zwerchhau", "Zwerchhau", 2)', red)
        self.assertIn('After("Enchanted Riposte", "Riposte", 1)', red)
        self.assertIn('comboStage is null && !noRedMelee', red)
        self.assertIn("prepareManafication = !noRedMelee", red)

    def test_native_finisher_roots_and_bounded_recovery(self):
        red = SOURCE.split("            case 35:", 1)[1].split("            case 42:", 1)[0]
        self.assertIn('Exact("Verflare", thunderRank, "Verthunder", "Verthunder II")', red)
        self.assertIn('Exact("Verholy", aeroRank, "Veraero", "Veraero II")', red)
        self.assertIn("redBlockedComboUntil = now + 1500", red)
        self.assertIn("now >= redBlockedComboUntil", red)

    def test_instant_setup_is_not_spent_on_filler_when_long_spell_is_ready(self):
        red = SOURCE.split("            case 35:", 1)[1].split("            case 42:", 1)[0]
        self.assertIn('choice = Instant(RankedEnemy(areaRank, "Scatter"));', red)
        self.assertNotIn('areaRank is not null ? RankedEnemy(areaRank, "Scatter") : default', red)
        self.assertLess(red.index('var thunder = Instant'), red.index('if (!choice.Valid) choice = grand;'))
        self.assertIn('grandSeconds > 0 ? Exact("Grand Impact"', red)

    def test_embolden_wait_requires_same_native_ready_manafication_candidate(self):
        red = SOURCE.split("            case 35:", 1)[1].split("            case 42:", 1)[0]
        self.assertEqual(red.count('Around("Manafication")'), 1)
        self.assertIn('var manafication = prepareManafication ? Around("Manafication") : default;', red)
        self.assertIn('paidComboReady, swordplay && swordplayRange, manafication.Valid)', red)
        self.assertIn('choice = First(manafication,', red)
        self.assertIn('!holdEmbolden || noRedMelee ? embolden : default,', red)

    def test_acceleration_duration_exact_consumer_and_cap_priorities_are_live(self):
        red = SOURCE.split("            case 35:", 1)[1].split("            case 42:", 1)[0]
        self.assertIn("var accelerationSeconds = OwnTime(1238);",red)
        self.assertIn("var grandSeconds = OwnTime(3877);",red)
        start=red.index("ShouldRescueRedAccelerationBeforeCombo(")
        self.assertLess(red.index("ShouldRescueRedGrandImpact("),start)
        self.assertLess(start,red.index("if (!choice.Valid && comboStage is null && !noRedMelee)"))
        consumer = red.split("Spell AccelerationConsumer()",1)[1].split("bool HasNativeAccelerationConsumer",1)[0]
        self.assertIn('candidate.Name is ("Scatter" or "Impact" or "Verthunder" or "Verthunder III" or "Veraero" or "Veraero III")',consumer)
        self.assertNotIn('"Grand Impact"',consumer)
        self.assertIn("applyProcs:true) == 0",consumer)
        native = red.split("bool HasNativeAccelerationConsumer",1)[1].split("if (gcd)",1)[0]
        self.assertIn("!Plugin.AllowsSkill(action,adjusted)",native)
        self.assertIn("!XaiverNativeHostileRange.ConfirmedVeto(adjusted,aim)",native)
        self.assertIn("m->GetActionStatus(ActionType.Action,adjusted,aim,false)==0",native)
        self.assertIn("(active?cast==0:cast>0)",native)
        self.assertIn("XaiverOrdinaryGcdQueue.Active",red)
        self.assertIn("if(reserveToNativeGcd)return;",red)
        self.assertIn("instantSetup && HasNativeAccelerationConsumer(false)",red)
        self.assertIn('acceleration is {Row:7518,Name:"Acceleration"}',red)
        self.assertIn("GetCurrentCharges(acceleration.Row)",red)
        self.assertIn("GetMaxCharges(acceleration.Row,actor.Level)",red)
        self.assertIn("openingInstant, cappedAcceleration, corps, swift, acceleration",red)

    def test_classless_priority_reservation_does_not_grant_shared_queue(self):
        red = SOURCE.split("            case 35:", 1)[1].split("            case 42:", 1)[0]
        pending = red.split("Spell PendingRedNative",1)[1].split("var joltRoots",1)[0]
        self.assertIn("XaiverOrdinaryGcdQueue.Active",pending)
        self.assertIn("RowMatches(exact, adjusted)",pending)
        self.assertIn("Plugin.AllowsSkill(baseRow, adjusted)",pending)
        self.assertIn("XaiverPveTarget.CanDamage(victim)",pending)
        self.assertIn("XaiverNativeHostileRange.Allows(adjusted, aim)",pending)
        self.assertIn("GetActionStatus(ActionType.Action, adjusted, aim, false) != 0",pending)
        self.assertNotIn("UseAction",pending)
        self.assertNotIn("TrySubmit",pending)
        self.assertIn("grandSeconds > remaining + .12f",red)
        self.assertIn("pendingGrand.Row != 37006",red)
        self.assertIn('else if (PendingRedNative("Moulinet", "Enchanted Moulinet").Valid) return;',red)
        self.assertIn('else if (PendingRedNative("Riposte", "Enchanted Riposte").Valid) return;',red)
        self.assertLess(red.index("pendingGrand.Valid &&"),red.index("var accelerationCast=AccelerationConsumer()"))
        self.assertLess(red.index("if (resolutionPending)"),red.index("pendingGrand.Valid &&"))
    def test_all_quick_controls_respect_live_policies(self):
        red = SOURCE.split("            case 35:", 1)[1].split("            case 42:", 1)[0]
        for option in ("NoMelee", "NoFleche", "Swiftcast", "Opener", "NoAcceleration", "SpendResources", "Corps"):
            self.assertIn(f"XaiverRedMageQuickOption.{option}", red)
        self.assertIn("XaiverRedMageQuickPolicy.MayCloseGap", red)
        self.assertIn('(target.StatusFlags & StatusFlags.InCombat) != 0', red)
        self.assertIn('Ready(m, enemy, "Corps-a-corps", stationary, [], charged: true)', red)
        self.assertIn("XaiverRedMageQuickPolicy.CanSetupInstant", red)
        self.assertIn("redPullStartedAt >= 0", red)
        self.assertNotIn("UseAction", red)
