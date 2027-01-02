using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using Dalamud.Plugin;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.Objects.Types;
using Dalamud.Plugin.Ipc;
using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

/// <summary>Offers one temporary positional preference; BossModReborn owns all actual movement.</summary>
internal sealed class XaiverBossModProviderSession(IDalamudPluginInterface pi, string providerId) : IDisposable
{
    private const string SelfFollowRequired = "請將 BossMod 跟隨對象設為自己，並停用跟隨者焦點";
    private readonly IDalamudPluginInterface plugin = pi;
    private readonly XaiverVnavPositionalFallback fallback = new(pi, providerId);
    private readonly ICallGateSubscriber<List<string>, bool, List<string>> configuration =
        pi.GetIpcSubscriber<List<string>, bool, List<string>>(XaiverBossModRoute.Name(providerId, "BossMod.Configuration"));
    private readonly ICallGateSubscriber<List<string>, List<string>> transient =
        pi.GetIpcSubscriber<List<string>, List<string>>(XaiverBossModRoute.Name(providerId, "BossMod.Configuration.SetTransient"));
    private readonly ICallGateSubscriber<string> aiPreset = pi.GetIpcSubscriber<string>(XaiverBossModRoute.Name(providerId, "BossMod.AI.GetPreset"));
    private readonly ICallGateSubscriber<string, object> setPreset = pi.GetIpcSubscriber<string, object>(XaiverBossModRoute.Name(providerId, "BossMod.AI.SetPreset"));
    private readonly ICallGateSubscriber<string, string?> presetLookup =
        pi.GetIpcSubscriber<string, string?>(XaiverBossModRoute.Name(providerId, "BossMod.Presets.Get"));
    private static readonly HashSet<string> EditablePanelFields = new(StringComparer.Ordinal)
    {
        "MovementMode", "FollowSlot", "DesiredPositional", "ForbidMovement",
        "FollowTarget", "ForbidAIMovementMounted", "ForbidActions", "ManualTarget", "DisableObstacleMaps",
        "MaxDistanceToTarget", "MinDistance", "MaxDistanceToSlot", "PreferredDistance", "MoveDelay",
    };
    private static readonly HashSet<string> DisplayFields = new(StringComparer.Ordinal)
    {
        "EnableRadar", "ShowDemo", "ShowMechanicTimers", "ShowGlobalHints",
        "ShowPlayerHints", "HintsInSeparateWindow", "ShowWaymarks",
    };

    internal bool? ReadDisplayOption(string field)
    {
        if (!DisplayFields.Contains(field) || !Installed || !configuration.HasFunction) return null;
        try
        {
            var values = configuration.InvokeFunc(["BossModuleConfig", field], false);
            return values is { Count: 1 } && bool.TryParse(values[0], out var state) ? state : null;
        }
        catch { return null; }
    }

    internal bool TryWriteDisplayOption(string field, bool state)
    {
        if (!CanIssue) { CanHandleMovement = false; return false; }
        if (StockProvider || ReadDisplayOption(field) is null) return false;
        try
        {
            return configuration.InvokeFunc(["BossModuleConfig", field, state.ToString()], true) is { Count: 0 } &&
                ReadDisplayOption(field) == state;
        }
        catch { return false; }
    }

    private readonly ICallGateSubscriber<string> effectiveMode = pi.GetIpcSubscriber<string>(XaiverBossModRoute.Name(providerId, "BossMod.AI.GetMovementMode"));
    private readonly ICallGateSubscriber<bool> modeOverridden = pi.GetIpcSubscriber<bool>(XaiverBossModRoute.Name(providerId, "BossMod.AI.IsMovementModeOverridden"));
    private bool modernModeObserved;

    private readonly ICallGateSubscriber<string, string?> stockGet = pi.GetIpcSubscriber<string, string?>(XaiverBossModRoute.Name(providerId, "BossMod.Config.Get"));
    private readonly ICallGateSubscriber<string, string, string, bool> stockSet = pi.GetIpcSubscriber<string, string, string, bool>(XaiverBossModRoute.Name(providerId, "BossMod.Config.SetTemporary"));
    private readonly ICallGateSubscriber<string, int> stockClear = pi.GetIpcSubscriber<string, int>(XaiverBossModRoute.Name(providerId, "BossMod.Config.ClearTemporary"));
    private readonly ICallGateSubscriber<int> stockRecommendation = pi.GetIpcSubscriber<int>(XaiverBossModRoute.Name(providerId, "BossMod.Hints.RecommendedPositional"));
    private readonly XaiverStockBmrPosition stockPosition = new();
    // Separate owner token: native Full remains native-owned, even if its path is temporarily idle.
    private readonly XaiverStockBmrPosition nativeFullPosition = new();
    private readonly ICallGateSubscriber<int> nativeForbiddenZones = pi.GetIpcSubscriber<int>(XaiverBossModRoute.Name(providerId, "BossMod.Hints.ForbiddenZonesCount"));
    private readonly ICallGateSubscriber<int> nativeSpecialMode = pi.GetIpcSubscriber<int>(XaiverBossModRoute.Name(providerId, "BossMod.Hints.SpecialModeType"));
    private readonly ICallGateSubscriber<bool> nativeMoveRequested = pi.GetIpcSubscriber<bool>(XaiverBossModRoute.Name(providerId, "BossMod.Movement.IsMoveRequested"));
    private bool stockObserved, enhancedObserved;
    private ulong rejectedStockTarget;
    private string? rejectedStockGoal;

    // Never fall through to a legacy writer during a temporarily missing stock endpoint.
    internal bool StockProvider
    {
        get
        {
            if (ReadInstalled() == false)
            {
                stockObserved = enhancedObserved = false;
                stockPosition.ForgetProvider();
                rejectedStockTarget = 0; rejectedStockGoal = null;
                return false;
            }
            var enhancedNow = externalActionBlock.HasFunction || FullMovementAvailable;
            if (enhancedNow) enhancedObserved = true;
            if (stockGet.HasFunction || stockSet.HasFunction || stockClear.HasFunction)
                stockObserved = true;
            // If a modern enhanced provider loses its markers transiently, do not issue
            // legacy commands or downgrade to stock ownership until an actual unload.
            return providerId == XaiverBossModRoute.Original && stockObserved && !enhancedNow;
        }
    }

    private bool ReleaseStock()
    {
        if (ReadInstalled() == false) { stockPosition.ForgetProvider(); return true; }
        return stockPosition.Release(owner => stockClear.InvokeFunc(owner));
    }

    private bool ReleaseNativeFullPosition()
    {
        if (ReadInstalled() == false) { nativeFullPosition.ForgetProvider(); return true; }
        return nativeFullPosition.Release(owner => stockClear.InvokeFunc(owner));
    }

    private bool NativeFullConfigured()
    {
        try { return Read("MovementMode") == "Full"; }
        catch { return false; }
    }

