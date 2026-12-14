using System;
using System.Numerics;
using XaiverRotation.Engine;

namespace XaiverRotation.SmokeTests;

internal static class XaiverStandaloneGazeTests
{
    public static void Run()
    {
        static void Require(bool pass, string message) { if (!pass) throw new InvalidOperationException(message); }
        Require(XaiverStandaloneGaze.Matches(151, 111, 0xE00, 3281), "Mortal Gaze must match the full scope.");
        Require(!XaiverStandaloneGaze.Matches(150, 111, 0xE00, 3281) &&
            !XaiverStandaloneGaze.Matches(151, 110, 0xE00, 3281) &&
            !XaiverStandaloneGaze.Matches(151, 111, 0x1B2, 3281) &&
            !XaiverStandaloneGaze.Matches(151, 111, 0xE00, 3499), "Nearby duties, helper, and unverified action must be excluded.");
        var player = new Vector3(2, 10, 3);
        var eye = player + new Vector3(0, 0, 5);
        var front = XaiverStandaloneGaze.Evaluate(player, eye, 0, 2.75f, 3);
        Require(front.HoldNewActions && front.Turn && front.LookAt == player - 4 * Vector3.UnitZ, "Front-facing player must look away.");
        var back = XaiverStandaloneGaze.Evaluate(player, eye, MathF.PI, 2.75f, 3);
        Require(back.HoldNewActions && !back.Turn, "Already safe: don't rotate, still prevent new Xaiver auto-facing.");
        Require(!XaiverStandaloneGaze.Evaluate(player, eye, 0, 1, 3).HoldNewActions &&
            !XaiverStandaloneGaze.Evaluate(player, eye, 0, 3.5f, 3).HoldNewActions &&
            !XaiverStandaloneGaze.Evaluate(player, eye, 0, float.NaN, 3).HoldNewActions &&
            !XaiverStandaloneGaze.Evaluate(player, player, 0, 2.75f, 3).HoldNewActions &&
            !XaiverStandaloneGaze.Evaluate(player, player + 61 * Vector3.UnitZ, 0, 2.75f, 3).HoldNewActions,
            "Early, stale, malformed, coincident or out-of-range data must not acquire controls.");
    }
}
