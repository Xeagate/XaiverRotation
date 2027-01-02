using XaiverRotation.Engine;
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
// Explicit live battle-hint placement never activates the sample/replacement lane.
bool CombatPlace(BuiltInVisualLane lane=BuiltInVisualLane.Timeline,bool timeline=true,bool master=true,
    bool logged=true,bool pvp=false,bool gpose=false,bool changing=false,bool cut=false,bool alive=true,bool training=false)
    =>BuiltInVisualGate.CanPosition(lane,timeline,master,logged,pvp,gpose,changing,cut,alive,true,training);
Need(CombatPlace(),"normal alive PvE timeline position during combat");
Need(!CombatPlace(BuiltInVisualLane.Debuff)&&!CombatPlace(BuiltInVisualLane.Countdown)&&!CombatPlace(BuiltInVisualLane.None),"unrelated lanes keep peace lock");
Need(!CombatPlace(timeline:false)&&!CombatPlace(master:false)&&!CombatPlace(logged:false)&&!CombatPlace(pvp:true)&&
    !CombatPlace(gpose:true)&&!CombatPlace(changing:true)&&!CombatPlace(cut:true)&&!CombatPlace(alive:false)&&!CombatPlace(training:true),
    "every combat placement scope guard preserved");
Need(!BuiltInVisualGate.LiveTimelinePlacement(false,BuiltInVisualLane.Timeline,true,true),"no automatic drag");
var timelineSaved=saved[BuiltInVisualLane.Timeline];var otherSaved=saved.Where(x=>x.Key!=BuiltInVisualLane.Timeline).ToDictionary();
Need(pos.Begin(BuiltInVisualLane.Timeline,timelineSaved,CombatPlace()),"explicit live placement start");
bool livePlacement=BuiltInVisualGate.LiveTimelinePlacement(pos.Active,pos.Lane,true,CombatPlace());
Need(livePlacement&&!BuiltInVisualGate.SuppressesLive(pos.Active,livePlacement,false),"live cue + negative + countdown never replaced by preview");
Need(BuiltInVisualGate.SuppressesLive(true,false,false)&&BuiltInVisualGate.SuppressesLive(false,false,true),"existing peace exclusive sample semantics");
pos.Move(new(2000,2000),new(100),new(1000),CombatPlace());
Need(pos.Draft==new Vector2(.9f)&&saved[BuiltInVisualLane.Timeline]==timelineSaved,"in-combat draft bounds and persistence");
Need(!pos.Commit((_,_)=>false,CombatPlace())&&pos.Active,"failed persistence leaves live draft");
Need(pos.Commit((lane,at)=>{saved[lane]=at;return true;},CombatPlace())&&!pos.Active&&saved[BuiltInVisualLane.Timeline]==new Vector2(.9f)
    &&otherSaved.All(x=>saved[x.Key]==x.Value),"combat commit only one lane");
Need(pos.Begin(BuiltInVisualLane.Timeline,saved[BuiltInVisualLane.Timeline],CombatPlace()),"explicit next draft");
pos.Move(new(-500),new(100),new(1000),CombatPlace());pos.Cancel();
Need(!pos.Active&&saved[BuiltInVisualLane.Timeline]==new Vector2(.9f),"cancel releases input without saving");
Need(pos.Begin(BuiltInVisualLane.Timeline,saved[BuiltInVisualLane.Timeline],CombatPlace())&&!pos.Check(CombatPlace(alive:false)),"death removes interactive draft");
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
Need(sync.CountingScene(nt,raw,opts with {Decimals=1},false,40100) is {Label:"11",Decimals:""},"complement native co-visible integer matches ceil even if configured decimal");
Need(sync.CountingScene(nt,raw with {Left=9.875f},opts with {Decimals=2},true,40100) is {Label:"9",Decimals:".87"},"full replacement two decimals remain available");
Need(synced is {Old:null,LiveCurrentOnly:true,Alpha:1},"live numeral settles immediately without stale old number");
Need(synced?.AgeMs==Scene.At(11,raw.Left,opts)?.AgeMs&&synced?.IntroMs==Scene.At(11,raw.Left,opts)?.IntroMs,
    "live preserves raw original phase rather than globally forcing settled animation");
