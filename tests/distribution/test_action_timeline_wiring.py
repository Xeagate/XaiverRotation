import unittest
from pathlib import Path


PLUGIN = Path(__file__).resolve().parents[2] / "src/DalamudPlugin"


class ActionTimelineWiringTests(unittest.TestCase):
    def test_timeline_has_read_only_entry_points_and_observes_combat_before_solver(self):
        plugin = (PLUGIN / "Plugin.cs").read_text(encoding="utf-8")
        settings = (PLUGIN / "SettingsWindow.cs").read_text(encoding="utf-8")
        status = (PLUGIN / "StatusWindow.cs").read_text(encoding="utf-8")
        window = (PLUGIN / "ActionTimelineWindow.cs").read_text(encoding="utf-8")
        hook = plugin.split("Trace { get; } = new(onAccepted:", 1)[1].split("public Configuration", 1)[0]
        self.assertIn("Timeline.RecordAccepted(entry);", hook)
        self.assertIn("windowSystem.AddWindow(actionTimeline)", plugin)
        self.assertIn('case "timeline":', plugin)
        self.assertNotIn('ImGui.Button("時間軸編輯器##Xaiver時間軸")', settings)
        nav = status.split("var showNavigation", 1)[1].split("DrawSidebarFooter();", 1)[0]
        self.assertIn('ImGui.Button("時間軸編輯器##Xaiver時間軸", new Vector2(-1, 0))) ToggleTimeline?.Invoke();', nav)
        self.assertIn("statusWindow.ToggleTimeline = ToggleTimelineUi;", plugin)
        self.assertIn('case "timeline":\n                ToggleTimelineUi();', plugin)
        self.assertIn("private void ToggleTimelineUi() => actionTimeline.Toggle();", plugin)
        update = plugin.split("private void OnFrameworkUpdate", 1)[1]
        self.assertLess(update.index("Timeline.ObserveCombat"), update.index("if (!autoRotation.IsEnabled)"))
        self.assertIn("ClientState.IsLoggedIn && !ClientState.IsPvP", update)
        self.assertIn("不等於已命中", window)
        self.assertNotIn("UseAction", window)


    def test_macro_page_keeps_all_shortcuts_and_settings_has_no_duplicate_tab(self):
        status = (PLUGIN / "StatusWindow.cs").read_text(encoding="utf-8")
        settings = (PLUGIN / "SettingsWindow.cs").read_text(encoding="utf-8")
        plugin = (PLUGIN / "Plugin.cs").read_text(encoding="utf-8")
        self.assertNotIn('DrawTab("快捷指令"', settings)
        self.assertNotIn("OpenShortcuts", settings)
        self.assertNotRegex(plugin, r"settingsWindow\.(Open|Toggle)Timeline")
        self.assertIn("controlWindow.OpenShortcuts = statusWindow.OpenShortcuts;", plugin)
        commands = status.split("private void DrawShortcuts()", 1)[1].split("private void DrawShortcut(", 1)[0]
        for name in ("manual", "auto", "stop", "toggle", "jobs", "settings", "control", "float", "hud", "timeline", "hotkeys", "card"):
            self.assertEqual(commands.count(f'"/xaiver {name}"'), 1)
        self.assertEqual(commands.count('"/xaiver"'), 1)
        self.assertEqual(commands.count("ImGui.BeginTable(\"XaiverCommands\""), 1)
        self.assertNotIn("XaiverNavigationCommands", commands)
        self.assertNotIn('"/xaiver start"', commands)
        self.assertNotIn('"/xaiver options"', commands)
        self.assertNotRegex(commands, r"(Open|Toggle)Timeline")

    def test_native_editor_is_an_inline_tab_next_to_timeline_editing(self):
        editor = (PLUGIN / "XaiverTimelineEditorPanel.cs").read_text(encoding="utf-8")
        timeline = (PLUGIN / "ActionTimelineWindow.cs").read_text(encoding="utf-8")
        project = (PLUGIN / "XaiverRotation.Dalamud.csproj").read_text(encoding="utf-8")
        plugin = (PLUGIN / "Plugin.cs").read_text(encoding="utf-8")
        self.assertIn('editor.BeginReadableEditorTab("時間軸編輯", ImGuiTabItemFlags.None)', timeline)
        self.assertIn('editor.BeginReadableEditorTab("診斷", ImGuiTabItemFlags.None)', timeline)
        overview = timeline.split("private void DrawPlan()", 1)[1].split("private void DrawEditing()", 1)[0]
        editing = timeline.split("private void DrawEditing()", 1)[1].split("private void DrawDiagnostics()", 1)[0]
        self.assertIn("DrawRecentPlans();", editing)
        self.assertIn("DrawRaidApplication(plan);", editing)
        self.assertNotIn("editor.Draw(", editing)
        self.assertIn("XaiverTimelineOverview.State(", overview)
        self.assertIn("DrawPlaybackControls(current);", overview)
        self.assertIn("current.Warnings.Count", overview)
        self.assertNotIn("DrawRaidApplication(", overview)
        self.assertNotIn("DrawRecentPlans(", overview)
        self.assertIn("editor.Draw(dialogs, loadedSource, ApplyEditorDraft)", timeline)
        self.assertNotIn("actionTimeline.EditorWindow", plugin)
        self.assertNotIn("EditorWindow.Open()", timeline)
        editing_tab = timeline.index('editor.BeginReadableEditorTab("時間軸編輯", ImGuiTabItemFlags.None)')
        editor_tab = timeline.index('editor.BeginReadableEditorTab("Xaiver 時間軸編輯器"')
        self.assertLess(editing_tab, editor_tab)
        self.assertLess(timeline.index('editor.BeginReadableEditorTab("診斷"'), editor_tab)
        self.assertIn("ImGuiTabItemFlags.Trailing | ImGuiTabItemFlags.NoReorder", timeline[editing_tab:editor_tab])
        self.assertIn(': base("Xaiver時間軸###XaiverCombatTimeline")', timeline)
        self.assertNotIn("XaiverPtlEditor.Open", timeline)
        self.assertNotIn("Xaiver.Dalamud.Ptl.", project)
        for label in ("錨點", "行為組", "倒數", "起手 GCD／插技", "進階 JSON", "驗證並套用", "驗證並儲存新檔"):
            self.assertIn(label, editor)
        self.assertIn("validated = draft.Validate();", editor)
        self.assertIn("XaiverLocalActionRows.DisplayName(row)", editor)
        self.assertIn("draft.FreshNodeIds", editor)

    def test_explicit_executable_apply_arms_without_starting_rotation(self):
        timeline = (PLUGIN / "ActionTimelineWindow.cs").read_text(encoding="utf-8")
        apply = timeline.split("private bool ApplyEditedPlan(", 1)[1].split("private void UnloadPlan()", 1)[0]
        self.assertIn("playback.IsArmed || playback.InProgress || Plugin.TimelineExecutor.RetryPending", apply)
        self.assertIn("playback.Load(parsed);", apply)
        self.assertIn("autoArm && plan.HasLiveSkillNodes && !plan.HasNativePartyRaidwideIntents && !plan.ReferenceOnly && !plan.IsObservedRaidPreview && !plan.ExecutesOpener", apply)
        self.assertIn("playback.Arm(context, Plugin.Condition[ConditionFlag.InCombat], useLiveSkills: true)", apply)
        self.assertIn("!rotation.IsEnabled || Plugin.IsTraining", apply)
        self.assertIn("plan.Job == 0 || plan.Territory == 0", apply)
        self.assertNotIn("rotation.Start(", apply)
        self.assertNotIn("UseAction(", apply)


    def test_timeline_workspace_has_native_tabs_and_no_implicit_playback(self):
        editor = (PLUGIN / "XaiverTimelineEditorPanel.cs").read_text(encoding="utf-8")
        timeline = (PLUGIN / "ActionTimelineWindow.cs").read_text(encoding="utf-8")
        for label in ("基本設定", "區間編輯器", "FF Logs 戰鬥紀錄", "進階 JSON"):
            self.assertIn(f'"{label}"', editor)
        self.assertIn('BeginTable("XaiverTimelineRegionColumnsV5", 4', editor)
        self.assertIn("DrawRuler(anchors);", editor)
        self.assertIn("XaiverStaticTimelineImport.Parse(staticImport)", editor)
        self.assertIn("recentPlans.Count > 8", timeline)
        self.assertIn("ApplyEditedPlan(plan, source, id, autoArm: true);", timeline)
        for forbidden in ("UseAction(", ".Arm(", "Process.Start("):
            self.assertNotIn(forbidden, editor)

    def test_detailed_timeline_editing_stays_inert(self):
        editor = (PLUGIN / "XaiverTimelineEditorPanel.cs").read_text(encoding="utf-8")
        opener = (PLUGIN / "XaiverTimelineEditorPanel.OpenerImport.cs").read_text(encoding="utf-8")
        self.assertIn("DrawPrOpenerImport();", editor)
        self.assertIn("new XaiverTimelineRuler(span, StepMilliseconds[regionStep], groups)", editor)
        self.assertIn("ImGui.IsItemClicked(ImGuiMouseButton.Right)", editor)
        self.assertIn("offsetSeconds: from + tickMs / 1000d", editor)
        self.assertIn('note["IsCommentAnchor"] = true', editor)
        self.assertIn("DrawNodePicker(group, 0, ref visited)", editor)
        self.assertIn("DrawNodeProperties(node)", editor)
        self.assertIn("XaiverPrOpenerText.Parse", opener)
        self.assertIn("Reset(preview.Draft)", opener)
        for forbidden in ("UseAction(", ".Arm(", "Process.Start(", "CSharpCompilation"):
            self.assertNotIn(forbidden, editor + opener)

    def test_undo_and_opener_preview_are_inert_and_do_not_implicitly_mutate_missing_fields(self):
        editor = (PLUGIN / "XaiverTimelineEditorPanel.cs").read_text(encoding="utf-8")
        opener = (PLUGIN / "XaiverTimelineEditorPanel.OpenerImport.cs").read_text(encoding="utf-8")
        self.assertIn("RestoreSnapshot(editHistory.Undo())", editor)
        self.assertIn("RestoreSnapshot(editHistory.Redo())", editor)
        self.assertIn("recordHistory: false", editor)
        self.assertIn("selectedNode = selectedNodeGroup = null", editor)
        self.assertIn("!row.ContainsKey(key) && ImGui.SmallButton", editor)
        self.assertIn("DrawImportedSequence(preview.Draft)", opener)
        self.assertIn("offsetSeconds", opener)
        self.assertIn("secondsRemaining", opener)
        self.assertNotIn(".Arm(", opener)

    def test_recent_list_edits_and_preserves_live_playback_when_deleting(self):
        timeline = (PLUGIN / "ActionTimelineWindow.cs").read_text(encoding="utf-8")
        editor = (PLUGIN / "XaiverTimelineEditorPanel.cs").read_text(encoding="utf-8")
        listing = timeline.split("private void DrawRecentPlans()", 1)[1].split("private void DrawRecentDeleteDialog()", 1)[0]
        self.assertIn('ImGui.TableSetupColumn("操作", ImGuiTableColumnFlags.WidthFixed', listing)
        self.assertIn('ImGui.SmallButton("編輯")', listing)
        self.assertIn('ImGui.SmallButton("刪除")', listing)
        self.assertIn("editor.TryEditRecent(id, source)", listing)
        self.assertIn("selectInlineEditor = true;", listing)
        delete = timeline.split("private void DrawRecentDeleteDialog()", 1)[1].split("private bool RunPreflight", 1)[0]
        self.assertIn('ImGui.Button(origin is null ? "確認移除" : "永久刪除原始檔")', delete)
        self.assertIn("origin.FullPath", delete)
        self.assertLess(delete.index("origin?.DeleteIfUnchanged()"), delete.index("recentPlans.RemoveAt(index);"))
        data = (PLUGIN / "XaiverTimelineEditorData.cs").read_text(encoding="utf-8")
        self.assertIn("XaiverTimelineEditorData.ReadTimelineFile(path)", timeline)
        self.assertIn("XaiverTimelineFileOrigin.Capture(path, bytes)", data)
        self.assertIn("recentPlans.RemoveAt(index);", delete)
        for forbidden in ("File.Delete", "UnloadPlan(", "playback.", "TimelineExecutor"):
            self.assertNotIn(forbidden, delete)
        self.assertIn("ApplyEditedPlan(plan, source, editor.RecentDraftId, editor.DraftFileOrigin, autoArm: true)", timeline)
        self.assertIn("row.Id == recentId ||", timeline)
        self.assertIn("origin ??= previous.Origin;", timeline)
        self.assertIn("recentId: editHistory.CurrentRecentId", editor)
        self.assertIn("ReadDraftFile(path)", editor)
        self.assertIn("Reset(opened, fileOrigin: origin)", editor)
        self.assertIn("fileOrigin: editHistory.CurrentFileOrigin", editor)

    def test_native_anchor_workflow_preserves_selection_and_linked_node_scope(self):
        editor = (PLUGIN / "XaiverTimelineEditorPanel.cs").read_text(encoding="utf-8")
        pick = editor.split('ImGui.Button("依時間排序")', 1)[1].split("private void DrawAnchorProperties", 1)[0]
        self.assertIn("anchors.IndexOf(selected)", pick)
        self.assertNotIn("DeepClone()", pick)
        self.assertIn("draft.InsertFunctionalAnchor", editor)
        self.assertIn("XaiverTimelineDraft.ContainsNode(group, selection)", editor)
        self.assertIn("XaiverTimelineRuler.SpanMs(start, end)", editor)

    def test_save_new_draft_never_overwrites_an_existing_file(self):
        editor = (PLUGIN / "XaiverTimelineEditorPanel.cs").read_text(encoding="utf-8")
        self.assertIn('ImGui.Button("另存新檔",', editor)
        data = (PLUGIN / "XaiverTimelineEditorData.cs").read_text(encoding="utf-8")
        self.assertIn("WriteNewDraftFile(path, snapshot)", editor)
        self.assertIn("new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None)", data)
        self.assertIn("File.Move(temporary, path, overwrite: false)", data)
        self.assertNotIn("File.WriteAllText(path, snapshot", editor)

    def test_import_export_use_same_safe_file_paths_and_literal_text(self):
        window = (PLUGIN / "ActionTimelineWindow.cs").read_text(encoding="utf-8")
        self.assertIn("XaiverTimelineEditorData.ReadTimelineFile(path)", window)
        self.assertIn("XaiverTimelineEditorData.WriteNewDraftFile(path, json)", window)
        self.assertNotIn("ImGui.TextWrapped(text)", window)
        self.assertIn("try { ImGui.TextUnformatted(text); }", window)


    def test_calibration_and_region_workspace_share_selection(self):
        ui = (PLUGIN / "XaiverTimelineEditorPanel.cs").read_text()
        library = (PLUGIN / "XaiverTimelineEditorPanel.Ultimates.cs").read_text()
        tabs = ui.split("string[] Tabs = [", 1)[1].split("];", 1)[0]
        self.assertEqual(tabs.count("EditorTab"), 1)
        self.assertNotIn("區間編輯器", tabs)
        self.assertIn('const string EditorTab = "區間編輯器"', ui)
        self.assertIn("if (tab == EditorTab) DrawTimelineWorkspace(anchors, entries);", ui)
        self.assertIn("selectedTab = EditorTab;", library)
        self.assertNotIn("DrawAnchorWorkspace", ui)
        view = ui.split("private void DrawTimelineWorkspace", 1)[1].split("private void Region", 1)[0]
        self.assertIn('"絕對錨點校準"', tabs)
        calibration = ui.split('if (tab == "絕對錨點校準")', 1)[1].split('if (tab == EditorTab)', 1)[0]
        self.assertIn("DrawAnchorProperties(anchors, entries)", calibration)
        self.assertIn("selectedTab = EditorTab", calibration)
        self.assertNotIn("DrawAnchorProperties(anchors, entries)", view)
        self.assertNotIn("DrawRuler(anchors)", view)
        self.assertIn("DrawAnchorList(anchors, filterTechnical: true, entries: entries)", view)
        self.assertIn("DrawPhaseOverview(anchors);", view)
        self.assertIn('Region("全場階段", phaseHeight', view)
        self.assertIn('Region("全場錨點"', view)
        self.assertIn('Region("已安排技能"', view)
        self.assertIn("DrawScheduledEntries(anchors, entries)", view)
        self.assertIn("ImGui.SetScrollHereY(.15f);", ui)
        self.assertNotIn("自訂起手", tabs)
        self.assertNotIn("固定時間文字匯入", tabs)
        self.assertNotIn("除錯資訊", tabs)
        self.assertIn("DrawValidationWarnings();", ui)
        self.assertIn("DrawRuler(anchors)", calibration)
        self.assertIn("Reset(XaiverTimelineOverview.MachinistReplay())", ui)
        for call in ("DrawUltimateBossTrack(phase)",
                     "DrawRegionRuler(anchors, entries)", "DrawEntryProperties(anchors, entries)", "DrawRegionNodes(anchors, entries)"):
            self.assertIn(call, view)


    def test_workspace_tabs_precede_toolbar_and_keep_name_status_and_actions(self):
        editor = (PLUGIN / "XaiverTimelineEditorPanel.cs").read_text(encoding="utf-8")
        start = editor.index('ImGui.BeginTabBar("XaiverTimelineEditorWorkspaceCalibrationV3"')
        self.assertNotIn("ImGuiTabItemFlags.Trailing | ImGuiTabItemFlags.NoReorder", editor)
        commands = editor.index("DrawEditorCommands(dialogs, loadedSource, apply);")
        self.assertLess(start, commands)
        self.assertLess(commands, editor.index("DrawTab(tab, dialogs);"))
        self.assertIn("DrawDocumentToolbar(dialogs, loadedSource);", editor.split("private void DrawEditorCommands", 1)[1])
        bar = editor.split("private void DrawDocumentToolbar", 1)[1].split("private static string FitDocumentTitle", 1)[0]
        self.assertIn('Text(draft.Root["Meta"] as JsonObject, "Name")', bar)
        self.assertIn('dirty || jsonEdited ? "● 未儲存" : "已儲存"', bar)
        self.assertIn("ImGui.TextUnformatted(displayTitle)", bar)
        self.assertIn("ImGui.BeginTooltip()", bar)
        self.assertIn("ImGui.TextUnformatted(title)", bar)
        labels = ('ImGui.Button("新建"', 'ImGui.Button("載入"', 'ImGui.Button("另存新檔"')
        positions = [bar.index(label) for label in labels]
        self.assertEqual(positions, sorted(positions))
        self.assertIn("stack ? frame + verticalGap", bar)
        self.assertIn('if (ImGui.Button("另存新檔", new Vector2(saveWidth, frame)) && Check())', bar)
        self.assertIn("SaveEditorDraftCopy(dialogs);", bar)
        self.assertNotIn("apply(", bar)

    def test_editor_scope_and_selected_event_interval(self):
        editor = (PLUGIN / "XaiverTimelineEditorPanel.cs").read_text(encoding="utf-8")
        boss = (PLUGIN / "XaiverTimelineEditorPanel.Ultimates.cs").read_text(encoding="utf-8")
        self.assertNotIn('EditorTab, "職業技能"', editor)
        self.assertNotIn('另存絕巴哈木人測試版', editor)
        self.assertIn('ScopeDropdown(obj, "JobId", "職業"', editor)
        self.assertIn('ScopeDropdown(obj, "TerritoryId", "區域／副本"', editor)
        self.assertIn('DrawRaidObservation(apply);', editor)
        self.assertLess(editor.index('複製草稿 JSON'), editor.index('DrawRaidObservation(apply);'))
        self.assertIn('focusedBossCue = At(entries, row.EntryIndex);', boss)
        self.assertIn('x.Offset >= from && x.Offset < until', editor)
        self.assertIn('offsetSeconds: from + tickMs / 1000d', editor)

