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
using FFXIVClientStructs.FFXIV.Common.Component.BGCollision;
using FFXIVClientStructs.FFXIV.Client.System.Framework;
using XaiverRotation.Engine;
using GameAction = Lumina.Excel.Sheets.Action;

namespace Xaiver.Dalamud;

/// <summary>One shared receipt, adapter-owned weave budget. No offensive AoE mode, no unverified caster targeting.</summary>
internal static class XaiverPartyMitigationWeave
{
    private const ulong Self = 0xE000_0000;
    private static readonly XaiverPartyMitigationReceipt receipt = new();
    private static ulong lastActor;
    private static uint lastJob, lastTerritory;
    private static long nextAttempt;
    private static long ownCollectiveUntil;
    private static ulong ownCollectiveActor;

    internal static void Reset()
    {
        receipt.Reset();
        nextAttempt = 0;
        ownCollectiveUntil = 0;
        ownCollectiveActor = 0;
    }

    // A manually initiated channel is always protected. Only our exact accepted 3613
    // submission is allowed to tap-release normally while the mitigation persists.
    internal static bool MayReleaseOwnCollective(IPlayerCharacter actor, long now) =>
        actor.ClassJob.RowId == 33 && actor.GameObjectId != 0 &&
        actor.GameObjectId == ownCollectiveActor && now <= ownCollectiveUntil &&
        Plugin.SavedJobOptionConfiguration is { } cfg &&
        XaiverPartyMitigationPolicy.Enabled(33, cfg.AutoNonTankPartyMitigationJobs);

