import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
ROTATION = (ROOT / "src/DalamudPlugin/PvE/CombatAutoRotation.cs").read_text(encoding="utf-8")

class SelectedPullWiringTests(unittest.TestCase):
    def test_single_native_submission_after_selected_target_checks(self):
        method = ROTATION.split("private unsafe void TrySelectedPull(", 1)[1].split("public void Update(", 1)[0]
        self.assertEqual(1, method.count("manager->UseAction("))
        self.assertNotIn("TargetManager.Target =", method)
        self.assertNotIn("XaiverTargetSelector.Select(", method)
        submission = method.index("manager->UseAction(")
        for required in ("Plugin.IsTraining", "timelineOwnsActions", "HasVisibleCountdown()",
                         "IsTeachingTarget(enemy)", "GetActionInRangeOrLoS", "Plugin.AllowsSkill(", "Plugin.TrainingBlocksSubmission(",
                         "action.EffectRange != 0", "Target?.GameObjectId != target"):
            self.assertIn(required, method[:submission])
        self.assertIn("!SelectedPullEnabled", method[:submission])
        self.assertIn("XaiverNativeHostileRange.SelectedPullAllows(row, actor, enemy, starterRange)", method[:submission])
        self.assertIn("XaiverSelectedPullRanged.Ready(manager, actor, enemy, selectedPullStarter, row, starterRange, now)", method[:submission])
        helper = (ROOT / "src/DalamudPlugin/PvE/XaiverSelectedPullRanged.cs").read_text(encoding="utf-8")
        self.assertIn("IsConfirmedNativeVeto(starterRange)", helper)
        self.assertIn("XaiverNativeHostileRange.SelectedPullAllows(rows.Row,local,fresh", helper)
        self.assertIn("Plugin.Condition[ConditionFlag.InCombat]", helper)
        self.assertNotIn("UseAction(", helper)
        self.assertNotIn("TargetManager.Target =", helper)
        self.assertIn("selectedPull.MarkSubmitted(", method[submission:])
        self.assertEqual(1, ROTATION.count("selectedPull.MarkSubmitted("))
        self.assertNotIn("selectedPull.MarkSubmitted(", method[:submission])

    def test_starter_job_row_and_submission_diagnostics(self):
        method = ROTATION.split("private unsafe void TrySelectedPull(", 1)[1].split("private bool PreserveManualChannel(", 1)[0]
        self.assertIn("Owned(candidate.ClassJob.RowId)", method)
        self.assertIn("candidate.ClassJobLevel > actor.Level", method)
        self.assertIn("action.ClassJobLevel > actor.Level", method)
        self.assertIn("rangeAllowed ? manager->GetActionStatus(ActionType.Action, row, target) : 0", method)
        send = method.index("manager->UseAction(")
        self.assertNotIn("XaiverDecisionStage.Submission", method[:send])
        self.assertIn("XaiverDecisionReason.NativeRejected", method[send:])
        self.assertLess(method.index("selectedPull.MarkSubmitted("), method.index("XaiverDecisionReason.Accepted"))
        self.assertIn("python3 tests/NativeSelectedPull.SmokeTests/run-controller.py", (ROOT/".github/workflows/ci.yml").read_text(encoding="utf-8"))

    def test_only_out_of_combat_arm_can_reach_submission(self):
        update = ROTATION.split("public void Update(", 1)[1]
        self.assertEqual(1, update.count("TrySelectedPull("))
        wait = update.split("== XaiverRotationPhase.WaitingForCombat)", 1)[1].split("if (timelineOwnsActions)", 1)[0]
        self.assertIn("if (selectedPull.CanAttempt(SelectedPullEnabled, IsEnabled, inCombat, alive, Plugin.IsTraining))", wait)
        self.assertIn("TrySelectedPull(actor, now, timelineOwnsActions)", wait)

    def test_compact_pull_is_separate_from_mode_clicks(self):
        src = (ROOT / "src/DalamudPlugin/FloatingControlWindow.cs").read_text(encoding="utf-8")
        row = src.split("private void DrawCompactRow(", 1)[1].split("private bool DrawCompactIcon(", 1)[0]
        pull = src.split("private void DrawCompactPullToggle(", 1)[1].split("private void DrawLockToggle(", 1)[0]
        self.assertEqual(1, src.count("DrawCompactPullToggle(layout);"))
        self.assertLess(row.index("DrawModes("), row.index("DrawCompactPullToggle("))
        self.assertLess(row.index("DrawCompactPullToggle("), row.index("DrawLockToggle("))
        self.assertEqual(1, src.count("configuration.SetSelectedPullFor("))
        setter = pull.index("configuration.SetSelectedPullFor(job, !active);")
        for gate in ("configuration.SelectedPullFor(job)", "job != 0", "rotation.MayConfigureAutoTarget(job)",
                     'Pill("主動攻擊##FloatingSelectedPull" + job', "&& allowed && Plugin.ObjectTable.LocalPlayer?.ClassJob.RowId == job"):
            self.assertIn(gate, pull[:setter])
        self.assertNotIn("startRotation(", pull)
        self.assertNotIn("UseAction(", pull)
        self.assertNotIn("rotation.Stop(", pull)
        self.assertIn("主動攻擊（主動開怪）", pull)

    def test_explicit_job_workspace_and_no_job_options_shortcut(self):
        ui = (ROOT / "src/DalamudPlugin/StatusWindow.cs").read_text(encoding="utf-8")
        overlay = (ROOT / "src/DalamudPlugin/JobCombatOptionsWindow.cs").read_text(encoding="utf-8")
        self.assertNotIn("SetSelectedPull(", overlay)
        self.assertNotIn("CanArmSelectedPull", overlay)
        self.assertNotIn("SelectedPullArmed", overlay)
        self.assertNotIn("SelectJobAttack(", overlay)
        self.assertIn("jobDefaults.DrawPreset(configuration, autoRotation, ToggleJobCombatOptions, DrawDirectCycleControls)", ui)
        self.assertEqual(1, ui.count("autoRotation.SelectJobAttack("))
        self.assertIn('DrawMode("自動", XaiverFloatingMode.Auto)', ui)
        self.assertIn('DrawMode("手動", XaiverFloatingMode.Manual)', ui)
        self.assertIn('DrawMode("關閉", XaiverFloatingMode.Off)', ui)
        self.assertEqual(1, ui.count("configuration.SetSelectedPullFor(job, activePull)"))
        self.assertIn("var activePull = configuration.SelectedPullFor(job);", ui)
        self.assertIn('ImGui.Checkbox("主動開怪", ref activePull)', ui)
        self.assertNotIn("僅下一次", ui)
        self.assertNotIn("SetSelectedPullFor(", ROTATION + overlay)
        self.assertIn("Plugin.SavedJobOptionConfiguration?.SelectedPullFor(ActiveJob) == true", ROTATION)

    def test_job_preferences_default_off_and_persist_separately_from_delivery(self):
        config = (ROOT / "src/DalamudPlugin/Configuration.cs").read_text(encoding="utf-8")
        self.assertIn("public HashSet<uint> SelectedPullJobs { get; set; } = new();", config)
        self.assertIn("job != 0 && SelectedPullJobs?.Contains(job) == true", config)
        setter = config.split("internal void SetSelectedPullFor(", 1)[1].split("\n    }", 1)[0]
        for token in ("SelectedPullJobs.Add(job)", "SelectedPullJobs.Remove(job)", "Save()"):
            self.assertIn(token, setter)
        plugin = (ROOT / "src/DalamudPlugin/Plugin.cs").read_text(encoding="utf-8")
        runtime = plugin.split("private void UpdateRuntime(", 1)[1]
        self.assertLess(runtime.index("autoRotation.ObserveSelectedPullContext("),
                        runtime.index("if (!autoRotation.IsEnabled)"))
        self.assertEqual(1, ROTATION.count("selectedPull = default;"))
        self.assertIn("selectedPull = default;", ROTATION.split("internal void OnDutyWipe(bool preserveDrkContinuousSession = false)", 1)[1].split("}", 1)[0])
        self.assertIn("selectedPullStarter = 0;", ROTATION.split("public void Stop(", 1)[1].split("private void ResetSession(", 1)[0])
