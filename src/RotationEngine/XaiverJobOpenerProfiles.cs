namespace XaiverRotation.Engine;

/// <summary>Persisted values for the new picker; never reinterpret the legacy two-slot indices.</summary>
public enum XaiverJobOpenerProfile
{
    BuiltIn = 0,
    Main = 1,
    Alternate = 2,
}

public static class XaiverJobOpenerProfiles
{
    public static XaiverJobOpenerProfile Get(IReadOnlyDictionary<uint, XaiverJobOpenerProfile>? preferences, uint job) =>
        preferences is not null && preferences.TryGetValue(job, out var selected) &&
            selected is XaiverJobOpenerProfile.Main or XaiverJobOpenerProfile.Alternate
            ? selected : XaiverJobOpenerProfile.BuiltIn;
}
