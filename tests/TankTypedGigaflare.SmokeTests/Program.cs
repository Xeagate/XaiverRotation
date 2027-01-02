using System.Text.Json.Nodes;
using System.Numerics;
using XaiverRotation.Engine;
using Xaiver.Dalamud;
using Dalamud.Game.ClientState.Objects.Types;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.UI;
using GameAction=Lumina.Excel.Sheets.Action;

unsafe
{
    static void Check(bool pass,string reason){if (!pass)throw new Exception(reason);}
    const long start=100_000;
    var shakeAllFailures=new List<string>();
    static XaiverUcobGigaflareLease Prepare(uint job,int ordinal=1,bool enable=true,bool consent=true)
    {
        var draft=XaiverTimelineDraft.NewPtl();
        draft.Root["Meta"]!["TerritoryId"]=733;
        var actions=(JsonArray)draft.Root["Entries"]![0]!["EntryGroup"]!["Actions"]!;
        var action=new JsonObject();actions.Add(action);
        XaiverTimelineDraft.ConfigurePartyMitigation(action,ordinal);
        action["Enabled"]=enable;
        var plan=draft.Validate();
        var playback=new XaiverTimelinePlayback();
        var ctx=new XaiverTimelineContext(9,job,733);
        playback.Load(plan);
        Check(playback.Arm(ctx,false,useLiveSkills:consent),"Arm real PTL");
        long t=0;
        void Frame(XaiverUcobActor actor)
        {
            playback.Observe(ctx,true,start+t);
            playback.ObserveUcobRaid([actor],false,false);
            playback.Process(); t+=100;
        }
        Frame(new(10,XaiverUcobRaidPreview.Twintania,true,false,0,-1));
        Frame(new(11,XaiverUcobRaidPreview.Nael,true,false,0,-1));
        Frame(new(12,XaiverUcobRaidPreview.Bahamut,true,false,0,-1));
        for(var n=1;n<=ordinal;n++)
        {
            long onset=t;
            int frames=n==ordinal?13:60;
            for(int f=0;f<frames;f++)Frame(new(12,XaiverUcobRaidPreview.Bahamut,true,false,9942,onset,NativeCastTarget:12,NativeCastLength:6000));
            if(n<ordinal)Frame(new(12,XaiverUcobRaidPreview.Bahamut,true,false,0,-1));
        }
        Plugin.TimelinePlayback=playback;
        if(!enable || !consent)
        {
            Check(playback.GigaflareLease(9,job,start+t-100)==null,"No consent or disabled");
            return default;
        }
        return playback.GigaflareLease(9,job,start+t-100)??throw new Exception("Missing real lease");
    }
    static Player Party(uint job)
    {
        var player=new Player { ClassJob=new(job) };
        Plugin.PartyList.Clear();Plugin.ObjectTable.Clear();Plugin.ObjectTable.LocalPlayer=player;
        Plugin.PartyList.Add(new(){GameObject=player});Plugin.ObjectTable.Add(player);
        for(uint n=0;n<7;n++)
        {
            var ally=new Player {GameObjectId=100+n,Position=new(0,0,n)};
            Plugin.PartyList.Add(new(){GameObject=ally});Plugin.ObjectTable.Add(ally);
        }
        Plugin.ObjectTable.Add(new Enemy());
        Plugin.DataManager.Rows.Clear();Plugin.BmrReads=0;Plugin.Allowed=true;Plugin.Waiting=false;
        Plugin.SavedJobOptionConfiguration=new();
        ActionManager.Cooldown=ActionManager.Unavailable=ActionManager.Morph=ActionManager.Reject=false;
        UIState.Unlocked=true; ActionManager.SubmissionCalls=0;
        Plugin.DataManager.Rows.Add(9942,new GameAction{RowId=9942,Name="Gigaflare",EffectRange=80,Range=0,Cast100ms=60,CastType=5,AttackType=new(5),ActionCategory=new(3),CanTargetSelf=true});
        foreach(var a in XaiverTankDefensePolicy.Actions(job,70,XaiverTankDefenseKind.Raidwide).Append(new(7535,7535,22,"Reprisal")))
            Plugin.DataManager.Rows.Add(a.Row,new GameAction{RowId=a.Row,Name=a.Name,IsPlayerAction=true,CanTargetSelf=true,
                ClassJobLevel=(int)a.Level,ClassJobCategory=new(XaiverTankDefensePolicy.ExpectedActionCategory(job,a.Row)),
                IsRoleAction=a.Row==7535,ActionCategory=new(4), CastType=2, EffectRange=a.Row==7535?5:30,UnlockLink=new(1)});
        return player;
    }

    foreach(var (job,row) in new (uint,uint)[] {(19,3540),(21,7388),(32,16471),(37,16160)})
    {
        var p=Party(job);
        var lease=Prepare(job);
        var tick=lease.SampledAt;
        var manager=(ActionManager*)System.Runtime.InteropServices.NativeMemory.AllocZeroed((nuint)sizeof(ActionManager));
        var receipt=new XaiverTankDefenseReceipt();
        XaiverTankDefenseWeave.Defense? Find(bool continuation=false,XaiverUcobGigaflareLease? test=null)
        {
            return XaiverTankDefenseWeave.Find(manager,p,tick,receipt,continuationPending:continuation,gigaflare:test??lease);
        }
        // Both the native selection entry and the production driver require
        // explicit lease routing; neither may reach a BMR-only substitute.
        Check(XaiverTankDefenseWeave.Find(manager,p,tick,receipt)==null && Plugin.BmrReads==0,
            "typed scope no explicit lease");
        Check(Find()?.Move.Row==row && Plugin.BmrReads==0,"exact four-job row");
        Check(Find(true)==null,"continuation");
        ActionManager.Cooldown=true; Check(Find()==null,"cooldown"); ActionManager.Cooldown=false;
        ActionManager.Unavailable=true; Check(Find()==null,"native unavailable"); ActionManager.Unavailable=false;
        ActionManager.Morph=true; Check(Find()==null,"wrong morph"); ActionManager.Morph=false;
        UIState.Unlocked=false; Check(Find()==null,"native unlock"); UIState.Unlocked=true;
        Plugin.Allowed=false; Check(Find()==null,"skill opt-out"); Plugin.Allowed=true;
        Plugin.Waiting=true;Check(Find()==null,"client waiting");Plugin.Waiting=false;
        manager->AnimationLock=.1f;Check(Find()==null,"animation lock");manager->AnimationLock=0;
        manager->ActionQueued=true;Check(Find()==null,"manager queued");manager->ActionQueued=false;
        Plugin.SavedJobOptionConfiguration!.Group.Clear();Check(Find()==null,"disabled group");Plugin.SavedJobOptionConfiguration.Group.Add(job);
        p.Level=1;Check(Find()==null,"level");p.Level=70;
        var ally=(Player)Plugin.PartyList[7].GameObject!;
        ally.Position=new(31,0,0);Check(Find()==null,"coverage");ally.Position=Vector3.Zero;
        ally.IsDead=true;Check(Find()==null,"dead party");ally.IsDead=false;
        var saved=Plugin.PartyList[7];Plugin.PartyList[7]=Plugin.PartyList[0];Check(Find()==null,"duplicate party");Plugin.PartyList[7]=saved;
        var caster=Plugin.ObjectTable.OfType<Enemy>().Single();
        caster.CastActionType=0;Check(Find()==null,"wrong action type");caster.CastActionType=1;
        caster.CastTargetObjectId=99;Check(Find()==null,"wrong cast target");caster.CastTargetObjectId=12;
        caster.CurrentCastTime=.7f;Check(Find()==null,"wrong cast instance timing");caster.CurrentCastTime=1.2f;
        Plugin.ObjectTable.Add(new Enemy{GameObjectId=13});Check(Find()==null,"duplicate boss");Plugin.ObjectTable.RemoveAt(Plugin.ObjectTable.Count-1);
        Check(Find(test:lease with {SampledAt=lease.SampledAt-500})==null,"stale or forged lease");
        caster.StatusList.Add(new(1193,10));Check(Find()==null,"already covered caster");caster.StatusList.Clear();
        if(job==21){p.StatusList.Add(new(87,10));Check(Find()==null,"do not consume WAR buff");p.StatusList.Clear();}
        if(job==21)
        {
            int shakeCases=0;var shakeFailures=new List<string>();
            void Shake(bool expect,string label,params Dalamud.Game.ClientState.Objects.Types.Status[] statuses)
            {
                p.StatusList.Clear();p.StatusList.AddRange(statuses);shakeCases++;
                if((Find()?.Move.Row==row)!=expect)shakeFailures.Add(label);
            }
            Shake(true,"plain Rampart is not consumed by synced Shake It Off",new Dalamud.Game.ClientState.Objects.Types.Status(71,10));
            Shake(false,"Thrill remains protected",new Dalamud.Game.ClientState.Objects.Types.Status(87,10));
            Shake(false,"Vengeance remains protected",new Dalamud.Game.ClientState.Objects.Types.Status(89,10));
            Shake(false,"Raw Intuition remains protected",new Dalamud.Game.ClientState.Objects.Types.Status(735,10));
            Shake(false,"Rampart cannot mask active consumable mitigation",new Dalamud.Game.ClientState.Objects.Types.Status(71,10),new Dalamud.Game.ClientState.Objects.Types.Status(87,10));
            Shake(false,"existing group coverage",new Dalamud.Game.ClientState.Objects.Types.Status(1457,10));
            Plugin.SavedJobOptionConfiguration.Group.Clear();Shake(false,"group opt-out under Rampart",new Dalamud.Game.ClientState.Objects.Types.Status(71,10));Plugin.SavedJobOptionConfiguration.Group.Add(job);
            p.StatusList.Clear();Console.WriteLine($"Typed synced WAR Shake It Off Rampart {shakeCases-shakeFailures.Count}/{shakeCases}");
            shakeAllFailures.AddRange(shakeFailures);
        }
        Plugin.SavedJobOptionConfiguration.Reprisal.Add(job);
        Check(Find()?.Move.Row==7535,"exact true caster Reprisal");
        caster.Position=new(0,0,6);Check(Find()?.Move.Row==row,"Reprisal range, group still legal");caster.Position=new(0,0,4);
        Plugin.SavedJobOptionConfiguration.Reprisal.Clear();
        var selected=Find()??throw new Exception("selected candidate");
        ActionManager.Reject=true;
        if(manager->UseAction(ActionType.Action,selected.Move.Row,selected.Move.Target))
            XaiverTankDefenseWeave.CompleteTypedAcceptance(lease,tick,receipt,selected.Event);
        Check(Find()!=null && Plugin.TimelinePlayback.GigaflareLease(9,job,tick)!=null,"failed native submission remains same lease");
        ActionManager.Reject=false;
        if(manager->UseAction(ActionType.Action,selected.Move.Row,selected.Move.Target))
            XaiverTankDefenseWeave.CompleteTypedAcceptance(lease,tick,receipt,selected.Event);
        Check(Find()==null && Plugin.TimelinePlayback.GigaflareLease(9,job,tick)==null &&
            !receipt.Allows(selected.Event!.Value) && Plugin.BmrReads==0 && ActionManager.SubmissionCalls==2,
            "accepted native submit retires precise receipt and lease");
        Check(receipt.SuppressUnboundBmrAfterTypedGigaflare(lease.EndsAt+150) &&
            !receipt.SuppressUnboundBmrAfterTypedGigaflare(lease.EndsAt+151),"no stale BMR quarantine beyond exact end");
        Plugin.TimelinePlayback.Stop();
        Check(XaiverTankDefenseWeave.Find(manager,p,tick,receipt)==null && Plugin.BmrReads==0,
            "manual timeline stop does not turn exact accepted native event into BMR-only fallback");
        caster.IsCasting=false;
        Check(XaiverTankDefenseWeave.Find(manager,p,lease.EndsAt+151,receipt)?.Move.Row==row && Plugin.BmrReads==1,
            "after exact end quarantine ordinary independent forecast remains available");
        Prepare(job,2);Prepare(job,enable:false);Prepare(job,consent:false);
        System.Runtime.InteropServices.NativeMemory.Free(manager);
    }

    foreach(var (job,row) in new (uint,uint)[] {(19,3540),(21,7388),(32,16471),(37,16160)})
    foreach(int round in new[]{1,2})
    {
        var player=Party(job);Plugin.ClientState.TerritoryType=777;
        var (pb,_,tick,leaseOpt)=XaiverUwuTypedReplay.Build(9,job,12,round);
        Plugin.TimelinePlayback=pb;
        var lease=leaseOpt??throw new Exception("UWU tank missing lease");
        var boss=Plugin.ObjectTable.OfType<Enemy>().Single();
        boss.BaseId=XaiverUwuRaidPreview.Ultima;boss.CastActionId=11143;boss.TotalCastTime=4;
        boss.CurrentCastTime=1.2f;boss.CastTargetObjectId=12;
        Plugin.DataManager.Rows[11143]=new GameAction{RowId=11143,Name="Tank Purge",EffectRange=40,Range=0,Cast100ms=40,
            CastType=5,AttackType=new(5),ActionCategory=new(3),CanTargetSelf=true};
        var manager=(ActionManager*)System.Runtime.InteropServices.NativeMemory.AllocZeroed((nuint)sizeof(ActionManager));
        var receipt=new XaiverTankDefenseReceipt();
        XaiverTankDefenseWeave.Defense? FindUwu()=>XaiverTankDefenseWeave.Find(manager,player,tick,receipt,gigaflare:lease);
        boss.IsTargetable=false;Check(FindUwu()==null,"UWU not targetable");boss.IsTargetable=true;
        boss.CastTargetObjectId=99;Check(FindUwu()==null,"UWU wrong target");boss.CastTargetObjectId=12;
        boss.CastActionId=9942;Check(FindUwu()==null,"UWU wrong encounter AID");boss.CastActionId=11143;
        var castRow=Plugin.DataManager.Rows[11143];castRow.EffectRange=80;Plugin.DataManager.Rows[11143]=castRow;
        Check(FindUwu()==null,"UWU exact damage radius");castRow.EffectRange=40;Plugin.DataManager.Rows[11143]=castRow;
        player.Level=1;Check(FindUwu()==null,"UWU below unlock");player.Level=70;
        var picked=FindUwu()??throw new Exception("UWU tank legal selection");
        Check(picked.Move.Row==row && picked.Event?.Action==11143,"UWU tank exact row/event");
        Check(manager->UseAction(ActionType.Action,picked.Move.Row,picked.Move.Target),"UWU mock submission");
        XaiverTankDefenseWeave.CompleteTypedAcceptance(lease,tick,receipt,picked.Event);
        Check(FindUwu()==null&&!receipt.Allows(picked.Event!.Value)&&pb.PartyRaidwideLease(9,job,tick)==null&&Plugin.BmrReads==0,"UWU tank same lease retired");
        System.Runtime.InteropServices.NativeMemory.Free(manager);Plugin.ClientState.TerritoryType=733;
    }
    Console.WriteLine("PASS UWU true event through linked four tank selectors and native acceptance callback, both rounds.");

    foreach(var (job,row) in new (uint,uint)[] {(19,3540),(21,7388),(32,16471),(37,16160)})
    {
        var player=Party(job);Plugin.ClientState.TerritoryType=1122;player.Level=90;
        var (pb,_,tick,leaseOpt)=XaiverTopTypedReplay.Build(9,job,12);Plugin.TimelinePlayback=pb;
        var lease=leaseOpt??throw new Exception("TOP tank lease");
        var boss=Plugin.ObjectTable.OfType<Enemy>().Single();boss.BaseId=XaiverTopRaidPreview.OmegaP3;boss.CastActionId=31573;boss.TotalCastTime=5;boss.CurrentCastTime=1.6f;boss.CastTargetObjectId=12;
        Plugin.DataManager.Rows[31573]=new GameAction{RowId=31573,Name="Hello, World",EffectRange=100,Range=0,Cast100ms=50,CastType=2,AttackType=new(5),ActionCategory=new(4),CanTargetSelf=true};
        var manager=(ActionManager*)System.Runtime.InteropServices.NativeMemory.AllocZeroed((nuint)sizeof(ActionManager));var receipt=new XaiverTankDefenseReceipt();
        XaiverTankDefenseWeave.Defense? FindTop()=>XaiverTankDefenseWeave.Find(manager,player,tick,receipt,gigaflare:lease);
        player.Level=91;Check(FindTop()==null,"TOP over sync");player.Level=90;
        boss.IsTargetable=false;Check(FindTop()==null,"TOP source unselectable");boss.IsTargetable=true;
        var castRow=Plugin.DataManager.Rows[31573];castRow.CastType=5;Plugin.DataManager.Rows[31573]=castRow;Check(FindTop()==null,"TOP wrong shape");castRow.CastType=2;castRow.ActionCategory=new(3);Plugin.DataManager.Rows[31573]=castRow;Check(FindTop()==null,"TOP wrong category");castRow.ActionCategory=new(4);Plugin.DataManager.Rows[31573]=castRow;
        Plugin.SavedJobOptionConfiguration!.Reprisal.Add(job);Check(FindTop()?.Move.Row==7535,"TOP Reprisal exact caster");
        boss.Position=new(0,0,6);Check(FindTop()?.Move.Row==row,"TOP Reprisal range fallback");boss.Position=new(0,0,4);
        Plugin.SavedJobOptionConfiguration.Reprisal.Clear();
        var pick=FindTop()??throw new Exception("TOP tank select");Check(pick.Move.Row==row&&pick.Event?.Action==31573,"TOP tank exact row");
        Check(manager->UseAction(ActionType.Action,pick.Move.Row,pick.Move.Target),"TOP tank fake accepted");
        XaiverTankDefenseWeave.CompleteTypedAcceptance(lease,tick,receipt,pick.Event);
        Check(pb.PartyRaidwideLease(9,job,tick)==null&&Plugin.BmrReads==0,"TOP accepted once");
        System.Runtime.InteropServices.NativeMemory.Free(manager);Plugin.ClientState.TerritoryType=733;
    }
    Console.WriteLine("PASS TOP 4 tank linked selectors and acceptance callback Lv90.");
    foreach(var (job,row) in new (uint,uint)[] {(19,3540),(21,7388),(32,16471),(37,16160)})
    {
        var player=Party(job);Plugin.ClientState.TerritoryType=1238;player.Level=100;
        var (pb,_,tick,leaseOpt)=XaiverFruTypedReplay.Build(9,job,12);Plugin.TimelinePlayback=pb;
        var lease=leaseOpt??throw new Exception("FRU tank lease");
        var boss=Plugin.ObjectTable.OfType<Enemy>().Single();boss.BaseId=XaiverFruRaidPreview.Fatebreaker;boss.CastActionId=40170;boss.TotalCastTime=5;boss.CurrentCastTime=1.6f;boss.CastTargetObjectId=12;
        Plugin.DataManager.Rows[40170]=new GameAction{RowId=40170,Name="Burnished Glory",EffectRange=40,Range=0,Cast100ms=50,CastType=2,AttackType=new(5),ActionCategory=new(3),CanTargetSelf=true};
        var manager=(ActionManager*)System.Runtime.InteropServices.NativeMemory.AllocZeroed((nuint)sizeof(ActionManager));var receipt=new XaiverTankDefenseReceipt();
        XaiverTankDefenseWeave.Defense? FindTop()=>XaiverTankDefenseWeave.Find(manager,player,tick,receipt,gigaflare:lease);
        player.Level=101;Check(FindTop()==null,"FRU over sync");player.Level=100;
        boss.IsTargetable=false;Check(FindTop()==null,"FRU source unselectable");boss.IsTargetable=true;
        var castRow=Plugin.DataManager.Rows[40170];castRow.CastType=5;Plugin.DataManager.Rows[40170]=castRow;Check(FindTop()==null,"FRU wrong shape");castRow.CastType=2;castRow.ActionCategory=new(4);Plugin.DataManager.Rows[40170]=castRow;Check(FindTop()==null,"FRU wrong category");castRow.ActionCategory=new(3);Plugin.DataManager.Rows[40170]=castRow;
        castRow.AttackType=new(1);Plugin.DataManager.Rows[40170]=castRow;Check(FindTop()==null,"FRU wrong magical type");castRow.AttackType=new(5);Plugin.DataManager.Rows[40170]=castRow;
        Plugin.SavedJobOptionConfiguration!.Reprisal.Add(job);Check(FindTop()?.Move.Row==7535,"FRU Reprisal exact caster");
        boss.Position=new(0,0,6);Check(FindTop()?.Move.Row==row,"FRU Reprisal range fallback");boss.Position=new(0,0,4);
        Plugin.SavedJobOptionConfiguration.Reprisal.Clear();
        var pick=FindTop()??throw new Exception("FRU tank select");Check(pick.Move.Row==row&&pick.Event?.Action==40170,"FRU tank exact row");
        Check(manager->UseAction(ActionType.Action,pick.Move.Row,pick.Move.Target),"FRU tank fake accepted");
        XaiverTankDefenseWeave.CompleteTypedAcceptance(lease,tick,receipt,pick.Event);
        Check(pb.PartyRaidwideLease(9,job,tick)==null&&Plugin.BmrReads==0,"FRU accepted once");
        System.Runtime.InteropServices.NativeMemory.Free(manager);Plugin.ClientState.TerritoryType=733;
    }
    Console.WriteLine("PASS FRU 4 tank linked selectors and acceptance callback Lv100.");
    foreach(var (job,row) in new (uint,uint)[] {(19,3540),(21,7388),(32,16471),(37,16160)})
    {
        var player=Party(job);Plugin.ClientState.TerritoryType=887;player.Level=80;
        var (pb,_,tick,leaseOpt)=XaiverTeaTypedReplay.Build(9,job,12);Plugin.TimelinePlayback=pb;
        var lease=leaseOpt??throw new Exception("TEA tank lease");
        var boss=Plugin.ObjectTable.OfType<Enemy>().Single();boss.BaseId=XaiverTeaRaidPreview.LivingLiquid;boss.CastActionId=18470;boss.TotalCastTime=4;boss.CurrentCastTime=.9f;boss.CastTargetObjectId=12;
        Plugin.DataManager.Rows[18470]=new GameAction{RowId=18470,Name="Cascade",EffectRange=80,Range=0,Cast100ms=40,CastType=5,AttackType=new(5),ActionCategory=new(3),CanTargetSelf=true};
        var manager=(ActionManager*)System.Runtime.InteropServices.NativeMemory.AllocZeroed((nuint)sizeof(ActionManager));var receipt=new XaiverTankDefenseReceipt();
        XaiverTankDefenseWeave.Defense? FindTop()=>XaiverTankDefenseWeave.Find(manager,player,tick,receipt,gigaflare:lease);
        player.Level=81;Check(FindTop()==null,"TEA over sync");player.Level=80;
        boss.IsTargetable=false;Check(FindTop()==null,"TEA source unselectable");boss.IsTargetable=true;
        var castRow=Plugin.DataManager.Rows[18470];castRow.CastType=2;Plugin.DataManager.Rows[18470]=castRow;Check(FindTop()==null,"TEA wrong shape");castRow.CastType=5;castRow.ActionCategory=new(4);Plugin.DataManager.Rows[18470]=castRow;Check(FindTop()==null,"TEA wrong category");castRow.ActionCategory=new(3);Plugin.DataManager.Rows[18470]=castRow;
        castRow.AttackType=new(1);Plugin.DataManager.Rows[18470]=castRow;Check(FindTop()==null,"TEA wrong magical type");castRow.AttackType=new(5);Plugin.DataManager.Rows[18470]=castRow;
        Plugin.SavedJobOptionConfiguration!.Reprisal.Add(job);Check(FindTop()?.Move.Row==7535,"TEA Reprisal exact caster");
        boss.Position=new(0,0,6);Check(FindTop()?.Move.Row==row,"TEA Reprisal range fallback");boss.Position=new(0,0,4);
        Plugin.SavedJobOptionConfiguration.Reprisal.Clear();
        var pick=FindTop()??throw new Exception("TEA tank select");Check(pick.Move.Row==row&&pick.Event?.Action==18470,"TEA tank exact row");
        Check(manager->UseAction(ActionType.Action,pick.Move.Row,pick.Move.Target),"TEA tank fake accepted");
        XaiverTankDefenseWeave.CompleteTypedAcceptance(lease,tick,receipt,pick.Event);
        Check(pb.PartyRaidwideLease(9,job,tick)==null&&Plugin.BmrReads==0,"TEA accepted once");
        System.Runtime.InteropServices.NativeMemory.Free(manager);Plugin.ClientState.TerritoryType=733;
    }
    Console.WriteLine("PASS TEA 4 tank linked selectors and acceptance callback Lv80.");
    foreach(var (job,row) in new (uint,uint)[] {(19,3540),(21,7388),(32,16471),(37,16160)})
    {
        var player=Party(job);Plugin.ClientState.TerritoryType=968;player.Level=90;
        var (pb,_,tick,leaseOpt)=XaiverDsrTypedReplay.Build(9,job,12);Plugin.TimelinePlayback=pb;
        var lease=leaseOpt??throw new Exception("DSR tank lease");
        var boss=Plugin.ObjectTable.OfType<Enemy>().Single();boss.BaseId=XaiverDsrRaidPreview.Adelphel;boss.CastActionId=25300;boss.TotalCastTime=4;boss.CurrentCastTime=.9f;boss.CastTargetObjectId=12;
        var companion=new Enemy{GameObjectId=112,BaseId=XaiverDsrRaidPreview.Grinnaux,IsCasting=false,CastActionId=0};Plugin.ObjectTable.Add(companion);
        Plugin.DataManager.Rows[25300]=new GameAction{RowId=25300,Name="Holiest of Holy",EffectRange=80,Range=0,Cast100ms=40,CastType=2,AttackType=new(5),ActionCategory=new(3),CanTargetSelf=true};
        var manager=(ActionManager*)System.Runtime.InteropServices.NativeMemory.AllocZeroed((nuint)sizeof(ActionManager));var receipt=new XaiverTankDefenseReceipt();
        XaiverTankDefenseWeave.Defense? FindTop()=>XaiverTankDefenseWeave.Find(manager,player,tick,receipt,gigaflare:lease);
        companion.IsTargetable=false;Check(FindTop()==null,"DSR companion unselectable at submit");companion.IsTargetable=true;
        companion.GameObjectId++;Check(FindTop()==null,"DSR changed companion at submit");companion.GameObjectId--;
        companion.IsCasting=true;Check(FindTop()==null,"DSR companion cast at submit");companion.IsCasting=false;
        player.Level=91;Check(FindTop()==null,"DSR over sync");player.Level=90;
        boss.IsTargetable=false;Check(FindTop()==null,"DSR source unselectable");boss.IsTargetable=true;
        var castRow=Plugin.DataManager.Rows[25300];castRow.CastType=5;Plugin.DataManager.Rows[25300]=castRow;Check(FindTop()==null,"DSR wrong shape");castRow.CastType=2;castRow.ActionCategory=new(4);Plugin.DataManager.Rows[25300]=castRow;Check(FindTop()==null,"DSR wrong category");castRow.ActionCategory=new(3);Plugin.DataManager.Rows[25300]=castRow;
        castRow.AttackType=new(1);Plugin.DataManager.Rows[25300]=castRow;Check(FindTop()==null,"DSR wrong magical type");castRow.AttackType=new(5);Plugin.DataManager.Rows[25300]=castRow;
        Plugin.SavedJobOptionConfiguration!.Reprisal.Add(job);Check(FindTop()?.Move.Row==7535,"DSR Reprisal exact caster");
        boss.Position=new(0,0,6);Check(FindTop()?.Move.Row==row,"DSR Reprisal range fallback");boss.Position=new(0,0,4);
        Plugin.SavedJobOptionConfiguration.Reprisal.Clear();
        var pick=FindTop()??throw new Exception("DSR tank select");Check(pick.Move.Row==row&&pick.Event?.Action==25300,"DSR tank exact row");
        Check(manager->UseAction(ActionType.Action,pick.Move.Row,pick.Move.Target),"DSR tank fake accepted");
        XaiverTankDefenseWeave.CompleteTypedAcceptance(lease,tick,receipt,pick.Event);
        Check(pb.PartyRaidwideLease(9,job,tick)==null&&Plugin.BmrReads==0,"DSR accepted once");
        System.Runtime.InteropServices.NativeMemory.Free(manager);Plugin.ClientState.TerritoryType=733;
    }
    Console.WriteLine("PASS DSR 4 tank linked selectors and acceptance callback Lv90.");
    // Link the real ordinary TBN demand selector, not just its pure timing helper.
    {
        var p=Party(32);
        p.CurrentMp=3000;
        Plugin.TimelinePlayback=new();
        Plugin.SavedJobOptionConfiguration!.AutoTankDefenseJobs.Add(32);
        var enemy=Plugin.ObjectTable.OfType<Enemy>().Single();
        enemy.CastActionId=584; enemy.CastTargetObjectId=p.GameObjectId;
        enemy.CurrentCastTime=2; enemy.TotalCastTime=6;
        Plugin.DataManager.Rows[584]=new GameAction{RowId=584,Name="Confirmed buster"};
        Plugin.DataManager.Rows[7393]=new GameAction{RowId=7393,Name="The Blackest Night",IsPlayerAction=true,
            CanTargetSelf=true,ClassJobLevel=70,ClassJobCategory=new(98),ActionCategory=new(4),UnlockLink=new(1)};
        var manager=(ActionManager*)System.Runtime.InteropServices.NativeMemory.AllocZeroed((nuint)sizeof(ActionManager));
        var receipt=new XaiverTankDefenseReceipt();
        const long tick=200000;
        bool Demand(long next=tick,bool rejected=false)=>XaiverTankDefenseWeave.HasVerifiedDrkTbnDemand(manager,p,tick,next,receipt,rejected);
        Check(Demand(),"ordinary exact native self-buster reserves last paid MP");
        Check(!Demand(tick+3500),"next retry too late");
        Check(!Demand(rejected:true),"rejected TBN releases reserve");
        enemy.CastTargetObjectId=100;Check(!Demand(),"wrong recipient");enemy.CastTargetObjectId=p.GameObjectId;
        enemy.CastActionId=900000;Check(!Demand(),"unknown native cast");enemy.CastActionId=584;
        enemy.IsCasting=false;Check(!Demand(),"BMR only cannot hold MP");enemy.IsCasting=true;
        enemy.CurrentCastTime=0;Check(!Demand(),"too early");enemy.CurrentCastTime=5.5f;Check(!Demand(),"too late");enemy.CurrentCastTime=2;
        p.Level=69;Check(!Demand(),"level sync");p.Level=70;
        UIState.Unlocked=false;Check(!Demand(),"quest locked");UIState.Unlocked=true;
        ActionManager.Cooldown=true;Check(!Demand(),"cooldown unavailable");ActionManager.Cooldown=false;
        manager->ActionQueued=true;Check(!Demand(),"occupied queue");manager->ActionQueued=false;
        p.StatusList.Add(new(1178,8));Check(!Demand(),"covered self-buster");p.StatusList.Clear();
        Plugin.TimelineExecutor.Active=true;Check(!Demand(),"timeline owns defense");Plugin.TimelineExecutor.Active=false;
        Plugin.SavedJobOptionConfiguration.AutoTankDefenseJobs.Clear();Check(!Demand(),"auto off");Plugin.SavedJobOptionConfiguration.AutoTankDefenseJobs.Add(32);
        receipt.Accepted(new(enemy.GameObjectId,584,p.GameObjectId,tick+4000));Check(!Demand(),"accepted receipt cannot reserve again");
        Check(Plugin.BmrReads==0&&ActionManager.SubmissionCalls==0,"read-only native demand");
        System.Runtime.InteropServices.NativeMemory.Free(manager);
    }
    Console.WriteLine("PASS ordinary DRK exact native TBN reserve and no submission.");
    // Ordinary Stigma targetless path with no BMR provider. Link the actual
    // native selector; the fake manager records acceptance but no real game use.
    foreach(var (job, selfRow, groupRow) in new (uint,uint,uint)[] {(19,7531,3540),(21,7531,7388),(32,7393,16471),(37,7531,16160)})
    {
        var p=Party(job);p.Level=90;
        Plugin.ClientState.TerritoryType=986;
        Plugin.TimelinePlayback=new();Plugin.BmrAvailable=false;
        Plugin.PartyList.RemoveRange(4,4);
        var boss=Plugin.ObjectTable.OfType<Enemy>().Single();
        boss.BaseId=0x3416;boss.HitboxRadius=6;boss.CastActionId=25525;boss.CastTargetObjectId=p.GameObjectId;
        boss.TotalCastTime=5;boss.CurrentCastTime=2;boss.Position=new(0,0,8);
        Plugin.DataManager.Rows[25525]=new GameAction{RowId=25525,Name="Wheel",Cast100ms=50,CastType=1,Range=6,EffectRange=0,
            AttackType=new(3),ActionCategory=new(4),CanTargetHostile=true};
        Plugin.DataManager.Rows[25524]=new GameAction{RowId=25524,Name="Atomic Flame",Cast100ms=50,CastType=2,Range=0,EffectRange=40,
            AttackType=new(5),ActionCategory=new(4),CanTargetSelf=true};
        var a=XaiverTankDefensePolicy.Actions(job,90,XaiverTankDefenseKind.SelfBuster).Single(a=>a.Row==selfRow);
        Plugin.DataManager.Rows[selfRow]=new GameAction{RowId=selfRow,Name=a.Name,IsPlayerAction=true,CanTargetSelf=true,ClassJobLevel=(int)a.Level,
            ClassJobCategory=new(XaiverTankDefensePolicy.ExpectedActionCategory(job,selfRow)),IsRoleAction=selfRow==7531,UnlockLink=new(1)};
        Plugin.SavedJobOptionConfiguration!.AutoTankDefenseJobs.Add(job);
        var manager=(ActionManager*)System.Runtime.InteropServices.NativeMemory.AllocZeroed((nuint)sizeof(ActionManager));
        var receipt=new XaiverTankDefenseReceipt();
        const long tick=300000;
        XaiverTankDefenseWeave.Defense? Find(bool continuation=false)=>XaiverTankDefenseWeave.Find(manager,p,tick,receipt,targetless:true,continuationPending:continuation);
        var selected=Find();
        Check(selected?.Move.Row==selfRow&&selected?.Event is { Action:25525,BossModOnly:false,Recipient:9 },"native Wheel exact self for all jobs");
        // Native status 1857 is only caster heal-on-hit (not damage reduction);
        // 1858 is the party recipient's actual damage-reducing Nascent Glint.
        if (job == 21)
        {
            int nascentCases=0;var nascentFailures=new List<string>();
            void Nascent(bool expect,string label,params Dalamud.Game.ClientState.Objects.Types.Status[] statuses)
            {
                p.StatusList.Clear();p.StatusList.AddRange(statuses);nascentCases++;
                if ((Find()?.Move.Row==selfRow)!=expect) nascentFailures.Add(label);
            }
            Nascent(true,"caster-only Nascent Flash does not cover lethal native Wheel",new Dalamud.Game.ClientState.Objects.Types.Status(1857,8));
            Nascent(false,"recipient Nascent Glint remains actual coverage",new Dalamud.Game.ClientState.Objects.Types.Status(1858,8));
            Nascent(false,"both statuses retain real recipient coverage",new Dalamud.Game.ClientState.Objects.Types.Status(1857,8),new Dalamud.Game.ClientState.Objects.Types.Status(1858,8));
            Nascent(false,"heal-on-hit cannot bypass actual Rampart coverage",new Dalamud.Game.ClientState.Objects.Types.Status(1857,8),new Dalamud.Game.ClientState.Objects.Types.Status(71,8));
            Nascent(true,"expired heal-on-hit not coverage",new Dalamud.Game.ClientState.Objects.Types.Status(1857,0));
            ActionManager.Cooldown=true;Nascent(false,"still reject native cooldown under Nascent Flash",new Dalamud.Game.ClientState.Objects.Types.Status(1857,8));ActionManager.Cooldown=false;
            Plugin.Allowed=false;Nascent(false,"still reject skill-disabled under Nascent Flash",new Dalamud.Game.ClientState.Objects.Types.Status(1857,8));Plugin.Allowed=true;
            p.StatusList.Clear();
            // Baseline healthy ordinary trash recognizes the healing-in-pull status.
            nascentCases++;if (!XaiverTankDefensePolicy.OrdinaryTrashProtected(new[]{1857u})) nascentFailures.Add("ordinary trash healing policy unchanged");
            Console.WriteLine($"Native self-buster Nascent coverage {nascentCases-nascentFailures.Count}/{nascentCases}");
            if(nascentFailures.Count>0)throw new Exception(string.Join("\n",nascentFailures));
        }
        // Same actual native snapshot via the original two consumer entry points.
        // The healer needs a distinct fully identified four-person party and
        // reads a different local actor; its result remains a hint only.
        var healer=(Player)Plugin.PartyList[1].GameObject!;
        healer.ClassJob=new(24);
        ((Player)Plugin.PartyList[2].GameObject!).ClassJob=new(20);
        ((Player)Plugin.PartyList[3].GameObject!).ClassJob=new(25);
        XaiverNativeHealerDamageHint.Timing Hint()
        {
            Plugin.ObjectTable.LocalPlayer=healer;
            var answer=XaiverNativeHealerDamageHint.Observe(healer);
            Plugin.ObjectTable.LocalPlayer=p;
            return answer;
        }
        Check(Hint().Tankbuster==3,"same Wheel observed as a healer hint, not a send");
        boss.CurrentCastTime=4;Plugin.BmrAvailable=true;
        Check(Find()?.Event is {Action:25525,BossModOnly:false}&&Hint().Tankbuster==1,"matching native/BMR both retain native proof");
        Plugin.BmrAvailable=false;boss.CurrentCastTime=2;
        var oldTarget=boss.CastTargetObjectId;boss.CastTargetObjectId=healer.GameObjectId;
        Check(Find()==null&&!Hint().DamageSoon,"both reject incorrect actual recipient");
        boss.CastTargetObjectId=oldTarget;
        var oldRow=Plugin.DataManager.Rows[25525];var wrong=oldRow;wrong.AttackType=new(5);Plugin.DataManager.Rows[25525]=wrong;
        Check(Find()==null&&!Hint().DamageSoon,"both reject wrong exact sheet");Plugin.DataManager.Rows[25525]=oldRow;
        var saved=Plugin.PartyList[3];Plugin.PartyList[3]=Plugin.PartyList[2];
        Check(Find()?.Event is {Action:25525}&&!Hint().DamageSoon,"consumer-specific Wheel party condition retained");
        Plugin.PartyList[3]=saved;

        Plugin.ClientState.TerritoryType=733;Check(Find()==null,"wrong territory");Plugin.ClientState.TerritoryType=986;
        boss.BaseId=1;Check(Find()==null,"wrong boss");boss.BaseId=0x3416;
        boss.CastTargetObjectId=100;Check(Find()==null,"another tank");boss.CastTargetObjectId=p.GameObjectId;
        boss.Position=new(0,0,12.1f);Check(Find()==null,"Wheel outside exact range");boss.Position=new(0,0,8);
        boss.CastActionType=0;Check(Find()==null,"wrong action type");boss.CastActionType=1;
        boss.CurrentCastTime=4.5f;Check(Find()==null,"too late");boss.CurrentCastTime=0;Check(Find()==null,"too early");boss.CurrentCastTime=2;
        boss.IsCasting=false;Check(Find()==null,"no actual cast");boss.IsCasting=true;
        var other=new Enemy{BaseId=0x3416,GameObjectId=88};Plugin.ObjectTable.Add(other);Check(Find()==null,"ambiguous boss");Plugin.ObjectTable.Remove(other);
        var observed=Plugin.DataManager.Rows[25525];observed.CastType=2;Plugin.DataManager.Rows[25525]=observed;Check(Find()==null,"wrong sheet shape");
        observed.CastType=1;Plugin.DataManager.Rows[25525]=observed;
        boss.StatusFlags=Dalamud.Game.ClientState.Objects.Enums.StatusFlags.Hostile;Check(Find()==null,"not in combat");
        boss.StatusFlags|=Dalamud.Game.ClientState.Objects.Enums.StatusFlags.InCombat;
        Plugin.DataManager.Rows[584]=new GameAction{RowId=584,Name="Unrelated classified buster"};
        boss.CastActionId=584;Check(Find()==null,"unrelated listed AID");boss.CastActionId=25525;
        Check(Find(continuation:true)==null,"committed GNB continuation retained");
        p.StatusList.Add(new(1178,8));Check(Find()==null,"already covered");p.StatusList.Clear();
        ActionManager.Cooldown=true;Check(Find()==null,"could not send on cooldown");ActionManager.Cooldown=false;
        manager->ActionQueued=true;Check(Find()==null,"queue occupied");manager->ActionQueued=false;
        Plugin.TimelineExecutor.Active=true;Check(Find()==null,"timeline owns");Plugin.TimelineExecutor.Active=false;
        Check(manager->UseAction(ActionType.Action,selected!.Value.Move.Row,selected.Value.Move.Target),"native fake accepts");
        receipt.Accepted(selected.Value.Event!.Value);Check(Find()==null,"receipt de-duplicates Wheel");
        boss.CastActionId=25524;boss.CastTargetObjectId=boss.GameObjectId;boss.Position=new(0,0,4);
        var group=Find();Check(group?.Move.Row==groupRow&&group?.Event is { Action:25524,BossModOnly:false,Recipient:0 },"Atomic Flame native group all jobs");
        if(job==21)
        {
            int shakeCases=0;var shakeFailures=new List<string>();
            void Shake(bool expect,string label,params Dalamud.Game.ClientState.Objects.Types.Status[] statuses)
            {
                p.StatusList.Clear();p.StatusList.AddRange(statuses);shakeCases++;
                if((Find()?.Move.Row==groupRow)!=expect)shakeFailures.Add(label);
            }
            Shake(true,"ordinary confirmed native group damage while Rampart active",new Dalamud.Game.ClientState.Objects.Types.Status(71,10));
            Shake(false,"Thrill remains protected",new Dalamud.Game.ClientState.Objects.Types.Status(87,10));
            Shake(false,"Vengeance remains protected",new Dalamud.Game.ClientState.Objects.Types.Status(89,10));
            Shake(false,"Raw Intuition remains protected",new Dalamud.Game.ClientState.Objects.Types.Status(735,10));
            Shake(false,"Bloodwhetting remains protected",new Dalamud.Game.ClientState.Objects.Types.Status(2678,10));
            Shake(false,"Damnation remains protected",new Dalamud.Game.ClientState.Objects.Types.Status(3832,10));
            Shake(false,"Rampart cannot mask consumable mitigation",new Dalamud.Game.ClientState.Objects.Types.Status(71,10),new Dalamud.Game.ClientState.Objects.Types.Status(2678,10));
            Shake(false,"party already covered",new Dalamud.Game.ClientState.Objects.Types.Status(1457,10));
            var savedAlly=(Player)Plugin.PartyList[3].GameObject!;savedAlly.Position=new(0,0,31);
            Shake(false,"actual party coverage mismatch",new Dalamud.Game.ClientState.Objects.Types.Status(71,10));savedAlly.Position=new(0,0,2);
            Plugin.SavedJobOptionConfiguration.Group.Clear();Shake(false,"group explicit opt-out",new Dalamud.Game.ClientState.Objects.Types.Status(71,10));Plugin.SavedJobOptionConfiguration.Group.Add(job);
            ActionManager.Cooldown=true;Shake(false,"native cooldown",new Dalamud.Game.ClientState.Objects.Types.Status(71,10));ActionManager.Cooldown=false;
            p.Level=100;p.StatusList.Clear();p.StatusList.Add(new(1191,10));shakeCases++;
            if(XaiverTankDefenseWeave.Find(manager,p,tick,receipt,targetless:false)?.Move.Row!=groupRow)shakeFailures.Add("current Lv100 enhanced Rampart not consumed");
            p.StatusList.Clear();p.StatusList.Add(new(71,10));shakeCases++;
            if(XaiverTankDefenseWeave.Find(manager,p,tick,receipt,targetless:false)?.Move.Row!=groupRow)shakeFailures.Add("current Lv100 plain Rampart not consumed");
            p.StatusList.Add(new(3832,10));shakeCases++;
            if(XaiverTankDefenseWeave.Find(manager,p,tick,receipt,targetless:false)!=null)shakeFailures.Add("current Lv100 Damnation remains protected");
            p.Level=90;
            p.StatusList.Clear();Console.WriteLine($"Ordinary WAR Shake It Off Rampart {shakeCases-shakeFailures.Count}/{shakeCases}");
            shakeAllFailures.AddRange(shakeFailures);
            if(shakeAllFailures.Count>0)throw new Exception(string.Join("\n",shakeAllFailures));
        }
        Check(Hint().Raidwide==3,"same Atomic Flame native healer hint");
        var partyDuplicate=Plugin.PartyList[3];Plugin.PartyList[3]=Plugin.PartyList[2];
        Check(Find()==null&&!Hint().DamageSoon,"both reject duplicate party for raidwide");
        Plugin.PartyList[3]=partyDuplicate;
        // Match the independently enabled Reprisal-only targetless controller route.
        Plugin.SavedJobOptionConfiguration.AutoTankDefenseJobs.Clear();
        Plugin.SavedJobOptionConfiguration.Group.Clear();
        Plugin.SavedJobOptionConfiguration.Reprisal.Add(job);
        Check(Find() is { Move.Row:7535,Event:{Action:25524,BossModOnly:false,Recipient:0} },"independent Reprisal exact targetless native raidwide");
        boss.Position=new(0,0,6);Check(Find()==null,"Reprisal-only targetless caster outside five yalms");boss.Position=new(0,0,4);
        boss.IsCasting=false;Check(Find()==null,"Reprisal-only targetless no native cast");
        Plugin.BmrAvailable=true;Check(Find()==null,"Reprisal-only targetless no BMR-only substitution");Plugin.BmrAvailable=false;boss.IsCasting=true;
        boss.CastActionId=584;Check(Find()==null,"Reprisal-only targetless unknown cast");boss.CastActionId=25524;
        Plugin.Allowed=false;Check(Find()==null,"Reprisal-only targetless skill switched off");Plugin.Allowed=true;
        ActionManager.Cooldown=true;Check(Find()==null,"Reprisal-only targetless native cooldown");ActionManager.Cooldown=false;
        boss.StatusList.Add(new(1193,8));Check(Find()==null,"Reprisal-only targetless covered caster");boss.StatusList.Clear();
        Plugin.SavedJobOptionConfiguration.Reprisal.Clear();Check(Find()==null,"all targetless defensive opt-ins off");
        Check(ActionManager.SubmissionCalls==1,"independent targetless selector remains read-only");
        Plugin.SavedJobOptionConfiguration.AutoTankDefenseJobs.Add(job);
        Plugin.SavedJobOptionConfiguration.Group.Add(job);
        Plugin.SavedJobOptionConfiguration.Reprisal.Add(job);Check(Find()?.Move.Row==7535,"Reprisal exact caster");
        boss.Position=new(0,0,6);Check(Find()?.Move.Row==groupRow,"Reprisal out of range falls back");boss.Position=new(0,0,4);
        Plugin.SavedJobOptionConfiguration.Reprisal.Clear();
        var ally=(Player)Plugin.PartyList[3].GameObject!;ally.Position=new(0,0,31);Check(Find()==null,"party outside actual mitigation coverage");
        ally.Position=new(0,0,2);ally.IsDead=true;Check(Find()==null,"dead party member");ally.IsDead=false;
        boss.CastTargetObjectId=p.GameObjectId;Check(Find()==null,"raid cast incorrectly player targeted");boss.CastTargetObjectId=boss.GameObjectId;
        Plugin.SavedJobOptionConfiguration.Group.Clear();Check(Find()==null,"group not opted in");
        Plugin.SavedJobOptionConfiguration.Group.Add(job);
        receipt.Accepted(group!.Value.Event!.Value);Check(Find()==null,"accepted native raid receipt");
        Check(ActionManager.SubmissionCalls==1,"selector has no hidden submission");
        System.Runtime.InteropServices.NativeMemory.Free(manager);
        Plugin.BmrAvailable=true;Plugin.ClientState.TerritoryType=733;
    }
    Console.WriteLine("PASS Stigma targetless exact native Wheel/Atomic Flame, four tanks, BMR absent, fail-closed negatives, native acceptance receipt.");
    // Exact fifteen non-delayable public metadata rows, not copied from registry.
    foreach(var (zone,cfc,oid,aid,raid,range,radius,damage,category) in new (uint,uint,uint,uint,bool,int,int,uint,uint)[]{
        (970,789,0x33E8,25141,false,6,0,1,3),(970,789,0x33E8,25144,true,100,40,5,3),
        (974,787,0x3323,25182,false,3,0,3,3),(974,787,0x3323,25181,true,100,50,3,3),
        (978,786,0x346E,25700,false,100,0,5,2),(978,786,0x346E,25701,true,0,40,5,2),
        (973,792,0x34C7,25950,true,0,40,5,3),
        (970,789,0x33E9,25154,false,6,0,1,3),(970,789,0x33E9,25153,true,100,100,3,3),
        (970,789,0x33EB,25171,false,6,0,3,3),(970,789,0x33EB,25170,true,100,40,5,3),
        (974,787,0x3425,25743,false,6,0,1,3),(974,787,0x3425,25741,true,0,40,5,2),
        (978,786,0x346B,25685,true,0,60,5,2),(973,792,0x34C4,25916,true,0,40,5,3)})
    foreach(var (job,selfRow,groupRow) in new (uint,uint,uint)[]{(19,7531,3540),(21,7531,7388),(32,7393,16471),(37,7531,16160)})
    {
        var p=Party(job);p.Level=zone==970?(byte)86:zone==974?(byte)88:(byte)90;Plugin.ClientState.TerritoryType=zone;Plugin.DutyState.ContentFinderCondition=new(cfc);
        Plugin.TimelinePlayback=new();Plugin.BmrAvailable=false;Plugin.PartyList.RemoveRange(4,4);
        var healer=(Player)Plugin.PartyList[1].GameObject!;healer.ClassJob=new(24);
        ((Player)Plugin.PartyList[2].GameObject!).ClassJob=new(20);
        ((Player)Plugin.PartyList[3].GameObject!).ClassJob=new(25);
        var boss=Plugin.ObjectTable.OfType<Enemy>().Single();boss.BaseId=oid;boss.CastActionId=aid;
        boss.CastTargetObjectId=raid?boss.GameObjectId:p.GameObjectId;boss.TotalCastTime=aid==25741?6:5;boss.CurrentCastTime=boss.TotalCastTime-3;
        boss.Position=new(0,0,4);boss.HitboxRadius=4;
        var row=new GameAction{RowId=aid,Cast100ms=aid==25741?60:50,CastType=raid?2:1,Range=range,EffectRange=radius,
            AttackType=new(damage),ActionCategory=new(category),CanTargetSelf=raid,CanTargetHostile=!raid};
        Plugin.DataManager.Rows[aid]=row;
        var a=XaiverTankDefensePolicy.Actions(job,90,XaiverTankDefenseKind.SelfBuster).Single(a=>a.Row==selfRow);
        Plugin.DataManager.Rows[selfRow]=new GameAction{RowId=selfRow,Name=a.Name,IsPlayerAction=true,CanTargetSelf=true,ClassJobLevel=(int)a.Level,
            ClassJobCategory=new(XaiverTankDefensePolicy.ExpectedActionCategory(job,selfRow)),IsRoleAction=selfRow==7531,UnlockLink=new(1)};
        Plugin.SavedJobOptionConfiguration!.AutoTankDefenseJobs.Add(job);Plugin.SavedJobOptionConfiguration.Group.Add(job);
        var manager=(ActionManager*)System.Runtime.InteropServices.NativeMemory.AllocZeroed((nuint)sizeof(ActionManager));
        var receipt=new XaiverTankDefenseReceipt();const long tick=400000;
        XaiverTankDefenseWeave.Defense? Find(bool targetless=true)=>XaiverTankDefenseWeave.Find(manager,p,tick,receipt,targetless:targetless);
        XaiverNativeHealerDamageHint.Timing Hint()
        {
            Plugin.ObjectTable.LocalPlayer=healer;var result=XaiverNativeHealerDamageHint.Observe(healer);Plugin.ObjectTable.LocalPlayer=p;return result;
        }
        var good=Find();Check(good?.Event is {BossModOnly:false} evt&&evt.Action==aid&&good?.Move.Row==(raid?groupRow:selfRow),"fifteen exact native targetless all tanks");
        Check((raid?Hint().Raidwide:Hint().Tankbuster)==3,"exact shared native healer hint");
        Check(Find(false)?.Event?.Action==aid,"existing selected route still valid");
        boss.CurrentCastTime=boss.TotalCastTime-1;Plugin.BmrAvailable=true;
        if(raid)Plugin.SavedJobOptionConfiguration.AutoTankDefenseJobs.Clear();
        Check(Find()?.Event is {BossModOnly:false} native&&native.Action==aid,"same BMR event keeps native evidence");
        Plugin.BmrAvailable=false;boss.CurrentCastTime=boss.TotalCastTime-3;Plugin.SavedJobOptionConfiguration.AutoTankDefenseJobs.Add(job);
        Plugin.DutyState.ContentFinderCondition=new(1);Check(Find()==null&&!Hint().DamageSoon,"wrong CFC");
        if(raid&&range==100)Check(Find(false)==null,"new generic range100 wrong CFC");
        Plugin.DutyState.ContentFinderCondition=new(cfc);
        boss.BaseId=1;Check(Find()==null&&!Hint().DamageSoon,"wrong boss/phase");boss.BaseId=oid;
        Plugin.ClientState.TerritoryType=986;Check(Find()==null&&!Hint().DamageSoon,"wrong territory");Plugin.ClientState.TerritoryType=zone;
        var bad=row;bad.RowId=aid+1;Plugin.DataManager.Rows[aid]=bad;Check(Find()==null&&!Hint().DamageSoon,"row mismatch");
        if(raid&&range==100)Check(Find(false)==null,"new generic range100 wrong row");
        Plugin.DataManager.Rows[aid]=row;
        var target=boss.CastTargetObjectId;boss.CastTargetObjectId=healer.GameObjectId;Check(Find()==null&&!Hint().DamageSoon,"wrong recipient");boss.CastTargetObjectId=target;
        var dupe=new Enemy{GameObjectId=888,BaseId=oid};Plugin.ObjectTable.Add(dupe);Check(Find()==null&&!Hint().DamageSoon,"duplicate live boss");Plugin.ObjectTable.Remove(dupe);
        // Different registered boss may remain loaded, but cannot produce a second concurrent exact candidate.
        var (otherOid,otherAid,otherRadius,otherRange,otherDmg,otherCat,otherLength)=zone switch {
            970 when oid==0x33E8 => (0x33E9u,25153u,100,100,3u,3u,5),
            970 => (0x33E8u,25144u,40,100,5u,3u,5),
            974 when oid==0x3323 => (0x3425u,25741u,40,0,5u,2u,6),
            974 => (0x3323u,25181u,50,100,3u,3u,5),
            978 when oid==0x346E => (0x346Bu,25685u,60,0,5u,2u,5),
            978 => (0x346Eu,25701u,40,0,5u,2u,5),
            973 when oid==0x34C7 => (0x34C4u,25916u,40,0,5u,3u,5),
            _ => (0x34C7u,25950u,40,0,5u,3u,5)};
        var other=new Enemy{GameObjectId=889,BaseId=otherOid,CastActionId=otherAid,CastTargetObjectId=889,
            IsCasting=false,TotalCastTime=otherLength,CurrentCastTime=otherLength-3};
        Plugin.DataManager.Rows[otherAid]=new GameAction{RowId=otherAid,Cast100ms=otherLength*10,CastType=2,
            Range=otherRange,EffectRange=otherRadius,AttackType=new(otherDmg),ActionCategory=new(otherCat),CanTargetSelf=true};
        Plugin.ObjectTable.Add(other);
        Check(Find()?.Event?.Action==aid&&Hint().DamageSoon,"idle other registered boss does not hide actual cast");
        other.IsCasting=true;
        Check(Find()==null&&!Hint().DamageSoon,"two active registered boss casts ambiguous");
        if(raid&&range==100)Check(Find(false)?.Event?.Action!=aid,"exact Range100 new generic blocked by ambiguity");
        else Check(Find(false)?.Event is {BossModOnly:false},"existing selected generic route remains legal despite new scope ambiguity");
        Plugin.BmrAvailable=true;Check(Find()?.Event is {BossModOnly:true},"independent existing BMR still eligible");
        Plugin.BmrAvailable=false;other.IsCasting=false;Check(Find()?.Event?.Action==aid,"active cast restored after other cast ends");
        Plugin.ObjectTable.Remove(other);Plugin.DataManager.Rows.Remove(otherAid);
        var slot=Plugin.PartyList[3];Plugin.PartyList[3]=Plugin.PartyList[2];Check(Find()==null&&!Hint().DamageSoon,"duplicate party");Plugin.PartyList[3]=slot;
        boss.CastActionType=0;Check(Find()==null&&!Hint().DamageSoon,"non-action");boss.CastActionType=1;
        if(raid){var ally=(Player)slot.GameObject!;var pos=ally.Position;ally.Position=new(0,0,radius+5);Check(Find()==null&&!Hint().DamageSoon,"party outside native circle");ally.Position=pos;}
        else{boss.Position=new(0,0,range+4.1f);Check(Find()==null&&!Hint().DamageSoon,"actual target outside range");boss.Position=new(0,0,4);}
        if(aid==25741){boss.CurrentCastTime=0;Check(Find()==null&&!Hint().DamageSoon,"six-second cast outside five-second lead");boss.CurrentCastTime=3;}
        Plugin.TimelineExecutor.Active=true;Check(Find()==null,"timeline owns");Plugin.TimelineExecutor.Active=false;
        Plugin.SavedJobOptionConfiguration.AutoTankDefenseJobs.Clear();Plugin.SavedJobOptionConfiguration.Group.Clear();Check(Find()==null,"no opt in");
        Plugin.SavedJobOptionConfiguration.AutoTankDefenseJobs.Add(job);Plugin.SavedJobOptionConfiguration.Group.Add(job);
        Check(ActionManager.SubmissionCalls==0,"no hidden send in tank selector");
        Check(manager->UseAction(ActionType.Action,good!.Value.Move.Row,good.Value.Move.Target),"fake native acceptance");
        receipt.Accepted(good.Value.Event!.Value);Check(Find()==null&&ActionManager.SubmissionCalls==1,"same native event receipt");
        System.Runtime.InteropServices.NativeMemory.Free(manager);
        Plugin.DutyState.ContentFinderCondition=new(1);Plugin.ClientState.TerritoryType=733;Plugin.BmrAvailable=true;
    }
    Console.WriteLine("PASS fifteen exact ordinary rows through actual four-tank selector and healer hint, new generic Range100 and preserved selected paths.");
    // A stale consumed unidentified BMR raidwide must not suppress a distinct
    // independently proven ordinary raidwide. Neither this selector nor its
    // fixture sends a real action; simulate the existing acceptance boundary.
    foreach(var job in new uint[]{19,21,32,37})
    {
        var p=Party(job); Plugin.TimelinePlayback=new(); Plugin.ClientState.TerritoryType=200;
        Plugin.DutyState.ContentFinderCondition=new(1); Plugin.BmrAvailable=true;
        var boss=Plugin.ObjectTable.OfType<Enemy>().Single();boss.IsCasting=false;
        var manager=new ActionManager();
        var receipt=new XaiverTankDefenseReceipt();
        const long first=700_000;
        var fromBmr=XaiverTankDefenseWeave.Find(&manager,p,first,receipt);
        Check(fromBmr?.Event is {BossModOnly:true,CastEndsAt:701000},"ordinary BMR gets actual unbound impact "+job);
        receipt.Accepted(fromBmr!.Value.Event!.Value,fromBmr.Value.MatchedBmrRaidwide);
        Check(XaiverTankDefenseWeave.Find(&manager,p,first+100,receipt)==null,"consumed sticky BMR "+job);
        var cast=Plugin.DataManager.Rows[9942];cast.RowId=458;cast.Name="Known raidwide fixture";
        Plugin.DataManager.Rows[458]=cast;boss.CastActionId=458;boss.IsCasting=true;
        boss.CurrentCastTime=5; boss.TotalCastTime=6;boss.CastTargetObjectId=boss.GameObjectId;
        Check(XaiverTankDefenseWeave.Find(&manager,p,first+100,receipt)==null,"BMR accepted overlapping native cast must not spend twice");
        var native=XaiverTankDefenseWeave.Find(&manager,p,first+6000,receipt);
        Check(native?.Event is {BossModOnly:false,Action:458,CastEndsAt:707000} && native.Value.MatchedBmrRaidwide,
            "native distinct cast survives same stuck BMR hint, four tanks "+job);
        receipt.Accepted(native!.Value.Event!.Value,native.Value.MatchedBmrRaidwide);
        Check(XaiverTankDefenseWeave.Find(&manager,p,first+6100,receipt)==null,"new native exact receipt deduplicated");
        boss.IsCasting=false;
        Check(XaiverTankDefenseWeave.Find(&manager,p,first+6200,receipt)==null,"related BMR still pending");
        Plugin.BmrAvailable=false;
        Check(XaiverTankDefenseWeave.Find(&manager,p,first+9000,receipt)==null,"absence itself does not create cast");
        Plugin.BmrAvailable=true;
    }
    Plugin.ClientState.TerritoryType=733;
    Console.WriteLine("PASS actual four tank ordinary raidwide selectors: consumed BMR latch, independent native, overlapping cast, and same prediction dedup.");

    // Source-linked native roster reader for explicit DRK V3 session scope.
    {
        var p=Party(32);Plugin.ClientState.TerritoryType=733;Plugin.DutyState.ContentFinderCondition=new(280);
        uint[] roles=[32,21,24,28,20,22,23,25];
        for(int i=0;i<8;i++)((Player)Plugin.PartyList[i].GameObject!).ClassJob=new(roles[i]);
        var loadContext=XaiverDrkContinuousNative.ReadLoadContext();
        Check(loadContext.CanRequest&&loadContext.InDuty&&loadContext.ContentId==1234&&loadContext.Level==70,"actual native load identity and synchronized duty");
        Plugin.PlayerState.IsLoaded=false;
        Check(!XaiverDrkContinuousNative.ReadLoadContext().CanRequest,"unloaded character refuses consent");
        Plugin.PlayerState.IsLoaded=true;
        Plugin.ClientState.TerritoryType=129;Plugin.DutyState.ContentFinderCondition=new(0);
        Check(XaiverDrkContinuousNative.ReadLoadContext().CanRequest&&!XaiverDrkContinuousNative.ReadLoadContext().InDuty,"native outside duty request is inert");
        Plugin.ClientState.TerritoryType=733;Plugin.DutyState.ContentFinderCondition=new(280);
        var scope=XaiverDrkContinuousNative.Read(true)??throw new Exception("exact native DRK roster missing");
        Check(scope.Context.Actor==p.GameObjectId&&scope.Level==70&&scope.Duty==280&&scope.Valid,"exact live scope");
        (Plugin.PartyList[1],Plugin.PartyList[2])=(Plugin.PartyList[2],Plugin.PartyList[1]);
        Check(XaiverDrkContinuousNative.Read(true)==scope,"display order does not change identity");
        var ally=(Player)Plugin.PartyList[7].GameObject!;ally.GameObjectId=9000;
        Check(XaiverDrkContinuousNative.Read(true)!=scope,"actual replacement detected");
        ally.GameObjectId=106;Check(XaiverDrkContinuousNative.Read(true)==scope,"same identity restored");
        ally.IsDead=true;Check(XaiverDrkContinuousNative.Read(true)==scope,"death alone does not forge roster replacement");
        var saved=Plugin.PartyList[7];Plugin.PartyList[7]=Plugin.PartyList[6];
        Check(XaiverDrkContinuousNative.Read(true)==null,"duplicate party refused");Plugin.PartyList[7]=saved;
        p.Level=71;Check(XaiverDrkContinuousNative.Read(true)==null,"exact sync level");p.Level=70;
        Plugin.DutyState.ContentFinderCondition=new(1);Check(XaiverDrkContinuousNative.Read(true)==null,"wrong actual duty");Plugin.DutyState.ContentFinderCondition=new(280);
        Check(XaiverDrkContinuousNative.Read(false)==null,"no controls visible");
        Plugin.ViewingCutscene=true;Check(XaiverDrkContinuousNative.Read(true)==null&&XaiverDrkContinuousNative.Read(true,true)==scope,"only recognized scoped intermission observation");Plugin.ViewingCutscene=false;
        Plugin.DutyState.ContentFinderCondition=new(1);
        Check(ActionManager.SubmissionCalls==0,"scope reader never submits");
    }
    Console.WriteLine("PASS exact native DRK continuous party identity, reorder and roster/level/duty/scope rejection; no sender.");
    var ordinaryPlan=XaiverTimelinePlan.Parse(XaiverTimelinePlan.UcobRaidPreviewSource());
    foreach(var job in XaiverRoleLab.Jobs.Where(j=>j.Capability==XaiverJobCapability.ManualStart))
    {
        var p=Party(job.Row);Plugin.ClientState.TerritoryType=733;Plugin.DutyState.ContentFinderCondition=new(280);
        uint[] roles=XaiverTankDefensePolicy.Supported(job.Row)?[21,24,28,20,22,23,25]:[19,21,24,28,20,22,23];
        for(int i=1;i<8;i++)((Player)Plugin.PartyList[i].GameObject!).ClassJob=new(roles[i-1]);
        var ordinary=XaiverDrkContinuousNative.ReadOrdinary(true,false)??throw new Exception("ordinary native scope missing");
        Check(ordinary.Valid&&ordinary.Context.Job==job.Row&&ordinary.Context.Actor==p.GameObjectId&&ordinary.Character==1234,"ordinary 21 jobs actual native scope");
        var boss=Plugin.ObjectTable.OfType<Enemy>().Single();
        var proof=new XaiverUcobRotationWitness(ordinaryPlan,1000,new(21,22,boss.GameObjectId,5,true,true,2000));
        ulong Return(IBattleNpc? selected,XaiverUcobRotationWitness witness) =>
            XaiverDrkContinuousNative.VerifyOrdinaryReturn(ordinary,witness,p,selected,XaiverPveTarget.IsAttackable,2000);
        Check(Return(boss,proof)==boss.GameObjectId,"actual selected exact native Golden boss");
        Check(Return(null,proof)==0,"no selection no return");
        Check(Return(new Enemy{GameObjectId=999},proof)==0,"different target");
        Check(Return(boss,proof with{Transition=proof.Transition with{SampleAt=1400}})==0,"stale witness");
        boss.CurrentHp=0;Check(Return(boss,proof)==0,"dead boss not eligible");boss.CurrentHp=10000;
        var duplicateBoss=new Enemy{GameObjectId=999};Plugin.ObjectTable.Add(duplicateBoss);
        Check(Return(boss,proof)==0,"duplicate current Golden OID");Plugin.ObjectTable.Remove(duplicateBoss);
        Plugin.ObjectTable.Remove(boss);Plugin.ObjectTable.Add(duplicateBoss);
        Check(Return(boss,proof)==0,"stale selected wrapper not live table identity");
        Plugin.ObjectTable.Remove(duplicateBoss);Plugin.ObjectTable.Add(boss);
        (Plugin.PartyList[1],Plugin.PartyList[2])=(Plugin.PartyList[2],Plugin.PartyList[1]);
        Check(XaiverDrkContinuousNative.ReadOrdinary(true,false)==ordinary,"party order not identity change");
        Plugin.PlayerState.ContentId=5678;Check(XaiverDrkContinuousNative.ReadOrdinary(true,false)!=ordinary,"character changed");
        Plugin.PlayerState.ContentId=1234;Plugin.ViewingCutscene=true;
        Check(XaiverDrkContinuousNative.ReadOrdinary(true,false)==null&&XaiverDrkContinuousNative.ReadOrdinary(true,true)==ordinary,"recognized cutscene only");
        Plugin.ViewingCutscene=false;p.IsDead=true;Check(XaiverDrkContinuousNative.ReadOrdinary(true,false)==null,"local death");
        p.IsDead=false;
        var member=Plugin.PartyList[7];Plugin.PartyList[7]=Plugin.PartyList[6];
        Check(XaiverDrkContinuousNative.ReadOrdinary(true,false)==null,"duplicate roster");
        Plugin.PartyList[7]=member;
        p.Level=71;Check(XaiverDrkContinuousNative.ReadOrdinary(true,false)==null,"wrong sync");p.Level=70;
        Plugin.DutyState.ContentFinderCondition=new(1);Check(XaiverDrkContinuousNative.ReadOrdinary(true,false)==null,"wrong CFC");
        Plugin.DutyState.ContentFinderCondition=new(280);
        Plugin.Transitioning=true;Check(XaiverDrkContinuousNative.ReadOrdinary(true,true)==null,"actual area transition");
        Plugin.Transitioning=false;
        Check(XaiverDrkContinuousNative.ReadOrdinary(false,true)==null,"closed controls");
        Check(ActionManager.SubmissionCalls==0&&Plugin.BmrReads==0,"native reader no action/IPC");
        Plugin.DutyState.ContentFinderCondition=new(1);
    }
    Console.WriteLine("PASS: actual native ordinary UCoB identity reader for 21 jobs, roster/sync/character/transition and no sender.");
    // Verified native recast wait on the same real P5 Morn Afah ticket.
    var exampleRoot=new DirectoryInfo(AppContext.BaseDirectory);
    while(exampleRoot is not null && !Directory.Exists(Path.Combine(exampleRoot.FullName,"examples/ucob-drk")))exampleRoot=exampleRoot.Parent;
    Check(exampleRoot is not null,"exact formal V3 examples found");
    foreach(var (filename,soloOrdinal) in new[]{("observed-st-mitigation-p5-v3-full-layout.json",3),
        ("observed-st-mitigation-p5-v3-full-layout-second-solo.json",2)})
    {
        var p=Party(32);Plugin.ClientState.TerritoryType=733;Plugin.DutyState.ContentFinderCondition=new(280);
        var boss=Plugin.ObjectTable.OfType<Enemy>().Single();
        boss.CastActionId=9964;boss.CastTargetObjectId=100;boss.TotalCastTime=6;boss.CurrentCastTime=1.1f;
        var row=new GameAction{RowId=16471,Name="Dark Missionary",ClassJobLevel=66,ClassJobCategory=new(98),ActionCategory=new(4),
            Cast100ms=0,Recast100ms=900,Range=0,EffectRange=30,CastType=2,IsPlayerAction=true,CanTargetSelf=true,UnlockLink=new(1)};
        var plan=XaiverTimelinePlan.Parse(File.ReadAllText(Path.Combine(exampleRoot!.FullName,"examples/ucob-drk",filename)));
        Check(XaiverTimelinePlayback.SupportsDrkContinuous(plan)&&plan.UcobDrkStAssignments.Count==23&&
            plan.UcobDrkStAssignments.Single(a=>a.Action==3638).Ordinal==soloOrdinal&&
            !XaiverUcobDrkMitigation.IsP5Missionary(plan.UcobDrkStAssignments.Single(a=>a.Action==3638)),
            "exact shipped second/third full variant preserves sole LD and no new cooldown authority");
        var pb=new XaiverTimelinePlayback();pb.Load(plan);Plugin.TimelinePlayback=pb;
        var ctx=new XaiverTimelineContext(p.GameObjectId,32,733);
        Check(pb.Arm(ctx,false,useLiveSkills:true),"P5 CD fixture consent");
        const long baseline=1000000;long t=0;
        XaiverUcobActor Actual(uint oid,ulong id,uint cast=0,long onset=-1,ulong target=0,long len=0)=>
            new(id,oid,true,false,cast,onset,NativeCastTarget:target,NativeCastLength:len);
        void Frame(bool transition,params XaiverUcobActor[] actors)
        {pb.Observe(ctx,true,baseline+t);pb.ObserveUcobRaid(actors,transition,false);pb.Process();t+=100;}
        void Hold(XaiverUcobActor a,int frames){for(int i=0;i<frames;i++)Frame(false,a);}
        var twin=XaiverUcobRaidPreview.Twintania;var nael=XaiverUcobRaidPreview.Nael;var ba=XaiverUcobRaidPreview.Bahamut;
        Hold(Actual(twin,11),10);Hold(Actual(nael,13),25);Hold(Actual(ba,boss.GameObjectId),30);
        Frame(false,Actual(ba,boss.GameObjectId,9959,t,0,6000));
        Frame(false,Actual(twin,41),Actual(nael,43));Frame(true,Actual(twin,41),Actual(nael,43));
        long first=t;
        Hold(Actual(ba,boss.GameObjectId,9964,first,100,6000),12);
        var cue1=pb.NextLiveSkill()??throw new Exception("First Morn ticket missing");
        XaiverRaidMitigationSample Sample(long onset,ulong recipient=100)=>new(boss.GameObjectId,ba,5,9964,recipient,
            baseline+onset,baseline+onset+6000,true);
        Check(pb.CheckDrkMitigationSubmission(cue1,Sample(first),p.GameObjectId,baseline+t-100,70,false,true,0)==XaiverRaidMitigationDecision.Ready,
            "first planned Missionary ready");
        pb.FinishLiveSkill(cue1,true,"fixture accepted first");
        Hold(Actual(ba,boss.GameObjectId,9964,first,100,6000),48);
        while(t<first+55000)Frame(false,Actual(ba,boss.GameObjectId));
        long second=t;Hold(Actual(ba,boss.GameObjectId,9964,second,100,6000),12);
        var reprisal=pb.NextLiveSkill()??throw new Exception("Planned second Morn Reprisal missing");
        Check(reprisal.ActionId==7535 && reprisal.DrkMitigationTicket!.Value.Assignment.Ordinal==2 &&
            !XaiverUcobDrkMitigation.IsP5Missionary(reprisal.DrkMitigationTicket.Value.Assignment),"even ordinal Reprisal never acquires cooldown wait");
        pb.FinishLiveSkill(reprisal,false,"fixture refusal of independent Reprisal");
        Hold(Actual(ba,boss.GameObjectId,9964,second,100,6000),48);
        while(t<first+88500)Frame(false,Actual(ba,boss.GameObjectId));
        long third=t;Hold(Actual(ba,boss.GameObjectId,9964,third,100,6000),12);
        var cue=pb.NextLiveSkill()??throw new Exception("Third Morn ticket missing");
        var ticket=cue.DrkMitigationTicket!.Value;Check(ticket.Assignment.Ordinal==3,"only exact third ticket");
        var manager=(ActionManager*)System.Runtime.InteropServices.NativeMemory.AllocZeroed((nuint)sizeof(ActionManager));
        ActionManager.Cooldown=true;ActionManager.RecastTotal=90;ActionManager.RecastElapsed=88.5f;
        Check(pb.CheckDrkMitigationSubmission(cue,Sample(third),p.GameObjectId,baseline+t-100,70,false,false,0)==XaiverRaidMitigationDecision.Unavailable,
            "original early cooldown branch was terminal");
        bool Wait()=>XaiverP5MissionaryCooldownNative.MayWait(ticket,p,boss,manager,row,boss.TotalCastTime-boss.CurrentCastTime);
        Check(Wait(),"90s CD, 88.5s elapsed, verified 1.5s within same cast window");
        Check(!XaiverUcobDrkMitigation.MayWaitP5MissionaryCooldown(ticket.Assignment with{Ordinal=2},true,90,88.5f,4.9f) &&
            !XaiverUcobDrkMitigation.MayWaitP5MissionaryCooldown(ticket.Assignment with{Action=3638},true,90,88.5f,4.9f) &&
            XaiverUcobDrkMitigation.MayWaitP5MissionaryCooldown(ticket.Assignment with{Ordinal=5},true,90,88.5f,4.9f),
            "only original odd P5 Missionary rows; no second/third solo LD change");
        Check(ActionManager.SubmissionCalls==0,"wait proof never sends");
        ActionManager.Unavailable=true;Check(!Wait(),"non-CD native status blocks waiting");ActionManager.Unavailable=false;
        ActionManager.RecastElapsed=80;Check(!Wait(),"CD cannot recover before deadline");ActionManager.RecastElapsed=88.5f;
        ActionManager.RecastTotal=float.NaN;Check(!Wait(),"unknown recast");ActionManager.RecastTotal=90;
        boss.CastTargetObjectId=101;Check(!Wait(),"wrong actual cast target");boss.CastTargetObjectId=100;
        boss.BaseId=1;Check(!Wait(),"wrong boss after transition");boss.BaseId=ba;
        var ally=(Player)Plugin.PartyList[7].GameObject!;ally.Position=new(0,0,31);Check(!Wait(),"coverage no longer proven");ally.Position=new(0,0,6);
        manager->ActionQueued=true;Check(!Wait(),"occupied queue");manager->ActionQueued=false;
        Plugin.DutyState.ContentFinderCondition=new(1);Check(!Wait(),"wrong duty");Plugin.DutyState.ContentFinderCondition=new(280);
        UIState.Unlocked=false;Check(!Wait(),"quest not unlocked");UIState.Unlocked=true;
        Plugin.Allowed=false;Check(!Wait(),"skill disabled");Plugin.Allowed=true;
        boss.CurrentCastTime=5.5f;Check(!Wait(),"past safe deadline");boss.CurrentCastTime=1.1f;
        Hold(Actual(ba,boss.GameObjectId,9964,third,100,6000),15);boss.CurrentCastTime=2.6f;
        ActionManager.Cooldown=false;ActionManager.RecastElapsed=90;
        Check(XaiverP5MissionaryCooldownNative.Recheck(ticket,p,boss,manager,row),"same target and geometry remain valid after 1.5s");
        Check(pb.CheckDrkMitigationSubmission(cue,Sample(third),p.GameObjectId,baseline+t-100,70,false,true,0)==XaiverRaidMitigationDecision.Ready,
            "same ticket may now be accepted within deadline");
        Check(manager->GetActionStatus(ActionType.Action,row.RowId,p.GameObjectId)==0&&manager->UseAction(ActionType.Action,row.RowId,p.GameObjectId),
            "existing native readiness and one fake accepted action");
        pb.FinishLiveSkill(cue,true,"fixture native accepted");
        Check(pb.NextLiveSkill()==null&&ActionManager.SubmissionCalls==1,"accepted ticket not repeated");
        pb.OnDutyWipe(false);Check(pb.NextLiveSkill()==null,"wipe clears ticket, no stale retry");
        System.Runtime.InteropServices.NativeMemory.Free(manager);
        Plugin.DutyState.ContentFinderCondition=new(1);
    }
    Console.WriteLine("PASS both original/native P5 second and third solo V3 full layouts: Missionary exact recast window, 88.5s spacing, same source/recipient, 1.5s later one fake accepted native action, stale/coverage/quest/wipe refusals.");
    PullDefenseFixtures.Run();
    Console.WriteLine("PASS: actual linked tank Find + parser/observer lease + fake ActionManager native return + typed acceptance; four tank jobs, independent toggles, coverage, native caster/row/timing, rejection, receipt, BMR never read.");
}
