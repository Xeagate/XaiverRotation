namespace XaiverRotation.Engine;

/// <summary>Visible linked PLD subcontrols; use the same saved action families as the planner.</summary>
public static class XaiverPaladinBurstOverlay
{
    public const int StartCell = 12; // zero-based: row 5, column 1 in the three-column overlay
    public static void Place<T>(List<T> cells,Func<T> empty,T fight,T magic)
    {
        while(cells.Count<StartCell) cells.Add(empty());
        cells.Insert(StartCell,fight);
        cells.Insert(StartCell+1,magic);
    }
    public static uint[] Family(bool magic) => magic ? [7383,36921] : [20];
    public static bool IsFamily(uint row) => row is 20 or 7383 or 36921;
    public static uint EffectiveRow(bool magic,uint level) => magic
        ? level >= 96 ? 36921u : level >= 68 ? 7383u : 0u
        : level >= 2 ? 20u : 0u;
    public static string Label(bool magic,uint level) => magic
        ? level >= 96 ? "Imperator" : "Requiescat" : "Fight or Flight";

    // The native PLD magic branch uses the learned/root row and adjusted row;
    // below the upgrade, the unavailable higher row cannot disable the learned action.
    public static bool IndividualPreference(bool magic,uint level,Func<uint,bool> allowed)
    {
        var row=EffectiveRow(magic,level);
        return row != 0 && allowed(row) && (!magic || row == 7383 || allowed(7383));
    }

    public static bool Effective(bool magic,uint level,bool master,Func<uint,bool> allowed) =>
        master && IndividualPreference(magic,level,allowed);
}
