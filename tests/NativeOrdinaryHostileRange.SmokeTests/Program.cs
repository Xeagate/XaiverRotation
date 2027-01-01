using Xaiver.Dalamud;
using XaiverRotation.Engine;
using FFXIVClientStructs.FFXIV.Client.Game;
using ActionRow=Lumina.Excel.Sheets.Action;

static void Check(bool value,string reason) {if(!value)throw new Exception(reason);}
var actor=new Player();
var enemy=new Enemy();
var other=new Enemy{GameObjectId=3,Address=300};
var friend=new Friend();
Plugin.ObjectTable.LocalPlayer=actor;
Plugin.ObjectTable.AddRange(new Dalamud.Game.ClientState.Objects.Types.IGameObject[]{actor,enemy,other,friend});
// Exact positively checked Action.csv metadata at the pinned repository blob.
var pins=new (uint Row,uint Job,byte Level,uint Category)[]{
    (97,23,1,3), // Heavy Shot
    (98,23,2,3), // Straight Shot
    (100,23,6,3), // Venomous Bite
    (113,23,30,3), // Windbite
    (119,24,1,2), // Stone
    (121,24,4,2), // Aero
    (127,24,18,2), // Stone II
    (132,24,46,2), // Aero II
    (141,25,2,2), // Fire
    (142,25,1,2), // Blizzard
    (144,25,6,2), // Thunder
    (152,25,35,2), // Fire III
    (153,25,45,2), // Thunder III
    (154,25,35,2), // Blizzard III
    (156,25,15,2), // Scathe
    (163,27,1,2), // Ruin
    (172,27,30,2), // Ruin II
    (2866,31,1,3), // Split Shot
    (2868,31,2,3), // Slug Shot
    (2872,31,4,3), // Hot Shot
    (2873,31,26,3), // Clean Shot
    (3560,23,56,3), // Iron Jaws
    (3568,24,54,2), // Stone III
    (3576,25,58,2), // Blizzard IV
    (3577,25,60,2), // Fire IV
    (3579,27,54,2), // Ruin III
    (3584,28,54,2), // Broil
    (3596,33,1,2), // Malefic
    (3598,33,54,2), // Malefic II
    (3599,33,4,2), // Combust
    (3608,33,46,2), // Combust II
    (7406,23,64,3), // Caustic Bite
    (7407,23,64,3), // Stormbite
    (7409,23,70,3), // Refulgent Arrow
    (7411,31,54,3), // Heated Split Shot
    (7412,31,60,3), // Heated Slug Shot
    (7413,31,64,3), // Heated Clean Shot
    (7431,24,64,2), // Stone IV
    (7435,28,64,2), // Broil II
    (7442,33,64,2), // Malefic III
    (7503,35,2,2), // Jolt
    (7505,35,4,2), // Verthunder
    (7507,35,10,2), // Veraero
    (7510,35,26,2), // Verfire
    (7511,35,30,2), // Verstone
    (7524,35,62,2), // Jolt II
    (15989,38,1,3), // Cascade
    (15990,38,2,3), // Fountain
    (15991,38,20,3), // Reverse Cascade
    (15992,38,40,3), // Fountainfall
    (16495,23,76,3), // Burst Shot
    (16498,31,58,3), // Drill
    (16500,31,76,3), // Air Anchor
    (16532,24,72,2), // Dia
    (16533,24,72,2), // Glare
    (16540,28,72,2), // Biolysis
    (16541,28,72,2), // Broil III
    (16554,33,72,2), // Combust III
    (16555,33,72,2), // Malefic IV
    (17864,28,2,2), // Bio
    (17865,28,26,2), // Bio II
    (17869,28,1,2), // Ruin
    (17870,28,38,2), // Ruin II
    (24283,40,1,2), // Dosis
    (24306,40,72,2), // Dosis II
    (24312,40,82,2), // Dosis III
    (25855,35,82,2), // Verthunder III
    (25856,35,82,2), // Veraero III
    (25859,24,82,2), // Glare III
    (25865,28,82,2), // Broil IV
    (25871,33,82,2), // Fall Malefic
    (34650,42,1,2), // Fire in Red
    (36986,25,92,2), // High Thunder
    (37004,35,84,2), // Jolt III
};
ActionRow Metadata(uint row,byte level,uint category)=>new()
{RowId=row,ClassJobLevel=level,ActionCategory=new(category),CastType=1,EffectRange=0,
    IsPlayerAction=true,CanTargetHostile=true,Pinned=true};
