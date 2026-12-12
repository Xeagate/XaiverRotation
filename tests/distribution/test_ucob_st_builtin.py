import json
import pathlib
import unittest
import xml.etree.ElementTree as ET

ROOT = pathlib.Path(__file__).resolve().parents[2]
PLUGIN = ROOT / "src" / "DalamudPlugin"
FIXTURE = ROOT / "examples" / "ucob-pld-st-garuda-conditional-v4.json"


class UcobStExternal(unittest.TestCase):
    def test_editable_fixture_is_not_embedded(self):
        project = ET.parse(PLUGIN / "XaiverRotation.Dalamud.csproj")
        self.assertFalse(any("ucob-pld-st" in str(e.attrib).lower() or "UcobPldStGaruda" in str(e.attrib)
                             for e in project.getroot().iter()))
        plan = json.loads(FIXTURE.read_text(encoding="utf-8"))
        self.assertEqual(plan["Meta"]["JobId"], 19)
        self.assertEqual(plan["Meta"]["TerritoryId"], 733)
        self.assertEqual(plan["xaiverUcobPldStMitigation"], 4)

    def test_import_is_inert_and_old_grant_is_revoked(self):
        panel = (PLUGIN / "ActionTimelineWindow.cs").read_text(encoding="utf-8")
        self.assertNotIn("LoadAndEnableBundledUcob", panel)
        self.assertNotIn("載入並啟用絕巴哈騎士 ST 軸", panel)
        self.assertIn("自動跟隨戰鬥（騎士 ST 自動減傷）", panel)
        self.assertEqual(panel.count("EnableUcobPldStAutoMitigation("), 1)
        load = panel.split("private bool LoadPlan(", 1)[1].split("private void UnloadPlan", 1)[0]
        self.assertNotIn("EnableUcobPldStAutoMitigation", load)
        host = (PLUGIN / "Plugin.cs").read_text(encoding="utf-8")
        self.assertNotIn("TryRestoreBundledUcob", host)
        self.assertIn("Configuration.SavedUcobStConsent = default;", host)
        self.assertIn("var scopedPanelOpen = actionTimeline.IsOpen;", host)
