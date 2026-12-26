import unittest
from pathlib import Path


PLUGIN = Path(__file__).resolve().parents[2] / "src/DalamudPlugin"


class BardSongSettingsWiringTests(unittest.TestCase):
    def test_each_duration_persists_and_reaches_automatic_rotation(self):
        settings = (PLUGIN / "SettingsWindow.cs").read_text(encoding="utf-8")
        configuration = (PLUGIN / "Configuration.cs").read_text(encoding="utf-8")
        preview = (PLUGIN / "PvE/RangedLivePreview.cs").read_text(encoding="utf-8")
        jobs = (PLUGIN / "XaiverJobDefaultsPanel.cs").read_text(encoding="utf-8")
        self.assertIn('if (entry.Code == "BRD")', jobs)
        self.assertIn("SettingsWindow.DrawBardSongSettings(config);", jobs)
        song_settings = settings.split("internal static void DrawBardSongSettings(Configuration configuration)", 1)[1].split("private void DrawGeneral()", 1)[0]
        for key in ("BardMinuetSeconds", "BardBalladSeconds", "BardPaeonSeconds"):
            self.assertIn(f"public int {key}", configuration)
            self.assertIn(f"configuration.{key} =", song_settings)
        self.assertIn("configuration.Save();", song_settings)
        self.assertIn("SongTransition(gauge.Song.ToString(), gauge.LastSong.ToString(), seconds, ready,", preview)
        self.assertIn("Plugin.BardSongDurations, allowDefaultCatchup: options.Has(XaiverBardQuickOption.AlignMinuet)", preview)
        self.assertIn("Plugin.TimelinePlayback.SongOverride is null, orderIndex: Plugin.BardSongOrder,", preview)
        self.assertIn("effectiveLevel: level)", preview)
        self.assertIn('paeonRecastRemaining: sampleCatchup ? ReadVerifiedSongRecast(manager, actions, "Army\'s Paeon", 116)', preview)
        self.assertIn('balladRecastRemaining: sampleCatchup ? ReadVerifiedSongRecast(manager, actions, "Mage\'s Ballad", 114)', preview)
        self.assertIn("row != expectedRow", preview)
        self.assertIn("total is >= 119.5f and <= 120.5f", preview)
        self.assertIn("public int BardSongOrderIndex", configuration)
        self.assertIn('ImGui.Combo("歌軸順序"', song_settings)
        self.assertIn("configuration.BardSongOrderIndex = order;", song_settings)
        self.assertIn("Configuration.MigrateBardSongDefaults();", (PLUGIN / "Plugin.cs").read_text())
