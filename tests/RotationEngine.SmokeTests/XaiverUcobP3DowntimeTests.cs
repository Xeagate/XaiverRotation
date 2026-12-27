using XaiverRotation.Engine;

namespace XaiverRotation.SmokeTests;

internal static class XaiverUcobP3DowntimeTests
{
    public static void Run()
    {
        const ulong self=9,other=10,twin=101,nael=102,baha=103;
        const uint T=XaiverUcobRaidPreview.Twintania,N=XaiverUcobRaidPreview.Nael,B=XaiverUcobRaidPreview.Bahamut;
        void Check(bool ok,string message){if(!ok)throw new Exception(message);}
        XaiverUcobActor Actor(ulong id,uint oid,uint cast=0,long onset=-1,ulong victim=0,long length=0,bool targetable=true)
            =>new(id,oid,targetable,false,cast,onset,NativeCastTarget:victim,NativeCastLength:length);
        foreach(string problem in new[]{"none","unknown","cancelled","gap","missing","wrong-instance","new-cast-hidden"})
        {
            var raid=new XaiverUcobRaidPreview();var o=new XaiverUcobMitigationOccurrences();long now=0;
            void Frame(params XaiverUcobActor[] actors){raid.Observe(now,actors,false,false,true);o.Observe(raid.Phase,now,actors,raid.MatchesMitigationCaster,verifiedP3Downtime:raid.P3VerifiedDowntime);now+=100;}
            void Hold(XaiverUcobActor actor,int frames){for(int i=0;i<frames;i++)Frame(actor);}
            Hold(Actor(twin,T),10);Hold(Actor(nael,N),10);Hold(Actor(baha,B),10);
            var first=now;Hold(Actor(baha,B,9942,first,other,6000),60);Hold(Actor(baha,B),5);
            var a=new XaiverRaidMitigationAssignment(3,9942,2,16471,XaiverRaidMitigationRecipient.Party);
            foreach(uint trio in new uint[]{9954,9955,9956,9957,9958,9959})
            {
                long at=now;
                if(problem=="unknown"){Hold(Actor(baha,B,targetable:false),2);break;}
                Hold(Actor(baha,B,trio,at,0,4000),problem=="cancelled"?5:40);
                if(problem=="gap")now+=700;
                if(problem=="missing"){Frame();break;}
                if(problem=="wrong-instance"){Frame(Actor(baha+1,B,targetable:false));break;}
                if(problem=="new-cast-hidden"){Frame(Actor(baha,B,9942,now,0,6000,targetable:false));break;}
                Hold(Actor(baha,B,targetable:false),10);
                if(problem!="none")break;
                Check(raid.P3VerifiedDowntime&&o.Verified,"Exact native trio preserves ordinal through observed same-instance downtime.");
                Hold(Actor(baha,B),5);
                Check(!raid.P3VerifiedDowntime&&o.Verified,"Actual return ends only the downtime permission.");
            }
            Frame(Actor(baha,B));long second=now;
            Frame(Actor(baha,B,9942,second,other,6000));
            var ticket=o.Ticket(a,self,second);
            Check((ticket is not null)==(problem=="none"),"Verified trio is the only retained ordinal: "+problem);
            if(problem!="none")Check(!o.Verified,"Unverified downtime must fail closed: "+problem);
        }
        // Actual observed V3 JSON is strictly additive relative to V2 and never
        // grants execution via its reference seconds. Original V2 stays intact.
        var root=new DirectoryInfo(AppContext.BaseDirectory);
        while(root is not null&&!File.Exists(Path.Combine(root.FullName,"examples/ucob-drk/observed-st-mitigation-p5-v3.json")))root=root.Parent;
        Check(root is not null,"V3 example exists.");
        var v2=XaiverTimelinePlan.Parse(File.ReadAllText(Path.Combine(root!.FullName,"examples/ucob-drk/observed-st-mitigation-p5-v2.json")));
        var draft=XaiverTimelineDraft.Open(File.ReadAllText(Path.Combine(root.FullName,"examples/ucob-drk/observed-st-mitigation-p5-v3.json")));
        var v3=draft.Validate();
        Check(v2.UcobDrkStAssignments.Count==20&&v3.UcobDrkStAssignments.Count==23&&
            v2.UcobDrkStAssignments.All(v3.UcobDrkStAssignments.Contains),"V3 additive, original 20 unchanged.");
        Check(v3.UcobDrkStAssignments.Single(a=>a.Action==3638)==v2.UcobDrkStAssignments.Single(a=>a.Action==3638)&&
            v3.UcobDrkStAssignments.Count(a=>a.Recipient==XaiverRaidMitigationRecipient.SharedTank&&a.Action==7531)==2&&
            v3.UcobDrkStAssignments.Any(a=>a.Phase==3&&a.Cast==9941&&a.Ordinal==4&&a.Action==7393),"Preserve sole third Akh Morn Living Dead, add source-supported conditional assignments.");
        Check(XaiverObservedEventDraft.Read(draft).Count==23,"All V3 observed rows editable via native editor, no fixed-clock binding.");
        // Replay source ordering: initial Flatten, Quickmarch/Flatten,
        // Blackfire/Gigaflare, Fellruin/Gigaflare/Flatten, Heavensfall/Gigaflare,
        // Tenstrike/Gigaflare/Flatten. The real phase and cast sequence—not a
        // duration offset—must produce exactly V3's configured P3 rows.
        foreach(int separation in new[]{5,50}) foreach(bool consent in new[]{false,true})
        {
            var pb = new XaiverTimelinePlayback();var ctx=new XaiverTimelineContext(self,32,733);
            pb.Load(v3);Check(pb.Arm(ctx,false,useLiveSkills:consent),"Explicit V3 consent");
            long time=0;const long origin=300000;
            void Frame(XaiverUcobActor a){pb.Observe(ctx,true,origin+time);pb.ObserveUcobRaid([a],false,false);pb.Process();time+=100;}
            void Hold(XaiverUcobActor a,int n){for(int i=0;i<n;i++)Frame(a);}
            Hold(Actor(twin,T),10);Hold(Actor(nael,N),10);Hold(Actor(baha,B),10);
            int flatten=0,giga=0,accepted=0;
            void Cast(uint id,long length)
            {
                long at=time;var a=Actor(baha,B,id,at,self,length);
                int n=id==9941?++flatten:++giga;
                Frame(a);var c=pb.NextLiveSkill();bool assigned=id==9941||id==9942&&n is 2 or 3;
                Check(c.HasValue==(consent&&assigned),$"Source-ordered P3 occurrence {id}/{n}, consent={consent}.");
                if(c is { } cue){accepted++;pb.FinishLiveSkill(cue,true,"fixture native acceptance");}
                Hold(a,(int)(length/100)-1);Hold(Actor(baha,B),separation);
            }
            void Trio(uint id){long at=time;Hold(Actor(baha,B,id,at,0,4000),40);Hold(Actor(baha,B,targetable:false),separation);Hold(Actor(baha,B),separation);}
            Cast(9941,4000);Trio(9954);Cast(9941,4000);Trio(9955);Cast(9942,6000);Trio(9956);Cast(9942,6000);Cast(9941,4000);Trio(9957);Cast(9942,6000);Trio(9958);Cast(9942,6000);Cast(9941,4000);
            Check(accepted==(consent?6:0),"Exactly four Flatten and two configured Gigaflare actions; no duplicate or fixed-clock execution.");
        }

        Console.WriteLine("PASS: P3 six native trio downtimes, same bound actor continuity, gap/unknown/cancelled/missing/changed actor fail closed, additive 23-row V3.");
    }
}
