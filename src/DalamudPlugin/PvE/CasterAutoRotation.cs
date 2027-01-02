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

namespace Xaiver.Dalamud;

internal sealed class CasterAutoRotation : IRotation
{

    bool IRotation.Start(XaiverRotationActivation activation)
    {
        var started = Start(activation.Job, activation.Area);
        redPullStartedAt = started && activation.Job == 35 && !activation.Resuming
            ? activation.EncounterStartedAt : -1;
        pictoPullStartedAt = started && activation.Job == 42 && !activation.Resuming && activation.ObservedPull
            ? activation.EncounterStartedAt : -1;
        redOpenerSetupUsed = false;
        medicineWindow.Reset(started && XaiverMedicineEffects.For(activation.Job) is not null &&
            activation.ObservedPull && !activation.Resuming && activation.EncounterStartedAt >= 0);
        XaiverMachinistMedicine.ActivateTimed(medicineWindow,activation,started);
        return started;
    }

    bool IRotation.TrySetAreaMode(bool areaMode)
    {
        if (Plugin.ObjectTable.LocalPlayer?.ClassJob.RowId == 35 && Plugin.JobGauges.Get<RDMGauge>().ManaStacks > 0)
            return false;
        area = areaMode;
        return true;
    }

    void IRotation.Update(IPlayerCharacter player, IBattleNpc? enemy)
    {
        if (enemy is not null) Update(player, enemy);
    }

    private const ulong Self = 0xE000_0000;
    private const uint BlackTriplecastStatus = 1211;
    private long blackManafontSubmittedAt = -1;
    private long blackMovementInstantPendingUntil;
    private int blackManafontPreviousMp;
    private long pictoPullStartedAt = -1;
    private long pictoSwiftcastPendingUntil;
    private readonly Dictionary<string, uint> rows = new(StringComparer.Ordinal);
    private readonly Dictionary<uint, uint> unlockLinks = new();
    private readonly Dictionary<string, HashSet<uint>> pinnedMorphRows = new(StringComparer.Ordinal);
    private uint job;
    private string gcdStarter = "";
    private bool area;
    private long redPullStartedAt = -1;
    private bool redOpenerSetupUsed;
    private string? redBlockedCombo;
    private ulong redBlockedComboTarget;
    private long redBlockedComboUntil;
    private readonly XaiverCasterMovement movement = new();
    private readonly XaiverBlackMagePolyglotGuard blackPolyglot = new();
    private readonly XaiverBlackMageLowAoeRecovery blackLowAoeRecovery = new();
    private readonly XaiverBlackMageAoeIceEntry blackAoeIceEntry = new();
    private readonly XaiverBlackMageFirestarterPending blackFirestarter = new();
    private readonly XaiverActionRejectionBackoff redEngagementBackoff = new();
    private readonly XaiverObservedMedicineWindow medicineWindow = new();
    private long nextMedicineAttempt;
    private long nextAttempt, emboldenReadySince, garudaHoldStartedAt;
    private long petAbsentSince, lastCarbuncleAt, searingReadySince;
    private int weavesUsed, localGcdRecastMilliseconds;
    private bool localGcdPending;
    private float lastGcdElapsed;
    public string Status { get; private set; } = "關閉";

    public bool Start(uint selectedJob, bool areaMode)
    {
        if (XaiverRotationEngine.FindPve(selectedJob) is not { Adapter: XaiverPveAdapterKind.Caster } rules) return false;
        redBlockedCombo = null;
        blackPolyglot.Reset();
        blackLowAoeRecovery.Reset(); blackFirestarter.Reset(); blackAoeIceEntry.Reset();
        redEngagementBackoff.Reset();
        rows.Clear();
        unlockLinks.Clear();
        pinnedMorphRows.Clear();
        var baseJob = rules.BaseJobRow;
        var allowed = rules.ActionNames.ToHashSet(StringComparer.Ordinal);
        var duplicates = new HashSet<string>(StringComparer.Ordinal);
        foreach (var row in XaiverLocalActionRows.KnownPveRows())
        {
            if (row.IsPvP) continue;
            if (XaiverLocalActionRows.Key(row) is not { } name) continue;
            // Exact known PvE role row, not a caster job or base-class action.
            if (row.RowId == XaiverMpRecovery.LucidRow && XaiverMpRecovery.SupportsLucid(selectedJob))
            {
                rows.TryAdd(XaiverMpRecovery.LucidName, row.RowId);
                continue;
            }
            if (selectedJob is 25 or 27 && row.RowId == 7561 && row.IsRoleAction && name == "Swiftcast")
            {
                rows.TryAdd(name, row.RowId);
                continue;
            }
            if (selectedJob == 35 && row.RowId == XaiverRedMageQuickPolicy.SwiftcastRow &&
                row.IsRoleAction && name == "Swiftcast")
            {
                rows.TryAdd(name, row.RowId);
                continue;
            }
            if (selectedJob == 42 && row.RowId == 7561 && row.IsRoleAction && name == "Swiftcast")
            {
                rows.TryAdd(name, row.RowId);
                continue;
            }
            if (!allowed.Contains(name)) continue;
            if (row.ClassJob.RowId == selectedJob || row.ClassJob.RowId == baseJob)
                unlockLinks[row.RowId] = row.UnlockLink.RowId;
            if (row.ClassJob.RowId == 0 &&
                XaiverCasterActionBindings.MatchesMorph(selectedJob, row.RowId, row.ClassJobCategory.RowId, name))
            {
                if (!pinnedMorphRows.TryGetValue(name, out var aliases))
                    pinnedMorphRows[name] = aliases = [];
                aliases.Add(row.RowId);
                // Preserve a canonical low-level row for direct readiness lookups and accept exact pinned variants on transforms.
                if (!rows.TryGetValue(name, out var existing) || row.RowId < existing) rows[name] = row.RowId;
            }
            else if ((row.ClassJob.RowId == selectedJob || row.ClassJob.RowId == baseJob) &&
                !rows.TryAdd(name, row.RowId))
                duplicates.Add(name);
        }
        foreach (var duplicate in duplicates)
        {
            rows.Remove(duplicate);
            pinnedMorphRows.Remove(duplicate);
        }
        if (!rows.ContainsKey(rules.StarterAction))
        {
            Status = "無法驗證法系職業的起手技能，未啟動。";
            return false;
        }
        job = selectedJob; gcdStarter = rules.StarterAction; area = areaMode; movement.Reset();
        nextAttempt = 0; emboldenReadySince = 0; garudaHoldStartedAt = 0; petAbsentSince = 0; lastCarbuncleAt = 0; searingReadySince = 0; weavesUsed = 0; lastGcdElapsed = 0; localGcdRecastMilliseconds = 0; localGcdPending = false;
        medicineWindow.Reset(false);
        nextMedicineAttempt = 0;
        blackManafontSubmittedAt = -1;
        blackMovementInstantPendingUntil = 0;
        pictoPullStartedAt = -1;
        if (selectedJob == 42) pictoSwiftcastPendingUntil = 0;
        Status = "已啟動法系自動循環（預覽）。";
        return true;
    }

    public void Stop(string reason) { medicineWindow.Reset(false); blackPolyglot.Reset(); blackLowAoeRecovery.Reset(); blackFirestarter.Reset(); blackAoeIceEntry.Reset(); redEngagementBackoff.Reset(); Status = reason; }

