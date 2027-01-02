using System;
using System.Linq;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Game.ClientState.Objects.Types;
using FFXIVClientStructs.FFXIV.Client.Game;
using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

/// <summary>Shared ordinary-GCD queue scope for the actual live job dispatcher. No alternate rotation, target selection,
/// timer writes or native queue replacement. Special/unknown actions stay on their existing native-ready path.</summary>
internal static class XaiverOrdinaryGcdQueue
{
    private const ulong Self = 0xE0000000;
    internal readonly record struct Frame(ulong ActorId, nint ActorAddress, uint ActorJob,
        byte ActorLevel, ulong VisibleTarget, nint VisibleAddress, ulong Target, nint TargetAddress,
        XaiverOrdinaryGcdQueueReceipt Receipt, uint Reference, bool Open, XaiverRangedApproachProof Approach);
    [ThreadStatic] private static Frame? current;
    internal static bool Active => current is { Open: true };

    internal readonly struct Scope(Frame? previous) : IDisposable
    {
        public void Dispose() => current = previous;
    }

    internal static Scope Begin(IPlayerCharacter actor, IBattleNpc target, XaiverOrdinaryGcdQueueReceipt receipt, XaiverRangedApproachProof approach = default)
    {
        var previous = current;
        current = null;
        if (XaiverRotationEngine.FindPve(actor.ClassJob.RowId) is not null &&
            !Plugin.IsTraining && !Plugin.IsTeachingProbe && Plugin.Condition[ConditionFlag.InCombat] &&
            !Plugin.TimelinePlayback.IsArmed && !Plugin.TimelinePlayback.IsAutoFollowEnabled && !Plugin.TimelineExecutor.Active)
        {
            var visible = Plugin.TargetManager.Target;
            current = new(actor.GameObjectId, actor.Address, actor.ClassJob.RowId, actor.Level,
                visible?.GameObjectId ?? 0, visible?.Address ?? 0, target.GameObjectId, target.Address, receipt, 0, false,
                approach.Key.Job == actor.ClassJob.RowId && approach.Key.Level == actor.Level &&
                approach.Key.Actor == actor.GameObjectId && approach.Key.ActorAddress == actor.Address &&
                approach.Key.Target == target.GameObjectId && approach.Key.TargetAddress == target.Address
                    ? approach : default);
        }
        return new(previous);
    }

    // Applies only inside a live ordinary prequeue scope (also before Open for the dedicated Lv70 DRK lane).
    // Normal, truly-ready GCDs and any independently owned pull/fallback never pass this gate.
    internal static bool AllowsRangedPrequeue(uint row, ulong target, float remaining, long now) =>
        current is not { } frame || target != frame.Target ||
        !XaiverRangedApproachProof.IsLowPotencyTankFiller(frame.Approach.Key.Job,row) ||
        Plugin.ObjectTable.LocalPlayer is not { } actor || frame.Approach.Key.Actor != actor.GameObjectId ||
        frame.Approach.Key.ActorAddress != actor.Address || frame.Approach.Key.Job != actor.ClassJob.RowId ||
        frame.Approach.Key.Level != actor.Level ||
        Plugin.ObjectTable.SearchById(target) is not IBattleNpc enemy ||
        frame.Approach.Key.TargetAddress != enemy.Address ||
        !frame.Approach.Blocks(row,remaining,now);

