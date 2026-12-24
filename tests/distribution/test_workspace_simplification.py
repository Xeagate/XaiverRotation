from pathlib import Path
import unittest

PLUGIN = Path(__file__).resolve().parents[2] / 'src' / 'DalamudPlugin'

class WorkspaceSimplificationTests(unittest.TestCase):
    def test_default_navigation_retains_all_pages_and_search(self):
        s=(PLUGIN/'StatusWindow.cs').read_text()
        c=(PLUGIN/'Configuration.cs').read_text()
        self.assertIn('public bool WorkspaceAdvancedMode { get; set; }', c)
        self.assertIn('configuration.WorkspaceAdvancedMode = advanced;', s)
        self.assertIn('advanced || !string.IsNullOrWhiteSpace(filter) || i == page', s)
        self.assertIn('i is OverviewPage or JobWorkspacePage or ActionsPage or ShortcutsPage or PluginOptionsPage', s)
        self.assertIn('foreach (var i in SidebarOrder)\n                        if (MatchesPage(i)) { Navigate(i); break; }', s)
        for page in ('QueuePage', 'GameStatusPage', 'DiagnosticsPage', 'AppearancePage'):
            self.assertIn(f'case {page}:', s)
        self.assertIn('ToggleTimeline?.Invoke()', s)
        self.assertIn('ToggleBossModAi?.Invoke()', s)

    def test_current_duty_quick_load_does_not_arm_and_scope_stays_visible(self):
        s=(PLUGIN/'ActionTimelineWindow.cs').read_text()
        quick=s.split('private void DrawQuickPlan()',1)[1].split('private void DrawPlan()',1)[0]
        self.assertIn('ObservationSource(context.Territory)', quick)
        self.assertIn('LoadQuickPlan(currentObservation);', quick)
        self.assertIn('plan.Matches(context.Job, context.Territory)', quick)
        self.assertIn('if (simple) LoadQuickPlan(source, origin);', quick)
        self.assertIn('LoadQuickPlan(ImGui.GetClipboardText())', quick)
        self.assertNotIn('playback.Arm(',quick)
        self.assertIn('!plan.Matches(current.Job, current.Territory)',s)
        self.assertIn('Plugin.Condition[ConditionFlag.InCombat]',s)

    def test_removed_picker_is_not_referenced(self):
        s=(PLUGIN/'XaiverTimelineEditorPanel.cs').read_text()
        self.assertNotIn('private static void Pick(JsonArray', s)
        self.assertIn('private JsonArray? Rows(', s)

if __name__ == '__main__':
    unittest.main()
