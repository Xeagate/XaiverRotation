from pathlib import Path
import unittest

SRC = Path(__file__).resolve().parents[2] / "src/DalamudPlugin"


class BossModNativeDisplay(unittest.TestCase):
    def test_localized_panel_can_open_native_settings_and_control_display(self):
        panel = (SRC / "XaiverBossModAiWindow.cs").read_text()
        self.assertIn('ImGui.BeginTabItem("雷達與提示")', panel)
        self.assertIn('ImGui.Button("開啟 BossMod Reborn 原生設定")', panel)
        self.assertIn('("ShowDemo", "顯示測試雷達與提示")', panel)
        self.assertIn("bossMod.TryWriteDisplayOption(field, next)", panel)
        plugin = (SRC / "Plugin.cs").read_text()
        self.assertIn("internal static bool TryOpenBossModNativeSettings()", plugin)
        self.assertIn('CommandManager.ProcessCommand("/bmr")', plugin)