    // Only an owner-scoped preference, never a movement claim. In native Full,
    // IsNavigating=false means no waypoint (not AI off); leave activation untouched.
    private void OfferNativeFull(string? goal, ulong target, Vector3 actorPosition, long now)
    {
        CanHandleMovement = false;
        fallback.Clear();
        Status = "BMR 完整移動優先｜身位僅提示，不接管移動";
        try
        {
            var mode = ReadEffectiveMode();
            var allowed = !manualMovementHold && !movementPrepared && !startedByXaiver &&
                stockGet.HasFunction && stockSet.HasFunction && stockClear.HasFunction &&
                effectiveMode.HasFunction && modeOverridden.HasFunction && aiPreset.HasFunction &&
                stockRecommendation.HasFunction && navigation.HasFunction && destination.HasFunction && isSafe.HasFunction &&
                nativeForbiddenZones.HasFunction && nativeSpecialMode.HasFunction && nativeMoveRequested.HasFunction &&
                XaiverStockBmrPosition.NativeFullPreferenceAllowed(mode.Known, mode.External, mode.Effective,
                    Read("MovementMode"), Read("FollowSlot"), Read("FocusTargetMaster"), Read("FollowTarget"),
                    Read("ForbidMovement"), aiPreset.InvokeFunc(), ConflictingRsr(),
                    stockRecommendation.InvokeFunc(), navigation.InvokeFunc(), destination.InvokeFunc() is not null,
                    nativeForbiddenZones.InvokeFunc(), nativeSpecialMode.InvokeFunc(), nativeMoveRequested.InvokeFunc(),
                    isSafe.InvokeFunc(actorPosition), goal, target);
            if (!allowed || nativeFullPosition.Pending &&
                (nativeFullPosition.Target != target || nativeFullPosition.Goal != goal ||
                 StockRead("DesiredPositional") != goal))
            {
                if (!ReleaseNativeFullPosition()) Status = "BMR 完整移動優先｜等待清除自有身位";
                return;
            }
            if (!nativeFullPosition.Pending && goal is not null)
                nativeFullPosition.Acquire(goal, target, now, () => StockRead("DesiredPositional"),
                    (owner, value) => stockSet.InvokeFunc(owner, "ai.DesiredPositional", value),
                    owner => stockClear.InvokeFunc(owner));
        }
        catch
        {
            ReleaseNativeFullPosition();
        }
    }

    private string? StockRead(string field) => stockGet.InvokeFunc("ai." + field);
    private bool StockReady(string? goal)
    {
        if (enhancedObserved || !Installed || !stockGet.HasFunction || !stockSet.HasFunction || !stockClear.HasFunction ||
            !effectiveMode.HasFunction || !modeOverridden.HasFunction || !aiPreset.HasFunction ||
            !stockRecommendation.HasFunction || !navigation.HasFunction || !destination.HasFunction || !isSafe.HasFunction)
            return false;
        var rsrLoaded = plugin.InstalledPlugins.Any(p => p.IsLoaded &&
            (p.InternalName is "RotationSolver" or "RotationSolverReborn" ||
             string.Equals(p.Name, "Rotation Solver Reborn", StringComparison.OrdinalIgnoreCase)));
        return XaiverStockBmrPosition.Configured(StockRead, effectiveMode.InvokeFunc(),
            modeOverridden.InvokeFunc(), aiPreset.InvokeFunc(), stockRecommendation.InvokeFunc(), goal, rsrLoaded);
    }

    private void OfferStock(string? goal, ulong target, Vector3 actorPosition, long now)
    {
        // Native AI has no active-state/ownership receipt. Never delay the rotation or use vnav.
        CanHandleMovement = false;
        fallback.Clear();
        Status = "原版 BMR｜請在原版手動啟用 AI（僅身位）；不等待步行";
        try
        {
            if (stockPosition.Pending && (goal != stockPosition.Goal || target != stockPosition.Target))
                if (!ReleaseStock()) { Status = "原版 BMR｜等待清除自有暫存身位"; return; }
            if (goal is null)
            {
                rejectedStockTarget = 0; rejectedStockGoal = null;
                ReleaseStock();
                return;
            }
            if (manualMovementHold || !StockReady(goal) || !isSafe.InvokeFunc(actorPosition))
            {
                ReleaseStock();
                Status = "原版 BMR｜未確認僅身位、無技能及安全位置；保留真北";
                return;
            }
            if (Plugin.TargetManager.Target is not IBattleNpc npc || npc.GameObjectId != target ||
                Plugin.ObjectTable.LocalPlayer is not { CurrentHp: > 0 } actor ||
                !XaiverPveTarget.IsAttackable(npc) ||
                XaiverMeleeFacing.Read(actor, npc) is XaiverEnemyArc.Unknown or XaiverEnemyArc.Any ||
                !XaiverBossModPositionalPolicy.HasUsableGeometry(actorPosition, npc.Position, npc.Rotation) ||
                Vector2.Distance(new(actorPosition.X, actorPosition.Z), new(npc.Position.X, npc.Position.Z)) >
                    npc.HitboxRadius + actor.HitboxRadius + 3f)
            {
                ReleaseStock();
                return;
            }
            if (rejectedStockTarget == target && rejectedStockGoal == goal) return;
            if (!stockPosition.Pending)
            {
                // An existing native navigation destination could belong to another subsystem.
                if (navigation.InvokeFunc() || destination.InvokeFunc() is not null) return;
                if (!stockPosition.Acquire(goal, target, now, () => StockRead("DesiredPositional"),
                    (owner, value) => CanIssue && stockSet.InvokeFunc(owner, "ai.DesiredPositional", value), owner => stockClear.InvokeFunc(owner)))
                {
                    rejectedStockTarget = target; rejectedStockGoal = goal;
                    return;
                }
                return;
            }
            // No new write after acquiring. An external change is never corrected by XR.
            if (StockRead("DesiredPositional") != goal || !StockReady(goal))
            {
                ReleaseStock();
                rejectedStockTarget = target; rejectedStockGoal = goal;
                return;
            }
            var route = destination.InvokeFunc();
            if (navigation.InvokeFunc() && route is { } next)
            {
                // Original BMR exports a destination, not an owned path: verify side and safety.
                var offset = new Vector2(next.X - npc.Position.X, next.Z - npc.Position.Z);
                var side = XaiverPositional.Classify(offset, npc.Rotation, true, false);
                if (!isSafe.InvokeFunc(next) || side != (goal == "Rear" ? XaiverEnemyArc.Rear : XaiverEnemyArc.Flank))
                {
                    ReleaseStock();
                    rejectedStockTarget = target; rejectedStockGoal = goal;
                    Status = "原版 BMR｜路徑未確認；保留真北";
                    return;
                }
                Status = "原版 BMR｜已觀察到安全身位目的地，未取得移動所有權";
                return;
            }
            if (now - stockPosition.RequestedAt >= 650)
            {
                ReleaseStock();
                rejectedStockTarget = target; rejectedStockGoal = goal;
                Status = "原版 BMR｜未觀察到路徑，已清除暫存身位；保留真北";
            }
        }
        catch
        {
            ReleaseStock();
            rejectedStockTarget = target; rejectedStockGoal = goal;
            Status = "原版 BMR｜介面未確認；保留真北";
        }
    }

    private readonly ICallGateSubscriber<bool> navigation = pi.GetIpcSubscriber<bool>(XaiverBossModRoute.Name(providerId, "BossMod.AI.IsNavigating"));
    private readonly ICallGateSubscriber<Vector3, bool> isSafe =
        pi.GetIpcSubscriber<Vector3, bool>(XaiverBossModRoute.Name(providerId, "BossMod.Hints.IsPositionSafe"));
    private readonly ICallGateSubscriber<float> raidwide =
        pi.GetIpcSubscriber<float>(XaiverBossModRoute.Name(providerId, "BossMod.Hints.NextRaidwideDamageIn"));
    private readonly ICallGateSubscriber<float> tankbuster =
        pi.GetIpcSubscriber<float>(XaiverBossModRoute.Name(providerId, "BossMod.Hints.NextTankbusterDamageIn"));
    private readonly ICallGateSubscriber<Vector3?> destination =
        pi.GetIpcSubscriber<Vector3?>(XaiverBossModRoute.Name(providerId, "BossMod.AI.NaviTargetPos"));
    private string? owned;
    private ulong ownedTarget;
    private long goalAt, cycle, waitAt;
    private bool navigating, haveWait;
    private long nextPoll, nextIdlePoll, nextActivationPoll, providerRetryAt;
    private ulong lastPolledTarget;
    private string? lastPolledGoal;
    private bool movementPrepared, startedByXaiver, manualMovementHold;
    private bool ownsActionGuard, ownsRsrPriority;
    private string? activationNotice, originalMovementMode, writtenMovementMode;
    private ICallGateSubscriber<int>? fullVersion;
    private ICallGateSubscriber<Guid, bool>? fullStart, fullRefresh;
    private ICallGateSubscriber<Guid, int>? fullStop;
    private Guid fullClaim;
    private uint fullJob;
    private long nextFullHeartbeat;
    private bool fullRearmRequired;

