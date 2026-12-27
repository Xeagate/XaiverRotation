using System.Text.Json.Nodes;
using XaiverRotation.Engine;
namespace XaiverRotation.SmokeTests;

internal static class XaiverUwuTypedRaidwideTests
{
    public static void Run()
    {
        void Assert(bool b,string m){if(!b)throw new Exception(m);}
        uint[] jobs=[19,20,21,22,23,24,25,27,28,30,31,32,33,34,35,37,38,39,40,41,42];
        foreach(uint job in jobs)
        foreach(int round in new[]{1,2})
        foreach(int delay in new[]{10,50})
        {
            var (pb,ctx,tick,lease)=XaiverUwuTypedReplay.Build(9,job,12,round,downtime:delay);
            Assert(lease.HasValue==(job!=24),$"UWU correct actual lease job{job} round{round}");
            if(lease is { } l)
            {
                Assert(l.Territory==777&&l.Action==11143&&l.BossOid==0x221E&&l.Ordinal==round&&l.Boss==12&&
                    l.EndsAt-l.StartedAt==4000,"Exact source event");
                Assert(pb.GigaflareLease(9,job,tick)==null&&pb.PartyRaidwideLease(9,job,tick+251)==null&&
                    pb.PartyRaidwideLease(99,job,tick)==null&&pb.PartyRaidwideLease(9,99,tick)==null,
                    "Cross dungeon old UCoB API/wrong actor/wrong job/stale reject");
                Assert(pb.CompletePartyRaidwideLease(l,tick)&&!pb.CompletePartyRaidwideLease(l,tick),"Single actual acceptance");
                Assert(pb.NextLiveSkill()==null,"Old generic executor does not receive typed cue");
            }
            pb.OnDutyWipe(false);Assert(pb.PartyRaidwideLease(9,job,tick)==null,"Wipe");
        }
        foreach(string bad in new[]{"gap","clone","missing","wrongactor","target","duration","late","cancel","death","nohide"})
            Assert(XaiverUwuTypedReplay.Build(9,32,12,scenario:bad).Lease==null,"Reject "+bad);
        foreach(string bad in new[]{"skippredation","cancelvisual"})
            Assert(XaiverUwuTypedReplay.Build(9,32,12,2,scenario:bad).Lease==null,"Reject "+bad);
        Assert(XaiverUwuTypedReplay.Build(9,32,12,3).Lease==null,"Third untargetable only reference");
        Assert(XaiverUwuTypedReplay.Build(9,32,12,consent:false).Lease==null,"No consent");
        // Cross-dungeon mismatch and third ordinal rejected at original parser.
        var draft=XaiverTimelineDraft.NewPtl();draft.Root["Meta"]!["TerritoryId"]=777;
        var row=new JsonObject();XaiverTimelineDraft.ConfigurePartyMitigation(row,1,777);row["Enabled"]=true;
        ((JsonArray)draft.Root["Entries"]![0]!["EntryGroup"]!["Actions"]!).Add(row);
        Assert(draft.Validate().HasNativeUwuEventIntents&&!draft.Validate().HasNativeUcobEventIntents,"Original editor UWU intent");
        void Reject(Action mutate){mutate();try{XaiverTimelinePlan.Parse(draft.ToJson());throw new Exception("bad plan accepted");}catch(FormatException){}}
        Reject(()=>row["Event"]!["Ordinal"]=3);
        row["Event"]!["Ordinal"]=1;
        Reject(()=>row["Event"]!["BossBaseId"]=8168);
        row["Event"]!["BossBaseId"]=8734;
        Reject(()=>row["Event"]!["ActionId"]=9942);
        row["Event"]!["ActionId"]=11143;
        Reject(()=>draft.Root["Meta"]!["TerritoryId"]=733);
        Console.WriteLine("PASS: UWU typed original PTL, 84 job/round/speed native traces, exact Ultima lifecycle, three rejected as reference-only, cancel/gap/identity/cross-scope.");
    }
}
