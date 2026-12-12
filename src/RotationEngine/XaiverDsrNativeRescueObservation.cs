namespace XaiverRotation.Engine;

/// <summary>Positive-only native bridge for DSR rescue. A missed corpse/despawn remains unverified, not a fallback.</summary>
internal sealed class XaiverDsrNativeRescueObservation
{
    // PR a2caabed DSW2 L534–542, L557–563; BMR pinned DSW2States L16–24.
    private static readonly uint[] EyeStageOids = [XaiverDsrRaidPreview.LeftEye, XaiverDsrRaidPreview.RightEye, 0x3147];
    private readonly ulong[] identities = new ulong[3];
    private readonly bool[] confirmedTerminal = new bool[3];
    private readonly XaiverDsrRescueEvidence rescue = new();
    private readonly XaiverRaidNativeBossWindow executionBoss = new();
    private ulong generation, sequence;
    private long lastEvidenceTick;
    private bool closed;

    public XaiverRaidAttackableBoss? CurrentAttackableBoss => executionBoss.Current;
    public bool MayHoldIntermission => !closed && rescue.Stage is (XaiverDsrRescueStage.WaitingForSpear or
        XaiverDsrRescueStage.WaitingForSpearTerminal or XaiverDsrRescueStage.WaitingForThordan);

    public void Reset()
    {
        ++generation;
        sequence = 0;
        lastEvidenceTick = -1;
        closed = false;
        Array.Clear(identities);
        Array.Clear(confirmedTerminal);
        rescue.Reset();
        executionBoss.Reset();
    }

    public void Observe(long elapsed, IReadOnlyList<XaiverDsrActor> actors)
    {
        if (generation == 0 || elapsed < 0) return;
        var native = actors.Where(a => a.NativeSnapshot && a.Id != 0).ToArray();
        if (elapsed > lastEvidenceTick && !closed)
        {
            lastEvidenceTick = elapsed;
            if (rescue.Stage == XaiverDsrRescueStage.Stopped)
            {
                for (var i = 0; i < EyeStageOids.Length; ++i)
                {
                    var oid = EyeStageOids[i];
                    var candidates = native.Where(a => a.Oid == oid).ToArray();
                    if (candidates.Length != 1) continue;
                    var actor = candidates[0];
                    if (identities[i] == 0 && !actor.Dead) identities[i] = actor.Id;
                    if (actor.Dead && actor.Id == identities[i]) confirmedTerminal[i] = true;
                }
                if (confirmedTerminal.All(x => x))
                    rescue.BeginAfterVerifiedRescueEntry(XaiverDsrRaidPreview.Territory, generation);
            }
            if (rescue.Stage != XaiverDsrRescueStage.Stopped)
                rescue.Observe(generation, ++sequence, native.Select(a => new XaiverDsrRescueActor(a.Id, a.Oid, a.Targetable, a.Dead)).ToArray());
        }

        if (rescue.Stage == XaiverDsrRescueStage.P5Available && native.Any(a => a.Targetable && !a.Dead &&
            a.Oid is XaiverDsrRaidPreview.Thordan or XaiverDsrRaidPreview.NidhoggP6 or XaiverDsrRaidPreview.Hraesvelgr))
            closed = true;
        var ready = !closed && rescue.Stage == XaiverDsrRescueStage.P5Available;
        executionBoss.Observe(elapsed, ready ? 5u : 0u, XaiverDsrRaidPreview.ThordanP5,
            ready ? rescue.ThordanInstance : 0ul,
            native.Select(a => new XaiverRaidBossView(a.Id, a.Oid, a.Targetable, a.Dead)));
    }

    public XaiverRaidBossCast? Bind(XaiverDsrActor actor, uint phase)
        => actor.NativeSnapshot && actor.Cast == 27526
            ? executionBoss.Bind(phase, actor.Id, actor.Oid, actor.Cast, actor.CastOnset)
            : null;
}