    internal bool FullMovementAvailable
    {
        get
        {
            if (!Installed) return false;
            try
            {
                fullVersion ??= plugin.GetIpcSubscriber<int>(XaiverBossModRoute.Name(providerId, "BossMod.AI.ExternalMovement.Version"));
                fullStart ??= plugin.GetIpcSubscriber<Guid, bool>(XaiverBossModRoute.Name(providerId, "BossMod.AI.ExternalMovement.TryStart"));
                fullRefresh ??= plugin.GetIpcSubscriber<Guid, bool>(XaiverBossModRoute.Name(providerId, "BossMod.AI.ExternalMovement.Refresh"));
                fullStop ??= plugin.GetIpcSubscriber<Guid, int>(XaiverBossModRoute.Name(providerId, "BossMod.AI.ExternalMovement.Stop"));
                return fullVersion.HasFunction && fullStart.HasFunction && fullRefresh.HasFunction &&
                    fullStop.HasFunction && fullVersion.InvokeFunc() == 1;
            }
            catch { return false; }
        }
    }

    internal bool UpdateFullMovement(uint job, bool allowed, long now)
    {
        if (!CanIssue) { CanHandleMovement = false; return false; }
        CanHandleMovement = false; // Full never writes or waits on XR positional goals.
        if (!ReleaseStock() || !ReleaseNativeFullPosition()) return false;
        if (StockProvider) { Status = "原版 BMR｜不支援 Xaiver 完整移動租約"; return false; }
        if (!allowed || manualMovementHold || fullRearmRequired)
        {
            var stopped = StopFullMovement();
            Status = !stopped ? "等待 BossMod 釋放完整移動" : fullRearmRequired || manualMovementHold
                ? "完整移動已暫停，請重新選擇" : "完整移動｜等待戰鬥條件";
            return false;
        }
        if (!FullMovementAvailable)
        {
            if (fullClaim != Guid.Empty) fullRearmRequired = true;
            StopFullMovement();
            Status = "目前的 BossModReborn 不支援安全的完整移動";
            return false;
        }
        if (fullClaim != Guid.Empty && fullJob != job && !StopFullMovement())
        {
            Status = "等待上一個職業釋放完整移動";
            return false;
        }

        if (fullClaim == Guid.Empty && (movementPrepared || startedByXaiver || owned is not null ||
            writtenMovementMode is not null || ownsActionGuard || ownsRsrPriority) && !StopOwnedMovement())
        {
            Status = "等候舊身位控制清理，未接管完整移動";
            return false;
        }

        try
        {
            if (fullClaim == Guid.Empty)
            {
                // Correlate even an interrupted start to this exact request. The provider
                // atomically rejects active AI owned by itself or anyone else.
                fullClaim = Guid.NewGuid();
                fullJob = job;
                if (fullStart?.InvokeFunc(fullClaim) != true)
                {
                    fullClaim = Guid.Empty;
                    fullJob = 0;
                    fullRearmRequired = true;
                    Status = "BossMod 移動未閒置或不符合安全設定，未接管";
                    return false;
                }
                nextFullHeartbeat = 0;
            }
            if (now >= nextFullHeartbeat)
            {
                if (fullRefresh?.InvokeFunc(fullClaim) != true)
                {
                    fullRearmRequired = true;
                    StopFullMovement();
                    Status = "BossMod 已解除完整移動，請重新選擇";
                    return false;
                }
                nextFullHeartbeat = now + 250;
            }
            Status = "完整移動｜由 BossMod 管理（只移動）";
            return true;
        }
        catch
        {
            fullRearmRequired = true;
            StopFullMovement();
            Status = "無法確認完整移動所有權，已停止續租";
            return false;
        }
    }

    internal bool StopFullMovement()
    {
        if (fullClaim == Guid.Empty) return true;
        try
        {
            // Provider unload drops the native lease. With a temporary IPC gap,
            // retain the token to retry cleanup; the provider also expires it.
            var installed = ReadInstalled();
            if (installed is null) return false;
            if (installed == true)
            {
                if (fullStop?.HasFunction != true) return false;
                var outcome = fullStop.InvokeFunc(fullClaim);
                if (outcome is not (0 or 1)) return false;
                if (outcome == 0) fullRearmRequired = true; // Someone already ended this claim.
            }
            fullClaim = Guid.Empty;
            fullJob = 0;
            nextFullHeartbeat = 0;
            return true;
        }
        catch { return false; }
    }

    internal bool StopFullFromPanel()
    {
        manualMovementHold = fullRearmRequired = true;
        return StopFullMovement();
    }

    internal string Status { get; private set; } = "等待戰鬥與需要走位的技能";
    internal bool CanHandleMovement { get; private set; }
    // Do not confuse a temporarily inaccessible plugin list with proof of unload.
    // Unlike a cached absence, the next provider query samples the list again.
    private bool? ReadInstalled()
    {
        return XaiverBossModRoute.Loaded(plugin, providerId);
    }

    internal bool Installed => ReadInstalled() == true;
    private bool CanIssue => XaiverBossModRoute.Resolve(plugin) == providerId;

    private readonly ICallGateSubscriber<ulong, uint, ulong, int> externalActionBlock =
        pi.GetIpcSubscriber<ulong, uint, ulong, int>(XaiverBossModRoute.Name(providerId, "BossMod.Hints.GetExternalActionBlockReason"));

    internal int ReadExternalActionBlock(ulong actor, uint adjustedAction, ulong target)
    {
        if (actor == 0 || adjustedAction == 0 || !Installed) return 0;
        try
        {
            if (!externalActionBlock.HasFunction) return 0;
            var answer = externalActionBlock.InvokeFunc(actor, adjustedAction, target);
            return answer is >= 1 and <= 5 ? answer : 0;
        }
        catch { return 0; }
    }

    // Separate opt-in read path for proactive *party-wide* mitigation. It does
    // not establish who a tankbuster hits and does not change prior hint users.
    private ICallGateSubscriber<bool>? proactiveActiveModule;
    private ICallGateSubscriber<float>? proactiveTimelineRaidwide, proactiveGeneralDamage;
    private ICallGateSubscriber<int>? proactiveDamageType;
    private ICallGateSubscriber<ulong>? proactiveDamagePlayers;

    internal float? ReadProactiveRaidwide()
    {
        if (!Installed) return null;
        try
        {
            proactiveActiveModule ??= plugin.GetIpcSubscriber<bool>(XaiverBossModRoute.Name(providerId, "BossMod.HasActiveModule"));
            if (Read(proactiveActiveModule) != true) return null;
            proactiveTimelineRaidwide ??= plugin.GetIpcSubscriber<float>(XaiverBossModRoute.Name(providerId, "BossMod.Timeline.NextRaidwideIn"));
            proactiveGeneralDamage ??= plugin.GetIpcSubscriber<float>(XaiverBossModRoute.Name(providerId, "BossMod.Hints.NextDamageIn"));
            proactiveDamageType ??= plugin.GetIpcSubscriber<int>(XaiverBossModRoute.Name(providerId, "BossMod.Hints.NextDamageType"));
            var timeline = Read(proactiveTimelineRaidwide);
            var typed = Read(raidwide);
            var before = Read(proactiveDamageType);
            var general = Read(proactiveGeneralDamage);
            var after = Read(proactiveDamageType);
            // If the module disappears mid-sample, none of the data is trusted.
            if (Read(proactiveActiveModule) != true || !Installed) return null;
            return XaiverEncounterTiming.Nearest(XaiverEncounterTiming.Damage.Raidwide,
                timeline, typed, before, general, after)?.Seconds;
        }
        catch { return null; }

        static T? Read<T>(ICallGateSubscriber<T>? endpoint) where T : struct
        {
            try { return endpoint?.HasFunction == true ? endpoint.InvokeFunc() : null; }
            catch { return null; }
        }
    }

