from pathlib import Path
import unittest

PLUGIN = Path(__file__).resolve().parents[2] / 'src' / 'DalamudPlugin'

class WorkspaceSimplificationTests(unittest.TestCase):
    def test_default_navigation_retains_all_pages_and_search(self):
        s=(PLUGIN/'StatusWindow.cs').read_text()
        c=(PLUGIN/'Configuration.cs').read_text()
        self.assertIn('public bool WorkspaceAdvancedMode { get; set; }', c)
        self.assertNotIn('顯示進階功能', s)
        self.assertNotIn('configuration.WorkspaceAdvancedMode', s)
        self.assertIn('foreach (var i in SidebarOrder)\n                    if (MatchesPage(i))\n                        Nav(i, NavLabel(i));', s)
        self.assertIn('foreach (var i in SidebarOrder)\n                        if (MatchesPage(i)) { Navigate(i); break; }', s)
        for page in ('QueuePage', 'GameStatusPage', 'DiagnosticsPage', 'AppearancePage'):
            self.assertIn(f'case {page}:', s)
        self.assertIn('ToggleTimeline?.Invoke()', s)
        self.assertIn('ToggleBossModAi?.Invoke()', s)

    def test_current_duty_quick_load_does_not_arm_and_scope_stays_visible(self):
        s=(PLUGIN/'ActionTimelineWindow.cs').read_text()
        shortcut=s.split('private void DrawCurrentDutyShortcut()',1)[1].split('private void DrawPlan()',1)[0]
        self.assertIn('ObservationSource(context.Territory)', shortcut)
        self.assertIn('LoadQuickPlan(observation);', shortcut)
        self.assertIn('!XaiverTimelineQuickMode.IsPassive(plan)', shortcut)
        self.assertNotIn('playback.Arm(',shortcut)
        self.assertIn('Plugin.Condition[ConditionFlag.InCombat]',shortcut)
        self.assertIn('DrawCurrentDutyShortcut();',s)
        self.assertIn('LoadPlan(ImGui.GetClipboardText())',s)

    def test_removed_picker_is_not_referenced(self):
        s=(PLUGIN/'XaiverTimelineEditorPanel.cs').read_text()
        self.assertNotIn('private static void Pick(JsonArray', s)
        self.assertIn('private JsonArray? Rows(', s)

if __name__ == '__main__':
    unittest.main()
