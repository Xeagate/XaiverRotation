// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Text.Json;
using CountdownFlare;

namespace Xaiver.Dalamud;

/// <summary>Host-only defaults. A saved explicit mode or precision always wins.</summary>
internal static class CountdownDisplaySettings
{
    internal static bool IsExternalCountdown(string? name) => name is "CountdownFlare" or "EngageTimer";

    // A loaded plugin is not proof its countdown feature is active. The user's
    // Xaiver checkbox owns observation/rendering; possible third-party overlap
    // only suspends native addon replacement, not the early countdown.
    internal static bool LiveEnabled(bool hostEnabled,bool laneEnabled) => hostEnabled && laneEnabled;
    internal static bool EffectiveReplacement(bool requested,bool externalLoaded) => requested && !externalLoaded;
    internal static bool NativeOnlyStart(int from,bool replacement) => !replacement && from <= CountdownDisplaySync.NativeHandoffSeconds;
    // The single visible host control also owns the original embedded Enabled
    // setting. A legacy false is shown as off until the user explicitly toggles.
    internal static bool SetLiveEnabled(Settings settings,bool selected)
    {
        settings.Enabled=selected;
        return selected;
    }

    internal static Settings Load(string? json)
    {
        var safe = new Settings { HideStandard=false, Decimals=0, HideText=false };
        if (string.IsNullOrWhiteSpace(json) || json.Length>65_536) return safe;
        try
        {
            using var document=JsonDocument.Parse(json);
            if(document.RootElement.ValueKind!=JsonValueKind.Object)return safe;
            var parsed=JsonSerializer.Deserialize<Settings>(json);
            if(parsed is null)return safe;
            // No implicit opt-in to hide game UI and no imported decimal default.
            if(!document.RootElement.TryGetProperty(nameof(Settings.HideStandard),out _))parsed.HideStandard=false;
            if(!document.RootElement.TryGetProperty(nameof(Settings.Decimals),out _))parsed.Decimals=0;
            parsed.HideText=false; // never intercept countdown messages
            parsed.Repair();
            return parsed;
        }
        catch(Exception){return safe;}
    }
}
