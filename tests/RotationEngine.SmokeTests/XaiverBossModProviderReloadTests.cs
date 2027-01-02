using System.Numerics;
using Dalamud.Plugin;
using Dalamud.Plugin.Ipc;
using Xaiver.Dalamud;
using XaiverRotation.Engine;

namespace XaiverRotation.SmokeTests;

internal static class XaiverBossModProviderReloadTests
{
    private sealed class Provider : IDalamudPluginInterface
    {
        private readonly Dictionary<string, object> gates;
        internal Provider()
        {
            gates = new()
            {
                ["BossMod.Configuration"] = new Gate<List<string>, bool, List<string>>((args, _) =>
                {
                    if (args.Count == 2) return Fields.TryGetValue(args[1], out var field) ? [field] : [];
                    if (args[1] == "MovementMode") PersistentModeWrites++;
                    Fields[args[1]] = args[2];
                    return [];
                }),
                ["BossMod.Configuration.SetTransient"] = new Gate<List<string>, List<string>>(args =>
                {
                    if (args[1] == "MovementMode") TransientModeWrites++;
                    if (!(DropGoalWrite && args[1] == "DesiredPositional")) Fields[args[1]] = args[2];
                    return [];
                }),
                ["BossMod.AI.GetPreset"] = new Gate<string>(() => ""),
                ["BossMod.AI.SetPreset"] = new Gate<string, object>(_ => new()),
                ["BossMod.Presets.Get"] = new Gate<string, string?>(_ => null),
                ["BossMod.AI.IsNavigating"] = new Gate<bool>(() => Navigating),
                ["BossMod.AI.GetMovementMode"] = new Gate<string>(() => ModeOverride ?? Fields["MovementMode"]) { HasFunction = false },
                ["BossMod.AI.IsMovementModeOverridden"] = new Gate<bool>(() => ModeOverride != null) { HasFunction = false },
                ["BossMod.AI.ExternalMovement.Version"] = new Gate<int>(() => 1) { HasFunction = false },
                ["BossMod.AI.ExternalMovement.TryStart"] = new Gate<Guid, bool>(claim =>
                {
                    FullStartCalls++;
                    if (ForeignFull || FullClaim != Guid.Empty) return false;
                    FullClaim = claim;
                    return true;
                }),
                ["BossMod.AI.ExternalMovement.Refresh"] = new Gate<Guid, bool>(claim =>
                {
                    FullRefreshCalls++;
                    return !ForeignFull && FullClaim == claim;
                }),
                ["BossMod.AI.ExternalMovement.Stop"] = new Gate<Guid, int>(claim =>
                {
                    FullStopCalls++;
                    if (ForeignFull || FullClaim != claim) return 0;
                    FullClaim = Guid.Empty;
                    return 1;
                }),
                ["BossMod.Hints.GetExternalActionBlockReason"] = new Gate<ulong, uint, ulong, int>((actor, action, target) =>
                    BlockFault ? throw new InvalidOperationException("provider disconnected") :
                    actor == 123 && action == 222 && target == 321 ? BlockAnswer : 0),
                ["BossMod.Hints.IsPositionSafe"] = new Gate<Vector3, bool>(position => position != UnsafePosition),
                ["BossMod.Hints.NextRaidwideDamageIn"] = new Gate<float>(() => ForecastTypedRaidwide),
                ["BossMod.HasActiveModule"] = new Gate<bool>(() => ForecastActive),
                ["BossMod.Timeline.NextRaidwideIn"] = new Gate<float>(() => ForecastTimelineRaidwide),
                ["BossMod.Hints.NextDamageIn"] = new Gate<float>(() => ForecastGeneralSamples.Count > 0 ? ForecastGeneralSamples.Dequeue() : ForecastGeneralDamage),
                ["BossMod.Hints.NextDamageType"] = new Gate<int>(() => ForecastDamageTypes.Count > 0 ? ForecastDamageTypes.Dequeue() : 0),
                ["BossMod.Hints.NextTankbusterDamageIn"] = new Gate<float>(() => ForecastTypedBuster),
                ["BossMod.Hints.PredictedDamagePlayers"] = new Gate<ulong>(() =>
                    ForecastRecipientSamples.Count > 0 ? ForecastRecipientSamples.Dequeue() : ForecastRecipients),
                ["BossMod.Config.Get"] = new Gate<string, string?>(path => Fields.GetValueOrDefault(path[3..])) { HasFunction = false },
                ["BossMod.Config.SetTemporary"] = new Gate<string, string, string, bool>((owner,path,value)=>
                {
                    if (path != "ai.DesiredPositional" || NativePreferenceOwner != null) return false;
                    NativePreferenceOwner = owner; NativePreferenceValue = value; NativePreferenceWrites++;
                    Fields["DesiredPositional"] = value; return true;
                }) { HasFunction = false },
                ["BossMod.Config.ClearTemporary"] = new Gate<string, int>(owner=>
                {
                    if (NativePreferenceOwner != owner) return 0;
                    NativePreferenceClears++;
                    if (Fields["DesiredPositional"] == NativePreferenceValue) Fields["DesiredPositional"] = "Any";
                    NativePreferenceOwner = null; NativePreferenceValue = null; return 1;
                }) { HasFunction = false },
                ["BossMod.Hints.ForbiddenZonesCount"] = new Gate<int>(()=>ForbiddenCount),
                ["BossMod.Hints.SpecialModeType"] = new Gate<int>(()=>SpecialMode),
                ["BossMod.Movement.IsMoveRequested"] = new Gate<bool>(()=>MoveRequested),
                ["BossMod.Hints.RecommendedPositional"] = new Gate<int>(()=>0) { HasFunction = false },
                ["BossMod.AI.NaviTargetPos"] = new Gate<Vector3?>(() => Destination)
            };
            ResetConfiguration();
        }

