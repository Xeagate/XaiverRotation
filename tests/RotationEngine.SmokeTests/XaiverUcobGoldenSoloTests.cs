using XaiverRotation.Engine;

namespace XaiverRotation.SmokeTests;

internal static class XaiverUcobGoldenSoloTests
{
    public static void Run()
    {
        const ulong self=9, other=10, twin=101, nael=102, baha=103;
        const uint T=XaiverUcobRaidPreview.Twintania,N=XaiverUcobRaidPreview.Nael,B=XaiverUcobRaidPreview.Bahamut;
        void Check(bool ok, string message) { if(!ok) throw new Exception(message); }
        var a=new XaiverRaidMitigationAssignment(5,9962,3,3638,XaiverRaidMitigationRecipient.Self);
        Check(XaiverUcobDrkMitigation.Allowed(a) && XaiverUcobDrkMitigation.Allowed(a with {Ordinal=2}) && !XaiverUcobDrkMitigation.Allowed(a with {Ordinal=1}) &&
            !XaiverUcobDrkMitigation.Allowed(a with {Ordinal=4}) && !XaiverUcobDrkMitigation.Allowed(a with {Action=7393}) &&
            !XaiverUcobDrkMitigation.Allowed(a with {Recipient=XaiverRaidMitigationRecipient.Party}),"Only explicitly selected P5 second or third self invuln; no shared or ally authority.");
        var party=new XaiverRaidPartyPosition[]{
            new(self,32,true,0),new(other,21,true,4.6),new(11,24,true,10),new(12,28,true,10),
            new(13,20,true,10),new(14,31,true,10),new(15,27,true,10),new(16,35,true,10)};
        Check(XaiverUcobDrkMitigation.SoloVerified(self,false,party),"Full alive two-tank party outside 4y plus margin.");
        foreach(var alternate in new[]{
            party.Take(7).ToArray(),
            party.Select(p=>p.Actor==other?p with {Distance=4.5}:p).ToArray(),
            party.Select(p=>p.Actor==other?p with {Actor=self}:p).ToArray(),
            party.Select(p=>p.Actor==other?p with {Alive=false}:p).ToArray(),
            party.Select(p=>p.Actor==other?p with {Job=20}:p).ToArray(),
            party.Select(p=>p.Actor==12?p with {Distance=3.9}:p).ToArray(),
            party.Select(p=>p.Actor==12?p with {Distance=double.NaN}:p).ToArray(),
            party.Select(p=>p.Actor==self?p with {Job=21}:p).ToArray()})
            Check(!XaiverUcobDrkMitigation.SoloVerified(self,false,alternate),"Reject incomplete/gapped/nearby/dead/ambiguous party.");
        Check(!XaiverUcobDrkMitigation.SoloVerified(self,true,party),"Alliance not allowed.");
        const string json="""
          {"Meta":{"Name":"P5 solo","JobId":32,"TerritoryId":733},"xaiverRaidPreview":"ucob-observed-raid-v1",
           "xaiverUcobDrkStMitigation":1,"xaiverUcobDrkStAssignments":[
            {"Phase":5,"Cast":9962,"Ordinal":3,"ActionId":3638,"Recipient":"Self","ReferenceSeconds":903.121}]}
          """;
        try {
            XaiverTimelinePlan.Parse(json.Replace("}]}", "},{\"Phase\":4,\"Cast\":9910,\"Ordinal\":2,\"ActionId\":3638,\"Recipient\":\"Self\"}]}"));
            throw new Exception("P4+P5 invuln accepted.");
        } catch(FormatException){}
        var plan=XaiverTimelinePlan.Parse(json);
        Check(plan.UcobDrkStAssignments.Single()==a,"P5 independent profile parse.");
        XaiverUcobActor Actor(ulong id,uint oid,uint cast=0,long onset=-1,ulong victim=0,long length=0)
            =>new(id,oid,true,false,cast,onset,NativeCastTarget:victim,NativeCastLength:length);
        foreach(int plannedOrdinal in new[]{2,3})
        foreach(bool consent in new[]{false,true})
        foreach(bool ownThird in new[]{false,true})
        {
            var pb=new XaiverTimelinePlayback();pb.Load(plannedOrdinal==3?plan:XaiverTimelinePlan.Parse(json.Replace("\"Ordinal\":3","\"Ordinal\":2")));
            var ctx=new XaiverTimelineContext(self,32,733);
            Check(pb.Arm(ctx,false,useLiveSkills:consent),"Explicit pull consent.");
            const long baseTick=100000;
            long time=0;
            void Frame(bool transition,params XaiverUcobActor[] actors)
            {
                pb.Observe(ctx,true,baseTick+time);
                pb.ObserveUcobRaid(actors,transition,false);pb.Process();time+=100;
            }
            void Hold(XaiverUcobActor boss,int frames){for(int i=0;i<frames;i++)Frame(false,boss);}
            Hold(Actor(twin,T),10);Hold(Actor(nael,N),25);Hold(Actor(baha,B),30);
            Frame(false,Actor(baha,B,9959,time,0,6000));
            Frame(false,Actor(twin+30,T),Actor(nael+30,N));
            Frame(true,Actor(twin+30,T),Actor(nael+30,N));
            long start=time;
            Hold(Actor(baha,B,9964,start,other,6000),60);
            Hold(Actor(baha,B),5);
            Check(pb.ObservedUcobPhase==5,"P5 phase requires observed transition and Golden first stack.");
            for(int i=1;i<plannedOrdinal;i++){
                long t=time; Hold(Actor(baha,B,9962,t,other,4000),40);
                Hold(Actor(baha,B),5);
                Check(pb.NextLiveSkill()==null,"First/second shared or co-tank invuln not ours.");
            }
            long third=time;
            var target=ownThird?self:other;
            Frame(false,Actor(baha,B,9962,third,target,4000));
            if(!consent||!ownThird){Check(pb.NextLiveSkill()==null,"No consent or other target: never queue LD.");continue;}
            var cue=pb.NextLiveSkill()??throw new Exception("Third self P5 LD ticket missing.");
            Check(cue.ActionId==3638 && cue.DrkMitigationTicket.HasValue,"Typed third invuln only.");
            Hold(Actor(baha,B,9962,third,self,4000),10);
            long now=baseTick+time-100;
            var sample=new XaiverRaidMitigationSample(baha,B,5,9962,self,baseTick+third,baseTick+third+4000,true);
            Check(pb.CheckDrkMitigationSubmission(cue,sample,self,now,70,false,true,0,false)==XaiverRaidMitigationDecision.SoloUnconfirmed &&
                !pb.ReservesDrkMitigation(true,now),
                "Targeted self alone cannot authorize or steal ordinary defense absent party geometry.");
            Check(pb.CheckDrkMitigationSubmission(cue,sample,self,now,70,false,true,0,true)==XaiverRaidMitigationDecision.Ready &&
                pb.ReservesDrkMitigation(true,now) && !pb.ReservesDrkMitigation(true,now+300),
                "Third actual self target and fresh verified party geometry allow and briefly reserve planned LD.");
            Check(pb.CheckDrkMitigationSubmission(cue,sample,self,now,70,false,false,0,true)==XaiverRaidMitigationDecision.Unavailable &&
                !pb.ReservesDrkMitigation(true,now),
                "Cooldown and original native readiness still authoritative, fallback is released.");
            if(plannedOrdinal==2)
            {
                Check(pb.CheckDrkMitigationSubmission(cue,sample,self,now,70,false,true,0,true)==XaiverRaidMitigationDecision.Ready,
                    "Second exact verified self cast ready after cooldown check.");
                pb.FinishLiveSkill(cue,true,"fixture native accepted");
                while(time<third+4000)Frame(false,Actor(baha,B,9962,third,self,4000));
                Hold(Actor(baha,B),5);
                for(int round=3;round<=4;round++)
                {
                    long later=time;Hold(Actor(baha,B,9962,later,self,4000),40);
                    Hold(Actor(baha,B),5);
                    Check(pb.NextLiveSkill()==null,"Second-only plan never sends third/fourth LD even on self.");
                }
                pb.OnDutyWipe(false);
                Check(pb.NextLiveSkill()==null,"Wipe clears second solo state.");
                continue;
            }
            Frame(false,Actor(baha,B,9962,third,other,4000));
            Check(pb.NextLiveSkill()==null,"Changed native cast target invalidates pending ticket.");
            pb.OnDutyWipe(false);
            Check(pb.NextLiveSkill()==null,"Wipe clears all previous P5 ordinal state.");
        }
        try {
            XaiverTimelinePlan.Parse(json.Replace("}]}", "},{\"Phase\":5,\"Cast\":9962,\"Ordinal\":2,\"ActionId\":3638,\"Recipient\":\"Self\"}]}"));
            throw new Exception("second+third invuln accepted.");
        } catch(FormatException){}
        // Legacy P4 + group profiles must retain existing P5 Morn Afah behavior:
        // an unobserved Akh Morn should not invalidate their trusted stack count.
        var legacy=new XaiverUcobMitigationOccurrences();
        bool Bound(uint oid,ulong boss,uint cast)=>oid==B && boss==baha;
        long t0=0;
        // Start sequential phases with continuous samples; phase 5 starts with first stack.
        legacy.Observe(1,t0,[Actor(twin,T)],(o,b,c)=>true);
        legacy.Observe(2,t0+100,[Actor(nael,N)],(o,b,c)=>true);
        legacy.Observe(3,t0+200,[Actor(baha,B)],Bound);
        legacy.Observe(4,t0+300,[Actor(twin+20,T),Actor(nael+20,N)],(o,b,c)=>true);
        long opening=t0+400;
        for(int i=0;i<60;i++) legacy.Observe(5,opening+i*100,[Actor(baha,B,9964,opening,other,6000)],Bound);
        legacy.Observe(5,opening+6000,[Actor(baha,B)],Bound);
        legacy.Observe(5,opening+6100,[Actor(baha,B,9962,opening+3000,other,4000)],Bound);
        Check(legacy.Verified,"Old group profile ignores late Akh Morn rather than invalidating Morn ordinal.");
        long stack=opening+6200;
        legacy.Observe(5,stack,[Actor(baha,B,9964,stack,other,6000)],Bound);
        Check(legacy.Ticket(new(5,9964,2,7535,XaiverRaidMitigationRecipient.Party),self,stack)!=null,
            "Original P5 Morn Afah second assignment remains usable.");
        var root=new DirectoryInfo(AppContext.BaseDirectory);
        while(root is not null && !File.Exists(Path.Combine(root.FullName,"examples/ucob-drk/observed-st-mitigation-p5-v2.json"))) root=root.Parent;
        Check(root is not null, "Actual shipped timeline examples missing.");
        var oldFile=Path.Combine(root!.FullName,"examples/ucob-drk/observed-st-mitigation-v1.json");
        var newFile=Path.Combine(root.FullName,"examples/ucob-drk/observed-st-mitigation-p5-v2.json");
        var oldPlan=XaiverTimelinePlan.Parse(File.ReadAllText(oldFile));
        var newDraft=XaiverTimelineDraft.Open(File.ReadAllText(newFile));
        var newPlan=newDraft.Validate();
        Check(oldPlan.UcobDrkStAssignments.Count==16 && oldPlan.UcobDrkStAssignments.Single(r=>r.Action==3638).Phase==4 &&
            newPlan.UcobDrkStAssignments.Count==20 && newPlan.UcobDrkStAssignments.Single(r=>r.Action==3638)==a &&
            XaiverObservedEventDraft.Read(newDraft).Single(r=>r.Assignment==a).ReferenceSeconds==903.121,
            "Shipped V1 P4 and V2 P5 examples both parse; reference time never enters native assignment.");
        var full=Path.Combine(root.FullName,"examples/ucob-drk/observed-st-mitigation-p5-v3-full-layout.json");
        var second=Path.Combine(root.FullName,"examples/ucob-drk/observed-st-mitigation-p5-v3-full-layout-second-solo.json");
        var f3=XaiverTimelineDraft.Open(File.ReadAllText(full));var f2=XaiverTimelineDraft.Open(File.ReadAllText(second));
        var p3=f3.Validate();var p2=f2.Validate();
        var solo2=p2.UcobDrkStAssignments.Single(x=>x.Action==3638);var solo3=p3.UcobDrkStAssignments.Single(x=>x.Action==3638);
        Check(solo2.Ordinal==2&&solo3.Ordinal==3&&p2.UcobDrkStAssignments.Count==23&&
            p3.UcobDrkStAssignments.Where(x=>x.Action!=3638).SequenceEqual(p2.UcobDrkStAssignments.Where(x=>x.Action!=3638))&&
            p2.UcobDrkChartAnchors.SequenceEqual(p3.UcobDrkChartAnchors)&&
            System.Text.Json.Nodes.JsonNode.DeepEquals(f2.Root["Anchors"],f3.Root["Anchors"])&&
            System.Text.Json.Nodes.JsonNode.DeepEquals(f2.Root["Entries"],f3.Root["Entries"])&&
            XaiverObservedEventDraft.Read(f2).Single(x=>x.Assignment==solo2).ReferenceSeconds==null&&
            XaiverTimelinePlayback.SupportsDrkContinuous(p2)&&XaiverTimelinePlayback.SupportsDrkContinuous(p3),
            "Separate full layout second plan preserves 22 rows, original chart and reference entries; no third reference clock reused; both scoped.");
        Console.WriteLine("PASS second or third explicit P5 LD, exact full variant preserves 22 other rows and original 68/8 chart; second acceptance never repeats third/fourth.");
        Console.WriteLine("PASS: P5 third Akh Morn native cast, P4/P5 mutual exclusion, complete-party solo geometry, wrong target/no consent/cooldown/interrupt/wipe.");
    }
}
