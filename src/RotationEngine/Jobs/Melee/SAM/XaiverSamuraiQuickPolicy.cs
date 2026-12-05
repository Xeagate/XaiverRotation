namespace XaiverRotation.Engine;

[Flags]
public enum XaiverSamuraiQuickOption
{
    None = 0, No120 = 1, ImmediateRepeat = 2, DelayRepeat = 4, DelayShoha = 8,
    SpendResources = 16, BufferCombo = 32, AoeQuickIaijutsu = 64,
}

/// <summary>Opt-in priorities applied before native readiness checks; defaults preserve the base solver.</summary>
public static class XaiverSamuraiQuickPolicy
{
    public static bool Has(this XaiverSamuraiQuickOption options, XaiverSamuraiQuickOption flag) => (options & flag) != 0;

    public static XaiverSamuraiQuickOption Toggle(XaiverSamuraiQuickOption options, XaiverSamuraiQuickOption flag)
    {
        var next = options ^ flag;
        if (next.Has(flag) && flag == XaiverSamuraiQuickOption.ImmediateRepeat)
            next &= ~XaiverSamuraiQuickOption.DelayRepeat;
        if (next.Has(flag) && flag == XaiverSamuraiQuickOption.DelayRepeat)
            next &= ~XaiverSamuraiQuickOption.ImmediateRepeat;
        return next;
    }

    public static bool CanBuffer(XaiverSamuraiQuickOption options, bool area, bool pendingRepeat,
        bool grantsNewSen, float comboSeconds, float ogiSeconds, float gcdSeconds) =>
        options.Has(XaiverSamuraiQuickOption.BufferCombo) && !area && !pendingRepeat && grantsNewSen &&
        float.IsFinite(gcdSeconds) && gcdSeconds > 0 && comboSeconds > 0 && comboSeconds <= gcdSeconds + .2f &&
        (ogiSeconds == 0 || ogiSeconds > gcdSeconds + .25f);
}