        internal void EnableStock()
        {
            ((Gate<string, string?>)gates["BossMod.Config.Get"]).HasFunction = true;
            ((Gate<string, string, string, bool>)gates["BossMod.Config.SetTemporary"]).HasFunction = true;
            ((Gate<string, int>)gates["BossMod.Config.ClearTemporary"]).HasFunction = true;
            ((Gate<int>)gates["BossMod.Hints.RecommendedPositional"]).HasFunction = true;
            SetModernModeAvailable(true, true);
            Fields["AllowActions"] = "false";
        }

        internal void EnableFullContract() =>
            ((Gate<int>)gates["BossMod.AI.ExternalMovement.Version"]).HasFunction = true;
        internal string? ModeOverride { get; set; }
        internal void SetModernModeAvailable(bool mode, bool overridden)
        {
            ((Gate<string>)gates["BossMod.AI.GetMovementMode"]).HasFunction = mode;
            ((Gate<bool>)gates["BossMod.AI.IsMovementModeOverridden"]).HasFunction = overridden;
        }
        internal bool ForecastActive { get; set; }
        internal float ForecastTypedRaidwide { get; set; } = -1;
        internal float ForecastTimelineRaidwide { get; set; } = -1;
        internal float ForecastGeneralDamage { get; set; } = -1;
        internal Queue<int> ForecastDamageTypes { get; } = [];
        internal float ForecastTypedBuster { get; set; } = -1;
        internal ulong ForecastRecipients { get; set; }
        internal Queue<float> ForecastGeneralSamples { get; } = [];
        internal Queue<ulong> ForecastRecipientSamples { get; } = [];
        internal void SetRecipientEndpoint(bool available) =>
            ((Gate<ulong>)gates["BossMod.Hints.PredictedDamagePlayers"]).HasFunction = available;
        internal bool BlockFault { get; set; }
        internal int BlockAnswer { get; set; }
        internal void EnableActionBlock() =>
            ((Gate<ulong, uint, ulong, int>)gates["BossMod.Hints.GetExternalActionBlockReason"]).HasFunction = true;
        internal bool ForeignFull { get; set; }
        internal Guid FullClaim { get; set; }
        internal int FullStartCalls { get; private set; }
        internal int FullRefreshCalls { get; private set; }
        internal int FullStopCalls { get; private set; }
        internal int PersistentModeWrites { get; private set; }
        internal int TransientModeWrites { get; private set; }
        internal string? NativePreferenceOwner, NativePreferenceValue;
        internal int NativePreferenceWrites, NativePreferenceClears, ForbiddenCount, SpecialMode;
        internal bool MoveRequested;
        internal void SetForbiddenAvailable(bool available) =>
            ((Gate<int>)gates["BossMod.Hints.ForbiddenZonesCount"]).HasFunction = available;
        internal bool Loaded { get; set; } = true;
        internal bool PluginListFault { get; set; }
        internal bool Navigating { get; set; }
        internal bool DropGoalWrite { get; set; }
        internal Vector3? UnsafePosition { get; set; }
        internal Vector3? Destination { get; set; }
        internal Dictionary<string, string> Fields { get; } = [];
        internal void ResetConfiguration()
        {
            Fields["ForbidMovement"] = "False";
            Fields["FollowSlot"] = "0";
            Fields["FollowTarget"] = "True";
            Fields["FocusTargetMaster"] = "False";
            Fields["DesiredPositional"] = "Any";
            Fields["MovementMode"] = "PositionalOnly";
            Fields["ForbidActions"] = "False";
            Fields["FollowRSRDesiredPositional"] = "True";
        }
        internal void SetTransientAvailable(bool available) =>
            ((Gate<List<string>, List<string>>)gates["BossMod.Configuration.SetTransient"]).HasFunction = available;
        public IEnumerable<ReplayPlugin> InstalledPlugins => PluginListFault
            ? throw new InvalidOperationException("plugin list temporarily unavailable")
            : [new(Loaded, "BossModReborn", "BossMod Reborn"), new(true, "RotationSolverReborn", "Rotation Solver Reborn")];
        public ICallGateSubscriber<R> GetIpcSubscriber<R>(string key) => (ICallGateSubscriber<R>)gates[key];
        public ICallGateSubscriber<T, R> GetIpcSubscriber<T, R>(string key) => (ICallGateSubscriber<T, R>)gates[key];
        public ICallGateSubscriber<T, U, R> GetIpcSubscriber<T, U, R>(string key) => (ICallGateSubscriber<T, U, R>)gates[key];
        public ICallGateSubscriber<T, U, V, R> GetIpcSubscriber<T, U, V, R>(string key) => (ICallGateSubscriber<T, U, V, R>)gates[key];
    }