    // Exclude unique transformed/transactional actions from speculative native queueing. Their
    // existing job-owned timing, receipt and preparation logic is still evaluated when genuinely ready.
    internal static bool OrdinaryKey(string key) => !(key.StartsWith("Eukrasian ", StringComparison.Ordinal) ||
        key is "Eukrasia" or "Ten" or "Chi" or "Jin" or "Ninjutsu" or "Ten Chi Jin" or "Rabbit Medium" or
        "Fuma Shuriken" or "Katon" or "Raiton" or "Hyoton" or "Huton" or "Doton" or "Suiton" or "Goka Mekkyaku" or "Hyosho Ranryu" or
        "Standard Step" or "Technical Step" or "Emboite" or "Entrechat" or "Jete" or "Pirouette" or
        "Standard Finish" or "Technical Finish" or "Finishing Move" or "Reawaken" or "Ouroboros" or
        "First Generation" or "Second Generation" or "Third Generation" or "Fourth Generation" or
        "Void Reaping" or "Cross Reaping" or "Grim Reaping" or "Communio" or
        "Heat Blast" or "Blazing Shot" or "Auto Crossbow" or "Full Metal Field" or "Meditation" or "Form Shift" or "Six-sided Star" or
        "Iaijutsu" or "Higanbana" or "Tenka Goken" or "Midare Setsugekka" or "Tendo Setsugekka" or "Tendo Goken" or
        "Tsubame-gaeshi" or "Kaeshi: Goken" or "Kaeshi: Setsugekka" or "Tendo Kaeshi Setsugekka" or "Tendo Kaeshi Goken" or
        "Gnashing Fang" or "Savage Claw" or "Wicked Talon" or "Double Down" or "Reign of Beasts" or "Noble Blood" or "Lion Heart");

    // Capture immutable primitives, not just a mutable native wrapper or recycled
    // numeric object ID. A same-ID replacement / level transfer belongs to a new
    // scope. The next native-ready call or fresh planner frame can still proceed.
    private static bool MatchesScope(in Frame frame, IPlayerCharacter actor)
    {
        if (actor.GameObjectId == 0 || actor.GameObjectId != frame.ActorId ||
            actor.Address == 0 || actor.Address != frame.ActorAddress ||
            actor.ClassJob.RowId != frame.ActorJob || actor.Level != frame.ActorLevel) return false;
        var selected = Plugin.TargetManager.Target;
        return (selected?.GameObjectId ?? 0) == frame.VisibleTarget &&
            (selected?.Address ?? 0) == frame.VisibleAddress &&
            frame.TargetAddress != 0 &&
            Plugin.ObjectTable.SearchById(frame.Target) is IBattleNpc target &&
            target.GameObjectId == frame.Target && target.Address == frame.TargetAddress;
    }

    internal static unsafe bool TryOpen(ActionManager* manager, uint reference)
    {
        if (current is not { } frame || manager == null || reference == 0 ||
            Plugin.ObjectTable.LocalPlayer is not { } actor || !MatchesScope(frame, actor)) return false;
        var shared = manager->GetRecastGroup((int)ActionType.Action, reference);
        if (shared < 0) return false;
        var active = manager->IsRecastTimerActive(ActionType.Action, reference);
        var cycle = active ? manager->GetRecastTime(ActionType.Action, reference) : 0;
        var elapsed = active ? manager->GetRecastTimeElapsed(ActionType.Action, reference) : 0;
        frame.Receipt.Observe(frame.ActorId, frame.ActorJob, shared, active, elapsed);
        if (frame.Receipt.Attempted || !active || !XaiverGcdQueueTiming.InWindow(cycle, elapsed, Plugin.GcdQueueAheadSeconds) ||
            !XaiverDrkNativeGcdQueue.StableUntilHandoff(manager->Combo.Timer, cycle - elapsed) ||
            XaiverTankRuntimeDiagnostics.BusyReason(manager, actor, Environment.TickCount64) is not null) return false;
        current = frame with { Reference = reference, Open = true };
        return true;
    }

