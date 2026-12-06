using System.Collections.Generic;
using Dalamud.Game;
using Lumina.Excel.Sheets;

namespace Xaiver.Dalamud;

internal static class XaiverMachinistMedicine
{
    // Exact Global Item rows, strongest to weakest. Localized UI labels are not used.
    private static readonly (uint Row, string Name)[] DexterityMedicine =
    [
        (49235, "Grade 4 Gemdraught of Dexterity"), (45996, "Grade 3 Gemdraught of Dexterity"),
        (44163, "Grade 2 Gemdraught of Dexterity"), (44158, "Grade 1 Gemdraught of Dexterity"),
    ];

    internal static IEnumerable<uint> AvailableRows()
    {
        var sheet = Plugin.DataManager.GetExcelSheet<Item>(ClientLanguage.English);
        foreach (var (row, expected) in DexterityMedicine)
            if (sheet.TryGetRow(row, out var item) && item.Name.ToString() == expected)
                yield return row;
    }
}