    private sealed class DualProvider : IDalamudPluginInterface
    {
        internal Provider Original { get; } = new();
        internal Provider Fork { get; } = new();
        internal bool OriginalLoaded = true, ForkLoaded, Unknown;
        internal string Identity = XaiverBossModRoute.Fork;
        internal DualProvider() { Original.EnableFullContract(); Fork.EnableFullContract(); }
        public IEnumerable<ReplayPlugin> InstalledPlugins => Unknown ? throw new InvalidOperationException() :
            [new(OriginalLoaded, XaiverBossModRoute.Original, "Original"), new(ForkLoaded, XaiverBossModRoute.Fork, "Fork")];
        private Provider For(string key) => key.StartsWith(XaiverBossModRoute.Fork + ".") ? Fork : Original;
        private string Old(string key) => key.StartsWith(XaiverBossModRoute.Fork + ".") ? "BossMod" + key[XaiverBossModRoute.Fork.Length..] : key;
        public ICallGateSubscriber<R> GetIpcSubscriber<R>(string key) =>
            key == XaiverBossModRoute.Fork + ".Provider.Identity" ? (ICallGateSubscriber<R>)(object)new Gate<string>(()=>Identity) :
            For(key).GetIpcSubscriber<R>(Old(key));
        public ICallGateSubscriber<T,R> GetIpcSubscriber<T,R>(string key) => For(key).GetIpcSubscriber<T,R>(Old(key));
        public ICallGateSubscriber<T,U,R> GetIpcSubscriber<T,U,R>(string key) => For(key).GetIpcSubscriber<T,U,R>(Old(key));
        public ICallGateSubscriber<T,U,V,R> GetIpcSubscriber<T,U,V,R>(string key) => For(key).GetIpcSubscriber<T,U,V,R>(Old(key));
    }

    private static void CheckDualProviders(Action<bool,string> require)
    {
        var both = new DualProvider();
        both.Original.ForecastActive = both.Fork.ForecastActive = true;
        both.Original.ForecastTypedRaidwide = 4; both.Fork.ForecastTypedRaidwide = 8;
        using var bridge = new XaiverBossModPositionBridge(both);
        require(bridge.ProviderId == XaiverBossModRoute.Original && bridge.ReadProactiveRaidwide() == 4, "exact original read");
        require(XaiverBossModRoute.Command(XaiverBossModRoute.Fork, true) == "/xbmrai" &&
            XaiverBossModRoute.Command(XaiverBossModRoute.Original, false) == "/bmr", "exact command namespace");
        var observed = XaiverBossModRoute.Original;
        var read = new XaiverBossModReadGate<float>(both, "BossMod.Hints.NextRaidwideDamageIn", () => observed);
        require(read.HasFunction && read.InvokeFunc() == 4, "read-only route pinned to original");
        require(bridge.UpdateFullMovement(20, true, 1000) && both.Original.FullClaim != Guid.Empty &&
            both.Fork.FullClaim == Guid.Empty, "claim only original");
        var claim = both.Original.FullClaim;
        both.ForkLoaded = true;
        require(!read.HasFunction, "read-only gate unavailable during overlap");
        require(!bridge.Installed && !bridge.ProviderAbsentConfirmed && bridge.ReadProactiveRaidwide() == null && !bridge.UpdateFullMovement(20, true, 1250) &&
            both.Original.FullStopCalls == 1 && both.Original.FullClaim == Guid.Empty && both.Fork.FullStartCalls == 0,
            "overlap must release exact original and never route new IPC");
        both.OriginalLoaded = false;
        require(!read.HasFunction, "pinned sample cannot silently switch source");
        observed = XaiverBossModRoute.Fork;
        require(read.HasFunction && read.InvokeFunc() == 8, "explicit next sample reads fork");
        require(bridge.ProviderId == XaiverBossModRoute.Fork && bridge.ReadProactiveRaidwide() == 8 &&
            !bridge.UpdateFullMovement(20, true, 1500) && both.Fork.FullStartCalls == 0, "switch requires explicit rearm");
        bridge.AllowExplicitRestart();
        require(bridge.UpdateFullMovement(20, true, 1750) && both.Fork.FullClaim != Guid.Empty &&
            both.Fork.FullClaim != claim && both.Original.FullClaim == Guid.Empty, "fresh fork lease");
        require(bridge.TryWritePanelField("FollowSlot", "2") && both.Fork.Fields["FollowSlot"] == "2" &&
            both.Original.Fields["FollowSlot"] == "0", "write only fork");
        both.Identity = "unexpected";
        require(!bridge.Installed && bridge.ReadProactiveRaidwide() is null &&
            !bridge.TryWritePanelField("FollowSlot", "3") && both.Fork.Fields["FollowSlot"] == "2" &&
            both.Fork.FullClaim != Guid.Empty, "identity ambiguity must not use lease endpoint");
        both.Identity = XaiverBossModRoute.Fork;
        both.OriginalLoaded = true;
        require(!bridge.Installed && both.Fork.FullStopCalls == 1 && both.Original.FullStopCalls == 1,
            "release exact fork on overlap");
        both.ForkLoaded = false; both.Unknown = true;
        require(!bridge.Installed && !bridge.ProviderAbsentConfirmed && !bridge.TryWritePanelField("FollowSlot", "4"), "unknown plugin inventory");
        both.Unknown = false;
        require(bridge.ProviderId == XaiverBossModRoute.Original && !bridge.UpdateFullMovement(20, true, 2000),
            "no transfer to original");
        Console.WriteLine("PASS: original/fork BMR identities, reads, writes, overlap cleanup, unknown inventory and fresh claims");
    }

    public static void Run()
    {
        static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }

        CheckDualProviders(Require);
        var stockProvider = new Provider();
        stockProvider.EnableStock();
        using (var stockBridge = new XaiverBossModPositionBridge(stockProvider))
        {
            var commandCount = Plugin.MovementCommands.Count;
            Require(stockBridge.StockProvider && !stockBridge.EnsureAutoMovement(1000) &&
                !stockBridge.StartFromPanel(1001) && !stockBridge.TryWritePanelField("MovementMode", "Full"),
                "stock provider must not auto-start or write persistent mode");
            stockBridge.Disable();
            Require(Plugin.MovementCommands.Count == commandCount, "stock provider must not issue native movement commands");
            Require(!stockBridge.CanHandleMovement, "stock provider must not promise path ownership");
        }

