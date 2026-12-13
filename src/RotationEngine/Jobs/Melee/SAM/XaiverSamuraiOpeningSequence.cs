namespace XaiverRotation.Engine;

/// <summary>The Lv100 single-target opener. This owns order, not native readiness or submission.</summary>
public sealed class XaiverSamuraiOpeningSequence
{
    public readonly record struct Step(string Slot, string Action, bool Weave, bool Self = false, bool Meikyo = false, bool Combo = false);
    public enum Decision { Fallback, Suppress, Select }

    private static readonly Step[] Route =
    [
        new("Meikyo Shisui", "Meikyo Shisui", true, true),
        new("Gekko", "Gekko", false, Meikyo: true),
        new("Ikishoten", "Ikishoten", true, true),
        new("Kasha", "Kasha", false, Meikyo: true),
        new("Yukikaze", "Yukikaze", false, Meikyo: true),
        new("Iaijutsu", "Tendo Setsugekka", false),
        new("Hissatsu: Senei", "Hissatsu: Senei", true),
        new("Tsubame-gaeshi", "Tendo Kaeshi Setsugekka", false),
        new("Meikyo Shisui", "Meikyo Shisui", true, true),
        new("Gekko", "Gekko", false, Meikyo: true),
        new("Zanshin", "Zanshin", true),
        new("Iaijutsu", "Higanbana", false),
        new("Ogi Namikiri", "Ogi Namikiri", false),
        new("Shoha", "Shoha", true),
        new("Ogi Namikiri", "Kaeshi: Namikiri", false),
        new("Gekko", "Gekko", false, Meikyo: true),
        new("Hissatsu: Shinten", "Hissatsu: Shinten", true),
        new("Kasha", "Kasha", false, Meikyo: true),
        new("Hissatsu: Gyoten", "Hissatsu: Gyoten", true),
        new("Hakaze", "Gyofu", false),
        new("Yukikaze", "Yukikaze", false, Combo: true),
        new("Iaijutsu", "Tendo Setsugekka", false),
        new("Tsubame-gaeshi", "Tendo Kaeshi Setsugekka", false),
    ];

    // The editor previews the same route without creating or advancing a live sequence.
    public static IReadOnlyList<Step> Steps { get; } = Array.AsReadOnly(Route);

    private const int ConfirmationMilliseconds = 220;
    private int cursor = -1;
    private ulong target;
    private int submittedSequence;
    private long submittedAt;
    public bool Active => cursor >= 0 && cursor < Route.Length;
    public bool OpeningSetup => cursor == 0;
    public Step? Next => Active ? Route[cursor] : null;

    public void Reset()
    {
        cursor = -1;
        target = 0;
        submittedAt = 0;
    }

    public void Abort()
    {
        cursor = Route.Length;
        submittedAt = 0;
    }

    public bool Observe(bool eligible, bool prePullMeikyo, bool cleanStart, ulong enemy, int handledSequence,
        long now, Func<Step, bool> allows)
    {
        if (!eligible || enemy == 0 || (Active && target != enemy))
        {
            Abort();
            return false;
        }

        if (cursor == -1)
        {
            if (!cleanStart || !Route.All(allows))
            {
                Abort();
                return false;
            }
            cursor = prePullMeikyo ? 1 : 0;
            target = enemy;
        }

        if (Active && submittedAt != 0)
        {
            if (handledSequence == submittedSequence)
            {
                submittedAt = 0;
                cursor++;
            }
            else if (now - submittedAt >= ConfirmationMilliseconds)
            {
                Abort();
            }
        }
        if (Next is { } step && !allows(step)) Abort();
        return Active;
    }

    public Decision Select(bool gcd, bool exactNativeReady)
    {
        if (Next is not { } step) return Decision.Fallback;
        if (submittedAt != 0) return Decision.Suppress;

        // The initial self buff can be applied before spending the first GCD.
        if (gcd && OpeningSetup && exactNativeReady) return Decision.Select;
        if (gcd && step.Weave)
        {
            Abort();
            return Decision.Fallback;
        }
        if (gcd == step.Weave) return Decision.Suppress;
        if (exactNativeReady) return Decision.Select;
        if (!gcd) return Decision.Suppress;
        // On a ready GCD, a missing prerequisite or wrong morph is not permission to idle.
        Abort();
        return Decision.Fallback;
    }

    public void Submit(string action, bool gcd, int previousSequence, int sequence, long now)
    {
        if (Next is not { } step || submittedAt != 0) return;
        if (step.Action != action || step.Weave == gcd || sequence == previousSequence)
        {
            Abort();
            return;
        }
        submittedSequence = sequence;
        submittedAt = Math.Max(1, now);
    }
}
