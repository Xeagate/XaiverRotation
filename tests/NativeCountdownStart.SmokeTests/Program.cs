using Xaiver.Dalamud;
using XaiverRotation.Engine;
using CountdownFlare.Reading;
using CountdownFlare.Drawing;
using Dalamud.Game.Addon.Lifecycle;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Component.GUI;
int checks=0,failed=0;
void Need(bool pass,string name){checks++;if(!pass){failed++;if(failed<=15)Console.WriteLine("FAIL "+name);}}
CountdownNativeSample Raw(float left,float before,bool active=true,bool showing=true,uint addon=40,uint initiator=50,nint address=1234,bool available=true)=>
#if RELEASED_483
 new(available,active,showing,addon,initiator,left,before);
#else
 new(available,active,showing,addon,initiator,left,before,address);
#endif
Scene? Live(CountdownDisplaySync sync,CountTracker tracker,CountdownNativeSample raw,SceneOptions options,long now)=>
#if RELEASED_483
 sync.CountingScene(tracker,raw,options,true,now);
#else
 sync.LiveScene(tracker,raw,options,now);
#endif
var gate=new BuiltInCountdownGate();var evidence=new XaiverVisualCountdownEvidence();var tracker=new CountTracker();var sync=new CountdownDisplaySync();
void Reset(){sync.Clear();tracker.Clear();evidence.Reset();gate=new();}
void Observe(CountdownNativeSample raw,long now){var n=evidence.Read(raw.Available,raw.Active,raw.Showing,raw.Addon,raw.Initiator,raw.Left,raw.Before,now);if(n.Available&&gate.Accept(n.NativeBusy)){sync.Observe(raw,n.Active,now);tracker.Update(new(n.Active,n.Left,n.Before,n.Showing),now);}else{sync.Clear();tracker.Clear();}}
var migrated=CountdownDisplaySettings.Load("""{"Enabled":false,"HideStandard":false,"Start":false,"Calm":true,"Sound":true,"HideText":true,"Decimals":2,"From":4,"Size":120,"X":0.2,"Y":0.7}""");
Need(!migrated.Enabled&&migrated.HideStandard&&migrated.Start&&!migrated.Calm&&!migrated.Sound&&!migrated.HideText&&migrated.Decimals==2&&migrated.From==4&&migrated.Size==120&&migrated.X==.2f&&migrated.Y==.7f,"legacy OFF retained, one mode forced and visual settings retained");
foreach(var digits in new[]{0,1,2})foreach(var fps in new[]{30,60,120})foreach(var party in new[]{false,true})foreach(var clearsIds in new[]{false,true}){
 Reset();var dt=(long)Math.Ceiling(1000.0/fps);long start=10000;long now=start-4*dt;float left=(start-now)/1000f;var opts=new SceneOptions(30,digits,false,true);
 for(;now<start;now+=dt){left=(start-now)/1000f;var raw=Raw(left,left+dt/1000f,!party,true);Observe(raw,now);Need(Live(sync,tracker,raw,opts,now)is{IsStart:false},"positive authoritative raw numeric before zero");}
 var zero=Raw(0,left,!party,true);Observe(zero,now);
 // A natural inactive-zero party sample is not proof yet; next negative raw crossing is.
 if(party){Need(Live(sync,tracker,zero,opts,now)is null,"inactive zero alone cannot claim a START");now+=dt;}
 var terminal=Raw(party?-dt/1000f:0,party?0:left,!party&&!clearsIds,!clearsIds,clearsIds?0u:40u,clearsIds?0u:50u);
 Observe(terminal,now);var scene=Live(sync,tracker,terminal,opts,now);
 Need(scene is {IsStart:true,Number:0},"native crossing generates the original custom START");
 Need(scene?.Decimals==(digits==0?"":digits==1?".0":".00"),"original START decimal presentation");
 Need(!sync.CanCoverNow(terminal,now,true,true,false,digits),"no cover prior to actual custom effect draw");
 Need(!sync.RecordDraw(terminal,now,scene,false,true,true,false,digits),"renderer failure immediately preserves native START");
 Need(sync.RecordDraw(terminal,now,scene,true,true,true,false,digits)&&sync.CanCoverNow(terminal,now,true,true,false,digits),"actual matching START effect owns exact native addon after draw");
 Need(!sync.CanCoverNow(terminal,now,true,false,false,digits)&&!sync.CanCoverNow(terminal,now,true,true,true,digits),"disabled or competing timer never holds native cover");
 Need(!sync.RecordDraw(terminal,now,scene is {} x?x with{AgeMs=x.AgeMs+1}:null,true,true,true,false,digits),"modified/nonmatching START phase refuses native cover");
 long crossed=now;
 for(int i=1;i<=10;i++){
   now=crossed+i*dt;terminal=Raw(-i*dt/1000f-(party?dt/1000f:0),-(i-1)*dt/1000f,false,!clearsIds,clearsIds?0u:40u,clearsIds?0u:50u);Observe(terminal,now);
   var next=Live(sync,tracker,terminal,opts,now);Need(next is {IsStart:true},"continued original START animation frames");
   Need(next is {} actual&&actual==Scene.At(actual.First,-actual.AgeMs/1000f,opts),"actual frame matches original preview geometry math");
   Need(sync.RecordDraw(terminal,now,next,true,true,true,false,digits),"revalidate fresh actual render on same addon");
 }
 now=crossed+1900;Observe(Raw(-1.9f,-1.8f,false,false,0,0),now);
 Need(Live(sync,tracker,terminal,opts,now)is null&&!sync.CanCoverNow(terminal,now,true,true,false,digits),"expired START releases and never repeats");
}
var o=new SceneOptions(30,0,false,true);
void Near(long now=2000,nint address=1234){Reset();Observe(Raw(.1f,.15f,address:address),now);Observe(Raw(.02f,.1f,address:address),now+80);}
Near();var cancel=Raw(0,.02f,false,false,0,0);Observe(cancel,2100);Need(Live(sync,tracker,cancel,o,2100)is null,"inactive cancellation zero is not START");Observe(cancel,2300);Need(Live(sync,tracker,cancel,o,2300)is null,"cancel never becomes START via wall clock");
foreach(var bad in new[]{Raw(-.01f,.02f,false,false,99,50),Raw(-.01f,.02f,false,false,40,99),Raw(-.01f,.02f,false,false,0,0,5678),Raw(float.NaN,.02f,false,false,0,0),Raw(-.01f,.02f,false,false,0,0,available:false),Raw(-1.97f,.02f,false,false,0,0),Raw(-.01f,5,false,false,0,0)}){Near();Observe(bad,2110);Need(Live(sync,tracker,bad,o,2110)is null,"unrelated identity/address/missing/invalid/late/implausible previous sample never START");}
Near();var stale=Raw(-.01f,.02f,false,false,0,0);Observe(stale,2300);Need(Live(sync,tracker,stale,o,2300)is null,"stale near-zero anchor never starts custom effect");
Near();var rebuilt=Raw(-.01f,.02f,false,true,40,50,5678);Observe(rebuilt,2110);
var rebuiltScene=Live(sync,tracker,rebuilt,o,2110);Need(rebuiltScene is{IsStart:true},"fresh exact agent identity permits START rendering through an addon rebuild");
Need(!sync.CanCoverNow(rebuilt,2110,true,true,false),"rebuilt addon cannot inherit previous native cover proof");
Need(sync.RecordDraw(rebuilt,2110,rebuiltScene,true,true,true,false)&&sync.CanCoverNow(rebuilt,2110,true,true,false),"rebuilt same native event only covers after its own actual draw receipt");
var changedAgain=Raw(-.02f,-.01f,false,true,40,50,6789);Need(!sync.CanCoverNow(changedAgain,2120,true,true,false),"new address after draw before callback never inherits lease");
Observe(changedAgain,2120);Need(Live(sync,tracker,changedAgain,o,2120)is{IsStart:true},"native exact event retains original animation through known rebuild");
Need(sync.RecordDraw(changedAgain,2120,Live(sync,tracker,changedAgain,o,2120),true,true,true,false),"actual new address draw re-proves cover");
var clearIds=Raw(-.03f,-.02f,false,false,0,0,6789);Observe(clearIds,2130);Need(Live(sync,tracker,clearIds,o,2130)is{IsStart:true}&&sync.CanCoverNow(clearIds,2130,true,true,false),"same newly verified address remains tied to native event when agent keys clear");
var unknownAddress=Raw(-.04f,-.03f,false,false,0,0,7890);Need(!sync.CanCoverNow(unknownAddress,2140,true,true,false),"unknown address after keys clear cannot cover");
Near();var beforeDraw=Raw(-.01f,.02f,false,true,40,50,1234);Observe(beforeDraw,2110);
var between=Raw(-.02f,-.01f,false,true,40,50,5678);var betweenScene=Live(sync,tracker,between,o,2120);
Need(sync.RecordDraw(between,2120,betweenScene,true,true,true,false),"exact new address observed by draw before framework sample can prove its own cover");
var callbackCleared=Raw(-.025f,-.02f,false,false,0,0,5678);Need(sync.CanCoverNow(callbackCleared,2125,true,true,false),"callback keys may clear after proved same new draw address, no transfer to unknown addon");
Near();var crossing=Raw(-.01f,.02f,false,false,0,0);Observe(crossing,2110);var firstStart=Live(sync,tracker,crossing,o,2110);
var correction=Raw(.005f,0,true,true);Observe(correction,2120);
Need(!sync.CanCoverNow(correction,2120,true,true,false),"tiny post-zero raw correction never keeps native cover");
var corrected=Raw(-.025f,.005f,false,false,0,0);Observe(corrected,2130);
var afterCorrection=Live(sync,tracker,corrected,o,2130);Need(firstStart is {IsStart:true}&&afterCorrection is {IsStart:true}&&afterCorrection.Value.AgeMs>firstStart.Value.AgeMs,"tiny post-zero correction cannot restart original START epoch");
Near();sync.Clear();Observe(stale,2110);Need(Live(sync,tracker,stale,o,2110)is null,"disabled/reset/load alone cannot resurrect old START");
Near();gate.Unsafe();Observe(stale,2110);Need(Live(sync,tracker,stale,o,2110)is null,"unsafe zone/death scope loses previous countdown");
Near();var restart=Raw(20,20.1f,true,true,41,51);Observe(restart,2100);Need(Live(sync,tracker,restart,o,2100)is{IsStart:false,Number:20},"fresh countdown interruption immediately shows new number, not old START");
Reset();var noAddon=Raw(4,4.1f,true,false,0,0,0);Observe(noAddon,1000);Need(Live(sync,tracker,noAddon,o,1000)is{IsStart:false,Number:4},"full rendering below five even before native addon appears");
Need(!sync.RecordDraw(noAddon,1000,Live(sync,tracker,noAddon,o,1000),true,true,true,false),"no addon proof leaves native visibility untouched");
unsafe{
 var gui=new MockGui();var lifecycle=new MockLifecycle();var log=new MockLog();AtkUnitBase addon=new(){IsVisible=true}, staleAddon=new(){IsVisible=true};gui.Address=(nint)(&addon);
 Near(address:gui.Address);long now=2110;var term=Raw(-.01f,.02f,false,false,0,0,gui.Address);Observe(term,now);
 using var cover=new StandardCount(lifecycle,gui,log,()=>now,()=>sync.CanCoverNow(term,now,true,true,false));
 lifecycle.Raise(AddonEvent.PreDraw,gui.Address);Need(addon.IsVisible,"native actual callback stays visible before START draw proof");
 var scene=Live(sync,tracker,term,o,now);var completed=sync.RecordDraw(term,now,scene,true,true,true,false);Need(completed,"real START synchronous proof");
 if(completed)cover.Covered();lifecycle.Raise(AddonEvent.PreDraw,(nint)(&staleAddon));Need(staleAddon.IsVisible,"stale same-name lifecycle callback cannot claim a different address");lifecycle.Raise(AddonEvent.PreDraw,gui.Address);Need(!addon.IsVisible,"actual StandardCount callback hides only same native START addon");
 sync.RecordDraw(term,now,scene,false,true,true,false);cover.Check();Need(addon.IsVisible,"actual renderer failure restores same native addon immediately");
 completed=sync.RecordDraw(term,now,scene,true,true,true,false);if(completed)cover.Covered();lifecycle.Raise(AddonEvent.PreDraw,gui.Address);sync.Clear();cover.Check();Need(addon.IsVisible,"actual reset restores native START addon");
}
Console.WriteLine($"Native countdown full custom START: {checks-failed}/{checks}; failures={failed}");return failed==0?0:1;
