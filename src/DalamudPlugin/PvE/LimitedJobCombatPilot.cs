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
using NativeAffinity = FFXIVClientStructs.FFXIV.Client.Game.Gauge.BeastmasterAffinity;

namespace Xaiver.Dalamud;

/// <summary>Opt-in, in-memory, same encounter/actor/target pilot for the two limited jobs only.</summary>
internal sealed class LimitedJobCombatPilot
{
    private XaiverAutoRun run;
    private long nextAttempt;
    private bool beastWeaved;
    internal bool IsArmed => run.IsValid;

    internal bool TryArm()
    {
        Stop();
        if (!CanRun() || !XaiverPveTarget.TryObserve(out var current, out _, out var target) ||
            Plugin.TargetManager.Target?.GameObjectId != target?.GameObjectId ||
            XaiverLimitedJobs.Find(current.Job) is null ||
            !XaiverLimitedJobPilot.AllowsTerritory(current.Territory)) return false;
        run = current;
        return true;
    }

    internal void Stop()
    {
        run = default;
        nextAttempt = 0;
        beastWeaved = false;
    }

    private static bool CanRun() => !Plugin.Transitioning && !Plugin.ViewingCutscene && !Plugin.IsTraining &&
        !Plugin.Condition[ConditionFlag.Unconscious];

    internal unsafe void Update(long now)
    {
        if (!IsArmed) return;
        if (!CanRun() || !XaiverPveTarget.TryObserve(out var current, out var actor, out var target) ||
            current != run || actor is null || target is null ||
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
        static bool IsSelf(uint row) => row is Bristle or Whistle or Rally or RallyingCheer;
        bool Ready(uint row)
        {
            if (!actions.TryGetRow(row, out var action) || action.ClassJob.RowId != current.Job ||
                action.IsPvP || action.ClassJobLevel > actor.Level || action.EffectRange != 0 ||
                manager->GetAdjustedActionId(row) != row || !Plugin.AllowsSkill(row)) return false;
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
            choice = BlueMage(equipped, state, Ready);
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

            // XBMPet's generic Trick row and Pet.Abilities[0] both have to be direct single
            // targets. Cu Sith's named Rake is AoE on the matched data, so its commands stay manual.
            bool MatchesDirectPetRow(uint id) => actions.TryGetRow(id, out var a) &&
                !a.IsPvP && a.CanTargetHostile && a.EffectRange == 0 && a.CastType == 1;
            var confirmedPet = pet == CuSithRow && MatchesDirectPetRow(45187) && MatchesDirectPetRow(44935);
            var gcdActive = manager->IsRecastTimerActive(ActionType.Action, XaiverLimitedJobPilot.SmashAxe);
            if (!gcdActive) beastWeaved = false;
            var left = gcdActive
                ? manager->GetRecastTime(ActionType.Action, XaiverLimitedJobPilot.SmashAxe) -
                  manager->GetRecastTimeElapsed(ActionType.Action, XaiverLimitedJobPilot.SmashAxe)
                : 0f;
            choice = BeastWeave(state, actor.Level, !beastWeaved && float.IsFinite(left) && left >= 0.9f,
                row => (row is not (Trick or RallyingCheer) || confirmedPet) && Ready(row));
            isWeave = choice != 0;
            if (!isWeave)
                choice = BeastGcd(state, actor.Level, manager->Combo.Action, manager->Combo.Timer, Ready);
        }
        else
            return;

        if (choice == 0 || !actions.TryGetRow(choice, out var selected)) return;
        var name = selected.Name.ToString();
        var recipient = IsSelf(choice) ? actor.GameObjectId : run.Target;
        if (Plugin.TrainingBlocksSubmission(choice, name, recipient)) return;
        if (!XaiverLiveDiagnostics.SubmissionResult(manager->UseAction(ActionType.Action, choice, recipient), choice)) return;
        if (isWeave) beastWeaved = true;
        nextAttempt = now + 250;
        Plugin.Trace.Accepted(choice, name, now);
    }
}
