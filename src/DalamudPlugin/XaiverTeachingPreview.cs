using System;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Game.ClientState.Objects.Types;
using XaiverRotation.Engine;
using FFXIVClientStructs.FFXIV.Client.Game;

namespace Xaiver.Dalamud;

/// <summary>Separate read-only planner for hand play and the first selected-target action before combat.</summary>
internal sealed class XaiverTeachingPreview(XaiverTrainingHint suggestion, bool positionOnly = false)
{
    internal double? LastProbeMilliseconds { get; private set; }
    internal long? LastConfirmationMilliseconds { get; private set; }
    private bool waitingOnNativeState;
    private IRotation? planner;
    private (uint Job, ulong Actor, uint Territory, ulong Target, bool Area, bool InCombat)? identity;
    private long retryAt, refreshAt;
    private ushort? completedSequence, pendingSequence;
    private long pendingAt;
    internal uint Job => identity?.Job ?? 0;
    internal bool MatchesTarget(ulong current, bool inCombat) => identity is { } key &&
        key.InCombat == inCombat && (key.Target == current || (inCombat && key.Target == 0));

    internal unsafe void Tick(IPlayerCharacter player, IBattleNpc? target, uint territory, bool area, bool inCombat, long now)
    {
        var job = player.ClassJob.RowId;
        var kind = XaiverRotationEngine.FindPve(job)?.Adapter;
        if (kind is null || !Plugin.RotationEnabledFor(job) ||
            (target is null && (!inCombat || kind != XaiverPveAdapterKind.Healer)))
        {
            Reset();
            return;
        }

        var next = (job, player.GameObjectId, territory, target?.GameObjectId ?? 0, area, inCombat);
        if (identity != next)
        {
            Reset();
            identity = next;
        }

        var manager = ActionManager.Instance();
        if (manager == null) return;
        if (completedSequence != manager->LastHandledActionSequence)
        {
            completedSequence = manager->LastHandledActionSequence;
            if (!positionOnly && pendingSequence == completedSequence && pendingAt > 0 && pendingAt <= now)
                LastConfirmationMilliseconds = now - pendingAt;
            suggestion.Clear();
            refreshAt = 0;
        }
        var submitted = manager->LastUsedActionSequence;
        if (pendingSequence != submitted)
        {
            pendingSequence = submitted;
            pendingAt = now;
            if (submitted != manager->LastHandledActionSequence)
                suggestion.Clear();
        }
        // Observe cast / queue transitions even during pending confirmation.
        if (!positionOnly)
        {
            var blocked = player.IsCasting || manager->ActionQueued;
            if (waitingOnNativeState && !blocked) refreshAt = 0;
            waitingOnNativeState = blocked;
        }
        if (XaiverActionCadence.WaitingForConfirmation(submitted, manager->LastHandledActionSequence, now - pendingAt))
            return;
        if (now < retryAt || now < refreshAt) return;
        refreshAt = now + XaiverActionCadence.PreviewPollMilliseconds;
        var startedAt = positionOnly ? 0 : System.Diagnostics.Stopwatch.GetTimestamp();
        try
        {
            suggestion.BeginFrame();
            using var aoe = XaiverOffensiveAoeGuard.Begin(player, target);
            Plugin.RunTeachingProbe(() =>
            {
                if (planner == null)
                {
                    planner = kind switch
                    {
                        XaiverPveAdapterKind.Machinist => new MachinistAutoRotation(),
                        XaiverPveAdapterKind.Tank => new TankAutoRotation(),
                        XaiverPveAdapterKind.Ranged => new RangedAutoRotation(),
                        XaiverPveAdapterKind.Melee => new MeleeAutoRotation(),
                        XaiverPveAdapterKind.Caster => new CasterAutoRotation(),
                        XaiverPveAdapterKind.Healer => new HealerAutoRotation(),
                        _ => null,
                    };
                    if (planner == null || !planner.Start(new XaiverRotationActivation(job, area, target, inCombat, -1)))
                    {
                        planner = null;
                        retryAt = now + 1000;
                        return;
                    }
                }

                if (positionOnly)
                {
                    if (inCombat && !player.IsCasting && !manager->ActionQueued)
                        XaiverTeachingForecast.Run(() => planner.Update(player, target), weave: false, positionOnly: true);
                    if (!suggestion.ProposedThisFrame) suggestion.Clear();
                    return;
                }

                planner.Update(player, target);
                if (inCombat && !player.IsCasting && !manager->ActionQueued && !planner.Halted &&
                    !suggestion.ProposedThisFrame)
                {
                    if (float.IsFinite(manager->AnimationLock) && manager->AnimationLock > 0)
                        XaiverTeachingForecast.Run(() => planner.Update(player, target), weave: true);
                    if (!suggestion.ProposedThisFrame)
                        XaiverTeachingForecast.Run(() => planner.Update(player, target), weave: false);
                }
                if (planner.Halted)
                {
                    suggestion.Clear();
                    planner = null;
                    retryAt = now + 1000;
                }
            }, suggestion, positionOnly);
        }
        catch (Exception ex)
        {
            suggestion.Clear();
            planner = null;
            retryAt = now + 1000;
            Plugin.Log.Debug(ex, "Read-only teaching preview could not inspect the current job.");
        }
        finally
        {
            if (!positionOnly)
                LastProbeMilliseconds = System.Diagnostics.Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds;
        }
    }

    internal void Reset()
    {
        if (identity is not null) suggestion.Clear();
        planner = null;
        identity = null;
        retryAt = refreshAt = 0;
        completedSequence = pendingSequence = null;
        pendingAt = 0;
        waitingOnNativeState = false;
        LastProbeMilliseconds = null;
        LastConfirmationMilliseconds = null;
    }
}
