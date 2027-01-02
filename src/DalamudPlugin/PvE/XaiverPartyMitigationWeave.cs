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
using Reason = XaiverRotation.Engine.XaiverMitigationJournal.Diagnostic;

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
    private static XaiverUcobGigaflareLease? acceptedGigaflare;

    internal static void Reset()
    {
        receipt.Reset();
        nextAttempt = 0;
        ownCollectiveUntil = 0;
        ownCollectiveActor = 0;
        acceptedGigaflare = null;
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
        if (actor.CurrentHp == 0 || actor.IsDead) acceptedGigaflare = null;
        var suppressUnidentifiedBmr = HasActiveAcceptedGigaflare(actor, now);
        var config = Plugin.SavedJobOptionConfiguration;
        bool timeline = Plugin.TimelinePlayback.IsArmed || Plugin.TimelinePlayback.IsAutoFollowEnabled || Plugin.TimelineExecutor.Active;
        // A typed, explicitly armed lease is the only exception to the existing
        // timeline reservation. It is not general automation during playback.
        var gigaflare = Plugin.TimelinePlayback.IsArmed &&
            !Plugin.TimelinePlayback.IsAutoFollowEnabled && !Plugin.TimelineExecutor.Active && !Plugin.TimelineExecutor.RetryPending &&
            XaiverPartyRaidwideSpec.For(territory) is { } scopedSpec && actor.Level>0 && actor.Level<=scopedSpec.SyncLevel
            ? Plugin.TimelinePlayback.PartyRaidwideLease(actor.GameObjectId, job, now) : null;
        if (gigaflare is { } identity && (identity.Actor != actor.GameObjectId || identity.Job != job))
            return false;
        bool manualChannel=false; // capture the existing check without repeating it
        if (!XaiverPartyMitigationPolicy.Legal(job, config?.AutoNonTankPartyMitigationJobs,
            Plugin.Condition[ConditionFlag.InCombat], Plugin.IsTraining || Plugin.IsTeachingProbe,
            timeline && gigaflare is null,
            weave, (manualChannel=XaiverManualChannel.Active(actor))) ||
            Plugin.ClientState.IsPvP || !Plugin.ClientState.IsLoggedIn || Plugin.Transitioning || Plugin.ViewingCutscene ||
            Plugin.Condition[ConditionFlag.Unconscious] || Plugin.DutyState.ContentFinderCondition.RowId == 0 ||
            actor.GameObjectId == 0 || actor.CurrentHp == 0 || actor.IsDead || actor.IsCasting ||
            gigaflare is not null && job == 40 && Plugin.JobGauges.Get<SGEGauge>().Eukrasia ||
            manager == null || manager->ActionQueued || Plugin.WaitingForActionConfirmation(manager, now) ||
            !float.IsFinite(manager->AnimationLock) || manager->AnimationLock != 0 || now < nextAttempt)
        {
            if(timeline && gigaflare is null) XaiverMitigationObservation.Gate(actor,now,Reason.Timeline);
            else if(!weave) XaiverMitigationObservation.Gate(actor,now,Reason.NoWeave);
            else if(manualChannel) XaiverMitigationObservation.Gate(actor,now,Reason.ManualChannel);
            else if(actor.IsCasting || manager!=null && (manager->ActionQueued || !float.IsFinite(manager->AnimationLock) || manager->AnimationLock!=0))
                XaiverMitigationObservation.Gate(actor,now,Reason.ClientBusy);
            return false;
        }

        var party = new List<IPlayerCharacter> { actor };
        if (gigaflare is not null)
        {
            // The UCoB party-specific recipe needs all eight observed, living,
            // distinct identities. Never infer absent recipient coverage.
            if (ReadGigaflareParty(actor) is not { } exactParty) { XaiverMitigationObservation.Gate(actor,now,Reason.PartyUnknown);return false; }
            party = exactParty;
        }
        else
        {
            for (var i = 0; i < Math.Min(8, Plugin.PartyList.Length); i++)
            {
                var member = Plugin.PartyList[i];
                if (member?.GameObject is not IPlayerCharacter ally)
                { XaiverMitigationObservation.Gate(actor,now,Reason.PartyUnknown); return false; } // unknown party coverage is not a trigger.
                if (ally.CurrentHp == 0 || ally.IsDead) continue;
                if (ally.GameObjectId == 0 || (ally.StatusFlags & StatusFlags.Hostile) != 0) return false;
                if (party.All(p => p.GameObjectId != ally.GameObjectId)) party.Add(ally);
            }
            if (party.Count < 2) { XaiverMitigationObservation.Gate(actor,now,Reason.PartyUnknown); return false; }
        }

        var lead = XaiverBmrControlPolicy.RaidwideLead(config?.BmrRaidwideLeadSeconds);
        var sheet = Plugin.DataManager.GetExcelSheet<GameAction>();
        IBattleNpc? caster = null;
        XaiverPartyMitigationEvent? candidate = null;
        float nativeLead = float.MaxValue;
        if (gigaflare is { } scoped)
        {
            // No generic native/BMR fallback. The lease exists for this exact
            // native source/ordinal only; a near BMR countdown proves nothing.
            caster = ReadGigaflareCaster(scoped, now, lead, party);
            if (caster is null) return false;
            nativeLead = caster.TotalCastTime - caster.CurrentCastTime;
            candidate = new(scoped.Boss, scoped.Action, scoped.EndsAt, false);
            if (!receipt.AllowsNative(candidate.Value)) return false;
        }
        else foreach (var obj in Plugin.ObjectTable)
        {
            if (obj is not IBattleNpc enemy || !XaiverPveTarget.IsAttackable(enemy) ||
                (enemy.StatusFlags & StatusFlags.InCombat) == 0 || !enemy.IsCasting || enemy.IsCastInterruptible ||
                enemy.CastActionId == 0 || !sheet.TryGetRow(enemy.CastActionId, out var cast) ||
                !XaiverTankDefensePolicy.CastImminent(enemy.CurrentCastTime, enemy.TotalCastTime, lead) ||
                !XaiverNativeDamageEvidence.RaidwideCandidate(actor,enemy,cast) ||
                !party.All(p => Within(p.Position, enemy.Position, cast.EffectRange)))
                continue;
            var remaining = enemy.TotalCastTime - enemy.CurrentCastTime;
            var e = new XaiverPartyMitigationEvent(enemy.GameObjectId, enemy.CastActionId, now + (long)(remaining*1000), false);
            if (remaining >= nativeLead || !receipt.Allows(e)) continue;
            caster = enemy;
            candidate = e;
            nativeLead = remaining;
        }
        var nativeCandidate = candidate;
        var nativeCaster = caster;
        var bmrLead = float.MaxValue;
        var sameBmr = false;
        if (gigaflare is null && !suppressUnidentifiedBmr)
        {
            var bmr = Plugin.TankDefenseRaidwideIn(actor.Position);
            receipt.ObserveBmr(bmr,now);
            bmrLead = XaiverPartyMitigationPolicy.WithinLead(bmr, lead, 5) ? bmr!.Value : float.MaxValue;
            sameBmr = candidate.HasValue && bmrLead != float.MaxValue && MathF.Abs(nativeLead - bmrLead) <= 1.5f;
            // A different earlier BMR-only event may be handled by a self/group skill, never a hostile ability.
            if (bmrLead < nativeLead && !sameBmr)
            {
                var forecast = new XaiverPartyMitigationEvent(0,0,now+(long)(bmrLead*1000),true);
                if (receipt.Allows(forecast))
                {
                    candidate = forecast;
                    caster = null;
                }
            }
        }
        if (candidate is null) return false;
        // An eligible earlier BMR-only hint may keep its existing precedence,
        // but lack of a legal non-hostile action cannot hide the real native cast.
        // Never try another event after an actual native submission attempt.
        var tryNativeAfterBmr = candidate.Value.BmrOnly && nativeCandidate is not null;
        for (var pass = 0; pass < (tryNativeAfterBmr ? 2 : 1); pass++)
        {
        if (pass != 0) { candidate = nativeCandidate; caster = nativeCaster; }
        if (candidate is not { } selected || !(gigaflare is null ? receipt.Allows(selected) : receipt.AllowsNative(selected))) continue;
        XaiverMitigationObservation.Party(actor,selected,now,XaiverMitigationJournal.Decision.Selected,"團傷預判已通過事件核對，正在檢查職業團減。");
        var seconds = selected.BmrOnly ? bmrLead : nativeLead;
        var blocked=new HashSet<Reason>();
        foreach (var action in XaiverPartyMitigationPolicy.Actions(job))
        {
            if (!XaiverPartyMitigationPolicy.WithinLead(seconds,lead,action.Latest)) { blocked.Add(Reason.Timing);continue; }
            if (XaiverPartyMitigationPolicy.SplitSupported(job) &&
                !XaiverPartyMitigationPolicy.ActionEnabled(job,action.Row,config?.AutoNonTankPartyMitigationJobs,config?.SplitPartyMitigationActions) ||
                actor.Level < action.Level ||
                !Plugin.AllowsSkill(action.Parent,action.Row) || manager->GetAdjustedActionId(action.Parent) != action.Row ||
                !sheet.TryGetRow(action.Row,out var data) ||
                !XaiverPartyMitigationPolicy.ExactRow(action,job,actor.Level,data.RowId,data.ClassJobCategory.RowId,
                    data.ClassJob.RowId,(uint)data.ClassJobLevel,data.IsRoleAction,data.IsPvP,data.IsPlayerAction,
                    data.ActionCategory.RowId,data.TargetArea,data.CanTargetHostile,data.CanTargetSelf,data.Cast100ms) ||
                gigaflare is not null && (!ScopedActionGeometry(data,gigaflare.Value.Territory) || !ScopedMorphState(actor,action.Row,gigaflare.Value.Territory)))
            { blocked.Add(Reason.SkillRule);continue; }
            var unlock = data.UnlockLink.RowId;
            if (unlock != 0 && (UIState.Instance() == null || !UIState.Instance()->IsUnlockLinkUnlockedOrQuestCompleted(unlock))) { blocked.Add(Reason.SkillRule);continue; }
            if (action.Resource && (job == 28 ? Plugin.JobGauges.Get<SCHGauge>().Aetherflow <= 0 :
                Plugin.JobGauges.Get<SGEGauge>().Addersgall <= 0)) { blocked.Add(Reason.Resource);continue; }
            // Do not consume a SGE committed Eukrasia setup. Healer adapter also gates triage.
            var hostile = action.Target == XaiverPartyMitigationTarget.Hostile;
            var ground = action.Target == XaiverPartyMitigationTarget.GroundAtSelf;
            var pos = actor.Position;
            var target = Self;
            ulong ownPetIdentity = 0;
            if (hostile)
            {
                if (caster is null || selected.BmrOnly || !XaiverNativeHostileRange.Allows(action.Row,caster.GameObjectId) ||
                    XaiverPartyMitigationPolicy.Covered(action,Statuses(caster),seconds)) { blocked.Add(Reason.Coverage);continue; }
                target = caster.GameObjectId;
            }
            else
            {
                if (ground)
                {
                    if (!stationary || GroundAtFeet(pos) is not { } floor) { blocked.Add(Reason.Coverage);continue; }
                    pos = floor;
                }
                if (action.Target == XaiverPartyMitigationTarget.OwnPet)
                {
                    var pet = Plugin.BuddyList.PetBuddy?.GameObject as IBattleNpc;
                    if (pet is not { CurrentHp: > 0 } || pet.OwnerId != actor.EntityId ||
                        pet.SubKind != (byte)BattleNpcSubKind.Pet) { blocked.Add(Reason.Coverage);continue; }
                    if (gigaflare is not null && (!XaiverUcobDrkMitigation.HasKnownTarget(pet.GameObjectId) || pet.IsDead)) { blocked.Add(Reason.Coverage);continue; }
                    ownPetIdentity = pet.GameObjectId;
                    pos = pet.Position;
                }
                if (!party.All(p => Within(p.Position,pos,action.Radius)) ||
                    party.Any(p => XaiverPartyMitigationPolicy.Covered(action,Statuses(p),seconds))) { blocked.Add(Reason.Coverage);continue; }
                // Grassa only follows a currently observed own Tempera Coat; Sun Sign only its native morph.
                if (action.Row == 34686 && !actor.StatusList.Any(s => s.StatusId == 3686 &&
                    s.SourceId == actor.EntityId && float.IsFinite(s.RemainingTime) && s.RemainingTime > .6f)) { blocked.Add(Reason.SkillRule);continue; }
            }
            if (!float.IsFinite(pos.X) || !float.IsFinite(pos.Y) || !float.IsFinite(pos.Z)) { blocked.Add(Reason.Coverage);continue; }
            if (manager->IsRecastTimerActive(ActionType.Action,action.Row) ||
                manager->GetActionStatus(ActionType.Action,action.Row,target) != 0) { blocked.Add(Reason.CooldownOrNativeStatus);continue; }
            if (gigaflare is { } lease)
            {
                // All mutable identities and coverage are freshly read again at
                // this dispatch boundary, including exact ground/pet proof.
                if (Plugin.TimelinePlayback.PartyRaidwideLease(actor.GameObjectId, job, now) != lease ||
                    ReadGigaflareParty(actor) is not { } refreshedParty ||
                    ReadGigaflareCaster(lease, now, lead, refreshedParty) is not { } refreshedCaster ||
                    actor.CurrentHp == 0 || actor.IsDead || actor.IsCasting ||
                    XaiverManualChannel.Active(actor) ||
                    Plugin.TimelineExecutor.Active || Plugin.TimelineExecutor.RetryPending || Plugin.Transitioning || Plugin.ViewingCutscene ||
                    manager->ActionQueued || Plugin.WaitingForActionConfirmation(manager, now) ||
                    !float.IsFinite(manager->AnimationLock) || manager->AnimationLock != 0 ||
                    !Plugin.AllowsSkill(action.Parent,action.Row) || manager->GetAdjustedActionId(action.Parent) != action.Row ||
                    !ScopedMorphState(actor,action.Row,lease.Territory) ||
                    manager->IsRecastTimerActive(ActionType.Action,action.Row) ||
                    manager->GetActionStatus(ActionType.Action,action.Row,target) != 0 ||
                    (unlock != 0 && (UIState.Instance() == null || !UIState.Instance()->IsUnlockLinkUnlockedOrQuestCompleted(unlock))) ||
                    (action.Resource && (job == 28 ? Plugin.JobGauges.Get<SCHGauge>().Aetherflow <= 0 :
                        Plugin.JobGauges.Get<SGEGauge>().Addersgall <= 0)) ||
                    (job == 40 && Plugin.JobGauges.Get<SGEGauge>().Eukrasia))
                    { XaiverMitigationObservation.Party(actor,selected,now,XaiverMitigationJournal.Decision.Skipped,"最終原生門檻重新核對未通過，沒有提交技能。",reason:Reason.ChangedAfterSelection);return false; }
                var refreshedLead = refreshedCaster.TotalCastTime - refreshedCaster.CurrentCastTime;
                if (!XaiverPartyMitigationPolicy.WithinLead(refreshedLead,lead,action.Latest)) { XaiverMitigationObservation.Party(actor,selected,now,XaiverMitigationJournal.Decision.Skipped,"最終原生門檻重新核對未通過，沒有提交技能。",reason:Reason.ChangedAfterSelection);return false; }
                if (hostile)
                {
                    if (target != refreshedCaster.GameObjectId || !XaiverNativeHostileRange.Allows(action.Row,target) ||
                        XaiverPartyMitigationPolicy.Covered(action,Statuses(refreshedCaster),refreshedLead)) { XaiverMitigationObservation.Party(actor,selected,now,XaiverMitigationJournal.Decision.Skipped,"最終原生門檻重新核對未通過，沒有提交技能。",reason:Reason.ChangedAfterSelection);return false; }
                }
                else
                {
                    var finalPos = actor.Position;
                    if (ground)
                    {
                        if (!stationary || GroundAtFeet(finalPos) is not { } floor || !Within(floor,pos,.05f)) { XaiverMitigationObservation.Party(actor,selected,now,XaiverMitigationJournal.Decision.Skipped,"最終原生門檻重新核對未通過，沒有提交技能。",reason:Reason.ChangedAfterSelection);return false; }
                        finalPos = floor;
                    }
                    if (action.Target == XaiverPartyMitigationTarget.OwnPet)
                    {
                        var pet = Plugin.BuddyList.PetBuddy?.GameObject as IBattleNpc;
                        if (pet is not { CurrentHp: > 0, IsDead: false } || pet.OwnerId != actor.EntityId ||
                            pet.SubKind != (byte)BattleNpcSubKind.Pet || pet.GameObjectId != ownPetIdentity ||
                            !XaiverUcobDrkMitigation.HasKnownTarget(ownPetIdentity)) { XaiverMitigationObservation.Party(actor,selected,now,XaiverMitigationJournal.Decision.Skipped,"最終原生門檻重新核對未通過，沒有提交技能。",reason:Reason.ChangedAfterSelection);return false; }
                        finalPos = pet.Position;
                    }
                    if (!refreshedParty.All(p => Within(p.Position,finalPos,action.Radius)) ||
                        refreshedParty.Any(p => XaiverPartyMitigationPolicy.Covered(action,Statuses(p),refreshedLead)))
                        { XaiverMitigationObservation.Party(actor,selected,now,XaiverMitigationJournal.Decision.Skipped,"最終原生門檻重新核對未通過，沒有提交技能。",reason:Reason.ChangedAfterSelection);return false; }
                    pos = finalPos;
                }
            }
            if (!selected.BmrOnly && XaiverNativeDamageEventSpec.IsExactRange100Raidwide(selected.Action) &&
                (caster is null || !sheet.TryGetRow(caster.CastActionId,out var finalRow) ||
                caster.GameObjectId!=selected.Caster || caster.CastActionId!=selected.Action ||
                Math.Abs(now+(long)((caster.TotalCastTime-caster.CurrentCastTime)*1000)-selected.Impact)>250 ||
                !XaiverNativeDamageEvidence.RaidwideCandidate(actor,caster,finalRow) ||
                !XaiverPartyMitigationPolicy.WithinLead(caster.TotalCastTime-caster.CurrentCastTime,lead,action.Latest)))
                return false;
            // Recheck the split preference at the last boundary; native skill and
            // typed event safety checks above remain independently authoritative.
            var finalConfig=Plugin.SavedJobOptionConfiguration;
            if (XaiverPartyMitigationPolicy.SplitSupported(job) &&
                !XaiverPartyMitigationPolicy.ActionEnabled(job,action.Row,finalConfig?.AutoNonTankPartyMitigationJobs,finalConfig?.SplitPartyMitigationActions))
                continue;
            if (Plugin.TrainingBlocksSubmission(action.Row,action.Name,target,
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
            receipt.Accepted(selected,sameBmr,typed:gigaflare is not null);
            if (gigaflare is { } acceptedLease)
            {
                // Preserve exact native ownership even if the user unloads
                // the plan between this accepted submission and impact.
                acceptedGigaflare = acceptedLease;
                Plugin.TimelinePlayback.CompletePartyRaidwideLease(acceptedLease, now);
            }
            XaiverMitigationObservation.Party(actor,selected,now,XaiverMitigationJournal.Decision.Accepted,
                "原生技能提交成功，不代表傷害已命中。",action.Row);
            if (action.Row == 3613) (ownCollectiveActor, ownCollectiveUntil) = (actor.GameObjectId, now+19000);
            nextAttempt = now + 100;
            Plugin.Trace.Accepted(action.Row,action.Name,now);
            return true; // adapter consumes the one weave
        }
        XaiverMitigationObservation.Party(actor,selected,now,XaiverMitigationJournal.Decision.Skipped,
            blocked.Count==0?"未選到合法團減；其他門檻未確認。":
                "本次實際未滿的候選門檻："+string.Join("／",blocked.Order().Select(XaiverMitigationJournal.DiagnosticText))+"；未送技能。",
            reason:blocked.Count==1?blocked.Single():Reason.None);
        }
        return false;
    }

    // Exact Action.csv source commit 5d45773d35a859bf2ea25c20616554cb508bc5ae
    // Verified scoped recipes; ordinary selector geometry is unchanged.
    private static bool ScopedMorphState(IPlayerCharacter actor,uint action,uint territory)
    {
        if(territory!=1238)return true; // no change to the three old scopes
        uint status=action switch {37031=>3895,34686=>3686,_=>0};
        return status==0||actor.StatusList.Any(s=>s.StatusId==status&&s.SourceId==actor.EntityId&&
            float.IsFinite(s.RemainingTime)&&s.RemainingTime>.6f);
    }

    private static bool ScopedActionGeometry(GameAction data,uint territory) =>
        (data.RowId, (int)data.CastType, (int)data.Range, (int)data.EffectRange) switch
        {
            (7549,1,10,0) or (7560,1,25,0) or (2887,1,-1,0) => true,
            (7405 or 16889 or 16012 or 3613 or 24298,2,0,30) => true,
            (188,7,30,15) or (16538,1,0,0) => true,
            // 90-sync TOP only through the existing level and row checks.
            (16536,1,0,0) or (25857 or 34686 or 25868 or 24310,2,0,30) => true,
            (37031,2,0,30) => territory==1238, // Lv100 FRU only, native Sun Sign morph
            _ => false,
        };

    private static List<IPlayerCharacter>? ReadGigaflareParty(IPlayerCharacter actor)
    {
        if (Plugin.PartyList.IsAlliance || Plugin.PartyList.Length != 8 ||
            Plugin.ObjectTable.LocalPlayer is not { } self || self.GameObjectId != actor.GameObjectId ||
            self.EntityId != actor.EntityId || self.ClassJob.RowId != actor.ClassJob.RowId)
            return null;
        var party = new List<IPlayerCharacter>(8);
        for (int i = 0; i < 8; ++i)
        {
            if (Plugin.PartyList[i] is not { } member || member.GameObject is not IPlayerCharacter ally ||
                member.EntityId != ally.EntityId || !XaiverUcobDrkMitigation.HasKnownTarget(ally.GameObjectId) ||
                ally.EntityId == 0 || ally.ClassJob.RowId == 0 || ally.CurrentHp == 0 || ally.IsDead ||
                (ally.StatusFlags & StatusFlags.Hostile) != 0 ||
                party.Any(p => p.GameObjectId == ally.GameObjectId || p.EntityId == ally.EntityId) ||
                !Within(ally.Position, ally.Position, 0))
                return null;
            party.Add(ally);
        }
        // Keep the actual local identity in the recipient snapshot.
        return party.Count(p => p.GameObjectId == self.GameObjectId && p.EntityId == self.EntityId) == 1 ? party : null;
    }

    internal static bool HasActiveAcceptedGigaflare(IPlayerCharacter actor, long now)
    {
        if (acceptedGigaflare is not { } lease) return false;
        if (lease.Actor != actor.GameObjectId || lease.Job != actor.ClassJob.RowId ||
            Plugin.ClientState.TerritoryType != lease.Territory ||
            !Plugin.Condition[ConditionFlag.InCombat] || actor.CurrentHp == 0 || actor.IsDead ||
            !Plugin.ClientState.IsLoggedIn || Plugin.Transitioning || Plugin.ViewingCutscene ||
            now < lease.SampledAt || now > lease.EndsAt + 150 ||
            MatchingGigaflareCaster(lease,now) is null)
        {
            acceptedGigaflare = null;
            return false;
        }
        // Ordinary native independent events still qualify. An unidentified
        // BMR ETA cannot authorize another action while this verified cast
        // is still executing. No guess at matching ETAs or future events.
        return true;
    }

    private static IBattleNpc? MatchingGigaflareCaster(XaiverUcobGigaflareLease lease,long now)
    {
        if (XaiverPartyRaidwideSpec.For(lease.Territory) is not { } spec ||
            !spec.Matches(lease.Territory,lease.BossOid,lease.Action,lease.Ordinal,lease.EndsAt-lease.StartedAt) ||
            Plugin.ClientState.TerritoryType!=lease.Territory || !XaiverUcobDrkMitigation.HasKnownTarget(lease.Boss) || lease.Pull==0)
            return null;
        IBattleNpc? caster = null;
        foreach (var obj in Plugin.ObjectTable)
        {
            if (obj is not IBattleNpc npc || npc.BaseId != lease.BossOid || npc.GameObjectId == 0) continue;
            if (caster is not null || npc.GameObjectId != lease.Boss) return null; // duplicate or changed native source
            caster = npc;
        }
        if (caster is null || caster.IsDead || !XaiverPveTarget.IsAttackable(caster) ||
            (caster.StatusFlags & StatusFlags.InCombat) == 0 || !caster.IsCasting || caster.IsCastInterruptible ||
            caster.CastActionType != (byte)ActionType.Action || caster.CastActionId != spec.Action ||
            (caster.CastTargetObjectId != 0 && caster.CastTargetObjectId != Self && caster.CastTargetObjectId != lease.Boss) ||
            !float.IsFinite(caster.CurrentCastTime) || !float.IsFinite(caster.TotalCastTime) ||
            caster.CurrentCastTime < 0 || caster.CurrentCastTime >= caster.TotalCastTime ||
            Math.Abs(caster.TotalCastTime*1000-spec.CastMs)>150)
            return null;
        if (!XaiverDsrOpeningNative.StillValid(lease)) return null;
        var start = now - (long)(caster.CurrentCastTime * 1000);
        var end = start + (long)(caster.TotalCastTime * 1000);
        return Math.Abs(start - lease.StartedAt) <= 150 && Math.Abs(end - lease.EndsAt) <= 150 ? caster : null;
    }

    private static IBattleNpc? ReadGigaflareCaster(XaiverUcobGigaflareLease lease, long now, float lead,
        IReadOnlyList<IPlayerCharacter> party)
    {
        if (XaiverPartyRaidwideSpec.For(lease.Territory) is not { } spec ||
            now - lease.SampledAt is < 0 or > 250 || MatchingGigaflareCaster(lease,now) is not { } caster ||
            !XaiverTankDefensePolicy.CastImminent(caster.CurrentCastTime, caster.TotalCastTime, lead) ||
            !Plugin.DataManager.GetExcelSheet<GameAction>().TryGetRow(spec.Action,out var cast) ||
            cast.RowId != spec.Action || cast.IsPlayerAction || cast.IsPvP || cast.TargetArea ||
            cast.Cast100ms != spec.CastMs/100 || cast.CastType != spec.CastType || cast.AttackType.RowId != 5 ||
            cast.ActionCategory.RowId != spec.ActionCategory || !cast.CanTargetSelf || cast.CanTargetHostile ||
            cast.Range != 0 || cast.EffectRange != spec.Radius ||
            !party.All(p => Within(p.Position,caster.Position,cast.EffectRange)))
            return null;
        return caster;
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
