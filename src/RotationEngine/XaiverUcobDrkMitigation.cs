namespace XaiverRotation.Engine;

/// <summary>Separates the actual boss event from a proposed player action. A nominal
/// timestamp is deliberately not part of the contract.</summary>
public enum XaiverRaidMitigationRecipient { Self, Party, SharedTank, CoTank }
public enum XaiverRaidMitigationDecision { Waiting, Ready, WrongRecipient, UnknownRecipient, Stale,
    WrongBossOrPhase, InvalidCast, AlreadyCovered, Unavailable, UnverifiedOrdinal, SoloUnconfirmed, SharedUnconfirmed, CoTankUnconfirmed }
public readonly record struct XaiverRaidMitigationAssignment(int Phase, uint Cast, int Ordinal,
    uint Action, XaiverRaidMitigationRecipient Recipient, bool TeamPlan = false);
public readonly record struct XaiverRaidMitigationTicket(XaiverRaidMitigationAssignment Assignment,
    ulong Boss, uint BossOid, ulong Recipient, long StartedAt, long EndsAt);
public readonly record struct XaiverRaidPartyPosition(ulong Actor, uint Job, bool Alive, double Distance);
public readonly record struct XaiverRaidMitigationSample(ulong Boss, uint BossOid, int Phase, uint Cast,
    ulong Recipient, long StartedAt, long EndsAt, bool AliveAndTargetable);

