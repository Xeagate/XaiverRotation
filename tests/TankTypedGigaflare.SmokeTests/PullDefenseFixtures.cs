using XaiverRotation.Engine;
using Xaiver.Dalamud;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.UI;
using GameAction=Lumina.Excel.Sheets.Action;
using DutySheet=Lumina.Excel.Sheets.ContentFinderCondition;

internal static class PullDefenseFixtures
{
    internal static unsafe void Run()
    {
        static void Check(bool yes,string what){if(!yes)throw new Exception("Native pull: "+what);}
        foreach(uint job in new uint[]{19,21,32,37})
        {
            var p=new Player{ClassJob=new(job)};
            Plugin.ObjectTable=new(){LocalPlayer=p};Plugin.PartyList=new();
            foreach(var member in new[]{p,new Player{GameObjectId=20,ClassJob=new(24)},new Player{GameObjectId=21,ClassJob=new(25)},new Player{GameObjectId=22,ClassJob=new(20)}})
            {Plugin.ObjectTable.Add(member);Plugin.PartyList.Add(new(){GameObject=member});}
            var a=new Enemy{GameObjectId=30,BaseId=101,IsCasting=false,CurrentHp=50000};
            var b=new Enemy{GameObjectId=31,BaseId=102,IsCasting=false};
            Plugin.ObjectTable.Add(a);Plugin.ObjectTable.Add(b);
            Plugin.ClientState=new(){TerritoryType=970};Plugin.DutyState.ContentFinderCondition=new(789);
            Plugin.Condition.Bound=true;Plugin.DataManager=new();
            Plugin.DataManager.Duties[789]=new DutySheet{RowId=789,TerritoryType=new(970),ContentType=new(2),IsInDutyFinder=true,LevelingRoulette=true};
            Plugin.DataManager.Rows[7531]=new GameAction{RowId=7531,Name="Rampart",IsPlayerAction=true,CanTargetSelf=true,
                ClassJobLevel=8,ClassJobCategory=new(XaiverTankDefensePolicy.ExpectedActionCategory(job,7531)),IsRoleAction=true};
            Plugin.TimelinePlayback=new();Plugin.TimelineExecutor=new();Plugin.BmrAvailable=false;Plugin.Allowed=true;Plugin.Waiting=false;
            Plugin.SavedJobOptionConfiguration=new();var settings=Plugin.SavedJobOptionConfiguration;
            settings.Group.Clear();settings.AutoTankDefenseJobs.Add(job);
            var opt=XaiverTankPullDefenseOptions.Default;
            var sampler=new XaiverTankPullDefenseNative();
            var manager=(ActionManager*)System.Runtime.InteropServices.NativeMemory.AllocZeroed((nuint)sizeof(ActionManager));
            ActionManager.Cooldown=ActionManager.Unavailable=ActionManager.Morph=false;
            ActionManager.SubmissionCalls=0;UIState.Unlocked=true;
            var receipt=new XaiverTankDefenseReceipt();
            XaiverTankDefenseWeave.Defense? Select(XaiverTankPullProof? proof,long tick=1200,ulong selected=30,bool targetless=false)=>
                XaiverTankDefenseWeave.Find(manager,p,tick,receipt,targetless:targetless,pullProof:proof,pullSelected:selected);
            Check(sampler.Read(p,a,1000)==null,"full HP initial");
            p.CurrentHp=9000;Check(sampler.Read(p,a,1100)!=null,"actual decrease");
            p.CurrentHp=10000;var good=sampler.Read(p,a,1200);
            Check(good!=null&&Select(good)?.Move.Row==7531&&Select(null)==null,"actual native sampler and actual selector choose ordinary mitigation only with proof");
            Check(Select(good,selected:31)==null&&Select(good,targetless:true)==null&&Select(good,tick:1351)==null,"scope targetless/stale reject");
            p.StatusList.Add(new(71,10));Check(Select(good)==null,"protected");p.StatusList.Clear();
            ActionManager.Cooldown=true;Check(Select(good)==null,"native cooldown");ActionManager.Cooldown=false;
            Plugin.Allowed=false;Check(Select(good)==null,"skill permission");Plugin.Allowed=true;
            settings.AutoTankDefenseJobs.Clear();Check(Select(good)==null&&sampler.Read(p,a,1300)==null,"existing opt-in");settings.AutoTankDefenseJobs.Add(job);
            settings.Pull[job]=XaiverTankPullDefenseOptions.Disabled;Check(Select(good)==null&&sampler.Read(p,a,1400)==null,"extra opt-in");settings.Pull[job]=opt;
            Plugin.TimelineExecutor.Active=true;Check(Select(good)==null&&sampler.Read(p,a,1500)==null,"timeline");Plugin.TimelineExecutor.Active=false;
            Plugin.ClientState.TerritoryType=733;Check(Select(good)==null&&sampler.Read(p,a,1600)==null,"wrong duty");Plugin.ClientState.TerritoryType=970;
            Plugin.IsTraining=true;Check(Select(good)==null&&sampler.Read(p,a,1700)==null,"training");Plugin.IsTraining=false;
            b.TargetObjectId=20;p.CurrentHp=10000;Check(sampler.Read(p,a,1800)==null,"wrong enemy target");p.CurrentHp=9000;Check(sampler.Read(p,a,1900)==null,"wrong recipient despite HP loss");b.TargetObjectId=9;
            Check(ActionManager.SubmissionCalls==0,"no new sender");
            System.Runtime.InteropServices.NativeMemory.Free(manager);
        }
        Console.WriteLine("PASS actual linked four-tank normal-pull sampler and Find: 2 enemies, 100% recovered HP, no BMR, disabled/cooldown/status/target/territory/timeline negative cases, no sender.");
    }
}
