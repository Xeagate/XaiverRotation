import unittest
from pathlib import Path


class AiMovementMenuTests(unittest.TestCase):
    root = Path(__file__).resolve().parents[2]

    def read(self, path):
        return (self.root / path).read_text(encoding="utf-8")

    def test_existing_cell_opens_explicit_menu_and_no_full_dispatch(self):
        window = self.read("src/DalamudPlugin/JobCombatOptionsWindow.cs")
        menu = window.split("private void DrawAiMovement", 1)[1].split("private static string MovementLabel", 1)[0]
        self.assertIn('DrawButton("ai-movement", caption', menu)
        self.assertIn("ImGui.OpenPopup(popup)", menu)
        self.assertIn("Choice(XaiverAiMovementMode.Off)", menu)
        self.assertIn("Choice(XaiverAiMovementMode.PositionalOnly)", menu)
        self.assertIn("ImGui.BeginDisabled(!supported)", menu)
        self.assertIn("Choice(XaiverAiMovementMode.Full", menu)
        self.assertIn("Plugin.ApplyBossModMovementSelection(row, mode)", menu)
        plugin = self.read("src/DalamudPlugin/Plugin.cs")
        self.assertIn("SupportsFullBossModMovement => false", plugin)
        start = plugin.split("internal static void ApplyBossModMovementSelection", 1)[1].split(
            "internal static string BossModPositionStatus", 1
        )[0]
        self.assertIn("SetAiMovementFor(job, mode, SupportsFullBossModMovement)", start)
        self.assertIn("if (mode == XaiverAiMovementMode.PositionalOnly)", start)
        self.assertNotIn("TrySetBossModNativeMovement", start)

    def test_save_preference_not_enable_and_scoped_provider_lease(self):
        config = self.read("src/DalamudPlugin/Configuration.cs")
        self.assertIn("private readonly Dictionary<uint, XaiverAiMovementControl> aiMovementSession", config)
        self.assertIn("AiMovementPreferencesByJob[job] = control.Preferred", config)
        self.assertIn("XaiverMeleeQuickPolicy.Selected(job, MeleeQuickOptionsByJob) & ~flag", config)
        bridge = self.read("src/DalamudPlugin/PvE/XaiverBossModPositionBridge.cs")
        self.assertIn('providerAlreadyNavigating || mode != "Full" || !SetScoped("MovementMode", "PositionalOnly")', bridge)
        self.assertIn('XaiverAiMovementControl.ShouldRestore(current, writtenMovementMode, originalMovementMode)', bridge)
        self.assertIn('Read("MovementMode") != originalMovementMode', bridge)
        self.assertIn("if (startedByXaiver && Installed && !Plugin.TrySetBossModNativeMovement(false))", bridge)
        self.assertIn('if (Read("MovementMode") != "PositionalOnly")', bridge)
