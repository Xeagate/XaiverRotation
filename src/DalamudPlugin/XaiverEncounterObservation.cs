using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.Objects.Types;
using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

/// <summary>Shared game snapshot source; never sends actions, and does not require an open window or BMR.</summary>
internal sealed class XaiverEncounterObservation
{
    private readonly XaiverEncounterRuntime runtime = new();
    private (uint Territory, uint Duty, ulong Player) previous;
    private long nextPoll;

    internal void Reset()
    {
        runtime.Reset();
        previous = default;
        nextPoll = 0;
    }

    internal void Observe(long now, bool invalidated)
    {
        if (invalidated || !Plugin.ClientState.IsLoggedIn || Plugin.ClientState.IsPvP || Plugin.Transitioning ||
            Plugin.ViewingCutscene || !Plugin.Condition[ConditionFlag.InCombat] || Plugin.Condition[ConditionFlag.Unconscious] ||
            Plugin.ObjectTable.LocalPlayer is not { CurrentHp: > 0 } player ||
            XaiverEncounterModule.FindSubject(Plugin.DutyState.ContentFinderCondition.RowId) is not { } module)
        {
            Reset();
            return;
        }

        var key = (Territory: (uint)Plugin.ClientState.TerritoryType, Duty: Plugin.DutyState.ContentFinderCondition.RowId,
            Player: player.GameObjectId);
        if (previous != key)
        {
            Reset();
            previous = key;
        }
        if (now < nextPoll) return;
        nextPoll = now + 125;

        ulong boss = 0;
        var objective = false;
        foreach (var entry in Plugin.ObjectTable)
        {
            if (entry is not IBattleNpc { CurrentHp: > 0 } enemy) continue;
            if (enemy.BaseId == module.BossBaseId)
            {
                if (boss != 0 && boss != enemy.GameObjectId)
                {
                    runtime.Reset();
                    return;
                }
                boss = enemy.GameObjectId;
            }
            else if (enemy.BaseId == module.ObjectiveBaseId && enemy.IsTargetable)
                objective = true;
        }
        runtime.Observe(new(key.Territory, key.Duty, key.Player, boss), now, inCombat: true, objective);
    }

    internal XaiverObjectiveReadout? Read(uint territory, uint duty, ulong player, long now) =>
        runtime.Read(territory, duty, player, now);
}
