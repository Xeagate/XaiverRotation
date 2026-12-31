using System;
using System.Collections.Generic;
using System.Numerics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Dalamud.Plugin;
using Dalamud.Plugin.Ipc;
using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

/// <summary>Opt-in short ground routes around a training dummy. No direct input or changes to other plugins' presets.</summary>
internal sealed class XaiverVnavPositionalFallback(IDalamudPluginInterface pi, string providerId)
{
    // MappingTheRealm 2.0.0.7 Compatibility/LegacyNavigationIpc.cs keeps these
    // precise ground avoid-circle and owned-waypoint contracts. The native MTR
    // path API is not a substitute for this ownership/safety contract.
    private readonly ICallGateSubscriber<bool> ready = pi.GetIpcSubscriber<bool>("vnavmesh.Nav.IsReady");
    private readonly ICallGateSubscriber<bool> running = pi.GetIpcSubscriber<bool>("vnavmesh.Path.IsRunning");
    private readonly ICallGateSubscriber<List<Vector3>> waypoints =
        pi.GetIpcSubscriber<List<Vector3>>("vnavmesh.Path.ListWaypoints");
    private readonly ICallGateSubscriber<Vector3, Vector3, bool, Vector3, float, Task<List<Vector3>>> find =
        pi.GetIpcSubscriber<Vector3, Vector3, bool, Vector3, float, Task<List<Vector3>>>("vnavmesh.Nav.PathfindAvoid");
    private readonly ICallGateSubscriber<List<Vector3>, bool, object> move =
        pi.GetIpcSubscriber<List<Vector3>, bool, object>("vnavmesh.Path.MoveTo");
    private readonly ICallGateSubscriber<object> stop = pi.GetIpcSubscriber<object>("vnavmesh.Path.Stop");
    private readonly ICallGateSubscriber<bool> manual = pi.GetIpcSubscriber<bool>(XaiverBossModRoute.Name(providerId, "BossMod.Movement.IsMoveRequested"));
    private readonly ICallGateSubscriber<int> special = pi.GetIpcSubscriber<int>(XaiverBossModRoute.Name(providerId, "BossMod.Hints.SpecialModeType"));
    private const string Modern = "MappingTheRealm", Legacy = "vnavmesh";
    private readonly record struct NavigationProvider(string Id, Version Version)
    {
        internal string Caption => Id == Modern ? "MappingTheRealm（相容介面）" : "vnavmesh（舊版相容）";
    }
    private NavigationProvider? routeProvider;
    private int providerChanged;
    private bool watching;
    private Task<List<Vector3>>? pending;
    private List<Vector3>? issued;
    private XaiverPositionalRouteProgress? progress;
    private (XaiverPositionalRouteScope Scope, string Goal) key;
    private Vector3 requestedDestination, start;
    private long requestedAt, retryAt;
    internal bool Active { get; private set; }
    internal string? Status { get; private set; }

    private static bool IsNavigationPlugin(string name) => name is Modern or Legacy;

    private static NavigationProvider? ResolveNavigationProvider(IDalamudPluginInterface plugin)
    {
        var loaded = plugin.InstalledPlugins.Where(p => p.IsLoaded && IsNavigationPlugin(p.InternalName)).ToArray();
        // Both providers use identical legacy IPC names. Never guess who owns them.
        return loaded.Length == 1 && loaded[0].Version is { } version
            ? new NavigationProvider(loaded[0].InternalName, version) : null;
    }

    private bool HasNavigationEndpoints => ready.HasFunction && running.HasFunction && waypoints.HasFunction &&
        find.HasFunction && move.HasAction && stop.HasAction;

    private NavigationProvider? ReadyProvider()
    {
        var candidate = ResolveNavigationProvider(pi);
        return candidate is not null && HasNavigationEndpoints && ready.InvokeFunc() &&
            ResolveNavigationProvider(pi) == candidate && HasNavigationEndpoints ? candidate : null;
    }

