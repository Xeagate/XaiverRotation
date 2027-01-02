using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.Objects.SubKinds;
using FFXIVClientStructs.FFXIV.Client.Game;
using Xaiver.Dalamud;
using XaiverRotation.Engine;

static void Check(bool yes,string name){if(!yes)throw new Exception(name);Console.WriteLine("PASS "+name);}
static (MonkPreparation Prep, Actor Actor) Reset(int level=100)
{
    ActionManager.Reset();
    Plugin.Condition.Combat=false; Plugin.Condition.Cutscene=false;
    Plugin.JobGauges.Chakra=0; Plugin.Blocked=0; Plugin.Training=false; Plugin.Waiting=false;
    XaiverTimelineExecutor.Countdown=null;
    return(new MonkPreparation(),new Actor{Level=level});
}
var (prep,actor)=Reset();
Check(prep.TryPrepare(actor,1000,true,true)==MonkPreparation.Result.FormShift,"selected hostile + chakra<5: Form Shift first");
Check(ActionManager.Sent.SequenceEqual(new uint[]{4262}),"exact self-only form send");
actor.StatusList.Add(new(2513));
Check(prep.TryPrepare(actor,3300,true,true)==MonkPreparation.Result.Meditation,"observed Formless Fist then Chakra");
Check(ActionManager.Sent.SequenceEqual(new uint[]{4262,XaiverMonkMeditation.Steeled}),"no duplicate form");
(prep,actor)=Reset();Check(prep.TryPrepare(actor,1000,false,true)==MonkPreparation.Result.Meditation,"no selected hostile or toggle off preserves Chakra");
(prep,actor)=Reset(51);Check(prep.TryPrepare(actor,1000,true,true)==MonkPreparation.Result.Meditation,"unlearned form preserves Chakra");
(prep,actor)=Reset();actor.StatusList.Add(new(110));Check(prep.TryPrepare(actor,1000,true,true)==MonkPreparation.Result.Meditation,"Perfect Balance protects form");
(prep,actor)=Reset();ActionManager.Unready=4262;Check(prep.TryPrepare(actor,1000,true,true)==MonkPreparation.Result.Meditation,"native unavailable form falls back to Chakra");
(prep,actor)=Reset();Plugin.Blocked=4262;Check(prep.TryPrepare(actor,1000,true,true)==MonkPreparation.Result.Meditation,"disabled row preserves Chakra");
(prep,actor)=Reset();ActionManager.Reject=4262;Check(prep.TryPrepare(actor,1000,true,true)==MonkPreparation.Result.Rejected&&ActionManager.Sent.Count==1,"rejected form cannot submit second action");
(prep,actor)=Reset();XaiverTimelineExecutor.Countdown=3000;Check(prep.TryPrepare(actor,1000,true,true)==MonkPreparation.Result.None,"near countdown preserves both gates");
(prep,actor)=Reset();Plugin.Training=true;Check(prep.TryPrepare(actor,1000,true,true)==MonkPreparation.Result.None,"training blocks both");
(prep,actor)=Reset();Plugin.Condition.Combat=true;Check(prep.TryPrepare(actor,1000,true,true)==MonkPreparation.Result.None,"combat blocks preparation");
(prep,actor)=Reset();Plugin.Waiting=true;Check(prep.TryPrepare(actor,1000,true,true)==MonkPreparation.Result.None,"native confirmation blocks");
(prep,actor)=Reset();actor.IsCasting=true;Check(prep.TryPrepare(actor,1000,true,true)==MonkPreparation.Result.None,"casting blocks");
(prep,actor)=Reset();Plugin.JobGauges.Chakra=5;Check(prep.TryPrepare(actor,1000,true,true)==MonkPreparation.Result.FormShift,"full Chakra does not suppress eligible Form Shift");
Console.WriteLine("Actual linked MonkPreparation native mock: 15 assertions pass.");
