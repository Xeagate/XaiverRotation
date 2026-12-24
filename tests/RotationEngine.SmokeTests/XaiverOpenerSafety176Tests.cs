using XaiverRotation.Engine;

namespace XaiverRotation.SmokeTests;

internal static class XaiverOpenerSafety176Tests
{
    internal static void Run()
    {
        var checks = new (string, Action)[]
        {
            ("countdown cannot reappear after disappearance", CountdownReappearing),
            ("late first combat cannot bypass countdown grace", LateCombat),
            ("upward sample jitter cannot accumulate into a restart", CountdownJitter),
            ("armed sequence does not follow a caller's mutable list", ArmSnapshots),
            ("unsent or duplicate success cannot advance an action", AcceptanceRequiresAttempt),
            ("0GCD is separate, selected, bounded and never a countdown action", ZeroGcd),
        };
        var failures = new List<string>();
        foreach (var (name, check) in checks)
        {
            try { check(); }
            catch (Exception ex) { failures.Add($"{name}: {ex.Message}"); }
        }
        if (failures.Count != 0) throw new Exception(string.Join("\n", failures));
        Console.WriteLine($"PASS: {checks.Length} opener continuity and sequence ownership regressions.");
    }

    private static void CountdownReappearing()
    {
        var queue = new XaiverOpenerSequence();
        queue.Arm([Gcd(0, 1)]);
        Require(queue.Next(1_000, false, 0, 350) is null && queue.IsActive, "last countdown should stay armed");
        Require(queue.Next(1_100, false, 0, null) is null && queue.IsActive, "brief missing status can wait for combat");
        Require(queue.Next(1_150, false, 0, 400) is null && !queue.IsActive, "a visible countdown after the gap must not renew the previous pull");
        Require(queue.Next(1_200, true, 0, null) is null, "replacement pull must never issue this action");
    }

    private static void LateCombat()
    {
        var queue = new XaiverOpenerSequence();
        queue.Arm([Gcd(0, 1)]);
        queue.Next(1_000, false, 0, 350);
        queue.Next(1_100, false, 0, null);
        Require(queue.Next(3_101, true, 0, null) is null && !queue.IsActive, "a first combat frame after the grace must not submit");
        queue.Arm([Gcd(0, 1)]);
        queue.Next(4_000, false, 0, 350);
        queue.Next(4_100, false, 0, null);
        Require(queue.Next(4_200, true, 0, null) is { Slot: 1 }, "timely actual combat after countdown should still execute the opener");
    }

    private static void CountdownJitter()
    {
        var queue = new XaiverOpenerSequence();
        queue.Arm([Gcd(0, 1)]);
        queue.Next(1_000, false, 0, 1_000);
        queue.Next(1_025, false, 0, 1_200);
        Require(queue.IsActive, "native sampling tolerance must still allow a one-time small discrepancy");
        queue.Next(1_050, false, 0, 1_400);
        Require(!queue.IsActive, "multiple upward samples must compare against the minimum already observed");
    }

    private static void ArmSnapshots()
    {
        var queue = new XaiverOpenerSequence();
        var callerList = new List<XaiverOpenerAction> { Gcd(0, 1), Gcd(2500, 2) };
        queue.Arm(callerList);
        callerList[0] = Gcd(0, 99);
        callerList.RemoveAt(1);
        Require(queue.PendingCount == 2 && queue.Next(1000, true, 0, null) is { Slot: 1 },
            "preflight-validated action order must be retained after caller mutation");
    }

    private static void AcceptanceRequiresAttempt()
    {
        var queue = new XaiverOpenerSequence();
        queue.Arm([Gcd(0, 1), Gcd(2500, 2)]);
        queue.Accepted();
        Require(queue.PendingCount == 2, "cannot consume a step without a submission");
        Require(queue.Next(1_000, true, 0, null) is { Slot: 1 }, "first GCD must be eligible");
        queue.BackoffNativeReject(1_000);
        queue.Accepted();
        Require(queue.PendingCount == 2, "a rejection cannot later count as acceptance");
        Require(queue.Next(1_100, true, 100, null) is { Slot: 1 }, "a legitimate retry can submit");
        queue.Accepted();
        queue.Accepted();
        Require(queue.PendingCount == 1 && queue.PendingStep is { Slot: 2 }, "duplicate acknowledgement cannot consume the next step");
    }

