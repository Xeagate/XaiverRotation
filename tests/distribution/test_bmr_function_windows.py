import re
import unittest
from pathlib import Path

SRC = (Path(__file__).resolve().parents[2] / "src/DalamudPlugin/XaiverBossModAiWindow.cs").read_text(encoding="utf-8")


class BmrFunctionWindowsTests(unittest.TestCase):
    def test_directory_links_the_translated_local_pages(self):
        self.assertIn('ImGui.BeginTabItem("功能視窗"', SRC)
        directory = SRC.split("private void DrawWindowsDirectory()", 1)[1].split("private void DrawNativeWindowButton", 1)[0]
        for pane in ("Radar", "Movement", "Encounter"):
            self.assertIn(f"requestedPane = Pane.{pane}", directory)
        self.assertIn("原生視窗與原始提示由 BossMod Reborn 決定語言", directory)
        self.assertIn("Supported Fights", directory)

    def test_native_routes_are_ui_only_and_explicit(self):
        dispatch = SRC.split("private void DrawNativeWindowButton", 1)[1].split("private void DrawNativeDisplay", 1)[0]
        self.assertEqual(re.findall(r'NativeWindow\.\w+ => \("([^"]+)", "([^"]+)"\)', dispatch), [
            ("/bmr", "/bmr"),
            ("/bmr", "/bmr ar ui"),
            ("/bmrai", "/bmrai ui"),
            ("/bmr", "/bmr r"),
        ])
        self.assertIn("installed && Plugin.CommandManager.Commands.ContainsKey(route.Item1)", dispatch)
        self.assertIn("if (!ImGui.Button(label) || !available) return;", dispatch)
        self.assertIn("ProcessCommand(route.Item2)", dispatch)
        self.assertNotIn("SendBossModAiCommand", dispatch)
