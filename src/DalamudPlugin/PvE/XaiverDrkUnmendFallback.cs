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
    internal static unsafe bool Ready(ActionManager* manager,IPlayerCharacter actor,IBattleNpc target,
        ulong visibleAtEntry,uint gcdReference,uint priorRow,ulong priorTarget,bool protectedSequence,XaiverActionRejectionBackoff receipt,long now)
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
            !XaiverPveTarget.CanDamage(observed) || (observed.StatusFlags & StatusFlags.InCombat) == 0 ||
            actor.IsCasting || manager->ActionQueued || Plugin.WaitingForActionConfirmation(manager,now) ||
            !float.IsFinite(manager->AnimationLock) || manager->AnimationLock != 0 ||
            gcdReference == 0 || manager->IsRecastTimerActive(ActionType.Action,gcdReference) ||
            priorRow == Row || receipt.IsBlocked(Row,observed.GameObjectId,now)) return false;
        // Keep the existing geometry boundary. Native legality is rechecked as
        // well; no new hitbox/range or automatic target-selection rule here.
        if (!float.IsFinite(observed.HitboxRadius) || observed.HitboxRadius < 0) return false;
        var distance=Math.Max(0,Vector2.Distance(new(actor.Position.X,actor.Position.Z),
            new(observed.Position.X,observed.Position.Z))-observed.HitboxRadius);
        if (!XaiverDarkKnightPolicy.MayUseUnmend(actor.Level,true,true,distance,false,false)) return false;
        // A genuinely selected prior GCD must have an actual row/target rejection
        // receipt or a fresh, recognized native range/LOS veto. A mere global
        // stop, unavailable unknown response or still-legal prior is not evidence.
        // A committed free spender/chain requires affirmative native range/LOS
        // denial; its actual rejection receipt alone does not relinquish it.
        if (priorRow != 0)
        {
            if (priorTarget != observed.GameObjectId && priorTarget != 0xE0000000 && priorTarget != actor.GameObjectId) return false;
            if (protectedSequence || !receipt.IsBlocked(priorRow,priorTarget,now))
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
