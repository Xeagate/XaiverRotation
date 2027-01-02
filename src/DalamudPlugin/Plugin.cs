using System.Linq;
using FFXIVClientStructs.FFXIV.Client.Game;
using Dalamud;
using Dalamud.Interface;
using Dalamud.Interface.ManagedFontAtlas;
using Dalamud.Interface.ImGuiNotification;
using Dalamud.Interface.Utility;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.Command;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.IoC;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using Dalamud.Interface.Windowing;
using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

public sealed class Plugin : IDalamudPlugin
{
    private const string CommandName = "/xaiver";
    private readonly XaiverCommandRegistration commandRegistration = new();
    internal const string BrandArtworkResource = "Xaiver.Dalamud.Assets.BrandArtwork.png";

    [PluginService]
    internal static IGameGui GameGui { get; private set; } = null!;

    [PluginService]
    internal static IAddonLifecycle AddonLifecycle { get; private set; } = null!;
    private readonly XaiverBuiltInVisuals builtInVisuals;

    [PluginService]
    internal static IDalamudPluginInterface PluginInterface { get; private set; } = null!;

    [PluginService]
    internal static ICommandManager CommandManager { get; private set; } = null!;

    [PluginService]
    internal static IPluginLog Log { get; private set; } = null!;

    [PluginService]
    internal static IClientState ClientState { get; private set; } = null!;

    [PluginService]
    internal static IPlayerState PlayerState { get; private set; } = null!;

    [PluginService]
    internal static IObjectTable ObjectTable { get; private set; } = null!;

    [PluginService]
    internal static IBuddyList BuddyList { get; private set; } = null!;

    [PluginService]
    internal static ICondition Condition { get; private set; } = null!;

    [PluginService]
    internal static IJobGauges JobGauges { get; private set; } = null!;

    [PluginService]
    internal static ITargetManager TargetManager { get; private set; } = null!;

    [PluginService]
    internal static IDataManager DataManager { get; private set; } = null!;

    [PluginService]
    internal static IDutyState DutyState { get; private set; } = null!;

    [PluginService]
    internal static IFramework Framework { get; private set; } = null!;

    [PluginService]
    internal static IPartyList PartyList { get; private set; } = null!;

    [PluginService]
    internal static ITextureProvider Textures { get; private set; } = null!;

    [PluginService]
    internal static IGameInteropProvider Interop { get; private set; } = null!;

    [PluginService]
    internal static IDtrBar DtrBar { get; private set; } = null!;

    [PluginService]
    internal static INotificationManager Notifications { get; private set; } = null!;

    private static Configuration? skillConfiguration;
    internal static Configuration? GetBurstMedicineConfiguration() => skillConfiguration;

    internal static int AutoTargetRefresh => XaiverSystemOptions.TargetRefresh(
        skillConfiguration?.AutoTargetRefreshMilliseconds ?? XaiverSystemOptions.DefaultTargetRefresh);
    internal static int GcdBarHeight => XaiverSystemOptions.GcdBarHeight(skillConfiguration?.GcdBarHeight ?? 0);
    internal static bool Transitioning => Condition[ConditionFlag.BetweenAreas] || Condition[ConditionFlag.BetweenAreas51];
    internal static bool ViewingCutscene => Condition[ConditionFlag.WatchingCutscene] ||
        Condition[ConditionFlag.WatchingCutscene78] || Condition[ConditionFlag.OccupiedInCutSceneEvent];

    internal static XaiverTargetPriority AutoTargetPriority =>
        skillConfiguration?.TargetPriorityFor(ObjectTable.LocalPlayer?.ClassJob.RowId ?? 0) ?? XaiverTargetPriority.HighestHp;
    internal static bool TrySetAutoTargetPriorityFor(uint job, XaiverTargetPriority priority)
    {
        if (skillConfiguration is not { } config || job == 0 ||
            !XaiverAutoTargetPolicy.Allows(config.TargetOptionsFor(job), priority))
            return false;
        config.SetTargetPriorityFor(job, priority);
        return true;
    }

    internal static bool TrySetAutoTargetOptionFor(uint job, XaiverTargetPriority priority, bool enabled) =>
        skillConfiguration?.TrySetTargetOptionFor(job, priority, enabled) == true;

    internal static XaiverGunbreakerQuickOption GunbreakerQuickOptions =>
        XaiverTimelineJobControls.EffectiveFlags(37u, skillConfiguration?.GunbreakerQuickOptions ?? XaiverGunbreakerQuickOption.None,
            (value, flag) => value ^ flag);
    internal static bool TankAlign60For(uint job) =>
        XaiverTimelineJobControls.EffectiveBoolean(job, "tank-align-60",
            skillConfiguration?.TankAlign60For(job) ?? XaiverSixtySecondBurst.SavedEnabled(job, null));
    internal static bool SixtyBurstEnabled(uint job) => XaiverSixtySecondBurst.UsesLegacyMeleeFlag(job)
        ? !MeleeQuickOptions(job).Has(XaiverMeleeQuickOption.No60) : TankAlign60For(job);
    private static bool SixtyMasterTimelineControlled(uint job) =>
        XaiverTimelineJobControls.HasOverride(job,XaiverSixtySecondBurst.UsesLegacyMeleeFlag(job)
            ? XaiverTimelineJobControls.FlagKey(XaiverMeleeQuickOption.No60) : "tank-align-60");
    internal static bool SixtyMemberEnabled(uint job,uint row,uint level=100) =>
        XaiverSixtySecondBurst.MemberGate(job,level,row,SixtyBurstEnabled(job),SixtyMasterTimelineControlled(job),
            skillConfiguration?.Standalone60ByJob);
    internal static bool StandaloneSixtyMember(uint job,uint row,uint level=100) =>
        !SixtyBurstEnabled(job)&&SixtyMemberEnabled(job,row,level)&&XaiverSixtySecondBurst.Contains(job,level,row);
    internal static XaiverJobCombatOption CombatOptionsFor(uint job) =>
        XaiverTimelineJobControls.EffectiveFlags(job,
            skillConfiguration?.CombatOptionsFor(job) ?? XaiverJobCombatOption.None,
            (current, flag) => XaiverJobCombatOptions.ToggleQuickOption(job, current, flag));
    internal static XaiverPaladinRangedOptions PaladinRangedOptions =>
        XaiverTimelineJobControls.EffectiveFlags(19u, skillConfiguration?.PaladinRangedOptions ?? XaiverPaladinRangedOptions.Defaults,
            XaiverPaladinRangedPolicy.Toggle);
    internal static XaiverMachinistQuickOption MachinistQuickOptions =>
        XaiverTimelineJobControls.EffectiveFlags(31u, skillConfiguration?.MachinistQuickOptions ?? XaiverMachinistQuickOption.None,
            XaiverMachinistLivePolicy.Toggle);

    internal static XaiverMeleeQuickOption MeleeQuickOptions(uint job)
    {
        const XaiverMeleeQuickOption movement = XaiverMeleeQuickOption.BossModPosition;
        var flags = XaiverTimelineJobControls.EffectiveFlags(job,
            skillConfiguration?.MeleeQuickOptionsFor(job) ?? XaiverMeleeQuickPolicy.Default(job), XaiverMeleeQuickPolicy.Toggle);
        // A timeline may suspend the already selected mode; it cannot start movement.
        return skillConfiguration?.SelectedAiMovement(job) == XaiverAiMovementMode.PositionalOnly
            ? flags : flags & ~movement;
    }

    internal static XaiverSamuraiQuickOption SamuraiQuickOptions =>
        XaiverTimelineJobControls.EffectiveFlags(34u, skillConfiguration?.SamuraiQuickOptions ?? XaiverSamuraiQuickOption.None,
            XaiverSamuraiQuickPolicy.Toggle);

    internal static XaiverBardQuickOption BardQuickOptions =>
        XaiverTimelineJobControls.EffectiveFlags(23u, skillConfiguration?.BardQuickOptions ?? XaiverBardQuickPolicy.Defaults,
            (value, flag) => value ^ flag);
    internal static XaiverDancerQuickOption DancerQuickOptions =>
        XaiverTimelineJobControls.EffectiveFlags(38u, skillConfiguration?.DancerQuickOptions ?? XaiverDancerQuickOption.None,
            XaiverDancerQuickPolicy.Toggle);
    internal static XaiverSummonerQuickOption SummonerQuickOptions =>
        XaiverTimelineJobControls.EffectiveFlags(27u, skillConfiguration?.SummonerQuickOptions ?? XaiverSummonerQuickOption.NoCrimsonGapCloser,
            XaiverSummonerQuickPolicy.Toggle);
    internal static XaiverPictomancerQuickOption PictomancerQuickOptions =>
        XaiverTimelineJobControls.EffectiveFlags(42u, skillConfiguration?.PictomancerQuickOptions ?? XaiverPictomancerQuickOption.None,
            (value, flag) => value ^ flag);
    internal static XaiverRedMageQuickOption RedMageQuickOptions =>
        XaiverTimelineJobControls.EffectiveFlags(35u, skillConfiguration?.RedMageQuickOptions ?? XaiverRedMageQuickOption.None,
            (value, flag) => value ^ flag);

    internal static XaiverViperQuickOption ViperQuickOptions =>
        XaiverTimelineJobControls.EffectiveFlags(41u, skillConfiguration?.ViperQuickOptions ?? XaiverViperQuickOption.None,
            (value, flag) => value ^ flag);

    internal static bool AllowsSkill(uint row, uint adjusted = 0, bool automaticBurst = true)
    {
        var disabled = skillConfiguration?.DisabledSkillsByJob;
        var player = ObjectTable.LocalPlayer;
        var job = player?.ClassJob.RowId ?? 0;
        var rootAllowed = XaiverTimelineJobControls.EffectiveSkill(job, row, XaiverSkillSwitches.Allows(disabled, job, row));
        var allowed = rootAllowed && (adjusted == 0 || XaiverTimelineJobControls.EffectiveSkill(job, adjusted,
            XaiverSkillSwitches.Allows(disabled, job, adjusted)));
        if (!allowed && job != 0 && row != 0)
        {
            var blockedRow = adjusted != 0 && rootAllowed ? adjusted : row;
            XaiverLiveDiagnostics.Candidate(XaiverDecisionReason.SkillDisabled, blockedRow);
        }
        if (allowed && !automaticBurst && XaiverTimelineBurstControls.HoldsExplicitStarter(job,row,adjusted,
            player?.Level??100,TimelinePlayback.ActiveBurstHold(job)))
        {
            XaiverLiveDiagnostics.Candidate(XaiverDecisionReason.BurstHeldByJob, adjusted==0?row:adjusted);
            return false;
        }
        // Recheck the effective positive 60 switch in the same shared choke
        // point used by the planners and the final automatic native sender.
        var sixtyEnabled = SixtyBurstEnabled(job);
        var sixtyRow=adjusted==0?row:adjusted;
        if (allowed && automaticBurst && XaiverTankBurstPreparation.HoldsSixtySecondAction(job, sixtyEnabled, row, adjusted, player?.Level ?? 100) &&
            !StandaloneSixtyMember(job,sixtyRow,player?.Level??100))
        {
            XaiverLiveDiagnostics.Candidate(XaiverDecisionReason.BurstHeldByJob, adjusted == 0 ? row : adjusted);
            return false;
        }
        if (allowed && automaticBurst && XaiverJobCombatOptions.HoldsBurst(job, CombatOptionsFor(job), row, adjusted, player?.Level ?? 100))
        {
            XaiverLiveDiagnostics.Candidate(XaiverDecisionReason.BurstHeldByJob, adjusted == 0 ? row : adjusted);
            return false;
        }
        var effectiveRow = adjusted == 0 ? row : adjusted;
        if (allowed && !XaiverOffensiveAoeGuard.CandidateAllowed(effectiveRow))
        {
            XaiverLiveDiagnostics.Candidate(XaiverDecisionReason.InsufficientAoeTargets, effectiveRow);
            return false;
        }
        return allowed;
    }

    internal static bool RotationEnabledFor(uint job) => skillConfiguration?.RotationEnabledFor(job) == true;
    internal static bool DefaultAreaFor(uint job) => skillConfiguration?.AreaFor(job) == true;
    internal static int BardSongOrder => XaiverRangedAutoPolicy.NormalizeSongOrder(skillConfiguration?.BardSongOrderIndex ?? 0);
    internal static XaiverBardSongDurations BardSongDurations =>
        TimelinePlayback.SongOverride ?? skillConfiguration?.BardSongDurations ?? XaiverBardSongDurations.Default;

    internal static bool UsesNativeGlass => true;
    internal static Configuration? SavedJobOptionConfiguration => skillConfiguration;
    internal static float GcdQueueAheadSeconds => skillConfiguration?.GcdQueueAheadSeconds ?? XaiverGcdQueueTiming.DefaultSeconds;
    internal static bool HealerMedicineDamageSoon(System.Numerics.Vector3 position)
    {
        var hints = activeBossModPosition?.ReadEncounterHints(position);
        return XaiverNativeHealerDamageHint.DamageSoon(hints?.Raidwide, hints?.Tankbuster, ObjectTable.LocalPlayer);
    }
    internal static float? TankDefenseRaidwideIn(System.Numerics.Vector3 position) =>
        activeBossModPosition?.ReadProactiveRaidwide();
    internal static float? ConfirmedLocalTankbusterIn() =>
        activeBossModPosition?.ReadProactiveLocalTankbuster();
    internal static bool ScholarTankbusterSoon(System.Numerics.Vector3 position) =>
        XaiverNativeHealerDamageHint.TankbusterSoon(activeBossModPosition?.ReadEncounterHints(position).Tankbuster, ObjectTable.LocalPlayer);
    internal static bool HasGlassAccentOverride => skillConfiguration?.AppearanceAccent is > 0 and <= 0xFFFFFF;

