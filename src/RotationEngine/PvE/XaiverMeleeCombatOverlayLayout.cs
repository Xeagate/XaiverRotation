namespace XaiverRotation.Engine;

/// <summary>Only the six melee floating windows arrange their existing common cells.</summary>
public static class XaiverMeleeCombatOverlayLayout
{
    public static bool Supported(uint job) => job is 20 or 22 or 30 or 34 or 39 or 41;
    public static void SwapCommonSlots<T>(uint job,List<T> cells)
    {
        if(!Supported(job)||cells.Count<6)return;
        // Preserve .472's group toggle in row 1 column 3. The latest
        // layout request exchanges Second Wind and the existing primary
        // ranged control in row 2 columns 2/3, without touching other cells.
        (cells[2],cells[5])=(cells[5],cells[2]);
        (cells[4],cells[5])=(cells[5],cells[4]);
    }
}
