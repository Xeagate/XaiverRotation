using XaiverRotation.Engine;

namespace XaiverRotation.SmokeTests;

internal static class XaiverTimelineNoticeTests
{
    public static void Run()
    {
        static void Check(bool ok,string message){if(!ok)throw new Exception(message);}
        var plan=XaiverTimelinePlan.Parse("""
        {"Meta":{"Name":"提示","JobId":32,"TerritoryId":55},"Root":{"Type":"parallel","Children":[
          {"Type":"action","Action":{"Type":"ShowHint","Message":"P1 原場｜挑釁｜雙塔尼亞（Twintania，NPC 1482）：確認指定王"}},
          {"Type":"action","Action":{"Type":"ShowHint","Text":"暗黑布道：確認團減"}}]}}
        """);
        var context=new XaiverTimelineContext(42,32,55);
        var pb=new XaiverTimelinePlayback();
        pb.Load(plan);
        Check(pb.ActiveNotices(1000).Count==0,"Loaded preview is not a live cue");
        Check(pb.EnableAutoHints(context,false),"Original follow");
        void Frame(long tick,bool combat,bool dead=false){pb.Observe(context,combat,tick,dead);pb.Process();}
        Frame(1000,false);Frame(1100,true);
        var source=pb.Recent.ToArray();
        var rows=pb.ActiveNotices(1100);
        Check(rows.Count==2 && rows[0].Title=="挑釁｜雙塔尼亞" && rows[0].IconAction==7533 &&
            rows[0].Style==XaiverTimelineNotice.Tone.Target && rows[0].Detail=="確認指定王" &&
            rows[1].Style==XaiverTimelineNotice.Tone.Defense && rows[1].RemainingMs==4500,"Multi cue/precise target");
        Check(pb.Recent.SequenceEqual(source),"No mutation to existing textual cues");
        Frame(2100,true);
        Check(pb.ActiveNotices(2100)[0].RemainingMs==3500 && pb.ActiveNotices(2601).Count==0,"Actual elapsed and stale host");
        Frame(5600,true);
        Check(pb.ActiveNotices(5600).Count==0&&pb.Recent.Count==2,"Expires only presentation");
        Frame(5700,false);
        Check(pb.ActiveNotices(5700).Count==0,"Combat exit");
        Frame(5800,true);
        Check(pb.ActiveNotices(5800).Count==2,"Next pull gets fresh cues");
        Frame(5900,true,true);Check(pb.ActiveNotices(5900).Count==0,"Death");
        Frame(6000,true);Check(pb.ActiveNotices(6000).Count==0,"No replay after raise");
        pb.OnDutyWipe(true);Check(pb.ActiveNotices(6000).Count==0,"Wipe");
        pb.Unload();Check(pb.ActiveNotices(6000).Count==0,"Unload");
        // A real PTL early phase anchor clears an unexpired old cue, not just its timer.
        var ptl=XaiverTimelinePlan.Parse("""
          {"Anchors":[{"Guid":"a","Time":0,"Sync":{"Type":"InCombat"}},
            {"Guid":"b","Time":10,"IsPhaseAnchor":true,"Sync":{"Type":"CastStart","ActionId":601,"NpcNameId":700,"WindowBefore":3,"WindowAfter":3}},
            {"Guid":"end","Time":20}],"Entries":[
            {"StartAnchorGuid":"a","Offset":7.5,"EntryGroup":{"Type":"action","Action":{"Type":"ShowHint","Text":"舊階段"}}},
            {"StartAnchorGuid":"b","Offset":0.5,"EntryGroup":{"Type":"action","Action":{"Type":"ShowHint","Text":"新階段"}}}]}
        """);
        pb.Load(ptl);Check(pb.Arm(context,false),"Original PTL arm");
        Frame(10000,true); Frame(17500,true);
        Check(pb.ActiveNotices(17500).Single().Title=="舊階段","Old phase cue");
        pb.Observe(context,true,18000);pb.RecordCast(601,18000,42,700,false);pb.Process();
        Check(pb.ActiveNotices(18000).Count==0,"Actual phase retires old unexpired notice");
        Frame(18500,true);Check(pb.ActiveNotices(18500).Single().Title=="新階段","Actual phase starts new notice");
        pb.Stop();Check(pb.ActiveNotices(18500).Count==0,"Stop");
        var invalid=XaiverTimelineNotice.Layout.Normalize(float.NaN,float.PositiveInfinity,10000,-5);
        Check(invalid.X==.5f&&invalid.Y==.18f&&invalid.Width==860&&invalid.Scale==.75f,"Safe layout");
        Check(XaiverTimelineNotice.Read(Enumerable.Repeat(source[0],10).ToArray(),0).Count==4,"Bounded rows");
        var start=XaiverTimelineNotice.Motion.At(4500,1);
        var middle=XaiverTimelineNotice.Motion.At(2500,1);
        var end=XaiverTimelineNotice.Motion.At(0,float.NaN);
        Check(start.Progress==1&&start.Entry==0&&middle.Entry==1&&middle.Orbit==MathF.PI&&end.Exit==0&&end.Progress==0,"Bounded effect animation and time");
        Console.WriteLine("PASS live timeline notice read-only cue source, clock, layout, target labels and lifecycle");
    }
}
