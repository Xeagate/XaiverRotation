import unittest
from pathlib import Path

SRC = Path(__file__).resolve().parents[2] / "src/DalamudPlugin"


class BossModPositionTests(unittest.TestCase):
    def test_bridge_routes_positional_writes_through_scoped_bossmod_settings(self):
        bridge = (SRC / "PvE/XaiverBossModPositionBridge.cs").read_text()
        for endpoint in ("BossMod.Configuration.SetTransient", "BossMod.AI.IsNavigating", "BossMod.AI.GetPreset",
                         "BossMod.Hints.IsPositionSafe", "BossMod.AI.NaviTargetPos"):
            self.assertIn(endpoint, bridge)
        self.assertIn('["AIConfig", "DesiredPositional", value]', bridge)
        self.assertIn('Read("MovementMode") != "PositionalOnly"', bridge)
        self.assertIn("MayRestore(current, owned)", bridge)
        self.assertIn("!isSafe.InvokeFunc(actorPosition)", bridge)
        self.assertIn("!isSafe.InvokeFunc(next)", bridge)
        self.assertLess(bridge.index("!isSafe.InvokeFunc(actorPosition)"), bridge.index("Set(goal)"))
        for forbidden in ("ClearTransient", "ProcessCommand", "SetPosition", "UseAction"):
            self.assertNotIn(forbidden + '"' if forbidden == "ClearTransient" else forbidden, bridge)

    def test_rotation_wait_then_native_true_north_are_separate_from_prediction(self):
        source = (SRC / "PvE/MeleeAutoRotation.cs").read_text()
        gate = source.split("if (gcd) PreviewPosition(action);", 1)[1].split("// Jump-style", 1)[0]
        self.assertLess(gate.index("if (stillWaiting) { XaiverLiveDiagnostics.Gate(XaiverDecisionReason.BossModPositionWait); return; }"), gate.index('Around("True North")'))
        self.assertIn("Plugin.UseTrueNorthForPositionals", gate)
        self.assertIn("north.Id == XaiverPositional.TrueNorthAction && Submit", gate)
        plugin = (SRC / "Plugin.cs").read_text()
        self.assertIn("UpdateBossModPosition(now);", plugin)
        self.assertIn("autoRotation.SelectedEncounterTarget == targetId", plugin)
        self.assertIn("PositionalGcdSuggestion.Read(now)", plugin)
        movement = plugin.split("private void UpdateBossModPosition", 1)[1].split("private void UpdateSystemIndicator", 1)[0]
        self.assertNotIn("TeachingPreviewSuggestion", movement)
        self.assertIn("verified ? hint?.Required", movement)
        self.assertIn("positionalPreview.MatchesTarget(targetId, true)", movement)
        forecast = (SRC / "XaiverTeachingPreview.cs").read_text()
        self.assertIn("if (positionOnly)", forecast)
        self.assertIn("XaiverTeachingForecast.Run(() => planner.Update(player, target), weave: false)", forecast)
        self.assertIn("XaiverTeachingForecast.Ready(manager, row, target)", plugin)
        melee = (SRC / "PvE/MeleeAutoRotation.cs").read_text()
        dragoon = melee.split("ActionChoice DragoonAction", 1)[1].split("ActionChoice DragoonFinishMorph", 1)[0]
        self.assertIn("Known(upcoming.Name)", dragoon)
        self.assertIn("upcoming.Id, enemy, false", dragoon)
        self.assertIn("usableGeometry && XaiverBossModPositionalPolicy.MayRequest(sameTarget, facing, need, allowProviderGeometry: true)", plugin)
        self.assertIn("HasUsableGeometry(scenePosition, target.Position, target.Rotation)", plugin)
        ui = (SRC / "JobCombatOptionsWindow.cs").read_text()
        self.assertIn('BossModPosition, floatingOverlay ? "AI" : "AI身位"', ui)
        self.assertIn('Plugin.OpenBossModAiWindow()', ui)
        self.assertNotIn('ProcessCommand("/bmrai ui")', plugin)
        panel = (SRC / "XaiverBossModAiWindow.cs").read_text()
        for text in ("啟用自動移動", "停用自動移動", "只走身位", "暫停移動", "指定身位", "距離與移動時機"):
            self.assertIn(text, panel)
        self.assertIn('bossMod.TryWritePanelField(field, value)', panel)
        self.assertIn("Plugin.ClientState.IsPvP", panel)
        movement_panel = panel.split("private void DrawMovement()", 1)[1].split("private static void DrawDummyGeometry()", 1)[0]
        self.assertLess(movement_panel.index("DrawIndependentControls();"), movement_panel.index("if (!bossMod.Installed)"))
        self.assertIn("身位不符時允許循環使用真北", panel)
        self.assertIn("activeBossModPosition?.CanHandleMovement == true", plugin)
        self.assertNotIn("setPreset", (SRC / "PvE/XaiverBossModPositionBridge.cs").read_text().split("internal void Offer(", 1)[1])
        self.assertIn("bossModPosition.Dispose()", plugin)


    def test_idle_status_cannot_delay_first_positional_request(self):
        bridge = (SRC / "PvE/XaiverBossModPositionBridge.cs").read_text()
        offer = bridge.split("internal void Offer(", 1)[1].split("private bool ConflictingRsr", 1)[0]
        idle, goal = offer.split("if (owned is not null && ownedTarget != target)", 1)
        self.assertIn("nextIdlePoll = now + 250", idle)
        self.assertNotIn("nextPoll = now", idle)
        self.assertIn("nextPoll = now + 120", goal)
        self.assertIn("!isSafe.InvokeFunc(actorPosition)", goal)
        plugin = (SRC / "Plugin.cs").read_text()
        fallback = plugin.split("var comboSkill = XaiverManualPositionalPreview.ReadVerifiedDragoonPositional(actor, target, out var comboRow, forPosition: true);", 1)[1]
        self.assertIn("need = XaiverPositional.ForAction(comboSkill)", fallback)
        self.assertIn("AllowsSkill(XaiverPositionalForecast.DragoonPositionalParentRow(comboRow), comboRow)", fallback)


    def test_dragon_ninja_viper_native_positional_recovery_retains_movement_guards(self):
        manual = (SRC / "PvE/XaiverManualPositionalPreview.cs").read_text()
        self.assertIn("DragoonPositionalRow(skill)", manual)
        self.assertIn("GetAdjustedActionId(XaiverPositionalForecast.DragoonPositionalParentRow(exact))", manual)
        self.assertIn("manager->GetActionStatus(ActionType.Action, row, target.GameObjectId, false) == 0", manual)
        plugin = (SRC / "Plugin.cs").read_text()
        start = plugin.index("if (sameTarget && job is (30 or 41) && target.NameId == 541")
        ninja = plugin[start:plugin.index("var facing", start)]
        self.assertIn("!HasEffectivePositionalAreaRoute(actor, target)", ninja)
        self.assertIn("!verified", ninja)
        self.assertIn("need == XaiverPositionalNeed.None", ninja)
        self.assertIn("rearRow != 0 && AllowsSkill(rearRow)", ninja)
        self.assertIn("XaiverPositionalForecast.ViperRearPositionalRow(Read(actor, target))", manual)
        self.assertIn("if (target.NameId != 541) return 0;", manual)

    def test_single_target_fallback_keeps_positionals_with_group_selected(self):
        plugin = (SRC / "Plugin.cs").read_text()
        helper = plugin.split("private bool HasEffectivePositionalAreaRoute(", 1)[1].split(
            "private void UpdatePositionalDisplayFallback", 1)[0]
        self.assertIn("XaiverOffensiveAoeGuard.Begin(actor, target)", helper)
        self.assertIn("XaiverOffensiveAoeGuard.AreaRoute(actor.ClassJob.RowId, actor.Level)", helper)
        display = plugin.split("private void UpdatePositionalDisplayFallback", 1)[1].split(
            "private void UpdateBossModPosition", 1)[0]
        self.assertIn("HasEffectivePositionalAreaRoute(actor, target)", display)
        melee = (SRC / "PvE/MeleeAutoRotation.cs").read_text()
        forecast = melee.split("private unsafe void ForecastPosition", 1)[1]
        self.assertIn("this.area && XaiverOffensiveAoeGuard.AreaRoute(actor.ClassJob.RowId, actor.Level)", melee)
        self.assertIn("ForecastPosition(m, actor, target, now, area)", melee)
        self.assertIn("Plugin.IsTeachingProbe || effectiveArea", forecast)

    def test_missing_live_candidate_does_not_mask_native_probe_for_every_melee(self):
        melee = (SRC / "PvE/MeleeAutoRotation.cs").read_text()
        plugin = (SRC / "Plugin.cs").read_text()
        preview = melee.split("void PreviewPosition(", 1)[1].split("ActionChoice TrueNorthFor", 1)[0]
        self.assertIn("if (blocked || upcoming.IsValid)", preview)
        self.assertIn("InvalidateDecision(job, enemy)", preview)
        self.assertIn("PreviewPosition(default, blocked: true)", melee)
        self.assertIn("PreviewPosition(upcoming, blocked: positionBlocked)", melee)
        self.assertIn("!PositionalHint.HasVerifiedDecision(player.ClassJob.RowId, target.GameObjectId, now)", plugin)

    def test_native_ninja_channel_releases_position_while_the_planner_cannot_run(self):
        plugin = (SRC / "Plugin.cs").read_text()
        movement = plugin.split("private void UpdateBossModPosition", 1)[1].split("private void UpdateSystemIndicator", 1)[0]
        guard = movement.index("if (XaiverManualPositionalPreview.HasActiveNinjaMudraOrTenChiJin(actor))")
        release = movement.index("bossModPosition.Offer(null, 0, default, now", guard)
        self.assertLess(release, movement.index("PositionalHint).Read"))
        self.assertIn("return;", movement[release:movement.index("var sameTarget", release)])
        manual = (SRC / "PvE/XaiverManualPositionalPreview.cs").read_text()
        active = manual.split("bool HasActiveNinjaMudraOrTenChiJin", 1)[1].split("ReadVerifiedDummyRearRow", 1)[0]
        self.assertIn("actor.ClassJob.RowId != 30", active)
        self.assertIn("496 or XaiverNinjaTenChiJin.ActiveStatus", active)
        self.assertIn("status.SourceId == actor.EntityId", active)

    def test_ready_gcd_waits_for_safe_positioning_but_uncertain_angle_does_not_use_true_north(self):
        plugin = (SRC / "Plugin.cs").read_text()
        wait = plugin.split("internal static bool ShouldWaitForBossModPosition", 1)[1].split("internal static bool UseTrueNorthForPositionals", 1)[0]
        self.assertIn("HasUsableGeometry", wait)
        self.assertIn("allowProviderGeometry: true", wait)
        self.assertLess(wait.index("bridge.Offer"), wait.index("bridge.WaitForAction"))
        melee = (SRC / "PvE/MeleeAutoRotation.cs").read_text()
        gate = melee.split("var stillWaiting = now >= trueNorthPendingUntil", 1)[1].split("// Jump-style attacks", 1)[0]
        self.assertIn("need, facing, lastWeaponskillAt, now", gate)
        self.assertIn("Plugin.UseTrueNorthForPositionals, wrongSide, stillWaiting", gate)
        self.assertLess(gate.index("if (stillWaiting) { XaiverLiveDiagnostics.Gate(XaiverDecisionReason.BossModPositionWait); return; }"), gate.index("UseTrueNorthFallback"))


    def test_vnav_fallback_is_opt_in_dummy_only_and_never_replaces_native_safety(self):
        bridge = (SRC / "PvE/XaiverBossModPositionBridge.cs").read_text()
        fallback = (SRC / "PvE/XaiverVnavPositionalFallback.cs").read_text()
        settings = (SRC / "XaiverBossModAiWindow.cs").read_text()
        config = (SRC / "Configuration.cs").read_text()
        self.assertIn("public bool VnavPositionalFallback { get; set; }", config)
        self.assertIn('ImGui.Checkbox("MappingTheRealm 木人走位備援"', settings)
        self.assertIn("!navigating && Plugin.VnavPositionalFallbackEnabled", bridge)
        self.assertIn("IBattleNpc { NameId: 541 }", bridge)
        self.assertLess(bridge.index("!isSafe.InvokeFunc(actorPosition)"), bridge.index("fallback.Tick("))
        self.assertLess(fallback.index("XaiverPositionalNavFallback.Validate(actor, target, radius, destination, path, safe, heading, need)"),
                        fallback.index("move.InvokeAction(path, false)"))
        self.assertIn("OwnsSuffix(own, waypoints.InvokeFunc())", fallback)
        self.assertIn("manual.InvokeFunc() || special.InvokeFunc() != 0", fallback)


    def test_fallback_honors_native_reaction_delay_and_failed_provider_cannot_hold_gcd(self):
        bridge = (SRC / "PvE/XaiverBossModPositionBridge.cs").read_text()
        read = bridge.split("private long? ReadProviderHeadStart()", 1)[1].split("private bool ConflictingRsr", 1)[0]
        self.assertIn('Read("MoveDelay")', read)
        self.assertIn("CultureInfo.CurrentCulture", read)
        self.assertIn("XaiverPositionalNavFallback.ProviderHeadStart(seconds)", read)
        offer = bridge.split("internal void Offer(", 1)[1].split("private long? ReadProviderHeadStart()", 1)[0]
        self.assertLess(offer.index("ReadProviderHeadStart() is not { } providerHeadStart"),
                        offer.index("fallback.Tick("))
        self.assertIn("p => isSafe.InvokeFunc(p), providerHeadStart", offer)
        fallback = (SRC / "PvE/XaiverVnavPositionalFallback.cs").read_text()
        self.assertLess(fallback.index("if (goalAge < providerHeadStart"), fallback.index("pending = find.InvokeFunc"))
        wait = bridge.split("internal bool WaitForAction(", 1)[1].split("private void ResetOwnership()", 1)[0]
        self.assertIn("if (!CanHandleMovement || goal is null || ownedTarget != target", wait)

    def test_cross_target_and_rejected_goal_withdraw_previous_route(self):
        bridge = (SRC / "PvE/XaiverBossModPositionBridge.cs").read_text()
        offer = bridge.split("internal void Offer(", 1)[1].split("private long? ReadProviderHeadStart", 1)[0]
        switch = offer.split("if (owned is not null && ownedTarget != target)", 1)[1].split("if (now < nextPoll", 1)[0]
        self.assertIn("if (!Release())", switch)
        self.assertIn("CanHandleMovement = false;", switch)
        self.assertIn("return;", switch)
        foreign = offer.split("if (!XaiverBossModPositionalPolicy.MayWrite(current, owned))", 1)[1].split("if (current != goal)", 1)[0]
        self.assertLess(foreign.index("fallback.Clear()"), foreign.index("ResetOwnership()"))
        changed = offer.split("if (current != goal)", 1)[1].split("navigating = navigation", 1)[0]
        self.assertLess(changed.index("fallback.Clear()"), changed.index("if (!Set(goal))"))
        self.assertIn("Release();", changed.split("if (!Set(goal))", 1)[1])
        fallback = (SRC / "PvE/XaiverVnavPositionalFallback.cs").read_text().split("internal void Clear()", 1)[1]
        self.assertLess(fallback.index("OwnsSuffix(own, waypoints.InvokeFunc())"), fallback.index("stop.InvokeAction()"))

    def test_unavailable_channel_is_not_proof_of_release(self):
        bridge = (SRC / "PvE/XaiverBossModPositionBridge.cs").read_text()
        release = bridge.split("private bool Release()", 1)[1].split("internal void Disable(", 1)[0]
        self.assertLess(release.index("fallback.Clear()"), release.index("if (owned is null)"))
        self.assertIn("if (!transient.HasFunction || !configuration.HasFunction) return false;", release)
        self.assertRegex(release, r'current is null \|\| .*MayRestore\(current, owned\) &&\s+\(!Set\(XaiverBossModPositionalPolicy.Neutral\) \|\|\s+Read\("DesiredPositional"\) != XaiverBossModPositionalPolicy.Neutral\)\) return false;')
        self.assertLess(release.index('Read("DesiredPositional") !='), release.index("ResetOwnership();"))
        stop = bridge.split("private bool StopOwnedMovement()", 1)[1].split("private bool PauseOwnedMovement", 1)[0]
        self.assertIn("var released = Release() & ReleaseNativeFullPosition();", stop)
        self.assertIn("if (released) RestoreStartupFields();", stop)
        self.assertIn("PositionalCleanupComplete(released, writtenMovementMode is not null,", stop)
        self.assertIn("ownsActionGuard, ownsRsrPriority", stop)
        self.assertIn("if (installed == false)", stop)
        self.assertIn("ForgetUnloadedProvider();", stop)
        self.assertIn("RestoreOwnedBoolean(() => Read(field), value => SetScoped(field, value)", bridge)
        restart = bridge.split("internal bool EnsureAutoMovement", 1)[1].split("private bool TryScopePositionalMode", 1)[0]
        self.assertLess(restart.index("!StopOwnedMovement()"), restart.index("var preexistingNavigation"))

    def test_independent_dummy_route_preview_has_no_movement_side_effect(self):
        panel = (SRC / "XaiverBossModAiWindow.cs").read_text()
        preview = (SRC / "PvE/XaiverDummyTerrainPreview.cs").read_text()
        self.assertIn("terrainPreview.Draw();", panel)
        self.assertIn("NameId: 541", preview)
        self.assertIn("BGCollisionModule.RaycastMaterialFilter", preview)
        self.assertIn("GetBackgroundDrawList", preview)
        self.assertIn("Ground(middle)", preview)
        self.assertIn("old.Scope != scope", preview)
        for blocked in ("InvokeAction", "UseAction", "ProcessCommand", "SendInput", "SetTarget", "Path.MoveTo"):
            self.assertNotIn(blocked, preview)


    def test_route_tracking_reuses_engine_and_respects_provider_ownership(self):
        fallback = (SRC / "PvE/XaiverVnavPositionalFallback.cs").read_text()
        preview = (SRC / "PvE/XaiverDummyTerrainPreview.cs").read_text()
        for module in (fallback, preview):
            self.assertIn("XaiverPositionalRouteProgress?", module)
        self.assertIn("progress?.Next", preview)
        owned = fallback.split("if (issued is { } own)", 1)[1].split("if (running.InvokeFunc())", 1)[0]
        self.assertLess(owned.index("OwnsSuffix"), owned.index("progress!.Observe"))
        self.assertLess(owned.index("Validate"), owned.index("progress!.Observe"))
        self.assertIn("RouteState.Stalled", owned)

    def test_embedded_cast_shapes_do_not_require_external_provider_or_send_input(self):
        panel = (SRC / "XaiverBossModEncounterPanel.cs").read_text()
        method = panel.split("internal void Draw(bool providerInstalled)", 1)[1]
        self.assertLess(method.index("DrawEmbeddedHazards();"), method.index("if (!providerInstalled"))
        overlay = method.split("private unsafe void DrawEmbeddedHazards()", 1)[1].split("private static T? Call<T>", 1)[0]
        self.assertIn("DutyState.ContentFinderCondition.RowId", overlay)
        self.assertIn("Find(duty, enemy.BaseId, enemy.CastActionId)", overlay)
        self.assertIn("cast->ActionId != actionId", overlay)
        self.assertIn("cast->TargetLocation", overlay)
        for blocked in ("InvokeAction", "UseAction", "SendInput", "SetTarget", "Path.MoveTo"):
            self.assertNotIn(blocked, overlay)

    def test_embedded_objective_is_sampled_even_when_encounter_window_is_hidden(self):
        plugin = (SRC / "Plugin.cs").read_text()
        self.assertIn("encounterObservation.Observe(now, wiped || dutyDone)", plugin)
        panel = (SRC / "XaiverBossModEncounterPanel.cs").read_text()
        objective = panel.split("private void DrawEmbeddedObjective", 1)[1]
        self.assertIn("observation.Read(", objective)
        self.assertNotIn(".Observe(", objective)
        sampler = (SRC / "XaiverEncounterObservation.cs").read_text()
        for term in ("IsPvP", "ViewingCutscene", "ConditionFlag.InCombat", "runtime.Reset()"):
            self.assertIn(term, sampler)
        for blocked in ("InvokeAction", "UseAction", "SendInput", "SetTarget", "Path.MoveTo", "IsOpen"):
            self.assertNotIn(blocked, sampler)

    def test_encounter_hints_are_optional_and_read_only(self):
        bridge = (SRC / "PvE/XaiverBossModPositionBridge.cs").read_text()
        self.assertIn("BossMod.Hints.NextRaidwideDamageIn", bridge)
        self.assertIn("BossMod.Hints.NextTankbusterDamageIn", bridge)
        section = bridge.split("internal XaiverBossModPositionBridge.EncounterHints ReadEncounterHints", 1)[1].split("internal bool ReadPanel", 1)[0]
        self.assertIn("float.IsFinite(seconds)", section)
        for forbidden in ("UseAction", "InvokeAction", "SetPreset", "TryWritePanelField"):
            self.assertNotIn(forbidden, section)

    def test_true_north_is_one_shared_setting_preserving_previous_disabled_states(self):
        config = (SRC / "Configuration.cs").read_text()
        window = (SRC / "JobCombatOptionsWindow.cs").read_text()
        panel = (SRC / "XaiverBossModAiWindow.cs").read_text()
        read = config.split("internal bool TrueNorthFor", 1)[1].split("internal void SetTrueNorthFor", 1)[0]
        self.assertIn("XaiverJobOptions.TrueNorth", read)
        self.assertIn("XaiverSkillSwitches.Allows", read)
        self.assertIn("configuration.SetTrueNorthFor(row, !enabled)", window)
        self.assertIn("configuration.SetTrueNorthFor(job, north)", panel)
        self.assertNotIn('"判定真北"', window)


    def test_sidebar_bossmod_button_follows_timeline_and_toggles_only_the_window(self):
        ui = (SRC / "StatusWindow.cs").read_text()
        plugin = (SRC / "Plugin.cs").read_text()
        self.assertLess(ui.index('ImGui.Button("時間軸編輯器##Xaiver時間軸"'), ui.index('ImGui.Button("小夜 BMR##XaiverBossModLauncher"'))
        self.assertLess(ui.index('ImGui.Button("小夜 BMR##XaiverBossModLauncher"'), ui.index("DrawSidebarFooter();"))
        self.assertIn("statusWindow.ToggleBossModAi = bossModAiWindow.ToggleDisplay;", plugin)
        self.assertIn("activeBossModAiWindow?.OpenMovement();", plugin)


    def test_positional_toggle_is_in_combat_overlay_and_not_duplicated_in_ai_panel(self):
        panel = (SRC / "XaiverBossModAiWindow.cs").read_text()
        ui = (SRC / "JobCombatOptionsWindow.cs").read_text()
        bridge = (SRC / "PvE/XaiverBossModPositionBridge.cs").read_text()
        self.assertNotIn("使用 Xaiver Rotation 身位", panel)
        self.assertNotIn("ApplyBossModMovementSelection", panel)
        self.assertNotIn("DrawAiMovement", panel)
        menu = ui.split("private void DrawAiMovement", 1)[1].split("private static string MovementLabel", 1)[0]
        self.assertIn('DrawButton("ai-movement", caption', menu)
        self.assertIn("ImGui.OpenPopup(popup)", menu)
        self.assertIn("Plugin.ApplyBossModMovementSelection(row, mode)", menu)
        self.assertNotIn("FollowRSRDesiredPositional", panel)
        guard = bridge.split("private string? ConfigurationBlock()", 1)[1].split("internal void Offer", 1)[0]
        self.assertLess(guard.index("!movementPrepared"), guard.index("ConflictingRsr() && !TryGiveXaiverPriority()"))
        self.assertNotIn("使用 Rotation Solver Reborn 的身位", panel)
        first = 'ImGui.TextWrapped("使用 Xaiver 控制身位時請留空。");'
        second = 'ImGui.TextWrapped("選擇預設可能使 BossModReborn 依該預設使用技能。");'
        self.assertIn("ImGui.Spacing();", panel.split(first, 1)[1].split(second, 1)[0])

    def test_auto_movement_activation_is_positional_only_guarded_and_owned(self):
        bridge = (SRC / "PvE/XaiverBossModPositionBridge.cs").read_text()
        plugin = (SRC / "Plugin.cs").read_text()
        activate = bridge.split("internal bool EnsureAutoMovement", 1)[1].split("private bool TryScopePositionalMode", 1)[0]
        scoped = bridge.split("private bool TryScopePositionalMode", 1)[1].split("private bool TryRestoreMovementMode", 1)[0]
        self.assertLess(activate.index("TryScopePositionalMode(preexistingNavigation)"),
                        activate.index("TryGuardActions()"))
        self.assertIn('return mode == "PositionalOnly" && native.Known && !native.External && native.Effective == mode;', scoped)
        self.assertNotIn('SetScoped("MovementMode", "PositionalOnly")', bridge)
        self.assertLess(activate.index("if (NativeFullConfigured())"), activate.index("TryScopePositionalMode(preexistingNavigation)"))
        self.assertNotIn("configuration.InvokeFunc", scoped)
        self.assertLess(activate.index("TryGuardActions()"), activate.index("TryGiveXaiverPriority()"))
        self.assertLess(activate.index("TryGiveXaiverPriority()"), activate.index("Plugin.TrySetBossModNativeMovement(true, providerId)"))
        self.assertIn("startedByXaiver = !preexistingNavigation", activate)
        self.assertIn("if (movementPrepared)", activate)
        self.assertIn("if (EffectivePositionalOnly()) return true;", activate)
        self.assertIn("StopIfOwnedMovementWidened();", activate)
        self.assertIn("if (installed == false) ForgetUnloadedProvider();", activate)
        self.assertIn("if (manualMovementHold) return false;", activate)
        self.assertIn('SetScoped("ForbidActions", "True")', bridge)
        self.assertIn('SetScoped("FollowRSRDesiredPositional", "False")', bridge)
        stop = bridge.split("private bool StopOwnedMovement()", 1)[1].split("private bool PauseOwnedMovement", 1)[0]
        self.assertLess(stop.index("Plugin.TrySetBossModNativeMovement(false, providerId)"), stop.index("RestoreStartupFields()"))
        self.assertIn("startedByXaiver && installed == true", stop)
        self.assertLess(stop.index("if (installed is null) return false;"), stop.index("startedByXaiver = movementPrepared = false;"))
        self.assertIn("優先XR｜等待目標", bridge)
        self.assertIn("!IsTraining", plugin.split("private static bool MayActivateBossModMovement", 1)[1].split("internal static bool BossModPositionRequested", 1)[0])

    def test_native_full_positional_preference_does_not_own_movement(self):
        bridge = (SRC / "PvE/XaiverBossModPositionBridge.cs").read_text()
        self.assertIn("private void OfferNativeFull", bridge)
        passive = bridge.split("private void OfferNativeFull", 1)[1].split("private string? StockRead", 1)[0]
        self.assertIn("CanHandleMovement = false;", passive)
        self.assertIn("fallback.Clear();", passive)
        for required in ("nativeFullPosition.Acquire", "ReleaseNativeFullPosition()", "nativeForbiddenZones.InvokeFunc()",
                         "nativeMoveRequested.InvokeFunc()", "nativeSpecialMode.InvokeFunc()", "navigation.InvokeFunc()",
                         'stockSet.InvokeFunc(owner, "ai.DesiredPositional", value)', "stockClear.InvokeFunc(owner)"):
            self.assertIn(required, passive)
        for forbidden in ("TrySetBossModNativeMovement", "SetScoped(", "fallback.Tick", "CanHandleMovement = true",
                          "TryGuardActions", "TryGiveXaiverPriority"):
            self.assertNotIn(forbidden, passive)
        scope = bridge.split("private bool TryScopePositionalMode", 1)[1].split("private bool TryRestoreMovementMode", 1)[0]
        self.assertNotIn("SetScoped", scope)
        offer = bridge.split("internal void Offer(", 1)[1]
        self.assertLess(offer.index("OfferNativeFull(goal, target, actorPosition, now)"), offer.index("ConfigurationBlock()"))
        stop = bridge.split("private bool StopOwnedMovement()", 1)[1].split("private bool PauseOwnedMovement", 1)[0]
        self.assertIn("ReleaseNativeFullPosition()", stop)

    def test_direction_handoff_requests_a_new_route_and_reads_back_direction(self):
        bridge = (SRC / "PvE/XaiverBossModPositionBridge.cs").read_text()
        offer = bridge.split("internal void Offer(", 1)[1].split("private long? ReadProviderHeadStart", 1)[0]
        self.assertIn("IsSameOwnedRoute(ownedTarget, owned, target, goal)", offer)
        changed = offer.split("if (current != goal)", 1)[1].split("navigating = navigation", 1)[0]
        self.assertLess(changed.index("Set(goal)"), changed.index('Read("DesiredPositional")'))
        self.assertLess(changed.index("if (accepted != goal)"), changed.index("CanHandleMovement = true;"))
        self.assertIn("navigating = false;", changed)

    def test_effective_movement_override_is_never_treated_as_native_ownership(self):
        bridge = (SRC / "PvE/XaiverBossModPositionBridge.cs").read_text()
        self.assertIn('GetIpcSubscriber<string>(XaiverBossModRoute.Name(providerId, "BossMod.AI.GetMovementMode"))', bridge)
        self.assertIn('GetIpcSubscriber<bool>(XaiverBossModRoute.Name(providerId, "BossMod.AI.IsMovementModeOverridden"))', bridge)
        read = bridge.split("private (bool Known, bool External, string? Effective) ReadEffectiveMode()", 1)[1].split("private bool EffectivePositionalOnly()", 1)[0]
        self.assertIn("if (!modernModeObserved)", read)
        self.assertIn("if (!effectiveMode.HasFunction || !modeOverridden.HasFunction) return (false, false, null)", read)
        self.assertIn("native.Known && !native.External && native.Effective", bridge)
        self.assertIn("native.Known && native.External", bridge)
        self.assertIn('if (!native.External && native.Effective == "PositionalOnly" &&', bridge)
        self.assertIn("!Plugin.TrySetBossModNativeMovement(false, providerId))", bridge)