foreach(var pin in pins)
{
    actor.ClassJob=new(pin.Job);
    actor.Level=100;
    Plugin.Rows[pin.Row]=Metadata(pin.Row,pin.Level,pin.Category);
    Check(XaiverOrdinaryHostileRangePolicy.JobFor(pin.Row)==pin.Job,"pinned exact ordinary row");
    ActionManager.Calls.Clear();
    ActionManager.Result=(_,_)=>0;
    Check(XaiverNativeHostileRange.OrdinaryGcdAllows(pin.Row,enemy.GameObjectId)&&ActionManager.Calls.Count==1,"native range accepted");
    ActionManager.Result=(_,_)=>565;
    Check(!XaiverNativeHostileRange.OrdinaryGcdAllows(pin.Row,enemy.GameObjectId)&&XaiverLiveDiagnostics.Seen.Last().Status==565,"actual native 565 range denial");
    ActionManager.Result=(_,_)=>566;
    Check(!XaiverNativeHostileRange.OrdinaryGcdAllows(pin.Row,enemy.GameObjectId)&&XaiverLiveDiagnostics.Seen.Last().Status==566,"actual range denial");
    ActionManager.Result=(_,_)=>562;
    Check(!XaiverNativeHostileRange.OrdinaryGcdAllows(pin.Row,enemy.GameObjectId)&&XaiverLiveDiagnostics.Seen.Last().Status==562,"actual sight denial");
    ActionManager.Result=(_,_)=>999;
    Check(XaiverNativeHostileRange.OrdinaryGcdAllows(pin.Row,enemy.GameObjectId),"unknown native reason retains old policy");
}
// Actual helper is used by each candidate and same-target final recheck.
// Simulate a ready ordinary higher priority action with native range denial,
// followed by a legal alternative. This is an offline proof of selection,
// not a claim the real client's exact range codes were observed in a raid.
foreach(var group in pins.GroupBy(p=>p.Job))
{
    actor.ClassJob=new(group.Key);
    var first=group.First().Row;
    var second=group.Skip(1).Select(p=>p.Row).FirstOrDefault();
    ActionManager.Result=(row,_)=>row==first?566u:0u;
    // Both candidates' ordinary GetActionStatus are assumed 0 in this fixture.
    var picked=group.Select(p=>p.Row).FirstOrDefault(row=>XaiverNativeHostileRange.OrdinaryGcdAllows(row,enemy.GameObjectId));
    Check(picked==second,"native-rejected first candidate cannot mask a legal second; PCT only known Fire in Red");
    ActionManager.Result=(row,address)=>address==other.Address?562u:0u;
    Check(XaiverNativeHostileRange.OrdinaryGcdAllows(first,enemy.GameObjectId),"legal initial actual target");
    Check(!XaiverNativeHostileRange.OrdinaryGcdAllows(first,other.GameObjectId)&&ActionManager.Calls.Last().Target==other.Address,
        "final check follows exact candidate target, not hard target");
}
actor.ClassJob=new(23);
var row=97u;var ordinary=Plugin.Rows[row];ActionManager.Result=(_,_)=>566;
void Unchanged(string label,Action alter,Action restore)
{
    ActionManager.Calls.Clear();alter();
    Check(XaiverNativeHostileRange.OrdinaryGcdAllows(row,enemy.GameObjectId)&&ActionManager.Calls.Count==0,label);
    restore();
}
void MetadataRefusal(string label,Func<ActionRow,ActionRow> change)=>Unchanged(label,()=>Plugin.Rows[row]=change(ordinary),()=>Plugin.Rows[row]=ordinary);
MetadataRefusal("role",x=>{x.IsRoleAction=true;return x;});
MetadataRefusal("PvP",x=>{x.IsPvP=true;return x;});
MetadataRefusal("movement",x=>{x.AffectsPosition=true;return x;});
MetadataRefusal("ground",x=>{x.TargetArea=true;return x;});
MetadataRefusal("friendly",x=>{x.CanTargetParty=true;return x;});
MetadataRefusal("self",x=>{x.CanTargetSelf=true;return x;});
MetadataRefusal("non-hostile",x=>{x.CanTargetHostile=false;return x;});
MetadataRefusal("area",x=>{x.EffectRange=5;return x;});
MetadataRefusal("special cast type",x=>{x.CastType=2;return x;});
MetadataRefusal("unverified identity",x=>{x.Pinned=false;return x;});
MetadataRefusal("not player action",x=>{x.IsPlayerAction=false;return x;});
MetadataRefusal("ability",x=>{x.ActionCategory=new(4);return x;});
MetadataRefusal("level sync",x=>{x.ClassJobLevel=101;return x;});
Unchanged("unknown morph",()=>ActionManager.Adjusted=7411,()=>ActionManager.Adjusted=null);
Unchanged("wrong job",()=>actor.ClassJob=new(32),()=>actor.ClassJob=new(23));
Unchanged("training",()=>Plugin.IsTraining=true,()=>Plugin.IsTraining=false);
Unchanged("teaching",()=>Plugin.IsTeachingProbe=true,()=>Plugin.IsTeachingProbe=false);
Unchanged("not confirmed hostile",()=>enemy.Attackable=false,()=>enemy.Attackable=true);
Unchanged("missing native action manager",()=>ActionManager.Available=false,()=>ActionManager.Available=true);
ActionManager.Calls.Clear();
foreach(var excluded in new uint[]{0,7538,25835,16527,7426,34651,24293,15997,16003,36982,25788,3617})
    Check(XaiverNativeHostileRange.OrdinaryGcdAllows(excluded,enemy.GameObjectId),"unreviewed/special/other-job rows unchanged");
