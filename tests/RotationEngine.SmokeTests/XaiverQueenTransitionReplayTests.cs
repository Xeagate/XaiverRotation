using XaiverRotation.Engine;

namespace XaiverRotation.SmokeTests;

// Anonymized, relative offsets only. Observed is one historical 6→8m pull.
// Everything with a changed GCD, inserted summon or later HC is counterfactual.
// Never schedule an action from this fixture or infer a server acknowledgement.
internal static class XaiverQueenTransitionReplayTests
{
    private enum Gcd { Split, Slug, Clean, Drill, Air, Saw, Excavator, Shot, Metal }
    private readonly record struct Cast(int Time, Gcd Action);
    private static readonly Cast[] Observed =
    [
        // Start immediately after the observed first 50 debit (Heat 40).
        new(-91362, Gcd.Split), new(-88877, Gcd.Drill), new(-86344, Gcd.Air), new(-83809, Gcd.Slug),
        new(-81320, Gcd.Shot), new(-79807, Gcd.Shot), new(-78297, Gcd.Shot), new(-76787, Gcd.Shot),
        new(-75277, Gcd.Shot), new(-73758, Gcd.Clean), new(-71216, Gcd.Split), new(-68727, Gcd.Drill),
        new(-66195, Gcd.Slug), new(-63702, Gcd.Saw), new(-61166, Gcd.Excavator), new(-58675, Gcd.Clean),
        new(-56142, Gcd.Split), new(-53650, Gcd.Slug), new(-51120, Gcd.Clean), new(-48618, Gcd.Drill),
        new(-46086, Gcd.Air), new(-43554, Gcd.Split), new(-41057, Gcd.Slug), new(-38565, Gcd.Clean),
        new(-36024, Gcd.Shot), new(-34508, Gcd.Shot), new(-32990, Gcd.Shot),
        new(-31519, Gcd.Shot), new(-29964, Gcd.Shot), new(-28452, Gcd.Drill),
        new(-25920, Gcd.Split), new(-23431, Gcd.Slug), new(-20899, Gcd.Clean),
        new(-18410, Gcd.Split), new(-15871, Gcd.Slug), new(-13379, Gcd.Clean),
        new(-10846, Gcd.Split), new(-8312, Gcd.Drill), new(-5777, Gcd.Air),
        new(-3245, Gcd.Saw), new(-710, Gcd.Excavator), new(1779, Gcd.Metal),
        new(4319, Gcd.Shot), new(5791, Gcd.Shot), new(7353, Gcd.Shot),
        new(8872, Gcd.Shot), new(10387, Gcd.Shot), new(11896, Gcd.Drill),
        new(14435, Gcd.Slug), new(16931, Gcd.Clean), new(19469, Gcd.Split),
        new(21963, Gcd.Slug), new(24508, Gcd.Shot), new(26028, Gcd.Shot), new(27501, Gcd.Shot),
        new(29053, Gcd.Shot), new(30568, Gcd.Shot), new(32079, Gcd.Drill), new(34614, Gcd.Air), new(37152, Gcd.Clean),
    ];

    private enum Route { Original, SwapFor60, BankFor70 }
    private static Cast[] Sequence(Route route) => route switch
    {
        Route.Original => Observed,
        Route.SwapFor60 => Observed.Select(c => c.Time switch
        {
            -61166 => new Cast(c.Time, Gcd.Clean),
            -58675 => new Cast(c.Time, Gcd.Excavator),
            _ => c,
        }).ToArray(),
        // Shift 5 pre-burst shots to the second burst slot. Insert 3 combo GCDs
        // in their place. Slug must precede the shifted Drill, or Split expires.
        Route.BankFor70 => Observed.Where(c => c.Time is not (>= -36024 and <= -29964)
                and not (>= 11896 and <= 21963))
            .Concat(new Cast[] { new(-36024, Gcd.Split), new(-33524, Gcd.Slug), new(-31024, Gcd.Clean),
                new(11896, Gcd.Slug), new(14435, Gcd.Shot), new(15935, Gcd.Shot), new(17435, Gcd.Shot),
                new(18935, Gcd.Shot), new(20435, Gcd.Shot), new(21963, Gcd.Drill) })
            .OrderBy(c => c.Time).ToArray(),
        _ => throw new ArgumentException(),
    };