    // Only the paired first prediction has both timing and the player mask in
    // the public BMR contract. Never turn timeline/typed-only timers into a self hit.
    internal float? ReadProactiveLocalTankbuster()
    {
        if (!Installed) return null;
        try
        {
            proactiveActiveModule ??= plugin.GetIpcSubscriber<bool>(XaiverBossModRoute.Name(providerId, "BossMod.HasActiveModule"));
            if (Read(proactiveActiveModule) != true) return null;
            proactiveGeneralDamage ??= plugin.GetIpcSubscriber<float>(XaiverBossModRoute.Name(providerId, "BossMod.Hints.NextDamageIn"));
            proactiveDamageType ??= plugin.GetIpcSubscriber<int>(XaiverBossModRoute.Name(providerId, "BossMod.Hints.NextDamageType"));
            proactiveDamagePlayers ??= plugin.GetIpcSubscriber<ulong>(XaiverBossModRoute.Name(providerId, "BossMod.Hints.PredictedDamagePlayers"));
            XaiverEncounterTiming.DamageSample Sample() =>
                new(Read(proactiveDamageType), Read(proactiveGeneralDamage), Read(proactiveDamagePlayers), Read(tankbuster));
            var first = Sample();
            var second = Sample();
            if (Read(proactiveActiveModule) != true || !Installed) return null;
            return XaiverEncounterTiming.ConfirmLocalTankbuster(first, second);
        }
        catch { return null; }

        static T? Read<T>(ICallGateSubscriber<T>? endpoint) where T : struct
        {
            try { return endpoint?.HasFunction == true ? endpoint.InvokeFunc() : null; }
            catch { return null; }
        }
    }

    internal XaiverBossModPositionBridge.EncounterHints ReadEncounterHints(Vector3? position)
    {
        if (!Installed) return default;
        return new(ReadTimer(raidwide), ReadTimer(tankbuster), ReadSafety(position));

        static float? ReadTimer(ICallGateSubscriber<float> timer)
        {
            if (!timer.HasFunction) return null;
            try
            {
                var seconds = timer.InvokeFunc();
                return float.IsFinite(seconds) && seconds is >= 0 and <= 60 ? seconds : null;
            }
            catch { return null; }
        }

        bool? ReadSafety(Vector3? at)
        {
            if (!isSafe.HasFunction || at is not { } actual ||
                !float.IsFinite(actual.X) || !float.IsFinite(actual.Z))
                return null;
            try { return isSafe.InvokeFunc(actual); }
            catch { return null; }
        }
    }

    internal bool ReadPanel(string[] keys, Dictionary<string, string> values, out string? preset, out Vector3? goal)
    {
        preset = null;
        goal = null;
        values.Clear();
        if (!Installed || !configuration.HasFunction) return false;
        try
        {
            foreach (var field in keys)
                if (Read(field) is { } value)
                    values[field] = field == "DesiredPositional" && owned == value
                        ? XaiverBossModPositionalPolicy.Neutral : value;
            if (aiPreset.HasFunction) preset = aiPreset.InvokeFunc();
            if (destination.HasFunction) goal = destination.InvokeFunc();
            return values.GetValueOrDefault("MovementMode") is "PositionalOnly" or "Full";
        }
        catch { return false; }
    }

    // This persists only an explicit panel selection. Runtime positioning still uses the
    // separate transient channel and never changes these settings on its own.
    internal bool TryWritePanelField(string field, string value)
    {
        if (!CanIssue) { CanHandleMovement = false; return false; }
        if (StockProvider || !Installed || !configuration.HasFunction || !EditablePanelFields.Contains(field)) return false;
        try
        {
            if (field == "DesiredPositional") Release();
            if (field == "MovementMode" || field == "ForbidActions" && value == "False")
            {
                if (!StopFullFromPanel() || !PauseOwnedMovement(stop: true)) return false;
            }
            return configuration.InvokeFunc(["AIConfig", field, value], true) is { Count: 0 };
        }
        catch { return false; }
    }

    internal bool TrySetPanelPreset(string name)
    {
        if (!CanIssue) { CanHandleMovement = false; return false; }
        if (StockProvider || !Installed || !setPreset.HasAction || !aiPreset.HasFunction) return false;
        try
        {
            if (name.Length > 0 && (!presetLookup.HasFunction || presetLookup.InvokeFunc(name) is null))
                return false;
            if (name.Length > 0 && (!StopFullFromPanel() || !PauseOwnedMovement(stop: true))) return false;
            setPreset.InvokeAction(name);
            return string.Equals(aiPreset.InvokeFunc(), name, StringComparison.OrdinalIgnoreCase);
        }
        catch { return false; }
    }

    // BossMod's public command starts its own pathfinder. Never inject movement directly.
    internal bool EnsureAutoMovement(long now)
    {
        if (!CanIssue) { CanHandleMovement = false; return false; }
        if (StockProvider) { CanHandleMovement = false; return false; }
        if (providerId == XaiverBossModRoute.Fork && !FullMovementAvailable) return false;
        if (!ReleaseStock()) return false;
        if (manualMovementHold) return false;
        if (fullClaim != Guid.Empty && !StopFullMovement()) return false;
        if (NativeFullConfigured())
        {
            // If a previously owned positional-only session remains, release its own
            // receipts first; do not stop or change a now-native Full route.
            if ((movementPrepared || startedByXaiver || owned is not null || writtenMovementMode is not null ||
                 ownsActionGuard || ownsRsrPriority) && !StopOwnedMovement()) return false;
            CanHandleMovement = false;
            Status = "BMR 完整移動優先｜身位僅提示，不接管移動";
            return false;
        }
        if (!ReleaseNativeFullPosition()) return false;
        if (movementPrepared)
        {
            var installed = ReadInstalled();
            if (installed == true)
            {
                if (EffectivePositionalOnly()) return true;
                StopIfOwnedMovementWidened();
                CanHandleMovement = false;
                return false;
            }
            if (installed == false) ForgetUnloadedProvider();
            CanHandleMovement = false;
            return false;
        }
        if (now < nextActivationPoll) return false;
        nextActivationPoll = now + 1000;
        if (!Available()) return false;
        string? blocked = null;
        try
        {
            // A failed cleanup remains our responsibility; do not layer a fresh lease over it.
            if ((startedByXaiver || owned is not null || writtenMovementMode is not null || ownsActionGuard || ownsRsrPriority) &&
                !StopOwnedMovement())
            {
                activationNotice = "等待還原 BossMod 身位控制與暫存保護";
                return false;
            }
            var preexistingNavigation = navigation.InvokeFunc();
            if (Read("ForbidMovement") != "False") blocked = "BossMod AI 移動已暫停";
            else if (!FollowsSelf()) blocked = SelfFollowRequired;
            else if (aiPreset.InvokeFunc() != string.Empty) blocked = "BossMod AI 預設須留空";
            else if (Read("DesiredPositional") is not { } current)
                blocked = "無法讀取 BossMod 身位設定，本次不移動";
            else if (!XaiverBossModPositionalPolicy.MayWrite(current, owned))
                blocked = $"BossMod 目前身位為 {current}，請設為不限（Any）";
            else if (!TryScopePositionalMode(preexistingNavigation))
                blocked = "無法安全切換為只走身位；未啟用自動移動";
            else if (!TryGuardActions())
                blocked = "無法確認僅移動、不施放技能；未啟用自動移動";
            else if (!TryGiveXaiverPriority())
                blocked = "無法暫停其他插件的身位來源";
            else if (!preexistingNavigation && !Plugin.TrySetBossModNativeMovement(true, providerId))
                blocked = "BossMod 未接受啟用自動移動的指令";
            else
            {
                startedByXaiver = !preexistingNavigation;
                movementPrepared = true;
                activationNotice = null;
                nextPoll = nextIdlePoll = 0;
                Status = "優先XR｜等待目標";
                return true;
            }
        }
        catch { blocked = "BossMod 自動移動介面未回應"; }
        activationNotice = blocked;
        CanHandleMovement = false;
        RestoreStartupFields();
        return false;
    }

