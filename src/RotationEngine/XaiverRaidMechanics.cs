namespace XaiverRotation.Engine;

/// <summary>Live actor snapshots only. No timeline extrapolation, action queue, or inferred effect removal.</summary>
public sealed class XaiverRaidMechanics
{
    public const uint O4s = 698, O4sDuty = 259, Dmu = 1363, DmuDuty = 1094, Tea = 887, TeaDuty = 694;
    public const uint PerfectAlexander = 0x2C55;
    public const uint P4Kefka = 0x482B, P4Neo = 0x4C36;
    public const uint ExdeathName = 6052, NeoName = 6055;
    public enum Role { Unknown, Exdeath, Neo, P4KefkaActor, P4NeoActor, PerfectAlexanderActor }
    public enum Stage { O4sExdeath, O4sNeo, DmuP4, TeaP4FinalWord }
    public readonly record struct Scope(uint Zone, uint Duty, ulong Player);
    public readonly record struct Cast(Role Role, uint Actor, uint Action, float Elapsed, float Total);
    public readonly record struct Marker(uint Actor, uint Id, ushort Param, float Seconds);
    public readonly record struct Cue(Stage Phase, uint Action, string Message, float Seconds, string? ActorTag);

    public static bool Supports(uint zone, uint duty) => (zone, duty) is (O4s, O4sDuty) or (Dmu, DmuDuty) or (Tea, TeaDuty);

    // O4S uses the BNpcName row, not localized names or similarly named actors in another duty.
    public static Role Identify(Scope scope, uint nameId, uint baseId) =>
        (scope.Zone, scope.Duty, nameId, baseId) switch
        {
            (O4s, O4sDuty, ExdeathName, _) => Role.Exdeath,
            (O4s, O4sDuty, NeoName, _) => Role.Neo,
            (Dmu, DmuDuty, _, P4Kefka) => Role.P4KefkaActor,
            (Dmu, DmuDuty, _, P4Neo) => Role.P4NeoActor,
            (Tea, TeaDuty, _, PerfectAlexander) => Role.PerfectAlexanderActor,
            _ => Role.Unknown,
        };

    private static (Stage Phase, string Description)? Rule(uint zone, Role role, uint action) =>
        (zone, role, action) switch
        {
            (O4s, Role.Exdeath, 0x23FB) => (Stage.O4sExdeath, "火：停止移動"),
            (O4s, Role.Exdeath, 0x23FC) => (Stage.O4sExdeath, "冰：保持移動"),
            (O4s, Role.Exdeath, 0x23FD) => (Stage.O4sExdeath, "雷：遠離"),
            (O4s, Role.Neo, 0x242B) => (Stage.O4sNeo, "大十字 Alpha"),
            (O4s, Role.Neo, 0x242C) => (Stage.O4sNeo, "大十字 Delta"),
            (O4s, Role.Neo, 0x242D) => (Stage.O4sNeo, "大十字 Omega"),
            (Dmu, Role.P4NeoActor, 47892) => (Stage.DmuP4, "大十字：全隊傷害，留意附加狀態"),
            (Dmu, Role.P4KefkaActor, 49738) => (Stage.DmuP4, "全隊傷害（49738）"),
            (Tea, Role.PerfectAlexanderActor, 18558) => (Stage.TeaP4FinalWord, "動劍：保持移動"),
            (Tea, Role.PerfectAlexanderActor, 18559) => (Stage.TeaP4FinalWord, "靜劍：停止移動與攻擊"),
            _ => null,
        };

    // One current cast per actor role. A duplicated/ambiguous role suppresses that channel.
    private sealed class Channel
    {
        public Cast? Input;
        public bool Duplicate;
        public Cue? Current;
        public uint Source;
        public long End, TagEnd;
        public void ClearFrame() { Input = null; Duplicate = false; }
        public void ClearCue() { Current = null; Source = 0; End = TagEnd = 0; }
        public void Add(Cast input)
        {
            if (Input.HasValue) Duplicate = true;
            else Input = input;
        }
    }

    private readonly Channel first = new(), second = new();
    private readonly TeaOpening teaOpening = new();
    private Scope active;
    private long last = -1;
    public const long LifetimeMs = 400;

    public void Reset()
    {
        active = default;
        teaOpening.Reset();
        last = -1;
        first.ClearCue();
        second.ClearCue();
        first.ClearFrame();
        second.ClearFrame();
    }