Need(Scene.At(30,9.99f,opts) is {Old:{Label:"11"}},"original live look would display previous digit at boundary (preview remains).");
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
// Full replacement honours selected precision; complement co-visible uses native ceil.
var decimalRaw=raw with { Left=9.875f, Before=10f };
sync.Clear();sync.Observe(decimalRaw,true,40500);
foreach(var digits in new[]{0,1,2})
{
    var precision=opts with {Decimals=digits};
    var replacement=sync.CountingScene(nt,decimalRaw,precision,true,40500);
    var overlay=sync.CountingScene(nt,decimalRaw,precision,false,40500);
    Need(replacement is {IsStart:false,Old:null}&&overlay is {Number:10,Label:"10",Decimals:"",Old:null},
        "same authoritative raw but complement synchronizes visible native integer");
    Need(replacement?.Label+replacement?.Decimals==(digits==0?"10":digits==1?"9.8":"9.87"),"selected decimal representation");
    Need(sync.RecordDraw(decimalRaw,40500,replacement,true,true,true,false,digits)&&sync.CanCoverNow(decimalRaw,40500,true,true,false,digits),"verified selected precision covers native");
    Need(!sync.CanCoverNow(decimalRaw,40500,true,true,false,(digits+1)%3),"setting switch invalidates prior draw");
    Need(!sync.CanCoverNow(decimalRaw with {Left=9.79f},40510,true,true,false,digits)||digits==0,"fraction crossing releases old proof");
    Need(!sync.CanCoverNow(decimalRaw,40601,true,true,false,digits),"precision proof expires");
}
// 60fps native event between overlay draws: exact hundredths can differ
// while the original addon would display the same visible whole second.
var leaseRaw=new CountdownNativeSample(true,true,true,66,77,15.98f,16f);
var leaseTrace=new CountTracker();leaseTrace.Update(new(true,leaseRaw.Left,leaseRaw.Before,true),40550);
sync.Clear();sync.Observe(leaseRaw,true,40550);
var leaseScene=sync.CountingScene(leaseTrace,leaseRaw,opts with{Decimals=2},true,40550);
Need(leaseScene is {Label:"15",Decimals:".98"}&&sync.RecordDraw(leaseRaw,40550,leaseScene,true,true,true,false,2),"exact two-decimal draw payload");
Need(sync.CanCoverNow(leaseRaw with{Left=15.9633f},40566,true,true,false,2),
    "same native integer within a 60fps callback preserves safe cover rather than alternating original display");
Need(!sync.CanCoverNow(leaseRaw with{Left=15.90f},40566,true,true,false,2)&&
    !sync.CanCoverNow(leaseRaw with{Left=15.9633f},40601,true,true,false,2)&&
    !sync.CanCoverNow(leaseRaw with{Left=15.9633f,Addon=99},40566,true,true,false,2)&&
    !sync.CanCoverNow(leaseRaw with{Left=15.9633f},40566,true,true,true,2),
    "larger progress/delay, changed identity and external conflicts never inherit fractional lease");
var boundaryRaw=leaseRaw with{Left=16.001f};sync.Clear();sync.Observe(boundaryRaw,true,40610);
Need(sync.RecordDraw(boundaryRaw,40610,sync.CountingScene(leaseTrace,boundaryRaw,opts with{Decimals=2},true,40610),true,true,true,false,2)&&
    !sync.CanCoverNow(boundaryRaw with{Left=15.985f},40626,true,true,false,2),
    "crossing a native-visible integer never retains old fractional cover");
