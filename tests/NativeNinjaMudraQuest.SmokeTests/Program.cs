using FFXIVClientStructs.FFXIV.Client.Game.UI;
using Xaiver.Dalamud;
using XaiverRotation.Engine;
using GameAction = Lumina.Excel.Sheets.Action;

var rows = new Dictionary<string,uint> { ["Ninjutsu"]=2260,["Ten"]=2259,["Chi"]=2261,["Jin"]=2263,["Fuma Shuriken"]=2265,["Raiton"]=2267,["Katon"]=2266,["Suiton"]=2271,["Huton"]=2269,["Hyosho Ranryu"]=16492,["Goka Mekkyaku"]=16491 };
foreach (var (name,row) in rows)
    Plugin.Sheet.Rows[row] = new(row,name switch {"Ten" or "Ninjutsu" or "Fuma Shuriken"=>30,"Chi" or "Raiton" or "Katon"=>35,"Jin" or "Suiton" or "Huton"=>45,_=>76}, name);
void Check(bool actual,string name){if(!actual)throw new Exception(name);}
bool Learned(byte level,XaiverMudraRoute route)=>XaiverNinjaMudraQuestNative.RouteLearned(level,rows,route);
Check(!Learned(29,XaiverMudraRoute.Fuma),"level29 not learned");
Check(!Learned(70,XaiverMudraRoute.Fuma),"even high level cannot invent Ten quest");
UIState.Unlocked.Add(65748);
Check(Learned(30,XaiverMudraRoute.Fuma),"Ten quest Fuma valid");
Check(Learned(70,XaiverMudraRoute.Fuma),"Fuma remains legal fallback when Chi locked");
Check(!Learned(70,XaiverMudraRoute.Raiton)&&!Learned(70,XaiverMudraRoute.Katon),"Ten-only cannot commit two-mudra route even with zero links");
UIState.Unlocked.Add(65750);
Check(!Learned(34,XaiverMudraRoute.Raiton),"level34 despite quest");
Check(Learned(35,XaiverMudraRoute.Raiton)&&Learned(35,XaiverMudraRoute.Katon),"two learned inputs");
Check(!Learned(70,XaiverMudraRoute.Suiton)&&!Learned(70,XaiverMudraRoute.Huton),"Jin still locked");
UIState.Unlocked.Add(65768);
Check(Learned(45,XaiverMudraRoute.Suiton)&&Learned(45,XaiverMudraRoute.Huton),"all three input quests");
Check(!Learned(75,XaiverMudraRoute.Goka)&&!Learned(75,XaiverMudraRoute.Hyosho),"enhanced result level");
Check(Learned(76,XaiverMudraRoute.Goka)&&Learned(76,XaiverMudraRoute.Hyosho),"enhanced learned result");
Plugin.Sheet.Rows[2267]=new(2267,35,"Raiton",new(43210));
Check(!Learned(70,XaiverMudraRoute.Raiton),"independent native result unlock link not learned");
UIState.Unlocked.Add(43210);Check(Learned(70,XaiverMudraRoute.Raiton),"result unlock link confirmed");
UIState.Available=false;Check(!Learned(70,XaiverMudraRoute.Fuma),"unreadable UIState fails closed"); UIState.Available=true;
Plugin.Sheet.Rows[2261]=new(2261,35,"Not Chi");Check(!Learned(70,XaiverMudraRoute.Raiton),"exact action identity mismatch");
Plugin.Sheet.Rows[2261]=new(2261,35,"Chi",default,true);Check(!Learned(70,XaiverMudraRoute.Raiton),"PvP row invalid");
Plugin.Sheet.Rows[2261]=new(2261,35,"Chi");rows["Chi"]=18806;Plugin.Sheet.Rows[18806]=new(18806,35,"Chi");Check(!Learned(70,XaiverMudraRoute.Raiton),"unintended adjusted input cannot stand for canonical input");
rows["Bunshin"]=16493; Plugin.Sheet.Rows[16493]=new(16493,80,"Bunshin",new(1234));
Check(!XaiverNinjaMudraQuestNative.BunshinLearned(79,rows),"Bunshin level sync");
Check(!XaiverNinjaMudraQuestNative.BunshinLearned(80,rows),"Bunshin unlock unverified");
UIState.Unlocked.Add(1234);
Check(XaiverNinjaMudraQuestNative.BunshinLearned(80,rows),"Bunshin learned exact row");
UIState.Available=false; Check(!XaiverNinjaMudraQuestNative.BunshinLearned(100,rows),"Bunshin unknown UI state"); UIState.Available=true;
Plugin.Sheet.Rows[16493]=new(16493,80,"Not Bunshin");
Check(!XaiverNinjaMudraQuestNative.BunshinLearned(100,rows),"Bunshin wrong name");
Plugin.Sheet.Rows[16493]=new(16493,80,"Bunshin",default,true);
Check(!XaiverNinjaMudraQuestNative.BunshinLearned(100,rows),"Bunshin PVP");
Plugin.Sheet.Rows[16493]=new(16493,80,"Bunshin");
Check(XaiverNinjaMudraQuestNative.BunshinLearned(100,rows),"Bunshin no quest link");
rows["Bunshin"]=99999;
Check(!XaiverNinjaMudraQuestNative.BunshinLearned(100,rows),"Bunshin wrong id");
Console.WriteLine("PASS: actual native Ninja quest route preflight, Ten/Chi/Jin at 30/35/45/70, Fuma fallback, enhanced result, identity, native additional unlock link and missing evidence.");

namespace Lumina.Excel.Sheets
{
    public readonly record struct Unlock(uint RowId);
    public readonly record struct Action(uint RowId,byte ClassJobLevel,string Name, Unlock UnlockLink=default,bool IsPvP=false);
}
namespace FFXIVClientStructs.FFXIV.Client.Game.UI
{
    public unsafe struct UIState
    {
        public static bool Available=true;
        private static readonly UIState* State=(UIState*)System.Runtime.InteropServices.NativeMemory.Alloc(1);
        public static readonly HashSet<uint> Unlocked=new();
        public static UIState* Instance()=>Available?State:null;
        public bool IsUnlockLinkUnlockedOrQuestCompleted(uint row)=>Unlocked.Contains(row);
    }
}
namespace Xaiver.Dalamud
{
    internal sealed class ActionSheet
    {
        internal readonly Dictionary<uint,GameAction> Rows=new();
        internal bool TryGetRow(uint id,out GameAction action)=>Rows.TryGetValue(id,out action);
    }
    internal sealed class Data { internal ActionSheet GetExcelSheet<T>()=>Plugin.Sheet; }
    internal static class Plugin { internal static readonly ActionSheet Sheet=new(); internal static readonly Data DataManager=new(); }
    internal static class XaiverLocalActionRows { internal static string Key(GameAction action)=>action.Name; }
}
