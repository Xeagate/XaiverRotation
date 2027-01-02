using System.Numerics;
using System.Text.Json;
using Xaiver.Dalamud;
using XaiverRotation.Engine;
using Dalamud.Game.ClientState.Objects.Types;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Game.ClientState.Objects.SubKinds;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.UI;
using FFXIVClientStructs.FFXIV.Common.Component.BGCollision;
using GameAction = Lumina.Excel.Sheets.Action;
using Lumina.Excel.Sheets;

const long Base = 100000;
const long Onset = 300;
const long Tick = Base+Onset+3000;
const ulong Boss = 100;
const ulong Self = 1;
const ulong SelfTarget=0xE0000000;
const uint P3 = XaiverUcobRaidPreview.Bahamut;
int asserts=0;
void Check(bool cond,string why) { asserts++; if(!cond) throw new Exception(why); }
string Source(bool enabled=true,int ordinal=1) => JsonSerializer.Serialize(new {
    Meta=new {JobId=0,TerritoryId=733},
    Anchors=new object[] {new {Guid="pull",Time=0,Sync=new {Type="InCombat"}}, new {Guid="end",Time=1000}},
    Entries=new [] {new {StartAnchorGuid="pull",Offset=0,EntryGroup=new {Type="action",Actions=new object[] {
        new {Type="showhint",Text="test"},
        new {Type="partyMitigationByJob",Enabled=enabled,Policy="ExistingJobMitigation",Event=new {
            Version=1,TerritoryId=733,Phase=3,BossBaseId=8168,ActionId=9942,Ordinal=ordinal,Recipient="Party",ExpectedCastMs=6000}}
    }}}}
});
GameAction Row(XaiverPartyMitigationAction a,uint job) {
    var geometry=a.Row switch {
        7549=>(1,10,0),7560=>(1,25,0),2887=>(1,-1,0),188=>(7,30,15),16538 or 16536=>(1,0,0),_=>(2,0,30)};
    return new() {
    CastType=geometry.Item1,Range=geometry.Item2,EffectRange=geometry.Item3,
    RowId=a.Row, Name=a.Name, ClassJobCategory=new(a.JobCategory),ClassJob=new(job),ActionCategory=new(4),UnlockLink=new(1),
    ClassJobLevel=(int)a.Level, Cast100ms=0,IsPlayerAction=true,IsRoleAction=a.Role,
    TargetArea=a.Target==XaiverPartyMitigationTarget.GroundAtSelf,
    CanTargetHostile=a.Target==XaiverPartyMitigationTarget.Hostile,
    CanTargetSelf=a.Target!=XaiverPartyMitigationTarget.Hostile,
    };
}
(Player actor,Enemy boss) Start(uint job,bool enabled=true,bool consent=true,int ordinal=1,bool observe=true)
{
    XaiverPartyMitigationWeave.Reset();XaiverMitigationObservation.Reset();ActionManager.Reset();
    Plugin.TimelinePlayback=new();Plugin.SavedJobOptionConfiguration=new();
    Plugin.SavedJobOptionConfiguration.AutoNonTankPartyMitigationJobs.Add(job);
    Plugin.ClientState=new();Plugin.Condition=new();Plugin.DutyState=new();Plugin.TimelineExecutor=new();
    Plugin.PartyList=new();Plugin.ObjectTable=new();Plugin.DataManager=new();Plugin.JobGauges=new();Plugin.BuddyList=new();
    Plugin.IsTraining=Plugin.IsTeachingProbe=Plugin.Transitioning=Plugin.ViewingCutscene=Plugin.Pending=Plugin.SkillBlocked=false;
    Plugin.BmrCalls=0;Plugin.BmrEta=1;XaiverManualChannel.ActiveNow=false;XaiverNativeHostileRange.InRange=true;
    UIState.Unlocked=true;BGCollisionModule.Valid=true;
    var actor=new Player {GameObjectId=Self,EntityId=1,ClassJob=new(job),StatusFlags=StatusFlags.PartyMember};
    Plugin.ObjectTable.LocalPlayer=actor;
    for(uint i=1;i<=8;i++)
    {
        var p=i==1?actor:new Player {GameObjectId=i,EntityId=i,ClassJob=new(19),StatusFlags=StatusFlags.PartyMember,Position=new Vector3(i,0,0)};
        Plugin.PartyList.Add(new Plugin.Member {EntityId=p.EntityId,GameObject=p});Plugin.ObjectTable.Add(p);
    }
    var boss=new Enemy {GameObjectId=Boss,EntityId=(uint)Boss,IsCasting=true,CastTargetObjectId=Boss,StatusFlags=StatusFlags.Hostile|StatusFlags.InCombat};
    Plugin.ObjectTable.Add(boss);
    Plugin.BuddyList.PetBuddy=new Plugin.Pet {GameObject=new Enemy {GameObjectId=333,EntityId=333,BaseId=1,OwnerId=actor.EntityId,SubKind=(byte)BattleNpcSubKind.Pet}};
    Plugin.DataManager.ActionSheet.Rows[9942]=new GameAction {RowId=9942,Range=0,EffectRange=80,Cast100ms=60,CastType=5,AttackType=new(5),ActionCategory=new(3),CanTargetSelf=true};
    foreach(var a in XaiverPartyMitigationPolicy.Actions(job)) {
        Plugin.DataManager.ActionSheet.Rows[a.Row]=Row(a,job);
        ActionManager.Morphs[a.Parent]=a.Row;
    }
    var pb=Plugin.TimelinePlayback;
    var plan=XaiverTimelinePlan.Parse(Source(enabled,ordinal));pb.Load(plan);
    var ctx=new XaiverTimelineContext(Self,job,733);
    Check(pb.Arm(ctx,false,useLiveSkills:consent),"arm");
    if(observe)
    {
        void Frame(long t,XaiverUcobActor a){pb.Observe(ctx,true,Base+t);pb.ObserveUcobRaid([a],false,false);pb.Process();}
        Frame(0,new(200,XaiverUcobRaidPreview.Twintania,true,false,0,-1));
        Frame(100,new(201,XaiverUcobRaidPreview.Nael,true,false,0,-1));
        Frame(200,new(Boss,P3,true,false,0,-1));
        for(long t=Onset;t<=Onset+3000;t+=100)Frame(t,new(Boss,P3,true,false,9942,Onset,NativeCastTarget:Boss,NativeCastLength:6000));
    }
    return (actor,boss);
}
unsafe bool Send(Player actor,long tick=Tick,bool weave=true,bool stationary=true,bool queued=false,float animation=0)
{
    var manager=new ActionManager {ActionQueued=queued,AnimationLock=animation};
    return XaiverPartyMitigationWeave.TryUse(&manager,actor,weave,tick,stationary);
}
void Isolate(uint job,uint row) {
    foreach(var a in XaiverPartyMitigationPolicy.Actions(job)) if(a.Row!=row) ActionManager.Unavailable.Add(a.Row);
}
uint[] jobs=[20,22,30,34,39,41,23,31,38,25,27,35,42,24,28,33,40];
// Every synced candidate crosses actual parser, phase observer, lease, linked
// selector, target and fake native manager acceptance. Even fallback candidates
// are tested independently, not merely listed from a metadata table.
foreach(var job in jobs)
{
    var actions=XaiverPartyMitigationPolicy.Actions(job).Where(a=>a.Level<=70).ToArray();
    if(actions.Length==0)
    {
        var (p,b)=Start(job);Check(!Send(p) && ActionManager.Sends.Count==0 && Plugin.BmrCalls==0,"WHM hint only");continue;
    }
    foreach(var a in actions)
    {
        var (p,b)=Start(job);Isolate(job,a.Row);
        Check(Plugin.TimelinePlayback.GigaflareLease(Self,job,Tick) is not null,$"{job}/{a.Row} lease");
        Check(Send(p),$"{job}/{a.Row} accepted");
        Check(ActionManager.Sends.Single()==(a.Row,a.Target==XaiverPartyMitigationTarget.Hostile?Boss:SelfTarget,
            a.Target==XaiverPartyMitigationTarget.GroundAtSelf),$"{job}/{a.Row} exact actual target/location");
        Check(Plugin.BmrCalls==0,$"{job}/{a.Row} no BMR consultation");
        Check(Plugin.TimelinePlayback.GigaflareLease(Self,job,Tick) is null,$"{job}/{a.Row} consumed lease");
        Check(!Send(p,Tick+100)&&ActionManager.Sends.Count==1,$"{job}/{a.Row} single acceptance");
        if(a.Row==3613) Check(XaiverPartyMitigationWeave.MayReleaseOwnCollective(p,Tick),"accepted Collective only");
        var (low,_)=Start(job);Isolate(job,a.Row);low.Level=a.Level-1;
        Check(!Send(low)&&ActionManager.Sends.Count==0,$"{job}/{a.Row} below level");
        var (exact,_b)=Start(job);Isolate(job,a.Row);exact.Level=a.Level;
        Check(Send(exact),$"{job}/{a.Row} at level");
        var (badrow,_c)=Start(job);Isolate(job,a.Row);
        var d=Plugin.DataManager.ActionSheet.Rows[a.Row];d.ClassJobCategory=new(a.JobCategory+1);
        Plugin.DataManager.ActionSheet.Rows[a.Row]=d;
        Check(!Send(badrow)&&ActionManager.Sends.Count==0,$"{job}/{a.Row} wrong action category");
        var (badgeom,_d)=Start(job);Isolate(job,a.Row);
        d=Plugin.DataManager.ActionSheet.Rows[a.Row];d.EffectRange++;
        Plugin.DataManager.ActionSheet.Rows[a.Row]=d;
        Check(!Send(badgeom)&&ActionManager.Sends.Count==0,$"{job}/{a.Row} wrong native geometry");
    }
}
void Deny(string label,uint job,System.Action<Player,Enemy> change,bool weave=true,bool stationary=true,long tick=Tick,bool queued=false,float animation=0,uint row=0)
{
    var (p,b)=Start(job);
    if(row!=0)Isolate(job,row);
    change(p,b);
    Check(!Send(p,tick,weave,stationary,queued,animation)&&ActionManager.Sends.Count==0&&Plugin.BmrCalls==0,label);
}
Deny("scope territory",20,(p,b)=>Plugin.ClientState.TerritoryType=777);
Deny("level beyond sync",20,(p,b)=>p.Level=71);
Deny("switch disabled",20,(p,b)=>Plugin.SavedJobOptionConfiguration.AutoNonTankPartyMitigationJobs.Clear());
Deny("training",20,(p,b)=>Plugin.IsTraining=true);
Deny("teaching",20,(p,b)=>Plugin.IsTeachingProbe=true);
Deny("channel",20,(p,b)=>XaiverManualChannel.ActiveNow=true);
Deny("executor active",20,(p,b)=>Plugin.TimelineExecutor.Active=true);
Deny("manual weave denied",20,(p,b)=>{},weave:false);
Deny("manager queue",20,(p,b)=>{},queued:true);
Deny("animation lock",20,(p,b)=>{},animation:.1f);
Deny("pending action",20,(p,b)=>Plugin.Pending=true);
Deny("unconscious",20,(p,b)=>Plugin.Condition.Unconscious=true);
Deny("dead actor",20,(p,b)=>p.IsDead=true);
Deny("pvp",20,(p,b)=>Plugin.ClientState.IsPvP=true);
Deny("caster gone",20,(p,b)=>Plugin.ObjectTable.Remove(b));
Deny("caster changed",20,(p,b)=>b.GameObjectId=999);
Deny("duplicate caster OID",20,(p,b)=>Plugin.ObjectTable.Add(new Enemy {GameObjectId=999,BaseId=P3}));
Deny("wrong OID",20,(p,b)=>b.BaseId=100);
Deny("target unexpected",20,(p,b)=>b.CastTargetObjectId=Self);
Deny("wrong AID",20,(p,b)=>b.CastActionId=9941);
Deny("wrong cast type",20,(p,b)=>b.CastActionType=0);
Deny("cancelled cast",20,(p,b)=>b.IsCasting=false);
Deny("wrong targetability",20,(p,b)=>b.IsTargetable=false);
Deny("wrong native onset",20,(p,b)=>b.CurrentCastTime=3.3f);
Deny("wrong native length",20,(p,b)=>b.TotalCastTime=6.3f);
Deny("interruptible",20,(p,b)=>b.IsCastInterruptible=true);
Deny("stale lease",20,(p,b)=>{},tick:Tick+251);
Deny("bad cast row shape",20,(p,b)=> {var r=Plugin.DataManager.ActionSheet.Rows[9942];r.Range=25;Plugin.DataManager.ActionSheet.Rows[9942]=r;});
Deny("bad cast row radius",20,(p,b)=> {var r=Plugin.DataManager.ActionSheet.Rows[9942];r.EffectRange=79;Plugin.DataManager.ActionSheet.Rows[9942]=r;});
Deny("bad cast row cast type",20,(p,b)=> {var r=Plugin.DataManager.ActionSheet.Rows[9942];r.CastType=2;Plugin.DataManager.ActionSheet.Rows[9942]=r;});
Deny("bad cast row damage type",20,(p,b)=> {var r=Plugin.DataManager.ActionSheet.Rows[9942];r.AttackType=new(4);Plugin.DataManager.ActionSheet.Rows[9942]=r;});
Deny("bad cast row action category",20,(p,b)=> {var r=Plugin.DataManager.ActionSheet.Rows[9942];r.ActionCategory=new(4);Plugin.DataManager.ActionSheet.Rows[9942]=r;});
Deny("bad cast row sheet duration",20,(p,b)=> {var r=Plugin.DataManager.ActionSheet.Rows[9942];r.Cast100ms=59;Plugin.DataManager.ActionSheet.Rows[9942]=r;});
Deny("missing cast row",20,(p,b)=>Plugin.DataManager.ActionSheet.Rows.Remove(9942));
Deny("missing party",20,(p,b)=>Plugin.PartyList.RemoveAt(7));
Deny("alliance",20,(p,b)=>Plugin.PartyList.IsAlliance=true);
Deny("duplicate party",20,(p,b)=>Plugin.PartyList[7]=Plugin.PartyList[6]);
Deny("bad member id",20,(p,b)=>Plugin.PartyList[7]!.EntityId=99);
Deny("no recipient",20,(p,b)=>Plugin.PartyList[7]!.GameObject=null);
Deny("party member dead",20,(p,b)=>((Player)Plugin.PartyList[7]!.GameObject!).IsDead=true);
Deny("party member out of impact",20,(p,b)=>((Player)Plugin.PartyList[7]!.GameObject!).Position=new(100,0,0));
Deny("party mitigation coverage radius",23,(p,b)=>((Player)Plugin.PartyList[7]!.GameObject!).Position=new(31,0,0));
Deny("already equivalent",23,(p,b)=>((Player)Plugin.PartyList[7]!.GameObject!).StatusList.Add(new(1951,7)));
Deny("hostile existing debuff",20,(p,b)=>b.StatusList.Add(new(1195,7)));
Deny("hostile native range",20,(p,b)=>XaiverNativeHostileRange.InRange=false);
Deny("skill unavailable",20,(p,b)=>Plugin.SkillBlocked=true);
Deny("native recast",20,(p,b)=>ActionManager.Cooldown.Add(7549));
Deny("native status",20,(p,b)=>ActionManager.Unavailable.Add(7549));
Deny("unlock quest denied",20,(p,b)=>UIState.Unlocked=false);
Deny("native morph mismatch",20,(p,b)=>ActionManager.Morphs[7549]=1);
Deny("sch ground stationary",28,(p,b)=>{},stationary:false,row:188);
Deny("sch ground no floor",28,(p,b)=>BGCollisionModule.Valid=false,row:188);
Deny("sch ground no resource",28,(p,b)=>Plugin.JobGauges.Sch.Aetherflow=0,row:188);
Deny("sch no pet",28,(p,b)=>Plugin.BuddyList.PetBuddy=null,row:16538);
Deny("sch wrong pet owner",28,(p,b)=>((Enemy)Plugin.BuddyList.PetBuddy!.GameObject!).OwnerId=999,row:16538);
Deny("sch pet radius",28,(p,b)=>((Enemy)Plugin.BuddyList.PetBuddy!.GameObject!).Position=new(30,0,0),row:16538);
Deny("sage no resource",40,(p,b)=>Plugin.JobGauges.Sge.Addersgall=0);
Deny("sage Eukrasia",40,(p,b)=>Plugin.JobGauges.Sge.Eukrasia=true);
Deny("caster cancelled between selection and dispatch",20,(p,b)=>ActionManager.OnStatus=()=>b.IsCasting=false);
Deny("party coverage changed between selection and dispatch",23,(p,b)=>ActionManager.OnStatus=()=>((Player)Plugin.PartyList[7]!.GameObject!).Position=new(31,0,0));
Deny("equivalent party coverage applied after selection",23,(p,b)=>ActionManager.OnStatus=()=>((Player)Plugin.PartyList[7]!.GameObject!).StatusList.Add(new(1951,7)));
Deny("ground lost between selection and dispatch",28,(p,b)=>ActionManager.OnStatus=()=>BGCollisionModule.Valid=false,row:188);
Deny("pet identity changed between selection and dispatch",28,(p,b)=>{ActionManager.StatusHookRow=16538;ActionManager.OnStatus=()=>((Enemy)Plugin.BuddyList.PetBuddy!.GameObject!).GameObjectId=999;},row:16538);
Deny("sage resource lost between selection and dispatch",40,(p,b)=>ActionManager.OnStatus=()=>Plugin.JobGauges.Sge.Addersgall=0);
foreach(var mode in new[]{"disabled","no consent","wrong ordinal","no observation"})
{
    var (p,b)=Start(20,enabled:mode!="disabled",consent:mode!="no consent",ordinal:mode=="wrong ordinal"?2:1,observe:mode!="no observation");
    Check(!Send(p)&&ActionManager.Sends.Count==0&&Plugin.BmrCalls==0,mode);
}
{
    // A rejected native action leaves the event for the same typed owner;
    // it cannot fall back to BMR or spend another mitigation in that frame.
    var (p,b)=Start(31);ActionManager.Accept=false;
    Check(!Send(p)&&ActionManager.Sends.Single().Row==16889&&Plugin.BmrCalls==0,"native rejection");
    Check(Plugin.TimelinePlayback.GigaflareLease(Self,31,Tick) is not null,"rejection not consumed");
    ActionManager.Accept=true;b.CurrentCastTime+=.1f;
    Check(Send(p,Tick+100)&&ActionManager.Sends.Count==2&&ActionManager.Sends[1].Row==16889,"same owner retry only");
    Check(!Send(p,Tick+200)&&ActionManager.Sends.Count==2,"accepted once");
}
{
    // Unload after acceptance cannot make the same live 9942 available to a
    // BMR-only/legacy HP route. Another proven native cast is independent.
    var (p,b)=Start(31);
    Check(Send(p),"typed event accepted before unload");
    Plugin.TimelinePlayback.Unload();b.CurrentCastTime+=.1f;
    Check(!Send(p,Tick+100)&&ActionManager.Sends.Count==1&&Plugin.BmrCalls==0,
        "unload while exact accepted native event is active, no unidentified BMR");
    Check(XaiverPartyMitigationWeave.HasActiveAcceptedGigaflare(p,Tick+100),"legacy MCH suppression after unload");
    var independent = new Enemy {GameObjectId=3333,BaseId=1,CastActionId=458,
        CastTargetObjectId=3333,StatusFlags=StatusFlags.Hostile|StatusFlags.InCombat,IsCasting=true,CurrentCastTime=3,TotalCastTime=6};
    Plugin.ObjectTable.Add(independent);
    Plugin.DataManager.ActionSheet.Rows[458]=new GameAction {RowId=458,Range=0,EffectRange=80};
    ActionManager.Cooldown.Add(16889);b.CurrentCastTime+=.1f;
    Check(Send(p,Tick+200)&&ActionManager.Sends[1].Target==3333&&Plugin.BmrCalls==0,"unrelated native AID not suppressed after unload");
    Plugin.ObjectTable.Remove(independent); b.IsCasting=false; ActionManager.Cooldown.Clear();
    Check(!XaiverPartyMitigationWeave.HasActiveAcceptedGigaflare(p,Tick+6000),"event ended, no indefinite lock");
    Check(Send(p,Tick+6000)&&Plugin.BmrCalls==1,"later ordinary BMR event eligible");
}
{
    var receipt=new XaiverPartyMitigationReceipt();var e=new XaiverPartyMitigationEvent(Boss,9942,10000,false);
    receipt.Accepted(new(0,0,10000,true),true);
    Check(receipt.AllowsNative(e)&&!receipt.Allows(e),"BMR ETA never impersonates scoped native receipt");
    receipt.Accepted(e,false);
    Check(!receipt.AllowsNative(e)&&receipt.AllowsNative(e with{Impact=16000}),"native same event denied; next event independent");
}
Console.WriteLine($"PASS linked native party mitigation selector through actual PTL parser/observer/lease and stub submission: 17 jobs, {asserts} assertions.");


