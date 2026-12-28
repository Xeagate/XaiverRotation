using Xaiver.Dalamud;
using XaiverRotation.Engine;

internal static class NativeTargetRelationSmoke
{
    internal static void Run()
    {
        static void Check(bool value,string reason)
        { if(!value)throw new Exception(reason); }
        var local=new Actor{GameObjectId=102};
        var party=new Actor{GameObjectId=103};
        Plugin.PartyList.Add(new(party));
        var enemy=new Enemy{ GameObjectId=991,TargetObjectId=party.GameObjectId,IsCasting=true,
            CastTargetObjectId=991,CurrentCastTime=1,TotalCastTime=2 };
        XaiverTargetRelationSnapshot Read()=>XaiverNativeTargetRelationReader.Read(local,enemy,true);
        var snapshot=Read();
        Check(snapshot.EnemyTarget==XaiverObservedTargetRelation.PartyLiving &&
            snapshot.CastObservation==XaiverObservedCastRelation.ActiveActionCast &&
            snapshot.CastTarget==XaiverObservedTargetRelation.EnemySelf,
            "Native current target and self-cast target are separate.");
        enemy.TargetObjectId=enemy.GameObjectId;
        Check(Read().EnemyTarget==XaiverObservedTargetRelation.EnemySelf,"actual self target separate from self cast");
        enemy.TargetObjectId=0;Check(Read().EnemyTarget==XaiverObservedTargetRelation.Absent,"zero");
        enemy.TargetObjectId=0xE0000000;Check(Read().EnemyTarget==XaiverObservedTargetRelation.Absent,"native sentinel");
        enemy.TargetObjectId=local.GameObjectId;Check(Read().EnemyTarget==XaiverObservedTargetRelation.LocalPlayer,"local");
        enemy.TargetObjectId=party.GameObjectId;party.CurrentHp=0;
        Check(Read().EnemyTarget==XaiverObservedTargetRelation.PartyUnavailable,"dead teammate");
        enemy.TargetObjectId=424242;Check(Read().EnemyTarget==XaiverObservedTargetRelation.Other,"other");
        enemy.IsCasting=false;
        Check(Read().CastObservation==XaiverObservedCastRelation.NoActiveCast &&
            Read().CastTarget==XaiverObservedTargetRelation.Unobserved,"no stale cast target");
        enemy.IsCasting=true;enemy.TotalCastTime=float.NaN;
        Check(Read().CastObservation==XaiverObservedCastRelation.InvalidOrUnknown &&
            Read().CastTarget==XaiverObservedTargetRelation.Unobserved,"invalid cast");
        var absent=XaiverNativeTargetRelationReader.Read(local,null,null);
        Check(absent.Selection==XaiverVisibleSelectionKind.None&&absent.Targetable is null&&
            absent.EnemyTarget==XaiverObservedTargetRelation.Unobserved,"absent is not immune or dead");
        Plugin.PartyList.Clear();
        Console.WriteLine("PASS: native current target versus cast-target relation, anonymous types only, no target mutation.");
    }
}
