using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Game.ClientState.Objects.Types;

namespace Dalamud.Game.ClientState.Conditions {public enum ConditionFlag { InCombat,Unconscious }}
namespace Dalamud.Game.ClientState.Objects.Enums {[Flags] public enum StatusFlags { None, InCombat=1 }}
namespace Dalamud.Game.ClientState.Objects.SubKinds
{
 public interface IPlayerCharacter {ulong GameObjectId{get;} uint CurrentHp{get;} Job ClassJob{get;}}
 public record struct Job(uint RowId);
 public sealed class Player:IPlayerCharacter { public ulong GameObjectId{get;set;}=10; public uint CurrentHp{get;set;}=100; public Job ClassJob{get;set;}=new(32); }
}
namespace Dalamud.Game.ClientState.Objects.Types
{
 public interface IBattleNpc {ulong GameObjectId{get;} uint CurrentHp{get;} uint MaxHp{get;} uint NameId{get;} uint BaseId{get;} nint Address{get;} bool IsTargetable{get;} StatusFlags StatusFlags{get;}}
 public sealed class Enemy:IBattleNpc
 {
  public ulong GameObjectId{get;set;}=101;
  public uint CurrentHp{get;set;}=100;
  public uint MaxHp{get;set;}=100;
  public uint NameId{get;set;}=1482;
  public uint BaseId{get;set;}=123;
  public nint Address{get;set;}=100;
  public bool IsTargetable{get;set;}=true;
  public StatusFlags StatusFlags{get;set;}=StatusFlags.InCombat;
  public bool Attackable{get;set;}=true;
 }
}
namespace Lumina.Excel.Sheets { public record struct BNpcName(uint RowId); }
namespace Xaiver.Dalamud
{
 internal static class Plugin
 {
  internal static bool IsTraining,Transitioning,ViewingCutscene;
  internal static Client ClientState=new();
  internal static Objects ObjectTable=new();
  internal static Targets TargetManager=new();
  internal static Data DataManager=new();
  internal static Dictionary<ConditionFlag,bool> Condition=new(){{ConditionFlag.InCombat,true},{ConditionFlag.Unconscious,false}};
 }
 internal sealed class Client {public bool IsLoggedIn=true,IsPvP;public uint TerritoryType=733;}
 internal sealed class Objects:List<IBattleNpc>
 {
  public IPlayerCharacter? LocalPlayer;
  public IBattleNpc? SearchById(ulong id)=>this.FirstOrDefault(x=>x.GameObjectId==id);
 }
 internal sealed class Targets{public object? Target;}
 internal sealed class Data
 {
  public bool Known=true;
  public Data GetExcelSheet<T>()=>this;
  public bool TryGetRow(uint id,out Lumina.Excel.Sheets.BNpcName row){row=new(id);return Known && id is 1482 or 2612;}
 }
 internal static class XaiverPveTarget{internal static bool CanDamage(IBattleNpc enemy)=>enemy is Enemy {Attackable:true,IsTargetable:true,CurrentHp:>0};}
}
