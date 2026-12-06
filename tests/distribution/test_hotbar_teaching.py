import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2] / "src/DalamudPlugin"


class HotbarTeaching(unittest.TestCase):
    def test_settings_are_in_job_workspace_and_do_not_change_rotation(self):
        ui = (ROOT / "StatusWindow.cs").read_text()
        self.assertIn('DrawJobTab("教學模式", DrawTeachingSettings)', ui)
        panel = ui.split("private void DrawTeachingSettings()", 1)[1].split("private static bool DrawJobTab", 1)[0]
        self.assertIn("TeachingHotbarEnabled = enabled", panel)
        self.assertIn("ColorEdit4", panel)
        self.assertIn("TeachingHighlightColor = XaiverHotbarTeachingPolicy.DefaultColor", panel)
        self.assertNotIn("TrainingMode =", panel)
        self.assertNotIn("StartRotation", panel)
        self.assertNotIn(".Stop(", panel)

    def test_manual_observer_reuses_read_only_submissions_and_automated_hints_survive_acceptance(self):
        plugin = (ROOT / "Plugin.cs").read_text()
        preview = (ROOT / "XaiverTeachingPreview.cs").read_text()
        self.assertIn("Plugin.RunTeachingProbe(", preview)
        self.assertIn("finally { teachingProbeOnly = previous; }", plugin)
        self.assertIn("if (teachingProbeOnly) return true;", plugin)
        self.assertIn("TeachingSuggestion.Observe(entry.Row, entry.Name, entry.Tick)", plugin)
        self.assertIn("active ? autoRotation.ActiveJob : teachingPreview.Job", plugin)
        for forbidden in ("UseAction", "TargetManager.Target =", "autoRotation.Start"):
            self.assertNotIn(forbidden, preview)

    def test_renderer_reads_only_visible_native_game_skill_nodes(self):
        draw = (ROOT / "XaiverTeachingHotbars.cs").read_text()
        for token in ("AddonActionBarX", "AddonActionCross", "AddonActionDoubleCrossBase",
                      "ApparentSlotType", "MatchesAction",
                      "GetAdjustedActionId", "Visible(&icon->AtkResNode)", "draw.AddRect"):
            self.assertIn(token, draw)
        for forbidden in ("UseAction", "PulseActionBarSlot", "IsItemClicked", "SetPosition", "ProcessCommand"):
            self.assertNotIn(forbidden, draw)

    def test_renderer_uses_live_page_and_expanded_cross_side(self):
        draw = (ROOT / "XaiverTeachingHotbars.cs").read_text()
        self.assertIn("expanded->BarTarget : nativeBar->RaptureHotbarId", draw)
        self.assertIn("expanded->UseLeftSide == 0", draw)
        self.assertIn("contents->Hotbars[map]", draw)
        self.assertIn("ResolveSlotIndex(i, expanded != null, rightHalf, hotbar.Slots.Length)", draw)
        self.assertIn("hotbar.Slots[slotIndex]", draw)
        self.assertNotIn("bar.Index", draw)
        self.assertNotIn("hotbar.Slots[i]", draw)
