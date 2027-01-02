using System.Text.Json;
using XaiverRotation.Engine;

namespace XaiverRotation.SmokeTests;

internal static class XaiverLinkedCombatOverlayTests
{
    internal static void Run()
    {
        int count=0;
        void Check(bool condition,string name){count++;if(!condition)throw new Exception("Linked overlay: "+name);}
        var grid=new List<string>{"120","interrupt","area","60","stance","ranged","personal","reprisal","raidwide","medicine","invulnerability"};
        XaiverPaladinBurstOverlay.Place(grid,()=>"empty","fight","magic");
        Check(grid[11]=="empty"&&grid[12]=="fight"&&grid[13]=="magic"&&grid.Count==14,"actual linked grid row5 c1,c2");
        Check(grid.Take(11).SequenceEqual(new[]{"120","interrupt","area","60","stance","ranged","personal","reprisal","raidwide","medicine","invulnerability"}),"preserve first four rows");
        foreach(uint level in new uint[]{1,2,67,68,95,96,100})
        foreach(bool master in new[]{false,true})
        foreach(bool fight in new[]{false,true})
        foreach(bool magic in new[]{false,true})
        {
            var store=new Dictionary<uint,HashSet<uint>>();
            foreach(uint id in XaiverPaladinBurstOverlay.Family(false))XaiverSkillSwitches.Set(store,19,id,fight);
            foreach(uint id in XaiverPaladinBurstOverlay.Family(true))XaiverSkillSwitches.Set(store,19,id,magic);
            // Same preference data survives serialization/restart; the master is separate.
            store=JsonSerializer.Deserialize<Dictionary<uint,HashSet<uint>>>(JsonSerializer.Serialize(store))!;
            var savedMaster=new Dictionary<uint,bool>{{19,master}};
            bool Allowed(uint id)=>XaiverSkillSwitches.Allows(store,19,id);
            foreach(bool isMagic in new[]{false,true})
            {
                var row=XaiverPaladinBurstOverlay.EffectiveRow(isMagic,level);
                var learned=isMagic?level>=68:level>=2;
                var preference=isMagic?magic:fight;
                Check((row!=0)==learned,"learned");
                Check(XaiverPaladinBurstOverlay.IndividualPreference(isMagic,level,Allowed)==(learned&&preference),"individual");
                Check(XaiverPaladinBurstOverlay.Effective(isMagic,level,master,Allowed)==(learned&&master&&preference),"effective two-level gate");
                if(learned)Check(XaiverSixtySecondBurst.Holds(19,master,row,0,level)==!master,"same runtime master gate");
                if(!learned)continue;
                foreach(uint id in XaiverPaladinBurstOverlay.Family(isMagic))XaiverSkillSwitches.Set(store,19,id,!preference);
                Check(savedMaster[19]==master,"individual never changes master");
                Check(XaiverPaladinBurstOverlay.Effective(isMagic,level,master,Allowed)==(master&&!preference),"click updates only preference");
                Check(XaiverPaladinBurstOverlay.IndividualPreference(!isMagic,level,Allowed)==((!isMagic?level>=68:level>=2)&&(!isMagic?magic:fight)),"other family unchanged");
                foreach(uint id in XaiverPaladinBurstOverlay.Family(isMagic))XaiverSkillSwitches.Set(store,19,id,preference);
            }
        }
        Check(XaiverPaladinBurstOverlay.EffectiveRow(true,95)==7383&&XaiverPaladinBurstOverlay.Label(true,95)=="Requiescat","sync pre-upgrade");
        Check(XaiverPaladinBurstOverlay.EffectiveRow(true,96)==36921&&XaiverPaladinBurstOverlay.Label(true,96)=="Imperator","sync upgrade");
        Check(XaiverPaladinBurstOverlay.IndividualPreference(true,95,row=>row!=36921)&&
            !XaiverPaladinBurstOverlay.IndividualPreference(true,96,row=>row!=36921),"inactive upgrade cannot suppress lower rank");
        Check(!XaiverPaladinBurstOverlay.IndividualPreference(true,96,row=>row!=7383),"root permission still matters in upgrade");
        (uint Job,uint[] Rows)[] families=[
            (19,[20]),(19,[7383,36921]),(21,[38,7389]),(32,[3641]),(32,[3625,7390]),
            (32,[3643]),(37,[16138]),(37,[16164]),(34,[7496,16481])
        ];
        foreach(var (job,rows) in families)
        for(uint level=1;level<=100;level++)
        foreach(bool master in new[]{false,true})
        foreach(bool member in new[]{false,true})
        {
            var linked=XaiverSixtySecondBurst.GroupedSkillControl(job,level,rows);
            Check(linked==rows.Any(id=>XaiverSixtySecondBurst.Contains(job,level,id)),"link only learned 60 family");
            bool allowed(uint id)=>member;
            var preferred=XaiverSixtySecondBurst.LinkedSkillPreference(job,level,rows,allowed);
            Check(preferred==(linked&&member),"saved family preference");
            Check(XaiverSixtySecondBurst.LinkedEffective(master,preferred)==(master&&linked&&member),"linked family effective");
            foreach(var id in rows.Where(id=>XaiverSixtySecondBurst.Contains(job,level,id)))
                Check(XaiverSixtySecondBurst.Holds(job,master,id,0,level)==!master,"actual final master gate");
        }
        (uint Job,string Flag,uint Min)[] legacy=[(38,"NoFlourish",72),(27,"NoDemi",6),(27,"NoAetherflow",10),(39,"Gluttony",76)];
        foreach(var (job,flag,min) in legacy)
        for(uint level=1;level<=100;level++)
        foreach(bool master in new[]{false,true})
        foreach(bool flagSet in new[]{false,true})
        {
            var linked=XaiverSixtySecondBurst.GroupedLegacyOption(job,level,flag);
            Check(linked==(level>=min),"legacy link exact learned");
            var preference=XaiverSixtySecondBurst.LegacyPreference(flag,flagSet);
            Check(preference==(flag=="Gluttony"?flagSet:!flagSet),"legacy inverse semantics retained");
            Check(XaiverSixtySecondBurst.LinkedEffective(master,linked&&preference)==(master&&linked&&preference),"legacy member/master display");
            foreach(var id in XaiverSixtySecondBurst.DisplayRows(job,level).Where(id=>XaiverSixtySecondBurst.LegacyOptionFor(job,id)==flag))
                Check(XaiverTimelineBurstControls.HoldsExplicitStarter(job,id,0,level,XaiverTimelineBurstLane.Sixty),"linked row timeline control");
        }
        uint[] allJobs=[19,21,32,37,20,22,30,34,39,41,23,31,38,25,27,35,42,24,28,33,40];
        foreach(var job in allJobs)
        {
            var cells=new List<string>{"120","interrupt","inner","60","ranged","area","other"};
            XaiverMeleeCombatOverlayLayout.SwapCommonSlots(job,cells);
            bool melee=job is 20 or 22 or 30 or 34 or 39 or 41;
            Check(cells[2]==(melee?"area":"inner")&&cells[5]==(melee?"inner":"area")&&
                cells[0]=="120"&&cells[1]=="interrupt"&&cells[3]=="60"&&cells[4]=="ranged"&&cells[6]=="other","exact all-job cell swap");
            Check(XaiverSixtySecondBurst.Supports(job)==(job is 19 or 21 or 32 or 37 or 20 or 22 or 30 or 34 or 39 or 38 or 27),"no false group");
        }
        (uint Job,(uint Row,uint Level)[] Skills)[] expected=[
            (19,[(3540,56)]),(21,[(7388,68)]),(32,[(16471,66)]),(37,[(16160,64)]),
            (20,[(7549,22)]),(22,[(7549,22)]),(30,[(7549,22)]),(34,[(7549,22)]),(39,[(7549,22)]),(41,[(7549,22)]),
            (23,[(7405,62)]),(31,[(16889,56),(2887,62)]),(38,[(16012,56)]),
            (25,[(7560,8)]),(27,[(7560,8)]),(35,[(7560,8),(25857,86)]),(42,[(7560,8),(34686,88)]),
            (24,[(16536,80)]),(28,[(188,50),(25868,90),(16538,40)]),
            (33,[(37031,100),(3613,58)]),(40,[(24298,50),(24310,76)])
        ];
        foreach(var (job,skills) in expected)
        for(uint level=1;level<=100;level++)
        {
            var rows=XaiverPartyMitigationDisplay.Learned(job,level);
            Check(rows.Select(a=>(a.Row,a.Level)).SequenceEqual(skills.Where(a=>a.Level<=level)),$"learned exact {job}/{level}");
            string label=XaiverPartyMitigationDisplay.Label(job,level,x=>x);
            var summary=XaiverPartyMitigationDisplay.Summary(job,level,x=>x);
            if(rows.Length==0)Check(label=="未習得團減"&&summary.Contains("尚未習得"),"no learned");
            else
            {
                Check(label==(rows.Length==1?rows[0].Name:$"{rows[0].Name}＋{rows.Length-1}"),"label primary and count");
                Check(rows.All(a=>summary.Contains(a.Name)),"summary all learned");
            }
        }
        Check(XaiverPartyMitigationDisplay.Learned(0,100).Length==0,"unsupported job");
        Console.WriteLine($"Linked PLD overlay and actual party mitigation label policy: {count} assertions passed.");
    }
}
