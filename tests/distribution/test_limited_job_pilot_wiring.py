import re
import unittest
from pathlib import Path


PLUGIN = Path(__file__).resolve().parents[2] / "src" / "DalamudPlugin"


class LimitedJobPilotWiring(unittest.TestCase):
    def test_board_is_separate_and_single_target(self):
        panel = (PLUGIN / "XaiverJobDefaultsPanel.cs").read_text(encoding="utf-8")
        plugin = (PLUGIN / "Plugin.cs").read_text(encoding="utf-8")
        pilot = (PLUGIN / "PvE/LimitedJobCombatPilot.cs").read_text(encoding="utf-8")
        self.assertIn('case "limited board":', plugin)
        self.assertIn('limitedMode == "limited board"', plugin)
        self.assertIn('board ? summon || release || !XaiverLimitedJobPilot.AllowsBoard', pilot)
        self.assertIn('var areaPermission = !XaiverLimitedJobPilot.AllowsBoard', pilot)
        self.assertIn('confirmed.GameObjectId != run.Target', pilot)
        self.assertIn('confirmed.Address != target.Address', pilot)
        self.assertIn('##LimitedBoardStart', panel)
        self.assertIn('##LimitedBlueStart', panel)
        self.assertIn('##LimitedBlueStop', panel)

    def test_only_current_engaged_manual_target_can_reach_the_sender(self):
        src = (PLUGIN / "PvE" / "LimitedJobCombatPilot.cs").read_text(encoding="utf-8")
        arm = src.split("internal bool TryArm", 1)[1].split("internal void Stop", 1)[0]
        frame = src.split("internal unsafe void Update", 1)[1]
        self.assertIn("XaiverLimitedJobPilot.AllowsTerritory(current.Territory)", arm)
        for stage in (arm, frame):
            self.assertIn("XaiverPveTarget.TryObserve", stage)
            self.assertIn("!XaiverTargetSelector.CanContinueAuto(actor, target)", stage)
            self.assertIn("Plugin.TargetManager.Target?.GameObjectId", stage)
        self.assertIn("current != run", frame)
        self.assertNotRegex(src, r"TargetManager\.Target\s*=(?!=)")
        sender = frame.index("manager->UseAction(")
        self.assertEqual(len(re.findall(r"->UseAction(?:Location)?\(", frame)), 1)
        for gate in ("manager->ActionQueued", "Plugin.WaitingForActionConfirmation", 
                     "manager->GetActionStatus", "GetActionInRangeOrLoS",
                     "Plugin.TrainingBlocksSubmission", "var recipient = IsSelf(choice) ? actor.GameObjectId : run.Target"):
            self.assertLess(frame.index(gate), sender)
        self.assertIn("!Plugin.IsTraining", src)

    def test_blue_native_spellbook_root_morph_and_channel_guards(self):
        src = (PLUGIN / "PvE" / "LimitedJobCombatPilot.cs").read_text(encoding="utf-8")
        ready = src.split("bool BlueReady(uint row)", 1)[1].split("static bool IsSummon", 1)[0]
        self.assertIn("manager->GetAdjustedActionId(root) != row", ready)
        self.assertIn("BlueSpellEquipped(equipped, row)", ready)
        self.assertIn("rootAction.IsPlayerAction", ready)
        self.assertIn("IsUnlockLinkUnlockedOrQuestCompleted(rootAction.UnlockLink.RowId)", ready)
        self.assertIn("rootAction.ClassJob.RowId != XaiverLimitedJobs.BlueMageRow", ready)
        self.assertIn("action.EffectRange != 0", ready)
        self.assertIn("action.TargetArea || action.AffectsPosition", ready)
        self.assertIn("XaiverCasterLivePolicy.CanBeginCast", ready)
        frost = ready.split("if (row == WhiteDeath)", 1)[1].split("else if", 1)[0]
        for gate in ("root != ColdFog", "ColdFogUnlock", "action.ClassJob.RowId != 0", "action.IsPlayerAction",
                     "action.Cast100ms != 0", "action.Range != 25", "TouchOfFrost", "s.SourceId == actor.EntityId"):
            self.assertIn(gate, frost)
        self.assertIn("SelfHas(ColdFogStatus) || SelfHas(ChelonianGate) || SelfHas(AuspiciousTrance)", src)
        self.assertIn("SelfHas(PhantomFlurry) || SelfHas(Apokalypsis)", src)
        self.assertIn("BlueOffGuard(equipped, state, clockKnown, blueWeaved, left,", src)
        self.assertIn("ObservedNewCycle(blueGcdElapsed, elapsed)", src)
        self.assertIn("if (choice is LucidDreaming or OffGuard) blueWeaved = true", src)
        final = src.split("// Reread the whole active spell set", 1)[1]
        self.assertLess(final.index("manager->GetActiveBlueMageActionInSlot(slot) != equipped[slot]"), final.index("manager->UseAction("))
        self.assertLess(final.index("!BlueReady(choice)"), final.index("manager->UseAction("))

    def test_other_senders_are_mutually_exclusive_with_the_pilot(self):
        src = (PLUGIN / "Plugin.cs").read_text(encoding="utf-8")
        gate = src.split("if (limitedJobPilot.IsArmed)", 1)[1].split("if (!autoRotation.IsEnabled)", 1)[0]
        self.assertIn("autoRotation.IsEnabled || TimelinePlayback.IsArmed || TimelineExecutor.Active", gate)
        self.assertIn("limitedJobPilot.Stop()", gate)
        self.assertLess(gate.index("limitedJobPilot.Update(now)"), gate.index("return;"))


if __name__ == "__main__":
    unittest.main()
