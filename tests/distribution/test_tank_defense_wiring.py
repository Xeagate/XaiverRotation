from pathlib import Path
import unittest

ROOT = Path(__file__).parents[2] / "src/DalamudPlugin"

class TankDefenseWiring(unittest.TestCase):
    def test_native_entry_uses_existing_weave_and_timeline_gate(self):
        tank = (ROOT / "PvE/TankAutoRotation.cs").read_text()
        gate = tank.split("var timelineOwnsDefense",1)[1].split("if (medicineEffect is",1)[0]
        for required in ("AutoTankDefenseJobs", "Plugin.IsTraining", "Plugin.IsTeachingProbe",
                         "TimelinePlayback.IsArmed", "TimelinePlayback.IsAutoFollowEnabled",
                         "TimelineExecutor.Active", "DefenseWindow(weave, gcd, mitigationOnly || rangedTargetlessDefense, target is not null && !rangedTargetlessDefense,",
                         "mitigationOnly && target is not null && XaiverPveTarget.HasConfirmedInvulnerability(target)",
                         "XaiverTankDefenseWeave.Find", "Submit(m, new(defense.Move.Row",
                         "nextDefenseAttempt = now + 5000"):
            self.assertIn(required, gate)
        self.assertIn("public HashSet<uint> AutoTankDefenseJobs { get; set; } = new();",
                      (ROOT / "Configuration.cs").read_text())

    def test_typed_raidwide_only_with_current_lease_never_falls_back_to_bmr(self):
        tank = (ROOT / "PvE/TankAutoRotation.cs").read_text()
        weave = (ROOT / "PvE/XaiverTankDefenseWeave.cs").read_text()
        gate = tank.split("var timelineOwnsDefense",1)[1].split("if (mitigationOnly) return;",1)[0]
        self.assertIn("timelineOwnsDefense && gigaflare is null", gate)
        self.assertIn("PartyRaidwideLease(actor.GameObjectId,jobRow,now) != pending", gate)
        self.assertIn("onAccepted: gigaflare is", gate)
        self.assertIn("CompleteTypedAcceptance(acceptedLease,now,defenseReceipt,defense.Event)", gate)
        self.assertIn("if (gigaflare is null) defenseReceipt.Accepted(accepted,defense.MatchedBmrRaidwide);", gate)
        self.assertNotIn("TankDefenseRaidwideIn(actor.Position)",gate)
        typed = weave.split("if (gigaflare is { } lease)",1)[1].split("var busterLeadSeconds",1)[0]
        for required in ("PartyRaidwideLease(actor.GameObjectId,job,now) != lease", "continuationPending",
                         "sameBoss.Length != 1", "caster.CastActionId != spec.Action", "memberIds.Contains(actor.GameObjectId)",
                         "lease.SampledAt", "lease.StartedAt", "lease.EndsAt", "party.All",
                         "receipt.AllowsNativeRaidwide(eventKey)", "Ready(action, true)"):
            self.assertIn(required,typed)
        self.assertNotIn("TankDefenseRaidwideIn",typed)
        self.assertNotIn("ConfirmedLocalTankbusterIn",typed)

    def test_targetless_tanks_use_bmr_or_exact_native_stigma_and_keep_gates(self):
        driver = (ROOT / "PvE/CombatAutoRotation.cs").read_text()
        tank = (ROOT / "PvE/TankAutoRotation.cs").read_text()
        weave = (ROOT / "PvE/XaiverTankDefenseWeave.cs").read_text()
        self.assertIn("tank.Update(actor, null, mitigationOnly: true)", driver)
        self.assertIn("tank.Update(actor, mitigationAnchor, mitigationOnly: true)", driver)
        self.assertIn("XaiverPveTarget.HasConfirmedInvulnerability(observed)", driver)
        self.assertIn("mitigationOnly && target is not null && XaiverPveTarget.HasConfirmedInvulnerability(target)", tank)
        self.assertIn("!TankTargetlessEnabled(armed.Job)", driver)
        self.assertIn("executor == tank && TankTargetlessEnabled(candidate.Job)", driver)
        self.assertIn("activeRotation == tank && TankTargetlessEnabled(armed.Job)", driver)
        targetless_gate = driver.split("private static bool TankTargetlessEnabled",1)[1].split(";",1)[0]
        for required in ("XaiverTankDefensePolicy.Supported(job)", "!Plugin.IsTraining", "!Plugin.IsTeachingProbe",
                         "AutoTankDefenseJobs?.Contains(job) == true", "AutoTankRaidwideFor(job) == true",
                         "AutoReprisalFor(job) == true"):
            self.assertIn(required, targetless_gate)
        self.assertIn("if (target is null) mitigationOnly = true;", tank)
        self.assertIn("if (mitigationOnly) return;", tank)
        self.assertIn("if (target is null) return;", tank)
        self.assertIn("targetless: target is null", tank)
        self.assertIn("if (targetless && !VerifiedTargetlessCast(manager, actor, enemy, cast, party, now,out var failure))", weave)
        self.assertIn("raidCaster is not null && XaiverTankDefensePolicy.MayUseReprisal", weave)
        self.assertIn("if (!targetless && enemy.TargetObjectId", weave)
        spec=weave.split("private static unsafe bool VerifiedTargetlessCast",1)[1].split("// Reserve only",1)[0]
        for guard in ("XaiverNativeDamageEventSpec.Find(territory,enemy.CastActionId)", "enemy.BaseId!=spec.BossOid",
                      "UniqueLivingBoss(spec.BossOid)", "CastActionType", "MatchShape(spec,territory,enemy,data)",
                      "WithinHitbox(actor,enemy,spec.Range)", "spec.MatchesRecipient(enemy.CastTargetObjectId,enemy.GameObjectId,actor.GameObjectId)",
                      "Plugin.PartyList.Length!=spec.PartySize", "Within(ally,enemy,spec.Radius)", "manager->ActionQueued"):
            self.assertIn(guard, spec)
        data=(ROOT.parents[0]/"RotationEngine/PvE/XaiverNativeDamageEventSpec.cs").read_text()
        self.assertIn("StigmaTerritory=986",data)
        self.assertIn("StigmaArchLambda=0x3416",data)
        self.assertIn("25525,XaiverNativeDamageKind.Tankbuster,50,1,6,0,3,4,false,true,4",data)
        self.assertIn("25524,XaiverNativeDamageKind.Raidwide,50,2,0,40,5,4,true,false,4",data)
        self.assertIn("XaiverTankRuntimeDiagnostics.BusyReason(m, actor, now)", tank)
        gate=(ROOT / "PvE/XaiverTankRuntimeDiagnostics.cs").read_text()
        self.assertIn("Plugin.WaitingForActionConfirmation(manager, now)", gate)
        self.assertIn("manager->AnimationLock > 0", gate)
        self.assertIn("XaiverLiveDiagnostics.Gate(busy)", tank)
        self.assertIn("Plugin.IsTraining || Plugin.IsTeachingProbe", tank)
        self.assertIn("Plugin.TimelineExecutor.Active", tank)

    def test_continuation_preemption_only_for_urgent_verified_local_buster(self):
        source = (ROOT / "PvE/XaiverTankDefenseWeave.cs").read_text()
        self.assertIn("!continuationPending || XaiverTankDefensePolicy.UrgentSelfBusterMayPreemptContinuation(", source)
        self.assertIn("buster, actor.GameObjectId, now, earliest", source)
        self.assertLess(source.index("if (continuationPending) return null;"), source.index("var bmrRaidwide ="))
        self.assertLess(source.index("return new(mitigation,buster);"), source.index("if (continuationPending) return null;"))


    def test_native_defense_never_guesses_buster_target(self):
        source = (ROOT / "PvE/XaiverTankDefenseWeave.cs").read_text()
        for required in ("enemy.CastTargetObjectId", "XaiverTankDefensePolicy.SelfTankbuster",
                         "XaiverNativeDamageEvidence.RaidwideCandidate", "enemy.TargetObjectId == actor.GameObjectId",
                         "Plugin.DutyState.ContentFinderCondition", "XaiverPveTarget.IsAttackable",
                         "Protected(ActiveStatuses", "GroupProtected(ActiveStatuses",
                         "GetAdjustedActionId(action.Parent)", "GetActionStatus(ActionType.Action, action.Row, target)",
                         "IsUnlockLinkUnlockedOrQuestCompleted", "Resources(action", "TankDefenseRaidwideIn"):
            self.assertIn(required, source)
        evidence=(ROOT/"PvE/XaiverNativeDamageEvidence.cs").read_text()
        self.assertIn("XaiverTankDefensePolicy.RaidwideCast",evidence)
        self.assertIn("IsExactRange100Raidwide",evidence)
        self.assertIn("ExactOrdinaryEvent(spec,actor,enemy,row)",evidence)
        self.assertNotIn("UseAction(", source)
        self.assertNotIn("TankbusterSoon", source)

    def test_native_mitigation_never_targets_party_member(self):
        source = (ROOT / "PvE/XaiverTankDefenseWeave.cs").read_text()
        self.assertIn("enemy.CastTargetObjectId, actor.GameObjectId, job", source)
        self.assertIn("action.ExplicitSelf ? actor.GameObjectId : Self", source)
        self.assertNotIn("AllyBuster", source)
        self.assertNotIn("party.FirstOrDefault", source)
        self.assertNotIn("recipient.GameObjectId", source)

    def test_independent_reprisal_uses_only_exact_caster_and_shared_receipt(self):
        source = (ROOT / "PvE/XaiverTankDefenseWeave.cs").read_text()
        tank = (ROOT / "PvE/TankAutoRotation.cs").read_text()
        config = (ROOT / "Configuration.cs").read_text()
        plugin = (ROOT / "Plugin.cs").read_text()
        self.assertIn("AutoReprisalJobs { get; set; } = new();", config)
        migration = config.split("internal void MigrateReprisalSettings()", 1)[1].split("public ", 1)[0]
        self.assertIn("if (ReprisalSettingsMigrated) return;", migration)
        self.assertIn("MigrateReprisalJobs(AutoTankDefenseJobs, AutoReprisalJobs)", migration)
        self.assertIn("ReprisalSettingsMigrated = true;", migration)
        self.assertIn("Configuration.MigrateReprisalSettings();", plugin)
        self.assertIn("AutoReprisalFor(jobRow) == true", tank)
        self.assertIn("defenseReceipt.Accepted(accepted,defense.MatchedBmrRaidwide)", tank)
        self.assertIn("if (defenseEnabled && busterEvent is { } buster", source)
        self.assertIn("if (defenseEnabled && !targetless)", source)
        self.assertIn("if (!(XaiverTankDefensePolicy.TrashPressure", source)
        reprisal = source.split("if (raidCaster is not null && XaiverTankDefensePolicy.MayUseReprisal",1)[1].split("// Shake It Off",1)[0]
        self.assertIn("reprisalEnabled", reprisal)
        self.assertIn("raidEvent is not null, Within(actor, raidCaster, 5)", reprisal)
        self.assertIn("Contains(1193u)", reprisal)
        self.assertIn('Ready(new(7535,7535,22,"Reprisal"), raidEvent is { } nativeRaid && (targetless || XaiverNativeDamageEventSpec.IsExactRange100Raidwide(nativeRaid.Action)))', reprisal)
        self.assertIn("return new(reprisal,raidEvent,sameBmr)", reprisal)
        self.assertIn("if (groupEnabled && (job != 21",source)
        self.assertLess(source.index("return new(reprisal,raidEvent,sameBmr)"),source.index("TryKind(XaiverTankDefenseKind.Raidwide, raidEvent is { } groupRaid && (targetless || XaiverNativeDamageEventSpec.IsExactRange100Raidwide(groupRaid.Action)))"))


    def test_tank_group_mitigation_is_independent_and_old_opt_in_migrates_once(self):
        weave = (ROOT / "PvE/XaiverTankDefenseWeave.cs").read_text()
        tank = (ROOT / "PvE/TankAutoRotation.cs").read_text()
        config = (ROOT / "Configuration.cs").read_text()
        plugin = (ROOT / "Plugin.cs").read_text()
        overlay = (ROOT / "JobCombatOptionsWindow.cs").read_text()
        self.assertIn("AutoTankRaidwideJobs { get; set; } = new();", config)
        migration = config.split("internal void MigrateTankRaidwideSettings()", 1)[1].split("public ", 1)[0]
        self.assertIn("if (TankRaidwideSettingsMigrated) return;", migration)
        self.assertIn("MigrateRaidwideJobs(AutoTankDefenseJobs, AutoTankRaidwideJobs)", migration)
        self.assertIn("TankRaidwideSettingsMigrated = true;", migration)
        self.assertIn("Save();", migration)
        self.assertIn("Configuration.MigrateTankRaidwideSettings();", plugin)
        self.assertIn("AutoTankRaidwideFor(jobRow) == true", tank)
        self.assertIn("var groupEnabled = settings?.AutoTankRaidwideFor(job) == true", weave)
        self.assertIn("if (!defenseEnabled && !groupEnabled && !reprisalEnabled) return null;", weave)
        self.assertIn("if (defenseEnabled && busterEvent is { } buster", weave)
        self.assertIn("if (defenseEnabled && !targetless)", weave)
        self.assertIn("if (!(XaiverTankDefensePolicy.TrashPressure", weave)
        self.assertIn("if (groupEnabled && (job != 21", weave)
        self.assertIn('Add(XaiverPartyMitigationDisplay.Label(row, builtForBurstLevel, UiZhTw.Label), DrawTankRaidwide);', overlay)
        self.assertIn("configuration.SetAutoTankRaidwideFor(row, !enabled);", overlay)


    def test_second_source_requires_bound_local_recipient_and_same_event_receipt(self):
        weave = (ROOT / "PvE/XaiverTankDefenseWeave.cs").read_text()
        bridge = (ROOT / "PvE/XaiverBossModPositionBridge.cs").read_text()
        plugin = (ROOT / "Plugin.cs").read_text()
        self.assertIn("Plugin.ObjectTable.LocalPlayer?.GameObjectId == actor.GameObjectId", weave)
        self.assertIn("? Plugin.ConfirmedLocalTankbusterIn() : null", weave)
        self.assertIn("receipt.ObserveBossModBuster(bmrBusterEvent)", weave)
        self.assertIn("receipt.Allows(forecast)", weave)
        self.assertIn("!XaiverTankDefenseReceipt.SameBuster(busterEvent.Value, forecast)", weave)
        self.assertIn("activeBossModPosition?.ReadProactiveLocalTankbuster()", plugin)
        paired = bridge.split("internal float? ReadProactiveLocalTankbuster()", 1)[1].split("internal XaiverBossModPositionBridge.EncounterHints",1)[0]
        for token in ("BossMod.Hints.NextDamageIn", "BossMod.Hints.NextDamageType", "BossMod.Hints.PredictedDamagePlayers", "Read(tankbuster)", "var first = Sample()", "var second = Sample()", "ConfirmLocalTankbuster(first, second)"):
            self.assertIn(token, paired)
        self.assertNotIn("Timeline.NextTankbusterIn", paired)
        self.assertIn("ExpectedActionCategory(job, action.Row)", weave)
        self.assertIn("data.ClassJobCategory.RowId != expectedCategory", weave)


