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
using Reason = XaiverRotation.Engine.XaiverMitigationJournal.Diagnostic;

namespace Xaiver.Dalamud;

internal static class XaiverTankDefenseWeave
{
    private const ulong Self = 0xE000_0000;
    internal readonly record struct Defense(XaiverJobUtilityWeave.Candidate Move, XaiverTankDefenseEvent? Event, bool MatchedBmrRaidwide = false);
    internal static unsafe Defense? Find(ActionManager* manager, IPlayerCharacter actor, long now, XaiverTankDefenseReceipt receipt, bool targetless = false, bool continuationPending = false, XaiverUcobGigaflareLease? gigaflare = null, XaiverTankPullProof? pullProof = null, ulong pullSelected = 0)
    {
        var job = actor.ClassJob.RowId;
        // Never let a typed scope call the ordinary selector without a lease.
        if (Plugin.TimelinePlayback.Plan?.HasNativePartyRaidwideIntents == true && Plugin.TimelinePlayback.IsArmed &&
            gigaflare is null) return null;
        if (!XaiverTankDefensePolicy.Supported(job) || actor.IsCasting || Plugin.ClientState.IsPvP ||
            Plugin.DutyState.ContentFinderCondition.RowId == 0 || !Plugin.Condition[ConditionFlag.InCombat] ||
            actor.CurrentHp == 0 || actor.MaxHp == 0 || actor.GameObjectId == 0)
            return null;
        List<IPlayerCharacter> party = [actor];
        for (int i = 0; i < Math.Min(8, Plugin.PartyList.Length); i++)
            if (Plugin.PartyList[i]?.GameObject is IPlayerCharacter { CurrentHp: > 0, GameObjectId: not 0 } member &&
                party.All(p => p.GameObjectId != member.GameObjectId) && Within(actor, member, 30))
                party.Add(member);
        var settings = Plugin.SavedJobOptionConfiguration;
        var defenseEnabled = settings?.AutoTankDefenseJobs?.Contains(job) == true;
        var groupEnabled = settings?.AutoTankRaidwideFor(job) == true;
        var reprisalEnabled = settings?.AutoReprisalFor(job) == true;
        if (job == XaiverUcobDrkMitigation.Job)
        {
            if (Plugin.TimelinePlayback.ReservesDrkMitigation(personal: true, tick: now)) defenseEnabled = false;
            if (Plugin.TimelinePlayback.ReservesDrkMitigation(personal: false, tick: now)) groupEnabled = reprisalEnabled = false;
        }
        if (!defenseEnabled && !groupEnabled && !reprisalEnabled) return null;
        var raidwideLeadSeconds = XaiverBmrControlPolicy.RaidwideLead(settings?.BmrRaidwideLeadSeconds);
        var sheet = Plugin.DataManager.GetExcelSheet<GameAction>();
        var blocked=new HashSet<Reason>();
        string Why(string fallback)=>blocked.Count==0?fallback:"本次實際未滿的候選門檻："+string.Join("／",blocked.Order().Select(XaiverMitigationJournal.DiagnosticText))+"；未送技能。";
        Reason OneReason()=>blocked.Count==1?blocked.Single():Reason.None;
        if (gigaflare is { } lease)
        {
            // The typed route is a single event owner. Do not evaluate ordinary
            // native/buster/trash or BMR predictions during this call.
            if (XaiverPartyRaidwideSpec.For(lease.Territory) is not { } spec ||
                !spec.Matches(lease.Territory,lease.BossOid,lease.Action,lease.Ordinal,lease.EndsAt-lease.StartedAt) ||
                manager == null || manager->ActionQueued ||
                Plugin.WaitingForActionConfirmation(manager,now) || !float.IsFinite(manager->AnimationLock) ||
                manager->AnimationLock != 0 || continuationPending || !groupEnabled && !reprisalEnabled ||
                !Plugin.TimelinePlayback.IsArmed || Plugin.TimelinePlayback.IsAutoFollowEnabled ||
                Plugin.TimelineExecutor.Active || Plugin.TimelineExecutor.RetryPending ||
                Plugin.IsTraining || Plugin.IsTeachingProbe || !Plugin.ClientState.IsLoggedIn ||
                Plugin.ClientState.TerritoryType != lease.Territory ||
                Plugin.Transitioning || Plugin.ViewingCutscene || Plugin.Condition[ConditionFlag.Unconscious] ||
                Plugin.ObjectTable.LocalPlayer is not { } local || local.GameObjectId != actor.GameObjectId ||
                local.EntityId != actor.EntityId || local.ClassJob.RowId != job ||
                actor.IsDead || actor.Level==0 || actor.Level>spec.SyncLevel || actor.MaxHp < actor.CurrentHp ||
                lease.Boss == 0 || lease.Pull==0 ||
                lease.Actor != actor.GameObjectId || lease.Job != job || now - lease.SampledAt is < 0 or > 250 ||
                lease.StartedAt < 0 || lease.EndsAt <= lease.StartedAt ||
                Plugin.TimelinePlayback.PartyRaidwideLease(actor.GameObjectId,job,now) != lease ||
                Plugin.PartyList.IsAlliance || Plugin.PartyList.Length != 8 || party.Count != 8)
                return null;
            // No dead, missing, duplicate, hostile, or unobserved party participant.
            var memberIds = new HashSet<ulong>();
            var entityIds = new HashSet<uint>();
            for (int i = 0; i < 8; i++)
                if (Plugin.PartyList[i] is not { } member ||
                    member.GameObject is not IPlayerCharacter { CurrentHp: > 0, GameObjectId: not 0, IsDead: false, EntityId: not 0 } ally ||
                    member.EntityId != ally.EntityId || !XaiverUcobDrkMitigation.HasKnownTarget(ally.GameObjectId) ||
                    ally.ClassJob.RowId == 0 || !entityIds.Add(ally.EntityId) || ally.MaxHp < ally.CurrentHp || (ally.StatusFlags & StatusFlags.Hostile) != 0 ||
                    (ally.GameObjectId == actor.GameObjectId && ally.EntityId != actor.EntityId) ||
                    !memberIds.Add(ally.GameObjectId) || !party.Any(p => p.GameObjectId == ally.GameObjectId))
                    return null;
            if (!memberIds.Contains(actor.GameObjectId)) return null;
            var sameBoss = Plugin.ObjectTable.OfType<IBattleNpc>().Where(npc => npc.BaseId == lease.BossOid).Take(2).ToArray();
            if (sameBoss.Length != 1 || sameBoss[0] is not { } caster || caster.GameObjectId != lease.Boss || caster.IsDead ||
                !XaiverPveTarget.IsAttackable(caster) || (caster.StatusFlags & StatusFlags.InCombat) == 0 ||
                !caster.IsCasting || caster.IsCastInterruptible || caster.CastActionId != spec.Action ||
                caster.CastActionType != (byte)ActionType.Action ||
                (caster.CastTargetObjectId != 0 && caster.CastTargetObjectId != Self && caster.CastTargetObjectId != caster.GameObjectId) ||
                !XaiverTankDefensePolicy.CastImminent(caster.CurrentCastTime, caster.TotalCastTime, raidwideLeadSeconds) ||
                Math.Abs(caster.TotalCastTime*1000-spec.CastMs)>150 ||
                Math.Abs(now - (long)(caster.CurrentCastTime * 1000) - lease.StartedAt) > 150 ||
                Math.Abs(now + (long)((caster.TotalCastTime - caster.CurrentCastTime) * 1000) - lease.EndsAt) > 150)
                return null;
            if (!XaiverDsrOpeningNative.StillValid(lease)) return null;
            if (!sheet.TryGetRow(spec.Action, out var typedCast) || typedCast.RowId!=spec.Action || typedCast.IsPlayerAction || typedCast.IsPvP ||
                typedCast.TargetArea || typedCast.Range != 0 || typedCast.EffectRange != spec.Radius ||
                typedCast.Cast100ms != spec.CastMs/100 || typedCast.CastType != spec.CastType || typedCast.AttackType.RowId != 5 ||
                typedCast.ActionCategory.RowId != spec.ActionCategory || !typedCast.CanTargetSelf || typedCast.CanTargetHostile ||
                !party.All(p => Within(p, caster, typedCast.EffectRange)))
                return null;
            var eventKey = new XaiverTankDefenseEvent(lease.Boss,spec.Action,0,lease.EndsAt);
            var lead = caster.TotalCastTime - caster.CurrentCastTime;
            if (!receipt.AllowsNativeRaidwide(eventKey) || party.Any(p => XaiverTankDefensePolicy.GroupProtected(ActiveStatuses(p,lead))) ||
                ActiveStatuses(caster,lead).Contains(1193u))
                return null;
            // Reuse the same native selector, allowing only the exact self-centred
            // tank party action or self-centred Reprisal from the actual cast.
            XaiverMitigationObservation.Tank(actor,eventKey,now,XaiverMitigationJournal.Decision.Selected,
                $"已核對{spec.Label}原生讀條、輪次與八名成員；正在確認團減。");
            if (reprisalEnabled && actor.Level >= 22 && Within(actor,caster,5) &&
                Ready(new(7535,7535,22,"Reprisal"), true) is { } reprisal)
                return new(reprisal,eventKey);
            if (groupEnabled && (job != 21 || !XaiverTankDefensePolicy.WarriorShakeItOffBlocked(ActiveStatuses(actor))))
                foreach (var action in XaiverTankDefensePolicy.Actions(job,actor.Level,XaiverTankDefenseKind.Raidwide))
                    if (Ready(action, true) is { } group)
                        return new(group,eventKey);
            XaiverMitigationObservation.Tank(actor,eventKey,now,XaiverMitigationJournal.Decision.Skipped,
                Why($"{spec.Label}未送出：沒有符合已知門檻的團減。"),reason:OneReason());
            return null;
        }
        var busterLeadSeconds = XaiverBmrControlPolicy.SelfBusterLead(settings?.NativeSelfBusterLeadSeconds);
        XaiverTankDefenseEvent? busterEvent = null, raidEvent = null;
        // The BMR mask is only for its verified local-player slot; bind it to
        // the currently logged-in actor, never the selected enemy or co-tank.
        var bmrBuster = defenseEnabled && Plugin.ObjectTable.LocalPlayer?.GameObjectId == actor.GameObjectId
            ? Plugin.ConfirmedLocalTankbusterIn() : null;
        XaiverTankDefenseEvent? bmrBusterEvent = bmrBuster is >= .6f and <= 5
            ? new(0, 0, actor.GameObjectId, now + (long)(bmrBuster.Value * 1000), true) : null;
        receipt.ObserveBossModBuster(bmrBusterEvent);
        IBattleNpc? raidCaster = null;
        float earliest = float.MaxValue, raidEarliest = float.MaxValue;
        int attackers = 0;
        // Without an offensive target retain BMR forecasts and allow only the exact,
        // separately validated registered ordinary casts. Never guess from a classified AID
        // or enable ordinary trash defense without a selected enemy.
        foreach (var obj in Plugin.ObjectTable)
        {
            if (obj is not IBattleNpc enemy || !XaiverPveTarget.IsAttackable(enemy) ||
                (enemy.StatusFlags & StatusFlags.InCombat) == 0)
                continue;
            if (!targetless && enemy.TargetObjectId == actor.GameObjectId && WithinHitbox(actor, enemy, 8)) attackers++;
            if (!enemy.IsCasting || enemy.IsCastInterruptible || enemy.CastActionId == 0 ||
                !sheet.TryGetRow(enemy.CastActionId, out var cast) || cast.IsPlayerAction || cast.IsPvP ||
                !XaiverTankDefensePolicy.CastImminent(enemy.CurrentCastTime, enemy.TotalCastTime, 5)) continue;
            if (targetless && !VerifiedTargetlessCast(manager, actor, enemy, cast, party, now,out var failure))
            {
                XaiverMitigationObservation.TargetlessSpecRejected(actor,enemy,now,failure);
                continue;
            }
            var remaining = enemy.TotalCastTime - enemy.CurrentCastTime;
            if (defenseEnabled && remaining <= busterLeadSeconds && remaining < earliest &&
                XaiverTankDefensePolicy.SelfTankbuster(enemy.CastActionId,
                    enemy.CastTargetObjectId, actor.GameObjectId, job))
            {
                var observed = new XaiverTankDefenseEvent(enemy.GameObjectId, enemy.CastActionId,
                    actor.GameObjectId, now+(long)(remaining*1000));
                if (!receipt.Allows(observed)) continue;
                busterEvent = observed;
                earliest = remaining;
            }
            // Area classification alone is not a raidwide. Require an untargeted/self-centred
            // non-ground cast with room-scale radius, or a separately observed BMR raidwide.
            else if ((groupEnabled || reprisalEnabled) && remaining <= raidwideLeadSeconds && remaining < raidEarliest && Within(actor, enemy, 30) &&
                party.All(p => Within(p, enemy, cast.EffectRange)) &&
                (!XaiverNativeDamageEventSpec.IsExactRange100Raidwide(enemy.CastActionId) || party.Count==4) &&
                XaiverNativeDamageEvidence.RaidwideCandidate(actor,enemy,cast))
            {
                var observed = new XaiverTankDefenseEvent(enemy.GameObjectId, enemy.CastActionId,
                    0, now+(long)(remaining*1000));
                if (!receipt.Allows(observed)) continue;
                raidCaster = enemy;
                raidEvent = observed;
                raidEarliest = remaining;
            }
        }
        // Prefer a matching native cast. Only an earlier independent BMR self
        // prediction can replace it (e.g. a tether or non-cast mechanic).
        if (bmrBusterEvent is { } forecast && XaiverBmrControlPolicy.InWindow(bmrBuster, busterLeadSeconds) &&
            receipt.Allows(forecast) && (busterEvent is null ||
                !XaiverTankDefenseReceipt.SameBuster(busterEvent.Value, forecast) && bmrBuster!.Value < earliest))
        {
            busterEvent = forecast;
            earliest = bmrBuster!.Value;
        }
        if (defenseEnabled && busterEvent is { } buster)
        {
            XaiverMitigationObservation.Tank(actor,buster,now,XaiverMitigationJournal.Decision.Selected,"本人死刑已確認，正在核對合法防禦技。");
            var canPreempt=!continuationPending || XaiverTankDefensePolicy.UrgentSelfBusterMayPreemptContinuation(
                buster, actor.GameObjectId, now, earliest);
            if (!canPreempt)
                XaiverMitigationObservation.Tank(actor,buster,now,XaiverMitigationJournal.Decision.Skipped,"保留絕槍接續技插技窗，未達緊急死刑條件。",reason:Reason.NoWeave);
            else if (XaiverTankDefensePolicy.SelfBusterProtected(ActiveStatuses(actor,earliest)))
                XaiverMitigationObservation.Tank(actor,buster,now,XaiverMitigationJournal.Decision.Skipped,"本人已有足夠時間覆蓋的防禦狀態。",reason:Reason.Coverage);
            else if (TryKind(XaiverTankDefenseKind.SelfBuster) is { } mitigation)
                return new(mitigation,buster);
            else
                XaiverMitigationObservation.Tank(actor,buster,now,XaiverMitigationJournal.Decision.Skipped,
                    Why("沒有符合已知門檻的防禦技。"),reason:OneReason());
        }
        // Keep ordinary and uncertain defense out of the committed follow-up weave.
        if (continuationPending) return null;
        blocked.Clear(); // A different event must not inherit self-buster diagnostics.
        var suppressUnboundRaidwide = receipt.SuppressUnboundBmrAfterTypedGigaflare(now);
        var bmrRaidwide = !suppressUnboundRaidwide && (groupEnabled || reprisalEnabled) ? Plugin.TankDefenseRaidwideIn(actor.Position) : null;
        if (!suppressUnboundRaidwide) receipt.ObserveBossMod(bmrRaidwide,now);
        var bmrEvent = XaiverTankDefenseReceipt.RaidwideForecast(bmrRaidwide,now);
        var raidLead = raidCaster is not null ? raidEarliest : bmrRaidwide ?? 0;
        var selectedRaid = raidEvent ?? (XaiverBmrControlPolicy.InWindow(bmrRaidwide, raidwideLeadSeconds) ? bmrEvent : null);
        var sameBmr = raidEvent is { } nativeEvent && bmrEvent is { } prediction &&
            XaiverTankDefenseReceipt.SameRaidwide(nativeEvent,prediction);
        if (selectedRaid is { } raid)
            XaiverMitigationObservation.Tank(actor,raid,now,XaiverMitigationJournal.Decision.Selected,"團傷候選已進入減傷提前窗口，核對隊伍與技能。");
        if (party.Count >= 2 &&
            !party.Any(p => XaiverTankDefensePolicy.GroupProtected(ActiveStatuses(p,raidLead))) &&
            (raidCaster == null || !ActiveStatuses(raidCaster,raidLead).Contains(1193u)) &&
            selectedRaid is { } eligibleRaid && receipt.Allows(eligibleRaid))
        {
            // Independent opt-in. Confirm the exact caster and its range; never
            // use a BMR-only timing hint or an unrelated selected enemy for Reprisal.
            if (raidCaster is not null && XaiverTankDefensePolicy.MayUseReprisal(reprisalEnabled,
                raidEvent is not null, Within(actor, raidCaster, 5), ActiveStatuses(raidCaster,raidLead).Contains(1193u)) &&
                Ready(new(7535,7535,22,"Reprisal"), raidEvent is { } nativeRaid && (targetless || XaiverNativeDamageEventSpec.IsExactRange100Raidwide(nativeRaid.Action))) is { } reprisal)
                return new(reprisal,raidEvent,sameBmr);
            // Shake It Off consumes some personal mitigation. Don't strip it.
            if (groupEnabled && (job != 21 || !XaiverTankDefensePolicy.WarriorShakeItOffBlocked(ActiveStatuses(actor))) &&
                TryKind(XaiverTankDefenseKind.Raidwide, raidEvent is { } groupRaid && (targetless || XaiverNativeDamageEventSpec.IsExactRange100Raidwide(groupRaid.Action))) is { } move)
                return new(move, selectedRaid,sameBmr);
        }
        if (selectedRaid is { } skippedRaid)
            XaiverMitigationObservation.Tank(actor,skippedRaid,now,XaiverMitigationJournal.Decision.Skipped,
                Why("團傷候選沒有合法團減；其他門檻未確認。"),reason:OneReason());
        var earlierPull = !targetless && pullSelected!=0 && !Plugin.IsTraining && !Plugin.IsTeachingProbe &&
            !Plugin.Transitioning && !Plugin.ViewingCutscene && !Plugin.TimelinePlayback.IsArmed &&
            !Plugin.TimelinePlayback.IsAutoFollowEnabled && !Plugin.TimelineExecutor.Active && !Plugin.TimelineExecutor.RetryPending &&
            pullProof is { } proof &&
            settings?.TankPullDefenseFor(job) is {Enabled:true} pullOptions &&
            proof.Fresh(new(actor.GameObjectId,job,Plugin.ClientState.TerritoryType,
                Plugin.DutyState.ContentFinderCondition.RowId,pullSelected),pullOptions,now,actor.CurrentHp,actor.MaxHp);
        if (defenseEnabled && !targetless)
        {
            if (!(XaiverTankDefensePolicy.TrashPressure(attackers, actor.CurrentHp, actor.MaxHp) || earlierPull))
                XaiverMitigationObservation.TankGate(actor,now,XaiverDecisionReason.TankDefenseTrashThreshold);
            else if (XaiverTankDefensePolicy.OrdinaryTrashProtected(ActiveStatuses(actor)))
                XaiverMitigationObservation.TankGate(actor,now,XaiverDecisionReason.TankDefenseTrashCovered);
            else
            {
                blocked.Clear(); // Do not attribute earlier raidwide diagnostics to trash.
                var trash=TryKind(XaiverTankDefenseKind.Trash, staggerRoutine: earlierPull);
                if(trash is { } candidate)
                {
                    XaiverMitigationObservation.TankGate(actor,now,XaiverDecisionReason.TankDefenseTrashSelected,candidate.Row);
                    return new(candidate,null);
                }
                // RSR-style last resort ONLY inside the separately observed ordinary
                // four-person pull, never on a generic/unknown or pending boss event.
                if (earlierPull && reprisalEnabled && !XaiverTankDefensePolicy.GroupProtected(ActiveStatuses(actor)) &&
                    busterEvent is null && bmrBusterEvent is null && selectedRaid is null && raidEvent is null && bmrEvent is null &&
                    pullProof is { } exactPull && TrashReprisalFootprint(exactPull))
                {
                    if (Ready(new(7535,7535,22,"Reprisal"),typed:true) is { } pullReprisal)
                    {
                        XaiverMitigationObservation.TankGate(actor,now,XaiverDecisionReason.TankDefenseTrashSelected,pullReprisal.Row);
                        return new(pullReprisal,null);
                    }
                }
                XaiverMitigationObservation.TankGate(actor,now,XaiverDecisionReason.TankDefenseTrashNoCandidate);
                if(blocked.Contains(Reason.CooldownOrNativeStatus)) XaiverMitigationObservation.TankGate(actor,now,XaiverDecisionReason.TankDefenseTrashNative);
                if(blocked.Contains(Reason.SkillRule)) XaiverMitigationObservation.TankGate(actor,now,XaiverDecisionReason.TankDefenseTrashSkill);
                if(blocked.Contains(Reason.Resource)) XaiverMitigationObservation.TankGate(actor,now,XaiverDecisionReason.TankDefenseTrashResource);
            }
        }
        return null;

        bool TrashReprisalFootprint(XaiverTankPullProof exact)
        {
            // At least the verified close pack (including the selected anchor)
            // must be in the conservative centre radius; every possible hostile
            // hitbox touched by the 5y self circle must be an already engaged
            // enemy aiming at us and not already debuffed. No fresh targeting.
            int confirmed=0;bool selected=false;
            var seen=new HashSet<ulong>();
            foreach(var obj in Plugin.ObjectTable)
            {
                if(obj is not IBattleNpc npc || !npc.IsTargetable || npc.IsDead || npc.CurrentHp==0)continue;
                if(npc.IsCasting && (npc.StatusFlags&StatusFlags.InCombat)!=0 && XaiverPveTarget.IsAttackable(npc)) return false;
                var distance=Vector3.Distance(actor.Position,npc.Position);
                var planar=Vector2.Distance(new(actor.Position.X,actor.Position.Z),new(npc.Position.X,npc.Position.Z));
                if(!float.IsFinite(distance)||!float.IsFinite(planar)||!float.IsFinite(npc.HitboxRadius)||npc.HitboxRadius<0)return false;
                if(planar-npc.HitboxRadius>5)continue; // Conservative collateral; actual count requires 3D distance.
                if(!XaiverPveTarget.IsAttackable(npc)||!XaiverPveTarget.CanDamage(npc)||
                    npc.GameObjectId is 0 or Self || !seen.Add(npc.GameObjectId) || npc.BaseId==0 || npc.NameId==541 ||
                    (npc.StatusFlags&StatusFlags.InCombat)==0 || npc.TargetObjectId!=actor.GameObjectId || npc.IsCasting ||
                    ActiveStatuses(npc).Contains(1193u)) return false;
                if(distance<=5 && distance-npc.HitboxRadius<=3)
                {confirmed++;selected|=npc.GameObjectId==exact.Scope.Selected;}
            }
            return selected && confirmed>=exact.Options.MinimumEnemies;
        }

        XaiverJobUtilityWeave.Candidate? TryKind(XaiverTankDefenseKind kind, bool requireNativeGroupCoverage = false,
            bool staggerRoutine = false)
        {
            var actions = XaiverTankDefensePolicy.Actions(job, actor.Level, kind);
            // RSR's four tank rotations alternate the long mitigation and Rampart
            // (elapsed cooldown windows 60s/30s). Apply that only to the verified
            // normal-dungeon pull route, not explicit tankbusters or timeline skills.
            // An urgent low-HP fallback, missing row, locked/disabled skill, unknown
            // native clock or other unavailable action leaves the existing order intact.
            var rampart = actions.FirstOrDefault(a => a.Row == 7531);
            var major = actions.FirstOrDefault(a => a.Row is 17 or 36920 or 44 or 36923 or 3636 or 36927 or 16148 or 36935);
            (bool Cooling,float Elapsed) rampClock = default, majorClock = default;
            var stagger = staggerRoutine && kind == XaiverTankDefenseKind.Trash &&
                (ulong)actor.CurrentHp * 100 > (ulong)actor.MaxHp * 30 &&
                ReadClock(rampart,out rampClock) && ReadClock(major,out majorClock);
            foreach (var action in actions)
            {
                if(stagger && action.Row == major.Row) continue;
                if(stagger && action.Row == rampart.Row)
                {
                    if ((!rampClock.Cooling || rampClock.Elapsed >= 60) && Ready(major, requireNativeGroupCoverage) is { } longDefense)
                        return longDefense;
                    if (majorClock.Cooling && majorClock.Elapsed >= 30 && Ready(rampart, requireNativeGroupCoverage) is { } rampartDefense)
                        return rampartDefense;
                    if ((rampClock.Cooling && rampClock.Elapsed < 60) || (majorClock.Cooling && majorClock.Elapsed < 30))
                        XaiverMitigationObservation.TankGate(actor,now,XaiverDecisionReason.TankDefenseTrashStagger);
                    continue;
                }
                if (Ready(action, requireNativeGroupCoverage) is { } result) return result;
            }
            return null;
        }

        bool ReadClock(XaiverTankDefenseAction action,out (bool Cooling,float Elapsed) clock)
        {
            clock=default;
            if (action.Row == 0 || Ready(action, inspectOnly:true) is not { } candidate) return false;
            if (!manager->IsRecastTimerActive(ActionType.Action,action.Row))
                return manager->GetActionStatus(ActionType.Action,action.Row,candidate.Target) == 0;
            var total=manager->GetRecastTime(ActionType.Action,action.Row);
            var elapsed=manager->GetRecastTimeElapsed(ActionType.Action,action.Row);
            if(!float.IsFinite(total) || !float.IsFinite(elapsed) || total<=0 || elapsed<0 || elapsed>=total) return false;
            clock=(true,elapsed);return true;
        }

        XaiverJobUtilityWeave.Candidate? Ready(XaiverTankDefenseAction action, bool typed = false, bool inspectOnly = false)
        {
            var oath = job == 19 ? Plugin.JobGauges.Get<PLDGauge>().OathGauge : 0;
            var expectedCategory = XaiverTankDefensePolicy.ExpectedActionCategory(job, action.Row);
            if (expectedCategory == 0) { blocked.Add(Reason.SkillRule);return null; }
            if (!XaiverTankDefensePolicy.Resources(action, actor.Level, (int)actor.CurrentMp, oath))
            { blocked.Add(actor.Level<action.Level?Reason.SkillRule:Reason.Resource);return null; }
            if (!Plugin.AllowsSkill(action.Parent, action.Row) || manager->GetAdjustedActionId(action.Parent) != action.Row ||
                !sheet.TryGetRow(action.Row, out var data) || data.IsPvP || !data.IsPlayerAction ||
                !data.CanTargetSelf || data.CanTargetHostile || data.TargetArea ||
                data.ClassJobLevel != action.Level || XaiverLocalActionRows.Key(data) != action.Name ||
                data.ClassJobCategory.RowId != expectedCategory || data.IsRoleAction != (action.Row is 7531 or 7535))
            { blocked.Add(Reason.SkillRule);return null; }
            if (typed && (data.ActionCategory.RowId != 4 || data.Cast100ms != 0 || data.CastType != 2 || data.Range != 0 ||
                (action.Row == 7535 ? data.EffectRange != 5 : data.EffectRange != 30 ||
                    !party.All(p => Within(actor,p,data.EffectRange)))))
            { blocked.Add(Reason.Coverage);return null; }
            var link = data.UnlockLink.RowId;
            if (link != 0 && (UIState.Instance() == null || !UIState.Instance()->IsUnlockLinkUnlockedOrQuestCompleted(link)))
            { blocked.Add(Reason.SkillRule);return null; }
            // Never target another player: TBN/Heart explicitly target the local actor;
            // all other automatic personal/group mitigation uses the native self sentinel.
            var target = action.ExplicitSelf ? actor.GameObjectId : Self;
            if (target == 0 || !inspectOnly && (manager->IsRecastTimerActive(ActionType.Action, action.Row) ||
                manager->GetActionStatus(ActionType.Action, action.Row, target) != 0))
            { blocked.Add(Reason.CooldownOrNativeStatus);return null; }
            return new(action.Row, action.Name, target);
        }
    }

