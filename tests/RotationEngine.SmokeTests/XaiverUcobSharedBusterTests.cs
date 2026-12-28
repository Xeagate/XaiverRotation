using XaiverRotation.Engine;

namespace XaiverRotation.SmokeTests;

internal static class XaiverUcobSharedBusterTests
{
    public static void Run()
    {
        const ulong self=9, other=10, twin=101, nael=102, baha=103;
        const uint T=XaiverUcobRaidPreview.Twintania,N=XaiverUcobRaidPreview.Nael,B=XaiverUcobRaidPreview.Bahamut;
        void Check(bool ok,string message){if(!ok)throw new Exception(message);}
        var shared=new XaiverRaidMitigationAssignment(5,9962,1,7393,XaiverRaidMitigationRecipient.SharedTank);
        var ally=new XaiverRaidMitigationAssignment(5,9962,4,7393,XaiverRaidMitigationRecipient.CoTank);
        Check(XaiverUcobDrkMitigation.Allowed(shared) && XaiverUcobDrkMitigation.Allowed(ally) &&
              XaiverUcobDrkMitigation.Allowed(shared with {Ordinal=4,Action=3636}) &&
              XaiverUcobDrkMitigation.Allowed(shared with {Action=7531}) &&
              !XaiverUcobDrkMitigation.Allowed(shared with {Ordinal=2}) &&
              !XaiverUcobDrkMitigation.Allowed(shared with {Ordinal=3}) &&
              !XaiverUcobDrkMitigation.Allowed(shared with {Action=3638}) &&
              !XaiverUcobDrkMitigation.Allowed(ally with {Action=7531}) &&
              !XaiverUcobDrkMitigation.Allowed(ally with {Ordinal=3}) &&
              !XaiverUcobDrkMitigation.Allowed(ally with {Phase=3,Cast=9942}) &&
              !XaiverUcobDrkMitigation.Allowed(ally with {Phase=2,Cast=9909}) &&
              XaiverUcobDrkMitigation.Allowed(ally with {Phase=1,Cast=9897}),
              "Only explicit P5 first/fourth sharing; co-tank TBN on verified native cast, no first-claw guess.");
        var party=new XaiverRaidPartyPosition[]{
            new(self,32,true,3.5),new(other,21,true,0),new(11,24,true,10),new(12,28,true,10),
            new(13,20,true,10),new(14,31,true,10),new(15,27,true,10),new(16,35,true,10)};
        Check(XaiverUcobDrkMitigation.SharedVerified(self,other,false,party) &&
              XaiverUcobDrkMitigation.CoTankVerified(self,other,false,party) &&
              !XaiverUcobDrkMitigation.CoTankVerified(self,self,false,party),
              "Actual other-tank center, local DRK inside 4y safety margin, other six outside.");
        foreach(var bad in new[]{
            party.Take(7).ToArray(),
            party.Select(p=>p.Actor==self?p with {Distance=3.6}:p).ToArray(),
            party.Select(p=>p.Actor==other?p with {Distance=0.1}:p).ToArray(),
            party.Select(p=>p.Actor==11?p with {Distance=4.5}:p).ToArray(),
            party.Select(p=>p.Actor==11?p with {Job=37}:p).ToArray(),
            party.Select(p=>p.Actor==11?p with {Distance=double.NaN}:p).ToArray(),
            party.Select(p=>p.Actor==other?p with {Alive=false}:p).ToArray(),
            party.Select(p=>p.Actor==other?p with {Actor=self}:p).ToArray()})
            Check(!XaiverUcobDrkMitigation.SharedVerified(self,other,false,bad),"Reject missing/wrong/unsafe shared geometry");
        Check(!XaiverUcobDrkMitigation.SharedVerified(self,other,true,party) &&
            !XaiverUcobDrkMitigation.SharedVerified(self,11,false,party) &&
            !XaiverUcobDrkMitigation.CoTankVerified(self,11,false,party) &&
            !XaiverUcobDrkMitigation.CoTankVerified(self,other,false,
                party.Select(p=>p.Actor==self?p with { Distance=29.6 }:p).ToArray()),
            "Reject alliance, non-tank center or out-of-range co-tank target.");
        var selfCentered=party.Select(p=>p.Actor==self?p with {Distance=0}:p.Actor==other?p with {Distance=3.5}:p).ToArray();
        Check(XaiverUcobDrkMitigation.SharedVerified(self,self,false,selfCentered),
            "Center may also be the local tank: both must be inside.");
        var options=XaiverObservedEventDraft.Mechanics;
        var sharedOpt=options.Single(m=>m.Phase==5&&m.Cast==9962&&m.Recipient==XaiverRaidMitigationRecipient.SharedTank);
        var allyOpt=options.Single(m=>m.Phase==5&&m.Cast==9962&&m.Recipient==XaiverRaidMitigationRecipient.CoTank);
        Check(XaiverObservedEventDraft.Ordinals(sharedOpt).SequenceEqual([1,4]) &&
              XaiverObservedEventDraft.Ordinals(allyOpt).SequenceEqual([1,4]) &&
              XaiverObservedEventDraft.Actions(allyOpt,4).SequenceEqual([7393u]),
              "Editor constrained shared and co-tank choices.");
        var draft=XaiverObservedEventDraft.Add(XaiverObservedEventDraft.NewDrk(),new(shared,null));
        var updated=XaiverObservedEventDraft.Add(draft,new(ally,null));
        var plan=updated.Validate();
        Check(plan.UcobDrkStAssignments.Contains(shared)&&plan.UcobDrkStAssignments.Contains(ally),"New recipient types parse.");
        var solo=new XaiverRaidMitigationAssignment(5,9962,3,3638,XaiverRaidMitigationRecipient.Self);
        plan=XaiverObservedEventDraft.Add(updated,new(solo,null)).Validate();
        var ticket=new XaiverRaidMitigationTicket(shared,baha,B,other,100,4100);
        var sample=new XaiverRaidMitigationSample(baha,B,5,9962,other,100,4100,true);
        XaiverRaidMitigationDecision D(XaiverRaidMitigationTicket t,XaiverRaidMitigationSample s,bool available=true,uint mp=3000,bool sharing=true,bool cotank=true,bool covered=false,long now=1500) =>
            XaiverUcobDrkMitigation.Check(t,s,self,now,32,733,70,true,true,covered,available,mp,sharedConfirmed:sharing,coTankConfirmed:cotank);
        Check(D(ticket,sample)==XaiverRaidMitigationDecision.Ready &&
              D(ticket,sample,sharing:false)==XaiverRaidMitigationDecision.SharedUnconfirmed &&
              D(ticket,sample,available:false)==XaiverRaidMitigationDecision.Unavailable &&
              D(ticket,sample,mp:2999)==XaiverRaidMitigationDecision.Unavailable &&
              D(ticket,sample,covered:true)==XaiverRaidMitigationDecision.AlreadyCovered &&
              D(ticket,sample,now:3700)==XaiverRaidMitigationDecision.Stale &&
              D(ticket,sample with {Recipient=self})==XaiverRaidMitigationDecision.WrongRecipient,
              "Fresh actual cast, exact target, timing, coverage and MP all gate shared Buster.");
        var allyTicket=ticket with {Assignment=ally};
        Check(D(allyTicket,sample)==XaiverRaidMitigationDecision.Ready &&
              D(allyTicket,sample,cotank:false)==XaiverRaidMitigationDecision.CoTankUnconfirmed &&
              D(allyTicket,sample,sharing:false)==XaiverRaidMitigationDecision.SharedUnconfirmed &&
              D(allyTicket with {Recipient=self},sample with {Recipient=self})==XaiverRaidMitigationDecision.WrongRecipient,
              "Co-tank TBN requires actual other tank, never self, shared geometry where necessary.");
        XaiverUcobActor Actor(ulong id,uint oid,uint cast=0,long onset=-1,ulong victim=0,long len=0) =>
            new(id,oid,true,false,cast,onset,NativeCastTarget:victim,NativeCastLength:len);
        // Replay exact native P1..P5 samples to exercise real playback and ensure no prior ordinal is skipped.
        foreach(bool consent in new[]{false,true})
        {
            var pb=new XaiverTimelinePlayback();pb.Load(plan);
            var ctx=new XaiverTimelineContext(self,32,733);
            Check(pb.Arm(ctx,false,useLiveSkills:consent),"Explicit per-pull consent.");
            const long baseTick=200000;long time=0;
            void Frame(bool transition,params XaiverUcobActor[] actors){
                pb.Observe(ctx,true,baseTick+time);pb.ObserveUcobRaid(actors,transition,false);pb.Process();time+=100;
            }
            void Hold(XaiverUcobActor boss,int frames){for(int i=0;i<frames;i++)Frame(false,boss);}
            Hold(Actor(twin,T),10);Hold(Actor(nael,N),25);Hold(Actor(baha,B),30);
            Frame(false,Actor(baha,B,9959,time,0,6000));
            Frame(false,Actor(twin+30,T),Actor(nael+30,N));
            Frame(true,Actor(twin+30,T),Actor(nael+30,N));
            long opening=time;Hold(Actor(baha,B,9964,opening,other,6000),60);Hold(Actor(baha,B),5);
            for(int ordinal=1;ordinal<=4;ordinal++)
            {
                long start=time;var target=ordinal==3?self:other;
                Frame(false,Actor(baha,B,9962,start,target,4000));
                var cue=pb.NextLiveSkill();
                if(!consent || ordinal==2) Check(cue==null,"No consent, or second invuln assigned to other tank.");
                if(consent && ordinal is 1 or 4)
                {
                    Check(cue.HasValue,"Exact observed shared ordinal produces ticket.");
                    var c=cue!.Value;
                    Check(c.DrkMitigationTicket!.Value.Recipient==other && c.ActionId==7393,"Preserve real cast recipient.");
                    Check(pb.PendingVerifiedDrkTbn(self,baseTick+start).SequenceEqual([c]),
                        "Authorized typed shared/co-tank TBN is a current potential demand, pending live geometry checks.");
                    Hold(Actor(baha,B,9962,start,target,4000),10);
                    long now=baseTick+time-100;
                    var s=new XaiverRaidMitigationSample(baha,B,5,9962,other,baseTick+start,baseTick+start+4000,true);
                    Check(pb.CheckDrkMitigationSubmission(c,s,self,now,70,false,true,3000,
                        sharedConfirmed:false,coTankConfirmed:true)==XaiverRaidMitigationDecision.SharedUnconfirmed &&
                        !pb.ReservesDrkMitigation(true,now),"No self reservation absent verified geometry.");
                    Check(pb.CheckDrkMitigationSubmission(c,s,self,now,70,false,true,3000,
                        sharedConfirmed:true,coTankConfirmed:ordinal==4)==XaiverRaidMitigationDecision.Ready &&
                        pb.ReservesDrkMitigation(true,now)==(ordinal==1),
                        "Shared self reserve only when verified; co-tank never consumes personal defense reservation.");
                    pb.FinishLiveSkill(c,true,"simulated native accepted");
                    Check(!pb.PendingVerifiedDrkTbn(self,now).Any(),
                        "Accepted TBN consumes its demand; do not reserve MP twice.");
                }
                if(consent && ordinal==3)
                {
                    Check(cue.HasValue && cue.Value.ActionId==3638 &&
                        !pb.PendingVerifiedDrkTbn(self,baseTick+start).Any(),"Existing third solo LD remains independent; no TBN reserve.");
                    pb.FinishLiveSkill(cue!.Value,true,"simulated native accepted");
                }
                while(time<start+4000)Frame(false,Actor(baha,B,9962,start,target,4000));
                Hold(Actor(baha,B),5);
            }
            Check(pb.NextLiveSkill()==null,"No duplicated or catch-up pending after cast.");
            pb.OnDutyWipe(false);
            Check(pb.NextLiveSkill()==null,"Wipe clears all assignments.");
        }
        Console.WriteLine("PASS: first/fourth P5 shared buster and co-tank TBN recipient/geometry/MP/cooldown/option gating, no automatic retarget or first claw.");
    }
}
