import json
import pathlib
import unittest
import xml.etree.ElementTree as ET

ROOT = pathlib.Path(__file__).resolve().parents[2]
PLUGIN = ROOT / "src" / "DalamudPlugin"
RESOURCE = "Xaiver.Dalamud.Assets.UcobPldStGaruda.json"
FIXTURE = ROOT / "examples" / "ucob-pld-st-garuda-conditional-v4.json"


class UcobStBuiltin(unittest.TestCase):
    def test_explicit_builtin_action_and_general_load_remain_separate(self):
        project = ET.parse(PLUGIN / "XaiverRotation.Dalamud.csproj")
        entry, = (e for e in project.iter("EmbeddedResource") if e.get("LogicalName") == RESOURCE)
        self.assertEqual((PLUGIN / entry.get("Include")).resolve(), FIXTURE)
        plan = json.loads(FIXTURE.read_text(encoding="utf-8"))
        self.assertEqual(plan["Meta"]["JobId"], 19)
        self.assertEqual(plan["Meta"]["TerritoryId"], 733)
        self.assertEqual(plan["xaiverUcobPldStMitigation"], 4)
        self.assertEqual(plan["xaiverUcobPldStMornOrdinals"], [1])
        self.assertEqual(plan["xaiverRaidBindings"][0]["TriggerActionId"], 9964)
        panel = (PLUGIN / "ActionTimelineWindow.cs").read_text(encoding="utf-8")
        self.assertIn('ImGui.Button("載入並啟用絕巴哈騎士 ST 軸")', panel)
        explicit = panel.split("private void LoadAndEnableBundledUcob()", 1)[1].split("internal void CancelBundled", 1)[0]
        self.assertIn("LoadBundledUcobPldSt()", explicit)
        self.assertIn("SavedUcobStConsent = new(owner, builtInHash)", explicit)
        self.assertNotIn("TerritoryType !=", explicit)
        generic = panel.split("private bool LoadPlan(", 1)[1].split("private void UnloadPlan", 1)[0]
        self.assertIn("if (!bundled) CancelBundledUcobConsent(stopPlayback: false);", generic)
        self.assertNotIn("EnableUcobPldStAutoMitigation", generic)
        unload = panel.split("private void UnloadPlan()", 1)[1].split("private void StopOldOpener", 1)[0]
        self.assertIn("CancelBundledUcobConsent(stopPlayback: false);", unload)
        self.assertIn("playback.Unload();", unload)
        host = (PLUGIN / "Plugin.cs").read_text(encoding="utf-8")
        self.assertIn("actionTimeline.TryRestoreBundledUcob();", host)
        self.assertIn("? actionTimeline.HasSavedBundledConsent : actionTimeline.IsOpen;", host)
        self.assertIn("actionTimeline.CancelBundledUcobConsent(stopPlayback: false);", host)
