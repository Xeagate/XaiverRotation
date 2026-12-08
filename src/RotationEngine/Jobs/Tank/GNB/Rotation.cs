namespace XaiverRotation.Engine;

#region PvE

public static partial class XaiverTankRotation
{
    private static XaiverTankIntent GunbreakerGcd(XaiverTankCombatState state, IReadOnlySet<XaiverTankIntent> ready)
    {
        if (state.Gauge >= 2 && state.BurstWindow && ready.Contains(XaiverTankIntent.DoubleDown))
            return XaiverTankIntent.DoubleDown;
        if (state.Gauge >= 1 && state.BurstWindow && ready.Contains(XaiverTankIntent.GnashingFang))
            return XaiverTankIntent.GnashingFang;
        if (state.Gauge >= 1 && (state.BurstWindow || (state.GunbreakerCartridgePressure ?? (state.Gauge == state.GaugeCapacity))))
            return SelectMode(state, ready, XaiverTankIntent.BurstStrike, XaiverTankIntent.FatedCircle);
        return XaiverTankIntent.None;
    }

    private static XaiverTankIntent GunbreakerOffGcd(XaiverTankCombatState state, IReadOnlySet<XaiverTankIntent> ready)
    {
        if (state.HasTarget && ready.Contains(XaiverTankIntent.Continuation))
            return XaiverTankIntent.Continuation;
        if (state.HasTarget && !state.BurstWindow && ready.Contains(XaiverTankIntent.NoMercy))
            return XaiverTankIntent.NoMercy;
        return XaiverTankIntent.None;
    }
}

public static partial class XaiverRotationEngine
{
    private static JobRotation BuildGNBRotation() => Job(
        37, "GNB", XaiverPveAdapterKind.Tank, 37,
        ["Keen Edge","Brutal Shell","Solid Barrel","Demon Slice","Demon Slaughter","Burst Strike","Fated Circle","Lightning Shot",
         "Gnashing Fang","Savage Claw","Wicked Talon","Double Down","Continuation","Jugular Rip","Abdomen Tear",
         "Eye Gouge","Hypervelocity","Fated Brand","No Mercy","Danger Zone","Blasting Zone","Bow Shock","Sonic Break","Bloodfest","Reign of Beasts","Noble Blood","Lion Heart"], XaiverPvpPractice.BuildGNBPvP(), XaiverTankJob.Gunbreaker);
}

#endregion

#region PvP Offline

public sealed partial class XaiverPvpPractice
{
    internal static JobRules BuildGNBPvP() => new(
        Job("Gnashing Fang", "Savage Claw", "Rough Divide", "Heart of Corundum", "Keen Edge",
            Focus.Chain, "烈牙開始後先完成可用連段，不任意改選其他技。", delay: 1, safety: 69),
        new("彈匣", "烈牙連段中", 55, 50, 25, Slot.Gcd, Slot.Gcd, Slot.Ogcd),
        [new("Wicked Talon", XaiverPvpPracticeKind.Finisher, 2)]);
}

#endregion
