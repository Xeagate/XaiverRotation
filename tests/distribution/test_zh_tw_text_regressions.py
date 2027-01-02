"""Small regression tripwire for confirmed Simplified Chinese leaks, not a language detector."""
import hashlib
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


# Exact reviewed vendored Japanese originals and documented integration revisions: preserve attribution and pin reviewed bytes.
# A changed or new file is not silently excepted from the host language scan.
VENDORED_ORIGINALS = {
    "src/DalamudPlugin/BuiltInVisualSources/CountdownFlare/Drawing/ArcsLook.cs": "296b2f9c1ac10777908a96fb04cf038c8bac50cbac263a97a069b4c771da3761",
    "src/DalamudPlugin/BuiltInVisualSources/CountdownFlare/Drawing/BreakingWord.cs": "90682ba1b36456d9b360c2fb5bab7e043c4f4fe5a50e77a2f3375c2703a0e247",
    "src/DalamudPlugin/BuiltInVisualSources/CountdownFlare/Drawing/CoreLook.cs": "8b6af5a5f6c57f32e3fd03ffb643ec7f46a88991d224b8276619ab0f59d6dc25",
    "src/DalamudPlugin/BuiltInVisualSources/CountdownFlare/Drawing/CountView.cs": "28e19785c96e3eba13fc73cfb46b69d95c3537afb0990f746c228a02a4d141ff",
    "src/DalamudPlugin/BuiltInVisualSources/CountdownFlare/Drawing/DialLook.cs": "f36c92af781dd2c23d8d09bb301edbb1617c89c307ce9c1f392f75996ca362ef",
    "src/DalamudPlugin/BuiltInVisualSources/CountdownFlare/Drawing/Effects.cs": "ed5264514ad0775ae24ca6f39557cd93f02cb419cf54f52bd83361bfa0ff9ecd",
    "src/DalamudPlugin/BuiltInVisualSources/CountdownFlare/Drawing/Fracture.cs": "7e683bebf75cd9c5b2266f7c19ac56c792f2adc691d648ceff7ae5c6e58f10c5",
    "src/DalamudPlugin/BuiltInVisualSources/CountdownFlare/Drawing/GlyphPainter.cs": "566923abf80a36c503bb284cc6a92e62762047d650ff17ac67649351729a75f7",
    "src/DalamudPlugin/BuiltInVisualSources/CountdownFlare/Drawing/GlyphSheet.cs": "dd9fc31f81205048c2a90f79a69895ce773adc3af6fb8f84878a9a559e7c9615",
    "src/DalamudPlugin/BuiltInVisualSources/CountdownFlare/Drawing/Ink.cs": "3afd4baf4b546784a9a4813b2d163571895b38826c7a1cb20d994c91b44aa644",
    "src/DalamudPlugin/BuiltInVisualSources/CountdownFlare/Drawing/Looks.cs": "30da07570d3fc4fa70066789489d77d8b2f6af875a96d83b01f2e297868546af",
    "src/DalamudPlugin/BuiltInVisualSources/CountdownFlare/Drawing/Motion.cs": "14add5b4c7284f559dd5dfb2615efd9c0651a3ad3626d13b4afcc3123339da99",
    "src/DalamudPlugin/BuiltInVisualSources/CountdownFlare/Drawing/NumberLine.cs": "93e5b619a19b1c6cf91b928a1360f4eecf19cb3fb498e279c31853ee719bb936",
    "src/DalamudPlugin/BuiltInVisualSources/CountdownFlare/Drawing/Outlines.cs": "251413e82219ccadc718c6f01bad8699f2f682e573739a1225c2299290685124",
    "src/DalamudPlugin/BuiltInVisualSources/CountdownFlare/Drawing/Palette.cs": "5e039b3929a860f4f2f61952c3052054319204c93fcb45ea246cf3795c9ecedb",
    "src/DalamudPlugin/BuiltInVisualSources/CountdownFlare/Drawing/PlainNumbers.cs": "d9fecba8ff3cfd5710844e0df9e1ca3ef2ca9bd3f99cd76379a8f68193e4c130",
    "src/DalamudPlugin/BuiltInVisualSources/CountdownFlare/Drawing/QuietLook.cs": "502bf8b4dcf55a57519b6c23c9ac96c511814a8bcfcfaa375852ce1e5af61051",
    "src/DalamudPlugin/BuiltInVisualSources/CountdownFlare/Drawing/RoundLetters.cs": "6e25c35638245384b428349b7c52b4e59bf19a71c61f9950355558562338e344",
    "src/DalamudPlugin/BuiltInVisualSources/CountdownFlare/Drawing/Scene.cs": "4db1eb5168732b14357437085e79857877829534588d7a6a32af0acdd6ec5bf5",
    "src/DalamudPlugin/BuiltInVisualSources/CountdownFlare/Drawing/SheetStore.cs": "ce051830023d4fd6d928bb0063b3e5e0602664492f1261174fdc9d6b3b2891bd",
    "src/DalamudPlugin/BuiltInVisualSources/CountdownFlare/Drawing/SimpleLook.cs": "8c27137d71fd914f169835a123ebedce70f59fb21d0673406782b17c6e67d5b3",
    "src/DalamudPlugin/BuiltInVisualSources/CountdownFlare/Drawing/SlamLook.cs": "92dc1fffeb9631bdf1f7a5e2fd68f731214a6366a2d8fb5e25380a3f6a829a27",
    "src/DalamudPlugin/BuiltInVisualSources/CountdownFlare/Drawing/WordPainter.cs": "5d17097c6e062da9e4c229b9ed362b87f4920b3724970d4facd0690993180fe2",
    "src/DalamudPlugin/BuiltInVisualSources/CountdownFlare/ErrorBreaker.cs": "3bb291c2fe0352593f5a5c474a6564639dffc84fd51cd86af76c333e4c5f188b",
    "src/DalamudPlugin/BuiltInVisualSources/CountdownFlare/Reading/CountReader.cs": "2a4ddaad67e751fbd4b0bdd4c0bf2e4d449785246c79cbf422c98a3edf7ffdb9",
    "src/DalamudPlugin/BuiltInVisualSources/CountdownFlare/Reading/CountTracker.cs": "7b67d7885951b27862345bdbc230946d352f674f9389594e6c01de69348a3e98",
    "src/DalamudPlugin/BuiltInVisualSources/CountdownFlare/Reading/SoundCue.cs": "ac86670502a407416eae8f9d933206324a030bf53ac1cfb0935d8e82077e2c7f",
    "src/DalamudPlugin/BuiltInVisualSources/CountdownFlare/Reading/StandardCount.cs": "9498e325476cad8a7c7be2f930c25c29aa504a081fd94ed41aa87abb19ca0575",
    "src/DalamudPlugin/BuiltInVisualSources/CountdownFlare/Settings.cs": "22ef849d78306715ce85afe6df3b58dd27da66579e4388d858fff50b56cf8f1f",
    "src/DalamudPlugin/BuiltInVisualSources/CountdownFlare/Words.cs": "a6639d5743d83dcd427e4e9c1c1502ef0d571e0b52022cb3ad5abceb7e230390",
    "src/DalamudPlugin/BuiltInVisualSources/DebuffBand/Drawing/ArtStore.cs": "87a125c2a433463bafd1a1710b0b3e29613542093b57cc148251a179dcad74c0",
    "src/DalamudPlugin/BuiltInVisualSources/DebuffBand/Drawing/BandColor.cs": "8e7bc10f7a125be4a615c2818d67c7dd11206ee218bd138c8877e278b9639850",
    "src/DalamudPlugin/BuiltInVisualSources/DebuffBand/Drawing/BandDesign.cs": "39cea40dcac59b82b0a5dc4964507af374ab7007242fa123654e55e67ab8c4fa",
    "src/DalamudPlugin/BuiltInVisualSources/DebuffBand/Drawing/BandList.cs": "7890e0e2009aec0b50161fafa00ea17e708470c5fde83d62dff1fce5ae4cd326",
    "src/DalamudPlugin/BuiltInVisualSources/DebuffBand/Drawing/BandLook.cs": "96ff267c047fe1dcf8f4d5403c2c5e5764929fe46a63153ead4f45614dc71ae1",
    "src/DalamudPlugin/BuiltInVisualSources/DebuffBand/Drawing/BandWords.cs": "4467ee7424429137680e806ce895cf1566595163449f6df543f8035660d803e8",
    "src/DalamudPlugin/BuiltInVisualSources/DebuffBand/Drawing/GearArt.cs": "0d300a0cfaf73420de38d68c95dcddcd072b2886f768e7c6cdced17187a953e9",
    "src/DalamudPlugin/BuiltInVisualSources/DebuffBand/Drawing/GearBand.cs": "244ceb13ca2633a018ee06245255e2093dcbc2b6381ae0587bce5a5021763fb5",
    "src/DalamudPlugin/BuiltInVisualSources/DebuffBand/Drawing/LineBand.cs": "58b77f14e2eca87ec53308cea723715be6fca04190655b5e1a814ee4f6a949cc",
    "src/DalamudPlugin/BuiltInVisualSources/DebuffBand/Drawing/LineBreaker.cs": "e15bf0385c7e9ccfde5d6856317dc2e95947c7c12cebd7b2eb0032b6beedcc75",
    "src/DalamudPlugin/BuiltInVisualSources/DebuffBand/Drawing/ListFonts.cs": "e06146bfa683ddfb74cc4007ed647b23edec1ac09c4f3f253f24a1448d1663be",
    "src/DalamudPlugin/BuiltInVisualSources/DebuffBand/Drawing/Motion.cs": "32b1cfab9f47382b39b2944576375b2951035be56ed473125000b064b3d74d10",
    "src/DalamudPlugin/BuiltInVisualSources/DebuffBand/Drawing/PlateArt.cs": "26ddbc3157b5146e351dd1d9879965335e2c1dceb85d0d757a882f356b693032",
    "src/DalamudPlugin/BuiltInVisualSources/DebuffBand/Drawing/PlateBand.cs": "d10b5b60a42ce6a906b99cfdc0109a1a5fc05fb985e2f2a70ad97057067910f3",
    "src/DalamudPlugin/BuiltInVisualSources/DebuffBand/Drawing/ShrinkScope.cs": "1e65bc24ab4b7d4a07500f9fcbdcb7de6e36d4cc4663c13eddc25ea2bde8803e",
    "src/DalamudPlugin/BuiltInVisualSources/DebuffBand/Drawing/StarArt.cs": "0b12507a47dbfcee66faf0f0b7ea30df773ce5f84a3c14f5a0ace717ea1e741a",
    "src/DalamudPlugin/BuiltInVisualSources/DebuffBand/Drawing/StarBand.cs": "2426591546f57cd1a1d2b729245bdd67e02082e56c934336229f07e1ed7a0e2c",
    "src/DalamudPlugin/BuiltInVisualSources/DebuffBand/ErrorBreaker.cs": "8513a542f16f30fc7daeae35386d42549591696c896323226d3966459fadbeb7",
    "src/DalamudPlugin/BuiltInVisualSources/DebuffBand/Reading/DebuffBook.cs": "d8f9ea2432020f0080d4f7b08c83d21899c86e6ff5343e35cda0e3c54f6cccd4",
    "src/DalamudPlugin/BuiltInVisualSources/DebuffBand/Reading/DebuffReader.cs": "d829aaa8d7e0976b1c6e427f426f5f4629bdcba5bc095280806737158530ed36",
    "src/DalamudPlugin/BuiltInVisualSources/DebuffBand/Reading/DebuffTracker.cs": "dd19451596e1f283bc4e7c4a69c5fea90feba24b874b556fbea1b30bbf34236f",
    "src/DalamudPlugin/BuiltInVisualSources/DebuffBand/Reading/SampleDebuffs.cs": "fa41824aa7ef5c6b2d2d6fd8b0cd5ffceb1c065775677ca17f60a04619eeee51",
    "src/DalamudPlugin/BuiltInVisualSources/DebuffBand/Settings.cs": "ea9463869e0d9716d472730607399adcfdbee7c606dd2e0a581a95b6a0d131bd",
    "src/DalamudPlugin/BuiltInVisualSources/DebuffBand/TimelineCueRows.cs": "9b1e3dd1e00847f0a1d0f7772d4c1627d671563cdfcf2770daff5813b46af3ed",
    "src/DalamudPlugin/BuiltInVisualSources/DebuffBand/TimelineLanePlacement.cs": "fe8a369fdb46c7c5c56f3bc4a123eb51b50ac0c2f5292a579b74ca5654599ef0",
    "src/DalamudPlugin/BuiltInVisualSources/DebuffBand/Words.cs": "cbd2554cc1a9d850b9f168b7b2fcf7582ed841b39023c03fa56af42ba3c93a18",
}

class TraditionalChineseStrings(unittest.TestCase):
    def test_confirmed_simplified_characters_do_not_return_to_tracked_utf8(self):
        names = subprocess.check_output(["git", "ls-files", "-z"], cwd=ROOT).decode().split("\0")
        findings = []
        for name in filter(None, names):
            path = ROOT / name
            if name in VENDORED_ORIGINALS:
                digest = hashlib.sha256(path.read_bytes().replace(b"\r\n", b"\n")).hexdigest()
                if digest != VENDORED_ORIGINALS[name]:
                    findings.append(f"{name}: vendored original changed; review re-import explicitly")
                continue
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
