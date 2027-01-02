namespace XaiverRotation.Engine;

/// <summary>Only the six melee floating windows exchange the existing two common cells.</summary>
public static class XaiverMeleeCombatOverlayLayout
{
    public static bool Supported(uint job) => job is 20 or 22 or 30 or 34 or 39 or 41;
    public static void SwapCommonSlots<T>(uint job,List<T> cells)
    {
        if(!Supported(job)||cells.Count<6)return;
        (cells[2],cells[5])=(cells[5],cells[2]);
    }
}