// UWU reuses exactly the linked original selector, not a separate fake.
foreach(var job in jobs)
foreach(int round in new[]{1,2})
{
    var actions=XaiverPartyMitigationPolicy.Actions(job).Where(a=>a.Level<=70).ToArray();
    foreach(uint testRow in actions.Select(a=>a.Row).DefaultIfEmpty(0u))
    {
        var (p,b)=Start(job,observe:false);
        Plugin.ClientState.TerritoryType=777;
        var (pb,_,tick,lease)=XaiverUwuTypedReplay.Build(Self,job,Boss,round);
        Plugin.TimelinePlayback=pb;
        b.BaseId=XaiverUwuRaidPreview.Ultima;b.CastActionId=11143;b.TotalCastTime=4;
        b.CurrentCastTime=1.2f;b.CastTargetObjectId=Boss;
        Plugin.DataManager.ActionSheet.Rows[11143]=new GameAction {RowId=11143,Range=0,EffectRange=40,Cast100ms=40,
            CastType=5,AttackType=new(5),ActionCategory=new(3),CanTargetSelf=true};
        if(testRow==0){Check(!lease.HasValue&&!Send(p,tick)&&ActionManager.Sends.Count==0,"UWU WHM hint only");continue;}
        Isolate(job,testRow);
        var action=actions.Single(a=>a.Row==testRow);
        Check(lease.HasValue,"UWU selector lease");
        b.IsTargetable=false;Check(!Send(p,tick),"UWU actual cast not targetable");b.IsTargetable=true;
        b.CastTargetObjectId=99;Check(!Send(p,tick),"UWU wrong actual target");b.CastTargetObjectId=Boss;
        b.CastActionId=9942;Check(!Send(p,tick),"UWU cannot use UCoB AID");b.CastActionId=11143;
        var row=Plugin.DataManager.ActionSheet.Rows[11143];row.EffectRange=80;Plugin.DataManager.ActionSheet.Rows[11143]=row;
        Check(!Send(p,tick),"UWU exact 40y bound not 80y");row.EffectRange=40;Plugin.DataManager.ActionSheet.Rows[11143]=row;
        p.Level=(byte)(action.Level-1);Check(!Send(p,tick),"UWU below unlock");p.Level=(byte)action.Level;
        Check(Send(p,tick),"UWU native acceptance "+job+"/"+testRow+" round "+round);
        Check(ActionManager.Sends.Single().Item1==testRow,"UWU exact action");
        Check(pb.PartyRaidwideLease(Self,job,tick)==null&&!Send(p,tick+100)&&ActionManager.Sends.Count==1&&Plugin.BmrCalls==0,
            "UWU same event dedup no BMR");
    }
}
Console.WriteLine("PASS: UWU two rounds, 17 non-tank jobs, each Lv70 candidate, exact native caster, shape and accepted receipt.");

