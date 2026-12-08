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
        self.assertIn("actor.Level >= 64 && (Own(DivineMightStatus) || Own(RequiescatStatus))", block)
        self.assertIn('near && actor.Level >= 72) Add(XaiverTankIntent.HolyCircle, "Holy Circle"', block)
        self.assertIn("MayUseSyncedPaladinGoringBlade", block)
        self.assertIn("CountEngagedSplash(actor, target, actor.Position, 5, limit: 4)", block)
