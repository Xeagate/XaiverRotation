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
        self.assertIn("XaiverTankDefensePolicy.RaidwideCast",src)
        self.assertIn("caster is null || selected.BmrOnly",src)
        self.assertIn("XaiverNativeHostileRange.Allows",src)
        self.assertIn("receipt.Accepted(selected,sameBmr)",src)
        self.assertNotIn("AreaMode",src)
        self.assertIn("!stationary || GroundAtFeet(pos) is not { } floor",src)
        self.assertIn("BGCollisionModule.RaycastMaterialFilter",src)
        self.assertIn("XaiverPartyMitigationPolicy.VerifiedGround",src)
    def test_consent_and_mch_old_option_preserved(self):
        ui=(P/"JobCombatOptionsWindow.cs").read_text()
        cfg=(P/"Configuration.cs").read_text()
        self.assertIn('XaiverPartyMitigationPolicy.Supported(row)) Add("自動團減", DrawNonTankPartyMitigation)',ui)
        self.assertIn("AutoNonTankPartyMitigationJobs { get; set; } = new();",cfg)
        self.assertIn('XaiverMachinistQuickOption.AutoMitigation',ui)
        self.assertIn('XaiverMachinistQuickOption.AutoMitigation', (P/"PvE/MachinistAutoRotation.cs").read_text())

if __name__ == "__main__": unittest.main()