    // The Viper basic hotbar buttons are job-41 player actions, but their ten ordinary
    // GCD continuation/finisher rows are native job-0, non-hotbar actions. Only accept
    // an exact, learned, enabled hotbar parent that is currently transformed to this row.
    // The shared-recast/native readiness/range/queue gates below still apply unchanged.
    private static unsafe bool ViperOrdinaryMorph(ActionManager* manager, IPlayerCharacter actor,
        global::Lumina.Excel.Sheets.Action data, uint reference)
    {
        if (actor.ClassJob.RowId != 41 || data.ClassJob.RowId != 0 ||
            data.ClassJobCategory.RowId != 196 || data.IsPlayerAction ||
            data.ActionCategory.RowId != 3 || XaiverLocalActionRows.Key(data) is null) return false;
        var row = data.RowId;
        var shared = manager->GetRecastGroup((int)ActionType.Action, reference);
        if (shared < 0) return false;
        bool Parent(uint id) => Plugin.DataManager.GetExcelSheet<global::Lumina.Excel.Sheets.Action>().TryGetRow(id, out var parent) &&
            parent.RowId == id && parent.ClassJob.RowId == 41 && parent.ClassJobCategory.RowId == 196 &&
            parent.ClassJobLevel <= actor.Level && parent.IsPlayerAction && !parent.IsPvP &&
            !parent.IsRoleAction && !parent.AffectsPosition && !parent.TargetArea && parent.ActionCategory.RowId == 3 &&
            parent.CanTargetHostile == data.CanTargetHostile && parent.CanTargetSelf == data.CanTargetSelf &&
            XaiverLocalActionRows.Key(parent) is not null &&
            manager->GetRecastGroup((int)ActionType.Action, id) == shared &&
            manager->GetAdjustedActionId(id) == row && Plugin.AllowsSkill(id, row);
        return row switch
        {
            34608 => Parent(34606), // Hunter's Sting
            34609 => Parent(34607), // Swiftskin's Sting
            34610 or 34611 or 34612 or 34613 => Parent(34606) || Parent(34607),
            34616 => Parent(34614), // Hunter's Bite
            34617 => Parent(34615), // Swiftskin's Bite
            34618 or 34619 => Parent(34614) || Parent(34615),
            _ => false,
        };
    }

    // The ranged adapter's catalogue intentionally exposes only a starter in
    // JobRotation.ActionNames. These exact ordinary weaponskills are already
    // individually selected by its native policy; the normal queue gate still
    // checks identity, level, skill settings, target, cooldown and native status.
    private static bool RangedOrdinaryRow(uint job, uint row) => job switch
    {
        23 => row is 97 or 98 or 100 or 106 or 113 or 3560 or 7406 or 7407 or 7409 or
            16494 or 16495 or 16496 or 25783 or 36974 or 36976 or 36977,
        38 => row is 15989 or 15990 or 15991 or 15992 or 15993 or 15994 or 15995 or
            15996 or 16005 or 25792 or 36983,
        _ => false,
    };

    // Phlegma (all three learned ranks) has its own native two-charge
    // group in addition to the normal spell GCD group. An active charge
    // timer does not mean its remaining charge is unusable. Never grant
    // any other charged GCD this exception.
    private static unsafe bool SagePhlegmaCharge(ActionManager* manager, IPlayerCharacter actor,
        global::Lumina.Excel.Sheets.Action data, int shared, int primary, int additional)
    {
        const uint root = 24289;
        var row = data.RowId;
        if (actor.ClassJob.RowId != 40 || data.ClassJob.RowId != 40 ||
            data.ClassJobCategory.RowId != 181 || data.ActionCategory.RowId != 2 ||
            !data.IsPlayerAction || !data.CanTargetHostile || data.CanTargetSelf ||
            data.CanTargetParty || data.CanTargetAlly || data.CanTargetAlliance ||
            shared != 57 || primary != 13 || additional != shared ||
            actor.Level < (row switch { 24289 => 26, 24307 => 72, 24313 => 82, _ => 101 }) ||
            !Plugin.DataManager.GetExcelSheet<global::Lumina.Excel.Sheets.Action>().TryGetRow(root, out var parent) ||
            parent.RowId != root || parent.ClassJob.RowId != 40 || parent.ClassJobCategory.RowId != 181 ||
            parent.ClassJobLevel != 26 || !parent.IsPlayerAction || parent.IsPvP || parent.IsRoleAction ||
            parent.AffectsPosition || parent.TargetArea || parent.ActionCategory.RowId != 2 ||
            !parent.CanTargetHostile || parent.CanTargetSelf || parent.CanTargetParty ||
            parent.CanTargetAlliance || parent.CanTargetAlly || XaiverLocalActionRows.Key(parent) != "Phlegma" ||
            manager->GetAdjustedActionId(root) != row || !Plugin.AllowsSkill(root, row) ||
            manager->GetRecastGroup((int)ActionType.Action, root) != primary ||
            ActionManager.GetMaxCharges(row, actor.Level) != 2) return false;
        return manager->GetCurrentCharges(row) is > 0 and <= 2;
    }

