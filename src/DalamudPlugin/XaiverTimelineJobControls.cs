using System;
using System.Collections.Generic;
using System.Linq;
using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

/// <summary>Uses the actual floating-window catalog. Overrides are temporary and never change saved settings.</summary>
internal static class XaiverTimelineJobControls
{
    internal sealed record Descriptor(string Key, string Label, bool Inverted = false, uint[]? SkillRows = null);
    private static readonly Dictionary<uint, IReadOnlyList<Descriptor>> cached = new();

    internal static IReadOnlyList<Descriptor> ForJob(uint job)
    {
        if (XaiverRoleLab.Find(job).Row == 0) return [];
        if (!cached.TryGetValue(job, out var descriptors))
            cached[job] = descriptors = XaiverJobCombatControls.DescribeForTimeline(job);
        return descriptors;
    }

    internal static string FlagKey<T>(T flag) where T : struct, Enum => $"{typeof(T).Name}:{flag}";
    internal static string SkillKey(uint first) => $"skill:{first}";

    internal static bool HasOverride(uint job, string key) =>
        Plugin.TimelinePlayback.JobOptionsFor(job).Any(x => x.Key == key);

    internal static bool EffectiveSkill(uint job, uint row, bool baseline)
    {
        if (row == 0) return baseline;
        var applied = Plugin.TimelinePlayback.JobOptionsFor(job);
        if (applied.Count == 0) return baseline;
        var descriptors = ForJob(job);
        for (int i = applied.Count - 1; i >= 0; i--)
        {
            var change = applied[i];
            if (descriptors.Any(d => d.Key == change.Key && d.SkillRows?.Contains(row) == true))
                return change.Enabled;
        }
        return baseline;
    }

    internal static bool EffectiveBoolean(uint job, string key, bool baseline)
    {
        var applied = Plugin.TimelinePlayback.JobOptionsFor(job);
        if (applied.Count == 0 || !ForJob(job).Any(d => d.Key == key)) return baseline;
        foreach (var change in applied)
            if (change.Key == key) return change.Enabled;
        return baseline;
    }

    internal static T EffectiveFlags<T>(uint job, T baseline, Func<T, T, T> toggle) where T : struct, Enum
    {
        var applied = Plugin.TimelinePlayback.JobOptionsFor(job);
        if (applied.Count == 0) return baseline;
        var prefix = typeof(T).Name + ":";
        var descriptors = ForJob(job);
        foreach (var change in applied)
        {
            if (!change.Key.StartsWith(prefix, StringComparison.Ordinal)) continue;
            var descriptor = descriptors.FirstOrDefault(x => x.Key == change.Key);
            if (descriptor is null || !Enum.TryParse<T>(change.Key[prefix.Length..], out var flag)) continue;
            if (baseline.HasFlag(flag) != (change.Enabled != descriptor.Inverted)) baseline = toggle(baseline, flag);
        }
        return baseline;
    }
}
