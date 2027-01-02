using XaiverRotation.Engine;
int failed=0,passed=0;
void Check(bool result,string message){if(!result){failed++;Console.WriteLine("FAIL "+message);}else{passed++;Console.WriteLine("PASS "+message);}}
RouteHarness h=new();
h.Tick();
Check(h.mudra!=XaiverMudraProgress.Inactive&&h.Attempts.Count==0,"native Rabbit not ready: retain only owned recovery");
h.now=1300;h.native.Status=0;h.Tick();
Check(h.mudra==XaiverMudraProgress.Inactive&&h.Attempts.SequenceEqual(new uint[]{2272})&&h.mudraRetryAfter==3800,"next native-ready Rabbit safely clears exactly once");
h.Tick();Check(h.Attempts.Count==1,"no duplicate submission after accepted clear");
h=new(){AllowSubmit=false};h.native.Status=0;h.Tick();
Check(h.mudra!=XaiverMudraProgress.Inactive&&h.Attempts.SequenceEqual(new uint[]{2272}),"native reject retains bounded owned recovery");
h.now=1300;h.AllowSubmit=true;h.Tick();
Check(h.mudra==XaiverMudraProgress.Inactive&&h.Attempts.SequenceEqual(new uint[]{2272,2272}),"retry accepted native Rabbit");
h=new();h.Tick();h.native.Stage=2267;h.native.Status=0;h.Tick();Check(h.Attempts.Count==0&&h.mudra==XaiverMudraProgress.Inactive,"failed route must not resume if native changes to Raiton");
h=new();h.Tick();h.now=4501;h.native.Status=0;h.Tick();Check(h.Attempts.Count==0&&h.mudra==XaiverMudraProgress.Inactive,"original ownership timeout remains exact");
h=new();h.Tick();h.enemy=51;h.native.Status=0;h.Tick();Check(h.Attempts.Count==0&&h.mudra==XaiverMudraProgress.Inactive,"changed target cannot recover old route");
h=new();h.Tick();h.Disabled.Add("Rabbit Medium");h.native.Status=0;h.Tick();Check(h.Attempts.Count==0&&h.mudra==XaiverMudraProgress.Inactive,"disabled Rabbit is never sent");
h=new();h.Tick();h.Disabled.Add("Ninjutsu");h.native.Status=0;h.Tick();Check(h.Attempts.Count==0&&h.mudra==XaiverMudraProgress.Inactive,"disabled root is never sent");
h=new();h.Tick();Plugin.Allow=false;h.native.Status=0;h.Tick();Check(h.Attempts.Count==0&&h.mudra==XaiverMudraProgress.Inactive,"native root/variant permission denial never sends");
Plugin.Allow=true;
h=new(){mudra=XaiverMudraProgress.Inactive};h.native.Status=0;h.Tick();Check(h.Attempts.Count==0,"manual Rabbit unowned");
h=new();h.native.Status=0;h.Tick();Check(h.Attempts.SequenceEqual(new uint[]{2272})&&h.mudra==XaiverMudraProgress.Inactive,"normal immediately ready recovery preserved");
h=new();h.native.Stage=2267;h.native.Status=0;h.Tick();Check(h.Attempts.SequenceEqual(new uint[]{2267})&&h.mudra==XaiverMudraProgress.Inactive,"normal Raiton route unchanged");
Check(h.NativeAttempts.SequenceEqual(new uint[]{2260})&&h.Accepted.SequenceEqual(new uint[]{2267}),"normal route native base vs derived logical acceptance");
h=new();h.native.Status=0;h.Tick();Check(h.NativeAttempts.SequenceEqual(new uint[]{2260})&&h.NativeTargets.SequenceEqual(new ulong[]{h.Self})&&h.Accepted.SequenceEqual(new uint[]{2272}),"Rabbit native base self target, derived receipt retained");
h=new(){StageAtGate=2272};h.native.Stage=2267;h.native.Status=0;h.Tick();Check(h.NativeAttempts.Count==0&&h.Accepted.Count==0,"final live stage changed to Rabbit: refuse, never derived fallback");
h=new(){StageAtGate=2260};h.native.Status=0;h.Tick();Check(h.NativeAttempts.Count==0&&h.Accepted.Count==0,"Rabbit expired after planning: refuse");
h=new(){StatusAtGate=1};h.native.Stage=2267;h.native.Status=0;h.Tick();Check(h.NativeAttempts.Count==0,"final readiness changed: refuse");
h=new(){Speculative=true};h.native.Status=0;h.Tick();Check(h.NativeAttempts.Count==0,"no speculative queue for owned Rabbit");
h=new(){RangeBlocked=true};h.native.Stage=2267;h.native.Status=0;h.Tick();Check(h.NativeAttempts.Count==0&&h.mudraRangeRejectedTarget==50&&h.mudraRangeRejectedRow==2267,"range veto preserved and same rejected result remembered");
h.RangeBlocked=false;h.Tick();Check(h.NativeAttempts.SequenceEqual(new uint[]{2260})&&h.mudraRangeRejectedRow==0,"owned route resumes when actual native veto clears");
h=new(){TrainingBlocked=true};h.native.Stage=2267;h.native.Status=0;h.Tick();Check(h.NativeAttempts.Count==0,"training veto preserved");
h=new(){AllowSubmit=false};h.native.Status=0;h.Tick();Check(h.NativeAttempts.SequenceEqual(new uint[]{2260})&&h.Accepted.Count==0,"base rejection has no derived retry or accepted receipt");
h=new();h.native.Status=0;h.native.ActionQueued=true;h.Tick();Check(h.NativeAttempts.Count==0,"native queue veto at final gate");
h=new();Check(h.Direct(18873,50)&&h.NativeAttempts.SequenceEqual(new uint[]{18873}),"TCJ submission remains exact variant");
h=new();Check(h.Direct(2261,h.Self)&&h.NativeAttempts.SequenceEqual(new uint[]{2261}),"mudra input stays exact");
// The actual live start block must retain true-ready ownership over an early filler.
foreach (var (label, start) in new[] {
    ("Kassatsu enhanced", new MudraStartHarness{KassatsuActive=true,Charges=0}),
    ("near-cap paid", new MudraStartHarness{Charges=1,Refill=.5f}),
    ("already capped", new MudraStartHarness{Charges=2,Refill=null}),
    ("Suiton setup", new MudraStartHarness{Charges=1,Refill=15,SetupSuiton=true}),
    ("manually activated Kassatsu with 60 disabled", new MudraStartHarness{KassatsuActive=true,Charges=0,No60=true})
})
{
    start.Tick(true);
    Check(start.Sent==0&&start.Attempts==0&&start.mudra==XaiverMudraProgress.Inactive,label+" early .35s reserves true-ready lane");
    start.Tick(false);
    Check(start.Sent==(start.KassatsuActive?18806u:2259u)&&start.Attempts==1&&start.mudra!=XaiverMudraProgress.Inactive,label+" true-ready sends exactly one first hand");
    start.Tick(false);Check(start.Sent==0&&start.Attempts==0,label+" committed sequence stays owned");
}
foreach (var (label,start) in new [] {
    ("disabled route",new MudraStartHarness{Disabled=true}),
    ("native denied",new MudraStartHarness{NativeBlocked=true}),
    ("range blocked",new MudraStartHarness{RangeBlocked=true}),
    ("no pressure",new MudraStartHarness{Refill=15}),
    ("unknown refill",new MudraStartHarness{Refill=null}),
    ("overcap toggle off",new MudraStartHarness{NoOvercap=true}),
    ("no paid charge",new MudraStartHarness{Charges=0}),
    ("pending Kassatsu",new MudraStartHarness{KassatsuPending=true}),
    ("awaiting consumption",new MudraStartHarness{KassatsuActive=true,AwaitingConsumption=true}),
    ("expired Kassatsu",new MudraStartHarness{KassatsuActive=true,KassatsuSeconds=.5f}),
    ("retry backoff",new MudraStartHarness{RetryBlocked=true}),
    ("missing input",new MudraStartHarness{InputMissing=true}),
    ("missing jutsu",new MudraStartHarness{JutsuMissing=true}),
    ("imminent strike protected",new MudraStartHarness{HoldStrike=true})
})
{
    start.Tick(true);Check(start.Sent==2240&&start.Attempts==0,label+" retains ordinary prequeue");
}
foreach(var start in new[]{new MudraStartHarness{TargetGone=true},new MudraStartHarness{ReceiptPending=true},
    new MudraStartHarness{Manual=true},new MudraStartHarness{CommittedTcj=true}})
{
    start.Tick(true);Check(start.Sent==0&&start.Attempts==0,"prior native target/receipt/manual/TCJ gate remains closed");
}
var cancel=new MudraStartHarness{KassatsuActive=true,Charges=0};cancel.Tick(true);
cancel.KassatsuActive=false;cancel.Tick(false);
Check(cancel.Sent==2240&&cancel.Attempts==0,"Kassatsu vanishes before ready: release reservation, no stale action");
var targetMoved=new MudraStartHarness();targetMoved.Tick(true);targetMoved.RangeBlocked=true;targetMoved.Tick(false);
Check(targetMoved.Sent==2240&&targetMoved.Attempts==0,"range changes before ready: release reservation");
// Independent opening issue: the current opener intentionally holds its strike
// until 6s, so an imminent paid refill at 2s can be used without displacing it.
foreach(var (label,start) in new[]{
    ("opening near-cap",new MudraStartHarness{OpeningElapsed=2000,ShadowWalker=12,Refill=.5f}),
    ("opening already capped",new MudraStartHarness{OpeningElapsed=2000,ShadowWalker=12,Charges=2,Refill=null}),
    ("opening Fuma budget",new MudraStartHarness{OpeningElapsed=3400,ShadowWalker=12,Refill=.5f,PaidRoute=XaiverMudraRoute.Fuma}),
    ("opening Katon budget",new MudraStartHarness{OpeningElapsed=2500,ShadowWalker=12,Refill=.5f,PaidRoute=XaiverMudraRoute.Katon})
})
{
    start.Tick(true);
    Check(start.Sent==0&&start.Attempts==0,label+" cannot steal true-ready with filler");
    start.Tick(false);
    Check(start.Sent==2259&&start.Attempts==1&&start.mudra!=XaiverMudraProgress.Inactive,label+" starts legally before opening strike window");
}
foreach(var (label,start) in new[]{
    ("opening imminent strike",new MudraStartHarness{OpeningElapsed=5000,ShadowWalker=12,Refill=.5f}),
    ("opening strike already eligible",new MudraStartHarness{OpeningElapsed=6100,ShadowWalker=12,Refill=.5f}),
    ("opening short shadow",new MudraStartHarness{OpeningElapsed=2000,ShadowWalker=5,Refill=.5f}),
    ("opening distant cap",new MudraStartHarness{OpeningElapsed=2000,ShadowWalker=12,Refill=4.1f}),
    ("opening unknown cap",new MudraStartHarness{OpeningElapsed=2000,ShadowWalker=12,Refill=null}),
    ("opening anti-overcap off",new MudraStartHarness{OpeningElapsed=2000,ShadowWalker=12,Refill=.5f,NoOvercap=true}),
    ("opening disabled route",new MudraStartHarness{OpeningElapsed=2000,ShadowWalker=12,Refill=.5f,Disabled=true}),
    ("opening native denied",new MudraStartHarness{OpeningElapsed=2000,ShadowWalker=12,Refill=.5f,NativeBlocked=true}),
    ("opening blocked range",new MudraStartHarness{OpeningElapsed=2000,ShadowWalker=12,Refill=.5f,RangeBlocked=true}),
    ("opening pending Kassatsu",new MudraStartHarness{OpeningElapsed=2000,ShadowWalker=12,Refill=.5f,KassatsuPending=true}),
    ("opening planned three-sign shadow setup",new MudraStartHarness{OpeningElapsed=2000,ShadowWalker=12,Refill=.5f,SetupSuiton=true})
})
{
    start.Tick(true);Check(start.Sent==2240&&start.Attempts==0,label+" preserves strike/native guard and ordinary lane");
}
// Consecutive native samples across every supported owned result. First input was
// admitted by the source-linked start harness above. Simulate receipt progression,
// including a delayed status, native rejection, and one exact base-slot cast.
foreach(var (route,second,third,result) in new (XaiverMudraRoute,uint,uint,uint)[]{
    (XaiverMudraRoute.Fuma,0,0,2265),(XaiverMudraRoute.Raiton,2261,0,2267),
    (XaiverMudraRoute.Katon,2259,0,2266),(XaiverMudraRoute.Hyosho,2263,0,16492),
    (XaiverMudraRoute.Goka,2259,0,16491),(XaiverMudraRoute.Suiton,2261,2263,2271),
    (XaiverMudraRoute.Huton,2261,2259,2269)})
{
    var lane=new RouteHarness{now=100,mudraRoute=route,mudra=second==0?XaiverMudraProgress.AwaitingSingle:XaiverMudraProgress.AwaitingFirst};
    lane.native.Status=0;lane.native.Stage=2260;lane.Tick();
    Check(lane.NativeAttempts.Count==0,route+" waits for exact first native morph");
    lane.now+=100;lane.native.Stage=2265;
    if(second!=0){
        lane.native.Status=565;lane.Tick();Check(lane.NativeAttempts.Count==0&&lane.mudra==XaiverMudraProgress.AwaitingFirst,route+" native sign denial cannot advance");
        lane.native.Status=0;lane.Tick();Check(lane.NativeAttempts.SequenceEqual(new[]{second})&&lane.mudra==XaiverMudraProgress.AwaitingSecond,route+" second accepted sign");
        lane.Tick();Check(lane.NativeAttempts.Count==1,route+" stale Fuma result cannot repeat second sign");
    }
    if(third!=0){
        lane.now+=100;lane.native.Stage=2267;lane.Tick();Check(lane.NativeAttempts.SequenceEqual(new[]{second,third})&&lane.mudra==XaiverMudraProgress.AwaitingThird,route+" accepted third sign");
        lane.Tick();Check(lane.NativeAttempts.Count==2,route+" stale Raiton result cannot repeat third sign");
    }
    lane.now+=100;lane.native.Stage=result;lane.Tick();
    var expected=new[]{second,third,2260u}.Where(x=>x!=0).ToArray();
    Check(lane.NativeAttempts.SequenceEqual(expected)&&lane.Accepted.LastOrDefault()==result&&lane.mudra==XaiverMudraProgress.Inactive,route+" exact native base-slot result once, logical result receipt and release");
    lane.Tick();Check(lane.NativeAttempts.SequenceEqual(expected),route+" no subsequent duplicate receipt");
}
Console.WriteLine($"{passed} passed, {failed} failed");return failed==0?0:1;