    internal static unsafe bool Ready(ActionManager* manager, uint row, ulong target)
    {
        if (current is not { Open: true } f || manager == null || row == 0 || f.Receipt.Attempted ||
            !Plugin.ClientState.IsLoggedIn || Plugin.ClientState.IsPvP || Plugin.Transitioning || Plugin.ViewingCutscene ||
            Plugin.IsTraining || Plugin.IsTeachingProbe || !Plugin.Condition[ConditionFlag.InCombat] || Plugin.Condition[ConditionFlag.Unconscious] ||
            Plugin.ObjectTable.LocalPlayer is not { CurrentHp: > 0 } actor || actor.IsCasting || !MatchesScope(f, actor) ||
            XaiverTankRuntimeDiagnostics.BusyReason(manager, actor, Environment.TickCount64) is not null ||
            !manager->IsRecastTimerActive(ActionType.Action, f.Reference) ||
            !XaiverGcdQueueTiming.InWindow(manager->GetRecastTime(ActionType.Action, f.Reference),
                manager->GetRecastTimeElapsed(ActionType.Action, f.Reference), Plugin.GcdQueueAheadSeconds)) return false;
        var rules = XaiverRotationEngine.FindPve(actor.ClassJob.RowId);
        if (rules == null || !Plugin.DataManager.GetExcelSheet<global::Lumina.Excel.Sheets.Action>().TryGetRow(row, out var data) ||
            data.RowId != row ||
            (!(data.IsPlayerAction && (data.ClassJob.RowId == actor.ClassJob.RowId || data.ClassJob.RowId == rules.BaseJobRow)) &&
                !ViperOrdinaryMorph(manager, actor, data, f.Reference)) ||
            data.ClassJobLevel > actor.Level || data.IsPvP || data.IsRoleAction ||
            data.AffectsPosition || data.TargetArea || data.ActionCategory.RowId is not (2 or 3) ||
            XaiverLocalActionRows.Key(data) is not { } key || (!rules.ActionNames.Contains(key) && !RangedOrdinaryRow(actor.ClassJob.RowId, row)) || !OrdinaryKey(key) ||
            manager->GetAdjustedActionId(row) != row || !Plugin.AllowsSkill(row)) return false;
        if (target == Self || target == actor.GameObjectId)
        { if (!data.CanTargetSelf) return false; }
        else if (target == f.Target || Plugin.ObjectTable.SearchById(target) is IBattleNpc)
        {
            if (!data.CanTargetHostile || Plugin.ObjectTable.SearchById(target) is not IBattleNpc { Address: not 0, CurrentHp: > 0 } enemy ||
                !XaiverPveTarget.CanDamage(enemy) || !XaiverNativeHostileRange.Allows(row, target) ||
                !XaiverNativeHostileRange.OrdinaryGcdAllows(row, target)) return false;
        }
        else
        {
            if (!data.CanTargetParty && !data.CanTargetAlly) return false;
            bool party = false;
            for (int i = 0; i < Math.Min(8, Plugin.PartyList.Length); ++i)
                if (Plugin.PartyList[i]?.GameObject is IPlayerCharacter { CurrentHp: > 0 } ally &&
                    ally.GameObjectId == target && (ally.StatusFlags & StatusFlags.Hostile) == 0) { party = true; break; }
            if (!party) return false;
        }
        if (!AllowsRangedPrequeue(row,target,
            manager->GetRecastTime(ActionType.Action,f.Reference)-manager->GetRecastTimeElapsed(ActionType.Action,f.Reference),
            Environment.TickCount64)) return false;
        var shared = manager->GetRecastGroup((int)ActionType.Action, f.Reference);
        var primary = manager->GetRecastGroup((int)ActionType.Action, row);
        var additional = manager->GetAdditionalRecastGroup(ActionType.Action, row);
        if (shared < 0 || primary != shared && additional != shared) return false;
        var specific = primary == shared ? additional : primary;
        var machinistTool = actor.ClassJob.RowId == 31 && XaiverMachinistToolChargeNative.IsTool(row);
        // Even a stopped recast timer is not charge proof for this tool family.
        // Require a positive native charge and exact shared group before either route.
        if (machinistTool && !XaiverMachinistToolChargeNative.HasUsableCharge(manager, row, actor.Level, shared)) return false;
        var sagePhlegma = actor.ClassJob.RowId == 40 && row is 24289 or 24307 or 24313;
        if (sagePhlegma && !SagePhlegmaCharge(manager, actor, data, shared, primary, additional)) return false;
        if (specific >= 0 && specific != shared)
        {
            var cooldown = manager->GetRecastGroupDetail(specific);
            if (cooldown == null || cooldown->IsActive && !machinistTool && !sagePhlegma) return false;
        }
        return manager->GetActionStatus(ActionType.Action, row, target, false) == 0;
    }

