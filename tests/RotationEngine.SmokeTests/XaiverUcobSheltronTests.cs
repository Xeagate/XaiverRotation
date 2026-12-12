using XaiverRotation.Engine;

namespace XaiverRotation.SmokeTests;

internal static class XaiverUcobSheltronTests
{
    public static void Run()
    {
        const string link = """
             {"Meta":{"JobId":19,"TerritoryId":733},"xaiverRaidPreview":"ucob-observed-raid-v1",
              "xaiverUcobPldStMitigation":2,"xaiverRaidBindings":[{"TriggerActionId":9967,"RequireObservedBoss":true,
                      "Action":{"Type":"queueaction","ActionId":3540,"JobId":19}}]}
             """;
        const uint twin = XaiverUcobRaidPreview.Twintania, nael = XaiverUcobRaidPreview.Nael, baha = XaiverUcobRaidPreview.Bahamut;
        const ulong local = 9, other = 10;
        var ctx = new XaiverTimelineContext(local, 19, 733);
        var pb = new XaiverTimelinePlayback();
        long start = 100_000;
        void Frame(long elapsed, params XaiverUcobActor[] actors)
        {
            pb.Observe(ctx, true, start + elapsed);
            pb.ObserveUcobRaid(actors, downForCount: false, cutscene: false);
            pb.Process();
        }
        XaiverUcobActor Boss(uint oid, ulong id, uint cast, long elapsed, ulong victim) =>
            new(id, oid, true, false, cast, elapsed, NativeCastTarget: victim, NativeCastLength: 4000);
        void Check(bool b, string message) { if (!b) throw new Exception(message); }
        XaiverTimelineCue Expect(uint oid, ulong id, uint cast, long elapsed)
        {
            Frame(elapsed, Boss(oid, id, cast, elapsed, local));
            var cue = pb.NextLiveSkill() ?? throw new Exception("Native tankbuster on local PLD must request Sheltron.");
            var native = new XaiverUcobSheltronSample(oid, id, cast, local, start + elapsed, start + elapsed + 4000, true);
            Check(cue.ActionId == 3542 && cue.SheltronTicket.HasValue, "Must be a typed self-only Sheltron request.");
            Check(pb.CheckScopedSheltronSubmission(cue, native, local, start + elapsed + 400, 100, false) == XaiverSheltronPermit.Wait &&
                pb.CheckScopedSheltronSubmission(cue, native, local, start + elapsed + 1800, 49, false) == XaiverSheltronPermit.Wait &&
                pb.CheckScopedSheltronSubmission(cue, native, local, start + elapsed + 1800, 50, false) == XaiverSheltronPermit.Permit &&
                pb.CheckScopedSheltronSubmission(cue, native, local, start + elapsed + 1800, 50, true) == XaiverSheltronPermit.Reject,
                "Require actual >=50 Oath, appropriate 4s coverage and not already covered.");
            Check(pb.CheckScopedSheltronSubmission(cue, native with { Target = other }, local, start + elapsed + 1800, 50, false) == XaiverSheltronPermit.Reject &&
                pb.CheckScopedSheltronSubmission(cue, native with { Target = 0 }, local, start + elapsed + 1800, 50, false) == XaiverSheltronPermit.Reject &&
                pb.CheckScopedSheltronSubmission(cue, native with { Boss = id + 20 }, local, start + elapsed + 1800, 50, false) == XaiverSheltronPermit.Reject &&
                pb.CheckScopedSheltronSubmission(cue, native, local, start + elapsed + 3750, 50, false) == XaiverSheltronPermit.Reject,
                "Never spend on wrong, unknown, replaced or nearly completed cast.");
            return cue;
        }
        pb.Load(XaiverTimelinePlan.Parse(link.Replace("Mitigation\":2", "Mitigation\":1")));
        Check(pb.EnableUcobPldStAutoMitigation(ctx, false), "V1 baseline failed to opt in.");
        pb.Observe(ctx, false, start - 40);
        Frame(0, Boss(twin, 11, 9897, 0, local));
        Check(pb.NextLiveSkill() == null, "Version 1 remains Veil-only.");
        pb.Load(XaiverTimelinePlan.Parse(link));
        start += 10_000;
        Check(pb.EnableUcobPldStAutoMitigation(ctx, false), "V2 failed fresh opt-in.");
        pb.Observe(ctx, false, start - 40);
        Frame(0, Boss(twin, 11, 0, -1, 0));
        Frame(400, Boss(twin, 11, 9897, 400, other));
        Frame(500, Boss(twin, 11, 9897, 400, local));
        Check(pb.NextLiveSkill() == null, "Other tank then same cast never authorizes retroactive Sheltron.");
        Frame(1100, Boss(twin, 11, 9897, 1100, 0));
        Check(pb.NextLiveSkill() == null, "No native cast target cannot authorize.");
        Frame(1800, Boss(twin, 11, 9897, 1800, local), Boss(twin, 99, 9897, 1800, local));
        Check(pb.NextLiveSkill() == null, "Two actors of same expected boss OID make cast ambiguous.");
        var first = Expect(twin, 11, 9897, 2600);
        Frame(4400, Boss(twin, 11, 9897, 2600, local));
        pb.FinishLiveSkill(first, true, "deterministic client stand-in");
        Frame(4700, Boss(twin, 11, 9897, 4700, local));
        Check(pb.NextLiveSkill() == null, "Already accepted coverage prevents a second spend.");
        var second = Expect(nael, 12, 9910, 10_000);
        Frame(10_080, Boss(nael, 12, 9910, 10_000, other));
        Frame(10_160, Boss(nael, 12, 9910, 10_000, local));
        Check(pb.NextLiveSkill() == null, "A changed target invalidates rather than waiting for a rebound.");
        var third = Expect(baha, 13, 9941, 20_000);
        pb.FinishLiveSkill(third, false, "cooldown case");
        Frame(24_000, Boss(baha, 13, 9959, 24_000, local));
        Frame(29_000, Boss(twin, 21, 9897, 29_000, other), Boss(nael, 22, 9910, 29_000, other));
        Frame(31_000, Boss(twin, 11, 9897, 31_000, local), Boss(nael, 22, 0, -1, 0));
        Check(pb.NextLiveSkill() == null, "P1 boss instance cannot impersonate the P4 add.");
        Frame(33_000, Boss(twin, 21, 9897, 33_000, local), Boss(nael, 22, 9910, 33_000, local));
        var only = pb.NextLiveSkill() ?? throw new Exception("Native local P4 add cast did not request a defense.");
        pb.FinishLiveSkill(only, false, "skip one");
        Check(pb.NextLiveSkill() == null, "Two simultaneous local add casts must not enqueue twice.");
        pb.OnDutyWipe(allowAutoHintRetry: true, allowScopedMitigationRetry: true);
        start += 100_000;
        Frame(-10, Boss(twin, 30, 9897, 0, local));
        Check(pb.NextLiveSkill() == null, "Stale combat flag and old cast cannot survive wipe.");
    }
}
