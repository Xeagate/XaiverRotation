from pathlib import Path
import unittest

PVE = Path(__file__).resolve().parents[2] / "src/DalamudPlugin/PvE"


class BlackMageExactRoute(unittest.TestCase):
    def setUp(self):
        caster = (PVE / "CasterAutoRotation.cs").read_text()
        self.black = caster.split("case 25:", 1)[1].split("case 27:", 1)[0]

    def test_flare_bridge_does_not_replace_legal_single_gcd_when_blocked(self):
        fire = self.black.split("else if (black.InAstralFire)", 1)[1].split("else if (black.InUmbralIce)", 1)[0]
        self.assertIn('var flare = To("Flare");', self.black)
        self.assertIn("XaiverOffensiveAoeGuard.SubmissionAllowed(flare.Row, flare.Target)", self.black)
        self.assertIn("? ReadyBlackFlare() : default", fire)
        self.assertLess(fire.index("ReadyBlackFlare() : default"), fire.index('To("Despair")'))

    def test_levels_12_to_17_preserve_legal_fire_until_fire_ii_unlocks(self):
        fire = self.black.split("else if (black.InAstralFire)", 1)[1].split("else if (black.InUmbralIce)", 1)[0]
        self.assertIn('actor.Level is >= 12 and < 18 ? To("Fire") : default', fire)
        self.assertLess(fire.index('RankedEnemy(fireArea, "Fire II")'), fire.index('? To("Fire") : default'))
        self.assertLess(fire.index('? To("Fire") : default'), fire.index('RankedEnemy(iceArea, "Blizzard II")'))
        self.assertIn("mp >= 800", fire)
        ice = self.black.split("else if (black.InUmbralIce)", 1)[1].split("else choice = First", 1)[0]
        self.assertIn("else if (actor.Level is >= 12 and < 18 &&", ice)
        self.assertLess(ice.index("CanEnterBlackSingleFire"), ice.index('First(To("Freeze")'))

    def test_active_triplecast_is_not_overwritten_while_moving(self):
        caster = (PVE / "CasterAutoRotation.cs").read_text()
        self.assertIn("BlackTriplecastStatus = 1211;", caster)
        movement = self.black.split("Spell BlackMovementInstant()", 1)[1]
        self.assertIn("if (stationary || Own(BlackTriplecastStatus) || Own(167) || now < blackMovementInstantPendingUntil) return default;", movement)
        self.assertLess(movement.index("Own(BlackTriplecastStatus)"), movement.index('Ready(m, Self, "Triplecast"'))
        self.assertIn('charged: true', movement)

    def test_affordable_last_fire_four_precedes_despair(self):
        fire = self.black.split("else if (black.InAstralFire)", 1)[1].split("else if (black.InUmbralIce)", 1)[0]
        keep_soul = 'CanFinishBlackSoulWithFireFour(actor.Level, mp, black.UmbralHearts, black.AstralSoulStacks)'
        self.assertIn(keep_soul, fire)
        self.assertIn('? To("Fire IV") : default', fire.split(keep_soul, 1)[1])
        self.assertLess(fire.index(keep_soul), fire.index('To("Despair")'))
        self.assertLess(fire.index('To("Despair")'), fire.rindex('To("Fire IV")'))

    def test_amplifier_preserves_last_slot_for_imminent_passive_tick(self):
        weave = self.black.split('else choice = First(!lowBlackStarved && black.InAstralFire', 1)[1]
        self.assertIn('XaiverCasterLivePolicy.CanUseBlackAmplifier(black.IsEnochianActive, black.PolyglotStacks, cap,', weave)
        self.assertIn('black.EnochianTimer, recast - elapsed) ? Around("Amplifier") : default', weave)
