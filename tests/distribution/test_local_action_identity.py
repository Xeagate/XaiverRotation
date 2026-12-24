"""The current-client PvE loader is independent of both English and UI display labels."""
from pathlib import Path
import re
import unittest

ROOT = Path(__file__).resolve().parents[2]


class LocalActionIdentity(unittest.TestCase):
    def test_each_adapter_uses_local_pinned_rows_not_ui_labels(self):
        filenames = ["TankAutoRotation", "HealerAutoRotation", "MeleeAutoRotation",
                     "RangedLivePreview", "MachinistAutoRotation", "CasterAutoRotation"]
        for cls in filenames:
            with self.subTest(adapter=cls):
                source = (ROOT / f"src/DalamudPlugin/PvE/{cls}.cs").read_text()
                self.assertNotIn("ClientLanguage.English", source)
                self.assertIn("XaiverLocalActionRows.KnownPveRows()", source)
        loader = (ROOT / "src/DalamudPlugin/XaiverLocalActionRows.cs").read_text()
        self.assertIn("GetExcelSheet<GameAction>()", loader)
        self.assertIn("TryGetRow(id", loader)
        resolver = loader.split("internal static string? Key", 1)[1]
        self.assertNotIn("Name.ToString", resolver)
        self.assertNotIn("UiZhTw", resolver)
        self.assertIn("Key(row) ?? row.Name.ToString()", loader)
        for filename in ("XaiverSkillPanel.cs", "ActionTimelineWindow.cs", "XaiverTimelineEditorPanel.cs"):
            display = (ROOT / "src/DalamudPlugin" / filename).read_text()
            self.assertIn("XaiverLocalActionRows.DisplayName(", display)

    def test_feed_keeps_the_same_plugin_identity(self):
        project = (ROOT / "src/DalamudPlugin/XaiverRotation.Dalamud.csproj").read_text()
        self.assertIn("<AssemblyName>XaiverRotation</AssemblyName>", project)
        self.assertIn("<Name>Xaiver Rotation</Name>", project)

    def test_known_transformations_and_dance_rows_are_present(self):
        pins = (ROOT / "src/RotationEngine/PvE/XaiverPveActionIdentity.cs").read_text()
        actual = {int(i): int(category) for i, category in re.findall(
            r"\[(\d+)\] = \([^,]+, (\d+),", pins)}
        for path in ("XaiverTankActionRows.cs", "XaiverCasterActionBindings.cs"):
            checks = (ROOT / f"src/RotationEngine/PvE/{path}").read_text()
            for row, cat in re.findall(r"\(\d+, (\d+), (\d+)[,)]", checks):
                self.assertEqual(actual.get(int(row)), int(cat), (path, row))
        for row in (15999, 16000, 16001, 16002, 16003, 16192, 16004, 16196, 33218):
            self.assertEqual(actual.get(row), 150, row)
