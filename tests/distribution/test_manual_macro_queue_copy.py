import unittest
from pathlib import Path

PLUGIN = Path(__file__).resolve().parents[2] / 'src' / 'DalamudPlugin'


class ManualMacroQueueCopyTests(unittest.TestCase):
    def test_general_and_queue_render_shared_experimental_control(self):
        for name in ('SettingsWindow.cs', 'StatusWindow.cs'):
            with self.subTest(window=name):
                source = (PLUGIN / name).read_text(encoding='utf-8')
                self.assertIn('DrawManualMacroQueue?.Invoke();', source)
                self.assertNotIn('ImGui.Checkbox("手動技能巨集', source)
        plugin = (PLUGIN / 'Plugin.cs').read_text(encoding='utf-8')
        for window in ('settingsWindow', 'statusWindow'):
            self.assertIn(f'{window}.DrawManualMacroQueue = DrawManualMacroQueue;', plugin)
        shared = (PLUGIN / 'XaiverManualMacroQueuePanel.cs').read_text(encoding='utf-8')
        self.assertIn('手動技能巨集使用遊戲佇列（試驗性）', shared)
        self.assertIn('只支援 PvE 的一般技能', shared)
        self.assertIn('不改冷卻、動畫鎖或優先順序', shared)
        self.assertIn('已保留遊戲原本的操作', shared)
