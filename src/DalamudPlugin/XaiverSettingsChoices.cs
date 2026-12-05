using System;
using Dalamud.Bindings.ImGui;
using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

internal static class XaiverSettingsChoices
{
    private static readonly (XaiverTargetPriority Value, string Label)[] Priorities =
    [
        (XaiverTargetPriority.HighestHp, "血量最高"),
        (XaiverTargetPriority.LowestHp, "血量最低"),
        (XaiverTargetPriority.HighestHpPercent, "生命％最高"),
        (XaiverTargetPriority.LowestHpPercent, "生命％最低"),
    ];

    internal static ReadOnlySpan<(XaiverTargetPriority Value, string Label)> AutoTargetChoices => Priorities;

    internal static bool TargetPriority(string id, ref XaiverTargetPriority? selected, bool allowInherit,
        XaiverAutoTargetOptions options = XaiverAutoTargetOptions.All)
    {
        var label = "跟隨插件設定";
        foreach (var row in Priorities)
            if (row.Value == selected) label = row.Label;
        ImGui.SetNextItemWidth(-1);
        if (!ImGui.BeginCombo(id, label)) return false;
        try
        {
            if (allowInherit && ImGui.Selectable("跟隨插件設定", selected is null) && selected is not null)
            {
                selected = null;
                return true;
            }
            foreach (var row in Priorities)
                if (XaiverAutoTargetPolicy.Allows(options, row.Value) && ImGui.Selectable(row.Label, row.Value == selected) && row.Value != selected)
                {
                    selected = row.Value;
                    return true;
                }
            return false;
        }
        finally { ImGui.EndCombo(); }
    }
}
