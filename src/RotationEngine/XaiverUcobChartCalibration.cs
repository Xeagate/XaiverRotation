using System.Text.Json.Nodes;

namespace XaiverRotation.Engine;

/// <summary>Source-pinned presentation bridge for the eight original V1 chart
/// CastStart anchors. Never registers an executable segment or offers a skill.
/// Nominal times are not used to decide whether a readbar belongs to an anchor.</summary>
public sealed class XaiverUcobChartCalibration
{
    public readonly record struct Spec(string Guid,int Phase,uint Cast,int Ordinal)
    {
        public uint BossOid=>XaiverUcobDrkMitigation.BossOid(Phase,Cast);
    }
    public readonly record struct Readbar(int Phase,uint Cast,int Ordinal,ulong Boss,uint BossOid,ulong Target,long Start,long End);
    public enum EvidenceState { ObservedStart, RetainedStart, Invalidated }
    public readonly record struct Evidence(Spec Anchor,Readbar Readbar,EvidenceState State);
    public readonly record struct PhaseEvidence(int Phase,long ObservedAt,bool OrdinalVerified);
    // Original V1 archived build_auto.py (Faye Stormborn FF Logs report
    // jCgvY7ka9xLDdHtm fight 38) and .390 V3 source audit. Last Flatten = #4.
    // Do not use the four first-action phase landmarks as transition CastStarts.
    private static readonly Spec[] Known =
    [
        new("5dc05981-7f0c-5d5e-8d7b-fa06ffa0de4b",1,9897,1),
        new("6a50a57b-c5a8-532b-afa4-d29400500f59",1,9897,3),
        new("5bbe1089-8999-589c-bc36-12d0f624679a",3,9942,2),
        new("650bedee-088e-51ce-a8b8-16c477b87ccf",3,9942,3),
        new("3a6bbe59-6a1e-5e90-86fb-b8643370ddf5",3,9941,4),
        new("ddc72904-a9ec-5128-b2dc-39e413f6cc76",5,9964,1),
        new("3d5346e8-eb27-5998-bcaf-612adbff08a8",5,9964,2),
        new("b7f0ae02-8bcc-5637-bf88-d6587569b956",5,9964,3),
    ];
    // 12/29 team plan: only exact original observed GUIDs, casts and
    // NPC names can display calibation. This does not confer execution authority.
    private static readonly Spec[] TeamKnown =
    [
        new("20261229-0000-4000-8000-000000000003",1,9897,1),
        new("20261229-0000-4000-8000-000000000006",1,9897,2),
        new("20261229-0000-4000-8000-000000000008",1,9897,3),
        new("20261229-0000-4000-8000-00000000000d",2,9910,1),
        new("20261229-0000-4000-8000-00000000000e",3,9941,1),
        new("20261229-0000-4000-8000-000000000010",3,9941,2),
        new("20261229-0000-4000-8000-000000000012",3,9942,1),
        new("20261229-0000-4000-8000-000000000015",3,9942,2),
        new("20261229-0000-4000-8000-000000000016",3,9941,3),
        new("20261229-0000-4000-8000-000000000018",3,9942,3),
        new("20261229-0000-4000-8000-00000000001c",3,9942,4),
        new("20261229-0000-4000-8000-00000000001d",3,9941,4),
        new("20261229-0000-4000-8000-000000000023",4,9897,1),
        new("20261229-0000-4000-8000-000000000024",4,9910,1),
        new("20261229-0000-4000-8000-000000000028",4,9897,2),
        new("20261229-0000-4000-8000-000000000029",4,9910,2),
        new("20261229-0000-4000-8000-00000000002b",5,9964,1),
        new("20261229-0000-4000-8000-00000000002c",5,9962,1),
        new("20261229-0000-4000-8000-00000000002e",5,9962,2),
        new("20261229-0000-4000-8000-00000000002f",5,9964,2),
        new("20261229-0000-4000-8000-000000000031",5,9964,3),
        new("20261229-0000-4000-8000-000000000032",5,9962,3),
        new("20261229-0000-4000-8000-000000000034",5,9964,4),
        new("20261229-0000-4000-8000-000000000035",5,9962,4),
        new("20261229-0000-4000-8000-000000000037",5,9964,5),
    ];
    public static IReadOnlyList<Spec> ReadSpecs(JsonArray anchors,bool teamPlan=false)
    {
        var source=teamPlan?TeamKnown:Known;
        var accepted=new List<Spec>(source.Length);
        foreach(var spec in source)
        {
            var matches=anchors.OfType<JsonObject>().Where(a=>XaiverTimelineDraft.SameGuid(
                XaiverTimelineDraft.Text(a,"Guid"),spec.Guid)).Take(2).ToArray();
            if(matches.Length!=1)continue;
            var row=matches[0];
            if(!XaiverTimelineDraft.Enabled(row)||XaiverTimelineDraft.Flag(row,"IsTechnicalAnchor")||
                XaiverTimelineDraft.Flag(row,"IsCommentAnchor")||(!teamPlan&&XaiverTimelineDraft.Flag(row,"IsPhaseAnchor"))||
                XaiverTimelineDraft.Flag(row,"IsEndAnchor")||row["Sync"] is not JsonObject sync||
                !XaiverTimelineDraft.Text(sync,"Type").Equals("CastStart",StringComparison.OrdinalIgnoreCase)||
                sync["ActionId"] is not JsonValue number||!number.TryGetValue<uint>(out var cast)||cast!=spec.Cast||
                sync["Params"] is not null||sync["Regex"] is not null||
                (teamPlan ? sync["NpcNameId"] is not JsonValue npc || !npc.TryGetValue<uint>(out var nameId) || nameId != (spec.BossOid switch { XaiverUcobRaidPreview.Twintania=>1482u,XaiverUcobRaidPreview.Nael=>2612u,XaiverUcobRaidPreview.Bahamut=>3210u,_=>0u}) : sync["NpcNameId"] is not null)||
                sync["CastOccurrence"] is not null||sync["MatchTime"] is not null||sync["JumpTargetTime"] is not null||
                XaiverTimelineDraft.Flag(sync,"FollowActualCast")||
                XaiverTimelineDraft.Flag(sync,"IsForceJump"))continue;
            accepted.Add(spec);
        }
        return accepted.AsReadOnly();
    }
    private readonly Dictionary<string,Evidence> evidence = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<int,PhaseEvidence> phases=[];
    public IReadOnlyList<Evidence> Snapshot=>evidence.Values.ToArray();
    public IReadOnlyList<PhaseEvidence> Phases=>phases.Values.OrderBy(p=>p.Phase).ToArray();
    internal void Reset(){evidence.Clear();phases.Clear();}

