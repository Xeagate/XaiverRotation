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
        // Ordinary registered casts are separately verified four-player safety hints, not a new action sender.
        var ordinary = XaiverNativeDamageEventSpec.HasOrdinarySpec(zone);
        var partySize = XaiverNativeDamageEventSpec.ExactPartySizeFor(zone);
        if (zone != 733 && spec is null && !ordinary) return default;
        if (Plugin.PartyList.IsAlliance || ordinary && Plugin.PartyList.Length != partySize) return default;
        var party = new Dictionary<ulong, IPlayerCharacter> { [actor.GameObjectId] = actor };
        for (var i = 0; i < Math.Min(8, Plugin.PartyList.Length); i++)
        {
            if (Plugin.PartyList[i]?.GameObject is not IPlayerCharacter ally ||
                ally.IsDead || ally.CurrentHp == 0 || ally.GameObjectId == 0 ||
                (ally.StatusFlags & StatusFlags.Hostile) != 0) return default;
            party[ally.GameObjectId] = ally;
        }
        if (party.Count < 2 || ordinary && party.Count != partySize) return default;
        if (ordinary && !ExactOrdinaryParty(actor,party,partySize!.Value)) return default;
        // Stigma preserves the original one-boss guard. Other registered
        // ordinary scopes resolve the active cast's exact OID below instead
        // of assuming a single boss per territory.
        if (zone==XaiverNativeDamageEventSpec.StigmaTerritory &&
            (XaiverNativeDamageEventSpec.UniqueBossFor(zone) is not { } boss ||
             !XaiverNativeDamageEvidence.UniqueLivingBoss(boss))) return default;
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
                !CastPendingImpact(e.CurrentCastTime,e.TotalCastTime) ||
                !sheet.TryGetRow(e.CastActionId,out var cast) || cast.IsPlayerAction || cast.IsPvP ||
                cast.TargetArea) continue;
            var seconds=e.TotalCastTime-e.CurrentCastTime;
            if (ordinary)
            {
                if (XaiverNativeDamageEventSpec.Find(zone,e.CastActionId) is not { } recipe ||
                    e.IsDead || e.CurrentHp==0 || actor.Level==0 ||
                    !XaiverNativeDamageEvidence.MatchShape(recipe,zone,e,cast) ||
                    recipe.ContentFinder!=0 && !XaiverNativeDamageEvidence.ExactOrdinaryEvent(recipe,actor,e,cast))continue;
                if (recipe.Kind==XaiverNativeDamageKind.Tankbuster &&
                    party.TryGetValue(e.CastTargetObjectId,out var recipient) &&
                    XaiverTankDefensePolicy.Supported(recipient.ClassJob.RowId) &&
                    XaiverNativeDamageEvidence.WithinHitbox(recipient,e,recipe.Range))
                    buster=Earlier(buster,seconds);
                if (recipe.Kind==XaiverNativeDamageKind.Raidwide &&
                    recipe.MatchesRecipient(e.CastTargetObjectId,e.GameObjectId,0) &&
                    Covered(party.Values,e.Position,recipe.Radius))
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

    private static bool ExactOrdinaryParty(IPlayerCharacter actor,Dictionary<ulong,IPlayerCharacter> party,int partySize)
    {
        var ids=new HashSet<ulong>();
        var entityIds=new HashSet<uint>();
        int tanks=0;
        for (var i=0;i<partySize;i++)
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

    // These hints only retain resources or an existing protection; they never
    // authorize casting mitigation. Keep the final positive read-bar interval,
    // unlike the shared 600ms minimum lead used by actual mitigation senders.
    private static bool CastPendingImpact(float current, float total) =>
        float.IsFinite(current) && float.IsFinite(total) && current >= 0 &&
        total > current && total - current <= 5f;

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
