using System.Text.Json.Nodes;
using XaiverRotation.Engine;
internal static class XaiverTopTypedReplay
{
    public static (XaiverTimelinePlayback Playback,XaiverTimelineContext Context,long Tick,XaiverUcobGigaflareLease? Lease)
        Build(ulong actor,uint job,ulong boss,int delay=10,bool consent=true,string scenario="",bool enabled=true,XaiverTimelinePlan? providedPlan=null)
    {
        var draft=XaiverTimelineDraft.NewPtl();draft.Root["Meta"]!["TerritoryId"]=1122;
        var row=new JsonObject();XaiverTimelineDraft.ConfigurePartyMitigation(row,1,1122);row["Enabled"]=enabled;
        ((JsonArray)draft.Root["Entries"]![0]!["EntryGroup"]!["Actions"]!).Add(row);
        var ctx=new XaiverTimelineContext(actor,job,1122);var pb=new XaiverTimelinePlayback();pb.Load(providedPlan??draft.Validate());
        if(!pb.Arm(ctx,false,useLiveSkills:consent))throw new Exception("TOP arm");
        long t=0;const long epoch=100000;const uint O=XaiverTopRaidPreview.OmegaP3;
        XaiverTopActor A(bool targetable=true,uint aid=0,long onset=-1,long length=0,ulong? target=null,ulong? id=null,uint oid=O,bool dead=false,uint hp=100)
            =>new(id??boss,oid,targetable,aid,onset,Dead:dead,NativeCastLength:length,NativeCastTarget:target??boss,Hp:hp);
        void Frame(params XaiverTopActor[] a){pb.Observe(ctx,true,epoch+t);pb.ObserveTopRaid(a);pb.Process();t+=100;}
        for(int i=0;i<delay;i++)Frame();
        if(scenario!="nohide")Frame(A(false));
        if(scenario=="gap")t+=600;
        if(scenario=="missing")Frame();
        if(scenario=="clone")Frame(A(false),A(false,id:boss+1));
        if(scenario=="actor")Frame(A(false,id:boss+1));
        if(scenario=="wrongphase")Frame(A(true,oid:XaiverTopRaidPreview.OmegaP5));
        if(scenario!="late")Frame(A());
        for(int i=0;i<delay;i++)if(scenario!="late")Frame(A());
        long cast=t;
        var live=A(true,31573,scenario=="lateonset"?cast-1200:cast,scenario=="duration"?4000:5000,scenario=="target"?999ul:boss);
        if(scenario=="cancel"){Frame(live);Frame(A());}
        if(scenario=="unknown")Frame(A( true,31588,cast,8000));
        if(scenario=="deadboss")Frame(A(dead:true,hp:0));
        for(int i=0;i<17;i++)Frame(live);
        if(scenario=="death"){pb.Observe(ctx,true,epoch+t,true);return(pb,ctx,epoch+t,pb.PartyRaidwideLease(actor,job,epoch+t));}
        if(scenario=="latecompletion"){for(int i=17;i<50;i++)Frame(live);Frame(A());Frame(A(true,31573,t,5000));}
        long tick=epoch+t-100;return(pb,ctx,tick,pb.PartyRaidwideLease(actor,job,tick));
    }
}
