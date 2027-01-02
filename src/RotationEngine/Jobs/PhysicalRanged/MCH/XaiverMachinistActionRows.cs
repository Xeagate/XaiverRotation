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

    // The live submission guard uses the resolved player row, not the forecast
    // producer or an optimistic pet-use acknowledgement. Combo bonuses use
    // the native predecessor and require a still-live combo.
    public static bool WouldOverflowBattery(int observedBattery, uint row, float comboRemaining, uint previousComboRow)
    {
        var gain = row switch
        {
            2872 or 16500 or 25788 or 36981 => 20, // Hot Shot, Air Anchor, Chain Saw, Excavator
            2873 when comboRemaining > 0 && previousComboRow is 2868 or 7412 => 10, // Clean Shot
            7413 when comboRemaining > 0 && previousComboRow == 7412 => 10, // Heated Clean Shot
            _ => 0
        };
        return gain > 0 && observedBattery + gain > 100;
    }

    // No speculative robot debit. If a real active/disabled robot cannot accept another
    // summon, do not permanently suppress otherwise legal damage and combo progress.
    public static bool ShouldBlockBatteryProducer(int observedBattery, uint row, float comboRemaining,
        uint previousComboRow, bool knownRobotUnavailable, bool pendingRobotReceipt) =>
        WouldOverflowBattery(observedBattery, row, comboRemaining, previousComboRow) &&
        (!knownRobotUnavailable || pendingRobotReceipt);

    public static bool HasStarter(IReadOnlyDictionary<string, uint> verified) =>
        verified.TryGetValue("Split Shot", out var starter) && starter == StarterRow;

    public static bool IsAdjustedFamily(uint root, uint upgrade, uint observed) =>
        root != 0 && observed != 0 && (observed == root || observed == upgrade);
}