    // Verified source data is shared; the tank consumer still owns only its
    // existing targetless safety and group-coverage conditions.
    private static unsafe bool VerifiedTargetlessCast(ActionManager* manager,
        IPlayerCharacter actor, IBattleNpc enemy, GameAction data, List<IPlayerCharacter> party, long now,out Reason failure)
    {
        failure=Reason.NativeSource;
        var territory=Plugin.ClientState.TerritoryType;
        if (XaiverNativeDamageEventSpec.Find(territory,enemy.CastActionId) is not { } spec ||
            enemy.BaseId!=spec.BossOid || enemy.GameObjectId==0 || enemy.GameObjectId==Self || enemy.IsDead ||
            !XaiverNativeDamageEvidence.UniqueLivingBoss(spec.BossOid))
            return false;
        failure=Reason.ClientBusy;
        if (!Plugin.ClientState.IsLoggedIn ||
            Plugin.IsTraining || Plugin.IsTeachingProbe || Plugin.Transitioning || Plugin.ViewingCutscene ||
            Plugin.Condition[ConditionFlag.Unconscious] || Plugin.TimelinePlayback.IsArmed ||
            Plugin.TimelinePlayback.IsAutoFollowEnabled || Plugin.TimelineExecutor.Active ||
            actor.IsDead || actor.EntityId == 0 || actor.CurrentHp > actor.MaxHp ||
            Plugin.ObjectTable.LocalPlayer is not { } self || self.GameObjectId != actor.GameObjectId ||
            self.EntityId != actor.EntityId || self.ClassJob.RowId != actor.ClassJob.RowId ||
            manager == null || manager->ActionQueued || Plugin.WaitingForActionConfirmation(manager,now) ||
            !float.IsFinite(manager->AnimationLock) || manager->AnimationLock != 0)
            return false;
        failure=Reason.NativeShape;
        if (enemy.CastActionType!=(byte)ActionType.Action ||
            !XaiverNativeDamageEvidence.MatchShape(spec,territory,enemy,data))return false;
        if (spec.ContentFinder!=0 && !XaiverNativeDamageEvidence.ExactOrdinaryEvent(spec,actor,enemy,data))return false;
        failure=Reason.OtherTarget;
        if (!spec.MatchesRecipient(enemy.CastTargetObjectId,enemy.GameObjectId,actor.GameObjectId))return false;
        if (spec.Kind==XaiverNativeDamageKind.Tankbuster)
        {
            if(actor.GameObjectId==Self)return false;
            failure=Reason.Coverage;
            return XaiverNativeDamageEvidence.WithinHitbox(actor,enemy,spec.Range);
        }
        failure=Reason.PartyUnknown;
        if (Plugin.PartyList.IsAlliance || Plugin.PartyList.Length!=spec.PartySize || party.Count!=spec.PartySize)return false;
        var ids=new HashSet<ulong>();
        var entities=new HashSet<uint>();
        for (int i=0;i<spec.PartySize;i++)
        {
            failure=Reason.PartyUnknown;
            if (Plugin.PartyList[i] is not { } member ||
                member.GameObject is not IPlayerCharacter { IsDead:false,CurrentHp:>0,GameObjectId:not 0,EntityId:not 0 } ally ||
                ally.GameObjectId == Self || member.EntityId != ally.EntityId || ally.ClassJob.RowId == 0 ||
                ally.MaxHp < ally.CurrentHp || (ally.StatusFlags & StatusFlags.Hostile) != 0 ||
                !ids.Add(ally.GameObjectId) || !entities.Add(ally.EntityId) ||
                !party.Any(p=>p.GameObjectId == ally.GameObjectId && p.EntityId==ally.EntityId)) return false;
            failure=Reason.Coverage;
            if(!Within(ally,enemy,spec.Radius))return false;
        }
        failure=Reason.PartyUnknown;
        return ids.Contains(actor.GameObjectId);
    }

