using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Plugin;
using Dalamud.Plugin.Ipc;
using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

/// <summary>Offers one temporary positional preference; BossModReborn owns all actual movement.</summary>
internal sealed class XaiverBossModPositionBridge(IDalamudPluginInterface pi) : IDisposable
{
    private readonly IDalamudPluginInterface plugin = pi;
    private readonly ICallGateSubscriber<List<string>, bool, List<string>> configuration =
        pi.GetIpcSubscriber<List<string>, bool, List<string>>("BossMod.Configuration");
    private readonly ICallGateSubscriber<List<string>, List<string>> transient =
        pi.GetIpcSubscriber<List<string>, List<string>>("BossMod.Configuration.SetTransient");
    private readonly ICallGateSubscriber<string> aiPreset = pi.GetIpcSubscriber<string>("BossMod.AI.GetPreset");
    private readonly ICallGateSubscriber<bool> navigation = pi.GetIpcSubscriber<bool>("BossMod.AI.IsNavigating");
    private readonly ICallGateSubscriber<Vector3, bool> isSafe =
        pi.GetIpcSubscriber<Vector3, bool>("BossMod.Hints.IsPositionSafe");
    private readonly ICallGateSubscriber<Vector3?> destination =
        pi.GetIpcSubscriber<Vector3?>("BossMod.AI.NaviTargetPos");
    private string? owned;
    private ulong ownedTarget;
    private long goalAt, cycle, waitAt;
    private bool navigating, haveWait;
    private long nextPoll;

    internal void Offer(string? goal, ulong target, Vector3 actorPosition, long now)
    {
        if (goal is null)
        {
            Release();
            return;
        }
        if (owned is not null && ownedTarget != target) Release();
        if (now < nextPoll && (owned is null || owned == goal)) return;
        nextPoll = now + 120;

        try
        {
            if (!Available())
            {
                Release();
                return;
            }
            // Don't take over an RSR positional source, full movement, an AI combat preset,
            // paused movement, or a user's explicitly selected fixed flank/rear/front.
            if (Read("MovementMode") != "PositionalOnly" || Read("ForbidMovement") != "False" ||
                aiPreset.InvokeFunc() != string.Empty || ConflictingRsr())
            {
                Release();
                return;
            }

            if (!isSafe.InvokeFunc(actorPosition) ||
                (owned is not null && destination.InvokeFunc() is { } next && !isSafe.InvokeFunc(next)))
            {
                // Don't start from or keep requesting a route BossMod now considers unsafe.
                Release();
                nextPoll = now + 750;
                return;
            }

            var current = Read("DesiredPositional");
            if (!XaiverBossModPositionalPolicy.MayWrite(current, owned))
            {
                if (current is not null) ResetOwnership();
                return;
            }
            if (current != goal)
            {
                if (!Set(goal)) return;
                owned = goal;
                ownedTarget = target;
                goalAt = now;
            }
            navigating = navigation.HasFunction && navigation.InvokeFunc();
        }
        catch (Exception)
        {
            // Missing/older BossModReborn or unloaded IPC: keep Xaiver's rotation and prompts working.
            nextPoll = now + 1000;
            Release();
        }
    }

    private bool ConflictingRsr() => Read("FollowRSRDesiredPositional") != "False" &&
        plugin.InstalledPlugins.Any(p => p.IsLoaded &&
            string.Equals(p.Name, "Rotation Solver Reborn", StringComparison.OrdinalIgnoreCase));

    private bool Available() => configuration.HasFunction && transient.HasFunction && aiPreset.HasFunction &&
        isSafe.HasFunction && destination.HasFunction &&
        plugin.InstalledPlugins.Any(p => p.IsLoaded && p.InternalName == "BossModReborn");

    private string? Read(string field)
    {
        var values = configuration.InvokeFunc(["AIConfig", field], false);
        return values is { Count: 1 } ? values[0] : null;
    }

    private bool Set(string value)
    {
        var messages = transient.InvokeFunc(["AIConfig", "DesiredPositional", value]);
        return messages is { Count: 0 };
    }

    internal bool WaitForAction(ulong target, XaiverPositionalNeed needed, bool wrongSide, long previousGcdAt, long now)
    {
        var goal = XaiverBossModPositionalPolicy.Goal(true, true, false, false, true, needed);
        if (goal is null || ownedTarget != target || owned != goal || !wrongSide) return false;
        if (!haveWait || cycle != previousGcdAt)
        {
            haveWait = true;
            cycle = previousGcdAt;
            waitAt = now;
        }
        return XaiverBossModPositionalPolicy.WaitForMovement(true, wrongSide, navigating, now - goalAt, now - waitAt);
    }

    private void ResetOwnership()
    {
        owned = null;
        ownedTarget = 0;
        navigating = false;
    }

    private void Release()
    {
        if (owned is null) return;
        try
        {
            if (!transient.HasFunction || !configuration.HasFunction)
            {
                ResetOwnership();
                return;
            }
            var current = Read("DesiredPositional");
            if (current is null) return;
            if (!XaiverBossModPositionalPolicy.MayRestore(current, owned) ||
                Set(XaiverBossModPositionalPolicy.Neutral))
                ResetOwnership();
        }
        catch (Exception)
        {
            // Never issue a global transient reset: it could discard another plugin's settings.
        }
    }

    public void Dispose() => Release();
}
