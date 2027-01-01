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
        foreach(byte level in new byte[]{70,100})
        {
            var p=new Player{ClassJob=new(job),Level=level};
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
            XaiverMitigationObservation.TankReasons.Clear();
            Check(good!=null&&Select(good)?.Move.Row==7531&&Select(null)==null,"actual native sampler and actual selector choose ordinary mitigation only with proof");
            Check(XaiverMitigationObservation.TankReasons.Contains((XaiverDecisionReason.TankDefenseTrashSelected,7531u)) &&
                XaiverMitigationObservation.TankReasons.Contains((XaiverDecisionReason.TankDefenseTrashThreshold,0u)),"anonymous selected and threshold evidence");
            // Source-linked ordinary-pull selector: RSR alternates the two long
            // recasts. Both clocks and rows are observable; this is not a network cast.
            var major = XaiverTankDefensePolicy.Actions(job,level,XaiverTankDefenseKind.Trash)
                .Single(x=>x.Row is 17 or 36920 or 44 or 36923 or 3636 or 36927 or 16148 or 36935);
            ActionManager.RowMorphs[major.Parent]=major.Row;
            Plugin.DataManager.Rows[major.Row]=new GameAction{RowId=major.Row,Name=major.Name,IsPlayerAction=true,
                CanTargetSelf=true,ClassJobLevel=(int)major.Level,
                ClassJobCategory=new(XaiverTankDefensePolicy.ExpectedActionCategory(job,major.Row))};
            Check(Select(good)?.Move.Row==major.Row,"both major clocks ready: long mitigation first");
            // A skill below unlock cannot be used or cause the other to be held.
            p.Level=37; // all four base long cooldowns begin at 38
            Check(Select(good)?.Move.Row==7531,"low sync fallback without long skill");p.Level=level;
            ActionManager.RowClocks[major.Row]=(120,29.99f);
            XaiverMitigationObservation.TankReasons.Clear();
            Check(Select(good)==null,"hold Rampart until long mitigation elapsed 30s");
            Check(XaiverMitigationObservation.TankReasons.Contains((XaiverDecisionReason.TankDefenseTrashStagger,0u)),"anonymous stagger evidence");
            // Same source-linked normal pull, no known personal candidate at this
            // instant. Explicit Reprisal consent can use the verified pack only.
            Plugin.DataManager.Rows[7535]=new GameAction{RowId=7535,Name="Reprisal",IsPlayerAction=true,CanTargetSelf=true,
                ClassJobLevel=22,ClassJobCategory=new(113),IsRoleAction=true,ActionCategory=new(4),CastType=2,EffectRange=5};
            settings.Reprisal.Add(job);
            XaiverMitigationObservation.TankReasons.Clear();
            Check(Select(good) is {Move.Row:7535,Event:null},"opt-in legal ordinary Reprisal fallback for every tank/level");
            Check(XaiverMitigationObservation.TankReasons.Contains((XaiverDecisionReason.TankDefenseTrashSelected,7535u)) &&
                !XaiverMitigationObservation.TankReasons.Contains((XaiverDecisionReason.TankDefenseTrashNoCandidate,0u)),
                "Reprisal fallback reports real selected candidate, not a misleading no-candidate outcome");
            Check(Select(null)==null&&Select(good,targetless:true)==null&&Select(good,selected:31)==null&&Select(good,tick:1351)==null,"require exact fresh original pull proof");
            a.StatusList.Add(new(1193,5));Check(Select(good)==null,"existing enemy Reprisal never overlap");a.StatusList.Clear();
            p.StatusList.Add(new(71,5));Check(Select(good)==null,"existing self protection never overlap");p.StatusList.Clear();
            p.StatusList.Add(new(1894,5));Check(Select(good)==null,"existing group protection on self never overlaps new fallback");p.StatusList.Clear();
            var outsider=new Enemy{GameObjectId=99,BaseId=999,CurrentHp=10000,Position=new(0,0,3),IsCasting=false,
                StatusFlags=Dalamud.Game.ClientState.Objects.Enums.StatusFlags.Hostile};
            Plugin.ObjectTable.Add(outsider);Check(Select(good)==null,"untouched intersecting hostile veto");
            outsider.Position=new(0,9,3);Check(Select(good)==null,"uncertain vertical collateral veto");outsider.Position=new(0,0,3);
            outsider.StatusFlags|=Dalamud.Game.ClientState.Objects.Enums.StatusFlags.InCombat;outsider.TargetObjectId=20;
            Check(Select(good)==null,"intersecting enemy chasing another ally veto");
            outsider.TargetObjectId=9;outsider.Position=new(0,0,20);outsider.IsCasting=true;
            Check(Select(good)==null,"unknown active casting enemy outside footprint veto");Plugin.ObjectTable.Remove(outsider);
            Plugin.BmrAvailable=true;Check(Select(good)?.Move.Row!=7535,"do not steal a BMR event");Plugin.BmrAvailable=false;
            ActionManager.RowClocks[7535]=(60,1);Check(Select(good)==null,"native recast");ActionManager.RowClocks.Remove(7535);
            Plugin.Allowed=false;Check(Select(good)==null,"skill explicitly disabled");Plugin.Allowed=true;
            a.Position=new(0,0,6);Check(Select(good)==null,"selected centre outside 5y even if hitbox touches");a.Position=new(0,0,4);
            Plugin.TimelineExecutor.Active=true;Check(Select(good)==null,"no new route under timeline");Plugin.TimelineExecutor.Active=false;
            settings.Reprisal.Clear();Plugin.DataManager.Rows.Remove(7535);
            Check(Select(good)==null,"explicit Reprisal OFF retains original behavior");
            ActionManager.RowClocks[major.Row]=(120,30);
            Check(Select(good)?.Move.Row==7531,"Rampart now after long mitigation elapsed 30s");
            ActionManager.RowClocks.Clear();
            ActionManager.RowClocks[7531]=(90,59.99f);
            Check(Select(good)==null,"hold long mitigation until Rampart elapsed 60s");
            ActionManager.RowClocks[7531]=(90,60);
            Check(Select(good)?.Move.Row==major.Row,"long mitigation now after Rampart elapsed 60s");
            ActionManager.RowClocks[7531]=(90,float.NaN);
            Check(Select(good)?.Move.Row==major.Row,"unreadable cooldown preserves legitimate fallback");
            ActionManager.RowClocks.Clear();
            if(job==32)
            {
                var tbn = XaiverTankDefensePolicy.Actions(job,level,XaiverTankDefenseKind.Trash).Single(x=>x.Row==7393);
                Plugin.DataManager.Rows[7393]=new GameAction{RowId=7393,Name=tbn.Name,IsPlayerAction=true,CanTargetSelf=true,
                    ClassJobLevel=70,ClassJobCategory=new(98),UnlockLink=new(1)};
                p.CurrentMp=3000;Check(Select(good)?.Move.Row==7393,"legal TBN first, explicit local recipient");
                Check(Select(good)?.Move.Target==p.GameObjectId,"TBN targets self");
                p.CurrentMp=2999;Check(Select(good)?.Move.Row==major.Row,"MP insufficient does not hide other mitigation");
                p.CurrentMp=3000;p.Level=69;Check(Select(good)?.Move.Row==(level==70?major.Row:7531u),"unlearned TBN no ordinary block");p.Level=level;
                ActionManager.RowClocks[7393]=(15,1);Check(Select(good)?.Move.Row==major.Row,"TBN cooldown falls through to legal major");
                ActionManager.RowClocks.Clear();
                var recovery=new XaiverTankPullShieldRecovery();
                recovery.Arm(good,1200,0);
                Check(recovery.Active,"accepted TBN ordinary receipt requires observed status");
                var shieldProof=sampler.Read(p,a,1300);
                p.StatusList.Add(new(1178,6.5f));
                Check(Select(shieldProof,1300)==null&&!recovery.Observe(shieldProof,1300,6.5f),"real shield stays protected");
                p.StatusList.Clear();
                ActionManager.RowClocks[7393]=(15,1);
                var breakProof=sampler.Read(p,a,1400);
                Check(1400<1200+5000 && Select(breakProof,1400)?.Move.Row==major.Row,
                    "baseline fixed 5s gate would block the actual eligible ordinary selector after TBN vanished");
                Check(recovery.Observe(breakProof,1400,0),"observed shield early loss releases only ordinary receipt");
                // Integrated candidate regression: the released cadence never overrides
                // either exact Rampart status; a valid ordinary selector still owns mitigation.
                p.StatusList.Add(new(1191,10));
                Check(recovery.Observe(breakProof,1400,0)&&Select(breakProof,1400)==null,
                    "TBN early-break receipt does not bypass simultaneously active enhanced Rampart");
                p.StatusList.Clear();p.StatusList.Add(new(71,10));
                Check(Select(breakProof,1400)==null,"TBN early-break receipt also preserves ordinary Rampart");
                p.StatusList.Clear();
                Check(Select(breakProof,1400)?.Move.Row==major.Row,"both shields gone: existing legal selector restores major mitigation");

                ActionManager.RowClocks.Clear();Plugin.DataManager.Rows.Remove(7393);p.CurrentMp=10000;
            }
            // The original legacy/fallback route and self-busters are deliberately
            // not held when no authoritative normal-pull proof exists.
            var c=new Enemy{GameObjectId=32,BaseId=103,IsCasting=false};
            Plugin.ObjectTable.Add(c);p.CurrentHp=3000;ActionManager.RowClocks[major.Row]=(120,1);
            Check(Select(null)?.Move.Row==7531,"low HP emergency fallback unaffected");
            p.CurrentHp=10000;Plugin.ObjectTable.Remove(c);ActionManager.RowClocks.Clear();
            Plugin.DataManager.Rows.Remove(major.Row);ActionManager.RowMorphs.Clear();
            Check(Select(good,selected:31)==null&&Select(good,targetless:true)==null&&Select(good,tick:1351)==null,"scope targetless/stale reject");
            XaiverMitigationObservation.TankReasons.Clear();p.StatusList.Add(new(71,10));Check(Select(good)==null,"protected");p.StatusList.Clear();
            Check(XaiverMitigationObservation.TankReasons.Contains((XaiverDecisionReason.TankDefenseTrashCovered,0u)),"anonymous coverage evidence");
            p.StatusList.Add(new(1191,10));Check(Select(good)==null,"enhanced real Rampart 1191 protects ordinary pull");p.StatusList.Clear();
            p.StatusList.Add(new(1191,0));Check(Select(good)?.Move.Row==7531,"expired Rampart does not delay protection");p.StatusList.Clear();
            XaiverMitigationObservation.TankReasons.Clear();ActionManager.Cooldown=true;Check(Select(good)==null,"native cooldown");ActionManager.Cooldown=false;
            Check(XaiverMitigationObservation.TankReasons.Contains((XaiverDecisionReason.TankDefenseTrashNative,0u))&&XaiverMitigationObservation.TankReasons.Contains((XaiverDecisionReason.TankDefenseTrashNoCandidate,0u)),"anonymous candidate refusal evidence");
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
        Console.WriteLine("PASS actual linked four-tank normal-pull sampler and Find: 2 enemies, 100% recovered HP, Lv70/100 exact rows, RSR major cooldown 30s/60s boundaries, strict opt-in trash Reprisal fallback, anonymous actual selector reasons, low level/HP and unreadable clock fallback, no BMR, disabled/cooldown/status/target/territory/timeline negative cases, no sender.");
    }
}
