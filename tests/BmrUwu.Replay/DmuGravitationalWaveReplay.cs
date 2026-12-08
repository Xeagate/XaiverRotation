using System.Numerics;
using BossMod;
using BossMod.Dawntrail.Ultimate.DMU;

namespace BossMod
{
    // Isolated equivalents of pinned WPos.Quantized and AngleExtensions.Degrees;
    // this fixture stores angles in radians and does not move or draw actors.
    internal static class ReplayDmuGeometry
    {
        public static float Degrees(this int value) => value * (MathF.PI / 180f);
        public static Vector2 Quantized(this Vector2 value)
        {
            const float grid = 2000f / 65535f;
            const float inv = 1f / grid;
            return new(((int)MathF.Round(value.X * inv) - 0.5f) * grid,
                ((int)MathF.Round(value.Y * inv) - 0.5f) * grid);
        }
    }
}

internal static class DmuGravitationalWaveReplay
{
    public static void Run()
    {
        var module = new BossModule(new ReplayClock { Now = DateTime.UnixEpoch.AddMinutes(3) });
        var yellow = new Actor((uint)OID.YellowOrb, new(90, 95));
        var purple = new Actor((uint)OID.PurpleOrb, new(115, 103));
        var wave = new GravitationalWave(module);
        wave.OnActorEAnim(yellow, 0);
        wave.OnEventCast(yellow, new(new((uint)AID.GravitationalWave)));
        Require(wave.ActiveAOEs(0, yellow).IsEmpty && wave.NumCasts == 0, "No preview or count without the orb start");

        wave.OnActorEAnim(yellow, (uint)Animations.PulseOrbStart);
        var left = wave.ActiveAOEs(0, yellow);
        const float expectedCenter = (3277 - 0.5f) * (2000f / 65535f);
        Require(left.Length == 1 && wave.side == GravitationalWave.Sides.LEFT &&
            left[0].Shape == new AOEShapeRect(40, 20) &&
            left[0].Origin == new Vector2(expectedCenter, expectedCenter) &&
            left[0].Rotation == MathF.PI / 2 && !left[0].Risky && left[0].Activation == default,
            "First orb records a non-risky left preview at the quantized center, without an invented time");
        wave.OnActorEAnim(purple, (uint)Animations.PulseOrbStart);
        var both = wave.ActiveAOEs(0, yellow);
        Require(both.Length == 2 && wave.side == GravitationalWave.Sides.RIGHT &&
            both[1].Rotation == -MathF.PI / 2 && !both[1].Risky, "Second orb has the opposing heading");

        // The pinned phase state machine sets Risky. This test drives its input,
        // not the upstream state machine or the scheduling/transition boundaries.
        wave.Risky = true;
        wave.OnEventCast(yellow, new(new((uint)AID.P1LightOfJudgment)));
        both = wave.ActiveAOEs(0, yellow);
        Require(both.Length == 2 && both[0].Risky && both[1].Risky && wave.NumCasts == 0,
            "Arming updates the preview and an unrelated effect must not resolve it");
        wave.OnEventCast(yellow, new(new((uint)AID.GravitationalWave)));
        var remaining = wave.ActiveAOEs(0, yellow);
        Require(remaining.Length == 1 && remaining[0].Rotation == -MathF.PI / 2 && wave.NumCasts == 1,
            "A matching resolve consumes the first queued AOE");
        wave.OnEventCast(purple, new(new((uint)AID.IntemperateWill)));
        Require(wave.ActiveAOEs(0, yellow).IsEmpty && wave.NumCasts == 2,
            "The alternate action clears the other queued AOE");
        var reset = new GravitationalWave(module);
        Require(reset.ActiveAOEs(0, yellow).IsEmpty && reset.NumCasts == 0 && reset.side == GravitationalWave.Sides.NONE,
            "A fresh component has neither old warnings nor a selected side");
        Console.WriteLine("PASS: original BMR DMU P1 Gravitational Wave orb preview, activation, ordered resolve, and reset.");
    }

    private static void Require(bool ok, string context)
    {
        if (!ok) throw new InvalidOperationException(context);
    }
}