/// <summary>Level 70 DRK, UCoB only. Pure policy for the proposed observed-event
/// timeline. The native executor must still verify the current cast, level,
/// resource/cooldown/animation and enabled options before issuing a skill.</summary>
public static class XaiverUcobDrkMitigation
{
    public const uint Job = 32, Territory = 733, Level = 70;
    public const uint Tbn = 7393, Rampart = 7531, DarkMind = 3634, ShadowWall = 3636, LivingDead = 3638,
        Reprisal = 7535, DarkMissionary = 16471;
    private const long Tolerance = 150;
    public static bool Scope(uint job, uint territory, uint level) => job == Job && territory == Territory && level == Level;
    public static bool IsSelfBuster(int phase, uint cast) => (phase, cast) is (1 or 4, 9897) or (2 or 4, 9910) or (3, 9941) or (5, 9962);
    public static bool IsGoldenSolo(XaiverRaidMitigationAssignment a) =>
        a is { Phase: 5, Cast: 9962, Action: LivingDead, Recipient: XaiverRaidMitigationRecipient.Self } &&
        (a.TeamPlan ? a.Ordinal == 4 : a.Ordinal is 2 or 3);
    public static bool IsGoldenShared(XaiverRaidMitigationAssignment a) =>
        a is { Phase: 5, Cast: 9962, Recipient: XaiverRaidMitigationRecipient.SharedTank or XaiverRaidMitigationRecipient.CoTank } &&
        (a.TeamPlan ? a.Ordinal is 1 or 3 : a.Ordinal is 1 or 4);
    // Only the existing V3 P5 stack assignments may wait for a proven
    // transient Dark Missionary recast. The last 600ms remain unavailable;
    // an additional 100ms allows the existing native retry cadence.
    public static bool IsP5Missionary(XaiverRaidMitigationAssignment a) =>
        (!a.TeamPlan && a is { Phase:5, Cast:9964, Ordinal:1 or 3 or 5, Action:DarkMissionary, Recipient:XaiverRaidMitigationRecipient.Party }) ||
        (a.TeamPlan && a is { Phase:5, Cast:9964, Ordinal:4, Action:DarkMissionary, Recipient:XaiverRaidMitigationRecipient.Party });
    public static bool IsEarlyM2(XaiverRaidMitigationAssignment a) => a is { TeamPlan:true, Phase:5, Cast:9964, Ordinal:2, Action:DarkMissionary, Recipient:XaiverRaidMitigationRecipient.Party };
    public const long EarlyM2Open = 8800, EarlyM2End = 12100;
    // Max observed prior-Akh2 start to M2 impact was 21.5s. Add
    // 0.5s protection margin; the clock only qualifies existing coverage,
    // never fabricates a new cast or extends the precast lease.
    public static double EarlyM2CoverageSeconds(long sinceAkh2) => Math.Max(0,22000-sinceAkh2)/1000d;
    public static bool TeamReprisalInRange(float distance) => float.IsFinite(distance)&&distance>=0&&distance<=5f;
    public static bool TeamReprisalMayWait(float distance,float remaining,bool covered,XaiverRaidMitigationDecision decision) =>
        float.IsFinite(distance)&&distance>5f&&float.IsFinite(remaining)&&remaining>=.7f&&!covered&&decision==XaiverRaidMitigationDecision.Unavailable;
    public static bool ExactTeamCoverage(uint action, IEnumerable<uint> statuses) => action switch
    { Tbn => statuses.Contains(1178u), Rampart => statuses.Contains(1191u), DarkMind => statuses.Contains(746u), ShadowWall => statuses.Contains(747u), DarkMissionary => statuses.Contains(1894u), LivingDead => statuses.Any(s=>s is 810 or 811 or 3255), _ => false };
    public static bool MayWaitP5MissionaryCooldown(XaiverRaidMitigationAssignment a, bool recastActive,
        float total,float elapsed,float castRemaining) =>
        IsP5Missionary(a) && recastActive && float.IsFinite(total) && float.IsFinite(elapsed) &&
        float.IsFinite(castRemaining) && Math.Abs(total-90f)<=.15f && elapsed>=0 && elapsed<total &&
        castRemaining>=.7f && castRemaining<=5f && total-elapsed <= castRemaining-.7f;
    // Confirmed P4 dual-boss groups only. Keep the prior V4's TBN-only runtime semantics
    // unless its actual assignment set includes an explicit companion large mitigation.
    public static bool IsTeamP4Pair(XaiverRaidMitigationAssignment a) =>
        a is { TeamPlan:true, Phase:4, Cast:9897 or 9910, Ordinal:1 or 2, Recipient:XaiverRaidMitigationRecipient.Self };
    public static uint TeamP4BigAction(int ordinal) => ordinal switch { 1=>Rampart, 2=>ShadowWall, _=>0 };
    public static bool IsTeamP4Big(XaiverRaidMitigationAssignment a) => IsTeamP4Pair(a)&&a.Action==TeamP4BigAction(a.Ordinal);
    public static bool AllowsSeparateLayers(XaiverRaidMitigationAssignment a) => a.TeamPlan && (a.Phase==5 ||
        IsTeamP4Pair(a) && (a.Action==Tbn || IsTeamP4Big(a)));
    public static bool HasP4LayeredRound(IEnumerable<XaiverRaidMitigationAssignment> rows, XaiverRaidMitigationAssignment a) =>
        IsTeamP4Pair(a) && rows.Any(b=>IsTeamP4Big(b)&&b.Ordinal==a.Ordinal&&rows.Any(t=>IsTeamP4Pair(t)&&
            t.Ordinal==b.Ordinal&&t.Cast==b.Cast&&t.Action==Tbn));
    public static bool P4LayerCovered(uint action,IEnumerable<uint> statuses) => action==Tbn ?
        statuses.Any(s=>s is 1178 or 810 or 811 or 3255) : action is Rampart or ShadowWall &&
        statuses.Any(s=>s is 1191 or 747 or 810 or 811 or 3255);
    public static bool IsPersonal(XaiverRaidMitigationAssignment a) =>
        a.Recipient is XaiverRaidMitigationRecipient.Self or XaiverRaidMitigationRecipient.SharedTank;
    public static bool HasKnownTarget(ulong actor) => actor is not (0 or 0xE0000000);
    private static bool CompleteParty(ulong self, bool alliance, IReadOnlyList<XaiverRaidPartyPosition> party) =>
        HasKnownTarget(self) && !alliance && party.Count == 8 &&
        party.Select(p => p.Actor).Distinct().Count() == 8 &&
        party.All(p => HasKnownTarget(p.Actor) && p.Job != 0 && p.Alive &&
            double.IsFinite(p.Distance) && p.Distance >= 0) &&
        party.Count(p => XaiverTankDefensePolicy.Supported(p.Job)) == 2 &&
        party.Count(p => p.Actor == self && p.Job == Job) == 1;
    // Positions are sampled around the ACTUAL native cast target, not ourselves
    // or the selected enemy. Verified BMR .3900 P5AhkMorn is a 4y shared
    // tankbuster. Keep a conservative 0.5y inside/outside margin and fail closed
    // if there are less/more than two tanks, another player near, or identity is unknown.
    public static bool SharedVerified(ulong self, ulong recipient, bool alliance,
        IReadOnlyList<XaiverRaidPartyPosition> party) =>
        CompleteParty(self, alliance, party) && HasKnownTarget(recipient) &&
        party.Count(p => p.Actor == recipient && XaiverTankDefensePolicy.Supported(p.Job) && p.Distance <= .05) == 1 &&
        party.Where(p => XaiverTankDefensePolicy.Supported(p.Job)).All(p => p.Distance <= 3.5) &&
        party.Where(p => !XaiverTankDefensePolicy.Supported(p.Job)).All(p => p.Distance > 4.5);
    // A configured CoTank TBN can only select the other living tank actually
    // named by the native cast; the native executor further checks range/LoS,
    // current party identity, adjusted action, available MP and native readiness.
    public static bool CoTankVerified(ulong self, ulong recipient, bool alliance,
        IReadOnlyList<XaiverRaidPartyPosition> party) =>
        CompleteParty(self, alliance, party) && HasKnownTarget(recipient) && recipient != self &&
        party.Count(p => p.Actor == recipient && XaiverTankDefensePolicy.Supported(p.Job) && p.Distance <= .05) == 1 &&
        party.Any(p => p.Actor == self && p.Distance <= 29.5);
    public static bool SoloVerified(ulong self, bool alliance, IReadOnlyList<XaiverRaidPartyPosition> party)
    {
        // UCoB P5 Akh Morn is a 4y circle around the actual cast recipient.
        // This is a conservative present-position check, not prediction of
        // future movement. Require the full alive 8-player, two-tank party
        // and a small safety margin; never select a target or move anyone.
        if (self == 0 || self == 0xE0000000 || alliance || party.Count != 8 ||
            party.Select(p => p.Actor).Distinct().Count() != 8 ||
            party.Any(p => p.Actor is 0 or 0xE0000000 || p.Job == 0 || !p.Alive ||
                !double.IsFinite(p.Distance) || p.Distance < 0) ||
            party.Count(p => XaiverTankDefensePolicy.Supported(p.Job)) != 2 ||
            party.Count(p => p.Actor == self && p.Job == Job && p.Distance <= .05) != 1)
            return false;
        return party.All(p => p.Actor == self || p.Distance > 4.5);
    }
    public static bool IsRaidHit(int phase, uint cast) => (phase, cast) is (3, 9942) or (5, 9964);
    public static uint BossOid(int phase, uint cast) => (phase, cast) switch
    {
        (1 or 4, 9897) => XaiverUcobRaidPreview.Twintania,
        (2 or 4, 9910) => XaiverUcobRaidPreview.Nael,
        (3, 9941 or 9942) or (5, 9962 or 9964) => XaiverUcobRaidPreview.Bahamut,
        _ => 0
    };

