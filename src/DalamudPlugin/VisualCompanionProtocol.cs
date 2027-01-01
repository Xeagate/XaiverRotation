// SPDX-License-Identifier: MIT
using System;
using System.Linq;
using System.Text.Json;

namespace Xaiver.VisualCompanions;

internal sealed record VisualCue(string Key,string Title,string Detail,uint IconAction,long RemainingMs);
internal sealed record VisualFrame(int Version,long Tick,bool Debuffs,bool Timeline,bool Countdown,VisualCue[] Cues)
{
    internal const string Endpoint = "XaiverRotation.VisualCompanion.v1.GetFrame";
    internal static readonly VisualFrame Off = new(1,0,false,false,false,[]);
    internal static VisualFrame Read(string? raw,long now)
    {
        if(string.IsNullOrEmpty(raw)||raw.Length>16384)return Off;
        try
        {
            var f=JsonSerializer.Deserialize<VisualFrame>(raw);
            if(f is null||f.Version!=1||f.Tick<0||f.Tick>now||now-f.Tick>500||f.Cues is null||f.Cues.Length>4)
                return Off;
            if(f.Cues.Any(c=>c is null||string.IsNullOrWhiteSpace(c.Key)||c.Key.Length>128||
                string.IsNullOrWhiteSpace(c.Title)||c.Title.Length>256||c.Detail is null||c.Detail.Length>1024||
                c.RemainingMs<=0||c.RemainingMs>4500)||f.Cues.Select(c=>c.Key).Distinct(StringComparer.Ordinal).Count()!=f.Cues.Length)
                return Off;
            return f with { Cues=f.Timeline?f.Cues:[] };
        }
        catch(JsonException){return Off;}
        catch(NotSupportedException){return Off;}
    }
}
