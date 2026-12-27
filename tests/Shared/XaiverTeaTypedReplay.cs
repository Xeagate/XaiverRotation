using System.Text.Json.Nodes;
using XaiverRotation.Engine;
internal static class XaiverTeaTypedReplay
{
    public static XaiverTimelinePlan BuiltIn()
    {
        var d=XaiverUltimateTimelines.CreateFullDraft(XaiverUltimateTimelines.Encounters.Single(e=>e.Territory==887));
        var row=d.Root["Entries"]!.AsArray().OfType<JsonObject>().Single(e=>e["xaiverUltimateCue"]!["line"]!.GetValue<int>()==12);
        row["EntryGroup"]!["Actions"]!.AsArray().OfType<JsonObject>().Single(a=>XaiverTimelineDraft.Text(a,"Type")=="partyMitigationByJob")["Enabled"]=true;
        return d.Validate();
    }

    public static (XaiverTimelinePlayback Playback,XaiverTimelineContext Context,long Tick,XaiverUcobGigaflareLease? Lease)
        Build(ulong actor,uint job,ulong boss,int delay=10,bool consent=true,string scenario="",XaiverTimelinePlan? providedPlan=null,XaiverTimelinePlayback? providedPlayback=null)
    {
        var pb=providedPlayback??new XaiverTimelinePlayback();pb.Load(providedPlan??BuiltIn());var ctx=new XaiverTimelineContext(actor,job,887);
        if(!pb.Arm(ctx,false,useLiveSkills:consent))throw new Exception("TEA arm");
        long t=0;const long epoch=100000;const uint oid=XaiverTeaRaidPreview.LivingLiquid;
        XaiverTeaActor A(bool combat=true,uint cast=0,long onset=-1,long length=0,ulong? target=null,ulong? id=null,uint hp=100,uint baseId=oid,bool dead=false,bool targetable=true,bool valid=true)
            =>new(id??boss,baseId,targetable,dead,hp,100,cast!=0,cast,onset,NativeCombat:combat,NativeCastLength:length,NativeCastTarget:target??boss,NativeSampleValid:valid);
        void Prep(long at,params XaiverTeaActor[] a){pb.Observe(ctx,false,epoch+at);pb.ObserveTeaPrepull(a,epoch+at,false);}
        void Frame(params XaiverTeaActor[] a){pb.Observe(ctx,true,epoch+t);pb.ObserveTeaRaid(a,false);pb.Process();t+=100;}
        if(scenario!="noprep")
        {
            var pre=A(combat:scenario=="combatpre",hp:scenario=="notfull"?99u:100u,cast:scenario=="precast"?18470u:0u);
            long edge=scenario=="stale"?-900:-100;
            Prep(edge-100,pre);
            if(scenario!="oneprep")Prep(edge,pre);
            if(scenario=="preclone")Prep(-50,pre,pre with {Instance=boss+1});
            if(scenario=="premissing")Prep(-50);
        }
        var opening=A(combat:scenario!="nocombatflag",id:scenario=="actor"?boss+1:null,cast:scenario=="latecast"?18470u:0u);
        Frame(opening);
        for(int i=0;i<delay;i++)Frame(A());
        if(scenario=="gap")t+=600;
        if(scenario=="missing")Frame();
        if(scenario=="clone")Frame(A(),A(id:boss+1));
        if(scenario=="hand")Frame(A(),A(id:boss+1,baseId:XaiverTeaRaidPreview.LiquidHand));
        if(scenario=="phase")Frame(A(),A(id:boss+1,baseId:XaiverTeaRaidPreview.BruteJustice));
        if(scenario=="bossdead")Frame(A(dead:true));
        if(scenario=="hidden")Frame(A(targetable:false));
        if(scenario=="invalidsample")Frame(A(valid:false));
        if(scenario=="othercast")Frame(A(cast:18466,onset:t,length:3000));
        var st=t;var live=A(cast:18470,onset:st,length:scenario=="duration"?5000:4000,target:scenario=="target"?999ul:boss);
        if(scenario=="cancel"){Frame(live);Frame(A());}
        for(int i=0;i<10;i++)Frame(live);
        if(scenario=="later")
        {for(int i=10;i<40;i++)Frame(live);Frame(A());Frame(A(id:boss+1,baseId:XaiverTeaRaidPreview.LiquidHand));st=t;for(int i=0;i<10;i++)Frame(A(cast:18470,onset:st,length:4000));}
        if(scenario=="wipe"){pb.Observe(ctx,false,epoch+t);return(pb,ctx,epoch+t,pb.PartyRaidwideLease(actor,job,epoch+t));}
        if(scenario=="death"){pb.Observe(ctx,true,epoch+t,true);return(pb,ctx,epoch+t,pb.PartyRaidwideLease(actor,job,epoch+t));}
        long tick=epoch+t-100;return(pb,ctx,tick,pb.PartyRaidwideLease(actor,job,tick));
    }
}
