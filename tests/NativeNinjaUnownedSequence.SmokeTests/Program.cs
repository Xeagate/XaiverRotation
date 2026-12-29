using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Game.ClientState.Objects.Types;
using FFXIVClientStructs.FFXIV.Client.Game;
using Xaiver.Dalamud;
using XaiverRotation.Engine;

static void Check(bool result,string label){if(!result)throw new Exception(label);}
var actor = new Actor();
bool Active()=>XaiverManualPositionalPreview.HasActiveNinjaMudraOrTenChiJin(actor);
void Neutral(){actor.StatusList.Clear();ActionManager.Rows.Clear();ActionManager.Available=true;}
foreach(byte level in new byte[]{1,29,30,35,45,70,100})
{
    actor.Level=level; Neutral(); Check(!Active(),$"normal/locked sequence level {level}");
}
actor.Level=30; actor.StatusList.Add(new(496,actor.EntityId,5)); Check(Active(),"manual Ten native owned status");
actor.StatusList.Clear();actor.StatusList.Add(new(496,999,5)); Check(!Active(),"other source ignored");
Neutral(); actor.StatusList.Add(new(496,actor.EntityId,float.NaN));Check(!Active(),"invalid time");
Neutral(); actor.StatusList.Add(new(496,actor.EntityId,0));Check(!Active(),"expired/cancelled");
foreach(uint row in new uint[]{2265,2266,2267,2268,2269,2270,2271,2272,16491,16492})
{
    Neutral();ActionManager.Rows[2260]=row;Check(Active(),$"native result only {row}");
}
Neutral();ActionManager.Rows[2259]=18882;Check(!Active(),"mere uncommitted Kassatsu input is not an active channel");
Neutral();ActionManager.Rows[2260]=999999;Check(!Active(),"unknown morph is not positive evidence");
Neutral(); actor.Level=70;actor.StatusList.Add(new(XaiverNinjaTenChiJin.ActiveStatus,actor.EntityId,1));Check(Active(),"active TCJ own status");
Neutral();ActionManager.Rows[2261]=18874;Check(Active(),"TCJ morphology before status");
Neutral();ActionManager.Rows[2263]=18879;Check(Active(),"TCJ third morphology before status");
Neutral();ActionManager.Available=false;Check(!Active(),"unavailable manager no invented channel");actor.StatusList.Add(new(496,actor.EntityId,4));Check(Active(),"confirmed status survives unreadable manager");
foreach(uint other in new uint[]{19,20,21,22,23,24,25,27,28,31,32,33,34,35,37,38,39,40,41,42})
{
    actor.ClassJob=new(other);Check(!Active(),$"other job {other} unaffected by coincidental status");
}
actor.ClassJob=new(30);Neutral();Check(!Active(),"after cancellation no sticky hold");
Console.WriteLine("PASS: actual shared native Ninja sequence sensor: low sync, status source/time, mudra/result and rabbit morphology, TCJ gaps, unknown/unavailable, all 20 other jobs, immediate cancellation.");