    private static XaiverCombatTimeline Timeline { get; } = new();
    internal static XaiverTimelinePlayback TimelinePlayback { get; } = new();
    internal static XaiverTimelineExecutor TimelineExecutor { get; } = new();
    internal static bool TryClaimMachinistOpener(ulong actor, long now) =>
        Timeline.TryClaimOpener(actor, ClientState.TerritoryType, now);
    internal static long? ObservedCombatElapsed(ulong actor, long now) =>
        Timeline.Elapsed(actor, ClientState.TerritoryType, now);
    internal static XaiverNextActionHint NextAction { get; } = new();
    internal static XaiverPositionalHint PositionalHint { get; } = new();
    internal static XaiverPositionalHint ManualPositionalHint { get; } = new();
    internal static XaiverPositionalHint DisplayPositionalFallback { get; } = new();
    internal static XaiverTrainingHint TeachingSuggestion { get; } = new();
    internal static XaiverTeachingPendingHighlight TeachingPending { get; } = new();
    private static XaiverTeachingPendingHighlight.Scope TeachingNativeScope(
        global::Dalamud.Game.ClientState.Objects.SubKinds.IPlayerCharacter player) =>
        new(player.ClassJob.RowId, player.GameObjectId, ClientState.TerritoryType,
            TargetManager.Target?.GameObjectId ?? 0, Condition[ConditionFlag.InCombat]);
    private static unsafe void CaptureTeachingAccepted(XaiverActionTraceEntry entry)
    {
        if (entry.IsItem || Transitioning || ViewingCutscene || ClientState.IsPvP ||
            ObjectTable.LocalPlayer is not { CurrentHp: > 0 } player) return;
        var manager = ActionManager.Instance();
        if (manager == null) return;
        TeachingPending.Accept(TeachingNativeScope(player), entry.Row, manager->LastUsedActionSequence, entry.Tick);
    }
    internal static XaiverTrainingHint TeachingPreviewSuggestion { get; } = new();
    private static XaiverTrainingHint PositionalGcdSuggestion { get; } = new();
    [System.ThreadStatic] private static bool teachingProbeOnly;
    [System.ThreadStatic] private static XaiverTrainingHint? probeOutput;
    [System.ThreadStatic] private static bool positionProbe;
    internal static XaiverActionTrace Trace { get; } = new(onAccepted: entry =>
    {
        Timeline.RecordAccepted(entry);
        NextAction.Accepted();
        PositionalGcdSuggestion.Clear();
        if (skillConfiguration?.TeachingHotbarEnabled == true)
        {
            CaptureTeachingAccepted(entry);
            TeachingSuggestion.Clear();
            TeachingPreviewSuggestion.Clear();
        }
        if (!entry.IsItem && ShowsSkillPressFeedback)
            XaiverTeachingHotbars.RecordPress(entry.Row, entry.Tick);
    });
    internal static XaiverTrainingHint TrainingHint { get; } = new();
    internal static bool IsTraining => teachingProbeOnly || skillConfiguration?.TrainingMode == true;
    internal static bool IsTeachingProbe => teachingProbeOnly;
    internal static unsafe bool WaitingForActionConfirmation(ActionManager* manager, long now) =>
        !teachingProbeOnly && manager != null && Trace.LatestAcceptedAt > 0 &&
        XaiverActionCadence.WaitingForConfirmation(manager->LastUsedActionSequence,
            manager->LastHandledActionSequence, now - Trace.LatestAcceptedAt);

    internal static void RunTeachingProbe(System.Action read, XaiverTrainingHint output, bool positionOnly)
    {
        var previous = (teachingProbeOnly, probeOutput, positionProbe);
        (teachingProbeOnly, probeOutput, positionProbe) = (true, output, positionOnly);
        try { read(); }
        finally { (teachingProbeOnly, probeOutput, positionProbe) = previous; }
    }
    internal static bool WantsPositionalForecast(uint job) =>
        ObjectTable.LocalPlayer is { } actor && actor.ClassJob.RowId == job &&
        XaiverPositionalDisplayPolicy.CanDisplay(job, actor.Level, ClientState.IsLoggedIn, ClientState.IsPvP,
            actor.CurrentHp > 0 && !Condition[ConditionFlag.Unconscious], Transitioning, ViewingCutscene);
    internal static bool VnavPositionalFallbackEnabled => skillConfiguration?.VnavPositionalFallback == true;
    // No command fallback: stock BossMod IPC does not prove native ownership.
    internal static bool SupportsFullBossModMovement => activeBossModPosition?.FullMovementAvailable == true;

    internal static void ApplyBossModMovementSelection(uint job, XaiverAiMovementMode mode)
    {
        if (ClientState.IsPvP || skillConfiguration?.SetAiMovementFor(job, mode, SupportsFullBossModMovement) != true)
            return;
        if (ObjectTable.LocalPlayer?.ClassJob.RowId != job) return;
        activeBossModPosition?.Disable();
        if (mode != XaiverAiMovementMode.Off) activeBossModPosition?.AllowExplicitRestart();
        ClearActionHints();
    }

    internal static string BossModPositionStatus => activeBossModPosition?.Status ?? "未連線";
    internal static XaiverPositionalNeed BossModPositionDirection =>
        activeBossModPosition?.ActiveDirection(TargetManager.Target?.GameObjectId ?? 0) ?? XaiverPositionalNeed.None;
    internal static void OpenBossModAiWindow()
    {
        activeBossModAiWindow?.OpenMovement();
    }

    internal static bool TryOpenBossModNativeSettings()
    {
        try
        {
            var id = activeBossModPosition?.ProviderId;
            if (id is null) return false;
            var command = XaiverBossModRoute.Command(id, false);
            return CommandManager.Commands.ContainsKey(command) && activeBossModPosition?.ProviderId == id &&
                CommandManager.ProcessCommand(command);
        }
        catch { return false; }
    }

    internal static bool SendBossModAiCommand(string command)
    {
        if (ClientState.IsPvP || activeBossModPosition?.Installed != true) return false;
        if (ObjectTable.LocalPlayer is { } local &&
            skillConfiguration?.SelectedAiMovement(local.ClassJob.RowId) == XaiverAiMovementMode.Full)
        {
            if (command == "off") return activeBossModPosition.StopFullFromPanel();
            if (command != "on" || !MayActivateBossModMovement(local) || !SupportsFullBossModMovement) return false;
            activeBossModPosition.AllowExplicitRestart(); // Framework verifies the combat gates before starting.
            return true;
        }
        if (activeBossModPosition.StockProvider)
        {
            if (command == "off") activeBossModPosition.OnManualMovementStopped();
            else if (command == "on") activeBossModPosition.StartFromPanel(System.Environment.TickCount64);
            return false; // original BMR's UI owns its own AI toggle
        }
        var id = activeBossModPosition.ProviderId;
        if (id is null) return false;
        var route = XaiverBossModRoute.Command(id, true);
        if (!CommandManager.Commands.ContainsKey(route)) return false;
        if (command == "on" && ObjectTable.LocalPlayer is { } player &&
            MeleeQuickOptions(player.ClassJob.RowId).Has(XaiverMeleeQuickOption.BossModPosition) &&
            activeBossModPosition is { } bridge)
        {
            return MayActivateBossModMovement(player) && bridge.StartFromPanel(System.Environment.TickCount64);
        }
        if (activeBossModPosition.ProviderId != id) return false;
        var sent = CommandManager.ProcessCommand($"{route} {command}");
        if (sent && command == "off") activeBossModPosition?.OnManualMovementStopped();
        return sent;
    }

    internal static bool TrySetBossModNativeMovement(bool enabled, string providerId)
    {
        try
        {
            if (XaiverBossModRoute.Loaded(PluginInterface, providerId) != true ||
                enabled && XaiverBossModRoute.Resolve(PluginInterface) != providerId) return false;
            var route = XaiverBossModRoute.Command(providerId, true);
            if (!CommandManager.Commands.ContainsKey(route)) return false;
            return CommandManager.ProcessCommand($"{route} {(enabled ? "on" : "off")}");
        }
        catch { return false; }
    }

    private static bool MayActivateBossModMovement(global::Dalamud.Game.ClientState.Objects.SubKinds.IPlayerCharacter actor) =>
        ClientState.IsLoggedIn && !ClientState.IsPvP && !Transitioning && !ViewingCutscene && !IsTraining &&
        !Condition[ConditionFlag.Unconscious] && actor.CurrentHp > 0 &&
        XaiverManualPositionalPreview.IsMelee(actor.ClassJob.RowId);

    internal static bool BossModPositionRequested(uint job, ulong target) =>
        activeBossModPosition?.CanHandleMovement == true && !IsTraining && !ClientState.IsPvP && !TimelineExecutor.Active &&
        !Transitioning && !ViewingCutscene && ClientState.IsLoggedIn && Condition[ConditionFlag.InCombat] &&
        TargetManager.Target?.GameObjectId == target &&
        MeleeQuickOptions(job).Has(XaiverMeleeQuickOption.BossModPosition);

    internal static bool ShouldWaitForBossModPosition(uint job,
        global::Dalamud.Game.ClientState.Objects.Types.IBattleNpc target, XaiverPositionalNeed need,
        XaiverEnemyArc facing, long previousGcdAt, long now)
    {
        var targetId = target.GameObjectId;
        if (!BossModPositionRequested(job, targetId) || activeBossModPosition is not { } bridge ||
            ObjectTable.LocalPlayer is not { CurrentHp: > 0 } actor || !XaiverPveTarget.IsAttackable(target))
            return false;

        var position = actor.Position;
        if (!XaiverBossModPositionalPolicy.HasUsableGeometry(position, target.Position, target.Rotation) ||
            !XaiverBossModPositionalPolicy.MayRequest(true, facing, need, allowProviderGeometry: true))
            return false;

        // When the local angle is uncertain, give the same verified provider used for
        // early requests a short chance to navigate before the ready GCD is consumed.
        bridge.Offer(XaiverBossModPositionalPolicy.Goal(true, true, false, false, true, need), targetId, position, now);
        return bridge.WaitForAction(targetId, need, true, previousGcdAt, now);
    }
    internal static bool UseTrueNorthForPositionals =>
        skillConfiguration?.TrueNorthFor(ObjectTable.LocalPlayer?.ClassJob.RowId ?? 0) == true;

    internal static void ObserveReadOnlyTeachingHint(uint row, string name, long now)
    {
        if (teachingProbeOnly && !positionProbe)
            probeOutput?.Observe(row, name, now);
    }

    // In training every native submission boundary exits before the native call.
    // A suggestion never advances an accepted-action counter or updates the sent trace.
    internal static unsafe bool TrainingBlocksSubmission(uint row, string label, ulong target, bool verifiedHostileMitigation = false, bool itemProposal = false)
    {
        if (!XaiverOffensiveAoeGuard.SubmissionAllowed(row, target))
        {
            XaiverLiveDiagnostics.Candidate(XaiverDecisionReason.InsufficientAoeTargets, row);
            return true;
        }
        var manager = ActionManager.Instance();
        var effective = manager == null ? 0u : manager->GetAdjustedActionId(row);
        if (manager != null && !XaiverOffensiveAoeGuard.SubmissionAllowed(effective, target))
        {
            XaiverLiveDiagnostics.Candidate(XaiverDecisionReason.InsufficientAoeTargets, row);
            return true;
        }
        var now = System.Environment.TickCount64;
        if (teachingProbeOnly)
        {
            if (!itemProposal && (!positionProbe || manager != null && XaiverTeachingForecast.Ready(manager, row, target)))
                probeOutput?.Observe(row, label, now);
            return true;
        }
        if (!IsTraining && OwnNativeStatusBlocksSubmission(effective)) return true;
        if (!IsTraining && VerifiedEncounterStatusBlocksSubmission(effective, target, verifiedHostileMitigation)) return true;
        if (!IsTraining && BmrMechanicBlocksSubmission(effective, target)) return true;
        if (!itemProposal && skillConfiguration?.TeachingHotbarEnabled == true)
            TeachingSuggestion.Observe(row, label, now, manager!=null && ObjectTable.LocalPlayer is {CurrentHp:>0} teachingPlayer
                ? new XaiverTrainingHint.VisualProof(TeachingNativeScope(teachingPlayer),target,row,effective,
                    manager->LastUsedActionSequence,manager->LastHandledActionSequence) : null);
        NextAction.Observe(row, label, target, now, XaiverNextActionStage.Ready);
        if (!IsTraining) return false;
        TrainingHint.Observe(row, label, now);
        XaiverLiveDiagnostics.Training(row);
        return true;
    }
    private static unsafe bool VerifiedEncounterStatusBlocksSubmission(uint effective, ulong target, bool verifiedHostileMitigation)
    {
        if (effective == 0 || XaiverNativeSubmissionStatus.IsSpecialFallback(effective) ||
            !ClientState.IsLoggedIn || ClientState.IsPvP || Transitioning || ViewingCutscene ||
            Condition[ConditionFlag.Unconscious] || ObjectTable.LocalPlayer is not { CurrentHp: > 0 } actor)
            return false;
        var actions = DataManager.GetExcelSheet<global::Lumina.Excel.Sheets.Action>();
        if (!actions.TryGetRow(effective, out var action) || action.IsPvP ||
            action.ActionCategory.RowId is not (2 or 3 or 4)) return false;
        if (action.CanTargetHostile &&
            ObjectTable.SearchById(target) is global::Dalamud.Game.ClientState.Objects.Types.IBattleNpc enemy &&
            XaiverVerifiedStatusGate.TargetImmunityBlocksSubmission(effective, actor.ClassJob.RowId, actor.Level,
                action.ActionCategory.RowId, XaiverPveTarget.HasConfirmedInvulnerability(enemy), verifiedHostileMitigation))
        {
            XaiverLiveDiagnostics.SubmissionGate(XaiverDecisionReason.EncounterTargetImmune, effective);
            return true;
        }
        if (!Condition[ConditionFlag.InCombat] || DutyState.ContentFinderCondition.RowId == 0) return false;
        var statuses = DataManager.GetExcelSheet<global::Lumina.Excel.Sheets.Status>();
        foreach (var status in actor.StatusList)
        {
            if (!XaiverVerifiedStatusGate.FullStopId(status.StatusId) &&
                !XaiverVerifiedStatusGate.TimedStopId(status.StatusId)) continue;
            if (!statuses.TryGetRow(status.StatusId, out var row)) continue;
            var cast = ActionManager.GetAdjustedCastTime(ActionType.Action, effective, applyProcs: true);
            if (!XaiverVerifiedStatusGate.StopBlocks(status.StatusId, status.RemainingTime,
                    verifiedRow: true, permanent: row.IsPermanent, localActor: true, inDuty: true,
                    action.ActionCategory.RowId, cast)) continue;
            XaiverLiveDiagnostics.SubmissionGate(XaiverDecisionReason.EncounterOwnStatusStop, effective);
            return true;
        }
        return false;
    }