    public static bool Allowed(XaiverRaidMitigationAssignment a) =>
        a.Ordinal is >= 1 and <= 12 && !(a.TeamPlan && a.Phase != 5 && a.Action == LivingDead) && (a.TeamPlan && a.Phase==5 ?
            (a.Cast==9964 && a.Recipient==XaiverRaidMitigationRecipient.Party && (a.Ordinal is 1 or 3 or 5 ? a.Action==Reprisal : a.Ordinal is 2 or 4 && a.Action==DarkMissionary)) ||
            IsGoldenSolo(a) || IsGoldenShared(a) && (a.Recipient==XaiverRaidMitigationRecipient.CoTank ? a.Action==Tbn : a.Action is Tbn or Rampart or DarkMind || a.Ordinal==3 && a.Action==ShadowWall)
            : (a.Recipient switch
        {
            XaiverRaidMitigationRecipient.Self => IsSelfBuster(a.Phase, a.Cast) &&
                (a.Phase == 5 ? IsGoldenSolo(a) :
                    a.Action is Tbn or Rampart or ShadowWall ||
                    a is { Phase: 4, Cast: 9910, Ordinal: 2, Action: LivingDead }),
            XaiverRaidMitigationRecipient.Party => IsRaidHit(a.Phase, a.Cast) && a.Action is Reprisal or DarkMissionary,
            XaiverRaidMitigationRecipient.SharedTank => IsGoldenShared(a) &&
                a.Action is Tbn or Rampart or ShadowWall,
            XaiverRaidMitigationRecipient.CoTank => a.Action == Tbn && IsSelfBuster(a.Phase, a.Cast) &&
                (a.Phase != 5 || IsGoldenShared(a)),
            _ => false
        }));

