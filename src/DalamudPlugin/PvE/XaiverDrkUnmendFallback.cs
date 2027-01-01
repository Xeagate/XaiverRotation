using System;
using System.Numerics;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Game.ClientState.Objects.Types;
using FFXIVClientStructs.FFXIV.Client.Game;
using NativeGameObject=FFXIVClientStructs.FFXIV.Client.Game.Object.GameObject;
using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

// Only the actual existing DRK GCD tail may call this. Never retarget or
// bypass a protected cast/stop, an accepted submission, or an active GCD.
internal static class XaiverDrkUnmendFallback
{
    internal const uint Row = 3624;
    // Only ordinary, self-targeted combo fillers can yield to the ranged GCD when the
    // fresh three-hit footprint vanished. Free/committed spenders retain their stricter path.
    internal static bool OrdinaryAreaFiller(uint row,ulong target) => row is 3621 or 16468 && target == 0xE0000000;
    // A currently selected, already-damaged hostile can briefly lack the NPC's
    // combat flag while the local player is still in combat. Do not turn that
    // missing bit into a total ranged GCD blackout when actual hostile targeting
    // proves the encounter. This alternate proof never scans, retargets, initiates
    // combat, or allows an untouched enemy; it applies only to this DRK row.
    internal static bool Engaged(IPlayerCharacter actor,IBattleNpc target,ulong visibleAtEntry)
    {
        if ((target.StatusFlags & StatusFlags.InCombat) != 0) return true;
        if (Plugin.IsTraining || Plugin.IsTeachingProbe || !Plugin.ClientState.IsLoggedIn ||
            Plugin.ClientState.IsPvP || Plugin.Transitioning || Plugin.ViewingCutscene ||
            !Plugin.Condition[ConditionFlag.InCombat] || Plugin.Condition[ConditionFlag.Unconscious] ||
            actor.ClassJob.RowId != 32 || actor.CurrentHp == 0 || actor.Address == 0 ||
            Plugin.ObjectTable.LocalPlayer is not { } local || local.GameObjectId != actor.GameObjectId ||
            local.Address != actor.Address || local.ClassJob.RowId != 32 || local.CurrentHp == 0 ||
            target.GameObjectId is 0 or 0xE0000000 || target.GameObjectId != visibleAtEntry ||
            Plugin.TargetManager.Target?.GameObjectId != visibleAtEntry ||
            target.Address == 0 || Plugin.ObjectTable.SearchById(target.GameObjectId) is not IBattleNpc observed ||
            observed.Address != target.Address || !XaiverPveTarget.CanDamage(observed) ||
            observed.CurrentHp == 0 || observed.MaxHp == 0 || observed.CurrentHp >= observed.MaxHp)
            return false;
        // A full, unrelated, absent-target or soft-selected enemy still requires the original native combat flag.
        var victim = observed.TargetObjectId;
        if (victim == actor.GameObjectId) return true;
        for (int i = 0; i < Math.Min(Plugin.PartyList.Length, 8); i++)
            if (Plugin.PartyList[i]?.GameObject is IPlayerCharacter { CurrentHp: > 0 } ally &&
                ally.GameObjectId == victim && victim is not (0 or 0xE0000000) &&
                (ally.StatusFlags & StatusFlags.Hostile) == 0) return true;
        return false;
    }

    // Same evidence for the ordinary GCD candidate (including early queue) and
    // the native-ready fallback. Native row/range/queue checks stay unchanged.
    internal static bool MayPlan(IPlayerCharacter actor,IBattleNpc target,ulong visibleAtEntry,bool gcd,
        float distance,bool meleeReady,bool areaReady) =>
        XaiverDarkKnightPolicy.MayUseUnmend(actor.Level,gcd,Engaged(actor,target,visibleAtEntry),
            distance,meleeReady,areaReady);

    internal static bool SubmissionEngaged(ulong id) =>
        Plugin.ObjectTable.LocalPlayer is { } actor &&
        Plugin.ObjectTable.SearchById(id) is IBattleNpc target && XaiverPveTarget.CanDamage(target) &&
        Engaged(actor,target,id);

    // Near-range UI/geometry is not sufficient to override an actual client range or sight veto.
    // This is a native-ready tail only; ordinary planning, prequeue and legal area/spender choices remain first.
    private static unsafe bool NativeStarterRangeVeto(ActionManager* manager,IPlayerCharacter actor,IBattleNpc target)
    {
        const uint starter=3617;
        if (!Plugin.DataManager.GetExcelSheet<global::Lumina.Excel.Sheets.Action>().TryGetRow(starter,out var data) ||
            data.RowId!=starter || data.ClassJob.RowId!=32 || data.ClassJobCategory.RowId!=98 ||
            data.ClassJobLevel!=1 || data.ActionCategory.RowId!=3 || data.CastType!=1 || data.EffectRange!=0 ||
            data.Range!=-1 || data.Cast100ms!=0 || !data.IsPlayerAction || data.IsRoleAction || data.IsPvP ||
            data.AffectsPosition || data.TargetArea || !data.CanTargetHostile || data.CanTargetSelf ||
            data.CanTargetParty || data.CanTargetAlliance || data.CanTargetAlly ||
            XaiverLocalActionRows.Key(data)!="Hard Slash" || manager->GetAdjustedActionId(starter)!=starter ||
            !Plugin.AllowsSkill(starter)) return false;
        var code=(uint)ActionManager.GetActionInRangeOrLoS(starter,(NativeGameObject*)actor.Address,(NativeGameObject*)target.Address);
        return XaiverOrdinaryHostileRangePolicy.IsConfirmedNativeVeto(code);
    }

