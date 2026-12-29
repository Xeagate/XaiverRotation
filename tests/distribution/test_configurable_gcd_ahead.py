from pathlib import Path
import unittest
ROOT=Path(__file__).resolve().parents[2]
PLUGIN=ROOT/'src/DalamudPlugin'
class ConfigurableGcdAhead(unittest.TestCase):
    def test_config_ui_and_native_sender_read_same_value(self):
        settings=(PLUGIN/'SettingsWindow.cs').read_text()
        config=(PLUGIN/'Configuration.cs').read_text()
        plugin=(PLUGIN/'Plugin.cs').read_text()
        source=(PLUGIN/'PvE/TankAutoRotation.cs').read_text()
        policy=(ROOT/'src/RotationEngine/XaiverGcdQueueTiming.cs').read_text()
        self.assertIn('DefaultSeconds = .35f',policy)
        self.assertIn('MaxSeconds = .50f',policy)
        self.assertIn('lead <= 0',policy)
        self.assertIn('XaiverGcdQueueTiming.Normalize(value)',config)
        self.assertIn('DrawCombatSubtab("技能銜接", DrawGcdQueueSettings)',settings)
        self.assertIn('GCD 提前送出時間：%.2f 秒',settings)
        self.assertIn('configuration.GcdQueueAheadSeconds = ahead',settings)
        self.assertIn('ImGui.IsItemDeactivatedAfterEdit()) configuration.Save()',settings)
        self.assertIn('configuration.GcdQueueAheadSeconds = XaiverGcdQueueTiming.DefaultSeconds',settings)
        self.assertIn('skillConfiguration?.GcdQueueAheadSeconds ?? XaiverGcdQueueTiming.DefaultSeconds',plugin)
        self.assertEqual(source.count('Plugin.GcdQueueAheadSeconds'),3) # planning, readiness and fresh native submission
        self.assertIn('queueReference == 0 && !XaiverOrdinaryGcdQueue.Active) rejectedActions.Record',source)