    public unsafe void Update(IPlayerCharacter actor, IBattleNpc target, bool downtime = false)
    {
        var area = this.area && XaiverOffensiveAoeGuard.AreaRoute(actor.ClassJob.RowId, actor.Level);
        var now = Environment.TickCount64;
        if(job==25&&!Plugin.Condition[ConditionFlag.InCombat])blackPolyglot.Reset();
        if(job==25&&!Plugin.Condition[ConditionFlag.InCombat]){blackLowAoeRecovery.Reset();blackFirestarter.Reset();blackAoeIceEntry.Reset();}
        if(job==35&&!Plugin.Condition[ConditionFlag.InCombat])redEngagementBackoff.Reset();
        var position = actor.Position;
        var (stationary, movementAge) = movement.Observe(position, now);
        var medicineEffect = XaiverMedicineEffects.For(job);
        var medicineSeconds = 0f;
        var m = ActionManager.Instance();
        if (medicineEffect is { RecastReceipt: true } receipt)
        {
            if (m != null && actor.Level >= receipt.MinimumLevel && rows.TryGetValue("Amplifier", out var amplifier) && amplifier == receipt.Action)
            {
                var timerActive = m->IsRecastTimerActive(ActionType.Action, amplifier);
                medicineSeconds = medicineWindow.ObserveNativeRecast(now, timerActive,
                    timerActive ? m->GetRecastTime(ActionType.Action, amplifier) : 0,
                    timerActive ? m->GetRecastTimeElapsed(ActionType.Action, amplifier) : 0, receipt.Duration);
            }
        }
        else if (medicineEffect is { } effect)
        {
            foreach (var status in actor.StatusList)
                if (status.SourceId == actor.EntityId && status.StatusId == effect.Status)
                {
                    medicineSeconds = status.RemainingTime;
                    break;
                }
            medicineWindow.Observe(now, medicineSeconds, effect.Duration);
        }

        if (now < nextAttempt && !Plugin.IsTeachingProbe) return;
        if (m == null || m->ActionQueued || Plugin.WaitingForActionConfirmation(m, now) || !float.IsFinite(m->AnimationLock) || (m->AnimationLock > 0 && !XaiverTeachingForecast.Active) ||
            (actor.StatusFlags & StatusFlags.IsCasting) != 0)
        {
            // A failed readiness poll is not an action attempt. Recheck the lock within
            // short real weave windows without redispatching a native rejection.
            nextAttempt = now + XaiverActionCadence.PreviewPollMilliseconds;
            return;
        }
        nextAttempt = now + XaiverActionCadence.PollMilliseconds;
        var targetDistance = downtime ? 0 :
            Vector2.Distance(new(position.X, position.Z), new(target.Position.X, target.Position.Z)) -
            Math.Max(0, target.HitboxRadius);
        if (!float.IsFinite(targetDistance) || targetDistance > 25)
        {
            if (job == 27) Status = "召喚士：等待 25 米內的敵人。";
            XaiverLiveDiagnostics.Gate(XaiverDecisionReason.PlannerRangeGate);
            return;
        }
        var enemy = target.GameObjectId;
        var blackFlareBridge = false;
        if (job == 25 && !area && !downtime && actor.Level >= 100)
        {
            var gauge = Plugin.JobGauges.Get<BLMGauge>();
            blackFlareBridge = gauge.InAstralFire && XaiverCasterLivePolicy.CanBridgeBlackFlareStar(
                (int)actor.CurrentMp, gauge.UmbralHearts, gauge.AstralSoulStacks);
        }
        // Match the existing single-target low-MP Flare Star branch. Keep
        // every other Flare and every other action under the normal AoE guard.
        using var singleFlareAoe = blackFlareBridge
            ? XaiverOffensiveAoeGuard.Begin(actor, target, blackMageFlareBridge: true)
            : (XaiverOffensiveAoeGuard.Scope?)null;
        var singleRoot = job == 27 ? XaiverCasterLivePolicy.SummonerSingleRoot(actor.Level) : null;
        // Level is not proof of a job-quest trait. Use the old clock and filler
        // only when the missing quest and exact still-native old rank agree.
        var smnQuestRuinFallback = !downtime && job == 27 && actor.Level is >= 54 and < 60 &&
            SummonerQuestFallback(m, actor.Level, enemy, "Ruin III", 3579, 67638, "Ruin II", 172, 54);
        if (smnQuestRuinFallback) singleRoot = "Ruin II";
        var smnQuestTranceFallback = false;
        var referenceName = job == 35 ? XaiverCasterLivePolicy.RedJoltRoot(actor.Level) : singleRoot;
        var gcdReference = referenceName is not null && rows.TryGetValue(referenceName, out var learnedGcd)
            ? learnedGcd : rows[gcdStarter];
        var gcd = XaiverTeachingForecast.NextGcd(m, gcdReference) || !m->IsRecastTimerActive(ActionType.Action, gcdReference);
        var nativeGcdIdle = gcd && !XaiverTeachingForecast.Active;
        var recast = gcd ? 0f : m->GetRecastTime(ActionType.Action, gcdReference);
        var elapsed = gcd ? 0f : m->GetRecastTimeElapsed(ActionType.Action, gcdReference);
        if (!float.IsFinite(recast) || !float.IsFinite(elapsed) || elapsed < 0) return;
        var remaining = XaiverTeachingForecast.WeaveRemaining(recast - elapsed, m->AnimationLock);
        if (gcd || localGcdPending || elapsed + 0.15f < lastGcdElapsed)
        {
            weavesUsed = 0;
            if (gcd || !localGcdPending) localGcdRecastMilliseconds = 0;
            localGcdPending = false;
        }
        lastGcdElapsed = elapsed;
        gcd |= !downtime && XaiverOrdinaryGcdQueue.TryOpen(m, gcdReference);
        var shortGcd = recast < 2.2f || localGcdRecastMilliseconds is > 0 and < 2200;
        var weave = !gcd && XaiverWeaveBudget.CanWeave(weavesUsed, remaining, shortGcd, XaiverTeachingForecast.WeaveLock(m->AnimationLock));
        if (!gcd && !weave) { XaiverLiveDiagnostics.Gate(XaiverDecisionReason.NoWeaveWindow); return; }

        float OwnTime(uint status) => actor.StatusList.FirstOrDefault(s => s.SourceId == actor.EntityId &&
            s.StatusId == status && float.IsFinite(s.RemainingTime) && s.RemainingTime > 0)?.RemainingTime ?? 0;
        bool Own(uint status) => OwnTime(status) > 0 ||
            job == 25 && actor.StatusList.Any(s => s.StatusId == status &&
                XaiverCasterLivePolicy.IsOwnUntimedBlackProc(status, s.SourceId, actor.EntityId, s.RemainingTime)) ||
            job == 42 && actor.StatusList.Any(s => s.StatusId == status &&
                XaiverCasterLivePolicy.IsOwnUntimedPictoResource(status, s.SourceId, actor.EntityId, s.RemainingTime, actor.Level));
        bool IsAdjusted(string root, params string[] alternatives)
        {
            if (!rows.TryGetValue(root, out var row)) return false;
            var adjusted = m->GetAdjustedActionId(row);
            return alternatives.Any(name => RowMatches(name, adjusted));
        }
        float? EnabledRecast(string action)
        {
            if (!rows.TryGetValue(action, out var row) || !Plugin.AllowsSkill(row)) return null;
            if (!m->IsRecastTimerActive(ActionType.Action, row)) return 0;
            var left = m->GetRecastTime(ActionType.Action, row) -
                m->GetRecastTimeElapsed(ActionType.Action, row);
            return float.IsFinite(left) && left >= 0 ? left : null;
        }
        bool CanUseQuestAbility(string action)
        {
            if (!rows.TryGetValue(action, out var row) || !Plugin.AllowsSkill(row) ||
                !unlockLinks.TryGetValue(row, out var link)) return false;
            if (link == 0) return true;
            var ui = UIState.Instance();
            return ui != null && ui->IsUnlockLinkUnlockedOrQuestCompleted(link);
        }
        Spell To(string a, params string[] f) => Ready(m, enemy, a, stationary, f);
        Spell RankedEnemy(string learned, string original, params string[] subsequent)
        {
            // Do not consume a pending exact combo/proc with a raw learned filler just
            // because only the older root exposed the morph on this client.
            if (subsequent.Length > 0)
            {
                var transformed = IsAdjusted(learned, subsequent) ? To(learned, subsequent) : default;
                if (transformed.Valid && subsequent.Contains(transformed.Name, StringComparer.Ordinal))
                    return transformed;
                transformed = learned != original && IsAdjusted(original, subsequent)
                    ? To(original, subsequent) : default;
                if (transformed.Valid && subsequent.Contains(transformed.Name, StringComparer.Ordinal))
                    return transformed;
            }
            var direct = To(learned, subsequent);
            if (direct.Valid || learned == original) return direct;
            var verifiedForms = subsequent.Prepend(learned).ToArray();
            return IsAdjusted(original, verifiedForms) ? To(original, verifiedForms) : default;
        }
        Spell Around(string a, params string[] f) => Ready(m, Self, a, stationary, f);
        Spell First(params Spell[] xs) => xs.FirstOrDefault(s => s.Valid);
        Spell Mode(Spell aoe, Spell single) => area && aoe.Valid ? aoe : single;
        var mp = (int)actor.CurrentMp;
        if (mp is < 0 or > 10000) return;
        var choice = default(Spell);
        var blackCapThunder = default(Spell);
        bool CanRescueBlackCap(Spell spender, Spell dot)
        {
            if (job != 25 || area || downtime || !nativeGcdIdle || Plugin.IsTraining || Plugin.IsTeachingProbe ||
                !Plugin.Condition[ConditionFlag.InCombat] || Plugin.ClientState.IsPvP || !Plugin.ClientState.IsLoggedIn ||
                Plugin.Transitioning || Plugin.ViewingCutscene || actor.IsDead || actor.CurrentHp == 0 ||
                target.CurrentHp <= 1 || !target.IsTargetable || !XaiverPveTarget.CanDamage(target) ||
                Plugin.ObjectTable.LocalPlayer is not { } local || local.GameObjectId != actor.GameObjectId ||
                local.Address != actor.Address || local.Level != actor.Level || local.ClassJob.RowId != 25 ||
                Plugin.TargetManager.Target is not IBattleNpc selected || selected.GameObjectId != enemy ||
                selected.Address != target.Address || m->ActionQueued || m->IsRecastTimerActive(ActionType.Action, gcdReference) ||
                !spender.Valid || spender.Row != 16507 || !dot.Valid || dot.Row is not (153 or 36986) ||
                spender.Target != enemy || dot.Target != enemy || !Own(3870) ||
                !Plugin.AllowsSkill(spender.Row) || !Plugin.AllowsSkill(dot.Row))
                return false;
            var gauge = Plugin.JobGauges.Get<BLMGauge>();
            var dotStatus = dot.Row == 153 ? 163u : 3871u;
            var ownedDot = target.StatusList.Where(s => s.SourceId == actor.EntityId && s.StatusId == dotStatus &&
                float.IsFinite(s.RemainingTime) && s.RemainingTime > 0).Select(s => s.RemainingTime).DefaultIfEmpty(0f).Max();
            var currentMp = (int)actor.CurrentMp;
            return !XaiverCasterLivePolicy.WaitForBlackManafontMp(blackManafontSubmittedAt, now,
                       blackManafontPreviousMp, currentMp) &&
                XaiverCasterLivePolicy.RescueBlackCappedPolyglot(actor.Level, gauge.PolyglotStacks, gauge.EnochianTimer,
                    gauge.IsEnochianActive, gauge.InAstralFire, gauge.InUmbralIce, gauge.AstralSoulStacks, currentMp,
                    ownedDot, ActionManager.GetAdjustedRecastTime(ActionType.Action, spender.Row)) &&
                ActionManager.GetAdjustedCastTime(ActionType.Action, spender.Row, applyProcs: true) == 0 &&
                m->GetAdjustedActionId(spender.Row) == spender.Row &&
                m->GetAdjustedActionId(dot.Row) == dot.Row &&
                m->GetActionStatus(ActionType.Action, spender.Row, enemy) == 0 &&
                m->GetActionStatus(ActionType.Action, dot.Row, enemy) == 0 &&
                m->GetAdjustedActionId(spender.Row) == spender.Row &&
                m->GetAdjustedActionId(dot.Row) == dot.Row;
        }
        bool lowBlackStarved=false, blackIdleRecovery=false;
        var blackAf1Instant=XaiverBlackMageAf1.Instant.None;
        uint blackAf1Replaced=0;
        var firestarterScope=default(XaiverBlackMageFirestarterPending.Scope);
        bool blackParadoxAwaitFirestarter=false;
        var blackRecoveryScope=default(XaiverBlackMageLowAoeRecovery.Scope);
        var blackAoeIceScope=default(XaiverBlackMageAoeIceEntry.Scope);
        var blackAoeIceTranspose=false;
        bool BlackAoeIceEligible() =>
            rows.TryGetValue("Transpose",out var transpose) && transpose==XaiverBlackMageAoeIceEntry.Transpose &&
            rows.TryGetValue("Freeze",out var freeze) && freeze==XaiverBlackMageAoeIceEntry.Freeze &&
            blackAoeIceEntry.CanAttempt(blackAoeIceScope,now) &&
            XaiverBlackMageAoeIceEntry.Eligible(m,actor,target,area,downtime,stationary,weave,
                XaiverCasterLivePolicy.WaitForBlackManafontMp(blackManafontSubmittedAt,now,blackManafontPreviousMp,(int)actor.CurrentMp));
        // Item dispatch is a separate opt-in and must fit a complete legal weave.
        // Never submit from teaching, downtime, a disabled burst, an unknown pull or an expired effect.
        // Black Mage has two Ley Lines charges: a circle alone cannot number 120s windows.
        // Count the uncharged Amplifier receipt and require an actual damage context as well.
        var blackMedicineContext = job != 25 || Plugin.JobGauges.Get<BLMGauge>().InAstralFire &&
            (Own(738) || actor.StatusList.Any(s => XaiverBurstWindow.SelectObservedPartyBuffSeconds(0, s.StatusId, s.RemainingTime) >= 10));
        switch (job)
        {
            case 25:
                var black = Plugin.JobGauges.Get<BLMGauge>();
                blackAoeIceScope=new(actor.GameObjectId,actor.Address,target.GameObjectId,target.Address,
                    Plugin.ClientState.TerritoryType,Plugin.DutyState.ContentFinderCondition.RowId,actor.Level);
                if (!Plugin.IsTeachingProbe && blackAoeIceEntry.Hold(blackAoeIceScope,now,
                    XaiverBlackMageAoeIceEntry.Relevant(actor,target,area,downtime,stationary))) return;
                firestarterScope=new(actor.GameObjectId,actor.Address,target.GameObjectId,target.Address,
                    Plugin.ClientState.TerritoryType,Plugin.DutyState.ContentFinderCondition.RowId,actor.Level);
                var partialFireScope=!Plugin.IsTraining && !Plugin.IsTeachingProbe && !Plugin.TimelinePlayback.IsArmed &&
                    !Plugin.TimelineExecutor.Active && !Plugin.ClientState.IsPvP && Plugin.ClientState.IsLoggedIn &&
                    !Plugin.Transitioning && !Plugin.ViewingCutscene && !actor.IsDead && actor.CurrentHp>0 &&
                    target.IsTargetable && target.CurrentHp>1 &&
                    Plugin.ObjectTable.LocalPlayer is { } localActor && localActor.GameObjectId==actor.GameObjectId &&
                    localActor.Address==actor.Address && localActor.Level==actor.Level && localActor.ClassJob.RowId==25 &&
                    Plugin.TargetManager.Target is IBattleNpc selectedTarget && selectedTarget.GameObjectId==target.GameObjectId &&
                    selectedTarget.Address==target.Address && XaiverPveTarget.CanDamage(target) &&
                    actor.Level>=90 && black.IsEnochianActive && !black.InUmbralIce &&
                    XaiverBlackMageAf1.HardcastScope(actor.Level,area,downtime,Plugin.Condition[ConditionFlag.InCombat],
                        black.InAstralFire,black.AstralFireStacks);
                var blackFirestarterPending=blackFirestarter.Observe(firestarterScope,now,partialFireScope,black.IsParadoxActive,Own(165));
                var cap = actor.Level >= 98 ? 3 : actor.Level >= 80 ? 2 : 1;
                var fireArea = actor.Level >= 82 ? "High Fire II" : "Fire II";
                var iceArea = actor.Level >= 82 ? "High Blizzard II" : "Blizzard II";
                Spell ReadyBlackFlare()
                {
                    var flare = To("Flare");
                    return flare.Valid && XaiverOffensiveAoeGuard.SubmissionAllowed(flare.Row, flare.Target) ? flare : default;
                }
                var iceTransitionAvailable = area
                    ? actor.Level >= 12 && CanUseQuestAbility(iceArea)
                    : actor.Level >= 35 && CanUseQuestAbility("Blizzard III");
                var fireTransitionAvailable = area
                    ? actor.Level >= 18 && CanUseQuestAbility(fireArea)
                    : actor.Level >= 35 && CanUseQuestAbility("Fire III");
                blackRecoveryScope=new(actor.GameObjectId,Plugin.ClientState.TerritoryType,
                    Plugin.DutyState.ContentFinderCondition.RowId,actor.Level);
                lowBlackStarved = !Plugin.IsTraining && !Plugin.IsTeachingProbe &&
                    !Plugin.ClientState.IsPvP && Plugin.ClientState.IsLoggedIn && !Plugin.Transitioning && !Plugin.ViewingCutscene &&
                    Plugin.ObjectTable.LocalPlayer is { } local && local.GameObjectId==actor.GameObjectId &&
                    local.ClassJob.RowId==25 && local.Level==actor.Level &&
                    !actor.IsDead && actor.CurrentHp>0 && target.CurrentHp>0 && target.IsTargetable && XaiverPveTarget.CanDamage(target) &&
                    XaiverBlackMageLowAoeRecovery.Starved(actor.Level,area,Plugin.Condition[ConditionFlag.InCombat],
                        downtime,black.InAstralFire,black.InUmbralIce,mp);
                Spell ConfirmRecovery(string name,uint row,uint minimum)
                {
                    if(!lowBlackStarved || actor.Level<minimum || !rows.TryGetValue(name,out var learned) || learned!=row ||
                        !CanUseQuestAbility(name) || !Plugin.AllowsSkill(row) ||
                        !XaiverBlackMageLowAoeRecovery.NativeReady(m,row,actor.Level,Self,true))return default;
                    return new(row,Self,name);
                }
                var manaRecovery=ConfirmRecovery("Manafont",XaiverBlackMageLowAoeRecovery.Manafont,30);
                var transposeRecovery=ConfirmRecovery("Transpose",XaiverBlackMageLowAoeRecovery.Transpose,4);
                var recovery = Plugin.IsTeachingProbe ? XaiverBlackMageLowAoeRecovery.Decision.Existing :
                    blackLowAoeRecovery.Decide(blackRecoveryScope,now,lowBlackStarved,nativeGcdIdle,weave,
                        XaiverOrdinaryGcdQueue.Active,
                        XaiverCasterLivePolicy.WaitForBlackManafontMp(blackManafontSubmittedAt,now,blackManafontPreviousMp,mp),
                        manaRecovery.Valid,transposeRecovery.Valid);
                if (recovery==XaiverBlackMageLowAoeRecovery.Decision.Hold) return;
                if (recovery is XaiverBlackMageLowAoeRecovery.Decision.UseManafont or XaiverBlackMageLowAoeRecovery.Decision.UseTranspose)
                {
                    choice=recovery==XaiverBlackMageLowAoeRecovery.Decision.UseManafont?manaRecovery:transposeRecovery;
                    blackIdleRecovery=nativeGcdIdle && !weave && !XaiverOrdinaryGcdQueue.Active;
                }
                else if (gcd)
                {
                    var polyglot = black.PolyglotStacks > 0
                        ? Mode(To("Foul"), First(To("Xenoglossy"), To("Foul"))) : default;
                    var thunderUp = target.StatusList.Any(s => s.SourceId == actor.EntityId &&
                        s.StatusId is 161 or 162 or 163 or 1210 or 3871 or 3872 && s.RemainingTime > 3);
                    var singleThunder = XaiverCasterLivePolicy.BlackThunderRoot(actor.Level, false,
                        CanUseQuestAbility("Thunder III"));
                    var areaThunder = XaiverCasterLivePolicy.BlackThunderRoot(actor.Level, true, true);
                    var thunder = Own(3870) && !thunderUp
                        ? Mode(areaThunder is not null ? RankedEnemy(areaThunder, "Thunder II") : default,
                            singleThunder is not null ? RankedEnemy(singleThunder, "Thunder") : default)
                        : default;
                    if (black.InAstralFire && black.AstralSoulStacks >= 6 && To("Flare Star") is { Valid: true } flareStar)
                        choice = flareStar;
                    else if (thunder.Valid && !blackFirestarterPending && CanRescueBlackCap(polyglot, thunder))
                    {
                        choice = polyglot;
                        blackCapThunder = thunder;
                    }
                    else if (thunder.Valid)
                        choice = thunder;
                    else if (polyglot.Valid && (!stationary || black.PolyglotStacks >= cap))
                        choice = polyglot;
                    else if (black.InAstralFire && XaiverCasterLivePolicy.WaitForBlackManafontMp(
                        blackManafontSubmittedAt, now, blackManafontPreviousMp, mp))
                        return; // Keep Astral Fire while the just-accepted Manafont MP update is pending.
                    else if (black.InAstralFire)
                    {
                        var paradox = !area && !Own(165) && XaiverCasterLivePolicy.CanSpendBlackFireParadox(
                            actor.Level, mp, black.UmbralHearts, black.AstralSoulStacks)
                            ? To("Fire","Paradox") : default;
                        if (paradox.Name == "Paradox")
                        {
                            choice = paradox;
                            blackParadoxAwaitFirestarter=partialFireScope && black.IsParadoxActive && !Own(165);
                        }
                        bool af1Scope=!Plugin.IsTraining && !Plugin.IsTeachingProbe &&
                            !Plugin.TimelinePlayback.IsArmed && !Plugin.TimelineExecutor.Active &&
                            XaiverBlackMageAf1.Scope(actor.Level,area,downtime,Plugin.Condition[ConditionFlag.InCombat],black.InAstralFire,black.AstralFireStacks);
                        var af1FirestarterScope=!Plugin.IsTraining && !Plugin.IsTeachingProbe &&
                            !Plugin.TimelinePlayback.IsArmed && !Plugin.TimelineExecutor.Active &&
                            XaiverBlackMageAf1.FirestarterScope(actor.Level,area,downtime,Plugin.Condition[ConditionFlag.InCombat],black.InAstralFire,black.AstralFireStacks);
                        Spell Af1FireIII(XaiverBlackMageAf1.Instant kind,uint replace=0)
                        {
                            if(!(kind==XaiverBlackMageAf1.Instant.Firestarter?af1FirestarterScope:af1Scope)||!XaiverBlackMageAf1.Eligible(m,actor,target,gcdReference,area,downtime,kind,replace))return default;
                            var fire=To("Fire III");
                            if(fire.Row!=XaiverBlackMageAf1.FireIII || fire.Target!=enemy)return default;
                            blackAf1Instant=kind;blackAf1Replaced=replace;return fire;
                        }
                        if(!choice.Valid && af1FirestarterScope) choice=Af1FireIII(XaiverBlackMageAf1.Instant.Firestarter);
                        if (!choice.Valid && blackFirestarterPending) return; // Await an accepted Paradox effect briefly; never synthesize Firestarter.
                        if (!choice.Valid && mp >= 800)
                            choice = area
                                ? First(ReadyBlackFlare(), RankedEnemy(fireArea, "Fire II"),
                                    actor.Level is >= 12 and < 18 ? To("Fire") : default)
                                : First(XaiverCasterLivePolicy.CanBridgeBlackFlareStar(mp, black.UmbralHearts, black.AstralSoulStacks)
                                        ? ReadyBlackFlare() : default,
                                    XaiverCasterLivePolicy.CanFinishBlackSoulWithFireFour(actor.Level, mp, black.UmbralHearts, black.AstralSoulStacks)
                                        ? To("Fire IV") : default,
                                    mp <= 1900 ? To("Despair") : default, To("Fire IV"), To("Fire"));
                        if(af1Scope && blackAf1Instant==XaiverBlackMageAf1.Instant.None && choice.Row is 141 or 3577 &&
                            Af1FireIII(XaiverBlackMageAf1.Instant.ReplaceExistingCast,choice.Row) is { Valid:true } instantFire)
                            choice=instantFire;
                        if(blackAf1Instant==XaiverBlackMageAf1.Instant.None && choice.Row==3577 &&
                            XaiverBlackMageAf1.Eligible(m,actor,target,gcdReference,area,downtime,
                                XaiverBlackMageAf1.Instant.HardcastUpgrade,choice.Row,stationary))
                        {
                            var upgrade=To("Fire III");
                            if(upgrade.Row==XaiverBlackMageAf1.FireIII && upgrade.Target==enemy)
                            {
                                blackAf1Instant=XaiverBlackMageAf1.Instant.HardcastUpgrade;
                                blackAf1Replaced=choice.Row;
                                choice=upgrade;
                            }
                        }
                        // Firestarter also makes Fire III instant while already in Astral Fire.
                        // Outside the scoped AF1 transition, keep the original movement fallback.
                        // Within AF1, it must pass the same expiry/native proof as the priority route.
                        if (!choice.Valid && !stationary && Own(165))
                        {
                            if (af1FirestarterScope) choice=Af1FireIII(XaiverBlackMageAf1.Instant.Firestarter);
                            else choice = To("Fire III");
                        }
                        if (!choice.Valid)
                            choice = First(area ? RankedEnemy(iceArea, "Blizzard II") : To("Blizzard III"),
                                To("Blizzard"), polyglot);
                    }
                    else if (black.InUmbralIce)
                    {
                        if (area)
                        {
                            // Leaving Ice too early wastes the discounted Flare pair or strands the Fire phase at low MP.
                            var canGenerateHearts = actor.Level >= 58 &&
                                (CanUseQuestAbility("Freeze") || CanUseQuestAbility("Blizzard IV"));
                            if (XaiverCasterLivePolicy.CanEnterBlackAoeFire(actor.Level, mp, black.UmbralHearts, canGenerateHearts))
                                choice = First(RankedEnemy(fireArea, "Fire II"), To("Fire"));
                            else if (actor.Level is >= 12 and < 18 &&
                                XaiverCasterLivePolicy.CanEnterBlackSingleFire(actor.Level, mp, black.UmbralHearts, false))
                                choice = To("Fire"); // Blizzard II unlocks before Fire II.
                            if (!choice.Valid)
                                choice = First(To("Freeze"), To("Blizzard IV"), RankedEnemy(iceArea, "Blizzard II"),
                                    polyglot, To("Blizzard"));
                        }
                        else
                        {
                            var canGenerateHearts = actor.Level >= 58 && CanUseQuestAbility("Blizzard IV");
                            if (canGenerateHearts && black.UmbralHearts < 3) choice = To("Blizzard IV");
                            // Use a verified, free Ice Paradox before changing stance. Do not let
                            // a raw Fire root silently jump the phase in the absence of that morph.
                            if (!choice.Valid && actor.Level >= 90 && IsAdjusted("Fire", "Paradox"))
                            {
                                var iceParadox = To("Fire", "Paradox");
                                if (XaiverCasterLivePolicy.IsExactForm(iceParadox.Name, "Paradox")) choice = iceParadox;
                            }
                            if (!choice.Valid && XaiverCasterLivePolicy.CanEnterBlackSingleFire(
                                actor.Level, mp, black.UmbralHearts, canGenerateHearts))
                                choice = actor.Level < 35 ? To("Fire") : First(To("Fire III"), To("Fire"));
                            if (!choice.Valid) choice = First(To("Blizzard"), To("Blizzard III"), polyglot);
                        }
                    }
                    else choice = First(area ? RankedEnemy(iceArea, "Blizzard II") : To("Blizzard III"), To("Blizzard"), To("Fire"));
                    // The movement filler is last, never ahead of a legal proc/phase spell.
                    if (XaiverCasterLivePolicy.MayUseBlackMovementFiller(choice.Valid, stationary,
                        movementAge))
                        choice = To("Scathe");
                }
                else choice = First(!lowBlackStarved && black.InAstralFire && XaiverCasterLivePolicy.ShouldSpendBlackManafont(
                        mp, black.UmbralHearts, black.AstralSoulStacks, area) ? Around("Manafont") : default,
                    actor.Level >= 4 &&
                        (!lowBlackStarved && black.InAstralFire && !iceTransitionAvailable && mp < 800 ||
                            black.InUmbralIce && !fireTransitionAvailable &&
                            XaiverCasterLivePolicy.CanEnterBlackSingleFire(actor.Level, mp, black.UmbralHearts, false))
                            ? Around("Transpose") : default,
                    (iceTransitionAvailable && (blackAoeIceTranspose=BlackAoeIceEligible())) ? Around("Transpose") : default,
                    BlackMovementInstant(),
                    XaiverCasterLivePolicy.CanUseBlackAmplifier(black.IsEnochianActive, black.PolyglotStacks, cap,
                        black.EnochianTimer, recast - elapsed) ? Around("Amplifier") : default, Around("Ley Lines"));
                Spell BlackMovementInstant()
                {
                    if (Own(BlackTriplecastStatus) || Own(167)) blackMovementInstantPendingUntil = 0;
                    if (blackFirestarterPending) return default;
                    if (stationary || Own(BlackTriplecastStatus) || Own(167) || now < blackMovementInstantPendingUntil) return default;
                    var triple = actor.Level >= 66 ? Ready(m, Self, "Triplecast", stationary, [], charged: true) : default;
                    if (triple.Valid) return triple;
                    // An already available movement proc needs no extra instant resource.
                    // Swiftcast is a fallback in the existing weave, not a new GCD sender.
                    if (!XaiverCasterLivePolicy.MayPrepareBlackSwiftcast(actor.Level, stationary, movementAge,
                        Own(167), Own(BlackTriplecastStatus), actor.Level >= 80 && black.PolyglotStacks > 0 ||
                        Own(165) || Own(3870) || IsAdjusted("Fire", "Paradox") ||
                        black.AstralSoulStacks >= 6, Plugin.Condition[ConditionFlag.InCombat], downtime))
                        return default;
                    bool NativeCastPossible(string name)
                    {
                        if (!rows.TryGetValue(name, out var row)) return false;
                        var adjusted = m->GetAdjustedActionId(row);
                        // Score no action and enqueue nothing here. Verify a legitimate cast
                        // exists when ignoring just its current GCD recast.
                        return RowMatches(name, adjusted) && Plugin.AllowsSkill(row, adjusted) &&
                            XaiverNativeHostileRange.Allows(adjusted, enemy) &&
                            XaiverOffensiveAoeGuard.CandidateAllowed(adjusted) &&
                            ActionManager.GetAdjustedCastTime(ActionType.Action, adjusted, applyProcs: true) > 0 &&
                            m->GetActionStatus(ActionType.Action, adjusted, enemy, false) == 0;
                    }
                    var hasCast = NativeCastPossible("Fire") || NativeCastPossible("Blizzard") ||
                        (black.InAstralFire && NativeCastPossible("Fire IV")) ||
                        (black.InUmbralIce && NativeCastPossible("Blizzard IV"));
                    return hasCast ? Around("Swiftcast") : default;
                }
                break;

            case 27:
                var summoner = Plugin.JobGauges.Get<SMNGauge>();
                var smnOptions = Plugin.SummonerQuickOptions;
                bool SmnOption(XaiverSummonerQuickOption option) => (smnOptions & option) != 0;
                var single = singleRoot!;
                var multi = XaiverCasterLivePolicy.SummonerAreaRoot(actor.Level);
                string[] demiSingle = ["Astral Impulse", "Fountain of Fire", "Umbral Impulse"];
                string[] demiArea = ["Astral Flare", "Brand of Purgatory", "Umbral Flare"];
                var demiMorph = actor.Level >= 58 &&
                    (IsAdjusted(single, demiSingle) || IsAdjusted("Ruin", demiSingle) ||
                        multi is not null && (IsAdjusted(multi, demiArea) || IsAdjusted("Outburst", demiArea)));
                var demiCurrentlyActive = XaiverCasterLivePolicy.IsSummonerTranceActive(
                    actor.Level, summoner.SummonTimerRemaining, demiMorph);
                Spell SmnSelf(string action) => Ready(m, actor.GameObjectId, action, stationary, []);
                // The shared queue deliberately refuses classless/non-player transformed rows.
                // Preserve only this exact native SMN commitment until the real GCD,
                // rather than queueing ordinary Ruin over it. Never grant queue permission.
                Spell SmnCommitted(string root, string[] variants, bool reserve)
                {
                    if (!reserve) return To(root, variants);
                    if (!XaiverOrdinaryGcdQueue.Active || !rows.TryGetValue(root, out var baseRow)) return default;
                    var adjusted = m->GetAdjustedActionId(baseRow);
                    var name = variants.FirstOrDefault(n => RowMatches(n, adjusted));
                    if (name is null || !Plugin.AllowsSkill(baseRow, adjusted) ||
                        !XaiverOffensiveAoeGuard.CandidateAllowed(adjusted) ||
                        !XaiverCasterLivePolicy.CanBeginCast(ActionManager.GetAdjustedCastTime(
                            ActionType.Action, adjusted, applyProcs: true), stationary)) return default;
                    var aim = XaiverOffensiveAoeGuard.ResolveTarget(adjusted, enemy);
                    if (aim == 0 || aim == 0xE000_0000 || aim == actor.GameObjectId ||
                        Plugin.ObjectTable.SearchById(aim) is not IBattleNpc { Address: not 0, CurrentHp: > 0 } victim ||
                        !XaiverPveTarget.CanDamage(victim) || !XaiverNativeHostileRange.Allows(adjusted, aim) ||
                        !XaiverOffensiveAoeGuard.SubmissionAllowed(adjusted, aim) ||
                        m->GetActionStatus(ActionType.Action, adjusted, aim, false) != 0 ||
                        m->GetAdjustedActionId(baseRow) != adjusted) return default;
                    return new(adjusted, aim, name);
                }
                Spell DemiSpell(string learned, string original, string[] variants, bool reserve = false)
                {
                    if (IsAdjusted(learned, variants)) return SmnCommitted(learned, variants, reserve);
                    return learned != original && IsAdjusted(original, variants)
                        ? SmnCommitted(original, variants, reserve) : default;
                }
                var searingRecast = actor.Level >= 66 ? EnabledRecast("Searing Light") : null;
                if (searingRecast != 0) searingReadySince = 0;
                else if (searingReadySince == 0) searingReadySince = now;
                var garudaFavor = OwnTime(2725);
                bool UntimedFavor(uint status, string nativeForm) => actor.Level >= 86 &&
                    IsAdjusted("Astral Flow", nativeForm) &&
                    actor.StatusList.Count(s => s.StatusId == status && s.SourceId == actor.EntityId) == 1 &&
                    actor.StatusList.Any(s => s.StatusId == status &&
                        XaiverCasterLivePolicy.IsOwnUntimedSummonerFavor(status, s.SourceId, actor.EntityId, s.RemainingTime));
                var garudaUntimed = garudaFavor == 0 && UntimedFavor(2725, "Slipstream");
                var pendingSlipstream = summoner.AttunementCount == 0 &&
                    IsAdjusted("Astral Flow", "Slipstream") && rows.TryGetValue("Astral Flow", out var astralRoot) &&
                    rows.TryGetValue("Slipstream", out var slipstreamRow) && Plugin.AllowsSkill(astralRoot, slipstreamRow) &&
                    (!garudaUntimed || XaiverNativeHostileRange.Allows(slipstreamRow, enemy) &&
                        m->GetActionStatus(ActionType.Action, slipstreamRow, enemy, false) == 0) &&
                    XaiverCasterLivePolicy.CanCompleteSummonerSlipstream(garudaFavor,
                        ActionManager.GetAdjustedCastTime(ActionType.Action, slipstreamRow), garudaUntimed);
                if (!pendingSlipstream) garudaHoldStartedAt = 0;
                else if (garudaHoldStartedAt == 0) garudaHoldStartedAt = now;
                var waitForSlipstream = pendingSlipstream && !SmnOption(XaiverSummonerQuickOption.FastPrimals) &&
                    XaiverCasterLivePolicy.ShouldHoldSummonForSlipstream(garudaFavor, now - garudaHoldStartedAt, garudaUntimed);
                var hasPet = Plugin.BuddyList.PetBuddy is not null;
                string[] rubySingle = ["Ruby Ruin", "Ruby Ruin II", "Ruby Ruin III", "Ruby Rite"];
                string[] rubyArea = ["Ruby Outburst", "Ruby Disaster", "Ruby Catastrophe"];
                string[] gemArea = ["Ruby Outburst","Ruby Disaster","Ruby Catastrophe","Topaz Outburst",
                    "Topaz Disaster","Topaz Catastrophe","Emerald Outburst","Emerald Disaster","Emerald Catastrophe"];
                string[] gemSingle = ["Ruby Ruin","Ruby Ruin II","Ruby Ruin III","Ruby Rite","Topaz Ruin","Topaz Ruin II",
                    "Topaz Ruin III","Topaz Rite","Emerald Ruin","Emerald Ruin II","Emerald Ruin III","Emerald Rite"];
                Spell RubySpell(bool reserve = false) => Mode(IsAdjusted("Precious Brilliance", rubyArea)
                        ? SmnCommitted("Precious Brilliance", rubyArea, reserve) : default,
                    IsAdjusted("Gemshine", rubySingle) ? SmnCommitted("Gemshine", rubySingle, reserve) : default);
                Spell AttunedGem(bool reserve = false) => Mode(SmnCommitted("Precious Brilliance", gemArea, reserve),
                    SmnCommitted("Gemshine", gemSingle, reserve));
                Spell ExactAstral(string name)
                {
                    var spell = To("Astral Flow", name);
                    return spell.Name == name ? spell : default;
                }
                int PendingCastTime(string root, string[] forms)
                {
                    if (!rows.TryGetValue(root, out var row)) return 0;
                    var adjusted = m->GetAdjustedActionId(row);
                    return forms.Any(name => RowMatches(name, adjusted)) && Plugin.AllowsSkill(row, adjusted) &&
                        m->GetActionStatus(ActionType.Action, adjusted, enemy, false) == 0
                        ? ActionManager.GetAdjustedCastTime(ActionType.Action, adjusted) : 0;
                }
                var petAbsent = !SmnOption(XaiverSummonerQuickOption.NoCarbuncle) && actor.Level >= 2 &&
                    XaiverCasterLivePolicy.SummonerNeedsCarbuncle(hasPet, summoner.SummonTimerRemaining,
                    summoner.AttunementTimerRemaining, summoner.AttunementCount, demiMorph);
                if (!petAbsent) petAbsentSince = 0;
                else if (petAbsentSince == 0) petAbsentSince = now;
                if (gcd)
                {
                    if (petAbsent && XaiverCasterLivePolicy.CanRecoverCarbuncle(now - petAbsentSince,
                        lastCarbuncleAt == 0 ? long.MaxValue : now - lastCarbuncleAt))
                        choice = SmnSelf("Summon Carbuncle");
                    // Native strike follow-through has no displacement and remains usable after a manual Cyclone.
                    if (!choice.Valid && XaiverCasterLivePolicy.CanCompleteSummonerCrimsonStrike(targetDistance, Own(4403)))
                    {
                        choice = First(ExactAstral("Crimson Strike"), To("Crimson Strike"));
                        if (!choice.Valid && XaiverOrdinaryGcdQueue.Active &&
                            (SmnCommitted("Astral Flow", ["Crimson Strike"], reserve: true).Valid ||
                             SmnCommitted("Crimson Strike", ["Crimson Strike"], reserve: true).Valid))
                            return;
                    }
                    // Rescue only one immediately usable expiring gem before a new Demi can replace it.
                    if (!choice.Valid && !demiCurrentlyActive && summoner.SummonTimerRemaining == 0 &&
                        summoner.AttunementCount == 1 && summoner.AttunementTimerRemaining is > 0 and <= 2500)
                    {
                        var lastGem = AttunedGem();
                        if (lastGem.Valid && XaiverCasterLivePolicy.CanRescueSummonerGem(
                            summoner.AttunementCount, summoner.AttunementTimerRemaining,
                            ActionManager.GetAdjustedCastTime(ActionType.Action, lastGem.Row, applyProcs: true)))
                            choice = lastGem;
                        if (!choice.Valid && XaiverOrdinaryGcdQueue.Active)
                        {
                            var pending = AttunedGem(reserve: true);
                            if (pending.Valid && XaiverCasterLivePolicy.CanRescueSummonerGem(
                                summoner.AttunementCount, summoner.AttunementTimerRemaining,
                                ActionManager.GetAdjustedCastTime(ActionType.Action, pending.Row, applyProcs: true)))
                                return;
                        }
                    }
                    var trance = XaiverCasterLivePolicy.SummonerTranceRoot(actor.Level);
                    if (!choice.Valid && (!SmnOption(XaiverSummonerQuickOption.NoDemi)||
                        XaiverSixtySecondBurst.LegacyRows(27,"NoDemi").Any(id=>Plugin.StandaloneSixtyMember(27,id,actor.Level))) && trance is not null &&
                        XaiverCasterLivePolicy.CanStartSummonerTrance(hasPet, summoner.SummonTimerRemaining, demiCurrentlyActive))
                    {
                        // The learned root is required above the trait breakpoint. The old
                        // action remains a fallback only if the client actually morphs it.
                        if (actor.Level >= 70)
                        {
                            string[] demis = ["Summon Bahamut", "Summon Solar Bahamut", "Summon Phoenix"];
                            choice = To(trance, demis);
                            if (!choice.Valid && IsAdjusted("Aethercharge", demis))
                                choice = To("Aethercharge", demis);
                            // Later native Demi summons are exact classless GCD morphs.
                            // Their existing cooldown/pet/option gate above still owns entry.
                            if (!choice.Valid && XaiverOrdinaryGcdQueue.Active &&
                                (SmnCommitted(trance, ["Summon Phoenix", "Summon Solar Bahamut"], reserve: true).Valid ||
                                 SmnCommitted("Aethercharge", ["Summon Phoenix", "Summon Solar Bahamut"], reserve: true).Valid))
                                return;
                        }
                        else
                        {
                            choice = SmnSelf(trance);
                            if (!choice.Valid && !downtime && actor.Level is >= 58 and < 60 &&
                                trance == "Dreadwyrm Trance" && SummonerQuestFallback(m, actor.Level,
                                    actor.GameObjectId, "Dreadwyrm Trance", 3581, 67640, "Aethercharge", 25800, 58))
                            {
                                choice = SmnSelf("Aethercharge");
                                smnQuestTranceFallback = choice.Row == 25800;
                            }
                            if (!choice.Valid && trance != "Aethercharge" && IsAdjusted("Aethercharge", trance))
                                choice = Ready(m, actor.GameObjectId, "Aethercharge", stationary, [trance]);
                        }
                    }
                    var slipstream = garudaFavor > 0 || garudaUntimed ? To("Astral Flow", "Slipstream") : default;
                    if (!choice.Valid && XaiverCasterLivePolicy.IsExactForm(slipstream.Name, "Slipstream") &&
                        (!garudaUntimed || XaiverNativeHostileRange.Allows(slipstream.Row, slipstream.Target)) &&
                        XaiverCasterLivePolicy.CanCompleteSummonerSlipstream(garudaFavor,
                            ActionManager.GetAdjustedCastTime(ActionType.Action, slipstream.Row), garudaUntimed))
                        choice = slipstream;
                    if (!choice.Valid && XaiverOrdinaryGcdQueue.Active && (garudaFavor > 0 || garudaUntimed))
                    {
                        var pending = SmnCommitted("Astral Flow", ["Slipstream"], reserve: true);
                        if (pending.Valid && XaiverCasterLivePolicy.CanCompleteSummonerSlipstream(garudaFavor,
                            ActionManager.GetAdjustedCastTime(ActionType.Action, pending.Row), garudaUntimed))
                            return;
                    }
                    if (!choice.Valid && demiCurrentlyActive)
                    {
                        // Phoenix and Solar Bahamut have a wider splash than the Outburst family.
                        var group = this.area && multi is not null ? DemiSpell(multi,"Outburst",demiArea) : default;
                        choice = group.Valid && XaiverOffensiveAoeGuard.CandidateAllowed(group.Row)
                            ? group : DemiSpell(single,"Ruin",demiSingle);
                        if (!choice.Valid && XaiverOrdinaryGcdQueue.Active && summoner.SummonTimerRemaining > 0)
                        {
                            var pendingGroup = this.area && multi is not null ? DemiSpell(multi,"Outburst",demiArea,reserve: true) : default;
                            if (pendingGroup.Valid || DemiSpell(single,"Ruin",demiSingle,reserve: true).Valid)
                                return;
                        }
                    }
                    var independentRefill=Plugin.StandaloneSixtyMember(27,16508,actor.Level)||Plugin.StandaloneSixtyMember(27,16510,actor.Level);
                    var refillAvailable = (!SmnOption(XaiverSummonerQuickOption.NoAetherflow)||independentRefill) && !summoner.HasAetherflowStacks &&
                        (EnabledRecast(area ? "Energy Siphon" : "Energy Drain") == 0 ||
                            area && EnabledRecast("Energy Drain") == 0);
                    var prioritiseRuby = summoner.AttunementCount > 0 &&
                        (SmnOption(XaiverSummonerQuickOption.PreferIfritCast) ||
                         Own(167) && SmnOption(XaiverSummonerQuickOption.SwiftIfrit));
                    if (!choice.Valid && prioritiseRuby)
                    {
                        choice = RubySpell();
                        if (!choice.Valid && summoner.AttunementTimerRemaining > 0 && RubySpell(reserve: true).Valid)
                            return;
                    }
                    if (!choice.Valid && XaiverSummonerQuickPolicy.MayStartCrimsonCyclone(smnOptions, targetDistance, Own(2724) || UntimedFavor(2724, "Crimson Cyclone")))
                    {
                        var cyclone = ExactAstral("Crimson Cyclone");
                        if (cyclone.Valid && (Own(2724) || XaiverNativeHostileRange.Allows(cyclone.Row, cyclone.Target)))
                            choice = cyclone;
                    }
                    if (!choice.Valid && XaiverCasterLivePolicy.ShouldProtectSummonerFurtherRuin(
                        Math.Max(OwnTime(2701), OwnTime(1212)), refillAvailable))
                        choice = To("Ruin IV");
                    if (!choice.Valid && summoner.AttunementCount > 0)
                    {
                        choice = AttunedGem();
                        if (!choice.Valid && summoner.AttunementTimerRemaining > 0 && AttunedGem(reserve: true).Valid)
                            return;
                    }
                    if (!choice.Valid && !SmnOption(XaiverSummonerQuickOption.NoPrimals) &&
                        summoner.SummonTimerRemaining == 0 && summoner.AttunementCount == 0)
                    {
                        var titan = actor.Level >= 90 ? "Summon Titan II" : actor.Level >= 35 ? "Summon Titan" : "Summon Topaz";
                        var garuda = actor.Level >= 90 ? "Summon Garuda II" : actor.Level >= 45 ? "Summon Garuda" : "Summon Emerald";
                        var ifrit = actor.Level >= 90 ? "Summon Ifrit II" : actor.Level >= 30 ? "Summon Ifrit" : "Summon Ruby";
                        var earth = !waitForSlipstream && summoner.IsTitanReady ? First(To(titan),
                            IsAdjusted("Summon Topaz", titan) ? To("Summon Topaz", titan) : default) : default;
                        var wind = !waitForSlipstream && summoner.IsGarudaReady ? First(To(garuda),
                            IsAdjusted("Summon Emerald", garuda) ? To("Summon Emerald", garuda) : default) : default;
                        var fire = !waitForSlipstream && summoner.IsIfritReady ? First(To(ifrit),
                            IsAdjusted("Summon Ruby", ifrit) ? To("Summon Ruby", ifrit) : default) : default;
                        choice = XaiverSummonerQuickPolicy.PreferredPrimal(smnOptions) switch
                        {
                            XaiverSummonerPrimal.Ifrit => First(fire, earth, wind),
                            XaiverSummonerPrimal.Garuda => First(wind, earth, fire),
                            _ => First(earth, wind, fire),
                        };
                    }
                    if (!choice.Valid)
                        choice = First(To("Ruin IV"), Mode(multi is not null ? To(multi) : default, To(single)));
                    if (!choice.Valid)
                        Status = !stationary ? "召喚士：移動中，等待可用瞬發技能。" :
                            petAbsent ? "召喚士：找不到寶石獸，等待召喚或可用攻擊技能。" :
                            "召喚士：沒有可用法術，請檢查技能開關、魔力與目標。";
                }
                else
                {
                    var astral = To("Astral Flow","Deathflare","Sunflare","Mountain Buster");
                    if (astral.Name is not ("Deathflare" or "Sunflare" or "Mountain Buster")) astral = default;
                    var damageDemi = IsAdjusted("Astral Flow","Deathflare","Sunflare");
                    var observedPartyWindow = 0f;
                    foreach (var status in actor.StatusList)
                        observedPartyWindow = XaiverBurstWindow.SelectObservedPartyBuffSeconds(
                            observedPartyWindow, status.StatusId, status.RemainingTime);
                    var readyFor = searingReadySince == 0 ? -1L : now - searingReadySince;
                    var useSearing = XaiverCasterLivePolicy.ShouldUseSummonerSearingLight(
                        searingRecast, readyFor, damageDemi, observedPartyWindow);
                    var energyRecast = area ? EnabledRecast("Energy Siphon") ?? EnabledRecast("Energy Drain")
                        : EnabledRecast("Energy Drain");
                    var pooling = !SmnOption(XaiverSummonerQuickOption.SpendResources) && XaiverCasterLivePolicy.ShouldPoolSummonerAetherflow(
                        energyRecast, searingRecast, readyFor, observedPartyWindow);
                    var spender = actor.Level >= 92 ? First(To("Necrotize"),
                        IsAdjusted("Fester","Necrotize") ? To("Fester","Necrotize") : default) : To("Fester");
                    var flowAction = summoner.HasAetherflowStacks
                        ? SmnOption(XaiverSummonerQuickOption.NoAetherflow)||pooling ? default : Mode(To("Painflare"),spender)
                        : !SmnOption(XaiverSummonerQuickOption.NoAetherflow)||
                            Plugin.StandaloneSixtyMember(27,16508,actor.Level)||Plugin.StandaloneSixtyMember(27,16510,actor.Level)
                            ? Mode(To("Energy Siphon"),To("Energy Drain")) : default;
                    var swiftWind = SmnOption(XaiverSummonerQuickOption.SwiftSlipstream) &&
                        (!garudaUntimed || rows.TryGetValue("Slipstream", out var windRow) &&
                            XaiverNativeHostileRange.Allows(windRow, enemy)) &&
                        XaiverSummonerQuickPolicy.MaySwiftcast(true, Own(167), demiCurrentlyActive,
                            PendingCastTime("Astral Flow", ["Slipstream"]), remaining, garudaFavor, garudaUntimed);
                    var rubyAreaCast = area && SmnOption(XaiverSummonerQuickOption.SwiftIfrit)
                        ? PendingCastTime("Precious Brilliance", rubyArea) : 0;
                    var swiftFire = SmnOption(XaiverSummonerQuickOption.SwiftIfrit) && summoner.AttunementCount > 0 &&
                        XaiverSummonerQuickPolicy.MaySwiftcast(true, Own(167), demiCurrentlyActive,
                            rubyAreaCast > 0 ? rubyAreaCast : PendingCastTime("Gemshine", rubySingle),
                            remaining, summoner.AttunementTimerRemaining / 1000f);
                    var flashSeconds = OwnTime(3873);
                    var flash = flashSeconds > 0 ? To("Searing Flash") : default;
                    // An imminent owned Ruby's Glimmer would expire during another
                    // ability's existing weave lock. Rescue the exact native Flash
                    // before optional Aetherflow, without moving higher priorities,
                    // widening the legal weave or changing normal resource pooling.
                    var expiringFlash = actor.Level >= 96 && flash is { Row: 36991, Name: "Searing Flash" } &&
                        flashSeconds is > 0 and <= XaiverWeaveBudget.DefaultAbilityLockSeconds &&
                        XaiverOffensiveAoeGuard.SubmissionAllowed(flash.Row, flash.Target) &&
                        XaiverNativeHostileRange.Allows(flash.Row, flash.Target)
                        ? flash : default;
                    choice = First(useSearing ? SmnSelf("Searing Light") : default,
                        swiftWind || swiftFire ? SmnSelf("Swiftcast") : default, astral,
                        summoner.SummonTimerRemaining > 0 ? To("Enkindle Bahamut","Enkindle Phoenix","Enkindle Solar Bahamut") : default,
                        expiringFlash, observedPartyWindow > 0 ? flowAction : default,
                        flash, flowAction);
                }
                break;

            case 35:
                var red = Plugin.JobGauges.Get<RDMGauge>();
                var redOptions = Plugin.RedMageQuickOptions;
                var noRedMelee = redOptions.Has(XaiverRedMageQuickOption.NoMelee);
                var previous = m->Combo.Timer > 0 ? m->Combo.Action : 0;
                bool Prev(string key) => RowMatches(key, previous);
                var swordplay = Own(3875);
                // A target-centered spell pack does not establish three targets in the
                // caster-centered Moulinet cone. Keep the spell AoE and melee decisions separate.
                var redMeleeArea = this.area && actor.Level >= 52 && targetDistance <= 8 &&
                    rows.TryGetValue("Moulinet", out var moulinetRoot) &&
                    rows.TryGetValue("Enchanted Moulinet", out var moulinetRow) &&
                    Plugin.AllowsSkill(moulinetRoot, moulinetRow) &&
                    XaiverOffensiveAoeGuard.CandidateAllowed(moulinetRow);
                var joltRank = XaiverCasterLivePolicy.RedJoltRoot(actor.Level);
                var areaRank = XaiverCasterLivePolicy.RedAreaRoot(actor.Level);
                var thunderRank = actor.Level >= 82 ? "Verthunder III" : "Verthunder";
                var aeroRank = actor.Level >= 82 ? "Veraero III" : "Veraero";
                // Swordplay pays the mana cost; the separate Manafication status grants
                // the extended range and can remain while its last free charge is consumed.
                var redLongMelee = Own(1971);
                bool After(string enchanted, string original, int stacks) => Prev(enchanted) ||
                    red.ManaStacks == stacks && Prev(original);
                bool Morphs(string exact, params string?[] roots) =>
                    roots.Any(root => root is not null && IsAdjusted(root, exact));
                Spell Exact(string exact, params string?[] roots)
                {
                    foreach (var root in roots)
                    {
                        if (root is not null && IsAdjusted(root, exact))
                        {
                            var candidate = To(root, exact);
                            if (candidate.Name == exact && XaiverOffensiveAoeGuard.CandidateAllowed(candidate.Row))
                                return candidate;
                        }
                    }
                    var direct = To(exact);
                    return direct.Name == exact && XaiverOffensiveAoeGuard.CandidateAllowed(direct.Row) ? direct : default;
                }
                // These exact transformed RDM rows are not ordinary shared-queue
                // actions. Read the independently legal choice to reserve its priority
                // until native GCD readiness, never to authorize a speculative send.
                Spell PendingRedNative(string root, string exact)
                {
                    if (!XaiverOrdinaryGcdQueue.Active || !rows.TryGetValue(root, out var baseRow)) return default;
                    var adjusted = m->GetAdjustedActionId(baseRow);
                    if (!RowMatches(exact, adjusted) || !Plugin.AllowsSkill(baseRow, adjusted) ||
                        !XaiverOffensiveAoeGuard.CandidateAllowed(adjusted) ||
                        !XaiverCasterLivePolicy.CanBeginCast(ActionManager.GetAdjustedCastTime(
                            ActionType.Action, adjusted, applyProcs: true), stationary)) return default;
                    var aim = XaiverOffensiveAoeGuard.ResolveTarget(adjusted, enemy);
                    if (aim == 0 || aim == Self || aim == actor.GameObjectId ||
                        Plugin.ObjectTable.SearchById(aim) is not IBattleNpc { Address: not 0, CurrentHp: > 0 } victim ||
                        !XaiverPveTarget.CanDamage(victim) || !XaiverNativeHostileRange.Allows(adjusted, aim) ||
                        !XaiverOffensiveAoeGuard.SubmissionAllowed(adjusted, aim) ||
                        m->GetActionStatus(ActionType.Action, adjusted, aim, false) != 0 ||
                        m->GetAdjustedActionId(baseRow) != adjusted) return default;
                    return new(adjusted, aim, exact);
                }
                var joltRoots = new[] { joltRank, "Jolt", areaRank, "Scatter" };
                var afterSecond = actor.Level >= 50 && After("Enchanted Zwerchhau", "Zwerchhau", 2);
                var afterFirst = actor.Level >= 35 && After("Enchanted Riposte", "Riposte", 1);
                var afterMultiSecond = actor.Level >= 52 && Prev("Enchanted Moulinet Deux");
                var afterMultiFirst = actor.Level >= 52 && After("Enchanted Moulinet", "Moulinet", 1);
                var resolutionPending = actor.Level >= 90 && (Prev("Scorch") || Morphs("Resolution", joltRank, "Jolt", areaRank, "Scatter", "Scorch"));
                var scorchPending = actor.Level >= 80 && !resolutionPending &&
                    (Prev("Verflare") || Prev("Verholy") || Morphs("Scorch", joltRoots));
                var comboStage = resolutionPending ? "Resolution" : scorchPending ? "Scorch"
                    : red.ManaStacks == 3 && actor.Level >= 68 ? "ManaFinisher"
                    : afterMultiSecond ? "Enchanted Moulinet Trois" : afterMultiFirst ? "Enchanted Moulinet Deux"
                    : afterSecond ? "Enchanted Redoublement" : afterFirst ? "Enchanted Zwerchhau" : null;
                // Acceleration grants a 20s instant-cast effect separately from the
                // Lv96 Grand Impact 30s proc. Only learned long spells consume it.
                var accelerationSeconds = OwnTime(1238);
                Spell AccelerationConsumer()
                {
                    Spell ExactInstant(Spell candidate) => candidate.Valid &&
                        candidate.Name is ("Scatter" or "Impact" or "Verthunder" or "Verthunder III" or "Veraero" or "Veraero III") &&
                        ActionManager.GetAdjustedCastTime(ActionType.Action, candidate.Row, applyProcs:true) == 0
                        ? candidate : default;
                    var aoeCandidate = area && areaRank is not null
                        ? ExactInstant(RankedEnemy(areaRank, "Scatter")) : default;
                    if (aoeCandidate.Valid) return aoeCandidate;
                    var thunder = ExactInstant(RankedEnemy(thunderRank, "Verthunder"));
                    var aero = ExactInstant(RankedEnemy(aeroRank, "Veraero"));
                    return XaiverCasterLivePolicy.PreferBlackRedDualcast(red.WhiteMana,red.BlackMana,Own(1234),Own(1235))
                        ? First(thunder,aero) : First(aero,thunder);
                }
                bool HasNativeAccelerationConsumer(bool active)
                {
                    bool CanUse(string learned, string original)
                    {
                        foreach(var root in new[]{learned,original})
                        {
                            if(!rows.TryGetValue(root,out var action))continue;
                            var adjusted=m->GetAdjustedActionId(action);
                            if(!(RowMatches(learned,adjusted)||RowMatches(original,adjusted)) ||
                               !Plugin.AllowsSkill(action,adjusted))continue;
                            var aim=XaiverOffensiveAoeGuard.ResolveTarget(adjusted,enemy);
                            var cast=ActionManager.GetAdjustedCastTime(ActionType.Action,adjusted,applyProcs:true);
                            if(XaiverOffensiveAoeGuard.SubmissionAllowed(adjusted,aim) &&
                               !XaiverNativeHostileRange.ConfirmedVeto(adjusted,aim) &&
                               m->GetActionStatus(ActionType.Action,adjusted,aim,false)==0 &&
                               (active?cast==0:cast>0))return true;
                        }
                        return false;
                    }
                    return area && areaRank is not null && CanUse(areaRank,"Scatter") ||
                        CanUse(thunderRank,"Verthunder") || CanUse(aeroRank,"Veraero");
                }
                if (gcd)
                {
                    var blackMana = XaiverCasterLivePolicy.PreferBlackMana(red.WhiteMana, red.BlackMana);
                    if (resolutionPending)
                        choice = Exact("Resolution", joltRank, "Jolt", areaRank, "Scatter", "Scorch");
                    else if (scorchPending)
                        choice = Exact("Scorch", joltRoots);
                    else if (red.ManaStacks == 3 && actor.Level >= 68)
                    {
                        var preferBlackFinisher = XaiverCasterLivePolicy.PreferBlackRedFinisher(
                            red.WhiteMana, red.BlackMana, Own(1234), Own(1235), Own(1239));
                        var verflare = Exact("Verflare", thunderRank, "Verthunder", "Verthunder II");
                        var verholy = actor.Level >= 70 ? Exact("Verholy", aeroRank, "Veraero", "Veraero II") : default;
                        choice = preferBlackFinisher ? First(verflare, verholy) : First(verholy, verflare);
                    }
                    else if (afterMultiSecond || afterMultiFirst)
                        choice = Exact(afterMultiSecond ? "Enchanted Moulinet Trois" : "Enchanted Moulinet Deux", "Moulinet");
                    else if (afterSecond || afterFirst)
                        choice = afterSecond ? Exact("Enchanted Redoublement", "Redoublement")
                            : Exact("Enchanted Zwerchhau", "Zwerchhau");
                    if (comboStage is null || choice.Valid) redBlockedCombo = null;
                    else if (redBlockedCombo != comboStage || redBlockedComboTarget != enemy)
                    {
                        redBlockedCombo = comboStage;
                        redBlockedComboTarget = enemy;
                        redBlockedComboUntil = now + 1500;
                    }
                    var grandSeconds = OwnTime(3877);
                    var grand = actor.Level >= 96 && grandSeconds > 0 ? Exact("Grand Impact", joltRoots) : default;
                    var pendingGrand = default(Spell);
                    if (!grand.Valid && actor.Level >= 96 && grandSeconds > remaining + .12f &&
                        grandSeconds <= 30.5f && XaiverOrdinaryGcdQueue.Active)
                    {
                        foreach (var root in joltRoots)
                        {
                            if (root is null) continue;
                            pendingGrand = PendingRedNative(root, "Grand Impact");
                            if (pendingGrand is { Row: 37006 }) break;
                        }
                        if (pendingGrand.Row != 37006)
                            pendingGrand = PendingRedNative("Grand Impact", "Grand Impact");
                        if (pendingGrand.Row != 37006) pendingGrand = default;
                    }
                    // An established melee/finisher sequence keeps ownership. Before starting
                    // a new one, save a verified Grand Impact that cannot wait another GCD.
                    if (!choice.Valid && comboStage is null && grand.Valid &&
                        XaiverCasterLivePolicy.ShouldRescueRedGrandImpact(grandSeconds,
                            ActionManager.GetAdjustedRecastTime(ActionType.Action, grand.Row) / 1000f))
                        choice = grand;
                    if (!choice.Valid && comboStage is null && pendingGrand.Valid &&
                        XaiverCasterLivePolicy.ShouldRescueRedGrandImpact(grandSeconds,
                            ActionManager.GetAdjustedRecastTime(ActionType.Action, pendingGrand.Row) / 1000f))
                        return;
                    // After all established melee/finisher ownership and expiring Grand Impact,
                    // protect an already-observed Acceleration before opening a *new* melee
                    // sequence that could exhaust it. Never assume a queued GCD consumed a buff.
                    if (!choice.Valid && comboStage is null && accelerationSeconds is > 0 and <= 20.5f)
                    {
                        var accelerationCast=AccelerationConsumer();
                        var reserveToNativeGcd=!accelerationCast.Valid && XaiverOrdinaryGcdQueue.Active &&
                            accelerationSeconds > remaining + .12f && HasNativeAccelerationConsumer(true);
                        var gcdPeriod=ActionManager.GetAdjustedRecastTime(ActionType.Action,gcdReference)/1000f;
                        if(XaiverCasterLivePolicy.ShouldRescueRedAccelerationBeforeCombo(actor.Level,
                            accelerationSeconds,gcdPeriod,false,accelerationCast.Valid||reserveToNativeGcd))
                        {
                            if(reserveToNativeGcd)return;
                            choice=accelerationCast;
                        }
                    }
                    if (!choice.Valid && comboStage is null && !noRedMelee)
                    {
                        if (redMeleeArea && XaiverCasterLivePolicy.CanBeginRedMelee(red.WhiteMana,
                            red.BlackMana, targetDistance, area: true, swordplay: swordplay,
                            level: actor.Level, extendedRange: redLongMelee))
                        {
                            var areaStarter = To("Moulinet", "Enchanted Moulinet");
                            if (areaStarter.Name == "Enchanted Moulinet") choice = areaStarter;
                            else if (PendingRedNative("Moulinet", "Enchanted Moulinet").Valid) return;
                        }
                        if (!choice.Valid && XaiverCasterLivePolicy.CanBeginRedMelee(red.WhiteMana,
                            red.BlackMana, targetDistance, area: false, swordplay: swordplay,
                            level: actor.Level, extendedRange: redLongMelee))
                        {
                            var singleStarter = To("Riposte", "Enchanted Riposte");
                            if (singleStarter.Name == "Enchanted Riposte") choice = singleStarter;
                            else if (PendingRedNative("Riposte", "Enchanted Riposte").Valid) return;
                        }
                    }
                    // Give delayed combo rows a chance to arrive; disabled/out-of-range forms
                    // must not leave PvE rotation permanently unable to cast.
                    if (!choice.Valid && (comboStage is null || now >= redBlockedComboUntil))
                    {
                        var dualcast = Own(1249) || Own(167);
                        var acceleration = Own(1238);
                        Spell Instant(Spell action) => action.Valid &&
                            XaiverCasterLivePolicy.CanSpendRedInstantSetup(dualcast, acceleration,
                                ActionManager.GetAdjustedCastTime(ActionType.Action, action.Row)) ? action : default;
                        if (area && areaRank is not null)
                            choice = Instant(RankedEnemy(areaRank, "Scatter"));
                        if (!choice.Valid && (dualcast || acceleration))
                        {
                            var thunder = Instant(RankedEnemy(thunderRank, "Verthunder"));
                            var aero = Instant(RankedEnemy(aeroRank, "Veraero"));
                            var preferBlackDualcast = XaiverCasterLivePolicy.PreferBlackRedDualcast(
                                red.WhiteMana, red.BlackMana, Own(1234), Own(1235));
                            choice = preferBlackDualcast ? First(thunder, aero) : First(aero, thunder);
                        }
                        if (!choice.Valid) choice = grand;
                        if (!choice.Valid && pendingGrand.Valid && comboStage is null) return;
                        if (!choice.Valid && area)
                            choice = blackMana ? First(To("Verthunder II"), To("Veraero II"))
                                : First(To("Veraero II"), To("Verthunder II"));
                        if (!choice.Valid)
                            choice = First(blackMana ? To("Verfire") : To("Verstone"),
                                blackMana ? To("Verstone") : To("Verfire"), RankedEnemy(joltRank, "Jolt"));
                        // When synced below the short group casts, or when the player
                        // disabled those and Jolt, the learned long AoE remains legal.
                        if (!choice.Valid && area && stationary && areaRank is not null)
                        {
                            var areaFallback = RankedEnemy(areaRank, "Scatter");
                            if (areaFallback.Valid && XaiverOffensiveAoeGuard.SubmissionAllowed(areaFallback.Row, areaFallback.Target))
                                choice = areaFallback;
                        }
                        if (!choice.Valid && comboStage is null &&
                            XaiverCasterLivePolicy.CanUseRedMovementReprise(actor.Level, stationary, movementAge,
                                red.WhiteMana, red.BlackMana))
                        {
                            var reprise = To("Reprise", "Enchanted Reprise");
                            if (reprise is { Row: 16528, Name: "Enchanted Reprise" })
                                choice = reprise;
                        }
                    }
                }
                else
                {
                    var embolden = Around("Embolden");
                    if (!embolden.Valid) emboldenReadySince = 0;
                    else if (emboldenReadySince == 0) emboldenReadySince = now;
                    var insideEmbolden = Own(1239);
                    var prefulgenceTime = OwnTime(3878);
                    var comboInProgress = red.ManaStacks > 0 || afterFirst || afterSecond ||
                        afterMultiFirst || afterMultiSecond || scorchPending || resolutionPending;
                    var paidComboReady = XaiverCasterLivePolicy.CanBeginRedMelee(red.WhiteMana, red.BlackMana,
                        targetDistance, redMeleeArea, level: actor.Level);
                    var swordplayRange = targetDistance <= (redMeleeArea ? 8 : 25);
                    var prepareManafication = !noRedMelee && actor.Level >= 60 &&
                        (XaiverCasterLivePolicy.ShouldPrepareManafication(embolden.Valid, insideEmbolden, comboInProgress,
                            swordplay, prefulgenceTime > 0, paidComboReady, swordplayRange) ||
                         redOptions.Has(XaiverRedMageQuickOption.SpendResources) &&
                         XaiverRedMageQuickPolicy.MaySpendManafication(paidComboReady, comboInProgress,
                            swordplay, prefulgenceTime > 0, swordplayRange));
                    // Resolve the exact preparation once: a disabled, locked, cooling
                    // down, or otherwise unavailable Manafication must not hold Embolden.
                    var manafication = prepareManafication ? Around("Manafication") : default;
                    var holdEmbolden = actor.Level >= 60 &&
                        XaiverCasterLivePolicy.ShouldHoldRedEmbolden(now - emboldenReadySince, comboInProgress,
                            paidComboReady, swordplay && swordplayRange, manafication.Valid);
                    var prefulgence = To("Manafication","Prefulgence");
                    if (prefulgence.Name != "Prefulgence") prefulgence = To("Prefulgence");
                    var instantSetup = XaiverRedMageQuickPolicy.CanSetupInstant(comboInProgress, swordplay,
                        Own(1249) || Own(167) || Own(1238), Own(3877));
                    var accelerationConsumerAvailable = instantSetup && HasNativeAccelerationConsumer(false);
                    var acceleration = accelerationConsumerAvailable && !redOptions.Has(XaiverRedMageQuickOption.NoAcceleration)
                        ? Ready(m, Self, "Acceleration", stationary, [], charged: true) : default;
                    // The charge count may lag native readiness. Only prioritize a
                    // positively verified exact 7518 capped charge; normal native
                    // ready selection below remains available when counts are unknown.
                    var cappedAcceleration = acceleration is {Row:7518,Name:"Acceleration"} &&
                        XaiverCasterLivePolicy.PreferCappedRedAcceleration(actor.Level,
                            (int)m->GetCurrentCharges(acceleration.Row),
                            (int)ActionManager.GetMaxCharges(acceleration.Row,actor.Level),
                            acceleration.Valid,instantSetup,accelerationConsumerAvailable)
                        ? acceleration:default;
                    // This is an optional first legal weave in the live pull, never a countdown sender.
                    var opener = redOptions.Has(XaiverRedMageQuickOption.Opener) && redPullStartedAt >= 0 &&
                        XaiverRedMageQuickPolicy.InOpener(now - redPullStartedAt, redOpenerSetupUsed);
                    var swift = instantSetup && redOptions.Has(XaiverRedMageQuickOption.Swiftcast) &&
                        (opener || !stationary || !acceleration.Valid) ? Around("Swiftcast") : default;
                    var corps = !noRedMelee && redOptions.Has(XaiverRedMageQuickOption.Corps) &&
                        XaiverRedMageQuickPolicy.MayCloseGap(targetDistance, stationary,
                            (target.StatusFlags & StatusFlags.InCombat) != 0,
                            XaiverCasterLivePolicy.CanBeginRedMelee(red.WhiteMana, red.BlackMana, 0, false,
                                swordplay, actor.Level, redLongMelee), redMeleeArea, comboInProgress)
                        ? Ready(m, enemy, "Corps-a-corps", stationary, [], charged: true) : default;
                    var flecheEnabled = !redOptions.Has(XaiverRedMageQuickOption.NoFleche);
                    var openingInstant = opener && prefulgenceTime <= 0 && !Own(3876)
                        ? First(acceleration, swift) : default;
                    choice = First(manafication,
                        !holdEmbolden || noRedMelee ? embolden : default,
                        XaiverCasterLivePolicy.ShouldSpendPrefulgence(prefulgenceTime, insideEmbolden) ? prefulgence : default,
                        Own(3876) ? To("Vice of Thorns") : default, openingInstant, cappedAcceleration, corps, swift, acceleration,
                        flecheEnabled ? To("Fleche") : default, flecheEnabled ? To("Contre Sixte") : default);
                    if (!choice.Valid && !downtime && !redEngagementBackoff.IsBlocked(XaiverRedMageEngagementPolicy.Row, enemy, now) &&
                        XaiverRedMageEngagement.CanUse(m, actor, enemy, weave, gcdReference, weavesUsed, localGcdRecastMilliseconds))
                        choice = Ready(m, enemy, "Engagement", stationary, [], charged: true);
                }
                break;

            case 42:
                var painter = Plugin.JobGauges.Get<PCTGauge>();
                var picto = Plugin.PictomancerQuickOptions;
                var pictoSwiftActive = Own(167);
                if (pictoSwiftActive) pictoSwiftcastPendingUntil = 0;
                var pictoOpener = picto.Has(XaiverPictomancerQuickOption.Opener) &&
                    XaiverPictomancerQuickPolicy.PrepareOpener(now, pictoPullStartedAt);
                var spendAll = picto.Has(XaiverPictomancerQuickOption.SpendResources);
                var spendPaint = spendAll || picto.Has(XaiverPictomancerQuickOption.SpendPaint);
                Spell Motif(bool drawn, string museRoot, string? specificMuse, string motif, params string[] variants)
                {
                    if (drawn) return default;
                    var draw = Around(motif, variants);
                    if (!draw.Valid) return default;
                    var muse = specificMuse ?? (draw.Name switch
                    {
                        "Creature Motif" or "Pom Motif" => "Pom Muse",
                        "Wing Motif" => "Winged Muse",
                        "Claw Motif" => "Clawed Muse",
                        "Maw Motif" => "Fanged Muse",
                        _ => null,
                    });
                    if (muse is null) return default;
                    var secondsToMuse = TimeToNextMuseCharge(m, actor.Level, museRoot, muse);
                    var castMilliseconds = ActionManager.GetAdjustedCastTime(ActionType.Action, draw.Row);
                    return XaiverCasterLivePolicy.CanDrawPictoMotif(stationary, Own(3685), Own(3688), castMilliseconds) &&
                        (downtime || XaiverCasterLivePolicy.ShouldDrawMotifForMuse(castMilliseconds, secondsToMuse)) ? draw : default;
                }
                Spell Landscape() => Motif(painter.LandscapeMotifDrawn, "Scenic Muse", "Starry Muse",
                    "Landscape Motif", "Starry Sky Motif");
                Spell Creature() => Motif(painter.CreatureMotifDrawn, "Living Muse", null,
                    "Creature Motif", "Pom Motif", "Wing Motif", "Claw Motif", "Maw Motif");
                Spell Weapon() => Motif(painter.WeaponMotifDrawn, "Steel Muse", "Striking Muse",
                    "Weapon Motif", "Hammer Motif");
                if (downtime)
                {
                    if (!gcd || !picto.Has(XaiverPictomancerQuickOption.PaintDuringDowntime)) return;
                    choice = First(Landscape(), Creature(), Weapon());
                    break;
                }

                if (gcd)
                {
                    var rainbow = Own(3679) ? To("Rainbow Drip") : default;
                    if (rainbow.Valid && ActionManager.GetAdjustedCastTime(ActionType.Action, rainbow.Row) != 0)
                        rainbow = default;
                    var inks = Mode(First(To("Blizzard II in Cyan","Stone II in Yellow","Thunder II in Magenta"),
                            To("Fire II in Red","Aero II in Green","Water II in Blue")),
                        First(To("Blizzard in Cyan","Stone in Yellow","Thunder in Magenta"),To("Fire in Red","Aero in Green","Water in Blue")));
                    var lateHyperphantasia = inks.Valid && XaiverCasterLivePolicy.ShouldProtectPictoHyperphantasia(
                        Math.Min(OwnTime(3685), OwnTime(3688)), Own(3689), OwnTime(3680),
                        ActionManager.GetAdjustedCastTime(ActionType.Action, inks.Row));
                    var hammer = To("Hammer Stamp","Hammer Brush","Polishing Hammer");
                    var hammerFirst = XaiverPictomancerQuickPolicy.PreferHammerNow(
                        picto.Has(XaiverPictomancerQuickOption.QuickHammer), rainbow.Valid, OwnTime(3679),
                        ActionManager.GetAdjustedRecastTime(ActionType.Action, gcdReference) / 1000f);
                    var paint = (spendPaint && painter.Paint > 0 || painter.Paint >= 5 || !stationary)
                        ? First(To("Comet in Black"), To("Holy in White")) : To("Comet in Black");
                    var swiftLandscape = picto.Has(XaiverPictomancerQuickOption.SwiftLandscape) && pictoSwiftActive
                        ? Landscape() : default;
                    if (swiftLandscape.Valid && ActionManager.GetAdjustedCastTime(ActionType.Action, swiftLandscape.Row) != 0)
                        swiftLandscape = default;
                    var preferPicture = pictoOpener || picto.Has(XaiverPictomancerQuickOption.ImmediateLandscape |
                        XaiverPictomancerQuickOption.ImmediateCreature | XaiverPictomancerQuickOption.ImmediateWeapon);
                    var starPrism = To("Star Prism");
                    choice = First(starPrism, !hammerFirst ? rainbow : default,
                        lateHyperphantasia ? inks : default, hammerFirst ? hammer : default, rainbow,
                        swiftLandscape, preferPicture && hammer.Valid && OwnTime(3680) is > 0 and <= 5 ? hammer : default,
                        preferPicture && painter.Paint >= 5 ? paint : default);
                    // Only when the original priority selected Rainbow outside its burst
                    // setup, make one paint slot without sacrificing any other priority.
                    if (choice.Row == 34688 && !pictoOpener && !hammer.Valid && !Own(3685) && !Own(3688) &&
                        paint.Valid && paint.Target == choice.Target &&
                        XaiverCasterLivePolicy.MaySpendPaintBeforeRainbow(actor.Level, painter.Paint, OwnTime(3679),
                            paint.Row, ActionManager.GetAdjustedRecastTime(ActionType.Action, paint.Row)) &&
                        ActionManager.GetAdjustedCastTime(ActionType.Action, paint.Row, applyProcs: true) == 0 &&
                        m->GetAdjustedActionId(paint.Row) == paint.Row &&
                        m->GetActionStatus(ActionType.Action, paint.Row, paint.Target, false) == 0 &&
                        m->GetAdjustedActionId(paint.Row) == paint.Row)
                        choice = paint;
                    // While moving, spend ready instant damage before ordinary motif upkeep.
                    // An explicitly Swiftcast-prepared Landscape above still keeps its priority.
                    // The eight native colour continuations are classless rows,
                    // not ordinary queue permissions. If the original late
                    // Hyperphantasia priority will select one at the true GCD,
                    // wait instead of queueing a lower-priority Hammer. This is
                    // read-only and preserves Star Prism/Rainbow and all normal
                    // resource, movement, QuickHammer and native legality gates.
                    if (actor.Level >= 82 && XaiverOrdinaryGcdQueue.Active && !inks.Valid &&
                        !starPrism.Valid && (hammerFirst || !rainbow.Valid) && Own(3689))
                    {
                        Spell PendingInk(string root, string first, string second, uint firstRow, uint secondRow)
                        {
                            if (!rows.TryGetValue(root, out var baseRow)) return default;
                            var adjusted = m->GetAdjustedActionId(baseRow);
                            var name = adjusted == firstRow && RowMatches(first, adjusted) ? first :
                                adjusted == secondRow && RowMatches(second, adjusted) ? second : null;
                            if (name is null || !Plugin.AllowsSkill(baseRow, adjusted) ||
                                !XaiverOffensiveAoeGuard.CandidateAllowed(adjusted)) return default;
                            var aim = XaiverOffensiveAoeGuard.ResolveTarget(adjusted, enemy);
                            var cast = ActionManager.GetAdjustedCastTime(ActionType.Action, adjusted, applyProcs: true);
                            if (!XaiverCasterLivePolicy.CanBeginCast(cast, stationary) ||
                                aim == 0 || aim == Self || aim == actor.GameObjectId ||
                                Plugin.ObjectTable.SearchById(aim) is not IBattleNpc { Address: not 0, CurrentHp: > 0 } victim ||
                                !XaiverPveTarget.CanDamage(victim) || !XaiverOffensiveAoeGuard.SubmissionAllowed(adjusted, aim) ||
                                !XaiverNativeHostileRange.Allows(adjusted, aim) ||
                                m->GetActionStatus(ActionType.Action, adjusted, aim, false) != 0 ||
                                m->GetAdjustedActionId(baseRow) != adjusted) return default;
                            var window = Math.Min(OwnTime(3685), OwnTime(3688)) - remaining;
                            var hammerTime = Math.Max(0, OwnTime(3680) - remaining);
                            return XaiverCasterLivePolicy.ShouldProtectPictoHyperphantasia(window,
                                true, hammerTime, cast) ? new(adjusted, aim, name) : default;
                        }
                        var pendingInk = Mode(First(
                            PendingInk("Blizzard II in Cyan","Stone II in Yellow","Thunder II in Magenta",34660,34661),
                            PendingInk("Fire II in Red","Aero II in Green","Water II in Blue",34657,34658)),
                            First(PendingInk("Blizzard in Cyan","Stone in Yellow","Thunder in Magenta",34654,34655),
                                PendingInk("Fire in Red","Aero in Green","Water in Blue",34651,34652)));
                        if (pendingInk.Valid) return; // Re-evaluate only at the native handoff.
                    }
                    if (!choice.Valid && !stationary)
                        choice = First(hammer, paint, inks);
                    if (!choice.Valid && preferPicture && !Own(3685) && !Own(3688))
                        choice = First(
                            pictoOpener || picto.Has(XaiverPictomancerQuickOption.ImmediateLandscape) ? Landscape() : default,
                            picto.Has(XaiverPictomancerQuickOption.ImmediateCreature) ? Creature() : default,
                            picto.Has(XaiverPictomancerQuickOption.ImmediateWeapon) ? Weapon() : default);
                    if (!choice.Valid)
                        choice = First(spendPaint && !Own(3688) ? paint : default, hammer, paint);
                    if (!choice.Valid) choice = First(Weapon(), Landscape(), Creature());
                    if (!choice.Valid) choice = inks;

                    // A classless Hammer continuation cannot enter the ordinary GCD queue.
                    // With QuickHammer explicitly enabled, do not queue an ordinary ink
                    // starter over an exact still-live hammer that would expire as a result.
                    if (XaiverOrdinaryGcdQueue.Active && hammerFirst && !hammer.Valid &&
                        !rainbow.Valid && !lateHyperphantasia && !pictoOpener && !Own(3685) && !Own(3688) &&
                        choice.Row is 34650 or 34656 && rows.TryGetValue("Hammer Stamp", out var hammerRoot) &&
                        hammerRoot == 34678 && XaiverOrdinaryGcdQueue.Ready(m, choice.Row, choice.Target))
                    {
                        var pendingHammer = m->GetAdjustedActionId(hammerRoot);
                        var hammerAim = XaiverOffensiveAoeGuard.ResolveTarget(pendingHammer, enemy);
                        if (XaiverCasterLivePolicy.ReservePictoHammerDeadline(actor.Level, pendingHammer,
                                OwnTime(3680), remaining, ActionManager.GetAdjustedRecastTime(ActionType.Action, choice.Row)) &&
                            hammerAim == choice.Target && Plugin.AllowsSkill(hammerRoot, pendingHammer) &&
                            XaiverOffensiveAoeGuard.CandidateAllowed(pendingHammer) &&
                            XaiverOffensiveAoeGuard.SubmissionAllowed(pendingHammer, hammerAim) &&
                            XaiverNativeHostileRange.Allows(pendingHammer, hammerAim) &&
                            ActionManager.GetAdjustedCastTime(ActionType.Action, pendingHammer, applyProcs: true) == 0 &&
                            m->GetActionStatus(ActionType.Action, pendingHammer, hammerAim, false) == 0 &&
                            m->GetAdjustedActionId(hammerRoot) == pendingHammer)
                            return; // Re-evaluate at the genuine GCD, never force or send the reserved row early.
                    }
                }
                else
                {
                    var starry = painter.LandscapeMotifDrawn && !Own(3685) ? Around("Scenic Muse", "Starry Muse") : default;
                    if (!XaiverCasterLivePolicy.IsExactForm(starry.Name, "Starry Muse")) starry = default;
                    var striking = painter.WeaponMotifDrawn && !Own(3680)
                        ? Ready(m, Self, "Steel Muse", stationary, ["Striking Muse"], charged: true) : default;
                    if (!XaiverCasterLivePolicy.IsExactForm(striking.Name, "Striking Muse")) striking = default;
                    var creature = painter.CreatureMotifDrawn ? Ready(m, enemy, "Living Muse", stationary,
                        ["Pom Muse", "Winged Muse", "Clawed Muse", "Fanged Muse"], charged: true) : default;
                    if (!XaiverCasterLivePolicy.IsPictoCreatureMuseForm(creature.Name)) creature = default;
                    if (striking.Valid && painter.LandscapeMotifDrawn && !Own(3685) &&
                        rows.TryGetValue("Scenic Muse", out var scenicRoot) && rows.TryGetValue("Starry Muse", out var starryRow) &&
                        Plugin.AllowsSkill(scenicRoot, starryRow))
                    {
                        var charges = (int)m->GetCurrentCharges(striking.Row);
                        var maximum = (int)ActionManager.GetMaxCharges(striking.Row, actor.Level);
                        var nextCharge = XaiverCasterLivePolicy.ReadNextMuseCharge(maximum,
                            m->GetRecastTime(ActionType.Action, striking.Row), m->GetRecastTimeElapsed(ActionType.Action, striking.Row),
                            charges);
                        if (!spendAll && XaiverCasterLivePolicy.ShouldHoldStrikingForStarry(EnabledRecast("Starry Muse"),
                            charges, maximum, nextCharge))
                            striking = default;
                    }
                    var swift = default(Spell);
                    if (now >= pictoSwiftcastPendingUntil && rows.TryGetValue("Landscape Motif", out var skyRoot) &&
                        rows.TryGetValue("Starry Sky Motif", out var skyRow) && m->GetAdjustedActionId(skyRoot) == skyRow &&
                        Plugin.AllowsSkill(skyRoot, skyRow) &&
                        XaiverPictomancerQuickPolicy.MaySwiftcastLandscape(
                            picto.Has(XaiverPictomancerQuickOption.SwiftLandscape), painter.LandscapeMotifDrawn,
                            pictoSwiftActive, Own(3685), Own(3688),
                            TimeToNextMuseCharge(m, actor.Level, "Scenic Muse", "Starry Muse"), remaining))
                        swift = Around("Swiftcast");
                    var subtractive = !picto.Has(XaiverPictomancerQuickOption.NoSubtractive) &&
                        XaiverCasterLivePolicy.CanSpendSubtractivePalette(painter.PalleteGauge, Own(3690), Own(3674), Own(3691))
                        ? Around("Subtractive Palette") : default;
                    var prioritySubtractive = XaiverPictomancerQuickPolicy.PrioritizeSubtractive(
                        picto, painter.PalleteGauge, Own(3690), Own(3674), Own(3691)) ? subtractive : default;
                    var portrait = First(painter.MooglePortraitReady ? To("Mog of the Ages") : default,
                        painter.MadeenPortraitReady ? To("Retribution of the Madeen") : default);
                    var protectPortrait = XaiverCasterLivePolicy.ShouldPrioritizePictoPortrait(portrait.Valid, creature.Name)
                        ? portrait : default;
                    choice = First(starry, swift, prioritySubtractive, striking, protectPortrait, creature, portrait, subtractive);
                }
                break;
        }

        if (!downtime && XaiverMpRecovery.MayUseLucid(job, actor.Level, actor.CurrentMp,
                Plugin.Condition[ConditionFlag.InCombat],
                Own(XaiverMpRecovery.LucidStatus), job == 25 && Plugin.JobGauges.Get<BLMGauge>().InAstralFire,
                gcd, weave, protectPlannedAction: gcd && choice.Valid))
        {
            var lucid = Ready(m, actor.GameObjectId, XaiverMpRecovery.LucidName, stationary, []);
            if (lucid.Valid) choice = lucid;
        }

        if (!downtime && weave && !shortGcd && choice.Row != XaiverMpRecovery.LucidRow &&
            XaiverPartyMitigationWeave.TryUse(m, actor, weave, now))
        {
            weavesUsed++;
            nextAttempt = now + XaiverWeaveBudget.RetryMilliseconds;
            return;
        }

        // If the actual priority decision selected the native-ready burst starter, use the
        // earlier legal potion slot. A confirmed active effect alone cannot prove
        // complete coverage. Never replace required Lucid recovery or an unavailable/held starter.
        if (medicineEffect is { } med &&
            !downtime && !Plugin.IsTraining && Plugin.Condition[ConditionFlag.InCombat] &&
            choice.Row != XaiverMpRecovery.LucidRow &&
            Plugin.GetBurstMedicineConfiguration() is { } medicineConfig &&
            XaiverMachinistMedicine.IsAutomaticEnabled(job, medicineConfig) && weave &&
            XaiverMachinistLivePolicy.MayUseBurstMedicine(weavesUsed != 0, shortGcd, remaining, true, false))
        {
            var exactStarter = choice.Valid && choice.Row == med.Action &&
                choice.Name is "Searing Light" or "Embolden" or "Starry Muse" or "Amplifier";
            var safeTimed = !lowBlackStarved && (job!=25 || Plugin.JobGauges.Get<BLMGauge>().InAstralFire) &&
                choice.Name is not ("Manafont" or "Transpose" or "Swiftcast" or "Triplecast" or "Lucid Dreaming" or "Manafication");
            var prepare = XaiverMachinistMedicine.TimedDue(job,medicineConfig,medicineWindow,now,safeTimed) ||
                XaiverMachinistMedicine.CooldownDue(m,job,medicineConfig,medicineWindow,now,safeTimed) ||
                XaiverMachinistMedicine.BurstMode(job,medicineConfig,medicineWindow) && blackMedicineContext && actor.Level>=med.MinimumLevel &&
                Plugin.AllowsSkill(med.Action) &&
                medicineWindow.MayPrepareSelectedWindow(now, medicineConfig.MedicineStartFor(job), exactStarter, true);
            if (prepare && TryObservedMedicine(m, actor.GameObjectId, now))
            {
                XaiverMachinistMedicine.AcceptedWindow(job,medicineConfig,medicineWindow);
                weavesUsed++;
                return;
            }
        }

        if (lowBlackStarved && choice.Row is XaiverBlackMageLowAoeRecovery.Transpose or XaiverBlackMageLowAoeRecovery.Manafont &&
            (!XaiverBlackMageLowAoeRecovery.Starved(actor.Level,area,Plugin.Condition[ConditionFlag.InCombat],downtime,
                Plugin.JobGauges.Get<BLMGauge>().InAstralFire,Plugin.JobGauges.Get<BLMGauge>().InUmbralIce,(int)actor.CurrentMp) ||
             !target.IsTargetable || target.CurrentHp==0 || !XaiverPveTarget.CanDamage(target) ||
             !XaiverBlackMageLowAoeRecovery.NativeReady(m,choice.Row,actor.Level,choice.Target,
                CanUseQuestAbility(choice.Name) && Plugin.AllowsSkill(choice.Row)) ||
             XaiverOrdinaryGcdQueue.Active || !weave &&
                (!blackIdleRecovery || m->IsRecastTimerActive(ActionType.Action,gcdReference))))return;
        var lowBlackCastMs=lowBlackStarved && choice.Row is XaiverBlackMageLowAoeRecovery.Blizzard or XaiverBlackMageLowAoeRecovery.BlizzardII
            ? ActionManager.GetAdjustedCastTime(ActionType.Action,choice.Row,applyProcs:true) : 0;
        if (job==25 && choice.Row==XaiverBlackMageAoeIceEntry.Transpose && blackAoeIceTranspose &&
            (choice.Target!=Self || !BlackAoeIceEligible())) return;
        if (job==25 && choice.Row==XaiverBlackMageAf1.FireIII && blackAf1Instant!=XaiverBlackMageAf1.Instant.None &&
            !XaiverBlackMageAf1.Eligible(m,actor,target,gcdReference,area,downtime,blackAf1Instant,blackAf1Replaced,stationary))return;
        if (blackCapThunder.Valid && !CanRescueBlackCap(choice, blackCapThunder)) return;
        if (smnQuestRuinFallback && choice.Row == 172 &&
            (!gcd || downtime || choice.Target != enemy || !SummonerQuestFallback(m, actor.Level, enemy,
                "Ruin III", 3579, 67638, "Ruin II", 172, 54) ||
                !XaiverNativeHostileRange.Allows(choice.Row, enemy) ||
                !XaiverCasterLivePolicy.CanBeginCast(ActionManager.GetAdjustedCastTime(ActionType.Action, choice.Row, applyProcs: true), stationary) ||
                m->GetActionStatus(ActionType.Action, choice.Row, enemy) != 0 ||
                m->GetAdjustedActionId(choice.Row) != choice.Row)) return;
        if (smnQuestTranceFallback && choice.Row == 25800 &&
            (!gcd || downtime || choice.Target != actor.GameObjectId ||
                !SummonerQuestFallback(m, actor.Level, actor.GameObjectId,
                    "Dreadwyrm Trance", 3581, 67640, "Aethercharge", 25800, 58) ||
                m->GetActionStatus(ActionType.Action, choice.Row, actor.GameObjectId) != 0 ||
                m->GetAdjustedActionId(choice.Row) != choice.Row)) return;
        // Even if the client permits another Palette while a black paint
        // remains, do not overwrite an observed owned resource at submission.
        if(job==42 && choice.Name=="Subtractive Palette" &&
            (!XaiverCasterLivePolicy.CanSpendSubtractivePalette(Plugin.JobGauges.Get<PCTGauge>().PalleteGauge,
                Own(3690), Own(3674), Own(3691)) ||
             Plugin.PictomancerQuickOptions.Has(XaiverPictomancerQuickOption.NoSubtractive)))return;
        if (!choice.Valid || !Plugin.AllowsSkill(choice.Row) ||
            !XaiverNativeHostileRange.OrdinaryGcdAllows(choice.Row,choice.Target) ||
            Plugin.TrainingBlocksSubmission(choice.Row, choice.Name, choice.Target)) return;
        if(!BlackPolyglotPreflight(m,choice,now))return;
        if (!RedEngagementPreflight(m,actor,choice,weave && !downtime,gcdReference,now)) return;
        if (XaiverOrdinaryGcdQueue.Active && !XaiverOrdinaryGcdQueue.TrySubmit(m, choice.Row, choice.Target)) return;
        if (XaiverCasterLivePolicy.IsSelfGroundBuff(job, choice.Row, choice.Name))
        {
            // Both PvE actions are zero-range ground effects; submit to the current player's feet, without a reticle.
            if (!float.IsFinite(position.X) || !float.IsFinite(position.Y) || !float.IsFinite(position.Z) ||
                !XaiverLiveDiagnostics.SubmissionResult(m->UseActionLocation(ActionType.Action, choice.Row, Self, &position), choice.Row)) return;
        }
        else if (!XaiverLiveDiagnostics.SubmissionResult(m->UseAction(ActionType.Action, choice.Row, choice.Target), choice.Row))
        {
            if(!Plugin.IsTeachingProbe && !XaiverOrdinaryGcdQueue.Active)blackPolyglot.Rejected(job,choice.Row,choice.Target,now);
            if(lowBlackStarved)blackLowAoeRecovery.Rejected(blackRecoveryScope,choice.Row,now);
            if(job==25 && blackAoeIceTranspose && choice.Row==XaiverBlackMageAoeIceEntry.Transpose)
                blackAoeIceEntry.Rejected(blackAoeIceScope,now);
            if (job == 35 && choice.Row == XaiverRedMageEngagementPolicy.Row)
                redEngagementBackoff.Record(choice.Row, choice.Target, now);
            if (job == 27) Status = $"召喚士：遊戲未接受 {UiZhTw.Label(choice.Name)}。";
            return;
        }
        if(lowBlackStarved)blackLowAoeRecovery.Accepted(blackRecoveryScope,choice.Row,now,lowBlackCastMs);
        if(job==25 && blackAoeIceTranspose && choice.Row==XaiverBlackMageAoeIceEntry.Transpose)
            blackAoeIceEntry.Accepted(blackAoeIceScope,now);
        if(job==25)blackFirestarter.Accepted(firestarterScope,now,choice.Row,blackParadoxAwaitFirestarter);
        var offGcd = weave || blackIdleRecovery || choice.Row == XaiverMpRecovery.LucidRow;
        nextAttempt = now + (offGcd ? XaiverWeaveBudget.RetryMilliseconds : XaiverActionCadence.AcceptedScanMilliseconds);
        if (job == 25 && choice.Name == "Manafont")
        {
            blackManafontSubmittedAt = now;
            blackManafontPreviousMp = mp;
        }
        if (job == 25 && choice.Row is 7421 or 7561) blackMovementInstantPendingUntil = now + 1400;
        if (choice.Name == "Summon Carbuncle") lastCarbuncleAt = now;
        if (job == 42 && choice.Name == "Swiftcast") pictoSwiftcastPendingUntil = now + 1400;
        if (job == 35 && choice.Name is ("Acceleration" or "Swiftcast")) redOpenerSetupUsed = true;
        if (weave) weavesUsed++;
        else if (!offGcd)
        {
            localGcdRecastMilliseconds = ActionManager.GetAdjustedRecastTime(ActionType.Action, choice.Row);
            localGcdPending = true;
        }
        Plugin.Trace.Accepted(choice.Row, choice.Name, now);
        Status = $"已送出：{UiZhTw.Label(choice.Name)}";
    }

