from pathlib import Path
import unittest


class FloatingGoldControls(unittest.TestCase):
    def test_runtime_version_and_mode_controls(self):
        src = (Path(__file__).parents[2] / "src/DalamudPlugin/FloatingControlWindow.cs").read_text()
        self.assertIn("typeof(Plugin).Assembly.GetName().Version", src)
        self.assertIn("startRotation(mode == XaiverFloatingMode.Auto)", src)
        self.assertIn("rotation.Stop()", src)
        self.assertIn("var selected = rotation.SelectedMode;", src)
        self.assertNotIn("v0.8.2a2", src)

    def test_position_lock_guards_both_drag_and_resize(self):
        src = (Path(__file__).parents[2] / "src/DalamudPlugin/FloatingControlWindow.cs").read_text()
        self.assertIn("drag.Update(ImGui.GetMousePos(), ImGui.IsMouseDown(ImGuiMouseButton.Left), locked)", src)
        self.assertIn("drag.Begin(ImGui.GetMousePos(), ImGui.GetWindowPos(), configuration.FloatingControlLocked)", src)
        self.assertIn("lockedFlags = ImGuiWindowFlags.NoMove | ImGuiWindowFlags.NoResize", src)
        self.assertIn("Flags |= lockedFlags", src)
        self.assertIn("Flags &= ~lockedFlags", src)
        self.assertIn("configuration.FloatingControlLocked = !configuration.FloatingControlLocked;", src)

    def test_own_translucent_panels_cover_all_rows(self):
        src = (Path(__file__).parents[2] / "src/DalamudPlugin/FloatingControlWindow.cs").read_text()
        self.assertIn("DrawFrame(layout)", src)
        self.assertIn("DrawControlFill", src)
        self.assertIn("draw.AddRectFilled", src)
        self.assertNotIn("Texture", src.partition("private void DrawFrame")[2].partition("private void DrawCompactRow")[0])


    def test_compact_row_uses_larger_icon_to_expand_and_keeps_lock(self):
        src = (Path(__file__).parents[2] / "src/DalamudPlugin/FloatingControlWindow.cs").read_text()
        row = src.split("private void DrawCompactRow(", 1)[1].split("private bool DrawCompactIcon(", 1)[0]
        compact = src.split("private bool DrawCompactIcon(", 1)[1].split("private void DrawExpandedHeader(", 1)[0]
        self.assertLess(row.index("DrawCompactIcon("), row.index("DrawModes("))
        self.assertLess(row.index("DrawModes("), row.index("DrawLockToggle("))
        self.assertNotIn("DrawCollapseToggle", src)
        self.assertNotIn("##CollapseToggle", src)
        self.assertIn("DrawArtwork(center, layout.CompactArtworkSide);", compact)
        self.assertNotIn('Pill("設定##Settings"', row)
        self.assertIn('ImGui.InvisibleButton("##CompactExpand", hitSize)', compact)
        self.assertIn("new Vector2(layout.CompactIconWidth, layout.HeaderHeight)", compact)
        self.assertNotIn("Pill(", compact)
        self.assertIn("new Vector2(layout.CompactArtworkSide * .5f)", compact)
        self.assertIn("XaiverFloatingRunLight.PortraitHalfFrame(layout)", compact)
        self.assertIn("rotation.IsEnabled ? rotation.SelectedMode : XaiverFloatingMode.Off", compact)
        self.assertIn("XaiverFloatingRunLight.Lamp(mode, pulse)", compact)
        self.assertIn("var rim = WithOpacity(tint, opacity);", compact)
        self.assertLess(compact.index("center + halfFrame, rim"), compact.index("draw.AddRectFilled(center - halfArtwork"))
        self.assertLess(compact.index("draw.AddRectFilled(center - halfArtwork"), compact.index("DrawArtwork("))
        self.assertNotIn("AddCircleFilled(", compact)
        self.assertIn("draw.AddRectFilled(center - halfFrame, center + halfFrame, rim);", compact)
        self.assertLess(compact.index("center + halfFrame"), compact.index("DrawArtwork("))
        self.assertIn("CaptureHeaderDrag();", compact)
        self.assertIn("DrawHeaderMenu();", compact)
        self.assertIn("SetCollapsed(false, layout)", compact)
        self.assertIn("drag.WasDragged", compact)
        self.assertNotIn("VersionLabel", compact)
        self.assertNotIn('Pill("設定##Settings"', compact)
        self.assertNotIn("DrawAreaModes(", row)


    def test_smaller_utility_glyphs_keep_independent_click_regions(self):
        src = (Path(__file__).parents[2] / "src/DalamudPlugin/FloatingControlWindow.cs").read_text()
        self.assertIn('Pill("##FloatingLock", layout.ActionWidth, layout.HeaderHeight', src)
        self.assertIn("DrawLock(lockCenter, layout.CompactUtilityGlyphScale,", src)
        self.assertIn("layout.ContentTopInset(ImGui.GetWindowSize().Y)", src)

    def test_expanded_panel_labels_current_mode_and_has_three_joined_commands(self):
        src = (Path(__file__).parents[2] / "src/DalamudPlugin/FloatingControlWindow.cs").read_text()
        header = src.split("private void DrawExpandedHeader(", 1)[1].split("private void DrawCommandGroup(", 1)[0]
        commands = src.split("private void DrawCommandGroup(", 1)[1].split("private static void DrawGear(", 1)[0]
        self.assertIn("DrawLeft(Title,", header)
        self.assertIn("var modeText = isAuto ? XaiverFloatingTargetStatus.Label(priority)", header)
        self.assertIn("DrawCommandGroup(layout, command)", header)
        self.assertIn("3 * commandWidth", commands)
        self.assertIn("if (clicked) openSettings();", commands)
        self.assertIn("if (clicked) SetCollapsed(true, layout);", commands)
        self.assertIn("if (clicked) hide();", commands)

    def test_own_gold_chrome_does_not_depend_on_button_arrangement(self):
        src = (Path(__file__).parents[2] / "src/DalamudPlugin/FloatingControlWindow.cs").read_text()
        self.assertIn("private bool Ornate => !configuration.FloatingFollowTheme;", src)
        self.assertNotIn("AppearanceCatalog.FamilyOf(appearance.Look.Name) == AppearanceCatalog.Amethyst", src)
        self.assertIn("Outline(innerMin, innerMax, SoftGold", src)
        self.assertEqual(src.count("private void Ornament("), 1)
        self.assertEqual(src.count("Ornament(new Vector2(middle,"), 2)
        self.assertIn("DrawControlFill(start, end, height * .5f", src)
        self.assertIn("Palette(0xFFF388E9, appearance.Look.Accent, .95f)", src)
        self.assertIn("var (brand, command) = layout.ExpandedHeader(ImGui.GetContentRegionAvail().X, labelWidth);", src)
        self.assertIn("var labelWidth = HeaderLabelWidth(layout.Scale);", src)
        self.assertIn("foreach (var priority in HeaderPriorities)", src)
        self.assertIn('ImGui.CalcTextSize("目前：手動・群體關…").X', src)
        self.assertIn("ImGui.GetFontSize(), collapsed ? 0 : HeaderLabelWidth(scale)", src)
        self.assertIn("XaiverReadableText.FitWithEllipsis", src)
        self.assertIn("if (Vector2.Distance(actual, SavedSize(layout, false)) < 1) return;", src)
        self.assertIn("ImGui.SameLine(0, layout.Gap);", src)
        self.assertIn('ImGui.InvisibleButton("XaiverRotation##Move"', src)
        self.assertIn("var side = layout.ExpandedArtworkSide;", src)
        self.assertIn("ImGui.SetCursorPos(new Vector2(left, layout.RailTop(headerBottom)));", src)
        self.assertIn("DrawModes(layout, ImGui.GetContentRegionAvail().X, expanded: true)", src)

    def test_only_manual_expanded_switch_uses_current_job_preset_without_starting_rotation(self):
        root = Path(__file__).parents[2]
        src = (root / "src/DalamudPlugin/FloatingControlWindow.cs").read_text()
        draw = src.split("public override void Draw()", 1)[1].split("private void DrawFrame(", 1)[0]
        area = src.split("private void DrawExpandedHeader(", 1)[1].split("private void DrawCommandGroup(", 1)[0]
        prepare = src.split("public override void PreDraw()", 1)[1].split("public override void Draw()", 1)[0]
        config = (root / "src/DalamudPlugin/Configuration.cs").read_text()
        runtime = (root / "src/DalamudPlugin/PvE/CombatAutoRotation.cs").read_text()
        request = runtime.split("internal bool TrySetAreaPreference(", 1)[1].split("private unsafe void ApplyPendingAreaMode(", 1)[0]
        apply = runtime.split("private unsafe void ApplyPendingAreaMode(", 1)[1].split("private bool ActivateSession(", 1)[0]
        plugin = (root / "src/DalamudPlugin/Plugin.cs").read_text()
        self.assertLess(draw.index("DrawCompactRow(layout);"), draw.index("DrawExpandedHeader("))
        self.assertNotIn("DrawAreaModes(", src)
        self.assertNotIn("layout.ShowsAreaRail", draw)
        self.assertIn("look.ControlHeight, look.MinHit, XaiverFloatingMode.Off,", src)
        self.assertIn("ApplyConstraints(layout);", prepare)
        self.assertIn("SavedSize(layout, collapsed) / ValidGlobalScale()", prepare)
        self.assertIn("MinimumSize = layout.Minimum / scale", src)
        self.assertIn("MaximumSize = layout.Maximum / scale", src)
        self.assertIn("layout.RestoreExpandedSize", src)
        self.assertIn("layout.PersistExpandedSize", src)
        self.assertIn("Plugin.ObjectTable.LocalPlayer?.ClassJob.RowId", area)
        self.assertIn("!Plugin.ClientState.IsPvP", area)
        self.assertIn("configuration.RotationEnabledFor(job)", area)
        self.assertIn("var canCycleArea = isManual && canUseStatus", area)
        self.assertIn("clicked && overManualStatus && !drag.WasDragged", area)
        self.assertIn('rotation.AreaPreferenceFor(configuration, job) ? "群體開" : "群體關"', area)
        self.assertIn('"待套用：', area)
        self.assertIn("rotation.TrySetAreaPreference(configuration, job, !rotation.AreaPreferenceFor(configuration, job))", area)
        self.assertIn("configuration.SetAreaFor(job, areaMode);", request)
        self.assertIn("AutomaticAreaEnabled = area;", config)
        self.assertIn("autoRotation.Start(Configuration.AreaFor(ObjectTable.LocalPlayer?.ClassJob.RowId ?? 0)", plugin)
        self.assertNotIn("Start(", area)
        self.assertNotIn("Stop(", area)

        self.assertIn("if (IsEnabled)", request)
        self.assertIn("(ActiveJob, actor.GameObjectId, Plugin.ClientState.TerritoryType) != armed", request)
        self.assertIn("areaMode == area ? null : areaMode", request)
        self.assertIn("timelineOwnsActions || Plugin.TimelineExecutor.Active", apply)
        self.assertIn("Plugin.TimelinePlayback.IsArmed", apply)
        self.assertIn("manager->ActionQueued", apply)
        self.assertIn("actor.IsCasting", apply)
        self.assertIn("!executor.TrySetAreaMode(requested)", apply)
        self.assertIn("area = requested;", apply)
        for disallowed in ("Start(", "Stop(", "mode.Select(", "ResetSession("):
            self.assertNotIn(disallowed, request)
            self.assertNotIn(disallowed, apply)
        for role in ("Caster", "Healer", "Machinist", "Melee", "Ranged", "Tank"):
            adapter = (root / f"src/DalamudPlugin/PvE/{role}AutoRotation.cs").read_text()
            self.assertIn("bool IRotation.TrySetAreaMode(bool areaMode)", adapter)


    def test_auto_status_click_cycles_live_per_job_priority_without_dragging(self):
        root = Path(__file__).parents[2]
        src = (root / "src/DalamudPlugin/FloatingControlWindow.cs").read_text()
        header = src.split("private void DrawExpandedHeader(", 1)[1].split("private void DrawCommandGroup(", 1)[0]
        self.assertIn("var canUseStatus = job != 0 && rotation.ActiveJob == job", header)
        self.assertIn("var canCyclePriority = isAuto && canUseStatus;", header)
        self.assertIn("var priority = Plugin.AutoTargetPriority;", header)
        self.assertIn("var modeText = isAuto ? XaiverFloatingTargetStatus.Label(priority)", header)
        self.assertIn("clicked && overAutoStatus && !drag.WasDragged", header)
        self.assertIn("XaiverFloatingTargetStatus.Next(priority, configuration.TargetOptionsFor(job))", header)
        self.assertIn("rotation.TrySetAutoTargetPriority(job, next)", header)
        self.assertNotIn("TargetManager.Target", header)

    def test_outer_sweep_tracks_mode_while_compact_icons_stay_static(self):
        src = (Path(__file__).parents[2] / "src/DalamudPlugin/FloatingControlWindow.cs").read_text()
        run = src.split("private void DrawRunIndicator(", 1)[1].split("private void DrawCompactRow(", 1)[0]
        self.assertIn("OpenWindowChromeClip(draw)", run)
        self.assertIn("var enabled = rotation.IsEnabled;", run)
        self.assertIn("XaiverFloatingRunLight.Trace(edge, ImGui.GetWindowSize()", run)
        self.assertIn("var mode = enabled ? rotation.SelectedMode : XaiverFloatingMode.Off;", run)
        tint = run.index("var (color, opacity) = XaiverFloatingRunLight.Lamp(mode, pulse);")
        edge = run.index("draw.AddLine(a, b, WithOpacity(color, wake)")
        self.assertLess(tint, edge)
        self.assertLess(edge, run.index("if (titleLamp is not { } lamp) return;"))
        self.assertNotIn("XaiverFloatingRunLight.Green", run)
        self.assertIn("XaiverFloatingMode.Manual => 0xDC0B0B16u", run)
        self.assertIn("_ => 0xDC0C0C0Cu", run)
        self.assertNotIn("if (mode != XaiverFloatingMode.Off)", run)
        self.assertIn("if (stroke > 0)", run)
        self.assertIn("XaiverFloatingRunLight.Trail(", run)
        self.assertNotIn("Button(", run)
        self.assertIn("DrawRunIndicator(null, layout.Scale)", src)
        self.assertIn("DrawRunIndicator(lamp, layout.Scale)", src)
        self.assertIn("lamp = fit.Lamp", src)
        modes = src.split("private void DrawModes(", 1)[1].split("private void DrawAutoTargetChoices(", 1)[0]
        self.assertNotIn("CompactLamp(", src)
        self.assertNotIn("DrawRunIndicator(", modes)
        self.assertNotIn("ManualBar(", src)
        self.assertNotIn("XaiverFloatingRunLight.Pulse(", modes)
        self.assertNotIn("XaiverFloatingRunLight.Lamp(", modes)
        self.assertNotIn("ImGui.GetTime()", modes)
        self.assertNotIn("WithOpacity(", modes)
        self.assertIn("XaiverFloatingRunLight.Lamp(mode, pulse)", run)
        self.assertEqual(modes.count("ImGui.InvisibleButton("), 1)

    def test_update_notes_reserves_scrollbar_width_on_every_frame(self):
        src = (Path(__file__).parents[2] / "src/DalamudPlugin/UpdateNotesWindow.cs").read_text(encoding="utf-8")
        constructor = src.split("public UpdateNotesWindow(", 1)[1].split("this.configuration", 1)[0]
        self.assertIn("ImGuiWindowFlags.AlwaysVerticalScrollbar", constructor)
        self.assertNotIn("ImGuiWindowFlags.NoScrollbar", constructor)
        self.assertIn("ImGui.GetContentRegionAvail().X", src)
        self.assertIn('ImGui.Button("知道了"', src)

    def test_update_note_bullet_cannot_wrap_away_from_first_line(self):
        src = (Path(__file__).parents[2] / "src/DalamudPlugin/UpdateNotesWindow.cs").read_text()
        section = src.split("private static void DrawSection(", 1)[1]
        self.assertLess(section.index('ImGui.TextUnformatted("•")'), section.index("ImGui.SameLine("))
        self.assertLess(section.index("ImGui.SameLine("), section.index("ImGui.TextWrapped(item)"))
        self.assertNotIn('ImGui.TextWrapped($"• ', section)

    def test_only_compact_modes_hide_labels_and_retain_tooltips(self):
        src = (Path(__file__).parents[2] / "src/DalamudPlugin/FloatingControlWindow.cs").read_text()
        modes, icons = src.split("private static void DrawCompactMode(", 1)
        modes = modes.split("private void DrawModes(", 1)[1]
        icons = icons.split("private void DrawAutoTargetChoices(", 1)[0]
        self.assertIn("DrawCompactMode(mode, center, scale, color)", modes)
        self.assertIn("if (!expanded)", modes)
        self.assertIn("DrawCentered(Modes[i], center, color, labelScale)", modes)
        self.assertIn('if (!expanded) help = $"{Modes[i]}：{help}";', modes)
        self.assertIn("ImGui.IsItemClicked(ImGuiMouseButton.Right)", modes)
        self.assertEqual(modes.count("ImGui.InvisibleButton("), 1)
        self.assertNotIn("Button(", icons)
        self.assertNotIn("AddText(", icons)
        self.assertNotIn("AddCircleFilled(", icons)
        self.assertEqual(2, icons.count("draw.AddTriangleFilled("))
        self.assertNotIn("draw.AddRectFilled(", icons)
        self.assertIn("for (var sign = -1; sign <= 1; sign += 2)", icons)
        self.assertIn("foreach (var point in XaiverManualIcon.Arc)", icons)
        self.assertIn("draw.PathStroke(color, ImDrawFlags.None, XaiverManualIcon.Weight * scale)", icons)
        self.assertIn("XaiverManualIcon.Tip * factor", icons)
        self.assertEqual(1, icons.count("DrawPower("))
