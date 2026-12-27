using System.Text.Json.Nodes;
using XaiverRotation.Engine;
internal static class XaiverFruTypedReplay
{
    public static (XaiverTimelinePlayback Playback,XaiverTimelineContext Context,long Tick,XaiverUcobGigaflareLease? Lease)
        Build(ulong actor,uint job,ulong boss,int downtime=10,bool consent=true,string scenario="",XaiverTimelinePlan? providedPlan=null,XaiverTimelinePlayback? providedPlayback=null)
    {
        var draft=XaiverUltimateTimelines.CreateFullDraft(XaiverUltimateTimelines.Encounters.Single(e=>e.Territory==1238));
        var row=draft.Root["Entries"]!.AsArray().OfType<JsonObject>().Single(e=>e["xaiverUltimateCue"]!["line"]!.GetValue<int>()==41);
        row["EntryGroup"]!["Actions"]!.AsArray().OfType<JsonObject>().Single(a=>XaiverTimelineDraft.Text(a,"Type")=="partyMitigationByJob")["Enabled"]=true;
        var pb=providedPlayback??new XaiverTimelinePlayback();pb.Load(providedPlan??draft.Validate());var ctx=new XaiverTimelineContext(actor,job,1238);
        if(!pb.Arm(ctx,false,useLiveSkills:consent))throw new Exception("FRU arm");
        long t=0;const long epoch=100000;const uint oid=XaiverFruRaidPreview.Fatebreaker;
        XaiverFruActor A(uint cast=0,long onset=-1,long length=0,bool targetable=true,ulong? target=null,ulong? id=null,bool dead=false,uint baseId=oid)
            =>new(id??boss,baseId,targetable,dead,cast,onset,Hp:dead?0u:100u,NativeCastLength:length,NativeCastTarget:target??boss);
        void Frame(params XaiverFruActor[] a){pb.Observe(ctx,true,epoch+t);pb.ObserveFruRaid(a,false);pb.Process();t+=100;}
        void Idle(int frames){for(int i=0;i<frames;i++)Frame(A());}
        void Cast(uint aid,int ms,ulong? target=null,bool cancel=false)
        {var start=t;for(int i=0;i<(cancel?5:ms/100);i++)Frame(A(aid,start,ms,target:target));Frame(A());}
        Idle(4);
        if(scenario!="skip")Cast(downtime<10?40148u:40144u,6500,cancel:scenario=="cancelpre");
        Cast(40168,5000,target:actor);
        if(scenario=="early"){var s=t;Frame(A(40170,s,5000));}
        Cast(downtime<10?40155u:40154u,4000);
        if(scenario=="invalidsample")Frame(A() with { NativeSampleValid=false });
        if(scenario=="bossdead")Frame(A(dead:true));
        if(scenario=="branchskip")Frame(A(40140,t,9000));
        if(scenario=="gap")t+=600;
        if(scenario=="missing")Frame();
        if(scenario=="clone")Frame(A(targetable:false),A(targetable:false,id:boss+1));
        if(scenario=="otherphase")Frame(A(targetable:false),A(id:boss+1,baseId:XaiverFruRaidPreview.ShivaP2));
        for(int i=0;i<downtime;i++)Frame(A(targetable:scenario=="nohide",id:scenario=="actor"?boss+1:null));
        Idle(10);
        var st=t;var live=A(40170,st,scenario=="duration"?6000:5000,target:scenario=="target"?999ul:boss);
        if(scenario=="wrongcast")Frame(A(40137,st,9000));
        if(scenario=="cancel"){Frame(live);Frame(A());}
        for(int i=0;i<17;i++)Frame(live);
        if(scenario=="later")
        {for(int i=17;i<50;i++)Frame(live);Frame(A());Cast(40137,9000);st=t;for(int i=0;i<17;i++)Frame(A(40170,st,5000));}
        if(scenario=="wipe"){pb.Observe(ctx,false,epoch+t);return(pb,ctx,epoch+t,pb.PartyRaidwideLease(actor,job,epoch+t));}
        if(scenario=="death"){pb.Observe(ctx,true,epoch+t,true);return(pb,ctx,epoch+t,pb.PartyRaidwideLease(actor,job,epoch+t));}
        long tick=epoch+t-100;return(pb,ctx,tick,pb.PartyRaidwideLease(actor,job,tick));
    }
}
