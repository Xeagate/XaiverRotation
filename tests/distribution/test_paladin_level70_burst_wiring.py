from pathlib import Path
import unittest

SOURCE = (Path(__file__).resolve().parents[2] / "src/DalamudPlugin/PvE/TankAutoRotation.cs").read_text()


class PaladinLevel70(unittest.TestCase):
    def test_synced_magic_burst_checks_melee_admission_and_actual_fight_clock(self):
        block = SOURCE.split("switch (job)", 1)[1].split("case XaiverTankJob.Warrior:", 1)[0]
        self.assertIn("MayStartSyncedPaladinFightOrFlight", block)
        self.assertIn("toHitbox, requiescatSoon", block)
        self.assertIn("MayUseSyncedPaladinRequiescat", block)
        self.assertIn("RawCooldown(fightOrFlight)", block)
        self.assertIn('RankedReady("Requiescat", "Imperator", 96, singleTarget)', block)

    def test_level70_uses_confirmed_proc_and_never_selects_locked_spells(self):
        block = SOURCE.split("switch (job)", 1)[1].split("case XaiverTankJob.Warrior:", 1)[0]
        self.assertIn("actor.Level >= 80 ? Ready(\"Confiteor\"", block)
        self.assertIn("if (actor.Level >= 64)", block)
        self.assertIn("requiescatActive || spendDivineMight || (!near && divineMight > 0)", block)
        self.assertIn('near && actor.Level >= 72 && (divineMight > 0 || requiescatActive)', block)
        self.assertIn("MayUseSyncedPaladinGoringBlade", block)
        self.assertIn("CountEngagedSplash(actor, target, actor.Position, 5, limit: 4)", block)

    def test_buffed_ranged_holy_spirit_is_not_controlled_by_filler_toggle(self):
        block = SOURCE.split("switch (job)", 1)[1].split("case XaiverTankJob.Warrior:", 1)[0]
        far = block.rsplit("if (!near && !outerPack)", 1)[1]
        self.assertIn("if (gcd && mp >= 1000 &&", far)
        self.assertIn("choices.TryGetValue(XaiverTankIntent.HolySpirit, out var buffedHolySpirit)", far)
        self.assertLess(far.index("Submit(m, buffedHolySpirit)"), far.index("TryPaladinRangedFiller()"))
        self.assertIn('Add(XaiverTankIntent.HolySpirit, "Holy Spirit", singleTarget)', block)

    def test_divine_might_uses_the_selected_refresh_combo_and_can_rescue_expiry(self):
        block = SOURCE.split("switch (job)", 1)[1].split("case XaiverTankJob.Warrior:", 1)[0]
        self.assertIn('var paladinFiller = area && group.IsValid ? group.Name : single.Name', block)
        self.assertIn('divineMight, recast, paladinFiller == "Royal Authority", paladinFiller == "Prominence"', block)
        self.assertLess(block.index('ProcExpiresBeforeNextGcd(divineMight, recast)'), block.index('Submit(m, follow)'))

    def test_burst_weaves_keep_deadline_and_native_skill_order(self):
        block = SOURCE.split("switch (job)", 1)[1].split("case XaiverTankJob.Warrior:", 1)[0]
        order = block.split("if (TryOffGcd(m, gcdReference, honorFirst", 1)[1].split("return;", 1)[0]
        self.assertIn('physicalBurst', order)
        self.assertIn('honorFirst ? default : honorReady, magicBurst', order)
        self.assertLess(order.index('magicBurst'), order.index('Circle of Scorn'))
        self.assertLess(order.index('Circle of Scorn'), order.index('Expiacion'))
