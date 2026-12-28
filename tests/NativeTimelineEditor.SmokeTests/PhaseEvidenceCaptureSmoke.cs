using System.Text.Json;
using XaiverRotation.Engine;
using C=XaiverRotation.Engine.XaiverPhaseEvidenceCapture;

internal static class PhaseEvidenceCaptureSmoke
{
    static void Check(bool condition,string text){if(!condition)throw new InvalidOperationException(text);}
    static C.Report R(C capture)=>JsonSerializer.Deserialize<C.Report>(capture.Export())!;
    static C.Party[] Party(bool curse=false)=>Enumerable.Range(0,8).Select(i=>new C.Party(
        900000000001ul+(ulong)i,800000001u+(uint)i,800000001u+(uint)i,
        i==0?19u:i==1?32u:24u,true,true,i==2&&curse?[new(4729,1),new(999999,123456)]:[])).ToArray();
    static C.Actor Actor(ulong id=700000000001, uint entity=600000001, uint oid=0x4ADF,
        uint aid=0,long progress=0,long dur=0,bool targetable=true,bool combat=true, bool valid=true, ulong target=0,
        bool exact=false, params C.Status[] status)=>new(id,entity,oid,valid,true,combat,targetable,aid!=0,aid,true,exact,false,target,progress,dur,status);
    internal static void Run()
    {
        const ulong self=900000000001,otherTank=self+1;
        Check(C.HotImpactShape(0x4B57,46518,46518,5,true,false,false,false,false,3,50,2,100,6,3,false,true),"Exact local M10 row");
        Check(!C.HotImpactShape(0x4B57,46518,46518,5,true,false,false,false,false,3,50,2,100,6,3,true,false),"Not self/group row");
        foreach(var scenario in new[]{"ok","unknownFirst","wrongTarget","nonTank","badShape","otherEnemy","duplicateParty","missingPrepull","gap","duplicateActor","targetChanges"})
        {
            var c=new C();long now=100000;
            void F(bool combat,C.Actor[] actors,C.Party[]? party=null,bool other=false)
            {c.Observe(new(now,1323,1071,self,true,combat,false,party??Party(),actors,other));now+=80;}
            C.Actor Red(uint aid=0,long progress=0,ulong target=0,bool exact=false,bool combat=true)
                =>Actor(oid:0x4B57,aid:aid,progress:progress,dur:aid==0?0:5000,target:target,exact:exact,combat:combat);
            Check(c.Prepare(1323,1071,self,true,false,now),"Manual explicit only");
            if(scenario=="missingPrepull"){F(true,[Red(46518,target:otherTank,exact:true)]);Check(c.StoppedBy==C.StopReason.MissingPrepull,"No start from midpull");continue;}
            F(false,[Red(combat:false)]);
            if(scenario=="duplicateParty"){var p=Party();p[2]=p[1];F(true,[Red()],p);Check(c.StoppedBy==C.StopReason.Roster,"Roster unique");continue;}
            F(true,[Red()]);
            if(scenario=="gap"){now+=500;F(true,[Red(46518,target:otherTank,exact:true)]);Check(c.StoppedBy==C.StopReason.Gap,"Gap stops no inference");continue;}
            if(scenario=="duplicateActor"){F(true,[Red(),Red()]);Check(c.StoppedBy==C.StopReason.Ambiguous,"Duplicate actor stops");continue;}
            if(scenario=="unknownFirst"){F(true,[Red(919191)]);F(true,[Red()]);}
            if(scenario=="otherEnemy")F(true,[Red()],other:true);
            ulong target=scenario switch{"wrongTarget"=>999900000001ul,"nonTank"=>self+2,_=>otherTank};
            F(true,[Red(46518,target:target,exact:scenario!="badShape")]);
            for(int p=80;p<500;p+=80)F(true,[Red(46518,p,target:scenario=="targetChanges"?self:target,exact:true)]);
            var r=R(c);bool verified=r.Rows.Any(x=>x.Event==C.Kind.PrimaryTankTarget);
            Check(verified==(scenario is "ok" or "targetChanges"),"Only fresh first exact primary and role target: "+scenario);
            if(scenario=="targetChanges")Check(r.Rows.Count(x=>x.Event==C.Kind.PrimaryTankTarget)==1,"No second target claim after changed readbar");
            if(scenario=="ok")
            {
                var row=r.Rows.Single(x=>x.Event==C.Kind.PrimaryTankTarget);
                Check(row.TargetToken>0&&row.Token!=row.TargetToken&&row.Aid==46518&&
                    r.Rows.Count(x=>x.Event==C.Kind.PartyMember&&x.Tank==true)==2&&
                    r.Rows.Any(x=>x.Event==C.Kind.PartyMember&&x.Token==row.TargetToken&&x.Tank==true),
                    "Anonymous target and complete role evidence, not shared recipients");
            }
            string json=c.Export();
            Check(!json.Contains("900000000001")&&!json.Contains("700000000001")&&!json.Contains("600000001")&&
                !json.Contains("800000001")&&!json.Contains("919191")&&!json.Contains("999900000001"),"No raw actor/unknown action identifiers");
        }
        var cap=new C();long t=200000;
        void M(C.Actor[] actors,bool curse=false)
        {cap.Observe(new(t,1321,1069,self,true,true,false,Party(curse),actors));t+=80;}
        var main=Actor(combat:false);var add=Actor(700000000002,600000002,0x4AE0,targetable:false);
        Check(cap.Prepare(1321,1069,self,true,false,t),"M9 manual prep");
        cap.Observe(new(t,1321,1069,self,true,false,false,Party(),[main]));t+=80;
        M([main with{InCombat=true}],true);
        M([main with{Aid=45956,Casting=true,InCombat=true,DurationMs=5000,Target=main.Object,Statuses=[new(4727,4)]}],true);
        M([main with{Aid=45956,Casting=true,InCombat=true,ProgressMs=80,DurationMs=5000,Target=main.Object,Statuses=[new(4727,4)]}],true);
        M([main with{InCombat=true,Statuses=[new(4727,8)]},add]);
        M([main with{InCombat=true,Targetable=false},add with{Targetable=true}]);
        M([main with{InCombat=true,Targetable=false}]); // disappearance, no synthetic edge
        M([main with{InCombat=true,Targetable=false},add with{Targetable=true}]); // reappearance is not rising edge
        var result=R(cap);
        Check(result.Rows.Count(x=>x.Event==C.Kind.ReadbarObserved&&x.Aid==45956)==1,"Continuous cast sample dedup");
        Check(result.Rows.Count(x=>x.Event==C.Kind.TargetableRise&&x.Oid==0x4AE0)==1&&
            result.Rows.Count(x=>x.Event==C.Kind.TargetableFall&&x.Oid==0x4AE0)==0,"True same-identity edge, missing not fall");
        Check(result.Rows.Any(x=>x.Event==C.Kind.StatusPresent&&x.Sid==4729)&&
            result.Rows.Any(x=>x.Event==C.Kind.StatusAbsent&&x.Sid==4729)&&
            result.Rows.Any(x=>x.Event==C.Kind.StatusParamChanged&&x.Sid==4727&&x.Param==8),"Observed status presence and loss or parameter, never effect");
        Check(!cap.Export().Contains("999999")&&!cap.Export().Contains("123456"),"Unlisted status discarded");
        cap.Stop(C.StopReason.Wipe);int count=cap.Count;M([main with{InCombat=true}]);Check(cap.Count==count&&cap.StoppedBy==C.StopReason.Wipe,"Stop preserves bounded local report");
        Check(cap.Prepare(1321,1069,self,true,false,t)&&cap.Count==0,"New pull resets tokens/data manually");
        var bounded=new C();long stamp=500000;
        Check(bounded.Prepare(1321,1069,self,true,false,stamp),"Prepare bounded capture");
        bounded.Observe(new(stamp,1321,1069,self,true,false,false,Party(),[main]));stamp+=80;
        for(int i=0;i<800&&bounded.Active;i++)
        {
            bounded.Observe(new(stamp,1321,1069,self,true,true,false,Party(),
                [main with{InCombat=true,Targetable=i%2==0,Statuses=[new(4727,(uint)(i%4))]}]));stamp+=80;
        }
        Check(bounded.Count==C.Limit&&bounded.StoppedBy==C.StopReason.Capacity,"Strict bounded event cap");
        var draft=XaiverHighEndTimelines.CreateFullDraft(XaiverHighEndTimelines.Encounters.Single(e=>e.Id=="m9s"));string before=draft.ToJson();
        _=cap.Export();Check(draft.ToJson()==before&&draft.Validate().ReferenceOnly&&!draft.Validate().CanArm,"No source or runtime authority");
        Console.WriteLine("PASS: opt-in bounded anonymous boss/status observation; true same-instance edges, target role only, scope/roster/gap/duplicate/wipe, no raw identifiers or execution.");
    }
}
