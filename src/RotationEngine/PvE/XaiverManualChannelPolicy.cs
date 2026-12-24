namespace XaiverRotation.Engine;

/// <summary>Preserve an explicitly observed local player's manual PvE channel.</summary>
public static class XaiverManualChannelPolicy
{
    public static uint StatusFor(uint job) => job switch
    {
        19 => 1175, // Passage of Arms
        33 => 848,  // Collective Unconscious
        34 => 1231, // Meditate
        31 => 1205, // Flamethrower
        38 => 1827, // Improvisation
        _ => 0,
    };

    public static bool Active(uint job, uint status, uint source, uint self, float remaining) =>
        self != 0 && source == self && status != 0 && status == StatusFor(job) &&
        float.IsFinite(remaining) && remaining > 0;
}