    // Reserve only for an actual identified cast in the current native
    // snapshot. A BMR-only countdown has no caster/AID/sequence; it retains
    // the existing submission route but cannot indefinitely hold MP.
    // Trash pressure still has its normal first-priority defense path.
    internal static unsafe bool HasVerifiedDrkTbnDemand(ActionManager* manager, IPlayerCharacter actor,
        long now, long nextDefenseAttempt, XaiverTankDefenseReceipt receipt, bool rejected)
    {
        const uint tbn = XaiverUcobDrkMitigation.Tbn;
        if (actor.ClassJob.RowId != XaiverUcobDrkMitigation.Job || actor.Level < 70 ||
            actor.CurrentHp == 0 || actor.MaxHp == 0 || actor.IsCasting || actor.IsDead ||
            actor.GameObjectId == 0 || Plugin.ObjectTable.LocalPlayer?.GameObjectId != actor.GameObjectId ||
            Plugin.ClientState.IsPvP || Plugin.IsTraining || Plugin.IsTeachingProbe || Plugin.Transitioning ||
            Plugin.ViewingCutscene || Plugin.DutyState.ContentFinderCondition.RowId == 0 ||
            !Plugin.Condition[ConditionFlag.InCombat] || Plugin.Condition[ConditionFlag.Unconscious] ||
            Plugin.SavedJobOptionConfiguration?.AutoTankDefenseJobs?.Contains(actor.ClassJob.RowId) != true ||
            Plugin.TimelinePlayback.IsArmed || Plugin.TimelinePlayback.IsAutoFollowEnabled || Plugin.TimelineExecutor.Active ||
            manager == null || manager->ActionQueued || rejected || actor.CurrentMp < 3000)
            return false;
        var sheet = Plugin.DataManager.GetExcelSheet<GameAction>();
        // Same exact TBN legality as the native ordinary-defense selector.
        if (!Plugin.AllowsSkill(tbn,tbn) || manager->GetAdjustedActionId(tbn) != tbn ||
            !sheet.TryGetRow(tbn, out var data) || data.IsPvP || !data.IsPlayerAction ||
            !data.CanTargetSelf || data.CanTargetHostile || data.TargetArea || data.ClassJobLevel != 70 ||
            XaiverLocalActionRows.Key(data) != "The Blackest Night" || data.IsRoleAction ||
            data.ClassJobCategory.RowId != XaiverTankDefensePolicy.ExpectedActionCategory(actor.ClassJob.RowId,tbn) ||
            manager->IsRecastTimerActive(ActionType.Action,tbn) ||
            manager->GetActionStatus(ActionType.Action,tbn,actor.GameObjectId) != 0)
            return false;
        var link = data.UnlockLink.RowId;
        if (link != 0 && (UIState.Instance() == null || !UIState.Instance()->IsUnlockLinkUnlockedOrQuestCompleted(link)))
            return false;
        foreach (var obj in Plugin.ObjectTable)
        {
            if (obj is not IBattleNpc enemy || enemy.GameObjectId == 0 || !XaiverPveTarget.IsAttackable(enemy) ||
                (enemy.StatusFlags & StatusFlags.InCombat) == 0 || !enemy.IsCasting || enemy.IsCastInterruptible ||
                enemy.CastActionType != (byte)ActionType.Action ||
                !sheet.TryGetRow(enemy.CastActionId,out var cast) || cast.IsPvP || cast.IsPlayerAction ||
                !XaiverTankDefensePolicy.CastImminent(enemy.CurrentCastTime,enemy.TotalCastTime,5) ||
                !XaiverTankDefensePolicy.SelfTankbuster(enemy.CastActionId,enemy.CastTargetObjectId,
                    actor.GameObjectId,actor.ClassJob.RowId)) continue;
            var remaining = enemy.TotalCastTime - enemy.CurrentCastTime;
            var e = new XaiverTankDefenseEvent(enemy.GameObjectId,enemy.CastActionId,actor.GameObjectId,
                now+(long)(remaining*1000));
            if (receipt.Allows(e) && XaiverDarkKnightPolicy.TbnDemandWindow(now,e.CastEndsAt,nextDefenseAttempt,
                    confirmed: true, ready: true, covered: XaiverTankDefensePolicy.Protected(ActiveStatuses(actor,remaining)),
                    rejected: rejected)) return true;
        }
        return false;
    }

    // Called only by the existing native Submit acceptance callback. Record the
    // exact receipt even if ownership ended before notification, never BMR.
    internal static void CompleteTypedAcceptance(XaiverUcobGigaflareLease lease, long tick,
        XaiverTankDefenseReceipt receipt, XaiverTankDefenseEvent? accepted)
    {
        if (accepted is not { BossModOnly: false, Recipient: 0 } e || e.Action!=lease.Action ||
            e.Source != lease.Boss || e.CastEndsAt != lease.EndsAt)
            return;
        receipt.AcceptedTypedRaidwide(e);
        Plugin.TimelinePlayback.CompletePartyRaidwideLease(lease,tick);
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