foreach(var job in jobs)
foreach(var action in XaiverPartyMitigationPolicy.Actions(job).Where(a=>a.Level<=90))
{
    var (p,b)=Start(job,observe:false);Plugin.ClientState.TerritoryType=1122;
    var (pb,_,tick,lease)=XaiverTopTypedReplay.Build(Self,job,Boss);
    Plugin.TimelinePlayback=pb;
    b.BaseId=XaiverTopRaidPreview.OmegaP3;b.CastActionId=31573;b.TotalCastTime=5;b.CurrentCastTime=1.6f;b.CastTargetObjectId=Boss;
    Plugin.DataManager.ActionSheet.Rows[31573]=new GameAction{RowId=31573,Range=0,EffectRange=100,Cast100ms=50,CastType=2,AttackType=new(5),ActionCategory=new(4),CanTargetSelf=true};
    Isolate(job,action.Row);Check(lease.HasValue,"TOP lease");
    if(action.Row==34686){p.Level=90;Check(!Send(p,tick),"TOP Grassa no own Coat");p.StatusList.Add(new(3686,10,p.EntityId));}
    p.Level=91;Check(!Send(p,tick),"TOP over sync");p.Level=(byte)(action.Level-1);Check(!Send(p,tick),"TOP unlock lower bound");p.Level=90;
    var row=Plugin.DataManager.ActionSheet.Rows[31573];row.CastType=5;Plugin.DataManager.ActionSheet.Rows[31573]=row;Check(!Send(p,tick),"TOP old shape rejected");row.CastType=2;row.ActionCategory=new(3);Plugin.DataManager.ActionSheet.Rows[31573]=row;Check(!Send(p,tick),"TOP old category rejected");row.ActionCategory=new(4);Plugin.DataManager.ActionSheet.Rows[31573]=row;
    b.IsTargetable=false;Check(!Send(p,tick),"TOP unselectable");b.IsTargetable=true;
    b.CastTargetObjectId=99;Check(!Send(p,tick),"TOP wrong target");b.CastTargetObjectId=Boss;
    Check(Send(p,tick),"TOP real candidate "+job+"/"+action.Row);
    Check(ActionManager.Sends.Single().Item1==action.Row&&pb.PartyRaidwideLease(Self,job,tick)==null&&!Send(p,tick+100)&&Plugin.BmrCalls==0,"TOP exact native accepted once");
}
Console.WriteLine("PASS TOP Lv90 all 17 non-tank selectors, every legal candidate, exact cast shape/category, target, unlock, one native acceptance.");

