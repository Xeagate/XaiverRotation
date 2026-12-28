using System.Text.Json.Nodes;
using XaiverRotation.Engine;

namespace XaiverRotation.SmokeTests;

internal static class XaiverObservedEventDraftTests
{
    public static void Run()
    {
        void Check(bool ok, string message) { if (!ok) throw new Exception(message); }
        void Reject(Action call)
        {
            try { call(); throw new Exception("Invalid native event edit was accepted."); }
            catch (FormatException) { }
        }
        var draft = XaiverObservedEventDraft.NewDrk();
        var initial = draft.ToJson();
        Check(XaiverObservedEventDraft.Handles(draft) && !XaiverObservedEventDraft.Handles(XaiverTimelineDraft.NewPtl()) &&
            !XaiverObservedEventDraft.Handles(XaiverTimelineDraft.NewOpener()), "Editor detects only supported observed scope.");
        var row = XaiverObservedEventDraft.Read(draft).Single();
        Check(row.Assignment is {Phase:1,Cast:9897,Ordinal:1,Action:7393,Recipient:XaiverRaidMitigationRecipient.Self} &&
            row.ReferenceSeconds is null, "New draft uses valid independent condition with no clock.");
        var options = XaiverObservedEventDraft.Mechanics;
        Check(options.Count == 15 && options.All(m => m.LengthMs is 4000 or 6000) &&
            XaiverObservedEventDraft.Actions(options.Single(m => m.Phase==4 && m.Cast==9910 && m.Recipient==XaiverRaidMitigationRecipient.Self),2).Contains(3638u) &&
            !XaiverObservedEventDraft.Actions(options.Single(m => m.Phase==4 && m.Cast==9910 && m.Recipient==XaiverRaidMitigationRecipient.Self),1).Contains(3638u),
            "Native gate drives choices; planned invuln not generalized.");
        var golden = options.Single(m=>m.Phase==5 && m.Cast==9962 && m.Recipient==XaiverRaidMitigationRecipient.Self);
        Check(XaiverObservedEventDraft.Ordinals(golden).SequenceEqual([2,3]) &&
            XaiverObservedEventDraft.Actions(golden,2).SequenceEqual([3638u]) &&
            XaiverObservedEventDraft.Actions(golden,3).SequenceEqual([3638u]) &&
            XaiverObservedEventDraft.Actions(golden,1).Length==0, "P5 solo editor exposes explicit second or third invuln.");
        var changed = XaiverObservedEventDraft.Replace(draft,0,new(row.Assignment with { Ordinal=2,Action=7531 },111.25));
        Check(draft.ToJson()==initial && XaiverObservedEventDraft.Read(changed).Single().ReferenceSeconds==111.25 &&
            changed.Validate().UcobDrkStAssignments.Single().Action==7531u,
            "Deep copy, reference-only metadata, actual assignment changes.");
        var clockOnly = XaiverObservedEventDraft.Replace(changed,0,new(row.Assignment with { Ordinal=2,Action=7531 },250.75));
        Check(clockOnly.Validate().UcobDrkStAssignments.SequenceEqual(changed.Validate().UcobDrkStAssignments) &&
            clockOnly.Validate().Preview.SequenceEqual(changed.Validate().Preview) &&
            clockOnly.Validate().Evaluate(250750,[]).All(x=>!x.LiveSkill),
            "Changing reference seconds has no execution authority.");
        var noClock = XaiverObservedEventDraft.Replace(clockOnly,0,new(row.Assignment with {Ordinal=2,Action=7531},null));
        Check(XaiverObservedEventDraft.Read(noClock).Single().ReferenceSeconds is null,"Reference removable.");
        var free = XaiverObservedEventDraft.NextFree(XaiverObservedEventDraft.Read(changed))!.Value;
        var added = XaiverObservedEventDraft.Add(changed,free);
        Check(XaiverObservedEventDraft.Read(added).Count==2 &&
            XaiverObservedEventDraft.Read(XaiverObservedEventDraft.Remove(added,1)).SequenceEqual(XaiverObservedEventDraft.Read(changed)),
            "Add and remove round trip without rearranging.");
        Reject(()=>XaiverObservedEventDraft.Add(changed,XaiverObservedEventDraft.Read(changed)[0]));
        Reject(()=>XaiverObservedEventDraft.Remove(changed,0));
        var p4 = new XaiverObservedEventDraft.Row(new(4,9910,2,3638,XaiverRaidMitigationRecipient.Self),null);
        var p5 = new XaiverObservedEventDraft.Row(new(5,9962,3,3638,XaiverRaidMitigationRecipient.Self),null);
        var p4Plan = XaiverObservedEventDraft.Add(draft,p4);
        Reject(()=>XaiverObservedEventDraft.Add(p4Plan,p5));
        var p5Plan = XaiverObservedEventDraft.Replace(p4Plan,1,p5);
        Check(p5Plan.Validate().UcobDrkStAssignments.Count(r=>r.Action==3638)==1 &&
            p5Plan.Validate().UcobDrkStAssignments.Any(XaiverUcobDrkMitigation.IsGoldenSolo), "Editor switches mutually exclusive invuln.");
        Reject(()=>XaiverObservedEventDraft.Replace(draft,-1,row));
        Reject(()=>XaiverObservedEventDraft.Replace(draft,0,new(row.Assignment with {Action=3638},null)));
        Reject(()=>XaiverObservedEventDraft.Replace(draft,0,new(row.Assignment with {Recipient=XaiverRaidMitigationRecipient.Party},null)));
        Reject(()=>XaiverObservedEventDraft.Replace(draft,0,new(row.Assignment,3601)));
        Reject(()=>XaiverObservedEventDraft.Replace(draft,0,new(row.Assignment,double.NaN)));
        Reject(()=>XaiverObservedEventDraft.Replace(draft,0,new(row.Assignment,-1)));
        Reject(()=>XaiverObservedEventDraft.Read(XaiverTimelineDraft.NewPtl()));
        var imported = XaiverTimelineDraft.Open(changed.ToJson());
        imported.Root["OwnerNote"] = "retain";
        imported.Root["xaiverUcobDrkStAssignments"]![0]!["CustomNote"] = "keep row note";
        var preserved = XaiverObservedEventDraft.Replace(imported,0,new(row.Assignment with {Ordinal=3},5));
        Check((string?)preserved.Root["OwnerNote"]=="retain" &&
            (string?)preserved.Root["xaiverUcobDrkStAssignments"]![0]!["CustomNote"]=="keep row note",
            "Unknown metadata stays intact.");
        var invalid = XaiverTimelineDraft.Open(changed.ToJson());
        invalid.Root["xaiverUcobDrkStAssignments"]![0]!["ReferenceSeconds"]="not a number";
        Reject(()=>invalid.Validate());
        var many = draft;
        for(int i=1;i<XaiverObservedEventDraft.Limit;i++)
            many=XaiverObservedEventDraft.Add(many,XaiverObservedEventDraft.NextFree(XaiverObservedEventDraft.Read(many))!.Value);
        Check(XaiverObservedEventDraft.Read(many).Count==40 &&
            !XaiverObservedEventDraft.NextFree(XaiverObservedEventDraft.Read(many)).HasValue, "Capacity enforced.");
        Reject(()=>XaiverObservedEventDraft.Add(many,row));
        Console.WriteLine("PASS: native observed-event editor profile, constrained choices, add/edit/remove, capacity, invalid scope, metadata retention and advisory time isolation.");
    }
}
