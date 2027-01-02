// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Text.Json;
using CountdownFlare;

namespace Xaiver.Dalamud;

/// <summary>Host single-mode defaults; preserve lane enable and visual settings.</summary>
internal static class CountdownDisplaySettings
{
    internal static bool IsExternalCountdown(string? name) => name is "CountdownFlare" or "EngageTimer";

    // A loaded plugin is not proof its countdown feature is active. The user's
    // Xaiver checkbox owns full observation/rendering; possible third-party
    // overlap only suspends native addon visibility ownership.
    internal static bool LiveEnabled(bool hostEnabled,bool laneEnabled) => hostEnabled && laneEnabled;
    internal static bool EffectiveReplacement(bool requested,bool externalLoaded) => requested && !externalLoaded;
    // The single visible host control also owns the original embedded Enabled
    // setting. A legacy false is shown as off until the user explicitly toggles.
    internal static bool SetLiveEnabled(Settings settings,bool selected)
    {
        settings.Enabled=selected;
        return selected;
    }

    private static Settings Normalize(Settings settings)
    {
        settings.HideStandard=true;
        settings.Start=true;
        settings.Calm=false;
        settings.Sound=false;
        settings.HideText=false; // never intercept native chat messages
        settings.Repair();
        return settings;
    }

    internal static Settings Load(string? json)
    {
        var safe = Normalize(new Settings { Decimals=0 });
        if (string.IsNullOrWhiteSpace(json) || json.Length>65_536) return safe;
        try
        {
            using var document=JsonDocument.Parse(json);
            if(document.RootElement.ValueKind!=JsonValueKind.Object)return safe;
            var parsed=JsonSerializer.Deserialize<Settings>(json);
            if(parsed is null)return safe;
            // The one explicitly enabled lane now uses full custom mode. Keep
            // existing visual choices and lane OFF preferences; the retired
            // complement/start/sound controls are not hidden active options.
            if(!document.RootElement.TryGetProperty(nameof(Settings.Decimals),out _))parsed.Decimals=0;
            return Normalize(parsed);
        }
        catch(Exception){return safe;}
    }
}
