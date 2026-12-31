using System.Numerics;
using Dalamud.Plugin;
using Xaiver.Dalamud;

const string mtr = "MappingTheRealm", legacy = "vnavmesh";
int checks=0;
void Assert(bool b, string msg) { checks++; if (!b) throw new Exception(msg); }
Fake Setup(params string[] names) { var f=new Fake(); foreach(var n in names)f.Plugins.Add(new(n,new Version(2,0,0,7))); return f; }
XaiverVnavPositionalFallback Fallback(Fake f) => new(f,"BossModReborn");
void Tick(XaiverVnavPositionalFallback x,long t=1000, Func<Vector3,bool>? safe=null) => x.Tick(1,2,3,"Rear",9999,t,new(2,0,0),Vector3.Zero,0,1,safe??(_=>true),120);
List<Vector3> GoodPath(Fake f) => [new(2,0,-1), f.Destination];
foreach(var name in new[]{mtr,legacy})
{
    var f=Setup(name);var x=Fallback(f);
    Assert(XaiverVnavPositionalFallback.ReadConnectionStatus(f).Contains(name),"provider status");
    Assert(f.Queries==0&&f.Moves==0&&f.Stops==0&&f.Listeners==0,"read only status");
    Tick(x);
    Assert(f.Queries==1&&x.Active&&f.Listeners==1,"query issued");
    f.Path.SetResult(GoodPath(f));Tick(x,1100);
    Assert(f.Moves==1&&x.Active,"valid path moved");
    x.Clear();Assert(f.Stops==1&&f.Listeners==0&&!x.Active,"own suffix stopped");
}
foreach(var names in new[]{Array.Empty<string>(),new[]{mtr,legacy},new[]{mtr,mtr},new[]{"Other"}})
{
    var f=Setup(names);var x=Fallback(f);Tick(x);
    Assert(f.Queries==0&&!x.Active&&f.Listeners==0,"ambiguous provider refused");
}
foreach(var channel in new[]{"vnavmesh.Nav.IsReady","vnavmesh.Path.IsRunning","vnavmesh.Path.ListWaypoints","vnavmesh.Nav.PathfindAvoid","vnavmesh.Path.MoveTo","vnavmesh.Path.Stop"})
{
    var f=Setup(mtr);f.Missing.Add(channel);Tick(Fallback(f));Assert(f.Queries==0,"missing "+channel);
}
{
    var f=Setup(mtr);f.Ready=false;Tick(Fallback(f));Assert(f.Queries==0,"not ready");
}
{
    var f=Setup(mtr);var x=Fallback(f);
    f.BeforeReady=()=>{ f.Plugins.Add(new(legacy,new Version(1,0))); };
    Tick(x);Assert(f.Queries==0&&!x.Active,"provider overlap during ready probe");
}
{
    var f=Setup(mtr);var x=Fallback(f);Tick(x);f.Path.SetResult(GoodPath(f));Tick(x,1100);
    f.Plugins.Clear();f.Plugins.Add(new(legacy,new Version(1,0))); // even without event notification
    x.Clear();Assert(f.Stops==0,"snapshot prevents cross-provider stop");
}
foreach(var same in new[]{false,true})
{
    var f=Setup(mtr);var x=Fallback(f);Tick(x);var path=GoodPath(f);
    f.Plugins.Clear();f.Plugins.Add(new(same?mtr:legacy,new Version(2,0,0,7)));f.Changed(mtr);
    f.Path.SetResult(path);Tick(x,1100);
    Assert(f.Moves==0&&f.Stops==0&&!x.Active&&f.Listeners==0,"old pending result discarded");
}
foreach(var same in new[]{false,true})
{
    var f=Setup(mtr);var x=Fallback(f);Tick(x);f.Path.SetResult(GoodPath(f));Tick(x,1100);
    Assert(f.Moves==1,"issued");
    f.Plugins.Clear();f.Plugins.Add(new(same?mtr:legacy,new Version(2,0,0,7)));f.Changed(mtr);
    x.Clear();Assert(f.Stops==0&&f.Listeners==0,"foreign identical suffix not stopped");
}
{
    var f=Setup(mtr);var x=Fallback(f);Tick(x);f.Path.SetResult(GoodPath(f));Tick(x,1100);
    f.BeforeWaypoints=()=>f.Changed(mtr);
    x.Clear();Assert(f.Stops==0,"reload during ownership probe");
}
{
    var f=Setup(mtr);var x=Fallback(f);Tick(x);f.Path.SetResult(GoodPath(f));
    Tick(x,1100,_=>{f.Changed(mtr);return true;});
    Assert(f.Moves==0&&f.Listeners==0,"reload during geometry probe");
}
{
    var f=Setup(mtr);var x=Fallback(f);Tick(x);f.Path.SetResult(GoodPath(f));Tick(x,1100);
    f.Remaining=[new(99,0,99)];x.Clear();Assert(f.Stops==0,"foreign suffix");
}
{
    var f=Setup(mtr);var x=Fallback(f);Tick(x);f.Path.SetResult([new(0,0,0),f.Destination]);Tick(x,1100);
    Assert(f.Moves==0&&f.Listeners==0,"geometry preserved");
}
{
    var f=Setup(mtr);var x=Fallback(f);f.Running=true;Tick(x);Assert(f.Queries==0,"foreign running");
    f.Running=false;f.Manual=true;Tick(x);Assert(f.Queries==0,"manual");
    f.Manual=false;f.Special=1;Tick(x);Assert(f.Queries==0,"special");
}
Console.WriteLine($"Navigation provider checks: {checks} passed");
