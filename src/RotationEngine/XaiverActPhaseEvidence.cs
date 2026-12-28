using System.Globalization;

namespace XaiverRotation.Engine;

/// <summary>Optional, short-lived, numeric ACT evidence. Never an execution or phase authority.
/// Source: OverlayPlugin/cactbot LogGuide, network lines 20,21/22,26/30,27,257.
/// Names, position, damage, chat and original lines are never retained.</summary>
public static class XaiverActPhaseEvidence
{
    public enum Kind { Cast, EffectAnnouncement, StatusGain, StatusLose, HeadMarker, MapEffect }
    public readonly record struct Event(Kind Type, DateTimeOffset At, uint Source, uint Target, uint Id,
        uint Value=0, uint Sequence=0, long DurationMs=0);
    private static readonly string[] Dates=["yyyy-MM-dd'T'HH:mm:ss.FFFFFFFzzz","yyyy-MM-dd'T'HH:mm:sszzz"];
    public const int Limit=128;
    public static readonly TimeSpan Lifetime=TimeSpan.FromSeconds(3);
    public static bool Supported(uint territory)=>territory is 1321 or 1323;
    private static bool Hex(string s,out uint v)
    {
        v=0;
        return s.Length is >=1 and <=8&&uint.TryParse(s,NumberStyles.AllowHexSpecifier,CultureInfo.InvariantCulture,out v);
    }
    private static bool Enemy(uint id)=>id is >=0x40000000 and <0x80000000;
    private static bool Duration(string s,out long ms)
    {
        ms=0;
        if(!double.TryParse(s,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out double d)||
            !double.IsFinite(d)||d<=0||d>60)return false;
        ms=(long)Math.Round(d*1000);return ms>0;
    }
    public static Event? Read(string line,XaiverActSelfStatus.Scope scope,DateTimeOffset received,DateTimeOffset context)
    {
        if(!Supported(scope.Territory)||line.Length is <16 or >4096)return null;
        var f=line.Split('|');
        if(f.Length<7||!DateTimeOffset.TryParseExact(f[1],Dates,CultureInfo.InvariantCulture,DateTimeStyles.None,out var at)||
            at<scope.ValidSince||at<context||received-at>Lifetime||at-received>TimeSpan.FromMilliseconds(250))return null;
        switch(f[0])
        {
            case "20" when f.Length>=14:
                if(Hex(f[2],out uint source)&&Enemy(source)&&Hex(f[4],out uint aid)&&
                    XaiverPhaseEvidenceCapture.AidAllowed(scope.Territory,aid)&&Hex(f[6],out uint target)&&Duration(f[8],out long ms))
                    return new(Kind.Cast,at,source,target,aid,DurationMs:ms);
                break;
            case "21" or "22" when f.Length>=54:
                // Only index zero represents an announcement once per sequence. More than one
                // announcement is never interpreted as damage, a hit count or all recipients.
                if(Hex(f[2],out source)&&Enemy(source)&&Hex(f[4],out aid)&&
                    XaiverPhaseEvidenceCapture.AidAllowed(scope.Territory,aid)&&Hex(f[44],out uint seq)&&seq!=0&&
                    uint.TryParse(f[45],NumberStyles.None,CultureInfo.InvariantCulture,out uint idx)&&idx==0&&
                    uint.TryParse(f[46],NumberStyles.None,CultureInfo.InvariantCulture,out uint count)&&count is >=1 and <=64)
                    return new(Kind.EffectAnnouncement,at,source,0,aid,Sequence:seq);
                break;
            case "26" or "30" when scope.Territory==1321&&f.Length>=10:
                if(Hex(f[2],out uint sid)&&sid is 4729 or 4727 or 1957&&Hex(f[5],out source)&&
                    Hex(f[7],out target)&&target!=0&&target!=0xE0000000)
                    return new(f[0]=="26"?Kind.StatusGain:Kind.StatusLose,at,source,target,sid);
                break;
            case "27" when scope.Territory==1321&&f.Length>=10:
                if(Hex(f[2],out target)&&XaiverActSelfStatus.IsPlayerId(target)&&Hex(f[6],out uint marker)&&marker==305)
                    return new(Kind.HeadMarker,at,0,target,marker);
                break;
            case "257" when scope.Territory==1321&&f.Length>=8:
                if(Hex(f[2],out uint instance)&&instance>=0x80000000&&instance<0xE0000000&&
                    Hex(f[3],out uint flags)&&flags is 0x00020001 or 0x00080004&&Hex(f[4],out uint location)&&location==0)
                    return new(Kind.MapEffect,at,0,0,location,flags);
                break;
        }
        return null;
    }
    public static bool Same(Event a,Event b)=>a.Type==b.Type&&a.Source==b.Source&&a.Target==b.Target&&
        a.Id==b.Id&&a.Value==b.Value&&
        (a.Type==Kind.EffectAnnouncement?a.Sequence==b.Sequence:a.At==b.At);
}
