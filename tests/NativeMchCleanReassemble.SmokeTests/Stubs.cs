using System.Numerics;
using XaiverRotation.Engine;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Game.ClientState.Objects.Types;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.JobGauge.Types;
using FFXIVClientStructs.FFXIV.Client.Game;
using NativeAction=Lumina.Excel.Sheets.Action;
namespace Dalamud.Game.ClientState.Conditions {public enum ConditionFlag { InCombat }}
namespace Dalamud.Game.ClientState.Objects.Enums {[Flags] public enum StatusFlags {None=0,InCombat=1,IsCasting=2}}
namespace Dalamud.Game.ClientState.Objects.Types
{
 public record Status(uint SourceId,uint StatusId,float RemainingTime);
 public interface IActor {ulong GameObjectId{get;} nint Address{get;} uint CurrentHp{get;} Vector3 Position{get;} StatusFlags StatusFlags{get;}}
 public interface IBattleNpc:IActor {float HitboxRadius{get;} bool IsTargetable{get;}}
}
namespace Dalamud.Game.ClientState.Objects.SubKinds
{
 public interface IPlayerCharacter:IActor {uint Level{get;} uint EntityId{get;} Lumina.Excel.Sheets.RowRef ClassJob{get;} List<Status> StatusList{get;}}
}
namespace Dalamud.Game.ClientState.JobGauge.Types {public sealed class MCHGauge {public int Heat=50;public int Battery=50;public bool IsOverheated;}}
namespace Lumina.Excel.Sheets
{
 public record struct RowRef(uint RowId);
 public record struct Action(uint RowId,string Name,RowRef ClassJob,RowRef ClassJobCategory,RowRef UnlockLink,
  RowRef ActionCategory,uint ClassJobLevel,bool IsPvP,bool IsRoleAction,bool AffectsPosition,bool IsPlayerAction,
  bool CanTargetSelf,bool CanTargetHostile,int PrimaryCostType,int PrimaryCostValue,int Recast100ms,
  int Cast100ms,int CastType,int Range,int EffectRange,int CooldownGroup,int AdditionalCooldownGroup);
}
namespace FFXIVClientStructs.FFXIV.Client.Game.UI
{
 public unsafe struct UIState {
  public static bool Present=true,Unlocked=true;
  private static UIState* state=(UIState*)System.Runtime.InteropServices.NativeMemory.AllocZeroed(1);
  public static UIState* Instance()=>Present?state:null;
  public bool IsUnlockLinkUnlockedOrQuestCompleted(uint a)=>Unlocked&&a==67246;
 }
}
namespace FFXIVClientStructs.FFXIV.Client.Game
{
 public enum ActionType{Action}
 public struct ComboState{public float Timer;public uint Action;}
 public unsafe struct ActionManager
 {
  public bool ActionQueued;public float AnimationLock;public ComboState Combo;
  public static uint Adjusted,NextMorph,NextStatus,HyperStatus,Attempts,Last,LastPreview;public static uint DrillStatus=1;public static uint DrillMorph=16498;
  public static bool GcdActive,HyperActive,Reject;public static float Cycle,Elapsed;
  public static int ClockGroup,HotGroup,AdditionalGroup,NextGroup;
  public static Action? BeforeStatus;
  public uint GetAdjustedActionId(uint a)=>a==16498?DrillMorph:a==17209?Adjusted:(a==2873&&NextMorph!=0?NextMorph:a);
  public bool IsRecastTimerActive(ActionType t,uint a)=>a==17209?HyperActive:GcdActive;
  public float GetRecastTime(ActionType t,uint a)=>Cycle;
  public float GetRecastTimeElapsed(ActionType t,uint a)=>Elapsed;
  public int GetRecastGroup(int t,uint a)=>a==2866?ClockGroup:a==2872?HotGroup:NextGroup;
  public int GetAdditionalRecastGroup(ActionType t,uint a)=>AdditionalGroup;
  public uint GetActionStatus(ActionType t,uint a,ulong target,bool recast=true)
  {
   if(a==16498)return DrillStatus;
   if(a==17209){BeforeStatus?.Invoke();return HyperStatus;}
   LastPreview=a;return NextStatus;
  }
  public bool UseAction(ActionType t,uint a,ulong target){Attempts++;Last=a;if(Reject)return false;Xaiver.Dalamud.Plugin.JobGauges.Gauge.Heat-=50;return true;}
 }
}
namespace Xaiver.Dalamud
{
 public class Actor:IPlayerCharacter
 {
   public nint Address{get;set;}=1; public uint Level{get;set;}=30;public ulong GameObjectId{get;set;}=1;public uint EntityId{get;set;}=4;
   public uint CurrentHp{get;set;}=10;public Vector3 Position{get;set;} public StatusFlags StatusFlags{get;set;}
   public Lumina.Excel.Sheets.RowRef ClassJob{get;set;}=new(31);public List<Status> StatusList{get;}=new();
 }
 public class Enemy:IBattleNpc
 {
  public nint Address{get;set;}=2;public bool IsTargetable{get;set;}=true;public ulong GameObjectId{get;set;}=2;public uint CurrentHp{get;set;}=10;public Vector3 Position{get;set;}=new(15,0,0);
  public StatusFlags StatusFlags{get;set;}=StatusFlags.InCombat;public float HitboxRadius{get;set;} public bool Hostile=true;
 }
 public class Condition{public bool Combat=true;public bool this[ConditionFlag f]=>Combat;}
 public class Objects{public IPlayerCharacter? LocalPlayer;public object? Observed;public object? SearchById(ulong i)=>Observed;}
 public class Targets{public object? Target;}
 public class Timeline{public bool IsArmed,Active;}
 public class GaugeReader{public MCHGauge Gauge=new();public T Get<T>()=>(T)(object)Gauge;}
 public class Sheet{public Dictionary<uint,NativeAction> Rows=new();public bool TryGetRow(uint row,out NativeAction v)=>Rows.TryGetValue(row,out v);}
 public class Data{public Sheet Sheet=new();public Sheet GetExcelSheet<T>()=>Sheet;}
 public static unsafe class Plugin
 {
  public static bool IsTraining,Waiting,Allow=true;public static HashSet<uint> Disabled=new();
  public static Condition Condition=new();public static Objects ObjectTable=new();public static Targets TargetManager=new();
  public static Timeline TimelinePlayback=new(),TimelineExecutor=new();public static Data DataManager=new();public static GaugeReader JobGauges=new();
  public static bool WaitingForActionConfirmation(ActionManager* m,long now)=>Waiting;
  public static bool AllowsSkill(uint a,uint b)=>Allow&&!Disabled.Contains(a)&&!Disabled.Contains(b);
 }
 public static class XaiverPveTarget{public static bool CanDamage(IBattleNpc t)=>t is Enemy{Hostile:true,CurrentHp:>0};}
 public static class XaiverOffensiveAoeGuard{public static bool Allow=true;public static bool SubmissionAllowed(uint row,ulong target)=>Allow;}
 public static class XaiverNativeHostileRange{public static bool Allow=true;public static bool Allows(uint row,ulong target)=>Allow;}
 public static class UiZhTw{public static string Label(string s)=>s;}
}
