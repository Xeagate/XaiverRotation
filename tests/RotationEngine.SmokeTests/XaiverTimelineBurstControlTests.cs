using System.Text.Json.Nodes;
using XaiverRotation.Engine;

namespace XaiverRotation.SmokeTests;
internal static class XaiverTimelineBurstControlTests
{
    public static void Run()
    {
        static void Check(bool b,string why){if(!b)throw new Exception("Burst Control: "+why);}
        var both=XaiverTimelineBurstLane.Sixty|XaiverTimelineBurstLane.OneTwenty;
        var all=XaiverTimelineBurstControls.Overrides(32,both);
        Check(all.Any(o=>o.Key==XaiverTimelineBurstControls.Hold120Key&&!o.Enabled)&&
            all.Any(o=>o.Key==XaiverTimelineBurstControls.Align60Key&&!o.Enabled)&&
            all.Count==2 && all.All(o=>!o.Key.StartsWith("skill:")),
            "both actual registered option controls and real DRK starters");
        Check(XaiverTimelineBurstControls.Overrides(20,XaiverTimelineBurstLane.Sixty)
            .Any(o=>o.Key==XaiverTimelineBurstControls.MeleeNo60Key&&o.Enabled),"existing melee 60 toggle");
        Check(XaiverTimelineBurstControls.Supported(31)==XaiverTimelineBurstLane.OneTwenty,
            "other jobs only explicit supported knobs");
        Check(XaiverTimelineBurstControls.HoldsExplicitStarter(30,2258,36958,100,both)&&
            XaiverTimelineBurstControls.HoldsExplicitStarter(31,2878,0,100,both)&&
            !XaiverTimelineBurstControls.HoldsExplicitStarter(20,53,0,100,both),
            "explicit action cannot bypass temporary burst lock; ordinary GCD not blocked");
        // Original editor PTL nodes; both action types participate in the ordinary
        // explicit per-pull job-option lease; no skill queue.
        const string pt="""
        {"Meta":{"JobId":32,"TerritoryId":733},"Anchors":[{"Guid":"a","Time":0,"Sync":{"Type":"InCombat"}},
        {"Guid":"c","Time":15,"IsPhaseAnchor":true,"Sync":{"Type":"CastStart","ActionId":9897,"NpcNameId":1482}},
        {"Guid":"end","Time":30,"IsEndAnchor":true}],
        "Entries":[{"Guid":"hold","Name":"延後爆發","StartAnchorGuid":"a","Offset":0,"EntryGroup":{"Type":"action","Action":{"Type":"bursthold","JobId":32,"Lanes":3,"MaxSeconds":20}}},
        {"Guid":"release","Name":"開啟爆發","StartAnchorGuid":"a","Offset":8,"EntryGroup":{"Type":"action","Action":{"Type":"burstrelease","JobId":32,"Lanes":3}}}]}
        """;
        var draft=XaiverTimelineDraft.Open(pt);
        var plan=XaiverTimelineDraft.Open(draft.ToJson()).Validate();
        Check(plan.HasJobOptionNodes&&!plan.HasLiveSkillNodes&&!plan.CanAutoFollowHints,"visible nodes roundtrip, no sender");
        var pb=new XaiverTimelinePlayback();var ctx=new XaiverTimelineContext(2,32,733);
        pb.Load(plan);Check(pb.Arm(ctx,false,useJobOptions:false),"no consent arm");
        pb.Observe(ctx,true,1000);pb.Process();
        Check(pb.JobOptionsFor(32).Count==0,"unapproved no hold");
        pb.Stop();pb.Load(plan);Check(pb.Arm(ctx,false,useJobOptions:true),"ordinary PTL explicit author consent");
        pb.Observe(ctx,true,10_000);pb.Process();
        Check(pb.ActiveBurstHold(32)==both&&pb.JobOptionsFor(32).SequenceEqual(all)&&pb.NextLiveSkill()==null,
            "ordinary editor hold changes shared effective option registry only");
        Check(pb.JobOptionsFor(19).Count==0,"job isolation");
        bool Contains(string key,uint row)=>key=="skill:3625"&&row is 3625 or 7390;
        Check(XaiverTimelineJobOptionPolicy.EffectiveSkill(pb.JobOptionsFor(32),7390,true,Contains)&&
            XaiverTimelineBurstControls.HoldsExplicitStarter(32,3625,7390,100,pb.ActiveBurstHold(32))&&
            !XaiverTimelineBurstControls.HoldsExplicitStarter(32,3639,0,100,pb.ActiveBurstHold(32))&&
            XaiverTimelineJobOptionPolicy.EffectiveSkill(pb.JobOptionsFor(32),3617,true,Contains),
            "real Delirium veto and ordinary Hard Slash unmodified");
        pb.Observe(ctx,true,18_000);pb.Process();
        Check(pb.ActiveBurstHold(32)==0&&pb.JobOptionsFor(32).Count==0&&
            !XaiverTimelineJobOptionPolicy.EffectiveSkill(pb.JobOptionsFor(32),7390,false,Contains),
            "opening node restores saved skill off, never forces on");
        pb.OnDutyWipe(false);Check(pb.JobOptionsFor(32).Count==0,"wipe");
        pb.Load(plan);Check(pb.Arm(ctx,false,useJobOptions:true),"rearm");pb.Observe(ctx,true,30_000);pb.Process();
        Check(pb.ActiveBurstHold(32)==both,"next pull re-applies");pb.Stop();Check(pb.JobOptionsFor(32).Count==0,"stop");
        var noRelease=XaiverTimelineDraft.Open(pt);noRelease.Root["Entries"]!.AsArray().RemoveAt(1);
        pb.Load(noRelease.Validate());Check(pb.Arm(ctx,false,useJobOptions:true),"bounded no release");pb.Observe(ctx,true,50_000);pb.Process();
        pb.Observe(ctx,true,70_000);pb.Process();Check(pb.ActiveBurstHold(32)==0,"bounded expiry");
        pb.Stop();pb.Load(noRelease.Validate());Check(pb.Arm(ctx,false,useJobOptions:true),"phase cancellation");
        pb.Observe(ctx,true,80_000);pb.Process();
        pb.Observe(ctx,true,95_000);pb.RecordCast(9897,95_000,101,1482,false);pb.Process();
        Check(pb.ActiveBurstHold(32)==0,"observed new phase retires old delay");
        pb.Stop();pb.Load(noRelease.Validate());Check(pb.Arm(ctx,false,useJobOptions:true),"cancel pending");
        pb.Observe(ctx,true,100_000);pb.Process();pb.CancelLiveSkills("test");Check(pb.ActiveBurstHold(32)==0,"cancellation clears hold");

        var root=new DirectoryInfo(AppContext.BaseDirectory);
        while(root!=null&&!File.Exists(Path.Combine(root.FullName,"examples/ucob-drk/observed-st-mitigation-p5-v4-team-auto.json")))root=root.Parent;
        var v4=XaiverTimelineDraft.Open(File.ReadAllText(Path.Combine(root!.FullName,"examples/ucob-drk/observed-st-mitigation-p5-v4-team-auto.json")));
        var baseline=v4.Validate();
        Check(baseline.DrkOpeningNodes.Enabled&&!baseline.DrkOpeningNodes.Explicit,"legacy V4 delay retained");
        var anchors=v4.Root["Anchors"]!.AsArray();var entries=v4.Root["Entries"]!.AsArray();
        var releaseAt=entries.OfType<JsonObject>().Single(e=>XaiverTimelineDraft.Text(e,"Name")=="P1｜延遲爆發");
        JsonObject Node(string name,string type,string anchor,double offset,int id,string trigger)
        {
            var act=new JsonObject{["Type"]=type,["JobId"]=32,["Lanes"]=3,["Trigger"]=trigger,["Enabled"]=true};
            if(type=="burstrelease")act["MaxSeconds"]=41.5;
            return new JsonObject{["Guid"]=Guid.NewGuid().ToString(),["Name"]=name,["StartAnchorGuid"]=anchor,["Offset"]=offset,
                ["Enabled"]=true,["EntryGroup"]=new JsonObject{["Id"]=id,["Name"]=name,["Type"]="action",["Actions"]=new JsonArray(act)}};
        }
        var h=Node("P1 延後爆發","bursthold",anchors[0]!["Guid"]!.ToString(),0,1001,"PullStart");
        var r=Node("P1 開啟爆發","burstrelease",releaseAt["StartAnchorGuid"]!.ToString(),
            XaiverTimelineDraft.Seconds(releaseAt,"Offset"),1002,"TeamOrFallback");
        v4.Root["xaiverUcobDrkBurstControls"]=1;entries.Add(h);entries.Add(r);
        var explicitPlan=XaiverTimelineDraft.Open(v4.ToJson()).Validate();
        Check(explicitPlan.DrkOpeningNodes==new XaiverUcobOpeningNodes(true,true,both)&&
            explicitPlan.UcobDrkReferenceCueCount==65&&explicitPlan.UcobDrkStAssignments.SequenceEqual(baseline.UcobDrkStAssignments)&&
            explicitPlan.UcobDrkChartAnchors.SequenceEqual(baseline.UcobDrkChartAnchors),"V4 two actual nodes, inert 65 refs + original native profile");
        pb.Load(explicitPlan);Check(pb.Arm(ctx,false,useLiveSkills:true),"V4 original authorization");pb.Observe(ctx,true,120_000);
        Check(pb.ObserveDrkTeamOpening(true,6800,false)&&pb.JobOptionsFor(32).SequenceEqual(all),"V4 delegates to same actual control registry");
        Check(!pb.ObserveDrkTeamOpening(true,37000,true)&&pb.JobOptionsFor(32).Count==0,"observed team release same registry");
        pb.OnDutyWipe(false);pb.Load(explicitPlan);Check(pb.Arm(ctx,false,useLiveSkills:true),"V4 new pull");
        pb.Observe(ctx,true,180_000);Check(pb.ObserveDrkTeamOpening(true,41499,false)&&!pb.ObserveDrkTeamOpening(true,41500,false)&&
            pb.JobOptionsFor(32).Count==0,"41.5 fallback restore");
        pb.Stop();h["Enabled"]=false;var disabled=v4.Validate();
        Check(disabled.DrkOpeningNodes.Explicit&&!disabled.DrkOpeningNodes.Enabled,"disabled one V4 pair releases all hold safely");
        pb.Load(disabled);Check(pb.Arm(ctx,false,useLiveSkills:true),"disabled V4 can retain mitigation");pb.Observe(ctx,true,200_000);
        Check(!pb.ObserveDrkTeamOpening(true,1000,false)&&pb.JobOptionsFor(32).Count==0,"no V4 hold when disabled");
        entries.Remove(h);entries.Remove(r);var deleted=v4.Validate();Check(deleted.DrkOpeningNodes.Explicit&&!deleted.DrkOpeningNodes.Enabled,
            "removing explicit nodes doesn't revive legacy implicit hold");
        Console.WriteLine("PASS actual timeline burst hold/release editor roundtrip, real shared registry overrides, V4 native opening, fallback, phase, consent/wipe/cancel and saved-off preservation");
    }
}
