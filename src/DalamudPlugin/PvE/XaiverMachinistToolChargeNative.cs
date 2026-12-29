using FFXIVClientStructs.FFXIV.Client.Game;

namespace Xaiver.Dalamud;

// Drill and Bioblaster share one tool recast. Read the actual synced-charge
// state; never infer a charge from elapsed recast or the other row.
internal static unsafe class XaiverMachinistToolChargeNative
{
    internal const uint Drill = 16498, Bioblaster = 16499;
    internal static bool IsTool(uint row) => row is Drill or Bioblaster;

    internal static bool TryRead(ActionManager* manager, uint row, uint level, int shared, out int current, out int maximum)
    {
        current = maximum = 0;
        if (manager == null || shared < 0 || !IsTool(row) ||
            level < (row == Drill ? 58u : 72u) || manager->GetAdjustedActionId(row) != row)
            return false;
        var specific = Specific(manager, row, shared);
        if (specific < 0 || manager->GetRecastGroupDetail(specific) == null) return false;
        if (level >= 72 && (manager->GetAdjustedActionId(Drill) != Drill ||
            manager->GetAdjustedActionId(Bioblaster) != Bioblaster ||
            Specific(manager, row == Drill ? Bioblaster : Drill, shared) != specific)) return false;
        maximum = (int)ActionManager.GetMaxCharges(row, level);
        if (maximum != (level >= 94 ? 2 : 1)) return false;
        current = (int)manager->GetCurrentCharges(row);
        return current >= 0 && current <= maximum;
    }

    private static int Specific(ActionManager* manager, uint row, int shared)
    {
        var primary = manager->GetRecastGroup((int)ActionType.Action, row);
        var additional = manager->GetAdditionalRecastGroup(ActionType.Action, row);
        if (primary == shared && additional >= 0 && additional != shared) return additional;
        if (additional == shared && primary >= 0 && primary != shared) return primary;
        return -1;
    }

    internal static bool HasUsableCharge(ActionManager* manager, uint row, uint level, int shared) =>
        TryRead(manager, row, level, shared, out var current, out _) && current > 0;
}
