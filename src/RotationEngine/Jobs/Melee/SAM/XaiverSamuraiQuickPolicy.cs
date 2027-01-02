namespace XaiverRotation.Engine;

[Flags]
public enum XaiverSamuraiQuickOption
{
    None = 0, No120 = 1, ImmediateRepeat = 2, DelayRepeat = 4, DelayShoha = 8,
    SpendResources = 16, BufferCombo = 32,
    // Reserved for backward-compatible settings; group preference now owns AoE Sen priority.
    AoeQuickIaijutsu = 64,
}

/// <summary>Opt-in priorities applied before native readiness checks; defaults preserve the base solver.</summary>
public static class XaiverSamuraiQuickPolicy
{
    public static bool Has(this XaiverSamuraiQuickOption options, XaiverSamuraiQuickOption flag) => (options & flag) != 0;

    public static XaiverSamuraiQuickOption Toggle(XaiverSamuraiQuickOption options, XaiverSamuraiQuickOption flag)
    {
        var next = options ^ flag;
        if (next.Has(flag) && flag == XaiverSamuraiQuickOption.ImmediateRepeat)
            next &= ~XaiverSamuraiQuickOption.DelayRepeat;
        if (next.Has(flag) && flag == XaiverSamuraiQuickOption.DelayRepeat)
            next &= ~XaiverSamuraiQuickOption.ImmediateRepeat;
        return next;
    }

    // The ordinary queue deliberately excludes transactional Iaijutsu/repeat
    // morphs. A higher-priority legal-next GCD must not become a basic combo
    // merely because the speculative queue cannot send its exact form.
    public static bool ReserveSpecialGcdHandoff(string? next, bool awaitingRepeat, bool queueAdmitted) =>
        awaitingRepeat || !queueAdmitted && next is
            ("Higanbana" or "Midare Setsugekka" or "Tenka Goken" or "Tendo Setsugekka" or "Tendo Goken" or
             "Kaeshi: Setsugekka" or "Kaeshi: Goken" or "Tendo Kaeshi Setsugekka" or "Tendo Kaeshi Goken" or
             "Ogi Namikiri" or "Kaeshi: Namikiri");

    public static bool GainsMeditation(uint row,string? name) => (row,name) is
        (7487,"Midare Setsugekka") or (7488,"Tenka Goken") or (7489,"Higanbana") or
        (25781,"Ogi Namikiri") or (36965,"Tendo Goken") or (36966,"Tendo Setsugekka");

    public const float ShohaDefaultHoldSeconds = 4f;
    public const float ShohaExtendedHoldSeconds = 6f;

    public static bool ShouldHoldShoha(XaiverSamuraiQuickOption options, bool ikishotenAllowed,
        bool ikishotenReady, float? ikishotenCooldown, bool canPrepareKenki) =>
        ikishotenAllowed &&
        (ikishotenReady && canPrepareKenki || ikishotenCooldown is { } seconds && float.IsFinite(seconds) && seconds > 0 &&
            seconds <= (options.Has(XaiverSamuraiQuickOption.DelayShoha) ? ShohaExtendedHoldSeconds : ShohaDefaultHoldSeconds));

    public static bool CanUseOuterFuga(int level, bool legalAreaRoute, float distance) =>
        legalAreaRoute && level is >= 26 and < 35 && distance is > 5f and <= 8f;

    public const uint MeikyoShisui = 7499;
    public const uint MeikyoActive = 1233;

    public static bool MaySuggestMeikyoOpener(int level, bool teachingProbe, bool inCombat, bool active) =>
        level >= 50 && teachingProbe && !inCombat && !active;

