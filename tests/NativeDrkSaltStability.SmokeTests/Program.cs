using System.Numerics;
using Xaiver.Dalamud;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Game.ClientState.Objects.Types;
using Dalamud.Game.ClientState.Conditions;
static void Check(bool ok,string why) { if(!ok)throw new Exception(why); }
var actor=new Player(1,new(32),2,3,Vector3.Zero);
var enemy=new Enemy(4,5,new(4,0,0),1,true);
Plugin.ObjectTable.LocalPlayer=actor;
void Place(Enemy value) { Plugin.TargetManager.Target=Plugin.ObjectTable.Enemy=value; }
Place(enemy);
var native=new XaiverDrkSaltNative();
for(long t=0;t<=900;t+=100)
    Check(native.Observe(actor,enemy,t)==(t==900),"actual sender observer must wait full window");
Plugin.TargetManager.Target=null;
Check(!native.Observe(actor,enemy,950),"native visible target loss immediately resets");
Place(enemy);
Check(!native.Observe(actor,enemy,1000),"same target after loss cannot reuse aged proof");
for(long t=1100;t<=1900;t+=100) native.Observe(actor,enemy,t);
var moving=enemy with {Position=new(4.3f,0,0)};
Place(moving);
Check(!native.Observe(actor,enemy,1950),"fresh object table geometry overrides old request");
Place(moving with {Damageable=false});
Check(!native.Observe(actor,moving,2000),"fresh invulnerability blocks");
var far=enemy with {Position=new(6.1f,0,0)};
Place(far);
for(long t=2100;t<=3100;t+=100) Check(!native.Observe(actor,far,t),"stable but outside actual field");
var closer=actor with { Position=new(.2f,0,0)};
Plugin.ObjectTable.LocalPlayer=closer;
Check(native.Observe(closer,far,3200),"stationary enemy in new actual field range");
Plugin.Condition[ConditionFlag.InCombat]=false;
Check(!native.Observe(closer,far,3250),"combat end resets");
Plugin.Condition[ConditionFlag.InCombat]=true;
Check(!native.Observe(closer,far,3300),"repull fresh observation");
Plugin.Transitioning=true;
Check(!native.Observe(closer,far,3350),"transition blocks");
Console.WriteLine("PASS actual native ground observer: same current target, fresh table position, invulnerability, range, combat and transition.");
