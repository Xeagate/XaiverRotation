from pathlib import Path
import unittest
ROOT = Path(__file__).parents[2] / "src" / "DalamudPlugin"

class DancerSaberThresholdWiring(unittest.TestCase):
    def test_config_and_ui_persist_only_valid_values(self):
        config = (ROOT / "Configuration.cs").read_text()
        self.assertIn("XaiverDancerSaberPolicy.Normalize(value)", config)
        ui = (ROOT / "JobCombatOptionsWindow.cs").read_text()
        self.assertIn('Add("劍舞門檻", DrawDancerSaberThreshold)', ui)
        menu = ui.split("private void DrawDancerSaberThreshold()",1)[1].split("private void DrawAiMovement",1)[0]
        self.assertIn("for (var value = 50; value <= 90; value += 5)", menu)
        self.assertIn("configuration.Save()", menu)
        self.assertIn("|| pvp", menu)

    def test_same_timing_used_in_regular_and_preparation_decisions(self):
        source = (ROOT / "PvE" / "RangedLivePreview.cs").read_text()
        self.assertIn("SaberDanceThreshold: Plugin.SavedJobOptionConfiguration?.DancerSaberDanceThreshold ?? 0", source)
        self.assertGreaterEqual(source.count("timing: timing, quick: quick, opening: opening"),2)