    private static bool BmrMechanicBlocksSubmission(uint effective, ulong target)
    {
        if (effective == 0 || XaiverNativeSubmissionStatus.IsSpecialFallback(effective) ||
            activeBossModPosition is not { } bridge || !ClientState.IsLoggedIn || ClientState.IsPvP ||
            Transitioning || ViewingCutscene || DutyState.ContentFinderCondition.RowId == 0 ||
            !Condition[ConditionFlag.InCombat] || Condition[ConditionFlag.Unconscious] ||
            ObjectTable.LocalPlayer is not { CurrentHp: > 0 } actor)
            return false;

        var actorId = actor.GameObjectId;
        var reason = bridge.ReadExternalActionBlock(actorId, effective, target);
        var detail = reason switch
        {
            1 => "BMR 凝視：暫緩新出招",
            2 => "BMR 禁止攻擊：暫緩新出招",
            3 => "BMR 詠唱窗口不足：暫緩新詠唱",
            4 => "BMR 判定目前目標不可攻擊",
            5 => "BMR 既有技能安全條件拒絕行為",
            _ => null,
        };
        if (detail == null && reason == 0 &&
            DataManager.GetExcelSheet<global::Lumina.Excel.Sheets.Action>().TryGetRow(effective, out var data) &&
            data.RowId == effective && !data.IsPvP && data.ActionCategory.RowId is 2 or 3 or 4 &&
            (data.IsPlayerAction || XaiverStockBmrMorphIdentity.Matches(actor.ClassJob.RowId, actor.Level,
                data.RowId, data.ClassJob.RowId, data.ClassJobCategory.RowId, data.ActionCategory.RowId,
                data.ClassJobLevel, data.IsPlayerAction, data.IsRoleAction, data.IsPvP)) &&
            bridge.ReadStockActionHold(Scope, () => System.Environment.TickCount64))
        {
            // Same anonymous category as the established no-attack veto. A
            // stock-only prediction can defer a new submission, never cancel.
            reason = 2;
            detail = "原版 BMR 熱病即將生效：暫緩新出招（不取消讀條）";
        }
        if (detail == null) return false;
        // Preserve exact provider reason and the existing anonymous export.
        // No actor/status IDs, no action/movement/cast cancellation here.
        if (XaiverDiagnosticReasonPolicy.FromBossMod(reason) is { } diagnostic)
            XaiverLiveDiagnostics.SubmissionGate(diagnostic, effective);
        return true;

        XaiverStockBmrActionHold.Scope? Scope()
        {
            if (IsTraining || !ClientState.IsLoggedIn || ClientState.IsPvP || Transitioning || ViewingCutscene ||
                !Condition[ConditionFlag.InCombat] || Condition[ConditionFlag.Unconscious] ||
                ObjectTable.LocalPlayer is not { CurrentHp: > 0 } current || current.GameObjectId != actorId)
                return null;
            return new(current.GameObjectId, ClientState.TerritoryType, DutyState.ContentFinderCondition.RowId);
        }
    }

    private static bool OwnNativeStatusBlocksSubmission(uint effective)
    {
        // Do not invent a restriction from imported lists, a fallback action, or another player.
        // The existing native availability checks still run when scope/evidence is absent.
        if (effective == 0 || XaiverNativeSubmissionStatus.IsSpecialFallback(effective) ||
            !ClientState.IsLoggedIn || ClientState.IsPvP || Transitioning || ViewingCutscene ||
            DutyState.ContentFinderCondition.RowId == 0 || !Condition[ConditionFlag.InCombat] ||
            Condition[ConditionFlag.Unconscious] || ObjectTable.LocalPlayer is not { CurrentHp: > 0 } actor)
            return false;
        uint category = 0;
        foreach (var st in actor.StatusList)
        {
            if (!XaiverNativeSubmissionStatus.IsKnown(st.StatusId)) continue;
            if (category == 0)
            {
                var sheet = DataManager.GetExcelSheet<global::Lumina.Excel.Sheets.Action>();
                if (!sheet.TryGetRow(effective, out var action) || action.ActionCategory.RowId is not (2 or 3 or 4))
                    return false;
                category = action.ActionCategory.RowId;
            }
            if (!XaiverNativeSubmissionStatus.Blocks(category, st.StatusId, st.RemainingTime, localActor: true))
                continue;
            XaiverLiveDiagnostics.SubmissionGate(XaiverDecisionReason.NativeOwnStatusRestricted, effective);
            return true;
        }
        return false;
    }

    internal static void ClearActionHints()
    {
        TrainingHint.Clear();
        PositionalGcdSuggestion.Clear();
        TeachingSuggestion.Clear();
        TeachingPreviewSuggestion.Clear();
        TeachingPending.Clear();
        NextAction.Clear();
        PositionalHint.Clear();
        ManualPositionalHint.Clear();
        DisplayPositionalFallback.Clear();
    }

    internal static bool ShowsSkillPressFeedback => skillConfiguration?.ShowSkillPressFeedback ?? true;

    public Configuration Configuration { get; }
    private readonly WindowSystem windowSystem = new("XaiverRotation");
    private readonly XaiverAppearance appearance;
    private readonly XaiverStandaloneGazeAssist standaloneGaze = new();
    private readonly XaiverBossModPositionBridge bossModPosition;
    private static XaiverBossModPositionBridge? activeBossModPosition;
    private static XaiverBossModAiWindow? activeBossModAiWindow;
    private readonly XaiverBossModAiWindow bossModAiWindow;
    private readonly XaiverEncounterObservation encounterObservation = new();
    private bool bossModObservationAllowed;
    private readonly (string Path, int Index)? preferredUiFont;
    private IFontHandle uiFont;
    private IFontHandle? pendingUiFont;
    private IFontHandle combatOptionsFont;
    private IFontHandle? pendingCombatOptionsFont;
    private int requestedTextScale;
    private bool manualPreviewErrorLogged;
    private XaiverModeIndicator? previousModeIndicator;
    private readonly StatusWindow statusWindow;
    private readonly SettingsWindow settingsWindow;
    private readonly UpdateNotesWindow updateNotesWindow;
    private readonly ControlWindow controlWindow;
    private readonly ActionHudWindow actionHud;
    private readonly ActionTimelineWindow actionTimeline;
    private readonly FloatingControlWindow floatingControl;
    private readonly JobCombatOptionsWindow jobCombatOptionsWindow;
    private uint lastFloatingJob;
    private readonly CombatAutoRotation autoRotation = new();
    private readonly LimitedJobCombatPilot limitedJobPilot = new();
    private readonly XaiverTeachingPreview teachingPreview = new(TeachingPreviewSuggestion);
    private long? teachingHintAge;
    private uint lastTeachingCandidate;
    private bool teachingVisibleSlot;
    private readonly XaiverTeachingPreview positionalPreview = new(PositionalGcdSuggestion, positionOnly: true);
    private readonly ReaperPreparation reaperPreparation = new();
    private readonly XaiverManualMacroQueue manualMacroQueue = new();
    private readonly XaiverBmrAnimationLockDelegation bmrAnimationLock;
    private bool manualMacroQueueUnavailable;
    private readonly IDutyState.DutyWipedDelegate dutyWipeHandler;
    private int dutyWipePending, dutyCompletedPending, dtrModeCyclePending;
    private readonly System.Collections.Concurrent.ConcurrentQueue<uint> drkTerritoryChanges = new();
    private readonly IDutyState.DutyCompletedDelegate dutyCompletedHandler;
    private readonly XaiverSystemStatus systemStatus;

    public Plugin()
    {
        // Keep the document in memory for this plugin session only. Never restore from disk.
        TimelineExecutor.Forget();
        TimelinePlayback.ResetForNewSession();
        var savedConfiguration = PluginInterface.GetPluginConfig() as Configuration;
        Configuration = savedConfiguration ?? new Configuration();
        // The 18% shipped default was too faint; migrate it once, preserving other chosen values.
        if (!Configuration.FloatingControlDensityV363Migrated)
        {
            Configuration.FloatingControlDensity = XaiverFloatingGlass.MigratePreviousDefault(Configuration.FloatingControlDensity);
            Configuration.FloatingControlDensityV363Migrated = true;
            Configuration.Save();
        }
        // Retire any saved built-in grant when moving to file-only mitigation.
        if (Configuration.SavedUcobStConsent != default)
        {
            Configuration.SavedUcobStConsent = default;
            Configuration.Save();
        }
        Configuration.MigrateBardSongDefaults();
        Configuration.MergeLegacy120Switches();
        Configuration.MigrateReprisalSettings();
        Configuration.MigrateTankRaidwideSettings();
        skillConfiguration = Configuration;
        bossModPosition = new XaiverBossModPositionBridge(PluginInterface);
        bmrAnimationLock = new XaiverBmrAnimationLockDelegation(PluginInterface);
        activeBossModPosition = bossModPosition;
        systemStatus = new XaiverSystemStatus(() => System.Threading.Interlocked.Exchange(ref dtrModeCyclePending, 1));
        requestedTextScale = XaiverPresentationOptions.TextScalePercent(Configuration.UiTextScale);
        preferredUiFont = XaiverWindowsUiFont.FindInstalled();
        uiFont = CreateUiFont(requestedTextScale);
        combatOptionsFont = CreateUiFont(requestedTextScale, XaiverJobCombatWindowFit.FontScale);
        appearance = new XaiverAppearance();
        bossModAiWindow = new XaiverBossModAiWindow(bossModPosition, appearance, Configuration, encounterObservation);
        activeBossModAiWindow = bossModAiWindow;
        var jobOpeners = new XaiverJobOpenerWorkspace(Configuration);
        statusWindow = new StatusWindow(Configuration, autoRotation, appearance, jobOpeners,
            new XaiverCombatRecordPanel(Timeline, Configuration, autoRotation));
        settingsWindow = new SettingsWindow(Configuration, autoRotation);
        updateNotesWindow = new UpdateNotesWindow(Configuration, firstInstall: savedConfiguration is null);
        controlWindow = new ControlWindow(Configuration, autoRotation, appearance, () => statusWindow.IsOpen = true);
        actionHud = new ActionHudWindow(appearance, Configuration, autoRotation);
        actionTimeline = new ActionTimelineWindow(appearance, TimelinePlayback, autoRotation, Configuration, jobOpeners);
        builtInVisuals = new XaiverBuiltInVisuals(Configuration);
        statusWindow.DrawBuiltInVisualSettings = builtInVisuals.DrawSettings;
        statusWindow.TeachingTiming = ReadTeachingTiming;
        statusWindow.ToggleTimeline = ToggleTimelineUi;
        statusWindow.ToggleBossModAi = bossModAiWindow.ToggleDisplay;
        statusWindow.OpenUpdateNotes = () => updateNotesWindow.IsOpen = true;
        floatingControl = new FloatingControlWindow(Configuration, autoRotation, appearance, StartRotation,
            OpenSettingsUi, () => SetFloating(false));
        floatingControl.IsOpen = Configuration.FloatingControlVisible;
        jobCombatOptionsWindow = new JobCombatOptionsWindow(Configuration, appearance, autoRotation);
        statusWindow.DrawBurstMedicineSettings = settingsWindow.DrawBurstMedicineSettings;
        statusWindow.DrawGcdQueueSettings = settingsWindow.DrawGcdQueueSettings;
        statusWindow.FollowCurrentBurstMedicineJob = settingsWindow.FollowCurrentBurstMedicineJob;
        jobCombatOptionsWindow.SetOpenBurstMedicineSettings(statusWindow.OpenBurstMedicineSettings);
        jobCombatOptionsWindow.IsOpen = Configuration.JobCombatOptionsVisible;
        statusWindow.ToggleJobCombatOptions = () => SetJobCombatOptionsVisible(!jobCombatOptionsWindow.IsOpen);
        settingsWindow.ChangeJobCombatOptionsVisible = SetJobCombatOptionsVisible;
        settingsWindow.JobCombatOptionsVisible = () => jobCombatOptionsWindow.IsOpen;
        settingsWindow.SetFloating = SetFloating;
        settingsWindow.FloatingVisible = () => floatingControl.IsOpen;
        settingsWindow.ChangeTrainingMode = SetTrainingMode;
        settingsWindow.OpenQueue = statusWindow.OpenQueue;
        statusWindow.DrawManualMacroQueue = DrawManualMacroQueue;
        statusWindow.DrawPluginOptions = settingsWindow.DrawPluginOptions;
        statusWindow.DrawAppearanceSettings = settingsWindow.DrawDisplay;
        statusWindow.ToggleHud = () => actionHud.Toggle();
        controlWindow.ToggleHud = () => actionHud.Toggle();
        controlWindow.OpenShortcuts = statusWindow.OpenShortcuts;
        settingsWindow.OpenJobs = statusWindow.OpenJobs;
        settingsWindow.ChangeHudVisible = visible => { if (visible) actionHud.Locate(); else actionHud.IsOpen = false; };
        settingsWindow.HudVisible = () => actionHud.IsOpen;
        settingsWindow.LocateHud = actionHud.Locate;
        settingsWindow.ChangeControlVisible = visible => controlWindow.IsOpen = visible;
        settingsWindow.ControlVisible = () => controlWindow.IsOpen;
        windowSystem.AddWindow(bossModAiWindow);
        windowSystem.AddWindow(actionHud);
        windowSystem.AddWindow(actionTimeline);
        windowSystem.AddWindow(floatingControl);
        windowSystem.AddWindow(jobCombatOptionsWindow);
        windowSystem.AddWindow(controlWindow);
        windowSystem.AddWindow(statusWindow);
        windowSystem.AddWindow(updateNotesWindow);

        var command = new CommandInfo(OnCommand)
        {
            HelpMessage = "開啟 XaiverRotation。/xaiver control：小型控制；/xaiver settings：插件設定；/xaiver jobs：職業選項；/xaiver manual：手動模式；/xaiver auto：自動模式；/xaiver toggle：快速啟停；/xaiver hud：技能顯示；/xaiver timeline：戰鬥時間軸；/xaiver hotkeys：快捷列巨集；/xaiver float：懸浮窗；/xaiver burst on/off/toggle：目前職業的120爆發；/xaiver card：占星向手動選擇的焦點隊友發一張攻擊卡。"
        };
        var registered = CommandManager.AddHandler(CommandName, command);
        commandRegistration.ObserveRegistration(registered, command.Handler);
        if (!registered)
            Log.Warning("無法註冊 /xaiver：請檢查是否載入了另一份 XaiverRotation。仍可從插件清單開啟介面。");

        PluginInterface.UiBuilder.Draw += DrawWindows;
        PluginInterface.UiBuilder.OpenMainUi += ToggleMainUi;
        PluginInterface.UiBuilder.OpenConfigUi += OpenSettingsUi;
        // Queue the signal for the same framework thread that owns executor state.
        dutyWipeHandler = _ => System.Threading.Interlocked.Exchange(ref dutyWipePending, 1);
        DutyState.DutyWiped += dutyWipeHandler;
        dutyCompletedHandler = _ => System.Threading.Interlocked.Exchange(ref dutyCompletedPending, 1);
        DutyState.DutyCompleted += dutyCompletedHandler;
        ClientState.TerritoryChanged += OnDrkContinuousTerritoryChanged;
        Framework.Update += OnFrameworkUpdate;

        if (Configuration.ManualMacroQueue && !manualMacroQueue.SetEnabled(true))
        {
            Configuration.ManualMacroQueue = false;
            Configuration.Save();
            manualMacroQueueUnavailable = true;
        }
        // Original visual renderers are owned by this single plugin; old external IPC
        // is deliberately not registered, preventing separate companion duplicate draws.
        Log.Information("XaiverRotation API 15 loaded.");
    }

