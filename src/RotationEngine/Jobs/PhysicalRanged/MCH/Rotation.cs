namespace XaiverRotation.Engine;

#region PvE

/// <summary>
/// Separate GCD and oGCD semantic output lanes, analogous to documented ACR
/// coordinator responsibilities. The existing planner remains the policy source.
/// No game SDK, action identifier lookup or memory access is performed.
/// </summary>
public sealed class XaiverMachinistSemanticRotation : IXaiverSemanticRotation
{
    private readonly XaiverMachinistPlanner planner = new();

    public string Name => "Xaiver MCH";
    public string Job => "MCH";

    public XaiverSemanticRotationEvaluation Evaluate(
        XaiverMachinistState state, XaiverMachinistOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        var plan = planner.Evaluate(state, options);
        var decisions = Array.AsReadOnly(new[]
        {
            new XaiverSemanticDecision(XaiverDecisionLane.Gcd, plan.GcdIntent,
                plan.GcdIntent != XaiverMachinistIntent.None, plan.GcdReason),
            new XaiverSemanticDecision(XaiverDecisionLane.OffGcd, plan.OgcdIntent,
                plan.OgcdIntent != XaiverMachinistIntent.None, plan.OgcdReason),
            new XaiverSemanticDecision(XaiverDecisionLane.OffGcd, plan.AdditionalOgcdIntent,
                plan.AdditionalOgcdIntent != XaiverMachinistIntent.None, plan.AdditionalOgcdReason)
        });
        return new XaiverSemanticRotationEvaluation(Name, Job, plan.UseAoEMode,
            plan.GcdIntent, plan.PreparedToolIntent, plan.OgcdIntent,
            plan.AdditionalOgcdIntent, decisions);
    }
}

public static partial class XaiverRotationEngine
{
    private static JobRotation BuildMCHRotation() => Job(
        31, "MCH", XaiverPveAdapterKind.Machinist, 31,
        [
        "Split Shot", "Slug Shot", "Clean Shot", "Heated Split Shot", "Heated Slug Shot",
        "Heated Clean Shot", "Heat Blast", "Blazing Shot", "Hypercharge", "Drill",
        "Hot Shot", "Air Anchor", "Rook Autoturret", "Automaton Queen",
        "Gauss Round", "Ricochet",
        "Wildfire", "Spread Shot", "Scattergun", "Auto Crossbow", "Bioblaster",
        "Chain Saw", "Excavator", "Double Check", "Checkmate", "Reassemble", "Barrel Stabilizer", "Full Metal Field", "Tactician"
    ], XaiverPvpPractice.BuildMCHPvP());
}

#endregion

#region PvP Offline

public sealed partial class XaiverPvpPractice
{
    internal static JobRules BuildMCHPvP() => new(
        Job("Analysis", "Drill", "Air Anchor", "Guard", "Blast Charge",
            Focus.Chain, "分析前先確認後續鑽頭來得及接，不在防禦時空耗起手。", delay: 1, safety: 72, reuse: 6),
        new("熱量", "分析生效", 55, 50, 23, Slot.Ogcd, Slot.Gcd, Slot.Gcd));
}

#endregion
