using XaiverRotation.Engine;

namespace XaiverRotation.SmokeTests;

internal static class XaiverUcobDrkMitigationTests
{
    public static void Run()
    {
        const ulong self = 9, other = 10, twin = 101, nael = 102, baha = 103;
        const uint T = XaiverUcobRaidPreview.Twintania, N = XaiverUcobRaidPreview.Nael, B = XaiverUcobRaidPreview.Bahamut;
        void Assert(bool expected, string message) { if (!expected) throw new Exception(message); }
        XaiverUcobActor Actor(ulong id, uint oid, uint cast = 0, long onset = -1, ulong victim = 0, long length = 0)
            => new(id, oid, true, false, cast, onset, NativeCastTarget: victim, NativeCastLength: length);
        var tbn = new XaiverRaidMitigationAssignment(1, 9897, 2, 7393, XaiverRaidMitigationRecipient.Self);
        var group = new XaiverRaidMitigationAssignment(3, 9942, 2, 16471, XaiverRaidMitigationRecipient.Party);
        var inv = new XaiverRaidMitigationAssignment(4, 9910, 2, 3638, XaiverRaidMitigationRecipient.Self);
        Assert(XaiverUcobDrkMitigation.Allowed(tbn) && XaiverUcobDrkMitigation.Allowed(group) &&
            XaiverUcobDrkMitigation.Allowed(inv) &&
            !XaiverUcobDrkMitigation.Allowed(inv with { Ordinal = 1 }) &&
            !XaiverUcobDrkMitigation.Allowed(inv with { Phase = 2 }) &&
            !XaiverUcobDrkMitigation.Allowed(tbn with { Recipient = XaiverRaidMitigationRecipient.Party }) &&
            !XaiverUcobDrkMitigation.Allowed(group with { Cast = 9941 }), "Only pinned encounter assignments.");
        // Same sequence at two heavily differing absolute timestamps. An early
        // or late kill changes timestamps, not the boss cast/recipient/ordinal.
        foreach (long offset in new long[] { 0, 95_000 })
        {
            var o = new XaiverUcobMitigationOccurrences();
            var preview = new XaiverUcobRaidPreview();
            long at = offset;
            void Frame(long tick, params XaiverUcobActor[] actors)
            {
                preview.Observe(tick, actors, false, false, true);
                o.Observe(preview.Phase, tick, actors, preview.MatchesMitigationCaster);
            }
            Frame(at, Actor(twin, T));
            at += 100;
            Frame(at, Actor(twin, T, 9897, at, other, 4000));
            Assert(o.Ticket(tbn with { Ordinal = 1 }, self, at) is null, "Co-tank first buster must not use personal TBN.");
            for (int i=0;i<40;i++) Frame(at+(i+1)*100, Actor(twin,T,9897,at,other,4000));
            at += 4100;
            Frame(at, Actor(twin,T,9897,at,self,4000));
            var ticket = o.Ticket(tbn,self,at) ?? throw new Exception("Second verified self cast should offer TBN.");
            Assert(o.Ticket(tbn,self,at) is null, "Duplicate assignment offers only one ticket.");
            var sample = new XaiverRaidMitigationSample(twin,T,1,9897,self,at,at+4000,true);
            XaiverRaidMitigationDecision Check(XaiverRaidMitigationSample s, long tick, bool covered=false, bool ready=true,
                uint mp=3000, uint level=70, bool ordinal=true) =>
                XaiverUcobDrkMitigation.Check(ticket,s,self,tick,32,733,level,true,ordinal,covered,ready,mp);
            Assert(Check(sample,at+200)==XaiverRaidMitigationDecision.Waiting, "Wait for actual mitigation window.");
            Assert(Check(sample,at+1000)==XaiverRaidMitigationDecision.Ready, "Actual 3s cast remainder is legal.");
            Assert(Check(sample with { Recipient=other },at+1000)==XaiverRaidMitigationDecision.WrongRecipient, "Tank swap must suppress.");
            Assert(Check(sample with { Recipient=0 },at+1000)==XaiverRaidMitigationDecision.UnknownRecipient, "Unknown recipient must suppress.");
            Assert(Check(sample with { Boss=twin+1 },at+1000)==XaiverRaidMitigationDecision.WrongBossOrPhase, "Wrong boss.");
            Assert(Check(sample with { Phase=4 },at+1000)==XaiverRaidMitigationDecision.WrongBossOrPhase, "Wrong phase.");
            Assert(Check(sample,at+3500)==XaiverRaidMitigationDecision.Stale, "Never backfill late.");
            Assert(Check(sample with { StartedAt=at+700 },at+1000)==XaiverRaidMitigationDecision.Stale, "Recast changed.");
            Assert(Check(sample,at+1000,covered:true)==XaiverRaidMitigationDecision.AlreadyCovered &&
                   Check(sample,at+1000,mp:2999)==XaiverRaidMitigationDecision.Unavailable &&
                   Check(sample,at+1000,ready:false)==XaiverRaidMitigationDecision.Unavailable &&
                   Check(sample,at+1000,level:69)==XaiverRaidMitigationDecision.InvalidCast &&
                   Check(sample,at+1000,ordinal:false)==XaiverRaidMitigationDecision.UnverifiedOrdinal, "Resource, status, level, continuity gates.");
            Frame(at+100,Actor(twin,T,9897,at,other,4000));
            Frame(at+200,Actor(twin,T,9897,at,self,4000));
            Assert(!o.IsCurrent(ticket,at+200), "Observed target change permanently retires this cast even if it returns.");
            Frame(at+1000,Actor(twin,T,9897,at,self,4000));
            Assert(!o.Verified, "Sampling gap invalidates ordinal.");
            o.Reset(); preview.Reset();
            Assert(!o.IsCurrent(ticket,at+1000), "Wipe invalidates ticket.");
            Frame(at+1100,Actor(twin+7,T));
            Assert(o.Ticket(tbn,self,at+1100) is null, "New pull cannot reuse old ordinal.");
            Frame(at+1200,Actor(twin+7,T,9897,at+1200,self,4000));
            var cancelled = o.Ticket(tbn with { Ordinal=1 },self,at+1200) ?? throw new Exception("Fresh pull cast.");
            Frame(at+1300,Actor(twin+7,T));
            Assert(!o.Verified && !o.IsCurrent(cancelled,at+1300), "Interrupted cast invalidates ordinal and pending ticket.");
        }
        // Exercise actual timeline parser + playback, not only standalone policy.
        const string json = """
            {"Meta":{"Name":"黑騎 ST 讀條流程","JobId":32,"TerritoryId":733},
             "xaiverRaidPreview":"ucob-observed-raid-v1","xaiverUcobDrkStMitigation":1,
             "xaiverUcobDrkStAssignments":[
              {"Phase":1,"Cast":9897,"Ordinal":2,"ActionId":7393,"Recipient":"Self"}]}
            """;
        var plan = XaiverTimelinePlan.Parse(json);
        Assert(plan.IsUcobDrkStMitigation && plan.HasLiveSkillNodes && !plan.CanAutoFollowHints &&
            plan.UcobDrkStAssignments.Count==1 && plan.Preview[0].Label.Contains("死刑"), "Observed plan parser and readable row.");
        foreach (var bad in new[] { json.Replace("733","734"), json.Replace("32,","19,"),
            json.Replace("7393","3638"), json.Replace("Self","Party"), json.Replace("\"Ordinal\":2,",""),
            json.Replace("}]}","},{\"Phase\":1,\"Cast\":9897,\"Ordinal\":2,\"ActionId\":7531,\"Recipient\":\"Self\"}]}") })
        {
            try { XaiverTimelinePlan.Parse(bad); throw new Exception("Bad plan accepted."); }
            catch (FormatException) { }
        }
        foreach(bool consent in new[]{false,true})
        {
            var playback = new XaiverTimelinePlayback();
            playback.Load(plan);
            var context = new XaiverTimelineContext(self,32,733);
            long baseTick = 100_000;
            Assert(playback.Arm(context,false,useLiveSkills:consent),"Scoped manual arm.");
            void Frame(long t, params XaiverUcobActor[] actors)
            {
                playback.Observe(context,true,baseTick+t);
                playback.ObserveUcobRaid(actors,false,false);
                playback.Process();
            }
            Frame(0,Actor(twin,T));
            for(long i=100;i<=4100;i+=100) Frame(i,Actor(twin,T,9897,100,other,4000));
            Assert(playback.NextLiveSkill() is null,"Actual first co-tank buster stays empty.");
            Frame(4200,Actor(twin,T,9897,4200,self,4000));
            if(!consent) Assert(playback.NextLiveSkill() is null &&
                !playback.PendingVerifiedDrkTbn(self,baseTick+4200).Any(),"No consent means read-only, no MP reserve.");
            else
            {
                var cue=playback.NextLiveSkill() ?? throw new Exception("Scoped playback offers self mitigation.");
                Assert(cue.ActionId==7393 && cue.DrkMitigationTicket.HasValue &&
                    playback.ReservesDrkMitigation(true,baseTick+4200),"Typed pending defense prevents normal duplicate.");
                Assert(playback.PendingVerifiedDrkTbn(self,baseTick+4200).SequenceEqual([cue]) &&
                    playback.PendingVerifiedDrkTbn(self,baseTick+4200).SequenceEqual([cue]) &&
                    !playback.PendingVerifiedDrkTbn(other,baseTick+4200).Any() &&
                    !playback.PendingVerifiedDrkTbn(self,baseTick+4800).Any(),
                    "Fresh authorized self demand view is read-only; no stale sample or other actor.");
                for(long i=4300;i<=5200;i+=100) Frame(i,Actor(twin,T,9897,4200,self,4000));
                var s=new XaiverRaidMitigationSample(twin,T,1,9897,self,baseTick+4200,baseTick+8200,true);
                Assert(playback.CheckDrkMitigationSubmission(cue,s,self,baseTick+5200,70,false,true,3000)
                    ==XaiverRaidMitigationDecision.Ready,"Native-bound live permission after actual cast.");
                Frame(5300,Actor(twin,T,9897,4200,other,4000));
                Assert(playback.NextLiveSkill() is null && !playback.ReservesDrkMitigation(true,baseTick+5300) &&
                    !playback.PendingVerifiedDrkTbn(self,baseTick+5300).Any(),
                    "Actual playback cancels a changed recipient and frees reservation.");
            }
            playback.OnDutyWipe(false);
            Assert(playback.NextLiveSkill() is null,"Wipe clears actual playback queue.");
        }
        // Real phase observer + explicit P4 second buster and P3 second raidwide.
        // Vary phase lengths without changing the event ordering.
        foreach (int stretch in new[]{0, 100})
        {
            var tracker = new XaiverUcobMitigationOccurrences();
            var raid = new XaiverUcobRaidPreview();
            long t=0;
            void Frame(params XaiverUcobActor[] a)
            {
                raid.Observe(t,a,false,false,true);
                tracker.Observe(raid.Phase,t,a,raid.MatchesMitigationCaster);
                t+=100;
            }
            void Hold(XaiverUcobActor actor, int frames)
            { for(int n=0;n<frames;n++) Frame(actor); }
            Hold(Actor(twin,T),10+stretch);
            Hold(Actor(nael,N),10+stretch);
            Hold(Actor(baha,B),10+stretch);
            long first=t;
            Hold(Actor(baha,B,9942,first,0,6000),60);
            Hold(Actor(baha,B),5);
            Frame(Actor(baha,B,9942,t,0,6000));
            Assert(tracker.Ticket(group,self,t-100) is not null,"P3 second raidwide matches irrespective phase speed.");
            Hold(Actor(baha,B,9942,t-100,0,6000),59);
            Frame(Actor(baha,B,9959,t,0,6000));
            // Phase boundary uses native Grand Octet signal and two active add actors,
            // no fixed planned offset and no opening boss identity may impersonate an add.
            Frame(Actor(twin+20,T),Actor(nael+20,N));
            Assert(raid.Phase==4 && tracker.Verified,"Actual P4 transition.");
            long raven=t;
            for(int n=0;n<40;n++) Frame(Actor(twin+20,T),Actor(nael+20,N,9910,raven,other,4000));
            Assert(tracker.Ticket(inv,self,t-100) is null,"First Ravensbeak not the planned invuln.");
            Frame(Actor(twin+20,T),Actor(nael+20,N));
            long second=t;
            Frame(Actor(twin+20,T),Actor(nael+20,N,9910,second,self,4000));
            Assert(tracker.Ticket(inv,self,second) is not null,"P4 second self Ravensbeak plans invulnerability.");
        }
        // Team mitigation uses the verified known raid cast, not a target guess.
        var raidTicket = new XaiverRaidMitigationTicket(group,baha,B,0,50_000,56_000);
        var raidSample = new XaiverRaidMitigationSample(baha,B,3,9942,other,50_000,56_000,true);
        Assert(XaiverUcobDrkMitigation.Check(raidTicket,raidSample,self,52_000,32,733,70,true,true,false,true,0)
            == XaiverRaidMitigationDecision.Ready, "Known raidwide is distinct from a self buster.");
        var invTicket = new XaiverRaidMitigationTicket(inv,nael,N,self,100_000,104_000);
        var invSample = new XaiverRaidMitigationSample(nael,N,4,9910,self,100_000,104_000,true);
        Assert(XaiverUcobDrkMitigation.Check(invTicket,invSample,self,101_000,32,733,70,true,true,false,true,0)
            == XaiverRaidMitigationDecision.Ready, "Planned P4 second Ravensbeak, self target only.");
        Assert(XaiverUcobDrkMitigation.Check(invTicket,invSample with { Recipient=other },self,101_000,32,733,70,true,true,false,true,0)
            == XaiverRaidMitigationDecision.WrongRecipient, "Never invuln for co-tank.");
    }
}
