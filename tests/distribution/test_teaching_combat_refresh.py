from pathlib import Path
import re
import unittest

ROOT = Path(__file__).resolve().parents[2]


class TeachingCombatRefreshTests(unittest.TestCase):
    def test_fast_poll_shared_by_all_adapters_and_not_used_for_ai(self):
        source = (ROOT / "src/DalamudPlugin/XaiverTeachingPreview.cs").read_text(encoding="utf-8")
        self.assertIn("if (waitingOnNativeState && !blocked) refreshAt = 0;", source)
        self.assertLess(source.index("refreshAt = now + XaiverActionCadence.PreviewPollMilliseconds;"),
                        source.index("planner = kind switch"))
        adapters = re.findall(r"XaiverPveAdapterKind\.(\w+) => new", source)
        self.assertEqual(set(adapters), {"Machinist", "Tank", "Ranged", "Melee", "Caster", "Healer"})

    def test_await_confirmation_preserves_gate_and_immediate_refresh(self):
        source = (ROOT / "src/DalamudPlugin/XaiverTeachingPreview.cs").read_text(encoding="utf-8")
        confirmed = source.split("if (completedSequence !=", 1)[1].split("var submitted", 1)[0]
        self.assertIn("suggestion.Clear();", confirmed)
        self.assertIn("refreshAt = 0;", confirmed)
        self.assertLess(source.index("XaiverActionCadence.WaitingForConfirmation"), source.index("refreshAt = now + XaiverActionCadence.PreviewPollMilliseconds;"))
        self.assertIn("Plugin.RunTeachingProbe", source)

    def test_diagnostics_distinguish_planning_from_the_visible_hotbar(self):
        root = ROOT / "src/DalamudPlugin"
        plugin = (root / "Plugin.cs").read_text(encoding="utf-8")
        preview = (root / "XaiverTeachingPreview.cs").read_text(encoding="utf-8")
        hotbars = (root / "XaiverTeachingHotbars.cs").read_text(encoding="utf-8")
        self.assertIn("Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds", preview)
        self.assertIn("LastConfirmationMilliseconds = now - pendingAt;", preview)
        self.assertIn("teachingVisibleSlot = XaiverTeachingHotbars.Draw", plugin)
        self.assertLess(hotbars.index("if (!highlight) continue;"), hotbars.index("matched = true;"))
