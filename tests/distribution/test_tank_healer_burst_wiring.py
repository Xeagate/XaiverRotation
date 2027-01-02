import unittest
from pathlib import Path


PLUGIN = Path(__file__).resolve().parents[2] / "src" / "DalamudPlugin"


class TankHealerBurstWiringTests(unittest.TestCase):
    def test_medica_refresh_checks_nearby_injured_party_coverage(self):
        source = (PLUGIN / "PvE/HealerAutoRotation.cs").read_text(encoding="utf-8")
        coverage = source[source.index("private static bool NeedsPartyRegenCoverage"):source.index("public unsafe void Update")]
        self.assertIn("Plugin.PartyList[i]?.GameObject is IPlayerCharacter ally && IsUncovered(ally)", coverage)
        self.assertIn("distance <= 20", coverage)
        self.assertIn("!ally.StatusList.Any(s => s.SourceId == actor.EntityId", coverage)
        self.assertIn("(s.StatusId == lowerRank || s.StatusId == higherRank)", coverage)
        self.assertIn('NeedsPartyRegenCoverage(actor, 150, 3880) ? Center("Medica II","Medica III")', source)

    def test_tank_followups_follow_observed_procs_and_native_adjustments(self):
        source = (PLUGIN / "PvE/TankAutoRotation.cs").read_text(encoding="utf-8")
        self.assertIn("Remaining(BladeOfHonorReadyStatus)", source)
        self.assertIn("if (weave && honorSeconds > 0 &&", source)
        self.assertIn('honor.Name == "Blade of Honor" ? honor : default', source)
        self.assertLess(source.index('fangChain.Name is "Savage Claw" or "Wicked Talon"'),
                        source.index("Remaining(ReadyToReignStatus)"))
        self.assertIn('reignChain.Name is "Noble Blood" or "Lion Heart"', source)
        self.assertIn("Remaining(ReadyToBreakStatus)", source)

    def test_tank_burst_setup_and_temporary_ammo_use_live_state(self):
        source = (PLUGIN / "PvE/TankAutoRotation.cs").read_text(encoding="utf-8")
        self.assertIn('MayUseGoringBlade(area && !preferGoringToSmallPack, goring', source)
        self.assertIn('MayStartWarriorBurst(canEstablishTempest, tempest > 0)', source)
        self.assertIn('MayActivateWarriorBurst(canEstablishTempest, tempest)', source)
        self.assertIn('var bloodfestSeconds = Remaining(BloodfestStatus);', source)
        self.assertIn('var bloodfest = bloodfestSeconds > 0;', source)
        self.assertIn('MaySpendGunbreakerOutsideBurst(', source)
        self.assertIn('nextCombo.Name is "Solid Barrel" or "Demon Slaughter"', source)
        self.assertIn('PreferAbyssalDrain(area, splashTargets, carve.IsValid)', source)
        self.assertIn('PreferOrogeny(area,', source)
        self.assertIn('LiveCartridgeCapacity(actor.Level, gauge, bloodfest)', source)
        self.assertIn('MayUseBloodfest(actor.Level, gauge, bloodfest)', source)
        self.assertIn('? Ready("Bloodfest", singleTarget) : default;', source)

    def test_dark_knight_carve_shared_recast_before_new_ground_and_second_shadowbringer(self):
        source = (PLUGIN / "PvE/TankAutoRotation.cs").read_text(encoding="utf-8")
        block = source.split("case XaiverTankJob.DarkKnight:", 1)[1].split("case XaiverTankJob.Gunbreaker:", 1)[0]
        order = block.split("TryOffGcd(m, gcdReference, livingShadow,", 1)[1].split(")) return;", 1)[0]
        self.assertLess(order.index("saltFollowup"), order.index("carve"))
        self.assertLess(order.index("delirium"), order.index("carve"))
        self.assertLess(order.index("drain"), order.index("carve"))
        self.assertLess(order.index("carve"), order.index("salt, prioritizeShadow ? default : shadow"))
        self.assertLess(order.index("delirium"), order.index("prioritizeShadow ? shadow : default"))
        self.assertLess(order.index("prioritizeShadow ? shadow : default"), order.index("drain"))
        self.assertIn("shadow.IsValid && darkBurst && shadowCharges == 2 && shadowMaxCharges == 2", block)
        self.assertEqual(1, order.count("prioritizeShadow ? shadow : default"))
        self.assertEqual(1, order.count("prioritizeShadow ? default : shadow"))
        self.assertIn("HoldForSixtySecondBurst(align60", block)
        self.assertIn("carve = drain = default;", block)
        self.assertIn('var carve = near ? Ready("Carve and Spit", singleTarget) : default;', block)

    def test_paladin_tracks_observed_buff_and_preserves_disabled_fallback(self):
        source = (PLUGIN / "PvE/TankAutoRotation.cs").read_text(encoding="utf-8")
        self.assertIn('fightOrFlight != 0 && Plugin.AllowsSkill(fightOrFlight)', source)
        self.assertIn(
            'actor.Level, alignMagicBurst, Own(FightOrFlightStatus),',
            source,
        )

    def test_dark_knight_requires_scorn_and_gcd(self):
        source = (PLUGIN / "PvE/TankAutoRotation.cs").read_text(encoding="utf-8")
        self.assertIn("var scornSeconds = Remaining(ScornStatus);", source)
        self.assertIn("if (gcd && actor.Level >= 100 && scornSeconds > 0 &&", source)
        self.assertIn('Submit(m, Ready("Disesteem", singleTarget))) return;', source)

    def test_scholar_burst_respects_heal_priority_and_applied_status(self):
        source = (PLUGIN / "PvE/HealerAutoRotation.cs").read_text(encoding="utf-8")
        self.assertLess(source.index("if (need.Target != 0)"), source.index("28 => ChooseScholarDamageWeave()"))
        self.assertIn("s.StatusId == ImpactImminentStatus && Active(s.RemainingTime)", source)
        self.assertIn('awaitingImpact ? Enemy("Baneful Impaction")', source)
        self.assertIn('!alreadyChained ? Enemy("Chain Stratagem")', source)
        self.assertIn('flow > 1 ? Enemy("Energy Drain")', source)

    def test_healer_dots_only_in_single_target_damage_gcd_branch(self):
        source = (PLUGIN / "PvE/HealerAutoRotation.cs").read_text(encoding="utf-8")
        damage = source[source.index("else if (hasEnemy && gcd)"):source.index("else if (hasEnemy)")]
        for family in ("WhiteMageDots", "ScholarDots", "AstrologianDots"):
            self.assertIn(f"MaintainDot({family},", damage)
        self.assertIn("if (areaDamage || !canDamage || enemy is null || enemy.MaxHp == 0", source)
        self.assertIn("XaiverPveTarget.IsAttackable(areaAnchor)", source)
        guard = (PLUGIN / "PvE/XaiverOffensiveAoeGuard.cs").read_text(encoding="utf-8")
        self.assertIn("XaiverTargetSelector.CanContinueAuto(actor, enemy)", guard)
        self.assertIn("s.SourceId == actor.EntityId && Array.IndexOf(statuses, s.StatusId) >= 0", source)
        self.assertIn("!float.IsFinite(s.RemainingTime) || s.RemainingTime > 2.5f", source)
        self.assertIn("return Enemy(root, upgrades)", source)