    private unsafe bool TryObservedMedicine(ActionManager* manager, ulong actor, long now)
    {
        if (actor == 0 || now < nextMedicineAttempt) return false;
        nextMedicineAttempt = now + 1500;
        var inventory = InventoryManager.Instance();
        if (inventory == null) return false;
        foreach (var row in XaiverMachinistMedicine.AvailableRows(job))
        {
            var item = XaiverBurstMedicineChoice.AvailableItemAction(row,
                inventory->GetInventoryItemCount(row, true) > 0,
                inventory->GetInventoryItemCount(row, false) > 0);
            if (item is not { } id) continue;
            if (manager->IsRecastTimerActive(ActionType.Item, id) ||
                manager->GetActionStatus(ActionType.Item, id, Self) != 0) return false;
            const string label = "智力爆發藥";
            if (Plugin.TrainingBlocksSubmission(row, label, actor, itemProposal: true)) return false;
            if (!XaiverMachinistMedicine.ClaimCooldownRequest(job,medicineWindow,now,id)) return false;
            if (!XaiverLiveDiagnostics.SubmissionResult(manager->UseAction(ActionType.Item, id, Self, 65535), row))
                return false;
            nextMedicineAttempt = now + 5000;
            nextAttempt = now + XaiverWeaveBudget.RetryMilliseconds;
            Plugin.Trace.Accepted(row, label, now, isItem: true);
            Status = $"已送出：{label}。";
            return true;
        }
        return false;
    }

