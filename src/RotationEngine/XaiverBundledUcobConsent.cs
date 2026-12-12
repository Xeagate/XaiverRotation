namespace XaiverRotation.Engine;

/// <summary>Saved consent is for one local character and the exact immutable built-in bytes.</summary>
public readonly record struct XaiverBundledUcobConsent(ulong OwnerContentId, string? PlanSha256)
{
    public bool Matches(ulong currentOwner, string? currentBundledHash, bool builtIn) =>
        builtIn && currentOwner != 0 && currentOwner == OwnerContentId &&
        PlanSha256 is { Length: 64 } && string.Equals(PlanSha256, currentBundledHash, StringComparison.Ordinal);

    public bool CanRestore(ulong currentOwner, string? currentBundledHash, bool builtIn,
        XaiverTimelineContext context, bool inCombat, bool training) =>
        Matches(currentOwner, currentBundledHash, builtIn) && context.IsValid &&
        context.Job == 19 && context.Territory == XaiverUcobRaidPreview.Territory && !inCombat && !training;
}