    // The newer provider has transient external overrides. Never confuse its
    // persistent configured mode with the effective movement mode.
    private (bool Known, bool External, string? Effective) ReadEffectiveMode()
    {
        try
        {
            if (effectiveMode.HasFunction || modeOverridden.HasFunction) modernModeObserved = true;
            if (!modernModeObserved) return (true, false, Read("MovementMode"));
            if (!effectiveMode.HasFunction || !modeOverridden.HasFunction) return (false, false, null);
            var overridden = modeOverridden.InvokeFunc();
            var mode = effectiveMode.InvokeFunc();
            return (mode is "Full" or "PositionalOnly", overridden, mode);
        }
        catch { return (false, false, null); }
    }

    private bool EffectivePositionalOnly()
    {
        var native = ReadEffectiveMode();
        return native.Known && !native.External && native.Effective == "PositionalOnly";
    }

    private bool TryScopePositionalMode(bool providerAlreadyNavigating)
    {
        var mode = Read("MovementMode");
        var native = ReadEffectiveMode();
        // Never downgrade native Full, whether it has an active path or is idle.
        return mode == "PositionalOnly" && native.Known && !native.External && native.Effective == mode;
    }

    private bool TryRestoreMovementMode()
    {
        if (writtenMovementMode is null) return true;
        var current = Read("MovementMode");
        if (current is null) return false;
        if (XaiverAiMovementControl.ShouldRestore(current, writtenMovementMode, originalMovementMode) &&
            (!SetScoped("MovementMode", originalMovementMode!) || Read("MovementMode") != originalMovementMode))
            return false;
        originalMovementMode = writtenMovementMode = null;
        return true;
    }

    internal void AllowExplicitRestart()
    {
        fullRearmRequired = false;
        manualMovementHold = false;
        nextActivationPoll = 0;
    }

    private bool TryGuardActions()
    {
        var actions = Read("ForbidActions");
        if (actions == "True") return true;
        if (actions != "False" || !SetScoped("ForbidActions", "True")) return false;
        ownsActionGuard = true;
        return Read("ForbidActions") == "True";
    }

    private bool TryGiveXaiverPriority()
    {
        if (!ConflictingRsr()) return true;
        if (Read("FollowRSRDesiredPositional") != "True" ||
            !SetScoped("FollowRSRDesiredPositional", "False")) return false;
        ownsRsrPriority = true;
        return !ConflictingRsr();
    }

    private bool SetScoped(string field, string value) =>
        transient.InvokeFunc(["AIConfig", field, value]) is { Count: 0 };

    private void RestoreStartupFields()
    {
        try
        {
            if (!configuration.HasFunction || !transient.HasFunction) return;
            if (!TryRestoreMovementMode()) return;
            if (ownsRsrPriority && RestoreField("FollowRSRDesiredPositional", "False", "True"))
                ownsRsrPriority = false;
            if (ownsActionGuard && RestoreField("ForbidActions", "True", "False"))
                ownsActionGuard = false;
        }
        catch { /* Keep the protective flags if restoration cannot be verified. */ }
    }

    private bool RestoreField(string field, string ours, string original) =>
        XaiverAiMovementControl.RestoreOwnedBoolean(() => Read(field), value => SetScoped(field, value), ours, original);

    private bool StopOwnedMovement()
    {
        var released = Release() & ReleaseNativeFullPosition();
        CanHandleMovement = false;
        var installed = ReadInstalled();
        if (installed is null) return false;
        if (installed == false)
        {
            // Confirmed unload destroys all owned transient fields even if no route was held.
            ForgetUnloadedProvider();
            return true;
        }
        if (startedByXaiver && installed == true)
        {
            var native = ReadEffectiveMode();
            if (!native.Known) return false;
            // An external override may own the current route. Its mode must not
            // be disabled using our older, untyped startup receipt.
            if (!native.External && native.Effective == "PositionalOnly" &&
                !Plugin.TrySetBossModNativeMovement(false, providerId)) return false;
        }
        startedByXaiver = movementPrepared = false;
        if (released) RestoreStartupFields();
        return XaiverAiMovementControl.PositionalCleanupComplete(released, writtenMovementMode is not null,
            ownsActionGuard, ownsRsrPriority);
    }

    private bool PauseOwnedMovement(bool stop)
    {
        manualMovementHold = true;
        if (stop) return StopOwnedMovement();
        startedByXaiver = movementPrepared = false; // Manual off was already sent.
        return StopOwnedMovement();
    }

    internal void OnManualMovementStopped()
    {
        if (StockProvider) { manualMovementHold = true; ReleaseStock(); ReleaseNativeFullPosition(); CanHandleMovement = false; return; }
        PauseOwnedMovement(stop: false);
    }

    internal bool StartFromPanel(long now)
    {
        if (!CanIssue) { CanHandleMovement = false; return false; }
        if (providerId == XaiverBossModRoute.Fork && !FullMovementAvailable) return false;
        if (StockProvider)
        {
            manualMovementHold = false;
            Status = "原版 BMR｜須在原版介面手動啟用 AI";
            return false;
        }
        manualMovementHold = false;
        nextActivationPoll = 0;
        if (ReadInstalled() == false) ForgetUnloadedProvider();
        if (!movementPrepared) return EnsureAutoMovement(now);

        // The provider reports a destination, not whether AI is enabled. A manual
        // /bmrai off can leave IPC and our activation receipt intact. Only an
        // explicit Start request retries the command; framework ticks never do.
        try
        {
            if (ConfigurationBlock() is { } blocked)
            {
                Status = blocked;
            }
            else if (!XaiverBossModPositionalPolicy.MayWrite(Read("DesiredPositional"), owned))
            {
                Status = "BossMod 身位已由其他來源設定，本次不啟動移動";
            }
            else if (navigation.InvokeFunc())
            {
                return true;
            }
            else if (Plugin.TrySetBossModNativeMovement(true, providerId))
            {
                startedByXaiver = true;
                nextPoll = nextIdlePoll = 0;
                Status = "優先XR｜等待目標";
                return true;
            }
            else
            {
                Status = "BossMod 未接受啟用自動移動的指令";
            }
        }
        catch { Status = "BossMod 自動移動介面未回應"; }
        CanHandleMovement = false;
        return false;
    }

    private bool FollowsSelf() => Read("FollowSlot") == "0" && Read("FocusTargetMaster") == "False";

    private string? ConfigurationBlock()
    {
        if (!Available())
        {
            if (ReadInstalled() == false) ForgetUnloadedProvider();
            return "未載入支援身位介面的 BossModReborn";
        }
        if (Read("MovementMode") != "PositionalOnly" || !EffectivePositionalOnly()) return "BossMod AI 有外部模式覆寫或未確認只走身位";
        if (Read("ForbidMovement") != "False") return "BossMod AI 移動已暫停";
        if (aiPreset.InvokeFunc() != string.Empty) return "BossMod AI 預設須留空";
        if (manualMovementHold) return "自動移動已手動停用";
        if (!movementPrepared) return activationNotice ?? "等待啟用自動移動";
        // These settings may change after the provider started; a stale activation receipt
        // cannot authorize XR to submit a positional for someone else's follow context.
        if (!FollowsSelf()) return SelfFollowRequired;
        if (Read("ForbidActions") != "True") return "BossMod 的僅移動保護已變更";
        if (ConflictingRsr() && !TryGiveXaiverPriority())
            return "優先XR｜無法暫停其他插件的身位來源";
        return null;
    }

