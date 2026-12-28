using XaiverRotation.Engine;

namespace XaiverRotation.SmokeTests;

internal static class XaiverUcobObservedRotationHoldTests
{
    private const uint T=XaiverUcobRaidPreview.Twintania,N=XaiverUcobRaidPreview.Nael,B=XaiverUcobRaidPreview.Bahamut;
    private const long Pull=100_000;
    private static void Check(bool ok,string label)
    { if(!ok)throw new Exception("UCoB ordinary mode transition: "+label); }
    private static XaiverUcobActor Live(ulong id,uint oid)=>new(id,oid,true,false,0,-1);
    private static XaiverUcobActor Dead(ulong id,uint oid)=>new(id,oid,false,true,0,-1);
    private static XaiverUcobActor Hidden()=>new(13,B,false,false,0,-1);
    private static XaiverUcobActor Golden(ulong actor,long onset,bool native=true,uint cast=9964,long castLength=6000)
        =>new(actor,B,true,false,cast,onset,NativeCastLength:castLength,NativeActionCast:native);
    private sealed class Fixture(uint job,bool nativeOctet=true)
    {
        internal readonly XaiverTimelineContext Context=new(77,job,733);
        internal readonly XaiverTimelinePlan Plan=XaiverTimelinePlan.Parse(XaiverTimelinePlan.UcobRaidPreviewSource());
        internal readonly XaiverTimelinePlayback Playback=new();
        internal long Now;
        internal XaiverUcobRotationScope Scope=>new(Context,77,70,280,1234,"eight unique party members");
        internal XaiverUcobRotationWitness? Witness=>Playback.ReadUcobRotationWitness(Context,Now);
        internal void Begin(bool livePermission=false)
        {
            Playback.Load(Plan);Check(Playback.Arm(Context,false,useLiveSkills:livePermission),"actual preview arm");
            Frame(0,[Live(11,T)]);
            Frame(500,[Live(12,N)]);
            Frame(1000,[Live(13,B)]);
            Frame(1500,[new(13,B,true,false,9959,1500,NativeCastLength:4000,NativeActionCast:nativeOctet)]);
            Frame(6000,[Live(21,T),Live(22,N),Hidden()]);
            Frame(6150,[Live(21,T),Live(22,N),Hidden()]);
        }
        internal void Frame(long elapsed,XaiverUcobActor[] actors,bool combat=true,bool cutscene=false,bool status=false)
        {
            Now=Pull+elapsed;Playback.Observe(Context,combat,Now,false,cutscene);
            Playback.ObserveUcobRaid(actors,status,cutscene);Playback.Process();
        }
        internal void Deaths(bool cutscene=true)
            =>Frame(6300,[Dead(21,T),Dead(22,N),Hidden()],!cutscene,cutscene);
        internal void Fade()=>Frame(6450,[],false,true);
        internal void Return(bool native=true,uint cast=9964,ulong actor=13,long length=6000)
            =>Frame(6600,[Golden(actor,6600,native,cast,length)],true,false);
        internal XaiverUcobRotationHoldDecision Pulse(XaiverUcobObservedRotationHold h,
            XaiverFloatingMode mode=XaiverFloatingMode.Auto,bool area=false,bool authorize=true,
            bool active=true,bool combat=true,bool cutscene=false,ulong target=21,ulong selection=0,
            XaiverUcobRotationScope? scope=null,XaiverUcobRotationWitness? witness=null,long? tick=null)
            =>h.Observe(scope??Scope,witness??Witness,mode,area,authorize,active,combat,cutscene,target,selection,tick??Now);
    }

