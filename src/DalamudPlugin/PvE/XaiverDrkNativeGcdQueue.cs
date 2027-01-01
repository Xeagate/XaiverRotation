using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Game.ClientState.Objects.Types;
using FFXIVClientStructs.FFXIV.Client.Game;
using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

// Start with the exact level-70 DRK GCD rows from the existing planner.
// RSR/AE submit within the native queue window; Xaiver has a configurable
// 0–500ms lead, default 350ms. Never write native timers/queue.
internal static class XaiverDrkNativeGcdQueue
{
    private const uint ClockRow = 3617;
    private const ulong Self = 0xE0000000;

    internal static bool InWindow(float cycle, float elapsed, float aheadSeconds) =>
        XaiverGcdQueueTiming.InWindow(cycle, elapsed, aheadSeconds);

    internal static bool StableUntilHandoff(float seconds, float remaining) =>
        float.IsFinite(seconds) && (seconds <= 0 || seconds > remaining + .10f);

    internal static unsafe bool Ready(ActionManager* manager, IPlayerCharacter? actor, uint reference,
        uint row, ulong target, long now, float aheadSeconds)
    {
        if (manager == null || actor == null || actor.ClassJob.RowId != 32 || actor.Level != 70 ||
            actor.CurrentHp == 0 || actor.Address == 0 || actor.IsCasting || reference != ClockRow ||
            !Plugin.ClientState.IsLoggedIn || Plugin.ClientState.IsPvP || Plugin.Transitioning ||
            Plugin.ViewingCutscene || Plugin.IsTraining || Plugin.IsTeachingProbe ||
            !Plugin.Condition[ConditionFlag.InCombat] || Plugin.Condition[ConditionFlag.Unconscious] ||
            XaiverTankRuntimeDiagnostics.BusyReason(manager, actor, now) is not null ||
            !manager->IsRecastTimerActive(ActionType.Action, reference) ||
            !InWindow(manager->GetRecastTime(ActionType.Action, reference), manager->GetRecastTimeElapsed(ActionType.Action, reference), aheadSeconds))
            return false;
        // Exact known, instantaneous GCD identity. No burst ability, ground target, movement or unknown adjusted row.
        var shape = row switch
        {
            3617 => ("Hard Slash", false, false), 3623 => ("Syphon Strike", false, false),
            3632 => ("Souleater", false, false), 7392 => ("Bloodspiller", false, false),
            3624 => ("Unmend", false, true), 3621 => ("Unleash", true, true),
            16468 => ("Stalwart Soul", true, true), 7391 => ("Quietus", true, false),
            _ => ("", false, false)
        };
        if (shape.Item1.Length == 0 || !Plugin.DataManager.GetExcelSheet<global::Lumina.Excel.Sheets.Action>().TryGetRow(row, out var data) ||
            data.RowId != row || data.ClassJobCategory.RowId != 98 || data.ClassJobLevel > actor.Level ||
            data.IsPvP || !data.IsPlayerAction || data.IsRoleAction || data.AffectsPosition || data.TargetArea || data.Cast100ms != 0 ||
            data.ActionCategory.RowId != (shape.Item3 ? 2u : 3u) || XaiverLocalActionRows.Key(data) != shape.Item1 ||
            manager->GetAdjustedActionId(row) != row || !Plugin.AllowsSkill(row)) return false;
        if (shape.Item2)
        {
            if (!data.CanTargetSelf || target != Self && target != actor.GameObjectId) return false;
        }
        else if (!data.CanTargetHostile || target is 0 or Self ||
            Plugin.ObjectTable.SearchById(target) is not IBattleNpc { Address: not 0, CurrentHp: > 0 } enemy ||
            !XaiverPveTarget.CanDamage(enemy) || !XaiverNativeHostileRange.Allows(row, target)) return false;
        if (!XaiverOrdinaryGcdQueue.AllowsRangedPrequeue(row,target,
            manager->GetRecastTime(ActionType.Action,reference)-manager->GetRecastTimeElapsed(ActionType.Action,reference),now)) return false;
        // Only the observed common recast may be ignored during candidate readiness.
        // Every independent action recast remains authoritative; UseAction still decides whether it can queue.
        var shared = manager->GetRecastGroup((int)ActionType.Action, reference);
        var primary = manager->GetRecastGroup((int)ActionType.Action, row);
        var additional = manager->GetAdditionalRecastGroup(ActionType.Action, row);
        if (shared < 0 || primary != shared && additional != shared) return false;
        var specific = primary == shared ? additional : primary;
        if (specific >= 0 && specific != shared)
        {
            var cooldown = manager->GetRecastGroupDetail(specific);
            if (cooldown == null || cooldown->IsActive) return false;
        }
        return manager->GetActionStatus(ActionType.Action, row, target, false) == 0;
    }
}

// A prequeue attempt is not a confirmed GCD. Never reserve multiple attempts for the same old cycle.
internal sealed class XaiverDrkGcdQueueCycle
{
    internal bool Attempted { get; private set; }
    internal void Reset() => Attempted = false;
    internal bool TryMark()
    {
        if (Attempted) return false;
        Attempted = true;
        return true;
    }
}