        var provider = new Provider();
        using var bridge = new XaiverBossModPositionBridge(provider);
        provider.PluginListFault = true;
        Require(!bridge.Installed && !bridge.EnsureAutoMovement(0),
            "Plugin list failure cannot authorize new movement.");
        provider.PluginListFault = false;
        provider.BlockAnswer = 3;
        Require(bridge.ReadExternalActionBlock(123, 222, 321) == 0, "missing endpoint preserves existing actions");
        provider.EnableActionBlock();
        Require(bridge.ReadExternalActionBlock(123, 222, 321) == 3, "passes exact actor, adjusted action, target to BMR");
        // Same live adapter: each native veto is current evidence, then
        // promptly released by the same provider. Do not recreate the bridge.
        foreach (int currentVeto in new[] {1, 2, 3, 4, 5})
        {
            provider.BlockAnswer = currentVeto;
            Require(bridge.ReadExternalActionBlock(123, 222, 321) == currentVeto, "same-session BMR veto preserved");
            provider.BlockAnswer = 0;
            Require(bridge.ReadExternalActionBlock(123, 222, 321) == 0, "BMR veto clears on same session, no stale latch");
        }
        provider.BlockAnswer = 3;
        Require(bridge.ReadExternalActionBlock(124, 222, 321) == 0, "other actor does not block");
        provider.BlockAnswer = 99;
        Require(bridge.ReadExternalActionBlock(123, 222, 321) == 0, "unknown reason must not block");
        provider.BlockFault = true;
        Require(bridge.ReadExternalActionBlock(123, 222, 321) == 0, "IPC failure must not freeze submission");
        provider.BlockFault = false;
        Require(bridge.EnsureAutoMovement(1000), $"First instance should start with the movement-only guard. {bridge.Status} installed={bridge.Installed}");
        bridge.Offer("Rear", 541, default, 1000);
        Require(bridge.CanHandleMovement && provider.Fields["DesiredPositional"] == "Rear" &&
            provider.Fields["ForbidActions"] == "True" && provider.Fields["FollowRSRDesiredPositional"] == "False",
            "First provider should accept the exact goal with the action guard and XR priority enabled.");

        provider.PluginListFault = true;
        Require(!bridge.EnsureAutoMovement(1100) && !bridge.CanHandleMovement &&
            provider.Fields["DesiredPositional"] == "Rear" && Plugin.MovementCommands.SequenceEqual([true]),
            "Unknown plugin list must pause ownership use without forgetting the active provider.");
        provider.PluginListFault = false;
        Require(bridge.EnsureAutoMovement(1110) && Plugin.MovementCommands.SequenceEqual([true]),
            "List recovery must recheck immediately without restarting the provider.");

        provider.SetTransientAvailable(false);
        bridge.Offer("Flank", 541, default, 1150);
        Require(!bridge.CanHandleMovement && provider.Fields["DesiredPositional"] == "Rear" &&
            Plugin.MovementCommands.SequenceEqual([true]), "A temporary IPC gap must not be treated as a provider unload.");
        provider.SetTransientAvailable(true);

        provider.Loaded = false;
        Require(!bridge.EnsureAutoMovement(1160) && !bridge.CanHandleMovement && Plugin.MovementCommands.SequenceEqual([true]),
            "Confirmed unload must invalidate the old activation receipt without issuing a stop to a dead provider.");

        provider.Loaded = true;
        provider.ResetConfiguration();
        Require(bridge.EnsureAutoMovement(1200), "The new provider should go through complete guarded activation, with no old throttle.");
        bridge.Offer("Rear", 541, default, 1200);
        Require(bridge.CanHandleMovement && provider.Fields["DesiredPositional"] == "Rear" &&
            provider.Fields["ForbidActions"] == "True" && provider.Fields["FollowRSRDesiredPositional"] == "False" &&
            Plugin.MovementCommands.SequenceEqual([true, true]),
            "Reload should reacquire guards, start the new provider and send the same target/side when ready.");

        provider.Fields["FollowSlot"] = "2";
        bridge.Offer("Flank", 541, default, 1350);
        Require(!bridge.CanHandleMovement && provider.Fields["DesiredPositional"] == "Any" &&
            provider.Fields["FollowSlot"] == "2" && Plugin.MovementCommands.SequenceEqual([true, true]),
            "A live follow-slot change must withdraw the XR goal without altering foreign settings.");
        provider.Fields["FollowSlot"] = "0";
        provider.Fields["FocusTargetMaster"] = "True";
        bridge.Offer("Rear", 541, default, 1500);
        Require(!bridge.CanHandleMovement && provider.Fields["DesiredPositional"] == "Any" &&
            provider.Fields["FocusTargetMaster"] == "True",
            "Live focus-target following must also prevent XR goals.");
        provider.Fields["FocusTargetMaster"] = "False";
        bridge.Offer("Rear", 541, default, 1650);
        Require(bridge.CanHandleMovement && provider.Fields["DesiredPositional"] == "Rear",
            "Once self-follow is restored, confirm and reissue the current goal.");
        Console.WriteLine("PASS: actual BossMod bridge honors live manual follow changes.");

