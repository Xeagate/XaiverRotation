using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Game.ClientState.Objects.Types;
using FFXIVClientStructs.FFXIV.Client.Game;
using XaiverRotation.Engine;
using GameAction = Lumina.Excel.Sheets.Action;

namespace Xaiver.Dalamud;

/// <summary>Read-only conservative safety signals. Never returns an action or a BMR receipt.</summary>
internal static class XaiverNativeHealerDamageHint
{
    internal readonly record struct Timing(float? Raidwide, float? Tankbuster)
    {
        internal bool DamageSoon => Raidwide.HasValue || Tankbuster.HasValue;
    }

    internal static bool DamageSoon(float? externalRaid, float? externalBuster, IPlayerCharacter? actor) =>
        externalRaid is >= 0 and <= 5 || externalBuster is >= 0 and <= 5 ||
        actor is not null && Observe(actor).DamageSoon;

    internal static bool TankbusterSoon(float? externalBuster, IPlayerCharacter? actor) =>
        externalBuster is >= 0 and <= 5 || actor is not null && Observe(actor).Tankbuster.HasValue;

    internal static Timing Observe(IPlayerCharacter actor)
    {
        if (!Plugin.ClientState.IsLoggedIn || Plugin.ClientState.IsPvP || Plugin.Transitioning ||
            Plugin.ViewingCutscene || !Plugin.Condition[ConditionFlag.InCombat] ||
            actor.IsDead || actor.CurrentHp == 0 || actor.GameObjectId == 0 ||
            Plugin.ObjectTable.LocalPlayer?.GameObjectId != actor.GameObjectId) return default;
        var zone = Plugin.ClientState.TerritoryType;
        var spec = XaiverPartyRaidwideSpec.For(zone);
        // Stigma Arch Lambda is a separately verified four-player safety hint, not a new action sender.
        var stigma = zone == 986;
        if (zone != 733 && spec is null && !stigma) return default;
        if (Plugin.PartyList.IsAlliance || stigma && Plugin.PartyList.Length != 4) return default;
        var party = new Dictionary<ulong, IPlayerCharacter> { [actor.GameObjectId] = actor };
        for (var i = 0; i < Math.Min(8, Plugin.PartyList.Length); i++)
        {
            if (Plugin.PartyList[i]?.GameObject is not IPlayerCharacter ally ||
                ally.IsDead || ally.CurrentHp == 0 || ally.GameObjectId == 0 ||
                (ally.StatusFlags & StatusFlags.Hostile) != 0) return default;
            party[ally.GameObjectId] = ally;
        }
        if (party.Count < 2 || stigma && party.Count != 4) return default;
        if (stigma && !ExactStigmaParty(actor,party)) return default;
        if (stigma)
        {
            int livingArchLambdas=0;
            foreach (var obj in Plugin.ObjectTable)
                if (obj is IBattleNpc { BaseId:0x3416, IsDead:false, CurrentHp:>0 })
                    livingArchLambdas++;
            if (livingArchLambdas!=1) return default;
        }
        float? raid = null, buster = null;
        var seen = new HashSet<ulong>();
        var sheet = Plugin.DataManager.GetExcelSheet<GameAction>();
        foreach (var obj in Plugin.ObjectTable)
        {
            if (obj is not IBattleNpc e || e.GameObjectId == 0) continue;
            // A duplicate native object identity is an ambiguous frame; do not guess.
            if (!seen.Add(e.GameObjectId)) return default;
            if (!XaiverPveTarget.IsAttackable(e) || (e.StatusFlags & StatusFlags.InCombat) == 0 ||
                !e.IsCasting || e.IsCastInterruptible || e.CastActionType != (byte)ActionType.Action ||
                !XaiverTankDefensePolicy.CastImminent(e.CurrentCastTime,e.TotalCastTime,5) ||
                !sheet.TryGetRow(e.CastActionId,out var cast) || cast.IsPlayerAction || cast.IsPvP ||
                cast.TargetArea) continue;
            var seconds=e.TotalCastTime-e.CurrentCastTime;
            if (stigma)
            {
                // AE20c775d d08stigma and PR a2caabed D082ArchLambda confirm this actor and
                // cast pair; XIVAPI Action 25524/25525 verifies exact shape and target metadata.
                if (e.BaseId != 0x3416 || e.IsDead || e.CurrentHp==0 || cast.RowId!=e.CastActionId || actor.Level == 0 ||
                    Math.Abs(e.TotalCastTime-5f)>.15f || cast.Cast100ms!=50 || cast.ActionCategory.RowId!=4) continue;
                if (e.CastActionId==25525 && cast.Range==6 && cast.EffectRange==0 && cast.CastType==1 && cast.AttackType.RowId==3 &&
                    cast.CanTargetHostile && !cast.CanTargetSelf &&
                    party.TryGetValue(e.CastTargetObjectId,out var recipient) &&
                    XaiverTankDefensePolicy.Supported(recipient.ClassJob.RowId) && WithinHitbox(recipient,e,6))
                    buster=Earlier(buster,seconds);
                if (e.CastActionId==25524 && cast.Range==0 && cast.EffectRange==40 && cast.CastType==2 && cast.AttackType.RowId==5 &&
                    cast.CanTargetSelf && !cast.CanTargetHostile &&
                    (e.CastTargetObjectId==0 || e.CastTargetObjectId==0xE000_0000 || e.CastTargetObjectId==e.GameObjectId) &&
                    Covered(party.Values,e.Position,40))
                    raid=Earlier(raid,seconds);
                continue;
            }
            if (zone == 733 && e.BaseId == XaiverUcobRaidPreview.Twintania && e.CastActionId == 9897 &&
                Math.Abs(e.TotalCastTime-4f)<=.15f && cast.Cast100ms==40 &&
                party.TryGetValue(e.CastTargetObjectId,out var target) &&
                XaiverTankDefensePolicy.Supported(target.ClassJob.RowId))
                buster = Earlier(buster,seconds);

            if (spec is not { } r || e.BaseId != r.BossOid || e.CastActionId != r.Action ||
                actor.Level == 0 || actor.Level > r.SyncLevel ||
                Math.Abs(e.TotalCastTime*1000-r.CastMs)>150 || cast.Cast100ms!=r.CastMs/100 ||
                cast.CastType!=r.CastType || cast.ActionCategory.RowId!=r.ActionCategory ||
                cast.AttackType.RowId!=5 || !cast.CanTargetSelf || cast.CanTargetHostile ||
                !(e.CastTargetObjectId==0 || e.CastTargetObjectId==0xE000_0000 || e.CastTargetObjectId==e.GameObjectId) ||
                cast.Range!=0 || cast.EffectRange!=r.Radius ||
                !Covered(party.Values,e.Position,r.Radius)) continue;
            raid = Earlier(raid,seconds);
        }
        return new(raid,buster);
    }