    private unsafe float? TimeToNextMuseCharge(ActionManager* m, uint level, string museRoot, string muse)
    {
        if (!rows.TryGetValue(museRoot, out var root) || !rows.TryGetValue(muse, out var row) ||
            !Plugin.AllowsSkill(root, row)) return null;
        var charges = (int)m->GetCurrentCharges(row);
        var maxCharges = muse == "Starry Muse" ? 1 : (int)ActionManager.GetMaxCharges(row, level);
        if (maxCharges is < 1 or > 3 || charges < 0 || charges > maxCharges) return null;
        if ((muse != "Starry Muse" && charges > 0) || !m->IsRecastTimerActive(ActionType.Action, row)) return 0;
        // Use the ActionManager's adjusted recast total so level-synced charge traits are reflected.
        return XaiverCasterLivePolicy.ReadNextMuseCharge(maxCharges, m->GetRecastTime(ActionType.Action, row),
            m->GetRecastTimeElapsed(ActionType.Action, row));
    }

    private unsafe bool RedEngagementPreflight(ActionManager* m,IPlayerCharacter actor,Spell choice,bool weave,uint gcdReference,long now)
    {
        if (job != 35 || choice.Row != XaiverRedMageEngagementPolicy.Row) return true;
        if (XaiverRedMageEngagement.CanUse(m, actor, choice.Target, weave, gcdReference, weavesUsed, localGcdRecastMilliseconds)) return true;
        redEngagementBackoff.Record(choice.Row, choice.Target, now);
        return false;
    }

