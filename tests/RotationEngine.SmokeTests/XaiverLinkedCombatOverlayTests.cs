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
            Check(cells[2]==(melee?"area":"inner")&&cells[5]==(melee?"ranged":"area")&&
                cells[0]=="120"&&cells[1]=="interrupt"&&cells[3]=="60"&&cells[4]==(melee?"inner":"ranged")&&cells[6]=="other","exact all-job cell swap");
            Check(XaiverSixtySecondBurst.Supports(job)==(job is 19 or 21 or 32 or 37 or 20 or 22 or 30 or 34 or 39 or 38 or 27),"no false group");
        }
        // The exact existing labels, including both MNK synced variants, use
        // the same position and preserve the associated render delegate.
        (uint Job,string Ranged)[] rangedLabels=[
            (20,"遠離空鳴拳"),(20,"遠離萬象鬥氣圈"),(22,"遠離貫穿尖"),
            (30,"遠離飛刀"),(34,"遠離燕飛"),(39,"遠離勾刃"),(41,"遠離飛蛇之牙")
        ];
        foreach(var (job,rangedLabel) in rangedLabels)
        foreach(var hasSixty in new[]{false,true})
        {
            var inner=new object();var ranged=new object();var area=new object();
            var sixty=new object();var other=new object();
            var cells=new List<(string Label,object Render)>{
                ("120爆發",new()),("打斷",new()),("內丹",inner),
                (hasSixty?"60爆發":"",sixty),(rangedLabel,ranged),("單體／群體",area),
                ("遠離收穫月",other)
            };
            var before=cells.ToArray();
            XaiverMeleeCombatOverlayLayout.SwapCommonSlots(job,cells);
            Check(cells[2]==("單體／群體",area)&&cells[4]==("內丹",inner)&&cells[5]==(rangedLabel,ranged),"exact ranged/Second Wind swap without modifying render identity");
            Check(cells[0]==before[0]&&cells[1]==before[1]&&cells[3]==before[3]&&cells[6]==before[6]&&cells.Count==before.Length,"all other slots remain stable; no fabricated 60 control");
            Check(cells.Count(x=>ReferenceEquals(x.Render,inner))==1&&cells.Count(x=>ReferenceEquals(x.Render,ranged))==1,"one existing control per preference");
        }
        // Existing melee/ranged/caster controls move to exactly slot 8, with
        // one displaced control swapped back and other cells untouched.
        foreach(var job in allJobs)
        for(int countOfCells=5;countOfCells<=24;countOfCells++)
        for(int oldIndex=0;oldIndex<countOfCells;oldIndex++)
        {
            var cells=Enumerable.Range(0,countOfCells).ToList();
            var before=cells.ToArray();
            XaiverPartyMitigationOverlayLayout.Place(job,cells,oldIndex,()=>-1);
            bool ranged=job is 20 or 22 or 30 or 34 or 39 or 41 or 23 or 31 or 38 or 25 or 27 or 35 or 42;
            if(!ranged)Check(cells.SequenceEqual(before),"unrelated job layout preserved");
            else
            {
                Check(cells[8]==oldIndex&&cells.Count==Math.Max(9,countOfCells),"ranged party slot three-three");
                Check(cells.Count(x=>x==oldIndex)==1,"one actual mitigation control");
                Check(Enumerable.Range(0,countOfCells).Where(i=>i!=8&&i!=oldIndex).All(i=>cells[i]==before[i]),"only two positions change");
                Check(cells[oldIndex]==(countOfCells>8?before[8]:-1),"former slot swaps or is blank");
            }
        }
        // Source-derived .472 primary Feint positions after the shared melee
        // row arrangement, with exact level boundaries that hide group members.
        (uint Job,uint Min,uint Max,int Slot,string Occupant)[] meleeFeint=[
            (20,1,100,17,"不打震腳"),(22,1,100,15,"只打直刺連"),(30,1,100,11,"忍術防溢出"),
            (34,1,69,18,"延遲回返"),(34,70,100,19,"延後照破"),
            (39,1,75,14,"靈魂切片"),(39,76,100,15,"靈魂切片"),(41,1,100,12,"傾瀉資源")
        ];
        foreach(var (job,min,max,slot,occupant) in meleeFeint)
        for(var level=min;level<=max;level++)
        {
            var cells=Enumerable.Range(0,slot+4).Select(i=>($"other-{i}",new object())).ToList();
            cells[2]=("群體",new());cells[4]=("內丹",new());cells[5]=("遠離技能",new());
            cells[8]=(occupant,new());cells[slot]=(level>=22?"牽制":"未習得團減",new());
            var before=cells.ToArray();
            XaiverPartyMitigationOverlayLayout.Place(job,cells,slot,()=>("",new()));
            Check(cells[8]==before[slot]&&cells[slot]==before[8]&&cells.Count==before.Length,"melee actual Feint slot/sync and displaced occupant");
            Check(Enumerable.Range(0,cells.Count).Where(i=>i!=8&&i!=slot).All(i=>cells[i]==before[i]),"all other melee positions including group/inner/ranged/position unchanged");
        }
        // Exact source-derived MCH/RDM slot fixtures preserve trailing skills
        // while placing the second split control in the next vacant cell.
        var mch=new List<string>{"120爆發","打斷","內丹","單體／群體","先打飛鋸","機器人","快速爆發","槍管加熱",
            "全金屬爆發","自動減傷","野火優先","爆發藥","存資源","傾瀉資源","野火","超荷","整備","策動","武裝解除"};
        XaiverPartyMitigationOverlayLayout.Place(31,mch,17,()=>"");
        Check(mch[8]=="策動"&&mch[17]=="全金屬爆發"&&mch[18]=="武裝解除"&&mch[11]=="爆發藥","MCH primary row3 col3, next free secondary row7 col1");
        var rdm=new List<string>{"120爆發","打斷","內丹","單體／群體","飛刺反擊","不打魔連擊","即刻詠唱","啟用起手",
            "促進","傾瀉資源","交劍（保留一次移轉）","短兵相接","昏亂","爆發藥","抗死"};
        XaiverPartyMitigationOverlayLayout.Place(35,rdm,12,()=>"");
        Check(rdm[8]=="昏亂"&&rdm[12]=="促進"&&rdm[13]=="爆發藥"&&rdm[14]=="抗死","RDM primary row3 col3, secondary row5 col3, medicine unchanged");
        foreach(var (job,pair) in new (uint Job,uint[] Rows)[]{(31,[16889,2887]),(35,[7560,25857])})
        foreach(bool legacyEnabled in new[]{false,true})
        foreach(var first in pair)
        {
            var other=pair.Single(id=>id!=first);
            var jobs=new HashSet<uint>{20,23,42};
            if(legacyEnabled)jobs.Add(job);
            var split=new Dictionary<uint,HashSet<uint>>();
            Check(pair.All(id=>XaiverPartyMitigationPolicy.ActionEnabled(job,id,jobs,split)==legacyEnabled),"legacy group untouched on read");
            Check(XaiverPartyMitigationPolicy.SetAction(job,first,!legacyEnabled,jobs,split),"first toggle accepted");
            Check(XaiverPartyMitigationPolicy.ActionEnabled(job,first,jobs,split)==!legacyEnabled&&XaiverPartyMitigationPolicy.ActionEnabled(job,other,jobs,split)==legacyEnabled,"first member independent");
            var saved=System.Text.Json.JsonSerializer.Deserialize<Dictionary<uint,HashSet<uint>>>(System.Text.Json.JsonSerializer.Serialize(split))!;
            Check(XaiverPartyMitigationPolicy.ActionEnabled(job,first,jobs,saved)==!legacyEnabled&&XaiverPartyMitigationPolicy.ActionEnabled(job,other,jobs,saved)==legacyEnabled,"restart retains independent preferences");
            Check(XaiverPartyMitigationPolicy.SetAction(job,first,false,jobs,saved)&&XaiverPartyMitigationPolicy.SetAction(job,other,false,jobs,saved)&&!jobs.Contains(job),"last off closes old aggregate");
            Check(XaiverPartyMitigationPolicy.SetAction(job,first,true,jobs,saved)&&jobs.Contains(job)&&!XaiverPartyMitigationPolicy.ActionEnabled(job,other,jobs,saved),"reopen one never reenables other");
            Check(!XaiverPartyMitigationPolicy.SetAction(job,99999,true,jobs,saved)&&!XaiverPartyMitigationPolicy.SetAction(42,7560,false,jobs,saved),"unsupported rows and other roles not editable through split");
            Check(jobs.Contains(20)&&jobs.Contains(23)&&jobs.Contains(42),"other jobs unchanged");
            saved[job]=null!;
            Check(pair.All(id=>!XaiverPartyMitigationPolicy.ActionEnabled(job,id,jobs,saved)),"malformed explicit null does not unlock both");
            Check(XaiverPartyMitigationPolicy.SetAction(job,first,true,jobs,saved)&&!XaiverPartyMitigationPolicy.ActionEnabled(job,other,jobs,saved),"repair null by explicit one only");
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
