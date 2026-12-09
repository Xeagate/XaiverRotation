using System.Globalization;
using XaiverRotation.Engine;

namespace XaiverRotation.SmokeTests;

internal static class XaiverBossModSettingsReadbackTests
{
    internal static void Run()
    {
        var invariant = CultureInfo.InvariantCulture;
        var french = CultureInfo.GetCultureInfo("fr-FR");
        if (!XaiverBossModPositionalPolicy.SettingsMatch("PositionalOnly", "positionalonly", invariant) ||
            !XaiverBossModPositionalPolicy.SettingsMatch("True", "true", invariant) ||
            !XaiverBossModPositionalPolicy.SettingsMatch("2.60", "2.6", invariant) ||
            !XaiverBossModPositionalPolicy.SettingsMatch("0,30", "0,3", french) ||
            XaiverBossModPositionalPolicy.SettingsMatch("Flank", "Rear", invariant) ||
            XaiverBossModPositionalPolicy.SettingsMatch("True", "False", invariant) ||
            XaiverBossModPositionalPolicy.SettingsMatch("0.30", "0.31", invariant) ||
            XaiverBossModPositionalPolicy.SettingsMatch("0.30", null, invariant) ||
            XaiverBossModPositionalPolicy.SettingsMatch("NaN", "NaN", invariant))
            throw new Exception("BMR settings may only report success when the actual read-back matches.");
    }
}