    // Only called from the existing native UCoB observer after occurrence verification.
    // Evidence about an earlier cast start remains historical, not evidence of damage.
    internal void Observe(IReadOnlyList<Spec> specs,int phase,int previousPhase,long now,bool active,bool verified,
        IReadOnlyList<Readbar> reads)
    {
        if(specs.Count==0)return;
        if(active&&phase is >=1 and <=5&&phase==previousPhase+1)
            phases.TryAdd(phase,new(phase,now,verified));
        foreach(var prior in evidence.Values.Where(e=>e.State==EvidenceState.ObservedStart).ToArray())
        {
            var r=prior.Readbar;
            if(!active||!verified||phase!=r.Phase||
                now<r.End&&!reads.Contains(r))
                evidence[prior.Anchor.Guid]=prior with { State=EvidenceState.Invalidated };
            else if(now>=r.End)
                evidence[prior.Anchor.Guid]=prior with { State=EvidenceState.RetainedStart };
        }
        if(!active||!verified)return;
        foreach(var spec in specs)
        {
            if(evidence.ContainsKey(spec.Guid)||spec.Phase!=phase)continue;
            var matching=reads.Where(r=>r.Phase==spec.Phase&&r.Cast==spec.Cast&&r.Ordinal==spec.Ordinal&&
                r.BossOid==spec.BossOid&&r.Boss!=0&&r.Start>=0&&now-r.Start is >=0 and <=900).Take(2).ToArray();
            if(matching.Length==1)
                evidence.Add(spec.Guid,new(spec,matching[0],EvidenceState.ObservedStart));
        }
    }
}