    private bool StopIfOwnedMovementWidened()
    {
        // A missing endpoint or temporary read gap does not prove an external change.
        // With a positive readback of an unrestricted mode or actions, however, stop
        // only the AI that Xaiver actually started before dropping its restrictions.
        if (!movementPrepared || !Available()) return false;
        var native = ReadEffectiveMode();
        if (native.Known && native.External)
        {
            PauseOwnedMovement(stop: true);
            return true;
        }
        if (!startedByXaiver || !native.Known ||
            (native.Effective != "Full" && Read("ForbidActions") != "False")) return false;
        PauseOwnedMovement(stop: true);
        return true;
    }

    internal void Offer(string? goal, ulong target, Vector3 actorPosition, long now, string idle = "等待戰鬥與需要走位的技能")
    {
        if (!CanIssue) { CanHandleMovement = false; return; }
        if (StockProvider) { OfferStock(goal, target, actorPosition, now); return; }
        if (providerId == XaiverBossModRoute.Fork && !FullMovementAvailable)
        { Release(); CanHandleMovement = false; return; }
        if (!ReleaseStock()) { CanHandleMovement = false; return; }
        if (NativeFullConfigured())
        {
            OfferNativeFull(goal, target, actorPosition, now);
            return;
        }
        if (!ReleaseNativeFullPosition()) { CanHandleMovement = false; return; }
        if (goal is null)
        {
            var endedOwnedRequest = owned is not null;
            if (!Release())
            {
                CanHandleMovement = false;
                Status = "正在清除 BossMod 身位，未接管移動";
                return;
            }
            // The next verified request may be the same target and side, but it is
            // not the previous route. Leave provider failure backoff untouched.
            if (endedOwnedRequest)
            {
                nextPoll = 0;
                lastPolledTarget = 0;
                lastPolledGoal = null;
            }
            // Idle feedback also answers installation and configuration questions without
            // polling third-party IPC on every frame.
            if (endedOwnedRequest || now >= nextIdlePoll)
            {
                nextIdlePoll = now + 250;
                try
                {
                    var blocked = ConfigurationBlock();
                    if (blocked is not null) StopIfOwnedMovementWidened();
                    CanHandleMovement = blocked is null;
                    Status = !Installed ? "獨立模式：身位提示及真北；不自動走路" :
                        manualMovementHold ? "自動移動已手動停用" : activationNotice ?? blocked ?? $"優先XR｜{idle}";
                }
                catch { CanHandleMovement = false; Status = "無法讀取 BossMod AI 狀態"; }
            }
            return;
        }
        if (owned is not null && ownedTarget != target)
        {
            if (!Release())
            {
                CanHandleMovement = false;
                Status = "仍在清除上一個目標的 BossMod 身位，未接管新目標";
                return;
            }
        }
        if (!XaiverBossModPositionalPolicy.MayPollGoal(now, providerRetryAt, nextPoll,
                lastPolledTarget, lastPolledGoal, target, goal)) return;
        lastPolledTarget = target;
        lastPolledGoal = goal;
        nextPoll = now + 120;

        try
        {
            // Never take over another actor's preset, paused movement, or full movement.
            if (ConfigurationBlock() is { } blocked)
            {
                if (!StopIfOwnedMovementWidened()) Release();
                CanHandleMovement = false;
                Status = blocked;
                return;
            }

            // Validate the current position for every request. A path to the previous
            // side is not a destination for the new side; BossMod must plan that fresh.
            if (!isSafe.InvokeFunc(actorPosition) ||
                (XaiverBossModPositionalPolicy.IsSameOwnedRoute(ownedTarget, owned, target, goal) &&
                 destination.InvokeFunc() is { } next && !isSafe.InvokeFunc(next)))
            {
                // Don't start from or keep requesting a route BossMod now considers unsafe.
                Release();
                nextPoll = now + 250;
                CanHandleMovement = false;
                Status = "BossMod 判定目前位置或路徑不安全";
                return;
            }

            var current = Read("DesiredPositional");
            if (!XaiverBossModPositionalPolicy.MayWrite(current, owned))
            {
                // Settings from another owner invalidate the route immediately. Only the
                // fallback may stop its own verified suffix; the third-party goal stays intact.
                fallback.Clear();
                if (current is not null) ResetOwnership();
                CanHandleMovement = false;
                Status = current is null ? "無法讀取 BossMod 身位設定，本次不移動" :
                    $"BossMod 目前身位為 {current}，請設為不限（Any）";
                return;
            }
            if (current != goal)
            {
                fallback.Clear(); // A previous flank/rear route no longer represents this choice.
                if (!Set(goal))
                {
                    Release();
                    CanHandleMovement = false;
                    Status = "BossMod 未接受身位設定";
                    return;
                }
                var previousOwned = owned;
                owned = goal;
                ownedTarget = target;
                goalAt = now;
                var accepted = Read("DesiredPositional");
                if (accepted != goal)
                {
                    // If readback is unavailable, keep ownership only for cleanup.
                    // Do not tell the rotation to wait or start a backup route.
                    if (accepted is not null)
                    {
                        if (accepted == previousOwned)
                        {
                            owned = previousOwned;
                            Release();
                        }
                        else ResetOwnership();
                    }
                    CanHandleMovement = false;
                    Status = $"BossMod 未確認{(goal == "Rear" ? "背面" : "側面")}走位請求";
                    return;
                }
                // IsNavigating can still describe the previous asynchronous route on
                // this frame. The next poll will show the provider's current route.
                navigating = false;
                CanHandleMovement = true;
                Status = goal == "Rear" ? "優先XR｜等待背面路徑" : "優先XR｜等待側面路徑";
                return;
            }
            navigating = navigation.HasFunction && navigation.InvokeFunc();
            CanHandleMovement = true;
            var side = goal == "Rear" ? "背面" : "側面";
            Status = navigating ? $"優先XR｜正前往{side}" :
                $"優先XR｜等待{side}路徑";
            if (!navigating && Plugin.VnavPositionalFallbackEnabled &&
                Plugin.ObjectTable.LocalPlayer is { CurrentHp: > 0 } actor &&
                Plugin.TargetManager.Target is IBattleNpc { NameId: 541 } dummy &&
                dummy.GameObjectId == target && XaiverPveTarget.IsAttackable(dummy) &&
                !Plugin.Condition[ConditionFlag.Mounted] && !Plugin.Condition[ConditionFlag.InFlight])
            {
                if (ReadProviderHeadStart() is not { } providerHeadStart)
                {
                    fallback.Clear();
                    Status += "｜無法確認 BossMod 移動延遲，未啟動備援";
                    return;
                }
                fallback.Tick(Plugin.ClientState.TerritoryType, actor.GameObjectId, target, goal, now - goalAt, now,
                    actorPosition, dummy.Position, dummy.Rotation, dummy.HitboxRadius, p => isSafe.InvokeFunc(p), providerHeadStart);
                if (fallback.Status is { } detail)
                    Status = $"優先XR｜{side}｜{detail}";
            }
            else
            {
                fallback.Clear();
                if (!navigating && Plugin.VnavPositionalFallbackEnabled)
                    Status += "｜備援只在地面訓練木人旁使用";
            }
        }
        catch (Exception)
        {
            // Missing/older BossModReborn or unloaded IPC: keep Xaiver's rotation and prompts working.
            providerRetryAt = now + 1000;
            Release();
            CanHandleMovement = false;
            Status = "BossMod 身位介面未回應";
        }
    }

