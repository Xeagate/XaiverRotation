import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2] / "src" / "DalamudPlugin"


class AreaPreferenceSurfaces(unittest.TestCase):
    def test_all_job_surfaces_share_the_same_preference_write(self):
        settings = (ROOT / "XaiverJobDefaultsPanel.cs").read_text()
        control = (ROOT / "ControlWidgets.cs").read_text()
        status = (ROOT / "StatusWindow.cs").read_text()
        for source in (settings, control, status, (ROOT / "FloatingControlWindow.cs").read_text()):
            self.assertIn("TrySetAreaPreference(", source)
            self.assertNotIn(".SetAreaFor(", source)
        self.assertIn('Checkbox("自動群體攻擊", ref area)', settings)
        self.assertIn('Checkbox("群體功能（全職業）", ref area)', control)
        self.assertIn("AreaPreferenceFor(config, selected)", settings)
        self.assertIn("AreaPreferenceFor(configuration, liveJob.Row)", status)
        self.assertNotIn("private bool rangedPreviewArea", status)
        self.assertIn("rangedPreview.Refresh(liveArea ? autoRotation.AreaMode : configuration.AreaFor(liveJob.Row))", status)

    def test_single_mode_excludes_dedicated_ranged_and_melee_alternates(self):
        ranged = (ROOT / "PvE/RangedLivePreview.cs").read_text()
        self.assertIn("!area && kind is (XaiverBardAction.AreaFiller or XaiverBardAction.AreaProc or XaiverBardAction.AreaCharge)", ranged)
        self.assertIn("!area && kind is (XaiverDancerAction.AreaCombo or XaiverDancerAction.AreaProc or XaiverDancerAction.FanDanceII)", ranged)
        melee = (ROOT / "PvE/MeleeAutoRotation.cs").read_text()
        self.assertRegex(
            melee,
            r'First\(area \? WithCurrentFootprint\(Target\("Hellfrog Medium","Deathfrog Medium"\)\) : default,'
            r'\s*Target\("Bhavacakra","Zesho Meppo"\)',
        )
        self.assertIn('area ? WithCurrentFootprint(Target("Hissatsu: Guren")) : default, Target("Hissatsu: Senei")', melee)
        tank = (ROOT / "PvE/TankAutoRotation.cs").read_text()
        self.assertIn('var drain = area && XaiverDarkKnightPolicy.PreferAbyssalDrain', tank)
        self.assertIn('actor.Level < 40 ? flood : default', tank)
