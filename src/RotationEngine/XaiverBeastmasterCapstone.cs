using System;
using System.Collections.Generic;
using System.Numerics;
using static XaiverRotation.Engine.XaiverLimitedJobResources;

namespace XaiverRotation.Engine;

/// <summary>Independently verified non-moving level-50 finishers. Never authorizes movement or a target change.</summary>
public static class XaiverBeastmasterCapstone
{
    public const uint RisenFall = 44932, Calamity = 44933;
    public const float ConfirmationMargin = .9f;

    public static uint Parent(uint row) => row switch { RisenFall => SpinningAxe, Calamity => GaleAxe, _ => 0 };
    public static uint Opposite(Affinity heart) => heart switch { Affinity.Solar => Calamity, Affinity.Lunar => RisenFall, _ => 0 };
    public static bool HalfLive(float seconds) => float.IsFinite(seconds) && seconds is > .12f and <= 7.5f;

    public static uint Select(BeastState state, int level, bool areaPermission, float halfSeconds, Func<uint, bool> ready)
    {
        if (!areaPermission || !Valid(state) || level != 50 || state.PlayerTp != Cap || state.Battlehorn == 0) return 0;
        var opposite = Opposite(state.Heart);
        if (opposite != 0)
            return HalfLive(halfSeconds) && ready(opposite) ? opposite : 0;
        // A manually accumulated full gauge with no current chain can recover by
        // one legal non-moving attack. Never replace a known half with the wrong
        // half or infer Universality when the status is unavailable.
        if (state.Heart != Affinity.None || halfSeconds != 0) return 0;
        return ready(RisenFall) ? RisenFall : ready(Calamity) ? Calamity : 0;
    }

    public static bool RallyWindow(BeastState state, int level, bool areaPermission, float halfSeconds,
        float gcdLeft, float? toolRemaining, bool prospectiveFinisher)
        => areaPermission && prospectiveFinisher && Valid(state) && level == 50 && state.Battlehorn > 0 &&
            state.PlayerTp == 0 && state.Mastered == 3 && Opposite(state.Heart) != 0 &&
            HalfLive(halfSeconds) && float.IsFinite(gcdLeft) && gcdLeft is >= 0 and <= 5 &&
            toolRemaining is float remaining && float.IsFinite(remaining) && remaining is >= 0 and <= 5.5f &&
            MathF.Max(gcdLeft, remaining) + ConfirmationMargin < halfSeconds;

    public readonly record struct Victim(ulong Id, Vector2 Position, float Radius, bool Engaged);

    // Count centers only (conservative three-hit proof). A possibly clipped
    // unengaged hitbox vetoes the whole candidate, including a selected dummy
    // next to an unengaged NPC. All positions are sampled anew before submission.
    public static bool AreaSafe(uint row, ulong target, Vector2 actor, Vector2 aim, ReadOnlySpan<Victim> victims)
    {
        if (Parent(row) == 0 || XaiverTargetRanking.IsNoTarget(target) || !Finite(actor) || !Finite(aim)) return false;
        var direction = aim - actor;
        if (row == Calamity && (direction.LengthSquared() < .01f || direction.LengthSquared() > 100.0001f)) return false;
        var forward = row == Calamity ? Vector2.Normalize(direction) : Vector2.Zero;
        var side = new Vector2(-forward.Y, forward.X);
        var unique = new Dictionary<ulong, Victim>();
        var count = 0; var selected = false;
        foreach (var v in victims)
        {
            if (!Finite(v.Position) || !float.IsFinite(v.Radius) || v.Radius is < 0 or > 100) return false;
            var delta = v.Position - actor;
            var along = Vector2.Dot(forward, delta);
            var lateral = MathF.Abs(Vector2.Dot(side, delta));
            bool Hits(float padding) => row == RisenFall
                ? Vector2.DistanceSquared(v.Position, aim) <= (6 + padding) * (6 + padding)
                : along >= -padding && along <= 10 + padding && lateral <= 1.5f + padding;
            if (!Hits(v.Radius)) continue;
            if (!v.Engaged || XaiverTargetRanking.IsNoTarget(v.Id)) return false;
            if (unique.TryGetValue(v.Id, out var prior))
            {
                if (prior != v) return false;
                continue;
            }
            unique.Add(v.Id, v);
            if (!Hits(0)) continue;
            count++;
            if (v.Id == target)
            {
                if (v.Position != aim) return false;
                selected = true;
            }
        }
        return selected && count >= XaiverOffensiveAoePolicy.MinimumTargets;
    }

    private static bool Finite(Vector2 value) => float.IsFinite(value.X) && float.IsFinite(value.Y);
}
