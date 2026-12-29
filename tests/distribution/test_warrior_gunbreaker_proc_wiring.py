import unittest
from pathlib import Path


SOURCE = (Path(__file__).resolve().parents[2] / "src/DalamudPlugin/PvE/TankAutoRotation.cs").read_text(encoding="utf-8")
WAR = SOURCE[SOURCE.index("case XaiverTankJob.Warrior:"):SOURCE.index("case XaiverTankJob.DarkKnight:")]
GNB = SOURCE[SOURCE.index("case XaiverTankJob.Gunbreaker:"):]


class WarriorGunbreakerProcWiringTests(unittest.TestCase):
    def test_warrior_only_executes_observed_non_movement_followups(self):
        self.assertIn('gcd && Own(WarriorRuinationReadyStatus)', WAR)
        self.assertIn('ruination.Name == "Primal Ruination" && Submit(m, ruination)', WAR)
        self.assertIn('weave && Own(WarriorWrathfulStatus)', WAR)
        self.assertIn('wrath.Name == "Primal Wrath" && TryOffGcd(m, gcdReference, wrath)', WAR)
        self.assertNotIn('Submit(m, Ready("Primal Rend", singleTarget))', WAR)

    def test_fated_brand_is_self_centered_not_a_targeted_continuation(self):
        self.assertIn('ReadyContinuation(96, GunbreakerReadyToRazeStatus, "Fated Brand", Self)', GNB)
        self.assertIn('ReadyContinuation(86, GunbreakerReadyToBlastStatus, "Hypervelocity", singleTarget)', GNB)
        self.assertIn('Own(proc) ? ProvenFollowup("Continuation", actionName, on)', GNB)

    def test_gunbreaker_protects_expiring_procs_after_active_chains(self):
        chain = GNB.index('reignChain.Name is "Noble Blood" or "Lion Heart"')
        reign = GNB.index("ProcExpiresBeforeNextGcd(reignSeconds, nextGcd)")
        sonic = GNB.index("ProcExpiresBeforeNextGcd(sonicSeconds, nextGcd)")
        double = GNB.index("Submit(m, choices.GetValueOrDefault(XaiverTankIntent.DoubleDown))")
        self.assertLess(GNB.index("GunbreakerNativeCombo(gun.AmmoComboStep)"), chain)
        self.assertLess(chain, reign)
        self.assertLess(reign, sonic)
        self.assertLess(sonic, double)

    def test_gunbreaker_anticipates_charge_cap_before_ordinary_burst(self):
        pressure = GNB.index("GunbreakerFangChargeAtRisk(")
        sonic = GNB.index("ProcExpiresBeforeNextGcd(sonicSeconds, nextGcd)")
        double = GNB.index("Submit(m, choices.GetValueOrDefault(XaiverTankIntent.DoubleDown))")
        self.assertLess(sonic, pressure)
        self.assertLess(pressure, double)
        self.assertIn("choices.ContainsKey(XaiverTankIntent.GnashingFang)", GNB)

    def test_ready_continuation_and_verified_cartridge_recovery_use_live_order(self):
        continuation = GNB.index("TryOffGcd(m, weave ? gcdReference : 0, continueGunbreaker)")
        self.assertLess(continuation, GNB.index("GunbreakerNativeCombo(gun.AmmoComboStep)"))
        self.assertIn("UseGunbreakerContinuationBeforeGcd(gcd, weave, continueGunbreaker.IsValid)", GNB)
        self.assertIn('nextCombo.Name is "Solid Barrel" or "Demon Slaughter", noMercySeconds, nextGcd', GNB)
        self.assertIn("if (bankForDoubleDown || gun.AmmoComboStep != 0)", GNB)
        self.assertIn("choices.Remove(XaiverTankIntent.GnashingFang)", GNB)
        self.assertIn("PreferGunbreakerFatedCircle(", GNB)