    private long? ReadProviderHeadStart()
    {
        var delay = Read("MoveDelay");
        return double.TryParse(delay, NumberStyles.Float, CultureInfo.CurrentCulture, out var seconds) ||
               double.TryParse(delay, NumberStyles.Float, CultureInfo.InvariantCulture, out seconds)
            ? XaiverPositionalNavFallback.ProviderHeadStart(seconds)
            : null;
    }

    private bool ConflictingRsr() => Read("FollowRSRDesiredPositional") != "False" &&
        plugin.InstalledPlugins.Any(p => p.IsLoaded &&
            (p.InternalName is "RotationSolver" or "RotationSolverReborn" ||
             string.Equals(p.Name, "Rotation Solver Reborn", StringComparison.OrdinalIgnoreCase)));

    private bool Available() => configuration.HasFunction && transient.HasFunction && aiPreset.HasFunction &&
        isSafe.HasFunction && destination.HasFunction && navigation.HasFunction && Installed;

    private string? Read(string field)
    {
        if (StockProvider)
        {
            var actual = field switch { "ForbidActions" => "AllowActions", "ManualTarget" => "ManualTarget2", "DisableObstacleMaps" => "UseObstacleMaps", _ => field };
            var raw = StockRead(actual);
            if (bool.TryParse(raw, out var b))
                return (field is "ForbidActions" or "DisableObstacleMaps" ? !b : b).ToString();
            return raw;
        }
        var values = configuration.InvokeFunc(["AIConfig", field], false);
        return values is { Count: 1 } ? values[0] : null;
    }

    private bool Set(string value)
    {
        if (value != XaiverBossModPositionalPolicy.Neutral && !CanIssue) return false;
        var messages = transient.InvokeFunc(["AIConfig", "DesiredPositional", value]);
        return messages is { Count: 0 };
    }

    internal bool WaitForAction(ulong target, XaiverPositionalNeed needed, bool movementUnresolved, long previousGcdAt, long now)
    {
        var goal = XaiverBossModPositionalPolicy.Goal(true, true, false, false, true, needed);
        if (!CanHandleMovement || goal is null || ownedTarget != target || owned != goal || !movementUnresolved)
            return false;
        if (!haveWait || cycle != previousGcdAt)
        {
            haveWait = true;
            cycle = previousGcdAt;
            waitAt = now;
        }
        return XaiverBossModPositionalPolicy.WaitForMovement(true, movementUnresolved, navigating || fallback.Active, now - goalAt, now - waitAt);
    }

    internal XaiverPositionalNeed ActiveDirection(ulong target) => CanHandleMovement && target != 0 && ownedTarget == target
        ? owned switch { "Flank" => XaiverPositionalNeed.Flank, "Rear" => XaiverPositionalNeed.Rear, _ => XaiverPositionalNeed.None }
        : XaiverPositionalNeed.None;

    private void ResetOwnership()
    {
        owned = null;
        ownedTarget = 0;
        goalAt = 0;
        navigating = false;
    }

    // A confirmed unload destroys this instance's transient state. Do not carry
    // its activation receipt, ownership or action guard over to the replacement.
    // Missing IPC alone is not proof of unload, and manual holds are user-owned.
    private void ForgetUnloadedProvider()
    {
        modernModeObserved = false;
        nativeFullPosition.ForgetProvider();
        if (!movementPrepared && !startedByXaiver && !ownsActionGuard && !ownsRsrPriority &&
            owned is null && writtenMovementMode is null)
            return;
        fallback.Clear();
        ResetOwnership();
        movementPrepared = startedByXaiver = false;
        ownsActionGuard = ownsRsrPriority = false;
        originalMovementMode = writtenMovementMode = null;
        haveWait = CanHandleMovement = false;
        nextPoll = nextIdlePoll = nextActivationPoll = providerRetryAt = 0;
        lastPolledTarget = 0;
        lastPolledGoal = activationNotice = null;
    }

    private bool Release()
    {
        fallback.Clear();
        if (owned is null) return true;
        try
        {
            var installed = ReadInstalled();
            if (installed is null) return false;
            if (installed == false)
            {
                // The provider was unloaded: its temporary overrides died with that instance.
                ForgetUnloadedProvider();
                return true;
            }
            // A temporarily unavailable endpoint is not proof our override has gone away.
            // Keep ownership so the next call can verify/clear it before targeting elsewhere.
            if (!transient.HasFunction || !configuration.HasFunction) return false;
            var current = Read("DesiredPositional");
            if (current is null || XaiverBossModPositionalPolicy.MayRestore(current, owned) &&
                (!Set(XaiverBossModPositionalPolicy.Neutral) ||
                 Read("DesiredPositional") != XaiverBossModPositionalPolicy.Neutral)) return false;
            ResetOwnership();
            return true;
        }
        catch (Exception)
        {
            // Never issue a global transient reset: it could discard another plugin's settings.
            return false;
        }
    }

    // Per-job options and framework state may suspend the bridge, but only an
    // explicit Start may lift the player's manual movement hold.
    internal void Disable()
    {
        if (StockProvider)
        {
            CanHandleMovement = false;
            Status = ReleaseStock() ? "原版 BMR｜Xaiver 身位未啟用" : "原版 BMR｜等待清除自有暫存身位";
            return;
        }
        var stopped = ReleaseStock() & StopFullMovement() & StopOwnedMovement();
        activationNotice = null;
        Status = stopped ? "未啟用" : "等待 BossMod 停止自動移動";
        CanHandleMovement = false;
        nextPoll = nextActivationPoll = 0;
    }

    internal string ProviderId => providerId;
    internal bool TryReleaseForSwitch()
    {
        fallback.Clear();
        CanHandleMovement = false;
        if (StockProvider) return ReleaseStock() & ReleaseNativeFullPosition();
        return ReleaseStock() & StopFullMovement() & StopOwnedMovement();
    }

    public void Dispose() => TryReleaseForSwitch();
}


/// <summary>One exact loaded provider; identity must be proved for the namespaced fork.</summary>
internal static class XaiverBossModRoute
{
    internal const string Original = "BossModReborn";
    internal const string Fork = "XaiverBossModReborn";
    internal static string Name(string id, string old) => id switch
    {
        Original when old.StartsWith("BossMod.", StringComparison.Ordinal) => old,
        Fork when old.StartsWith("BossMod.", StringComparison.Ordinal) => Fork + old["BossMod".Length..],
        _ => throw new ArgumentOutOfRangeException(nameof(id)),
    };
    internal static string Command(string id, bool ai) => id switch
    {
        Original => ai ? "/bmrai" : "/bmr",
        Fork => ai ? "/xbmrai" : "/xbmr",
        _ => throw new ArgumentOutOfRangeException(nameof(id)),
    };

    internal static bool? Loaded(IDalamudPluginInterface pi, string id)
    {
        try
        {
            var count = pi.InstalledPlugins.Count(p => p.IsLoaded && p.InternalName == id);
            if (count == 0) return false;
            if (count != 1) return null;
            if (id == Original) return true;
            if (id != Fork) return null;
            var identity = pi.GetIpcSubscriber<string>(Fork + ".Provider.Identity");
            return identity.HasFunction && identity.InvokeFunc() == Fork ? true : null;
        }
        catch { return null; }
    }

    internal static bool AbsentConfirmed(IDalamudPluginInterface pi)
    {
        try { return !pi.InstalledPlugins.Any(p => p.IsLoaded && p.InternalName is Original or Fork); }
        catch { return false; }
    }
    internal static string? Resolve(IDalamudPluginInterface pi)
    {
        try
        {
            var candidates = pi.InstalledPlugins.Where(p => p.IsLoaded && p.InternalName is Original or Fork)
                .Select(p => p.InternalName).ToArray();
            if (candidates.Length != 1 || Loaded(pi, candidates[0]) != true) return null;
            var confirmed = pi.InstalledPlugins.Where(p => p.IsLoaded && p.InternalName is Original or Fork)
                .Select(p => p.InternalName).ToArray();
            return confirmed.Length == 1 && confirmed[0] == candidates[0] ? candidates[0] : null;
        }
        catch { return null; }
    }
}

