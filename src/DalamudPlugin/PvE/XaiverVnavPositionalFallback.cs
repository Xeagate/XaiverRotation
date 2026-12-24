using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading.Tasks;
using Dalamud.Plugin;
using Dalamud.Plugin.Ipc;
using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

/// <summary>Opt-in short ground routes around a training dummy. No direct input or changes to other plugins' presets.</summary>
internal sealed class XaiverVnavPositionalFallback(IDalamudPluginInterface pi, string providerId)
{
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
    private Task<List<Vector3>>? pending;
    private List<Vector3>? issued;
    private XaiverPositionalRouteProgress? progress;
    private (XaiverPositionalRouteScope Scope, string Goal) key;
    private Vector3 requestedDestination, start;
    private long requestedAt, retryAt;
    internal bool Active { get; private set; }
    internal string? Status { get; private set; }

    internal void Tick(uint territory, ulong actorId, ulong targetId, string goal, long goalAge, long now, Vector3 actor,
        Vector3 target, float heading, float radius, Func<Vector3, bool> safe, long providerHeadStart)
    {
        try
        {
            if (XaiverBossModRoute.Resolve(pi) != providerId || !ready.HasFunction || !running.HasFunction || !waypoints.HasFunction || !find.HasFunction ||
                !move.HasAction || !stop.HasAction || !manual.HasFunction || !special.HasFunction || !ready.InvokeFunc())
            {
                Clear();
                Status = "vnavmesh 未就緒或缺少安全介面";
                return;
            }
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
                    progress = null;
                    Active = false;
                    Status = "vnavmesh 路線已結束或由其他路線接手";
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
                Active = true;
                Status = "vnavmesh 正沿安全路徑走身位";
                return;
            }

            if (running.InvokeFunc())
            {
                Clear();
                Status = "vnavmesh 正在執行其他路徑";
                return;
            }

            if (pending is { } task)
            {
                if (now - requestedAt > XaiverPositionalNavFallback.MaximumPathAgeMs)
                {
                    Clear();
                    Status = "vnavmesh 路徑查詢逾時";
                    return;
                }
                if (!task.IsCompleted) return;
                pending = null;
                Active = false;
                if (!task.IsCompletedSuccessfully)
                {
                    _ = task.Exception;
                    Status = "vnavmesh 查不到路徑";
                    return;
                }
                var path = task.Result;
                if (path is null || Vector3.DistanceSquared(actor, start) > .36f ||
                    Vector3.DistanceSquared(destination, requestedDestination) > .20f ||
                    !XaiverPositionalNavFallback.Validate(actor, target, radius, destination, path, safe, heading, need))
                {
                    Status = "vnavmesh 沒有通過驗證的短路徑";
                    return;
                }
                issued = new(path);
                progress = new(scope, actor, issued, now);
                move.InvokeAction(path, false);
                Active = running.InvokeFunc();
                Status = Active ? "vnavmesh 正沿安全路徑走身位" : "vnavmesh 未接受走位";
                return;
            }

            if (goalAge < providerHeadStart || now < retryAt || !safe(destination))
                return;
            retryAt = now + 900;
            requestedAt = now;
            requestedDestination = destination;
            start = actor;
            pending = find.InvokeFunc(actor, destination, false, target, radius + .15f);
            Active = pending is not null;
            Status = Active ? "vnavmesh 正在找側背路徑" : "vnavmesh 未接受路徑查詢";
        }
        catch
        {
            Clear();
            Status = "vnavmesh 備援介面未回應";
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
                if (waypoints.HasFunction && stop.HasAction &&
                    XaiverPositionalNavFallback.OwnsSuffix(own, waypoints.InvokeFunc()))
                    stop.InvokeAction();
            }
            catch { /* The optional provider may have unloaded. */ }
        }
        issued = null;
        progress = null;
        Active = false;
        Status = null;
    }
}