    // Read-only projection for candidate priority, not a send authorization.
    // An independently legal special action can win selection but the actual
    // TrySubmit gate still refuses to queue it; wait for the real handoff instead
    // of replacing it with a lower-priority ordinary filler.
    internal static unsafe bool RangedSelectionReady(ActionManager* manager, uint row, ulong target)
    {
        if (current is not { Open: true } f || f.ActorJob is not (23 or 38) ||
            manager == null || row == 0 ||
            Plugin.ObjectTable.LocalPlayer is not { CurrentHp: > 0 } actor || actor.IsCasting || !MatchesScope(f, actor) ||
            !Plugin.AllowsSkill(row) ||
            !Plugin.DataManager.GetExcelSheet<global::Lumina.Excel.Sheets.Action>().TryGetRow(row, out var data) ||
            data.RowId != row || data.ClassJobLevel > f.ActorLevel || data.IsPvP || data.IsRoleAction ||
            data.AffectsPosition || data.TargetArea || data.ActionCategory.RowId != 3 ||
            data.ClassJobCategory.RowId != (f.ActorJob == 23 ? 24u : 150u) &&
                !(f.ActorJob == 23 && data.ClassJobCategory.RowId == 50) ||
            XaiverLocalActionRows.Key(data) is null) return false;
        var shared = manager->GetRecastGroup((int)ActionType.Action, f.Reference);
        var primary = manager->GetRecastGroup((int)ActionType.Action, row);
        var additional = manager->GetAdditionalRecastGroup(ActionType.Action, row);
        if (shared < 0 || primary != shared && additional != shared) return false;
        var specific = primary == shared ? additional : primary;
        if (specific >= 0 && specific != shared)
        {
            var detail = manager->GetRecastGroupDetail(specific);
            if (detail == null || detail->IsActive) return false;
        }
        return manager->GetActionStatus(ActionType.Action, row, target, false) == 0;
    }

    internal static unsafe bool TrySubmit(ActionManager* manager, uint row, ulong target) =>
        current is not { Open: true } f || Ready(manager, row, target) && f.Receipt.TryMark();
}
