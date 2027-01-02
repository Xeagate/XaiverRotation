using System.Numerics;
using XaiverRotation.Engine;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Game.ClientState.Objects.Types;
using FFXIVClientStructs.FFXIV.Client.Game;
using NativeAction=Lumina.Excel.Sheets.Action;
namespace Dalamud.Game.ClientState.Conditions {public enum ConditionFlag { InCombat,Unconscious }}
namespace Dalamud.Game.ClientState.Objects.Enums {[Flags] public enum StatusFlags {None=0,InCombat=1,IsCasting=2,Hostile=4}}
namespace Dalamud.Game.ClientState.Objects.Types
{
 public interface IActor {ulong GameObjectId{get;} uint CurrentHp{get;} nint Address{get;} Vector3 Position{get;} StatusFlags StatusFlags{get;}}
 public interface IBattleNpc:IActor {float HitboxRadius{get;} bool Damageable{get;} uint MaxHp{get;} ulong TargetObjectId{get;}}
 public sealed class Enemy:IBattleNpc { public ulong GameObjectId{get;set;}=2;public uint CurrentHp{get;set;}=100;public nint Address{get;set;}=200; public Vector3 Position{get;set;}=new(9,0,0);public StatusFlags StatusFlags{get;set;}=StatusFlags.InCombat;public float HitboxRadius{get;set;}=1;public bool Damageable{get;set;}=true; public uint MaxHp{get;set;}=100;public ulong TargetObjectId{get;set;} }
}
namespace Dalamud.Game.ClientState.Objects.SubKinds
{
 public interface IPlayerCharacter:IActor {byte Level{get;} bool IsCasting{get;} Lumina.Excel.Sheets.RowRef ClassJob{get;}}
 public sealed class Player:IPlayerCharacter {public ulong GameObjectId{get;set;}=1;public uint CurrentHp{get;set;}=100;public nint Address{get;set;}=100;public Vector3 Position{get;set;}=new(0,0,0);public StatusFlags StatusFlags{get;set;}=StatusFlags.InCombat;public byte Level{get;set;}=70;public bool IsCasting{get;set;} public Lumina.Excel.Sheets.RowRef ClassJob{get;set;}=new(32);}
}
namespace Lumina.Excel.Sheets
{
 public record struct RowRef(uint RowId);
 public record struct Action(uint RowId,string Name,RowRef ClassJob,RowRef ClassJobCategory,RowRef UnlockLink,
  RowRef ActionCategory,uint ClassJobLevel,bool IsPvP,bool IsRoleAction,bool AffectsPosition,bool IsPlayerAction,
  bool CanTargetSelf,bool CanTargetHostile,bool CanTargetParty,bool CanTargetAlliance,bool CanTargetAlly,bool TargetArea,
  int Cast100ms,int CastType,int Range,int EffectRange);
}
namespace FFXIVClientStructs.FFXIV.Client.Game.Object {public struct GameObject{}}
namespace FFXIVClientStructs.FFXIV.Client.Game
{
 public enum ActionType {Action}
 public struct ComboState { public float Timer; }
 public struct RecastGroupDetail { public bool IsActive; }
 public unsafe struct ActionManager
 {
  public bool ActionQueued;public float AnimationLock;public ComboState Combo;public static bool GcdActive,UnmendActive;public static uint Adjusted=3624,NativeStatus,PreviousRange,UnmendRange;
  public static Dictionary<uint,uint> RangeByRow=new();public static float Cycle=2.5f,Elapsed=.7f; public float GetRecastTime(ActionType t,uint row)=>Cycle; public float GetRecastTimeElapsed(ActionType t,uint row)=>Elapsed; public static ulong LastTarget; public static nint LastRangeActor,LastRangeTarget;
  public static Dictionary<uint,uint> AdjustedRows=new();public uint GetAdjustedActionId(uint row)=>AdjustedRows.TryGetValue(row,out var morph)?morph:row==3624?Adjusted:row;
  public bool IsRecastTimerActive(ActionType t,uint row)=>row==3624?UnmendActive:GcdActive;
  public static int Shared=57,Primary=57,Additional=-1; public static bool LastCheckRecast,MissingSpecific; public RecastGroupDetail Detail;
  public static Dictionary<uint,int> PrimaryByRow=new(),AdditionalByRow=new();public int GetRecastGroup(int t,uint row)=>PrimaryByRow.TryGetValue(row,out var recast)?recast:Shared;
  public static int ToolCurrent,ToolMaximum=1;public static uint GetMaxCharges(uint row,uint level)=>(uint)ToolMaximum;public int GetCurrentCharges(uint row)=>ToolCurrent;
  public int GetAdditionalRecastGroup(ActionType t,uint row)=>AdditionalByRow.TryGetValue(row,out var recast)?recast:-1;
  public RecastGroupDetail* GetRecastGroupDetail(int g){if(MissingSpecific)return null;fixed(RecastGroupDetail* p=&Detail)return p;}
  public uint GetActionStatus(ActionType t,uint row,ulong target,bool checkRecastActive=true){LastTarget=target;LastCheckRecast=checkRecastActive;return NativeStatus!=0?NativeStatus:checkRecastActive&&GcdActive&&(GetRecastGroup((int)t,row)==Shared||GetAdditionalRecastGroup(t,row)==Shared)?1u:0u;}
  public static uint GetActionInRangeOrLoS(uint row,Object.GameObject* a,Object.GameObject* b){LastRangeActor=(nint)a;LastRangeTarget=(nint)b;return RangeByRow.TryGetValue(row,out var range)?range:row==3624?UnmendRange:PreviousRange;}
 }
}
namespace Xaiver.Dalamud
{
 internal static class Plugin
 {
  internal static bool IsTraining,IsTeachingProbe,Transitioning,ViewingCutscene,Confirming,SkillAllowed=true;
  internal static float GcdQueueAheadSeconds=.35f; internal static TimelineState TimelinePlayback=new(); internal static ExecutorState TimelineExecutor=new(); internal static PartyMember?[] PartyList=[];
  internal static Dictionary<ConditionFlag,bool> Condition=new(){{ConditionFlag.InCombat,true},{ConditionFlag.Unconscious,false}};
  internal static Client ClientState=new();internal static Objects ObjectTable=new();internal static Targets TargetManager=new();internal static Data DataManager=new();
  internal static int ConfirmationReads;
  internal static unsafe bool WaitingForActionConfirmation(ActionManager* m,long t){ConfirmationReads++;return Confirming;}
  internal static HashSet<uint> DisabledRows=new();internal static bool AllowsSkill(uint row,uint adjusted=0)=>SkillAllowed&&!DisabledRows.Contains(row)&&!DisabledRows.Contains(adjusted);
 }
 internal sealed class TimelineState{public bool IsArmed,IsAutoFollowEnabled;}
 internal sealed class ExecutorState{public bool Active;}
 internal sealed class PartyMember{public IActor? GameObject;}
 internal sealed class Client{public bool IsLoggedIn=true,IsPvP;}
 internal sealed class Objects{ public IPlayerCharacter? LocalPlayer;public IActor? Observed; public IActor? SearchById(ulong id)=>Observed?.GameObjectId==id?Observed:null;}
 internal sealed class Targets{public IActor? Target;}
 internal sealed class Data{public NativeAction Row;public Dictionary<uint,NativeAction> ExtraRows=new();public Data GetExcelSheet<T>()=>this;public bool TryGetRow(uint id,out NativeAction a){if(ExtraRows.TryGetValue(id,out a))return true;a=Row;return id==Row.RowId;}}
 internal static class XaiverTeachingForecast {public static bool Active;}
 internal static class XaiverPveTarget{public static bool CanDamage(IBattleNpc enemy)=>enemy.Damageable&&enemy.CurrentHp>0;public static bool IsTeachingTarget(IBattleNpc enemy)=>enemy.CurrentHp>0;public static bool HasConfirmedInvulnerability(IBattleNpc enemy)=>!enemy.Damageable;}
 internal static class XaiverLocalActionRows{public static string? Key(NativeAction a)=>XaiverPveActionIdentity.Resolve(a.RowId,a.ClassJob.RowId,a.ClassJobCategory.RowId,a.IsPvP,a.IsRoleAction);}
 internal static class XaiverNativeHostileRange{public static bool SelectedPullAllows(uint row,IPlayerCharacter actor,IBattleNpc enemy,uint code)=>code==0;public static bool OrdinaryGcdAllows(uint row,ulong target)=>true;public static unsafe bool Allows(uint row,ulong target)=>Plugin.ObjectTable.SearchById(target) is IBattleNpc other&&ActionManager.GetActionInRangeOrLoS(row,(FFXIVClientStructs.FFXIV.Client.Game.Object.GameObject*)Plugin.ObjectTable.LocalPlayer!.Address,(FFXIVClientStructs.FFXIV.Client.Game.Object.GameObject*)other.Address)==0;}
 internal static class XaiverLiveDiagnostics{public static uint Readiness(uint status,uint row)=>status;}
}

namespace FFXIVClientStructs.FFXIV.Client.Game.UI
{
 public unsafe struct UIState
 {
  private static UIState state;
  public static bool Missing,Locked;
  public static UIState* Instance(){if(Missing)return null;fixed(UIState* ptr=&state)return ptr;}
  public bool IsUnlockLinkUnlockedOrQuestCompleted(uint id)=>!Locked;
 }
}