    private unsafe bool BlackPolyglotPreflight(ActionManager* m,Spell choice,long now)
    {
        if(!XaiverBlackMagePolyglotGuard.Scoped(job,choice.Row))return true;
        // Both GCDs are exact, not native morph roots. Re-read immediately
        // before dispatch; a changed/zero row must never reach UseAction.
        var actual=m->GetAdjustedActionId(choice.Row);
        if(actual!=choice.Row)
        {
            if(!Plugin.IsTeachingProbe)blackPolyglot.LateMismatch(job,choice.Row,choice.Target,now);
            return false;
        }
        if(!blackPolyglot.CanSelect(job,choice.Row,actual,choice.Target,now,Plugin.IsTeachingProbe))return false;
        // A shared ordinary early queue still owns the lane. Recheck its
        // complete native proof instead of demanding the GCD already be idle.
        if(!Plugin.IsTeachingProbe && (XaiverOrdinaryGcdQueue.Active
            ? !XaiverOrdinaryGcdQueue.Ready(m,choice.Row,choice.Target)
            : XaiverLiveDiagnostics.Readiness(m->GetActionStatus(ActionType.Action,choice.Row,choice.Target),choice.Row)!=0))return false;
        // Status polling is another native boundary: freeze identity only
        // after that query as well, immediately before UseAction.
        if(m->GetAdjustedActionId(choice.Row)!=choice.Row)
        {
            if(!Plugin.IsTeachingProbe)blackPolyglot.LateMismatch(job,choice.Row,choice.Target,now);
            return false;
        }
        return true;
    }

