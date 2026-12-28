using System.Text.Json;
using XaiverRotation.Engine;
using C=XaiverRotation.Engine.XaiverPhaseEvidenceCapture;

internal static class ActPhaseEvidenceSmoke
{
    const uint Self=0x10001234,Boss=0x40001234,Wrong=0x40001235;
    const ulong LocalObject=900000000001,BossObject=700000000001;
    static readonly DateTimeOffset Time=new(2026,12,28,11,0,0,TimeSpan.Zero);
    static string At(int ms)=>Time.AddMilliseconds(ms).ToString("yyyy-MM-dd'T'HH:mm:ss.fffffffzzz");
    static byte[] Env(string line)=>JsonSerializer.SerializeToUtf8Bytes(new{type="LogLine",rawLine=line});
    static byte[] Zone(uint zoneID)=>JsonSerializer.SerializeToUtf8Bytes(new{type="ChangeZone",zoneID});
    static byte[] Actor(uint charID)=>JsonSerializer.SerializeToUtf8Bytes(new{type="ChangePrimaryPlayer",charID});
    static string Cast(int at,uint source,uint aid,uint target,double seconds)=>
        $"20|{At(at)}|{source:X8}|private_name|{aid:X}|private_skill|{target:X8}|private_target|{seconds.ToString(System.Globalization.CultureInfo.InvariantCulture)}|1|2|3|4|hash";
    static string Map(int at,string flags,string location="00")=>$"257|{At(at)}|800375A9|{flags}|{location}|00|0000|hash";
    static string Effect(int at,int index,uint seq)
    {
        var f=Enumerable.Repeat("0",55).ToArray();f[0]="22";f[1]=At(at);f[2]=Boss.ToString("X8");f[4]=45941.ToString("X");
        f[44]=seq.ToString("X");f[45]=index.ToString();f[46]="8";return string.Join('|',f);
    }
    static void Check(bool value,string why){if(!value)throw new InvalidOperationException(why);}
    static C.Party[] Party()=>Enumerable.Range(0,8).Select(i=>new C.Party(LocalObject+(ulong)i,Self+(uint)i,Self+(uint)i,
        i==0?19u:i==1?32u:24u,true,true,[])).ToArray();
    static C.Actor Native(bool combat,uint aid=0,long progress=0,ulong target=0)=>new(BossObject,Boss,0x4ADF,
        true,true,combat,true,aid!=0,aid,true,false,false,target,progress,aid==0?0:5000,[]);
    internal static void Run()
    {
        var scope=new XaiverActSelfStatus.Scope(Self,1321,Time);
        var session=new XaiverActLiveSession.Events(Time);
        void Feed(byte[] b,int at,XaiverActSelfStatus.Scope? local)=>Check(session.Accept(b,Time.AddMilliseconds(at),local),"envelope");
        Feed(Zone(1321),0,scope);
        Feed(Env(Cast(50,Boss,45956,Self,5)),50,scope);
        Check(session.Snapshot.PhaseEvents is null,"No ACT primary");
        Feed(Actor(Self+1),50,scope);
        Feed(Env(Cast(100,Boss,45956,Self,5)),100,scope);
        Check(session.Snapshot.PhaseEvents is null,"Different player");
        Feed(Actor(Self),100,scope);
        Feed(Env(Map(200,"00020001")),200,scope with{Territory=1323});
        Check(session.Snapshot.PhaseEvents is null,"Different territory");
        Feed(Env(Map(900,"00020001","01")),900,scope);
        Feed(Env(Map(900,"00000001")),900,scope);
        Feed(Env(Cast(900,Boss,99999,Self,5)),900,scope);
        Check(session.Snapshot.PhaseEvents is null,"Unknown map location, flags or skill rejected");
        var c=new C();long tick=10000;
        Check(c.Prepare(1321,1069,LocalObject,true,false,tick),"Prepare only");
        c.Observe(new(tick,1321,1069,LocalObject,true,false,false,Party(),[Native(false)]));
        tick+=80;c.Observe(new(tick,1321,1069,LocalObject,true,true,false,Party(),[Native(true)]));
        c.ObserveAct(tick,Time.AddMilliseconds(1000),session.Snapshot);
        tick+=80;
        c.Observe(new(tick,1321,1069,LocalObject,true,true,false,Party(),[Native(true,45956,target:LocalObject)]));
        Feed(Env(Cast(1080,Boss,45956,Self,5)),1080,scope);
        c.ObserveAct(tick,Time.AddMilliseconds(1080),session.Snapshot);
        Check(c.ActCorroborated==1&&c.ActCount==2,"Same native actor+aid+time+duration+target produces one corroborated row");
        Feed(Env(Cast(1080,Boss,45956,Self,5)),1100,scope);
        c.ObserveAct(tick,Time.AddMilliseconds(1100),session.Snapshot);
        Check(c.ActCount==2,"Duplicate packet not second evidence");
        Feed(Env(Cast(1110,Wrong,45956,Self,5)),1110,scope);
        Feed(Env(Cast(1120,Boss,45956,Self+1,5)),1120,scope);
        c.ObserveAct(tick,Time.AddMilliseconds(1120),session.Snapshot);
        Check(c.ActCorroborated==1,"Unknown caster and mismatched target not corroborated");
        Feed(Env(Map(1130,"00020001")),1130,scope);
        Feed(Env(Effect(1140,0,0xDE1F)),1140,scope);
        Feed(Env(Effect(1142,1,0xDE1F)),1142,scope);
        Feed(Env(Effect(1142,0,0xDE1F)),1142,scope);
        Feed(Env($"27|{At(1150)}|{Self:X8}|private|0000|0000|0131|0000|0000|0000|hash"),1150,scope);
        Feed(Env($"26|{At(1160)}|1279|private|15.0|{Boss:X8}|private|{Self:X8}|private|00|100|100|hash"),1160,scope);
        c.ObserveAct(tick,Time.AddMilliseconds(1160),session.Snapshot);
        var report=JsonSerializer.Deserialize<C.Report>(c.Export())!;
        Check(report.Schema==2&&report.ActRows is not null,"Optional versioned report");
        var proof=report.ActRows!;
        Check(proof.Count(r=>r.Event==C.ActKind.MapEffect)==1&&proof.Single(r=>r.Event==C.ActKind.MapEffect).Value==0x00020001,"Exact map signal, not phase authority");
        Check(proof.Count(r=>r.Event==C.ActKind.EffectAnnouncement)==1,"One announcement per sequence, not eight hits");
        Check(proof.Count(r=>r.Event==C.ActKind.HeadMarker)==1&&proof.Count(r=>r.Event==C.ActKind.StatusGain)==1,"Target bound by native party tokens");
        Check(proof.Single(r=>r.Event==C.ActKind.CastCorroborated).TargetAgrees==true,"Cross-source target agreed");
        Check(!c.Export().Contains("private")&&!c.Export().Contains(Self.ToString())&&!c.Export().Contains(Boss.ToString())&&
            !c.Export().Contains(BossObject.ToString())&&!c.Export().Contains("800375A9"),"Raw IDs/names/map instance not exported");
        Feed(Env(Map(2000,"00080004")),6000,scope);
        Check(session.Snapshot.PhaseEvents is null,"Delayed event ignored");
        c.ObserveAct(tick,Time.AddMilliseconds(6000),null);
        Check(c.State==C.CaptureState.Recording,"ACT absent does not stop native capture");
        c.Stop(C.StopReason.Wipe);
        var old=c.ActCount;c.ObserveAct(tick,Time.AddMilliseconds(6100),session.Snapshot);
        Check(c.ActCount==old,"Stopped capture immutable");
        Feed(Zone(1323),6200,scope);
        Check(session.Snapshot.PhaseEvents is null,"Zone change invalidates stream");
        Check(c.Prepare(1321,1069,LocalObject,true,false,tick+5000)&&c.ActCount==0,"Next pull isolates prior evidence");
        Check(!c.Export().Contains("ActRows"),"No ACT evidence preserves previous report shape");
        Console.WriteLine("PASS: ACT optional high-end evidence; scoped numeric events, same-caster dual corroboration, dedup, stale/zone/wipe, no phase/skill authority.");
    }
}
