using System;
using System.Collections.Generic;

namespace XaiverRotation.Engine;

/// <summary>Authoring metadata for limited jobs. This catalog is deliberately not a runtime registration.</summary>
public static class XaiverLimitedJobs
{
    public sealed record Job(uint Row, string Code, int MaxLevel, bool AllowsRoleActions,
        bool RequiresActiveSpells, bool RequiresFamiliarState);

    public const uint BlueMageRow = 36;
    public const uint BeastmasterRow = 43;

    public static IReadOnlyList<Job> All { get; } = Array.AsReadOnly(new Job[]
    {
        new(BlueMageRow, "BLU", 80, true, true, false),
        new(BeastmasterRow, "BST", 50, false, false, true),
    });

    public static Job? Find(uint row)
    {
        foreach (var job in All)
            if (job.Row == row) return job;
        return null;
    }
}
