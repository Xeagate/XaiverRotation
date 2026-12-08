from pathlib import Path
import unittest

SRC = Path(__file__).resolve().parents[2] / 'src/DalamudPlugin'


class FloatingChromeClip(unittest.TestCase):
    def test_both_windows_draw_full_chrome_without_unclipping_controls(self):
        surface = (SRC / 'XaiverWindowSurface.cs').read_text()
        floating = (SRC / 'FloatingControlWindow.cs').read_text()
        combat = (SRC / 'JobCombatOptionsWindow.cs').read_text()
        self.assertIn('DrawGlass(appearance, .75f, fullChrome: true)', combat)
        self.assertIn('using var chrome = XaiverWindowSurface.OpenWindowChromeClip(draw);',
                      floating.split('private void DrawFrame', 1)[1].split('private void DrawCompactRow', 1)[0])
        self.assertIn('Vector2.Max(start, viewport.Pos)', surface)
        self.assertIn('Vector2.Min(end, viewport.Pos + viewport.Size)', surface)
        self.assertIn('draw.PushClipRect(min, max, false)', surface)
        self.assertIn('draw.PushClipRect(new Vector2(start.X, bodyY), end, true)', surface)
        self.assertIn('if (Active) draw.PopClipRect()', surface)
        self.assertNotIn('GetForegroundDrawList', surface)
