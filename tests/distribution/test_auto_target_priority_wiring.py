import unittest
from pathlib import Path


PLUGIN = Path(__file__).resolve().parents[2] / "src/DalamudPlugin"


class AutoTargetPriorityWiringTests(unittest.TestCase):
    def test_choice_reaches_existing_live_auto_selector_without_retaking_target(self):
        runtime = (PLUGIN / "PvE/CombatAutoRotation.cs").read_text()
        method = runtime.split("internal bool TrySetAutoTargetPriority(", 1)[1].split(
            "private unsafe void ApplyPendingAreaMode", 1
        )[0]
        self.assertIn("!AutomaticTargeting || !IsEnabled", method)
        self.assertIn("actor.ClassJob.RowId != job", method)
        self.assertIn("Plugin.TrySetAutoTargetPriorityFor(job, priority)", method)
        self.assertIn("nextAutoSelection = 0", method)
        self.assertIn("nextInitialTargetCheck = 0", method)
        for bypass in ("activeEnemy =", "Select(actor", "ActivateSession", "Stop("):
            self.assertNotIn(bypass, method)
        auto = runtime.split("else if (now >= nextAutoSelection", 1)[1].split("if (activeEnemy is not", 1)[0]
        self.assertIn("KeepTargetForWildfire", auto)
        self.assertIn("KeepTargetForMudra", auto)
        self.assertIn("Plugin.AutoTargetPriority", auto)

    def test_persistence_is_per_job_and_uses_the_same_effective_priority(self):
        configuration = (PLUGIN / "Configuration.cs").read_text()
        plugin = (PLUGIN / "Plugin.cs").read_text()
        write_path = configuration.split("internal void SetTargetPriorityFor(", 1)[1].split(
            "internal bool TrueNorthFor", 1
        )[0]
        self.assertIn("TargetPriorityByJob[job] = priority", write_path)
        self.assertIn("Save();", write_path)
        self.assertIn("XaiverJobOptions.ValidPriority(priority)", plugin)
        self.assertIn("config.SetTargetPriorityFor(job, priority)", plugin)
        self.assertIn("skillConfiguration?.TargetPriorityFor(ObjectTable.LocalPlayer?.ClassJob.RowId ?? 0)", plugin)