    public static string Describe(XaiverRaidMitigationAssignment a)
    {
        var boss = BossOid(a.Phase, a.Cast) switch
        { XaiverUcobRaidPreview.Twintania => "雙塔尼亞", XaiverUcobRaidPreview.Nael => "奈爾", _ => "巴哈姆特" };
        var cast = a.Cast switch
        { 9897 => "死刑", 9910 => "凶鳥尖喙", 9941 => "夷為平地", 9942 => "十億火光", 9962 => "死亡輪迴", 9964 => "Morn Afah", _ => "未知" };
        var action = a.Action switch
        { Tbn => "至黑之夜", Rampart => "鐵壁", DarkMind => "暗黑心念", ShadowWall => "暗影牆", LivingDead => "行屍走肉",
          Reprisal => "雪仇", DarkMissionary => "暗黑布道", _ => "未知" };
        return $"P{a.Phase}｜{boss}・{cast}（{a.Cast}）第 {a.Ordinal} 次｜{XaiverObservedEventDraft.RecipientName(a.Recipient)} → {action}";
    }

    public static long ExpectedLength(int phase, uint cast) => IsSelfBuster(phase, cast) ? 4000 :
        IsRaidHit(phase, cast) ? 6000 : 0;

    public static bool Within(long value, long expected) => expected >= 0 && value >= 0 &&
        Math.Abs(value - expected) <= Tolerance;

    public static XaiverRaidMitigationDecision Check(XaiverRaidMitigationTicket ticket,
        XaiverRaidMitigationSample sample, ulong self, long now, uint job, uint territory, uint level,
        bool confirmedBoss, bool verifiedOrdinal, bool alreadyCovered, bool actionAvailable, uint mp,
        bool soloConfirmed = false, bool sharedConfirmed = false, bool coTankConfirmed = false, bool layeredP4 = false)
    {
        var a = ticket.Assignment;
        if (!Scope(job, territory, level) || !Allowed(a) || self == 0 || self == 0xE0000000)
            return XaiverRaidMitigationDecision.InvalidCast;
        if (!verifiedOrdinal) return XaiverRaidMitigationDecision.UnverifiedOrdinal;
        if (!confirmedBoss || !sample.AliveAndTargetable || ticket.Boss == 0 ||
            sample.Phase != a.Phase || sample.Boss != ticket.Boss || sample.BossOid != ticket.BossOid ||
            ticket.BossOid != BossOid(a.Phase, a.Cast) || sample.Cast != a.Cast)
            return XaiverRaidMitigationDecision.WrongBossOrPhase;
        if (!Within(sample.StartedAt, ticket.StartedAt) || !Within(sample.EndsAt, ticket.EndsAt) ||
            !Within(sample.EndsAt - sample.StartedAt, ExpectedLength(a.Phase, a.Cast)) ||
            !Within(ticket.EndsAt - ticket.StartedAt, ExpectedLength(a.Phase, a.Cast)) ||
            now < sample.StartedAt || Math.Min(sample.EndsAt, ticket.EndsAt) - now < 600)
            return XaiverRaidMitigationDecision.Stale;
        if (a.Recipient != XaiverRaidMitigationRecipient.Party)
        {
            if (!HasKnownTarget(sample.Recipient) || !HasKnownTarget(ticket.Recipient))
                return XaiverRaidMitigationDecision.UnknownRecipient;
            if (sample.Recipient != ticket.Recipient ||
                a.Recipient == XaiverRaidMitigationRecipient.Self && sample.Recipient != self ||
                a.Recipient == XaiverRaidMitigationRecipient.CoTank && sample.Recipient == self)
                return XaiverRaidMitigationDecision.WrongRecipient;
        }
        // For a verified room-wide cast/spread stack the boss's selected
        // character is not the set of impacted party members. The host must
        // separately validate party range and coverage.
        if (alreadyCovered) return XaiverRaidMitigationDecision.AlreadyCovered;
        long lead = a.TeamPlan && a.Phase==5 && a.Cast==9964 && a.Action==Reprisal ? 2800 :
            a.TeamPlan && a.Phase==5 && a.Cast==9964 && a.Ordinal==4 ? 1600 :
            a.TeamPlan && IsGoldenShared(a) || layeredP4 && IsTeamP4Big(a) ? 3990 : a.Recipient == XaiverRaidMitigationRecipient.Party ? 5000 : 3200;
        if (Math.Max(sample.EndsAt, ticket.EndsAt) - now > lead)
            return XaiverRaidMitigationDecision.Waiting;
        if (a.Recipient == XaiverRaidMitigationRecipient.CoTank && !coTankConfirmed)
            return XaiverRaidMitigationDecision.CoTankUnconfirmed;
        if (!actionAvailable || a.Action == Tbn && mp < 3000)
            return XaiverRaidMitigationDecision.Unavailable;
        if (IsGoldenSolo(a) && !soloConfirmed)
            return XaiverRaidMitigationDecision.SoloUnconfirmed;
        if (IsGoldenShared(a) && !sharedConfirmed)
            return XaiverRaidMitigationDecision.SharedUnconfirmed;
        return XaiverRaidMitigationDecision.Ready;
    }

