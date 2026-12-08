import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2] / "src/DalamudPlugin"


class PvpReferenceWiring(unittest.TestCase):
    def test_reference_tab_only_reads_the_pvp_action_sheet(self):
        panel = (ROOT / "PvP/XaiverPvpPanel.cs").read_text(encoding="utf-8")
        menu = (ROOT / "StatusWindow.cs").read_text(encoding="utf-8")
        navigation = menu.split("[] Pages =", 1)[1].split("];", 1)[0]
        self.assertNotIn('("職業循環求解器",', navigation)
        self.assertIn("職業循環求解器 求解器 PvE 循環 PvP 職業參考 PvP 情境演練", navigation)
        self.assertNotIn('("PvP 職業參考",', navigation)
        self.assertNotIn('("PVE_AI",', navigation)
        self.assertIn('ImGui.RadioButton("PvP 職業參考",', menu)
        self.assertIn("case SolverSection.PvpReference: pvpPanel.Draw(job);", menu)
        self.assertIn("a.IsPvP, a.IsPlayerAction, a.ClassJob.RowId", panel)
        for operation in ("UseAction", "ActionManager", "TargetManager", "CombatAutoRotation", "TrainingHint"):
            self.assertNotIn(operation, panel)
        self.assertIn("Plugin.ClientState.IsPvP", (ROOT / "PvE/CombatAutoRotation.cs").read_text())

    def test_practice_is_separate_from_player_state_and_action_submission(self):
        panel = (ROOT / "PvP/XaiverPvpPanel.cs").read_text(encoding="utf-8")
        menu = (ROOT / "StatusWindow.cs").read_text(encoding="utf-8")
        self.assertIn("case JobWorkspacePage: DrawJobWorkspace(); break;", menu)
        self.assertIn("var job = jobDefaults.SelectedJob;", menu)
        self.assertIn("DrawJobTab(SolverTab, () => DrawRotationSolver(job), focusSolverTab)", menu)
        workspace = menu.split("private void DrawRotationSolver(uint job)", 1)[1].split("private void DrawJobLab(", 1)[0]
        self.assertIn("SolverSection.Pve", workspace)
        self.assertIn("DrawJobLab(job)", workspace)
        self.assertIn("case SolverSection.PvpPractice: pvpPractice.Draw(job);", workspace)
        self.assertIn("XaiverPvpCatalog.Find(jobRow)", panel)
        self.assertNotIn("ObjectTable", panel)
        self.assertNotIn("BeginCombo(", panel)
        self.assertNotIn("XaiverPvpPracticePanel", panel)
        self.assertIn("GetExcelSheet<GameAction>(ClientLanguage.English)", panel)
        practice = (ROOT / "PvP/XaiverPvpPracticePanel.cs").read_text(encoding="utf-8")
        self.assertIn("using System.Collections.Generic;", practice)
        self.assertIn('ImGui.Checkbox("啟用 PvP 情境演練", ref enabled)', practice)
        self.assertIn("if (!enabled) return;", practice)
        self.assertNotIn("木人", practice)
        self.assertIn("internal void Draw(uint jobRow)", practice)
        self.assertIn("if (activeJob != jobRow)", practice)
        self.assertIn("CreatePvp(job.JobRow, XaiverPracticeRules.Pvp,", practice)
        self.assertNotIn('ImGui.BeginCombo("模擬職業"', practice)
        model = (ROOT.parent / "RotationEngine/PvP/XaiverPvpPractice.cs").read_text(encoding="utf-8")
        for source in (practice, model):
            for operation in ("Plugin.", "UseAction", "ActionManager", "ObjectTable", "ClientState",
                              "TargetManager", "FFXIVClientStructs", "SendInput", "HttpClient"):
                self.assertNotIn(operation, source)
        self.assertIn("!inPvP", (ROOT.parent / "RotationEngine/XaiverAutoRun.cs").read_text())

    def test_search_routes_solver_sections_to_job_workspace(self):
        menu = (ROOT / "StatusWindow.cs").read_text(encoding="utf-8")
        navigate = menu.split("private void Navigate(int index)", 1)[1].split("private static float JobBadgeIconSize()", 1)[0]
        self.assertIn("if (MatchesPage(i)) { Navigate(i); break; }", menu)
        self.assertIn("index != JobWorkspacePage", navigate)
        self.assertIn('Has("演練") || Has("情境") || Has("PVE_AI")', navigate)
        self.assertIn('Has("PvP") || Has("職業參考")', navigate)
        self.assertIn('Has("求解") || Has("離線") || Has("模擬") || Has("PvE")', navigate)
        self.assertIn("focusSolverTab = true;", navigate)
        self.assertIn("focus ? ImGuiTabItemFlags.SetSelected", menu)

    def test_named_controls_open_existing_windows_without_toggling_combat(self):
        menu = (ROOT / "StatusWindow.cs").read_text(encoding="utf-8")
        config = (ROOT / "XaiverJobDefaultsPanel.cs").read_text(encoding="utf-8")
        plugin = (ROOT / "Plugin.cs").read_text(encoding="utf-8")
        settings = (ROOT / "SettingsWindow.cs").read_text(encoding="utf-8")
        self.assertIn('("主題外觀",', menu)
        self.assertNotIn('ImGui.Button("開啟主題外觀設定")', menu)
        self.assertNotIn('ImGui.Button("切換技能 HUD")', menu)
        self.assertIn("case AppearancePage: DrawAppearanceSettings?.Invoke(); break;", menu)
        self.assertIn("statusWindow.DrawAppearanceSettings = settingsWindow.DrawDisplay;", plugin)
        self.assertIn("internal void DrawDisplay()", settings)
        self.assertIn('ImGui.Button("開啟戰技懸浮窗")) toggleJobCombatOptions?.Invoke();', config)
        self.assertIn("statusWindow.ToggleJobCombatOptions = () => SetJobCombatOptionsVisible(!jobCombatOptionsWindow.IsOpen);", plugin)
        self.assertIn("combatControls.Draw(config, rotation);", config)

    def test_practice_uses_verified_pvp_names(self):
        import re
        jobs = ROOT.parent / "RotationEngine/Jobs"
        maps = (ROOT / "UiZhTw.OfficialActionNames.cs").read_text(encoding="utf-8")
        official = set(re.findall(r'\["([^"]+)"\]', maps.split("OfficialPvpActionNames", 1)[1]))
        lessons = set()
        for job in sorted(jobs.glob("*/*/Rotation.cs")):
            source = job.read_text(encoding="utf-8")
            with self.subTest(job=job.parent.name):
                profile = source.split("#region PvP Offline", 1)[1].split('Job(', 1)[1].split('delay:', 1)[0]
                labels = re.findall(r'"([^"]+)"', profile)
                self.assertEqual(len(labels), 6)
                names, lesson = labels[:5], labels[-1]
                self.assertEqual(len(set(names)), 5)
                self.assertEqual(set(names) - official, set())
                lessons.add(lesson)
        self.assertEqual(len(lessons), 21)
