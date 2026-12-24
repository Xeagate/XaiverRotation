import unittest
from pathlib import Path

PLUGIN = Path(__file__).resolve().parents[2] / 'src' / 'DalamudPlugin'


class ManualMacroQueueCopyTests(unittest.TestCase):
    def test_general_links_to_the_single_canonical_queue_control(self):
        setting = (PLUGIN / 'SettingsWindow.cs').read_text(encoding='utf-8')
        status = (PLUGIN / 'StatusWindow.cs').read_text(encoding='utf-8')
        self.assertNotIn('DrawManualMacroQueue?.Invoke();', setting)
        self.assertIn('OpenQueue?.Invoke();', setting)
        self.assertIn('DrawManualMacroQueue?.Invoke();', status)
        self.assertIn('Navigate(QueuePage);', status)
        for source in (setting, status):
            self.assertNotIn('ImGui.Checkbox("手動技能巨集', source)
        plugin = (PLUGIN / 'Plugin.cs').read_text(encoding='utf-8')
        self.assertNotIn('settingsWindow.DrawManualMacroQueue =', plugin)
        self.assertIn('settingsWindow.OpenQueue = statusWindow.OpenQueue;', plugin)
        self.assertIn('statusWindow.DrawManualMacroQueue = DrawManualMacroQueue;', plugin)
        shared = (PLUGIN / 'XaiverManualMacroQueuePanel.cs').read_text(encoding='utf-8')
        self.assertIn('手動技能巨集使用遊戲佇列（試驗性）', shared)
        self.assertIn('只支援 PvE 的一般技能', shared)
        self.assertIn('不改冷卻、動畫鎖或優先順序', shared)
        self.assertIn('已保留遊戲原本的操作', shared)
