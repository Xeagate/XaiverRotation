namespace XaiverRotation.Engine;

public enum XaiverMedicineStart { Opening = 0, SecondBurst = 1 }

public readonly record struct XaiverMedicineEffect(uint Status, uint Action, int MinimumLevel, float Duration);

public static class XaiverMedicineEffects
{
    // Only verified self-sourced, 120s job-specific effects; never a generic raid buff.
    public static XaiverMedicineEffect? For(uint job) => job switch
    {
        27 => new(2703, 25801, 66, 20), // Searing Light
        35 => new(1239, 7520, 58, 20),  // Embolden
        42 => new(3685, 34675, 70, 20), // Starry Muse
        _ => null,
    };
}

/// <summary>Counts real, self-sourced burst effects, never a pull-time modulo. A lost
/// observation makes ordinal timing unknown until the next fresh encounter.</summary>
public sealed class XaiverObservedMedicineWindow
{
    private const long MaximumObservationGapMs = 10_000;
    private const long MinimumDistinctWindowMs = 60_000;
    private long lastObservation = -1, onset = -1;
    private int ordinal, acceptedOrdinal;
    private bool known, active, seenInactive;

    public int Ordinal => known ? ordinal : 0;

    public void Reset(bool freshPull)
    {
        known = freshPull;
        active = seenInactive = false;
        ordinal = acceptedOrdinal = 0;
        lastObservation = onset = -1;
    }

    // Zero means a verified absent effect. Negative/non-finite/out-of-range is unknown.
    public void Observe(long now, float remaining, float duration)
    {
        if (!known) return;
        if (now < 0 || !float.IsFinite(duration) || duration is <= 0 or > 60 ||
            !float.IsFinite(remaining) || remaining < 0 || remaining > duration + .5f ||
            lastObservation >= 0 && (now < lastObservation || now - lastObservation > MaximumObservationGapMs))
        {
            known = active = false;
            return;
        }
        lastObservation = now;
        if (remaining == 0)
        {
            active = false;
            seenInactive = true;
            return;
        }
        if (active) return;
        // A pre-existing effect on attach is not an observed first window.
        if (!seenInactive)
        {
            known = false;
            return;
        }
        active = true;
        var observedOnset = Math.Max(0, now - (long)(Math.Max(0f, duration - remaining) * 1000));
        // A short snapshot disappearance is not a new 120-second burst.
        if (onset >= 0 && observedOnset - onset < MinimumDistinctWindowMs) return;
        onset = observedOnset;
        ordinal++;
    }

    public bool MayAttempt(long now, float remaining, float duration, XaiverMedicineStart mode,
        bool enabled, bool legalWeave, bool itemReady)
        => known && active && ordinal > 0 && ordinal != acceptedOrdinal &&
           (mode == XaiverMedicineStart.Opening || mode == XaiverMedicineStart.SecondBurst && ordinal >= 2) &&
           enabled && legalWeave && itemReady && now >= onset && now - onset <= 4_000 &&
           float.IsFinite(remaining) && float.IsFinite(duration) && remaining >= duration - 4f && remaining <= duration + .5f;

    public void Accepted() { if (known && active) acceptedOrdinal = ordinal; }
}
