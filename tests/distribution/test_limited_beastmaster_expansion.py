import unittest
from pathlib import Path
ROOT = Path(__file__).resolve().parents[2]
PLUGIN = ROOT / "src/DalamudPlugin"
ENGINE = ROOT / "src/RotationEngine"


class BeastmasterExpansion(unittest.TestCase):
    def test_explicit_area_and_non_moving_morph_only(self):
        native = (PLUGIN / "PvE/XaiverLimitedBeastNative.cs").read_text()
        engine = (ENGINE / "XaiverBeastmasterCapstone.cs").read_text()
        self.assertIn("AutomaticAreaEnabled == true", native)
        self.assertIn("XaiverLimitedJobPilot.AllowsTerritory", native)
        self.assertIn("Plugin.TargetManager.Target is IBattleNpc visible", native)
        self.assertIn("XaiverTargetSelector.CanContinueAuto", native)
        self.assertIn("manager->GetAdjustedActionId(parent) != (forecast ? parent : row)", native)
        self.assertIn("!a.AffectsPosition && !a.TargetArea", native)
        self.assertIn("count >= XaiverOffensiveAoePolicy.MinimumTargets", engine)
        self.assertIn("!v.Engaged", engine)
        self.assertNotIn("44930", engine)
        self.assertNotIn("44931", engine)

    def test_optional_release_and_area_discoverable_and_no_new_ordinary_registration(self):
        panel = (PLUGIN / "XaiverJobDefaultsPanel.cs").read_text()
        controller = (PLUGIN / "PvE/CombatAutoRotation.cs").read_text()
        plugin = (PLUGIN / "Plugin.cs").read_text()
        pilot = (PLUGIN / "PvE/LimitedJobCombatPilot.cs").read_text()
        self.assertIn("limitedBeastRelease", panel)
        self.assertIn("One with Nature", panel)
        self.assertIn("TrySetLimitedAreaPreference", panel)
        self.assertIn("CommitAreaPreference", controller)
        self.assertIn('case "limited pilot pets release":', plugin)
        self.assertIn('case "limited stop":', plugin)
        self.assertIn("bool release = false", pilot)
        self.assertIn("!releasePending", pilot)
        self.assertIn("finalBeastCheck is not null && !finalBeastCheck()", pilot)
        self.assertIn("continuationPendingHeart = acceptedContinuationHeart", pilot)
        self.assertNotIn("TargetManager.Target =", pilot)


if __name__ == "__main__":
    unittest.main()
