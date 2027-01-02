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
        self.assertIn("rightClick: () => ImGui.OpenPopup(popup)", menu)
        self.assertIn("? XaiverAiMovementMode.Off : configuration.SavedAiMovementPreference(row)", menu)
        self.assertIn("configuration.SetAiMovementPreferenceWhileOff(row, mode", menu)
        self.assertIn("Choice(XaiverAiMovementMode.PositionalOnly)", menu)
        self.assertIn("ImGui.BeginDisabled(!supported)", menu)
        self.assertIn("Choice(XaiverAiMovementMode.Full", menu)
        self.assertIn("Plugin.ApplyBossModMovementSelection(row, mode)", menu)
        plugin = self.read("src/DalamudPlugin/Plugin.cs")
        self.assertIn("SupportsFullBossModMovement => activeBossModPosition?.FullMovementAvailable == true", plugin)
        scope = plugin.split("Configuration.SelectedAiMovement(selectedJob) == XaiverAiMovementMode.Full", 1)[1].split(
            "if (!bossModPosition.StopFullMovement())", 1
        )[0]
        self.assertIn("bossModObservationAllowed && !TimelineExecutor.Active", scope)
        self.assertIn("Condition[ConditionFlag.InCombat]", scope)
        self.assertIn("XaiverPveTarget.IsAttackable(fullTarget)", scope)
        self.assertIn("!XaiverManualPositionalPreview.HasActiveNinjaMudraOrTenChiJin(currentPlayer)", scope)
        self.assertIn("bossModPosition.UpdateFullMovement(selectedJob, allowed, now)", scope)
        self.assertNotIn("EnsureAutoMovement", scope)
        start = plugin.split("internal static void ApplyBossModMovementSelection", 1)[1].split(
            "internal static string BossModPositionStatus", 1
        )[0]
        self.assertIn("SetAiMovementFor(job, mode, SupportsFullBossModMovement)", start)
        self.assertIn("if (mode != XaiverAiMovementMode.Off)", start)
        self.assertNotIn("TrySetBossModNativeMovement", start)

    def test_save_preference_not_enable_and_scoped_provider_lease(self):
        config = self.read("src/DalamudPlugin/Configuration.cs")
        self.assertIn("private readonly Dictionary<uint, XaiverAiMovementControl> aiMovementSession", config)
        self.assertIn("AiMovementPreferencesByJob[job] = control.Preferred", config)
        self.assertIn('XaiverRoleLab.Find(job).Role != "Melee"', config)
        self.assertNotIn("XaiverManualPositionalPreview", config)
        self.assertIn("XaiverMeleeQuickPolicy.Selected(job, MeleeQuickOptionsByJob) & ~flag", config)
        bridge = self.read("src/DalamudPlugin/PvE/XaiverBossModPositionBridge.cs")
        self.assertIn('return mode == "PositionalOnly" && native.Known && !native.External && native.Effective == mode;', bridge)
        self.assertNotIn('SetScoped("MovementMode", "PositionalOnly")', bridge)
        self.assertIn("OfferNativeFull(goal, target, actorPosition, now)", bridge)
        self.assertIn('XaiverAiMovementControl.ShouldRestore(current, writtenMovementMode, originalMovementMode)', bridge)
        self.assertIn('Read("MovementMode") != originalMovementMode', bridge)
        self.assertIn("if (installed is null) return false;", bridge)
        self.assertIn("if (startedByXaiver && installed == true)", bridge)
        self.assertIn("if (!native.Known) return false;", bridge)
        self.assertIn('if (!native.External && native.Effective == "PositionalOnly" &&', bridge)
        self.assertIn('!Plugin.TrySetBossModNativeMovement(false, providerId)) return false;', bridge)
        self.assertIn('if (Read("MovementMode") != "PositionalOnly" || !EffectivePositionalOnly())', bridge)
