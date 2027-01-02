import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2] / "src/DalamudPlugin/PvE"
SOURCE = (ROOT / "CasterAutoRotation.cs").read_text()
PICTO = SOURCE.split("case 42:", 1)[1].split("if (!downtime && XaiverMpRecovery", 1)[0]


class PictoQuickControls(unittest.TestCase):
    def test_immediate_priorities_do_not_bypass_motif_state_or_actual_cast_time(self):
        for flag in (
            "ImmediateLandscape", "ImmediateCreature", "ImmediateWeapon", "Opener", "QuickHammer",
            "NoSubtractive", "SwiftLandscape", "SpendResources", "SpendPaint",
        ):
            self.assertIn("XaiverPictomancerQuickOption." + flag, PICTO)
        self.assertIn("if (drawn) return default", PICTO)
        self.assertIn("CanDrawPictoMotif(stationary, Own(3685), Own(3688), castMilliseconds)", PICTO)
        self.assertIn("ShouldDrawMotifForMuse(castMilliseconds, secondsToMuse)", PICTO)
        self.assertIn("GetAdjustedCastTime(ActionType.Action, swiftLandscape.Row) != 0", PICTO)
        self.assertIn("Plugin.AllowsSkill(skyRoot, skyRow)", PICTO)
        self.assertIn('TimeToNextMuseCharge(m, actor.Level, "Scenic Muse", "Starry Muse"), remaining)', PICTO)

    def test_exact_inspiration_native_handoff_is_read_only(self):
        scope=PICTO.split("if (actor.Level >= 82 && XaiverOrdinaryGcdQueue.Active && !inks.Valid",1)[1].split("if (!choice.Valid && !stationary)",1)[0]
        for exact in ("!starPrism.Valid", "(hammerFirst || !rainbow.Valid)", "Own(3689)",
                      "RowMatches(first, adjusted)", "Plugin.AllowsSkill(baseRow, adjusted)",
                      "XaiverCasterLivePolicy.CanBeginCast(cast, stationary)", "XaiverPveTarget.CanDamage(victim)",
                      "XaiverNativeHostileRange.Allows(adjusted, aim)", "GetActionStatus(ActionType.Action, adjusted, aim, false) != 0",
                      "Math.Min(OwnTime(3685), OwnTime(3688)) - remaining",
                      "Math.Max(0, OwnTime(3680) - remaining)", "if (pendingInk.Valid) return;"):
            self.assertIn(exact,scope)
        self.assertIn('34651,34652',scope)
        self.assertIn('34654,34655',scope)
        self.assertIn('34657,34658',scope)
        self.assertIn('34660,34661',scope)
        self.assertNotIn("UseAction",scope)
        self.assertNotIn("TrySubmit",scope)
        self.assertLess(PICTO.index("MaySpendPaintBeforeRainbow"),PICTO.index("Spell PendingInk"))
    def test_ordinary_caster_path_still_readies_and_sends_every_action(self):
        self.assertNotIn("UseAction", PICTO)
        self.assertIn('swift = Around("Swiftcast")', PICTO)
        self.assertIn("Plugin.TrainingBlocksSubmission(choice.Row", SOURCE)

    def test_manual_target_clear_is_not_a_downtime_trigger(self):
        gate = (ROOT / "CombatAutoRotation.cs").read_text(encoding="utf-8")
        self.assertIn("SearchById(session.Target) is IBattleNpc { CurrentHp: > 0, IsTargetable: false }", gate)
        self.assertIn("caster.Update(actor, previous, downtime: true)", gate)
        downtime = PICTO.split("if (downtime)", 1)[1].split("if (gcd)", 1)[0]
        self.assertIn("choice = First(Landscape(), Creature(), Weapon());", downtime)
        self.assertIn("!downtime && XaiverMpRecovery.MayUseLucid", SOURCE)