    private static void Require(bool value, string name)
    {
        if (!value) throw new Exception($"Queen transition replay: {name}");
    }

    // +/- millisecond-level jitter in observed network event timestamps is
    // not equivalent to a client action lock. Check a hypothetical legal slot
    // and demand a separate debit before counting anything as spent.
    private static bool MayCountDebit(bool enabled = true, bool ready = true, bool accepted = true,
        int elapsed = 623, int receiptDelay = 446, int petGone = -72775, float actionLock = 0,
        bool observedDebit = true, int used = 0)
    {
        const int start = -61166, next = -58675;
        int at = start + elapsed;
        if (!enabled || !ready || petGone >= at || at >= next ||
            !XaiverWeaveBudget.CanWeave(used, (next - at) / 1000f, false, actionLock))
            return false;
        var submission = new XaiverQueenSubmission();
        submission.BeginScan();
        if (!submission.TryAttempt() || !accepted) return false;
        submission.Accepted();
        if (receiptDelay < 0 || at + receiptDelay >= next || receiptDelay >= 1800) return false;
        return submission.Observe(at + receiptDelay, at + 1800, false, observedDebit) == XaiverQueenReceipt.DebitOnly;
    }

    private static (int Spill, int Transition, int Burst, int Heat, int HeatLoss) Replay(Route route, int debitAfter)
    {
        int battery = 0, heat = 40, spill = 0, heatLoss = 0, combo = 0, expires = 0;
        int saw = int.MinValue, transition = 0, burst = 0, heatAtWildfire = 0;
        int[] hc = route == Route.BankFor70 ? [-83276, 2358, 12476, 22587] : [-83276, -37986, 2358, 22587];
        int shots = 0, next = 0, lastGcd = -100000, lastInterval = 2500;
        var actions = Sequence(route);
        foreach (var c in actions)
        {
            Require(c.Time - lastGcd >= lastInterval - 50, "GCD spacing");
            lastGcd = c.Time;
            lastInterval = c.Action == Gcd.Shot ? 1500 : 2500;
            if (next < hc.Length && hc[next] < c.Time)
            {
                Require(shots == 0 && (next == 0 || hc[next] - hc[next - 1] >= 10000), "HC spacing");
                if (hc[next] != 2358) heat -= 50; // 2358 consumed observed Hypercharged, not Reassemble.
                Require(heat >= 0, "paid Hypercharge");
                shots = 5;
                next++;
            }
            Require((shots > 0) == (c.Action == Gcd.Shot), "5 consecutive shots");
            if (shots > 0) shots--;
            if (c.Action == Gcd.Saw) saw = c.Time;
            if (c.Action == Gcd.Excavator)
            {
                Require(saw != int.MinValue && c.Time - saw is > 0 and < 30000, "Excavator expiry");
                saw = int.MinValue;
            }
            if (c.Action is Gcd.Split or Gcd.Slug or Gcd.Clean)
            {
                Require((int)c.Action == combo && (combo == 0 || c.Time < expires), "combo order / timeout");
                combo = (combo + 1) % 3;
                expires = c.Time + 30000;
                heatLoss += Math.Max(0, heat + 5 - 100);
                heat = Math.Min(100, heat + 5);
            }
            battery += c.Action switch { Gcd.Clean => 10, Gcd.Air or Gcd.Saw or Gcd.Excavator => 20, _ => 0 };
            spill += Math.Max(0, battery - 100);
            battery = Math.Min(100, battery);
            if (c.Time == debitAfter)
            {
                Require(battery >= 50, "eligible transition");
                transition = battery;
                battery = 0;
            }
            if (c.Time == -5777) { burst = battery; battery = 0; } // observed Q at -5200 before next GCD
            if (c.Time == -710) heatAtWildfire = heat;
            if (c.Time == 19469)
            {
                Require(battery == 50, "observed +20048 Q");
                battery = 0;
            }
        }
        Require(next == hc.Length && shots == 0, "all HC shots through +37s");
        Require(actions.Count(c => c.Time is >= 623 and < 10607) == 6, "six GCDs in recorded Wildfire interval");
        foreach (var tool in new[] { Gcd.Drill, Gcd.Air, Gcd.Saw, Gcd.Excavator, Gcd.Metal, Gcd.Shot })
            Require(actions.Count(c => c.Action == tool) == Observed.Count(c => c.Action == tool), $"count of {tool}");
        CheckDrillCharges(actions);
        return (spill, transition, burst, heatAtWildfire, heatLoss);
    }