    internal static string ReadConnectionStatus(IDalamudPluginInterface plugin)
    {
        try
        {
            var candidate = ResolveNavigationProvider(plugin);
            if (candidate is not { } provider)
                return "未確認唯一尋路插件（未載入或同時載入兩者），不會請求路徑";
            var probe = new XaiverVnavPositionalFallback(plugin, XaiverBossModRoute.Original);
            return probe.ReadyProvider() == provider
                ? $"{provider.Caption} {provider.Version}：介面已就緒（尚未驗證遊戲路徑）"
                : $"{provider.Caption} {provider.Version}：尚未就緒或缺少安全介面";
        }
        catch { return "無法讀取尋路插件狀態，不會請求路徑"; }
    }

    private void OnPluginsChanged(IActivePluginsChangedEventArgs args)
    {
        // Unknown invalidation is not proof that the IPC owner stayed the same.
        try
        {
            var names = args.AffectedInternalNames.ToArray();
            if (names.Length == 0 || names.Any(IsNavigationPlugin))
                Interlocked.Exchange(ref providerChanged, 1);
        }
        catch { Interlocked.Exchange(ref providerChanged, 1); }
    }

    private bool BeginRoute(NavigationProvider provider)
    {
        Interlocked.Exchange(ref providerChanged, 0);
        pi.ActivePluginsChanged += OnPluginsChanged;
        watching = true;
        routeProvider = provider;
        return RouteProviderStillCurrent();
    }

    private bool RouteProviderStillCurrent() =>
        routeProvider is { } provider && Volatile.Read(ref providerChanged) == 0 &&
        ResolveNavigationProvider(pi) == provider && HasNavigationEndpoints &&
        Volatile.Read(ref providerChanged) == 0;

