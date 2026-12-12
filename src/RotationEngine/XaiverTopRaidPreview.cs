namespace XaiverRotation.Engine;

public enum XaiverTopEventKind { Targetability, CastStarted, Effect, PlayerDown, PlayerUp }
public enum XaiverTopStage { Waiting, HelloWorldPhase, ThreeTrios, WaitingForAlpha, TransitionFailed, Alpha }
public readonly record struct XaiverTopEvent(ulong Pull, ulong Sequence, XaiverTopEventKind Kind,
    ulong Actor = 0, uint Oid = 0, uint Aid = 0, bool Targetable = false, bool SuppressHint = false);
public readonly record struct XaiverTopSignal(string Label, uint Action = 0, XaiverRaidBossCast? ExecutableBossCast = null);

/// <summary>Bounded event-only TOP preview. The adapter supplies true in-game actor identities, cast/effect
/// events and a new monotonically increasing pull generation on each confirmed encounter restart.
/// Timestamps, FF Logs phase markers and selected-target loss are not inputs.</summary>
public sealed class XaiverTopRaidPreview
{
    public const uint Territory = 1122;
    public const string Kind = "top-live-v1";
    public const uint OmegaP3 = 0x3D65, OmegaP5 = 0x3D68, AlphaOmega = 0x3D6D, Helper = 0x233C;
    public const uint HelloWorld = 31573, TowerRed = 31583, TowerBlue = 31584, RotRed = 31578,
        RotBlue = 31579, CriticalError = 31588, Delta = 31624, Sigma = 32788, Omega = 32789,
        BlindFaith = 31623, BlindFaithPass = 32626, BlindFaithFail = 32627, CosmoMemory = 31649;
    private static ReadOnlySpan<uint> TrioActions => [Delta, Sigma, Omega];
    private ulong generation, lastSequence, p3, p5, alpha;
    private bool armed, playerDown, helloStarted, helloClosed, blindFaithSeen, trioAwaitingReturn;
    private readonly Dictionary<ulong, bool> alphaTargetability = new();
    private bool p5Targetable, trioWentUntargetable;
    private int triosStarted;
    private readonly HashSet<uint> helloSignals = [];
    public XaiverTopStage Stage { get; private set; }
    public bool HelloWorldActive => helloStarted && !helloClosed;
    public bool P5Targetable => Stage == XaiverTopStage.ThreeTrios && p5Targetable;
    public int TriosStarted => triosStarted;
    public ulong AlphaInstance => alpha;
    public ulong P3Instance => p3;

    public bool BeginPull(uint territory, ulong pull)
    {
        if (territory != Territory || pull == 0 || pull <= generation) return false;
        Stop();
        generation = pull;
        armed = true;
        return true;
    }

    public void Stop()
    {
        armed = playerDown = helloStarted = helloClosed = blindFaithSeen = false;
        trioAwaitingReturn = false;
        alphaTargetability.Clear();
        p5Targetable = trioWentUntargetable = false;
        triosStarted = 0;
        lastSequence = p3 = p5 = alpha = 0;
        helloSignals.Clear();
        Stage = XaiverTopStage.Waiting;
    }

