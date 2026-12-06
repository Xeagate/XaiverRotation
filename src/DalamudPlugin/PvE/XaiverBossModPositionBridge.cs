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

    internal string Status { get; private set; } = "等待戰鬥與需要走位的技能";
    internal bool Installed => plugin.InstalledPlugins.Any(p => p.IsLoaded && p.InternalName == "BossModReborn");

    private string? ConfigurationBlock()
    {
        if (!Available()) return "未載入支援身位介面的 BossModReborn";
        if (Read("MovementMode") != "PositionalOnly") return "BossMod AI 須設為只走身位";
        if (Read("ForbidMovement") != "False") return "BossMod AI 移動已暫停";
        if (aiPreset.InvokeFunc() != string.Empty) return "BossMod AI 預設須留空";
        if (ConflictingRsr()) return "BossMod 目前優先跟隨 RSR 身位";
        return null;
    }

    internal void Offer(string? goal, ulong target, Vector3 actorPosition, long now, string idle = "等待戰鬥與需要走位的技能")
    {
        if (goal is null)
        {
            Release();
            // Idle feedback also answers installation and configuration questions without
            // polling third-party IPC on every frame.
            if (now >= nextPoll)
            {
                nextPoll = now + 250;
                try { Status = ConfigurationBlock() ?? idle; }
                catch { Status = "無法讀取 BossMod AI 狀態"; }
            }
            return;
        }
        if (owned is not null && ownedTarget != target) Release();
        if (now < nextPoll && (owned is null || owned == goal)) return;
        nextPoll = now + 120;

        try
        {
            // Never take over another actor's preset, paused movement, or full movement.
            if (ConfigurationBlock() is { } blocked)
            {
                Release();
                Status = blocked;
                return;
            }

            if (!isSafe.InvokeFunc(actorPosition) ||
                (owned is not null && destination.InvokeFunc() is { } next && !isSafe.InvokeFunc(next)))
            {
                // Don't start from or keep requesting a route BossMod now considers unsafe.
                Release();
                nextPoll = now + 250;
                Status = "BossMod 判定目前位置或路徑不安全";
                return;
            }

            var current = Read("DesiredPositional");
            if (!XaiverBossModPositionalPolicy.MayWrite(current, owned))
            {
                if (current is not null) ResetOwnership();
                Status = "BossMod 身位須設為不限（Any）";
                return;
            }
            if (current != goal)
            {
                if (!Set(goal))
                {
                    Status = "BossMod 未接受身位設定";
                    return;
                }
                owned = goal;
                ownedTarget = target;
                goalAt = now;
            }
            navigating = navigation.HasFunction && navigation.InvokeFunc();
            var side = goal == "Rear" ? "背面" : "側面";
            Status = navigating ? $"BossMod 正前往{side}" :
                $"已要求{side}；未回報路徑，請確認 BossMod AI 已開啟";
        }
        catch (Exception)
        {
            // Missing/older BossModReborn or unloaded IPC: keep Xaiver's rotation and prompts working.
            nextPoll = now + 1000;
            Release();
            Status = "BossMod 身位介面未回應";
        }
    }

    private bool ConflictingRsr() => Read("FollowRSRDesiredPositional") != "False" &&
        plugin.InstalledPlugins.Any(p => p.IsLoaded &&
            string.Equals(p.Name, "Rotation Solver Reborn", StringComparison.OrdinalIgnoreCase));

    private bool Available() => configuration.HasFunction && transient.HasFunction && aiPreset.HasFunction &&
        isSafe.HasFunction && destination.HasFunction && navigation.HasFunction && Installed;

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

    internal void Disable()
    {
        Release();
        Status = "未啟用";
        nextPoll = 0;
    }

    public void Dispose() => Release();
}
