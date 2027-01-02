namespace XaiverRotation.Engine;

/// <summary>Move the existing damage-job primary party mitigation control to row 3 column 3.</summary>
public static class XaiverPartyMitigationOverlayLayout
{
    public const int PrimarySlot = 8;
    public static bool Supported(uint job) => job is 20 or 22 or 30 or 34 or 39 or 41 or 23 or 31 or 38 or 25 or 27 or 35 or 42;
    public static void Place<T>(uint job,List<T> cells,int primaryIndex,Func<T> empty)
    {
        if(!Supported(job)||primaryIndex<0||primaryIndex>=cells.Count)return;
        while(cells.Count<=PrimarySlot)cells.Add(empty());
        (cells[primaryIndex],cells[PrimarySlot])=(cells[PrimarySlot],cells[primaryIndex]);
    }
}
