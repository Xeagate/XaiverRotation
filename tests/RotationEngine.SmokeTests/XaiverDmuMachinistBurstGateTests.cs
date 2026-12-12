using XaiverRotation.Engine;

namespace XaiverRotation.SmokeTests;

internal static class XaiverDmuMachinistBurstGateTests
{
    private const uint Territory = 1363, Hypercharge = 17209, Queen = 16501, Wildfire = 2878, BlazingShot = 36978;
    private static XaiverDmuActorSample P4(uint cast = 0, bool targetable = true, bool defeated = false, bool nativeDead = false) =>
        new(10, 0x482B, targetable, defeated, cast, NativeDead: nativeDead);
    private static XaiverDmuActorSample P5(bool targetable, ulong id = 20) =>
        new(id, 0x4C37, targetable, false, 0);
    private static XaiverDmuActorSample Helper(uint cast, ulong id = 30) => new(id, 99, false, false, cast);
    private static void Assert(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    internal static void Run()
    {
        CheckP1ToP2();
        CheckP2ToP3();
        CheckP3ToP4();
        CheckP4TerminalEvidence();
        var gate = new XaiverDmuMachinistBurstGate();
        gate.Observe(999, [P4(49884), P5(true)], 1_000);
        Assert(gate.Evidence == XaiverDmuP4Evidence.None, "Same-looking boss in another territory must not arm.");
        gate.Observe(Territory, [P4(49738), Helper(47908), Helper(47775, 31)], 2_000);
        Assert(!gate.BlocksStart(31, Queen, 10), "49738 alone and ambient helper casts cannot arm P4.");
        gate.Observe(Territory, [P4(49884)], 3_000);
        gate.Observe(Territory, [P4(), new(11, 0x482B, true, false, 49738)], 4_000);
        Assert(gate.Evidence == XaiverDmuP4Evidence.P4Kefka, "An older same-OID actor cannot advance P4 evidence.");
        gate.Observe(Territory, [P4(49738)], 5_000);
        Assert(!gate.BlocksStart(31, Hypercharge, 10) && !gate.BlocksStart(31, Wildfire, 10), "Earlier 49738 must not hold resources.");
        gate.Observe(Territory, [P4(), Helper(47775, 31)], 6_000);
        gate.Observe(Territory, [P4(), Helper(47908), Helper(47775, 31)], 7_000);
        gate.Observe(Territory, [P4(), Helper(47775, 31)], 8_000);
        Assert(gate.Evidence == XaiverDmuP4Evidence.Tsunami, "A stale lightning cast started before the ordered Tsunami cannot arm.");
        gate.Observe(Territory, [P4()], 8_100);
        gate.Observe(Territory, [P4(), Helper(47776, 31)], 9_000);
        Assert(gate.BlocksStart(31, Queen, 10) && gate.BlocksStart(31, Hypercharge, 0) &&
            gate.BlocksStart(31, Wildfire, 10) && !gate.BlocksStart(31, BlazingShot, 10) && !gate.BlocksStart(23, Queen, 10),
            "Only new MCH starts must be held, not existing Overheat shots or another job.");
        gate.Observe(Territory, [P4(49738)], 10_000);
        Assert(gate.Evidence == XaiverDmuP4Evidence.TerminalUpsurge, "Second 49738 belongs to the armed terminal chain.");

        var live = new XaiverTimelinePlayback();
        live.Load(XaiverTimelinePlan.Parse("""
            {"Root":{"Type":"action","Actions":[
               {"Type":"queueaction","JobId":31,"ActionId":17209},
               {"Type":"forceaction","JobId":31,"ActionId":16501},
               {"Type":"queueaction","JobId":31,"ActionId":2878},
               {"Type":"queueaction","JobId":31,"ActionId":36978}
            ]}}
            """));
        var context = new XaiverTimelineContext(99, 31, Territory);
        Assert(live.Arm(context, false, useLiveSkills: true), "Authorised combat timeline should arm.");
        live.Observe(context, true, 10_500);
        live.Process();
        Assert(live.NextLiveSkill()?.ActionId is Queen or Wildfire, "Force must enter the authorized queue first.");
        live.DropLiveSkills(cue => gate.BlocksStart(cue.Job, cue.ActionId, 10), XaiverDmuMachinistBurstGate.DropReason);
        Assert(live.NextLiveSkill()?.ActionId == BlazingShot, "Both Force and Queue starts must be consumed without dropping the existing shot.");

        gate.Observe(Territory, [P5(false), new(12, 0x482B, true, false, 0)], 11_000);
        gate.Observe(Territory, [], 91_000); // No time-based release; also covers a missing player snapshot during death.
        Assert(gate.BlocksStart(31, Queen, 12) && !gate.P5FirstTargetableAt.HasValue,
            "Empty observation, non-targetable P5 and other actor must not release the hold.");
        gate.Observe(Territory, [P4(), P5(true)], 91_500);
        Assert(gate.BlocksStart(31, Hypercharge, 20), "P4 still targetable means conflicting phase evidence.");
        gate.Observe(Territory, [P4(defeated: true), P5(true), P5(true, 21)], 92_000);
        Assert(!gate.P5FirstTargetableAt.HasValue, "Ambiguous duplicate P5 is not positive evidence.");
        gate.Observe(Territory, [P4(defeated: true), P5(true)], 92_500);
        Assert(gate.P5FirstTargetableAt == 92_500 && !gate.BlocksStart(31, Hypercharge, 20) &&
            !gate.BlocksStart(31, Wildfire, 20) && gate.BlocksStart(31, Wildfire, 12) &&
            gate.BlocksStart(31, Queen, 12), "Release only for the positively selectable P5 instance.");
        Assert(gate.P4NativeDeathObservedAt is null &&
            gate.P4ReleaseEvidence == XaiverDmuP4ReleaseEvidence.OrderedP4AndSelectableP5,
            "Same marked actor disappeared before unique P5; checkpoint not presented as native death.");
        live.FinishLiveSkill(live.NextLiveSkill()!.Value, true, "test");
        Assert(live.NextLiveSkill() is null, "Transition instructions must not reappear on release.");

        Assert(!gate.CanAlignReturnQueen(20, 90, 18) && !gate.CanAlignReturnQueen(20, 100, 0) &&
            !gate.CanAlignReturnQueen(20, 100, 5.408f) && gate.CanAlignReturnQueen(20, 100, 15),
            "The return override uses actual carried Battery and available observed buff time.");
        gate.ObserveConfirmedQueenSpend(12);
        Assert(gate.CanAlignReturnQueen(20, 100, 15), "Unrelated target must not consume the receipt.");
        gate.ObserveConfirmedQueenSpend(20);
        Assert(!gate.CanAlignReturnQueen(20, 100, 15), "Only one verified return Queen debit consumes the override.");
        gate.Observe(Territory, [P5(false)], 120_000);
        Assert(gate.BlocksStart(31, Hypercharge, 20), "Unavailable P5 cannot start a new burst.");
        gate.Observe(Territory, [P5(true)], 121_000);
        Assert(gate.P5FirstTargetableAt == 92_500, "A later visibility change must not reset the phase clock.");
        gate.Reset(); // The adapter does this on DutyWiped or DutyRecommenced, not local death.
        Assert(!gate.BlocksStart(31, Queen, 10) && !gate.P5FirstTargetableAt.HasValue,
            "A confirmed pull boundary must clear all target and burst evidence.");
    }

    private static void CheckP4TerminalEvidence()
    {
        var gate = new XaiverDmuMachinistBurstGate();
        gate.Observe(Territory, [P4(49884)], 100);
        gate.Observe(Territory, [new(11, 0x482B, false, true, 0, NativeDead: true), P4()], 200);
        Assert(gate.P4NativeDeathObservedAt is null, "Another instance cannot attest mapped P4 death.");
        gate.Observe(Territory, [P4(targetable: false, defeated: true, nativeDead: true), P5(false)], 300);
        Assert(gate.P4NativeDeathObservedAt == 300 &&
            gate.P4ReleaseEvidence == XaiverDmuP4ReleaseEvidence.None,
            "Exact actor death does not itself release P5.");
        gate.Observe(Territory, [P5(true)], 400);
        Assert(gate.P4ReleaseEvidence == XaiverDmuP4ReleaseEvidence.NativeP4DeathAndSelectableP5,
            "Unique positive P5 can release with separately recorded exact P4 death.");

        gate.Reset();
        gate.Observe(Territory, [P4(49884)], 500);
        gate.Observe(Territory, [P4(targetable: false, defeated: true, nativeDead: true)], 600);
        gate.Observe(Territory, [P4()], 700);
        gate.Observe(Territory, [P5(true)], 800);
        Assert(gate.P4ReleaseEvidence == XaiverDmuP4ReleaseEvidence.MappedP4AndSelectableP5 &&
            gate.P4NativeDeathObservedAt is null, "Contradictory living sample removes native death proof; don't stall a valid positive P5.");
    }

    private static void CheckP1ToP2()
    {
        var gate = new XaiverDmuMachinistBurstGate();
        XaiverDmuActorSample P1(ulong id, bool targetable, uint cast = 0, bool dead = false) =>
            new(id, 99, targetable, dead, cast, 70, 100);
        XaiverDmuActorSample Boss(ulong id, bool targetable) =>
            new(id, 0x4C32, targetable, false, 0, 100, 100);
        gate.Observe(Territory, [P1(55, true, 50179), P1(56, true, 50179)], 100);
        Assert(!gate.TracksP1Actor(55), "Do not pick an ambiguous opening source.");
        gate.Observe(Territory, [P1(55, true, 50179)], 200);
        gate.Observe(Territory, [P1(56, true, 47801)], 300);
        gate.Observe(Territory, [P1(55, false)], 400);
        Assert(!gate.HoldingP1ToP2, "Wrong-source TeleTrouncing does not attest late P1.");
        gate.Observe(Territory, [P1(55, true, 47801)], 500);
        gate.Observe(Territory, [], 600);
        gate.Observe(Territory, [P1(55, false, dead: true)], 700);
        Assert(!gate.HoldingP1ToP2, "Unknown absence or death does not attest a living retreat.");
        gate.Observe(Territory, [P1(55, false), Boss(57, true)], 800);
        Assert(gate.HoldingP1ToP2 && gate.BlocksStart(31, Wildfire, 55) &&
            !gate.BlocksStart(31, BlazingShot, 55), "Same-source positive retreat, not same-frame P2 release.");
        gate.Observe(Territory, [Boss(57, false)], 900);
        gate.Observe(Territory, [Boss(57, true), Boss(58, true)], 1000);
        gate.Observe(Territory, [P1(55, true), Boss(57, true)], 1100);
        Assert(gate.HoldingP1ToP2, "No ambiguous, conflicting or untargetable release.");
        gate.Observe(Territory, [Boss(57, true)], 1200);
        Assert(!gate.HoldingP1ToP2, "Unique actual targetability releases and permits learning P2 actor.");
    }

    private static void CheckP3ToP4()
    {
        var gate = new XaiverDmuMachinistBurstGate();
        XaiverDmuActorSample P2(bool targetable) => new(40, 0x4C32, targetable, false, 0, 60, 100);
        XaiverDmuActorSample P3(ulong actor, uint oid, bool dead = false, bool zeroWithoutDead = false) =>
            new(actor, oid, !dead, dead || zeroWithoutDead, 0, dead || zeroWithoutDead ? 0u : 100u, 100, dead);
        XaiverDmuActorSample Kefka(ulong actor, bool targetable, uint cast = 0) =>
            new(actor, 0x482B, targetable, false, cast, 100, 100);

        void EnterP3()
        {
            gate.Reset();
            gate.Observe(Territory, [P2(true)], 10);
            gate.Observe(Territory, [P2(false)], 20);
            gate.Observe(Territory, [P3(51, 0x4C35), P3(52, 0x4C34), Kefka(53, true)], 30);
        }

        EnterP3();
        gate.Observe(Territory, [P3(52, 0x4C34, dead: true), P3(90, 0x4C35, dead: true)], 40);
        gate.Observe(Territory, [], 50);
        gate.Observe(Territory, [P3(51, 0x4C35, zeroWithoutDead: true)], 60);
        Assert(!gate.HoldingP3ToP4, "Unknown absence, dead lookalike and zero HP without native IsDead do not attest both terminals.");
        gate.Observe(Territory, [P3(51, 0x4C35, dead: true), Kefka(53, true)], 70);
        Assert(gate.HoldingP3ToP4 && gate.BlocksStart(31, Queen, 53) &&
            gate.BlocksStart(31, Wildfire, 53) && gate.BlocksStart(31, Hypercharge, 0) &&
            !gate.BlocksStart(31, BlazingShot, 53), "Both confirmed deaths hold new starts, not an ongoing burst.");
        gate.Observe(Territory, [Kefka(53, true)], 99_000);
        gate.Observe(Territory, [Kefka(53, true), Kefka(54, true)], 100_000);
        Assert(gate.HoldingP3ToP4, "Persistent shared OID or ambiguous two actors cannot release on elapsed time.");
        gate.Observe(Territory, [Kefka(53, true, 49884), P3(51, 0x4C35)], 100_010);
        Assert(gate.HoldingP3ToP4, "A positive contradictory living observation blocks release.");
        gate.Observe(Territory, [Kefka(53, true, 49884), P3(51, 0x4C35, dead: true)], 100_020);
        Assert(!gate.HoldingP3ToP4 && !gate.BlocksStart(31, Wildfire, 53), "Exact source-pinned P4 role can release an old shared-OID actor.");

        EnterP3();
        gate.Observe(Territory, [P3(51, 0x4C35, dead: true), P3(52, 0x4C34, dead: true)], 40);
        gate.Observe(Territory, [Kefka(54, false)], 50);
        Assert(gate.HoldingP3ToP4, "A new P4 actor that is untargetable is not a release.");
        gate.Observe(Territory, [Kefka(54, true)], 60);
        Assert(!gate.HoldingP3ToP4, "Unique newly targetable P4 can release immediately without waiting for 49884.");
    }

    private static void CheckP2ToP3()
    {
        var gate = new XaiverDmuMachinistBurstGate();
        XaiverDmuActorSample Boss(ulong actor, bool targetable, uint hp = 51, bool dead = false) =>
            new(actor, 0x4C32, targetable, dead, 0, hp, 100);
        XaiverDmuActorSample Exdeath(ulong id, bool targetable) =>
            new(id, 0x4C35, targetable, false, 0, 100, 100);

        gate.Observe(Territory, [Boss(40, false)], 100);
        Assert(!gate.HoldingP2ToP3, "Missing a prior positive P2 identity is not a verified retreat.");
        gate.Observe(Territory, [Boss(40, true)], 200);
        gate.Observe(Territory, [], 300);
        gate.Observe(Territory, [Boss(41, false), Boss(40, false, 100)], 400);
        gate.Observe(Territory, [Boss(40, false, 0, true)], 500);
        Assert(!gate.HoldingP2ToP3, "Missing, wrong-instance, full-HP and dead P2 samples do not attest retreat.");
        gate.Observe(Territory, [Boss(40, false), Exdeath(45, true)], 600);
        Assert(gate.HoldingP2ToP3 && gate.BlocksStart(31, Wildfire, 40) &&
            gate.BlocksStart(31, Queen, 40) && gate.BlocksStart(31, Hypercharge, 0) &&
            !gate.BlocksStart(31, BlazingShot, 40) && !gate.BlocksStart(31, 7410, 40),
            "Confirmed retreat holds new starts only, without dropping normal GCDs or relabeling same-frame P3.");
        gate.Observe(Territory, [], 100_000);
        gate.Observe(Territory, [Exdeath(45, false)], 101_000);
        gate.Observe(Territory, [Exdeath(45, true), Exdeath(46, true)], 102_000);
        gate.Observe(Territory, [Boss(40, true), Exdeath(45, true)], 103_000);
        Assert(gate.HoldingP2ToP3, "No clock, non-targetable, ambiguous or conflicting sample releases the hold.");
        gate.Observe(Territory, [Exdeath(45, true)], 104_000);
        Assert(!gate.HoldingP2ToP3 && !gate.BlocksStart(31, Wildfire, 45), "Verified selectable Exdeath reopens ordinary selection.");
        gate.Reset();
        gate.Observe(Territory, [Boss(40, false)], 105_000);
        Assert(!gate.HoldingP2ToP3, "A new pull must not retain prior P2 identity.");
    }
}
