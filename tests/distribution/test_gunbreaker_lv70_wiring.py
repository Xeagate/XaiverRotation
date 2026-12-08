import unittest
from pathlib import Path


PLUGIN = Path(__file__).resolve().parents[2] / "src" / "DalamudPlugin"


class GunbreakerLevel70WiringTests(unittest.TestCase):
    def test_sync_does_not_feed_later_actions_to_native_selector(self):
        source = (PLUGIN / "PvE/TankAutoRotation.cs").read_text(encoding="utf-8")
        gunbreaker = source[source.index("case XaiverTankJob.Gunbreaker:"):source.index("if (gauge < 0 ||")]
        for fragment in (
            'actor.Level >= 72) Add(XaiverTankIntent.FatedCircle',
            'actor.Level >= 90) Add(XaiverTankIntent.DoubleDown',
            'actor.Level >= 100 ? Remaining(ReadyToReignStatus) : 0',
            'actor.Level >= 54 ? Remaining(ReadyToBreakStatus) : 0',
            'RankedReady("Danger Zone", "Blasting Zone", 80, singleTarget)',
            'ReadyContinuation(70, GunbreakerReadyToRipStatus',
            'ReadyContinuation(70, GunbreakerReadyToTearStatus',
            'ReadyContinuation(70, GunbreakerReadyToGougeStatus',
            'ReadyContinuation(86, GunbreakerReadyToBlastStatus',
            'ReadyContinuation(96, GunbreakerReadyToRazeStatus',
            'MayStartSyncedGunbreakerNoMercy(',
            'burst || delayNoMercy || !canStartNoMercy ? default',
        ):
            self.assertIn(fragment, gunbreaker)
