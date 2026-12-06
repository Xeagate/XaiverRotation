namespace XaiverRotation.Engine;

#region PvE

public static partial class XaiverMeleeRotation
{
    private static XaiverMeleeIntent DragoonOffGcd(XaiverMeleeState state)
    {
        var ready = state.Ready;
        if (state.LifeOfTheDragon)
            return FirstReady(ready, XaiverMeleeIntent.Stardiver, XaiverMeleeIntent.Nastrond);
        if (state.BurstWindow)
            return FirstReady(ready, XaiverMeleeIntent.BattleLitany, XaiverMeleeIntent.Geirskogul);
        return XaiverMeleeIntent.None;
    }
}

public static partial class XaiverRotationEngine
{
    private static JobRotation BuildDRGRotation() => Job(
        22, "DRG", XaiverPveAdapterKind.Melee, 4,
        ["True Thrust","Raiden Thrust","Vorpal Thrust","Lance Barrage","Full Thrust","Heavens' Thrust","Disembowel","Spiral Blow",
            "Chaos Thrust","Chaotic Spring","Fang and Claw","Wheeling Thrust","Drakesbane",
            "Doom Spike","Draconian Fury","Sonic Thrust","Coerthan Torment","Lance Charge","Battle Litany","Geirskogul","Nastrond",
            "Mirage Dive","Wyrmwind Thrust","Jump","High Jump","Dragonfire Dive","Stardiver","Rise of the Dragon","Starcross","Life Surge","Piercing Talon"], XaiverPvpPractice.BuildDRGPvP());
}

#endregion

#region PvP Offline

public sealed partial class XaiverPvpPractice
{
    internal static JobRules BuildDRGPvP() => new(
        Job("Geirskogul", "Nastrond", "Horrid Roar", "Elusive Jump", "Raiden Thrust",
            Focus.Intercept, "即將受壓時可視情境先拉開，保持後續出手空間。", delay: 1, safety: 73),
        new("龍血", "紅龍血持續中", 60, 45, 17, Slot.Ogcd, Slot.Ogcd, Slot.Ogcd));
}

#endregion
