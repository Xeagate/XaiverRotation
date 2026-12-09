using System;
using System.Collections.Generic;
using System.Linq;

namespace XaiverRotation.Engine;

/// <summary>Read-only chart coordinates. No combat execution or recorder state.</summary>
public static class XaiverCombatRecordFlow
{
    public readonly record struct Entry(long ElapsedMilliseconds, uint Row, string Name, uint Category, uint Icon);
    public readonly record struct Point(Entry Entry, bool IsAbility, int Track);

    public static Point[] Build(IEnumerable<Entry> oldestFirst, float pixelsPerSecond, float minimumSpacing)
    {
        if (!float.IsFinite(pixelsPerSecond) || pixelsPerSecond <= 0 ||
            !float.IsFinite(minimumSpacing) || minimumSpacing <= 0) return [];
        var minGap = minimumSpacing * 1000d / pixelsPerSecond;
        var abilityTracks = new List<long>();
        var gcdTracks = new List<long>();
        return oldestFirst.Where(e => e.ElapsedMilliseconds >= 0)
            .OrderBy(e => e.ElapsedMilliseconds)
            .Select(e =>
            {
                var ability = e.Category == 4;
                var tracks = ability ? abilityTracks : gcdTracks;
                var track = tracks.FindIndex(last => e.ElapsedMilliseconds - last >= minGap);
                if (track < 0)
                {
                    track = tracks.Count;
                    tracks.Add(e.ElapsedMilliseconds);
                }
                else tracks[track] = e.ElapsedMilliseconds;
                return new Point(e, ability, track);
            }).ToArray();
    }
}
