"""Exercise the real selected-pull controller and pinned row registry with a mock client."""
from pathlib import Path
import os
import subprocess
import tempfile

root=Path(__file__).resolve().parents[2]
source=Path(os.environ.get('XAIVER_SELECTED_PULL_SOURCE',str(root/'src/DalamudPlugin/PvE/CombatAutoRotation.cs'))).read_text(encoding='utf-8')
start=source.index('    private unsafe void TrySelectedPull(')
method=source[start:source.index('    private bool PreserveManualChannel(',start)]
rows=(root/'src/DalamudPlugin/XaiverLocalActionRows.cs').read_text(encoding='utf-8')
harness=r'''
using XaiverRotation.Engine;
using Action = Lumina.Excel.Sheets.Action;
using Xaiver.Dalamud;
namespace FFXIVClientStructs.FFXIV.Client.Game.Object { public struct GameObject {} }
namespace Lumina.Excel.Sheets {
public record struct Row(uint RowId);
public record struct Action(uint RowId, Row ClassJob, Row ClassJobCategory, string Name,
    bool IsPvP=false, bool IsRoleAction=false, bool CanTargetHostile=true, bool CanTargetSelf=false,
    bool TargetArea=false, int EffectRange=0, uint ClassJobLevel=1, bool IsPlayerAction=true,
    bool AffectsPosition=false, bool CanTargetParty=false, bool CanTargetAlliance=false, bool CanTargetAlly=false);
}
namespace Xaiver.Dalamud {
static class UiZhTw { public static string Label(string key)=>key; }
sealed class Sheet { public Dictionary<uint,Action> Data=[]; public bool TryGetRow(uint row,out Action action)=>Data.TryGetValue(row,out action); }
sealed class DataManager { public Sheet Sheet=new(); public Sheet GetExcelSheet<T>()=>Sheet; }
enum ActionType { Action }
enum ConditionFlag { InCombat }
interface IPlayerCharacter { nint Address{get;} ulong GameObjectId{get;} bool IsCasting{get;} uint Level{get;} Lumina.Excel.Sheets.Row ClassJob{get;} }
interface IBattleNpc { nint Address{get;} ulong GameObjectId{get;} }
sealed record Actor(uint Job,uint Level=100,bool IsCasting=false,nint Address=1):IPlayerCharacter { public ulong GameObjectId=>1; public Lumina.Excel.Sheets.Row ClassJob=>new(Job); }
sealed record Enemy(ulong GameObjectId=2,nint Address=2):IBattleNpc;
unsafe struct ActionManager {
public static ActionManager* Ptr; public bool ActionQueued; public float AnimationLock;
public static Dictionary<uint,uint> Adjust=[]; public static uint Range,NativeStatus,LastBase,LastSend;
public static bool Accept=true; public static int SendCount,StatusReads; public static System.Action? BeforeStatus;
public static ActionManager* Instance()=>Ptr;
public uint GetAdjustedActionId(uint row){LastBase=row;return Adjust.GetValueOrDefault(row,row);}
public static uint GetActionInRangeOrLoS(uint row,FFXIVClientStructs.FFXIV.Client.Game.Object.GameObject* a,FFXIVClientStructs.FFXIV.Client.Game.Object.GameObject* b)=>Range;
public uint GetActionStatus(ActionType t,uint row,ulong target){StatusReads++;BeforeStatus?.Invoke();return NativeStatus;}
public bool UseAction(ActionType t,uint row,ulong target){SendCount++;LastSend=row;return Accept;}
}
class TimelineExecutor { public bool Active; }
class TimelinePlayback { public bool IsArmed; public Plan? Plan; }
class Plan { public bool ExecutesOpener; }
class TargetManager { public IBattleNpc? Target; }
class ClientState { public uint TerritoryType=9; }
class Trace { public uint Last; public int Count; public void Accepted(uint row,string label,long now){Count++;Last=row;} }
static unsafe class Plugin {
public static TimelineExecutor TimelineExecutor=new(); public static TimelinePlayback TimelinePlayback=new(); public static TargetManager TargetManager=new();
public static DataManager DataManager=new(); public static ClientState ClientState=new(); public static Trace Trace=new();
public static Dictionary<ConditionFlag,bool> Condition=new(){{ConditionFlag.InCombat,false}};
public static bool IsTraining,Confirming,SkillAllowed=true,TrainingBlock;
public static bool WaitingForActionConfirmation(ActionManager* m,long n)=>Confirming;
public static bool AllowsSkill(uint row,uint adjusted=0)=>SkillAllowed;
public static bool TrainingBlocksSubmission(uint row,string label,ulong target)=>TrainingBlock;
}
static class XaiverTimelineExecutor {public static bool Visible; public static bool HasVisibleCountdown()=>Visible;}
static class XaiverPveTarget {public static bool Valid=true;public static bool IsTeachingTarget(IBattleNpc e)=>Valid;}
static class XaiverNativeHostileRange { public static bool Proof=true;public static bool SelectedPullAllows(uint row,IPlayerCharacter a,IBattleNpc e,uint code)=>Proof&&code==0;}
static unsafe class XaiverSelectedPullRanged {public static uint Alternate;public static uint Ready(ActionManager* m,IPlayerCharacter a,IBattleNpc e,uint b,uint r,uint s,long n)=>Alternate;}
static class XaiverLiveDiagnostics {
public static List<(XaiverDecisionStage stage,XaiverDecisionReason reason,uint row,uint native)> Events=[];
public static void Record(uint job,XaiverDecisionStage stage,XaiverDecisionReason reason,string detail="",uint row=0,uint nativeStatus=0)=>Events.Add((stage,reason,row,nativeStatus));
}
sealed class Harness(uint job) {
private XaiverSelectedPull selectedPull; private uint selectedPullStarter; private long nextSelectedPullAttempt;
private (uint Job,ulong Actor,uint Territory) armed=(job,1,9); private bool SelectedPullEnabled=>Enabled;public bool Enabled=true;
private string status="", selectedPullWaitStatus=""; public string Status=>status;
/*METHOD*/
public void Pull(IPlayerCharacter a,long now=1000,bool timeline=false)=>TrySelectedPull(a,now,timeline);
public bool Pending=>selectedPull.AwaitingCombat;
public void Tick(IPlayerCharacter a,long now,bool combat=false,bool enabled=true){selectedPull.ObserveContext(a.GameObjectId,9,combat);if(selectedPull.CanAttempt(Enabled,enabled,combat,true,Plugin.IsTraining))Pull(a,now);}
}
static unsafe class Run {
static int checks;
static void Check(bool yes,string what){checks++;if(!yes)throw new Exception(what);}
static Action Row(uint id,uint job,uint category,uint level=1)=>new(id,new(job),new(category),XaiverPveActionIdentity.Key(id)!,ClassJobLevel:level);
static (uint Job,uint Row,uint Class,uint Category)[] Cases=[(19,9,1,38),(21,31,3,44),(32,3617,32,98),(37,16137,37,149),(24,119,6,53),(28,17869,28,29),(33,3596,33,99),(40,24283,40,181),(20,53,2,41),(22,75,4,47),(30,2240,29,93),(34,7477,34,111),(39,24373,39,180),(41,34606,41,196),(23,97,5,50),(31,2866,31,96),(38,15989,38,150),(25,141,7,55),(27,163,26,69),(35,7503,35,112),(42,34650,42,197)];
static void Reset(){Plugin.TargetManager.Target=new Enemy();Plugin.Trace=new();Plugin.TimelineExecutor.Active=false;Plugin.TimelinePlayback.IsArmed=false;Plugin.TimelinePlayback.Plan=null;XaiverTimelineExecutor.Visible=false;XaiverPveTarget.Valid=true;XaiverNativeHostileRange.Proof=true;XaiverSelectedPullRanged.Alternate=0;Plugin.Confirming=Plugin.IsTraining=Plugin.TrainingBlock=false;Plugin.SkillAllowed=true;Plugin.Condition[ConditionFlag.InCombat]=false;ActionManager.Ptr->ActionQueued=false;ActionManager.Ptr->AnimationLock=0;ActionManager.Range=ActionManager.NativeStatus=ActionManager.LastBase=ActionManager.LastSend=0;ActionManager.SendCount=ActionManager.StatusReads=0;ActionManager.BeforeStatus=null;ActionManager.Adjust.Clear();ActionManager.Accept=true;XaiverLiveDiagnostics.Events.Clear();Plugin.DataManager.Sheet.Data=Cases.ToDictionary(x=>x.Row,x=>Row(x.Row,x.Class,x.Category));}
public static void Main(){ActionManager m=new();ActionManager.Ptr=&m;
if(Environment.GetEnvironmentVariable("XAIVER_SELECTED_PULL_DIAGNOSTIC_ONLY")=="1"){
 Reset();ActionManager.Accept=false;var d=new Harness(32);d.Pull(new Actor(32));Check(ActionManager.SendCount==1&&!d.Pending&&Plugin.Trace.Count==0,"actual native rejection occurred");Check(XaiverLiveDiagnostics.Events.Any(x=>x.stage==XaiverDecisionStage.Submission&&x.reason==XaiverDecisionReason.NativeRejected&&x.row==3617),"actual native rejection missing from diagnostics");Console.WriteLine("PASS independent DRK native rejection diagnostics");return;
}
foreach(var (job,row,_,_) in Cases){Reset();var h=new Harness(job);h.Pull(new Actor(job));Check(ActionManager.LastBase==row,$"starter identity job={job} expected={row} got={ActionManager.LastBase}");Check(ActionManager.LastSend==row&&h.Pending&&Plugin.Trace.Last==row,$"native accepted job={job}");Reset();Plugin.DataManager.Sheet.Data[row]=Plugin.DataManager.Sheet.Data[row] with{ClassJobLevel=50};h=new Harness(job);h.Pull(new Actor(job,49));Check(ActionManager.SendCount==0&&!h.Pending,$"level-synced unavailable starter job={job}");h.Pull(new Actor(job,50),1300);Check(ActionManager.LastSend==row,$"fresh level proof recovers job={job}");}
Console.WriteLine($"PASS all 21 exact starter rows ({checks} checks)");
// Real native adjusted row identity for supported transformations and levels.
foreach(var (job,baseRow,adjusted,cls,category) in new (uint,uint,uint,uint,uint)[]{(28,17869,25865,28,29),(23,97,16495,23,24),(34,7477,36963,34,111),(20,53,36945,20,21),(27,163,25820,0,28),(25,141,25797,0,26),(42,34650,34651,0,197)}){Reset();Plugin.DataManager.Sheet.Data[adjusted]=Row(adjusted,cls,category,92);ActionManager.Adjust[baseRow]=adjusted;var h=new Harness(job);h.Pull(new Actor(job,100));Check(ActionManager.LastSend==adjusted,$"legal adjusted {job}/{adjusted}");Reset();Plugin.DataManager.Sheet.Data[adjusted]=Row(adjusted,cls,category,92);ActionManager.Adjust[baseRow]=adjusted;h=new Harness(job);h.Pull(new Actor(job,91));Check(ActionManager.SendCount==0,$"unlearned adjusted {job}/{adjusted}");}
Reset();ActionManager.Adjust[17869]=163;var foreign=new Harness(28);foreign.Pull(new Actor(28));Check(ActionManager.SendCount==0,"foreign adjusted row denied");
Reset();Plugin.DataManager.Sheet.Data[34651]=Row(34651,0,197);ActionManager.Adjust[17869]=34651;new Harness(28).Pull(new Actor(28));Check(ActionManager.SendCount==0,"foreign jobless adjusted denied");
foreach(var (label,mutate) in new (string,System.Action)[]{("no target",()=>Plugin.TargetManager.Target=null),("invalid target",()=>XaiverPveTarget.Valid=false),("countdown",()=>XaiverTimelineExecutor.Visible=true),("timeline",()=>Plugin.TimelineExecutor.Active=true),("armed opener",()=>{Plugin.TimelinePlayback.IsArmed=true;Plugin.TimelinePlayback.Plan=new(){ExecutesOpener=true};}),("queue",()=>ActionManager.Ptr->ActionQueued=true),("lock",()=>ActionManager.Ptr->AnimationLock=1),("native range",()=>ActionManager.Range=565),("native status",()=>ActionManager.NativeStatus=1),("disabled skill",()=>Plugin.SkillAllowed=false),("training",()=>Plugin.IsTraining=true),("training veto",()=>Plugin.TrainingBlock=true),("already combat",()=>Plugin.Condition[ConditionFlag.InCombat]=true),("target changed",()=>Plugin.TargetManager.Target=new Enemy(0)),("confirmation",()=>Plugin.Confirming=true)}) {Reset();mutate();var h=new Harness(28);h.Pull(new Actor(28));Check(ActionManager.SendCount==0&&!h.Pending,$"guard {label}");}
Reset();ActionManager.Accept=false;var reject=new Harness(28);reject.Pull(new Actor(28));Check(ActionManager.SendCount==1&&!reject.Pending&&Plugin.Trace.Count==0,"native refusal not accepted");Check(XaiverLiveDiagnostics.Events.Any(x=>x.stage==XaiverDecisionStage.Submission&&x.reason==XaiverDecisionReason.NativeRejected&&x.row==17869),"native reject diagnostics");Check(reject.Status.Contains("未接受"),"clear rejected status");
Reset();ActionManager.Range=565;new Harness(28).Pull(new Actor(28));Check(XaiverLiveDiagnostics.Events.Any(x=>x.reason==XaiverDecisionReason.NativeRangeOrSightRejected&&x.native==565),"range diagnostic code");Check(!XaiverLiveDiagnostics.Events.Any(x=>x.stage==XaiverDecisionStage.Submission),"range veto no fake submission");Check(ActionManager.StatusReads==0,"range rejection preserves native short circuit");
Reset();XaiverNativeHostileRange.Proof=false;new Harness(28).Pull(new Actor(28));Check(XaiverLiveDiagnostics.Events.Any(x=>x.reason==XaiverDecisionReason.TargetUnavailable&&x.native==0),"no false range code for stale target");
Reset();ActionManager.BeforeStatus=()=>Plugin.TargetManager.Target=new Enemy(3);new Harness(28).Pull(new Actor(28));Check(ActionManager.SendCount==0,"selected target replaced after native preflight");
Reset();ActionManager.BeforeStatus=()=>Plugin.TargetManager.Target=null;new Harness(28).Pull(new Actor(28));Check(ActionManager.SendCount==0,"selected target disappeared after native preflight");
Reset();ActionManager.BeforeStatus=()=>Plugin.Condition[ConditionFlag.InCombat]=true;new Harness(28).Pull(new Actor(28));Check(ActionManager.SendCount==0,"combat entered after preflight");
Reset();var latch=new Harness(28);latch.Tick(new Actor(28),1000);Check(latch.Pending&&ActionManager.SendCount==1,"initial accepted latch");Plugin.TargetManager.Target=new Enemy(3);latch.Tick(new Actor(28),1500);latch.Tick(new Actor(28),1800,enabled:false);latch.Tick(new Actor(28),2200);Check(ActionManager.SendCount==1,"target/mode change does not duplicate accepted pull");latch.Tick(new Actor(28),2500,combat:true);Check(!latch.Pending&&ActionManager.SendCount==1,"combat entry clears accepted latch without duplicate");latch.Tick(new Actor(28),3000);Check(latch.Pending&&ActionManager.SendCount==2,"next encounter after actual combat entry");
Reset();var disabled=new Harness(28){Enabled=false};disabled.Tick(new Actor(28),1000);Check(ActionManager.SendCount==0,"independent opt-in gate");
Reset();ActionManager.NativeStatus=7;new Harness(28).Pull(new Actor(28));Check(XaiverLiveDiagnostics.Events.Any(x=>x.reason==XaiverDecisionReason.NativeNotReady&&x.native==7),"native readiness diagnostic code");
Reset();var ok=new Harness(28);ok.Pull(new Actor(28));Check(XaiverLiveDiagnostics.Events.Any(x=>x.stage==XaiverDecisionStage.Submission&&x.reason==XaiverDecisionReason.Accepted&&x.row==17869),"native accepted diagnostics");
Reset();ActionManager.Range=565;Plugin.DataManager.Sheet.Data[3624]=Row(3624,32,98,15);XaiverSelectedPullRanged.Alternate=3624;new Harness(32).Pull(new Actor(32));Check(ActionManager.LastSend==3624,"existing legal alternate preserved");
Console.WriteLine($"PASS {checks} actual controller cases");
}
}
}
'''
with tempfile.TemporaryDirectory(prefix='selected-pull-controller-') as d:
    p=Path(d)
    (p/'Program.cs').write_text(harness.replace('/*METHOD*/',method),encoding='utf-8')
    (p/'Rows.cs').write_text(rows,encoding='utf-8')
    (p/'Controller.csproj').write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable><AllowUnsafeBlocks>true</AllowUnsafeBlocks></PropertyGroup><ItemGroup>'+f'<ProjectReference Include="{root / "src/RotationEngine/RotationEngine.csproj"}"/>'+'</ItemGroup></Project>',encoding='utf-8')
    subprocess.run(['dotnet','run','--project',str(p/'Controller.csproj'),'--disable-build-servers'],check=True)