    public static string Explain(XaiverRaidMitigationDecision decision) => decision switch
    {
        XaiverRaidMitigationDecision.Waiting => "尚未進入讀條減傷窗口",
        XaiverRaidMitigationDecision.Ready => "已確認王技能、受擊類型與施放條件",
        XaiverRaidMitigationDecision.WrongRecipient => "這次死刑指向其他玩家",
        XaiverRaidMitigationDecision.UnknownRecipient => "受擊對象尚未確認",
        XaiverRaidMitigationDecision.Stale => "讀條已中斷、變更或過期",
        XaiverRaidMitigationDecision.WrongBossOrPhase => "王或階段不符",
        XaiverRaidMitigationDecision.InvalidCast => "職業、同步等級或技能不符",
        XaiverRaidMitigationDecision.AlreadyCovered => "已存在足夠減傷",
        XaiverRaidMitigationDecision.Unavailable => "冷卻、資源或原生施放條件未就緒",
        XaiverRaidMitigationDecision.UnverifiedOrdinal => "本輪讀條未完整觀察，不補放",
        XaiverRaidMitigationDecision.SoloUnconfirmed => "死亡輪迴單吃分工尚未確認：等待八人站位與另一坦離開範圍",
        XaiverRaidMitigationDecision.SharedUnconfirmed => "共享死亡輪迴未確認：等待實際受擊對象、雙坦在近處及其他六人不在範圍",
        XaiverRaidMitigationDecision.CoTankUnconfirmed => "盟友黑夜：尚未確認實際讀條指向另一坦、合法距離或隊伍身份",
        _ => "尚未確認"
    };
}

/// <summary>Per-pull occurrence tracker. Gaps, duplicate actor identities, an interrupted
/// cast or a late discovery make the current phase's ordinal untrustworthy.
/// A previously observed cast never silently obtains a new recipient.</summary>
public sealed class XaiverUcobMitigationOccurrences
{
    private const long Tolerance = 150;
    private sealed record Occurrence(ulong Boss, uint Oid, uint Cast, ulong Recipient, long Start, long End, int Ordinal);
    private readonly Dictionary<uint, Occurrence> last = new();
    private readonly HashSet<(uint Cast, int Ordinal)> retired = new();
    private readonly HashSet<(uint Cast, int Ordinal, uint Action)> offered = new();
    private bool p5IdleNative, earlyM2Interrupted;
    private int phase;
    private long sampledAt = -1;
    public bool Verified { get; private set; }
    // Independent, stricter chart provenance. V1 tickets never depend
    // on this flag; the V4 precursor-only lease requires native action casts.
    private bool chartActionEvidence;
    internal bool ChartVerified => Verified && chartActionEvidence;
    public void Reset() { last.Clear(); retired.Clear(); offered.Clear(); phase = 0; sampledAt = -1; Verified = false; chartActionEvidence = false; p5IdleNative=false; earlyM2Interrupted=false; }