    internal void Tick(uint territory, ulong actorId, ulong targetId, string goal, long goalAge, long now, Vector3 actor,
        Vector3 target, float heading, float radius, Func<Vector3, bool> safe, long providerHeadStart)
    {
        try
        {
            var provider = ReadyProvider();
            if (routeProvider is not null && (!RouteProviderStillCurrent() || provider != routeProvider))
            {
                Clear();
                Status = "尋路插件已變更或失聯，已放棄舊路線權限";
                return;
            }
            if (XaiverBossModRoute.Resolve(pi) != providerId || provider is not { } nav ||
                !manual.HasFunction || !special.HasFunction)
            {
                Clear();
                Status = "尋路插件未就緒或缺少安全介面";
                return;
            }
            var caption = nav.Caption;
            var scope = new XaiverPositionalRouteScope(territory, actorId, targetId);
            var nextKey = (scope, goal);
            if (key != nextKey)
            {
                Clear();
                key = nextKey;
                retryAt = 0; // The previous target/side's retry must not delay this new request.
            }
            if (manual.InvokeFunc() || special.InvokeFunc() != 0)
            {
                Clear();
                Status = "玩家手動移動或機制限制，備援已暫停";
                return;
            }

            var need = goal == "Rear" ? XaiverPositionalNeed.Rear : XaiverPositionalNeed.Flank;
            var plan = XaiverPositionalNavFallback.Destination(actor, target, heading, radius, need);
            if (plan is not { } destination)
            {
                Clear();
                Status = "目前已到位或不在備援近戰範圍內";
                return;
            }

            if (issued is { } own)
            {
                var remaining = waypoints.InvokeFunc();
                if (!XaiverPositionalNavFallback.OwnsSuffix(own, remaining))
                {
                    issued = null;
                    Clear();
                    Status = $"{caption} 路線已結束或由其他路線接手";
                    return;
                }
                var valid = XaiverPositionalNavFallback.Validate(actor, target, radius,
                    requestedDestination, remaining, safe, heading, need);
                var state = progress!.Observe(scope, actor, now, valid, providerNext: own.Count - remaining.Count);
                if (state != XaiverPositionalRouteState.Following)
                {
                    Clear();
                    retryAt = now + 900;
                    Status = state switch
                    {
                        XaiverPositionalRouteState.Arrived => "備援已到位",
                        XaiverPositionalRouteState.Stalled => "備援沒有前進，已停止",
                        XaiverPositionalRouteState.Unsafe => "備援路線不再安全，已停止",
                        _ => "備援路線失效，已停止"
                    };
                    return;
                }
                if (!RouteProviderStillCurrent())
                {
                    Clear();
                    Status = "尋路插件已變更，已放棄舊路線權限";
                    return;
                }
                Active = true;
                Status = $"{caption} 正沿安全路徑走身位";
                return;
            }

            if (running.InvokeFunc())
            {
                Clear();
                Status = $"{caption} 正在執行其他路徑";
                return;
            }

            if (pending is { } task)
            {
                if (now - requestedAt > XaiverPositionalNavFallback.MaximumPathAgeMs)
                {
                    Clear();
                    Status = $"{caption} 路徑查詢逾時";
                    return;
                }
                if (!task.IsCompleted) return;
                pending = null;
                Active = false;
                if (!task.IsCompletedSuccessfully)
                {
                    _ = task.Exception;
                    Clear();
                    Status = $"{caption} 查不到路徑";
                    return;
                }
                var path = task.Result;
                if (path is null || Vector3.DistanceSquared(actor, start) > .36f ||
                    Vector3.DistanceSquared(destination, requestedDestination) > .20f ||
                    !XaiverPositionalNavFallback.Validate(actor, target, radius, destination, path, safe, heading, need))
                {
                    Clear();
                    Status = $"{caption} 沒有通過驗證的短路徑";
                    return;
                }
                // Geometry callbacks and asynchronous path result may span a provider reload.
                if (!RouteProviderStillCurrent() || ReadyProvider() != nav || running.InvokeFunc() ||
                    !RouteProviderStillCurrent())
                {
                    Clear();
                    Status = "尋路插件已變更、未就緒或其他路線已接手";
                    return;
                }
                issued = new(path);
                progress = new(scope, actor, issued, now);
                move.InvokeAction(path, false);
                Active = running.InvokeFunc();
                if (!RouteProviderStillCurrent())
                {
                    Clear();
                    Status = "尋路插件已變更，已放棄舊路線權限";
                    return;
                }
                Status = Active ? $"{caption} 正沿安全路徑走身位" : $"{caption} 未接受走位";
                return;
            }

            if (goalAge < providerHeadStart || now < retryAt || !safe(destination))
                return;
            retryAt = now + 900;
            requestedAt = now;
            requestedDestination = destination;
            start = actor;
            if (!BeginRoute(nav) || ReadyProvider() != nav || !RouteProviderStillCurrent() ||
                running.InvokeFunc() || !RouteProviderStillCurrent())
            {
                Clear();
                Status = "尋路插件已變更、未就緒或其他路線已接手";
                return;
            }
            pending = find.InvokeFunc(actor, destination, false, target, radius + .15f);
            Active = pending is not null;
            if (!RouteProviderStillCurrent())
            {
                Clear();
                Status = "尋路插件已變更，已放棄舊查詢";
                return;
            }
            if (!Active) Clear();
            Status = Active ? $"{caption} 正在找側背路徑" : $"{caption} 未接受路徑查詢";
        }
        catch
        {
            Clear();
            Status = "尋路備援介面未回應";
        }
    }

    internal void Clear()
    {
        if (pending is { } task)
            _ = task.ContinueWith(static t => _ = t.Exception, TaskContinuationOptions.OnlyOnFaulted);
        pending = null;
        if (issued is { } own)
        {
            try
            {
                if (RouteProviderStillCurrent() &&
                    XaiverPositionalNavFallback.OwnsSuffix(own, waypoints.InvokeFunc()) &&
                    RouteProviderStillCurrent())
                    stop.InvokeAction();
            }
            catch { /* The optional provider may have unloaded. */ }
        }
        issued = null;
        progress = null;
        routeProvider = null;
        if (watching)
        {
            pi.ActivePluginsChanged -= OnPluginsChanged;
            watching = false;
        }
        Active = false;
        Status = null;
    }
}
