using XaiverRotation.Engine;

namespace XaiverRotation.SmokeTests;

internal static class XaiverUcobPldStAutoMitigationTests
{
    public static void Run()
    {
        const string json = """
          {"Meta":{"Name":"絕巴哈姆特｜騎士 ST 單次幕簾・候選測試","JobId":19,"TerritoryId":733},
           "xaiverRaidPreview":"ucob-observed-raid-v1","xaiverUcobPldStMitigation":1,
           "xaiverRaidBindings":[{"TriggerActionId":9964,"RequireObservedBoss":true,
              "Action":{"Type":"queueaction","ActionId":3540,"JobId":19}}],
           "xaiverMitigationReference":{"note":"唯讀參考，不可執行"}}
          """;
        static void Check(bool ok, string message) { if (!ok) throw new Exception(message); }
        static void Reject(string change)
        {
            try { XaiverTimelinePlan.Parse(change); }
            catch (FormatException) { return; }
            throw new Exception("Unsupported scope, action or evidence broadened the mitigation profile.");
        }
        Reject(json.Replace("3540", "7535"));
        Reject(json.Replace("queueaction", "forceaction"));
        Reject(json.Replace("9964", "9962"));
        Reject(json.Replace("9964", "9967")); // Exaflare cannot trigger Veil.
        Reject(json.Replace("true", "false"));
        Reject(json.Replace("733", "734"));
        Reject(json.Replace(":19", ":31"));
        Reject(json.Replace("Mitigation\":1", "Mitigation\":3"));
        var plan = XaiverTimelinePlan.Parse(json);
        var ctx = new XaiverTimelineContext(9, 19, 733);
        var pb = new XaiverTimelinePlayback();
        pb.Load(plan);
        Check(plan.IsUcobPldStMitigation && !pb.EnableAutoHints(ctx, false) &&
            !pb.EnableUcobPldStAutoMitigation(ctx, true) && !pb.EnableUcobPldStAutoMitigation(ctx with { Territory = 734 }, false),
            "A loaded file never authorizes itself or opts into a running fight.");
        const uint twin = XaiverUcobRaidPreview.Twintania, nael = XaiverUcobRaidPreview.Nael, baha = XaiverUcobRaidPreview.Bahamut;
        long tick = 200_000;
        void Frame(long elapsed, XaiverUcobActor[] actors, bool dead = false)
        {
            pb.Observe(ctx, true, tick + elapsed, dead);
            pb.ObserveUcobRaid(actors, false, false);
            pb.Process();
        }
        void Golden()
        {
            // Synthetic native object-table replay; not elapsed-seconds triggers.
            Frame(0, [new(11, twin, true, false, 0, -1)]);
            Frame(500, [new(12, nael, true, false, 0, -1)]);
            Frame(900, [new(13, baha, true, false, 9959, 900)]);
            Frame(1500, [new(11, twin, true, false, 0, -1), new(12, nael, true, false, 0, -1)]);
            Frame(1950, [new(11, twin, false, true, 0, -1), new(12, nael, false, true, 0, -1)]);
            Frame(2350, [new(13, baha, true, false, 0, -1)]);
        }
        void Morn(long elapsed, bool dead = false) => Frame(elapsed, [new(13, baha, true, false, 9964, elapsed, NativeCastLength: 6000)], dead);
        Golden();
        Morn(2600);
        Check(pb.NextLiveSkill() == null, "No automatic action on import alone.");
        tick += 10_000;
        Check(pb.Arm(ctx, false, useLiveSkills: true), "Candidate must retain manual read-only preview.");
        Golden();
        Morn(2600);
        Check(pb.NextLiveSkill() == null, "Generic per-pull permission cannot grant the special ST action.");
        pb.Stop();
        tick += 10_000;
        Check(pb.EnableUcobPldStAutoMitigation(ctx, false), "Explicit opt-in for exact context rejected.");
        Frame(-120, []);
        Check(!pb.InProgress, "Turned-on file cannot start from an in-combat first frame.");
        pb.Observe(ctx, false, tick - 20);
        Golden();
        Morn(2600);
        var first = pb.NextLiveSkill() ?? throw new Exception("Verified first Golden raidwide did not queue Veil.");
        Check(first.ActionId == 3540 && pb.CheckObservedBossSubmission(first, 13, baha, true, tick + 2650) == XaiverRaidBindingPermit.Permit &&
            pb.CheckObservedBossSubmission(first, 99, baha, true, tick + 2650) != XaiverRaidBindingPermit.Permit &&
            pb.CheckObservedBossSubmission(first, 13, baha, false, tick + 2650) != XaiverRaidBindingPermit.Permit,
            "A native boss ticket and the exact eligible actor are still required for a self defense.");
        pb.FinishLiveSkill(first, true, "synthetic native accept");
        Frame(2650, [new(13, baha, true, false, 9964, 2600, NativeCastLength: 6000)]);
        Morn(3060);
        Check(pb.NextLiveSkill() == null, "Repeated cast or another Morn cannot spend mitigation.");
        pb.OnDutyWipe(allowAutoHintRetry: true, allowScopedMitigationRetry: true);
        tick += 10_000;
        Frame(-120, []);
        Check(!pb.InProgress && pb.IsUcobPldStAutoMitigation, "Wipe must wait for a fresh native edge.");
        pb.Observe(ctx, false, tick - 40);
        Golden();
        Morn(2600, dead: true);
        Frame(2650, [new(13, baha, true, false, 9964, 2600, NativeCastLength: 6000)]);
        Morn(3050);
        Check(pb.NextLiveSkill() == null, "Death cannot replay any later ordinal.");
        pb.OnDutyWipe(allowAutoHintRetry: true, allowScopedMitigationRetry: true);
        tick += 10_000;
        pb.Observe(ctx, false, tick - 25);
        Golden();
        Morn(3010);
        Check(pb.NextLiveSkill() == null, "Lost coverage before the first Golden raidwide must fail closed.");
        pb.OnDutyWipe(allowAutoHintRetry: true, allowScopedMitigationRetry: true);
        tick += 10_000;
        pb.Observe(ctx, false, tick - 25);
        Golden();
        Frame(2550, [new(13, baha, true, false, 9967, 2550, NativeCastLength: 4000)]);
        Check(pb.NextLiveSkill() == null, "Exaflare is not the Morn Afah stack.");
        Morn(2660);
        Check(pb.NextLiveSkill() == null, "A later stack after missing the opening stack must never trigger Veil.");
        pb.OnDutyWipe(allowAutoHintRetry: true, allowScopedMitigationRetry: true);
        tick += 10_000;
        pb.Observe(ctx, false, tick - 25);
        Golden();
        Morn(2660);
        Check(pb.NextLiveSkill()?.ActionId == 3540, "Correctly observed later fresh pull should offer Veil again.");
        pb.Observe(ctx with { Job = 31 }, true, tick + 2690);
        Check(!pb.IsAutoFollowEnabled && pb.NextLiveSkill() == null, "Changing job must invalidate the scoped authority.");
    }
}
