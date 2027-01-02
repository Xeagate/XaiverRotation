using System;
using System.Linq;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Game.ClientState.Objects.Types;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.UI;
using NativeGameObject = FFXIVClientStructs.FFXIV.Client.Game.Object.GameObject;
using XaiverRotation.Engine;
using static XaiverRotation.Engine.XaiverLimitedJobResources;
using static XaiverRotation.Engine.XaiverLimitedFamiliar;
using NativeAffinity = FFXIVClientStructs.FFXIV.Client.Game.Gauge.BeastmasterAffinity;

namespace Xaiver.Dalamud;

/// <summary>Opt-in, in-memory, same encounter/actor/target pilot for the two limited jobs only.</summary>
internal sealed class LimitedJobCombatPilot
{
    private XaiverAutoRun run;
    private long nextAttempt;
    private bool beastWeaved, blueWeaved, summonEnabled, summoned, releaseEnabled, releasePending;
    private float beastGcdElapsed = float.NaN, blueGcdElapsed = float.NaN;
    private readonly XaiverCasterMovement blueMovement = new();
    private Affinity continuationPendingHeart = Affinity.None;
    internal bool IsArmed => run.IsValid;

    internal bool TryArm(bool summon = false, bool release = false, bool board = false)
    {
        Stop();
        if (!CanRun() || !XaiverPveTarget.TryObserve(out var current, out var actor, out var target) ||
            actor is null || target is null || !XaiverTargetSelector.CanContinueAuto(actor, target) ||
            Plugin.TargetManager.Target?.GameObjectId != target.GameObjectId ||
            XaiverLimitedJobs.Find(current.Job) is null || ((summon || release) && current.Job != XaiverLimitedJobs.BeastmasterRow) ||
            (board ? summon || release || !XaiverLimitedJobPilot.AllowsBoard(current.Job, current.Territory)
                   : !XaiverLimitedJobPilot.AllowsTerritory(current.Territory))) return false;
        run = current;
        summonEnabled = summon;
        releaseEnabled = release;
        return true;
    }

    internal void Stop()
    {
        run = default;
        nextAttempt = 0;
        beastWeaved = blueWeaved = summonEnabled = summoned = releaseEnabled = releasePending = false;
        beastGcdElapsed = blueGcdElapsed = float.NaN;
        blueMovement.Reset();
        continuationPendingHeart = Affinity.None;
    }

    private static bool CanRun() => !Plugin.Transitioning && !Plugin.ViewingCutscene && !Plugin.IsTraining &&
        !Plugin.Condition[ConditionFlag.Unconscious];

