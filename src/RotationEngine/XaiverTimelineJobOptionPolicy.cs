namespace XaiverRotation.Engine;

public static class XaiverTimelineJobOptionPolicy
{
    // The overlay and solver share the same option choice for a skill family.
    public static bool EffectiveSkill(IReadOnlyList<XaiverTimelineJobOption> applied,
        uint row, bool baseline, Func<string, uint, bool> containsRow)
    {
        if (row == 0) return baseline;
        for (int i = applied.Count - 1; i >= 0; i--)
            if (containsRow(applied[i].Key, row)) return applied[i].Enabled;
        return baseline;
    }
}