    // The phase and actor binding come from the existing native raid observer;
    // they are not derived from planned times in the imported JSON.
    public void Observe(int currentPhase, long now, IReadOnlyList<XaiverUcobActor> actors,
        Func<uint, ulong, uint, bool> bound, bool cutscene = false, bool observeGoldenSolo = false, bool verifiedP3Downtime = false)
    {
        p5IdleNative=false;
        if (currentPhase <= 0 || now < 0 || now < sampledAt) { Verified = false; return; }
        if (currentPhase != phase)
        {
            Verified = currentPhase == phase + 1 && (phase == 0 || sampledAt >= 0 && now - sampledAt <= 500);
            // Golden starts with the first Morn Afah. If we only witness a later
            // Golden-specific cast, its Morn ordinal cannot be reconstructed.
            if (currentPhase == 5 && !actors.Any(a => a.Oid == XaiverUcobRaidPreview.Bahamut &&
                a.Cast == 9964 && a.CastOnset >= 0 && now - a.CastOnset is >= 0 and <= 900))
                Verified = false;
            phase = currentPhase;
            chartActionEvidence = true;
            last.Clear(); retired.Clear(); offered.Clear(); earlyM2Interrupted=false;
        }
        else if (sampledAt < 0 || now - sampledAt > 500) Verified = false;
        sampledAt = now;
        if (cutscene) { Verified = false; return; }

        var expected = phase switch
        {
            1 => new[] { XaiverUcobRaidPreview.Twintania },
            2 => new[] { XaiverUcobRaidPreview.Nael },
            3 or 5 => new[] { XaiverUcobRaidPreview.Bahamut },
            4 => new[] { XaiverUcobRaidPreview.Twintania, XaiverUcobRaidPreview.Nael },
            _ => []
        };
        foreach (uint oid in expected)
        {
            var matching = actors.Where(a => a.Oid == oid && a.Instance != 0).Take(2).ToArray();
            if (matching.Length != 1 || matching[0].Dead ||
                !matching[0].Targetable && !(phase == 3 && verifiedP3Downtime &&
                    matching[0].Cast == 0 && bound(oid, matching[0].Instance, 9941)))
                Verified = false;
        }
        foreach (var previous in last.Values)
            if (now < previous.End - Tolerance &&
                !actors.Any(a => a.Instance == previous.Boss && a.Cast == previous.Cast &&
                    XaiverUcobDrkMitigation.Within(a.CastOnset, previous.Start)))
                Verified = false; // Aborted or replaced: cannot prove prior ordinal completed.
        if (phase==5 && ChartVerified && last.TryGetValue(9962,out var priorAkh) && priorAkh.Ordinal==2 &&
            last.TryGetValue(9964,out var priorMorn) && priorMorn.Ordinal==1 && priorMorn.Boss==priorAkh.Boss &&
            now>=priorAkh.End && !retired.Contains((9962u,2)))
        {
            var matched = actors.Where(a=>a.Oid==priorAkh.Oid&&a.Instance!=0).Take(2).ToArray();
            // Any intervening readbar after the independently observed Akh2
            // permanently retires this precast opportunity. No nominal fallback.
            if (matched.Length!=1 || matched[0].Instance!=priorAkh.Boss || matched[0].SuppressHint ||
                !matched[0].Targetable || matched[0].Dead || !bound(priorAkh.Oid,priorAkh.Boss,9962) ||
                (matched[0].Cast!=0 && matched[0].Cast!=9962))
                earlyM2Interrupted=true;
            p5IdleNative=!earlyM2Interrupted&&matched.Length==1&&matched[0].Cast==0;
        }
        foreach (var actor in actors)
        {
            uint cast = actor.Cast;
            if (phase==5 && cast==9962 && actor.SuppressHint) earlyM2Interrupted=true;
            // Older P4/group-only observed profiles don't depend on the
            // additional P5 shared-buster observations. Do not retire their
            // Morn Afah assignments for an unobserved Akh Morn.
            if (cast == 9962 && !observeGoldenSolo) continue;
            if (XaiverUcobDrkMitigation.BossOid(phase, cast) != actor.Oid ||
                !bound(actor.Oid, actor.Instance, cast)) continue;
            if (!actor.NativeActionCast) chartActionEvidence = false;
            if (last.TryGetValue(cast, out var previous) &&
                XaiverUcobDrkMitigation.Within(actor.CastOnset, previous.Start) && actor.Instance == previous.Boss)
            {
                if (actor.NativeCastTarget != previous.Recipient) retired.Add((cast, previous.Ordinal));
                continue;
            }
            if (!actor.Targetable || actor.Dead || actor.CastOnset < 0 || now - actor.CastOnset is < 0 or > 900 ||
                !XaiverUcobDrkMitigation.Within(actor.NativeCastLength, XaiverUcobDrkMitigation.ExpectedLength(phase, cast)) ||
                (previous is not null && (actor.Instance != previous.Boss || actor.CastOnset < previous.End - Tolerance)))
            { Verified = false; continue; }
            last[cast] = new(actor.Instance, actor.Oid, cast, actor.NativeCastTarget, actor.CastOnset,
                actor.CastOnset + actor.NativeCastLength, (previous?.Ordinal ?? 0) + 1);
        }
    }

