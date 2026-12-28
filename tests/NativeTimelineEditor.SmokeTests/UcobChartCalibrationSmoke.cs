using System.Text.Json.Nodes;
using XaiverRotation.Engine;
using static Xaiver.Dalamud.XaiverTimelineEditorData;

internal static class UcobChartCalibrationSmoke
{
    private static void Check(bool condition,string reason)
    {if(!condition)throw new InvalidOperationException(reason);}
    public static void Run()
    {
        var(draft,_)=ReadDraftFile(Path.Combine(AppContext.BaseDirectory,"drk-v3-layout.json"));
        var plan=draft.Validate();
        var(legacy,_)=ReadDraftFile(Path.Combine(AppContext.BaseDirectory,"drk-v3-legacy.json"));
        var chart=plan.UcobDrkChartAnchors;
        Check(chart.Count==8&&legacy.Validate().UcobDrkChartAnchors.Count==0&&
            plan.UcobDrkStAssignments.Count==23&&plan.UcobDrkReferenceCueCount==68&&
            plan.WatchedActions.Count==0,"Original source mapping only; legacy graph has no fabricated mapping.");
        var snapshot=draft.ToJson();
        var modified=XaiverTimelineDraft.Open(snapshot);
        modified.Root["Anchors"]![1]!["Sync"]!["ActionId"]=9942;
        Check(modified.Validate().UcobDrkChartAnchors.Count==7,"Edited original skill ID loses source attribution.");
        modified=XaiverTimelineDraft.Open(snapshot);
        modified.Root["Anchors"]![1]!["Enabled"]=false;
        Check(modified.Validate().UcobDrkChartAnchors.Count==7,"Disabled anchor cannot claim live comparison.");
        const uint T=XaiverUcobRaidPreview.Twintania,N=XaiverUcobRaidPreview.Nael,B=XaiverUcobRaidPreview.Bahamut;
        const ulong self=9,other=10,twin=101,nael=102,baha=103;
        var ctx=new XaiverTimelineContext(self,32,733);
        foreach(long shift in new long[]{0,150_000})
        {
            var pb=new XaiverTimelinePlayback();pb.Load(plan);Check(pb.Arm(ctx,false),"Arm hint only.");
            long at=0; const long baseline=1_000_000;
            XaiverUcobActor Actor(ulong instance,uint oid,uint cast=0,long onset=-1,ulong target=0,long length=0)
                =>new(instance,oid,true,false,cast,onset,NativeCastTarget:target,NativeCastLength:length,NativeActionCast:cast!=0);
            void Frame(bool transition,params XaiverUcobActor[] actors)
            {
                pb.Observe(ctx,true,baseline+at);pb.ObserveUcobRaid(actors,transition,false);pb.Process();at+=100;
                Check(pb.NextLiveSkill() is null,"Chart observation never grants queue authority.");
            }
            void Idle(long duration,params XaiverUcobActor[] actors)
            {for(long n=0;n<duration;n+=100)Frame(false,actors);}
            void Cast(ulong instance,uint oid,uint action,long length)
            {
                var start=at;
                for(long n=0;n<length;n+=100)Frame(false,Actor(instance,oid,action,start,other,length));
                Frame(false,Actor(instance,oid));
            }
            Frame(false,Actor(twin,T));
            Idle(shift,Actor(twin,T));
            var first=at; Cast(twin,T,9897,4000);
            Cast(twin,T,9897,4000); Cast(twin,T,9897,4000);
            Frame(false,Actor(nael,N)); // actual targetable phase, not nominal first cast hint
            Idle(shift,Actor(nael,N)); Frame(false,Actor(baha,B));
            Cast(baha,B,9941,4000); Cast(baha,B,9942,6000);
            Cast(baha,B,9941,4000); Cast(baha,B,9942,6000);
            Cast(baha,B,9941,4000); Cast(baha,B,9942,6000);
            Cast(baha,B,9941,4000); Cast(baha,B,9959,4000);
            Frame(false,Actor(twin+10,T),Actor(nael+10,N));
            Frame(true,Actor(twin+10,T),Actor(nael+10,N));
            Cast(baha,B,9964,6000); Cast(baha,B,9964,6000); Cast(baha,B,9964,6000);
            var evidence=pb.UcobChartEvidence;
            Check(evidence.Count==8&&evidence.All(e=>e.State==XaiverUcobChartCalibration.EvidenceState.RetainedStart)&&
                evidence.Single(e=>e.Anchor.Phase==1&&e.Anchor.Ordinal==1).Readbar.Start==first&&
                evidence.Single(e=>e.Anchor.Phase==3&&e.Anchor.Cast==9941).Anchor.Ordinal==4&&pb.UcobChartPhases.Count==5,
                "Fast/slow phases bind all eight exact original readbars by phase/actor/ordinal without nominal seconds.");
            Check(evidence.All(e=>e.Readbar.BossOid==e.Anchor.BossOid)&&draft.ToJson()==snapshot&&
                plan.Evaluate(at,[]).Count==0,"Projection never mutates chart graph or adds its executable groups.");
            pb.OnDutyWipe(false);
            Check(pb.UcobChartEvidence.Count==0&&pb.UcobChartPhases.Count==0&&pb.NextLiveSkill() is null,
                "Wipe clears chart evidence; new pull cannot reuse observations.");
        }
        {
            var pb=new XaiverTimelinePlayback();pb.Load(plan);Check(pb.Arm(ctx,false,useLiveSkills:true),"Test actual consent path.");
            void Frame(long t,params XaiverUcobActor[] actors)
            {pb.Observe(ctx,true,1000+t);pb.ObserveUcobRaid(actors,false,false);pb.Process();}
            Frame(0,new XaiverUcobActor(twin,T,true,false,0,-1));
            Frame(100,new XaiverUcobActor(twin,T,true,false,9897,100,NativeCastTarget:self,NativeCastLength:4000,NativeActionCast:true));
            Check(pb.UcobChartEvidence.Single().State==XaiverUcobChartCalibration.EvidenceState.ObservedStart&&
                pb.NextLiveSkill() is { ActionId:7393,DrkMitigationTicket:not null},"Same actual native ticket, chart has no extra queue.");
            Frame(200,new XaiverUcobActor(twin,T,true,false,9897,100,NativeCastTarget:other,NativeCastLength:4000,NativeActionCast:true));
            Check(pb.NextLiveSkill() is null&&pb.UcobChartEvidence.Single().State==XaiverUcobChartCalibration.EvidenceState.Invalidated,
                "Retired recipient invalidates chart projection and no backfill.");
            Frame(300,new XaiverUcobActor(twin,T,true,false,9897,100,NativeCastTarget:self,NativeCastLength:4000,NativeActionCast:true));
            Check(pb.UcobChartEvidence.Single().State==XaiverUcobChartCalibration.EvidenceState.Invalidated&&pb.NextLiveSkill() is null,
                "Same cast/recipient returning cannot revive retired chart/ticket.");
        }
        {
            var pb=new XaiverTimelinePlayback();pb.Load(plan);Check(pb.Arm(ctx,false),"Fresh read-only.");
            pb.Observe(ctx,true,1000);pb.ObserveUcobRaid([new(twin,T,true,false,0,-1)],false,false);
            pb.Observe(ctx,true,2000);pb.ObserveUcobRaid([new(twin,T,true,false,9897,1000,NativeCastTarget:self,NativeCastLength:4000,NativeActionCast:true)],false,false);
            Check(pb.UcobChartEvidence.Count==0,"Sampling gap cannot manufacture a verified ordinal even at an exact time.");
        }
        {
            var pb=new XaiverTimelinePlayback();pb.Load(plan);Check(pb.Arm(ctx,false),"Fresh read-only.");
            void Frame(long t,uint cast=0,long onset=-1,bool nativeAction=false)
            {
                pb.Observe(ctx,true,10000+t);pb.ObserveUcobRaid([new(twin,T,true,false,cast,onset,NativeCastTarget:other,
                    NativeCastLength:cast==0?0:4000,NativeActionCast:nativeAction)],false,false);
            }
            Frame(0);
            for(long t=100;t<4100;t+=100)Frame(t,9897,100,false);
            Frame(4100);
            for(long t=4200;t<8200;t+=100)Frame(t,9897,4200,true);
            Frame(8200);Frame(8300,9897,8300,true);
            Check(pb.UcobChartEvidence.Count==0,"An earlier non-Action cast cannot establish a later proven chart ordinal.");
        }
        Console.WriteLine("PASS: original eight UCoB chart CastStart projections, actual fast/slow native phase observations, recipient retirement/gap/wipe, no chart queue.");
    }
}
