using XaiverRotation.Engine;

namespace XaiverRotation.SmokeTests;

internal static class XaiverTeachingPendingAndSixtyTests
{
    internal static void Run()
    {
        static void Check(bool ok, string label)
        { if (!ok) throw new Exception("Teaching/burst regression: " + label); }
        var p = new XaiverTeachingPendingHighlight();
        var scope = new XaiverTeachingPendingHighlight.Scope(32, 100, 733, 200, true);
        uint Read(uint candidate, uint queued, uint casting, ushort sent, ushort ack, long tick, bool expectedHeld,
            XaiverTeachingPendingHighlight.Scope? next = null)
        {
            var row = p.Resolve(next ?? scope, candidate, queued, casting, sent, ack, tick, out var held);
            Check(held == expectedHeld, $"pending state at {tick}");
            return row;
        }
        // Accepted ordinary GCD; no fresh recommendation for 450ms while native prequeue exists.
        p.Accept(scope, 3617, 10, 1000);
        Check(Read(0, 3617, 0, 10, 10, 1450, true) == 3617, "queued row did not blink out");
        Check(Read(3623, 0, 0, 11, 10, 1470, true) == 3617, "queue handoff waits for handled sequence");
        Check(Read(3623, 0, 0, 11, 11, 1490, false) == 3623, "confirmation immediately advances");
        // Cast acknowledgement is not the end of an actual readbar.
        p.Accept(scope, 3624, 12, 2000);
        Check(Read(0, 0, 3624, 12, 12, 2200, true) == 3624, "acknowledged cast persists");
        Check(Read(0, 0, 3624, 12, 12, 5000, true) == 3624, "exact cast outlives normal hint age");
        Check(Read(3617, 0, 0, 12, 12, 5010, false) == 3617, "cast finish advances");
        // Manual action that matches previous rendered advice, and another skill in the queue.
        Check(Read(0, 999, 3617, 13, 13, 5100, true) == 3617, "manual exact cast remains");
        Check(Read(0, 999, 0, 14, 13, 5140, false) == 0, "different queue cannot reuse stale advice");
        p.Accept(scope, 3623, 15, 6000);
        Check(Read(0, 0, 0, 15, 14, 6100, true) == 3623, "known accepted sequence waits");
        Check(Read(0, 0, 0, 15, 14, 7001, false) == 0, "unconfirmed sequence expires");
        p.Accept(scope, 3623, 16, 7200);
        Check(Read(0, 0, 0, 17, 15, 7250, false) == 0, "unlinked sequence cannot retain recommendation");
        p.Accept(scope, 3623, 17, 7300);
        Check(Read(0, 3623, 0, 17, 16, 7320, false, scope with {Target=201}) == 0, "target change clears");
        p.Accept(scope, 3623, 17, 7400);
        Check(Read(0, 3623, 0, 17, 16, 7420, false, scope with {Job=37}) == 0, "job change clears");
        p.Accept(scope, 3623, 17, 7500);
        p.Clear();
        Check(Read(0, 3623, 0, 17, 16, 7520, false) == 0, "explicit teaching/rotation reset clears");
        // A separate preview planner cannot inject a different skill into the
        // active controller; manual play still uses the independent advisory.
        XaiverActionTraceEntry actual = new(3617, "actual", 8000), forecast = new(7393, "preview", 8000);
        Check(XaiverHotbarTeachingPolicy.ChooseRecommendation(true, null, forecast) is null, "auto without real proposal never guesses preview");
        Check(XaiverHotbarTeachingPolicy.ChooseRecommendation(true, actual, forecast) == actual, "auto real proposal wins");
        Check(XaiverHotbarTeachingPolicy.ChooseRecommendation(false, null, forecast) == forecast, "manual play still has read-only advice");
        p.Accept(scope, 3617, 21, 8000);
        Check(Read(7393, 0, 0, 21, 21, 8010, true) == 3617, "instant accepted actual overrides mismatched preview once");
        Check(Read(7393, 0, 0, 21, 21, 8020, false) == 7393, "receipt cannot stick after confirmation");
        p.Accept(scope, 7390, 22, 9000);
        Check(p.Resolve(scope, 3617, 3625, 0, 22, 21, 9510, out var morphHeld, 7390) == 7390 && morphHeld,
              "verified native base slot/morph queue retains actual adjusted skill, not preview");
        Check(Read(3617, 999, 0, 23, 21, 9520, false) == 0, "new unrelated native queue masks stale advice");
        p.Clear();
        Check(Read(3617, 999, 0, 30, 29, 9600, false) == 0, "manual different queued action is not old advice");
        // Every job with a 60 toggle: actual starters incl base, upgrades,
        // automatic final-send check when toggle changes after proposal; 120 unaffected.
        (uint Job, uint Root, uint Morph)[] blockers =
        [
            (19,20,0),(19,7383,36921),(21,38,7389),(32,3625,7390),
            (32,3641,0),(32,3643,0),(37,16138,0),(37,16159,0),
            (20,7395,0),(22,85,0),(22,3555,0),(30,2264,0),(30,2258,36958)
        ];
        foreach (var (job,root,morph) in blockers)
        {
            Check(!XaiverTankBurstPreparation.HoldsSixtySecondAction(job, true, root, morph), "enabled allows planning");
            Check(XaiverTankBurstPreparation.HoldsSixtySecondAction(job, false, root, morph), "disabled rejects next final send");
            Check(XaiverTankBurstPreparation.HoldsSixtySecondAction(job, false, root), "base action blocked without morph");
            if (morph != 0) Check(XaiverTankBurstPreparation.HoldsSixtySecondAction(job, false, morph), "adjusted final dispatch also blocked");
        }
        (uint Job, uint Root, uint Morph)[] preserves =
        [
            (19,7383,36922),(21,7389,25753),(32,3639,25755),(32,7392,36928),
            (32,16472,0),(32,7393,0),(32,3638,0),(32,3639,0),(37,16153,0),
            (37,16146,0),(20,7396,0),(22,3555,7400),(30,2248,36957),(31,2878,0)
        ];
        foreach (var (job,root,morph) in preserves)
            Check(!XaiverTankBurstPreparation.HoldsSixtySecondAction(job, false, root, morph), "ordinary/proc/120 remains legal");
        Check(XaiverJobCombatOptions.HoldsBurst(32,XaiverJobCombatOption.HoldBurst,16472,0,100) &&
            !XaiverJobCombatOptions.HoldsBurst(32,XaiverJobCombatOption.HoldBurst,7390,0,100),
            "existing independent 120 switch semantics unchanged");
        Console.WriteLine("Teaching exact pending and seven supported 60-second toggles passed.");
    }
}
