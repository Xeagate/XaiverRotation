from pathlib import Path
import unittest

ROOT = Path(__file__).resolve().parents[2]

class UcobOrdinaryHoldWiring(unittest.TestCase):
    def test_handoff_reads_actual_scope_and_does_not_rearm_or_pick_target(self):
        driver = (ROOT / "src/DalamudPlugin/PvE/CombatAutoRotation.cs").read_text()
        hold = driver.split("internal XaiverUcobRotationHoldDecision ObserveUcobOrdinaryIntermission", 1)[1].split("private bool MatchesDrkIntermissionContext", 1)[0]
        for required in ["ReadUcobRotationWitness", "ReadOrdinary", "StopAfterCombat:false",
                         "HasDrkAuthorization", "TimelineExecutor.Active", "TimelineExecutor.RetryPending",
                         "session.IsValid", "VerifyOrdinaryReturn", "CanContinueAuto",
                         "ResetSession(", "resumePending=true", "allowInitialSelection:false",
                         "selectedPull=default", "initialTarget=default"]:
            self.assertIn(required, hold)
        for forbidden in ["Plugin.TargetManager.Target =", "TryTakeVisibleSelection(", "UseAction(", "TrySelectedPull(",
                          "mode.Select(", "StartRotation(", "ActivateSession("]:
            self.assertNotIn(forbidden, hold)
        self.assertIn("ucobObservedRotation.Reset();", driver.split("public void Stop(", 1)[1])
        plugin = (ROOT / "src/DalamudPlugin/Plugin.cs").read_text()
        normal = plugin.split("var ordinaryUcobRotation=", 1)[1]
        self.assertLess(normal.index("if(ordinaryUcobRotation==XaiverUcobRotationHoldDecision.Wait)"),
                        normal.index("TimelineExecutor.TryLiveSkill("))

if __name__ == "__main__":
    unittest.main()
