namespace XaiverRotation.Engine;

/// <summary>Only the non-moving RDM damage ability, reserving one charge of its manual backstep.</summary>
public static class XaiverRedMageEngagementPolicy
{
    public const uint Row = 16527, ManualBackstepRow = 7515;
    public static bool MaySpend(uint job, uint level, bool enabled, bool weave, bool safe,
        float distance, uint adjusted, int group, int manualGroup,
        uint max, uint manualMax, uint charges, uint manualCharges) =>
        job == 35 && level >= 40 && enabled && weave && safe &&
        float.IsFinite(distance) && distance <= 3 &&
        adjusted == Row && group >= 0 && group == manualGroup &&
        max == 2 && manualMax == 2 && charges == 2 && manualCharges == 2;
}
