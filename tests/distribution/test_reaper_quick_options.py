import unittest
from pathlib import Path


class ReaperQuickOptions(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        repo = Path(__file__).resolve().parents[2]
        cls.source = (repo / "src/DalamudPlugin/PvE/MeleeAutoRotation.cs").read_text(encoding="utf-8")
        cls.block = cls.source.split("case 39: // Reaper:", 1)[1].split("case 41: // Viper:", 1)[0]

    def test_ranged_settings_preserve_native_morph_and_committed_finisher(self):
        out_of_range = self.block.split("XaiverMeleeUptime.MayUseRangedFiller", 1)[1].split("else\n                {", 1)[0]
        self.assertIn('XaiverMeleeQuickOption.HarvestMoon', out_of_range)
        self.assertIn('Morph("Soulsow", "Harvest Moon")', out_of_range)
        self.assertIn('XaiverMeleeUptime.MayUseHarvestMoon', out_of_range)
        self.assertIn('XaiverMeleeQuickOption.Hook) && !hasSoulFinisher && !enshrouded', out_of_range)
        self.assertIn('MayCastHarpe(', out_of_range)
        self.assertIn('ActionManager.GetAdjustedCastTime(ActionType.Action, harpe.Id)', out_of_range)
        self.assertIn('XaiverMeleeQuickOption.Ranged), reaperStationary', out_of_range)
        self.assertIn('reaperMovement.Observe(actor.Position, now)', self.source)

    def test_flags_control_only_new_sequence_starts(self):
        self.assertIn('!reaperNo120 && XaiverMeleeLivePolicy.CanUseReaperArcaneCircle', self.block)
        self.assertIn('reaperUseSoulBuilder && reaper.Soul <= 50', self.block)
        self.assertIn('reaperUseSoulBuilder && (HasBuilderCharge("Soul Slice")', self.block)
        self.assertIn('var whorlCanRefresh = area && Enabled("Whorl of Death") &&', self.block)
        self.assertIn(
            'var designCanRefresh = reaperMaintainDesign && (Enabled("Shadow of Death") || whorlCanRefresh);',
            self.block,
        )
        self.assertRegex(
            self.block,
            r'near && designCanRefresh\s*\? First\(whorlCanRefresh \? Around\("Whorl of Death"\)'
            r' : default, Target\("Shadow of Death"\)\)',
        )
        self.assertIn('XaiverMeleeQuickOption.Enshroud) && canReap && Enabled("Enshroud")', self.block)
        self.assertIn('reaperUseGluttony && canStartGluttony && gluttonyFits && Enabled("Gluttony")', self.block)
        self.assertIn('ShroudReplacement("Gluttony", "Sacrificium")', self.block)
        self.assertIn('action = communio;', self.block)
        self.assertIn('action = ReaperSoulFinisher(preview: false);', self.block)

    def test_spend_releases_resource_holds_without_bypassing_native_or_committed_checks(self):
        self.assertIn('XaiverMeleeQuickOption.ReaperFiller) && canStartSoul', self.block)
        self.assertIn('CooldownLeft("Gluttony"), !reaperSpend && canGluttony', self.block)
        self.assertIn('reaperNo120 || reaperSpend || prealign ? null : circleCooldown', self.block)
        self.assertIn('reaper.Soul >= 50 && !hasSoulFinisher && !waitingForExecutioner &&', self.block)
        self.assertIn('!pendingPerfectio && !(holdForHarvest && !bloodsown)', self.block)
        self.assertIn('First(canGluttony ? Target("Gluttony") : default, soulFiller)', self.block)
        self.assertIn('TrueNorthFor(upcomingSoul), prealign ? enshroudAction : default, arcane', self.block)


if __name__ == "__main__":
    unittest.main()
