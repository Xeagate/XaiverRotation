using Dalamud.Game.ClientState.Objects.Types;
using Dalamud.Game.ClientState.Objects.SubKinds;
using FFXIVClientStructs.FFXIV.Client.Game;
using Xaiver.Dalamud;
using XaiverRotation.Engine;
using Row=Lumina.Excel.Sheets.Action;
using Ref=Lumina.Excel.Sheets.RowRef;
unsafe
{
 var pins=XaiverPveActionIdentity.RowIds.ToHashSet();var all=File.ReadLines(args[0]).Select(l=>l.Split('\t')).Where(f=>pins.Contains(uint.Parse(f[0]))).ToDictionary(f=>uint.Parse(f[0]));
 uint U(string[] f,int i)=>unchecked((uint)int.Parse(f[i])); int I(string[] f,int i)=>int.Parse(f[i]); bool B(string[] f,int i)=>bool.Parse(f[i]);
 var actor=new Player{Level=100}; var enemy=new Enemy{Position=new(2,0,0)};
 Plugin.ObjectTable.LocalPlayer=actor;Plugin.ObjectTable.Observed=enemy;Plugin.TargetManager.Target=enemy;
 ActionManager m=default;var ptr=&m;ActionManager.Cycle=2.5f;ActionManager.GcdActive=true;ActionManager.Elapsed=2.2f;
 foreach(var f in all.Values){var row=U(f,0);Plugin.DataManager.ExtraRows[row]=new Row(row,f[1],new(U(f,2)),new(U(f,3)),new(U(f,4)),new(U(f,5)),U(f,6),B(f,7),B(f,8),B(f,9),B(f,10),B(f,11),B(f,12),B(f,13),B(f,14),B(f,15),B(f,16),I(f,17),I(f,18),I(f,19),I(f,20)); ActionManager.PrimaryByRow[row]=I(f,21)-1;ActionManager.AdditionalByRow[row]=I(f,22)-1;}
 uint[] jobs=[19,21,32,37,20,22,30,34,39,41,23,31,38,25,27,35,42,24,28,33,40];
 int total=0,errors=0;void Check(bool pass,string label){total++;if(!pass){errors++;Console.WriteLine("ERROR "+label);}}
 foreach(var job in jobs)
 {
  var rules=XaiverRotationEngine.FindPve(job)!;actor.ClassJob=new(job);
  var cat=Plugin.DataManager.ExtraRows.Values.Where(r=>(r.ClassJob.RowId==job||r.ClassJob.RowId==rules.BaseJobRow)&&r.IsPlayerAction).Select(r=>r.ClassJobCategory.RowId).ToHashSet();
  var chosen=Plugin.DataManager.ExtraRows.Values.Where(r=>rules.ActionNames.Contains(XaiverLocalActionRows.Key(r)??"") &&
    (r.ClassJob.RowId==job||r.ClassJob.RowId==rules.BaseJobRow||r.ClassJob.RowId==0&&cat.Contains(r.ClassJobCategory.RowId))).OrderBy(r=>r.RowId).ToArray();
  var reference=chosen.First(r=>XaiverLocalActionRows.Key(r)==rules.StarterAction&&r.ClassJob.RowId!=0).RowId;
  int admitted=0,special=0,jobless=0,other=0;List<string> rejected=new();
  foreach(var row in chosen)
  {
    var key=XaiverLocalActionRows.Key(row)!;
    var target=row.CanTargetHostile?2UL:row.CanTargetSelf?0xE0000000UL:0UL;
    if(target==0)continue;
    var primary=ActionManager.PrimaryByRow[row.RowId];var additional=ActionManager.AdditionalByRow[row.RowId];var shared=ActionManager.PrimaryByRow[reference];
    if(primary!=shared&&additional!=shared)continue;
    if(row.IsRoleAction||row.IsPvP||row.TargetArea||row.AffectsPosition)continue;
    ActionManager.NativeStatus=0;ActionManager.ToolCurrent=2;ActionManager.ToolMaximum=2;
    var receipt=new XaiverOrdinaryGcdQueueReceipt();bool ready=false;
    using(XaiverOrdinaryGcdQueue.Begin(actor,enemy,receipt))
    {
      Check(XaiverOrdinaryGcdQueue.TryOpen(ptr,reference),$"{rules.Code} shared clock");
      ready=XaiverOrdinaryGcdQueue.Ready(ptr,row.RowId,target);
      Console.WriteLine($"ROW\t{rules.Code}\t{row.RowId}\t{ready}\t{key}");
      if(ready)
      {
       admitted++;Check(XaiverOrdinaryGcdQueue.TrySubmit(ptr,row.RowId,target)&&!XaiverOrdinaryGcdQueue.TrySubmit(ptr,row.RowId,target),$"{rules.Code}/{key} once");
      }
      else if(!XaiverOrdinaryGcdQueue.OrdinaryKey(key))special++;
      else if(row.ClassJob.RowId==0&&!row.IsPlayerAction){jobless++;rejected.Add($"{key}#{row.RowId}");}
      else {other++;rejected.Add($"other:{key}#{row.RowId}");}
    }
    // Native true-ready next frame remains available after early queue denial; separate real adapter may not select it if filler queued.
    ActionManager.GcdActive=false;
    Check(m.GetActionStatus(ActionType.Action,row.RowId,target)==0,$"{rules.Code}/{key} native ready on real GCD");
    Check(XaiverOrdinaryGcdQueue.TrySubmit(ptr,row.RowId,target),$"{rules.Code}/{key} ordinary queue scope does not block normal dispatch");
    ActionManager.GcdActive=true;
    using(XaiverOrdinaryGcdQueue.Begin(actor,enemy,new XaiverOrdinaryGcdQueueReceipt()))
    {
      Check(XaiverOrdinaryGcdQueue.TryOpen(ptr,reference),$"{rules.Code} second scope");
      ActionManager.NativeStatus=7;Check(!XaiverOrdinaryGcdQueue.Ready(ptr,row.RowId,target),$"{rules.Code}/{key} independent native veto"); ActionManager.NativeStatus=0;
      Plugin.TargetManager.Target=null;Check(!XaiverOrdinaryGcdQueue.Ready(ptr,row.RowId,target),$"{rules.Code}/{key} target swap");Plugin.TargetManager.Target=enemy;
      m.AnimationLock=.1f;Check(!XaiverOrdinaryGcdQueue.Ready(ptr,row.RowId,target),$"{rules.Code}/{key} animation lock");m.AnimationLock=0;
      Plugin.DisabledRows.Add(row.RowId);Check(!XaiverOrdinaryGcdQueue.Ready(ptr,row.RowId,target),$"{rules.Code}/{key} disabled action");Plugin.DisabledRows.Clear();
      ActionManager.AdjustedRows[row.RowId]=99999;Check(!XaiverOrdinaryGcdQueue.Ready(ptr,row.RowId,target),$"{rules.Code}/{key} changed morph");ActionManager.AdjustedRows.Clear();
    }
  }
  Console.WriteLine($"{rules.Code}\t{admitted}\t{special}\t{jobless}\t{other}\t{string.Join(';',rejected)}");
 }
 // New shared scope identity regression. Use one real starter per job;
 // the already-pinned native row is not changed. The same game ID must not
 // authorize a different object address or level/role context after opening.
 foreach(var job in jobs)
 {
  actor.ClassJob=new(job);actor.Level=100;actor.Address=100;enemy.Address=200;
  var rules=XaiverRotationEngine.FindPve(job)!;
  var starter=Plugin.DataManager.ExtraRows.Values.First(r=>XaiverLocalActionRows.Key(r)==rules.StarterAction &&
   (r.ClassJob.RowId==job||r.ClassJob.RowId==rules.BaseJobRow)).RowId;
  ActionManager.NativeStatus=0;ActionManager.GcdActive=true;ActionManager.Elapsed=2.2f;
  var identityReceipt = new XaiverOrdinaryGcdQueueReceipt();
  using(XaiverOrdinaryGcdQueue.Begin(actor,enemy,identityReceipt))
  {
   Check(XaiverOrdinaryGcdQueue.TryOpen(ptr,starter),$"{rules.Code} new identity scope");
   if(!XaiverOrdinaryGcdQueue.Ready(ptr,starter,enemy.GameObjectId))continue;
   actor.Address=101;
   Check(!XaiverOrdinaryGcdQueue.Ready(ptr,starter,enemy.GameObjectId),$"{rules.Code} actor address replaced same ID");
   actor.Address=100;
   actor.Level=99;
   Check(!XaiverOrdinaryGcdQueue.Ready(ptr,starter,enemy.GameObjectId),$"{rules.Code} actor level sync changed same ID");
   actor.Level=100;
   enemy.Address=201;
   Check(!XaiverOrdinaryGcdQueue.Ready(ptr,starter,enemy.GameObjectId),$"{rules.Code} selected target address replaced same ID");
   Check(!XaiverOrdinaryGcdQueue.TrySubmit(ptr,starter,enemy.GameObjectId)&&!identityReceipt.Attempted,
       $"{rules.Code} stale target submit cannot consume current cycle");
   enemy.Address=200;
   // The UI-selected object can change independently of the resolved hostile.
   Plugin.TargetManager.Target=new Enemy {GameObjectId=2,Address=201};
   Check(!XaiverOrdinaryGcdQueue.Ready(ptr,starter,enemy.GameObjectId),$"{rules.Code} visible target address replaced same ID");
   Plugin.TargetManager.Target=enemy;
   Check(XaiverOrdinaryGcdQueue.Ready(ptr,starter,enemy.GameObjectId),$"{rules.Code} same identity remains legal");
  }
  // Scope ownership changes before the early window opens are denied as well.
  using(XaiverOrdinaryGcdQueue.Begin(actor,enemy,new XaiverOrdinaryGcdQueueReceipt()))
  {
   actor.Address=101;
   Check(!XaiverOrdinaryGcdQueue.TryOpen(ptr,starter),$"{rules.Code} actor replaced before open");
   actor.Address=100;
  }
  // A replacement is legal only on a fresh scope; the old stale failure must not
  // consume a receipt or disable native-ready fallback.
  enemy.Address=201;
  using(XaiverOrdinaryGcdQueue.Begin(actor,enemy,identityReceipt))
    Check(XaiverOrdinaryGcdQueue.TryOpen(ptr,starter)&&XaiverOrdinaryGcdQueue.TrySubmit(ptr,starter,enemy.GameObjectId),
      $"{rules.Code} fresh replacement scope submits normally");
  enemy.Address=200;
 }
 Console.WriteLine($"TOTAL checks={total} errors={errors}");return errors==0?0:1;
}