/// <summary>Switch provider only after cleanup of the exact previous namespace. Never carry a claim across IDs.</summary>
internal sealed class XaiverBossModPositionBridge(IDalamudPluginInterface pi) : IDisposable
{
    private XaiverBossModProviderSession? session;
    private XaiverStockBmrActionHold? stockActionHold;
    private string? lastProvider;
    private bool requireRearm, manualHold, forkIdentityInterrupted;
    internal readonly record struct EncounterHints(float? Raidwide, float? Tankbuster, bool? CurrentPositionSafe);

    private XaiverBossModProviderSession? Current()
    {
        var selected = XaiverBossModRoute.Resolve(pi);
        if (session is not null && (selected != session.ProviderId || forkIdentityInterrupted))
        {
            // Unknown/overlap cannot authorize new commands. Clean only an exact known existing
            // provider (or confirm it has unloaded). Retain receipts on an identity/IPC gap.
            var previous = session.ProviderId;
            var loaded = XaiverBossModRoute.Loaded(pi, previous);
            if (loaded is null)
            {
                if (previous == XaiverBossModRoute.Fork) { forkIdentityInterrupted = true; requireRearm = true; }
                return null;
            }
            if (!session.TryReleaseForSwitch()) return null;
            session = null;
            forkIdentityInterrupted = false;
            if (loaded == true || selected is not null && selected != previous) requireRearm = true;
        }
        if (selected is null) return null;
        if (session is null)
        {
            if (lastProvider is not null && lastProvider != selected) requireRearm = true;
            try
            {
                session = new(pi, selected);
                lastProvider = selected;
            }
            catch { return null; }
        }
        return session;
    }

    internal string? ProviderId => Current()?.ProviderId;
    internal bool Installed => Current() is not null;
    internal bool ProviderAbsentConfirmed => XaiverBossModRoute.AbsentConfirmed(pi);
    internal bool StockProvider => Current()?.StockProvider == true;
    internal bool FullMovementAvailable => Current()?.FullMovementAvailable == true;
    internal bool CanHandleMovement => !requireRearm && !manualHold && Current()?.CanHandleMovement == true && !requireRearm;
    internal string Status => Current() is not { } s ? "BMR 未載入、識別未驗證或兩套同時載入；不接管" :
        requireRearm ? "BMR 來源已切換，請重新選擇 AI 身位" : s.Status;
    internal bool? ReadDisplayOption(string field)
    {
        if (Current() is not { } s) return null;
        var result = s.ReadDisplayOption(field);
        return XaiverBossModRoute.Resolve(pi) == s.ProviderId ? result : null;
    }
    internal bool TryWriteDisplayOption(string field, bool value) => Current()?.TryWriteDisplayOption(field, value) == true;
    internal bool TryWritePanelField(string field, string value) => Current()?.TryWritePanelField(field, value) == true;
    internal bool TrySetPanelPreset(string name) => Current()?.TrySetPanelPreset(name) == true;
    internal int ReadExternalActionBlock(ulong actor, uint action, ulong target)
    {
        if (Current() is not { } s) return 0;
        var result = s.ReadExternalActionBlock(actor, action, target);
        return XaiverBossModRoute.Resolve(pi) == s.ProviderId ? result : 0;
    }
    internal bool ReadStockActionHold(Func<XaiverStockBmrActionHold.Scope?> scope, Func<long> now)
    {
        try
        {
            if (XaiverBossModRoute.Resolve(pi) != XaiverBossModRoute.Original) return false;
            stockActionHold ??= new(pi);
            return stockActionHold.ShouldHold(scope, now);
        }
        catch { return false; }
    }
    internal float? ReadProactiveRaidwide()
    {
        if (Current() is not { } s) return null;
        var result = s.ReadProactiveRaidwide();
        return XaiverBossModRoute.Resolve(pi) == s.ProviderId ? result : null;
    }
    internal float? ReadProactiveLocalTankbuster()
    {
        if (Current() is not { } s) return null;
        var result = s.ReadProactiveLocalTankbuster();
        return XaiverBossModRoute.Resolve(pi) == s.ProviderId ? result : null;
    }
    internal EncounterHints ReadEncounterHints(Vector3? position)
    {
        if (Current() is not { } s) return default;
        var result = s.ReadEncounterHints(position);
        return XaiverBossModRoute.Resolve(pi) == s.ProviderId ? result : default;
    }
    internal bool ReadPanel(string[] keys, Dictionary<string, string> values, out string? preset, out Vector3? goal)
    {
        if (Current() is { } s && s.ReadPanel(keys, values, out preset, out goal) &&
            XaiverBossModRoute.Resolve(pi) == s.ProviderId) return true;
        values.Clear(); preset = null; goal = null; return false;
    }
    internal bool EnsureAutoMovement(long now) => Current() is { } s && !requireRearm && !manualHold && s.EnsureAutoMovement(now);
    internal bool UpdateFullMovement(uint job, bool allowed, long now) => Current() is { } s && !requireRearm && !manualHold && s.UpdateFullMovement(job, allowed, now);
    internal bool StopFullMovement() { var s = Current(); return s?.StopFullMovement() ?? session is null; }
    internal bool StopFullFromPanel() { manualHold = true; return Current()?.StopFullFromPanel() ?? session is null; }
    internal void OnManualMovementStopped() { manualHold = true; Current()?.OnManualMovementStopped(); }
    internal void AllowExplicitRestart()
    {
        if (Current() is not { } s) return;
        requireRearm = manualHold = false;
        s.AllowExplicitRestart();
    }
    internal bool StartFromPanel(long now)
    {
        if (Current() is not { } s) return false;
        requireRearm = manualHold = false;
        return s.StartFromPanel(now);
    }
    internal void Offer(string? goal, ulong target, Vector3 actorPosition, long now, string idle = "等待戰鬥與需要走位的技能")
    {
        if (Current() is not { } s || requireRearm || manualHold) return;
        s.Offer(goal, target, actorPosition, now, idle);
    }
    internal bool WaitForAction(ulong target, XaiverPositionalNeed needed, bool unresolved, long previousGcdAt, long now) =>
        Current() is { } s && !requireRearm && !manualHold && s.WaitForAction(target, needed, unresolved, previousGcdAt, now);
    internal XaiverPositionalNeed ActiveDirection(ulong target) => Current() is { } s && !requireRearm && !manualHold ? s.ActiveDirection(target) : XaiverPositionalNeed.None;
    internal void Disable() => Current()?.Disable();
    public void Dispose() { session?.TryReleaseForSwitch(); session = null; }
}

/// <summary>Read-only IPC wrapper. A caller may pin a provider across multi-field sampling.</summary>
internal sealed class XaiverBossModReadGate<T>(IDalamudPluginInterface pi, string name, Func<string?> provider)
{
    private ICallGateSubscriber<T>? original, fork;
    private ICallGateSubscriber<T>? Gate(string? id)
    {
        if (id is null || XaiverBossModRoute.Resolve(pi) != id) return null;
        return id == XaiverBossModRoute.Fork
            ? fork ??= pi.GetIpcSubscriber<T>(XaiverBossModRoute.Name(id, name))
            : original ??= pi.GetIpcSubscriber<T>(name);
    }
    internal bool HasFunction { get { try { return Gate(provider())?.HasFunction == true; } catch { return false; } } }
    internal T InvokeFunc()
    {
        var id = provider();
        var gate = Gate(id);
        if (gate?.HasFunction != true) throw new InvalidOperationException("BMR provider unavailable");
        var value = gate.InvokeFunc();
        if (XaiverBossModRoute.Resolve(pi) != id) throw new InvalidOperationException("BMR provider changed");
        return value;
    }
}
