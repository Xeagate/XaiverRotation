using System.Text.Json.Nodes;
using XaiverRotation.Engine;
namespace XaiverRotation.SmokeTests;
internal static class XaiverTopTypedRaidwideTests
{
    public static void Run()
    {
        void Check(bool ok,string why){if(!ok)throw new Exception(why);}
        uint[] jobs=[19,20,21,22,23,24,25,27,28,30,31,32,33,34,35,37,38,39,40,41,42];
        foreach(uint job in jobs)foreach(int delay in new[]{10,100})
        {
            var (pb,ctx,tick,l)=XaiverTopTypedReplay.Build(9,job,12,delay);
            Check(l.HasValue,"TOP eligible Lv90 "+job);
            var lease=l!.Value;
            Check(lease.Territory==1122&&lease.Action==31573&&lease.BossOid==0x3D65&&lease.Ordinal==1&&lease.Boss==12&&lease.EndsAt-lease.StartedAt==5000,"TOP exact spec");
            Check(pb.PartyRaidwideLease(9,job,tick+251)==null&&pb.PartyRaidwideLease(99,job,tick)==null&&pb.GigaflareLease(9,job,tick)==null,"TOP stale/old scope");
            Check(pb.CompletePartyRaidwideLease(lease,tick)&&!pb.CompletePartyRaidwideLease(lease,tick)&&pb.NextLiveSkill()==null,"TOP one accepted and no generic queue");
            pb.OnDutyWipe(false);Check(pb.PartyRaidwideLease(9,job,tick)==null,"TOP wipe retires");
        }
        foreach(var bad in new[]{"nohide","gap","missing","clone","actor","wrongphase","late","lateonset","duration","target","cancel","unknown","deadboss","death","latecompletion"})
            Check(XaiverTopTypedReplay.Build(9,32,12,scenario:bad).Lease==null,"TOP rejected "+bad);
        Check(XaiverTopTypedReplay.Build(9,32,12,consent:false).Lease==null,"TOP no consent");
        Check(XaiverTopTypedReplay.Build(9,32,12,enabled:false).Lease==null,"TOP disabled");
        var draft=XaiverTimelineDraft.NewPtl();draft.Root["Meta"]!["TerritoryId"]=1122;
        var row=new JsonObject();XaiverTimelineDraft.ConfigurePartyMitigation(row,1,1122);row["Enabled"]=true;
        ((JsonArray)draft.Root["Entries"]![0]!["EntryGroup"]!["Actions"]!).Add(row);
        Check(draft.Validate().HasNativeTopEventIntents,"TOP original parser");
        void Reject(Action mutate){mutate();try{XaiverTimelinePlan.Parse(draft.ToJson());throw new Exception("bad TOP plan accepted");}catch(FormatException){}}
        Reject(()=>row["Event"]!["Ordinal"]=2);row["Event"]!["Ordinal"]=1;
        Reject(()=>row["Event"]!["BossBaseId"]=8168);row["Event"]!["BossBaseId"]=15717;
        Reject(()=>row["Event"]!["ActionId"]=11143);row["Event"]!["ActionId"]=31573;
        Reject(()=>draft.Root["Meta"]!["TerritoryId"]=777);
        Console.WriteLine("PASS: TOP 42 real parser/observer traces (21 jobs and faster/slower transition), single actual event, cancel/unknown identity/cross-dungeon/consent/wipe.");
    }
}
