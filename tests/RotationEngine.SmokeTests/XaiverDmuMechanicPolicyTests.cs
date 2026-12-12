using XaiverRotation.Engine;

namespace XaiverRotation.SmokeTests;

internal static class XaiverDmuMechanicPolicyTests
{
    private const ulong Player = 31, Boss = 100;
    private const uint Zone = 1363;
    private static XaiverDmuMechanicFrame Frame(long t = 500, ulong target = Boss) =>
        new(Zone, Player, false, false, t, target, true, default, 20, 0, true);
    private static readonly XaiverDmuGazeEye[] LookAway = [new(4, 0, 1, false)];

    internal static void Run()
    {
        Check(XaiverDmuMechanicPolicy.TrySafeHeading(Player, 0, LookAway, out var turn) &&
            MathF.Abs(turn) > MathF.PI / 4, "Normal gaze forbids looking toward that eye.");
        Check(XaiverDmuMechanicPolicy.TrySafeHeading(Player, MathF.PI,
            [new(4, 0, 1, true), new(Player, 0, 1, false)], out var inverted) &&
            MathF.Abs(inverted) < MathF.PI / 4, "Inverted gaze demands looking toward its source and ignores self.");
        Check(!XaiverDmuMechanicPolicy.TrySafeHeading(Player, 0, [new(4, 0, 1, true), new(5, 0, -1, true)], out _),
            "Impossible intersecting eyes must not turn into a hazard.");
        var playback = Open(true, true);
        var frame = Frame();
        Check(playback.EvaluateDmuControl(frame, LookAway).Kind == XaiverDmuControl.Turn &&
            playback.EvaluateDmuControl(frame, LookAway) == new XaiverDmuControlIntent(XaiverDmuControl.None, true),
            "One gaze turn; ordinary auto-facing actions cannot undo it while active.");
        Check(playback.EvaluateDmuControl(frame with { GazeSourceAndWindowVerified = false }, LookAway) == default &&
            playback.EvaluateDmuControl(frame, LookAway) == default, "Resolved gaze cannot replay the same token.");

        frame = Frame(600) with { GazeSerial = 21, Bomb = new(101, 5546, true, 1.2f, true, PartyOrderVerified: true) };
        Check(playback.EvaluateDmuControl(frame, LookAway) ==
            new XaiverDmuControlIntent(XaiverDmuControl.SelectSelf, true, Target: Player),
            "Stay wins over gaze, holds actions and captures the original target.");
        Check(playback.EvaluateDmuControl(frame, LookAway) == new XaiverDmuControlIntent(XaiverDmuControl.None, true),
            "No repeated target requests while awaiting confirmation.");
        var self = frame with { CurrentTarget = Player, Now = 2000 };
        Check(playback.EvaluateDmuControl(self with { Bomb = frame.Bomb with { Active = false, Remaining = 0 } }, LookAway)
            == new XaiverDmuControlIntent(XaiverDmuControl.None, true), "Clock expiry alone cannot restore or resume after Stay.");
        var resolved = frame.Bomb with { Active = false, VerifiedResolvedSerial = frame.Bomb.Serial };
        Check(playback.EvaluateDmuControl(self with { Bomb = resolved }, LookAway) ==
            new XaiverDmuControlIntent(XaiverDmuControl.RestoreTarget, true, Target: Boss), "Only exact verified resolution restores.");
        Check(playback.EvaluateDmuControl(self with { Bomb = resolved, GazeSourceAndWindowVerified = false }, LookAway).Kind
            != XaiverDmuControl.RestoreTarget, "A restoration cannot replay.");

        frame = Frame(3000) with { Bomb = new(102, 5546, false, 1.2f, true, PartyOrderVerified: true) };
        Check(XaiverDmuMechanicPolicy.Mode(frame.Bomb with { PartyOrderVerified = false }) == XaiverDmuBombMode.None &&
            XaiverDmuMechanicPolicy.Mode(frame.Bomb with { OwnOrderTruth = null }) == XaiverDmuBombMode.None &&
            XaiverDmuMechanicPolicy.Mode(frame.Bomb with { Remaining = 6 }) == XaiverDmuBombMode.Move,
            "Raw status presence without matching order cannot classify Move/Stay; 7s is observation, not jump lead.");
        Check(playback.EvaluateDmuControl(frame, LookAway).Kind == XaiverDmuControl.Jump &&
            playback.EvaluateDmuControl(frame with { Now = 3499 }, LookAway).Kind == XaiverDmuControl.None &&
            playback.EvaluateDmuControl(frame with { Now = 3500 }, LookAway).Kind == XaiverDmuControl.Jump &&
            playback.EvaluateDmuControl(frame with { Dead = true }, LookAway) == default &&
            playback.EvaluateDmuControl(frame, LookAway).Kind != XaiverDmuControl.Jump,
            "Bounded Move pulse, death invalidates, no stale jump.");

        var manual = Open(true, true);
        frame = Frame() with { Bomb = new(110, 5546, true, 1, true, PartyOrderVerified: true) };
        Check(manual.EvaluateDmuControl(frame, LookAway).Kind == XaiverDmuControl.SelectSelf, "Still selection.");
        Check(manual.EvaluateDmuControl(frame with { CurrentTarget = Player }, LookAway).PauseAutomaticActions,
            "Still blocks until observed resolution.");
        Check(manual.EvaluateDmuControl(frame with { CurrentTarget = 222, ManualInput = true }, LookAway).PauseAutomaticActions,
            "Manual target change is not overwritten.");
        Check(manual.EvaluateDmuControl(frame with { CurrentTarget = Player,
            Bomb = frame.Bomb with { Active = false, VerifiedResolvedSerial = 110 } }, LookAway).Kind !=
            XaiverDmuControl.RestoreTarget, "Manual override invalidates restoration.");
        Check(Open(authored: false, enabled: true).EvaluateDmuControl(Frame(), LookAway) == default &&
            Open(authored: true, enabled: false).EvaluateDmuControl(Frame(), LookAway) == default,
            "Both author opt-in and normal live-skill permission are required.");
        manual.Stop();
        Check(manual.EvaluateDmuControl(frame, LookAway) == default, "Pull stop resets all pending controls.");
    }
    private static XaiverTimelinePlayback Open(bool authored, bool enabled)
    {
        var opts = authored ? ",\"DmuMechanics\":{\"AutoFacing\":true,\"AccelerationBomb\":true}" : "";
        var p = new XaiverTimelinePlayback();
        p.Load(XaiverTimelinePlan.Parse("{\"Meta\":{\"TerritoryId\":1363" + opts +
            "},\"Root\":{\"Type\":\"action\",\"Actions\":[{\"Type\":\"queueaction\",\"JobId\":31,\"ActionId\":2878}]}}"));
        var scope = new XaiverTimelineContext(Player, 31, Zone);
        Check(p.Arm(scope, false, useLiveSkills: enabled), "Import and arm the real timeline.");
        p.Observe(scope, true, 100);
        return p;
    }

    private static void Check(bool valid, string message)
    {
        if (!valid) throw new Exception(message);
    }
}