foreach(var job in jobs)
foreach(var action in XaiverPartyMitigationPolicy.Actions(job).Where(a=>a.Level<=100))
{
    var (p,b)=Start(job,observe:false);Plugin.ClientState.TerritoryType=1238;
    var (pb,_,tick,lease)=XaiverFruTypedReplay.Build(Self,job,Boss);
    Plugin.TimelinePlayback=pb;
    b.BaseId=XaiverFruRaidPreview.Fatebreaker;b.CastActionId=40170;b.TotalCastTime=5;b.CurrentCastTime=1.6f;b.CastTargetObjectId=Boss;
    Plugin.DataManager.ActionSheet.Rows[40170]=new GameAction{RowId=40170,Range=0,EffectRange=40,Cast100ms=50,CastType=2,AttackType=new(5),ActionCategory=new(3),CanTargetSelf=true};
    Isolate(job,action.Row);Check(lease.HasValue,"FRU P1 lease");
    if(action.Row==34686){p.Level=100;Check(!Send(p,tick),"FRU P1 Grassa no own Coat");p.StatusList.Add(new(3686,10,p.EntityId));}
    if(action.Row==37031){p.Level=100;Check(!Send(p,tick),"FRU Sun Sign no Suntouched");p.StatusList.Add(new(3895,10,999));Check(!Send(p,tick),"FRU foreign Suntouched");p.StatusList.Clear();p.StatusList.Add(new(3895,10,p.EntityId));ActionManager.Morphs[action.Parent]=action.Parent;Check(!Send(p,tick),"FRU Sun Sign wrong morph");ActionManager.Morphs[action.Parent]=action.Row;}
    p.Level=101;Check(!Send(p,tick),"FRU P1 over sync");p.Level=(byte)(action.Level-1);Check(!Send(p,tick),"FRU P1 unlock lower bound");p.Level=100;
    var row=Plugin.DataManager.ActionSheet.Rows[40170];row.CastType=5;Plugin.DataManager.ActionSheet.Rows[40170]=row;Check(!Send(p,tick),"FRU P1 old shape rejected");row.CastType=2;row.ActionCategory=new(4);Plugin.DataManager.ActionSheet.Rows[40170]=row;Check(!Send(p,tick),"FRU P1 old category rejected");row.ActionCategory=new(3);Plugin.DataManager.ActionSheet.Rows[40170]=row;
    row.AttackType=new(1);Plugin.DataManager.ActionSheet.Rows[40170]=row;Check(!Send(p,tick),"FRU wrong damage type");row.AttackType=new(5);Plugin.DataManager.ActionSheet.Rows[40170]=row;
    b.IsTargetable=false;Check(!Send(p,tick),"FRU P1 unselectable");b.IsTargetable=true;
    b.CastTargetObjectId=99;Check(!Send(p,tick),"FRU P1 wrong target");b.CastTargetObjectId=Boss;
    if(action.Target==XaiverPartyMitigationTarget.Hostile){b.StatusList.Add(new(action.EquivalentStatuses[0],8,99));Check(!Send(p,tick),"FRU hostile covered");b.StatusList.Clear();}
    else {p.StatusList.Add(new(action.EquivalentStatuses[0],8,99));Check(!Send(p,tick),"FRU party covered");p.StatusList.RemoveAt(p.StatusList.Count-1);}
    Check(Send(p,tick),"FRU P1 real candidate "+job+"/"+action.Row);
    Check(ActionManager.Sends.Single().Item1==action.Row&&pb.PartyRaidwideLease(Self,job,tick)==null&&!Send(p,tick+100)&&Plugin.BmrCalls==0,"FRU P1 exact native accepted once");
}
Console.WriteLine("PASS FRU P1 Lv100 all 17 non-tank selectors, every legal candidate, exact cast shape/category, target, unlock, one native acceptance.");
// Exercise actual linked framework Update, not just synthetic observer events.
// Arm before combat, sample two full-HP idle noncombat native snapshots, then
// actual combat edge and the first distinct NPC Action cast.
(XaiverTimelinePlayback pb,long tick) TeaNative(Player p,Enemy b,bool prep=true,bool valid=true,bool stale=false,string invalid="")
{
    var pb=new XaiverTimelinePlayback();pb.Load(XaiverTeaTypedReplay.BuiltIn());Plugin.TimelinePlayback=pb;Plugin.ClientState.TerritoryType=887;
    b.BaseId=XaiverTeaRaidPreview.LivingLiquid;b.IsCasting=false;b.CastActionId=0;b.StatusFlags=StatusFlags.Hostile;
    b.CurrentHp=b.MaxHp=1000;b.TotalCastTime=4;b.CurrentCastTime=0;
    Plugin.Condition.Combat=false;
    XaiverTimelineObservation.Update(pb,Base-300,false);
    Check(pb.Arm(new(Self,p.ClassJob.RowId,887),false,useLiveSkills:true),"TEA actual framework prep arm");
    if(prep)
    {
        long at=stale?Base-1000:Base-200;
        XaiverTimelineObservation.Update(pb,at,false);
        if(!valid)b.CurrentHp=900;
        if(invalid=="foreign")b.StatusFlags=StatusFlags.None;
        if(invalid=="alreadycombat")b.StatusFlags=StatusFlags.Hostile|StatusFlags.InCombat;
        XaiverTimelineObservation.Update(pb,at+100,false);
    }
    Plugin.Condition.Combat=true;b.StatusFlags=StatusFlags.Hostile|StatusFlags.InCombat;b.CurrentHp=990;
    XaiverTimelineObservation.Update(pb,Base,false);
    for(int i=1;i<=10;i++)
    {
        if(i==3&&invalid=="gap"){Plugin.ObjectTable.Remove(b);XaiverTimelineObservation.Update(pb,Base+i*100,false);Plugin.ObjectTable.Add(b);}
        else if(i==3&&invalid=="transition"){Plugin.Transitioning=true;XaiverTimelineObservation.Update(pb,Base+i*100,false);Plugin.Transitioning=false;}
        else XaiverTimelineObservation.Update(pb,Base+i*100,false);
    }
    b.IsCasting=true;b.CastActionId=18470;b.CastTargetObjectId=Boss;
    b.CastActionType=(byte)ActionType.Action;b.TotalCastTime=4;
    for(int i=0;i<=12;i++)
    {b.CurrentCastTime=i/10f;XaiverTimelineObservation.Update(pb,Base+1100+i*100,false);}
    return(pb,Base+2300);
}
foreach(var job in jobs)
foreach(var action in XaiverPartyMitigationPolicy.Actions(job).Where(a=>a.Level<=80))
{
    var (p,b)=Start(job,observe:false);p.Level=80;
    var (pb,tick)=TeaNative(p,b);
    Plugin.DataManager.ActionSheet.Rows[18470]=new GameAction{RowId=18470,Range=0,EffectRange=80,Cast100ms=40,CastType=5,AttackType=new(5),ActionCategory=new(3),CanTargetSelf=true};
    Isolate(job,action.Row);Check(pb.PartyRaidwideLease(Self,job,tick).HasValue,"TEA genuine linked framework pre-pull/edge lease");
    p.Level=81;Check(!Send(p,tick),"TEA sync level80");p.Level=action.Level-1;Check(!Send(p,tick),"TEA native unlock lower bound");p.Level=80;
    var row=Plugin.DataManager.ActionSheet.Rows[18470];row.CastType=2;Plugin.DataManager.ActionSheet.Rows[18470]=row;Check(!Send(p,tick),"TEA exact cast geometry");
    row.CastType=5;row.AttackType=new(1);Plugin.DataManager.ActionSheet.Rows[18470]=row;Check(!Send(p,tick),"TEA exact magic type");row.AttackType=new(5);Plugin.DataManager.ActionSheet.Rows[18470]=row;
    b.IsTargetable=false;Check(!Send(p,tick),"TEA unselectable");b.IsTargetable=true;b.CastTargetObjectId=99;Check(!Send(p,tick),"TEA wrong native target");b.CastTargetObjectId=Boss;
    if(action.Target==XaiverPartyMitigationTarget.Hostile){b.StatusList.Add(new(action.EquivalentStatuses[0],8,99));Check(!Send(p,tick),"TEA hostile covered");b.StatusList.Clear();}
    else {p.StatusList.Add(new(action.EquivalentStatuses[0],8,99));Check(!Send(p,tick),"TEA party covered");p.StatusList.RemoveAt(p.StatusList.Count-1);}
    Check(Send(p,tick),"TEA actual framework first raidwide candidate "+job+"/"+action.Row);
    Check(ActionManager.Sends.Single().Item1==action.Row&&pb.PartyRaidwideLease(Self,job,tick)==null&&!Send(p,tick+100)&&Plugin.BmrCalls==0,"TEA exact native accepted once");
}
foreach(var (prep,valid,stale) in new[]{(false,true,false),(true,false,false),(true,true,true)})
{
    var (p,b)=Start(24,observe:false);p.Level=80;
    var (pb,tick)=TeaNative(p,b,prep,valid,stale);
    Check(!pb.PartyRaidwideLease(Self,24,tick).HasValue&&!Send(p,tick)&&Plugin.BmrCalls==0,"TEA actual linked failed pre-pull witness");
}
foreach(var invalid in new[]{"foreign","alreadycombat","gap","transition"})
{
    var (p,b)=Start(24,observe:false);p.Level=80;
    var (pb,tick)=TeaNative(p,b,invalid:invalid);
    Check(!pb.PartyRaidwideLease(Self,24,tick).HasValue&&!Send(p,tick)&&Plugin.BmrCalls==0,"TEA actual linked rejected "+invalid);
}
Console.WriteLine("PASS TEA Lv80 actual linked framework Update through existing parser/observer/lease, 17 non-tank all legal candidates; bad pre-pull/no edge refused.");
(XaiverTimelinePlayback pb,long tick) DsrNative(Player p,Enemy b,bool prep=true,bool valid=true,bool stale=false,string invalid="")
{
    var pb=new XaiverTimelinePlayback();pb.Load(XaiverDsrTypedReplay.BuiltIn());Plugin.TimelinePlayback=pb;Plugin.ClientState.TerritoryType=968;
    b.BaseId=XaiverDsrRaidPreview.Adelphel;b.IsCasting=false;b.CastActionId=0;b.StatusFlags=StatusFlags.Hostile;
    b.CurrentHp=b.MaxHp=1000;b.TotalCastTime=4;b.CurrentCastTime=0;
    var g=new Enemy{GameObjectId=Boss+1,EntityId=(uint)Boss+1,BaseId=XaiverDsrRaidPreview.Grinnaux,IsCasting=false,CastActionId=0,StatusFlags=StatusFlags.Hostile,CurrentHp=1000,MaxHp=1000};
    Plugin.ObjectTable.Add(g);
    Plugin.Condition.Combat=false;
    XaiverTimelineObservation.Update(pb,Base-300,false);
    Check(pb.Arm(new(Self,p.ClassJob.RowId,968),false,useLiveSkills:true),"DSR actual framework prep arm");
    if(prep)
    {
        long at=stale?Base-1000:Base-200;
        XaiverTimelineObservation.Update(pb,at,false);
        if(!valid)b.CurrentHp=900;
        if(invalid=="foreign")b.StatusFlags=StatusFlags.None;
        if(invalid=="othermissing")Plugin.ObjectTable.Remove(g);
        if(invalid=="otherprecombat")g.StatusFlags=StatusFlags.Hostile|StatusFlags.InCombat;
        if(invalid=="alreadycombat")b.StatusFlags=StatusFlags.Hostile|StatusFlags.InCombat;
        XaiverTimelineObservation.Update(pb,at+100,false);
    }
    Plugin.Condition.Combat=true;b.StatusFlags=StatusFlags.Hostile|StatusFlags.InCombat;b.CurrentHp=990;g.StatusFlags=StatusFlags.Hostile|StatusFlags.InCombat;if(invalid=="othernocom")g.StatusFlags=StatusFlags.Hostile;
    XaiverTimelineObservation.Update(pb,Base,false);
    for(int i=1;i<=10;i++)
    {
        if(i==3&&invalid=="gap"){Plugin.ObjectTable.Remove(b);XaiverTimelineObservation.Update(pb,Base+i*100,false);Plugin.ObjectTable.Add(b);}
        else if(i==3&&invalid=="othercast"){g.IsCasting=true;g.CastActionId=25308;XaiverTimelineObservation.Update(pb,Base+i*100,false);g.IsCasting=false;g.CastActionId=0;}
        else if(i==3&&invalid=="transition"){Plugin.Transitioning=true;XaiverTimelineObservation.Update(pb,Base+i*100,false);Plugin.Transitioning=false;}
        else XaiverTimelineObservation.Update(pb,Base+i*100,false);
    }
    b.IsCasting=true;b.CastActionId=25300;b.CastTargetObjectId=Boss;
    b.CastActionType=(byte)ActionType.Action;b.TotalCastTime=4;
    for(int i=0;i<=12;i++)
    {b.CurrentCastTime=i/10f;XaiverTimelineObservation.Update(pb,Base+1100+i*100,false);}
    return(pb,Base+2300);
}
foreach(var job in jobs)
foreach(var action in XaiverPartyMitigationPolicy.Actions(job).Where(a=>a.Level<=90))
{
    var (p,b)=Start(job,observe:false);p.Level=90;
    var (pb,tick)=DsrNative(p,b);
    Plugin.DataManager.ActionSheet.Rows[25300]=new GameAction{RowId=25300,Range=0,EffectRange=80,Cast100ms=40,CastType=2,AttackType=new(5),ActionCategory=new(3),CanTargetSelf=true};
    Isolate(job,action.Row);Check(pb.PartyRaidwideLease(Self,job,tick).HasValue,"DSR genuine linked framework pre-pull/edge lease");
    if(action.Row==34686){Check(!Send(p,tick),"DSR Grassa no own Coat");p.StatusList.Add(new(3686,10,p.EntityId));}
    var g=Plugin.ObjectTable.OfType<Enemy>().Single(e=>e.BaseId==XaiverDsrRaidPreview.Grinnaux);
    g.IsTargetable=false;Check(!Send(p,tick),"DSR companion unselectable at submit");g.IsTargetable=true;
    g.GameObjectId++;Check(!Send(p,tick),"DSR changed companion at submit");g.GameObjectId--;
    g.IsCasting=true;Check(!Send(p,tick),"DSR companion cast at submit");g.IsCasting=false;
    p.Level=91;Check(!Send(p,tick),"DSR sync level90");p.Level=action.Level-1;Check(!Send(p,tick),"DSR native unlock lower bound");p.Level=90;
    var row=Plugin.DataManager.ActionSheet.Rows[25300];row.CastType=5;Plugin.DataManager.ActionSheet.Rows[25300]=row;Check(!Send(p,tick),"DSR exact cast geometry");
    row.CastType=2;row.AttackType=new(1);Plugin.DataManager.ActionSheet.Rows[25300]=row;Check(!Send(p,tick),"DSR exact magic type");row.AttackType=new(5);Plugin.DataManager.ActionSheet.Rows[25300]=row;
    b.IsTargetable=false;Check(!Send(p,tick),"DSR unselectable");b.IsTargetable=true;b.CastTargetObjectId=99;Check(!Send(p,tick),"DSR wrong native target");b.CastTargetObjectId=Boss;
    if(action.Target==XaiverPartyMitigationTarget.Hostile){b.StatusList.Add(new(action.EquivalentStatuses[0],8,99));Check(!Send(p,tick),"DSR hostile covered");b.StatusList.Clear();}
    else {p.StatusList.Add(new(action.EquivalentStatuses[0],8,99));Check(!Send(p,tick),"DSR party covered");p.StatusList.RemoveAt(p.StatusList.Count-1);}
    Check(Send(p,tick),"DSR actual framework first raidwide candidate "+job+"/"+action.Row);
    Check(ActionManager.Sends.Single().Item1==action.Row&&pb.PartyRaidwideLease(Self,job,tick)==null&&!Send(p,tick+100)&&Plugin.BmrCalls==0,"DSR exact native accepted once");
}
foreach(var (prep,valid,stale) in new[]{(false,true,false),(true,false,false),(true,true,true)})
{
    var (p,b)=Start(24,observe:false);p.Level=90;
    var (pb,tick)=DsrNative(p,b,prep,valid,stale);
    Check(!pb.PartyRaidwideLease(Self,24,tick).HasValue&&!Send(p,tick)&&Plugin.BmrCalls==0,"DSR actual linked failed pre-pull witness");
}
foreach(var invalid in new[]{"foreign","alreadycombat","gap","transition","othermissing","otherprecombat","othernocom","othercast"})
{
    var (p,b)=Start(24,observe:false);p.Level=90;
    var (pb,tick)=DsrNative(p,b,invalid:invalid);
    Check(!pb.PartyRaidwideLease(Self,24,tick).HasValue&&!Send(p,tick)&&Plugin.BmrCalls==0,"DSR actual linked rejected "+invalid);
}
Console.WriteLine("PASS DSR Lv90 actual linked framework Update through existing parser/observer/lease, 17 non-tank all legal candidates; bad pre-pull/no edge refused.");