    public void Observe(Scope scope, long now, ReadOnlySpan<Cast> actors, ReadOnlySpan<Marker> markers)
    {
        if (scope.Player is 0 or 0xE0000000 || !Supports(scope.Zone, scope.Duty) || now < 0 ||
            active == scope && now < last)
        {
            Reset();
            return;
        }
        if (active != scope || last < 0 || now - last > LifetimeMs) Reset();
        active = scope;
        last = now;
        first.ClearFrame();
        second.ClearFrame();
        if (scope.Zone == Tea)
        {
            foreach (var actor in actors)
                if (actor.Role == Role.PerfectAlexanderActor) first.Add(actor);
            if (teaOpening.Qualifies(scope, now, first)) Apply(first, markers);
            else first.ClearCue();
            return;
        }
        foreach (var actor in actors)
        {
            if (actor.Role is Role.Exdeath or Role.P4KefkaActor) first.Add(actor);
            if (actor.Role is Role.Neo or Role.P4NeoActor) second.Add(actor);
        }
        Apply(first, markers);
        Apply(second, markers);
        // Never show two conflicting O4S phases or reuse a single actor across roles.
        if (first.Current.HasValue && second.Current.HasValue &&
            (scope.Zone == O4s || first.Source == second.Source))
        {
            first.ClearCue();
            second.ClearCue();
        }
    }

    private void Apply(Channel channel, ReadOnlySpan<Marker> markers)
    {
        if (channel.Duplicate || channel.Input is not { } cast ||
            cast.Actor is < 0x40000000 or >= 0x50000000 || cast.Actor == active.Player ||
            Rule(active.Zone, cast.Role, cast.Action) is not { } rule ||
            XaiverEncounterTiming.ReadTargetCast(cast.Elapsed, cast.Total) is not { } seconds ||
            seconds <= 0)
        {
            channel.ClearCue();
            return;
        }
        // Duplicate polls or a frozen timer must not extend a cast. A different actor,
        // another action, or an intervening frame without the cast starts a new observation.
        var end = last + (long)Math.Ceiling(seconds * 1000d);
        if (channel.Current?.Action == cast.Action && channel.Source == cast.Actor)
            end = Math.Min(channel.End, end);
        channel.End = end;
        channel.Source = cast.Actor;
        var tag = cast.Role == Role.P4NeoActor ? ActorTag(cast.Actor, markers) : default;
        channel.TagEnd = last + (long)Math.Ceiling(tag.Seconds * 1000d);
        channel.Current = new(rule.Phase, cast.Action, rule.Description, seconds, tag.Label);
    }

    // Facts from BossmodReborn TEAEnums and TEAStates.P4FinalWord; no time-based cue.
    // The bounded context is only to reject later casts, not to predict or resolve the mechanic.
    private sealed class TeaOpening
    {
        private uint source, action;
        private long start;
        private float elapsed;
        private int count;
        public void Reset() { source = action = 0; start = 0; elapsed = 0; count = 0; }

        public bool Qualifies(Scope scope, long now, Channel channel)
        {
            if (channel.Duplicate || channel.Input is not { } cast ||
                cast.Actor is < 0x40000000 or >= 0x50000000 || cast.Actor == scope.Player ||
                (source != 0 && (source != cast.Actor || now - start > 21000)))
            {
                Reset();
                return false;
            }
            if (cast.Action == 0)
            {
                action = 0;
                return false;
            }
            if (cast.Action is not (18557 or 18558 or 18559) ||
                XaiverEncounterTiming.ReadTargetCast(cast.Elapsed, cast.Total) is not > 0 ||
                cast.Total is < 3.5f or > 4.5f)
            {
                Reset();
                return false;
            }
            if (source == 0)
            {
                if (cast.Action != 18557 || cast.Elapsed > .5f) return false;
                source = cast.Actor;
                start = now;
                action = cast.Action;
                elapsed = cast.Elapsed;
                return false;
            }
            if (action == cast.Action && cast.Elapsed >= elapsed)
            {
                elapsed = cast.Elapsed;
                return action != 18557;
            }
            if (action != 0 || cast.Action == 18557 || count >= 2 || cast.Elapsed > .5f)
            {
                Reset();
                return false;
            }
            count++;
            action = cast.Action;
            elapsed = cast.Elapsed;
            return true;
        }
    }

    private static (string? Label, float Seconds) ActorTag(uint actor, ReadOnlySpan<Marker> markers)
    {
        // Actor-local snapshot only. Never pair this to a player's bomb or a prior/future cast.
        Marker? match = null;
        foreach (var marker in markers)
        {
            if (marker.Actor != actor || marker.Id != 2056) continue;
            if (match.HasValue) return default;
            match = marker;
        }
        if (match is not { Seconds: > 0 and <= 120 } status) return default;
        return (status.Param switch { 1121 => "假", 1122 => "真", _ => null }, status.Seconds);
    }

    public (Cue? First, Cue? Second) Read(Scope scope, long now)
    {
        if (active != scope || last < 0 || now < last || now - last > LifetimeMs) return default;
        return (ReadOne(first, now), ReadOne(second, now));
    }

    private static Cue? ReadOne(Channel channel, long now) =>
        channel.Current is { } cue && channel.End > now
            ? cue with { Seconds = Math.Min(cue.Seconds, (channel.End - now) / 1000f),
                ActorTag = channel.TagEnd > now ? cue.ActorTag : null } : null;
}