    private unsafe bool SummonerQuestFallback(ActionManager* m, uint level, ulong target,
        string newName, uint newRow, uint quest, string oldName, uint oldRow, uint minLevel)
    {
        if (m == null || job != 27 || target == 0 || level < minLevel || level >= 60 ||
            (newRow, quest, oldRow, minLevel) is not ((3579, 67638, 172, 54) or (3581, 67640, 25800, 58)) ||
            !rows.TryGetValue(newName, out var verifiedNew) || verifiedNew != newRow ||
            !rows.TryGetValue(oldName, out var verifiedOld) || verifiedOld != oldRow ||
            !unlockLinks.TryGetValue(newRow, out var verifiedQuest) || verifiedQuest != quest ||
            !Plugin.AllowsSkill(newRow, oldRow) || Plugin.IsTeachingProbe)
            return false;
        var ui = UIState.Instance();
        if (ui == null || ui->IsUnlockLinkUnlockedOrQuestCompleted(quest)) return false;
        // Positive quest absence must agree with native identity and new-rank
        // unavailability even when ignoring its recast; never downgrade due to cooldown.
        return m->GetAdjustedActionId(oldRow) == oldRow &&
            m->GetActionStatus(ActionType.Action, newRow, target, false) != 0 &&
            m->GetAdjustedActionId(oldRow) == oldRow;
    }

