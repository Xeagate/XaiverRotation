namespace XaiverRotation.Engine;

#region PvE

public static partial class XaiverMeleeRotation
{
    private static XaiverMeleeIntent MonkGcd(XaiverMeleeState state)
    {
        var ready = state.Ready;
        return FirstReady(ready, XaiverMeleeIntent.MasterfulBlitz);
    }

    private static XaiverMeleeIntent MonkOffGcd(XaiverMeleeState state)
    {
        return SelectMonkOffGcd(state);
    }

    private static XaiverMeleeIntent SelectMonkOffGcd(XaiverMeleeState state)
    {
        var chakra = state.PrimaryResource >= 5
            ? Mode(state, XaiverMeleeIntent.SingleChakra, XaiverMeleeIntent.AreaChakra) : XaiverMeleeIntent.None;
        return chakra == XaiverMeleeIntent.None && state.BurstWindow
            ? FirstReady(state.Ready, XaiverMeleeIntent.Brotherhood) : chakra;
    }
}

public static partial class XaiverRotationEngine
{
    private static JobRotation BuildMNKRotation() => Job(
        20, "MNK", XaiverPveAdapterKind.Melee, 2,
        ["Bootshine","Leaping Opo","Dragon Kick","True Strike","Rising Raptor","Twin Snakes","Snap Punch","Pouncing Coeurl","Demolish",
            "Arm of the Destroyer","Shadow of the Destroyer","Four-point Fury","Rockbreaker","Form Shift","Perfect Balance","Masterful Blitz","Elixir Field","Elixir Burst",
            "Flint Strike","Rising Phoenix","Celestial Revolution","Tornado Kick","Phantom Rush","Steel Peak","The Forbidden Chakra",
            "Howling Fist","Enlightenment","Brotherhood","Riddle of Fire","Riddle of Wind","Wind's Reply","Fire's Reply",
            "Steeled Meditation","Forbidden Meditation"], XaiverPvpPractice.BuildMNKPvP());
}

#endregion

#region PvP Offline

public sealed partial class XaiverPvpPractice
{
    internal static JobRules BuildMNKPvP() => new(
        Job("Leaping Opo", "Rising Raptor", "Demolish", "Guard", "Dragon Kick",
            Focus.Chain, "以連段銜接為主，先完成短窗口的後續。", delay: 1, safety: 66),
        new("鬥氣", "身形連段中", 55, 35, 19, Slot.Gcd, Slot.Gcd, Slot.Gcd));
}

#endregion
