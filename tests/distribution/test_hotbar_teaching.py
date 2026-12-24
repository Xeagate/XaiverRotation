import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2] / "src/DalamudPlugin"


class HotbarTeaching(unittest.TestCase):
    def test_settings_are_in_job_workspace_and_do_not_change_rotation(self):
        ui = (ROOT / "StatusWindow.cs").read_text()
        self.assertIn('DrawJobTab("教學模式", DrawTeachingSettings)', ui)
        panel = ui.split("private void DrawTeachingSettings()", 1)[1].split("private static bool DrawJobTab", 1)[0]
        self.assertIn("TeachingHotbarEnabled = enabled", panel)
        self.assertIn("ColorEdit4", panel)
        self.assertIn("TeachingHighlightColor = XaiverHotbarTeachingPolicy.DefaultColor", panel)
        self.assertNotIn("TrainingMode =", panel)
        self.assertNotIn("StartRotation", panel)
        self.assertNotIn(".Stop(", panel)

    def test_manual_observer_reuses_read_only_submissions_and_automated_hints_survive_acceptance(self):
        plugin = (ROOT / "Plugin.cs").read_text()
        preview = (ROOT / "XaiverTeachingPreview.cs").read_text()
        self.assertIn("Plugin.RunTeachingProbe(", preview)
        self.assertIn("finally { (teachingProbeOnly, probeOutput, positionProbe) = previous; }", plugin)
        block = plugin.split("internal static unsafe bool TrainingBlocksSubmission", 1)[1].split("internal static void ClearActionHints", 1)[0]
        probe = block.split("if (teachingProbeOnly)", 1)[1].split("NextAction.Observe", 1)[0]
        self.assertIn("probeOutput?.Observe", probe)
        self.assertLess(probe.index("return true;"), probe.index("TeachingSuggestion.Observe"))
        accepted = plugin.split("new(onAccepted: entry =>", 1)[1].split("});", 1)[0]
        self.assertIn("TeachingSuggestion.Clear()", accepted)
        self.assertIn("TeachingPreviewSuggestion.Clear()", accepted)
        self.assertNotIn("TeachingSuggestion.Observe", accepted)
        self.assertIn("TeachingTargetId(inCombat)", plugin)
        self.assertIn("manager->LastHandledActionSequence", preview)
        self.assertIn("XaiverTeachingForecast.Run", preview)
        for forbidden in ("UseAction", "TargetManager.Target =", "autoRotation.Start"):
            self.assertNotIn(forbidden, preview)

    def test_renderer_reads_only_visible_native_game_skill_nodes(self):
        draw = (ROOT / "XaiverTeachingHotbars.cs").read_text()
        for token in ("AddonActionBarX", "AddonActionCross", "AddonActionDoubleCrossBase",
                      "ApparentSlotType", "MatchesAction",
                      "GetAdjustedActionId", "Visible(&icon->AtkResNode)", "draw.AddRect"):
            self.assertIn(token, draw)
        for forbidden in ("UseAction", "IsItemClicked", "SetPosition", "ProcessCommand"):
            self.assertNotIn(forbidden, draw)

    def test_renderer_uses_live_page_and_expanded_cross_side(self):
        draw = (ROOT / "XaiverTeachingHotbars.cs").read_text()
        self.assertIn("expanded->BarTarget : nativeBar->RaptureHotbarId", draw)
        self.assertIn("expanded->UseLeftSide == 0", draw)
        self.assertIn("contents->Hotbars[map]", draw)
        self.assertIn("ResolveSlotIndex(i, expanded != null, rightHalf, hotbar.Slots.Length)", draw)
        self.assertIn("hotbar.Slots[slotIndex]", draw)
        self.assertNotIn("bar.Index", draw)
        self.assertNotIn("hotbar.Slots[i]", draw)

    def test_teaching_first_action_while_waiting_for_combat(self):
        plugin = (ROOT / "Plugin.cs").read_text()
        preview = (ROOT / "XaiverTeachingPreview.cs").read_text()
        target = (ROOT / "PvE/XaiverPveTarget.cs").read_text()
        mch = (ROOT / "PvE/MachinistAutoRotation.cs").read_text()
        self.assertIn("TeachingTargetId(inCombat)", plugin)
        self.assertIn("XaiverPveTarget.IsTeachingTarget(current)", plugin)
        self.assertIn("key.InCombat == inCombat", preview)
        self.assertIn("!inCombat || kind != XaiverPveAdapterKind.Healer", preview)
        self.assertIn("IsAttackable(IBattleNpc enemy) => IsEnemy(enemy, true)", target)
        self.assertIn("IsTeachingTarget(IBattleNpc enemy) => IsEnemy(enemy, false)", target)
        self.assertIn("!Plugin.IsTeachingProbe && !Plugin.TryClaimMachinistOpener", mch)

    def test_teaching_stroke_uses_the_button_frame_before_the_icon(self):
        draw = (ROOT / "XaiverTeachingHotbars.cs").read_text()
        self.assertLess(draw.index("TryReadBounds(cell.IconFrame"), draw.index("TryReadBounds(node"))
        self.assertIn("node->GetBounds(&bounds)", draw)
        self.assertIn("glass.Tint", draw)
        self.assertIn("glass.InnerRim", draw)
        self.assertIn("glass.Sheen", draw)
        self.assertNotIn("AddRectFilled", draw.split("internal static void DrawEffectPreview", 1)[0])
        self.assertNotIn("AddRectFilled", draw.split("private static void DrawMarkup", 1)[1])

    def test_skill_press_animates_only_accepted_actions(self):
        draw = (ROOT / "XaiverTeachingHotbars.cs").read_text()
        plugin = (ROOT / "Plugin.cs").read_text()
        self.assertIn("Random.Shared.Next(2, 4)", draw)
        self.assertIn("Random.Shared.Next(100, 201)", draw)
        self.assertIn("nativeBar->PulseActionBarSlot(i)", draw)
        self.assertIn("if (!entry.IsItem && ShowsSkillPressFeedback)", plugin)
        self.assertNotIn("UseAction", draw)

    def test_lookahead_uses_read_only_native_cooldown_checks(self):
        forecast = (ROOT / "XaiverTeachingForecast.cs").read_text()
        self.assertIn("primary != sharedGroup && secondary != sharedGroup", forecast)
        self.assertIn("GetRecastGroupDetail(specific)", forecast)
        self.assertIn("GetActionStatus(ActionType.Action, row, target, false)", forecast)
        self.assertIn("finally { (phase, sharedGroup) = prior; }", forecast)
        self.assertNotIn("UseAction", forecast)

    def test_legal_weave_lookahead_precedes_shared_gcd_lookahead(self):
        preview = (ROOT / "XaiverTeachingPreview.cs").read_text()
        normal = preview.split("                planner.Update(player, target);", 1)[1]
        self.assertLess(normal.index("weave: true"), normal.index("weave: false"))
        self.assertIn("if (!suggestion.ProposedThisFrame)", preview)
        self.assertIn("XaiverActionCadence.PreviewPollMilliseconds", preview)
        for adapter in ("Caster", "Healer", "Tank", "Melee", "Machinist", "Ranged"):
            source = (ROOT / f"PvE/{adapter}AutoRotation.cs").read_text()
            self.assertIn("WaitingForActionConfirmation", source)
            self.assertIn("XaiverActionCadence.PollMilliseconds", source)
            self.assertIn("XaiverActionCadence.AcceptedScanMilliseconds", source)
            self.assertIn("ActionQueued", source)
            self.assertIn("TrainingBlocksSubmission", source)


    def test_teaching_effects_are_independent_of_teaching_and_press_feedback(self):
        ui = (ROOT / "StatusWindow.cs").read_text()
        plugin = (ROOT / "Plugin.cs").read_text()
        draw = (ROOT / "XaiverTeachingHotbars.cs").read_text()
        self.assertIn("configuration.TeachingOutlineEnabled = outline", ui)
        self.assertIn("configuration.TeachingEffectsEnabled = effects", ui)
        self.assertNotIn("BeginDisabled(!effects)", ui)
        self.assertIn("configuration.TeachingEffect =", ui)
        self.assertIn("Configuration.TeachingOutlineEnabled, Configuration.TeachingEffectsEnabled, Configuration.TeachingEffect", plugin)
        self.assertIn("Layers(abgr, outline, effects, effect, now)", draw)
        self.assertLess(draw.index("if (layers.Outline != 0"), draw.index("if (layers.Effects.Tint == 0"))
        self.assertIn("if (!outline && !effects) row = 0;", draw)
        self.assertIn("draw.AddRect(edgeMin, edgeMax, glass.Tint", draw)

    def test_outline_thickness_is_saved_and_used_by_the_renderer(self):
        ui = (ROOT / "StatusWindow.cs").read_text()
        plugin = (ROOT / "Plugin.cs").read_text()
        draw = (ROOT / "XaiverTeachingHotbars.cs").read_text()
        self.assertIn('ImGui.SliderFloat("高亮厚度##XaiverTeaching"', ui)
        self.assertIn("configuration.TeachingHighlightThickness = thickness", ui)
        self.assertIn("if (ImGui.IsItemDeactivatedAfterEdit()) configuration.Save();", ui)
        self.assertIn("ShowsSkillPressFeedback, Configuration.TeachingHighlightThickness", plugin)
        self.assertIn("TryFitBorder(min, max, out var outlineFrame, thickness)", draw)


    def test_paladin_skill_highlight_falls_back_to_verified_parent_slot(self):
        hotbars = (ROOT / "XaiverTeachingHotbars.cs").read_text()
        plugin = (ROOT / "Plugin.cs").read_text()
        self.assertIn("activeJob == 19", hotbars)
        self.assertIn("MatchesPaladinHint(row, originalAction, slot.CommandId", hotbars)
        self.assertIn("Configuration.TeachingEffect,\n                player.ClassJob.RowId", plugin)


    def test_teaching_preview_and_live_slot_use_the_same_effect_renderer(self):
        hotbars = (ROOT / "XaiverTeachingHotbars.cs").read_text()
        ui = (ROOT / "StatusWindow.cs").read_text()
        self.assertIn("DrawEffectPreview(configuration.TeachingHighlightColor", ui)
        self.assertIn("configuration.TeachingHighlightThickness, outline, effects", ui)
        self.assertIn("高亮特效目前關閉", ui)
        self.assertIn("DrawMarkup(draw, min, max, thickness, layers, halo, effect, now)", hotbars)
        preview = hotbars.split("internal static void DrawEffectPreview(", 1)[1].split("private static void DrawMarkup", 1)[0]
        self.assertIn("DrawMarkup(draw, min, max, thickness", preview)
        self.assertNotIn("PulseActionBarSlot", preview)

    def test_five_effects_have_unique_readable_shapes_and_bounded_animation(self):
        draw = (ROOT / "XaiverTeachingHotbars.cs").read_text()
        policy = (ROOT.parent / "RotationEngine/XaiverHotbarTeachingPolicy.cs").read_text()
        self.assertIn("if (!highlight) continue;", draw)
        self.assertLess(draw.index("if (!highlight) continue;"), draw.index("DrawMarkup(draw, min, max, thickness, layers, halo, effect, now)"))
        markup = draw.split("private static void DrawMarkup", 1)[1].split("private static void DrawCorners", 1)[0]
        for mode in ("Glass", "Neon", "Breath", "Spectrum", "Gold"):
            self.assertIn(f"XaiverTeachingEffect.{mode}", markup)
        for token in ("ContrastKeyline(glass.Tint)", "TryFitEffectBorder(min, max, effect", "DrawSpectrum(",
                      "ornate: false", "ornate: true", "leftEnd", "InnerRim"):
            self.assertIn(token, markup)
        self.assertIn("HaloSpacing(edge, halo.Spread, effect)", draw)
        self.assertIn("SpectrumCycleMilliseconds = 6500", policy)
        self.assertIn("beatMilliseconds = 2350", policy)
        self.assertIn("SpectrumEdge(palette.Tint, now, side)", draw)
        self.assertIn("SpectrumCycle(now) * 4", draw)
        self.assertNotIn("AddRectFilled", markup)

    def test_neon_and_gold_animate_independently_while_glass_remains_static(self):
        draw = (ROOT / "XaiverTeachingHotbars.cs").read_text()
        policy = (ROOT.parent / "RotationEngine/XaiverHotbarTeachingPolicy.cs").read_text()
        markup = draw.split("private static void DrawMarkup", 1)[1].split("private static void DrawCorners", 1)[0]
        self.assertIn("ornate: false, now: now", markup)
        self.assertIn("ornate: true, now: now", markup)
        self.assertIn("DrawGoldSweep(draw, edgeMin, edgeMax, glass, width, now)", markup)
        self.assertIn("NeonCornerLevel(now, clockwise)", draw)
        self.assertIn("GoldCornerLevel(now, x > 0, y > 0)", draw)
        self.assertIn("ScaleEffectAlpha(color, level)", draw)
        self.assertIn("GoldSweepPosition(now)", draw)
        self.assertIn("Glint(min.Y + width * .60f, phase)", draw)
        self.assertIn("Glint(max.Y - width * .60f, 1f - phase)", draw)
        self.assertIn("NeonCycleMilliseconds = 3600", policy)
        self.assertIn("GoldCycleMilliseconds = 5600", policy)
        self.assertIn("SpectrumCycleMilliseconds = 6500", policy)
        self.assertIn("beatMilliseconds = 2350", policy)
        self.assertNotIn("AddRectFilled", markup)