    internal static unsafe bool Ready(ActionManager* manager,IPlayerCharacter actor,IBattleNpc target,
        ulong visibleAtEntry,uint gcdReference,uint priorRow,ulong priorTarget,bool protectedSequence,XaiverActionRejectionBackoff receipt,long now,bool freshAreaLoss=false)
    {
        if (manager == null || Plugin.IsTraining || Plugin.IsTeachingProbe || !Plugin.ClientState.IsLoggedIn ||
            Plugin.ClientState.IsPvP || Plugin.Transitioning || Plugin.ViewingCutscene ||
            !Plugin.Condition[ConditionFlag.InCombat] || Plugin.Condition[ConditionFlag.Unconscious] ||
            actor.ClassJob.RowId != 32 || actor.Level < 15 || actor.CurrentHp == 0 || actor.Address == 0 ||
            Plugin.ObjectTable.LocalPlayer is not { } local || local.GameObjectId != actor.GameObjectId ||
            local.Address != actor.Address || local.ClassJob.RowId != 32 || local.CurrentHp == 0 ||
            (Plugin.TargetManager.Target?.GameObjectId ?? 0) != visibleAtEntry ||
            target.GameObjectId is 0 or 0xE0000000 || target.Address == 0 ||
            Plugin.ObjectTable.SearchById(target.GameObjectId) is not IBattleNpc observed || observed.Address != target.Address ||
            !XaiverPveTarget.CanDamage(observed) || !Engaged(actor,observed,visibleAtEntry) ||
            actor.IsCasting || manager->ActionQueued || Plugin.WaitingForActionConfirmation(manager,now) ||
            !float.IsFinite(manager->AnimationLock) || manager->AnimationLock != 0 ||
            gcdReference == 0 || manager->IsRecastTimerActive(ActionType.Action,gcdReference) ||
            priorRow == Row || receipt.IsBlocked(Row,observed.GameObjectId,now)) return false;
        // Keep the existing geometry boundary. Native legality is rechecked as
        // well; no new hitbox/range or automatic target-selection rule here.
        if (!float.IsFinite(observed.HitboxRadius) || observed.HitboxRadius < 0) return false;
        var distance=Math.Max(0,Vector2.Distance(new(actor.Position.X,actor.Position.Z),
            new(observed.Position.X,observed.Position.Z))-observed.HitboxRadius);
        if (!XaiverDarkKnightPolicy.MayUseUnmend(actor.Level,true,true,distance,false,false) &&
            !(float.IsFinite(distance) && distance <= XaiverMeleeUptime.MeleeReach &&
              NativeStarterRangeVeto(manager,actor,observed))) return false;
        // A genuinely selected prior GCD must have an actual row/target rejection
        // receipt or a fresh, recognized native range/LOS veto. A mere global
        // stop, unavailable unknown response or still-legal prior is not evidence.
        // A committed free spender/chain requires affirmative native range/LOS
        // denial; its actual rejection receipt alone does not relinquish it.
        if (priorRow != 0)
        {
            if (priorTarget != observed.GameObjectId && priorTarget != 0xE0000000 && priorTarget != actor.GameObjectId) return false;
            if (!(freshAreaLoss && !protectedSequence && OrdinaryAreaFiller(priorRow,priorTarget)) &&
                (protectedSequence || !receipt.IsBlocked(priorRow,priorTarget,now)))
            {
                if (priorTarget != observed.GameObjectId) return false;
                var previousRange=(uint)ActionManager.GetActionInRangeOrLoS(priorRow,
                    (NativeGameObject*)actor.Address,(NativeGameObject*)observed.Address);
                if (!XaiverOrdinaryHostileRangePolicy.IsConfirmedNativeVeto(previousRange)) return false;
            }
        }
        var sheet=Plugin.DataManager.GetExcelSheet<global::Lumina.Excel.Sheets.Action>();
        // Source-pinned Action.csv 5d45773d: instantaneous, ordinary hostile
        // Lv15 Spell GCD (not category3 weaponskill, unlike most tank attacks).
        return sheet.TryGetRow(Row,out var data) && data.RowId==Row && data.ClassJob.RowId==32 &&
            data.ClassJobCategory.RowId==98 && data.ClassJobLevel==15 && data.ActionCategory.RowId==2 &&
            data.UnlockLink.RowId==0 && data.Range==20 && data.Cast100ms==0 && data.CastType==1 && data.EffectRange==0 &&
            data.IsPlayerAction && !data.IsRoleAction && !data.IsPvP && !data.AffectsPosition && !data.TargetArea &&
            data.CanTargetHostile && !data.CanTargetSelf && !data.CanTargetParty && !data.CanTargetAlliance && !data.CanTargetAlly &&
            XaiverLocalActionRows.Key(data)=="Unmend" && manager->GetAdjustedActionId(Row)==Row &&
            Plugin.AllowsSkill(Row) && XaiverNativeHostileRange.Allows(Row,observed.GameObjectId) &&
            !manager->IsRecastTimerActive(ActionType.Action,Row) &&
            XaiverLiveDiagnostics.Readiness(manager->GetActionStatus(ActionType.Action,Row,observed.GameObjectId),Row)==0;
    }
}