class DrkContinuousSessionWiring(unittest.TestCase):
    def test_explicit_session_lease_never_starts_rotation_or_generic_sender(self):
        byroot=Path(__file__).parents[2]/"src"
        plugin=(byroot/"DalamudPlugin/Plugin.cs").read_text()
        ui=(byroot/"DalamudPlugin/ActionTimelineWindow.cs").read_text()
        driver=(byroot/"DalamudPlugin/PvE/CombatAutoRotation.cs").read_text()
        scopes=(byroot/"DalamudPlugin/PvE/XaiverDrkContinuousNative.cs").read_text()
        playback=(byroot/"RotationEngine/XaiverTimelinePlayback.cs").read_text()
        policy=(byroot/"RotationEngine/XaiverDrkContinuousPull.cs").read_text()
        self.assertNotIn("允許本次副本連續戰鬥（黑騎 ST V3 自動減傷）",ui)
        self.assertIn("if(autoArm && XaiverTimelinePlayback.SupportsDrkContinuous(plan))",ui)
        self.assertIn("playback.RequestDrkLoad(",ui)
        self.assertIn("!XaiverTimelinePlayback.SupportsDrkContinuous(plan) && !playback.IsDrkContinuousEnabled",ui)
        self.assertIn("else if (XaiverTimelinePlayback.SupportsDrkContinuous(plan))",ui)
        self.assertIn("Plugin.PlayerState.ContentId",scopes)
        self.assertIn("TimelinePlayback.OnDrkTerritoryChanged(territory)",plugin)
        self.assertIn("TimelinePlayback.ObserveDrkLoad(",plugin)
        self.assertIn("retainPending",plugin)
        self.assertIn("drkPendingLoad=null;",playback)
        self.assertIn("取消黑騎連續戰鬥授權",ui)
        self.assertIn("editor.DraftMutated=()=>playback.CancelDrkContinuous",ui)
        editor=(byroot/"DalamudPlugin/XaiverTimelineEditorPanel.cs").read_text()
        self.assertGreaterEqual(editor.count("DraftMutated?.Invoke()"),3)
        self.assertIn("ConfirmDrkContinuousWipe(drkScope,now)",plugin)
        self.assertIn("ClientState.TerritoryChanged += OnDrkContinuousTerritoryChanged",plugin)
        self.assertIn("ClientState.TerritoryChanged -= OnDrkContinuousTerritoryChanged",plugin)
        self.assertIn("isLocalPlayerDead && TimelinePlayback.DrkContinuousMayAwaitWipe",plugin)
        self.assertIn("drkIntermission||wiped||isLocalPlayerDead",plugin)
        self.assertIn("autoRotation.OnDutyWipe(preserveDrkContinuousSession:retainDrk)",plugin)
        self.assertIn("else if(!TimelinePlayback.DrkContinuousMayWaitRotation)",plugin)
        self.assertIn("if(!preserveDrkContinuousSession)Plugin.TimelinePlayback.CancelDrkContinuous(reason)",driver)
        self.assertIn("!Plugin.RotationEnabledFor(32)",scopes)
        self.assertIn("Plugin.DutyState.ContentFinderCondition.RowId!=280",scopes)
        self.assertIn("Plugin.PartyList.Length!=8",scopes)
        self.assertIn("ReferenceEquals(loaded,plan)",policy)
        self.assertIn("Arm(current.Context,false,useLiveSkills:true)",playback)
        self.assertIn("drkContinuous=null;",playback)
        self.assertIn("tick-idleAt>500",policy)
        self.assertNotIn("UseAction(",scopes);self.assertNotIn("rotation.Start(",scopes)
