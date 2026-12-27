using System.Text.Json.Nodes;
using XaiverRotation.Engine;
namespace XaiverRotation.SmokeTests;

internal static class XaiverUcobGigaflareTypedTests
{
    public static void Run()
    {
        void Assert(bool condition,string msg) { if(!condition) throw new Exception(msg); }
        XaiverTimelineDraft Draft(bool enabled=true,int ordinal=1)
        {
            var draft=XaiverTimelineDraft.NewPtl();
            draft.Root["Meta"]!["TerritoryId"]=733;
            var group=(JsonObject)draft.Root["Entries"]![0]!["EntryGroup"]!;
            var action=new JsonObject();
            XaiverTimelineDraft.ConfigurePartyMitigation(action,ordinal);
            if(enabled)action["Enabled"]=true;
            ((JsonArray)group["Actions"]!).Add(action);
            return draft;
        }
        var disabled=Draft(false);
        Assert(disabled.Validate() is {HasNativeUcobEventIntents:false,HasLiveSkillNodes:false},"Editor default disabled");
        var d=Draft();
        var plan=d.Validate();
        Assert(plan.HasNativeUcobEventIntents && plan.HasLiveSkillNodes && !plan.IsObservedRaidPreview &&
            !plan.CanAutoFollowHints && plan.GigaflareIntents.Single().Ordinal==1 &&
            plan.Preview.All(c=>!c.LiveSkill && c.ActionId!=9942),"Typed does not become nominal skill action");
        Assert(XaiverTimelineDraft.Open(d.ToJson()).Validate().GigaflareIntents.SequenceEqual(plan.GigaflareIntents),"Roundtrip");
        // Reject hidden/dormant mixed execution, wrong scope, nested, false authority.
        void Reject(Action<XaiverTimelineDraft,JsonObject,JsonObject> change)
        {
            var invalid=Draft();var group=(JsonObject)invalid.Root["Entries"]![0]!["EntryGroup"]!;
            var row=(JsonObject)group["Actions"]![1]!;
            change(invalid,group,row);
            try{XaiverTimelinePlan.Parse(invalid.ToJson());throw new Exception("Invalid typed plan accepted");}
            catch(FormatException){}
        }
        foreach(var key in new[]{"Version","TerritoryId","Phase","BossBaseId","ActionId","Ordinal","ExpectedCastMs"})
            Reject((_,_,r)=>r["Event"]![key]=0);
        Reject((_,_,r)=>r["Event"]!["Recipient"]="Self");
        Reject((_,_,r)=>r["Event"]!["NpcNameId"]=8168);
        Reject((_,_,r)=>r["ActionId"]=7535);
        Reject((_,_,r)=>r["Enabled"]="true");
        Reject((_,g,r)=>((JsonArray)g["Actions"]!).Add(r.DeepClone()));
        Reject((x,_,_)=>x.Root["Meta"]!["TerritoryId"]=734);
        Reject((x,_,_)=>x.Root["Anchors"]![0]!["xaiverUltimatePhase"]=4);
        Reject((x,_,_)=>x.Root["xaiverUltimateSource"]=new JsonObject {["kind"]="reference"});
        Reject((x,_,_)=>x.Root["xaiverRaidPreview"]=XaiverUcobRaidPreview.Kind);
        Reject((_,g,_)=>((JsonArray)g["Actions"]!).Add(new JsonObject {["Type"]="queueaction",["ActionId"]=7535,["JobId"]=32,["Enabled"]=false}));
        Reject((_,g,_)=>((JsonArray)g["Actions"]!).Add(new JsonObject {["Type"]="joboptions"}));
        Reject((_,g,_)=>g["Enabled"]=false);
        Reject((x,_,_)=>x.Root["Entries"]![0]!["Enabled"]=false);
        Reject((_,g,_)=>g["Children"]=new JsonArray(new JsonObject {["Type"]="delay",["DelayMs"]=1}));
        const uint T=XaiverUcobRaidPreview.Twintania,N=XaiverUcobRaidPreview.Nael,B=XaiverUcobRaidPreview.Bahamut;
        XaiverUcobActor Actor(ulong id,uint oid,uint cast=0,long start=-1,long duration=0)=>new(id,oid,true,false,cast,start,NativeCastLength:duration);
        uint[] jobs=[19,20,21,22,23,24,25,27,28,30,31,32,33,34,35,37,38,39,40,41,42];
        foreach(uint job in jobs)
        foreach(bool consent in new[]{false,true})
        {
            var pb=new XaiverTimelinePlayback();pb.Load(plan);
            var ctx=new XaiverTimelineContext(100,job,733);
            Assert(pb.Arm(ctx,false,useLiveSkills:consent),"Manual opt in only");
            long elapsed=0,baseTick=123456;
            void Frame(params XaiverUcobActor[] actors)
            {
                pb.Observe(ctx,true,baseTick+elapsed);pb.ObserveUcobRaid(actors,false,false);pb.Process();
                Assert(pb.NextLiveSkill() is null,"Never enter generic executor queue");elapsed+=100;
            }
            Frame(Actor(10,T));Frame(Actor(11,N));Frame(Actor(12,B));
            var start=elapsed;
            var native=Actor(12,B,9942,start,6000);
            while(elapsed-start<1100)Frame(native);
            long tick=baseTick+elapsed-100;
            var lease=pb.GigaflareLease(100,job,tick);
            Assert(lease.HasValue==(consent && job!=24),"Only manual consent accepts lease in time window; Lv70 WHM has no legal group action");
            Assert(pb.GigaflareLease(999,job,tick) is null && pb.GigaflareLease(100,99,tick) is null &&
                pb.GigaflareLease(100,job,tick+251) is null,"Wrong actor/job, stale sample blocked");
            if(lease.HasValue)
            {
                Assert(lease.Value.Boss==12 && lease.Value.Ordinal==1 && lease.Value.StartedAt==baseTick+start,"Bound exact native");
                Assert(pb.CompleteGigaflareLease(lease.Value,tick),"Accept owner once");
                Assert(!pb.CompleteGigaflareLease(lease.Value,tick),"No duplicate accepted");
                Frame(native);
                Assert(pb.GigaflareLease(100,job,baseTick+elapsed-100) is null,"No second same event");
            }
            while(elapsed-start<6000)Frame(native);
            Frame(Actor(12,B));
            var second=elapsed;
            while(elapsed-second<1100)Frame(Actor(12,B,9942,second,6000));
            Assert(pb.GigaflareLease(100,job,baseTick+elapsed-100) is null,"Not configured round2");
            pb.OnDutyWipe(false);
            Assert(pb.GigaflareLease(100,job,baseTick+elapsed) is null,"Wipe clears");
        }
        // All four explicit native ordinals remain independent despite
        // real trio downtime. A prior accepted ordinal never reserves a later one.
        foreach(int delay in new[]{0,7000})
        {
            var all=Draft();
            for(int i=2;i<=4;i++)
            {
                var action=new JsonObject();
                XaiverTimelineDraft.ConfigurePartyMitigation(action,i);
                action["Enabled"]=true;
                ((JsonArray)all.Root["Entries"]![0]!["EntryGroup"]!["Actions"]!).Add(action);
            }
            var pb=new XaiverTimelinePlayback();pb.Load(all.Validate());var ctx=new XaiverTimelineContext(100,32,733);
            Assert(pb.Arm(ctx,false,useLiveSkills:true),"Four round plan");
            long t=0;
            void Frame(XaiverUcobActor a){pb.Observe(ctx,true,10000+t);pb.ObserveUcobRaid([a],false,false);t+=100;}
            Frame(Actor(10,T));Frame(Actor(11,N));Frame(Actor(12,B));
            for(int round=1;round<=4;round++)
            {
                var trio=t;for(int i=0;i<40;i++)Frame(Actor(12,B,(uint)(9953+round),trio,4000));
                for(int i=0;i<10+delay/100;i++)Frame(Actor(12,B) with {Targetable=false});
                Frame(Actor(12,B));var start=t;var cast=Actor(12,B,9942,start,6000);
                while(t-start<1100)Frame(cast);
                var tick=10000+t-100;var lease=pb.GigaflareLease(100,32,tick);
                Assert(lease.HasValue && lease.Value.Ordinal==round && pb.CompleteGigaflareLease(lease.Value,tick),"Native four ordinals after trio");
                while(t-start<6000)Frame(cast);
                Frame(Actor(12,B));
            }
        }
        // Existing PTL nominal offset may not activate lease. Cancellation and
        // death at any point invalidates a pending ticket before adapter query.
        foreach(string bad in new[]{"cancel","death","off","actor","gap"})
        {
            var pb=new XaiverTimelinePlayback();pb.Load(plan);var ctx=new XaiverTimelineContext(100,32,733);
            pb.Arm(ctx,false,useLiveSkills:true);long t=0;
            void Frame(params XaiverUcobActor[] a){pb.Observe(ctx,true,10000+t);pb.ObserveUcobRaid(a,false,false);t+=100;}
            Frame(Actor(10,T));Frame(Actor(11,N));Frame(Actor(12,B));
            long start=t;var cast=Actor(12,B,9942,start,6000);
            while(t-start<1200)Frame(cast);
            Assert(pb.GigaflareLease(100,32,10000+t-100).HasValue,"Initial lease");
            if(bad=="cancel")Frame(Actor(12,B));
            if(bad=="death")pb.Observe(ctx,true,10000+t,true);
            if(bad=="off")pb.CancelLiveSkills("off");
            if(bad=="actor")Frame(cast with {Instance=13});
            if(bad=="gap") {t+=1000;Frame(cast);}
            Assert(pb.GigaflareLease(100,32,10000+t) is null,$"Retire {bad}");
        }
        Console.WriteLine("Typed UCoB 9942 original PTL and lease: opt-in, strict parser, 42 job/consent runs, runtime cancel/epoch and accepted dedup passed.");
    }
}
