using System;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Game.ClientState.Objects.Types;
using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

/// <summary>Separate read-only planner for hand play when the real controller is off.</summary>
internal sealed class XaiverTeachingPreview
{
    private IRotation? planner;
    private (uint Job, ulong Actor, uint Territory, ulong Target, bool Area)? identity;
    private long retryAt;
    internal uint Job => identity?.Job ?? 0;
    internal bool MatchesTarget(ulong current) => identity is { } key && (key.Target == 0 || key.Target == current);

    internal void Tick(IPlayerCharacter player, IBattleNpc? target, uint territory, bool area, long now)
    {
        var job = player.ClassJob.RowId;
        var kind = XaiverRotationEngine.FindPve(job)?.Adapter;
        if (kind is null || !Plugin.RotationEnabledFor(job) ||
            (target is null && kind != XaiverPveAdapterKind.Healer))
        {
            Reset();
            return;
        }

        var next = (job, player.GameObjectId, territory, target?.GameObjectId ?? 0, area);
        if (identity != next)
        {
            Reset();
            identity = next;
        }

        if (now < retryAt) return;
        try
        {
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
                    if (planner == null || !planner.Start(new XaiverRotationActivation(job, area, target, true, -1)))
                    {
                        planner = null;
                        retryAt = now + 1000;
                        return;
                    }
                }

                planner.Update(player, target);
                if (planner.Halted)
                {
                    planner = null;
                    retryAt = now + 1000;
                }
            });
        }
        catch (Exception ex)
        {
            planner = null;
            retryAt = now + 1000;
            Plugin.Log.Debug(ex, "Read-only teaching preview could not inspect the current job.");
        }
    }

    internal void Reset(bool clearHint = true)
    {
        if (clearHint && identity is not null) Plugin.TeachingSuggestion.Clear();
        planner = null;
        identity = null;
        retryAt = 0;
    }
}
