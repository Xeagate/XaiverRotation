import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]


class SamuraiConservationWiring(unittest.TestCase):
    def source(self, path):
        return (ROOT / path).read_text(encoding="utf-8")

    def test_native_ordinary_scope_and_identity_are_required(self):
        s = self.source("src/DalamudPlugin/PvE/XaiverSamuraiConserveObservation.cs")
        for token in ("Plugin.DutyState.ContentFinderCondition.RowId",
                      "TryGetRow(dutyId, out var duty)", "Plugin.ClientState.TerritoryType",
                      "duty.TerritoryType.RowId", "duty.HighEndDuty", "duty.IsInDutyFinder", "duty.PvP",
                      "duty.TrialRoulette", "duty.NormalRaidRoulette", "duty.AllianceRoulette",
                      "duty.LevelingRoulette", "duty.ExpertRoulette",
                      "ConditionFlag.BoundByDuty56", "ConditionFlag.BoundByDuty95",
                      "TryGetRow(baseId, out var npc)", "npc.Rank", "XaiverPveTarget.CanDamage(target)",
                      "target.GameObjectId != targetId", "target.CurrentHp != hp",
                      "Plugin.IsTraining", "Plugin.ClientState.IsPvP"):
            self.assertIn(token, s)
        for token in ("Plugin.TimelinePlayback.IsArmed", "Plugin.TimelinePlayback.IsAutoFollowEnabled",
                      "Plugin.TimelineExecutor.Active", "Plugin.TimelineExecutor.RetryPending"):
            self.assertIn(token, s)
        self.assertNotIn("UseAction", s)

    def test_all_flower_and_new_ikishoten_paths_share_conservation(self):
        s = self.source("src/DalamudPlugin/PvE/MeleeAutoRotation.cs").split("case 34: // Samurai:", 1)[1].split("case 39: // Reaper:", 1)[0]
        self.assertIn('XaiverSamuraiConserveObservation.Read(target,\n                    Enabled("Iaijutsu") && Enabled("Higanbana"),\n                    !samuraiHoldBurst && Enabled("Ikishoten"))', s)
        self.assertIn("conserve.AllowFixedOpener && XaiverSamuraiQuickPolicy.InTendoOpener", s)
        self.assertIn("openingTendo && !samuraiHoldBurst", s)
        self.assertIn("!conserve.SkipHiganbana &&\n                    XaiverSamuraiQuickPolicy.NeedsHiganbanaSen", s)
        self.assertIn("!higanbanaPending && !conserve.SkipHiganbana &&\n                        XaiverSamuraiQuickPolicy.CanRefreshHiganbana", s)
        self.assertIn('samuraiOpeningTendoPairs, !conserve.SkipHiganbana && Enabled("Iaijutsu")', s)
        self.assertIn('!no120 && Enabled("Ikishoten") && !conserve.HoldIkishoten', s)
        self.assertIn("var pendingRepeat = XaiverSamuraiQuickPolicy.ProtectRepeat(", s)
        self.assertIn("ComboNeedsCurrentGcd", s)
        self.assertIn("HoldOpeningOgi", s)
        self.assertIn("holdShoha ? default : Target(\"Shoha\")", s)

    def test_policy_requires_positive_native_rank_not_hp_guess(self):
        s = self.source("src/RotationEngine/Jobs/Melee/SAM/XaiverSamuraiConservePolicy.cs")
        self.assertIn("target.NativeRank is 2 or 6", s)
        self.assertIn("target.Name is not (0 or 541)", s)
        self.assertIn("duty.Territory == duty.ObservedTerritory", s)
        self.assertIn("4 => duty.TrialRoulette", s)
        self.assertIn("5 => duty.NormalRaidRoulette || duty.AllianceRoulette", s)
        self.assertIn("training || timelineInUse", s)
        self.assertNotIn("35", s)
