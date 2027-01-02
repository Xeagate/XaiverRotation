namespace XaiverRotation.Engine;

/// <summary>Lower scheduling overhead without relaxing any native action gate.</summary>
public static class XaiverViperTiming
{
    public const int CandidatePollMilliseconds = 16;
    public const int AfterAcceptedMilliseconds = 40;
    public const int AfterAcceptedWeaveMilliseconds = 20;

    // Generations, Coils and Uncoiled Fury use independent native recasts.
    // A shorter starter proxy must not invent extra time or hide a real second weave.
    public static float NativeWeaveRemaining(float proxyRemaining, float exactRemaining) =>
        float.IsFinite(exactRemaining) && exactRemaining > 0 ? exactRemaining : proxyRemaining;

    public static bool MayUseFiveYalmFollowup(byte stage, bool reawakened, float distance, bool engaged) =>
        engaged && (stage is 1 or 7 && !reawakened || stage is >= 3 and <= 6 && reawakened) &&
        float.IsFinite(distance) && distance is > 0 and <= 5;

    // Only the confirmed two-twin windows may use two slots when the base-clock
    // proxy is short. Actual remaining time and the native lock still limit each use.
    public static bool CanUseTwinWeave(byte stage, string? recentWeaponskill, float? measuredCycle,
        bool sameTarget, int used, float remaining, float animationLock) =>
        sameTarget && XaiverViperProcPolicy.OpensTwinStage(recentWeaponskill, stage) &&
        measuredCycle is >= 1.95f and <= 4f &&
        XaiverWeaveBudget.CanWeave(used, remaining, shortGcd: false, animationLock);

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

    // Only the static skill switches/known rows are checked before Reawaken.
    // The future morphs cannot be queried for readiness before their native step.
    public static bool CanBeginGenerationRoute(int level, Func<string, string, bool> allowsPair)
    {
        if (level is < 90 or > 100) return false;
        for (var tribute = level >= 96 ? 5 : 4; tribute > 0; tribute--)
        {
            if (XaiverMeleeLivePolicy.ViperTributeAction(level, tribute) is not { } expected) return false;
            var (primary, alternate) = GenerationRoots(expected);
            if (!(primary is not null && allowsPair(primary, expected) ||
                alternate is not null && allowsPair(alternate, expected))) return false;
        }
        return true;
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