    private bool RowMatches(string name, uint row) =>
        rows.TryGetValue(name, out var canonical) &&
        (row == canonical || pinnedMorphRows.TryGetValue(name, out var pinned) && pinned.Contains(row));

    private unsafe Spell Ready(ActionManager* m, ulong target, string baseName, bool stationary, string[] upgrades, bool charged = false)
    {
        if (!rows.TryGetValue(baseName, out var row)) return default;
        var adjusted = m->GetAdjustedActionId(row);
        if (!Plugin.AllowsSkill(row, adjusted)) return default;
        target = XaiverOffensiveAoeGuard.ResolveTarget(adjusted, target);
        if(!blackPolyglot.CanSelect(job,row,adjusted,target,Environment.TickCount64,Plugin.IsTeachingProbe))return default;
        var name = RowMatches(baseName, adjusted) ? baseName : upgrades.FirstOrDefault(x => RowMatches(x, adjusted));
        // Measure the exact native row with proc adjustments, not its nominal sheet cast time.
        if (name is null || !XaiverCasterLivePolicy.CanBeginCast(
            ActionManager.GetAdjustedCastTime(ActionType.Action, adjusted, applyProcs: true), stationary))
            return default;
        if (XaiverTeachingForecast.Ready(m, adjusted, target)) return new(adjusted, target, name);
        if (!XaiverNativeHostileRange.OrdinaryGcdAllows(adjusted,target)) return default;
        var nativeReady = XaiverLiveDiagnostics.Readiness(m->GetActionStatus(ActionType.Action, adjusted, target), adjusted) == 0;
        var observedCharges = !nativeReady && charged ? (int)m->GetCurrentCharges(adjusted) : 0;
        if (!XaiverChargeReadiness.Allows(nativeReady, charged, observedCharges,
            observedCharges > 0 && m->GetActionStatus(ActionType.Action, adjusted, target, false) == 0))
            return default;
        return new(adjusted, target, name);
    }

    private readonly record struct Spell(uint Row, ulong Target, string Name) { public bool Valid => Row != 0; }
}