    private void DrawManualMacroQueue()
    {
        XaiverManualMacroQueuePanel.Draw(Configuration.ManualMacroQueue, manualMacroQueueUnavailable, SetManualMacroQueue);
        bmrAnimationLock.Draw();
    }

    private void SetManualMacroQueue(bool enabled)
    {
        var changed = manualMacroQueue.SetEnabled(enabled);
        manualMacroQueueUnavailable = !changed;
        Configuration.ManualMacroQueue = enabled && changed;
        Configuration.Save();
    }

    public void Dispose()
    {
        builtInVisuals.Dispose();
        XaiverHighEndCalibrationObservation.Reset();
        XaiverPhaseEvidenceObservation.Stop(XaiverPhaseEvidenceCapture.StopReason.Scope);
        actionTimeline.StopActLive();
        manualMacroQueue.Dispose();
        Framework.Update -= OnFrameworkUpdate;
        bmrAnimationLock.Dispose();
        if (ReferenceEquals(activeBossModPosition, bossModPosition)) activeBossModPosition = null;
        if (ReferenceEquals(activeBossModAiWindow, bossModAiWindow)) activeBossModAiWindow = null;
        bossModPosition.Dispose();
        DutyState.DutyWiped -= dutyWipeHandler;
        DutyState.DutyCompleted -= dutyCompletedHandler;
        ClientState.TerritoryChanged -= OnDrkContinuousTerritoryChanged;
        systemStatus.Dispose();
        TimelineExecutor.Forget();
        autoRotation.Stop();
        TimelinePlayback.ResetForNewSession();
        PluginInterface.UiBuilder.Draw -= DrawWindows;
        PluginInterface.UiBuilder.OpenMainUi -= ToggleMainUi;
        PluginInterface.UiBuilder.OpenConfigUi -= OpenSettingsUi;
        if (commandRegistration.ReleaseIfOwned(CommandManager.Commands.TryGetValue(CommandName, out var current)
            ? current.Handler : null))
            CommandManager.RemoveHandler(CommandName);
        windowSystem.RemoveAllWindows();
        pendingUiFont?.Dispose();
        pendingCombatOptionsFont?.Dispose();
        combatOptionsFont.Dispose();
        uiFont.Dispose();

        Log.Information("XaiverRotation API 15 unloaded.");
    }

    private IFontHandle CreateUiFont(int percent, float localScale = 1f) =>
        PluginInterface.UiBuilder.FontAtlas.NewDelegateFontHandle(e => e.OnPreBuild(toolkit =>
        {
            var config = new SafeFontConfig
            {
                FontNo = 3, // Noto Sans CJK TC in Dalamud’s NotoSansCJK-Regular collection.
                SizePx = UiBuilder.DefaultFontSizePx * XaiverPresentationOptions.TextScale(percent) * localScale,
                GlyphRanges = ImGuiHelpers.CreateImGuiRangesFrom(UiZhTw.FontRanges()),
            };
            if (preferredUiFont is { } preferred)
            {
                try
                {
                    var primary = toolkit.AddFontFromFile(preferred.Path, config with { FontNo = preferred.Index });
                    if (!primary.IsNull)
                    {
                        // Load first so the installed face wins; let Noto fill missing glyphs only.
                        toolkit.AddDalamudAssetFont(DalamudAsset.NotoSansCjkRegular, config with { MergeFont = primary });
                        toolkit.Font = primary;
                        return;
                    }
                }
                catch (System.Exception ex)
                {
                    Log.Debug(ex, "Xaiver preferred font could not be loaded; using the Traditional Chinese fallback.");
                }
            }
            toolkit.Font = toolkit.AddDalamudAssetFont(DalamudAsset.NotoSansCjkRegular, config);
        }));

    private void RefreshUiFont()
    {
        var target = XaiverPresentationOptions.TextScalePercent(Configuration.UiTextScale);
        if (target != requestedTextScale)
        {
            var replacement = CreateUiFont(target);
            pendingUiFont?.Dispose();
            pendingUiFont = replacement;
            pendingCombatOptionsFont?.Dispose();
            pendingCombatOptionsFont = CreateUiFont(target, XaiverJobCombatWindowFit.FontScale);
            requestedTextScale = target;
        }
        // Continue drawing with the existing Traditional Chinese font until the atlas is ready.
        if (pendingUiFont is { Available: true } ready)
        {
            uiFont.Dispose();
            uiFont = ready;
            pendingUiFont = null;
        }
        if (pendingCombatOptionsFont is { Available: true } combatReady)
        {
            combatOptionsFont.Dispose();
            combatOptionsFont = combatReady;
            pendingCombatOptionsFont = null;
        }
    }

    private void DrawWindows()
    {
        if (!XaiverTeachingFrameTrace.Begin(System.Environment.TickCount64))
        {
            DrawWindowsCore();
            return;
        }

        try { DrawWindowsCore(); }
        finally { XaiverTeachingFrameTrace.End(); }
    }

    private bool? preTimelineHud, appliedTimelineHud;
    internal static XaiverTimelineCue? TimelineSkillForThisDraw { get; private set; }

    private static XaiverTimelineCue? ReadTimelineSkillForDraw()
    {
        if (!XaiverOverlayVisibilityCondition.InGame) return null;
        var job = ObjectTable.LocalPlayer?.ClassJob.RowId ?? 0;
        if (job == 0 || !TimelinePlayback.InProgress || TimelineExecutor.Active) return null;
        foreach (var cue in TimelinePlayback.Recent)
            if (cue.ActionId != 0 && cue.Job == job && TimelinePlayback.Elapsed - cue.At is >= 0 and <= 1800)
                return cue;
        return null;
    }

    private void ObserveTimelineHud()
    {
        var next = TimelinePlayback.HudOverride;
        if (next == appliedTimelineHud) return;
        if (next is bool visible)
        {
            preTimelineHud ??= jobCombatOptionsWindow.IsOpen;
            jobCombatOptionsWindow.IsOpen = visible;
        }
        else
        {
            if (preTimelineHud is bool original && jobCombatOptionsWindow.IsOpen == appliedTimelineHud)
                jobCombatOptionsWindow.IsOpen = original;
            preTimelineHud = null;
        }
        appliedTimelineHud = next;
    }

