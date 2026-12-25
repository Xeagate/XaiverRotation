using XaiverRotation.Engine;

namespace XaiverRotation.SmokeTests;

internal static class XaiverPartyMitigationPolicyTests
{
    internal static void Run()
    {
        var rows = new Dictionary<uint,uint[]> {
            [20]=[7549],[22]=[7549],[30]=[7549],[34]=[7549],[39]=[7549],[41]=[7549],
            [23]=[7405],[31]=[16889,2887],[38]=[16012],
            [25]=[7560],[27]=[7560],[35]=[7560,25857],[42]=[7560,34686],
            [24]=[16536],[28]=[188,25868,16538],[33]=[37031,3613],[40]=[24298,24310]
        };
        foreach (var (job, expected) in rows)
        {
            Check(XaiverPartyMitigationPolicy.Supported(job),"supported");
            Check(XaiverPartyMitigationPolicy.Actions(job).Select(a=>a.Row).SequenceEqual(expected),"exact job action order");
            var selected = new HashSet<uint>{job};
            Check(XaiverPartyMitigationPolicy.Legal(job,selected,true,false,false,true,false),"legal");
            Check(!XaiverPartyMitigationPolicy.Legal(job,new HashSet<uint>(),true,false,false,true,false),"opt in");
            Check(!XaiverPartyMitigationPolicy.Legal(job,selected,false,false,false,true,false),"no combat");
            Check(!XaiverPartyMitigationPolicy.Legal(job,selected,true,true,false,true,false),"training");
            Check(!XaiverPartyMitigationPolicy.Legal(job,selected,true,false,true,true,false),"timeline");
            Check(!XaiverPartyMitigationPolicy.Legal(job,selected,true,false,false,false,false),"weave");
            Check(!XaiverPartyMitigationPolicy.Legal(job,selected,true,false,false,true,true),"manual channel");
            foreach (var a in XaiverPartyMitigationPolicy.Actions(job))
            {
                bool Row(uint level,uint id,uint category,bool role,bool pvp,bool player,uint type,bool ground,bool hostile,bool self,int cast) =>
                    XaiverPartyMitigationPolicy.ExactRow(a,job,level,id,category,job,a.Level,role,pvp,player,type,ground,hostile,self,cast);
                var isHostile = a.Target == XaiverPartyMitigationTarget.Hostile;
                var isGround = a.Target == XaiverPartyMitigationTarget.GroundAtSelf;
                Check(Row(a.Level,a.Row,a.JobCategory,a.Role,false,true,4,isGround,isHostile,!isHostile&&!isGround,0),"valid row");
                Check(!Row(a.Level-1,a.Row,a.JobCategory,a.Role,false,true,4,isGround,isHostile,!isHostile&&!isGround,0),"sync");
                Check(!Row(a.Level,a.Row,a.JobCategory+1,a.Role,false,true,4,isGround,isHostile,!isHostile&&!isGround,0),"category");
                Check(!Row(a.Level,a.Row,a.JobCategory,a.Role,true,true,4,isGround,isHostile,!isHostile&&!isGround,0),"pvp");
                Check(!Row(a.Level,a.Row,a.JobCategory,a.Role,false,true,2,isGround,isHostile,!isHostile&&!isGround,0),"gcd");
                Check(!Row(a.Level,a.Row,a.JobCategory,a.Role,false,true,4,isGround,!isHostile,!isHostile&&!isGround,0),"target");
                Check(!Row(a.Level,a.Row,a.JobCategory,a.Role,false,true,4,isGround,isHostile,!isHostile&&!isGround,1),"cast");
            }
        }
        Check(!XaiverPartyMitigationPolicy.Supported(19) && !XaiverPartyMitigationPolicy.Supported(36),"not tank/limited");
        Check(!XaiverPartyMitigationPolicy.WithinLead(float.NaN,5,5),"NaN");
        Check(!XaiverPartyMitigationPolicy.WithinLead(5.01f,5,5),"lead");
        Check(!XaiverPartyMitigationPolicy.WithinLead(.59f,5,5),"too late");
        Check(!XaiverPartyMitigationPolicy.WithinLead(4,5,3.5f),"short tap effect");
        Check(XaiverPartyMitigationPolicy.WithinLead(3,5,3.5f),"tap within window");
        Check(XaiverPartyMitigationPolicy.VerifiedGround(1f,1.1f,.9f),"verified floor");
        Check(!XaiverPartyMitigationPolicy.VerifiedGround(1f,1.25f,.9f),"not feet level");
        Check(!XaiverPartyMitigationPolicy.VerifiedGround(1f,1f,.5f),"steep ground");
        Check(!XaiverPartyMitigationPolicy.VerifiedGround(float.NaN,1f,1f),"unknown floor");
        var mch = XaiverPartyMitigationPolicy.Actions(31)[0];
        Check(XaiverPartyMitigationPolicy.Covered(mch,[(1934u,5.1f)],5),"shared ranged coverage");
        Check(!XaiverPartyMitigationPolicy.Covered(mch,[(1934u,4f)],5),"expires first");
        Check(!XaiverPartyMitigationPolicy.Covered(mch,[(1193u,20f)],5),"different status independent");
        var receipt = new XaiverPartyMitigationReceipt();
        XaiverPartyMitigationEvent native = new(100,400,10000,false), bmr = new(0,0,10500,true);
        Check(receipt.Allows(native) && receipt.Allows(bmr),"fresh");
        receipt.Accepted(native,true);
        Check(!receipt.Allows(native) && !receipt.Allows(bmr),"one both sources");
        Check(!receipt.Allows(new(0,0,14000,true)),"sticky BMR");
        receipt.ObserveBmr(null);
        Check(receipt.Allows(new(0,0,14000,true)),"fresh BMR");
        receipt.Reset();
        receipt.Accepted(bmr,false);
        Check(!receipt.Allows(native),"native after BMR");
        Check(receipt.Allows(new(101,401,14000,false)),"separate event");
        Console.WriteLine("PASS: 17 non-tank raidwide mitigation opt-ins, exact identities, level/native gating, no cross-source duplicate.");
    }
    private static void Check(bool pass,string name) { if(!pass) throw new Exception("Party mitigation: "+name); }
}
