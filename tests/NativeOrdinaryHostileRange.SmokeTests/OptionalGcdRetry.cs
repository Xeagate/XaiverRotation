using Xaiver.Dalamud;
using XaiverRotation.Engine;
using FFXIVClientStructs.FFXIV.Client.Game;
using ActionRow=Lumina.Excel.Sheets.Action;

internal static unsafe class OptionalGcdRetry
{
    internal static void Run(Player actor,Enemy enemy,Enemy other)
    {
        void Check(bool value,string reason) {if(!value)throw new Exception("Optional retry: "+reason);}
        ActionRow Metadata(uint row,byte level)=>new()
        {RowId=row,ClassJobLevel=level,ActionCategory=new(3),CastType=1,EffectRange=0,
            IsPlayerAction=true,CanTargetHostile=true,Pinned=true};

        var manager=ActionManager.Instance();
        var ledger=new XaiverActionRejectionBackoff();
        // Real Action rows; both GetActionStatus and native resolution/LoS are
        // stubs in this fixture, not data observed from an actual raid.
        var rows=new (uint Job,uint Optional,byte Level,uint Alternative,byte AltLevel,int Gain)[]{
            (21,3549,54,42,26,20),
            (32,7392,62,3632,26,30),
            (39,24380,60,24375,30,10),
        };
        foreach(var p in rows)
        {
            actor.ClassJob=new(p.Job); actor.Level=70;
            Plugin.Rows[p.Optional]=Metadata(p.Optional,p.Level);
            Plugin.Rows[p.Alternative]=Metadata(p.Alternative,p.AltLevel);
            ActionManager.Adjusted=null; ActionManager.Result=(_,_)=>0;ActionManager.ReadyResult=(_,_)=>0;
            ledger.Reset();
            bool Yield(long now=1000,int gauge=60,int? gain=null,bool protectedChain=false,
                ulong? target=null,ulong? altTarget=null,uint? alt=null) =>
                XaiverOptionalHostileGcdRetry.ShouldYield(manager,ledger,p.Optional,target??enemy.GameObjectId,
                    alt??p.Alternative,altTarget??enemy.GameObjectId,now,gauge,gain??p.Gain,protectedChain);
            uint Choose(long now)
            {
                var deferred=Yield(now);
                if(p.Job==39) return deferred ? p.Alternative : p.Optional;
                var intent=p.Job==21 ? XaiverTankIntent.BeastSingleSpender : XaiverTankIntent.Bloodspiller;
                var available=new HashSet<XaiverTankIntent>{XaiverTankIntent.SingleCombo};
                if(!deferred) available.Add(intent);
                var state=new XaiverTankCombatState(p.Job==21?XaiverTankJob.Warrior:XaiverTankJob.DarkKnight,
                    true,true,false,true,false,true,60,100,10000,3000,false,false,false,false);
                var selected=XaiverTankRotation.Evaluate(state,available).Gcd;
                Check(selected==intent||selected==XaiverTankIntent.SingleCombo,"actual tank planner selects a legal existing route");
                return selected==intent?p.Optional:p.Alternative;
            }
            Check(Choose(1000)==p.Optional,"highest optional priority with no actual rejection");
            // Exactly the same ledger call as the tested sender's UseAction false branch.
            ledger.Record(p.Optional,enemy.GameObjectId,1000);
            Check(Choose(1001)==p.Alternative,"actual rejected priority yields to legal pre-existing combo");
            Check(Choose(1499)==p.Alternative,"same actual receipt within original 500ms");
            Check(Choose(1500)==p.Optional,"original candidate is selectable at exact expiry");
            ledger.Record(p.Optional,enemy.GameObjectId,2000);
            Check(!Yield(2001,protectedChain:true),"committed/free sequence not deferred");
            Check(Yield(2001,gauge:100-p.Gain),"exact gauge headroom boundary");
            Check(!Yield(2001,gauge:101-p.Gain),"would overflow gauge; no fallback");
            Check(!Yield(2001,gauge:100,gain:0),"reject understated combo gain");
            if(p.Job==32)
            {
                Check(Yield(2001,gauge:70,gain:30),"DRK +20 combo/+10 Blood Weapon no overflow");
                Check(!Yield(2001,gauge:71,gain:30),"DRK Blood Weapon gain would overflow");
            }
            Check(!Yield(2001,target:other.GameObjectId,altTarget:other.GameObjectId),"same row, other target not deferred");
            Check(!Yield(2001,altTarget:other.GameObjectId),"different alternative target forbidden");
            ledger.Record(p.Optional,999,2000);
            Check(!Yield(2001,target:999,altTarget:999),"unknown target even with stale exact receipt not deferred");
            Check(!Yield(2001,alt:p.Optional),"same row is not an alternative");
            Check(!Yield(2001,alt:999),"unknown alternative");
            ActionManager.ReadyResult=(_,_)=>999;
            Check(!Yield(2001),"currently nonready native alternative cannot replace");
            ActionManager.ReadyResult=(_,_)=>0;
            ActionManager.Result=(_,_)=>566;
            Check(!Yield(2001),"alternative confirmed native range failure");
            ActionManager.Result=(_,_)=>0;
            enemy.Immune=true; Check(!Yield(2001),"immune target does not qualify"); enemy.Immune=false;
            enemy.Attackable=false; Check(!Yield(2001),"non-hostile target"); enemy.Attackable=true;
            Plugin.IsTraining=true;Check(!Yield(2001),"training unchanged");Plugin.IsTraining=false;
            Plugin.IsTeachingProbe=true;Check(!Yield(2001),"teaching unchanged");Plugin.IsTeachingProbe=false;
            ActionManager.Adjusted=999;Check(!Yield(2001),"unexpected morph not trusted");ActionManager.Adjusted=null;
            var ordinary=Plugin.Rows[p.Optional];var bad=ordinary;bad.RowId=999;
            Plugin.Rows[p.Optional]=bad;Check(!Yield(2001),"incorrect Action row identity");Plugin.Rows[p.Optional]=ordinary;
            actor.ClassJob=new(999); Check(!Yield(2001),"wrong job"); actor.ClassJob=new(p.Job);
            actor.Level=(byte)(p.Level-1); Check(!Yield(2001),"synced below unlock");actor.Level=70;
            ledger.Record(p.Alternative,enemy.GameObjectId,2000);
            Check(!Yield(2001),"already rejected alternative cannot be selected");
            ledger.Reset();ledger.Record(p.Alternative,enemy.GameObjectId,2000);
            Check(!Yield(2001),"other actual row rejection does not defer priority");
        }
        Console.WriteLine("PASS: actual optional hostile GCD retry reader; WAR/DRK planner fallback and RPR ordinary chooser, true same-row/same-target receipt, 500ms recovery, native eligibility, gauge and protected chain.");
    }
}
