"""Compile actual TankAutoRotation range gate with the real native tank mitigation selector."""
from pathlib import Path
import re
import subprocess
import tempfile
root=Path(__file__).resolve().parents[2]
fixtures=root/'tests/TankTypedGigaflare.SmokeTests'
source=(root/'src/DalamudPlugin/PvE/TankAutoRotation.cs').read_text()
start=source.index('        var separation = target is null')
end=source.find('        var now = Environment.TickCount64;',start)
oldend=source.find('        bool gcd = XaiverTeachingForecast.NextGcd',start)
# The new gate is deliberately above cadence/observation; the old was immediately ahead of GCD.
end=min(i for i in (end,oldend) if i!=-1)
gate=source[start:end].replace('return;','return false;')
program=(fixtures/'Program.cs').read_text()
start=program.index('    static Player Party(uint job)')
end=program.index('    foreach(var (job,row)',start)
party=program[start:end]
stubs=(fixtures/'NativeStubs.cs').read_text()
stubs=stubs.replace('ulong GameObjectId {get;} Vector3 Position','ulong GameObjectId {get;} nint Address {get;} Vector3 Position')
stubs=stubs.replace('public ulong GameObjectId {get;set;}=9;','public ulong GameObjectId {get;set;}=9; public nint Address => (nint)GameObjectId;')
stubs=stubs.replace('public ulong GameObjectId {get;set;}=12;','public ulong GameObjectId {get;set;}=12; public nint? AddressOverride; public nint Address => AddressOverride ?? (nint)GameObjectId;')
stubs=stubs.replace('    internal static class Plugin\n','    public sealed class Targets { public IGameObject? Target; }\n    internal static class Plugin\n')
stubs=stubs.replace('public static Client ClientState=new();','public static Targets TargetManager=new(); public static Client ClientState=new();')
harness=r'''
#nullable enable
using System.Numerics;
using XaiverRotation.Engine;
using Xaiver.Dalamud;
using Dalamud.Game.ClientState.Objects.Types;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Game.ClientState.Objects.Enums;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.UI;
using GameAction=Lumina.Excel.Sheets.Action;
unsafe {
    /*PARTY*/
    static bool Admit(IPlayerCharacter actor, ref IBattleNpc? target, ref bool mitigationOnly,XaiverTankJob job,bool area=false)
    {
        string Status="";
        /*GATE*/
        _ = Status;
        return true;
    }
    int count=0,failed=0;
    void C(bool ok,string label){count++;if(!ok){failed++;Console.WriteLine("FAIL "+label);}}
    foreach(var (job,selfRow,groupRow,type,max) in new (uint,uint,uint,XaiverTankJob,float)[]{
      (19,7531,3540,XaiverTankJob.Paladin,25),(21,7531,7388,XaiverTankJob.Warrior,20),
      (32,7393,16471,XaiverTankJob.DarkKnight,20),(37,7531,16160,XaiverTankJob.Gunbreaker,20)})
    {
        var p=Party(job);p.Level=90;Plugin.ClientState.TerritoryType=986;Plugin.TimelinePlayback=new();Plugin.BmrAvailable=false;
        Plugin.PartyList.RemoveRange(4,4);
        var boss=Plugin.ObjectTable.OfType<Enemy>().Single();
        boss.BaseId=0x3416;boss.HitboxRadius=6;boss.CastActionId=25525;boss.CastTargetObjectId=p.GameObjectId;
        boss.TotalCastTime=5;boss.CurrentCastTime=2;boss.Position=new(0,0,8);
        Plugin.DataManager.Rows[25525]=new GameAction{RowId=25525,Name="Wheel",Cast100ms=50,CastType=1,Range=6,EffectRange=0,AttackType=new(3),ActionCategory=new(4),CanTargetHostile=true};
        Plugin.DataManager.Rows[25524]=new GameAction{RowId=25524,Name="Atomic Flame",Cast100ms=50,CastType=2,Range=0,EffectRange=40,AttackType=new(5),ActionCategory=new(4),CanTargetSelf=true};
        var a=XaiverTankDefensePolicy.Actions(job,90,XaiverTankDefenseKind.SelfBuster).Single(a=>a.Row==selfRow);
        Plugin.DataManager.Rows[selfRow]=new GameAction{RowId=selfRow,Name=a.Name,IsPlayerAction=true,CanTargetSelf=true,ClassJobLevel=(int)a.Level,ClassJobCategory=new(XaiverTankDefensePolicy.ExpectedActionCategory(job,a.Row)),IsRoleAction=selfRow==7531,UnlockLink=new(1)};
        Plugin.SavedJobOptionConfiguration!.AutoTankDefenseJobs.Add(job);
        ActionManager mgr=default;ActionManager* m=&mgr;var receipt=new XaiverTankDefenseReceipt();const long tick=300000;
        var distant=new Enemy{GameObjectId=99,BaseId=12345,IsCasting=false,Position=new(0,0,max+3),HitboxRadius=1};
        Plugin.ObjectTable.Add(distant);Plugin.TargetManager.Target=distant;
        uint Find(bool weave=true,bool gcd=false,bool continuation=false)
        {
            IBattleNpc? target=distant;bool mitigationOnly=false;
            if(!Admit(p,ref target,ref mitigationOnly,type))return 0;
            if(!mitigationOnly||target!=null)return 0; // Never dispatch offensive mode through this test.
            return XaiverTankDefensePolicy.DefenseWindow(weave,gcd,mitigationOnly,target!=null,false)
                ? XaiverTankDefenseWeave.Find(m,p,tick,receipt,targetless:true,continuationPending:continuation)?.Move.Row??0:0;
        }
        C(XaiverTankDefenseWeave.Find(m,p,tick,receipt,targetless:true)?.Move.Row==selfRow,$"{job}: independent existing native legal self-buster");
        C(Find()==selfRow,$"{job}: distant selected enemy must not suppress that native self-buster");
        C(Find(false,true)==selfRow,$"{job}: idle ready GCD existing targetless defense slot");
        C(Find(false,false)==0,$"{job}: no legal slot");
        C(Plugin.TargetManager.Target==distant,$"{job}: visible selection unmodified");
        C(ActionManager.SubmissionCalls==0,$"{job}: selection remains read-only");
        if(job==37)C(Find(continuation:true)==0,"GNB committed continuation gate");
        Plugin.Allowed=false;C(Find()==0,$"{job}: native skill disabled");Plugin.Allowed=true;
        ActionManager.Cooldown=true;C(Find()==0,$"{job}: native cooldown");ActionManager.Cooldown=false;
        p.StatusList.Add(new(71,8));C(Find()==0,$"{job}: existing coverage");p.StatusList.Clear();
        boss.CastTargetObjectId=100;C(Find()==0,$"{job}: another tank instead of self");boss.CastTargetObjectId=p.GameObjectId;
        Plugin.SavedJobOptionConfiguration.AutoTankDefenseJobs.Clear();C(Find()==0,$"{job}: self auto defense opt-out");
        Plugin.SavedJobOptionConfiguration.Group.Clear();Plugin.SavedJobOptionConfiguration.Reprisal.Add(job);
        boss.CastActionId=25524;boss.CastTargetObjectId=boss.GameObjectId;boss.Position=new(0,0,4);
        C(Find()==7535,$"{job}: independent Reprisal exact caster in range");
        boss.Position=new(0,0,6);C(Find()==0,$"{job}: exact caster out of Reprisal range");boss.Position=new(0,0,4);
        Plugin.SavedJobOptionConfiguration.Reprisal.Clear();Plugin.SavedJobOptionConfiguration.Group.Add(job);
        C(Find()==groupRow,$"{job}: independent group native raidwide");
        ((Player)Plugin.PartyList[3].GameObject!).Position=new(0,0,31);C(Find()==0,$"{job}: party coverage invalid");((Player)Plugin.PartyList[3].GameObject!).Position=new(0,0,2);
        Plugin.TargetManager.Target=null;C(Find()==0,$"{job}: no confirmed visible identity");Plugin.TargetManager.Target=distant;
        Plugin.TargetManager.Target=new Enemy{GameObjectId=99,AddressOverride=100};C(Find()==0,$"{job}: mismatched live object address");Plugin.TargetManager.Target=distant;
        distant.Position=new(float.NaN,0,0);C(Find()==0,$"{job}: invalid geometry");
        distant.Position=new(0,0,max+1);IBattleNpc? boundary=distant;bool defense=false;
        C(Admit(p,ref boundary,ref defense,type)&&!defense&&boundary==distant,$"{job}: exact max offensive route remains intact");
        distant.Position=new(0,0,3);boundary=distant;defense=false;
        C(Admit(p,ref boundary,ref defense,type)&&!defense&&boundary==distant,$"{job}: near offensive route remains intact");
    }
    Console.WriteLine($"Distant visible tank defense {count-failed}/{count}");if(failed!=0)Environment.Exit(1);
}
namespace Xaiver.Dalamud{
 internal static class XaiverVisibleRangedEngagement{internal static bool RangedEngaged(IPlayerCharacter actor,IBattleNpc enemy)=>(enemy.StatusFlags&StatusFlags.InCombat)!=0;}
 internal static class XaiverLiveDiagnostics{internal static void Gate(XaiverDecisionReason reason){}}
}
'''
harness=harness.replace('/*PARTY*/',party).replace('/*GATE*/',gate)
with tempfile.TemporaryDirectory(prefix='tank-distant-defense-') as d:
 p=Path(d);(p/'Program.cs').write_text(harness);(p/'NativeStubs.cs').write_text(stubs)
 proj=(fixtures/'TankTypedGigaflare.SmokeTests.csproj').read_text()
 proj=re.sub(r'(Include=")([^"]+)(?=")',lambda m:m.group(1)+str((fixtures/m.group(2)).resolve()),proj)
 (p/'Test.csproj').write_text(proj)
 subprocess.run(['dotnet','run','--project',str(p/'Test.csproj'),'--disable-build-servers'],check=True)
