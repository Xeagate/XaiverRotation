using XaiverRotation.Engine;

internal static class XaiverRaidBindingExecutionPolicyTests
{
    internal static void Run()
    {
        var epoch = new XaiverRaidExecutionEpoch(887, 71, 4, 5, 2);
        var boss = new XaiverRaidLiveBoss(81, 0x2C55, true, true, true);
        var obs = new XaiverRaidBindingObservation(epoch, boss, 18557, 1000, 1125, true, true);
        var frame = new XaiverRaidBindingSubmission(epoch, boss, 81, 31, 2878, 1250, true, true, false);
        static void Check(bool ok, string label)
        {
            if (!ok) throw new Exception("Raid binding admission fixture: " + label);
        }
        Check(!XaiverRaidBindingExecutionPolicy.TryCreate(obs with { Boss = boss with { Targetable = false } }, 18557, 31, 2878).HasValue,
            "A mechanic cast can still be hinted at without a ticket when the actor is unavailable.");
        Check(!XaiverRaidBindingExecutionPolicy.TryCreate(obs with { Boss = boss with { Unambiguous = false } }, 18557, 31, 2878).HasValue,
            "Duplicate battle NPCs cannot produce an executable ticket.");
        Check(!XaiverRaidBindingExecutionPolicy.TryCreate(obs with { CastOnset = 0 }, 18557, 31, 2878).HasValue,
            "A stale cast cannot be armed by late target selection.");
        Check(!XaiverRaidBindingExecutionPolicy.TryCreate(obs, 18522, 31, 2878).HasValue,
            "An unrelated phase cast cannot mint the ticket.");
        var maybe = XaiverRaidBindingExecutionPolicy.TryCreate(obs, 18557, 31, 2878);
        Check(maybe.HasValue, "An observed boss cast can create an opt-in ticket.");
        var t = maybe.GetValueOrDefault();

        XaiverRaidBindingPermit Permit(XaiverRaidBindingSubmission f, long now = 1300)
            => XaiverRaidBindingExecutionPolicy.Check(t, f, now);
        Check(Permit(frame) == XaiverRaidBindingPermit.Permit, "Matching pull/phase/window/target and fresh snapshot.");
        Check(Permit(frame with { Boss = boss with { Targetable = false } }) == XaiverRaidBindingPermit.BossUnavailable,
            "Boss became unavailable while queued.");
        Check(Permit(frame with { Boss = boss with { Instance = 82 }, SelectedBossInstance = 82 }) ==
            XaiverRaidBindingPermit.WrongTarget, "Same OID but different instance is not the ticket's boss.");
        Check(Permit(frame with { SelectedBossInstance = 0 }) == XaiverRaidBindingPermit.WrongTarget,
            "No target cannot bypass dependency, even for a self-targeted offensive cooldown.");
        Check(Permit(frame with { SampleAt = 950 }) == XaiverRaidBindingPermit.StaleObservation, "Stale snapshot.");
        Check(Permit(frame with { SampleAt = 1310 }) == XaiverRaidBindingPermit.StaleObservation, "Future sample is rejected.");
        Check(Permit(frame with { SampleAt = 4200 }, 4200) == XaiverRaidBindingPermit.StaleObservation, "Expired ticket.");
        Check(Permit(frame with { PlayerAlive = false }) == XaiverRaidBindingPermit.OutOfCombat, "Personal death blocks submit.");
        Check(Permit(frame with { Epoch = epoch with { PersonalEpoch = 3 } }) == XaiverRaidBindingPermit.ChangedScope,
            "Revival changes only personal epoch; the stale ticket is rejected.");
        Check(Permit(frame with { Epoch = epoch with { Pull = 72 } }) == XaiverRaidBindingPermit.ChangedScope, "Wipe/recommence.");
        Check(Permit(frame with { Epoch = epoch with { AttackWindow = 6 } }) == XaiverRaidBindingPermit.ChangedScope,
            "Same boss returning cannot release the prior unavailable window's action.");
        Check(Permit(frame with { Epoch = epoch with { Phase = 3 } }) == XaiverRaidBindingPermit.ChangedScope, "Phase change.");
        Check(Permit(frame with { InCutscene = true }) == XaiverRaidBindingPermit.OutOfCombat, "Cutscene.");
    }
}
