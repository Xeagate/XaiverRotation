using XaiverRotation.Engine;
namespace XaiverRotation.SmokeTests;

internal static class XaiverUcobGigaflareReferenceTests
{
    public static void Run()
    {
        void Assert(bool ok, string message) { if (!ok) throw new Exception(message); }
        const uint T = XaiverUcobRaidPreview.Twintania, N = XaiverUcobRaidPreview.Nael, B = XaiverUcobRaidPreview.Bahamut;
        XaiverUcobActor Actor(ulong id,uint oid,uint cast=0,long onset=-1,long duration=0,ulong target=0)
            => new(id,oid,true,false,cast,onset,NativeCastTarget:target,NativeCastLength:duration);
        uint[] jobs = [19,20,21,22,23,24,25,27,28,30,31,32,33,34,35,37,38,39,40,41,42];
        var expected = new uint[][] {
            [3540,7535],[7549],[7388,7535],[7549],[7405],[],[7560],[7560],[188,16538],
            [7549],[16889,2887],[16471,7535],[3613],[7549],[7560],[16160,7535],[16012],[7549],[24298],[7549],[7560]};
        foreach(var (job,i) in jobs.Select((j,i)=>(j,i)))
        {
            var a=XaiverUcobGigaflareReference.Actions(job,70);
            Assert(a.Select(x=>x.Row).SequenceEqual(expected[i]), $"LV70 candidate coverage {job}");
            foreach(var m in a)
            {
                Assert(!XaiverUcobGigaflareReference.Actions(job,m.Level-1).Any(x=>x.Row==m.Row),"Below unlock");
                Assert(XaiverUcobGigaflareReference.Actions(job,m.Level).Any(x=>x.Row==m.Row),"At unlock");
            }
            Assert(XaiverUcobGigaflareReference.Actions(job,100).SequenceEqual(a),"Encounter cap");
        }
        foreach(var job in jobs)
        foreach(int offset in new[]{0,5000})
        {
            var plan=XaiverTimelinePlan.Parse(XaiverTimelinePlan.UcobRaidPreviewSource());
            var pb=new XaiverTimelinePlayback();
            var ctx=new XaiverTimelineContext(9,job,733);
            pb.Load(plan);
            Assert(pb.Arm(ctx,false,useLiveSkills:true),"Existing observer opt-in");
            long t=0;
            void Frame(params XaiverUcobActor[] actors)
            {
                pb.Observe(ctx,true,100_000+t);
                pb.ObserveUcobRaid(actors,false,false);
                pb.Process();
                Assert(pb.NextLiveSkill() is null,"Read-only evidence never becomes skill ticket.");
                t+=100;
            }
            Frame(Actor(10,T));
            for(int k=0;k<offset/100;k++)Frame(Actor(10,T));
            Frame(Actor(11,N));
            Frame(Actor(12,B));
            for(int round=1;round<=4;round++)
            {
                var start=t;
                for(int k=0;k<60;k++)Frame(Actor(12,B,9942,start,6000));
                Frame(Actor(12,B));
                Assert(pb.Recent.Count(x=>x.Key.StartsWith("gigaflare-reference:"))==round,"Exactly one hint per round");
            }
            var fifth=t;
            Frame(Actor(12,B,9942,fifth,6000));
            Assert(pb.Recent.Count(x=>x.Key.StartsWith("gigaflare-reference:"))==4,"Reject extra ordinal");
            pb.OnDutyWipe(false);
            Assert(pb.NextLiveSkill() is null && pb.Recent.Count==0,"Wipe no stale reference");
        }
        foreach(string bad in new[]{"gap","clone","missing","cancel","target","length","changed","wrongphase","death","late"})
        {
            var preview=new XaiverUcobRaidPreview();
            var reference=new XaiverUcobGigaflareReference();
            long t=0;
            XaiverUcobGigaflareEvidence? Frame(XaiverUcobActor[] actors,bool suppress=false)
            {
                preview.Observe(t,actors,false,false,suppress);
                var r=reference.Observe(preview,t,actors,true,suppress); t+=100; return r;
            }
            Frame([Actor(10,T)]);
            if(bad=="wrongphase") { Assert(Frame([Actor(12,B,9942,t,6000)]) is null,"No phase2"); continue; }
            Frame([Actor(11,N)]);
            Frame([Actor(12,B)]);
            if(bad=="gap")t+=700;
            var start=t;
            if(bad=="late")start-=1000;
            var a=Actor(12,B,9942,start,bad=="length"?3000:6000,bad=="target"?9u:0u);
            var first=Frame(bad=="clone"?[a,Actor(13,B)]:bad=="missing"?[]:bad=="changed"?[a with {Instance=13}]:[a],bad=="death");
            if(bad=="cancel")
            {
                Assert(first.HasValue,"Initially observed");
                Assert(Frame([Actor(12,B)]) is null,"Cancel");
                Assert(Frame([Actor(12,B,9942,start,6000)]) is null,"No canceled cast resurrection");
            }
            else Assert(first is null,$"Rejected {bad}");
        }
        Console.WriteLine("UCoB Gigaflare reference: 21 jobs, level gates, 42 parser/observer runs, four native rounds, invalid evidence; NO submission.");
    }
}
