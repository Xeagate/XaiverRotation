using XaiverRotation.Engine;
namespace XaiverRotation.SmokeTests;

internal static class XaiverSixtySecondBurstTests
{
    public static void Run()
    {
        int count=0;
        void Check(bool condition,string name){ count++; if(!condition) throw new Exception("60s "+name); }
        (uint Job,uint Row,uint Min)[] expected=[
            (19,20,2),(19,7383,68),(19,36921,96),(21,38,6),(21,7389,70),
            (32,3625,35),(32,7390,68),(32,3641,56),(32,3643,60),
            (37,16138,2),(37,16159,62),(37,16164,76),(37,25760,90),
            (20,7395,68),(22,85,30),(22,3555,60),
            (30,2258,18),(30,36958,92),(30,2264,50),(30,2246,40),(30,3566,56),
            (34,7496,94),(34,16481,94),(39,24393,76),(38,16013,72),
            (27,25800,6),(27,3581,58),(27,7427,70),(27,25831,80),(27,36992,100),(27,16508,10),(27,16510,52)
        ];
        uint[] jobs=[19,21,32,37,20,22,30,34,39,41,23,31,38,25,27,35,42,24,28,33,40];
        foreach(uint job in jobs)
        {
            Check(XaiverSixtySecondBurst.Supports(job)==expected.Any(x=>x.Job==job),$"job {job}");
            Check(XaiverTimelineBurstControls.Supported(job).HasFlag(XaiverTimelineBurstLane.Sixty)==expected.Any(x=>x.Job==job),$"lease supports {job}");
            for(uint level=1;level<=100;level++)
            {
                foreach(var e in expected)
                {
                    var member=job==e.Job&&level>=e.Min;
                    Check(XaiverSixtySecondBurst.Contains(job,level,e.Row)==member,$"membership {job}/{level}/{e.Row}");
                    Check(XaiverSixtySecondBurst.Holds(job,false,e.Row,0,level)==member,$"off {job}/{level}/{e.Row}");
                    Check(!XaiverSixtySecondBurst.Holds(job,true,e.Row,0,level),$"on {job}/{level}/{e.Row}");
                    Check(XaiverTimelineBurstControls.HoldsExplicitStarter(job,e.Row,0,level,XaiverTimelineBurstLane.Sixty)==member,$"lease {job}/{level}/{e.Row}");
                    if(member)
                        Check(!XaiverJobCombatOptions.HoldsBurst(job,XaiverJobCombatOption.HoldBurst,e.Row,0,level),$"independent120 {job}/{level}/{e.Row}");
                }
                var displayed=XaiverSixtySecondBurst.DisplayRows(job,level);
                Check(displayed.Distinct().Count()==displayed.Length&&displayed.All(row=>XaiverSixtySecondBurst.Contains(job,level,row)),$"UI exact {job}/{level}");
                Check(displayed.Length>0==expected.Any(e=>e.Job==job&&level>=e.Min),$"UI availability {job}/{level}");
            }
        }
        (uint Job,uint Root,uint Effective)[] followups=[
            (19,7383,36922),(21,7389,25753),(32,3639,25755),(37,16164,36938),
            (37,16138,16153),(22,3555,7400),(39,24393,36969),(27,7427,7429),
            (38,16013,36984),(30,2264,16492)
        ];
        foreach(var (job,root,effective) in followups)
            Check(!XaiverSixtySecondBurst.Holds(job,false,root,effective),"committed morph stays");
        (uint Job,uint Row)[] excluded=[(21,52),(21,3552),(32,3639),(32,25757),(37,16146),
            (20,69),(20,25766),(22,36951),(30,2262),(34,7499),(34,7489),(39,24394),
            (41,34626),(23,3562),(31,25788),(31,36981),(38,15997),(27,181),(27,16509),
            (42,34674),(25,7421),(25,158),(35,7521),(24,3571),(28,166),(33,7439),(40,37033)];
        foreach(var (job,row) in excluded) Check(!XaiverSixtySecondBurst.Holds(job,false,row),"ordinary/utility "+row);
        for(uint level=70;level<94;level++)
            foreach(uint row in new uint[]{7496,16481})
                Check(!XaiverSixtySecondBurst.Holds(34,false,row,0,level)&&
                    XaiverJobCombatOptions.HoldsBurst(34,XaiverJobCombatOption.HoldBurst,row,0,level),"SAM sync");
        Check(XaiverSixtySecondBurst.GroupedSkillControl(19,68,[7383,36921])&&
            !XaiverSixtySecondBurst.GroupedSkillControl(19,67,[7383,36921]),"PLD mixed rank group");
        Check(!XaiverSixtySecondBurst.GroupedSkillControl(34,93,[7496,16481])&&
            XaiverSixtySecondBurst.GroupedSkillControl(34,94,[7496,16481]),"SAM overlay sync");
        Check(!XaiverSixtySecondBurst.GroupedLegacyOption(27,6,"NoAetherflow")&&
            XaiverSixtySecondBurst.GroupedLegacyOption(27,10,"NoAetherflow"),"SMN flag sync");
        var saved=new Dictionary<uint,bool>{{34,false},{37,true}};
        Check(!XaiverSixtySecondBurst.SavedEnabled(34,saved)&&XaiverSixtySecondBurst.SavedEnabled(37,saved)&&
            XaiverSixtySecondBurst.SavedEnabled(38,saved)&&!XaiverSixtySecondBurst.SavedEnabled(31,saved),"saved group isolation");
        Check(XaiverTimelineBurstControls.Overrides(37,XaiverTimelineBurstLane.Sixty)
            .All(x=>!x.Key.StartsWith("skill:")),"lease does not change individual permission");
        var disabledIds=new HashSet<uint>{16164};
        var disabledOptions=new HashSet<string>{"NoDemi","NoFlourish"};
        foreach(bool enabled in new[]{false,true,false,true})
        {
            Check(!XaiverSixtySecondBurst.IndividualPreference(37,16164,id=>!disabledIds.Contains(id),f=>!disabledOptions.Contains(f)),
                "GNB disabled individual preserved");
            Check(XaiverSixtySecondBurst.IndividualPreference(37,16138,id=>!disabledIds.Contains(id),f=>!disabledOptions.Contains(f)),
                "GNB other individual remains enabled");
            Check(!XaiverSixtySecondBurst.IndividualPreference(27,7427,id=>true,f=>!disabledOptions.Contains(f)),
                "SMN individual NoDemi preserved");
            Check(XaiverSixtySecondBurst.IndividualPreference(27,16508,id=>true,f=>!disabledOptions.Contains(f)),
                "SMN other individual preserved");
            Check(!XaiverSixtySecondBurst.IndividualPreference(38,16013,id=>true,f=>!disabledOptions.Contains(f)),
                "DNC individual preserved");
            Check(XaiverSixtySecondBurst.Holds(37,enabled,16138)!=enabled,"group independent");
        }
        Check(disabledIds.SetEquals(new uint[]{16164})&&disabledOptions.SetEquals(new[]{"NoDemi","NoFlourish"}),"no migration side effect");
        // One-way group command semantics, including old omitted config, per-job
        // persistence and all exact native action families/level boundaries.
        var standaloneCases=0;
        void StandaloneCheck(bool condition,string name){standaloneCases++;Check(condition,name);}
        foreach(var selected in expected)
        {
            var whitelist=new Dictionary<uint,HashSet<uint>>();
            StandaloneCheck(XaiverSixtySecondBurst.SetStandalone(whitelist,selected.Job,[selected.Row],true),"explicit standalone adds scoped family");
            var family=XaiverSixtySecondBurst.Family(selected.Job,selected.Row);
            StandaloneCheck(whitelist.Count==1&&whitelist[selected.Job].SetEquals(family),"only selected native family saved");
            foreach(var candidate in expected)
            foreach(var level in new uint[]{1,selected.Min-1,selected.Min,93,94,100})
            foreach(var master in new[]{false,true})
            foreach(var timeline in new[]{false,true})
            {
                var member=level>=candidate.Min;
                bool expectedGate=!member||master||!timeline&&candidate.Job==selected.Job&&family.Contains(candidate.Row);
                StandaloneCheck(XaiverSixtySecondBurst.MemberGate(candidate.Job,level,candidate.Row,master,timeline,whitelist)==expectedGate,
                    "exact independent row, level, master and timeline override");
            }
            foreach(var (job,root,effective) in followups)
                StandaloneCheck(XaiverSixtySecondBurst.MemberGate(job,100,effective,false,true,whitelist),"committed transformation not a starter");
            foreach(var (job,effective) in excluded)
                StandaloneCheck(XaiverSixtySecondBurst.MemberGate(job,100,effective,false,true,whitelist),"ordinary and acquired continuation unaffected");
            var reloaded=System.Text.Json.JsonSerializer.Deserialize<Dictionary<uint,HashSet<uint>>>(
                System.Text.Json.JsonSerializer.Serialize(whitelist));
            StandaloneCheck(XaiverSixtySecondBurst.StandaloneAllowed(reloaded,selected.Job,100,selected.Row),"explicit standalone survives saved reload");
            StandaloneCheck(!XaiverSixtySecondBurst.StandaloneAllowed(null,selected.Job,100,selected.Row),"old missing whitelist fails closed");
            StandaloneCheck(!XaiverSixtySecondBurst.StandaloneAllowed(new Dictionary<uint,HashSet<uint>>{{selected.Job,null!}},selected.Job,100,selected.Row),"malformed null set fails closed");
            StandaloneCheck(XaiverSixtySecondBurst.SetStandalone(whitelist,selected.Job,[selected.Row],false)&&whitelist.Count==0,"manual off removes only selected family");
            XaiverSixtySecondBurst.SetStandalone(whitelist,selected.Job,[selected.Row],true);
            StandaloneCheck(XaiverSixtySecondBurst.ClearStandalone(whitelist,selected.Job)&&whitelist.Count==0,"explicit group command clears all independent picks for job");
        }
        var cross=new Dictionary<uint,HashSet<uint>>();
        XaiverSixtySecondBurst.SetStandalone(cross,19,[20],true);
        XaiverSixtySecondBurst.SetStandalone(cross,30,[2264],true);
        XaiverSixtySecondBurst.ClearStandalone(cross,19);
        StandaloneCheck(cross.Count==1&&XaiverSixtySecondBurst.StandaloneAllowed(cross,30,100,2264),"group command cannot clear another job");
        StandaloneCheck(!XaiverSixtySecondBurst.SetStandalone(cross,30,[2267],true),"unknown/nonmember cannot receive standalone permission");
        Console.WriteLine($"Verified {standaloneCases} exact standalone 60-second command, family, level, timeline and persistence cases.");
        // Empty refill timer when the refill is held does not block spending existing stacks.
        Check(!XaiverCasterLivePolicy.ShouldPoolSummonerAetherflow(null,5,0,0),"SMN held refill releases pool");
        Console.WriteLine($"Verified {count} exact 60-second membership, level, lease, UI and independent 120 assertions.");
    }
}
