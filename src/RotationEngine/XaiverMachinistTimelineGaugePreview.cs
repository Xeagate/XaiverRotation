using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json.Nodes;

namespace XaiverRotation.Engine;

public static class XaiverMachinistTimelineGaugePreview
{
    public const uint Job = 31;
    public const uint Hypercharge = 17209;
    public const uint Hypercharged = 3864;
    public const uint ExcavatorReady = 3865;
    public const uint FullMetalReady = 3866;
    public const uint Reassembled = 851;

    public readonly record struct Gauge(int Heat, int Battery, bool Overheated, bool RobotActive,
        bool? FreeHypercharge, int? ComboStep);
    public readonly record struct Result(int Heat, int Battery, int HeatOverflow, int BatteryOverflow);

    // An option toggle is not a skill. Only a single enabled, explicit, executable row
    // in the same node can describe a single-skill projection. Never infer from a hint.
    public static uint SingleLiveAction(JsonObject node)
    {
        IEnumerable<JsonNode?> actions = node["Actions"] is JsonArray list ? list :
            node["Action"] is JsonObject single ? new[] { single } : Array.Empty<JsonNode?>();
        uint found = 0;
        foreach (var value in actions)
        {
            if (value is not JsonObject action ||
                action["Enabled"] is JsonValue enabled && enabled.TryGetValue<bool>(out var on) && !on ||
                action["IsEnabled"] is JsonValue compatible && compatible.TryGetValue<bool>(out var active) && !active)
                continue;
            if (action["Type"] is not JsonValue kind || !kind.TryGetValue<string>(out var text) ||
                text?.Trim().ToLowerInvariant() is not ("queueaction" or "forceaction"))
                continue;
            // Do not preview a multi-action group as if only one action would happen.
            if (found != 0 || ReadId(action, "JobId", 0) != Job ||
                (found = ReadId(action, "ActionId", 0)) is 0 or >= 1_000_000)
                return 0;
        }
        return found;
    }

    private static uint ReadId(JsonObject action, string key, uint fallback)
    {
        if (action[key] is null) return fallback;
        return uint.TryParse(action[key]?.ToString(), NumberStyles.None, CultureInfo.InvariantCulture, out var id) ? id : 0;
    }

    // Numbers are conditional on one successful action with the observed pre-action state.
    // Rows cross-checked with PromeRotation/MasterPlayer a2caabed and the FFXIV MCH job guide.
    public static Result? Project(uint row, Gauge gauge)
    {
        if (gauge.Heat is < 0 or > 100 || gauge.Battery is < 0 or > 100) return null;
        var heat = gauge.Heat;
        var battery = gauge.Battery;
        switch (row)
        {
            case Hypercharge:
                if (gauge.Overheated || gauge.FreeHypercharge is null) return null;
                if (gauge.FreeHypercharge.Value) break;
                if (heat < 50) return null;
                heat -= 50;
                break;
            case 2864 or 16501: // Rook/Queen consume all available Battery, not just the 50 minimum.
                if (battery < 50 || gauge.RobotActive) return null;
                battery = 0;
                break;
            case 2872 or 16500 or 25788 or 36981: battery += 20; break;
            case 2866 or 7411 or 2870: heat += 5; break;
            case 25786: heat += 10; break;
            case 2868 or 7412:
                if (gauge.ComboStep is null) return null;
                if (gauge.ComboStep == 1) heat += 5;
                break;
            case 2873 or 7413:
                if (gauge.ComboStep is null) return null;
                if (gauge.ComboStep == 2) { heat += 5; battery += 10; }
                break;
            case 7410 or 16497 or 36978:
                if (!gauge.Overheated) return null;
                break;
            case 16498 or 16499 or 2878 or 16766 or 2876 or 7414 or 36982 or 2874 or 2890 or 36979 or 36980:
                break;
            default: return null;
        }
        return new(Math.Min(100, heat), Math.Min(100, battery),
            Math.Max(0, heat - 100), Math.Max(0, battery - 100));
    }
}