    public static void Run()
    {
        foreach(var job in XaiverRoleLab.Jobs.Where(j=>j.Capability==XaiverJobCapability.ManualStart))
            foreach(var mode in new[]{XaiverFloatingMode.Auto,XaiverFloatingMode.Manual})
            {
                var f=new Fixture(job.Row);f.Begin();
                var h=new XaiverUcobObservedRotationHold();
                Check(f.Witness is {Transition:{Phase:4,AddsDead:false}},"exact P4 witness for every job");
                Check(f.Pulse(h,mode,true)==XaiverUcobRotationHoldDecision.None&&!h.Pending,"active P4 prime only");
                f.Deaths();
                Check(f.Pulse(h,mode,true,combat:false,cutscene:true)==XaiverUcobRotationHoldDecision.Wait&&h.Pending,"actual simultaneous bound adds corpses");
                f.Fade();
                Check(f.Pulse(h,mode,true,active:false,combat:false,cutscene:true,target:0)==XaiverUcobRotationHoldDecision.Wait,"mode remains pending through observed cutscene");
                f.Return();
                Check(f.Witness is {Transition:{Phase:5,GoldenConfirmed:true}},"same native boss Morn Afah");
                Check(f.Pulse(h,mode,true,active:false,target:0,selection:0)==XaiverUcobRotationHoldDecision.Wait,"no selection no resume");
                Check(f.Pulse(h,mode,true,active:false,target:0,selection:999)==XaiverUcobRotationHoldDecision.Wait,"wrong selection no resume");
                Check(f.Pulse(h,mode,true,active:false,target:0,selection:13)==XaiverUcobRotationHoldDecision.Resume&&!h.Pending,"fresh same selected Golden boss resume");
                Check(f.Pulse(h,mode,true,active:false,target:0,selection:13)==XaiverUcobRotationHoldDecision.None,"one handoff only");
            }

        (Fixture,XaiverUcobObservedRotationHold) Primed()
        {
            var f=new Fixture(31);f.Begin();var h=new XaiverUcobObservedRotationHold();f.Pulse(h);return(f,h);
        }
        (Fixture,XaiverUcobObservedRotationHold) Held()
        {
            var (f,h)=Primed();f.Deaths();Check(f.Pulse(h,combat:false,cutscene:true)==XaiverUcobRotationHoldDecision.Wait,"fixture held");return(f,h);
        }

        var (p,ph)=Primed();
        p.Frame(6300,[Live(21,T),Live(22,N),Hidden()],false,true,status:true);
        Check(p.Pulse(ph,combat:false,cutscene:true)==XaiverUcobRotationHoldDecision.None,"status alone not both corpses");
        var (missing,mh)=Primed();missing.Frame(6300,[Dead(21,T),Hidden()],false,true,status:true);
        Check(missing.Pulse(mh,combat:false,cutscene:true)==XaiverUcobRotationHoldDecision.None,"missing add not death");
        var (dup,dh)=Primed();dup.Frame(6300,[Dead(21,T),Dead(23,T),Dead(22,N)],false,true);
        Check(dup.Pulse(dh,combat:false,cutscene:true)==XaiverUcobRotationHoldDecision.None,"duplicate actor not proof");
        var (wrong,wh)=Primed();wrong.Frame(6300,[Dead(99,T),Dead(22,N)],false,true);
        Check(wrong.Pulse(wh,combat:false,cutscene:true)==XaiverUcobRotationHoldDecision.None,"different corpse not proof");
        var (gap,gh)=Primed();gap.Frame(7000,[Dead(21,T),Dead(22,N)],false,true);
        Check(gap.Pulse(gh,combat:false,cutscene:true)==XaiverUcobRotationHoldDecision.None,"lost observation continuity");
        var nonNative=new Fixture(31,false);nonNative.Begin();Check(nonNative.Witness==null,"non-native Grand Octet no permission");
        var noActualLoop=new Fixture(31);noActualLoop.Begin();var idle=new XaiverUcobObservedRotationHold();
        noActualLoop.Pulse(idle,active:false);noActualLoop.Deaths();
        Check(noActualLoop.Pulse(idle,active:false,combat:false,cutscene:true)==XaiverUcobRotationHoldDecision.None,"mere selected mode not prior active loop");
        var (off,oh)=Primed();off.Deaths();
        Check(off.Pulse(oh,XaiverFloatingMode.Off,combat:false,cutscene:true)==XaiverUcobRotationHoldDecision.None,"disabled before transition");
        var (roster,rh)=Primed();roster.Frame(6200,[Live(21,T),Live(22,N),Hidden()]);
        roster.Pulse(rh,scope:roster.Scope with{Roster="replacement"});roster.Pulse(rh);
        roster.Deaths();Check(roster.Pulse(rh,combat:false,cutscene:true)==XaiverUcobRotationHoldDecision.None,"roster change cannot re-prime same pull");

        foreach(var invalid in new[]{"manual stop","death","job setting off","duty completed","wipe","control closed","post-combat stop option","new mode","new area","actor","duty","roster","plan replaced","native return cast","later cast","wrong boss","cast length","late sample","clock rollback"})
        {
            var (f,h)=Held();XaiverUcobRotationHoldDecision result;
            switch(invalid)
            {
                case "manual stop": h.Reset();result=f.Pulse(h,mode:XaiverFloatingMode.Off);Check(result==XaiverUcobRotationHoldDecision.None&&!h.Pending,invalid);continue;
                case "new mode":result=f.Pulse(h,mode:XaiverFloatingMode.Manual);break;
                case "new area":result=f.Pulse(h,area:true);break;
                case "actor":result=f.Pulse(h,scope:f.Scope with{Context=f.Context with{Actor=88}});break;
                case "duty":result=f.Pulse(h,scope:f.Scope with{Duty=281});break;
                case "roster":result=f.Pulse(h,scope:f.Scope with{Roster="other"});break;
                case "plan replaced":f.Playback.Load(XaiverTimelinePlan.Parse(XaiverTimelinePlan.UcobRaidPreviewSource()));
                    result=f.Pulse(h);break;
                case "native return cast":f.Fade();f.Return(native:false);result=f.Pulse(h);break;
                case "later cast":f.Fade();f.Return(cast:9962);result=f.Pulse(h);break;
                case "wrong boss":f.Fade();f.Return(actor:99);result=f.Pulse(h);break;
                case "cast length":f.Fade();f.Return(length:4000);result=f.Pulse(h);break;
                case "late sample":result=f.Pulse(h,tick:f.Now+90_001);break;
                case "clock rollback":result=f.Pulse(h,tick:f.Now-1);break;
                default:result=f.Pulse(h,authorize:false);break;
            }
            Check(result==XaiverUcobRotationHoldDecision.Stop&&!h.Pending,invalid);
        }
        Console.WriteLine("PASS: actual UCoB preview native transition witness + 21 jobs × 2 mode handoffs, conservative death/source/authority/cutscene and stale/identity rejection; no new start/skill or target receipt.");
    }
}
