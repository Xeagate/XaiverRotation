using System;
using System.Linq;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Game.ClientState.Objects.Types;
using FFXIVClientStructs.FFXIV.Client.Game;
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
    private bool beastWeaved, blueWeaved, summonEnabled, summoned;
    private float beastGcdElapsed = float.NaN;
    internal bool IsArmed => run.IsValid;

    internal bool TryArm(bool summon = false)
    {
        Stop();
        if (!CanRun() || !XaiverPveTarget.TryObserve(out var current, out var actor, out var target) ||
            actor is null || target is null || !XaiverTargetSelector.CanContinueAuto(actor, target) ||
            Plugin.TargetManager.Target?.GameObjectId != target.GameObjectId ||
            XaiverLimitedJobs.Find(current.Job) is null || (summon && current.Job != XaiverLimitedJobs.BeastmasterRow) ||
            !XaiverLimitedJobPilot.AllowsTerritory(current.Territory)) return false;
        run = current;
        summonEnabled = summon;
        return true;
    }

    internal void Stop()
    {
        run = default;
        nextAttempt = 0;
        beastWeaved = blueWeaved = summonEnabled = summoned = false;
        beastGcdElapsed = float.NaN;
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
        static bool IsSummon(uint row) => row is FirstBattlehorn or SecondBattlehorn or ThirdBattlehorn;
        static bool IsSelf(uint row) => IsSummon(row) || row is Bristle or Whistle or Rally or RallyingCheer or LucidDreaming;
        bool Ready(uint row)
        {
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
        bool SelfHas(uint row) => actor.StatusList.Any(s => s.StatusId == row);
        if (current.Job == XaiverLimitedJobs.BlueMageRow)
        {
            Span<uint> equipped = stackalloc uint[XaiverLimitedJobPilot.BlueMageSlotCount];
            for (var slot = 0; slot < equipped.Length; slot++)
                equipped[slot] = manager->GetActiveBlueMageActionInSlot(slot);
            var roleMask = (SelfHas(MimicTank) ? 1 : 0) | (SelfHas(MimicDps) ? 2 : 0) | (SelfHas(MimicHealer) ? 4 : 0);
            var role = roleMask switch { 0 => Mimic.Unset, 1 => Mimic.Tank, 2 => Mimic.Damage, 4 => Mimic.Healer, _ => Mimic.Conflicting };
            var bleed = target.StatusList.FirstOrDefault(s => s.StatusId == Bleeding && s.SourceId == actor.EntityId);
            var waxing = actor.StatusList.FirstOrDefault(s => s.StatusId == Waxing);
            if (target.MaxHp == 0) return;
            var state = new BlueState(role, SelfHas(XaiverLimitedJobPilot.WaningNocturne), SelfHas(MightyGuard),
                SelfHas(Diamondback), target.StatusList.Any(s => s.StatusId == Vulnerability),
                target.StatusList.Any(s => s.StatusId == MortalFlameDebuff), bleed?.RemainingTime ?? 0,
                waxing?.RemainingTime ?? 0, SelfHas(Boost), 100f * target.CurrentHp / target.MaxHp,
                SelfHas(Harmonize), target.StatusList.Any(s => s.StatusId == Stun && s.RemainingTime > 0));
            var reference = BlueCommonGcd(equipped);
            choice = 0;
            if (reference != 0 && actions.TryGetRow(reference, out var gcdRow) &&
                gcdRow.ClassJob.RowId == current.Job && gcdRow.CooldownGroup == 58)
            {
                var recasting = manager->IsRecastTimerActive(ActionType.Action, reference);
                if (!recasting) blueWeaved = false;
                var left = recasting ? manager->GetRecastTime(ActionType.Action, reference) -
                    manager->GetRecastTimeElapsed(ActionType.Action, reference) : 0f;
                var window = recasting && left >= 0.9f && XaiverWeaveBudget.CanWeave(blueWeaved ? 1 : 0, left, true);
                choice = BlueRecovery(equipped, state, actor.Level, actor.CurrentMp, actor.MaxMp,
                    SelfHas(LucidDreamingStatus), window, Ready);
            }
            if (choice == 0) choice = BlueMage(equipped, state, Ready);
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

            bool VerifiedPetAction(uint row) => row != 0 && actions.TryGetRow(row, out var petAction) &&
                !petAction.IsPvP && petAction.CanTargetHostile && petAction.EffectRange == 0 && petAction.CastType == 1;
            bool VerifiedPet(int configured)
            {
                var rows = DirectRows(configured);
                return VerifiedPetAction(rows.Trick) && VerifiedPetAction(rows.Named);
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
            var weave = clockKnown && left >= .9f &&
                XaiverWeaveBudget.CanWeave(beastWeaved ? 1 : 0, left, true);
            choice = Summon(pets, actor.Level, horn, buddyEntry is not null, summonEnabled, summoned, weave,
                VerifiedPet, Ready);
            if (choice == 0) choice = BeastWeave(state, actor.Level, weave, canCommand, Ready);
            isWeave = choice != 0;
            if (!isWeave)
            {
                choice = BeastGcd(state, actor.Level, manager->Combo.Action, manager->Combo.Timer, Ready);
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
        else
            return;

        if (choice == 0 || !actions.TryGetRow(choice, out var selected)) return;
        var name = selected.Name.ToString();
        var recipient = IsSelf(choice) ? actor.GameObjectId : run.Target;
        if (Plugin.TrainingBlocksSubmission(choice, name, recipient)) return;
        if (!XaiverLiveDiagnostics.SubmissionResult(manager->UseAction(ActionType.Action, choice, recipient), choice)) return;
        if (isWeave) beastWeaved = true;
        if (choice == LucidDreaming) blueWeaved = true;
        if (IsSummon(choice)) summoned = true;
        nextAttempt = now + 250;
        Plugin.Trace.Accepted(choice, name, now);
    }
}
