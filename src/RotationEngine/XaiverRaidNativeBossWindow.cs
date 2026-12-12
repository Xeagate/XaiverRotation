namespace XaiverRotation.Engine;

/// <summary>Positive native evidence supplied to the opt-in executable timeline binding admission.
/// Ticks use the signed elapsed time of the current playback; outer code supplies pull and personal epochs.</summary>
public readonly record struct XaiverRaidAttackableBoss(uint Phase, ulong AttackWindow, ulong Instance, uint BaseId, long SampleAt);

public readonly record struct XaiverRaidBossCast(XaiverRaidAttackableBoss Boss, uint Cast, long CastOnset);
internal readonly record struct XaiverRaidBossView(ulong Instance, uint BaseId, bool Targetable, bool Dead);

/// <summary>Changes the window on every identity/phase change or observation loss, including a temporary gap.
/// Same-native-instance reappearance is a new attack window, never permission to replay a prior ticket.</summary>
internal sealed class XaiverRaidNativeBossWindow
{
    private ulong epoch;
    private long lastSample = -1;
    public XaiverRaidAttackableBoss? Current { get; private set; }

    public void Reset()
    {
        lastSample = -1;
        Current = null;
    }

    public void Observe(long sampleAt, uint phase, uint oid, ulong locked, IEnumerable<XaiverRaidBossView> views)
    {
        if (sampleAt < 0 || sampleAt < lastSample) { Current = null; return; }
        lastSample = sampleAt;
        if (phase == 0 || oid == 0 || locked == 0) { Current = null; return; }
        var matched = false;
        foreach (var view in views)
        {
            if (view.BaseId != oid || view.Instance == 0) continue;
            if (view.Instance != locked && view.Dead) continue;
            if (matched || view.Instance != locked || view.Dead || !view.Targetable)
            {
                Current = null;
                return;
            }
            matched = true;
        }
        if (!matched) { Current = null; return; }
        if (Current is { } old && old.Phase == phase && old.Instance == locked && old.BaseId == oid)
            Current = old with { SampleAt = sampleAt };
        else
            Current = new(phase, ++epoch, locked, oid, sampleAt);
    }

    public XaiverRaidBossCast? Bind(uint supportedPhase, ulong actor, uint oid, uint action, long onset)
        => Current is { } boss && supportedPhase == boss.Phase && actor == boss.Instance && oid == boss.BaseId &&
           action != 0 && onset >= 0 && onset <= boss.SampleAt && boss.SampleAt - onset <= 900
            ? new(boss, action, onset) : null;
}
