using System;
using System.Numerics;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Game.ClientState.Objects.Types;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.UI;
using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

// A missing NPC combat flag is NOT new auto-target evidence. This scope is
// solely for the currently visible, injured enemy attacking the local party.
// Existing job planners remain responsible for sequence, resources and cast.
internal static class XaiverVisibleRangedEngagement
{
    private readonly record struct Proof(uint Job, byte Level, ulong Actor, nint ActorAddress, ulong Enemy, nint EnemyAddress, bool TargetlessDefense);
    [ThreadStatic] private static Proof? current;
    internal static bool Active => current.HasValue;
    internal static bool TargetlessDefense => current is { TargetlessDefense:true };

    private static float Maximum(uint job, int level) => job switch
    {
        19 when level >= 64 => 25,
        19 or 21 or 32 or 37 or 22 or 30 or 34 or 41 when level >= 15 => 20,
        39 when level >= 15 => 25,
        20 when level >= 40 => 10,
        _ => 0
    };

    private static (int Level, float Range) Row(uint job, uint row) => (job, row) switch
    {
        (19,24) or (21,46) or (32,3624) or (37,16143) or (22,90) or
        (30,2247) or (34,7486) or (41,34632) => (15,20),
        (19,7384) => (64,25),
        (39,24386) => (15,25),
        (39,24388) => (82,25),
        (41,34633) => (82,20),
        (20,25763) => (40,10),
        (20,16474) => (74,10),
        _ => (0,0)
    };

    private static float Distance(IPlayerCharacter actor, IBattleNpc enemy)
    {
        if (!float.IsFinite(enemy.HitboxRadius) || enemy.HitboxRadius < 0) return float.NaN;
        var planar = Vector2.Distance(new(actor.Position.X, actor.Position.Z), new(enemy.Position.X, enemy.Position.Z));
        var full = Vector3.Distance(actor.Position, enemy.Position);
        if (!float.IsFinite(planar) || !float.IsFinite(full) || planar - enemy.HitboxRadius <= XaiverMeleeUptime.MeleeReach)
            return float.NaN;
        return full - enemy.HitboxRadius;
    }

    internal static bool CanKeep(IPlayerCharacter actor, IBattleNpc enemy)
    {
        if (Plugin.IsTraining || Plugin.IsTeachingProbe || !Plugin.ClientState.IsLoggedIn ||
            Plugin.ClientState.IsPvP || Plugin.Transitioning || Plugin.ViewingCutscene ||
            !Plugin.Condition[ConditionFlag.InCombat] || Plugin.Condition[ConditionFlag.Unconscious] ||
            actor.GameObjectId is 0 or 0xE0000000 || actor.Address == 0 || actor.CurrentHp == 0 ||
            Plugin.ObjectTable.LocalPlayer is not { } local || local.GameObjectId != actor.GameObjectId ||
            local.Address != actor.Address || local.CurrentHp == 0 || local.ClassJob.RowId != actor.ClassJob.RowId ||
            local.Level != actor.Level || enemy.GameObjectId is 0 or 0xE0000000 || enemy.Address == 0 ||
            Plugin.TargetManager.Target is not IBattleNpc selected || selected.GameObjectId != enemy.GameObjectId ||
            selected.Address != enemy.Address ||
            Plugin.ObjectTable.SearchById(enemy.GameObjectId) is not IBattleNpc observed ||
            observed.GameObjectId != enemy.GameObjectId || observed.Address != enemy.Address || !XaiverPveTarget.CanDamage(observed) ||
            (observed.StatusFlags & StatusFlags.InCombat) != 0 ||
            observed.MaxHp == 0 || observed.CurrentHp == 0 || observed.CurrentHp >= observed.MaxHp)
            return false;
        var distance=Distance(local,observed);
        if (!float.IsFinite(distance) || distance > Maximum(actor.ClassJob.RowId,actor.Level)) return false;
        var victim=observed.TargetObjectId;
        if (victim == actor.GameObjectId) return true;
        if (victim is 0 or 0xE0000000) return false;
        for (var i=0; i<Math.Min(Plugin.PartyList.Length,8); i++)
            if (Plugin.PartyList[i]?.GameObject is IPlayerCharacter { CurrentHp: > 0 } ally &&
                ally.GameObjectId == victim && ally.Address != 0 && (ally.StatusFlags & StatusFlags.Hostile)==0)
                return true;
        return false;
    }

