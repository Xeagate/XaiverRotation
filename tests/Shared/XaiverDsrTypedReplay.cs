using System.Text.Json.Nodes;
using XaiverRotation.Engine;
internal static class XaiverDsrTypedReplay
{
    public static XaiverTimelinePlan BuiltIn()
    {
        var d=XaiverUltimateTimelines.CreateFullDraft(XaiverUltimateTimelines.Encounters.Single(e=>e.Territory==968));
        var row=d.Root["Entries"]!.AsArray().OfType<JsonObject>().Single(e=>e["xaiverUltimateCue"]!["line"]!.GetValue<int>()==19);
        row["EntryGroup"]!["Actions"]!.AsArray().OfType<JsonObject>().Single(a=>XaiverTimelineDraft.Text(a,"Type")=="partyMitigationByJob")["Enabled"]=true;
        return d.Validate();
    }
    public static (XaiverTimelinePlayback Playback,XaiverTimelineContext Context,long Tick,XaiverUcobGigaflareLease? Lease)
        Build(ulong actor,uint job,ulong boss,int delay=10,bool consent=true,string scenario="",XaiverTimelinePlan? providedPlan=null,XaiverTimelinePlayback? providedPlayback=null)
    {
        var pb=providedPlayback??new XaiverTimelinePlayback();pb.Load(providedPlan??BuiltIn());var ctx=new XaiverTimelineContext(actor,job,968);
        if(!pb.Arm(ctx,false,useLiveSkills:consent))throw new Exception("DSR arm");
        long t=0;const long epoch=100000;const uint oid=XaiverDsrRaidPreview.Adelphel;
        XaiverDsrActor A(bool combat=true,uint cast=0,long onset=-1,long length=0,ulong? target=null,ulong? id=null,uint hp=100,uint baseId=oid,bool dead=false,bool targetable=true,bool valid=true)
            =>new(id??boss,baseId,dead,cast,onset,Targetable:targetable,NativeSnapshot:true,Hp:hp,MaxHp:100,IsCasting:cast!=0,NativeCombat:combat,NativeCastLength:length,NativeCastTarget:target??boss,NativeSampleValid:valid);
        XaiverDsrActor G(bool combat=true)=>A(combat:combat,id:boss+100,baseId:XaiverDsrRaidPreview.Grinnaux);
        XaiverDsrActor C()=>A(id:boss+200,baseId:XaiverDsrRaidPreview.Charibert,targetable:false);
        void Prep(long at,params XaiverDsrActor[] a){pb.Observe(ctx,false,epoch+at);pb.ObserveDsrPrepull(a,epoch+at,false);}
        void Frame(params XaiverDsrActor[] a){pb.Observe(ctx,true,epoch+t);pb.ObserveDsrRaid(a,false);pb.Process();t+=100;}
        if(scenario!="noprep")
        {
            var pre=A(combat:scenario=="combatpre",hp:scenario=="notfull"?99u:100u,cast:scenario=="precast"?25300u:0u);
            var g=G(false);
            long edge=scenario=="stale"?-900:-100;
            Prep(edge-100,pre,g,C());
            if(scenario!="oneprep")Prep(edge,pre,g,C());
            if(scenario=="preclone")Prep(-50,pre,g,pre with {Id=boss+1});
            if(scenario=="premissing")Prep(-50,pre);
            if(scenario=="prehidden")Prep(-50,pre,g with {Targetable=false});
            if(scenario=="charibert")Prep(-50,pre,g,C() with {Targetable=true});
        }
        Frame(A(combat:scenario!="nocombatflag",id:scenario=="actor"?boss+1:null,cast:scenario=="latecast"?25300u:0u),G(scenario!="othernocombat"),C());
        for(int i=0;i<delay;i++)Frame(A(),G(),C());
        if(scenario=="gap")t+=600;
        if(scenario=="missing")Frame(A());
        if(scenario=="clone")Frame(A(),G(),A(id:boss+1));
        if(scenario=="othernew")Frame(A(),G() with {Id=boss+101});
        if(scenario=="phase")Frame(A(),G(),A(id:boss+1,baseId:XaiverDsrRaidPreview.Thordan));
        if(scenario=="bossdead")Frame(A(dead:true),G());
        if(scenario=="otherdead")Frame(A(),G() with {Dead=true});
        if(scenario=="hidden")Frame(A(targetable:false),G());
        if(scenario=="invalidsample")Frame(A(valid:false),G());
        if(scenario=="othercast")Frame(A(cast:25296,onset:t,length:4000),G());
        if(scenario=="grinnauxcast")Frame(A(),G() with {Cast=25308,IsCasting=true,NativeCastLength=4000,CastOnset=t});
        var st=t;var live=A(cast:25300,onset:st,length:scenario=="duration"?5000:4000,target:scenario=="target"?999ul:boss);
        if(scenario=="cancel"){Frame(live,G());Frame(A(),G());}
        for(int i=0;i<10;i++)Frame(live,G(),C());
        if(scenario=="later"){for(int i=10;i<40;i++)Frame(live,G());Frame(A(),G());st=t;for(int i=0;i<10;i++)Frame(A(cast:25300,onset:st,length:4000),G());}
        if(scenario=="wipe"){pb.Observe(ctx,false,epoch+t);return(pb,ctx,epoch+t,pb.PartyRaidwideLease(actor,job,epoch+t));}
        if(scenario=="death"){pb.Observe(ctx,true,epoch+t,true);return(pb,ctx,epoch+t,pb.PartyRaidwideLease(actor,job,epoch+t));}
        long tick=epoch+t-100;return(pb,ctx,tick,pb.PartyRaidwideLease(actor,job,tick));
    }
}
