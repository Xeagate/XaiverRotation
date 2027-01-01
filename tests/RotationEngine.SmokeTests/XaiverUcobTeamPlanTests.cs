using XaiverRotation.Engine;
using System.Text.Json.Nodes;

namespace XaiverRotation.SmokeTests;
internal static class XaiverUcobTeamPlanTests
{
    public static void Run()
    {
        void Check(bool ok,string why) {if(!ok)throw new Exception("UCoB V4: "+why);}
        const ulong self=9,other=10,twin=101,nael=102,baha=103;
        const uint T=XaiverUcobRaidPreview.Twintania,N=XaiverUcobRaidPreview.Nael,B=XaiverUcobRaidPreview.Bahamut;
        var root=new DirectoryInfo(AppContext.BaseDirectory);
        while(root is not null&&!File.Exists(Path.Combine(root.FullName,"examples/ucob-drk/observed-st-mitigation-p5-v4-team-auto.json")))root=root.Parent;
        Check(root!=null,"source-backed V4 example exists");
        var json=File.ReadAllText(Path.Combine(root!.FullName,"examples/ucob-drk/observed-st-mitigation-p5-v4-team-auto.json"));
        var draft=XaiverTimelineDraft.Open(json);var plan=draft.Validate();var rows=plan.UcobDrkStAssignments;
        Check(rows.Count==25 && rows.All(a=>a.TeamPlan) && plan.UcobDrkReferenceCueCount==65 && plan.UcobDrkChartAnchors.Count==25 &&
            XaiverTimelinePlayback.SupportsDrkContinuous(plan),"same full original editor layout and complete profile authorization");
        var v5source=File.ReadAllText(Path.Combine(root.FullName,"examples/ucob-drk/observed-st-mitigation-p5-v5-team-node-auto.json"));
        var v5draft=XaiverTimelineDraft.Open(v5source);var v5plan=v5draft.Validate();
        Check(v5plan.HasExplicitDrkNodeActions && v5draft.Root["xaiverUcobDrkStAssignments"] is null &&
            v5plan.UcobDrkStAssignments.SequenceEqual(rows) && v5plan.UcobDrkReferenceCueCount==65 &&
            v5plan.UcobDrkChartAnchors.SequenceEqual(plan.UcobDrkChartAnchors) &&
            XaiverTimelinePlayback.SupportsDrkContinuous(v5plan),"V5 directly compiles same 25 assignments from time-axis nodes");
        // The normal host samples context before entering the tank executor.
        // An armed DRK V5 in the wrong job/territory cannot suppress PLD ordinary defense.
        var exactScope = new XaiverTimelineContext(self,32,733);
        foreach(var current in new[]{exactScope,exactScope with {Job=19},exactScope with {Territory=999},exactScope with {Actor=other}})
        {
            var scoped=new XaiverTimelinePlayback();scoped.Load(v5plan);
            Check(!scoped.IsArmed && !scoped.IsAutoFollowEnabled, "loaded V5 alone does not own defense");
            Check(scoped.Arm(exactScope,false,useLiveSkills:true),"exact V5 arm");
            scoped.Observe(current,true,1000);
            Check(scoped.IsArmed==(current==exactScope) && !scoped.IsAutoFollowEnabled,"wrong scope revokes V5 before ordinary combat sender");
        }
        Check(v5plan.DrkOpeningNodes.Explicit&&v5plan.DrkOpeningNodes.Enabled&&v5plan.DrkOpeningNodes.Lanes==plan.DrkOpeningNodes.Lanes,
            "old implicit opening rule becomes two direct hold/release nodes with identical runtime lanes");
        var noControls=XaiverTimelineDraft.Open(v5source);
        var nentries=noControls.Root["Entries"]!.AsArray();
        foreach(var e in nentries.OfType<JsonObject>().Where(e=>e["EntryGroup"] is JsonObject g&&g["Actions"] is JsonArray a&&
            a.OfType<JsonObject>().Any(x=>XaiverTimelineDraft.Text(x,"Type") is "bursthold" or "burstrelease")).ToArray())nentries.Remove(e);
        noControls.Root.Remove("xaiverUcobDrkBurstControls");
        Check(noControls.Validate().DrkOpeningNodes is {Explicit:true,Enabled:false},"no hidden V5 default without direct burst control nodes");
        Check(v5plan.DrkMedicineNodes.Count==4&&v5plan.DrkMedicineNodes.All(n=>n.ItemId==49234),
            "V5 item actions belong to timeline, not global config");
        foreach(var (phase,time) in new[]{(1,38000L),(3,330900L),(3,465700L),(5,855500L)})
            Check(XaiverUcobDrkTeamBurst.NodeMedicineRow(v5plan.DrkMedicineNodes,true,phase,time)==49234&&
                XaiverUcobDrkTeamBurst.NodeMedicineRow(v5plan.DrkMedicineNodes,false,phase,time)==0,"verified explicit potion window and no-consent block");
        Check(XaiverUcobDrkTeamBurst.NodeMedicineRow(v5plan.DrkMedicineNodes,true,3,400000)==0,
            "no file action outside observed windows");
        var v5rows=XaiverObservedEventDraft.Read(v5draft);
        Check(XaiverUcobDrkTeamBurst.AllowsMedicineHold(null,false) &&
            XaiverUcobDrkTeamBurst.AllowsMedicineHold(null,true) &&
            XaiverUcobDrkTeamBurst.AllowsMedicineHold(49234,true) &&
            !XaiverUcobDrkTeamBurst.AllowsMedicineHold(49234,false) &&
            !XaiverUcobDrkTeamBurst.AllowsMedicineHold(0,true),
            "explicit V5 node owns hold only while its effective 120 gate is enabled, legacy V4 unchanged");
        foreach(var (phase,elapsed) in new[]{(3,329000L),(3,455000L),(5,850000L)})
            Check(!XaiverUcobDrkTeamBurst.HoldMedicineStarter(true,phase,elapsed,false,false,
                XaiverUcobDrkTeamBurst.AllowsMedicineHold(49234,false)) &&
                XaiverUcobDrkTeamBurst.HoldMedicineStarter(true,phase,elapsed,false,false,
                XaiverUcobDrkTeamBurst.AllowsMedicineHold(49234,true)),
                "V5 effective disabled medicine never owns later hold; enabled original window preserved");
        var replacedV5=XaiverObservedEventDraft.Replace(v5draft,1,v5rows[1]);
        Check(replacedV5.Validate().UcobDrkStAssignments.SequenceEqual(rows) &&
            replacedV5.Root["xaiverUcobDrkStAssignments"] is null,"editor modifies direct node, never recreates hidden table");
        var removedV5=XaiverObservedEventDraft.Remove(v5draft,1);
        Check(removedV5.Validate().UcobDrkStAssignments.Count==24 && !XaiverTimelinePlayback.SupportsDrkContinuous(removedV5.Validate()),
            "removing actual action cannot leave prior assignment or grant full-file continuous lease");
        static void RejectV5(XaiverTimelineDraft bad) {try {bad.Validate();} catch(FormatException){return;} throw new Exception("invalid V5 node accepted");}
        var invalid=XaiverTimelineDraft.Open(v5source);invalid.Root["xaiverUcobDrkStAssignments"]=draft.Root["xaiverUcobDrkStAssignments"]!.DeepClone();RejectV5(invalid);
        invalid=XaiverTimelineDraft.Open(v5source);
        XaiverObservedEventDraft.ReadNodeActions(invalid.Root).First(r=>r.IsMitigation).Action["Ordinal"]=3;RejectV5(invalid);
        invalid=XaiverTimelineDraft.Open(v5source);
        var duplicate=XaiverObservedEventDraft.ReadNodeActions(invalid.Root).First(r=>r.IsMitigation);
        duplicate.Group["Actions"]!.AsArray().Add(duplicate.Action.DeepClone());RejectV5(invalid);
        var disabled=XaiverTimelineDraft.Open(v5source);
        XaiverObservedEventDraft.ReadNodeActions(disabled.Root).First(r=>r.IsMitigation).Action["Enabled"]=false;
        Check(disabled.Validate().UcobDrkStAssignments.Count==24,"disabled direct node must not submit");
        var noPotion=XaiverTimelineDraft.Open(v5source);
        XaiverObservedEventDraft.ReadNodeActions(noPotion.Root).First(r=>!r.IsMitigation).Action["Enabled"]=false;
        var noPotionPlan=noPotion.Validate();
        Check(noPotionPlan.DrkMedicineNodes.Count==3 &&
            XaiverUcobDrkTeamBurst.NodeMedicineRow(noPotionPlan.DrkMedicineNodes,true,1,38000)==0 &&
            noPotionPlan.UcobDrkReferenceCueCount==65 && noPotionPlan.UcobDrkStAssignments.SequenceEqual(rows),
            "disabled explicit potion does not get re-enabled by global selection or alter mitigation/hints");
        Console.WriteLine("PASS UCoB V5 actual direct mitigation/item actions, exact original 25 assignments and 65 hints, editor and disable gates");

        // V4 opening control shares the actual playback lease and the same one-pull gate
        // consumed by the native tank executor. No new action node or global setting.
        var opening=new XaiverTimelinePlayback();
        var openingContext=new XaiverTimelineContext(self,32,733);
        Check(!opening.ObserveDrkTeamOpening(true,0,false) &&
            !opening.ReleaseDrkTeamOpening(true,1000) && opening.DrkOpeningState==XaiverUcobDrkOpeningState.Inactive,
            "without timeline no hold or manual control");
        opening.Load(plan);
        Check(opening.Arm(openingContext,false,useLiveSkills:false),"arm V4 without live consent");
        opening.Observe(openingContext,true,100_000);
        Check(!opening.ObserveDrkTeamOpening(true,1000,false) && !opening.ReleaseDrkTeamOpening(true,1000),
            "V4 hint only cannot grant control");
        opening.Stop();opening.Load(plan);
        Check(opening.Arm(openingContext,false,useLiveSkills:true),"arm V4 live");
        opening.Observe(openingContext,true,100_000);
        Check(opening.DrkOpeningState==XaiverUcobDrkOpeningState.AwaitingScope &&
            !opening.ReleaseDrkTeamOpening(true,0),"no native evidence yet");
        Check(opening.ObserveDrkTeamOpening(true,6800,false) &&
            opening.DrkOpeningState==XaiverUcobDrkOpeningState.WaitingForTeam,"real native hold is visible");
        var regular = new XaiverTankCombatState(XaiverTankJob.DarkKnight,true,true,false,true,false,false,0,100,
            10000,3000,false,false,false,false);
        Check(XaiverTankRotation.Evaluate(regular,new HashSet<XaiverTankIntent>{XaiverTankIntent.SingleCombo}).Gcd==XaiverTankIntent.SingleCombo,
            "ordinary GCD remains available during P1 hold");
        Check(!opening.ReleaseDrkTeamOpening(false,7000) && !opening.ReleaseDrkTeamOpening(true,41500),
            "manual cannot bypass missing scope or expired gate");
        Check(opening.ReleaseDrkTeamOpening(true,7000) &&
            opening.DrkOpeningState==XaiverUcobDrkOpeningState.ReleasedManually &&
            !opening.ObserveDrkTeamOpening(true,7200,false) &&
            !opening.ReleaseDrkTeamOpening(true,7300),"manual release monotonic in current pull");
        Check(!opening.ObserveDrkTeamOpening(false,8000,false) &&
            opening.DrkOpeningState==XaiverUcobDrkOpeningState.AwaitingScope &&
            !opening.ReleaseDrkTeamOpening(true,8000) &&
            !opening.ObserveDrkTeamOpening(true,9000,false) &&
            opening.DrkOpeningState==XaiverUcobDrkOpeningState.ReleasedManually,
            "temporary scope loss never reholds an already released pull");
        opening.OnDutyWipe(false);
        Check(opening.DrkOpeningState==XaiverUcobDrkOpeningState.Inactive && !opening.ReleaseDrkTeamOpening(true,0),
            "wipe revokes current override");
        opening.Load(plan);Check(opening.Arm(openingContext,false,useLiveSkills:true),"fresh pull after wipe");
        opening.Observe(openingContext,true,200_000);
        Check(opening.ObserveDrkTeamOpening(true,6800,false) && !opening.ObserveDrkTeamOpening(true,36969,true) &&
            opening.DrkOpeningState==XaiverUcobDrkOpeningState.ReleasedByTeam &&
            !opening.ObserveDrkTeamOpening(true,38000,false),"actual buff release remains latched");
        opening.CancelLiveSkills("test cancel");
        Check(opening.DrkOpeningState==XaiverUcobDrkOpeningState.Inactive &&
            !opening.ObserveDrkTeamOpening(true,10000,false),"cancellation revokes hold");
        opening.Stop();opening.Load(plan);Check(opening.Arm(openingContext,false,useLiveSkills:true),"new fallback pull");
        opening.Observe(openingContext,true,300_000);
        Check(opening.ObserveDrkTeamOpening(true,41499,false) && !opening.ObserveDrkTeamOpening(true,41500,false) &&
            opening.DrkOpeningState==XaiverUcobDrkOpeningState.ReleasedFallback,"41.5-second fallback exact");
        opening.Observe(new XaiverTimelineContext(self,32,734),true,350_000);
        Check(opening.DrkOpeningState==XaiverUcobDrkOpeningState.Inactive,"leave duty revokes hold");
        var v3=XaiverTimelinePlan.Parse(File.ReadAllText(Path.Combine(root.FullName,"examples/ucob-drk/observed-st-mitigation-p5-v3-full-layout.json")));
        opening.Load(v3);Check(opening.Arm(openingContext,false,useLiveSkills:true),"original V3 arm");
        opening.Observe(openingContext,true,400_000);
        Check(!opening.ObserveDrkTeamOpening(true,1000,false) && !opening.ReleaseDrkTeamOpening(true,1000) &&
            opening.DrkOpeningState==XaiverUcobDrkOpeningState.Inactive,"original V3 remains unchanged");
        var observed=XaiverObservedEventDraft.Read(draft);
        foreach(var r in observed)
        {
            var a=r.Assignment;var m=XaiverObservedEventDraft.ForProfile(true).Single(m=>m.Phase==a.Phase&&m.Cast==a.Cast&&m.Recipient==a.Recipient);
            Check(XaiverObservedEventDraft.Ordinals(m).Contains(a.Ordinal)&&XaiverObservedEventDraft.Actions(m,a.Ordinal).Contains(a.Action),"editable V4 row");
        }
        var same=XaiverObservedEventDraft.Replace(draft,1,observed[1]);Check(same.Validate().UcobDrkStAssignments.SequenceEqual(rows),"editor keeps original assignments");
        try{XaiverObservedEventDraft.Add(draft,observed[0]);throw new Exception("duplicate accepted");}catch(FormatException){}
        var ld=rows.Single(a=>a.Action==3638);
        Check(ld.Ordinal==4 && XaiverUcobDrkMitigation.Allowed(ld) && !XaiverUcobDrkMitigation.Allowed(ld with{TeamPlan=false})&&
            !XaiverUcobDrkMitigation.Allowed(ld with{Ordinal=2}),"new fourth-only, old second/third semantics unchanged");
        var m2=rows.Single(XaiverUcobDrkMitigation.IsEarlyM2);
        Check(!XaiverUcobDrkMitigation.Allowed(m2 with{Action=7535})&&!XaiverUcobDrkMitigation.Allowed(m2 with{Ordinal=3}),"exact team division");
        Check(XaiverUcobDrkMitigation.ExactTeamCoverage(7393,[1178])&&!XaiverUcobDrkMitigation.ExactTeamCoverage(7393,[746,747,1191])&&
            XaiverUcobDrkMitigation.ExactTeamCoverage(16471,[1894])&&!XaiverUcobDrkMitigation.ExactTeamCoverage(16471,[1839]),"distinct planned layers not falsely covered");
        Check(XaiverUcobDrkMitigation.TeamReprisalInRange(5f)&&!XaiverUcobDrkMitigation.TeamReprisalInRange(5.01f)&&
            !XaiverUcobDrkMitigation.TeamReprisalInRange(float.NaN)&&!XaiverUcobDrkMitigation.TeamReprisalInRange(-1f),
            "Reprisal exact five-yalm boundary");
        Check(XaiverUcobDrkMitigation.TeamReprisalMayWait(5.01f,1f,false,XaiverRaidMitigationDecision.Unavailable)&&
            !XaiverUcobDrkMitigation.TeamReprisalMayWait(5.01f,.6f,false,XaiverRaidMitigationDecision.Unavailable)&&
            !XaiverUcobDrkMitigation.TeamReprisalMayWait(5.01f,1f,false,XaiverRaidMitigationDecision.Stale),
            "range wait only in current legal window");
        Check(XaiverUcobDrkMitigation.EarlyM2CoverageSeconds(8800)==13.2&&
            XaiverUcobDrkMitigation.EarlyM2CoverageSeconds(11500)==10.5,"coverage must survive observed M2 impact with margin");
        // Local ACT two independent clears, all casts anchored relative to M1 (ms).
        long[][] actual=[
            [0,8209,39793,55289,88610,102760,138363,152519,189327],
            [0,8110,39561,54965,88229,102362,138000,152122,188762]
        ];
        foreach(var replayPlan in new[]{plan,v5plan})
        foreach(var offsets in actual)
        foreach(bool consent in new[]{true,false})
        {
            var pb=new XaiverTimelinePlayback();pb.Load(replayPlan);var ctx=new XaiverTimelineContext(self,32,733);
            Check(pb.Arm(ctx,false,useLiveSkills:consent),"arm explicit consent");
            const long baseTick=100000;long time=0;
            XaiverUcobActor Actor(ulong id,uint oid,uint cast=0,long onset=-1,ulong victim=0,long length=0)=>
                new(id,oid,true,false,cast,onset,NativeCastTarget:victim,NativeCastLength:length,NativeActionCast:cast!=0);
            void Frame(bool transition,params XaiverUcobActor[] actors)
            {pb.Observe(ctx,true,baseTick+time);pb.ObserveUcobRaid(actors,transition,false);pb.Process();}
            void Hold(XaiverUcobActor boss,int frames){for(int i=0;i<frames;i++){Frame(false,boss);time+=100;}}
            Hold(Actor(twin,T),10);Hold(Actor(nael,N),25);Hold(Actor(baha,B),30);
            Frame(false,Actor(baha,B,9959,time,0,6000));time+=100;
            Frame(false,Actor(twin+20,T),Actor(nael+20,N));time+=100;
            Frame(true,Actor(twin+20,T),Actor(nael+20,N));time+=100;
            var start=time;
            uint[] ids=[9964,9962,9962,9964,9964,9962,9964,9962,9964];
            var accepted=new List<(XaiverRaidMitigationAssignment A,long When)>();
            bool nativeRefusalExercised=false;
            for(;time<=start+offsets[^1]+6500;time+=100)
            {
                int i=Array.FindLastIndex(offsets,x=>time>=start+x);
                var cast=ids[i];long onset=start+offsets[i];long length=cast==9964?6000:4000;
                bool casting=time<onset+length;
                var victim=i==7?self:other;
                Frame(false,casting?Actor(baha,B,cast,onset,victim,length):Actor(baha,B));
                if(pb.NextLiveSkill() is not {} cue)continue;
                var ticket=cue.DrkMitigationTicket??throw new Exception("unexpected untyped cue");
                var a=ticket.Assignment;
                long now=baseTick+time;
                XaiverRaidMitigationDecision decision;
                if(XaiverUcobDrkMitigation.IsEarlyM2(a))
                {
                    Check(!casting&&time-(start+offsets[2]) is >=8800 and <=11500,"only actual prior second Akh completed window");
                    Check(pb.CheckDrkEarlyM2Submission(cue,baha+1,B,self,now,70,true,false,true)==XaiverRaidMitigationDecision.Stale,
                        "wrong caster cannot grant precast");
                    decision=pb.CheckDrkEarlyM2Submission(cue,baha,B,self,now,70,true,false,true);
                }
                else
                {
                    Check(casting&&ticket.Assignment.Cast==cast,"actual readbar only");
                    var sample=new XaiverRaidMitigationSample(baha,B,5,cast,victim,baseTick+onset,baseTick+onset+length,true);
                    decision=pb.CheckDrkMitigationSubmission(cue,sample,self,now,70,false,true,3000,true,true,false);
                }
                if(decision==XaiverRaidMitigationDecision.Ready)
                {
                    if(replayPlan.HasExplicitDrkNodeActions && !nativeRefusalExercised)
                    {
                        // The native executor returns without FinishLiveSkill when
                        // UseAction rejects. No completion or effect may be inferred.
                        nativeRefusalExercised=true;
                        Check(pb.NextLiveSkill()?.Key==cue.Key &&
                            !pb.Journal.Snapshot().Any(x=>x.Key==$"live-skill:{cue.Key}" && x.State==XaiverTimelineJournalState.Accepted),
                            "V5 native refusal leaves original verified ticket pending; no accepted or effect evidence");
                        continue;
                    }
                    accepted.Add((a,time));
                    pb.FinishLiveSkill(cue,true,"fixture native submission accepted only; effect unobserved");
                    if(replayPlan.HasExplicitDrkNodeActions)
                        Check(pb.Journal.Snapshot().Any(x=>x.Key==$"live-skill:{cue.Key}" &&
                            x.State==XaiverTimelineJournalState.Accepted && x.Detail.Contains("effect unobserved")) &&
                            pb.NextLiveSkill()?.Key!=cue.Key,
                            "V5 accepted submission consumes the cue but is not ActionEffect confirmation");
                }
                else Check(decision==XaiverRaidMitigationDecision.Waiting,"expected timing wait rather than unsafe dispatch: "+decision);
            }
            Check(accepted.Count==(consent?13:0),"all 13 team rows or no consent");
            Check(nativeRefusalExercised==(consent&&replayPlan.HasExplicitDrkNodeActions),
                "V5 refusal branch requires authorized direct node");
            Check(XaiverActionCadence.WaitingForConfirmation(100,99,119) &&
                !XaiverActionCadence.WaitingForConfirmation(100,99,120) &&
                !XaiverActionCadence.WaitingForConfirmation(100,100,1),
                "native sequence wait is bounded; matching sequence is not target-specific ActionEffect proof");
            if(consent)
            {
                var group=accepted.Where(x=>x.A.Cast==9964).ToArray();
                Check(group.Select(x=>x.A.Action).SequenceEqual(new uint[]{7535,16471,7535,16471,7535}),"five alternating group mitigations");
                Check(group[3].When-group[1].When>=90000,"two logs preserve 90s cooldown");
                Check(accepted.Where(x=>x.A.Cast==9962).Select(x=>x.A.Action).SequenceEqual(new uint[]{7531,3634,7393,3636,7531,3634,7393,3638}),
                    "shared distinct layers ordered and fourth invuln only");
            }
        }
        // Early lease cannot revive after an intervening unrelated readbar, a sample gap, or a missed/late Akh2.
        foreach(bool interrupted in new[]{false,true})
        {
            var tracker=new XaiverUcobMitigationOccurrences();
            XaiverUcobActor A(uint cast=0,long onset=-1,long len=0)=>new(baha,B,true,false,cast,onset,NativeCastTarget:other,NativeCastLength:len,NativeActionCast:cast!=0);
            tracker.Observe(1,0,[new(twin,T,true,false,0,-1)],(o,b,c)=>true);
            tracker.Observe(2,100,[new(nael,N,true,false,0,-1)],(o,b,c)=>true);
            tracker.Observe(3,200,[A()],(o,b,c)=>true);
            tracker.Observe(4,300,[new(twin,T,true,false,0,-1),new(nael,N,true,false,0,-1)],(o,b,c)=>true);
            for(long t=400;t<33000;t+=100)
            {
                var actor=t<6400?A(9964,400,6000):t>=8000&&t<12000?A(9962,8000,4000):
                    t>=20000&&t<24000?A(9962,20000,4000):interrupted&&t>=25000&&t<27500?A(9999,25000,2500):A();
                tracker.Observe(5,t,[actor],(o,b,c)=>true,observeGoldenSolo:true);
                var ticket=tracker.Ticket(m2,self,t);
                if(t==28800)Check(ticket.HasValue!=interrupted,"early eligibility after continuously observed, uninterrupted prior Akh2");
                else Check(ticket is null,"never reoffer/mis-time early ticket");
            }
        }
        Console.WriteLine("PASS UCoB V4: two real cast sequences, 5 split group mitigations, cooldown, distinct shared layers/solo4, exact source/consent, interrupted precast rejected, editor round-trip.");
    }
}
