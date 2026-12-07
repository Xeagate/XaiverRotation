namespace XaiverRotation.Engine;

public readonly record struct XaiverUltimateSource(string Code, string Name, uint Duty,
    string ModuleFolder, string Maturity, bool HasPhaseReplayPrototype = false);

/// <summary>Source inventory, not a claim of playable support. Duty IDs and maturity are from pinned BMR ModuleInfo.</summary>
public static class XaiverUltimateCatalog
{
    public const string BossModRevision = "30dea8fa2589a7c1a0fcc6ee1a3a640ac5d9959f";
    private static readonly XaiverUltimateSource[] entries =
    [
        new("UWU", "絕神兵", 539, "Stormblood/Ultimate/UWU", "Verified", true),
        new("TEA", "絕亞歷山大", 694, "Shadowbringers/Ultimate/TEA", "Verified"),
        new("UCOB", "絕巴哈姆特", 280, "Stormblood/Ultimate/UCOB", "Verified"),
        new("FRU", "絕伊甸", 1006, "Dawntrail/Ultimate/FRU", "Verified"),
        new("DSR", "絕龍詩", 788, "Endwalker/Ultimate/DSW1 + DSW2", "Verified"),
        new("TOP", "絕歐米茄", 908, "Endwalker/Ultimate/TOP", "Verified"),
        new("DMU", "絕妖星亂舞", 1094, "Dawntrail/Ultimate/DMU", "Contributed")
    ];

    public static ReadOnlySpan<XaiverUltimateSource> Ordered => entries;
}
