namespace XaiverRotation.Engine;

/// <summary>Verified player Action rows. Other rows with the same English name are not interchangeable.</summary>
public static class XaiverMachinistActionRows
{
    public const uint StarterRow = 2866;
    public const uint PlayerCategory = 96;
    private static readonly IReadOnlyDictionary<uint, string> Names = new Dictionary<uint, string>
    {
        [StarterRow] = "Split Shot", [2868] = "Slug Shot", [2873] = "Clean Shot",
        [7411] = "Heated Split Shot", [7412] = "Heated Slug Shot", [7413] = "Heated Clean Shot",
        [7410] = "Heat Blast", [36978] = "Blazing Shot", [17209] = "Hypercharge",
        [16498] = "Drill", [2872] = "Hot Shot", [16500] = "Air Anchor",
        [2864] = "Rook Autoturret", [16501] = "Automaton Queen", [2874] = "Gauss Round", [2890] = "Ricochet",
        [2878] = "Wildfire", [2870] = "Spread Shot", [25786] = "Scattergun", [16497] = "Auto Crossbow",
        [16499] = "Bioblaster", [25788] = "Chain Saw", [36981] = "Excavator",
        [36979] = "Double Check", [36980] = "Checkmate", [2876] = "Reassemble",
        [7414] = "Barrel Stabilizer", [36982] = "Full Metal Field", [XaiverMachinistLivePolicy.TacticianRow] = "Tactician"
    };

    public static bool Matches(uint row, string name, uint job, uint category, bool isPvp) =>
        !isPvp && category == PlayerCategory && job is 0 or 31 &&
        Names.TryGetValue(row, out var expected) && expected.Equals(name, StringComparison.Ordinal);

    public static bool HasStarter(IReadOnlyDictionary<string, uint> verified) =>
        verified.TryGetValue("Split Shot", out var starter) && starter == StarterRow;

    public static bool IsAdjustedFamily(uint root, uint upgrade, uint observed) =>
        root != 0 && observed != 0 && (observed == root || observed == upgrade);
}