    internal unsafe void Update(long now)
    {
        if (!IsArmed) return;
        if (!CanRun() || !XaiverPveTarget.TryObserve(out var current, out var actor, out var target) ||
            current != run || actor is null || target is null || !XaiverTargetSelector.CanContinueAuto(actor, target) ||
            Plugin.TargetManager.Target?.GameObjectId != run.Target)
        {
            Stop();
            return;
        }
        if (now < nextAttempt || actor.Address == nint.Zero || target.Address == nint.Zero) return;
        nextAttempt = now + 100;
        var manager = ActionManager.Instance();
        if (manager == null || manager->ActionQueued || Plugin.WaitingForActionConfirmation(manager, now) ||
            !float.IsFinite(manager->AnimationLock) || manager->AnimationLock > 0 ||
            (actor.StatusFlags & StatusFlags.IsCasting) != 0) return;

        var actions = Plugin.DataManager.GetExcelSheet<Lumina.Excel.Sheets.Action>();
        var isBlue = current.Job == XaiverLimitedJobs.BlueMageRow;
        var equipped = isBlue ? new uint[XaiverLimitedJobPilot.BlueMageSlotCount] : Array.Empty<uint>();
        bool stationary = false;
        if (isBlue)
        {
            for (var slot = 0; slot < equipped.Length; slot++)
                equipped[slot] = manager->GetActiveBlueMageActionInSlot(slot);
            (stationary, _) = blueMovement.Observe(actor.Position, now);
        }
        bool BlueReady(uint row)
        {
            var root = BlueSpellRoot(row);
            if (!actions.TryGetRow(row, out var action) || action.IsPvP ||
                action.ClassJobLevel > actor.Level || action.EffectRange != 0 ||
                manager->GetAdjustedActionId(root) != row || !Plugin.AllowsSkill(root, row) ||
                action.TargetArea || action.AffectsPosition || action.CastType != 1 ||
                !XaiverCasterLivePolicy.CanBeginCast(ActionManager.GetAdjustedCastTime(ActionType.Action, row, applyProcs: true), stationary))
                return false;
            if (row == LucidDreaming)
            {
                if (!action.IsRoleAction || action.ClassJobCategory.RowId != LucidCasterCategory) return false;
            }
            else
            {
                // Spellbook active root is re-read immediately before submission too;
                // transformed White Death is intentionally not a learned slot.
                if (!BlueSpellEquipped(equipped, row) || !actions.TryGetRow(root, out var rootAction) ||
                    rootAction.ClassJob.RowId != XaiverLimitedJobs.BlueMageRow || !rootAction.IsPlayerAction || rootAction.IsPvP ||
                    rootAction.ClassJobCategory.RowId != BlueMagicCategory ||
                    rootAction.ClassJobLevel > actor.Level || rootAction.ActionCategory.RowId != 2 ||
                    action.ClassJobCategory.RowId != BlueMagicCategory || action.ActionCategory.RowId != 2 ||
                    rootAction.UnlockLink.RowId == 0 ||
                    UIState.Instance() == null || !UIState.Instance()->IsUnlockLinkUnlockedOrQuestCompleted(rootAction.UnlockLink.RowId))
                    return false;
                if (row == WhiteDeath)
                {
                    if (root != ColdFog || rootAction.UnlockLink.RowId != ColdFogUnlock ||
                        action.UnlockLink.RowId != ColdFogUnlock || action.ClassJob.RowId != 0 ||
                        action.IsPlayerAction || action.CooldownGroup != 58 || action.AdditionalCooldownGroup != 0 ||
                        action.Cast100ms != 0 || action.Range != 25 ||
                        !actor.StatusList.Any(s => s.StatusId == TouchOfFrost && s.SourceId == actor.EntityId &&
                            float.IsFinite(s.RemainingTime) && s.RemainingTime >= .7f)) return false;
                }
                else if (!action.IsPlayerAction || action.ClassJob.RowId != XaiverLimitedJobs.BlueMageRow) return false;
                if (row == OffGuard && (action.CooldownGroup != 5 || action.AdditionalCooldownGroup != 0 ||
                    action.Cast100ms != 10 || action.Range != 25)) return false;
            }
            if (action.CanTargetParty || action.CanTargetAlliance || action.CanTargetAlly ||
                (IsSelf(row) ? action.CanTargetHostile : action.CanTargetSelf)) return false;
            if (IsSelf(row))
                return action.CanTargetSelf && manager->GetActionStatus(ActionType.Action, row, actor.GameObjectId) == 0;
            return action.CanTargetHostile &&
                ActionManager.GetActionInRangeOrLoS(row, (NativeGameObject*)actor.Address, (NativeGameObject*)target.Address) == 0 &&
                manager->GetActionStatus(ActionType.Action, row, run.Target) == 0;
        }

        static bool IsSummon(uint row) => row is FirstBattlehorn or SecondBattlehorn or ThirdBattlehorn;
        static bool IsSelf(uint row) => IsSummon(row) || row is Bristle or Whistle or Rally or RallyingCheer or LucidDreaming;
        Func<uint, bool>? extendedBeastReady = null;
        Func<bool>? finalBeastCheck = null;
        bool Ready(uint row)
        {
            if (current.Job == XaiverLimitedJobs.BeastmasterRow &&
                (XaiverBeastmasterCapstone.Parent(row) != 0 || row == TargetedRelease))
                return extendedBeastReady?.Invoke(row) == true;
            if (!actions.TryGetRow(row, out var action) || action.IsPvP ||
                action.ClassJobLevel > actor.Level || action.EffectRange != 0 ||
                manager->GetAdjustedActionId(row) != row || !Plugin.AllowsSkill(row)) return false;
            if (row == LucidDreaming)
            {
                if (current.Job != XaiverLimitedJobs.BlueMageRow || !action.IsRoleAction ||
                    action.ClassJobCategory.RowId != LucidCasterCategory) return false;
            }
            else if (action.ClassJob.RowId != current.Job) return false;
            if (current.Job == XaiverLimitedJobs.BeastmasterRow && IndependentBeastAxe(row) &&
                (!action.IsPlayerAction || action.ActionCategory.RowId != 3 || action.CastType != 1 ||
                 action.CooldownGroup != 16 || action.AdditionalCooldownGroup != 0 ||
                 action.AffectsPosition || action.TargetArea)) return false;
            if (IsSelf(row))
                return action.CanTargetSelf && manager->GetActionStatus(ActionType.Action, row, actor.GameObjectId) == 0;
            return action.CanTargetHostile &&
                ActionManager.GetActionInRangeOrLoS(row, (NativeGameObject*)actor.Address, (NativeGameObject*)target.Address) == 0 &&
                manager->GetActionStatus(ActionType.Action, row, run.Target) == 0;
        }

        uint choice;
        bool isWeave = false;
        Affinity acceptedContinuationHeart = Affinity.None;
        bool SelfHas(uint row) => actor.StatusList.Any(s => s.StatusId == row);
        if (current.Job == XaiverLimitedJobs.BlueMageRow)
        {
            var roleMask = (SelfHas(MimicTank) ? 1 : 0) | (SelfHas(MimicDps) ? 2 : 0) | (SelfHas(MimicHealer) ? 4 : 0);
            var role = roleMask switch { 0 => Mimic.Unset, 1 => Mimic.Tank, 2 => Mimic.Damage, 4 => Mimic.Healer, _ => Mimic.Conflicting };
            var bleed = target.StatusList.FirstOrDefault(s => s.StatusId == Bleeding && s.SourceId == actor.EntityId);
            var waxing = actor.StatusList.FirstOrDefault(s => s.StatusId == Waxing);
            var frost = actor.StatusList.FirstOrDefault(s => s.StatusId == TouchOfFrost);
            var frostSeconds = frost is null ? 0f : frost.SourceId == actor.EntityId && frost.RemainingTime > 0 &&
                float.IsFinite(frost.RemainingTime) ? frost.RemainingTime : float.NaN;
            // A manually started defensive or channel action is not ours to cancel.
            var manualChannel = SelfHas(ColdFogStatus) || SelfHas(ChelonianGate) || SelfHas(AuspiciousTrance) ||
                SelfHas(PhantomFlurry) || SelfHas(Apokalypsis);
            if (target.MaxHp == 0) return;
            var state = new BlueState(role, SelfHas(XaiverLimitedJobPilot.WaningNocturne), SelfHas(MightyGuard),
                SelfHas(Diamondback), target.StatusList.Any(s => s.StatusId == Vulnerability),
                target.StatusList.Any(s => s.StatusId == MortalFlameDebuff), bleed?.RemainingTime ?? 0,
                waxing?.RemainingTime ?? 0, SelfHas(Boost), 100f * target.CurrentHp / target.MaxHp,
                SelfHas(Harmonize), target.StatusList.Any(s => s.StatusId == Stun && s.RemainingTime > 0),
                manualChannel, frostSeconds, actor.CurrentMp, actor.MaxMp);
            var reference = BlueCommonGcd(equipped);
            choice = 0;
            if (reference != 0 && actions.TryGetRow(reference, out var gcdRow) &&
                gcdRow.ClassJob.RowId == current.Job && gcdRow.CooldownGroup == 58)
            {
                var recasting = manager->IsRecastTimerActive(ActionType.Action, reference);
                var cycle = recasting ? manager->GetRecastTime(ActionType.Action, reference) : 0f;
                var elapsed = recasting ? manager->GetRecastTimeElapsed(ActionType.Action, reference) : 0f;
                var clockKnown = recasting && float.IsFinite(cycle) && cycle is > 0 and <= 10 &&
                    float.IsFinite(elapsed) && elapsed >= 0 && elapsed <= cycle;
                if (!recasting || clockKnown && XaiverWeaveBudget.ObservedNewCycle(blueGcdElapsed, elapsed))
                    blueWeaved = false;
                blueGcdElapsed = clockKnown ? elapsed : float.NaN;
                var left = clockKnown ? cycle - elapsed : 0f;
                var window = clockKnown && left >= 0.9f && XaiverWeaveBudget.CanWeave(blueWeaved ? 1 : 0, left, true);
                choice = BlueRecovery(equipped, state, actor.Level, actor.CurrentMp, actor.MaxMp,
                    SelfHas(LucidDreamingStatus), window, BlueReady);
                if (choice == 0 && BlueSpellEquipped(equipped, OffGuard))
                    choice = BlueOffGuard(equipped, state, clockKnown, blueWeaved, left,
                        ActionManager.GetAdjustedCastTime(ActionType.Action, OffGuard, applyProcs: true), BlueReady);
            }
            if (choice == 0) choice = BlueMage(equipped, state, BlueReady);
            // Reread the whole active spell set and current selected native target, then
            // repeat native legality before the sole common sender.
            if (choice != 0)
            {
                for (var slot = 0; slot < equipped.Length; slot++)
                    if (manager->GetActiveBlueMageActionInSlot(slot) != equipped[slot]) return;
                if (!BlueReady(choice) || Plugin.TargetManager.Target is not IBattleNpc fresh ||
                    fresh.GameObjectId != run.Target || fresh.Address != target.Address ||
                    !XaiverTargetSelector.CanContinueAuto(actor, fresh)) return;
            }
        }
        else if (current.Job == XaiverLimitedJobs.BeastmasterRow)
        {
            var gauges = JobGaugeManager.Instance();
            if (gauges == null || gauges->CurrentGauge == null || gauges->ClassJobId != current.Job) return;
            var gauge = gauges->Beastmaster;
            var horn = gauge.ActiveBattlehorn;
            var pets = manager->BeastmasterPets;
            if (horn > 3 || (horn > 0 && pets.Length != 3)) return;
            var pet = horn > 0 ? pets[horn - 1] : 0;
            var observed = gauge.CurrentAffinity switch
            {
                NativeAffinity.None => Affinity.None,
                NativeAffinity.Volant => Affinity.Volant,
                NativeAffinity.Rampant => Affinity.Rampant,
                NativeAffinity.Durant => Affinity.Durant,
                NativeAffinity.Eldritch => Affinity.Eldritch,
                NativeAffinity.Sunstrider => Affinity.Solar,
                NativeAffinity.Moonstalker => Affinity.Lunar,
                _ => Affinity.Unknown
            };
            // The status view and typed gauge must agree; temporary disagreement suppresses
            // all decisions rather than spending resource with stale affinity.
            int hearts = (SelfHas(VolantHeart) ? 1 : 0) | (SelfHas(RampantHeart) ? 2 : 0) |
                (SelfHas(DurantHeart) ? 4 : 0) | (SelfHas(EldritchHeart) ? 8 : 0) |
                (SelfHas(Sunstrider) ? 16 : 0) | (SelfHas(Moonstalker) ? 32 : 0);
            var statusHeart = hearts switch
            {
                0 => Affinity.None, 1 => Affinity.Volant, 2 => Affinity.Rampant, 4 => Affinity.Durant,
                8 => Affinity.Eldritch, 16 => Affinity.Solar, 32 => Affinity.Lunar, _ => Affinity.Unknown
            };
            if (statusHeart != observed) return;
            var state = new BeastState(gauge.TPGauge, gauge.PetTPGauge, horn, pet,
                gauge.NaturalInstinct, gauge.MasteredInstinct, observed);
            if (!Valid(state)) return;

            bool VerifiedPetAction(uint row, uint category) => row != 0 && actions.TryGetRow(row, out var petAction) &&
                petAction.RowId == row && !petAction.IsPlayerAction && petAction.ActionCategory.RowId == category && !petAction.IsPvP && !petAction.AffectsPosition && !petAction.TargetArea &&
                petAction.CanTargetHostile && !petAction.CanTargetSelf && petAction.EffectRange == 0 && petAction.CastType == 1;
            bool VerifiedPet(int configured)
            {
                var rows = DirectRows(configured);
                return VerifiedPetAction(rows.Trick, 1) && VerifiedPetAction(rows.Named, 3);
            }

            var buddyEntry = Plugin.BuddyList.PetBuddy;
            var ownedPet = buddyEntry?.GameObject as IBattleNpc;
            var routes = DirectRows(pet);
            var canCommand = VerifiedPet(pet) && ownedPet is { CurrentHp: > 0 } &&
                ownedPet.OwnerId == actor.EntityId && ownedPet.SubKind == (byte)BattleNpcSubKind.Pet &&
                ownedPet.TargetObjectId == run.Target && ownedPet.Address != nint.Zero &&
                ActionManager.GetActionInRangeOrLoS(routes.Trick,
                    (NativeGameObject*)ownedPet.Address, (NativeGameObject*)target.Address) == 0 &&
                ActionManager.GetActionInRangeOrLoS(routes.Named,
                    (NativeGameObject*)ownedPet.Address, (NativeGameObject*)target.Address) == 0;
            const uint reference = XaiverLimitedJobPilot.SmashAxe;
            if (!actions.TryGetRow(reference, out var basic) || basic.ClassJob.RowId != current.Job ||
                !basic.IsPlayerAction || basic.CooldownGroup != 58 || manager->GetAdjustedActionId(reference) != reference)
                return;
            var gcdActive = manager->IsRecastTimerActive(ActionType.Action, reference);
            var cycle = gcdActive ? manager->GetRecastTime(ActionType.Action, reference) : 0f;
            var elapsed = gcdActive ? manager->GetRecastTimeElapsed(ActionType.Action, reference) : 0f;
            var clockKnown = gcdActive && float.IsFinite(cycle) && cycle is >= 1 and <= 5 &&
                float.IsFinite(elapsed) && elapsed >= 0 && elapsed <= cycle;
            // The next manual/queued weapon cycle can begin between two scans.
            // Re-open one weave only for an observed restart or an inactive clock.
            if (!gcdActive || clockKnown && XaiverWeaveBudget.ObservedNewCycle(beastGcdElapsed, elapsed))
                beastWeaved = false;
            beastGcdElapsed = clockKnown ? elapsed : float.NaN;
            var left = clockKnown ? cycle - elapsed : 0f;
            var combo = manager->Combo.Action;
            var comboSeconds = manager->Combo.Timer;
            if (!float.IsFinite(comboSeconds) || comboSeconds < 0) return;
            var protectCombo = ProtectBeastCombo(actor.Level, combo, comboSeconds, left);
            if (protectCombo && gcdActive) return;
            var weave = clockKnown && left >= .9f &&
                XaiverWeaveBudget.CanWeave(beastWeaved ? 1 : 0, left, true);
            var halfSeconds = observed switch
            {
                Affinity.Solar => XaiverLimitedBeastNative.OwnTimedStatus(actor, Sunstrider),
                Affinity.Lunar => XaiverLimitedBeastNative.OwnTimedStatus(actor, Moonstalker),
                Affinity.None => 0,
                _ => float.NaN
            };
            var heartSeconds = observed switch
            {
                Affinity.Volant => XaiverLimitedBeastNative.OwnTimedStatus(actor, VolantHeart),
                Affinity.Rampant => XaiverLimitedBeastNative.OwnTimedStatus(actor, RampantHeart),
                Affinity.Durant => XaiverLimitedBeastNative.OwnTimedStatus(actor, DurantHeart),
                Affinity.Eldritch => XaiverLimitedBeastNative.OwnTimedStatus(actor, EldritchHeart),
                _ => float.NaN
            };
            var areaPermission = !XaiverLimitedJobPilot.AllowsBoard(current.Job, current.Territory) &&
                XaiverLimitedBeastNative.ExplicitArea;
            if (continuationPendingHeart != Affinity.None && continuationPendingHeart != observed)
                continuationPendingHeart = Affinity.None;
            if (releasePending && !SelfHas(OneWithNature)) releasePending = false;
            extendedBeastReady = row => XaiverBeastmasterCapstone.Parent(row) != 0
                ? XaiverLimitedBeastNative.ReadyFinisher(manager, actor, target, row)
                : row == TargetedRelease && releaseEnabled && !releasePending && canCommand && ownedPet is not null &&
                    XaiverLimitedBeastNative.ReadyRelease(manager, actor, target, ownedPet, pet, horn);

            // At 250 TP only the exact non-moving opposite half may finish an
            // observed chain. Without a half the explicit AoE lane can recover
            // cap via a verified non-moving morph, never pretending a combo.
            // A ready weaponskill continuation owns the open GCD. Keep independent
            // tools for its weave window instead of delaying the second/third hit.
            choice = !gcdActive && HasBeastContinuation(actor.Level, combo, comboSeconds)
                ? XaiverLimitedJobPilot.Beastmaster(actor.Level, combo, comboSeconds, Ready) : 0;
            if (choice == 0 && !protectCombo && (!gcdActive || weave))
                choice = XaiverBeastmasterCapstone.Select(state, actor.Level, areaPermission, halfSeconds, Ready);
            isWeave = choice != 0 && gcdActive;
            if (choice != 0)
                finalBeastCheck = () => Ready(choice);
            if (choice == 0)
            {
                choice = Summon(pets, actor.Level, horn, buddyEntry is not null, summonEnabled, summoned, weave,
                    VerifiedPet, Ready);
                // Forecast only a known independent-tool recast and legal
                // geometry. Rally itself is still a native self action; no
                // anticipated gauge or morph is ever submitted.
                var opposite = XaiverBeastmasterCapstone.Opposite(observed);
                bool CapRally()
                {
                    if (!weave || opposite == 0 || !areaPermission || state.PlayerTp != 0 || state.Mastered != 3 ||
                        !XaiverBeastmasterCapstone.HalfLive(halfSeconds) || !Ready(Rally)) return false;
                    var actual = JobGaugeManager.Instance();
                    if (actual == null || actual->CurrentGauge == null || actual->ClassJobId != current.Job ||
                        actual->Beastmaster.TPGauge != 0 || actual->Beastmaster.MasteredInstinct != 3 ||
                        actual->Beastmaster.ActiveBattlehorn != horn || actual->Beastmaster.CurrentAffinity != gauge.CurrentAffinity)
                        return false;
                    var remaining = XaiverLimitedBeastNative.ProspectiveFinisher(manager, actor, target, opposite);
                    var actualHalf = XaiverLimitedBeastNative.OwnTimedStatus(actor, observed == Affinity.Solar ? Sunstrider : Moonstalker);
                    return XaiverBeastmasterCapstone.RallyWindow(state, actor.Level, XaiverLimitedBeastNative.ExplicitArea,
                        actualHalf, left, remaining, remaining.HasValue);
                }
                if (choice == 0 && CapRally())
                {
                    choice = Rally;
                    finalBeastCheck = CapRally;
                }
                // Do not drain a partial diamond stack in a verified Lv50
                // area lane; keep the original below-cap Rally route elsewhere.
                var reserveMastered = choice == 0 && actor.Level == 50 && areaPermission && state.Mastered > 0 &&
                    (XaiverLimitedBeastNative.ProspectiveFinisher(manager,actor,target,XaiverBeastmasterCapstone.RisenFall).HasValue ||
                     XaiverLimitedBeastNative.ProspectiveFinisher(manager,actor,target,XaiverBeastmasterCapstone.Calamity).HasValue);
                bool BeastReady(uint row) => row == Trick && observed != Affinity.None
                    ? continuationPendingHeart == Affinity.None && ownedPet is not null && canCommand && Ready(Trick) &&
                        XaiverLimitedBeastNative.ReadyClockwiseTrick(manager, actor, target, ownedPet, state)
                    : Ready(row);
                if (choice == 0) choice = BeastWeave(state, actor.Level, weave, canCommand, BeastReady, reserveMastered, heartSeconds);
                if (choice == Trick && observed != Affinity.None)
                {
                    finalBeastCheck = () => BeastReady(Trick);
                    acceptedContinuationHeart = observed;
                }
                // This is a separate explicit per-arm opt-in. Preserve Nature
                // for manual Borrow unless enabled, and do not steal a live
                // compass/Trick, Rally or own affinity opportunity.
                if (choice == 0 && weave && observed == Affinity.None && !SelfHas(4643) && Ready(TargetedRelease))
                {
                    choice = TargetedRelease;
                    finalBeastCheck = () => Ready(TargetedRelease);
                }
                isWeave = choice != 0;
                if (!isWeave)
                {
                    choice = BeastGcd(state, actor.Level, combo, comboSeconds, Ready);
                    // The four base affinity axes are independent five-second actions,
                    // not part of the ordinary weaponskill GCD. During an active GCD
                    // they must use the same one-weave budget as Trick/Rally. When
                    // the shared GCD is truly inactive the original native route stands.
                    if (gcdActive && IndependentBeastAxe(choice))
                    {
                        if (!weave) return;
                        isWeave = true;
                    }
                }
            }
        }
        else
            return;

        if (choice == 0 || !actions.TryGetRow(choice, out var selected) ||
            finalBeastCheck is not null && !finalBeastCheck()) return;
        if (!isBlue && (Plugin.TargetManager.Target is not IBattleNpc confirmed ||
            confirmed.GameObjectId != run.Target || confirmed.Address != target.Address ||
            !XaiverTargetSelector.CanContinueAuto(actor, confirmed) ||
            (finalBeastCheck is null && !Ready(choice)))) return;
        var name = selected.Name.ToString();
        var recipient = IsSelf(choice) ? actor.GameObjectId : run.Target;
        if (Plugin.TrainingBlocksSubmission(choice, name, recipient)) return;
        if (!XaiverLiveDiagnostics.SubmissionResult(manager->UseAction(ActionType.Action, choice, recipient), choice)) return;
        if (isWeave) beastWeaved = true;
        if (choice is LucidDreaming or OffGuard) blueWeaved = true;
        if (IsSummon(choice)) summoned = true;
        if (choice == TargetedRelease) releasePending = true;
        if (acceptedContinuationHeart != Affinity.None) continuationPendingHeart = acceptedContinuationHeart;
        nextAttempt = now + 250;
        Plugin.Trace.Accepted(choice, name, now);
    }
}