    public XaiverTopSignal? Observe(XaiverTopEvent e)
    {
        if (!armed || e.Pull != generation || e.Sequence == 0 || e.Sequence <= lastSequence) return null;
        lastSequence = e.Sequence;

        if (e.Kind is XaiverTopEventKind.PlayerDown or XaiverTopEventKind.PlayerUp)
        {
            playerDown = e.Kind == XaiverTopEventKind.PlayerDown;
            return null;
        }
        if (e.Actor == 0) return null;

        if (e.Kind == XaiverTopEventKind.Targetability)
        {
            if (Stage == XaiverTopStage.Waiting && e.Oid == OmegaP3 && e.Targetable)
            {
                p3 = e.Actor;
                Stage = XaiverTopStage.HelloWorldPhase;
            }
            else if (Stage == XaiverTopStage.HelloWorldPhase && e.Oid == OmegaP5 && e.Targetable)
            {
                p5 = e.Actor;
                p5Targetable = true;
                helloClosed = true;
                Stage = XaiverTopStage.ThreeTrios;
            }
            else if (Stage == XaiverTopStage.ThreeTrios && e.Oid == OmegaP5 && e.Actor == p5)
            {
                var returned = e.Targetable && !p5Targetable && trioWentUntargetable;
                p5Targetable = e.Targetable;
                if (trioAwaitingReturn && !e.Targetable) trioWentUntargetable = true;
                if (returned)
                {
                    trioWentUntargetable = trioAwaitingReturn = false;
                    return Hint(e, "金歐米茄重新可選取");
                }
            }
            else if (e.Oid == AlphaOmega && Stage is not (XaiverTopStage.TransitionFailed or XaiverTopStage.Alpha))
            {
                // A repeated early selectable sample is not a fresh post-pass transition.
                var wasTargetable = alphaTargetability.TryGetValue(e.Actor, out var observed) && observed;
                if (!alphaTargetability.ContainsKey(e.Actor) && alphaTargetability.Count == 8) return null;
                alphaTargetability[e.Actor] = e.Targetable;
                if (e.Targetable && !wasTargetable && Stage == XaiverTopStage.WaitingForAlpha)
                {
                    alpha = e.Actor;
                    Stage = XaiverTopStage.Alpha;
                    return Hint(e, "P6 阿爾法歐米茄可打");
                }
            }
            return null;
        }

        if (Stage == XaiverTopStage.HelloWorldPhase)
        {
            if (e.Oid == OmegaP3 && e.Actor == p3)
            {
                if (e.Kind == XaiverTopEventKind.CastStarted && e.Aid == HelloWorld && !helloStarted)
                {
                    helloStarted = true;
                    return Hint(e, "Hello, World", e.Aid);
                }
                if (HelloWorldActive && e.Aid == CriticalError)
                {
                    if (e.Kind == XaiverTopEventKind.Effect) helloClosed = true;
                    else if (e.Kind == XaiverTopEventKind.CastStarted && helloSignals.Add(e.Aid))
                        return Hint(e, "嚴重錯誤", e.Aid);
                }
            }
            else if (HelloWorldActive && e.Oid == Helper)
            {
                // One representative cue per evidenced action; this is not a tower-wave counter
                // or a per-player status/assignment solver.
                var label = (e.Kind, e.Aid) switch
                {
                    (XaiverTopEventKind.CastStarted, TowerRed) => "潛在錯誤：下溢",
                    (XaiverTopEventKind.CastStarted, TowerBlue) => "潛在錯誤：性能",
                    (XaiverTopEventKind.Effect, RotRed) => "嚴重錯誤：下溢",
                    (XaiverTopEventKind.Effect, RotBlue) => "嚴重錯誤：性能",
                    _ => null
                };
                if (label is not null && helloSignals.Add(e.Aid)) return Hint(e, label, e.Aid);
            }
            return null;
        }

        if (e.Kind != XaiverTopEventKind.CastStarted) return null;
        if (Stage == XaiverTopStage.ThreeTrios && e.Oid == OmegaP5 && e.Actor == p5 && p5Targetable)
        {
            if (triosStarted < TrioActions.Length && e.Aid == TrioActions[triosStarted] && !trioAwaitingReturn)
            {
                // The client may expose multiple consecutive samples of a cast; the next action ID
                // is different, so such samples cannot open a second section.
                triosStarted++;
                trioAwaitingReturn = true;
                return Hint(e, e.Aid switch
                {
                    Delta => "代碼：＊能＊（德爾塔）",
                    Sigma => "代碼：＊能＊（西格瑪）",
                    _ => "代碼：＊能＊（歐米茄）"
                }, e.Aid);
            }
            if (triosStarted == TrioActions.Length && !trioAwaitingReturn && e.Aid == BlindFaith && !blindFaithSeen)
            {
                blindFaithSeen = true;
                return Hint(e, "盲信", e.Aid);
            }
        }
        if (blindFaithSeen && e.Oid == Helper && Stage is (XaiverTopStage.ThreeTrios or XaiverTopStage.WaitingForAlpha))
        {
            if (e.Aid == BlindFaithFail)
            {
                Stage = XaiverTopStage.TransitionFailed;
                return Hint(e, "盲信：轉場失敗", e.Aid);
            }
            if (e.Aid == BlindFaithPass && Stage == XaiverTopStage.ThreeTrios)
            {
                Stage = XaiverTopStage.WaitingForAlpha;
                return Hint(e, "盲信：等待阿爾法歐米茄可選取", e.Aid);
            }
        }
        if (Stage == XaiverTopStage.Alpha && e.Oid == AlphaOmega && e.Actor == alpha &&
            e.Aid == CosmoMemory && helloSignals.Add(e.Aid))
            return Hint(e, "宇宙記憶", e.Aid);

        return null;
    }

    private XaiverTopSignal? Hint(XaiverTopEvent e, string label, uint action = 0) =>
        playerDown || e.SuppressHint ? null : new(label, action);
}