    private void DrawWindowsCore()
    {
        RestoreFloatingWindowsForJob();
        ObserveTimelineHud();
        TimelineSkillForThisDraw = ReadTimelineSkillForDraw();
        DrawTeachingHotbars();
        builtInVisuals.Draw();
        if (!builtInVisuals.OwnsTimeline && XaiverTimelineNoticeOverlay.ShouldDraw(Configuration,actionTimeline.IsOpen))
        {
            RefreshUiFont();
            using (uiFont.Push()) XaiverTimelineNoticeOverlay.Draw(Configuration,TimelinePlayback,actionTimeline.IsOpen);
        }
        if (ClientState.IsLoggedIn && !Condition[ConditionFlag.InCombat] && !ViewingCutscene && !Transitioning)
            updateNotesWindow.ShowUnread();
        if (!bossModAiWindow.IsOpen && !updateNotesWindow.IsOpen && !statusWindow.IsOpen && !controlWindow.IsOpen && !actionHud.IsOpen && !actionTimeline.IsOpen && !floatingControl.IsOpen && !jobCombatOptionsWindow.IsOpen)
            return;

        RefreshUiFont();
        jobCombatOptionsWindow.OverlayFont = uiFont;
        floatingControl.OverlayFont = combatOptionsFont;
        var look = settingsWindow.SelectedLook;
        if (appearance.Look != look)
            appearance.Look = look;

        appearance.Density = XaiverSurfaceStyle.Density(Configuration.DensityFor(look));
        var native = UsesNativeGlass;
        var metallic = look.IsMetallic;
        SetBackground(statusWindow);
        SetBackground(controlWindow);
        SetBackground(actionHud);
        SetBackground(actionTimeline);
        SetBackground(jobCombatOptionsWindow);
        SetBackground(bossModAiWindow);
        SetWindowFlag(controlWindow, ImGuiWindowFlags.NoMove | ImGuiWindowFlags.NoResize, Configuration.ControlLocked);
        SetWindowFlag(actionHud, ImGuiWindowFlags.NoMove | ImGuiWindowFlags.NoResize, Configuration.HudLocked);
        SetWindowFlag(actionHud, ImGuiWindowFlags.NoInputs, Configuration.HudClickThrough);
        SetWindowFlag(actionTimeline, ImGuiWindowFlags.NoMove | ImGuiWindowFlags.NoResize, Configuration.TimelineLocked);
        // The controller paints its own surface, including the opt-in theme-follow appearance.
        floatingControl.Flags |= ImGuiWindowFlags.NoBackground;
        var titleOpacity = native ? XaiverSurfaceStyle.ControlOpacity(appearance.Density, look.IsLight) : 1f;
        ImGui.PushStyleVar(ImGuiStyleVar.WindowRounding,
            (metallic ? look.RadiusMedium : native ? XaiverWindowSurface.NativeRadius : look.RadiusMedium) * appearance.Scale);
        ImGui.PushStyleVar(ImGuiStyleVar.FrameBorderSize, 1f);
        var style = ImGui.GetStyle();
        var spacing = XaiverPresentationOptions.Spacing(Configuration.UiSpacingScale, Configuration.UiCompactLayout);
        ImGui.PushStyleVar(ImGuiStyleVar.FramePadding, style.FramePadding * XaiverPresentationOptions.Scale(Configuration.UiControlScale));
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, style.WindowPadding * spacing);
        ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, style.ItemSpacing * spacing);
        if (metallic)
        {
            // Metal surfaces paint their own paired rim; omit the native frame edge.
            ImGui.PushStyleVar(ImGuiStyleVar.WindowBorderSize, 0f);
            ImGui.PushStyleVar(ImGuiStyleVar.FrameRounding, System.MathF.Min(10, look.RadiusMedium) * appearance.Scale);
            ImGui.PushStyleVar(ImGuiStyleVar.PopupRounding, System.MathF.Min(10, look.RadiusMedium) * appearance.Scale);
            ImGui.PushStyleVar(ImGuiStyleVar.PopupBorderSize, 1f);
        }
        var colorCount = 0;
        Push(ImGuiCol.Text, look.Label);
        Push(ImGuiCol.TextDisabled, look.SecondaryInk);
        Push(ImGuiCol.WindowBg, look.Background.WithAlpha(1f));
        Push(ImGuiCol.PopupBg, look.Background.WithAlpha(1f));
        Push(ImGuiCol.TitleBg, look.Background.WithAlpha(titleOpacity));
        Push(ImGuiCol.TitleBgCollapsed, look.Background.WithAlpha(titleOpacity));
        Push(ImGuiCol.TitleBgActive, look.SecondaryBackground.WithAlpha(titleOpacity));
        Push(ImGuiCol.FrameBg, look.SecondaryBackground.WithAlpha(1f));
        Push(ImGuiCol.FrameBgHovered, look.TertiaryBackground.WithAlpha(1f));
        Push(ImGuiCol.FrameBgActive, look.TertiaryBackground.WithAlpha(1f));
        Push(ImGuiCol.Button, look.SecondaryBackground.WithAlpha(1f));
        Push(ImGuiCol.ButtonHovered, look.TertiaryBackground.WithAlpha(1f));
        Push(ImGuiCol.ButtonActive, look.TertiaryBackground.WithAlpha(1f));
        Push(ImGuiCol.Header, look.Fill);
        Push(ImGuiCol.HeaderHovered, look.TertiaryBackground.WithAlpha(1f));
        Push(ImGuiCol.HeaderActive, metallic ? XaiverSurfaceStyle.Composite(look.Accent, look.SecondaryBackground, look.Fill.A) : look.TertiaryBackground.WithAlpha(1f));
        Push(ImGuiCol.Border, look.Separator);
        Push(ImGuiCol.Separator, look.Separator);
        Push(ImGuiCol.Tab, look.SecondaryBackground.WithAlpha(1f));
        Push(ImGuiCol.TabHovered, metallic ? XaiverSurfaceStyle.Composite(look.Accent, look.SecondaryBackground, look.Fill.A) : XaiverColor.Lerp(look.Background, look.Accent, 0.22f).WithAlpha(1f));
        Push(ImGuiCol.TabActive, metallic ? XaiverSurfaceStyle.Composite(look.Accent, look.SecondaryBackground, look.Fill.A) : XaiverColor.Lerp(look.Background, look.Accent, 0.32f).WithAlpha(1f));
        if (metallic) Push(ImGuiCol.PlotHistogram, look.Accent);
        Push(ImGuiCol.TextSelectedBg, look.Accent.WithAlpha(0.28f));
        Push(ImGuiCol.CheckMark, look.Accent);
        Push(ImGuiCol.SliderGrab, look.Accent);
        Push(ImGuiCol.SliderGrabActive, look.Accent);
        try
        {
            using (uiFont.Push())
                windowSystem.Draw();
        }
        finally
        {
            ImGui.PopStyleColor(colorCount);
            if (metallic) ImGui.PopStyleVar(4);
            ImGui.PopStyleVar(5);
        }

        void Push(ImGuiCol slot, XaiverColor color)
        {
            ImGui.PushStyleColor(slot, color.ToAbgr());
            colorCount++;
        }

        void SetBackground(Window window)
        {
            if (Configuration.UseGlassBackground || native || metallic)
                window.Flags |= ImGuiWindowFlags.NoBackground;
            else
                window.Flags &= ~ImGuiWindowFlags.NoBackground;
        }
    }

    private static void SetWindowFlag(Window window, ImGuiWindowFlags flags, bool enabled)
    {
        if (enabled) window.Flags |= flags;
        else window.Flags &= ~flags;
    }

    private void OnFrameworkUpdate(IFramework framework)
    {
        var now = System.Environment.TickCount64;
        bossModObservationAllowed = false;
        bmrAnimationLock.Tick(now, ClientState.IsLoggedIn && !ClientState.IsPvP && !Transitioning &&
            !ViewingCutscene && !IsTraining && !Condition[ConditionFlag.Unconscious] &&
            ObjectTable.LocalPlayer is { CurrentHp: > 0 });
        if (Configuration.TeachingHotbarEnabled) TeachingSuggestion.BeginFrame();
        try
        {
            UpdateRuntime(now);
            reaperPreparation.TryPrepare(RotationControlsVisible || actionTimeline.IsOpen || jobCombatOptionsWindow.IsOpen, now);
        }
        finally
        {
            UpdatePositionalDisplayFallback(now);
            UpdateTeachingPreview(now);
            UpdateBossModPosition(now);
            builtInVisuals.Update(now); // optional read-only visuals after gameplay/timeline update
        }
    }

    private readonly XaiverEmergencyInvulnerability emergencyInvulnerability = new();
    private bool emergencyInvulnerabilityErrorLogged;
    private bool standaloneStanceErrorLogged;
    private bool standaloneMonkPreparationErrorLogged;

    // Native zone change invalidates duty consent even if the next framework
    // sample happens to show the same territory again. No work on callback thread.
    private void OnDrkContinuousTerritoryChanged(uint territory)=>drkTerritoryChanges.Enqueue(territory);
    private void OnDrkContinuousTerritoryChanged(ushort territory)=>drkTerritoryChanges.Enqueue(territory);

    private void UpdateRuntime(long now)
    {
        ManualPositionalHint.Clear();
        var controlsVisible = RotationControlsVisible || actionTimeline.IsOpen;
        var dutyDone = System.Threading.Interlocked.Exchange(ref dutyCompletedPending, 0) != 0;
        var wiped = System.Threading.Interlocked.Exchange(ref dutyWipePending, 0) != 0;
        while(drkTerritoryChanges.TryDequeue(out var territory))
            TimelinePlayback.OnDrkTerritoryChanged(territory);
        // Native UI events request a mode change; process it only on the normal framework path.
        var dtrModeCycle = System.Threading.Interlocked.Exchange(ref dtrModeCyclePending, 0) != 0;
        var pvp = ClientState.IsPvP;
        try { XaiverHighEndCalibrationObservation.Observe(now, wiped || dutyDone); }
        catch (System.Exception) { XaiverHighEndCalibrationObservation.Reset(); }
        try { encounterObservation.Observe(now, wiped || dutyDone); }
        catch (System.Exception) { encounterObservation.Reset(); }
        UpdateSystemIndicator(pvp);
        var actor = ObjectTable.LocalPlayer;
        void FrameGate(string gate, bool timelineOwns = false) => XaiverLiveDiagnostics.RuntimeGate(
            new(actor?.ClassJob.RowId ?? 0, autoRotation.SelectedMode, IsTraining,
                Condition[ConditionFlag.InCombat], RotationControlsVisible, TimelineExecutor.Active, timelineOwns, gate), now);
        try { XaiverMitigationObservation.Observe(now, wiped || dutyDone); }
        catch (System.Exception) { XaiverMitigationObservation.Reset(); }
        // Invalidate ACT evidence on the same framework tick that consumes a duty reset.
        var actLocalEntity = !wiped && !dutyDone && ClientState.IsLoggedIn && !Transitioning &&
            !Condition[ConditionFlag.Unconscious] && actor is { CurrentHp: > 0 } ? actor.EntityId : 0u;
        actionTimeline.TickActLive(now, actLocalEntity, ClientState.TerritoryType);
        try { XaiverPhaseEvidenceObservation.Observe(now, wiped || dutyDone, actionTimeline.ActSnapshot()); }
        catch (System.Exception) { XaiverPhaseEvidenceObservation.Stop(XaiverPhaseEvidenceCapture.StopReason.Exception); }
        // Observe a real combat entry even if the user switched the rotation off just after sending.
        autoRotation.ObserveSelectedPullContext(actor?.GameObjectId ?? 0, ClientState.TerritoryType,
            Condition[ConditionFlag.InCombat]);
        reaperPreparation.Observe(actor, !dutyDone && (controlsVisible || jobCombatOptionsWindow.IsOpen),
            wiped, now);
        var isLocalPlayerDead = actor is { CurrentHp: 0 } || Condition[ConditionFlag.Unconscious];
        // The continuous DRK lease is a separate, explicit session permission.
        // No change to offensive rotation modes, settings or target selection.
        var inCombatNow=Condition[ConditionFlag.InCombat];
        var drkIntermission=TimelinePlayback.MayObserveUcobCutscene && (!inCombatNow || ViewingCutscene);
        var drkScope=TimelinePlayback.HasDrkAuthorization
            ? XaiverDrkContinuousNative.Read((controlsVisible||TimelinePlayback.IsDrkPendingLoad)&&!dutyDone,drkIntermission||wiped||isLocalPlayerDead) : null;
        if (!wiped && !dutyDone && TimelinePlayback.IsDrkPendingLoad)
            TimelinePlayback.ObserveDrkLoad(XaiverDrkContinuousNative.ReadLoadContext(),drkScope,
                inCombatNow,!isLocalPlayerDead&&actor is {CurrentHp:>0},autoRotation.IsEnabled&&controlsVisible,now);
        if(!wiped)
            TimelinePlayback.ObserveDrkContinuous(drkScope,inCombatNow,!isLocalPlayerDead&&actor is {CurrentHp:>0},
                autoRotation.IsEnabled,drkIntermission,now);

        var stop = XaiverSystemOptions.StopReason(Transitioning, ViewingCutscene, dutyDone,
            isLocalPlayerDead,
            Configuration.StopRotationOnDutyCompleted, Configuration.StopRotationOnDeath);
        // A wipe takes priority over individual death and may rearm only the already-authorized opener.
        if (wiped && !pvp)
        {
            var retry = Configuration.RetryOpenerAfterWipe && controlsVisible && !dutyDone &&
                        !Transitioning && !ViewingCutscene
                ? TimelineExecutor.CaptureWipeRetry(TimelinePlayback, autoRotation.IsEnabled, autoRotation.AutomaticTargeting, autoRotation.AreaMode, now)
                : null;
            var retainDrk=TimelinePlayback.ConfirmDrkContinuousWipe(drkScope,now);
            autoRotation.OnDutyWipe(preserveDrkContinuousSession:retainDrk);
            Timeline.ObserveCombat(0, 0, false, 0);
            TimelineExecutor.Reset();
            if (!retainDrk)
            {
                if (TimelinePlayback.IsAutoFollowEnabled && !dutyDone && !Transitioning && !ViewingCutscene)
                    TimelinePlayback.OnDutyWipe(allowAutoHintRetry: true, allowScopedMitigationRetry: !IsTraining);
                else
                    TimelinePlayback.Stop("團滅：已停止規劃並清除本場覆寫。");
            }
            XaiverTimelineObservation.ResetCastSamples();
            if (retry is { } next) TimelineExecutor.QueueWipeRetry(next, now);
            FrameGate("團滅重置；本幀不執行循環");
            return;
        }
        if (stop != XaiverSystemStop.None)
        {
            var reason = stop switch
            {
                XaiverSystemStop.Transition => "區域切換，已停止自動循環。",
                XaiverSystemStop.Cutscene => "正在播放過場，已停止自動循環。",
                XaiverSystemStop.DutyCompleted => "副本已完成，已停止自動循環。",
                _ => "角色倒下，已停止自動循環；復活後請手動啟動。",
            };
            if (stop == XaiverSystemStop.Death)
            {
                // Read-only timeline observation continues while the player is down.
                try { XaiverTimelineObservation.Update(TimelinePlayback, now, isPlayerDead: isLocalPlayerDead); }
                catch (System.Exception ex)
                {
                    TimelinePlayback.Stop("時間軸觀察發生錯誤，已停止規劃。");
                    XaiverTimelineObservation.ResetCastSamples();
                    Log.Error(ex, "Xaiver timeline observation stopped.");
                }
                // Stop regular recovery but retain a short-lived authorization for a later native wipe.
                // A confirmed wipe already queued while dead waits for a living frame.
                if (autoRotation.IsEnabled || TimelineExecutor.Active)
                    autoRotation.Stop(reason, preserveConfirmedWipeCandidate: Configuration.RetryOpenerAfterWipe,
                        preserveTimelinePlayback: true,preserveDrkContinuousSession:TimelinePlayback.DrkContinuousMayAwaitWipe);
            }
            else if (stop == XaiverSystemStop.Cutscene && !Transitioning && !dutyDone &&
                isLocalPlayerDead && TimelinePlayback.DrkContinuousMayAwaitWipe)
            {
                // Native full-wipe notification can follow the death/fade frame.
                // No live queue exists; preserve only the pending session lease.
                if(autoRotation.IsEnabled||TimelineExecutor.Active||TimelineExecutor.RetryPending)
                    autoRotation.Stop(reason,preserveTimelinePlayback:true,preserveDrkContinuousSession:true);
                else TimelineExecutor.Forget();
            }
            else if (stop == XaiverSystemStop.Cutscene && !Transitioning && !dutyDone &&
                (TimelinePlayback.MayObserveUcobCutscene || TimelinePlayback.MayObserveTeaCutscene ||
                 TimelinePlayback.MayObserveFruCutscene || TimelinePlayback.MayObserveDsrCutscene))
            {
                // The raid observation is read-only; the generic skill sender is still stopped.
                try { XaiverTimelineObservation.Update(TimelinePlayback, now, isPlayerDead: isLocalPlayerDead,
                    ucobCutscene: true); }
                catch (System.Exception ex)
                {
                    TimelinePlayback.Stop("絕本過場觀察失敗，已停止規劃。");
                    XaiverTimelineObservation.ResetCastSamples();
                    Log.Error(ex, "UCoB cutscene observation stopped.");
                }
                // The ordinary controller never runs on this cutscene frame.
                // An already enabled and explicitly authorized same-pull DRK
                // controller may retain its mode; all other cases stop as before.
                if (TimelinePlayback.MayObserveUcobCutscene && !isLocalPlayerDead &&
                    actor is { CurrentHp: > 0 } && !TimelineExecutor.Active && !TimelineExecutor.RetryPending &&
                    autoRotation.SuspendDrkIntermission(drkScope,true,RotationControlsVisible))
                    reason = "已確認同場絕巴哈過場；暫停送出並保留原循環模式";
                else if (TimelinePlayback.MayObserveUcobCutscene &&
                    autoRotation.ObserveUcobOrdinaryIntermission(actor,!isLocalPlayerDead,RotationControlsVisible,
                        inCombatNow,true,dutyDone,wiped,now)==XaiverUcobRotationHoldDecision.Wait)
                    reason="絕巴哈雙子退場已確認；暫停普通循環並保留原模式。";
                else if (autoRotation.IsEnabled || TimelineExecutor.Active || TimelineExecutor.RetryPending)
                    autoRotation.Stop(reason, preserveTimelinePlayback: true,
                        preserveDrkContinuousSession:TimelinePlayback.DrkContinuousStage==XaiverDrkContinuousStage.Intermission);
                else TimelineExecutor.Forget();
            }
            else
            {
                // An explicit, still inert load intent may survive entry into its
                // designated duty. Native scope verification above rejects other destinations.
                var retainPending=TimelinePlayback.IsDrkPendingLoad && !dutyDone &&
                    (stop==XaiverSystemStop.Transition || stop==XaiverSystemStop.Cutscene &&
                        XaiverDrkContinuousNative.ReadLoadContext().InDuty);
                if(!retainPending)TimelinePlayback.Stop(reason);
                XaiverTimelineObservation.ResetCastSamples();
                if (autoRotation.IsEnabled || TimelineExecutor.RetryPending || TimelineExecutor.Active)
                    autoRotation.Stop(reason,preserveDrkContinuousSession:retainPending);
                else TimelineExecutor.Forget();
            }
            FrameGate(reason);
            return;
        }
        if (dtrModeCycle && !pvp && !dutyDone && Configuration.ShowStatusOnServerBar && ClientState.IsLoggedIn)
        {
            var next = XaiverFloatingControlState.NextMode(autoRotation.SelectedMode);
            if (next == XaiverFloatingMode.Off)
                autoRotation.Stop();
            else
                StartRotation(automatic: next == XaiverFloatingMode.Auto);
            UpdateSystemIndicator(pvp);
        }

        if (ClientState.IsLoggedIn && !ClientState.IsPvP && ObjectTable.LocalPlayer is { } timelineActor)
            Timeline.ObserveCombat(timelineActor.GameObjectId, ClientState.TerritoryType,
                Condition[ConditionFlag.InCombat], System.Environment.TickCount64);
        else
            Timeline.ObserveCombat(0, 0, false, 0);
        try
        {
            XaiverTimelineObservation.Update(TimelinePlayback, now, isPlayerDead: isLocalPlayerDead);
            if (TimelineExecutor.RetryPending)
            {
                if (Configuration.RetryOpenerAfterWipe)
                    TimelineExecutor.ObserveWipeRetry(TimelinePlayback, autoRotation, now, controlsVisible);
                else TimelineExecutor.Forget();
            }
        }
        catch (System.Exception ex)
        {
            TimelineExecutor.Forget();
            TimelinePlayback.Stop("時間軸觀察發生錯誤，已停止規劃；原循環不受影響。");
            Log.Error(ex, "Xaiver timeline observation stopped.");
        }
        // While awaiting the fresh target after the cutscene, preserve only
        // the existing independently authorized emergency-invulnerability path.
        // Never enter ordinary, selected-pull or timeline submission here.
        var drkIntermissionRotation=autoRotation.ObserveDrkIntermission(drkScope,actor,
            !isLocalPlayerDead&&actor is {CurrentHp:>0},RotationControlsVisible&&!dutyDone&&!wiped,inCombatNow);
        if (drkIntermissionRotation == XaiverDrkIntermissionRotationDecision.Stop)
        {
            autoRotation.Stop("過場後原戰鬥授權或控制狀態不再成立，已安全停止。");
            FrameGate("過場後原戰鬥授權失效");
            return;
        }
        var ordinaryUcobRotation=autoRotation.ObserveUcobOrdinaryIntermission(actor,
            !isLocalPlayerDead&&actor is {CurrentHp:>0},RotationControlsVisible,inCombatNow,false,dutyDone,wiped,now);
        if(ordinaryUcobRotation==XaiverUcobRotationHoldDecision.Stop)
        {
            autoRotation.Stop("絕巴哈過場後原戰鬥授權或控制狀態不再成立，已安全停止。");
            FrameGate("普通循環過場後原戰鬥授權失效");
            return;
        }
        bossModObservationAllowed = !dutyDone && !wiped;
        var scopedPanelOpen = actionTimeline.IsOpen;
        if (TimelinePlayback.IsUcobPldStAutoMitigation && (IsTraining || !scopedPanelOpen))
            TimelinePlayback.Stop("練習中或時間軸面板已關閉：這場已停止減傷。");
        // Explicit emergency opt-in owns the first legal action, independently of rotation and timeline.
        if (!pvp && !dutyDone && !wiped && !isLocalPlayerDead && actor is { CurrentHp: > 0 } &&
            XaiverEmergencyInvulnerabilityPolicy.Enabled(actor.ClassJob.RowId, Configuration.AutoEmergencyInvulnerabilityJobs) &&
            XaiverEmergencyInvulnerabilityPolicy.AtThreshold(actor.CurrentHp, actor.MaxHp))
        {
            try
            {
                using var decision = XaiverLiveDiagnostics.Begin(actor.ClassJob.RowId, actor);
                if (emergencyInvulnerability.TryUse(actor, now, Configuration))
                {
                    FrameGate("緊急無敵已送出，避免同幀重複送出");
                    return;
                }
            }
            catch (System.Exception ex)
            {
                if (!emergencyInvulnerabilityErrorLogged)
                    Log.Warning(ex, "Xaiver emergency invulnerability failed native verification.");
                emergencyInvulnerabilityErrorLogged = true;
                FrameGate("緊急無敵資料異常，本幀保留原生提交安全");
                return; // Do not run another sender if submission may already have occurred.
            }
        }
        if(ordinaryUcobRotation==XaiverUcobRotationHoldDecision.Wait)
        {
            FrameGate("絕巴哈雙子退場後等待黃金巴哈姆特實際讀條及有效選取；不開怪、不補放");
            return;
        }
        if (drkIntermissionRotation == XaiverDrkIntermissionRotationDecision.Wait)
        {
            FrameGate("已確認過場後等待有效交戰目標；不開怪、不補放");
            return;
        }
        if (limitedJobPilot.IsArmed)
        {
            if (autoRotation.IsEnabled || TimelinePlayback.IsArmed || TimelineExecutor.Active ||
                !RotationControlsVisible || dutyDone || wiped)
                limitedJobPilot.Stop();
            else
            {
                try { limitedJobPilot.Update(now); }
                catch (System.Exception ex)
                {
                    limitedJobPilot.Stop();
                    Log.Warning(ex, "限制職測試停止：無法驗證現行客戶端資料。");
                }
                // Never run another sender in a frame in which the pilot may have submitted.
                return;
            }
        }
        if (!autoRotation.IsEnabled)
        {
            FrameGate("循環模式未啟用；獨立減傷或備戰仍可能作用");
            if (TimelinePlayback.IsUcobPldStAutoMitigation && scopedPanelOpen && !IsTraining)
            {
                // Separately authorized defense only; never turn on the rotation,
                // choose a target, reopen a window, or invoke the offensive sender.
                try
                {
                    if (TimelineExecutor.TryLiveSkill(TimelinePlayback, now))
                        return; // A live mitigation has submitted; stance must wait for the next frame.
                }
                catch (System.Exception ex)
                {
                    TimelinePlayback.Stop("騎士 ST 減傷送出異常，已停止。");
                    Log.Error(ex, "Scoped timeline mitigation stopped.");
                    return;
                }
            }
            else if(!TimelinePlayback.DrkContinuousMayWaitRotation)
                TimelinePlayback.CancelLiveSkills("循環已關閉，清除未送出的技能。");
            if (!pvp && !dutyDone && !wiped && !Transitioning && !ViewingCutscene && ClientState.IsLoggedIn &&
                !isLocalPlayerDead && actor is { CurrentHp: > 0 } &&
                !IsTraining && XaiverTankStancePolicy.For(actor.ClassJob.RowId) is not null)
            {
                try
                {
                    autoRotation.ObserveTankStance(actor);
                    if (XaiverTankStancePolicy.Enabled(actor.ClassJob.RowId, Configuration.AutoTankStanceJobs))
                    {
                        using var decision = XaiverLiveDiagnostics.Begin(actor.ClassJob.RowId, actor);
                        if (autoRotation.TryStandaloneStance(actor, now))
                            return; // A separate self-only action may have submitted this frame.
                    }
                }
                catch (System.Exception ex)
                {
                    if (!standaloneStanceErrorLogged)
                        Log.Warning(ex, "Xaiver standalone tank stance could not verify its native action.");
                    standaloneStanceErrorLogged = true;
                    return; // Do not add a second sender after a possible native submission.
                }
            }
            if (!pvp && !dutyDone && !wiped && !Transitioning && !ViewingCutscene && ClientState.IsLoggedIn &&
                !isLocalPlayerDead && actor is { CurrentHp: > 0 } && !IsTraining &&
                actor.ClassJob.RowId == XaiverMonkFormShift.JobRow && RotationEnabledFor(actor.ClassJob.RowId))
            {
                try
                {
                    using var decision = XaiverLiveDiagnostics.Begin(actor.ClassJob.RowId, actor);
                    if (autoRotation.TryStandaloneMonkPreparation(actor, now))
                        return; // Self-only preparation owns this frame, not an offensive rotation.
                }
                catch (System.Exception ex)
                {
                    if (!standaloneMonkPreparationErrorLogged)
                        Log.Warning(ex, "Xaiver standalone Monk preparation failed native verification.");
                    standaloneMonkPreparationErrorLogged = true;
                    return;
                }
            }
            if (!pvp && !dutyDone && !Transitioning && !ViewingCutscene && ClientState.IsLoggedIn &&
                !Condition[ConditionFlag.Unconscious] && actor is { CurrentHp: > 0 } &&
                TargetManager.Target is global::Dalamud.Game.ClientState.Objects.Types.IBattleNpc target &&
                ((jobCombatOptionsWindow.IsOpen && WantsPositionalForecast(actor.ClassJob.RowId)) ||
                 MeleeQuickOptions(actor.ClassJob.RowId).Has(XaiverMeleeQuickOption.BossModPosition)))
            {
                try
                {
                    var nextPositional = actor.ClassJob.RowId == 22
                        ? XaiverManualPositionalPreview.ReadDragoonDisplay(actor, target, HasEffectivePositionalAreaRoute(actor, target))
                        : XaiverManualPositionalPreview.Read(actor, target);
                    ManualPositionalHint.Observe(actor.ClassJob.RowId, target.GameObjectId, nextPositional, now);
                }
                catch (System.Exception ex)
                {
                    if (!manualPreviewErrorLogged)
                        Log.Debug(ex, "Xaiver manual positional preview failed to read live job data.");
                    manualPreviewErrorLogged = true;
                }
            }
            if (TimelineExecutor.Active) TimelinePlayback.Stop("自動循環已關閉，起手已停止。");
            if (!TimelineExecutor.RetryPending) TimelineExecutor.Reset();
            return;
        }
        if (!RotationControlsVisible &&
            !(actionTimeline.IsOpen && TimelinePlayback.IsArmed && TimelinePlayback.Plan?.ExecutesOpener == true) && !(IsTraining && actionHud.IsOpen))
        {
            FrameGate("所有主要控制窗已關閉；執行既有安全停止");
            autoRotation.Stop("所有 Xaiver 控制視窗都已關閉，自動循環已停止。");
            if (TimelineExecutor.Active) TimelinePlayback.Stop("控制視窗已關閉，自動起手已停止。");
            TimelineExecutor.Reset();
            return;
        }
        if (autoRotation.ObservePostCombatStop(now, Configuration.StopAfterCombat,
                Configuration.PostCombatStopDelaySeconds))
        {
            FrameGate("已達離戰停止設定");
            return;
        }
        TrainingHint.BeginFrame();
        NextAction.BeginFrame();
        if (Configuration.StandaloneGazePreview && autoRotation.SelectedMode == XaiverFloatingMode.Auto &&
            !IsTraining && !TimelineExecutor.Active && bossModPosition.ProviderAbsentConfirmed &&
            !PluginInterface.InstalledPlugins.Any(p => p.IsLoaded && p.InternalName == "RotationSolverReborn") &&
            standaloneGaze.Tick(now))
        {
            FrameGate("原生已確認凝視窗口；本幀暫緩出招");
            return; // no new Xaiver timeline or rotation submissions during this active native cast window
        }
        bool suppress;
        try
        {
            var ownsOpening = TimelineExecutor.Active && TimelinePlayback.InProgress;
            if (ownsOpening && ObjectTable.LocalPlayer is { } openerActor)
                Timeline.TryClaimOpener(openerActor.GameObjectId, ClientState.TerritoryType, now);
            suppress = TimelineExecutor.Tick(TimelinePlayback, now);
            if (!suppress && !TimelineExecutor.Active)
                suppress = TimelineExecutor.TryLiveSkill(TimelinePlayback, now);
        }
        catch (System.Exception ex)
        {
            TimelineExecutor.Forget();
            TimelinePlayback.Stop("自動起手發生錯誤，已停止；原循環將於下一幀繼續。");
            ClearActionHints();
            Log.Error(ex, "Xaiver timeline execution stopped; regular PvE rotation remains enabled.");
            FrameGate("時間軸提交異常；本幀不重複送出");
            // An exception may have occurred after a timeline submission. Never run
            // the other sender in that same frame.
            return;
        }

        try
        {
            FrameGate(suppress ? "時間軸本幀擁有提交權" : "交給原共通循環入口", suppress);
            autoRotation.Update(suppress);
        }
        catch (System.Exception ex)
        {
            TimelineExecutor.Reset();
            autoRotation.Stop("循環執行中發生錯誤，已停止。可在 /xllog 查看詳細原因。");
            Log.Error(ex, "Xaiver automatic rotation stopped.");
        }
    }

    private bool HasEffectivePositionalAreaRoute(
        global::Dalamud.Game.ClientState.Objects.SubKinds.IPlayerCharacter actor,
        global::Dalamud.Game.ClientState.Objects.Types.IBattleNpc target)
    {
        if (!autoRotation.AreaMode) return false;
        using var aoe = XaiverOffensiveAoeGuard.Begin(actor, target);
        return XaiverOffensiveAoeGuard.AreaRoute(actor.ClassJob.RowId, actor.Level);
    }

    private void UpdatePositionalDisplayFallback(long now)
    {
        DisplayPositionalFallback.Clear();
        if (!bossModObservationAllowed || !autoRotation.IsEnabled || !autoRotation.IsRunning ||
            autoRotation.WaitingForTarget || TimelineExecutor.Active || ClientState.IsPvP ||
            !Condition[ConditionFlag.InCombat] || ObjectTable.LocalPlayer is not { CurrentHp: > 0 } actor ||
            !WantsPositionalForecast(actor.ClassJob.RowId) ||
            !jobCombatOptionsWindow.IsOpen)
            return;
        var job = actor.ClassJob.RowId;
        var targetId = autoRotation.SelectedEncounterTarget;
        if (job != autoRotation.ActiveJob || targetId == 0 ||
            (job != 22 && (PositionalHint.Read(job, targetId, now) is not null ||
                PositionalHint.HasVerifiedDecision(job, targetId, now))) ||
            ObjectTable.SearchById(targetId) is not global::Dalamud.Game.ClientState.Objects.Types.IBattleNpc target)
            return;
        try
        {
            var area = HasEffectivePositionalAreaRoute(actor, target);
            var skill = job == 22
                ? XaiverManualPositionalPreview.ReadDragoonDisplay(actor, target, area)
                : XaiverManualPositionalPreview.Read(actor, target);
            if (job != 22 && skill != "Trick Attack" && area) return;
            DisplayPositionalFallback.Observe(job, targetId, skill, now);
        }
        catch (System.Exception ex)
        {
            if (!manualPreviewErrorLogged) Log.Debug(ex, "Xaiver positional display could not read the current job.");
            manualPreviewErrorLogged = true;
        }
    }

    private void UpdateBossModPosition(long now)
    {
        string? goal = null;
        ulong goalTarget = 0;
        var position = default(System.Numerics.Vector3);
        var idle = !Condition[ConditionFlag.InCombat] ? "尚未進入戰鬥" :
            TimelineExecutor.Active ? "起手時間軸執行中，不接管移動" : "沒有可用的敵方目標";
        if (ObjectTable.LocalPlayer is not { } currentPlayer || !MayActivateBossModMovement(currentPlayer))
        {
            bossModPosition.Disable();
            return;
        }
        var selectedJob = currentPlayer.ClassJob.RowId;
        if (Configuration.SelectedAiMovement(selectedJob) == XaiverAiMovementMode.Full)
        {
            var allowed = bossModObservationAllowed && !TimelineExecutor.Active &&
                Condition[ConditionFlag.InCombat] &&
                TargetManager.Target is global::Dalamud.Game.ClientState.Objects.Types.IBattleNpc fullTarget &&
                XaiverPveTarget.IsAttackable(fullTarget) &&
                !XaiverManualPositionalPreview.HasActiveNinjaMudraOrTenChiJin(currentPlayer);
            bossModPosition.UpdateFullMovement(selectedJob, allowed, now);
            return; // Do not start the legacy provider or offer a separate XR positional.
        }
        if (!bossModPosition.StopFullMovement()) return;
        if (!MeleeQuickOptions(currentPlayer.ClassJob.RowId).Has(XaiverMeleeQuickOption.BossModPosition))
        {
            bossModPosition.Disable();
            return;
        }

        if (bossModObservationAllowed && !TimelineExecutor.Active)
            bossModPosition.EnsureAutoMovement(now);

        try
        {
            if (bossModObservationAllowed && !TimelineExecutor.Active && !ClientState.IsPvP && !IsTraining &&
                ClientState.IsLoggedIn && !ViewingCutscene && !Transitioning &&
                Condition[ConditionFlag.InCombat] && !Condition[ConditionFlag.Unconscious] &&
                ObjectTable.LocalPlayer is { CurrentHp: > 0 } actor &&
                TargetManager.Target is global::Dalamud.Game.ClientState.Objects.Types.IBattleNpc target &&
                XaiverManualPositionalPreview.IsMelee(actor.ClassJob.RowId) &&
                MeleeQuickOptions(actor.ClassJob.RowId).Has(XaiverMeleeQuickOption.BossModPosition) &&
                XaiverPveTarget.IsAttackable(target))
            {
                // This native status is observable even when animation lock prevents the
                // melee planner from replacing its previous verified positional decision.
                if (XaiverManualPositionalPreview.HasActiveNinjaMudraOrTenChiJin(actor))
                {
                    bossModPosition.Offer(null, 0, default, now, "忍術或天地人進行中，暫停身位移動");
                    return;
                }

                var job = actor.ClassJob.RowId;
                var targetId = target.GameObjectId;
                var sameTarget = !autoRotation.IsEnabled || autoRotation.IsRunning &&
                    !autoRotation.WaitingForTarget && autoRotation.ActiveJob == job &&
                    autoRotation.SelectedEncounterTarget == targetId;
                var hint = (autoRotation.IsEnabled ? PositionalHint : ManualPositionalHint).Read(job, targetId, now);
                var verified = !autoRotation.IsEnabled || PositionalHint.HasVerifiedDecision(job, targetId, now);
                var need = verified ? hint?.Required ?? XaiverPositionalNeed.None : XaiverPositionalNeed.None;
                // Other jobs confirm their native positional for hand play.
                // Dragoon uses a shared route reader for both automatic and hand play below.
                if (!autoRotation.IsEnabled && job != 22)
                    need = XaiverPositional.ForAction(job is (20 or 34)
                        ? XaiverVerifiedMonkSamuraiPositionals.Read(actor, target)
                        : XaiverVerifiedOtherMeleePositionals.Read(actor, target));
                // If the live controller hasn't proposed a weapon skill yet, an exact native
                // job decision can offer movement earlier. The display-only heuristic is never used.
                if (sameTarget && autoRotation.IsEnabled && !verified &&
                    positionalPreview.Job == job && positionalPreview.MatchesTarget(targetId, true) &&
                    PositionalGcdSuggestion.Read(now) is { } observed &&
                    now - observed.Tick <= XaiverHotbarTeachingPolicy.HintAgeMilliseconds &&
                    AllowsSkill(observed.Row))
                    need = XaiverPositional.ForAction(observed.Name);

                // An exact native positional takes precedence, including an already
                // started single-target route. Across neutral links, use the same
                // target-scoped route preview shown to the user, without casting it.
                if (sameTarget && job == 22)
                {
                    var comboSkill = XaiverManualPositionalPreview.ReadVerifiedDragoonPositional(actor, target, out var comboRow, forPosition: true);
                    if (comboRow != 0 && AllowsSkill(XaiverPositionalForecast.DragoonPositionalParentRow(comboRow), comboRow))
                        need = XaiverPositional.ForAction(comboSkill);
                    else
                    {
                        var areaRoute = HasEffectivePositionalAreaRoute(actor, target);
                        var upcoming = comboRow == 0 && !areaRoute
                            ? XaiverManualPositionalPreview.ReadDragoonDisplay(actor, target, areaRoute)
                            : null;
                        var anticipatedRow = XaiverPositionalForecast.DragoonPositionalRow(upcoming);
                        need = XaiverPositionalForecast.DragoonMovementApproach(upcoming, sameTarget, areaRoute,
                            anticipatedRow != 0 && AllowsSkill(XaiverPositionalForecast.DragoonPositionalParentRow(anticipatedRow), anticipatedRow));
                    }
                }

                // For NIN and VPR, wait for an exact native row rather than moving on a forecast.
                // Only the rear NIN/VPR buttons on an engaged dummy are recovered; verified planner choices still win.
                if (sameTarget && job is (30 or 41) && target.NameId == 541 && autoRotation.IsEnabled && !verified &&
                    need == XaiverPositionalNeed.None && !HasEffectivePositionalAreaRoute(actor, target))
                {
                    var rearRow = XaiverManualPositionalPreview.ReadVerifiedDummyRearRow(actor, target);
                    if (rearRow != 0 && AllowsSkill(rearRow) &&
                        XaiverVerifiedOtherMeleePositionals.IsNativeUsable(job, XaiverPveActionIdentity.Key(rearRow), targetId))
                        need = XaiverPositionalNeed.Rear;
                }

                // Executioner/Soul Reaver may appear in the previous animation lock,
                // before the GCD planner can choose the proc. Use only the exact usable
                // Reaper button, after any verified automatic decision.
                if (sameTarget && job == 39 && autoRotation.IsEnabled && !verified &&
                    need == XaiverPositionalNeed.None && !HasEffectivePositionalAreaRoute(actor, target))
                    need = XaiverPositional.ForAction(XaiverVerifiedOtherMeleePositionals.Read(actor, target));

                var facing = XaiverMeleeFacing.Read(actor, target);
                var scenePosition = actor.Position;
                var usableGeometry = XaiverBossModPositionalPolicy.HasUsableGeometry(scenePosition, target.Position, target.Rotation);
                if (usableGeometry && XaiverBossModPositionalPolicy.MayRequest(sameTarget, facing, need, allowProviderGeometry: true))
                {
                    goalTarget = targetId;
                    position = scenePosition;
                    goal = XaiverBossModPositionalPolicy.Goal(true, true, false, false, sameTarget, need);
                }
                else if (!usableGeometry && XaiverBossModPositionalPolicy.MayRequest(sameTarget, facing, need, allowProviderGeometry: true))
                    idle = "無法確認有效的站位座標，本次不移動";
                else
                    idle = XaiverBossModPositionalPolicy.ExplainNoGoal(sameTarget, facing, need);
            }
        }
        catch (System.Exception)
        {
            idle = "讀取技能或敵人身位失敗，本次不移動";
        }
        bossModPosition.Offer(goal, goalTarget, position, now, idle);
    }

    private void UpdateSystemIndicator(bool pvp)
    {
        var loggedIn = ClientState.IsLoggedIn;
        var indicator = XaiverPresentationOptions.Indicator(pvp, IsTraining, autoRotation.SelectedMode);
        var job = ObjectTable.LocalPlayer?.ClassJob.RowId ?? 0;
        systemStatus.Update(Configuration.ShowStatusOnServerBar, Configuration.CompactServerBarStatus,
            loggedIn, indicator, autoRotation.SelectedMode, job);
        if (!loggedIn)
        {
            previousModeIndicator = null;
            return;
        }
        var notify = XaiverPresentationOptions.Notify(previousModeIndicator, indicator, Configuration.ModeChangeNotifications);
        previousModeIndicator = indicator;
        if (!notify) return;
        var label = indicator switch
        {
            XaiverModeIndicator.Auto => "自動選敵",
            XaiverModeIndicator.Manual => "手動選敵",
            XaiverModeIndicator.Practice => "練習模式，只提示",
            XaiverModeIndicator.PvpOff => "PvP：已停用",
            _ => "已關閉",
        };
        try
        {
            Notifications.AddNotification(new Notification
            {
                Title = "XaiverRotation",
                Content = $"循環模式：{label}",
                Type = NotificationType.Info,
                InitialDuration = System.TimeSpan.FromSeconds(2.5),
            });
        }
        catch (System.Exception ex) { Log.Warning(ex, "無法顯示 Xaiver 模式切換提示。"); }
    }

    private void OnCommand(string command, string arguments)
    {
        switch (arguments.Trim().ToLowerInvariant())
        {
            case "teachingtrace on":
                XaiverTeachingFrameTrace.Start(System.Environment.TickCount64);
                break;
            case "teachingtrace off":
                XaiverTeachingFrameTrace.Stop();
                break;
            case "control":
                controlWindow.Toggle();
                break;
            case "float":
                SetFloating(!floatingControl.IsOpen);
                break;
            case "hud":
                actionHud.Toggle();
                break;
            case "timeline":
                ToggleTimelineUi();
                break;
            case "jobs":
                statusWindow.OpenJobs();
                break;
            case "options":
            case "settings":
                OpenSettingsUi();
                break;
            case "hotkeys":
                statusWindow.OpenShortcuts();
                break;
            case "manual":
            case "start":
                StartRotation();
                break;
            case "auto":
                StartRotation(automatic: true);
                break;
            case "limited pilot":
            case "limited board":
            case "limited pilot pets":
            case "limited pilot release":
            case "limited pilot pets release":
                try
                {
                    var limitedMode = arguments.Trim().ToLowerInvariant();
                    if (RotationControlsVisible && !autoRotation.IsEnabled && !TimelinePlayback.IsArmed &&
                        !TimelineExecutor.Active && limitedJobPilot.TryArm(
                            limitedMode is "limited pilot pets" or "limited pilot pets release",
                            limitedMode is "limited pilot release" or "limited pilot pets release",
                            limitedMode == "limited board"))
                        Log.Information("限制職測試已啟用：僅本場、當前手選目標及已明確開啟的驗證功能。");
                    else
                    {
                        limitedJobPilot.Stop();
                        Log.Information("限制職未啟用。請開啟控制窗並手選交戰目標。野外用 /xaiver limited pilot，馴獸師指定棋盤用 /xaiver limited board。");
                    }
                }
                catch (System.Exception ex)
                {
                    limitedJobPilot.Stop();
                    Log.Warning(ex, "限制職測試無法啟用。");
                }
                break;
            case "limited stop":
                limitedJobPilot.Stop();
                break;
            case "stop":
                limitedJobPilot.Stop();
                if (TimelinePlayback.IsAutoFollowEnabled)
                    TimelinePlayback.Stop("已手動停止時間軸自動跟隨。");
                autoRotation.Stop();
                break;
            case "burst on":
            case "burst off":
            case "burst toggle":
                if (!ClientState.IsPvP && ObjectTable.LocalPlayer is { } actor)
                {
                    var job = actor.ClassJob.RowId;
                    if ((XaiverJobCombatOptions.Supported(job) & XaiverJobCombatOption.HoldBurst) != 0)
                    {
                        var current = Configuration.CombatOptionsFor(job);
                        var next = arguments.Trim().Equals("burst toggle", System.StringComparison.OrdinalIgnoreCase)
                            ? XaiverJobCombatOptions.ToggleQuickOption(job, current, XaiverJobCombatOption.HoldBurst)
                            : XaiverJobCombatOptions.SetBurstEnabled(job, current,
                                arguments.Trim().Equals("burst on", System.StringComparison.OrdinalIgnoreCase));
                        if (next != current) Configuration.SetCombatOptionsFor(job, next);
                    }
                }
                break;
            case "card":
                autoRotation.RequestAstrologianCard();
                break;
            case "toggle":
                ToggleRotation();
                break;
            case "":
                ToggleMainUi();
                break;
        }
    }

    private bool teachingHighlightErrorLogged;

    private ulong TeachingTargetId(bool inCombat) =>
        inCombat && autoRotation.IsEnabled && autoRotation.IsRunning && !autoRotation.WaitingForTarget &&
        autoRotation.SelectedEncounterTarget != 0
            ? autoRotation.SelectedEncounterTarget : TargetManager.Target?.GameObjectId ?? 0;

    private void UpdateTeachingPreview(long now)
    {
        var inCombat = Condition[ConditionFlag.InCombat];
        var aiNeedsForecast = inCombat && autoRotation.IsEnabled && !TimelineExecutor.Active && !IsTraining &&
            ObjectTable.LocalPlayer is { } observed && XaiverManualPositionalPreview.IsMelee(observed.ClassJob.RowId) &&
            MeleeQuickOptions(observed.ClassJob.RowId).Has(XaiverMeleeQuickOption.BossModPosition);
        if (!bossModObservationAllowed || (!Configuration.TeachingHotbarEnabled && !aiNeedsForecast) ||
            !ClientState.IsLoggedIn || ViewingCutscene || Transitioning || ClientState.IsPvP ||
            Condition[ConditionFlag.Unconscious] || ObjectTable.LocalPlayer is not { CurrentHp: > 0 } player)
        {
            teachingPreview.Reset();
            positionalPreview.Reset();
            return;
        }
        var id = TeachingTargetId(inCombat);
        var current = id == 0 ? null : ObjectTable.SearchById(id) as global::Dalamud.Game.ClientState.Objects.Types.IBattleNpc;
        var target = current != null && XaiverPveTarget.IsTeachingTarget(current) ? current : null;
        var area = autoRotation.IsEnabled && autoRotation.ActiveJob == player.ClassJob.RowId
            ? autoRotation.AreaMode : Configuration.AreaFor(player.ClassJob.RowId);
        var controllerOwns = inCombat && autoRotation.IsEnabled && autoRotation.ActiveJob == player.ClassJob.RowId ||
            TimelineExecutor.Active;
        if (Configuration.TeachingHotbarEnabled && !controllerOwns)
            teachingPreview.Tick(player, target, ClientState.TerritoryType, area, inCombat, now);
        else
            teachingPreview.Reset();
        if (aiNeedsForecast && autoRotation.IsRunning && !autoRotation.WaitingForTarget && target is not null &&
            TargetManager.Target?.GameObjectId == target.GameObjectId &&
            !PositionalHint.HasVerifiedDecision(player.ClassJob.RowId, target.GameObjectId, now))
            positionalPreview.Tick(player, target, ClientState.TerritoryType, area, inCombat, now);
        else
            positionalPreview.Reset();
    }

    private static unsafe bool CanShowDragoonTeachingPreview(uint row, int level)
    {
        var manager = ActionManager.Instance();
        if (manager == null || manager->ActionQueued ||
            manager->LastUsedActionSequence != manager->LastHandledActionSequence)
            return false;
        var comboActive = float.IsFinite(manager->Combo.Timer) && manager->Combo.Timer > 0;
        return XaiverHotbarTeachingPolicy.CanShowDragoonFallback(row, level, comboActive, manager->Combo.Action);
    }

    private string ReadTeachingTiming()
    {
        if (!Configuration.TeachingHotbarEnabled) return "教學模式：未開啟";
        var confirmation = teachingPreview.LastConfirmationMilliseconds is { } ack ? $"{ack} ms" : "未觀測";
        var probe = teachingPreview.LastProbeMilliseconds is { } cost ? $"{cost:F2} ms" : "未計算";
        var candidate = lastTeachingCandidate == 0 ? "無建議" :
            teachingVisibleSlot ? "已比對到可見技能欄" : "未比對到可見技能欄";
        var age = teachingHintAge is { } elapsed ? $"（建議至畫面 {elapsed} ms）" : "";
        return $"教學｜送出至確認 {confirmation}；規劃耗時 {probe}；{candidate}{age}";
    }

    private unsafe XaiverActionTraceEntry? ReadRetainedTeaching(global::Dalamud.Game.ClientState.Objects.SubKinds.IPlayerCharacter player,long now)
    {
        var manager=ActionManager.Instance();
        if(manager==null||!Configuration.TeachingHotbarEnabled||Condition[ConditionFlag.Unconscious]||
            autoRotation.WaitingForTarget||!autoRotation.IsRunning) return null;
        var row=TeachingSuggestion.ReadVerifiedRetained(now,TeachingNativeScope(player),
            manager->LastUsedActionSequence,manager->LastHandledActionSequence,proof=>
            {
                var targetId=TeachingTargetId(proof.Scope.InCombat);
                if(targetId==0||targetId!=proof.Scope.Target||
                    ObjectTable.SearchById(targetId) is not global::Dalamud.Game.ClientState.Objects.Types.IBattleNpc enemy||
                    !XaiverPveTarget.IsTeachingTarget(enemy)||XaiverPveTarget.HasConfirmedInvulnerability(enemy))return false;
                if(proof.ActionTarget!=player.GameObjectId&&proof.ActionTarget!=targetId)return false;
                return manager->GetAdjustedActionId(proof.BaseRow)==proof.EffectiveRow &&
                    manager->GetActionStatus(ActionType.Action,proof.EffectiveRow,proof.ActionTarget)==0;
            });
        // Fresh native eligibility observation for display only, not a new controller proposal.
        return row is { } current ? current with {Tick=now} : null;
    }

    private void DrawTeachingHotbars()
    {
        lastTeachingCandidate = 0;
        teachingHintAge = null;
        teachingVisibleSlot = false;
        if (!XaiverOverlayVisibilityCondition.InGame || ViewingCutscene || Condition[ConditionFlag.Unconscious] || ObjectTable.LocalPlayer is not { CurrentHp: > 0 } player)
        {
            TeachingPending.Clear();
            XaiverTeachingHotbars.ClearPresses();
            XaiverTeachingHotbars.ClearRecommendation();
            return;
        }
        var inCombat = Condition[ConditionFlag.InCombat];
        var now = System.Environment.TickCount64;
        var live = TeachingSuggestion.ProposedThisFrame ? TeachingSuggestion.Read(now) : ReadRetainedTeaching(player,now);
        var scheduled = TimelineExecutor.Active ? TimelineExecutor.TeachingStep : null;
        var targetMatches = teachingPreview.MatchesTarget(TeachingTargetId(inCombat), inCombat);
        var candidate = targetMatches ? TeachingPreviewSuggestion.Read(now) : null;
        var liveJob = autoRotation.ActiveJob == player.ClassJob.RowId;
        // Only the executing controller may advise during automated combat.
        // The independent read-only probe is for hand play / waiting for pull.
        var controllerOwns = inCombat && liveJob && autoRotation.IsEnabled || TimelineExecutor.Active;
        if (player.ClassJob.RowId == 22 && !controllerOwns && inCombat && candidate is { } dragoonPreview &&
            !CanShowDragoonTeachingPreview(dragoonPreview.Row, player.Level))
            candidate = null;
        var authoritative = liveJob && live is { } ready && now - ready.Tick <= XaiverHotbarTeachingPolicy.HintAgeMilliseconds
            ? ready : (XaiverActionTraceEntry?)null;
        var hint = XaiverHotbarTeachingPolicy.ChooseRecommendation(controllerOwns, authoritative, candidate);
        var timedCue = TimelineSkillForThisDraw;
        var row = Configuration.TeachingHotbarEnabled && !ClientState.IsPvP
            ? liveJob && scheduled is { } step ? step.Row :
              timedCue is { Job: var cueJob } node && cueJob == player.ClassJob.RowId ? node.ActionId :
              XaiverHotbarTeachingPolicy.CanDraw(true, hint.HasValue, inCombat, false, player.ClassJob.RowId,
                  controllerOwns ? autoRotation.ActiveJob : targetMatches ? teachingPreview.Job : autoRotation.ActiveJob,
                  controllerOwns || targetMatches) &&
              hint is { } suggestion && now - suggestion.Tick <= XaiverHotbarTeachingPolicy.HintAgeMilliseconds
                  ? suggestion.Row : 0
            : 0;
        var nativePending = false;
        unsafe
        {
            var native = ActionManager.Instance();
            if (Configuration.TeachingHotbarEnabled && !ClientState.IsPvP && native != null)
            {
                var queued = native->ActionQueued && native->QueuedActionType == ActionType.Action ? native->QueuedActionId : 0;
                var casting = player.IsCasting && player.CastActionType == (byte)ActionType.Action ? player.CastActionId : 0;
                var adjustedQueued = queued == 0 ? 0 : native->GetAdjustedActionId(queued);
                row = TeachingPending.Resolve(TeachingNativeScope(player), row, queued, casting,
                    native->LastUsedActionSequence, native->LastHandledActionSequence, now, out nativePending, adjustedQueued);
            }
            else TeachingPending.Clear();
        }
        try
        {
            lastTeachingCandidate = row;
            if (XaiverTeachingFrameTrace.Recording)
                XaiverTeachingFrameTrace.Hotbar(player.ClassJob.RowId, TeachingTargetId(inCombat), row,
                    row == 0 ? "no-highlight-recommendation" :
                    nativePending ? "actual-accepted-receipt-or-native-pending" :
                    liveJob && scheduled is not null ? "timeline" :
                    timedCue is not null ? "timeline-job-cue" :
                    liveJob && live is { } current && now - current.Tick <= XaiverHotbarTeachingPolicy.HintAgeMilliseconds
                        ? "live" : "teaching-preview");
            if (row != 0 && !nativePending && scheduled is null && timedCue is null && hint is { } rendered)
                teachingHintAge = System.Math.Max(0, now - rendered.Tick);
            teachingVisibleSlot = XaiverTeachingHotbars.Draw(row, Configuration.TeachingHighlightColor, now,
                !ClientState.IsPvP && ShowsSkillPressFeedback, Configuration.TeachingHighlightThickness,
                Configuration.TeachingOutlineEnabled, Configuration.TeachingEffectsEnabled, Configuration.TeachingEffect,
                player.ClassJob.RowId);
        }
        catch (System.Exception ex)
        {
            if (!teachingHighlightErrorLogged) Log.Debug(ex, "Xaiver could not inspect visible hotbars for teaching mode.");
            teachingHighlightErrorLogged = true;
        }
    }

    private void SetTrainingMode(bool enabled)
    {
        if (Configuration.TrainingMode == enabled) return;
        limitedJobPilot.Stop();
        autoRotation.Stop("練習模式已切換；請重新選擇控制模式。");
        Trace.Clear();
        ClearActionHints();
        Configuration.TrainingMode = enabled;
        Configuration.Save();
        if (enabled) actionHud.IsOpen = true;
    }

    private bool RotationControlsVisible =>
        statusWindow.IsOpen || controlWindow.IsOpen || floatingControl.IsOpen;

    private void RestoreFloatingWindowsForJob()
    {
        if (!ClientState.IsLoggedIn)
        {
            lastFloatingJob = 0;
            return;
        }
        var job = ObjectTable.LocalPlayer?.ClassJob.RowId ?? 0;
        if (job == 0 || job == lastFloatingJob) return;
        lastFloatingJob = job;

        // This only restores the windows; it never starts a rotation or changes mode.
        // Respect explicit opt-outs saved from the settings window.
        if (Configuration.FloatingControlVisible) floatingControl.IsOpen = true;
        if (Configuration.JobCombatOptionsVisible) jobCombatOptionsWindow.IsOpen = true;
    }

    private void SetJobCombatOptionsVisible(bool visible)
    {
        jobCombatOptionsWindow.IsOpen = visible;
        if (Configuration.JobCombatOptionsVisible == visible) return;
        Configuration.JobCombatOptionsVisible = visible;
        Configuration.Save();
    }

    private void SetFloating(bool visible)
    {
        floatingControl.IsOpen = visible;
        if (Configuration.FloatingControlVisible != visible)
        {
            Configuration.FloatingControlVisible = visible;
            Configuration.Save();
        }
        if (!visible && autoRotation.IsEnabled && !RotationControlsVisible &&
            !(IsTraining && actionHud.IsOpen))
            autoRotation.Stop("已隱藏最後一個控制視窗，自動循環已停止。");
    }

    private void ToggleRotation()
    {
        if (autoRotation.IsEnabled || TimelineExecutor.RetryPending)
            autoRotation.Stop();
        else
            StartRotation();
    }

    private void StartRotation() => StartRotation(false);

    private void StartRotation(bool automatic)
    {
        if (!RotationControlsVisible)
            statusWindow.IsOpen = true;
        if (IsTraining) actionHud.IsOpen = true;
        autoRotation.Start(Configuration.AreaFor(ObjectTable.LocalPlayer?.ClassJob.RowId ?? 0), automatic);
    }

    private void ToggleMainUi() => statusWindow.Toggle();

    private void OpenSettingsUi() => statusWindow.OpenPluginOptions();

    private void ToggleTimelineUi() => actionTimeline.Toggle();
}