    private static void ZeroGcd()
    {
        const string json = """
          {"schemaVersion":1,"title":"0GCD","durationSeconds":10,"Meta":{"JobId":31},
             "executeOpener":true,"zeroGcd":{"enabled":true,"name":"整備","actionId":2876,"leadSeconds":0.9,"self":true},
             "opener":[{"gcd":"鑽頭","actionId":16498,"gcdSeconds":2.5,"weaves":[{"name":"彈射","actionId":2874,"offsetSeconds":0.7}]}]}
          """;
        var plan = XaiverTimelinePlan.Parse(json);
        Require(plan.OpenerActions.Count == 3 && plan.OpenerActions[0] is
            { BeforeFirstGcd: true, Slot: 0, Kind: XaiverOpenerActionKind.Ability, At: 0, ExpiresAt: 900 } &&
            plan.OpenerActions[1] is { BeforeFirstGcd: false, Slot: 1, At: 900 } &&
            plan.OpenerActions[2] is { Slot: 1, At: 1600 }, "zero ability precedes GCD1; later timing derives from GCD1.");
        var off = XaiverTimelinePlan.Parse(json.Replace("\"enabled\":true", "\"enabled\":false"));
        Require(off.OpenerActions.Count==2 && off.OpenerActions[0].At==0, "disabled zero slot must preserve old timing");
        var draft = XaiverTimelinePlan.Parse(json.Replace("\"executeOpener\":true", "\"executeOpener\":false"));
        Require(draft.OpenerActions.Count==0 && draft.Preview.Any(x=>x.Label.StartsWith("0GCD")), "saved planning draft has no execution grant");
        foreach (var invalid in new[]{json.Replace("0.9","0.2"),json.Replace("0.9","1.6"),json.Replace("\"opener\":[", "\"countdown\":[{\"name\":\"precast\",\"actionId\":16498,\"secondsRemaining\":2,\"precast\":true}],\"opener\":[")})
        {
            try { XaiverTimelinePlan.Parse(invalid); throw new Exception("invalid zero slot accepted"); }
            catch (FormatException) {}
        }
        var queue=new XaiverOpenerSequence();
        queue.Arm(plan.OpenerActions);
        Require(queue.Next(1000,false,0,3000)==null && queue.IsActive, "zero ability must never execute in countdown");
        Require(queue.Next(4000,true,0,null)?.BeforeFirstGcd==true,"zero ability may issue only on combat");
        queue.Accepted();
        Require(queue.Next(4800,true,800,null)==null && queue.Next(4900,true,900,null)?.Slot==1,"GCD1 after window");
        queue.Accepted();
        Require(queue.ConfirmedWeaves==0, "zero slot does not consume first GCD's weave budget");
        queue.Arm(plan.OpenerActions);
        Require(queue.Next(5000,true,0,null)?.BeforeFirstGcd==true && queue.SkipIssuedZeroGcd(), "observed native GCD retires unsent zero slot");
        Require(!queue.SkipIssuedZeroGcd() && queue.Next(5900,true,900,null)?.Slot==1,"no replay after skip");
        queue.Arm(plan.OpenerActions);
        var skipped = new List<XaiverTimelineJournalState>();
        Require(queue.Next(6000,true,901,null,(_,_,reason,_) => skipped.Add(reason))?.Slot==1 &&
            skipped.SequenceEqual(new[]{XaiverTimelineJournalState.Expired}), "expired zero slot never catches up");
        Require(XaiverOpenerValidation.CheckAction(plan.OpenerActions[0],new(true,false,true,2,false,true,false))
            == XaiverOpenerIssue.WrongKind, "GCD category cannot serve as zero ability");
    }

    private static XaiverOpenerAction Gcd(long at, int slot) =>
        new(at, at + 1200, 16498, "鑽頭", XaiverOpenerActionKind.Gcd, false, Slot: slot);

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }
}