    private static void CheckDrillCharges(Cast[] actions)
    {
        // Conditional model: two charges at the first recorded Drill and a
        // continuous 20s recharge; no claims about native charge snapshots.
        int[] previous = [-489347, -471706, -469167, -449009, -428873, -408722, -388661, -368477, -340741, -320570,
            -307976, -280278, -267696, -247585, -219796, -207205, -187006, -166806, -149239, -129150, -109004];
        var recharges = new Queue<int>();
        foreach (var t in previous.Concat(actions.Where(c => c.Action == Gcd.Drill).Select(c => c.Time)))
        {
            while (recharges.Count > 0 && recharges.Peek() <= t) recharges.Dequeue();
            Require(recharges.Count < 2, "Drill must be charged");
            if (t == 21963)
                Require(recharges.Count == 1 && recharges.Peek() == 30653, "no charge cap before moved Drill");
            recharges.Enqueue((recharges.Count == 0 ? t : recharges.Last()) + 20000);
        }
    }

    internal static void Run()
    {
        Require(MayCountDebit() && MayCountDebit(receiptDelay: 1100), "room for modeled acceptance and receipt");
        Require(!MayCountDebit(enabled: false) && !MayCountDebit(ready: false) && !MayCountDebit(accepted: false) &&
            !MayCountDebit(observedDebit: false) && !MayCountDebit(petGone: -60000) && !MayCountDebit(used: 2) &&
            !MayCountDebit(elapsed: 1700) && !MayCountDebit(actionLock: .2f) &&
            !MayCountDebit(receiptDelay: 1800) && !MayCountDebit(elapsed: 1200, receiptDelay: 1300),
            "do not count disabled, busy, blocked, rejected, late or unconfirmed requests");
        Require(Replay(Route.Original, int.MinValue) == (60, 0, 100, 35, 0), "original");
        Require(Replay(Route.SwapFor60, -61166) == (0, 60, 100, 35, 0), "50+60+100, second HC still late");
        Require(Replay(Route.BankFor70, -61166) == (0, 70, 100, 100, 5), "50+70+100, 5 heat cost");
        Require(Replay(Route.SwapFor60, int.MinValue).Spill == 60 && Replay(Route.BankFor70, int.MinValue).Spill == 70,
            "failed summon is not a debit");
        // Conditional on finding a later legal weave and receiving the debit
        // before the next producer; these are lower-Battery fallbacks, not a
        // recommendation to pre-empt another oGCD.
        foreach (var (at, spent) in new[] { (-58675, 80), (-51120, 90) })
        {
            var a = Replay(Route.SwapFor60, at);
            var b = Replay(Route.BankFor70, at);
            Require(a.Spill == 0 && b.Spill == 0 && a.Transition == spent && b.Transition == spent &&
                a.Burst == 160 - spent && b.Burst == 170 - spent, "late spend trade-off");
        }
        var pair = new XaiverMachinistDoubleBurst();
        pair.Observe(100623, 10, true, false);
        pair.Observe(102358, 8.265f, true, true);
        pair.Observe(111000, 0, true, false);
        Require(pair.CanFitFullSequence(112476, 1.959f) && pair.CanStart(112476) &&
            XaiverWeaveBudget.CanWeave(0, 1.959f, false) &&
            XaiverWeaveBudget.CanWeave(0, .953f, true), "modeled second HC / moved Reassemble");
        pair.Observe(112476, 0, true, true);
        Require(pair.Confirmed == 2 && pair.SecondsLeft(120435) > 0 && pair.SecondsLeft(120635) == 0,
            "second fifth shot has only 188 ms of timing slack");
        Console.WriteLine("PASS: 6→8m conditional counterfactuals: 50+60+100 zero spill/late HC; 50+70+100 zero spill/+5 lost Heat, 188ms margin; failures not credited.");
    }
}
