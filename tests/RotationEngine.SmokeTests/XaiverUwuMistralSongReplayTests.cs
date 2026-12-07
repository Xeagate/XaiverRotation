using XaiverRotation.Engine;

namespace XaiverRotation.SmokeTests;

internal static class XaiverUwuMistralSongReplayTests
{
    public static void Run()
    {
        var encounter = new XaiverUwuMistralSongReplay();
        var scope = new XaiverEncounterScope(5, 539, 44, 51);
        var mark = new XaiverUwuReplayEvent(XaiverUwuReplayEventKind.TargetIcon, 16, 45);
        var resolve = new XaiverUwuReplayEvent(XaiverUwuReplayEventKind.ActionEffect, 11074, scope.Boss);
        XaiverMistralSongHint? Observe(long time, bool? tank, ulong bossTarget, params XaiverUwuReplayEvent[] events) =>
            encounter.Observe(scope, time, XaiverUwuPhase.Garuda, true, true, tank, bossTarget, events);
        void Check(bool pass, string error)
        {
            if (!pass) throw new Exception(error);
        }

        Check(Observe(100, true, 46, mark) == new XaiverMistralSongHint(XaiverMistralSongRole.Intercept, 5300),
            "The opening icon can precede Slipstream; the off-tank intercepts.");
        Check(Observe(300, true, 44, mark) == new XaiverMistralSongHint(XaiverMistralSongRole.Intercept, 5300),
            "A duplicate icon or later boss target change must not renew or reassign the slot.");
        Check(Observe(400, true, 46, resolve with { Id = 11083 }, resolve with { Actor = 99 }) is not null,
            "Neither the sister effect nor another actor resolves the opener.");
        Check(Observe(500, true, 46, resolve) is null && Observe(600, true, 46, mark) is null,
            "Only the scoped Garuda effect resolves the marker; the sisters' next icon cannot re-arm.");

        encounter.Reset();
        Check(Observe(100, null, 0, mark with { Actor = scope.Player })?.Role == XaiverMistralSongRole.Marked &&
            Observe(101, null, 0, mark) is null, "The marked player is prioritized; conflicting marks suppress hints.");
        encounter.Reset();
        Check(Observe(100, false, 0, mark)?.Role == XaiverMistralSongRole.Avoid &&
            Observe(5300, false, 0) is null, "Non-tanks avoid; an unconfirmed resolve expires without guessing.");
        encounter.Reset();
        Check(Observe(100, true, scope.Player, mark)?.Role == XaiverMistralSongRole.Avoid,
            "The boss's main target does not intercept.");
        encounter.Reset();
        Check(Observe(100, true, 0, mark) is { Role: null }, "Missing boss target does not guess the off-tank.");
        Check(encounter.Observe(scope, 200, XaiverUwuPhase.Garuda, true, false, true, 46, []) is null &&
            Observe(300, true, 46, mark) is null, "A stream gap invalidates the opener until the next pull.");
        encounter.Reset();
        Check(Observe(100, true, 46) is null && Observe(200, true, 46, resolve) is null &&
            Observe(300, true, 46, mark) is null, "A missing icon must not create or reopen an instruction.");
        encounter.Reset();
        Check(encounter.Observe(scope, 100, XaiverUwuPhase.Garuda, false, true, false, 0, [mark]) is null,
            "A Garuda phase snapshot without verified opener provenance must not consume the sisters' icon.");
        encounter.Reset();
        Check(Observe(200, false, 0, mark) is not null && Observe(100, false, 0, mark) is null,
            "A backwards seek must not revive the marker.");
        encounter.Reset();
        Check(Observe(100, false, 0, mark) is not null &&
            encounter.Observe(scope with { Boss = 77 }, 101, XaiverUwuPhase.Garuda, true, true, false, 0, []) is null,
            "A new boss instance must not inherit another pull's marker.");
    }
}