foreach(var target in new ulong[]{0,0xE0000000,actor.GameObjectId,friend.GameObjectId,999999})
    Check(XaiverNativeHostileRange.OrdinaryGcdAllows(row,target),"no new self/friendly/unknown target check");
Check(ActionManager.Calls.Count==0,"excluded routes do not query native range");
Console.WriteLine($"PASS: actual native range guard, {pins.Length} pinned ordinary GCD rows / {pins.Select(p=>p.Job).Distinct().Count()} jobs; 565/566/562 only, exact final target, legal fallback, all excluded forms unchanged.");

// Actual screenshot paths: multiple independently reachable hostile GCD rows all
// return code 565 before submission; exact RSR-style proof may reconcile only 565.
actor.Position = new System.Numerics.Vector3(0,0,0);
actor.HitboxRadius = .5f;
enemy.Position = new System.Numerics.Vector3(3.2f,0,0);
enemy.HitboxRadius = 1f;
var screenshotRows = new (uint Row,uint Job,uint Category,byte Level,float Range)[]{
    (2240,30,3,1,3),(2242,30,3,4,3),(2271,30,4,45,20), // NIN Spinning Edge, Gust Slash, Suiton
    (24378,39,3,10,3),(36970,39,3,96,3),(36971,39,3,96,3), // RPR Shadow of Death/Executioner's
    (25772,22,3,86,3),(3554,22,3,56,3),(3556,22,3,58,3),(36952,22,3,64,3), // DRG
};
foreach(var pin in screenshotRows)
{
    actor.ClassJob=new(pin.Job);
    Plugin.Rows[pin.Row]=Metadata(pin.Row,pin.Level,pin.Category);
    ActionManager.Result=(_,_)=>565;
    ActionManager.Range=pin.Range;
    ActionManager.NativeTargetChecks.Clear();
    Check(XaiverNativeHostileRange.Allows(pin.Row,enemy.GameObjectId),"live code 565 with independent native+geometry proof");
    Check(!XaiverNativeHostileRange.ConfirmedVeto(pin.Row,enemy.GameObjectId),"same independent proof prevents false owned NIN route hold");
    Check(ActionManager.NativeTargetChecks.Last()==(pin.Row,enemy.Address),"actual exact native target only");
    enemy.Position = new System.Numerics.Vector3(4.13f,0,0); // 2.63y between hitbox edges
    Check(XaiverNativeHostileRange.Allows(pin.Row,enemy.GameObjectId),"actual 2.63y still independently legal");
    enemy.Position = new System.Numerics.Vector3(pin.Range+1.51f,0,0);
    Check(!XaiverNativeHostileRange.Allows(pin.Row,enemy.GameObjectId),"actual outside range remains rejected");
    enemy.Position = new System.Numerics.Vector3(3.2f,0,0);
    ActionManager.TargetLegal=false;
    Check(!XaiverNativeHostileRange.Allows(pin.Row,enemy.GameObjectId),"native target legality cannot be bypassed");
    ActionManager.TargetLegal=true;
    ActionManager.ReadyResult=(_,_)=>572;
    Check(!XaiverNativeHostileRange.Allows(pin.Row,enemy.GameObjectId),"native readiness cannot be bypassed");
    ActionManager.ReadyResult=(_,_)=>0;
    foreach(var code in new uint[]{562,566,563,999})
    {
        ActionManager.Result=(_,_)=>code;
        Check(!XaiverNativeHostileRange.Allows(pin.Row,enemy.GameObjectId),"no other native veto bypass");
    }
    ActionManager.Result=(_,_)=>565;
    enemy.Position = new System.Numerics.Vector3(1,5,0);
    Check(!XaiverNativeHostileRange.Allows(pin.Row,enemy.GameObjectId),"cross-floor conservative denial");
    enemy.Position = new System.Numerics.Vector3(3.2f,0,0);
    var actual = Plugin.Rows[pin.Row]; var unsafeRow=actual;unsafeRow.AffectsPosition=true;Plugin.Rows[pin.Row]=unsafeRow;
    Check(!XaiverNativeHostileRange.Allows(pin.Row,enemy.GameObjectId),"movement remains excluded");
    Plugin.Rows[pin.Row]=actual;
    enemy.Immune=true;
    Check(!XaiverNativeHostileRange.Allows(pin.Row,enemy.GameObjectId),"immune target stays denied");
    enemy.Immune=false;
    ActionManager.Adjusted=99;
    Check(!XaiverNativeHostileRange.Allows(pin.Row,enemy.GameObjectId),"unverified adjusted row denied");
    ActionManager.Adjusted=null;
}
// Explicit selected opener is precombat, whereas ordinary CanDamage is false.
Plugin.Condition[Dalamud.Game.ClientState.Conditions.ConditionFlag.InCombat]=false;
Plugin.TargetManager.Target=enemy;
foreach(var (starter, ranged, job, category) in new (uint,uint,uint,uint)[]{
    (9,24,19,3),(31,46,21,3),(3617,3624,32,2),(16137,16143,37,3)})
{
    actor.ClassJob=new(job); actor.Level=70;
    Plugin.Rows[starter]=Metadata(starter,1,3);
    Plugin.Rows[ranged]=Metadata(ranged,15,category);
    ActionManager.Result=(_,_)=>565;
    enemy.Position=new(3.2f,0,0); ActionManager.Range=3;
    Check(!XaiverNativeHostileRange.Allows(starter,enemy.GameObjectId),"ordinary combat authority cannot be borrowed before combat");
    Check(XaiverNativeHostileRange.SelectedPullAllows(starter,actor,enemy,565),"exact selected melee opener reconciles 565");
    enemy.Position=new(11,0,0);
    Check(!XaiverNativeHostileRange.SelectedPullAllows(starter,actor,enemy,565),"genuine melee range loss remains denied");
    ActionManager.Range=20;
    Check(XaiverNativeHostileRange.SelectedPullAllows(ranged,actor,enemy,565),"exact selected ranged opener reconciles 565");
    foreach(var code in new uint[]{562,566,563,999})
        Check(!XaiverNativeHostileRange.SelectedPullAllows(ranged,actor,enemy,code),"other native denials conserved");
    ActionManager.TargetLegal=false;
    Check(!XaiverNativeHostileRange.SelectedPullAllows(ranged,actor,enemy,565),"native target legality");
    ActionManager.TargetLegal=true;
    ActionManager.ReadyResult=(_,_)=>572;
    Check(!XaiverNativeHostileRange.SelectedPullAllows(ranged,actor,enemy,565),"native status denied");
    ActionManager.ReadyResult=(_,_)=>0;
    Plugin.TargetManager.Target=other;
    Check(!XaiverNativeHostileRange.SelectedPullAllows(ranged,actor,enemy,565),"changed visible target denied");
    Plugin.TargetManager.Target=enemy;
    enemy.Immune=true;
    Check(!XaiverNativeHostileRange.SelectedPullAllows(ranged,actor,enemy,565)&&!XaiverNativeHostileRange.SelectedPullAllows(ranged,actor,enemy,0),"immune precombat enemy denied");
    enemy.Immune=false;
    Plugin.IsTraining=true;Check(!XaiverNativeHostileRange.SelectedPullAllows(ranged,actor,enemy,565),"training denied");Plugin.IsTraining=false;
    Plugin.Condition[Dalamud.Game.ClientState.Conditions.ConditionFlag.InCombat]=true;
    Check(!XaiverNativeHostileRange.SelectedPullAllows(ranged,actor,enemy,565),"no additional in-combat pull permission");
    Check(XaiverNativeHostileRange.Allows(ranged,enemy.GameObjectId),"ordinary route retains legal ranged check after combat");
    Plugin.Condition[Dalamud.Game.ClientState.Conditions.ConditionFlag.InCombat]=false;
}
Plugin.Condition[Dalamud.Game.ClientState.Conditions.ConditionFlag.InCombat]=true;
Plugin.TargetManager.Target=null;
ActionManager.Range=0;
Console.WriteLine("PASS: explicit precombat selected pull shared 565 proof for four tank melee/ranged starter pairs; target/liveness/native denial and combat boundary.");
Console.WriteLine("PASS: live 565 source-linked formerly blocked NIN/RPR/DRG ten exact rows; 1.7/2.63 reach, native target/status/metadata, vertical and all other codes preserved.");
unsafe { OptionalGcdRetry.Run(actor,enemy,other); }