foreach(var fps in new[]{30,60,120})
{
    var delta=1f/fps;
    var dt=(long)MathF.Ceiling(delta*1000);
    sync.Clear();sync.Observe(leaseRaw,true,40900);
    var frameProof=sync.CountingScene(leaseTrace,leaseRaw,opts with{Decimals=2},true,40900);
    Need(sync.RecordDraw(leaseRaw,40900,frameProof,true,true,true,false,2),"native raw sample proves exact decimal payload");
    Need(sync.CanCoverNow(leaseRaw with{Left=leaseRaw.Left-delta},40900+dt,true,true,false,2),
        "same native visible integer covers callback at 30/60/120fps");
    Need(sync.CanCoverNow(leaseRaw,40900+dt,true,true,false,2),"identical raw sample retains exact proof");
    Need(!sync.CanCoverNow(leaseRaw with{Left=leaseRaw.Left+.001f},40900+dt,true,true,false,2)&&
        !sync.CanCoverNow(leaseRaw with{Left=float.NaN},40900+dt,true,true,false,2),
        "minor increasing jitter at callback or unknown does not reuse old lease");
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
Need(sync.CountingScene(nt,local,opts,false,41000) is null&&sync.CountingScene(nt,local,opts,true,41000) is {Number:5}&&
    !sync.RecordDraw(local,41000,sync.CountingScene(nt,local,opts,true,41000),true,true,true,false),
    "full custom draws verified active countdown without native addon; native cover still fails open");
sync.Clear();
Need(sync.CountingScene(nt,local,opts,false,41000) is null,"zone/death/reset clears presentation");
sync.Observe(changed,true,42000);
for(var tick=42050;tick<=42400;tick+=50)sync.Observe(changed,true,tick);
Need(sync.CountingScene(nt,changed,opts,true,42400) is null&&!sync.CanCoverNow(changed,42400,true,true,false),"repeated frozen native field cannot refresh progress indefinitely");
var resumed=changed with {Left=9.8f};
sync.Observe(resumed,true,42450);
Need(sync.CountingScene(nt,resumed,opts,true,42450) is not null,"genuine native decrease refreshes after stalled observation");
sync.Clear();
// Actual host defaults; preserve explicit controls and other appearance choices.
foreach(var json in new string?[]{null,"","{}","null","""{"HideStandard":"bad"}""",new string('x',65_537)})
{
    var settings=CountdownDisplaySettings.Load(json);
    Need(settings.HideStandard&&settings.Start&&!settings.Calm&&!settings.Sound&&settings.Decimals==0&&!settings.HideText,"one full mode, custom START, no retired controls; whole seconds safe default");
}
foreach(var replace in new[]{false,true})
foreach(var digits in new[]{0,1,2})
{
    var setting=CountdownDisplaySettings.Load(JsonSerializer.Serialize(new CountdownFlare.Settings{
        HideStandard=replace,Decimals=digits,Size=135,X=.2f,HideText=true,Start=false}));
    Need(setting.HideStandard&&setting.Decimals==digits&&setting.Size==135&&setting.X==.2f&&!setting.HideText&&setting.Start&&!setting.Calm&&!setting.Sound,
        "legacy mode migrates to full START; selected precision/position preserved; native chat untouched");
}
Need(CountdownDisplaySettings.Load("""{"Decimals":2}""").HideStandard&&CountdownDisplaySettings.Load("""{"HideStandard":true}""").Decimals==0,
    "single full custom mode while master/lane still require explicit enable");
Need(CountdownDisplaySettings.IsExternalCountdown("EngageTimer")&&CountdownDisplaySettings.IsExternalCountdown("CountdownFlare")&&
    !CountdownDisplaySettings.IsExternalCountdown("XaiverRotation")&&!CountdownDisplaySettings.IsExternalCountdown("EngageTimerOther")&&
    !CountdownDisplaySettings.IsExternalCountdown(null),"known exact independent plugins only");

// A loaded external timer is not proof it actually owns this screen.
// Xaiver's checkbox owns live observation; only the native cover lease is
// conservative about possibly competing third-party visibility callbacks.
foreach(var externalLoaded in new[]{false,true})
foreach(var hostEnabled in new[]{false,true})
foreach(var laneEnabled in new[]{false,true})
foreach(var requestedReplace in new[]{false,true})
foreach(var from in new[]{1,4,5,6,10,30})
foreach(var left in new[]{30f,10f,5.1f,5f,4.9f,1f})
{
    var ownerEnabled=CountdownDisplaySettings.LiveEnabled(hostEnabled,laneEnabled);
    var effectiveReplace=CountdownDisplaySettings.EffectiveReplacement(requestedReplace,externalLoaded);
    Need(ownerEnabled==(hostEnabled&&laneEnabled),"external load alone cannot turn off explicit Xaiver countdown");
    Need(effectiveReplace==(requestedReplace&&!externalLoaded),"potential external hider suspends only native cover; preserve preference");
    var state=new CountdownNativeSample(true,true,true,77,88,left,left+.05f);
    var trace=new CountTracker();trace.Update(new(true,left,left+.05f,true),63000);
    sync.Clear();sync.Observe(state,ownerEnabled,63000);
    var scene=ownerEnabled?sync.LiveScene(trace,state,opts with {From=from,Decimals=1},63000):null;
    var shouldDraw=hostEnabled&&laneEnabled&&left<=from;
    Need(scene.HasValue==shouldDraw,"single full custom live drawing across every configured second irrespective of loaded-only presence");
    Need(sync.RecordDraw(state,63000,scene,scene.HasValue,effectiveReplace,ownerEnabled,externalLoaded,1)
        ==(shouldDraw&&effectiveReplace),"only explicit safe full replacement records native cover proof");
    Need(sync.CanCoverNow(state,63000,effectiveReplace,ownerEnabled,externalLoaded,1)==(shouldDraw&&effectiveReplace),
        "no external cover ownership collision");
    sync.Clear();Need(sync.CountingScene(trace,state,opts,effectiveReplace,63000) is null,"cancel/no data never leaves stale live digits");
}
var persistedFull=CountdownDisplaySettings.Load("""{"HideStandard":true,"From":4,"Decimals":2}""");
Need(persistedFull.HideStandard&&persistedFull.From==4&&persistedFull.Decimals==2,
    "explicit full preference and From <=5 remain saved without silent mutation");
Need(!CountdownDisplaySettings.EffectiveReplacement(persistedFull.HideStandard,true)&&
    CountdownDisplaySettings.EffectiveReplacement(persistedFull.HideStandard,false)&&persistedFull.HideStandard,
    "external unload restores saved full replacement automatically without editing settings");

// Legacy embedded Enabled=false must be visibly off and repairable using one
// explicit host checkbox, without rewriting it merely by loading.
var legacyOff=CountdownDisplaySettings.Load("""{"Enabled":false,"HideStandard":true,"From":30}""");
Need(!legacyOff.Enabled&&!CountdownDisplaySettings.LiveEnabled(true,legacyOff.Enabled),"hidden embedded false becomes visible off");
var host=CountdownDisplaySettings.SetLiveEnabled(legacyOff,true);
var restoredSettings=CountdownDisplaySettings.Load(JsonSerializer.Serialize(legacyOff));
Need(host&&CountdownDisplaySettings.LiveEnabled(host,restoredSettings.Enabled)&&restoredSettings.HideStandard&&restoredSettings.From==30,
    "one explicit enable updates both fields and survives save/reload");
host=CountdownDisplaySettings.SetLiveEnabled(legacyOff,false);
Need(!host&&!CountdownDisplaySettings.LiveEnabled(host,CountdownDisplaySettings.Load(JsonSerializer.Serialize(legacyOff)).Enabled),
    "one explicit disable persists both fields");
var defaults=CountdownDisplaySettings.Load(null);
Need(defaults.Enabled&&defaults.From==30&&defaults.HideStandard&&defaults.Start&&defaults.Decimals==0,"one full-mode lane defaults while host master remains independently disabled");

// Native sample remains observed across external loaded->unloaded, including
// a mid-count and next fresh countdown; actual transition safety preserved.
var evidence=new XaiverVisualCountdownEvidence();
var transitionGate=new BuiltInCountdownGate();
var flipTracker=new CountTracker();sync.Clear();
void ObserveFlip(CountdownNativeSample sample,long time)
{
    var n=evidence.Read(sample.Available,sample.Active,sample.Showing,sample.Addon,sample.Initiator,sample.Left,sample.Before,time);
    if(n.Available&&transitionGate.Accept(n.NativeBusy))
    {
        sync.Observe(sample,n.Active,time);
        flipTracker.Update(new(n.Active,n.Left,n.Before,n.Showing),time);
    }
    else{sync.Clear();flipTracker.Clear();}
}
var flip=new CountdownNativeSample(true,true,true,77,88,10f,10.1f);
ObserveFlip(flip,64000);
var replaceWhileLoaded=CountdownDisplaySettings.EffectiveReplacement(true,true);
Need(sync.CountingScene(flipTracker,flip,opts,replaceWhileLoaded,64000) is {Number:10},"enabled own early scene works while another timer is loaded");
flip=flip with {Left=9.9f,Before=10f};ObserveFlip(flip,64100);
var replaceAfterUnload=CountdownDisplaySettings.EffectiveReplacement(true,false);
var mid=sync.CountingScene(flipTracker,flip,opts,replaceAfterUnload,64100);
Need(mid is {Number:10}&&sync.RecordDraw(flip,64100,mid,true,replaceAfterUnload,true,false),"external disable mid-count resumes full ownership with same native evidence");
var cancelled=flip with {Active=false,Showing=false,Left=0,Before=9.9f};ObserveFlip(cancelled,64200);
Need(sync.CountingScene(flipTracker,cancelled,opts,true,64200) is null&&!sync.CanCoverNow(cancelled,64200,true,true,false),"cancel releases native lease");
var flipNext=flip with {Addon=78,Initiator=89,Left=15f,Before=15.1f};ObserveFlip(flipNext,65000);
Need(sync.CountingScene(flipTracker,flipNext,opts,true,65000) is {Number:15},"fresh countdown after external unload");
transitionGate.Unsafe();ObserveFlip(flipNext,65010);
Need(sync.CountingScene(flipTracker,flipNext,opts,true,65010) is null,"unsafe transition cannot revive active countdown");
ObserveFlip(cancelled,65020);ObserveFlip(flipNext,65100);
Need(sync.CountingScene(flipTracker,flipNext,opts,true,65100) is {Number:15},"idle then fresh native countdown re-arms safety gate");

// Exact transitions, mid-count observation, simultaneous display, restart and missing evidence.
foreach(var remaining in new[]{30f,29.9f,6f,5.00001f,5f,4.99999f,1f,.01f})
foreach(var showing in new[]{false,true})
foreach(var replace in new[]{false,true})
foreach(var digits in new[]{0,1,2})
{
    var state=new CountdownNativeSample(true,true,showing,showing?77u:0u,showing?88u:0u,remaining,remaining+.05f);
    var tracker=new CountTracker();tracker.Update(new(true,remaining,remaining+.05f,showing),60000);
    sync.Clear();sync.Observe(state,true,60000);
    var scene=sync.CountingScene(tracker,state,opts with {Decimals=digits},replace,60000);
    var expected=replace || remaining>5;
    Need(scene.HasValue==expected,"full positive native evidence renders every second even before native addon appears; internal complement legacy test only");
    if(scene is {} shown)
    {
        var selected=!replace&&showing?0:digits;
        var factor=selected==1?10:selected==2?100:1;
        var rawUnits=selected==0?(int)MathF.Ceiling(remaining):(int)decimal.Truncate((decimal)remaining*factor);
        Need(shown.Number==rawUnits/factor&&shown.Old is null&&shown.LiveCurrentOnly&&
            MathF.Abs(shown.AgeMs-(MathF.Ceiling(remaining)-remaining)*1000)<.01f&&
            MathF.Abs(shown.IntroMs-(shown.First-remaining)*1000)<.01f,"live exact raw numeral and phase; no wall clock/old glyph");
        Need(shown.Decimals==(selected==0?"":"."+(rawUnits%factor).ToString(selected==1?"0":"00",System.Globalization.CultureInfo.InvariantCulture)),
            "explicit decimal only when no competing visible native glyph or full replacement");
        Need(sync.RecordDraw(state,60000,shown,true,replace,true,false,digits)==(replace&&showing),
            "only verified identity with matching visibly settled custom draw can hide");
    }
}
// Replay a 16s live countdown at 50 frames/sec and compare every original
// phase/ratio/beat transition to the same native-anchored preview style state.
foreach(var digits in new[]{0,1,2})
foreach(var calm in new[]{false,true})
{
    var phaseOptions=opts with{Decimals=digits,Calm=calm,From=30};
    var phaseTracker=new CountTracker();sync.Clear();
    for(var frameIndex=0;frameIndex<800;frameIndex++)
    {
        var left=16f-frameIndex*.02f;var frameTime=70000+frameIndex*20;
        var phaseRaw=new CountdownNativeSample(true,true,true,41,42,left,left+.02f);
        phaseTracker.Update(new(true,left,left+.02f,true),frameTime);
        sync.Observe(phaseRaw,true,frameTime);
        var original=Scene.At(16,left,phaseOptions)!.Value;
        var livePhase=sync.CountingScene(phaseTracker,phaseRaw,phaseOptions,true,frameTime)!.Value;
        Need(livePhase.AgeMs==original.AgeMs&&livePhase.IntroMs==original.IntroMs&&livePhase.Ratio==original.Ratio&&
            livePhase.Power==original.Power&&livePhase.Size==original.Size&&livePhase.Beat==original.Beat&&livePhase.HasBeat==original.HasBeat,
            "live keeps original 16-second animation/progress every native sample");
        Need(livePhase.LiveCurrentOnly&&livePhase.Old is null&&!original.LiveCurrentOnly,
            "only live current numeric draw is stabilized; preview remains original");
        var units=(int)decimal.Truncate((decimal)left*(digits==2?100:digits==1?10:1));
        Need(livePhase.Decimals==(digits==0?"":"."+(units%(digits==2?100:10)).ToString(digits==2?"00":"0")),
            "live preserves exact chosen fractional precision from current native raw value");
    }
}
sync.Clear();
var addonStart=new CountdownNativeSample(true,true,false,0,88,16f,16.02f);
var addonTrace=new CountTracker();addonTrace.Update(new(true,16f,16.02f,false),88000);sync.Observe(addonStart,true,88000);
var addonPrior=addonStart with{Left=5.02f,Before=5.04f};
for(var tick=88020;tick<=98980;tick+=20)
{
    addonPrior=addonStart with{Left=16f-(tick-88000)/1000f,Before=16f-(tick-88000)/1000f+.02f};
    sync.Observe(addonPrior,true,tick);
}
var addonNew=addonPrior with{Addon=77,Showing=true,Left=5f};
sync.Observe(addonNew,true,99000);
var identified=sync.CountingScene(addonTrace,addonNew,opts,true,99000);
Need(identified is{First:16,Beat:5,LiveBeat:true}&&MathF.Abs(identified.Value.Ratio-5f/16)<.0001f,
    "fresh same-initiator native addon appears without resetting countdown progress");
var jitter=addonNew with{Left=5.001f,Before=5f};
sync.Observe(jitter,true,99010);
Need(sync.CountingScene(addonTrace,jitter,opts with{Decimals=2},true,99010) is{First:16,Beat:6,Label:"5",Decimals:".00"}&&
    !sync.CanCoverNow(jitter,99010,true,true,false,2),"small authoritative correction keeps original progress, releases prior cover and reads actual raw");
// A verified countdown can survive a native numeric addon disappearing or being
// recreated. Its original duration/progress must remain; the stale cover must not.
var stableIdentity=addonNew with { Left=4.99f,Before=5f };
sync.Observe(stableIdentity,true,99015);
var oldDraw=sync.CountingScene(addonTrace,stableIdentity,opts,true,99015);
Need(sync.RecordDraw(stableIdentity,99015,oldDraw,true,true,true,false),"verified draw before addon disappearance");
var addonGone=stableIdentity with {Addon=0,Showing=false,Left=4.98f};
sync.Observe(addonGone,true,99025);
Need(!sync.CanCoverNow(addonGone,99025,true,true,false),"disappearing addon relinquishes cover");
var addonRebuilt=addonGone with {Addon=79,Showing=true,Left=4.97f};
sync.Observe(addonRebuilt,true,99035);
Need(sync.CountingScene(addonTrace,addonRebuilt,opts,true,99035) is {First:16},
    "same-initiator countdown preserves original duration across native addon absence and recreation");
var replacementIdentity=addonNew with{Addon=78,Initiator=99,Left=4.8f};
sync.Observe(replacementIdentity,true,99040);
Need(sync.CountingScene(addonTrace,replacementIdentity,opts,true,99040) is{First:5},"different initiator does not inherit previous progress");
// Repeated UI addon recreation at unchanged native time is not countdown motion.
sync.Clear();
var stalled=new CountdownNativeSample(true,true,true,50,60,10f,10f);
sync.Observe(stalled,true,100000);
for(int i=1;i<=30;i++)
{
    var alternated=stalled with {Addon=i%2==0?50u:0u,Showing=i%2==0};
    sync.Observe(alternated,true,100000+i*20);
    if(i>18)Need(sync.Left(alternated,100000+i*20) is null,"frozen raw countdown cannot renew progress by addon churn");
}
var resumedAddon=stalled with {Addon=52,Left=9.98f};
sync.Observe(resumedAddon,true,100620);
Need(sync.Left(resumedAddon,100620) is not null,"genuine new progress can restore fresh evidence");
var abruptSame=stalled with {Addon=53,Left=8f,Before=8.1f};
sync.Observe(abruptSame,true,100640);
Need(sync.CountingScene(addonTrace,abruptSame,opts,true,100640) is {First:8},
    "large same-initiator native jump is a restart, not same-countdown continuity");
var cancelSame=abruptSame with {Active=false,Showing=false,Left=0f};
sync.Observe(cancelSame,false,100660);
Need(sync.Left(cancelSame,100660) is null&&!sync.CanCoverNow(cancelSame,100660,true,true,false),
    "cancellation cannot keep a covered native countdown");

var divergent=new CountdownNativeSample(true,true,true,7,8,5.99f,6.02f);
sync.Clear();sync.Observe(divergent,true,60900);
Need(sync.CountingScene(nt,divergent,opts,true,60900) is {Number:6,Label:"6"}&&
    sync.CountingScene(nt,divergent,opts,false,60900) is {Number:6,Label:"6"},
    "same-source current field wins over preceding sample even across exact integer boundary");
var r0=new CountdownNativeSample(true,true,true,7,8,12f,12.05f);
sync.Clear();sync.Observe(r0,true,61000);
Need(sync.CountingScene(nt,r0,opts,true,61000) is {Number:12,Old:null},"late observation immediately current, no guessed 30");
var r1=r0 with {Left=11.99f};sync.Observe(r1,true,61010);
var currentProof=sync.CountingScene(nt,r1,opts,true,61010)!.Value;
Need(sync.RecordDraw(r1,61010,currentProof,true,true,true,false),"current tick proof");
Need(!sync.RecordDraw(r1,61010,currentProof with{AgeMs=1},true,true,true,false)&&
    !sync.RecordDraw(r1,61010,currentProof with{Old=new OldNumber("13",1,1)},true,true,true,false)&&
    !sync.RecordDraw(r1,61010,currentProof with{IntroMs=1},true,true,true,false),
    "decorative-only or prior numeral never sufficient coverage");
Need(sync.CountingScene(nt,r1 with {Left=20f},opts,true,61011) is null,"unobserved restart can't reuse old lease");
var restart=r1 with {Addon=9,Initiator=10,Left=20f};sync.Observe(restart,true,61020);
Need(sync.CountingScene(nt,restart,opts,true,61020) is {Number:20,First:20,Old:null},"new identity restarts immediately with correct native total");
Need(!sync.CanCoverNow(restart,61020,true,true,false),"restart never carries old cover proof");
foreach(var end in new[]{restart with {Left=0},restart with {Active=false,Showing=false},default})
{
    sync.Observe(end,false,61030);
    Need(sync.CountingScene(nt,end,opts,true,61030) is null&&!sync.CanCoverNow(end,61030,true,true,false),
        "cancel/zero/unknown releases all live numeric authority");
    sync.Observe(restart,true,61031);
}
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
    cover.Covered();lifecycle.Raise(ev,gui.Address);active=false;cover.Check();
    Need(original.IsVisible,"disabling the live scope restores native addon");
    active=true;now+=10;sync.Observe(liveRaw,true,now);sync.RecordDraw(liveRaw,now,sync.CountingScene(nt,liveRaw,opts,true,now),true,true,true,false);
    cover.Covered();lifecycle.Raise(ev,gui.Address);throwRead=true;cover.Check();Need(original.IsVisible&&log.ErrorCount==1,"reader exception fails open");
    throwRead=false;now+=10;sync.Observe(liveRaw,true,now);sync.RecordDraw(liveRaw,now,sync.CountingScene(nt,liveRaw,opts,true,now),true,true,true,false);
    cover.Covered();lifecycle.Raise(ev,gui.Address);external=true;lifecycle.Raise(ev,gui.Address);Need(original.IsVisible,"external conflict restores from actual callback");
    external=false;now+=10;sync.Observe(liveRaw,true,now);sync.RecordDraw(liveRaw,now,sync.CountingScene(nt,liveRaw,opts,true,now),true,true,true,false);
    cover.Covered();lifecycle.Raise(ev,gui.Address);now+=101;cover.Check();Need(original.IsVisible,"100ms draw/sample lease expires even though native addon lease longer");
    foreach(var end in new[]{liveRaw with{Left=0},liveRaw with{Active=false,Showing=false},default})
    {
        now+=10;sync.Observe(liveRaw,true,now);
        Need(sync.RecordDraw(liveRaw,now,sync.CountingScene(nt,liveRaw,opts,true,now),true,true,true,false),"ready before end");
        cover.Covered();lifecycle.Raise(ev,gui.Address);Need(!original.IsVisible,"verified replacement hides");
        sync.Observe(end,false,++now);cover.Check();Need(original.IsVisible,"native cancel/zero/missing restores before START");
    }
    now+=10;sync.Observe(liveRaw,true,now);
    Need(sync.RecordDraw(liveRaw,now,sync.CountingScene(nt,liveRaw,opts,true,now),true,true,true,false),"ready before unload");
    cover.Covered();lifecycle.Raise(ev,gui.Address);Need(!original.IsVisible,"hidden at unload");
    cover.Dispose();Need(original.IsVisible&&lifecycle.Count==0,"unload restores native visibility and unregisters");
    cover=new StandardCount(lifecycle,gui,log,()=>now,()=>sync.CanCoverNow(liveRaw,now,opted,active,external));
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
var nativeTimer=new DebuffTracker(640);
nativeTimer.Update([new(18,2,36.02f,5,5)],1000);
var statusRow=nativeTimer.Rows[0];
Need(DebuffDisplayTimer.Quantize(statusRow.Remaining).Number==37,"old cached sample reproduces 37 at second crossing");
DebuffDisplayTimer.Refresh(nativeTimer.Rows,[new(18,2,35.99f,5,5)]);
Need(statusRow.DisplayRemaining==35.99f&&DebuffDisplayTimer.Quantize(statusRow.DisplayRemaining.Value).Number==36&&statusRow.Remaining==36.02f,"fresh native sample matches observed 36 without mutating tracker");
foreach(var (remaining,expected) in new[]{(58.9f,59),(54.9f,55),(50.9f,51)})
{
    DebuffDisplayTimer.Refresh(nativeTimer.Rows,[new(18,2,remaining,5,5)]);
    Need(statusRow.DisplayRemaining==remaining&&DebuffDisplayTimer.Quantize(statusRow.DisplayRemaining.Value).Number==expected,"native seconds match refreshed frame; no constant subtraction");
}
foreach(SeenDebuff[] samples in new SeenDebuff[][]{[],[new(18,2,0f,5,5)],[new(18,2,float.NaN,5,5)],[new(18,3,35,5,5)],[new(18,2,35,4,4)],[new(18,2,35,5,5),new(18,2,34,5,5)]})
{
    DebuffDisplayTimer.Refresh(nativeTimer.Rows,samples);
    Need(statusRow.DisplayRemaining is null&&nativeTimer.Rows.Count==1&&statusRow.Remaining==36.02f,"unknown/expired/mismatch/duplicate suppress stale number but keep animation");
}
nativeTimer.Update([new(18,2,59,6,6)],1100);
DebuffDisplayTimer.Refresh(nativeTimer.Rows,[new(18,2,58.8f,6,6)]);
Need(statusRow.DisplayRemaining==58.8f&&statusRow.Stacks==6,"refreshed stack matching");
nativeTimer.Update([],1200);DebuffDisplayTimer.Refresh(nativeTimer.Rows,[]);
Need(statusRow.DisplayRemaining is null&&nativeTimer.Rows.Count==1,"missing grace keeps icon not second");
nativeTimer.Update([],1500);DebuffDisplayTimer.Refresh(nativeTimer.Rows,[new(18,2,58.8f,6,6)]);
Need(statusRow.EndedMs is not null&&statusRow.DisplayRemaining is null,"ended row cannot regain stale timer");
Need(DebuffDisplayTimer.Quantize(60f)==(1,true)&&DebuffDisplayTimer.Quantize(59.9f)==(60,false)&&DebuffDisplayTimer.Quantize(120f)==(2,true),"preserve prior minute/second formatting");
rows.Update(f,1600,_=>42);
Need(rows.Rows[0].DisplayRemaining==rows.Rows[0].Remaining&&!rows.Rows[0].NativeTimerRequired,"synthetic timeline countdown unaffected");
var ds=new DebuffBand.Settings{TimelineX=float.NaN,TimelineY=.3f};ds.Repair();
Need(ds.TimelineX is null&&ds.TimelineY is null,"repair rejects malformed position");
Need(TimelineLanePlacement.Saved(ds)==new Vector2(.66f,.82f),"opposite timeline default");
Need(VisualFrame.Read(JsonSerializer.Serialize(f),1501)==VisualFrame.Off,"legacy stale frame rejected");
Console.WriteLine($"PASS {n} built-in visual gate, independent drag/reset/save/cancel, original countdown scene and phase/death tests");