    // Read-only projection of native evidence. No assignment, queue, or reservation.
    internal XaiverUcobGigaflareEvidence? Gigaflare(long now, IReadOnlyList<XaiverUcobActor> actors)
    {
        if (!Verified || phase != 3 || sampledAt != now ||
            !last.TryGetValue(9942, out var seen) || seen.Ordinal is < 1 or > 4 ||
            retired.Contains((9942u, seen.Ordinal)) || now < seen.Start || now >= seen.End)
            return null;
        var matching = actors.Where(a => a.Oid == seen.Oid && a.Instance != 0).Take(2).ToArray();
        if (matching.Length != 1) return null;
        var a = matching[0];
        if (a.Instance != seen.Boss || !a.Targetable || a.Dead || a.SuppressHint ||
            a.Cast != 9942 || !XaiverUcobDrkMitigation.Within(a.CastOnset, seen.Start) ||
            !XaiverUcobDrkMitigation.Within(a.NativeCastLength, 6000) ||
            a.NativeCastTarget != seen.Recipient ||
            a.NativeCastTarget != 0 && a.NativeCastTarget != 0xE000_0000 && a.NativeCastTarget != a.Instance)
            return null;
        return new(seen.Boss, seen.Oid, seen.Ordinal, seen.Start, seen.End);
    }

    // Read-only chart projection. The existing verifier owns continuity, actor
    // binding, lengths and retired recipient state; the display cannot grant a ticket.
    internal IReadOnlyList<XaiverUcobChartCalibration.Readbar> ChartReads(long now,IReadOnlyList<XaiverUcobActor> actors)
    {
        if (!ChartVerified || sampledAt != now) return [];
        return last.Values.Where(r => now >= r.Start && now < r.End &&
            !retired.Contains((r.Cast,r.Ordinal)) &&
            actors.Count(a=>a.Oid==r.Oid&&a.Instance!=0)==1 &&
            actors.Any(a=>a.NativeActionCast&&a.Instance==r.Boss&&a.Oid==r.Oid&&a.Targetable&&!a.Dead&&a.Cast==r.Cast&&
                XaiverUcobDrkMitigation.Within(a.CastOnset,r.Start)&&a.NativeCastTarget==r.Recipient&&
                XaiverUcobDrkMitigation.Within(a.NativeCastLength,r.End-r.Start)))
            .Select(r => new XaiverUcobChartCalibration.Readbar(phase,r.Cast,r.Ordinal,r.Boss,r.Oid,r.Recipient,r.Start,r.End)).ToArray();
    }

