using System;
using System.Linq;
using System.Text.Json;
using Dalamud.Game.ClientState.Conditions;
using Xaiver.VisualCompanions;

namespace Xaiver.Dalamud;

internal static class XaiverVisualCompanionBridge
{
    private static bool registered;
    internal static void Register(Configuration cfg)
    {
        if(registered)return;
        try
        {
            Plugin.PluginInterface.GetIpcProvider<string>(VisualFrame.Endpoint).RegisterFunc(()=>Build(cfg));
            registered=true;
        }
        catch(Exception) { registered=false; } // Optional display must never prevent Rotation from loading.
    }
    internal static void Dispose()
    {
        if(!registered)return;
        try { Plugin.PluginInterface.GetIpcProvider<string>(VisualFrame.Endpoint).UnregisterFunc(); }
        catch(Exception) { } // Optional IPC failure must never block other disposal.
        finally {registered=false;}
    }
    internal static string Build(Configuration cfg)
    {
        var now=Environment.TickCount64;
        var allowed=cfg.VisualCompanionEnabled && Plugin.ClientState.IsLoggedIn && !Plugin.ClientState.IsPvP &&
            !Plugin.ClientState.IsGPosing && !Plugin.Transitioning && !Plugin.ViewingCutscene &&
            Plugin.ObjectTable.LocalPlayer is {CurrentHp:>0};
        var timeline=allowed&&cfg.VisualCompanionTimeline;
        var cues=timeline&&Plugin.Condition[ConditionFlag.InCombat]?
            Plugin.TimelinePlayback.ActiveNotices(now,4).Where(r=>!string.IsNullOrWhiteSpace(r.Key)&&r.Key.Length<=128&&
                !string.IsNullOrWhiteSpace(r.Title)&&r.Title.Length<=256&&r.Detail.Length<=1024&&r.RemainingMs is >0 and <=4500)
                .GroupBy(r=>r.Key,StringComparer.Ordinal).Select(g=>g.First())
                .Select(r=>new VisualCue(r.Key,r.Title,r.Detail,r.IconAction,r.RemainingMs)).ToArray():[];
        return JsonSerializer.Serialize(new VisualFrame(1,now,allowed&&cfg.VisualCompanionDebuffs,
            timeline,allowed&&cfg.VisualCompanionCountdown,cues));
    }
}
