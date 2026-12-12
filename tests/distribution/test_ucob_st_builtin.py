import json
import pathlib
import unittest
import xml.etree.ElementTree as ET

ROOT = pathlib.Path(__file__).resolve().parents[2]
PLUGIN = ROOT / "src" / "DalamudPlugin"
RESOURCE = "Xaiver.Dalamud.Assets.UcobPldStGaruda.json"
FIXTURE = ROOT / "examples" / "ucob-pld-st-garuda-conditional-v4.json"


class UcobStBuiltin(unittest.TestCase):
    def test_built_in_button_uses_validated_fixture_and_import_without_opt_in(self):
        project = ET.parse(PLUGIN / "XaiverRotation.Dalamud.csproj")
        entry, = (e for e in project.iter("EmbeddedResource") if e.get("LogicalName") == RESOURCE)
        self.assertEqual((PLUGIN / entry.get("Include")).resolve(), FIXTURE)
        plan = json.loads(FIXTURE.read_text())
        self.assertEqual(plan["Meta"]["JobId"], 19)
        self.assertEqual(plan["Meta"]["TerritoryId"], 733)
        self.assertEqual(plan["xaiverUcobPldStMitigation"], 4)
        self.assertEqual(plan["xaiverUcobPldStMornOrdinals"], [1])
        self.assertEqual(plan["xaiverRaidBindings"][0]["TriggerActionId"], 9964)
        panel = (PLUGIN / "ActionTimelineWindow.cs").read_text()
        self.assertIn('ImGui.Button("載入內建絕巴哈騎士 ST 軸")', panel)
        loader = panel.split("private void LoadBundledUcobPldSt()", 1)[1].split("private void LoadPlan", 1)[0]
        self.assertIn(RESOURCE, loader)
        self.assertIn("LoadPlan(reader.ReadToEnd())", loader)
        self.assertNotIn("EnableUcobPldStAutoMitigation", loader)
        self.assertNotIn(".Arm(", loader)
        ui_opt_in = panel.index('ImGui.Button(targeted ? "自動跟隨戰鬥（騎士 ST 盾陣／幕簾）"')
        self.assertIn("playback.EnableUcobPldStAutoMitigation(", panel[ui_opt_in:ui_opt_in + 500])
