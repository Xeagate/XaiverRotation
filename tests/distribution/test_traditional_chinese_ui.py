"""Guard the plugin's fixed UI labels against missing Unicode ranges."""
from pathlib import Path
import re
import unittest

SRC = Path(__file__).resolve().parents[2] / "src"
PLUGIN = SRC / "DalamudPlugin"


class TraditionalChineseUi(unittest.TestCase):
    def test_font_registers_ranges_covering_the_fixed_ui(self):
        text = (PLUGIN / "UiZhTw.cs").read_text(encoding="utf-8")
        ranges = [(int(start, 16), int(length, 16)) for start, length in
                  re.findall(r"new\(0x([\da-f]+), 0x([\da-f]+)\)", text)]
        self.assertTrue(ranges)
        source_paths = (path for area in (PLUGIN, SRC / "RotationEngine")
                        for path in area.rglob("*.cs") if not {"bin", "obj"}.intersection(path.parts))
        strings = "".join(path.read_text(encoding="utf-8") for path in source_paths)
        strings = re.sub(r"\\u([\da-fA-F]{4})", lambda match: chr(int(match[1], 16)), strings)
        # Scan fixed text and symbols in nested panels and in engine diagnostics.
        # Ignore BOM (input normalization in the parsers) and automatic whitespace.
        visible = {c for c in strings if ord(c) > 127 and c != "\ufeff" and not c.isspace()}
        self.assertIn("\u2500", visible)
        self.assertIn("\u25cf", visible)
        missing = {c for c in visible if not any(low <= ord(c) < low + count for low, count in ranges)}
        self.assertFalse(missing, f"UI text outside the registered font ranges: {sorted(missing)}")

    def test_font_registers_typography_used_by_imported_timeline_labels(self):
        text = (PLUGIN / "UiZhTw.cs").read_text(encoding="utf-8")
        ranges = [(int(start, 16), int(length, 16)) for start, length in
                  re.findall(r"new\(0x([\da-f]+), 0x([\da-f]+)\)", text)]
        # Note outlines, dividers, phonetic annotation, and CJK stroke labels
        # are user input, so the fixed C# string inventory alone misses them.
        for codepoint in (0x2502, 0x2514, 0x25CB, 0x25B3, 0x31A0, 0x31C0, 0x31F0):
            with self.subTest(codepoint=f"U+{codepoint:04X}"):
                self.assertTrue(any(low <= codepoint < low + count for low, count in ranges))

    def test_machinist_simulation_diagnostics_are_localized(self):
        text = (PLUGIN / "UiZhTw.cs").read_text(encoding="utf-8")
        planner = (SRC / "RotationEngine/Jobs/PhysicalRanged/MCH/XaiverMachinistPlanner.cs")
        body = planner.read_text(encoding="utf-8")
        body = body[body.index("var aoe = options.AutoAoE") : body.index("return new(gcd, ogcd")]
        reasons = set(re.findall(r'(?<!\$)"([A-Z][^"\n]+\.)"', body))
        self.assertGreaterEqual(len(reasons), 15)
        keys = set(re.findall(r'\["([^"]+)"\]\s*=', text.split("LookFamilies", 1)[0]))
        self.assertEqual(reasons - keys, set())

    def test_action_labels_do_not_have_duplicate_keys(self):
        text = (PLUGIN / "UiZhTw.cs").read_text(encoding="utf-8")
        block = text.split("LookFamilies", 1)[0]
        keys = re.findall(r'\["([^"]+)"\]\s*=', block)
        self.assertEqual(len(set(keys)), len(keys))


if __name__ == "__main__":
    unittest.main()
