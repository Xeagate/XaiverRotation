import re
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2] / "src/DalamudPlugin"


class JobCombatWindow(unittest.TestCase):
    def test_independent_floating_window_with_shared_job_settings(self):
        plugin = (ROOT / "Plugin.cs").read_text(encoding="utf-8")
        window = (ROOT / "JobCombatOptionsWindow.cs").read_text(encoding="utf-8")
        self.assertIn("windowSystem.AddWindow(jobCombatOptionsWindow);", plugin)
        self.assertIn("windowSystem.AddWindow(floatingControl);", plugin)
        self.assertIn("settingsWindow.SetFloating = SetFloating;", plugin)
        self.assertIn("statusWindow.ToggleJobCombatOptions = () => SetJobCombatOptionsVisible(!jobCombatOptionsWindow.IsOpen);", plugin)
        self.assertIn("!floatingControl.IsOpen && !jobCombatOptionsWindow.IsOpen", plugin)
        framework_update = plugin.split("private void OnFrameworkUpdate", 1)[1].split("private void UpdateSystemIndicator", 1)[0]
        # Window visibility may gate read-only positional previews, never rotation lifecycle.
        off_branch, enabled_branch = framework_update.split("if (!RotationControlsVisible", 1)
        self.assertIn("((jobCombatOptionsWindow.IsOpen && WantsPositionalForecast", off_branch)
        self.assertIn("jobCombatOptionsWindow.IsOpen", off_branch)
        self.assertIn("ManualPositionalHint.Observe", off_branch)
        rotation_branch, display_branch = enabled_branch.split("private void UpdatePositionalDisplayFallback", 1)
        self.assertNotIn("jobCombatOptionsWindow", rotation_branch)
        self.assertIn("!jobCombatOptionsWindow.IsOpen", display_branch)
        self.assertIn("Plugin.ObjectTable.LocalPlayer?.ClassJob.RowId", window)
        self.assertIn("configuration.CombatOptionsFor(row)", window)
        self.assertIn("configuration.SetCombatOptionsFor(row, options);", window)
        self.assertIn("enabledForJob && !pvp", window)
        self.assertNotIn('"開啟"', window)
        before, tail = window.split("private static string MovementLabel", 1)
        menu_labels, after = tail.split("private (string? Text, XaiverPositionalNeed Side) PositionalHint", 1)
        self.assertNotIn('"關閉"', before + after)
        self.assertIn('_ => "關閉"', menu_labels)
        self.assertIn("var lit = enabled && (clickable || timelineControlled);", window)
        self.assertIn("ImGui.BeginDisabled(!clickable);", window)
        self.assertIn("look.Accent, .66f).WithAlpha(1) : offFill", window)
        for name in ("offFill", "offHover", "offBorder"):
            palette = window.split(f"var {name} = XaiverColor.FromHex(", 1)[1].split(");", 1)[0]
            colors = re.findall(r"0x([0-9A-F]{6})u", palette)
            self.assertEqual(len(colors), 2)
            self.assertTrue(all(color[:2] == color[2:4] == color[4:] for color in colors))
        self.assertIn('PVE戰技懸浮窗 {UiZhTw.Label(job.Code)}({job.Code})###XaiverJobCombatOptions', window)
        self.assertNotIn("目前職業：", window)
        self.assertIn('AddOption(XaiverJobCombatOption.AllowSelfProtection, "內丹",', window)
        self.assertNotIn('AddOption(XaiverJobCombatOption.AllowSelfProtection, "自保",', window)
        for label in ("先打飛鋸", "機器人", "快速爆發", "槍管加熱", "傾瀉資源", "野火", "超荷", "整備", "單體／群體"):
            self.assertIn(f'"{label}"', window)
        self.assertIn("XaiverSkillSwitches.Set(configuration.DisabledSkillsByJob", window)
        self.assertIn("rotation.TrySetAreaPreference(configuration, row, !area)", window)
        for operation in ("UseAction", "ActionManager", "StartRotation", "FloatingControlVisible"):
            self.assertNotIn(operation, window)

    def test_samurai_controls_and_compact_scoped_font(self):
        window = (ROOT / "JobCombatOptionsWindow.cs").read_text(encoding="utf-8")
        plugin = (ROOT / "Plugin.cs").read_text(encoding="utf-8")
        melee = (ROOT / "PvE/MeleeAutoRotation.cs").read_text(encoding="utf-8")
        samurai = window.split("else if (row == Samurai)", 1)[1]
        for label in ("立即回返", "閃影紅蓮", "延後照破", "延遲回返", "彼岸花",
                      "明鏡止水", "傾瀉資源", "殘心", "AI身位", "奧義斬浪", "強制墊刀",
                      "照破", "震天", "遠離燕飛"):
            self.assertIn(f'"{label}"', samurai)
        self.assertEqual(window.count('Add("單體／群體", DrawArea);'), 1)
        self.assertNotIn('DrawArea', samurai.split("void Add(string label", 1)[0])
        self.assertIn("font.Push();", window)
        self.assertIn("pushedFont?.Pop();", window)
        self.assertIn("CreateUiFont(requestedTextScale, XaiverJobCombatWindowFit.FontScale)", plugin)
        self.assertNotIn('"AOE疾閃"', samurai)
        self.assertNotIn("XaiverSamuraiQuickOption.AoeQuickIaijutsu", melee)
        self.assertIn("XaiverSamuraiQuickPolicy.PreferGroupIaijutsu(", melee)
        for flag in ("ImmediateRepeat", "SpendResources"):
            self.assertIn(f"XaiverSamuraiQuickOption.{flag}", melee)
        self.assertIn("XaiverSamuraiQuickPolicy.ShouldHoldShoha(samQuick", melee)
        self.assertIn("XaiverSamuraiQuickOption.DelayShoha", samurai)
        self.assertIn("XaiverSamuraiQuickPolicy.CanDelayRepeatForCombo", melee)

    def test_melee_position_controls_keep_the_requested_three_column_order(self):
        window = (ROOT / "JobCombatOptionsWindow.cs").read_text(encoding="utf-8")
        group = window.split("positionalGroupStart = buttons.Count;", 1)[1].split("void Add(string label", 1)[0]
        self.assertLess(group.index('Add("真北", DrawAutomaticPositional'), group.index('Add("", () => ImGui.TableNextColumn())'))
        self.assertLess(group.index('Add("", () => ImGui.TableNextColumn())'), group.index('AddMelee(XaiverMeleeQuickOption.BossModPosition, floatingOverlay ? "AI" : "AI身位",'))
        self.assertNotIn("AddPosition()", group)
        self.assertIn("ImGui.TableNextRow()", window)
        self.assertIn("(Columns - positionalGroupStart % Columns) % Columns", window)

    def test_tooltips_fit_up_to_three_lines_beside_pointer(self):
        window = (ROOT / "JobCombatOptionsWindow.cs").read_text(encoding="utf-8")
        tooltip = window.split("private void ExplainOption(string description)", 1)[1]
        self.assertIn("MeasureTooltipWidth(text, viewport.WorkSize.X - 2 * padding.X)", tooltip)
        self.assertIn("ImGui.CalcTextSize(text, false, mid).Y <= 3 * lineHeight", tooltip)
        self.assertIn("ImGui.CalcTextSize(text, false, contentWidth).Y", tooltip)
        self.assertIn("MathF.Min(availableWidth, naturalSize.X + 2)", tooltip)
        self.assertIn("mouse.X + gap + width <= max.X", tooltip)
        self.assertIn("ImGui.SetNextWindowPos(pos, ImGuiCond.Always)", tooltip)
        self.assertIn("ImGui.SetNextWindowSize(new Vector2(width, 0)", tooltip)
        self.assertIn("ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + contentWidth)", tooltip)
        self.assertIn("ImGui.TextUnformatted(text)", tooltip)
        self.assertIn("ImGui.PopTextWrapPos()", tooltip)

    def test_grid_resize_reserves_every_row_for_each_job(self):
        window = (ROOT / "JobCombatOptionsWindow.cs").read_text(encoding="utf-8")
        self.assertIn("const int Columns = 3;", window)
        self.assertIn('ImGui.BeginTable("##XaiverJobCombatQuickOptions", columns,', window)
        self.assertIn("? 1 : Columns;", window)
        self.assertIn("ButtonHeightEm * ImGui.GetFontSize()", window)
        self.assertIn("ButtonCount => buttons.Count +", window)
        self.assertIn('ImGui.CalcTextSize(button.Label == "AI" ? "AI：只走身位" : button.Label == "AI身位" ? "AI身位：只走身位" : button.Label).X', window)
        self.assertIn("buttons[i].Render();", window)
        self.assertIn("if (builtForJob != row || builtForBurstLevel != level)", window)
        self.assertIn("MinimumSize = minimum", window)
        self.assertIn("ImGuiStyleVar.WindowPadding, style.WindowPadding * .74f", window)
        self.assertIn("ImGuiStyleVar.CellPadding, style.CellPadding * .7f", window)
        self.assertIn("ImGui.PopStyleVar(4)", window)
        self.assertIn("ImGuiStyleVar.FramePadding, style.FramePadding * .85f", window)
        self.assertIn("ImGuiStyleVar.ItemSpacing, style.ItemSpacing * .8f", window)
        geometry = (ROOT.parent / "RotationEngine/PvE/XaiverJobCombatWindowFit.cs").read_text(encoding="utf-8")
        self.assertIn("(buttons + columns - 1) / columns", geometry)
        self.assertIn("rows * (buttonHeightEm * em + 2 * cellPadding.Y)", geometry)
        self.assertIn("columns * cellWidth", geometry)
        self.assertIn("footers * (em + itemSpacingY)", geometry)

    def test_checkbox_panel_and_live_window_share_the_same_job_controls(self):
        settings = (ROOT / "XaiverJobDefaultsPanel.cs").read_text(encoding="utf-8")
        window = (ROOT / "JobCombatOptionsWindow.cs").read_text(encoding="utf-8")
        self.assertIn('ImGui.TextUnformatted("可啟用選項");', settings)
        self.assertIn("combatControls.Prepare(selected);", settings)
        self.assertIn("combatControls.Draw(config, rotation);", settings)
        self.assertIn("controls.Prepare(row);", window)
        self.assertIn("controls.Draw(configuration, rotation, appearance);", window)
        self.assertIn('ImGui.Checkbox($"{label}##JobCombat{id}", ref checkedValue)', window)
        self.assertNotIn("config.SetCombatOptionsFor(selected", settings)
        self.assertIn("LocalPlayer?.ClassJob.RowId == row) Plugin.ClearActionHints();", window)

    def test_dragoon_and_ninja_opener_preparation_is_removed_from_floating_only(self):
        window = (ROOT / "JobCombatOptionsWindow.cs").read_text(encoding="utf-8")
        settings = (ROOT / "XaiverJobDefaultsPanel.cs").read_text(encoding="utf-8")
        self.assertIn("new XaiverJobCombatControls(floatingOverlay: true)", window)
        self.assertIn("XaiverJobCombatControls(bool floatingOverlay = false)", window)
        self.assertIn("XaiverJobCombatControls combatControls = new();", settings)
        dragoon = window.split("else if (row == Dragoon)", 1)[1].split("else if (row == Monk)", 1)[0]
        ninja = window.split("else if (row == Ninja)", 1)[1].split("else if (row == Reaper)", 1)[0]
        for job in (dragoon, ninja):
            self.assertRegex(job, r'if \(!floatingOverlay\)\s+AddMelee\(XaiverMeleeQuickOption\.Opener, "起手準備",')

    def test_window_switches_are_grouped_in_settings_and_track_actual_visibility(self):
        settings = (ROOT / "SettingsWindow.cs").read_text(encoding="utf-8")
        plugin = (ROOT / "Plugin.cs").read_text(encoding="utf-8")
        self.assertIn('DrawTab("視窗與提示", DrawQuickPanelSettings);', settings)
        switches = settings.split('ImGui.TextUnformatted("視窗開關");', 1)[1].split("ImGui.Separator();", 1)[0]
        for label, state, handler, window in (
            ("小型控制", "ControlVisible", "ChangeControlVisible", "controlWindow"),
            ("懸浮窗", "FloatingVisible", "SetFloating", "floatingControl"),
            ("戰技懸浮窗", "JobCombatOptionsVisible", "ChangeJobCombatOptionsVisible", "jobCombatOptionsWindow"),
            ("技能 HUD", "HudVisible", "ChangeHudVisible", "actionHud"),
        ):
            self.assertIn(f'ImGui.Checkbox("顯示{label}", ref ', switches)
            self.assertIn(f'{state}?.Invoke() == true;', switches)
            self.assertIn(f'{handler}?.Invoke(', switches)
            self.assertIn(f'settingsWindow.{state} = () => {window}.IsOpen;', plugin)
            if handler == "SetFloating":
                self.assertIn("settingsWindow.SetFloating = SetFloating;", plugin)
            elif handler == "ChangeJobCombatOptionsVisible":
                self.assertIn("settingsWindow.ChangeJobCombatOptionsVisible = SetJobCombatOptionsVisible;", plugin)
            elif handler == "ChangeHudVisible":
                self.assertIn("settingsWindow.ChangeHudVisible = visible => { if (visible) actionHud.Locate(); else actionHud.IsOpen = false; };", plugin)
                self.assertIn("settingsWindow.LocateHud = actionHud.Locate;", plugin)
            else:
                self.assertIn(f'settingsWindow.{handler} = visible => {window}.IsOpen = visible;', plugin)

        display = settings.split("void DrawDisplay()", 1)[1].split("void DrawQuickPanelSettings()", 1)[0]
        self.assertNotIn('ImGui.Checkbox("顯示懸浮窗"', display)
        self.assertIn("懸浮窗跟隨介面主題", display)

    def test_floating_windows_default_to_visible_and_restore_saved_preferences_per_job(self):
        plugin = (ROOT / "Plugin.cs").read_text(encoding="utf-8")
        config = (ROOT / "Configuration.cs").read_text(encoding="utf-8")
        for key, window in (("FloatingControlVisible", "floatingControl"), ("JobCombatOptionsVisible", "jobCombatOptionsWindow")):
            self.assertIn(f"public bool {key} {{ get; set; }} = true;", config)
            self.assertIn(f"if (Configuration.{key}) {window}.IsOpen = true;", plugin)
        restore = plugin.split("private void RestoreFloatingWindowsForJob()", 1)[1].split("private void SetJobCombatOptionsVisible", 1)[0]
        self.assertIn("job == 0 || job == lastFloatingJob", restore)
        self.assertNotIn("StartRotation(", restore)
        self.assertNotIn("Configuration.Save()", restore)
        draw = plugin.split("private void DrawWindows()", 1)[1]
        self.assertLess(draw.index("RestoreFloatingWindowsForJob();"), draw.index("if (!bossModAiWindow.IsOpen"))

    def test_sidebar_positions_job_badge_and_footer_without_moving_controls(self):
        menu = (ROOT / "StatusWindow.cs").read_text(encoding="utf-8")
        card = menu.split("void DrawBrandCard()", 1)[1].split("void DrawSidebarFooter()", 1)[0]
        footer = menu.split("void DrawSidebarFooter()", 1)[1].split("void OpenShortcuts()", 1)[0]
        row = menu.split("void Nav(int index, string label)", 1)[1].split("void DrawOverview()", 1)[0]
        self.assertIn("BrandArtworkResource", card)
        self.assertIn('ImGui.InvisibleButton("##XaiverBrandHome"', card)
        self.assertIn('filter = "";', card)
        self.assertIn("Navigate(OverviewPage);", card)
        self.assertIn('ImGui.SetTooltip("回到主頁")', card)
        self.assertNotIn('TextUnformatted("XaiverRotation")', card)
        self.assertIn("MathF.Min(available.X, available.Y)", card)
        self.assertIn("new Vector2(artSize)", card)
        self.assertNotIn('API 15', card)
        self.assertNotIn("GetFromGameIcon", card)
        self.assertIn('version?.ToString(3)', footer)
        self.assertIn('TextDisabled("API 15")', footer)
        self.assertIn("MathF.Max(0, ImGui.GetContentRegionAvail().Y - footerHeight)", footer)
        self.assertIn("if (index == OverviewPage)", row)
        self.assertNotIn("JobWorkspacePage", row.split("private static void DrawSectionNavIcon", 1)[0])
        self.assertIn('ImGui.Selectable($"###XaiverNav{index}"', row)
        self.assertIn("var (jobName, jobCode) = CurrentOverviewJob()", menu)
        self.assertIn("index == OverviewPage ? jobName : Pages[index].Name", menu)
        self.assertIn("pageInk.ToAbgr()), PageLabel(page)", menu)
        self.assertIn("UiZhTw.Label(job.Code)", menu)
        self.assertIn("return (Pages[OverviewPage].Name, null)", menu)
        self.assertIn("var iconCenter = new Vector2(left + SidebarInset()", row)
        self.assertIn("Pages[index].Name.Contains(term, StringComparison.OrdinalIgnoreCase)", menu)
        self.assertIn("DrawJobProfileIcon(draw, iconCenter", row)
        navigation = menu.index("Nav(i, NavLabel(i));")
        self.assertGreater(menu.index("DrawSidebarFooter();", navigation), navigation)

    def test_sidebar_does_not_duplicate_embedded_settings_with_window_buttons(self):
        menu = (ROOT / "StatusWindow.cs").read_text(encoding="utf-8")
        nav = menu.split("var showNavigation", 1)[1].split("DrawSidebarFooter();", 1)[0]
        for moved in ("小型控制", "懸浮窗", "戰技懸浮窗", "技能 HUD"):
            self.assertNotIn(f'ImGui.Button("{moved}', nav)
        self.assertNotIn('ImGui.Button("插件設定"', nav)
        self.assertNotIn("插件選項", menu)

    def test_plugin_settings_is_embedded_and_keeps_every_entry_point(self):
        menu = (ROOT / "StatusWindow.cs").read_text(encoding="utf-8")
        plugin = (ROOT / "Plugin.cs").read_text(encoding="utf-8")
        settings = (ROOT / "SettingsWindow.cs").read_text(encoding="utf-8")
        self.assertIn("DiagnosticsPage, AppearancePage, PluginOptionsPage,", menu)
        pages = menu.split("[] Pages =", 1)[1].split("private bool copiedShortcut", 1)[0]
        self.assertEqual(pages.count('("插件設定",'), 1)
        self.assertIn("case PluginOptionsPage: // Gear", menu)
        self.assertIn("case PluginOptionsPage: DrawPluginOptions?.Invoke(); break;", menu)
        self.assertIn("statusWindow.DrawPluginOptions = settingsWindow.DrawPluginOptions;", plugin)
        self.assertIn("private void OpenSettingsUi() => statusWindow.OpenPluginOptions();", plugin)
        self.assertIn("PluginInterface.UiBuilder.OpenConfigUi += OpenSettingsUi;", plugin)
        self.assertIn('case "options":\n            case "settings":\n                OpenSettingsUi();', plugin)
        self.assertIn("OpenSettingsUi, () => SetFloating(false)", plugin)
        self.assertIn('Navigate(PluginOptionsPage);\n        IsOpen = true;', menu)
        self.assertNotIn("windowSystem.AddWindow(settingsWindow)", plugin)
        self.assertNotIn("SettingsWindow : Window", settings)
        self.assertIn("statusWindow.DrawAppearanceSettings = settingsWindow.DrawDisplay;", plugin)
        for section in ("DrawGeneral", "DrawSystem", "DrawCombatOptions", "DrawQuickPanelSettings"):
            self.assertIn(", " + section + ");", settings)


    def test_sidebar_uses_distinct_profession_skill_and_diagnostic_labels(self):
        source = (ROOT / "StatusWindow.cs").read_text(encoding="utf-8")
        pages = source.split("[] Pages =", 1)[1].split("private bool copiedShortcut", 1)[0]
        self.assertIn('("職業技能",', pages)
        self.assertIn('("職能診斷",', pages)
        self.assertNotIn('("技能",', pages)
        self.assertNotIn('("診斷",', pages)
        self.assertIn("case ActionsPage: DrawActions();", source)
        self.assertIn("case DiagnosticsPage: DrawDiagnostics();", source)


    def test_overview_shows_profile_icon_then_chinese_name_and_english_abbreviation(self):
        menu = (ROOT / "StatusWindow.cs").read_text(encoding="utf-8")
        nav = menu.split("private void Nav(", 1)[1].split("private static void DrawSectionNavIcon", 1)[0]
        self.assertIn("ClientLanguage.English", menu)
        self.assertIn("code = englishJob.Abbreviation.ToString();", menu)
        self.assertIn('? $"{jobName} {jobCode}" : PageLabel(index)', menu)
        self.assertIn("Nav(i, NavLabel(i));", menu)
        self.assertIn("Matches(index, PageLabel(index), index == OverviewPage ? jobCode : null)", menu)
        self.assertIn("maxLabelWidth + SidebarTextInset() + SidebarIconGap()", menu)
        self.assertIn("CalcTextSize(NavLabel(i)).X", menu)
        self.assertLess(nav.index("DrawJobProfileIcon(draw, iconCenter"), nav.index("draw.AddText(textAt,"))
        self.assertNotIn("GetFromGameIcon", nav)
        self.assertNotIn("draw.AddImage", nav)

    def test_all_sidebar_rows_share_geometry_font_and_active_appearance(self):
        menu = (ROOT / "StatusWindow.cs").read_text(encoding="utf-8")
        nav = menu.split("private void Nav(", 1)[1].split("private void Navigate(", 1)[0]
        row, icons = nav.split("private static void DrawSectionNavIcon", 1)
        self.assertIn("MathF.Max(ImGui.GetTextLineHeight(), SidebarIconSize())", row)
        self.assertIn("active ? activeIcon : idleIcon", row)
        self.assertIn("DrawJobProfileIcon(draw, iconCenter, iconSize, iconInk);", row)
        self.assertIn("DrawSectionNavIcon(draw, index, iconCenter, iconSize, iconInk);", row)
        self.assertIn("left + SidebarTextInset()", row)
        self.assertEqual(row.count("draw.AddText("), 1)
        self.assertNotIn("JobBadgeNameScale", menu)
        for page in ("JobWorkspacePage", "ActionsPage", "AppearancePage", "DiagnosticsPage", "ShortcutsPage", "GameStatusPage"):
            self.assertIn(f"case {page}:", icons)
        self.assertNotIn("case OverviewPage:", icons)


    def test_sidebar_uses_the_requested_display_order(self):
        menu = (ROOT / "StatusWindow.cs").read_text(encoding="utf-8")
        order = menu.split("int[] SidebarOrder =", 1)[1].split("];", 1)[0]
        self.assertEqual([part.strip().lstrip("[").strip() for part in order.split(",") if part.strip()], [
            "OverviewPage", "JobWorkspacePage", "ActionsPage", "QueuePage", "GameStatusPage",
            "ShortcutsPage", "DiagnosticsPage", "AppearancePage", "PluginOptionsPage",
        ])
        self.assertEqual(menu.count("foreach (var i in SidebarOrder)"), 2)


    def test_active_footer_height_uses_the_same_strings_and_wrap_as_rendering(self):
        ui = (ROOT / "JobCombatOptionsWindow.cs").read_text(encoding="utf-8")
        footer = ui.split("FooterText(CombatAutoRotation", 1)[1].split("FooterWrapWidth", 1)[0]
        hint = 'yield return (hint ?? "技能身位：暫無提示", hint is null, true, side);'
        status = 'yield return ($"AI：{badge}{status}", false, true, direction);'
        self.assertLess(footer.index(hint), footer.index(status))
        self.assertLess(footer.index(status), footer.index("AvailabilityNotice"))
        self.assertLess(footer.index(hint), footer.index("PendingArea"))
        self.assertIn('var status = Plugin.BossModPositionStatus;', footer)
        self.assertNotIn('StartsWith(prefix', footer)
        self.assertIn("ImGui.PushTextWrapPos(-1f)", ui)
        self.assertIn("controls.FooterHeight(rotation, configuration)", ui)
        self.assertIn("ImGui.CalcTextSize(footer.Text, false, footer.SingleLine ? -1f : wrap).Y", ui)
        self.assertIn("FooterText(runtime, configuration, overlay: !asCheckboxes)", ui)
        self.assertIn("ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + FooterWrapWidth())", ui)
        self.assertIn("fit.ShouldFit(row, minimum)", ui)
