using System.Text.Json.Nodes;
using XaiverRotation.Engine;
internal static class XaiverUwuTypedReplay
{
    public static (XaiverTimelinePlayback Playback,XaiverTimelineContext Context,long Tick,XaiverUcobGigaflareLease? Lease)
        Build(ulong actor,uint job,ulong boss,int round=1,bool consent=true,string scenario="",int downtime=10,XaiverTimelinePlan? providedPlan=null)
    {
        var draft=XaiverTimelineDraft.NewPtl();draft.Root["Meta"]!["TerritoryId"]=777;
        var group=(JsonArray)draft.Root["Entries"]![0]!["EntryGroup"]!["Actions"]!;
        foreach(int n in new[]{1,2})
        {
            var action=new JsonObject();XaiverTimelineDraft.ConfigurePartyMitigation(action,n,777);
            action["Enabled"]=true;group.Add(action);
        }
        var pb=new XaiverTimelinePlayback();pb.Load(providedPlan??draft.Validate());var ctx=new XaiverTimelineContext(actor,job,777);
        if(!pb.Arm(ctx,false,useLiveSkills:consent))throw new Exception("UWU manual arm");
        long t=0;const long epoch=100000;
        const uint G=XaiverUwuRaidPreview.Garuda,I=XaiverUwuRaidPreview.Ifrit,T=XaiverUwuRaidPreview.Titan,U=XaiverUwuRaidPreview.Ultima;
        XaiverUwuActor A(ulong id,uint oid,bool targetable=true,uint hp=100,uint cast=0,long onset=-1,long length=0,ulong? victim=null)
            =>new(id,oid,targetable,hp==0,hp,cast,onset,NativeCastLength:length,NativeCastTarget:victim??id);
        void Frame(params XaiverUwuActor[] a){pb.Observe(ctx,true,epoch+t);pb.ObserveUwuRaid(a);pb.Process();t+=100;}
        void Hold(XaiverUwuActor a,int frames){for(int n=0;n<frames;n++)Frame(a);}
        void Cast(uint cast,int frames,int length,bool selectable=true)
        {long onset=t;Hold(A(boss,U,selectable,cast:cast,onset:onset,length:length),frames);}
        (XaiverTimelinePlayback,XaiverTimelineContext,long,XaiverUcobGigaflareLease?) Result()
        {long tick=epoch+t-100;return(pb,ctx,tick,pb.PartyRaidwideLease(actor,job,tick));}
        Frame(A(1010,G));Frame(A(1010,G,false,0),A(1011,I,cast:11102,onset:t,length:3000));
        Frame(A(1011,I,false,0),A(1012,T,cast:11517,onset:t,length:3000));
        long begin=t;
        Frame(A(1012,T,false,0),A(boss,U,scenario=="nohide",cast:11147,onset:begin,length:5000));
        Hold(A(boss,U,scenario=="nohide",cast:11147,onset:begin,length:5000),49);
        Hold(A(boss,U,scenario=="nohide"),downtime);
        Frame(A(boss,U));
        if(scenario=="gap")t+=900;
        if(scenario=="clone"){Frame(A(boss,U),A(boss+1,U));}
        if(scenario=="missing"){Frame();}
        if(scenario=="wrongactor"){Frame(A(boss+1,U));}
        long first=t;
        var purge=A(boss,U,cast:11143,onset:scenario=="late"?first-1200:first,length:scenario=="duration"?3000:4000,
            victim:scenario=="target"?999ul:boss);
        if(scenario=="cancel")
        {Frame(purge);Frame(A(boss,U));Hold(purge,12);return Result();}
        Hold(purge,13);
        if(scenario=="death")
        {pb.Observe(ctx,true,epoch+t,true);return(pb,ctx,epoch+t,pb.PartyRaidwideLease(actor,job,epoch+t));}
        if(round==1)return Result();
        var firstLease=pb.PartyRaidwideLease(actor,job,epoch+t-100);
        if(firstLease.HasValue && !pb.CompletePartyRaidwideLease(firstLease.Value,epoch+t-100))
            throw new Exception("First UWU acceptance did not retire");
        Hold(purge,27);Frame(A(boss,U));
        if(scenario!="skippredation")
        {
            Cast(11126,30,3000);Frame(A(boss,U));Hold(A(boss,U,false),downtime);Frame(A(boss,U));
        }
        if(scenario=="cancelvisual")
        {Cast(11596,1,3000);Frame(A(boss,U));}
        else Cast(11596,30,3000);
        Frame(A(boss,U));Hold(A(boss,U,false),downtime);Frame(A(boss,U));
        long second=t;var purge2=A(boss,U,cast:11143,onset:second,length:4000);
        Hold(purge2,13);
        if(round==2)return Result();
        Hold(purge2,27);Frame(A(boss,U));Cast(11597,30,3000);Frame(A(boss,U));Hold(A(boss,U,false),downtime);
        Cast(11143,13,4000,false);return Result();
    }
}
