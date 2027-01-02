import unittest
from pathlib import Path
P = Path(__file__).resolve().parents[2] / "src/DalamudPlugin"

class PartyMitigation(unittest.TestCase):
    def test_every_nontank_adapter_uses_native_safe_weave(self):
        for adapter in ("MeleeAutoRotation", "RangedAutoRotation", "MachinistAutoRotation", "CasterAutoRotation", "HealerAutoRotation"):
            src = (P/"PvE"/(adapter+".cs")).read_text()
            prefix, suffix = src.split("XaiverPartyMitigationWeave.TryUse(",1)
            self.assertIn("weave",prefix[-800:].lower(), adapter)
            self.assertIn("weavesUsed++",suffix[:220],adapter)
            self.assertIn("nextAttempt = now + XaiverWeaveBudget.RetryMilliseconds",suffix[:260],adapter)
        src=(P/"PvE/XaiverPartyMitigationWeave.cs").read_text()
        self.assertIn("Plugin.TimelinePlayback.IsArmed || Plugin.TimelinePlayback.IsAutoFollowEnabled || Plugin.TimelineExecutor.Active",src)
        self.assertIn("Plugin.TankDefenseRaidwideIn(actor.Position)",src)
        self.assertIn("XaiverNativeDamageEvidence.RaidwideCandidate",src)
        self.assertIn("XaiverTankDefensePolicy.RaidwideCast",(P/"PvE/XaiverNativeDamageEvidence.cs").read_text())
        self.assertIn("caster is null || selected.BmrOnly",src)
        self.assertIn("XaiverNativeHostileRange.Allows",src)
        self.assertIn("receipt.Accepted(selected,sameBmr,typed:gigaflare is not null)",src)
        self.assertNotIn("AreaMode",src)
        self.assertIn("!stationary || GroundAtFeet(pos) is not { } floor",src)
        self.assertIn("BGCollisionModule.RaycastMaterialFilter",src)
        self.assertIn("XaiverPartyMitigationPolicy.VerifiedGround",src)
    def test_healer_idle_window_preserves_triage_card_lucid_and_sage_preparation(self):
        src=(P/"PvE/HealerAutoRotation.cs").read_text()
        self.assertIn("bool IRotation.AllowsTargetless => true",src)
        self.assertIn("var mitigationGcdPending = localGcdPending",src)
        self.assertIn("manager->IsRecastTimerActive(ActionType.Action, sageShortGcdRow)",src)
        self.assertLess(src.index("var mitigationGcdPending = localGcdPending"),src.index("if (gcd || localGcdPending"))
        gate=src.split("var partyMitigationWindow =",1)[1].split("weavesUsed++",1)[0]
        for required in ("PartyMitigationWindow(weave, shortGcd, gcd", "enemy is null, action.Valid, need.Target != 0, cardTarget != 0, mitigationGcdPending", "need.Target == 0", "!targetlessCard", "action.Row != XaiverMpRecovery.LucidRow", "sagePreparation.OwnsPreparation", "sagePreparation.AwaitingConfirmation", "Plugin.JobGauges.Get<SGEGauge>().Eukrasia", "XaiverPartyMitigationWeave.TryUse(manager, actor, partyMitigationWindow, now, stationary)"):
            self.assertIn(required,gate)

    def test_consent_and_mch_old_option_preserved(self):
        ui=(P/"JobCombatOptionsWindow.cs").read_text()
        cfg=(P/"Configuration.cs").read_text()
        self.assertIn('XaiverPartyMitigationPolicy.Supported(row))\n            Add(XaiverPartyMitigationDisplay.Label(row, builtForBurstLevel, UiZhTw.Label), DrawNonTankPartyMitigation)',ui)
        self.assertIn("AutoNonTankPartyMitigationJobs { get; set; } = new();",cfg)
        self.assertIn('XaiverMachinistQuickOption.AutoMitigation',ui)
        self.assertIn('XaiverMachinistQuickOption.AutoMitigation', (P/"PvE/MachinistAutoRotation.cs").read_text())

if __name__ == "__main__": unittest.main()
