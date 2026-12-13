using System.Collections.Generic;
using Raid = XaiverRotation.Engine.XaiverRaidMechanics;
using NativeActionType = FFXIVClientStructs.FFXIV.Client.Game.ActionType;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.Objects.Types;
using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

/// <summary>Shared game snapshot source; never sends actions, and does not require an open window or BMR.</summary>
internal sealed class XaiverEncounterObservation
{
    private readonly Raid raid = new();
    private readonly XaiverDmuSelfObservation selfBomb = new();
    private readonly List<Raid.Cast> actors = new(4);
    private readonly List<Raid.Marker> markers = new(4);
    private readonly XaiverEncounterRuntime runtime = new();
    private (uint Territory, uint Duty, ulong Player) previous;
    private long nextPoll;

    internal void Reset()
    {
        runtime.Reset();
        raid.Reset();
        selfBomb.Reset();
        actors.Clear();
        markers.Clear();
        previous = default;
        nextPoll = 0;
    }

    internal void Observe(long now, bool invalidated)
    {
        if (invalidated || !Plugin.ClientState.IsLoggedIn || Plugin.ClientState.IsPvP || Plugin.Transitioning ||
            Plugin.ViewingCutscene || !Plugin.Condition[ConditionFlag.InCombat] || Plugin.Condition[ConditionFlag.Unconscious] ||
            Plugin.ObjectTable.LocalPlayer is not { CurrentHp: > 0 } player || player.GameObjectId is 0 or 0xE0000000)
        {
            Reset();
            return;
        }

        var key = (Territory: (uint)Plugin.ClientState.TerritoryType, Duty: Plugin.DutyState.ContentFinderCondition.RowId,
            Player: player.GameObjectId);
        var objectiveModule = XaiverEncounterModule.FindSubject(key.Duty);
        if (objectiveModule == null && !Raid.Supports(key.Territory, key.Duty))
        {
            Reset();
            return;
        }
        if (now < 0 || previous == key && now < nextPoll - 125)
        {
            Reset();
            return;
        }
        if (previous != key)
        {
            Reset();
            previous = key;
        }
        if (now < nextPoll) return;
        nextPoll = now + 125;

        if (objectiveModule is not { } module)
        {
            ObserveRaid(new(key.Territory, key.Duty, key.Player), now, player);
            return;
        }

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

    private void ObserveRaid(Raid.Scope scope, long now, IBattleChara player)
    {
        var p5 = false;
        actors.Clear();
        markers.Clear();
        foreach (var entry in Plugin.ObjectTable)
        {
            if (entry is not IBattleNpc { IsDead: false } enemy) continue;
            if (scope.Zone == Raid.Dmu && enemy.BaseId == 0x4C37) p5 = true;
            var role = Raid.Identify(scope, enemy.NameId, enemy.BaseId);
            if (role == Raid.Role.Unknown) continue;
            // Include noncasting actors for ambiguity checks. Untargetable actors can still cast.
            var casting = enemy.IsCasting && (NativeActionType)enemy.CastActionType == NativeActionType.Action;
            actors.Add(new(role, enemy.EntityId, casting ? enemy.CastActionId : 0,
                casting ? enemy.CurrentCastTime : 0, casting ? enemy.TotalCastTime : 0));
            if (role != Raid.Role.P4NeoActor || !casting || enemy.CastActionId != 47892) continue;
            foreach (var status in enemy.StatusList)
                if (status.StatusId == 2056)
                    markers.Add(new(enemy.EntityId, status.StatusId, status.Param, status.RemainingTime));
        }
        raid.Observe(scope, now, System.Runtime.InteropServices.CollectionsMarshal.AsSpan(actors),
            System.Runtime.InteropServices.CollectionsMarshal.AsSpan(markers));
        if (scope.Zone == Raid.Dmu)
            selfBomb.Observe(scope, now, System.Runtime.InteropServices.CollectionsMarshal.AsSpan(actors), p5,
                LocalEffect(player), raid.Read(scope, now).Second?.ActorTag);
    }

    private static XaiverDmuSelfObservation.Effect LocalEffect(IBattleChara player)
    {
        XaiverDmuSelfObservation.Effect local = default;
        foreach (var status in player.StatusList)
            local = local.Add(status.StatusId, status.SourceId, status.Param, status.RemainingTime);
        return local;
    }

    internal XaiverDmuSelfObservation.Reading? ReadBomb(Raid.Scope scope, long now)
    {
        if (scope.Zone != Raid.Dmu || Plugin.ObjectTable.LocalPlayer is not { CurrentHp: > 0 } player ||
            player.GameObjectId != scope.Player) return null;
        return selfBomb.Read(scope, now, LocalEffect(player));
    }

    internal (Raid.Cue? First, Raid.Cue? Second) ReadRaid(Raid.Scope scope, long now) =>
        raid.Read(scope, now);

    internal XaiverObjectiveReadout? Read(uint territory, uint duty, ulong player, long now) =>
        runtime.Read(territory, duty, player, now);
}