{
    var (p,b)=Start(20,observe:false);
    Plugin.TimelinePlayback=new();Plugin.BmrEta=null;
    b.CastActionId=458;b.CastTargetObjectId=Boss;
    var known=Plugin.DataManager.ActionSheet.Rows[9942];known.RowId=458;known.Name="Known raidwide fixture";Plugin.DataManager.ActionSheet.Rows[458]=known;
    var t=100000L;XaiverMitigationObservation.Observe(t,false);
    var observed=XaiverMitigationObservation.Journal.Snapshot().Single();
    Check(observed.Native.BossBaseId==b.BaseId&&observed.Native.BossNameId==b.NameId&&observed.Native.BossName=="Test enemy"&&
        observed.Native.ActionName=="Known raidwide fixture"&&observed.Native.Target==Boss&&observed.Native.TargetKind==XaiverMitigationJournal.TargetEvidence.Caster,"Actual native journal metadata");
    Check(!Send(p,t,weave:false),"actual no-weave gate");
    Check(XaiverMitigationObservation.Journal.Snapshot().Single() is {State:XaiverMitigationJournal.Decision.Deferred,Reason:XaiverMitigationJournal.Diagnostic.NoWeave},"exact real no-weave gate reason");
    ActionManager.Cooldown.Add(7549);
    Check(!Send(p,t),"actual cooldown");
    Check(XaiverMitigationObservation.Journal.Snapshot().Single() is {State:XaiverMitigationJournal.Decision.Skipped,Reason:XaiverMitigationJournal.Diagnostic.CooldownOrNativeStatus},"exact cooldown reason");
    ActionManager.Cooldown.Clear();Check(Send(p,t),"native accepted after legal");
    var accepted=XaiverMitigationObservation.Journal.Snapshot().Single();
    Check(accepted.State==XaiverMitigationJournal.Decision.Accepted&&accepted.Skill==7549&&accepted.Native.SkillName=="Feint"&&accepted.Native.ActionName=="Known raidwide fixture","native accepted retains metadata");
    XaiverMitigationObservation.Observe(t+250,false);Check(XaiverMitigationObservation.Journal.Snapshot().Single().State==XaiverMitigationJournal.Decision.Accepted,"accepted cannot regress");
}
{
    var (p,b)=Start(20,observe:false);Plugin.TimelinePlayback=new();Plugin.BmrEta=null;
    b.CastActionId=999999;b.CastTargetObjectId=9;
    XaiverMitigationObservation.Observe(200000,false);
    var missing=XaiverMitigationObservation.Journal.Snapshot().Single();
    Check(missing.Reason==XaiverMitigationJournal.Diagnostic.MissingAction&&missing.Native.ActionName==null&&missing.Native.Target==9&&missing.Native.TargetKind==XaiverMitigationJournal.TargetEvidence.Other,"valid native missing Action listed, target no player name");
    b.CastTargetObjectId=0;XaiverMitigationObservation.Observe(200250,false);Check(XaiverMitigationObservation.Journal.Snapshot().Length==1,"poll dedup");
    b.CastActionId=999998;Plugin.DataManager.ActionSheet.Rows[999998]=new GameAction{RowId=999998,Name="Unclassified enemy"};
    XaiverMitigationObservation.Observe(200500,false);
    Check(XaiverMitigationObservation.Journal.Snapshot().Any(x=>x.Reason==XaiverMitigationJournal.Diagnostic.Unclassified&&x.Native.ActionName=="Unclassified enemy"&&x.Native.TargetKind==XaiverMitigationJournal.TargetEvidence.Unknown),"unknown actual row no fabricated target");
    b.CastActionId=999997;b.CastActionType=0;XaiverMitigationObservation.Observe(200750,false);
    Check(XaiverMitigationObservation.Journal.Snapshot().Length==2,"invalid native action type cannot create evidence");
    Plugin.ClientState.TerritoryType=777;XaiverMitigationObservation.Observe(201000,false);
    Check(XaiverMitigationObservation.Journal.Snapshot().Length==0,"scope reset");
}
{
    var (p,b)=Start(23,observe:false);Plugin.TimelinePlayback=new();b.IsCasting=false;Plugin.BmrEta=2;
    XaiverMitigationObservation.Observe(300000,false);
    Check(Send(p,300000),"BMR existing accepted path");
    var r=XaiverMitigationObservation.Journal.Snapshot().Single();
    Check(r.Aid==0&&r.Source==0&&r.Native.BossBaseId==0&&r.Native.TargetKind==XaiverMitigationJournal.TargetEvidence.Unknown&&r.Native.SkillName=="Troubadour","BMR unknown actor/target retained, actual skill name");
}
{
    var (p,b)=Start(28,observe:false);Plugin.TimelinePlayback=new();Plugin.BmrEta=null;Plugin.JobGauges.Sch.Aetherflow=0;Isolate(28,188);
    b.CastActionId=458;b.CastTargetObjectId=Boss;var known=Plugin.DataManager.ActionSheet.Rows[9942];known.RowId=458;Plugin.DataManager.ActionSheet.Rows[458]=known;
    XaiverMitigationObservation.Observe(400000,false);Check(!Send(p,400000),"SCH low resource");
    Check(XaiverMitigationObservation.Journal.Snapshot().Single().Detail.Contains("資源不足"),"actual resource gate named");
}
Console.WriteLine("PASS actual linked general-duty observer + selector: missing native row, invalid cast, actor/target and action names, cooldown/resource/weave, accepted terminal, native vs BMR separation.");
{
    var (p,b)=Start(20,observe:false);Plugin.TimelinePlayback=new();Plugin.BmrEta=null;
    b.CastActionId=458;b.CastTargetObjectId=Boss;var known=Plugin.DataManager.ActionSheet.Rows[9942];known.RowId=458;Plugin.DataManager.ActionSheet.Rows[458]=known;
    XaiverMitigationObservation.Observe(500000,false);XaiverManualChannel.ActiveNow=true;
    Check(!Send(p,500000),"manual channel");
    Check(XaiverMitigationObservation.Journal.Snapshot().Single().Reason==XaiverMitigationJournal.Diagnostic.ManualChannel,"actual manual channel reason");
    XaiverManualChannel.ActiveNow=false;
}
{
    var (p,b)=Start(20,observe:false);Plugin.BmrEta=null;
    b.CastActionId=458;b.CastTargetObjectId=Boss;var known=Plugin.DataManager.ActionSheet.Rows[9942];known.RowId=458;Plugin.DataManager.ActionSheet.Rows[458]=known;
    XaiverMitigationObservation.Observe(600000,false);
    Check(!Send(p,600000),"timeline owns ordinary defense");
    Check(XaiverMitigationObservation.Journal.Snapshot().Single().Reason==XaiverMitigationJournal.Diagnostic.Timeline,"exact timeline ownership reason");
}
{
    var (p,b)=Start(20,observe:false);Plugin.TimelinePlayback=new();Plugin.BmrEta=null;
    b.CastActionId=584;b.CastTargetObjectId=99;Plugin.DataManager.ActionSheet.Rows[584]=new GameAction{RowId=584,Name="Tank buster fixture"};
    XaiverMitigationObservation.Observe(700000,false);
    var r=XaiverMitigationObservation.Journal.Snapshot().Single();
    Check(r.Reason==XaiverMitigationJournal.Diagnostic.OtherTarget&&r.Native.Target==99&&r.Native.TargetKind==XaiverMitigationJournal.TargetEvidence.Other,"other target explicitly not local");
    Check(!Send(p,700000,weave:false),"other target no false trigger");
    Check(XaiverMitigationObservation.Journal.Snapshot().Single().Reason==XaiverMitigationJournal.Diagnostic.OtherTarget,"gate cannot relabel other target");
}
{
    var (p,b)=Start(20);XaiverMitigationObservation.Observe(Tick,false);
    ActionManager.OnStatus=()=>b.IsCasting=false;
    Check(!Send(p,Tick),"final actor revalidation rejected");
    var r=XaiverMitigationObservation.Journal.Snapshot().Single();
    Check(r.Reason==XaiverMitigationJournal.Diagnostic.ChangedAfterSelection&&r.State==XaiverMitigationJournal.Decision.Skipped&&ActionManager.Sends.Count==0,"same actual cast unclassified passive then selected and final revalidation, no duplicates");
}
Console.WriteLine("PASS actual timeline/no-weave/manual channel gate, other-target refusal and final native recheck rejection with a single diagnostic record.");

// Link and execute the native read-only healer safety signal with no BMR.
{
    var (actor,boss) = Start(28, observe:false);
    Plugin.BmrEta=null;
    var initial=XaiverNativeHealerDamageHint.Observe(actor);
    Check(XaiverNativeHealerDamageHint.DamageSoon(null,null,actor) && initial.Raidwide==3 && initial.Tankbuster is null,"verified raidwide, provider absent");
    Check(XaiverNativeHealerDamageHint.Observe(actor)==initial && ActionManager.Sends.Count==0,
        "same-frame repeat remains pure; no action receipt or send");
    // Retention (medicine/dissolve gates) is distinct from mitigation activation.
    // Cover the complete final positive read-bar interval, not the old 600ms floor.
    boss.CurrentCastTime=boss.TotalCastTime-.25f;
    Check(XaiverNativeHealerDamageHint.DamageSoon(null,null,actor) &&
        XaiverNativeHealerDamageHint.Observe(actor).Raidwide==.25f &&
        !XaiverTankDefensePolicy.CastImminent(boss.CurrentCastTime,boss.TotalCastTime,5) &&
        ActionManager.Sends.Count==0,"late raidwide retains healing resources, no late mitigation authorization");
    boss.CurrentCastTime=boss.TotalCastTime;
    Check(!XaiverNativeHealerDamageHint.DamageSoon(null,null,actor),"exact impact removes retention");
    boss.CurrentCastTime=float.NaN;
    Check(!XaiverNativeHealerDamageHint.DamageSoon(null,null,actor),"invalid timing does not retain");
    boss.CurrentCastTime=boss.TotalCastTime-3;
    boss.CastActionId=999999;Check(!XaiverNativeHealerDamageHint.Observe(actor).DamageSoon,"unknown cast");
    Check(XaiverNativeHealerDamageHint.DamageSoon(3,null,actor) && XaiverNativeHealerDamageHint.TankbusterSoon(2,actor),
        "optional external evidence retained independently");
    Check(!XaiverNativeHealerDamageHint.DamageSoon(null,null,actor),"external disconnect clears stale evidence");
    boss.CastActionId=9942;boss.BaseId=1;Check(!XaiverNativeHealerDamageHint.Observe(actor).DamageSoon,"wrong boss");
    boss.BaseId=P3;Plugin.ClientState.TerritoryType=999;Check(!XaiverNativeHealerDamageHint.Observe(actor).DamageSoon,"wrong territory");
    Plugin.ClientState.TerritoryType=733;Plugin.ObjectTable.Add(boss);
    Check(!XaiverNativeHealerDamageHint.Observe(actor).DamageSoon,"ambiguous actor ID");
    Plugin.ObjectTable.RemoveAt(Plugin.ObjectTable.Count-1);
    boss.BaseId=XaiverUcobRaidPreview.Twintania;boss.CastActionId=9897;boss.CastTargetObjectId=2;
    boss.TotalCastTime=4;boss.CurrentCastTime=1;
    Plugin.DataManager.ActionSheet.Rows[9897]=new GameAction{RowId=9897,Cast100ms=40};
    Check(XaiverNativeHealerDamageHint.Observe(actor).Tankbuster==3,"verified UCoB tank recipient");
    boss.CurrentCastTime=3.75f;
    Check(XaiverNativeHealerDamageHint.TankbusterSoon(null,actor) &&
        !XaiverTankDefensePolicy.CastImminent(boss.CurrentCastTime,boss.TotalCastTime,5) &&
        ActionManager.Sends.Count==0,"final 250ms retains Fey Union, no late mitigation");
    boss.CurrentCastTime=4;
    Check(!XaiverNativeHealerDamageHint.TankbusterSoon(null,actor),"completed buster clears retained hint");
    boss.CurrentCastTime=3.75f;
    boss.CastTargetObjectId=1;Check(!XaiverNativeHealerDamageHint.Observe(actor).DamageSoon,"not tank recipient");
    boss.CastTargetObjectId=2;boss.IsCastInterruptible=true;
    Check(!XaiverNativeHealerDamageHint.Observe(actor).DamageSoon,"interruptible excluded");
    boss.IsCastInterruptible=false;boss.IsCasting=false;
    Check(!XaiverNativeHealerDamageHint.Observe(actor).DamageSoon,"completed cast removed");
    Console.WriteLine("PASS: native healer safety timing without provider, exact cast provenance, repeated reads and rejection gates.");
}