class P5MissionaryCooldownWiring(unittest.TestCase):
    def test_only_existing_p5_missionary_ticket_can_wait_for_proven_cooldown(self):
        executor=(ROOT/"XaiverTimelineExecutor.cs").read_text()
        helper=(ROOT/"PvE/XaiverP5MissionaryCooldownNative.cs").read_text()
        engine=(ROOT.parents[0]/"RotationEngine/XaiverUcobDrkMitigation.cs").read_text()
        self.assertIn("Phase:5, Cast:9964, Ordinal:1 or 3 or 5, Action:DarkMissionary, Recipient:XaiverRaidMitigationRecipient.Party",engine)
        self.assertIn("total-elapsed <= castRemaining-.7f",engine)
        self.assertIn("decision==XaiverRaidMitigationDecision.Unavailable && !covered",executor)
        self.assertIn("Math.Min(remaining,(ticket.EndsAt-playback.Elapsed)/1000f)",executor)
        self.assertIn("waitCooldown=true;",executor)
        self.assertIn("return XaiverRaidMitigationDecision.Waiting;",executor)
        self.assertIn("wasCooldownWaiting:waitingP5MissionaryCooldown==drk",executor)
        self.assertIn("XaiverP5MissionaryCooldownNative.Recheck(ticket,player,caster,manager,action)",executor)
        self.assertIn("GetActionStatus(ActionType.Action,aid,actor.GameObjectId,false)==0",helper)
        self.assertIn("caster.CastTargetObjectId!=ticket.Recipient",helper)
        self.assertIn("Plugin.PartyList.Length!=8",helper)
        self.assertNotIn("UseAction(",helper)