    public bool IsEarlyCurrent(XaiverRaidMitigationTicket ticket,long now) => Verified && p5IdleNative && phase==5 && now>=sampledAt && now-sampledAt<=250 &&
        XaiverUcobDrkMitigation.IsEarlyM2(ticket.Assignment) && last.TryGetValue(9962,out var akh) && akh.Ordinal==2 && akh.Boss==ticket.Boss &&
        last.TryGetValue(9964,out var morn) && morn.Ordinal==1 && akh.Start==ticket.StartedAt &&
        ticket.EndsAt==akh.Start+XaiverUcobDrkMitigation.EarlyM2End && now-akh.Start>=XaiverUcobDrkMitigation.EarlyM2Open && ticket.EndsAt-now>=600;
    public bool IsCurrent(XaiverRaidMitigationTicket ticket, long now) => XaiverUcobDrkMitigation.IsEarlyM2(ticket.Assignment) ? IsEarlyCurrent(ticket,now) : Verified && now >= sampledAt &&
        now - sampledAt <= 500 && ticket.Assignment.Phase == phase &&
        last.TryGetValue(ticket.Assignment.Cast, out var seen) && seen.Ordinal == ticket.Assignment.Ordinal &&
        seen.Boss == ticket.Boss && seen.Start == ticket.StartedAt &&
        !retired.Contains((ticket.Assignment.Cast, ticket.Assignment.Ordinal));

    public XaiverRaidMitigationDecision? FreshDecision(XaiverRaidMitigationAssignment assignment, ulong self, long now)
    {
        if (XaiverUcobDrkMitigation.IsEarlyM2(assignment)) return null;
        if (assignment.Phase != phase || !last.TryGetValue(assignment.Cast, out var seen) ||
            seen.Ordinal != assignment.Ordinal || now - seen.Start is < 0 or > 900)
            return null;
        if (!Verified) return XaiverRaidMitigationDecision.UnverifiedOrdinal;
        if (retired.Contains((assignment.Cast, assignment.Ordinal))) return XaiverRaidMitigationDecision.Stale;
        if (assignment.Recipient != XaiverRaidMitigationRecipient.Party)
        {
            if (!XaiverUcobDrkMitigation.HasKnownTarget(seen.Recipient)) return XaiverRaidMitigationDecision.UnknownRecipient;
            if (assignment.Recipient == XaiverRaidMitigationRecipient.Self && seen.Recipient != self ||
                assignment.Recipient == XaiverRaidMitigationRecipient.CoTank && seen.Recipient == self)
                return XaiverRaidMitigationDecision.WrongRecipient;
        }
        return XaiverRaidMitigationDecision.Ready;
    }

    public XaiverRaidMitigationTicket? Ticket(XaiverRaidMitigationAssignment assignment, ulong self, long now)
    {
        if (XaiverUcobDrkMitigation.IsEarlyM2(assignment))
        {
            if (!last.TryGetValue(9962,out var akh)||!XaiverUcobDrkMitigation.HasKnownTarget(self)) return null;
            var early = new XaiverRaidMitigationTicket(assignment,akh.Boss,akh.Oid,0,akh.Start,akh.Start+XaiverUcobDrkMitigation.EarlyM2End);
            return IsEarlyCurrent(early,now)&&offered.Add((assignment.Cast,assignment.Ordinal,assignment.Action))?early:null;
        }
        if (!Verified || assignment.Phase != phase || !XaiverUcobDrkMitigation.Allowed(assignment) ||
            !last.TryGetValue(assignment.Cast, out var seen) || seen.Ordinal != assignment.Ordinal ||
            now - seen.Start is < 0 or > 900 ||
            !XaiverUcobDrkMitigation.HasKnownTarget(self) ||
            (assignment.Recipient != XaiverRaidMitigationRecipient.Party &&
             !XaiverUcobDrkMitigation.HasKnownTarget(seen.Recipient)) ||
            (assignment.Recipient == XaiverRaidMitigationRecipient.Self && seen.Recipient != self) ||
            (assignment.Recipient == XaiverRaidMitigationRecipient.CoTank && seen.Recipient == self) ||
            retired.Contains((assignment.Cast, assignment.Ordinal)) ||
            !offered.Add((assignment.Cast, assignment.Ordinal, XaiverUcobDrkMitigation.AllowsSeparateLayers(assignment) ? assignment.Action : 0)))
            return null;
        return new(assignment, seen.Boss, seen.Oid, seen.Recipient, seen.Start, seen.End);
    }
}
