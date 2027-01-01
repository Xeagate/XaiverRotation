using System.Collections.Generic;
using Dalamud.Game;
using Lumina.Excel.Sheets;
using FFXIVClientStructs.FFXIV.Client.Game;
using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

internal static class XaiverMachinistMedicine
{
    internal static IEnumerable<uint> AvailableRows(uint job, uint? timelineItem = null)
    {
        // A V5 timeline action owns its item selection, independent of the saved
        // medicine checkbox and item dictionary. Retain the actual effective
        // burst disable and native item-name/stat guards.
        if (timelineItem is uint explicitRow)
        {
            if(explicitRow is >0 and <1_000_000 &&
                XaiverBurstMedicineChoice.AllowsAutomatic(job,Plugin.CombatOptionsFor(job),true) &&
                Plugin.DataManager.GetExcelSheet<Item>(ClientLanguage.English).TryGetRow(explicitRow,out var timelineRow) &&
                XaiverBurstMedicineChoice.ItemStat(timelineRow.Name.ToString())==XaiverBurstMedicineChoice.JobStat(job))
                yield return explicitRow;
            yield break;
        }
        var config = Plugin.GetBurstMedicineConfiguration();
        if (config is null) yield break;
        var enabled = IsAutomaticEnabled(job, config);
        var sheet = Plugin.DataManager.GetExcelSheet<Item>(ClientLanguage.English);
        var selected = XaiverBurstMedicineChoice.ResolveAutomatic(job, config.BurstMedicineChoices, enabled,
            row => sheet.TryGetRow(row, out var item) ? item.Name.ToString() : null);
        if (selected is { } row) yield return row;
    }

    // Check the actual effective 120 option, then check the independent saved
    // medicine toggle as well as any effective quick-option disable.
    internal static bool IsAutomaticEnabled(uint job, Configuration config) =>
        XaiverBurstMedicineChoice.AllowsAutomatic(job, config.CombatOptionsFor(job), IsOverlayEnabled(job, config)) &&
        XaiverBurstMedicineChoice.AllowsAutomatic(job, Plugin.CombatOptionsFor(job), true) &&
        (job != 31 || (Plugin.MachinistQuickOptions & XaiverMachinistQuickOption.BurstMedicine) != 0) &&
        (job != 23 || (Plugin.BardQuickOptions & XaiverBardQuickOption.BurstMedicine) != 0);

    internal static bool IsOverlayEnabled(uint job, Configuration config) => job switch
        {
            31 => (config.MachinistQuickOptions & XaiverMachinistQuickOption.BurstMedicine) != 0,
            23 => (config.BardQuickOptions & XaiverBardQuickOption.BurstMedicine) != 0,
            _ => XaiverMedicineEffects.For(job) is not null && config.ObservedMedicineJobs?.Contains(job) == true,
        };

    internal static Dictionary<XaiverPotionStat, List<(uint Row, string Name)>> Options()
    {
        var output = new Dictionary<XaiverPotionStat, List<(uint, string)>>();
        foreach (var item in Plugin.DataManager.GetExcelSheet<Item>(ClientLanguage.English))
        {
            if (item.RowId is 0 or >= 1_000_000) continue;
            var english = item.Name.ToString();
            if (XaiverBurstMedicineChoice.ItemStat(english) is not { } stat) continue;
            if (!output.TryGetValue(stat, out var list)) output[stat] = list = new();
            list.Add((item.RowId, DisplayName(item.RowId) ?? english));
        }
        foreach (var list in output.Values) list.Sort((left, right) => right.Item1.CompareTo(left.Item1));
        return output;
    }

    internal static unsafe string Describe(uint job)
    {
        var config = Plugin.GetBurstMedicineConfiguration();
        var sheet = Plugin.DataManager.GetExcelSheet<Item>(ClientLanguage.English);
        var selected = XaiverBurstMedicineChoice.Resolve(job, config?.BurstMedicineChoices, true,
            row => sheet.TryGetRow(row, out var item) ? item.Name.ToString() : null);
        if (selected is not { } row) return "指定藥品：未選。";
        var inventory = InventoryManager.Instance();
        var suffix = inventory != null && inventory->GetInventoryItemCount(row, true) <= 0 &&
            inventory->GetInventoryItemCount(row, false) <= 0 ? "（缺貨）" : "";
        return $"指定藥品：{DisplayName(row) ?? row.ToString()}{suffix}。";
    }

    internal static string? DisplayName(uint row) =>
        Plugin.DataManager.GetExcelSheet<Item>().TryGetRow(row, out var item) ? item.Name.ToString() : null;
}