// Stigma Dreamscape (986) exact public source/Action rows; healer safety only.
foreach (var healer in new uint[]{24,28,33,40})
{
    var (actor,boss)=Start(healer,observe:false);
    Plugin.BmrEta=null;
    Plugin.ClientState.TerritoryType=986;
    Plugin.PartyList.RemoveRange(4,4);
    ((Player)Plugin.PartyList[2]!.GameObject!).ClassJob=new(20);
    ((Player)Plugin.PartyList[3]!.GameObject!).ClassJob=new(25);
    boss.BaseId=0x3416;boss.HitboxRadius=2;boss.CastActionId=25524;boss.TotalCastTime=5;boss.CurrentCastTime=2;
    var fire=new GameAction{RowId=25524,Cast100ms=50,CastType=2,Range=0,EffectRange=40,CanTargetSelf=true,
        AttackType=new(5),ActionCategory=new(4)};
    var wheel=new GameAction{RowId=25525,Cast100ms=50,CastType=1,Range=6,EffectRange=0,CanTargetHostile=true,AttackType=new(3),ActionCategory=new(4)};
    Plugin.DataManager.ActionSheet.Rows[25524]=fire;
    Plugin.DataManager.ActionSheet.Rows[25525]=wheel;
    var hint=XaiverNativeHealerDamageHint.Observe(actor);
    Check(hint.Raidwide==3 && hint.Tankbuster is null &&
      XaiverNativeHealerDamageHint.DamageSoon(null,null,actor),"Stigma Atomic Flame with absent BMR");
    Check(XaiverNativeHealerDamageHint.DamageSoon(2,null,actor) &&
      XaiverNativeHealerDamageHint.Observe(actor)==hint && ActionManager.Sends.Count==0,"Stigma BMR overlap remains read-only");
    var duplicate=new Enemy{GameObjectId=101,EntityId=101,BaseId=0x3416};
    Plugin.ObjectTable.Add(duplicate);
    Check(!XaiverNativeHealerDamageHint.DamageSoon(null,null,actor),"Stigma two living Arch Lambdas ambiguous");
    duplicate.IsDead=true;
    Check(XaiverNativeHealerDamageHint.Observe(actor)==hint,"dead duplicate actor not candidate");
    Plugin.ObjectTable.Remove(duplicate);
    var wrongRow=fire;wrongRow.RowId=25525;Plugin.DataManager.ActionSheet.Rows[25524]=wrongRow;
    Check(!XaiverNativeHealerDamageHint.DamageSoon(null,null,actor),"Stigma native raidwide RowId mismatch");
    Plugin.DataManager.ActionSheet.Rows[25524]=fire;
    boss.CastActionId=999999;Check(!XaiverNativeHealerDamageHint.DamageSoon(null,null,actor),"Stigma unknown cast");
    boss.CastActionId=25524;boss.BaseId=0x3417;Check(!XaiverNativeHealerDamageHint.DamageSoon(null,null,actor),"Stigma wrong boss");
    boss.BaseId=0x3416;Plugin.ClientState.TerritoryType=985;Check(!XaiverNativeHealerDamageHint.DamageSoon(null,null,actor),"Stigma wrong territory");
    Plugin.ClientState.TerritoryType=986;boss.CastActionType=0;Check(!XaiverNativeHealerDamageHint.DamageSoon(null,null,actor),"non action cast");
    boss.CastActionType=(byte)ActionType.Action;boss.CastTargetObjectId=2;
    Check(!XaiverNativeHealerDamageHint.DamageSoon(null,null,actor),"raidwide wrong target");
    boss.CastTargetObjectId=Boss;var incorrect=fire;incorrect.EffectRange=39;Plugin.DataManager.ActionSheet.Rows[25524]=incorrect;
    Check(!XaiverNativeHealerDamageHint.DamageSoon(null,null,actor),"raidwide wrong native shape");
    Plugin.DataManager.ActionSheet.Rows[25524]=fire;
    var member=Plugin.PartyList[3];Plugin.PartyList[3]=Plugin.PartyList[2];
    Check(!XaiverNativeHealerDamageHint.DamageSoon(null,null,actor),"duplicated party member");
    Plugin.PartyList[3]=member;
    boss.CastActionId=25525;boss.CastTargetObjectId=2;
    Check(XaiverNativeHealerDamageHint.TankbusterSoon(null,actor),"Stigma Wheel actual tank target");
    var tank=(Player)Plugin.PartyList[1]!.GameObject!;
    tank.Position=new Vector3(8,0,0);
    Check(XaiverNativeHealerDamageHint.TankbusterSoon(null,actor),"Stigma Wheel within six yalms plus two-yalm hitbox");
    tank.Position=new Vector3(8.01f,0,0);
    Check(!XaiverNativeHealerDamageHint.TankbusterSoon(null,actor),"Stigma Wheel range uncertain outside hitbox");
    tank.Position=new Vector3(2,0,0);
    boss.HitboxRadius=float.NaN;
    Check(!XaiverNativeHealerDamageHint.TankbusterSoon(null,actor),"Stigma Wheel invalid hitbox");
    boss.HitboxRadius=2;
    wrongRow=wheel;wrongRow.RowId=25524;Plugin.DataManager.ActionSheet.Rows[25525]=wrongRow;
    Check(!XaiverNativeHealerDamageHint.TankbusterSoon(null,actor),"Stigma native tankbuster RowId mismatch");
    Plugin.DataManager.ActionSheet.Rows[25525]=wheel;
    boss.CastTargetObjectId=3;Check(!XaiverNativeHealerDamageHint.TankbusterSoon(null,actor),"Stigma non-tank target");
    boss.CastTargetObjectId=2;boss.IsCasting=false;Check(!XaiverNativeHealerDamageHint.DamageSoon(null,null,actor),"Stigma completed cast");
}
Console.WriteLine("PASS: four healers, Stigma verified native safety cues, provider overlap and rejection gates.");

// The source-spec diagnostic uses the existing bounded journal and never
// grants an action. An accepted result remains terminal despite a later probe.
{
    var (actor,boss)=Start(32,observe:false);
    Plugin.ClientState.TerritoryType=986;
    Plugin.SavedJobOptionConfiguration!.AutoTankDefenseJobs.Add(32);
    boss.BaseId=0x3416;boss.CastActionId=25525;boss.CastTargetObjectId=actor.GameObjectId;
    boss.TotalCastTime=5;boss.CurrentCastTime=2;
    const long tick=987000;
    XaiverMitigationObservation.Reset();
    var scope=new XaiverMitigationJournal.Scope(986,32,actor.GameObjectId);
    XaiverMitigationObservation.Journal.Begin(scope);
    XaiverMitigationObservation.TargetlessSpecRejected(actor,boss,tick,XaiverMitigationJournal.Diagnostic.NativeShape);
    var row=XaiverMitigationObservation.Journal.Snapshot().Single();
    Check(row.State==XaiverMitigationJournal.Decision.Deferred&&row.Reason==XaiverMitigationJournal.Diagnostic.NativeShape,"native source rejection diagnostic");
    XaiverMitigationObservation.TargetlessSpecRejected(actor,boss,tick+100,XaiverMitigationJournal.Diagnostic.Coverage);
    Check(XaiverMitigationObservation.Journal.Snapshot().Single().Reason==XaiverMitigationJournal.Diagnostic.NativeShape,"bounded probe throttle");
    XaiverMitigationObservation.Journal.Record(scope,"本人死刑",boss.GameObjectId,25525,tick+3000,tick+110,
        XaiverMitigationJournal.Decision.Accepted,"native accepted");
    XaiverMitigationObservation.TargetlessSpecRejected(actor,boss,tick+300,XaiverMitigationJournal.Diagnostic.PartyUnknown);
    Check(XaiverMitigationObservation.Journal.Snapshot().Single().State==XaiverMitigationJournal.Decision.Accepted,"accepted ledger terminal");
    boss.CastActionId=55555;XaiverMitigationObservation.TargetlessSpecRejected(actor,boss,tick+600,XaiverMitigationJournal.Diagnostic.NativeSource);
    Check(XaiverMitigationObservation.Journal.Snapshot().Length==1&&ActionManager.Sends.Count==0,"unknown source does not invent diagnostics or send");
}
Console.WriteLine("PASS: bounded native spec rejection journal, no sender and accepted terminal.");

// Source-pinned exact registry additions, no runtime lookup of transient UI lists.
foreach(var (zone,cfc,oid,aid,raid,range,radius,damage,category) in new (uint,uint,uint,uint,bool,int,int,uint,uint)[]{
    (970,789,0x33E8,25141,false,6,0,1,3),(970,789,0x33E8,25144,true,100,40,5,3),
    (974,787,0x3323,25182,false,3,0,3,3),(974,787,0x3323,25181,true,100,50,3,3),
    (978,786,0x346E,25700,false,100,0,5,2),(978,786,0x346E,25701,true,0,40,5,2),
    (973,792,0x34C7,25950,true,0,40,5,3),
    (970,789,0x33E9,25154,false,6,0,1,3),(970,789,0x33E9,25153,true,100,100,3,3),
    (970,789,0x33EB,25171,false,6,0,3,3),(970,789,0x33EB,25170,true,100,40,5,3),
    (974,787,0x3425,25743,false,6,0,1,3),(974,787,0x3425,25741,true,0,40,5,2),
    (978,786,0x346B,25685,true,0,60,5,2),(973,792,0x34C4,25916,true,0,40,5,3)})
