import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2] / "src" / "DalamudPlugin"


class Ae140Round3WiringTests(unittest.TestCase):
    def test_bard_uses_native_barrage_effect_and_actual_sync_level(self):
        text = (ROOT / "PvE" / "RangedLivePreview.cs").read_text(encoding="utf-8")
        self.assertIn("SyncedBarrageActive: automatic && level is >= 38 and < 100 && HasOwnStatus(128)", text)
        self.assertIn("SyncedApexWithoutBlast: automatic && XaiverRangedAutoPolicy.HasSyncedApexWithoutBlast(level)", text)
        self.assertIn("effectiveLevel: level)", text)
        self.assertIn("PoolApexForBattleVoice: voiceDue", text)

    def test_dancer_manual_channel_is_not_ended_by_rotation_or_role_cue(self):
        text = (ROOT / "PvE" / "RangedLivePreview.cs").read_text(encoding="utf-8")
        guard = text.split("if (HasActiveDancerImprovisation(player))", 1)[1].split("var quick", 1)[0]
        self.assertIn('Clear("即興表演進行中，保留手動引導。");', guard)
        self.assertIn("return;", guard)
        self.assertIn("IsDancerImprovisationChannel(status.StatusId, status.SourceId,", text)
        auto = (ROOT / "PvE" / "RangedAutoRotation.cs").read_text(encoding="utf-8")
        channel = auto.index("if (job == 38 && RangedLivePreview.HasActiveDancerImprovisation(player)) return;")
        self.assertLess(channel, auto.index("XaiverJobUtilityWeave.Find"))
        self.assertLess(channel, auto.index("TryBardMedicine(m,"))
        exe = (ROOT / "XaiverTimelineExecutor.cs").read_text(encoding="utf-8")
        gate = exe.split("if (cue.Job == 38 && action.IsRoleAction &&", 1)[1].split("var step", 1)[0]
        self.assertIn("RangedLivePreview.HasActiveDancerImprovisation(player)", gate)
        self.assertNotIn("FinishLiveSkill", gate)

    def test_guarded_heals_track_actual_accepted_receipt_without_holding_gcd(self):
        source = (ROOT / "PvE" / "HealerAutoRotation.cs").read_text(encoding="utf-8")
        self.assertIn('if (!Plugin.IsTeachingProbe && weave && action.Target == need.Target', source)
        self.assertLess(source.index("if (!manager->UseAction(ActionType.Action, action.Row, action.Target))"),
                        source.index("directHeals.Accepted(action.Target, need.TargetHpPercent, now)"))
        self.assertIn('if (!gcd)\n                return First(group && flow > 0', source)
        self.assertIn('directHeals.Awaiting(t, need.TargetHpPercent, now, observe: !Plugin.IsTeachingProbe)', source)
        self.assertIn('!directHeals.Awaiting(t, hp, now, observe: !Plugin.IsTeachingProbe) && CanApplyTaurochole(t)', source)
        self.assertIn('directHeals.Awaiting(t, hp, now, observe: !Plugin.IsTeachingProbe) ? default : Ready("Druochole",t)', source)
        self.assertEqual(source.count("directHeals.Reset();"), 2)
