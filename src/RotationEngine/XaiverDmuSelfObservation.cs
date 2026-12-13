using Raid = XaiverRotation.Engine.XaiverRaidMechanics;

namespace XaiverRotation.Engine;

/// <summary>
/// A continuous sequence of samples is not a status instance. Never emit an assignment,
/// a removal event, or an instruction. Missing or ambiguous evidence invalidates the whole span.
/// </summary>
public sealed class XaiverDmuSelfObservation
{
    public readonly record struct Effect(int Count, uint Source, ushort Param, float Seconds)
    {
        public Effect Add(uint id, uint source, ushort param, float seconds) =>
            id == 5546 ? new(Count + 1, source, param, seconds) : this;
        public bool Valid => Count == 1 && Param == 0 && Seconds is > 0 and <= 180;
    }

    public readonly record struct Reading(float Seconds, bool Anonymous, string? ConcurrentTag);
    private Raid.Scope scope;
    private uint neo, kefka;
    private long tick = -1, firstEnd, end;
    private Effect prior;
    private int clearSamples;
    private bool tracking, confirmed;
    private string? priorTag, concurrent;
    private Raid.Cast previousCast;

    public void Reset()
    {
        scope = default;
        neo = kefka = 0;
        tick = -1;
        clearSamples = 0;
        previousCast = default;
        priorTag = null;
        InvalidateSpan();
    }

    private void InvalidateSpan()
    {
        firstEnd = end = 0;
        prior = default;
        tracking = confirmed = false;
        concurrent = null;
    }

    private static bool Npc(uint id) => id is >= 0x40000000 and < 0x50000000;
    private static long Deadline(long now, float seconds) => now + (long)Math.Ceiling(1000d * seconds);

    public void Observe(Raid.Scope key, long now, ReadOnlySpan<Raid.Cast> actors, bool nextPhase,
        Effect sample, string? currentTag)
    {
        Raid.Cast n = default;
        uint k = 0;
        int nCount = 0, kCount = 0;
        foreach (var actor in actors)
        {
            if (actor.Role == Raid.Role.P4NeoActor) { n = actor; ++nCount; }
            if (actor.Role == Raid.Role.P4KefkaActor) { k = actor.Actor; ++kCount; }
        }

        if (key.Zone != Raid.Dmu || key.Duty != Raid.DmuDuty || key.Player is 0 or >= 0x40000000 ||
            nextPhase || nCount != 1 || kCount != 1 || !Npc(n.Actor) || !Npc(k) || n.Actor == k ||
            now < 0 || now > long.MaxValue - 180000 || now <= tick)
        {
            Reset();
            return;
        }
        if (scope != key || n.Actor != neo || k != kefka || now - tick > Raid.LifetimeMs)
            Reset();
        var elapsed = (now - tick) / 1000f;
        scope = key;
        tick = now;
        neo = n.Actor;
        kefka = k;

        if (sample.Count == 0)
        {
            InvalidateSpan();
            clearSamples = Math.Min(2, clearSamples + 1);
            previousCast = n;
            priorTag = currentTag;
            return;
        }

        var fresh = clearSamples >= 2;
        clearSamples = 0;
        if (!sample.Valid || sample.Source is not (0 or 0xE0000000) && sample.Source != neo ||
            !fresh && !tracking)
        {
            InvalidateSpan();
            return;
        }

        var expected = Deadline(now, sample.Seconds);
        if (fresh)
        {
            tracking = true;
            prior = sample;
            firstEnd = end = expected;
            // Adjacent observations around the edge only. Do not reuse a previous Grand Cross.
            if (sample.Source == neo && previousCast.Action == 47892 && n.Action == 47892 &&
                previousCast.Total == n.Total && n.Elapsed > previousCast.Elapsed &&
                Math.Abs(n.Elapsed - previousCast.Elapsed - elapsed) <= .1f &&
                currentTag != null && currentTag == priorTag)
                concurrent = currentTag;
            previousCast = n;
            return;
        }

        // A timer refresh, freeze, gap, invalid source, or duplicate requires a fresh clear baseline.
        if (sample.Source != prior.Source || now >= end || sample.Seconds >= prior.Seconds ||
            Math.Abs(prior.Seconds - sample.Seconds - elapsed) > .15f || Math.Abs(expected - firstEnd) > 250)
        {
            InvalidateSpan();
            return;
        }
        if (n.Action == 47892 && (previousCast.Action != 47892 || currentTag != concurrent ||
            previousCast.Total != n.Total || n.Elapsed <= previousCast.Elapsed ||
            Math.Abs(n.Elapsed - previousCast.Elapsed - elapsed) > .1f))
            concurrent = null;
        previousCast = n;
        confirmed = true;
        end = Math.Min(end, expected);
        prior = sample;
    }

    // A fresh UI read can veto the framework snapshot, never create or advance one.
    public Reading? Read(Raid.Scope key, long now, Effect live)
    {
        if (!tracking) return null;
        if (scope != key || now < tick || now - tick > Raid.LifetimeMs || now >= end ||
            !live.Valid || live.Source != prior.Source || live.Seconds > prior.Seconds ||
            Math.Abs(Deadline(now, live.Seconds) - firstEnd) > 250)
        {
            InvalidateSpan();
            return null;
        }
        if (!confirmed) return null;
        return new(Math.Min(live.Seconds, (end - now) / 1000f), prior.Source != neo, concurrent);
    }
}
