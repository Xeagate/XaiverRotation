namespace XaiverRotation.Engine;

#region PvE

public static partial class XaiverCasterRotation
{
    public static XaiverCasterPlan EvaluateRedMage(
        XaiverCasterState state, int whiteMana, int blackMana, int manaStacks)
    {
        ValidateGauge(whiteMana, 100);
        ValidateGauge(blackMana, 100);
        ValidateGauge(manaStacks, 3);
        if (!CanEvaluate(state)) return default;

        var gcd = FirstReady(state, XaiverCasterIntent.ScorchOrResolution);
        if (gcd == XaiverCasterIntent.None && manaStacks == 3)
            gcd = whiteMana >= blackMana ? FirstReady(state, XaiverCasterIntent.Verflare, XaiverCasterIntent.Verholy)
                : FirstReady(state, XaiverCasterIntent.Verholy, XaiverCasterIntent.Verflare);
        if (gcd == XaiverCasterIntent.None && Math.Min(whiteMana, blackMana) >= 15 && manaStacks is 1 or 2)
            gcd = FirstReady(state, XaiverCasterIntent.MeleeFollowUp);
        if (gcd == XaiverCasterIntent.None && manaStacks == 0 && Math.Min(whiteMana, blackMana) >= 50)
            gcd = Mode(state, XaiverCasterIntent.MeleeStarter, XaiverCasterIntent.AreaMeleeStarter);

        return Finish(state, gcd, state.BurstWindow ? FirstReady(state, XaiverCasterIntent.Embolden) : default);
    }
}

public static partial class XaiverRotationEngine
{
    private static JobRotation BuildRDMRotation() => Job(
        35, "RDM", XaiverPveAdapterKind.Caster, 35,
        ["Jolt","Jolt II","Jolt III","Verthunder","Verthunder III","Veraero","Veraero III","Verfire","Verstone",
            "Scatter","Impact","Verthunder II","Veraero II","Reprise","Enchanted Reprise","Riposte","Enchanted Riposte","Zwerchhau","Enchanted Zwerchhau",
            "Redoublement","Enchanted Redoublement","Moulinet","Enchanted Moulinet","Enchanted Moulinet Deux","Enchanted Moulinet Trois",
            "Verholy","Verflare","Scorch","Resolution","Corps-a-corps","Acceleration","Embolden","Manafication","Fleche","Contre Sixte","Engagement","Grand Impact","Vice of Thorns","Prefulgence"], XaiverPvpPractice.BuildRDMPvP());
}

#endregion

#region PvP Offline

public sealed partial class XaiverPvpPractice
{
    internal static JobRules BuildRDMPvP() => new(
        Job("Enchanted Riposte", "Enchanted Zwerchhau", "Vice of Thorns", "Forte", "Jolt III",
            Focus.Chain, "近戰變招中先接完可用後續，避免重新起手蓋掉窗口。", delay: 1, safety: 73),
        new("雙色魔元", "魔法劍連段中", 65, 50, 23, Slot.Gcd, Slot.Gcd, Slot.Ogcd),
        [new("Enchanted Redoublement", XaiverPvpPracticeKind.Finisher, 2, IgnoresGuard: true),
         new("Scorch", XaiverPvpPracticeKind.Finale, 2)]);
}

#endregion