    public static IEnumerable<string> MeikyoFinisherOrder(int level, bool getsu, bool ka, bool setsu,
        float fugetsu, float fuka, XaiverEnemyArc observed)
    {
        if (level < 50) yield break;
        // Establish both buffs via distinct Sen; never overwrite a held Sen to refresh its buff.
        if (!getsu && (fugetsu <= 0 || ka || fuka > 0 && observed != XaiverEnemyArc.Flank))
        {
            yield return "Gekko";
            if (!ka) yield return "Kasha";
        }
        else
        {
            if (!ka) yield return "Kasha";
            if (!getsu) yield return "Gekko";
        }
        if (!setsu) yield return "Yukikaze";
    }

    // Group mode is the only AoE Sen control. A two-Sen Iaijutsu can lead if
    // it leaves time for its committed Kaeshi and the already-ready Ogi.
    public static bool PreferGroupIaijutsu(bool area, int sen, bool ogiReady, float ogiSeconds, float gcd) =>
        area && sen == 2 && (!ogiReady || float.IsFinite(gcd) && gcd is >= 1.8f and <= 3f &&
            float.IsFinite(ogiSeconds) && ogiSeconds > 2 * gcd + .75f);

    public static bool NativeComboInProgress(float seconds, bool hasContinuation) =>
        hasContinuation && float.IsFinite(seconds) && seconds is > 0 and <= 30;

    public static bool BasicComboNeedsCurrentGcd(float seconds, float gcd, bool hasContinuation) =>
        NativeComboInProgress(seconds, hasContinuation) && float.IsFinite(gcd) &&
        gcd > 0 && seconds <= gcd + .2f;

    // Only count changed native sequences that the client subsequently handles.
    public sealed class OpeningGcdGate
    {
        private int confirmed, pendingSequence;
        private long pendingAt = -1;
        public bool Allows(bool observedOpener) => !observedOpener || confirmed >= 2;
        public void Reset()
        {
            confirmed = pendingSequence = 0;
            pendingAt = -1;
        }

        public void Observe(int handledSequence, long now)
        {
            if (pendingAt < 0) return;
            if (handledSequence == pendingSequence)
            {
                confirmed = Math.Min(2, confirmed + 1);
                pendingAt = -1;
            }
            else if (now - pendingAt > 700) pendingAt = -1;
        }

        public void Submit(int before, int after, long now)
        {
            if (confirmed < 2 && before != after)
            {
                pendingSequence = after;
                pendingAt = now;
            }
        }
    }

    public static bool InTendoOpener(int level, bool area, long encounterStart, long now, bool actionsEnabled) =>
        level >= 100 && !area && actionsEnabled && encounterStart >= 0 &&
        now - encounterStart is >= 0 and <= 36_000;

    public static bool HoldOpeningOgi(bool opening, int completedTendoPairs, bool higanbanaDue,
        float ogiRemaining, float gcd) =>
        opening && (completedTendoPairs == 0 || higanbanaDue) &&
        float.IsFinite(gcd) && gcd is >= 1.8f and <= 3f &&
        float.IsFinite(ogiRemaining) && ogiRemaining > gcd + .75f;

    public const uint RepeatReady = 3852;
    public const uint Tsubame = 4216;
    public const uint TendoGokenRepeat = 4217;
    public const uint TendoSetsugekkaRepeat = 4218;

    public readonly record struct RepeatWindows(float Goken, float Setsugekka, float TendoGoken, float TendoSetsugekka)
    {
        public bool Any => Goken > 0 || Setsugekka > 0 || TendoGoken > 0 || TendoSetsugekka > 0;

        public float ForAction(string? action) => action switch
        {
            "Kaeshi: Goken" => Goken,
            "Kaeshi: Setsugekka" => Setsugekka,
            "Tendo Kaeshi Goken" => TendoGoken,
            "Tendo Kaeshi Setsugekka" => TendoSetsugekka,
            _ => 0,
        };
    }

