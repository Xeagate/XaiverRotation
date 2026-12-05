namespace XaiverRotation.Engine;

/// <summary>Planned elapsed seconds per song, not the remaining game gauge time.</summary>
public readonly record struct XaiverBardSongDurations(int WanderersMinuet, int MagesBallad, int ArmysPaeon)
{
    public const int MaxSeconds = 45;
    public const int MinSeconds = 1;
    public const int DefaultMinuet = 43;
    public const int DefaultBallad = 43;
    public const int DefaultPaeon = 34;

    public static XaiverBardSongDurations Default => new(DefaultMinuet, DefaultBallad, DefaultPaeon);

    public const int ConfigVersion = 3;
    public int CycleSeconds => WanderersMinuet + MagesBallad + ArmysPaeon;

    // Old installs saved the former default. Do not change a customized song plan or timeline.
    public XaiverBardSongDurations MigrateDefaults(int storedVersion) =>
        storedVersion < ConfigVersion && this == new XaiverBardSongDurations(42, 42, 33) ? Default : this;

    public XaiverBardSongDurations Normalize() => new(
        ValidOrDefault(WanderersMinuet, DefaultMinuet),
        ValidOrDefault(MagesBallad, DefaultBallad),
        ValidOrDefault(ArmysPaeon, DefaultPaeon));

    private static int ValidOrDefault(int seconds, int fallback) =>
        seconds is >= MinSeconds and <= MaxSeconds ? seconds : fallback;
}