    internal static IDisposable Begin(IPlayerCharacter actor, IBattleNpc target, bool enabled, bool targetlessDefense = true)
    {
        var prior=current;
        current=enabled ? new(actor.ClassJob.RowId,actor.Level,actor.GameObjectId,actor.Address,target.GameObjectId,target.Address,targetlessDefense) : null;
        return new Scope(prior);
    }

    private sealed class Scope(Proof? previous):IDisposable
    {
        public void Dispose()=>current=previous;
    }

    internal static bool RangedEngaged(IPlayerCharacter actor,IBattleNpc target) =>
        (target.StatusFlags & StatusFlags.InCombat)!=0 ||
        current is { } p && p.Actor==actor.GameObjectId && p.ActorAddress==actor.Address &&
        p.Enemy==target.GameObjectId && p.EnemyAddress==target.Address && CanKeep(actor,target);

    internal static bool IndependentDefenseMatches(uint row, ulong target, string name,
        uint verifiedRow, ulong verifiedTarget, string verifiedName, bool hasEvent) =>
        row!=0 && row==verifiedRow && target==verifiedTarget && name==verifiedName &&
        (!TargetlessDefense || hasEvent);

    internal static unsafe bool SubmissionAllowed(ActionManager* manager,uint row,ulong target)
    {
        if (current is not { } p) return true;
        if (manager==null || target!=p.Enemy ||
            Plugin.ObjectTable.LocalPlayer is not { } actor || actor.GameObjectId!=p.Actor || actor.Address!=p.ActorAddress ||
            actor.Level!=p.Level || actor.ClassJob.RowId!=p.Job ||
            Plugin.ObjectTable.SearchById(target) is not IBattleNpc enemy || enemy.Address!=p.EnemyAddress ||
            !CanKeep(actor,enemy) || actor.IsCasting || manager->ActionQueued ||
            !float.IsFinite(manager->AnimationLock) || manager->AnimationLock!=0 ||
            Plugin.WaitingForActionConfirmation(manager,Environment.TickCount64))
            return false;
        var (minimum, range)=Row(p.Job,row);
        if (minimum==0 || actor.Level<minimum || Distance(actor,enemy)>range ||
            (p.Job==20 && row!=XaiverMonkRangedChakra.ExpectedRow(actor.Level))) return false;
        var sheet=Plugin.DataManager.GetExcelSheet<Lumina.Excel.Sheets.Action>();
        if (!sheet.TryGetRow(row,out var data) || data.RowId!=row || data.IsPvP || !data.IsPlayerAction ||
            data.IsRoleAction || data.AffectsPosition || data.TargetArea || !data.CanTargetHostile ||
            data.ClassJobLevel>actor.Level || XaiverLocalActionRows.Key(data) is null ||
            (p.Job==20 ? data.ActionCategory.RowId!=4u : data.ActionCategory.RowId is not (2u or 3u)) ||
            manager->GetAdjustedActionId(row)!=row || !Plugin.AllowsSkill(row))
            return false;
        if (data.UnlockLink.RowId !=0 && (UIState.Instance()==null ||
            !UIState.Instance()->IsUnlockLinkUnlockedOrQuestCompleted(data.UnlockLink.RowId))) return false;
        return XaiverNativeHostileRange.Allows(row,target) &&
            XaiverLiveDiagnostics.Readiness(manager->GetActionStatus(ActionType.Action,row,target),row)==0;
    }
}
