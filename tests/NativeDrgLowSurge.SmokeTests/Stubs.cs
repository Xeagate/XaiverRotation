using System.Numerics;
using XaiverRotation.Engine;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Game.ClientState.Objects.Types;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Game.ClientState.Conditions;
using FFXIVClientStructs.FFXIV.Client.Game;
using NativeAction=Lumina.Excel.Sheets.Action;
namespace Dalamud.Game.ClientState.Conditions {public enum ConditionFlag {InCombat}}
namespace Dalamud.Game.ClientState.Objects.Enums {[Flags] public enum StatusFlags {None=0,InCombat=1,IsCasting=2}}
namespace Dalamud.Game.ClientState.Objects.Types
{
 public record Status(uint SourceId,uint StatusId,float RemainingTime);
 public interface IActor {ulong GameObjectId{get;} uint CurrentHp{get;} Vector3 Position{get;} StatusFlags StatusFlags{get;}}
 public interface IBattleNpc:IActor {float HitboxRadius{get;}}
}
namespace Dalamud.Game.ClientState.Objects.SubKinds
{
 public interface IPlayerCharacter:IActor {uint Level{get;} uint EntityId{get;} Lumina.Excel.Sheets.RowRef ClassJob{get;} List<Status> StatusList{get;}}
}
namespace Lumina.Excel.Sheets
{
 public record struct RowRef(uint RowId);
 public record struct Action(uint RowId,string Name,RowRef ClassJob,RowRef ClassJobCategory,RowRef UnlockLink,
  RowRef ActionCategory,uint ClassJobLevel,bool IsPvP,bool IsRoleAction,bool IsPlayerAction,bool AffectsPosition,
  bool CanTargetSelf,bool CanTargetHostile,int Range,int Cast100ms,int CastType,int EffectRange,
  int CooldownGroup,int AdditionalCooldownGroup,RowRef ActionCombo,int Recast100ms,int MaxCharges,int PrimaryCostValue);
}
namespace FFXIVClientStructs.FFXIV.Client.Game
{
 public enum ActionType{Action}
 public struct ComboState{public float Timer;public uint Action;}
 public unsafe struct ActionManager
 {
  public bool ActionQueued;public float AnimationLock;public ComboState Combo;
  public static uint LifeMorph,VorpalMorph,StarterMorph,LifeStatus,VorpalStatus,Max,Charges,Attempts,Last;
  public static bool GcdActive,LifeCooling,Reject;public static float Cycle,Elapsed;
  public static int ClockGroup,VorpalGroup,LifeGroup;
  public static Action? BeforeLifeStatus;
  public uint GetAdjustedActionId(uint a)=>a switch{83=>LifeMorph,78=>VorpalMorph,75=>StarterMorph,_=>a};
  public bool IsRecastTimerActive(ActionType t,uint a)=>a==83?LifeCooling:GcdActive;
  public float GetRecastTime(ActionType t,uint a)=>Cycle;
  public float GetRecastTimeElapsed(ActionType t,uint a)=>Elapsed;
  public int GetRecastGroup(int t,uint a)=>a==75?ClockGroup:a==78?VorpalGroup:LifeGroup;
  public static uint GetMaxCharges(uint a,uint level)=>Max;
  public uint GetCurrentCharges(uint a)=>Charges;
  public uint GetActionStatus(ActionType t,uint a,ulong target,bool recast=true)
  {
   if(a==83){BeforeLifeStatus?.Invoke();return LifeStatus;}
   return VorpalStatus;
  }
  public bool UseAction(ActionType t,uint a,ulong target){Attempts++;Last=a;if(Reject)return false;Charges--;return true;}
 }
}
namespace Xaiver.Dalamud
{
 public class Actor:IPlayerCharacter
 {
   public uint Level{get;set;}=6;public ulong GameObjectId{get;set;}=1;public uint EntityId{get;set;}=4;
   public uint CurrentHp{get;set;}=10;public Vector3 Position{get;set;}public StatusFlags StatusFlags{get;set;}
   public Lumina.Excel.Sheets.RowRef ClassJob{get;set;}=new(22);public List<Status> StatusList{get;}=new();
 }
 public class Enemy:IBattleNpc
 {
  public ulong GameObjectId{get;set;}=2;public uint CurrentHp{get;set;}=10;public Vector3 Position{get;set;}=new(2,0,0);
  public StatusFlags StatusFlags{get;set;}=StatusFlags.InCombat;public float HitboxRadius{get;set;} public bool Hostile=true;
 }
 public class Condition{public bool Combat=true;public bool this[ConditionFlag f]=>Combat;}
 public class Objects{public IPlayerCharacter? LocalPlayer;}
 public class Targets{public object? Target;}
 public class Timeline{public bool IsArmed,Active;}
 public class Sheet{public Dictionary<uint,NativeAction> Rows=new();public bool TryGetRow(uint row,out NativeAction v)=>Rows.TryGetValue(row,out v);}
 public class Data{public Sheet Sheet=new();public Sheet GetExcelSheet<T>()=>Sheet;}
 public static unsafe class Plugin
 {
  public static bool IsTraining,Waiting,Allow=true;public static HashSet<uint> Disabled=new();
  public static Condition Condition=new();public static Objects ObjectTable=new();public static Targets TargetManager=new();
  public static Timeline TimelinePlayback=new(),TimelineExecutor=new();public static Data DataManager=new();
  public static bool WaitingForActionConfirmation(ActionManager* m,long now)=>Waiting;
  public static bool AllowsSkill(uint a,uint b)=>Allow&&!Disabled.Contains(a)&&!Disabled.Contains(b);
 }
 public static class XaiverPveTarget{public static bool CanDamage(IBattleNpc t)=>t is Enemy{Hostile:true,CurrentHp:>0};}
 public static class XaiverNativeHostileRange{public static bool Allow=true;public static bool Allows(uint row,ulong target)=>Allow;}
 public static class UiZhTw{public static string Label(string s)=>s;}
}
