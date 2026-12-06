namespace XaiverRotation.Engine;

#region PvE

public static partial class XaiverCasterRotation
{
    public static XaiverCasterPlan EvaluateSummoner(XaiverCasterState state, int aetherflow)
    {
        ValidateGauge(aetherflow, 2);
        if (!CanEvaluate(state)) return default;
        var gcd = FirstReady(state, XaiverCasterIntent.DemiSummon,
            XaiverCasterIntent.ElementalSpell, XaiverCasterIntent.ElementalSummon);
        var offGcd = aetherflow > 0
            ? Mode(state, XaiverCasterIntent.Fester, XaiverCasterIntent.Painflare)
            : Mode(state, XaiverCasterIntent.EnergyDrain, XaiverCasterIntent.EnergySiphon);
        return Finish(state, gcd, offGcd);
    }
}

public static partial class XaiverCasterLivePolicy
{
    // Odd-minute stacks can carry forward if the next refill and Searing window still align.
    // Once the refill is ready, held stacks block it. Spend instead of waiting on a future buff.
    public static bool ShouldPoolSummonerAetherflow(float? refillCooldown, float? searingCooldown,
        long searingReadyMilliseconds, float partyBuffSeconds)
    {
        if (!float.IsFinite(partyBuffSeconds) || partyBuffSeconds > 0 ||
            refillCooldown is not float refill || !float.IsFinite(refill) || refill is <= 0 or > 62 ||
            searingCooldown is not float searing || !float.IsFinite(searing) || searing is < 0 or > 61)
            return false;
        if (searing == 0)
            return searingReadyMilliseconds is >= 0 and < 6000;
        if (searing <= XaiverBurstWindow.PreparationSeconds)
            return true;
        return refill > 5 && searing <= refill + XaiverBurstWindow.PreparationSeconds;
    }
}

public static partial class XaiverRotationEngine
{
    private static JobRotation BuildSMNRotation() => Job(
        27, "SMN", XaiverPveAdapterKind.Caster, 26,
        ["Ruin","Ruin II","Ruin III","Ruin IV","Outburst","Tri-disaster","Aethercharge","Dreadwyrm Trance",
            "Summon Bahamut","Summon Phoenix","Summon Solar Bahamut","Astral Impulse","Astral Flare","Fountain of Fire","Brand of Purgatory",
            "Umbral Impulse","Umbral Flare","Summon Ruby","Summon Ifrit","Summon Ifrit II","Summon Topaz","Summon Titan","Summon Titan II",
            "Summon Emerald","Summon Garuda","Summon Garuda II","Gemshine","Precious Brilliance",
            "Ruby Ruin","Ruby Ruin II","Ruby Ruin III","Ruby Rite","Topaz Ruin","Topaz Ruin II","Topaz Ruin III","Topaz Rite",
            "Emerald Ruin","Emerald Ruin II","Emerald Ruin III","Emerald Rite","Ruby Outburst","Ruby Disaster","Ruby Catastrophe",
            "Topaz Outburst","Topaz Disaster","Topaz Catastrophe","Emerald Outburst","Emerald Disaster","Emerald Catastrophe",
            "Energy Drain","Energy Siphon","Fester","Necrotize","Painflare","Enkindle Bahamut","Enkindle Phoenix","Enkindle Solar Bahamut","Searing Light","Searing Flash","Summon Carbuncle","Astral Flow","Deathflare","Sunflare","Mountain Buster","Slipstream","Crimson Cyclone","Crimson Strike"], XaiverPvpPractice.BuildSMNPvP());
}

#endregion

#region PvP Offline

public sealed partial class XaiverPvpPractice
{
    internal static JobRules BuildSMNPvP() => new(
        Job("Crimson Cyclone", "Crimson Strike", "Slipstream", "Radiant Aegis", "Ruin III",
            Focus.Intercept, "把接技和施壓窗口分開；沒準備好時用基本法術銜接。", delay: 1, safety: 75),
        new("以太", "深紅接技就緒", 60, 45, 18, Slot.Gcd, Slot.Gcd, Slot.Gcd));
}

#endregion
