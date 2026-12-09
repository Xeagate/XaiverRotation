namespace XaiverRotation.Engine;

#region PvE

public static partial class XaiverMeleeRotation
{
    private static XaiverMeleeIntent SamuraiGcd(XaiverMeleeState state)
    {
        var ready = state.Ready;
        return FirstReady(ready, XaiverMeleeIntent.TsubameGaeshi, XaiverMeleeIntent.Iaijutsu);
    }

    private static XaiverMeleeIntent SamuraiOffGcd(XaiverMeleeState state)
    {
        if (state.PrimaryResource >= (state.BurstWindow ? 25 : 85))
            return Mode(state, XaiverMeleeIntent.Shinten, XaiverMeleeIntent.Kyuten);
        return XaiverMeleeIntent.None;
    }
}

public static partial class XaiverRotationEngine
{
    private static JobRotation BuildSAMRotation() => Job(
        34, "SAM", XaiverPveAdapterKind.Melee, 34,
        ["Hakaze","Gyofu","Jinpu","Shifu","Gekko","Kasha","Yukikaze","Fuga","Fuko","Mangetsu","Oka",
            "Iaijutsu","Higanbana","Tenka Goken","Midare Setsugekka","Tendo Goken","Tendo Setsugekka",
            "Tsubame-gaeshi","Kaeshi: Goken","Kaeshi: Setsugekka","Tendo Kaeshi Goken","Tendo Kaeshi Setsugekka",
            "Hissatsu: Shinten","Hissatsu: Gyoten","Hissatsu: Kyuten","Hissatsu: Senei","Hissatsu: Guren","Meikyo Shisui","Ikishoten","Shoha","Ogi Namikiri","Kaeshi: Namikiri","Zanshin","Enpi"], XaiverPvpPractice.BuildSAMPvP());
}

#endregion

#region PvP Offline

public sealed partial class XaiverPvpPractice
{
    internal static JobRules BuildSAMPvP() => new(
        Job("Ogi Namikiri", "Kaeshi: Namikiri", "Mineuchi", "Hissatsu: Chiten", "Yukikaze",
            Focus.Intercept, "收招和牽制衝突時，練習看情境決定優先順序。", delay: 1, safety: 72),
        new("劍意", "返技就緒", 65, 50, 18, Slot.Gcd, Slot.Gcd, Slot.Ogcd));
}

#endregion
