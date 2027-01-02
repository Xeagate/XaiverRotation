import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2] / "src" / "DalamudPlugin"
STATUS = (ROOT / "StatusWindow.cs").read_text(encoding="utf-8")
SURFACE = (ROOT / "XaiverWindowSurface.cs").read_text(encoding="utf-8")


class StatusResizeFeedback(unittest.TestCase):
    def test_scrollbar_cannot_feed_back_into_next_frames_logo_height(self):
        # Reproduce the observed 145/129 pixel square-logo alternation under a fixed
        # window height. ImGui decides child scrollbars from prior-frame content.
        # All other menu widgets consume the same vertical space in this fixture.
        nav = STATUS.split('var showNavigation =', 1)[1].split('if (showNavigation)', 1)[0]
        fixed_reservation = 'ImGuiWindowFlags.AlwaysVerticalScrollbar' in nav
        for other_height in (260, 360, 500):
            for room in range(129, 146):
                viewport = other_height + room
                scrollbar = False
                logo_sizes = []
                for _ in range(8):
                    reserved = fixed_reservation or scrollbar
                    logo = 145 - (16 if reserved else 0)
                    logo_sizes.append(logo)
                    scrollbar = other_height + logo > viewport
                self.assertEqual(len(set(logo_sizes[-4:])), 1,
                    f'viewport={viewport}, unstable logo trajectory={logo_sizes}')

    def test_root_and_children_have_independent_scrolling(self):
        self.assertIn('Flags |= ImGuiWindowFlags.NoBackground | ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse', STATUS)
        nav = STATUS.split('var showNavigation =', 1)[1].split('if (showNavigation)', 1)[0]
        page = STATUS.split('BeginRegion("XaiverPage"', 1)[1].split('var pageInk', 1)[0]
        logo = STATUS.split('BeginRegion("XaiverBrand"', 1)[1].split('try', 1)[0]
        self.assertIn('AlwaysVerticalScrollbar', nav)
        self.assertIn('AlwaysVerticalScrollbar', page)
        self.assertIn('HorizontalScrollbar', page)
        self.assertIn('NoScrollbar', logo)
        self.assertIn('NoScrollWithMouse', logo)
        self.assertIn('ImGuiWindowFlags windowFlags = ImGuiWindowFlags.None', SURFACE)
        self.assertIn('ImGui.BeginChild(id, size, border, windowFlags)', SURFACE)
        self.assertIn('ImGui.BeginChild(id, size, border || translucent, windowFlags)', SURFACE)


if __name__ == '__main__':
    unittest.main()
