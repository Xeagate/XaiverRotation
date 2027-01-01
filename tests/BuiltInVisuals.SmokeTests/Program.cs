// Combined candidate smoke tests. Original state/scene/placement sources linked directly.
using System.Numerics;
using Xaiver.Dalamud;
using Xaiver.VisualCompanions;
using DebuffBand;
using DebuffBand.Reading;
using CountdownFlare.Reading;
using CountdownFlare.Drawing;
using System.Text.Json;

int n=0;
void Need(bool ok,string label){n++;if(!ok)throw new Exception(label);}
bool Read(bool master=true,bool logged=true,bool pvp=false,bool gpose=false,bool changing=false,bool cut=false,bool alive=true,bool training=false)
    =>BuiltInVisualGate.CanRead(master,logged,pvp,gpose,changing,cut,alive,training);
bool Edit(bool master=true,bool logged=true,bool pvp=false,bool gpose=false,bool changing=false,bool cut=false,bool alive=true,bool combat=false)
    =>BuiltInVisualGate.CanEdit(master,logged,pvp,gpose,changing,cut,alive,combat);
Need(Read(),"normal read");
Need(!Read(master:false),"default disabled");
Need(!Read(logged:false),"logout");
Need(!Read(pvp:true),"PvP");
Need(!Read(gpose:true),"gpose");
Need(!Read(changing:true),"transition");
Need(!Read(cut:true),"cutscene");
Need(!Read(alive:false),"dead");
Need(!Read(training:true),"training is not live");
Need(Edit(),"peace edit");
Need(!Edit(combat:true),"combat edit denied");
Need(!Edit(master:false)&&!Edit(logged:false)&&!Edit(pvp:true)&&!Edit(gpose:true)&&!Edit(changing:true)&&!Edit(cut:true)&&!Edit(alive:false),"all unsafe edit gates");
Need(BuiltInVisualGate.Fresh(1000,1500),"500ms lease");
Need(!BuiltInVisualGate.Fresh(1000,1501)&&!BuiltInVisualGate.Fresh(1000,999)&&!BuiltInVisualGate.Fresh(0,1000),"stale/future/empty frame off");
Need(BuiltInVisualGate.CanCover(true,true,true,true,false,true,0f),"actual rendered START can cover");
Need(!BuiltInVisualGate.CanCover(false,true,true,true,false,true,1f),"atlas ready without vertices never covers");
Need(!BuiltInVisualGate.CanCover(true,true,true,true,true,true,1f),"cancel immediately releases numeric cover");
Need(!BuiltInVisualGate.CanCover(true,true,true,true,false,false,0f),"disabled START never hides original");
Need(!BuiltInVisualGate.CanCover(true,true,false,true,false,true,1f),"no consent never covers");
Need(!BuiltInVisualGate.CanCover(true,true,true,false,false,true,1f),"unsafe/inactive frame never covers");
Need(!BuiltInVisualGate.CanCover(true,false,true,true,false,true,1f),"no scene never covers");
var pos=new BuiltInVisualPosition();
var saved=new Dictionary<BuiltInVisualLane,Vector2>{{BuiltInVisualLane.Debuff,new(.66f,.42f)},{BuiltInVisualLane.Timeline,new(.66f,.82f)},{BuiltInVisualLane.Countdown,new(.5f,.5f)}};
foreach(var lane in saved.Keys.ToArray()){
 var before=saved[lane];
 Need(!pos.Begin(lane,before,false),"unsafe start "+lane);
 Need(pos.Begin(lane,before,true),"start "+lane);
 Need(!pos.Begin(BuiltInVisualLane.Countdown,new(.1f),true),"one active preview");
 pos.Move(new(1000,1000),new(100,100),new(1000,1000),true);
 Need(pos.Draft==new Vector2(.9f,.9f)&&saved[lane]==before,"clamp without mutating saved "+lane);
 pos.Move(new(float.NaN,0),new(100,100),new(1000,1000),true);
 Need(pos.Draft==new Vector2(.9f,.9f),"invalid drag ignored");
 pos.Reset(before,true);Need(pos.Draft==before,"reset draft");
 pos.Move(new(20,10),new(10),new(1000),true);var candidate=pos.Draft;
 Need(!pos.Commit((_,_)=>false,true)&&pos.Active&&saved[lane]==before,"failed save leaves saved");
 Need(pos.Commit((k,p)=>{saved[k]=p;return true;},true)&&!pos.Active&&saved[lane]==candidate,"commit lane");
 Need(pos.Begin(lane,candidate,true),"second draft");
 pos.Move(new(40,30),new(5),new(1000),true);
 Need(!pos.Check(false)&&!pos.Active&&saved[lane]==candidate,"unsafe scope rolls back draft");
}
Need(saved.Values.Distinct().Count()==3,"independent lane positions");
var countGate=new BuiltInCountdownGate();
Need(countGate.Accept(true),"new native countdown accepted");
countGate.Unsafe();
Need(!countGate.Accept(true)&&countGate.Blocked,"old active countdown blocked after death");
Need(!countGate.Accept(true),"old active remains blocked");
Need(!countGate.Accept(false)&&!countGate.Blocked,"inactive arms fresh countdown");
Need(countGate.Accept(true),"new countdown after death");
// Actual display gate + original CountTracker + existing native party evidence policy.
var displayEvidence=new XaiverRotation.Engine.XaiverVisualCountdownEvidence();
var displayCount=new CountTracker();
var displayGate=new BuiltInCountdownGate();
bool Feed(bool available,bool active,bool showing,uint addon,uint initiator,float left,float before,long now)
{
    var native=displayEvidence.Read(available,active,showing,addon,initiator,left,before,now);
    if(!native.Available||!displayGate.Accept(native.NativeBusy)){displayCount.Clear();return false;}
    var sample=new SeenCount(native.Active,native.Left,native.Before,native.Showing);
    displayCount.Update(sample,now);
    return displayCount.Phase==CountPhase.Counting;
}
Need(Feed(true,false,true,10,20,10,10.1f,30000),"party native non-Active reaches original tracker");
Need(Feed(true,false,true,10,20,9.9f,10.1f,30100),"party still counting");
displayGate.Unsafe(); displayEvidence.Reset();
Need(!Feed(false,false,false,0,0,0,0,30200)&&displayGate.Blocked,"missing native not idle");
Need(!Feed(true,false,true,10,20,9.8f,129,30300)&&displayGate.Blocked,"unproven visible not idle");
Need(!Feed(true,false,true,10,20,9.7f,129,30400)&&displayGate.Blocked,"old visible decreasing blocked");
Need(!Feed(true,false,false,0,0,0,0,30500)&&!displayGate.Blocked,"genuine idle re-arms");
Need(Feed(true,false,true,11,20,20,20.1f,30600),"fresh party countdown accepted");
var c=new CountTracker();
Need(c.Update(new(true,10,0,true),1000)&&c.Phase==CountPhase.Counting,"count starts");
c.Update(new(true,5,10,true),6000); Need(Math.Abs(c.LeftAt(6000)-5)<.01,"decrement");
Need(c.Update(new(false,0,5,false),6500)&&c.Phase==CountPhase.Cancelled,"cancel before zero");
Need(Scene.At(10,c.LeftAt(6500),new(10,1,false,true),300) is null,"cancel fade expires");
c.Clear();Need(c.Phase==CountPhase.Idle,"cancel clear");
c.Update(new(true,10,0,true),7000);
Need(c.Update(new(false,0,.1f,false),16950)&&c.Phase==CountPhase.Started,"zero natural end");
Need(Scene.At(10,0,new(10,1,false,true)) is {IsStart:true},"START visible");
Need(Scene.At(10,-1.9f,new(10,1,false,true)) is null,"START expires");
Need(Scene.At(10,-.31f,new(10,1,false,false)) is null,"START disabled fade");
c.Clear();Need(c.Phase==CountPhase.Idle&&c.LeftAt(20000)==0,"death clear");
var rows=new TimelineCueRows();
var row=new VisualCue("phase1","機制","時間",7535,4500);
var f=new VisualFrame(1,1000,false,true,true,[row]);
rows.Update(f,1000,_=>42);
Need(rows.Rows.Count==1&&rows.Find(rows.Rows[0].Id)?.Name.StartsWith("時間軸｜")==true,"synthetic timeline not real status");
rows.Update(f with{Tick=1100,Cues=[row with{Key="phase2",Title="下一階段"}]},1100,_=>0);
Need(rows.Rows.Count==1&&rows.Find(rows.Rows[0].Id)?.Name.Contains("下一階段")==true,"phase transition removes prior cue");
rows.Update(VisualFrame.Off,1200,_=>0);Need(rows.Rows.Count==0,"unsafe/death clears timeline");
var live=new DebuffTracker(640);live.Update([new(18,2,5,0,0)],1000);
Need(live.Rows.Count==1&&rows.Rows.Count==0,"real status tracker independent");
live.Clear();Need(live.Rows.Count==0,"death clears native rows");
var ds=new DebuffBand.Settings{TimelineX=float.NaN,TimelineY=.3f};ds.Repair();
Need(ds.TimelineX is null&&ds.TimelineY is null,"repair rejects malformed position");
Need(TimelineLanePlacement.Saved(ds)==new Vector2(.66f,.82f),"opposite timeline default");
Need(VisualFrame.Read(JsonSerializer.Serialize(f),1501)==VisualFrame.Off,"legacy stale frame rejected");
Console.WriteLine($"PASS {n} built-in visual gate, independent drag/reset/save/cancel, original countdown scene and phase/death tests");