    internal static unsafe bool TryUse(ActionManager* manager, IPlayerCharacter actor, bool weave, long now,
        bool stationary = false)
    {
        var job = actor.ClassJob.RowId;
        var territory = Plugin.ClientState.TerritoryType;
        if (lastActor != actor.GameObjectId || lastJob != job || lastTerritory != territory)
        {
            Reset();
            (lastActor, lastJob, lastTerritory) = (actor.GameObjectId, job, territory);
        }
        if (!Plugin.Condition[ConditionFlag.InCombat])
        {
            Reset();
            return false;
        }
        var config = Plugin.SavedJobOptionConfiguration;
        if (!XaiverPartyMitigationPolicy.Legal(job, config?.AutoNonTankPartyMitigationJobs,
            Plugin.Condition[ConditionFlag.InCombat], Plugin.IsTraining || Plugin.IsTeachingProbe,
            Plugin.TimelinePlayback.IsArmed || Plugin.TimelinePlayback.IsAutoFollowEnabled || Plugin.TimelineExecutor.Active,
            weave, XaiverManualChannel.Active(actor)) ||
            Plugin.ClientState.IsPvP || !Plugin.ClientState.IsLoggedIn || Plugin.Transitioning || Plugin.ViewingCutscene ||
            Plugin.Condition[ConditionFlag.Unconscious] || Plugin.DutyState.ContentFinderCondition.RowId == 0 ||
            actor.GameObjectId == 0 || actor.CurrentHp == 0 || actor.IsCasting ||
            manager == null || manager->ActionQueued || Plugin.WaitingForActionConfirmation(manager, now) ||
            !float.IsFinite(manager->AnimationLock) || manager->AnimationLock != 0 || now < nextAttempt)
            return false;

        var party = new List<IPlayerCharacter> { actor };
        for (var i = 0; i < Math.Min(8, Plugin.PartyList.Length); i++)
        {
            var member = Plugin.PartyList[i];
            if (member?.GameObject is not IPlayerCharacter ally)
                return false; // unknown party coverage is not a trigger.
            if (ally.CurrentHp == 0 || ally.IsDead) continue;
            if (ally.GameObjectId == 0 || (ally.StatusFlags & StatusFlags.Hostile) != 0) return false;
            if (party.All(p => p.GameObjectId != ally.GameObjectId)) party.Add(ally);
        }
        if (party.Count < 2) return false;

        var lead = XaiverBmrControlPolicy.RaidwideLead(config?.BmrRaidwideLeadSeconds);
        var sheet = Plugin.DataManager.GetExcelSheet<GameAction>();
        IBattleNpc? caster = null;
        XaiverPartyMitigationEvent? candidate = null;
        float nativeLead = float.MaxValue;
        foreach (var obj in Plugin.ObjectTable)
        {
            if (obj is not IBattleNpc enemy || !XaiverPveTarget.IsAttackable(enemy) ||
                (enemy.StatusFlags & StatusFlags.InCombat) == 0 || !enemy.IsCasting || enemy.IsCastInterruptible ||
                enemy.CastActionId == 0 || !sheet.TryGetRow(enemy.CastActionId, out var cast) ||
                !XaiverTankDefensePolicy.CastImminent(enemy.CurrentCastTime, enemy.TotalCastTime, lead) ||
                !XaiverTankDefensePolicy.RaidwideCast(enemy.CastActionId,
                    enemy.CastTargetObjectId == 0 || enemy.CastTargetObjectId == Self || enemy.CastTargetObjectId == enemy.GameObjectId,
                    cast.IsPlayerAction, cast.IsPvP, cast.TargetArea, cast.Range, cast.EffectRange) ||
                !party.All(p => Within(p.Position, enemy.Position, cast.EffectRange)))
                continue;
            var remaining = enemy.TotalCastTime - enemy.CurrentCastTime;
            var e = new XaiverPartyMitigationEvent(enemy.GameObjectId, enemy.CastActionId, now + (long)(remaining*1000), false);
            if (remaining >= nativeLead || !receipt.Allows(e)) continue;
            caster = enemy;
            candidate = e;
            nativeLead = remaining;
        }
        var bmr = Plugin.TankDefenseRaidwideIn(actor.Position);
        receipt.ObserveBmr(bmr);
        var bmrLead = XaiverPartyMitigationPolicy.WithinLead(bmr, lead, 5) ? bmr!.Value : float.MaxValue;
        var sameBmr = candidate.HasValue && bmrLead != float.MaxValue && MathF.Abs(nativeLead - bmrLead) <= 1.5f;
        // A different earlier BMR-only event may be handled by a self/group skill, never a hostile ability.
        if (bmrLead < nativeLead && !sameBmr)
        {
            candidate = new(0,0,now+(long)(bmrLead*1000),true);
            caster = null;
        }
        if (candidate is not { } selected || !receipt.Allows(selected)) return false;
        XaiverMitigationObservation.Party(actor,selected,now,XaiverMitigationJournal.Decision.Selected,"團傷預判已通過事件核對，正在檢查職業團減。");
        var seconds = selected.BmrOnly ? bmrLead : nativeLead;
        foreach (var action in XaiverPartyMitigationPolicy.Actions(job))
        {
            if (!XaiverPartyMitigationPolicy.WithinLead(seconds,lead,action.Latest) || actor.Level < action.Level ||
                !Plugin.AllowsSkill(action.Parent,action.Row) || manager->GetAdjustedActionId(action.Parent) != action.Row ||
                !sheet.TryGetRow(action.Row,out var data) ||
                !XaiverPartyMitigationPolicy.ExactRow(action,job,actor.Level,data.RowId,data.ClassJobCategory.RowId,
                    data.ClassJob.RowId,(uint)data.ClassJobLevel,data.IsRoleAction,data.IsPvP,data.IsPlayerAction,
                    data.ActionCategory.RowId,data.TargetArea,data.CanTargetHostile,data.CanTargetSelf,data.Cast100ms))
                continue;
            var unlock = data.UnlockLink.RowId;
            if (unlock != 0 && (UIState.Instance() == null || !UIState.Instance()->IsUnlockLinkUnlockedOrQuestCompleted(unlock))) continue;
            if (action.Resource && (job == 28 ? Plugin.JobGauges.Get<SCHGauge>().Aetherflow <= 0 :
                Plugin.JobGauges.Get<SGEGauge>().Addersgall <= 0)) continue;
            // Do not consume a SGE committed Eukrasia setup. Healer adapter also gates triage.
            var hostile = action.Target == XaiverPartyMitigationTarget.Hostile;
            var ground = action.Target == XaiverPartyMitigationTarget.GroundAtSelf;
            var pos = actor.Position;
            var target = Self;
            if (hostile)
            {
                if (caster is null || selected.BmrOnly || !XaiverNativeHostileRange.Allows(action.Row,caster.GameObjectId) ||
                    XaiverPartyMitigationPolicy.Covered(action,Statuses(caster),seconds)) continue;
                target = caster.GameObjectId;
            }
            else
            {
                if (ground)
                {
                    if (!stationary || GroundAtFeet(pos) is not { } floor) continue;
                    pos = floor;
                }
                if (action.Target == XaiverPartyMitigationTarget.OwnPet)
                {
                    var pet = Plugin.BuddyList.PetBuddy?.GameObject as IBattleNpc;
                    if (pet is not { CurrentHp: > 0 } || pet.OwnerId != actor.EntityId ||
                        pet.SubKind != (byte)BattleNpcSubKind.Pet) continue;
                    pos = pet.Position;
                }
                if (!party.All(p => Within(p.Position,pos,action.Radius)) ||
                    party.Any(p => XaiverPartyMitigationPolicy.Covered(action,Statuses(p),seconds))) continue;
                // Grassa only follows a currently observed own Tempera Coat; Sun Sign only its native morph.
                if (action.Row == 34686 && !actor.StatusList.Any(s => s.StatusId == 3686 &&
                    s.SourceId == actor.EntityId && float.IsFinite(s.RemainingTime) && s.RemainingTime > .6f)) continue;
            }
            if (!float.IsFinite(pos.X) || !float.IsFinite(pos.Y) || !float.IsFinite(pos.Z) ||
                manager->IsRecastTimerActive(ActionType.Action,action.Row) ||
                manager->GetActionStatus(ActionType.Action,action.Row,target) != 0 ||
                Plugin.TrainingBlocksSubmission(action.Row,action.Name,target,
                    verifiedHostileMitigation: hostile && caster is not null && !selected.BmrOnly)) continue;
            var groundPoint = pos;
            if (!XaiverLiveDiagnostics.SubmissionResult(ground
                ? manager->UseActionLocation(ActionType.Action,action.Row,Self,&groundPoint)
                : manager->UseAction(ActionType.Action,action.Row,target),action.Row))
            {
                XaiverMitigationObservation.Party(actor,selected,now,XaiverMitigationJournal.Decision.Rejected,
                    "原生技能未接受提交。",action.Row);
                nextAttempt = now + 100;
                return false;// rejection does not consume a weave or stall ordinary rotation
            }
            receipt.Accepted(selected,sameBmr);
            XaiverMitigationObservation.Party(actor,selected,now,XaiverMitigationJournal.Decision.Accepted,
                "原生技能提交成功，不代表傷害已命中。",action.Row);
            if (action.Row == 3613) (ownCollectiveActor, ownCollectiveUntil) = (actor.GameObjectId, now+19000);
            nextAttempt = now + 100;
            Plugin.Trace.Accepted(action.Row,action.Name,now);
            return true; // adapter consumes the one weave
        }
        XaiverMitigationObservation.Party(actor,selected,now,XaiverMitigationJournal.Decision.Skipped,
            "未選到合法團減；逐職開關、等級、技能冷卻、資源、覆蓋或目標條件可能未滿。");
        return false;
    }

    // Native floor collision must confirm the floor at the current stationary feet.
    // No guess, arbitrary destination, or fallback Y when geometry is unavailable.
    private static unsafe Vector3? GroundAtFeet(Vector3 feet)
    {
        if (!float.IsFinite(feet.X) || !float.IsFinite(feet.Y) || !float.IsFinite(feet.Z)) return null;
        var framework = Framework.Instance();
        if (framework == null || framework->BGCollisionModule == null) return null;
        try
        {
            var origin = feet + new Vector3(0,.60f,0);
            if (!BGCollisionModule.RaycastMaterialFilter(origin,-Vector3.UnitY,out var hit,1.25f) ||
                !XaiverPartyMitigationPolicy.VerifiedGround(feet.Y,hit.Point.Y,hit.Normal.Y)) return null;
            return new Vector3(feet.X,hit.Point.Y,feet.Z);
        }
        catch { return null; }
    }

    private static IEnumerable<(uint Status,float Remaining)> Statuses(IBattleChara actor) =>
        actor.StatusList.Select(s => (s.StatusId,s.RemainingTime));
    private static bool Within(Vector3 a, Vector3 b, float radius)
    {
        var d = Vector3.Distance(a,b);
        return float.IsFinite(d) && d <= radius;
    }
}
