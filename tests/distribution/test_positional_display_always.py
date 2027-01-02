import unittest
from pathlib import Path
ROOT=Path(__file__).resolve().parents[2]/'src'/'DalamudPlugin'
UI=(ROOT/'JobCombatOptionsWindow.cs').read_text()
PLUGIN=(ROOT/'Plugin.cs').read_text()
AI=(ROOT/'XaiverBossModAiWindow.cs').read_text()
TIMELINE=(ROOT/'XaiverTimelineJobControls.cs').read_text()

class PositionalDisplayAlways(unittest.TestCase):
    def test_old_saved_and_timeline_bit_no_longer_controls_display(self):
        after=PLUGIN.split('internal static bool WantsPositionalForecast(uint job)',1)[1].split('internal static bool VnavPositionalFallbackEnabled',1)[0]
        self.assertIn('XaiverPositionalDisplayPolicy.CanDisplay',after)
        self.assertNotIn('MeleeQuickOptions(',after)
        self.assertIn('actor.ClassJob.RowId == job',after)
        self.assertIn('ClientState.IsLoggedIn',after)
        self.assertIn('ClientState.IsPvP',after)
        self.assertIn('ConditionFlag.Unconscious',after)
        footer=UI.split('FooterText(CombatAutoRotation runtime',1)[1].split('private static float FooterWrapWidth',1)[0]
        self.assertIn('Plugin.WantsPositionalForecast(row)',footer)
        self.assertNotIn('XaiverMeleeQuickOption.Position |',footer)
        self.assertIn('hint ?? "技能身位：暫無提示"',footer)
        hint=UI.split('PositionalHint(CombatAutoRotation runtime)',1)[1].split('private void DrawAutomaticPositional()',1)[0]
        self.assertIn('XaiverPveTarget.CanDamage(target)',hint)
        self.assertIn('runtime.SelectedEncounterTarget',hint)
        self.assertIn('Plugin.TimelineExecutor.Active',hint)

    def test_remove_only_visual_toggle_preserve_true_north_and_ai_and_old_timeline_key(self):
        group=UI.split('positionalGroupStart = buttons.Count;',1)[1].split('void Add(string label',1)[0]
        self.assertIn('Add("真北", DrawAutomaticPositional)',group)
        self.assertIn('Add("", () => ImGui.TableNextColumn())',group)
        self.assertIn('AddMelee(XaiverMeleeQuickOption.BossModPosition, floatingOverlay ? "AI" : "AI身位",',group)
        self.assertNotIn('AddPosition()',UI)
        self.assertIn('Describe(XaiverMeleeQuickOption.Position, "身位提示（固定顯示）"',group)
        self.assertNotIn('Checkbox("顯示下一招身位"',AI)
        self.assertIn('身位提示：固定顯示',AI)
        self.assertIn('Checkbox("身位不符時允許循環使用真北"',AI)
        self.assertIn('if (descriptor.Key == FlagKey(XaiverMeleeQuickOption.Position)) continue;',TIMELINE)
        self.assertIn('if (change.Key == FlagKey(XaiverMeleeQuickOption.Position)) continue;',TIMELINE)

if __name__=='__main__':unittest.main()
