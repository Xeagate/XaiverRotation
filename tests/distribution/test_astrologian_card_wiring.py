"""Conservative source checks for a card request with an explicitly selected focus."""
from pathlib import Path
import unittest


class AstrologianCardWiring(unittest.TestCase):
    def setUp(self):
        self.root = Path(__file__).parents[2] / "src" / "DalamudPlugin"
        self.healer = (self.root / "PvE/HealerAutoRotation.cs").read_text()
        self.command = (self.root / "Plugin.cs").read_text()
        self.auto = (self.root / "PvE/CombatAutoRotation.cs").read_text()

    def test_card_command_only_for_running_astrologian(self):
        self.assertIn('case "card":\n                autoRotation.RequestAstrologianCard();', self.command)
        self.assertIn('if (IsRunning && session.Job == 33)', self.auto)
        self.assertIn('cardRequestUntil = Environment.TickCount64 + 7_500;', self.healer)
        stop = self.healer.split('public void Stop(string reason)', 1)[1].split('internal void RequestAstrologianCard()', 1)[0]
        self.assertIn('CancelCardRequest();', stop)
        self.assertIn('cardDrawPendingUntil = 0;', stop)

    def test_manual_focus_has_to_still_match_before_card(self):
        self.assertIn('ally.GameObjectId != cardTarget || !IsCardPartyMember(cardTarget)', self.healer)
        self.assertIn('Ready("Play I", cardTarget, "The Balance", "The Spear")', self.healer)
        self.assertIn('if (card.Name is "The Balance" or "The Spear")', self.healer)
        self.assertIn('XaiverLiveDiagnostics.Readiness(m->GetActionStatus(ActionType.Action, adjusted, target), adjusted) != 0', self.healer)
        self.assertNotIn('Plugin.TargetManager.Target =', self.healer)
        self.assertNotIn('Plugin.TargetManager.FocusTarget =', self.healer)

    def test_healing_and_existing_cards_not_overridden(self):
        self.assertLess(self.healer.index('if (need.Target != 0)'), self.healer.index('33 => ChooseAstrologianDamageWeave()'))
        self.assertIn('CardSlotEmpty("Play III") && CardSlotEmpty("Minor Arcana")', self.healer)
        self.assertIn('if (oracle.Valid) return oracle;', self.healer)
        self.assertIn('CanSpendLordOfCrowns(distance, divination, divinationEnabled, drawReady)', self.healer)
        self.assertIn('var crown = Center("Minor Arcana", "Lord of Crowns")', self.healer)
        self.assertIn('return crown.Name is "Lord of Crowns" ? crown : default;', self.healer)
