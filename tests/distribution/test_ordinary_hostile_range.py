from pathlib import Path
import unittest

ROOT=Path(__file__).resolve().parents[2]/"src"

class OrdinaryHostileRange(unittest.TestCase):
    def test_exact_native_read_and_confirmed_codes_only(self):
        pve=ROOT/"DalamudPlugin/PvE"
        native=(pve/"XaiverNativeHostileRange.cs").read_text()
        method=native.split("internal static unsafe bool OrdinaryGcdAllows",1)[1].split("private static unsafe bool IndependentlyLegal565",1)[0]
        for text in ("JobFor(row)==0","Plugin.IsTraining || Plugin.IsTeachingProbe","target==actor.GameObjectId",
                     "is not IBattleNpc enemy","!XaiverPveTarget.IsAttackable(enemy)","!sheet.TryGetRow(row,out var action)",
                     "action.IsPlayerAction,action.IsRoleAction","action.IsPvP,action.AffectsPosition,action.CanTargetHostile",
                     "action.CanTargetSelf||action.CanTargetParty||action.CanTargetAlliance||action.CanTargetAlly,action.TargetArea",
                     "XaiverLocalActionRows.Key(action) is not null,manager->GetAdjustedActionId(row)==row",
                     "ActionManager.GetActionInRangeOrLoS(row,","!XaiverOrdinaryHostileRangePolicy.IsConfirmedNativeVeto((uint)native))return true"):
            self.assertIn(text,method)
        self.assertEqual(method.count("GetActionInRangeOrLoS("),1)
        self.assertNotIn("->UseAction(",method)
        self.assertNotIn("TargetManager",method)
        policy=(ROOT/"RotationEngine/PvE/XaiverOrdinaryHostileRangePolicy.cs").read_text()
        self.assertIn("result is 565 or 566 or 562",policy)
        self.assertIn("effectRange == 0",policy)
        self.assertIn("!role && !pvp && !movement && hostile && !anyFriendly && !ground",policy)

    def test_565_requires_independent_exact_native_and_geometry_proofs(self):
        native=(ROOT/"DalamudPlugin/PvE/XaiverNativeHostileRange.cs").read_text()
        proof=native.split("private static unsafe bool IndependentlyLegal565",1)[1].split("internal static unsafe bool ConfirmedVeto",1)[0]
        for required in ("freshActor.Address != actor.Address", "freshEnemy.Address != enemy.Address",
                         "freshEnemy.GameObjectId != enemy.GameObjectId", "XaiverPveTarget.CanDamage",
                         "XaiverLocalActionRows.Key(action) is null", "manager->GetAdjustedActionId(row) != row",
                         "ActionManager.GetActionRange(row)", "- ar - er",
                         "MathF.Abs(a.Y - e.Y) > MathF.Min(3f, range)", "edge <= range",
                         "ActionManager.CanUseActionOnTarget(row", "GetActionStatus(ActionType.Action, row, freshEnemy.GameObjectId, false) == 0"):
            self.assertIn(required,proof)
        self.assertEqual(3,native.count("== 565 && IndependentlyLegal565"))
        self.assertNotIn("->UseAction(",proof)

    def test_ordinary_candidate_and_final_paths_keep_native_status_and_sender(self):
        pve=ROOT/"DalamudPlugin/PvE"
        ranged=(pve/"RangedLivePreview.cs").read_text()
        cand=ranged.split("internal static unsafe bool IsCandidateReady",1)[1].split("internal static unsafe bool ExactTechnicalPreparationReady",1)[0]
        self.assertLess(cand.index("OrdinaryGcdAllows(row,target)"),cand.index("GetActionStatus(ActionType.Action, row, target)"))
        ranged_sender=(pve/"RangedAutoRotation.cs").read_text().split("private unsafe bool Submit(",1)[1]
        self.assertLess(ranged_sender.index("RangedLivePreview.IsCandidateReady(manager, action.Row, action.Target"),ranged_sender.index("manager->UseAction("))
        healer=(pve/"HealerAutoRotation.cs").read_text()
        caster=(pve/"CasterAutoRotation.cs").read_text()
        mch=(pve/"MachinistAutoRotation.cs").read_text()
        for source, candidate, final, sender in (
            (healer,"OrdinaryGcdAllows(adjusted,target)","OrdinaryGcdAllows(action.Row,action.Target)","manager->UseAction(ActionType.Action, action.Row, action.Target)"),
            (caster,"OrdinaryGcdAllows(adjusted,target)","OrdinaryGcdAllows(choice.Row,choice.Target)","m->UseAction(ActionType.Action, choice.Row, choice.Target)"),
            (mch,"OrdinaryGcdAllows(action,target)) return 0;","OrdinaryGcdAllows(action,target) ||","manager->UseAction(ActionType.Action, action, target)")
        ):
            self.assertIn(candidate,source)
            self.assertLess(source.index(final),source.index(sender))
            self.assertIn("GetActionStatus(",source)
            self.assertIn("Plugin.TrainingBlocksSubmission",source)
        for source in ("TankAutoRotation.cs","MeleeAutoRotation.cs","XaiverJobUtilityWeave.cs","XaiverTankDefenseWeave.cs","XaiverPartyMitigationWeave.cs"):
            self.assertNotIn("OrdinaryGcdAllows(",(pve/source).read_text())
        self.assertNotIn("OrdinaryGcdAllows(",(ROOT/"DalamudPlugin/XaiverTimelineExecutor.cs").read_text())
