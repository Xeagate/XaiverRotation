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
        # Upstream LineBreaker uses U+2E80 as a numeric width-measurement boundary,
        # not a drawn label. Keep its original source intact without changing the host atlas.
        strings = strings.replace(r"private const char FirstWide = '\u2E80';", "")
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

    def test_font_registers_ligatures_and_macrons_for_client_names(self):
        text = (PLUGIN / "UiZhTw.cs").read_text(encoding="utf-8")
        ranges = [(int(start, 16), int(length, 16)) for start, length in
                  re.findall(r"new\(0x([\da-f]+), 0x([\da-f]+)\)", text)]
        for name in ("Œil", "cœur", "Ōgi Namikiri", "Tōkyō"):
            with self.subTest(name=name):
                self.assertTrue(all(any(low <= ord(c) < low + count for low, count in ranges) for c in name))

    def test_narrow_status_rows_wrap_the_label_and_the_value(self):
        text = (PLUGIN / "XaiverGameStatusPanel.cs").read_text(encoding="utf-8")
        pair = text.split("private static void Pair(", 1)[1].split("private static string JobName", 1)[0]
        self.assertIn("ImGui.TextWrapped(label)", pair)
        self.assertIn("ImGuiCol.TextDisabled", pair)
        self.assertIn("ImGui.TextWrapped(value)", pair)
        self.assertLess(pair.index("ImGui.TextWrapped(label)"), pair.index("ImGui.SameLine"))
        self.assertIn("labelWidth + valueWidth + gap * 2 <= available", pair)
        self.assertIn("ImGui.TextUnformatted(value)", pair)
        self.assertIn("!value.Any(char.IsWhiteSpace)", pair)

    def test_machinist_simulation_diagnostics_are_localized(self):
        text = (PLUGIN / "UiZhTw.cs").read_text(encoding="utf-8")
        planner = (SRC / "RotationEngine/Jobs/PhysicalRanged/MCH/XaiverMachinistPlanner.cs")
        body = planner.read_text(encoding="utf-8")
        body = body[body.index("var aoe = options.AutoAoE") : body.index("return new(gcd, ogcd")]
        reasons = set(re.findall(r'(?<!\$)"([A-Z][^"\n]+\.)"', body))
        self.assertGreaterEqual(len(reasons), 15)
        keys = set(re.findall(r'\["([^"]+)"\]\s*=', text.split("LookFamilies", 1)[0]))
        self.assertEqual(reasons - keys, set())

    def test_atlas_can_display_supported_timing_and_check_symbols_in_notes(self):
        text = (PLUGIN / "UiZhTw.cs").read_text(encoding="utf-8")
        ranges = [(int(start, 16), int(length, 16)) for start, length in
                  re.findall(r"new\(0x([\da-f]+), 0x([\da-f]+)\)", text)]
        for codepoint in (0x2212, 0x2264, 0x2265, 0x2713, 0x0301):
            with self.subTest(codepoint=hex(codepoint)):
                self.assertTrue(any(lo <= codepoint < lo + count for lo, count in ranges))

    def test_resource_caption_uses_wrapped_text_when_bar_is_too_small(self):
        text = (PLUGIN / "XaiverWindowSurface.cs").read_text(encoding="utf-8")
        bar = text.split("internal static void ResourceBar(", 1)[1].split("internal static void DrawGlass(", 1)[0]
        self.assertIn("ImGui.CalcTextSize(label).X", bar)
        self.assertIn("ImGui.GetContentRegionAvail().X", bar)
        self.assertIn("captionAbove ? string.Empty : label", bar)
        self.assertIn("ImGui.TextWrapped(label)", bar)

    def test_small_control_job_and_status_wrap_if_the_inline_pair_cannot_fit(self):
        text = (PLUGIN / "ControlWidgets.cs").read_text(encoding="utf-8")
        header = text.split("public static void Header(", 1)[1].split("public static void GcdBar(", 1)[0]
        self.assertIn("ImGui.CalcTextSize(jobName).X", header)
        self.assertIn("ImGui.CalcTextSize(status).X", header)
        self.assertIn("ImGui.GetContentRegionAvail().X", header)
        self.assertIn("ImGui.TextWrapped(status)", header)
        self.assertIn("ImGuiCol.TextDisabled", header)

    def test_skill_search_normalizes_full_width_input_and_localized_aliases(self):
        labels = (PLUGIN / "UiZhTw.cs").read_text(encoding="utf-8")
        self.assertIn("value.Trim().Normalize(NormalizationForm.FormKC)", labels)
        panel = (PLUGIN / "XaiverSkillPanel.cs").read_text(encoding="utf-8")
        self.assertIn("var query = UiZhTw.SearchKey(search);", panel)
        self.assertIn("s.SearchText.Contains(query, StringComparison.OrdinalIgnoreCase)", panel)
        self.assertIn("UiZhTw.SearchKey(string.Join(", panel)
        self.assertIn("CultureInfo.InvariantCulture", panel)

    def test_decision_card_wraps_long_block_reasons_after_the_bullet(self):
        source = (PLUGIN / "XaiverDecisionPanel.cs").read_text(encoding="utf-8")
        self.assertIn('BulletWrapped(reason is null ? "環境條件：通過"', source)
        bullet = source.split("private static void BulletWrapped(string text)", 1)[1].split("private static void", 1)[0]
        self.assertIn("ImGui.Bullet();", bullet)
        self.assertIn("ImGui.TextWrapped(text);", bullet)

    def test_action_labels_do_not_have_duplicate_keys(self):
        text = (PLUGIN / "UiZhTw.cs").read_text(encoding="utf-8")
        block = text.split("LookFamilies", 1)[0]
        keys = re.findall(r'\["([^"]+)"\]\s*=', block)
        self.assertEqual(len(set(keys)), len(keys))


if __name__ == "__main__":
    unittest.main()
