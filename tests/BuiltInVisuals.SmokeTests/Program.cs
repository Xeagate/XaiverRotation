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
// The real PositionButtons entry uses BeginPreview. Exercise that exact branch,
// not a parallel approximation of the old position-only API.
foreach(var lane in new[]{BuiltInVisualLane.Debuff,BuiltInVisualLane.Timeline})
{
    var before=saved[lane];
    var calls=0;var mode=false;var sampleLane=BuiltInVisualLane.None;
    void StartSample(BuiltInVisualLane selected,bool placing){calls++;sampleLane=selected;mode=placing;}
    Need(!pos.BeginPreview(lane,before,false,false,StartSample)&&calls==0&&!pos.Active,"preview blocked outside peace state "+lane);
    Need(pos.BeginPreview(lane,before,true,false,StartSample)&&pos.Active&&pos.Lane==lane&&mode&&sampleLane==lane&&calls==1,"one preview click immediately enters drag mode "+lane);
    Need(pos.Draft==before&&saved[lane]==before,"preview begins at its saved point "+lane);
    Need(!pos.BeginPreview(lane,before,true,false,StartSample)&&calls==1,"one interactive preview at a time "+lane);
    pos.Move(new(30,15),new(10),new(1000),true);
    var moved=pos.Draft;
    Need(moved!=before&&saved[lane]==before,"direct preview drag is only a draft "+lane);
    var other=saved.Where(kv=>kv.Key!=lane).ToDictionary();
    Need(!pos.Commit((_,_)=>false,true)&&pos.Active&&saved[lane]==before,"failed persistence retains draft "+lane);
    Need(pos.Commit((k,p)=>{saved[k]=p;return true;},true)&&!pos.Active&&saved[lane]==moved&&other.All(kv=>saved[kv.Key]==kv.Value),"save updates only the selected preview lane "+lane);
    Need(pos.BeginPreview(lane,saved[lane],true,false,StartSample),"reopen saved position "+lane);
    pos.Move(new(-20,-20),new(10),new(1000),true);pos.Cancel();
    Need(!pos.Active&&saved[lane]==moved,"stop preview cancels without persistence "+lane);
    Need(pos.BeginPreview(lane,saved[lane],true,false,StartSample),"reopen for unsafe transition "+lane);
    Need(!pos.Check(false)&&!pos.Active&&saved[lane]==moved,"combat/closed panel revokes draggable preview "+lane);
}
bool countdownPlacing=true;
Need(pos.BeginPreview(BuiltInVisualLane.Countdown,saved[BuiltInVisualLane.Countdown],true,false,(_,p)=>countdownPlacing=p)&&!countdownPlacing&&!pos.Active,"countdown retains timed noninteractive preview");
Need(pos.BeginPreview(BuiltInVisualLane.Countdown,saved[BuiltInVisualLane.Countdown],true,true,(_,p)=>countdownPlacing=p)&&countdownPlacing&&pos.Active,"countdown explicit positioning retained");
pos.Cancel();
Need(!pos.BeginPreview(BuiltInVisualLane.None,new(.5f),true,false,(_,_)=>throw new Exception("invalid called")),"no invalid lane preview");
Need(!pos.BeginPreview(BuiltInVisualLane.Timeline,new(float.NaN),true,false,(_,_)=>throw new Exception("invalid called")),"invalid saved coordinate does not create hitbox");
try
{
    pos.BeginPreview(BuiltInVisualLane.Debuff,new(.5f),true,false,(_,_)=>throw new InvalidOperationException("mock sample failure"));
    Need(false,"sample exception expected");
}
catch(InvalidOperationException){Need(!pos.Active,"failed preview setup revokes interactive draft");}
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
// Actual display-sync entry point, raw evidence versus original extrapolated clock.
var sync=new CountdownDisplaySync();
var raw=new CountdownNativeSample(true,false,true,10,20,10.05f,10.1f);
var nt=new CountTracker();
nt.Update(new(true,raw.Left,raw.Before,true),40000);
sync.Observe(raw,true,40000);
raw=raw with {Left=10.02f,Before=10.05f};
nt.Update(new(true,raw.Left,raw.Before,true),40100);
sync.Observe(raw,true,40100);
var opts=new SceneOptions(30,0,false,true);
var synced=sync.CountingScene(nt,raw,opts,true,40100);
Need(nt.LeftAt(40100)<10&&synced?.Number==11&&synced?.Decimals=="","real raw integer takes precedence over smoothing boundary");
Need(sync.CountingScene(nt,raw,opts with {Decimals=1},false,40100) is {Label:"10",Decimals:".0"},"user decimal mode retains raw truncated tenths");
Need(sync.CountingScene(nt,raw with {Left=9.875f},opts with {Decimals=2},false,40100) is {Label:"9",Decimals:".87"},"two decimals remain available");
Need(sync.RecordDraw(raw,40100,synced,true,true,true,false),"verified visible integer records exact proof");
Need(sync.CanCoverNow(raw,40100,true,true,false),"same fresh integer allows native replacement");
var changed=raw with {Left=9.99f,Before=10.02f};
Need(!sync.CanCoverNow(changed,40110,true,true,false),"native addon pre-draw crossing invalidates old label");
var updated=sync.CountingScene(nt,changed,opts,true,40110);
Need(updated is {Number:10}&&sync.RecordDraw(changed,40110,updated,true,true,true,false),"fresh covered frame matches next integer");
Need(sync.CanCoverNow(changed,40110,true,true,false)&&!sync.CanCoverNow(changed,40211,true,true,false),"draw/sample leases expire");
Need(!sync.CanCoverNow(changed,40110,false,true,false)&&!sync.CanCoverNow(changed,40110,true,false,false)&&!sync.CanCoverNow(changed,40110,true,true,true),"explicit consent/scope/external conflict all release");
Need(!sync.CanCoverNow(default,40110,true,true,false)&&!sync.CanCoverNow(changed with {Addon=11},40110,true,true,false)&&!sync.CanCoverNow(changed with {Initiator=21},40110,true,true,false),"missing or changed identity never covers");
Need(!sync.CanCoverNow(changed with {Showing=false},40110,true,true,false),"native numeric addon visibility gone");
Need(!sync.CanCoverNow(changed with {Left=0},40110,true,true,false)&&!sync.CanCoverNow(changed with {Left=float.NaN},40110,true,true,false),"zero and invalid native sample fail open");
Need(sync.CountingScene(nt,default,opts,true,40110) is null&&sync.CountingScene(nt,changed,opts,true,40201) is null,"missing or stale native snapshot cannot draw live positive count");
Need(!sync.RecordDraw(changed,40110,updated,false,true,true,false)&&!sync.CanCoverNow(changed,40110,true,true,false),"no drawn vertices retire proof");
Need(!sync.RecordDraw(changed,40110,updated,true,false,true,false)&&!sync.RecordDraw(changed,40110,updated,true,true,true,true),"without opt-in or with original plugin never record");
Need(!sync.RecordDraw(changed,40110,Scene.At(30,0,opts),true,true,true,false),"START cannot cover original zero");
Need(!sync.RecordDraw(changed,40110,Scene.At(30,changed.Left,opts with {Decimals=1}),true,true,true,false),"wrong precision scene cannot cover original integer");
Need(!sync.RecordDraw(changed,40110,Scene.At(30,10.01f,opts with {Decimals=0}),true,true,true,false),"mismatched integer cannot cover");
sync.Observe(changed,false,40110);
Need(sync.CountingScene(nt,changed,opts,true,40110) is null&&!sync.CanCoverNow(changed,40110,true,true,false),"unverified sample clears old proof");
sync.Observe(changed,true,40110);
Need(sync.CountingScene(nt,changed with {Left=10.1f},opts,true,40110) is null,"increasing native time requires new framework evidence");
Need(sync.CountingScene(nt,changed with {Left=2f},opts,true,40110) is null,"implausible jump requires fresh framework evidence");
// Replacement and overlay both honour selected precision on the same actual raw sample.
var decimalRaw=raw with { Left=9.875f, Before=10f };
sync.Clear();sync.Observe(decimalRaw,true,40500);
foreach(var digits in new[]{0,1,2})
{
    var precision=opts with {Decimals=digits};
    var replacement=sync.CountingScene(nt,decimalRaw,precision,true,40500);
    var overlay=sync.CountingScene(nt,decimalRaw,precision,false,40500);
    Need(replacement==overlay&&replacement is {IsStart:false},"replacement and overlay share exact raw precision");
    Need(replacement?.Label+replacement?.Decimals==(digits==0?"10":digits==1?"9.8":"9.87"),"selected decimal representation");
    Need(sync.RecordDraw(decimalRaw,40500,replacement,true,true,true,false,digits)&&sync.CanCoverNow(decimalRaw,40500,true,true,false,digits),"verified selected precision covers native");
    Need(!sync.CanCoverNow(decimalRaw,40500,true,true,false,(digits+1)%3),"setting switch invalidates prior draw");
    Need(!sync.CanCoverNow(decimalRaw with {Left=9.79f},40510,true,true,false,digits)||digits==0,"fraction crossing releases old proof");
    Need(!sync.CanCoverNow(decimalRaw,40601,true,true,false,digits),"precision proof expires");
}
var wholeRaw=raw with {Left=10f};sync.Clear();sync.Observe(wholeRaw,true,40650);
Need(sync.CountingScene(nt,wholeRaw,opts with {Decimals=1},true,40650) is {Label:"10",Decimals:".0"},"whole second exact decimal boundary");
Need(sync.CountingScene(nt,wholeRaw,opts with {Decimals=2},true,40650) is {Label:"10",Decimals:".00"},"whole second exact hundredths boundary");
var positive=wholeRaw with {Left=.001f};sync.Observe(positive,true,40660);
Need(sync.CountingScene(nt,positive,opts with {Decimals=2},true,40660) is {IsStart:false,Label:"0",Decimals:".00"},"positive raw never becomes START early");
sync.Clear();
// Confirm long countdown is not intentionally limited to the final five seconds.
var early=new CountdownNativeSample(true,true,false,0,0,29.9f,30f);var earlyTrack=new CountTracker();
earlyTrack.Update(new(true,early.Left,early.Before,false),40700);sync.Observe(early,true,40700);
foreach(var d in new[]{0,1,2}){
 var earlyScene=sync.CountingScene(earlyTrack,early,opts with {Decimals=d,Calm=true},true,40700);
 Need(earlyScene is {IsStart:false,Power:.4f},"active authoritative long native countdown renders calm effect, not only final 5 seconds");
 Need(!sync.RecordDraw(early,40700,earlyScene,true,true,true,false,d),"no identified showing native numeric addon means no cover, but effect may render");
}
var earlyParty=early with {Active=false,Showing=true,Addon=11,Initiator=20};
var earlyEvidence=displayEvidence.Read(true,false,true,11,20,29.9f,30f,40710);
Need(earlyEvidence.Active,"identified moving party raw valid well before final 5 seconds");
sync.Observe(earlyParty,earlyEvidence.Active,40710);
Need(sync.CountingScene(earlyTrack,earlyParty,opts with {Decimals=1,Calm=true},true,40710) is {Label:"29",Decimals:".9"},"fresh party 29.9 from configured 30-second window");
sync.Clear();
var local=new CountdownNativeSample(true,true,false,0,0,5,5.1f);
sync.Observe(local,true,41000);
Need(sync.CountingScene(nt,local,opts,false,41000) is not null&&!sync.RecordDraw(local,41000,sync.CountingScene(nt,local,opts,true,41000),true,true,true,false),"local active can display but unidentified native addon never covered");
sync.Clear();
Need(sync.CountingScene(nt,local,opts,false,41000) is null,"zone/death/reset clears presentation");
sync.Observe(changed,true,42000);
for(var tick=42050;tick<=42400;tick+=50)sync.Observe(changed,true,tick);
Need(sync.CountingScene(nt,changed,opts,true,42400) is null&&!sync.CanCoverNow(changed,42400,true,true,false),"repeated frozen native field cannot refresh progress indefinitely");
var resumed=changed with {Left=9.8f};
sync.Observe(resumed,true,42450);
Need(sync.CountingScene(nt,resumed,opts,true,42450) is not null,"genuine native decrease refreshes after stalled observation");
sync.Clear();
// Actual StandardCount callback, including mismatch before the old 250ms lease.
unsafe
{
    var lifecycle=new Dalamud.Plugin.Services.MockLifecycle();
    var gui=new Dalamud.Plugin.Services.MockGui();
    var log=new Dalamud.Plugin.Services.MockLog();
    FFXIVClientStructs.FFXIV.Component.GUI.AtkUnitBase original=new(){IsVisible=true}, next=new(){IsVisible=true};
    gui.Address=(nint)(&original);
    var liveRaw=changed;
    long now=50000;
    bool opted=true,active=true,external=false,throwRead=false;
    sync.Observe(liveRaw,true,now);
    var liveScene=sync.CountingScene(nt,liveRaw,opts,true,now);
    Need(sync.RecordDraw(liveRaw,now,liveScene,true,true,true,false),"actual cover callback proof armed");
    var cover=new StandardCount(lifecycle,gui,log,()=>now,()=>
        throwRead?throw new InvalidOperationException("mock native unavailable"):sync.CanCoverNow(liveRaw,now,opted,active,external));
    var ev=Dalamud.Game.Addon.Lifecycle.AddonEvent.PreDraw;
    lifecycle.Raise(ev,gui.Address);Need(original.IsVisible,"callback without completed draw leaves original visible");
    cover.Covered();lifecycle.Raise(ev,gui.Address);Need(!original.IsVisible,"actual matching callback hides exact native addon");
    liveRaw=liveRaw with {Left=8.99f};now+=10;
    lifecycle.Raise(ev,gui.Address);Need(original.IsVisible,"actual native integer crossing restores before old lease expires");
    liveRaw=changed;now+=10;lifecycle.Raise(ev,gui.Address);Need(original.IsVisible,"failed coverage cannot spontaneously rearm");
    sync.Observe(liveRaw,true,now);Need(sync.RecordDraw(liveRaw,now,sync.CountingScene(nt,liveRaw,opts,true,now),true,true,true,false),"new draw can rearm");
    cover.Covered();lifecycle.Raise(ev,gui.Address);Need(!original.IsVisible,"new matching frame covers");
    opted=false;cover.Check();Need(original.IsVisible,"unchecking replacement restores via real Check");
    opted=true;now+=10;sync.Observe(liveRaw,true,now);sync.RecordDraw(liveRaw,now,sync.CountingScene(nt,liveRaw,opts,true,now),true,true,true,false);
    cover.Covered();lifecycle.Raise(ev,gui.Address);throwRead=true;cover.Check();Need(original.IsVisible&&log.ErrorCount==1,"reader exception fails open");
    throwRead=false;now+=10;sync.Observe(liveRaw,true,now);sync.RecordDraw(liveRaw,now,sync.CountingScene(nt,liveRaw,opts,true,now),true,true,true,false);
    cover.Covered();lifecycle.Raise(ev,gui.Address);external=true;lifecycle.Raise(ev,gui.Address);Need(original.IsVisible,"external conflict restores from actual callback");
    external=false;now+=10;sync.Observe(liveRaw,true,now);sync.RecordDraw(liveRaw,now,sync.CountingScene(nt,liveRaw,opts,true,now),true,true,true,false);
    cover.Covered();lifecycle.Raise(ev,gui.Address);now+=101;cover.Check();Need(original.IsVisible,"100ms draw/sample lease expires even though native addon lease longer");
    now+=10;sync.Observe(liveRaw,true,now);sync.RecordDraw(liveRaw,now,sync.CountingScene(nt,liveRaw,opts,true,now),true,true,true,false);
    cover.Covered();lifecycle.Raise(ev,gui.Address);lifecycle.Raise(Dalamud.Game.Addon.Lifecycle.AddonEvent.PreFinalize,gui.Address);
    gui.Address=(nint)(&next);cover.Release();Need(next.IsVisible,"finalized native pointer never restored into next addon");
    cover.Dispose();Need(lifecycle.Count==0,"dispose unregisters exact listeners");
}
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