foreach(var job in new uint[]{24,28,33,40})
{
    var (p,b)=Start(job,observe:false);Plugin.TimelinePlayback=new();Plugin.BmrEta=null;
    p.Level=zone==970?86u:zone==974?88u:90u;Plugin.ClientState.TerritoryType=zone;Plugin.DutyState.ContentFinderCondition=new(cfc);
    Plugin.PartyList.RemoveRange(4,4);((Player)Plugin.PartyList[2]!.GameObject!).ClassJob=new(20);
    ((Player)Plugin.PartyList[3]!.GameObject!).ClassJob=new(25);
    b.BaseId=oid;b.CastActionId=aid;b.CastTargetObjectId=raid?Boss:2;b.TotalCastTime=aid==25741?6:5;b.CurrentCastTime=b.TotalCastTime-3;b.HitboxRadius=2;
    var row=new GameAction{RowId=aid,CastType=raid?2:1,Range=range,EffectRange=radius,Cast100ms=aid==25741?60:50,
        CanTargetSelf=raid,CanTargetHostile=!raid,AttackType=new(damage),ActionCategory=new(category)};
    Plugin.DataManager.ActionSheet.Rows[aid]=row;
    var hint=XaiverNativeHealerDamageHint.Observe(p);
    Check((raid?hint.Raidwide:hint.Tankbuster)==3,"fifteen through four actual healer hint adapters");
    Check(XaiverNativeHealerDamageHint.DamageSoon(2,2,p)&&ActionManager.Sends.Count==0,"BMR overlap is read-only");
    Plugin.DutyState.ContentFinderCondition=new(1);Check(!XaiverNativeHealerDamageHint.Observe(p).DamageSoon,"wrong CFC");Plugin.DutyState.ContentFinderCondition=new(cfc);
    var wrong=row;wrong.AttackType=new(damage==5?3u:5u);Plugin.DataManager.ActionSheet.Rows[aid]=wrong;
    Check(!XaiverNativeHealerDamageHint.Observe(p).DamageSoon,"wrong damage metadata");Plugin.DataManager.ActionSheet.Rows[aid]=row;
    b.CastTargetObjectId=3;Check(!XaiverNativeHealerDamageHint.Observe(p).DamageSoon,"wrong target");
    b.CastTargetObjectId=raid?Boss:2;
    var dup=Plugin.PartyList[3];Plugin.PartyList[3]=Plugin.PartyList[2];
    Check(!XaiverNativeHealerDamageHint.Observe(p).DamageSoon,"duplicate party");Plugin.PartyList[3]=dup;
    if(raid)
    {
        var ally=(Player)dup!.GameObject!;var pos=ally.Position;ally.Position=new Vector3(radius+.01f,0,0);
        Check(!XaiverNativeHealerDamageHint.Observe(p).DamageSoon,"actual raid circle incomplete");ally.Position=pos;
    }
    else
    {
        var tank=(Player)Plugin.PartyList[1]!.GameObject!;var pos=tank.Position;tank.Position=new Vector3(range+2.01f,0,0);
        Check(!XaiverNativeHealerDamageHint.Observe(p).DamageSoon,"buster actual recipient out of range");tank.Position=pos;
    }
    // Delayable Pity has no new registry path.
    Check(XaiverNativeDamageEventSpec.Find(973,25949)==null&&XaiverNativeDamageEventSpec.Find(973,25920)==null&&
        XaiverNativeDamageEventSpec.Find(978,25686)==null,"all delayable rows remain excluded");
}
foreach(var (zone,cfc,oid,aid,radius,damage) in new (uint,uint,uint,uint,int,uint)[]{(970,789,0x33E8,25144,40,5),(974,787,0x3323,25181,50,3),(970,789,0x33E9,25153,100,3),(970,789,0x33EB,25170,40,5)})
{
    (Player,Enemy,GameAction) Setup()
    {
        var (p,b)=Start(20,observe:false);Plugin.TimelinePlayback=new();Plugin.BmrEta=null;p.Level=zone==970?86u:88u;
        Plugin.ClientState.TerritoryType=zone;Plugin.DutyState.ContentFinderCondition=new(cfc);Plugin.PartyList.RemoveRange(4,4);
        ((Player)Plugin.PartyList[1]!.GameObject!).ClassJob=new(19);
        ((Player)Plugin.PartyList[2]!.GameObject!).ClassJob=new(24);
        ((Player)Plugin.PartyList[3]!.GameObject!).ClassJob=new(25);
        b.BaseId=oid;b.CastActionId=aid;b.CastTargetObjectId=Boss;b.TotalCastTime=5;b.CurrentCastTime=2;
        var row=new GameAction{RowId=aid,Cast100ms=50,CastType=2,Range=100,EffectRange=radius,
            CanTargetSelf=true,AttackType=new(damage),ActionCategory=new(3)};
        Plugin.DataManager.ActionSheet.Rows[aid]=row;
        return(p,b,row);
    }
    var (p,b,row)=Setup();
    Check(!Send(p,500000,weave:false),"range100 obeys weave");
    Plugin.TimelineExecutor.Active=true;Check(!Send(p,500000),"range100 obeys timeline");Plugin.TimelineExecutor.Active=false;
    Plugin.SavedJobOptionConfiguration.AutoNonTankPartyMitigationJobs.Clear();Check(!Send(p,500000),"range100 obeys toggle");
    Plugin.SavedJobOptionConfiguration.AutoNonTankPartyMitigationJobs.Add(20);
    var wrong=row;wrong.Range=0;Plugin.DataManager.ActionSheet.Rows[aid]=wrong;Check(!Send(p,500000),"new range100 cannot pass via metadata mutation");
    Plugin.DataManager.ActionSheet.Rows[aid]=row;b.CastActionType=0;Check(!Send(p,500000),"range100 nonAction");b.CastActionType=1;
    Plugin.ClientState.TerritoryType=999;Check(!Send(p,500000),"range100 wrong scope");Plugin.ClientState.TerritoryType=zone;
    b.BaseId=1;Check(!Send(p,500000),"range100 wrong boss");b.BaseId=oid;
    var ally=(Player)Plugin.PartyList[3]!.GameObject!;var pos=ally.Position;ally.Position=new(radius+.01f,0,0);Check(!Send(p,500000),"range100 party coverage");ally.Position=pos;
    var otherOid=zone==974?0x3425u:oid==0x33E8?0x33E9u:0x33E8u;
    var otherAid=zone==974?25741u:oid==0x33E8?25153u:25144u;
    var other=new Enemy{GameObjectId=889,EntityId=889,BaseId=otherOid,CastActionId=otherAid,CastTargetObjectId=889,
        IsCasting=true,StatusFlags=StatusFlags.Hostile|StatusFlags.InCombat,TotalCastTime=zone==974?6:5,
        CurrentCastTime=zone==974?3:2};
    Plugin.DataManager.ActionSheet.Rows[otherAid]=new GameAction{RowId=otherAid,Cast100ms=zone==974?60:50,
        CastType=2,Range=zone==974?0:100,EffectRange=otherAid==25153?100:40,
        AttackType=new(otherAid==25153?3u:5u),ActionCategory=new(zone==974?2u:3u),CanTargetSelf=true};
    Plugin.ObjectTable.Add(other);
    Check(!XaiverNativeDamageEvidence.RaidwideCandidate(p,b,row),"range100 exact route refuses concurrent registered cast");
    // A Range0 alternative may still be accepted by its pre-existing generic route.
    if(zone!=974)Check(!Send(p,500000),"two range100 exact routes both fail closed");
    other.IsCasting=false;
    Check(Send(p,500000),"range100 accepted through actual non-tank selector after other cast ends");
    Check(!Send(p,501100)&&ActionManager.Sends.Count==1,"range100 native receipt");
    (p,b,row)=Setup();Plugin.BmrEta=3;
    Check(Send(p,510000)&&!Send(p,511100)&&ActionManager.Sends.Count==1,"range100 same BMR native receipt");
    (p,b,row)=Setup();
    ActionManager.StatusHookRow=7549;ActionManager.OnStatus=()=>b.BaseId=1;
    Check(!Send(p,520000)&&ActionManager.Sends.Count==0,"range100 final native identity recheck after status");
}
Console.WriteLine("PASS fifteen exact native four-healer safety rows; four Range100 native non-tank sends, negative and final recheck fixtures.");

// Every eligible non-tank job gets the same native event metadata at its real
// duty sync level. Existing range0 routing must remain legal; only the four
// known Range100 rows use the new exact common gate.
foreach(var (zone,cfc,oid,aid,range,radius,damage,category,total) in new (uint,uint,uint,uint,int,int,uint,uint,int)[]{
    (970,789,0x33E8,25144,100,40,5,3,5),(970,789,0x33E9,25153,100,100,3,3,5),
    (970,789,0x33EB,25170,100,40,5,3,5),(974,787,0x3323,25181,100,50,3,3,5),
    (974,787,0x3425,25741,0,40,5,2,6),(978,786,0x346E,25701,0,40,5,2,5),
    (978,786,0x346B,25685,0,60,5,2,5),(973,792,0x34C4,25916,0,40,5,3,5),
    (973,792,0x34C7,25950,0,40,5,3,5)})
foreach(var job in jobs)
{
    var (p,b)=Start(job,observe:false);
    Plugin.TimelinePlayback=new();Plugin.BmrEta=null;p.Level=zone==970?86u:zone==974?88u:90u;
    Plugin.ClientState.TerritoryType=zone;Plugin.DutyState.ContentFinderCondition=new(cfc);
    Plugin.PartyList.RemoveRange(4,4);
    ((Player)Plugin.PartyList[1]!.GameObject!).ClassJob=new(19);
    ((Player)Plugin.PartyList[2]!.GameObject!).ClassJob=new(job is 24 or 28 or 33 or 40?20u:24u);
    ((Player)Plugin.PartyList[3]!.GameObject!).ClassJob=new(25);
    b.BaseId=oid;b.CastActionId=aid;b.CastTargetObjectId=Boss;b.TotalCastTime=total;b.CurrentCastTime=total-3;
    Plugin.DataManager.ActionSheet.Rows[aid]=new GameAction{RowId=aid,Range=range,EffectRange=radius,Cast100ms=total*10,
        CastType=2,AttackType=new(damage),ActionCategory=new(category),CanTargetSelf=true};
    Check(Send(p,600000),$"ordinary native raidwide {aid}, job {job}, real level {p.Level}");
    Check(!Send(p,601100)&&ActionManager.Sends.Count==1,"native receipt on each non-tank job");
}
Console.WriteLine("PASS nine native ordinary raidwide rows, all 17 non-tank jobs at duty sync: 153 native selector/acceptance and duplicate gates.");
foreach(var (job,rows) in new (uint Job,uint[] Rows)[]{(31,[16889,2887]),(35,[7560,25857])})
foreach(var selected in rows)
{
    (Player p,Enemy b) SetupSplit()
    {
        var (p,b)=Start(job,observe:false);
        Plugin.TimelinePlayback=new();Plugin.BmrEta=null;p.Level=86;
        Plugin.ClientState.TerritoryType=970;Plugin.DutyState.ContentFinderCondition=new(789);
        Plugin.PartyList.RemoveRange(4,4);
        ((Player)Plugin.PartyList[1]!.GameObject!).ClassJob=new(19);
        ((Player)Plugin.PartyList[2]!.GameObject!).ClassJob=new(24);
        ((Player)Plugin.PartyList[3]!.GameObject!).ClassJob=new(25);
        b.BaseId=0x33E8;b.CastActionId=25144;b.CastTargetObjectId=Boss;b.TotalCastTime=5;b.CurrentCastTime=2;
        Plugin.DataManager.ActionSheet.Rows[25144]=new GameAction{RowId=25144,Range=100,EffectRange=40,Cast100ms=50,
            CastType=2,AttackType=new(5),ActionCategory=new(3),CanTargetSelf=true};
        var cfg=Plugin.SavedJobOptionConfiguration;
        XaiverPartyMitigationPolicy.SetAction(job,rows.Single(id=>id!=selected),false,cfg.AutoNonTankPartyMitigationJobs,cfg.SplitPartyMitigationActions);
        return(p,b);
    }
    var (actor,boss)=SetupSplit();
    Check(Send(actor,600000)&&ActionManager.Sends.Single().Item1==selected,$"{job}/{selected} independent selection exact native send");
    (actor,boss)=SetupSplit();Plugin.SkillBlocked=true;
    Check(!Send(actor,600000)&&ActionManager.Sends.Count==0,"existing native skill gate still vetoes selected mitigation");
    (actor,boss)=SetupSplit();actor.Level=XaiverPartyMitigationPolicy.Actions(job).Single(a=>a.Row==selected).Level-1;
    Check(!Send(actor,600000)&&ActionManager.Sends.Count==0,"sync/learned gate still forbids selected mitigation");
    (actor,boss)=SetupSplit();var cfg=Plugin.SavedJobOptionConfiguration;
    XaiverPartyMitigationPolicy.SetAction(job,selected,false,cfg.AutoNonTankPartyMitigationJobs,cfg.SplitPartyMitigationActions);
    Check(!Send(actor,600000)&&ActionManager.Sends.Count==0,"both off no automatic mitigation");
    (actor,boss)=SetupSplit();cfg=Plugin.SavedJobOptionConfiguration;
    ActionManager.StatusHookRow=selected;
    ActionManager.OnStatus=()=>XaiverPartyMitigationPolicy.SetAction(job,selected,false,cfg.AutoNonTankPartyMitigationJobs,cfg.SplitPartyMitigationActions);
    Check(!Send(actor,600000)&&ActionManager.Sends.Count==0,"final preference toggled off during native status check prevents submission");
    (actor,boss)=SetupSplit();ActionManager.Accept=false;
    Check(!Send(actor,600000)&&ActionManager.Sends.Count==1&&ActionManager.Sends[0].Row==selected,"native rejection retains exact selected row with no second send");
    (actor,boss)=SetupSplit();boss.IsCasting=false;Plugin.BmrEta=1;
    var isHostile=XaiverPartyMitigationPolicy.Actions(job).Single(a=>a.Row==selected).Target==XaiverPartyMitigationTarget.Hostile;
    Check(Send(actor,600000)==!isHostile&&ActionManager.Sends.Count==(isHostile?0:1),"BMR-only cannot use hostile split mitigation");
}
Console.WriteLine("PASS MCH/RDM independent split mitigation routes, native/level/global/BMR gates and both-disabled.");