        bridge.OnManualMovementStopped();
        provider.Loaded = false;
        bridge.Offer(null, 0, default, 1750);
        provider.Loaded = true;
        provider.ResetConfiguration();
        Require(!bridge.EnsureAutoMovement(2000) && Plugin.MovementCommands.SequenceEqual([true, true]),
            "Provider reload must not remove an explicit manual movement hold.");
        CheckPanelRearm(Require);
        CheckManualHoldThroughJobChange(Require);
        CheckRepeatRearGoal(Require);
        CheckNativeDisplayControls(Require);
        CheckMovementLease(Require);
        CheckOwnedFull(Require);
        CheckEffectiveMode(Require);
        CheckProactiveRaidwide(Require);
        CheckProactiveLocalTankbuster(Require);
        Console.WriteLine("PASS: actual BossMod bridge re-activates after a confirmed unload without treating an IPC gap as one.");
    }

    private static void CheckProactiveRaidwide(Action<bool, string> require)
    {
        var provider = new Provider();
        using var bridge = new XaiverBossModPositionBridge(provider);
        provider.ForecastTypedRaidwide = 4;
        provider.ForecastTimelineRaidwide = 3;
        require(bridge.ReadProactiveRaidwide() == null, "Inactive BMR module is not a mitigation source.");
        provider.ForecastActive = true;
        require(bridge.ReadProactiveRaidwide() == 3, "Earliest verified timeline/typed raidwide is selected.");
        provider.ForecastGeneralDamage = 2;
        provider.ForecastDamageTypes.Enqueue(2);
        provider.ForecastDamageTypes.Enqueue(2);
        require(bridge.ReadProactiveRaidwide() == 2, "Consistent exact raidwide general event may win.");
        provider.ForecastDamageTypes.Enqueue(2);
        provider.ForecastDamageTypes.Enqueue(1);
        require(bridge.ReadProactiveRaidwide() == 3, "Changed type cannot become a raidwide.");
        provider.ForecastTypedRaidwide = float.NaN;
        provider.ForecastTimelineRaidwide = 0;
        provider.ForecastDamageTypes.Enqueue(1);
        provider.ForecastDamageTypes.Enqueue(1);
        require(bridge.ReadProactiveRaidwide() == null, "Tankbuster/general/zero/invalid evidence cannot be raidwide.");
        provider.ForecastDamageTypes.Enqueue(3);
        provider.ForecastDamageTypes.Enqueue(3);
        require(bridge.ReadProactiveRaidwide() == null, "Shared damage is not automatically a raidwide.");
        provider.Loaded = false;
        require(bridge.ReadProactiveRaidwide() == null, "Provider unload invalidates proactive prediction.");
        Console.WriteLine("PASS: proactive mitigation reads active BMR raidwide with exact type and timer, never generic tankbuster/shared.");
    }

    private static void CheckProactiveLocalTankbuster(Action<bool, string> require)
    {
        var providers = new DualProvider();
        using var bridge = new XaiverBossModPositionBridge(providers);
        var provider = providers.Original;
        provider.ForecastGeneralDamage = 2.5f;
        provider.ForecastTypedBuster = 2.5f;
        provider.ForecastRecipients = 1;
        require(bridge.ReadProactiveLocalTankbuster() is null, "No active module means no self buster.");
        provider.ForecastActive = true;
        Sample(1, 1);
        require(bridge.ReadProactiveLocalTankbuster() == 2.5f, "Paired BMR buster explicitly includes local party slot 0.");
        provider.ForecastRecipients = 2;
        Sample(1, 1);
        require(bridge.ReadProactiveLocalTankbuster() is null, "Co-tank only does not authorize self mitigation.");
        provider.ForecastRecipients = 0;
        Sample(1, 1);
        require(bridge.ReadProactiveLocalTankbuster() is null, "Empty/unknown mask does not authorize mitigation.");
        provider.ForecastRecipients = 3;
        Sample(1, 1);
        require(bridge.ReadProactiveLocalTankbuster() == 2.5f, "Two-target buster includes local actor, not an inferred MT/ST role.");
        Sample(2, 2);
        require(bridge.ReadProactiveLocalTankbuster() is null, "Earlier raidwide mask cannot combine with later typed buster.");
        Sample(1, 2);
        require(bridge.ReadProactiveLocalTankbuster() is null, "Changing damage type invalidates the pair.");
        Sample(1, 1);
        provider.ForecastRecipientSamples.Enqueue(1);
        provider.ForecastRecipientSamples.Enqueue(3);
        require(bridge.ReadProactiveLocalTankbuster() is null, "Changing recipient mask invalidates the pair.");
        Sample(1, 1);
        provider.ForecastGeneralSamples.Enqueue(2.5f);
        provider.ForecastGeneralSamples.Enqueue(2.1f);
        require(bridge.ReadProactiveLocalTankbuster() is null, "Changing activation invalidates the pair.");
        provider.ForecastTypedBuster = 4;
        Sample(1, 1);
        require(bridge.ReadProactiveLocalTankbuster() is null, "Typed timing mismatch invalidates the pair.");
        provider.ForecastTypedBuster = float.MaxValue;
        Sample(1, 1);
        require(bridge.ReadProactiveLocalTankbuster() is null, "Unknown typed timer is not a self hit.");
        provider.ForecastTypedBuster = 2.5f;
        provider.SetRecipientEndpoint(false);
        Sample(1, 1);
        require(bridge.ReadProactiveLocalTankbuster() is null, "A missing mask endpoint must fail closed.");
        providers.ForkLoaded = true;
        require(bridge.ReadProactiveLocalTankbuster() is null, "Dual loaded providers must fail closed.");
        providers.OriginalLoaded = false;
        provider = providers.Fork;
        provider.ForecastActive = true;
        provider.ForecastGeneralDamage = 2;
        provider.ForecastTypedBuster = 2;
        provider.ForecastRecipients = 1;
        Sample(1, 1);
        require(bridge.ReadProactiveLocalTankbuster() == 2, "Namespaced verified fork provides the identical paired contract.");
        providers.Identity = "wrong-provider";
        require(bridge.ReadProactiveLocalTankbuster() is null, "Wrong namespaced identity cannot provide a self buster.");
        Console.WriteLine("PASS: live BMR bridge only accepts stable, same-event local-recipient tankbuster predictions from one verified loaded provider.");

        void Sample(int first, int second)
        {
            provider.ForecastDamageTypes.Enqueue(first);
            provider.ForecastDamageTypes.Enqueue(second);
        }
    }

    private static void CheckEffectiveMode(Action<bool, string> require)
    {
        Plugin.MovementCommands.Clear();
        var provider = new Provider();
        provider.SetModernModeAvailable(true, true);
        provider.ModeOverride = "Full";
        using var bridge = new XaiverBossModPositionBridge(provider);
        require(!bridge.EnsureAutoMovement(1000) && Plugin.MovementCommands.Count == 0,
            "Known external Full override must not activate a proposed positional route.");
        provider.ModeOverride = null;
        require(bridge.EnsureAutoMovement(2000), "Confirmed effective PositionalOnly may activate.");
        bridge.Offer("Rear", 541, default, 2000);
        require(bridge.CanHandleMovement && provider.Fields["DesiredPositional"] == "Rear",
            "Modern provider must accept positional goal under effective positional mode.");
        provider.SetModernModeAvailable(false, false);
        bridge.Offer("Rear", 541, default, 2200);
        require(!bridge.CanHandleMovement && Plugin.MovementCommands.SequenceEqual([true]),
            "Previously observed modern endpoint gap cannot fall back or issue a stop.");
        provider.SetModernModeAvailable(true, true);
        provider.ModeOverride = "Full";
        bridge.Offer("Rear", 541, default, 2400);
        require(!bridge.CanHandleMovement && provider.Fields["DesiredPositional"] == "Any" &&
            Plugin.MovementCommands.SequenceEqual([true]),
            "External takeover withdraws our goal without disabling the foreign route.");
        provider.ModeOverride = null;
        require(!bridge.EnsureAutoMovement(3500), "External takeover must require explicit rearm.");
        Console.WriteLine("PASS: actual bridge observes modern effective movement mode, transient IPC gaps and external override.");
    }

    private static void CheckOwnedFull(Action<bool, string> require)
    {
        Plugin.MovementCommands.Clear();
        var provider = new Provider();
        using var bridge = new XaiverBossModPositionBridge(provider);
        require(!bridge.FullMovementAvailable && !bridge.UpdateFullMovement(20, true, 20_000) &&
            provider.FullStartCalls == 0 && Plugin.MovementCommands.Count == 0,
            "Stock provider is fail-closed; never emulate Full with native commands.");

        provider.EnableFullContract();
        require(bridge.FullMovementAvailable && !bridge.UpdateFullMovement(20, false, 20_010) &&
            provider.FullStartCalls == 0, "No claim before Xaiver confirms its safety gates.");
        provider.ForeignFull = true;
        require(!bridge.UpdateFullMovement(20, true, 20_100) && provider.FullStartCalls == 1 &&
            provider.FullStopCalls == 0, "A foreign full session refuses the claim and is never stopped.");
        provider.ForeignFull = false;
        require(!bridge.UpdateFullMovement(20, true, 20_500) && provider.FullStartCalls == 1,
            "An unsuccessful claim cannot keep retrying after someone else's session ends.");

        bridge.AllowExplicitRestart();
        require(bridge.UpdateFullMovement(20, true, 20_600) && provider.FullClaim != Guid.Empty &&
            provider.FullStartCalls == 2 && provider.FullRefreshCalls == 1 &&
            !bridge.CanHandleMovement && provider.Fields["MovementMode"] == "PositionalOnly" &&
            provider.Fields["ForbidActions"] == "False" && Plugin.MovementCommands.Count == 0,
            "A native token acknowledges Full without changing positional flags or holding skills.");
        require(bridge.UpdateFullMovement(20, true, 20_700) && provider.FullRefreshCalls == 1,
            "Frame polling does not repeatedly call a live heartbeat.");
        var activeClaim = provider.FullClaim;
        provider.PluginListFault = true;
        require(!bridge.StopFullMovement() && provider.FullClaim == activeClaim && provider.FullStopCalls == 0,
            "Unknown plugin list cannot prove that a previously owned full token disappeared.");
        provider.PluginListFault = false;
        require(!bridge.UpdateFullMovement(20, false, 20_900) && provider.FullClaim == Guid.Empty &&
            provider.FullStopCalls == 1, "Leaving a safe context releases exactly this claim.");
        require(bridge.UpdateFullMovement(20, true, 21_000), "A new eligible combat window can renew the opted-in session.");
        provider.FullClaim = Guid.NewGuid();
        provider.ForeignFull = true;
        require(!bridge.UpdateFullMovement(20, true, 21_300) && provider.FullClaim != Guid.Empty &&
            provider.FullStopCalls == 2 && Plugin.MovementCommands.Count == 0,
            "Loss of receipt stops renewing without stopping the replacement session.");
        require(!bridge.UpdateFullMovement(20, true, 21_800) && provider.FullStartCalls == 3,
            "Provider ownership loss requires another explicit selection.");
        Console.WriteLine("PASS: typed BossMod Full claims use the native lease and never a stock command fallback.");
    }

    private static void CheckMovementLease(Action<bool, string> require)
    {
        Plugin.MovementCommands.Clear();
        var provider = new Provider();
        provider.Fields["MovementMode"] = "Full";
        provider.EnableStock();
        provider.EnableActionBlock(); // exact enhanced provider, not the stock fallback
        provider.Fields["FollowRSRDesiredPositional"] = "False";
        provider.Navigating = true;
        using var bridge = new XaiverBossModPositionBridge(provider);
        require(!bridge.EnsureAutoMovement(10_000) && provider.Fields["MovementMode"] == "Full" &&
            Plugin.MovementCommands.Count == 0 && provider.PersistentModeWrites == 0,
            "An external Full route in progress may not be commandeered.");
        bridge.Offer("Rear", 541, default, 10_010);
        require(provider.NativePreferenceWrites == 0, "Existing native path has priority");

        provider.Navigating = false;
        require(!bridge.EnsureAutoMovement(11_100) && provider.Fields["MovementMode"] == "Full" &&
            provider.TransientModeWrites == 0 && Plugin.MovementCommands.Count == 0,
            "Native Full with no waypoint must never be downgraded or started.");
        bridge.Offer("Rear", 541, default, 11_110);
        require(provider.NativePreferenceOwner != null && provider.NativePreferenceWrites == 1 &&
            provider.Fields["DesiredPositional"] == "Rear" && provider.Fields["ForbidActions"] == "False" &&
            !bridge.CanHandleMovement, "Only owner-scoped passive Full preference; no action guard or skill wait.");
        provider.ForbiddenCount = 1;
        bridge.Offer("Rear",541,default,11_120);
        require(provider.NativePreferenceOwner == null && provider.NativePreferenceClears == 1 &&
            provider.Fields["DesiredPositional"] == "Any" && Plugin.MovementCommands.Count == 0,
            "Hazard immediately withdraws only our preference");
        provider.ForbiddenCount = 0; provider.MoveRequested = true;
        bridge.Offer("Rear",541,default,11_130);
        require(provider.NativePreferenceWrites == 1, "Manual input has priority");
        provider.MoveRequested = false; provider.SpecialMode = 1;
        bridge.Offer("Rear",541,default,11_140);
        require(provider.NativePreferenceWrites == 1, "Native special mode has priority");
        provider.SpecialMode = 0; provider.SetForbiddenAvailable(false);
        bridge.Offer("Rear",541,default,11_150);
        require(provider.NativePreferenceWrites == 1, "Missing hazard endpoint fails closed");
        provider.SetForbiddenAvailable(true);
        bridge.Offer("Rear",541,default,11_160);
        require(provider.NativePreferenceWrites == 2, "Safe fresh request may resume preference");
        provider.Fields["DesiredPositional"] = "Flank"; // external replacement
        bridge.Disable();
        require(provider.NativePreferenceOwner == null && provider.Fields["DesiredPositional"] == "Flank" &&
            provider.Fields["MovementMode"] == "Full" && Plugin.MovementCommands.Count == 0,
            "Disable clears only XR temporary owner; preserves native Full and foreign preference");

        provider.Fields["DesiredPositional"]="Any";
        provider.Fields["MovementMode"]="PositionalOnly";
        require(bridge.EnsureAutoMovement(12_250), "Explicit native positional-only keeps its existing startup.");
        bridge.Offer("Rear",541,default,12_260);
        bridge.Disable();
        require(provider.Fields["MovementMode"]=="PositionalOnly" && Plugin.MovementCommands.SequenceEqual([true,false]),
            "Explicit positional-only starts and stops only its owned legacy session.");
        require(bridge.EnsureAutoMovement(13_400), "Re-activation acquires an owned positional-only lease.");
        provider.Fields["MovementMode"] = "Full";
        bridge.Offer("Rear",541,default,13_410);
        require(!bridge.EnsureAutoMovement(13_420) && !bridge.CanHandleMovement &&
            provider.Fields["MovementMode"]=="Full" && Plugin.MovementCommands.SequenceEqual([true,false,true]),
            "User's native Full selection never receives an off command from stale positional-only ownership.");
        Console.WriteLine("PASS: actual BMR bridge preserves native Full on/idle, owned preference, hazard/manual/unknown/foreign settings and explicit positional-only.");
    }

    private static void CheckPanelRearm(Action<bool, string> require)
    {
        Plugin.MovementCommands.Clear();
        var provider = new Provider();
        using var bridge = new XaiverBossModPositionBridge(provider);
        require(bridge.EnsureAutoMovement(3000) && Plugin.MovementCommands.SequenceEqual([true]),
            "Automatic entry sends the initial native start.");
        require(bridge.EnsureAutoMovement(3100) && Plugin.MovementCommands.SequenceEqual([true]),
            "Normal frame updates never continually restart the provider while waiting for its destination.");

        // A stop outside the Xaiver panel is not observable as a reload: the
        // provider still exposes IPC/config, but has no navigation destination.
        require(bridge.StartFromPanel(3150) && Plugin.MovementCommands.SequenceEqual([true, true]),
            "The explicit Start button must re-issue native start despite the cached activation.");
        provider.Navigating = true;
        require(bridge.StartFromPanel(3200) && Plugin.MovementCommands.SequenceEqual([true, true]),
            "Don't interrupt an already active navigation route.");
        provider.Navigating = false;
        provider.Fields["DesiredPositional"] = "Flank";
        require(!bridge.StartFromPanel(3300) && Plugin.MovementCommands.SequenceEqual([true, true]) &&
            provider.Fields["DesiredPositional"] == "Flank",
            "The explicit Start must preserve a positional supplied by someone else.");
        provider.Fields["DesiredPositional"] = "Any";
        provider.Fields["ForbidActions"] = "False";
        require(!bridge.StartFromPanel(3350) && Plugin.MovementCommands.SequenceEqual([true, true]),
            "The explicit Start must not bypass the movement-only guard.");
        Console.WriteLine("PASS: explicit BossMod start rearms an idle provider without frame restarts or bypassing guards.");
    }

    private static void CheckNativeDisplayControls(Action<bool, string> require)
    {
        Plugin.MovementCommands.Clear();
        var provider = new Provider();
        provider.Fields["EnableRadar"] = "True";
        provider.Fields["ShowDemo"] = "False";
        provider.Fields["AllowAutomaticActions"] = "True";
        using var bridge = new XaiverBossModPositionBridge(provider);
        require(bridge.ReadDisplayOption("EnableRadar") == true, "The actual native radar state is shown.");
        require(bridge.TryWriteDisplayOption("EnableRadar", false) && bridge.ReadDisplayOption("EnableRadar") == false,
            "The write only succeeds when the new display setting can be read back.");
        require(bridge.TryWriteDisplayOption("ShowDemo", true) && provider.Fields["ShowDemo"] == "True",
            "The native demo can be enabled without starting native movement.");
        require(!bridge.TryWriteDisplayOption("AllowAutomaticActions", false) &&
            provider.Fields["AllowAutomaticActions"] == "True" && Plugin.MovementCommands.Count == 0,
            "The display bridge cannot change combat settings or start AI.");
        require(bridge.ReadDisplayOption("ShowWaymarks") == null && !bridge.TryWriteDisplayOption("ShowWaymarks", true),
            "An older provider with no readable field must not receive a write.");
        provider.Loaded = false;
        require(bridge.ReadDisplayOption("EnableRadar") == null && !bridge.TryWriteDisplayOption("EnableRadar", true),
            "An unloaded provider cannot be written.");
        Console.WriteLine("PASS: native BossMod display controls verify the provider readback and preserve movement.");
    }

    private static void CheckRepeatRearGoal(Action<bool, string> require)
    {
        Plugin.MovementCommands.Clear();
        var provider = new Provider();
        using var bridge = new XaiverBossModPositionBridge(provider);
        require(bridge.EnsureAutoMovement(6000), "Start the guarded provider once.");
        bridge.Offer(null, 0, default, 5980);
        bridge.Offer("Rear", 541, default, 6000);
        require(bridge.Status == "優先XR｜等待背面路徑",
            "An accepted request without navigation should not display that movement started.");
        require(bridge.WaitForAction(541, XaiverPositionalNeed.Rear, true, 5900, 6000), "First rear GCD can wait briefly.");

        bridge.Offer(null, 0, default, 6030, "暫無已確認的身位需求");
        require(provider.Fields["DesiredPositional"] == "Any", "A finished rear request releases its preference.");
        require(bridge.Status == "優先XR｜暫無已確認的身位需求",
            "Releasing a goal must immediately clear its route status, even inside the idle polling interval.");
        bridge.Offer("Rear", 541, default, 6040);
        require(provider.Fields["DesiredPositional"] == "Rear" &&
            bridge.WaitForAction(541, XaiverPositionalNeed.Rear, true, 5900, 6040),
            "A new rear request after the old route ended must bypass the prior poll delay.");

        provider.UnsafePosition = provider.Destination = new Vector3(5, 0, 5);
        bridge.Offer("Flank", 541, default, 6050);
        require(bridge.ActiveDirection(541) == XaiverPositionalNeed.Flank &&
            bridge.ActiveDirection(542) == XaiverPositionalNeed.None,
            "Changing from rear to flank must not reuse the unsafe destination for the old rear route.");
        provider.UnsafePosition = provider.Destination = null;
        provider.Navigating = true;
        bridge.Offer(null, 0, default, 6650);
        require(bridge.ActiveDirection(541) == XaiverPositionalNeed.None,
            "Ending movement must clear the typed badge.");
        bridge.Offer("Rear", 541, default, 6690);
        require(!bridge.WaitForAction(541, XaiverPositionalNeed.Rear, true, 5900, 6690),
            "A short-lived missing forecast must not extend the earlier GCD wait budget.");
        require(bridge.WaitForAction(541, XaiverPositionalNeed.Rear, true, 6680, 6690),
            "The next observed GCD gets its own bounded wait.");
        bridge.Offer("Rear", 541, default, 7340);
        require(!bridge.WaitForAction(541, XaiverPositionalNeed.Rear, true, 6680, 7340),
            "Polling one uninterrupted request must not extend the bounded wait.");
        provider.DropGoalWrite = true;
        bridge.Offer("Flank", 541, default, 7400);
        require(!bridge.CanHandleMovement && bridge.ActiveDirection(541) == XaiverPositionalNeed.None &&
            provider.Fields["DesiredPositional"] == "Rear",
            "An empty response without provider readback must not show the new direction or imply motion.");
        provider.DropGoalWrite = false;
        require(Plugin.MovementCommands.SequenceEqual([true]), "No frame restarts the provider to regain a route.");
        Console.WriteLine("PASS: repeated rear route reacquires ownership and gets a fresh bounded wait.");
    }

    private static void CheckManualHoldThroughJobChange(Action<bool, string> require)
    {
        Plugin.MovementCommands.Clear();
        var provider = new Provider();
        using var bridge = new XaiverBossModPositionBridge(provider);
        require(bridge.EnsureAutoMovement(4100), "Initial job can use XR movement.");
        bridge.Offer("Rear", 541, default, 4100);
        bridge.OnManualMovementStopped();
        require(provider.Fields["DesiredPositional"] == "Any", "Manual off clears the position owned by Xaiver.");

        // Framework takes the disabled job branch, then sees a job with XR movement checked again.
        bridge.Disable();
        require(!bridge.EnsureAutoMovement(4200) && Plugin.MovementCommands.SequenceEqual([true]),
            "Switching through a job with its positional option off must not cancel the global manual hold.");
        bridge.Offer("Rear", 541, default, 4200);
        require(!bridge.CanHandleMovement && provider.Fields["DesiredPositional"] == "Any",
            "An otherwise valid rear skill must not move while the hold is set.");
        require(bridge.StartFromPanel(4300) && Plugin.MovementCommands.SequenceEqual([true, true]),
            "A deliberate Start clears the hold and resumes guarded movement.");
        Console.WriteLine("PASS: a melee job option transition preserves explicit BossMod movement off.");
    }
}
