from pathlib import Path
import unittest

ROOT = Path(__file__).resolve().parents[2]


class DarkKnightLevel70Sync(unittest.TestCase):
    def setUp(self):
        source = (ROOT / "src/DalamudPlugin/PvE/TankAutoRotation.cs").read_text()
        self.drk = source.split("case XaiverTankJob.DarkKnight:", 1)[1].split("case XaiverTankJob.Gunbreaker:", 1)[0]
        self.source = source

    def test_exact_70_ranks_and_higher_level_branches(self):
        self.assertIn('RankedReady("Edge of Darkness", "Edge of Shadow", 74, singleTarget)', self.drk)
        self.assertIn('RankedReady("Flood of Darkness", "Flood of Shadow", 74, singleTarget)', self.drk)
        self.assertIn('var cut = near && actor.Level >= 62', self.drk)
        self.assertIn('var sweep = (near || outerPack) && actor.Level >= 64', self.drk)
        self.assertIn('actor.Level >= 68 && Own(DarkKnightLowDeliriumStatus)', self.drk)
        self.assertIn('actor.Level >= 96 && Own(DarkKnightEnhancedDeliriumStatus)', self.drk)
        self.assertIn('actor.Level >= 80 && dark.ShadowTimeRemaining > 0', self.drk)
        self.assertIn('actor.Level >= 90 && darksideSeconds > 0', self.drk)
        self.assertIn('actor.Level >= 100 && scornSeconds > 0', self.drk)

    def test_actual_flood_footprint_and_defensive_quest_control(self):
        self.assertIn('flood.IsValid && !XaiverOffensiveAoeGuard.CandidateAllowed(flood.Id)', self.drk)
        self.assertIn('var spendMp = area && flood.IsValid ? flood : edge.IsValid ? edge', self.drk)
        self.assertIn('TheBlackestNightAction = 7393', self.source)
        self.assertIn('ReadQuestUnlock(TheBlackestNightAction)', self.drk)
        self.assertIn('MitigationReserve(actor.Level, defensiveQuest,', self.drk)
        self.assertIn('reserveOptions?.DarkKnightReserveMp ?? true', self.drk)
        self.assertIn('reserveOptions?.AutoTankDefenseJobs?.Contains(jobRow) == true', self.drk)
        self.assertIn('manualReserve, confirmedTbnDemand', self.drk)
        self.assertIn('!manualReserve && defensiveQuest == true', self.drk)
        self.assertIn('Plugin.TimelineExecutor.HasVerifiedDrkTbnDemand', self.drk)
        self.assertIn('XaiverTankDefenseWeave.HasVerifiedDrkTbnDemand', self.drk)

    def test_delirium_headroom_uses_actual_next_spender(self):
        self.assertIn('if (weave && delirium.IsValid && actor.Level is >= 68 and < 80 && gauge > 70)', self.drk)
        self.assertIn('!rejectedActions.IsBlocked(action.Id, on, now)', self.drk)
        self.assertIn('XaiverOffensiveAoeGuard.CandidateAllowed(action.Id)', self.drk)
        self.assertIn('m->GetActionStatus(ActionType.Action, action.Id, on, false) == 0', self.drk)
        self.assertIn('CanPayBlood("Bloodspiller", singleTarget) || area && CanPayBlood("Quietus", Self)', self.drk)
        self.assertIn('delirium = default;', self.drk)
