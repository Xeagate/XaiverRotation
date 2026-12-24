"""Guard the native text-to-data conversion entry point and its execution boundary."""
from pathlib import Path
import unittest

ROOT = Path(__file__).resolve().parents[2] / "src"


class PrOpenerTextWiringTests(unittest.TestCase):
    def test_conversion_surface_previews_before_confirming_and_does_not_arm(self):
        main = ROOT / "DalamudPlugin" / "XaiverTimelineEditorPanel.cs"
        panel = (ROOT / "DalamudPlugin" / "XaiverTimelineEditorPanel.OpenerImport.cs").read_text(encoding="utf-8")
        parser = (ROOT / "RotationEngine" / "XaiverPrOpenerText.cs").read_text(encoding="utf-8")
        self.assertIn("DrawPrOpenerImport();", main.read_text(encoding="utf-8"))
        self.assertIn("InputTextMultiline", panel)
        self.assertIn("XaiverPrOpenerText.Parse(prOpenerText", panel)
        self.assertNotIn("ImGui.BeginPopupModal", panel)
        self.assertIn("ReferenceEquals(prOpenerPending, preview)", panel)
        self.assertIn("Reset(preview.Draft);", panel)
        self.assertIn('["executeOpener"] = false;', parser)
        self.assertIn('["importRequiresVerification"] = skill.Verify', parser)
        for source in (panel, parser):
            for unsafe_path in ("Compile(", "CSharpScript", "Assembly.Load", "Process.Start", "UseAction(", ".Arm("):
                self.assertNotIn(unsafe_path, source)