    private static bool ExactStigmaParty(IPlayerCharacter actor,Dictionary<ulong,IPlayerCharacter> party)
    {
        var ids=new HashSet<ulong>();
        var entityIds=new HashSet<uint>();
        int tanks=0;
        for (var i=0;i<4;i++)
        {
            if (Plugin.PartyList[i] is not { } slot ||
                slot.GameObject is not IPlayerCharacter ally ||
                ally.EntityId==0 || slot.EntityId!=ally.EntityId ||
                !ids.Add(ally.GameObjectId) || !entityIds.Add(ally.EntityId) ||
                ally.MaxHp==0 || ally.CurrentHp>ally.MaxHp || !party.ContainsKey(ally.GameObjectId))
                return false;
            if(XaiverTankDefensePolicy.Supported(ally.ClassJob.RowId))tanks++;
        }
        return ids.Contains(actor.GameObjectId) && tanks==1;
    }

    // A cast may remain locked after its target moves away. Range failure is unknown,
    // not permission to assume a safe frame; match the conservative tank evidence.
    private static bool WithinHitbox(IGameObject a,IBattleNpc b,float range)
    {
        var d=Vector3.Distance(a.Position,b.Position);
        return float.IsFinite(d) && float.IsFinite(b.HitboxRadius) &&
            b.HitboxRadius>=0 && d-b.HitboxRadius<=range;
    }

    private static float Earlier(float? old,float next) => old is { } prior ? Math.Min(prior,next) : next;
    private static bool Covered(IEnumerable<IPlayerCharacter> party,Vector3 center,int radius)
    {
        foreach(var p in party)
        {
            var distance=Vector3.DistanceSquared(p.Position,center);
            if(!float.IsFinite(distance)||distance>radius*radius)return false;
        }
        return true;
    }
}
