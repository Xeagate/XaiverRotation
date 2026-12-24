from pathlib import Path
import unittest

SRC = Path(__file__).resolve().parents[2] / "src/DalamudPlugin"


class BossModNativeDisplay(unittest.TestCase):
    def test_localized_panel_can_open_native_settings_and_control_display(self):
        panel = (SRC / "XaiverBossModAiWindow.cs").read_text()
        self.assertIn('ImGui.BeginTabItem("雷達與提示", requestedPane == Pane.Radar', panel)
        self.assertIn('ImGui.Button("開啟 BossMod Reborn 原生設定")', panel)
        self.assertIn('ImGui.BeginTabItem("移動與身位", requestedPane == Pane.Movement', panel)
        self.assertLess(panel.index('bossMod.TryWriteDisplayOption(field, next)'),
                        panel.index('ImGui.CollapsingHeader("相容性備援：原生設定")'))
        self.assertIn("requestedPane = Pane.Radar;", panel)
        self.assertIn("requestedPane = Pane.Movement;", panel)
        self.assertIn('("ShowDemo", "顯示測試雷達與提示")', panel)
        self.assertIn("bossMod.TryWriteDisplayOption(field, next)", panel)
        plugin = (SRC / "Plugin.cs").read_text()
        self.assertIn("internal static bool TryOpenBossModNativeSettings()", plugin)
        self.assertIn("activeBossModAiWindow?.OpenMovement();", plugin)
        self.assertIn("statusWindow.ToggleBossModAi = bossModAiWindow.ToggleDisplay;", plugin)
        self.assertIn("XaiverBossModRoute.Command(id, false)", plugin)
        self.assertIn("CommandManager.ProcessCommand(command)", plugin)
