"""Small regression tripwire for confirmed Simplified Chinese leaks, not a language detector."""
import json
import re
import subprocess
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
# Keep shared Traditional forms (e.g. 群、秘、后 in official action names) out of
# this list. The escapes describe forbidden literal characters without adding
# the characters to the tracked files that this test checks.
KNOWN_LEAKS = str.maketrans({
    "\u60ac": "懸", "\u8ba4": "認", "\u5bfc": "導", "\u6b8b": "殘",
    "\u5173": "關", "\u542f": "啟", "\u9875": "頁", "\u663e": "顯",
    "\u9009": "選", "\u9879": "項", "\u8bbe": "設", "\u4f20": "傳", "\u7b80": "簡",
    "\u8bd1": "譯", "\u9519": "錯", "\u9a8c": "驗", "\u6218": "戰",
    "\u6d4b": "測", "\u72ec": "獨", "\u6570": "數", "\u636e": "據",
    "\u6837": "樣", "\u6863": "檔", "\u7ebf": "線", "\u673a": "機",
    "\u951a": "錨", "\u8f74": "軸", "\u8bfb": "讀", "\u8f7d": "載",
    "\u6267": "執", "\u95f4": "間", "\u65f6": "時", "\u56fe": "圖",
    "\u6807": "標", "\u672f": "術", "\u7f29": "縮", "\u51fb": "擊",
    "\u5f39": "彈", "\u5f00": "開", "\u949f": "鐘", "\u7ea7": "級",
    "\u6362": "換", "\u5bf9": "對", "\u8bf7": "請", "\u4ece": "從",
    "\u4e3a": "為", "\u8fdb": "進", "\u955c": "鏡", "\u56f4": "圍",
    "\u56e2": "團", "\u6001": "態", "\u8fde": "連", "\u89e6": "觸",
    "\u7f13": "緩",
})


class TraditionalChineseStrings(unittest.TestCase):
    def test_confirmed_simplified_characters_do_not_return_to_tracked_utf8(self):
        names = subprocess.check_output(["git", "ls-files", "-z"], cwd=ROOT).decode().split("\0")
        findings = []
        for name in filter(None, names):
            path = ROOT / name
            try:
                source = path.read_text(encoding="utf-8")
            except UnicodeDecodeError:
                continue
            for number, line in enumerate(source.splitlines(), 1):
                if line.translate(KNOWN_LEAKS) != line:
                    findings.append(f"{name}:{number}: {line.strip()[:100]}")
        self.assertEqual(findings, [], "Use Traditional Chinese; encode a legacy input token separately.")

    def test_common_terms_flag_simplified_text_but_keep_valid_traditional_forms(self):
        self.assertEqual("\u542f用\u9009\u9879，\u6570\u636e\u6821\u9a8c"
                         .translate(KNOWN_LEAKS), "啟用選項，數據校驗")
        official = "群山隆起、后型自走人偶、神秘環"
        self.assertEqual(official.translate(KNOWN_LEAKS), official)

    def test_official_names_keep_pve_and_pvp_separate(self):
        source = (ROOT / "src/DalamudPlugin/UiZhTw.OfficialActionNames.cs").read_text(encoding="utf-8")
        pve, pvp = source.split("OfficialPvpActionNames", 1)
        for title, expected in (
            ("Double Check", "雙將"), ("Automaton Queen", "后型自走人偶"),
            ("Excavator", "掘地飛輪"), ("Blazing Shot", "烈焰彈"), ("Writhing Snap", "飛蛇之牙"),
            ("Fan Dance", "扇舞・序"),
        ):
            self.assertIn(f'["{title}"] = "{expected}"', pve)
        self.assertIn('["Fan Dance"] = "扇舞"', pvp)
        self.assertIn(r'["Shade Shift"] = "\u6B8B影"', pve)
        self.assertEqual(len(re.findall(r'^        \[', pve, flags=re.M)), 878)
        self.assertEqual(len(re.findall(r'^        \[', pvp, flags=re.M)), 316)
        for lane in (pve, pvp):
            keys = re.findall(r'^        \["([^"]+)"\]', lane, flags=re.M)
            self.assertEqual(len(keys), len({key.upper() for key in keys}))
            self.assertIn("new(StringComparer.OrdinalIgnoreCase)", lane)
        locale = (ROOT / "src/DalamudPlugin/UiZhTw.cs").read_text(encoding="utf-8")
        self.assertLess(locale.index("OfficialPveActionNames.TryGetValue"), locale.index("Labels.TryGetValue"))
        panel = (ROOT / "src/DalamudPlugin/PvP/XaiverPvpPanel.cs").read_text(encoding="utf-8")
        self.assertIn("UiZhTw.PvpLabel(a.Name.ToString(), clientName)", panel)

    def test_unknown_pvp_actions_do_not_reuse_pve_action_translations(self):
        ui = ROOT / "src/DalamudPlugin"
        text = (ui / "UiZhTw.cs").read_text(encoding="utf-8")
        pvp_label = text.split("internal static string PvpLabel(", 1)[1].split("internal static string", 1)[0]
        self.assertIn("OfficialPvpActionNames.TryGetValue", pvp_label)
        self.assertNotIn(" : Label(value)", pvp_label)
        self.assertIn(" : clientName ?? value", pvp_label)
        panel = (ui / "PvP/XaiverPvpPanel.cs").read_text(encoding="utf-8")
        self.assertIn("clientSheet.TryGetRow(a.RowId", panel)

    def test_bundled_opener_retains_numeric_ids(self):
        plan = json.loads((ROOT / "docs/examples/timeline/xaiver-mch-level100-auto-opener.json").read_text(encoding="utf-8"))
        self.assertEqual([row["actionId"] for row in plan["opener"]][:5], [16500, 16498, 25788, 36981, 36982])
        self.assertEqual(plan["opener"][3]["gcd"], "掘地飛輪")
        self.assertEqual(plan["opener"][3]["weaves"][0]["actionId"], 16501)
        self.assertIn("后型自走人偶", plan["opener"][3]["weaves"][0]["name"])
