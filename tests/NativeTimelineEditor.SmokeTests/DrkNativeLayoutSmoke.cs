using System.Text.Json.Nodes;
using XaiverRotation.Engine;
using static Xaiver.Dalamud.XaiverTimelineEditorData;

internal static class DrkNativeLayoutSmoke
{
    static void Check(bool valid, string reason)
    { if (!valid) throw new InvalidOperationException(reason); }
    static void Reject(Action check)
    { try { check(); } catch (FormatException) { return; } throw new Exception("Unsafe mixed layout accepted."); }

    internal static void Run()
    {
        var (opened, origin) = ReadDraftFile(Path.Combine(AppContext.BaseDirectory,"drk-v3-layout.json"));
        var (legacy, _) = ReadDraftFile(Path.Combine(AppContext.BaseDirectory,"drk-v3-legacy.json"));
        var plan = opened.Validate();
        var (v5,_)=ReadDraftFile(Path.Combine(AppContext.BaseDirectory,"drk-v5-node-layout.json"));
        var v5plan=v5.Validate();
        Check(v5plan.HasExplicitDrkNodeActions && v5.Root["xaiverUcobDrkStAssignments"] is null &&
            v5plan.UcobDrkStAssignments.Count==25 && v5plan.DrkMedicineNodes.Count==4 &&
            v5plan.UcobDrkStAssignments.Single(a=>a.Action==3638).Ordinal==4 &&
            v5plan.DrkOpeningNodes is {Explicit:true,Enabled:true} &&
            XaiverTimelinePlayback.SupportsDrkContinuous(v5plan),"Native file entry point imports direct V5 skill/item/control actions");
        var v5Temp=Directory.CreateTempSubdirectory("drk-v5-native-editor-test");
        try
        {
            var v5path=Path.Combine(v5Temp.FullName,"saved-v5.json");
            var firstV5=XaiverObservedEventDraft.Read(v5)[0];
            var changed=XaiverObservedEventDraft.Replace(v5,0,new(firstV5.Assignment with{Action=7531},firstV5.ReferenceSeconds));
            WriteNewDraftFile(v5path,changed.ToJson());
            var (v5reopened,_)=ReadDraftFile(v5path);
            Check(JsonNode.DeepEquals(changed.Root,v5reopened.Root) &&
                v5reopened.Validate().UcobDrkStAssignments[0].Action==7531 &&
                v5plan.UcobDrkStAssignments[0].Action==7393 &&
                v5reopened.Validate().UcobDrkStAssignments.Skip(1).SequenceEqual(v5plan.UcobDrkStAssignments.Skip(1)) &&
                v5reopened.Validate().DrkMedicineNodes.SequenceEqual(v5plan.DrkMedicineNodes) &&
                v5reopened.Root["xaiverUcobDrkStAssignments"] is null,
                "Native save/reopen retains actual changed file-owned action and unchanged remaining authority");
            var wrongJob=XaiverTimelineDraft.Open(v5reopened.ToJson());
            XaiverObservedEventDraft.ReadNodeActions(wrongJob.Root).First(x=>x.IsMitigation).Action["JobId"]=19;
            Reject(()=>wrongJob.Validate());
            Check(XaiverTimelineDraft.AbsoluteEntries(v5.Root["Anchors"]!.AsArray(),v5.Root["Entries"]!.AsArray()).Count==92,
                "Native chart ruler includes all 92 action groups (65 hints plus attached/new direct actions).");
        } finally {v5Temp.Delete(true);}
        Console.WriteLine("PASS: actual V5 native ReadDraftFile/write/reopen, 25 native skill actions, four medicine nodes, two burst controls, same-file continuous authorization.");

        var (secondLayout,_) = ReadDraftFile(Path.Combine(AppContext.BaseDirectory,"drk-v3-second-solo-layout.json"));
        var secondPlan=secondLayout.Validate();
        Check(XaiverTimelinePlayback.SupportsDrkContinuous(secondPlan) &&
            secondPlan.UcobDrkStAssignments.Single(x=>x.Action==3638).Ordinal==2 &&
            plan.UcobDrkStAssignments.Single(x=>x.Action==3638).Ordinal==3 &&
            secondPlan.UcobDrkStAssignments.Where(x=>x.Action!=3638).SequenceEqual(plan.UcobDrkStAssignments.Where(x=>x.Action!=3638)) &&
            JsonNode.DeepEquals(secondLayout.Root["Anchors"],opened.Root["Anchors"]) &&
            JsonNode.DeepEquals(secondLayout.Root["Entries"],opened.Root["Entries"]),
            "Actual native editor ReadDraftFile can load second-solo full variant independently, original unchanged.");
        var oldPlan = legacy.Validate();
        Check(XaiverObservedEventDraft.HasReferenceLayout(opened) && !XaiverObservedEventDraft.HasReferenceLayout(legacy),
            "Original native editor uses the normal PTL layout for combined document only.");
        Check(opened.Format==XaiverTimelineDraftFormat.Ptl && opened.Root["Anchors"]!.AsArray().Count==14 &&
            opened.Root["Entries"]!.AsArray().Count==68 && plan.UcobDrkReferenceCueCount==68 &&
            opened.Root["Anchors"]!.AsArray().OfType<JsonObject>().Count(a=>XaiverTimelineDraft.Flag(a,"IsPhaseAnchor"))==5,
            "Full source chart must preserve all 14 anchors, five phases and 68 action groups.");
        Check(plan.UcobDrkStAssignments.Count==23 && oldPlan.UcobDrkStAssignments.SequenceEqual(plan.UcobDrkStAssignments) &&
            JsonNode.DeepEquals(legacy.Root["xaiverUcobDrkStAssignments"], opened.Root["xaiverUcobDrkStAssignments"]) &&
            plan.Preview.SequenceEqual(oldPlan.Preview) && plan.CanArm && plan.HasLiveSkillNodes && !plan.CanAutoFollowHints,
            "Exactly 23 native assignments and original guard, no reference promotion.");
        Check(plan.Evaluate(1_100_000, [new(9897,19_638),new(9897,100_778),new(9942,445_851)]).Count==0 &&
            plan.WatchedActions.Count==0 && !plan.HasJobOptionNodes && !plan.HasNativePartyRaidwideIntents,
            "Nominal seconds/legacy casts cannot dispatch a hint or skill into native playback.");
        Check(XaiverTimelineDraft.AbsoluteEntries(opened.Root["Anchors"]!.AsArray(),opened.Root["Entries"]!.AsArray()).Count==68,
            "Actual editor timeline ruler includes all source actions.");
        var shared=opened.SharedAnchorDraft();
        Check(JsonNode.DeepEquals(shared.Root["Anchors"],opened.Root["Anchors"]) &&
            !shared.Validate().IsUcobDrkStMitigation && !shared.Validate().HasLiveSkillNodes && shared.Validate().Job==0,
            "Shared boss anchors do not transfer DRK execution authority.");
        var first=XaiverObservedEventDraft.Read(opened)[0];
        var modified=XaiverObservedEventDraft.Replace(opened,0,new(first.Assignment with { Action=7531 },null));
        Check(JsonNode.DeepEquals(opened.Root["Entries"],modified.Root["Entries"]) &&
            JsonNode.DeepEquals(opened.Root["Anchors"],modified.Root["Anchors"]) &&
            modified.Validate().UcobDrkStAssignments[0].Action==7531 &&
            opened.Validate().UcobDrkStAssignments[0].Action==7393,
            "Native edit retains full original reference chart and does not mutate the source.");
        var tmp=Directory.CreateTempSubdirectory("drk-native-editor-test");
        try {
            var copy=Path.Combine(tmp.FullName,"saved.json");
            WriteNewDraftFile(copy,modified.ToJson());
            var (reopened,_)=ReadDraftFile(copy);
            Check(JsonNode.DeepEquals(reopened.Root,modified.Root) && reopened.Validate().UcobDrkReferenceCueCount==68,
                "Actual editor save/reopen retains native data and reference chart.");
        } finally { tmp.Delete(true); }
        var bad=XaiverTimelineDraft.Open(opened.ToJson());
        bad.Root["Entries"]![0]!["EntryGroup"]!["Actions"]![0]!["Type"]="queueaction";
        Reject(()=>bad.Validate());
        bad.Root["Entries"]![0]!["Enabled"]=false;
        Reject(()=>bad.Validate()); // never permit even dormant legacy auto nodes
        bad=XaiverTimelineDraft.Open(opened.ToJson());bad.Root.Remove("Entries");
        Reject(()=>bad.Validate());
        bad=XaiverTimelineDraft.Open(opened.ToJson());bad.Root["Entries"]![0]!["Offset"]=9999;
        Reject(()=>bad.Validate());

        // Exercise the same native occurrence and queue entry point with the merged plan,
        // once without consent and once with consent/recipient changed.
        const ulong self=9, other=10, twin=101;
        const long baseTick=1_000_000;
        var context=new XaiverTimelineContext(self,32,733);
        foreach(bool consent in new[]{false,true})
        {
            var playback=new XaiverTimelinePlayback();playback.Load(plan);
            Check(playback.Arm(context,false,useLiveSkills:consent),"Manual arm of merged plan.");
            void Frame(long time,uint cast=0,long onset=-1,ulong target=0) {
                playback.Observe(context,true,baseTick+time);
                playback.ObserveUcobRaid([new(twin,XaiverUcobRaidPreview.Twintania,true,false,cast,onset,
                    NativeCastTarget:target,NativeCastLength:cast!=0?4000:0)],false,false);
                playback.Process();
            }
            Frame(0);
            Frame(100,9897,100,self);
            var cue=playback.NextLiveSkill();
            Check(consent ? cue is { ActionId:7393, DrkMitigationTicket:not null } : cue is null,
                "Only actual confirmed self buster can enter native mitigation queue.");
            Frame(200,9897,100,other);
            Check(playback.NextLiveSkill() is null,"Changed recipient retires native ticket; never backfills.");
            playback.OnDutyWipe(false);
            Check(playback.NextLiveSkill() is null,"Wipe resets merged plan native queue.");
        }
        // The same real imported V3 plan, with explicit same-duty authorization.
        var scope=new XaiverDrkContinuousScope(context,9,70,280,"exact eight-member identity fixture");
        XaiverTimelinePlayback Lease()
        {
            var pb=new XaiverTimelinePlayback();pb.Load(plan);
            Check(pb.EnableDrkContinuous(scope,false,true,true,baseTick),"explicit same duty grant");
            return pb;
        }
        void Observe(XaiverTimelinePlayback pb,long at,bool combat,bool alive=true,bool rotation=true,bool intermission=false,
            XaiverDrkContinuousScope? actual=null)
            =>pb.ObserveDrkContinuous(actual??scope,combat,alive,rotation,intermission,baseTick+at);
        void Pull(XaiverTimelinePlayback pb,long at,ulong boss)
        {
            Observe(pb,at,false);
            Observe(pb,at+100,true);
            Check(pb.IsArmed&&pb.IsDrkContinuousEnabled,"only fresh idle-to-combat rearm");
            pb.Observe(context,true,baseTick+at+100);
            pb.ObserveUcobRaid([new(boss,XaiverUcobRaidPreview.Twintania,true,false,0,-1)],false,false);pb.Process();
            Observe(pb,at+200,true);
            pb.Observe(context,true,baseTick+at+200);
            pb.ObserveUcobRaid([new(boss,XaiverUcobRaidPreview.Twintania,true,false,9897,100,NativeCastTarget:self,NativeCastLength:4000)],false,false);pb.Process();
        }
        var cont=Lease();
        Check(!cont.IsArmed&&cont.NextLiveSkill()==null,"lease alone no action");
        Pull(cont,100,twin);
        var firstCue=cont.NextLiveSkill()??throw new Exception("initial real TBN ticket missing");
        Check(firstCue.DrkMitigationTicket!.Value.Assignment.Ordinal==1,"first ordinal");
        cont.FinishLiveSkill(firstCue,true,"fixture native accepted");
        Check(cont.NextLiveSkill()==null,"first receipt consumed");
        for(int pull=0;pull<3;pull++)
        {
            long at=1000+1000*pull;
            Check(cont.ConfirmDrkContinuousWipe(scope,baseTick+at),"confirmed native wipe retains consent");
            Check(cont.NextLiveSkill()==null&&!cont.IsArmed&&cont.ObservedUcobPhase==0&&
                !cont.PendingVerifiedDrkTbn(self,baseTick+at).Any(),"wipe resets phase/tickets/fired and MP demand");
            Observe(cont,at+100,true,rotation:false); // stale InCombat remains
            Check(!cont.IsArmed,"no arm from old combat flag");
            Observe(cont,at+200,false,rotation:false);
            Check(!cont.IsArmed&&cont.IsDrkContinuousEnabled,"wait for player to re-enable original rotation");
            Pull(cont,at+300,twin+(ulong)pull+1);
            var newCue=cont.NextLiveSkill()??throw new Exception("next fresh native TBN ticket missing");
            Check(newCue.DrkMitigationTicket!.Value.Assignment.Ordinal==1,"new pull resets ordinal");
            cont.FinishLiveSkill(newCue,true,"fixture native accepted once");
            Check(cont.NextLiveSkill()==null,"no repeat receipt");
        }
        cont.CancelDrkContinuous("manual stop");Check(!cont.IsDrkContinuousEnabled&&!cont.IsArmed,"manual stop revokes");
        var invalid=Lease();Observe(invalid,100,true);Check(!invalid.IsDrkContinuousEnabled,"initial combat without fresh idle edge refused");
        invalid=Lease();Observe(invalid,100,false);Observe(invalid,800,true);Check(!invalid.IsDrkContinuousEnabled,"stale idle edge refused");
        invalid=Lease();Pull(invalid,100,twin);Observe(invalid,400,false);
        Check(invalid.IsDrkContinuousEnabled&&!invalid.IsArmed&&invalid.NextLiveSkill()==null,"unconfirmed combat end suspends, never rearms");
        Observe(invalid,500,true);Check(!invalid.IsDrkContinuousEnabled,"false combat transition cannot replay");
        invalid=Lease();Pull(invalid,100,twin);Observe(invalid,400,true,alive:false);
        Check(invalid.DrkContinuousMayAwaitWipe&&!invalid.IsArmed&&invalid.NextLiveSkill()==null,"individual death atomically clears gameplay");
        Observe(invalid,500,true,alive:true);Check(!invalid.IsDrkContinuousEnabled,"individual resurrection does not authorize replay");
        invalid=Lease();Pull(invalid,100,twin);Observe(invalid,400,true,alive:false);
        Check(invalid.ConfirmDrkContinuousWipe(scope,baseTick+500),"death followed by actual wipe can retain session-only consent");
        Observe(invalid,600,false,rotation:false,alive:false);Observe(invalid,700,false,rotation:false);Pull(invalid,800,twin+21);
        Check(invalid.NextLiveSkill()?.DrkMitigationTicket?.Assignment.Ordinal==1,"actual wipe only, fresh pull");
        invalid=Lease();Pull(invalid,100,twin);Observe(invalid,400,true,rotation:false);
        Check(!invalid.IsDrkContinuousEnabled&&!invalid.IsArmed,"ordinary rotation off revokes");
        foreach(var wrong in new[]{scope with {Level=69},scope with {Duty=281},scope with {Entity=12},
            scope with {Roster="changed roster"},scope with {Context=context with {Job=19}},scope with {Context=context with {Territory=777}}})
        {
            invalid=Lease();Observe(invalid,100,false,actual:wrong);Check(!invalid.IsDrkContinuousEnabled,"changed exact session identity");
        }
        invalid=Lease();invalid.Load(plan);Check(!invalid.IsDrkContinuousEnabled,"reload revokes even same plan");
        invalid=Lease();invalid.ResetForNewSession();Check(!invalid.IsDrkContinuousEnabled&&invalid.Plan==null,"restart clears session");
        invalid=Lease();invalid.Unload();Check(!invalid.IsDrkContinuousEnabled,"unload revokes");
        invalid=Lease();Pull(invalid,100,twin);Check(invalid.ConfirmDrkContinuousWipe(scope,baseTick+400),"wipe");
        Observe(invalid,500,false,rotation:false);
        Observe(invalid,180000,false,rotation:false);
        Check(invalid.IsDrkContinuousEnabled&&!invalid.IsArmed,"same duty prep break does not require redundant consent");
        Pull(invalid,180100,twin+55);Check(invalid.NextLiveSkill()!=null,"same exact party after long break rearm");
        invalid=Lease();Pull(invalid,100,twin);Check(invalid.ConfirmDrkContinuousWipe(scope,baseTick+400),"wipe");
        Observe(invalid,500,false,rotation:true);
        Check(invalid.ConfirmDrkContinuousWipe(scope,baseTick+510),"duplicate native wipe");
        Observe(invalid,600,true,rotation:true);Check(!invalid.IsArmed,"duplicate wipe needs another fresh idle");
        invalid=Lease();Pull(invalid,100,twin);Check(invalid.ConfirmDrkContinuousWipe(scope,baseTick+400),"wipe");
        Observe(invalid,500,false,rotation:false);Observe(invalid,600,true,rotation:false);
        Check(!invalid.IsDrkContinuousEnabled,"new combat while rotation remains off cannot arm late");
        invalid=Lease();Pull(invalid,100,twin);Observe(invalid,400,false,rotation:true,intermission:true);
        Observe(invalid,500,false,rotation:false,intermission:true);Observe(invalid,600,true,rotation:false);
        Check(invalid.IsArmed&&invalid.DrkContinuousMayWaitRotation,"recognized intermission keeps original pull only");
        Observe(invalid,700,true,rotation:true);
        Check(invalid.IsArmed&&invalid.DrkContinuousStage==XaiverDrkContinuousStage.ActivePull,"manual rotation re-enable, no new arm");
        // Real parsed timeline playback plus the same pause gate attached to the
        // ordinary framework sender. Preserve authorization, never start or replay.
        var held=Lease();Pull(held,100,twin);
        var beforePull=held.Elapsed;
        Observe(held,400,false,rotation:true,intermission:true);
        var hold=new XaiverDrkIntermissionRotationHold();
        bool Suspend(bool enabled=true,bool alive=true,bool controls=true,bool contextMatches=true,
            XaiverDrkContinuousScope? current=null)=>hold.Suspend(current??scope,held.Plan,
                held.DrkContinuousStage,enabled,alive,controls,contextMatches);
        XaiverDrkIntermissionRotationDecision CheckFrame(bool combat,bool target,bool enabled=true,
            bool alive=true,bool controls=true,bool matching=true,XaiverDrkContinuousScope? current=null)=>
            hold.Observe(current??scope,held.Plan,held.DrkContinuousStage,enabled,alive,controls,matching,combat,target);
        Check(!Suspend(enabled:false)&&!Suspend(alive:false)&&!Suspend(controls:false)&&!Suspend(contextMatches:false),
            "never retain a stopped, dead, closed or mismatched ordinary controller");
        Check(Suspend()&&hold.Pending&&held.IsArmed,"recognized retained mode owns no frame during cutscene");
        Check(CheckFrame(false,false)==XaiverDrkIntermissionRotationDecision.Wait,"no combat cannot resume");
        Check(CheckFrame(true,true)==XaiverDrkIntermissionRotationDecision.Wait,"intermission stage cannot resume,even if target exists");
        Observe(held,500,true,rotation:true);
        Check(held.IsArmed&&held.DrkContinuousStage==XaiverDrkContinuousStage.ActivePull&&held.Elapsed>=beforePull,
            "same authorized pull preserved, no fresh arm");
        Check(CheckFrame(true,false)==XaiverDrkIntermissionRotationDecision.Wait,"missing or immune target cannot resume");
        Check(CheckFrame(true,true)==XaiverDrkIntermissionRotationDecision.Resume&&!hold.Pending,
            "fresh combat and legal target releases pause only");
        Check(CheckFrame(true,true)==XaiverDrkIntermissionRotationDecision.None,"one-shot pause receipt");
        held=Lease();Pull(held,100,twin);Observe(held,400,false,rotation:true,intermission:true);
        Check(Suspend(),"recreate held pull");hold.Reset();
        Check(CheckFrame(true,true)==XaiverDrkIntermissionRotationDecision.None,"explicit stop clears pause without starting");
        Check(Suspend(),"recreate held pull");
        Check(CheckFrame(true,true,current:scope with {Roster="changed"})==XaiverDrkIntermissionRotationDecision.Stop&&!hold.Pending,
            "roster loss revokes ordinary continuation");
        Check(Suspend(),"recreate held pull");
        Check(CheckFrame(true,true,alive:false)==XaiverDrkIntermissionRotationDecision.Stop,"death revokes");
        Check(Suspend(),"recreate held pull");
        Check(CheckFrame(true,true,controls:false)==XaiverDrkIntermissionRotationDecision.Stop,"controls closed revoke");
        Check(Suspend(),"recreate held pull");
        held.CancelDrkContinuous("explicit stop");
        Check(CheckFrame(true,true)==XaiverDrkIntermissionRotationDecision.Stop,"lost timeline lease revokes");
        Check(!new XaiverTimelinePlayback().IsDrkContinuousEnabled,"fresh application default OFF");
        // Exact same file parsed through the original native editor, then intentional load.
        var outside=new XaiverDrkLoadContext(123,32,129,0,true,false,false);
        var inside=outside with {Territory=733,Duty=280,Level=70};
        XaiverTimelinePlayback Pending(XaiverDrkLoadContext request)
        {
            var pb=new XaiverTimelinePlayback();pb.Load(plan);
            Check(!pb.HasDrkAuthorization,"ordinary draft/preview Load is inert");
            Check(pb.RequestDrkLoad(request,false,baseTick),"explicit load intent");
            Check(pb.IsDrkPendingLoad&&!pb.IsArmed&&pb.NextLiveSkill()==null,"pending not executable");
            return pb;
        }
        void LoadFrame(XaiverTimelinePlayback pb,XaiverDrkLoadContext ctx,XaiverDrkContinuousScope? native,long ms,
            bool combat=false,bool alive=true,bool rotation=true)
        {
            pb.ObserveDrkLoad(ctx,native,combat,alive,rotation,baseTick+ms);
            pb.ObserveDrkContinuous(native,combat,alive,rotation,false,baseTick+ms);
        }
        var load=Pending(outside);
        LoadFrame(load,outside,null,100,rotation:false);
        load.OnDrkTerritoryChanged(733);
        LoadFrame(load,outside with {Transitioning=true,ContentId=0,Job=0},null,200,rotation:false);
        LoadFrame(load,inside,null,300,rotation:false);
        LoadFrame(load,inside,scope,400,combat:true,rotation:true);
        Check(load.IsDrkPendingLoad&&!load.IsArmed,"existing combat never arms");
        LoadFrame(load,inside,scope,500,rotation:false);
        Check(load.IsDrkPendingLoad&&!load.IsArmed,"wait for original rotation");
        LoadFrame(load,inside,scope,600);
        Check(load.IsDrkContinuousEnabled&&!load.IsDrkPendingLoad&&!load.IsArmed,"verified first idle grants existing lease");
        Pull(load,700,twin);
        Check(load.NextLiveSkill() is {ActionId:7393},"fresh boss cast after new combat generates original ticket");
        Check(load.ConfirmDrkContinuousWipe(scope,baseTick+1000),"native wipe retains bound lease");
        LoadFrame(load,inside,scope,1100,rotation:false);
        Pull(load,1200,twin+11);
        Check(load.NextLiveSkill() is {ActionId:7393},"second native pull without further confirmation");
        load.OnDrkTerritoryChanged(129);Check(!load.HasDrkAuthorization,"bound lease revoked on leave");
        foreach(var wrong in new[]{outside with {Territory=777},outside with {Duty=281},
            outside with {ContentId=456},outside with {Job=19},outside with {Blocked=true},
            outside with {LoggedIn=false}})
        {
            load=Pending(outside);LoadFrame(load,wrong,null,100);
            Check(!load.HasDrkAuthorization&&!load.IsArmed,"wrong destination / identity / mode cancels pending");
        }
        load=Pending(outside);load.OnDrkTerritoryChanged(999);load.OnDrkTerritoryChanged(733);
        Check(!load.HasDrkAuthorization,"wrong territory event followed by correct duty cannot recover intent");
        load=Pending(outside);LoadFrame(load,inside with {Level=69},null,100);
        Check(!load.HasDrkAuthorization,"wrong synced level cannot bind");
        load=Pending(inside);LoadFrame(load,inside,scope,100,rotation:false);
        LoadFrame(load,inside,scope with {Roster="different"},200,rotation:false);
        Check(!load.HasDrkAuthorization,"changed known roster revokes prebind intent");
        load=Pending(inside);LoadFrame(load,inside,scope,100,combat:true);
        Check(!load.IsArmed&&load.IsDrkPendingLoad,"direct duty intent never joins ongoing pull");
        LoadFrame(load,inside,scope,200);LoadFrame(load,inside,scope,900,combat:true);
        Check(!load.HasDrkAuthorization&&!load.IsArmed,"stale idle edge revoked");
        load=Pending(outside);load.CancelDrkContinuous("manual stop");Check(!load.HasDrkAuthorization,"manual stop clears pending");
        load=Pending(outside);load.Unload();Check(!load.HasDrkAuthorization,"unload clears pending");
        load=Pending(outside);load.ResetForNewSession();Check(!load.HasDrkAuthorization,"restart clears pending");
        load=Pending(outside);load.Load(plan);Check(!load.HasDrkAuthorization,"reload clears pending");
        load=new();load.Load(plan);Check(!load.RequestDrkLoad(inside,true,baseTick),"explicit request in combat refused");
        Console.WriteLine("PASS explicit V3 load activation: outside pending, duty entrance, exact roster, initial native idle/combat, original cast and repeat wipe, mismatch/stop/reload/inert draft.");
        Console.WriteLine("PASS DRK V3 continuous exact session: repeated confirmed wipes, fresh idle/combat, unchanged manual rotation, reset ticket/phase/MP demand, false edge/death/reload/roster/stop refusals.");
        Console.WriteLine("PASS: full DRK native editor V3, actual ReadDraftFile/save/reopen, 14 anchors/68 reference groups/23 native assignments; no old automatic replay; consent/cast/recipient/wipe.");
    }
}