// Concurrent exact native casts are ambiguous without erasing a separately
// provided old BMR forecast, which may use a normal non-hostile party action.
{
    var (p,b)=Start(23,observe:false);p.Level=86;Plugin.TimelinePlayback=new();Plugin.BmrEta=null;
    Plugin.ClientState.TerritoryType=970;Plugin.DutyState.ContentFinderCondition=new(789);Plugin.PartyList.RemoveRange(4,4);
    ((Player)Plugin.PartyList[1]!.GameObject!).ClassJob=new(19);
    ((Player)Plugin.PartyList[2]!.GameObject!).ClassJob=new(24);
    ((Player)Plugin.PartyList[3]!.GameObject!).ClassJob=new(25);
    b.BaseId=0x33E9;b.CastActionId=25153;b.CastTargetObjectId=Boss;b.TotalCastTime=5;b.CurrentCastTime=2;
    Plugin.DataManager.ActionSheet.Rows[25153]=new GameAction{RowId=25153,Range=100,EffectRange=100,CastType=2,
        Cast100ms=50,AttackType=new(3),ActionCategory=new(3),CanTargetSelf=true};
    var other=new Enemy{GameObjectId=889,EntityId=889,BaseId=0x33E8,CastActionId=25144,CastTargetObjectId=889,
        IsCasting=true,StatusFlags=StatusFlags.Hostile|StatusFlags.InCombat,TotalCastTime=5,CurrentCastTime=2};
    Plugin.DataManager.ActionSheet.Rows[25144]=new GameAction{RowId=25144,Range=100,EffectRange=40,CastType=2,
        Cast100ms=50,AttackType=new(5),ActionCategory=new(3),CanTargetSelf=true};
    Plugin.ObjectTable.Add(other);
    XaiverMitigationObservation.Observe(700000,false);
    Check(!Send(p,700000),"both exact candidates refuse no BMR");
    Plugin.BmrEta=3;
    Check(Send(p,700000)&&!Send(p,701100)&&ActionManager.Sends.Count==1,"independent existing BMR party route remains legal");
    var accepted=XaiverMitigationObservation.Journal.Snapshot().Single(x=>x.State==XaiverMitigationJournal.Decision.Accepted);
    Check(accepted.Aid==0&&accepted.Source==0,"independent BMR receipt not mislabelled native");
}
Console.WriteLine("PASS concurrent exact native rejection preserves independent old BMR sender and receipt.");

// Same-scope existing ordinary native cast should not be hidden by an earlier
// unidentified BMR prediction that is consumed or has no usable action.
{
    var (p,b)=Start(31,observe:false);Plugin.TimelinePlayback=new();b.IsCasting=false;Plugin.BmrEta=1;
    const long first=800_000;
    Check(Send(p,first)&&ActionManager.Sends.Single().Row==16889,"earlier BMR-only Tactician accepted");
    ActionManager.Cooldown.Add(16889);
    b.IsCasting=true;b.CastActionId=458;b.CastTargetObjectId=Boss;b.CurrentCastTime=3;b.TotalCastTime=6;
    var cast=Plugin.DataManager.ActionSheet.Rows[9942];cast.RowId=458;Plugin.DataManager.ActionSheet.Rows[458]=cast;
    Check(Send(p,first+6000)&&ActionManager.Sends.Count==2&&ActionManager.Sends[1].Row==2887&&
        ActionManager.Sends[1].Target==Boss,"consumed earlier BMR cannot hide separate real cast and Dismantle");
    Check(!Send(p,first+6100)&&ActionManager.Sends.Count==2,"same native and sticky prediction deduplicated");
}
foreach(var job in new uint[]{20,25,31})
{
    var (p,b)=Start(job,observe:false);Plugin.TimelinePlayback=new();p.Level=70;Plugin.BmrEta=1;
    b.CastActionId=458;b.CastTargetObjectId=Boss;b.CurrentCastTime=3;b.TotalCastTime=6;
    var cast=Plugin.DataManager.ActionSheet.Rows[9942];cast.RowId=458;Plugin.DataManager.ActionSheet.Rows[458]=cast;
    if(job==31)ActionManager.Cooldown.Add(16889);
    uint expected=job==20?7549u:job==25?7560u:2887u;
    Check(Send(p,900_000)&&ActionManager.Sends.Single().Row==expected&&
        ActionManager.Sends.Single().Target==Boss,"BMR-only with no legal self mitigation must yield to known actual caster "+job);
    Check(!Send(p,900_100)&&ActionManager.Sends.Count==1,"native selected once");
}
{
    var (p,b)=Start(31,observe:false);Plugin.TimelinePlayback=new();Plugin.BmrEta=1;
    b.CastActionId=458;b.CastTargetObjectId=Boss;b.CurrentCastTime=3;b.TotalCastTime=6;
    var cast=Plugin.DataManager.ActionSheet.Rows[9942];cast.RowId=458;Plugin.DataManager.ActionSheet.Rows[458]=cast;
    Check(Send(p,910_000)&&ActionManager.Sends.Single().Row==16889,"earlier eligible BMR retains priority");
}
{
    var (p,b)=Start(31,observe:false);Plugin.TimelinePlayback=new();Plugin.BmrEta=1;
    b.CastActionId=458;b.CastTargetObjectId=Boss;b.CurrentCastTime=3;b.TotalCastTime=6;
    var cast=Plugin.DataManager.ActionSheet.Rows[9942];cast.RowId=458;Plugin.DataManager.ActionSheet.Rows[458]=cast;
    ActionManager.Accept=false;
    Check(!Send(p,920_000)&&ActionManager.Sends.Single().Row==16889,"actual BMR send rejection never triggers second native send in same frame");
}
{
    var (p,b)=Start(20,observe:false);Plugin.TimelinePlayback=new();Plugin.BmrEta=1;
    b.CastActionId=999999;b.CastTargetObjectId=Boss;b.CurrentCastTime=3;b.TotalCastTime=6;
    Check(!Send(p,930_000)&&ActionManager.Sends.Count==0,"unclassified native cast does not unlock hostile mitigation");
}
Console.WriteLine("PASS actual ordinary party mitigation selection with BMR consumed/native independent, earlier unavailable/hostile-only BMR fallback, matching dedup, rejected send and unknown cast.");


// Actual linked XaiverMitigationObservation.TankGate: the native diagnostics
// sink alone is mocked. Explicit opt-in, bounded per-reason sampling, reset,
// and anonymous payload must hold for every tank; no sender involvement.
foreach(var job in new uint[]{19,21,32,37})
{
    XaiverMitigationObservation.Reset();XaiverLiveDiagnostics.Records.Clear();
    Plugin.SavedJobOptionConfiguration=new();
    var local=new Player{ClassJob=new(job)};
    var why=XaiverDecisionReason.TankDefenseTrashSelected;
    XaiverMitigationObservation.TankGate(local,0,why,7535);
    Check(XaiverLiveDiagnostics.Records.Count==0,"tank gate requires explicit opt-in");
    Plugin.SavedJobOptionConfiguration.AutoTankDefenseJobs.Add(job);
    XaiverMitigationObservation.TankGate(local,-1,why,7535);
    Check(XaiverLiveDiagnostics.Records.Count==0,"invalid clock does not emit tank reason");
    XaiverMitigationObservation.TankGate(local,1000,why,7535);
    XaiverMitigationObservation.TankGate(local,3999,why,7531);
    Check(XaiverLiveDiagnostics.Records.Count==1&&
        XaiverLiveDiagnostics.Records[0]==(job,XaiverDecisionStage.RotationGate,why,7535u,"",0u),
        "exact selected row only, no private detail or fabricated native status");
    XaiverMitigationObservation.TankGate(local,3999,XaiverDecisionReason.TankDefenseTrashStagger);
    Check(XaiverLiveDiagnostics.Records.Count==2,"independent tank reasons retain separate throttle");
    XaiverMitigationObservation.TankGate(local,4000,why,7531);
    Check(XaiverLiveDiagnostics.Records.Count==3&&XaiverLiveDiagnostics.Records[^1].Row==7531,"3s boundary reopens same reason");
    XaiverMitigationObservation.Reset();
    XaiverMitigationObservation.TankGate(local,4001,why,7535);
    Check(XaiverLiveDiagnostics.Records.Count==4,"scope reset clears reason throttle");
    var nonTank=new Player{ClassJob=new(20)};
    Plugin.SavedJobOptionConfiguration.AutoTankDefenseJobs.Add(20);
    XaiverMitigationObservation.TankGate(nonTank,8000,why,7535);
    Check(XaiverLiveDiagnostics.Records.Count==4,"non-tank never generates tank diagnostic despite malformed option");
}
Console.WriteLine("PASS actual linked anonymous four-tank gate: opt-in, row-only payload, independent reason throttling, 3s boundary, reset and non-tank rejection.");
