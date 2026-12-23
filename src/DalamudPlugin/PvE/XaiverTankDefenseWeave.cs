using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.JobGauge.Types;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Game.ClientState.Objects.Types;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.UI;
using XaiverRotation.Engine;
using GameAction = Lumina.Excel.Sheets.Action;

namespace Xaiver.Dalamud;

internal static class XaiverTankDefenseWeave
{
    private const ulong Self = 0xE000_0000;
    internal readonly record struct Defense(XaiverJobUtilityWeave.Candidate Move, XaiverTankDefenseEvent? Event);
    internal static unsafe Defense? Find(ActionManager* manager, IPlayerCharacter actor, long now, XaiverTankDefenseReceipt receipt)
    {
        var job = actor.ClassJob.RowId;
        if (!XaiverTankDefensePolicy.Supported(job) || actor.IsCasting || Plugin.ClientState.IsPvP ||
            Plugin.DutyState.ContentFinderCondition.RowId == 0 || !Plugin.Condition[ConditionFlag.InCombat] ||
            actor.CurrentHp == 0 || actor.MaxHp == 0 || actor.GameObjectId == 0)
            return null;
        List<IPlayerCharacter> party = [actor];
        for (int i = 0; i < Math.Min(8, Plugin.PartyList.Length); i++)
            if (Plugin.PartyList[i]?.GameObject is IPlayerCharacter { CurrentHp: > 0, GameObjectId: not 0 } member &&
                party.All(p => p.GameObjectId != member.GameObjectId) && Within(actor, member, 30))
                party.Add(member);
        var sheet = Plugin.DataManager.GetExcelSheet<GameAction>();
        IPlayerCharacter? buster = null;
        XaiverTankDefenseEvent? busterEvent = null, raidEvent = null;
        IBattleNpc? raidCaster = null;
        float earliest = float.MaxValue, raidEarliest = float.MaxValue;
        int attackers = 0;
        foreach (var obj in Plugin.ObjectTable)
        {
            if (obj is not IBattleNpc enemy || !XaiverPveTarget.IsAttackable(enemy) ||
                (enemy.StatusFlags & StatusFlags.InCombat) == 0)
                continue;
            if (enemy.TargetObjectId == actor.GameObjectId && WithinHitbox(actor, enemy, 8)) attackers++;
            if (!enemy.IsCasting || enemy.IsCastInterruptible || enemy.CastActionId == 0 ||
                !sheet.TryGetRow(enemy.CastActionId, out var cast) || cast.IsPlayerAction || cast.IsPvP ||
                !XaiverTankDefensePolicy.CastImminent(enemy.CurrentCastTime, enemy.TotalCastTime, 5)) continue;
            var remaining = enemy.TotalCastTime - enemy.CurrentCastTime;
            if (remaining <= 3.5f && remaining < earliest &&
                party.FirstOrDefault(p => XaiverTankDefensePolicy.Tankbuster(enemy.CastActionId,
                    enemy.CastTargetObjectId, p.GameObjectId, p.ClassJob.RowId)) is { } recipient)
            {
                var observed = new XaiverTankDefenseEvent(enemy.GameObjectId, enemy.CastActionId,
                    recipient.GameObjectId, now+(long)(remaining*1000));
                if (!receipt.Allows(observed)) continue;
                buster = recipient;
                busterEvent = observed;
                earliest = remaining;
            }
            // Area classification alone is not a raidwide. Require an untargeted/self-centred
            // non-ground cast with room-scale radius, or a separately observed BMR raidwide.
            else if (remaining < raidEarliest && Within(actor, enemy, 30) &&
                party.All(p => Within(p, enemy, cast.EffectRange)) &&
                XaiverTankDefensePolicy.RaidwideCast(enemy.CastActionId,
                    enemy.CastTargetObjectId == 0 || enemy.CastTargetObjectId == Self ||
                    enemy.CastTargetObjectId == enemy.GameObjectId, cast.IsPlayerAction,
                    cast.IsPvP, cast.TargetArea, cast.Range, cast.EffectRange))
            {
                var observed = new XaiverTankDefenseEvent(enemy.GameObjectId, enemy.CastActionId,
                    0, now+(long)(remaining*1000));
                if (!receipt.Allows(observed)) continue;
                raidCaster = enemy;
                raidEvent = observed;
                raidEarliest = remaining;
            }
        }
        if (buster is not null && !XaiverTankDefensePolicy.Protected(ActiveStatuses(buster,earliest)))
        {
            var kind = buster.GameObjectId == actor.GameObjectId ? XaiverTankDefenseKind.SelfBuster : XaiverTankDefenseKind.AllyBuster;
            if (TryKind(kind, buster) is { } move) return new(move,busterEvent);
        }
        var bmrRaidwide = Plugin.TankDefenseRaidwideIn(actor.Position);
        receipt.ObserveBossMod(bmrRaidwide);
        var bmrEvent = new XaiverTankDefenseEvent(0,0,0,0,true);
        var raidLead = raidCaster is not null ? raidEarliest : bmrRaidwide ?? 0;
        if (party.Count >= 2 &&
            !party.Any(p => XaiverTankDefensePolicy.GroupProtected(ActiveStatuses(p,raidLead))) &&
            (raidCaster == null || !ActiveStatuses(raidCaster,raidLead).Contains(1193u)) &&
            ((raidCaster != null && (bmrRaidwide is not (>= .6f and <= 5) || receipt.Allows(bmrEvent))) || bmrRaidwide is >= .6f and <= 5 && receipt.Allows(bmrEvent)))
        {
            // Shake It Off consumes some personal mitigation. Don't strip it.
            if ((job != 21 || !XaiverTankDefensePolicy.Protected(ActiveStatuses(actor))) &&
                TryKind(XaiverTankDefenseKind.Raidwide, actor) is { } move)
                return new(move, raidEvent ?? bmrEvent);
            // Reprisal has a local radius: only a known casting enemy, never
            // a bare timing hint or an unrelated selected target.
            if (raidCaster is not null && Within(actor, raidCaster, 5) &&
                !ActiveStatuses(raidCaster,raidLead).Contains(1193u) &&
                Ready(new(7535,7535,22,"Reprisal"), actor) is { } reprisal) return new(reprisal,raidEvent);
        }
        if (XaiverTankDefensePolicy.TrashPressure(attackers, actor.CurrentHp, actor.MaxHp) &&
            !XaiverTankDefensePolicy.Protected(ActiveStatuses(actor)))
            return TryKind(XaiverTankDefenseKind.Trash, actor) is { } trash ? new(trash,null) : null;
        return null;

        XaiverJobUtilityWeave.Candidate? TryKind(XaiverTankDefenseKind kind, IPlayerCharacter recipient)
        {
            foreach (var action in XaiverTankDefensePolicy.Actions(job, actor.Level, kind))
                if (Ready(action, recipient) is { } result) return result;
            return null;
        }

        XaiverJobUtilityWeave.Candidate? Ready(XaiverTankDefenseAction action, IPlayerCharacter recipient)
        {
            var oath = job == 19 ? Plugin.JobGauges.Get<PLDGauge>().OathGauge : 0;
            if (!XaiverTankDefensePolicy.Resources(action, actor.Level, (int)actor.CurrentMp, oath) ||
                !Plugin.AllowsSkill(action.Parent, action.Row) || manager->GetAdjustedActionId(action.Parent) != action.Row ||
                !sheet.TryGetRow(action.Row, out var data) || data.IsPvP || !data.IsPlayerAction ||
                XaiverLocalActionRows.Key(data) != action.Name ||
                (action.Row is 7531 or 7535 ? !data.IsRoleAction : data.ClassJobCategory.RowId !=
                    (job switch {19u => 20u,21u => 22u,32u => 98u,_ => 149u})))
                return null;
            var link = data.UnlockLink.RowId;
            if (link != 0 && (UIState.Instance() == null || !UIState.Instance()->IsUnlockLinkUnlockedOrQuestCompleted(link)))
                return null;
            var target = action.Recipient ? recipient.GameObjectId : Self;
            if (!action.Recipient && recipient.GameObjectId != actor.GameObjectId ||
                action.Recipient && (!Within(actor, recipient, 25) || target == 0) ||
                (action.Row != 25754 && manager->IsRecastTimerActive(ActionType.Action, action.Row)) ||
                (action.Row == 25754 && manager->GetCurrentCharges(action.Row) == 0) ||
                manager->GetActionStatus(ActionType.Action, action.Row, target) != 0)
                return null;
            return new(action.Row, action.Name, target);
        }
    }

    private static IEnumerable<uint> ActiveStatuses(IBattleChara actor, float through = 0) =>
        actor.StatusList.Where(s => (!float.IsFinite(s.RemainingTime) || s.RemainingTime > through)).Select(s => s.StatusId);
    private static bool WithinHitbox(IGameObject a, IBattleNpc b, float range)
    {
        var d = Vector3.Distance(a.Position,b.Position);
        return float.IsFinite(d) && float.IsFinite(b.HitboxRadius) &&
            b.HitboxRadius >= 0 && d - b.HitboxRadius <= range;
    }
    private static bool Within(IGameObject a, IGameObject b, float range)
    {
        var distance = Vector3.Distance(a.Position, b.Position);
        return float.IsFinite(distance) && distance <= range;
    }
}
