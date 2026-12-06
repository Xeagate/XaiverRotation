using System;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Game.ClientState.Objects.Types;
using XaiverRotation.Engine;
using FFXIVClientStructs.FFXIV.Client.Game;

namespace Xaiver.Dalamud;

/// <summary>Separate read-only planner for hand play and the first selected-target action before combat.</summary>
internal sealed class XaiverTeachingPreview
{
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
            Plugin.TeachingPreviewSuggestion.Clear();
            refreshAt = 0;
        }
        var submitted = manager->LastUsedActionSequence;
        if (pendingSequence != submitted)
        {
            pendingSequence = submitted;
            pendingAt = now;
            if (submitted != manager->LastHandledActionSequence)
                Plugin.TeachingPreviewSuggestion.Clear();
        }
        if (XaiverActionCadence.WaitingForConfirmation(submitted, manager->LastHandledActionSequence, now - pendingAt))
            return;
        if (now < retryAt || now < refreshAt) return;
        refreshAt = now + XaiverActionCadence.PreviewPollMilliseconds;
        try
        {
            Plugin.TeachingPreviewSuggestion.BeginFrame();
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

                planner.Update(player, target);
                if (inCombat && !player.IsCasting && !manager->ActionQueued && !planner.Halted &&
                    !Plugin.TeachingPreviewSuggestion.ProposedThisFrame)
                {
                    if (float.IsFinite(manager->AnimationLock) && manager->AnimationLock > 0)
                        XaiverTeachingForecast.Run(() => planner.Update(player, target), weave: true);
                    if (!Plugin.TeachingPreviewSuggestion.ProposedThisFrame)
                        XaiverTeachingForecast.Run(() => planner.Update(player, target), weave: false);
                }
                if (planner.Halted)
                {
                    Plugin.TeachingPreviewSuggestion.Clear();
                    planner = null;
                    retryAt = now + 1000;
                }
            });
        }
        catch (Exception ex)
        {
            Plugin.TeachingPreviewSuggestion.Clear();
            planner = null;
            retryAt = now + 1000;
            Plugin.Log.Debug(ex, "Read-only teaching preview could not inspect the current job.");
        }
    }

    internal void Reset()
    {
        if (identity is not null) Plugin.TeachingPreviewSuggestion.Clear();
        planner = null;
        identity = null;
        retryAt = refreshAt = 0;
        completedSequence = pendingSequence = null;
        pendingAt = 0;
    }
}
