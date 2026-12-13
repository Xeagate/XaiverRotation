import re
import unittest
from pathlib import Path


class MeleeAeRecoveryWiringTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        path = Path(__file__).resolve().parents[2] / "src/DalamudPlugin/PvE/MeleeAutoRotation.cs"
        cls.source = path.read_text(encoding="utf-8")

    def test_ninja_preflights_adjusted_frog_before_single_target_fallback(self):
        ninki = self.source.split("var ninkiDamage = canSpendNinki", 1)[1].split("var enhancedDamage", 1)[0]
        self.assertRegex(ninki, re.compile(
            r'WithCurrentFootprint\(Target\("Hellfrog Medium","Deathfrog Medium"\)\)\s*:\s*default,'
            r'\s*Target\("Bhavacakra","Zesho Meppo"\)'
        ))

    def test_reaper_pack_and_selected_mark_must_both_qualify(self):
        candidate = self.source.split("var whorlCanRefresh =", 1)[1].split("var soulReaver", 1)[0]
        self.assertIn('Enabled("Whorl of Death")', candidate)
        self.assertIn('WhorlCoversSelected(distance + Math.Max(0, target.HitboxRadius),', candidate)
        self.assertIn('XaiverOffensiveAoeGuard.CandidateAllowed(whorlRow)', candidate)
        self.assertIn('Enabled("Shadow of Death") || whorlCanRefresh', candidate)
        self.assertIn(
            'First(whorlCanRefresh ? Around("Whorl of Death") : default, Target("Shadow of Death"))', self.source
        )
