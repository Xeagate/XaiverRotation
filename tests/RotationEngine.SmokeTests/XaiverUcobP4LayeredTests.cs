using XaiverRotation.Engine;
using System.Text.Json.Nodes;
namespace XaiverRotation.SmokeTests;
internal static class XaiverUcobP4LayeredTests
{
    internal static void Run()
    {
        void Check(bool ok,string why){if(!ok)throw new Exception("P4 layered: "+why);}
        const ulong self=9,other=10,twin=101,nael=102,baha=103;
        const uint T=XaiverUcobRaidPreview.Twintania,N=XaiverUcobRaidPreview.Nael,B=XaiverUcobRaidPreview.Bahamut;
        var root=new DirectoryInfo(AppContext.BaseDirectory);
        while(root is not null&&!File.Exists(Path.Combine(root.FullName,"examples/ucob-drk/observed-st-mitigation-p5-v4-team-auto-p4-layered.json")))root=root.Parent;
        var path=Path.Combine(root!.FullName,"examples/ucob-drk/observed-st-mitigation-p5-v4-team-auto-p4-layered.json");
        var draft=XaiverTimelineDraft.Open(File.ReadAllText(path));var plan=draft.Validate();var rows=plan.UcobDrkStAssignments;
        Check(rows.Count==29&&plan.UcobDrkReferenceCueCount==65&&plan.UcobDrkChartAnchors.Count==25&&XaiverTimelinePlayback.SupportsDrkContinuous(plan),"complete 29-row same-duty authorization");
        Check(rows.Count(XaiverUcobDrkMitigation.IsTeamP4Big)==4,"only four new exact paired large assignments");
        var old=XaiverTimelineDraft.Open(File.ReadAllText(Path.Combine(root.FullName,"examples/ucob-drk/observed-st-mitigation-p5-v4-team-auto.json"))).Validate();
        Check(rows.Where(r=>!XaiverUcobDrkMitigation.IsTeamP4Big(r)).SequenceEqual(old.UcobDrkStAssignments),"old V4 rows exact relative order");
        Check(old.UcobDrkStAssignments.Where(XaiverUcobDrkMitigation.IsTeamP4Pair).All(a=>!XaiverUcobDrkMitigation.HasP4LayeredRound(old.UcobDrkStAssignments,a)),"old TBN-only V4 stays legacy coverage");
        Check(XaiverUcobDrkMitigation.Allowed(new(4,9897,1,3636,XaiverRaidMitigationRecipient.Self,true)),"previous standalone V4 large assignment remains supported");
        foreach(var b in rows.Where(XaiverUcobDrkMitigation.IsTeamP4Big))
        {
            Check(XaiverUcobDrkMitigation.Allowed(b),"designated big per round");
            try{XaiverObservedEventDraft.Add(draft,new(b,null));throw new Exception("duplicate accepted");}catch(FormatException){}
            var edit=XaiverObservedEventDraft.Read(draft);int idx=edit.ToList().FindIndex(x=>x.Assignment==b);
            try{XaiverObservedEventDraft.Replace(draft,idx,new(b with {Action=b.Ordinal==1?3636u:7531u},null));throw new Exception("opposite large layered accepted");}catch(FormatException){}
            Check(XaiverObservedEventDraft.Replace(draft,idx,edit[idx]).Validate().UcobDrkStAssignments.SequenceEqual(rows),"editor round-trip layered row");
        }
        Check(!XaiverUcobDrkMitigation.P4LayerCovered(7531,[1178])&&
            !XaiverUcobDrkMitigation.P4LayerCovered(7393,[1191,747])&&
            XaiverUcobDrkMitigation.P4LayerCovered(7531,[747])&&
            XaiverUcobDrkMitigation.P4LayerCovered(7393,[1178]),"one real large coverage is distinct from TBN");
        // Two independently observed pull timings, P4 same phase relative origin. ACT values are cast-onset refs,
        // native observed 4s readbars remain authoritative. Worst case last legal cast vs next P5 earliest use.
        long[][] logs=[[727581,727937,783254,784679,872849,967400],[725985,726029,781593,782840,861924,956176]];
        foreach(var observed in logs)
        {
            Check(observed[4]-(observed[1]+3400)>90000&&observed[5]-(observed[3]+3400)>120000,"worst-case large cooldown preserves P5 1/3");
            foreach(bool live in new[]{false,true})
            foreach(int scenario in new[]{0,1,2}) // alternating recipients, both self, first wrong/unknown
            {
                var pb=new XaiverTimelinePlayback();pb.Load(plan);var ctx=new XaiverTimelineContext(self,32,733);
                Check(pb.Arm(ctx,false,useLiveSkills:live),"explicit arm");
                const long baseTick=100000;long time=0;
                XaiverUcobActor A(ulong id,uint oid,uint cast=0,long onset=-1,ulong victim=0,long length=0)=>new(id,oid,true,false,cast,onset,NativeCastTarget:victim,NativeCastLength:length,NativeActionCast:cast!=0);
                void Frame(params XaiverUcobActor[] a){pb.Observe(ctx,true,baseTick+time);pb.ObserveUcobRaid(a,false,false);pb.Process();}
                void Hold(XaiverUcobActor a,int count){for(int i=0;i<count;i++){Frame(a);time+=100;}}
                Hold(A(twin,T),10);Hold(A(nael,N),25);Hold(A(baha,B),30);Frame(A(baha,B,9959,time,0,6000));time+=100;
                Frame(A(twin+20,T),A(nael+20,N));time+=100;
                long origin=time+1000,stop=origin+observed[3]-observed[0]+4500;
                var accepted=new List<(int Round,uint Action,long When)>();
                for(;time<=stop;time+=100)
                {
                    XaiverUcobActor Boss(bool isTwin)
                    {
                        int idx=isTwin?0:1;int round=time>=origin+observed[idx+2]-observed[0]?2:1;
                        long onset=origin+observed[idx+(round-1)*2]-observed[0];
                        ulong target=scenario==1?self:scenario==2?(isTwin?0:self):isTwin?(round==1?self:other):(round==1?other:self);
                        return time>=onset&&time<onset+4000?A((isTwin?twin:nael)+20,isTwin?T:N,isTwin?9897u:9910u,onset,target,4000):A((isTwin?twin:nael)+20,isTwin?T:N);
                    }
                    var one=Boss(true);var two=Boss(false);Frame(one,two);
                    if(pb.NextLiveSkill() is not {} cue)continue;
                    var t=cue.DrkMitigationTicket??throw new Exception("untyped P4 cue");var a=t.Assignment;
                    var actual=t.Boss==one.Instance?one:two;
                    Check(t.Recipient==self&&actual.NativeCastTarget==self&&actual.Cast==a.Cast,"actual self target not selected enemy");
                    long now=baseTick+time;
                    var sample=new XaiverRaidMitigationSample(t.Boss,t.BossOid,4,a.Cast,self,baseTick+t.StartedAt,baseTick+t.EndsAt,true);
                    Check(pb.CheckDrkMitigationSubmission(cue,sample with{Recipient=other},self,now,70,false,true,3000)==XaiverRaidMitigationDecision.WrongRecipient,"fresh native changed recipient rejected");
                    var decision=pb.CheckDrkMitigationSubmission(cue,sample,self,now,70,false,true,3000);
                    if(decision==XaiverRaidMitigationDecision.Ready){accepted.Add((a.Ordinal,a.Action,time));pb.FinishLiveSkill(cue,true,"fixture accepted");}
                    else Check(decision==XaiverRaidMitigationDecision.Waiting,"safe waiting: "+decision);
                }
                Check(accepted.Count==(live?4:0),"two layers each round, consent and simultaneous self dedup");
                if(live)
                    Check(accepted.Select(a=>(a.Round,a.Action)).SequenceEqual(new (int,uint)[]{(1,7531),(1,7393),(2,3636),(2,7393)}),"big first, TBN second, no duplicate action even 1.425s stagger");
                pb.OnDutyWipe(false);Check(pb.NextLiveSkill() is null,"wipe retires both groups");
            }
        }
        Console.WriteLine("PASS UCoB V4 P4 two real dual-boss groups: paired large mitigation+TBN, native actual self recipient, distinct coverage, accepted same-round dedup, no-consent and P5 cooldown preserved.");
    }
}
