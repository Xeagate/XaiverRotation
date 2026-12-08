from pathlib import Path
import unittest

SRC = Path(__file__).resolve().parents[2] / "src/DalamudPlugin"


class PositionalReacquire(unittest.TestCase):
    def test_reaper_transition_has_early_exact_fallback_not_display_hint(self):
        src = (SRC / "Plugin.cs").read_text()
        lane = src.split("var need = verified", 1)[1].split("var facing =", 1)[0]
        self.assertIn("sameTarget && job == 39 && autoRotation.IsEnabled && !verified", lane)
        self.assertIn("XaiverVerifiedOtherMeleePositionals.Read(actor, target)", lane)
        self.assertIn("!HasEffectivePositionalAreaRoute(actor, target)", lane)

    def test_reaper_native_executioner_morph_does_not_wait_for_late_status(self):
        src = (SRC / "PvE/XaiverManualPositionalPreview.cs").read_text()
        reaper = src.split("case 39:", 1)[1].split("case 41:", 1)[0]
        self.assertIn("XaiverReaperPolicy.HasExecutioner(actor.Level", reaper)
        self.assertIn('gibbet == "Executioner\'s Gibbet" || gallows == "Executioner\'s Gallows"', reaper)
        self.assertIn("!Own(XaiverReaperPolicy.SoulReaver) && !executioner", reaper)
        self.assertIn("Own(XaiverReaperPolicy.Enshrouded)", reaper)


    def test_reaper_soul_spender_releases_the_previous_preview(self):
        src = (SRC / "PvE/MeleeAutoRotation.cs").read_text()
        accepted = src.split("if (nativeWeave) weavesUsed++;", 1)[1].split("reaperPerfectioPendingUntil", 1)[0]
        self.assertIn('nativeWeave && reaperTiming && action.Name is ("Gluttony" or "Blood Stalk"', accepted)
        self.assertIn("Plugin.PositionalHint.InvalidateDecision(job, enemy)", accepted)
