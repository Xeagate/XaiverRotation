using Xaiver.Dalamud;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.UI;
using R=Xaiver.Dalamud.XaiverBlackMageAoeIceEntry;
using A=Lumina.Excel.Sheets.Action;

unsafe class Program
{
    static int cases;
    static void Expect(bool x,string why){cases++;if(!x)throw new Exception(why);}
    static void Main()
    {
        foreach(uint level in new uint[]{4,70,99,100,101})
        foreach(int mp in new[]{-1,0,400,799,800,10000,10001})
        foreach(int hearts in new[]{-1,0,1,3,4})
        foreach(int soul in new[]{-1,0,5,6,7})
            Expect(R.FireExhausted(level,true,false,true,true,true,false,true,mp,hearts,soul)==
                (level==100 && mp is >=0 and <800 && hearts is >=0 and <=3 && soul is >=0 and <6),"level/MP/hearts/soul boundaries");
        var actor=new Actor{CurrentMp=0};var enemy=new Enemy();
        Plugin.ObjectTable.LocalPlayer=actor;Plugin.ObjectTable.Observed=enemy;Plugin.TargetManager.Target=enemy;
        Plugin.JobGauges.Gauge=new(){AstralFireStacks=3,AstralSoulStacks=0,UmbralHearts=0};
        var trans=new A(149,"Transpose",new(7),new(55),new(0),new(4),4,CanTargetHostile:false,CanTargetSelf:true,CastType:0);
        var freeze=new A(159,"Freeze",new(25),new(26),new(1),new(2),40,EffectRange:5,CastType:2);
        Plugin.DataManager.Sheet.Rows[149]=trans;Plugin.DataManager.Sheet.Rows[159]=freeze;
        ActionManager.Cast[149]=0;
        var m=new ActionManager();var manager=&m;
        bool Eligible(bool area=true,bool downtime=false,bool stationary=true,bool weave=true,bool manafontPending=false)
            =>R.Eligible(manager,actor,enemy,area,downtime,stationary,weave,manafontPending);
        Expect(Eligible(),"legal exhausted Lv100 group weave");
        Expect(!Eligible(area:false),"two-target/single lane cannot authorize new route");
        Expect(!Eligible(downtime:true),"downtime");
        Expect(!Eligible(stationary:false),"movement keeps existing route");
        Expect(!Eligible(weave:false),"no idle/GCD-tail bypass");
        Expect(!Eligible(manafontPending:true),"accepted Manafont remains pending");
        XaiverOrdinaryGcdQueue.Active=true;Expect(!Eligible(),"queue owns lane");XaiverOrdinaryGcdQueue.Active=false;
        Plugin.Waiting=true;Expect(!Eligible(),"native pending");Plugin.Waiting=false;
        m.ActionQueued=true;Expect(!Eligible(),"native queued");m.ActionQueued=false;
        m.AnimationLock=.1f;Expect(!Eligible(),"animation lock");m.AnimationLock=float.NaN;Expect(!Eligible(),"invalid lock");m.AnimationLock=0;
        m.Active=true;Expect(!Eligible(),"Transpose recast active");m.Active=false;
        ActionManager.BadRow=149;Expect(!Eligible(),"Transpose native refusal");ActionManager.BadRow=0;
        ActionManager.BadMorph=149;Expect(!Eligible(),"Transpose morph");ActionManager.BadMorph=159;Expect(!Eligible(),"Freeze morph");ActionManager.BadMorph=0;
        Plugin.Disabled.Add(149);Expect(!Eligible(),"Transpose disabled");Plugin.Disabled.Clear();
        Plugin.Disabled.Add(159);Expect(!Eligible(),"Freeze disabled");Plugin.Disabled.Clear();
        UIState.Unlocked=false;Expect(!Eligible(),"Freeze quest locked");UIState.Unlocked=true;
        UIState.Present=false;Expect(!Eligible(),"missing unlock state");UIState.Present=true;
        Plugin.DataManager.Sheet.Rows[159]=freeze with{EffectRange=3};Expect(!Eligible(),"unknown Freeze geometry");Plugin.DataManager.Sheet.Rows[159]=freeze;
        Plugin.DataManager.Sheet.Rows[149]=trans with{CanTargetSelf=false};Expect(!Eligible(),"not verified self ability");Plugin.DataManager.Sheet.Rows[149]=trans;
        XaiverOffensiveAoeGuard.Allow=false;Expect(!Eligible(),"fresh group count falls below policy");XaiverOffensiveAoeGuard.Allow=true;
        XaiverNativeHostileRange.Allow=false;Expect(!Eligible(),"native Freeze range/LoS refusal");XaiverNativeHostileRange.Allow=true;
        Plugin.ObjectTable.Observed=new Enemy{Address=44};Expect(!Eligible(),"stale target address");Plugin.ObjectTable.Observed=enemy;
        Plugin.TargetManager.Target=new Enemy{GameObjectId=3,Address=3};Expect(!Eligible(),"selected target changed");Plugin.TargetManager.Target=enemy;
        actor.IsDead=true;Expect(!Eligible(),"dead");actor.IsDead=false;
        enemy.IsTargetable=false;Expect(!Eligible(),"untargetable");enemy.IsTargetable=true;
        Plugin.Condition.Combat=false;Expect(!Eligible(),"out of combat");Plugin.Condition.Combat=true;
        Plugin.IsTeachingProbe=true;Expect(!Eligible(),"teaching");Plugin.IsTeachingProbe=false;
        Plugin.IsTraining=true;Expect(!Eligible(),"training");Plugin.IsTraining=false;
        Plugin.TimelinePlayback.IsArmed=true;Expect(!Eligible(),"timeline armed");Plugin.TimelinePlayback.IsArmed=false;
        Plugin.TimelineExecutor.Active=true;Expect(!Eligible(),"timeline active");Plugin.TimelineExecutor.Active=false;
        Plugin.ClientState.IsPvP=true;Expect(!Eligible(),"PvP");Plugin.ClientState.IsPvP=false;
        Plugin.ViewingCutscene=true;Expect(!Eligible(),"cutscene");Plugin.ViewingCutscene=false;
        Plugin.Transitioning=true;Expect(!Eligible(),"transition");Plugin.Transitioning=false;
        Plugin.JobGauges.Gauge.AstralSoulStacks=6;Expect(!Eligible(),"Flare Star still pending");Plugin.JobGauges.Gauge.AstralSoulStacks=0;
        Plugin.JobGauges.Gauge.InUmbralIce=true;Expect(!Eligible(),"already ice");Plugin.JobGauges.Gauge.InUmbralIce=false;
        Plugin.JobGauges.Gauge.IsEnochianActive=false;Expect(!Eligible(),"no Enochian");Plugin.JobGauges.Gauge.IsEnochianActive=true;
        actor.CurrentMp=800;Expect(!Eligible(),"not exhausted");actor.CurrentMp=0;
        actor.Level=99;Expect(!Eligible(),"not 100");actor.Level=100;
        Expect(Eligible(),"all guards restored");

        var state=new R();var scope=new R.Scope(1,1,2,2,100,10,100);
        Expect(!state.Hold(scope,1000,true)&&state.CanAttempt(scope,1000),"initial");
        state.Rejected(scope,1000);
        Expect(!state.CanAttempt(scope,1499)&&state.CanAttempt(scope,1500),"bounded native refusal backoff");
        state.Accepted(scope,1500);
        Expect(state.Hold(scope,1501,true)&&!state.CanAttempt(scope,1501),"hold accepted transpose until gauge changes");
        state.Accepted(scope,1600); // duplicate must not extend grace
        Expect(state.Hold(scope,2699,true)&&!state.Hold(scope,2700,true)&&state.CanAttempt(scope,2700),"receipt grace bounded");
        state.Accepted(scope,2800);
        Expect(!state.Hold(scope,2801,false)&&!state.CanAttempt(scope,2801),"gauge change clears hold");
        state.Hold(scope,2900,true);state.Accepted(scope,2900);
        var newTarget=scope with{Target=9,TargetAddress=9};
        Expect(!state.Hold(newTarget,3000,true)&&state.CanAttempt(newTarget,3000),"new target revokes prior receipt");
        state.Accepted(newTarget,3000);
        Expect(!state.Hold(newTarget,2999,true),"clock rewind fail open to existing behavior");
        Console.WriteLine($"PASS {cases} Black Mage Lv100 AoE ice-entry native-path guards and receipt cases.");
    }
}
