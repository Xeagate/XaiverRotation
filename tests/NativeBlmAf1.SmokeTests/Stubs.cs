using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.Objects.Types;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Game.ClientState.JobGauge.Types;
using FFXIVClientStructs.FFXIV.Client.Game;
using NativeAction=Lumina.Excel.Sheets.Action;
namespace Dalamud.Game.ClientState.Conditions {public enum ConditionFlag{InCombat}}
namespace Dalamud.Game.ClientState.Objects.Types
{
 public record Status(uint StatusId,uint SourceId,float RemainingTime);
 public interface IActor {ulong GameObjectId{get;}nint Address{get;}uint CurrentHp{get;}bool IsDead{get;} }
 public interface IBattleNpc:IActor {bool IsTargetable{get;} }
}
namespace Dalamud.Game.ClientState.Objects.SubKinds
{
 public interface IPlayerCharacter:IActor{byte Level{get;}uint EntityId{get;}uint CurrentMp{get;}Lumina.Excel.Sheets.RowRef ClassJob{get;} bool IsCasting{get;}List<Status> StatusList{get;} }
}
namespace Dalamud.Game.ClientState.JobGauge.Types {public sealed class BLMGauge{public byte AstralFireStacks=1,UmbralHearts=3;public int AstralSoulStacks,PolyglotStacks;public int EnochianTimer=3000;public bool InAstralFire=true,InUmbralIce=false,IsEnochianActive=true,IsParadoxActive;}}
namespace Lumina.Excel.Sheets
{
 public record struct RowRef(uint RowId);
 public record struct Action(uint RowId,string Name,RowRef ClassJob,RowRef ClassJobCategory,RowRef UnlockLink,RowRef ActionCategory,byte ClassJobLevel,
  bool IsPvP=false,bool IsPlayerAction=true,bool IsRoleAction=false,bool AffectsPosition=false,bool CanTargetHostile=true,
  bool CanTargetSelf=false,bool CanTargetParty=false,bool CanTargetAlliance=false,bool CanTargetAlly=false,bool TargetArea=false,int CastType=1,int EffectRange=0);
}
namespace FFXIVClientStructs.FFXIV.Client.Game.UI
{
 public unsafe struct UIState{public static bool Present=true,Unlocked=true;private static UIState* state=(UIState*)System.Runtime.InteropServices.NativeMemory.AllocZeroed(1);public static UIState* Instance()=>Present?state:null;public bool IsUnlockLinkUnlockedOrQuestCompleted(uint _) => Unlocked;}
}
namespace FFXIVClientStructs.FFXIV.Client.Game
{
 public enum ActionType{Action}
 public unsafe struct ActionManager
 {
  public bool ActionQueued,Active;public float AnimationLock,Cycle,Elapsed;
  public static Dictionary<uint,int> Cast=new(),Hard=new();public static uint BadMorph,BadRow,Status;
  public uint GetAdjustedActionId(uint r)=>r==BadMorph?1:r;
  public bool IsRecastTimerActive(ActionType kind,uint r)=>Active;
  public float GetRecastTime(ActionType kind,uint r)=>Cycle;
  public float GetRecastTimeElapsed(ActionType kind,uint r)=>Elapsed;
  public static int GetAdjustedCastTime(ActionType kind,uint row,bool applyProcs=true)=>(applyProcs?Cast:Hard).GetValueOrDefault(row,3000);
  public uint GetActionStatus(ActionType kind,uint row,ulong target)=>row==BadRow?1:Status;
 }
}
namespace Xaiver.Dalamud
{
 public class Actor:IPlayerCharacter
 {
  public byte Level{get;set;}=100;public uint EntityId{get;set;}=4;public ulong GameObjectId{get;set;}=1;public nint Address{get;set;}=1;public uint CurrentHp{get;set;}=10;public uint CurrentMp{get;set;}=10000;public bool IsCasting{get;set;}public bool IsDead{get;set;}public Lumina.Excel.Sheets.RowRef ClassJob{get;set;}=new(25);public List<Status> StatusList{get;}=new();
 }
 public class Enemy:IBattleNpc {public ulong GameObjectId{get;set;}=2;public nint Address{get;set;}=2;public uint CurrentHp{get;set;}=10;public bool IsDead{get;set;}public bool IsTargetable{get;set;}=true;public bool CanDamage=true;}
 public class Condition {public bool Combat=true;public bool this[ConditionFlag _]=>Combat;}
 public class Client{public bool IsLoggedIn=true,IsPvP;}
 public class Objects {public IPlayerCharacter? LocalPlayer;public object? Observed;public object? SearchById(ulong i)=>Observed;}
 public class Targets{public object? Target;}
 public class Timeline{public bool IsArmed,Active;}
 public class GaugeReader{public BLMGauge Gauge=new();public T Get<T>()=>(T)(object)Gauge;}
 public class Sheet{public Dictionary<uint,NativeAction> Rows=new();public bool TryGetRow(uint row,out NativeAction value)=>Rows.TryGetValue(row,out value);}
 public class Data{public Sheet Sheet=new();public Sheet GetExcelSheet<T>()=>Sheet;}
 public static unsafe class Plugin
 {
  public static bool IsTraining,IsTeachingProbe,Transitioning,ViewingCutscene,Waiting;public static HashSet<uint> Disabled=new();public static float GcdQueueAheadSeconds=.5f;
  public static Condition Condition=new();public static Client ClientState=new(); public static Objects ObjectTable=new();public static Targets TargetManager=new();public static Timeline TimelinePlayback=new(),TimelineExecutor=new();public static Data DataManager=new();public static GaugeReader JobGauges=new();
  public static bool WaitingForActionConfirmation(ActionManager* m,long now)=>Waiting;public static bool AllowsSkill(uint row)=>!Disabled.Contains(row);
 }
 public static class XaiverPveTarget{public static bool CanDamage(IBattleNpc t)=>t is Enemy{CanDamage:true,IsTargetable:true,CurrentHp:>0,IsDead:false};}
 public static class XaiverOffensiveAoeGuard{public static bool Allow=true;public static ulong Aim;public static ulong ResolveTarget(uint r,ulong t)=>Aim!=0?Aim:t;public static bool SubmissionAllowed(uint r,ulong t)=>Allow;}
 public static class XaiverNativeHostileRange{public static bool Allow=true;public static bool Allows(uint r,ulong t)=>Allow;}
 public static unsafe class XaiverOrdinaryGcdQueue{public static bool Active,Allow=true;public static bool Ready(ActionManager* m,uint row,ulong target)=>Allow&&m->GetActionStatus(ActionType.Action,row,target)==0;}
 public static class UiZhTw{public static string Label(string s)=>s;}
}
