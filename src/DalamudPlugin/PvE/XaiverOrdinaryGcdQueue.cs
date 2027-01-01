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
    internal readonly record struct Frame(IPlayerCharacter Actor, ulong VisibleTarget, ulong Target,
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
            current = new(actor, Plugin.TargetManager.Target?.GameObjectId ?? 0, target.GameObjectId, receipt, 0, false,
                approach.Key.Job == actor.ClassJob.RowId && approach.Key.Level == actor.Level &&
                approach.Key.Actor == actor.GameObjectId && approach.Key.ActorAddress == actor.Address &&
                approach.Key.Target == target.GameObjectId && approach.Key.TargetAddress == target.Address
                    ? approach : default);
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

    internal static unsafe bool TryOpen(ActionManager* manager, uint reference)
    {
        if (current is not { } frame || manager == null || reference == 0) return false;
        var shared = manager->GetRecastGroup((int)ActionType.Action, reference);
        if (shared < 0) return false;
        var active = manager->IsRecastTimerActive(ActionType.Action, reference);
        var cycle = active ? manager->GetRecastTime(ActionType.Action, reference) : 0;
        var elapsed = active ? manager->GetRecastTimeElapsed(ActionType.Action, reference) : 0;
        frame.Receipt.Observe(frame.Actor.GameObjectId, frame.Actor.ClassJob.RowId, shared, active, elapsed);
        if (frame.Receipt.Attempted || !active || !XaiverGcdQueueTiming.InWindow(cycle, elapsed, Plugin.GcdQueueAheadSeconds) ||
            !XaiverDrkNativeGcdQueue.StableUntilHandoff(manager->Combo.Timer, cycle - elapsed) ||
            XaiverTankRuntimeDiagnostics.BusyReason(manager, frame.Actor, Environment.TickCount64) is not null) return false;
        current = frame with { Reference = reference, Open = true };
        return true;
    }

    internal static unsafe bool Ready(ActionManager* manager, uint row, ulong target)
    {
        if (current is not { Open: true } f || manager == null || row == 0 || f.Receipt.Attempted ||
            !Plugin.ClientState.IsLoggedIn || Plugin.ClientState.IsPvP || Plugin.Transitioning || Plugin.ViewingCutscene ||
            Plugin.IsTraining || Plugin.IsTeachingProbe || !Plugin.Condition[ConditionFlag.InCombat] || Plugin.Condition[ConditionFlag.Unconscious] ||
            Plugin.ObjectTable.LocalPlayer is not { CurrentHp: > 0 } actor || actor.GameObjectId != f.Actor.GameObjectId ||
            actor.ClassJob.RowId != f.Actor.ClassJob.RowId || actor.IsCasting || actor.Address == 0 ||
            (Plugin.TargetManager.Target?.GameObjectId ?? 0) != f.VisibleTarget ||
            XaiverTankRuntimeDiagnostics.BusyReason(manager, actor, Environment.TickCount64) is not null ||
            !manager->IsRecastTimerActive(ActionType.Action, f.Reference) ||
            !XaiverGcdQueueTiming.InWindow(manager->GetRecastTime(ActionType.Action, f.Reference),
                manager->GetRecastTimeElapsed(ActionType.Action, f.Reference), Plugin.GcdQueueAheadSeconds)) return false;
        var rules = XaiverRotationEngine.FindPve(actor.ClassJob.RowId);
        if (rules == null || !Plugin.DataManager.GetExcelSheet<global::Lumina.Excel.Sheets.Action>().TryGetRow(row, out var data) ||
            data.RowId != row || data.ClassJob.RowId != actor.ClassJob.RowId && data.ClassJob.RowId != rules.BaseJobRow ||
            data.ClassJobLevel > actor.Level || data.IsPvP || !data.IsPlayerAction || data.IsRoleAction ||
            data.AffectsPosition || data.TargetArea || data.ActionCategory.RowId is not (2 or 3) ||
            XaiverLocalActionRows.Key(data) is not { } key || !rules.ActionNames.Contains(key) || !OrdinaryKey(key) ||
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
        if (specific >= 0 && specific != shared)
        {
            var cooldown = manager->GetRecastGroupDetail(specific);
            if (cooldown == null || cooldown->IsActive && !machinistTool) return false;
        }
        return manager->GetActionStatus(ActionType.Action, row, target, false) == 0;
    }

    internal static unsafe bool TrySubmit(ActionManager* manager, uint row, ulong target) =>
        current is not { Open: true } f || Ready(manager, row, target) && f.Receipt.TryMark();
}
