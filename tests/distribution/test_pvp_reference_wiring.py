import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2] / "src/DalamudPlugin"


class PvpReferenceWiring(unittest.TestCase):
    def test_reference_tab_only_reads_the_pvp_action_sheet(self):
        panel = (ROOT / "PvP/XaiverPvpPanel.cs").read_text(encoding="utf-8")
        menu = (ROOT / "StatusWindow.cs").read_text(encoding="utf-8")
        navigation = menu.split("[] Pages =", 1)[1].split("];", 1)[0]
        self.assertIn('("職業循環求解器",', navigation)
        self.assertNotIn('("PvP 職業參考",', navigation)
        self.assertNotIn('("PVE_AI",', navigation)
        self.assertIn('ImGui.RadioButton("PvP 職業參考",', menu)
        self.assertIn("case SolverSection.PvpReference: pvpPanel.Draw();", menu)
        self.assertIn("a.IsPvP, a.IsPlayerAction, a.ClassJob.RowId", panel)
        for operation in ("UseAction", "ActionManager", "TargetManager", "CombatAutoRotation", "TrainingHint"):
            self.assertNotIn(operation, panel)
        self.assertIn("Plugin.ClientState.IsPvP", (ROOT / "PvE/CombatAutoRotation.cs").read_text())

    def test_practice_is_separate_from_player_state_and_action_submission(self):
        panel = (ROOT / "PvP/XaiverPvpPanel.cs").read_text(encoding="utf-8")
        menu = (ROOT / "StatusWindow.cs").read_text(encoding="utf-8")
        self.assertIn("case RotationSolverPage: DrawRotationSolver(); break;", menu)
        self.assertIn("pvpPractice.SelectJob(labJob);", menu)
        workspace = menu.split("private void DrawRotationSolver()", 1)[1].split("private void DrawJobLab(", 1)[0]
        self.assertIn("SolverSection.Pve", workspace)
        self.assertIn("DrawJobLab(showPracticeLink: false)", workspace)
        self.assertIn("case SolverSection.PvpPractice: pvpPractice.Draw();", workspace)
        self.assertNotIn("XaiverPvpPracticePanel", panel)
        self.assertIn("GetExcelSheet<GameAction>(ClientLanguage.English)", panel)
        practice = (ROOT / "PvP/XaiverPvpPracticePanel.cs").read_text(encoding="utf-8")
        self.assertIn("using System.Collections.Generic;", practice)
        self.assertIn('ImGui.Checkbox("啟用 PvP 情境演練", ref enabled)', practice)
        self.assertIn("if (!enabled) return;", practice)
        self.assertNotIn("木人", practice)
        self.assertIn("CreatePvp(jobs[jobIndex].JobRow, XaiverPracticeRules.Pvp,", practice)
        model = (ROOT.parent / "RotationEngine/PvP/XaiverPvpPractice.cs").read_text(encoding="utf-8")
        for source in (practice, model):
            for operation in ("Plugin.", "UseAction", "ActionManager", "ObjectTable", "ClientState",
                              "TargetManager", "FFXIVClientStructs", "SendInput", "HttpClient"):
                self.assertNotIn(operation, source)
        self.assertIn("!inPvP", (ROOT.parent / "RotationEngine/XaiverAutoRun.cs").read_text())

    def test_named_controls_open_existing_windows_without_toggling_combat(self):
        menu = (ROOT / "StatusWindow.cs").read_text(encoding="utf-8")
        config = (ROOT / "XaiverJobDefaultsPanel.cs").read_text(encoding="utf-8")
        plugin = (ROOT / "Plugin.cs").read_text(encoding="utf-8")
        settings = (ROOT / "SettingsWindow.cs").read_text(encoding="utf-8")
        self.assertIn('("主題外觀",', menu)
        self.assertIn('ImGui.Button("開啟主題外觀設定")', menu)
        self.assertIn("statusWindow.OpenAppearanceSettings = settingsWindow.OpenAppearance;", plugin)
        self.assertIn('requestedTab = "顯示";', settings.split("void OpenAppearance()", 1)[1].split("}", 1)[0])
        self.assertIn('ImGui.Button("開啟戰技懸浮窗點擊控制")) openJobCombatOptions?.Invoke();', config)
        self.assertIn("statusWindow.OpenJobCombatOptions = () => jobCombatOptionsWindow.IsOpen = true;", plugin)
        self.assertIn("DrawCombatOptions(config);", config)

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