    public static RepeatWindows ReadEnabledRepeatWindows(Func<uint, float> remaining, Func<string, bool> enabled)
    {
        float Read(uint row, string action)
        {
            if (!enabled(action)) return 0;
            var seconds = remaining(row);
            return float.IsFinite(seconds) && seconds > 0 ? seconds : 0;
        }

        // The four statuses share the same displayed name. Only the ready form's own
        // status can protect a pending repeat or establish its expiry deadline.
        return new(Read(RepeatReady, "Kaeshi: Goken"), Read(Tsubame, "Kaeshi: Setsugekka"),
            Read(TendoGokenRepeat, "Tendo Kaeshi Goken"), Read(TendoSetsugekkaRepeat, "Tendo Kaeshi Setsugekka"));
    }
    public const int RepeatMorphGraceMilliseconds = 360;
    public const int HiganbanaConfirmationMilliseconds = 900;
    public const float HiganbanaCastSeconds = 1.3f;

    public static string? FollowUp(string? opener) => opener switch
    {
        "Midare Setsugekka" => "Kaeshi: Setsugekka",
        "Tenka Goken" => "Kaeshi: Goken",
        "Tendo Setsugekka" => "Tendo Kaeshi Setsugekka",
        "Tendo Goken" => "Tendo Kaeshi Goken",
        "Ogi Namikiri" => "Kaeshi: Namikiri",
        _ => null,
    };

    public static bool ProtectRepeat(bool visibleMorphEnabled, bool compatibleStatusEnabled,
        bool lastOpenerFollowUpEnabled, long sinceOpener) =>
        visibleMorphEnabled || compatibleStatusEnabled ||
        lastOpenerFollowUpEnabled && sinceOpener is >= 0 and <= 3050;

    public static float HiganbanaRefreshWindow(float gcdSeconds)
    {
        var gcd = float.IsFinite(gcdSeconds) && gcdSeconds is >= 1.8f and <= 3 ? gcdSeconds : 2.5f;
        return gcd + HiganbanaCastSeconds + .35f;
    }

    public static bool HasSingleSen(bool setsu, bool getsu, bool ka) =>
        (setsu ? 1 : 0) + (getsu ? 1 : 0) + (ka ? 1 : 0) == 1;

    public static bool CanRefreshHiganbana(bool repeatPending, bool nativeComboExpiring, bool singleSen, bool area,
        float dot, float? fugetsu, float? fuka, float gcdSeconds) =>
        !repeatPending && !nativeComboExpiring && singleSen && !area &&
        dot >= 0 && dot <= HiganbanaRefreshWindow(gcdSeconds) &&
        (fugetsu is null or > 2f) && (fuka is null or > 2f);

    public static bool NeedsHiganbanaSen(bool repeatPending, bool area, bool castEnabled, int sen,
        float dot, float gcdSeconds) => !repeatPending && !area && castEnabled && sen == 0 &&
        dot >= 0 && dot <= HiganbanaRefreshWindow(gcdSeconds) + 4.5f;

    public static bool CanDelayRepeatForCombo(XaiverSamuraiQuickOption options, bool comboExpiring,
        bool grantsNewSen, float repeatSeconds, float gcdSeconds) =>
        options.Has(XaiverSamuraiQuickOption.DelayRepeat) && comboExpiring && grantsNewSen &&
        float.IsFinite(repeatSeconds) && float.IsFinite(gcdSeconds) && gcdSeconds > 0 &&
        repeatSeconds > gcdSeconds + .6f;

    public static bool CanBuffer(XaiverSamuraiQuickOption options, bool area, bool pendingRepeat,
        bool grantsNewSen, float comboSeconds, float ogiSeconds, float gcdSeconds) =>
        options.Has(XaiverSamuraiQuickOption.BufferCombo) && !area && !pendingRepeat && grantsNewSen &&
        float.IsFinite(gcdSeconds) && gcdSeconds > 0 && comboSeconds > 0 && comboSeconds <= gcdSeconds + .2f &&
        (ogiSeconds == 0 || ogiSeconds > gcdSeconds + .25f);
}
