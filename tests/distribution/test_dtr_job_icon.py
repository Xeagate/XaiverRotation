from pathlib import Path
import re
import unittest


class DtrJobIcon(unittest.TestCase):
    src = Path(__file__).resolve().parents[2] / "src/DalamudPlugin"

    def test_the_native_entry_uses_the_live_job_even_when_mode_does_not_change(self):
        plugin = (self.src / "Plugin.cs").read_text()
        method = plugin.split("private void UpdateSystemIndicator", 1)[1].split("private ", 1)[0]
        self.assertIn("ObjectTable.LocalPlayer?.ClassJob.RowId ?? 0", method)
        self.assertRegex(method, r"systemStatus\.Update\([\s\S]*?, job\);")
        status = (self.src / "XaiverSystemStatus.cs").read_text()
        self.assertIn("var current = (prefix, state, icon);", status)
        self.assertIn("if (last != current)", status)
        self.assertIn("last = current", status)

    def test_all_21_combat_jobs_use_native_icons_after_the_label(self):
        status = (self.src / "XaiverSystemStatus.cs").read_text()
        self.assertIn("private static SeString Build", status)
        render = status.split("private static SeString Build", 1)[1].split("private static BitmapFontIcon", 1)[0]
        self.assertIn("new SeStringBuilder().AddText(prefix)", render)
        self.assertIn("builder.AddText(\" \").AddIcon(icon);", render)
        self.assertIn('return builder.AddText($": {state}").Build();', render)
        icons = dict(re.findall(r"(\d+) => BitmapFontIcon\.(\w+)", status))
        self.assertEqual(icons, dict(zip(
            ["19","20","21","22","23","24","25","27","28","30","31","32","33","34","35","37","38","39","40","41","42"],
            "Paladin Monk Warrior Dragoon Bard WhiteMage BlackMage Summoner Scholar Ninja Machinist DarkKnight Astrologian Samurai RedMage Gunbreaker Dancer Reaper Sage Viper Pictomancer".split()
        )))
        self.assertIn("_ => BitmapFontIcon.None", status)
