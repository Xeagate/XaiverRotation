namespace XaiverRotation.Engine;

/// <summary>Lower scheduling overhead without relaxing any native action gate.</summary>
public static class XaiverViperTiming
{
    public const int CandidatePollMilliseconds = 16;
    public const int AfterAcceptedMilliseconds = 70;

    public static bool UseSingleWeave(int tribute, string? recentWeaponskill, float? measuredSpecialCycle) =>
        tribute > 0 ||
        recentWeaponskill is "First Generation" or "Second Generation" or "Third Generation" or "Fourth Generation" ||
        measuredSpecialCycle is float cycle && float.IsFinite(cycle) && cycle > 0 && XaiverWeaveBudget.IsShortCycle(cycle);

    public static string? ExpectedGeneration(int level, int tribute, byte dreadStage, bool reawakened)
    {
        if (!reawakened) return null;
        var expected = XaiverMeleeLivePolicy.ViperTributeAction(level, tribute);
        return (dreadStage, expected) is (7, "First Generation") or (8, "Second Generation") or
            (9, "Third Generation") or (10, "Fourth Generation") || expected == "Ouroboros" ? expected : null;
    }

    // Parents confirmed by the official Viper guide. When Reawakened, AoE
    // and single-target parent buttons both lead to the same targeted action.
    public static (string? Primary, string? Alternate) GenerationRoots(string expected) => expected switch
    {
        "First Generation" => ("Steel Fangs", "Steel Maw"),
        "Second Generation" => ("Reaving Fangs", "Reaving Maw"),
        "Third Generation" => ("Hunter's Coil", "Hunter's Den"),
        "Fourth Generation" => ("Swiftskin's Coil", "Swiftskin's Den"),
        "Ouroboros" => ("Reawaken", null),
        _ => (null, null),
    };
}
