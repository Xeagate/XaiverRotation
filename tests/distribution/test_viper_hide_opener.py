import unittest
from pathlib import Path
ROOT=Path(__file__).resolve().parents[2]/'src'/'DalamudPlugin'
UI=(ROOT/'JobCombatOptionsWindow.cs').read_text()

class ViperHideOpener(unittest.TestCase):
    def test_opener_hidden_only_from_floating_overlay_and_same_cell_reserved(self):
        block=UI.split('else if (row == Viper)',1)[1].split('else if (row == Samurai)',1)[0]
        self.assertIn('if (!floatingOverlay)\n                AddViper(XaiverViperQuickOption.Opener, "啟用起手"',block)
        self.assertIn('Describe(XaiverViperQuickOption.Opener, "啟用起手", cfg => cfg.ViperQuickOptions)',block)
        self.assertIn('if (!describeOnly) Add("", () => ImGui.TableNextColumn());',block)
        for label in ('遠離飛蛇之牙','飛蛇之尾','傾瀉資源','祖靈降臨','蛇靈氣','強碎靈蛇'):
            self.assertIn(f'"{label}"',block)
        self.assertIn('XaiverMeleeCombatOverlayLayout.SwapCommonSlots(row,buttons)',UI)
        engine=(ROOT/'PvE'/'MeleeAutoRotation.cs').read_text()
        self.assertIn('XaiverViperQuickOption.Opener',engine)

if __name__=='__main__':unittest.main()
