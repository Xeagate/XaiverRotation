using XaiverRotation.Engine;
using Xaiver.Dalamud;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Game.ClientState.Objects.Types;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Game.ClientState.Conditions;
using System.Text.Json.Nodes;

static void Check(bool ok,string why){if(!ok)throw new Exception(why);}
var player=new Player();Plugin.ObjectTable.LocalPlayer=player;
var right=new Enemy();var wrong=new Enemy{GameObjectId=102,NameId=2612,BaseId=456};
Plugin.ObjectTable.Add(right);Plugin.ObjectTable.Add(wrong);Plugin.TargetManager.Target=right;
var context=new XaiverTimelineContext(player.GameObjectId,32,733);
string Json(string mode,string target="",string row="7533",string territory="733") =>
    """{"Meta":{"JobId":32,"TerritoryId":TERRITORY},"Anchors":[{"Guid":"a","Time":0,"Sync":{"Type":"InCombat"}},{"Guid":"end","Time":20,"IsEndAnchor":true}],"Entries":[{"Name":"挑釁","StartAnchorGuid":"a","Offset":0,"EntryGroup":{"Type":"action","Action":{"Type":"MODE","JobId":32,"ActionId":ROWDEST}}}]}"""
        .Replace("TERRITORY",territory).Replace("MODE",mode).Replace("ROWDEST",row+target);
XaiverTimelinePlayback Begin(string json,bool consent=true)
{
 var pb=new XaiverTimelinePlayback();pb.Load(XaiverTimelineDraft.Open(json).Validate());
 Check(pb.Arm(context,false,useLiveSkills:consent),"arm fixture");
 pb.Observe(context,true,Environment.TickCount64);pb.Process();return pb;
}
foreach(var mode in new[]{"queueaction","forceaction"})
{
 var legacy=Begin(Json(mode));
 Check(legacy.NextLiveSkill() is null && legacy.Journal.Snapshot().Any(x=>x.Row==7533&&x.State==XaiverTimelineJournalState.InvalidCondition&&x.Detail.Contains("缺少獨立指定目標")),
    "legacy explicit live Provoke fails closed with journal");
 var hintOnly=Begin(Json(mode,",\"TargetNpcNameId\":1482"),false);
 Check(hintOnly.NextLiveSkill() is null,"no consent no action");
 var pb=Begin(Json(mode,",\"TargetNpcNameId\":1482"));
 var cue=pb.NextLiveSkill()??throw new Exception("configured cue absent");
 Check(cue.ProvokeTargetNpcNameId==1482 && cue.Label.Contains("挑釁目標 NPC 1482"),"parser explicit action destination visible in cue");
 XaiverProvokeReceipt? bound=null;
 XaiverProvokePermit Verify()=>XaiverTimelineProvokeNative.Verify(pb,cue,player,bound,out _);
 Check(XaiverTimelineProvokeNative.Verify(pb,cue,player,null,out var got)==XaiverProvokePermit.Permit,"selected actual unique enemy");
 bound=got;
 Plugin.TargetManager.Target=wrong;Check(Verify()==XaiverProvokePermit.WrongSelection,"different currently selected king never substitutes");
 Plugin.TargetManager.Target=null;Check(Verify()==XaiverProvokePermit.WrongSelection,"no target");
 Plugin.TargetManager.Target=right;
 var duplicate=new Enemy{GameObjectId=305,IsTargetable=false};Plugin.ObjectTable.Add(duplicate);
 Check(Verify()==XaiverProvokePermit.AmbiguousTarget,"second living same-name enemy, even untargetable, is ambiguous");
 Plugin.ObjectTable.Remove(duplicate);right.IsTargetable=false;Check(Verify()==XaiverProvokePermit.NotAttackable,"untargetable");
 right.IsTargetable=true;right.StatusFlags=StatusFlags.None;Check(Verify()==XaiverProvokePermit.NotAttackable,"unengaged enemy");
 right.StatusFlags=StatusFlags.InCombat;right.Attackable=false;Check(Verify()==XaiverProvokePermit.NotAttackable,"not attackable");
 right.Attackable=true;right.CurrentHp=0;Check(Verify()==XaiverProvokePermit.MissingTarget,"dead intended NPC");
 right.CurrentHp=100;Plugin.ObjectTable.Remove(right);Check(Verify()==XaiverProvokePermit.MissingTarget,"absent intended NPC");
 Plugin.ObjectTable.Add(right);right.GameObjectId=999;Check(Verify()==XaiverProvokePermit.InstanceChanged,"same name new entity cannot replace bound NPC");
 right.GameObjectId=101;right.BaseId=999;Check(Verify()==XaiverProvokePermit.InstanceChanged,"same entity different base cannot replace bound NPC");
 right.BaseId=123;Plugin.DataManager.Known=false;Check(Verify()==XaiverProvokePermit.UnknownNpc,"invalid name sheet");Plugin.DataManager.Known=true;
 Plugin.ClientState.IsPvP=true;Check(Verify()==XaiverProvokePermit.InvalidScope,"PvP");Plugin.ClientState.IsPvP=false;
 Plugin.IsTraining=true;Check(Verify()==XaiverProvokePermit.InvalidScope,"training");Plugin.IsTraining=false;
 Plugin.Transitioning=true;Check(Verify()==XaiverProvokePermit.InvalidScope,"transition");Plugin.Transitioning=false;
 Plugin.ViewingCutscene=true;Check(Verify()==XaiverProvokePermit.InvalidScope,"cutscene");Plugin.ViewingCutscene=false;
 Plugin.Condition[ConditionFlag.InCombat]=false;Check(Verify()==XaiverProvokePermit.InvalidScope,"out of combat");Plugin.Condition[ConditionFlag.InCombat]=true;
 Plugin.ClientState.TerritoryType=734;Check(Verify()==XaiverProvokePermit.InvalidScope,"other duty");Plugin.ClientState.TerritoryType=733;
 pb.CancelLiveSkills("test cancellation");Check(Verify()==XaiverProvokePermit.InvalidScope,"cancel live permission");
}
// An actual cast from Nael is the clock anchor, not the designated Twintania destination.
var syncedJson="""
{"Meta":{"JobId":32,"TerritoryId":733},"Anchors":[{"Guid":"a","Time":0,"Sync":{"Type":"InCombat"}},
 {"Guid":"b","Time":2,"Sync":{"Type":"CastStart","NpcNameId":2612,"ActionId":9910}},
 {"Guid":"end","Time":20,"IsEndAnchor":true}],
 "Entries":[{"Name":"挑釁","StartAnchorGuid":"b","Offset":0,"EntryGroup":{"Type":"action",
 "Action":{"Type":"queueaction","JobId":32,"ActionId":7533,"TargetNpcNameId":1482}}}]}
""";
var synced=new XaiverTimelinePlayback();synced.Load(XaiverTimelineDraft.Open(syncedJson).Validate());
Check(synced.Arm(context,false,useLiveSkills:true),"scoped cast anchor");
var current=Environment.TickCount64;
synced.Observe(context,true,current-2000);synced.Observe(context,true,current);
synced.RecordCast(9910,current,102,2612,false);synced.Process();
var sc=synced.NextLiveSkill()??throw new Exception("synced cue not queued");
Plugin.TargetManager.Target=wrong;
Check(XaiverTimelineProvokeNative.Verify(synced,sc,player,null,out _)==XaiverProvokePermit.WrongSelection,
    "even the confirmed sync source is not selected action destination");
Plugin.TargetManager.Target=right;
Check(XaiverTimelineProvokeNative.Verify(synced,sc,player,null,out _)==XaiverProvokePermit.Permit,
    "explicit destination accepted only when selected and unique");
synced.OnDutyWipe(false);
Check(XaiverTimelineProvokeNative.Verify(synced,sc,player,null,out _)==XaiverProvokePermit.InvalidScope,"wipe expires original cue");
var legacySync=new XaiverTimelinePlayback();
legacySync.Load(XaiverTimelineDraft.Open(syncedJson.Replace(",\"TargetNpcNameId\":1482","")).Validate());
Check(legacySync.Arm(context,false,useLiveSkills:true),"legacy sync fixture");
legacySync.Observe(context,true,current-2000);legacySync.Observe(context,true,current);
legacySync.RecordCast(9910,current,102,2612,false);legacySync.Process();
Check(legacySync.NextLiveSkill() is null && legacySync.Journal.Snapshot().Any(x=>x.Row==7533&&
    x.Detail.Contains("缺少獨立指定目標")),"confirmed sync source is not inherited as a legacy action target");
var phaseJson=Json("queueaction",",\"TargetNpcNameId\":1482").Replace("{\"Guid\":\"end\"",
    "{\"Guid\":\"phase\",\"Time\":1,\"IsPhaseAnchor\":true,\"Sync\":{\"Type\":\"CastStart\",\"NpcNameId\":2612,\"ActionId\":9910}}, {\"Guid\":\"end\"");
var transitioned=new XaiverTimelinePlayback();transitioned.Load(XaiverTimelineDraft.Open(phaseJson).Validate());
Check(transitioned.Arm(context,false,useLiveSkills:true),"phase fixture");
transitioned.Observe(context,true,10_000);transitioned.Process();
var expiredCue=transitioned.NextLiveSkill()??throw new Exception("phase initial cue missing");
Check(transitioned.TryProvokeScope(expiredCue,context,10_000,out _),"fresh staged phase target custody");
transitioned.Observe(context,true,11_000);transitioned.RecordCast(9910,11_000,102,2612,false);transitioned.Process();
Check(transitioned.NextLiveSkill() is null && !transitioned.TryProvokeScope(expiredCue,context,11_000,out _),"new phase retires old Provoke even before 3s");
Check(XaiverOpenerValidation.BlocksArming(XaiverOpenerIssue.ExplicitProvokeTargetRequired),"legacy scripted opener cannot bypass explicit target");
var malformed=Begin(Json("queueaction",",\"TargetNpcNameId\":\"not-npc\""));
Check(malformed.NextLiveSkill() is null,"malformed target never grants Provoke");
var plain=Begin(Json("queueaction","",row:"7538"));
Check(plain.NextLiveSkill()?.ActionId==7538,"other skill unchanged");
var hint=Begin(Json("queueskill"));
Check(hint.NextLiveSkill() is null,"Provoke hints never send");
var unscoped=Begin(Json("queueaction",",\"TargetNpcNameId\":1482",territory:"0"));
var uc=unscoped.NextLiveSkill()??throw new Exception("no unscoped test");
Check(XaiverTimelineProvokeNative.Verify(unscoped,uc,player,null,out _)==XaiverProvokePermit.InvalidScope,"wildcard territory never grants Provoke");
var json=Json("queueaction",",\"TargetNpcNameId\":1482");
var draft=XaiverTimelineDraft.Open(json);
Check(XaiverTimelineDraft.Open(draft.ToJson()).Validate().Preview.Any(x=>x.ProvokeTargetNpcNameId==1482),"editor saved and reopened destination");
var scope=new XaiverProvokeScope(10,32,733,1000,"cue",1482,2000,2000);
var list=new[]{new XaiverProvokeEnemy(101,1482,123,true)};
Check(XaiverTimelineProvokeTarget.Check(scope,2000,true,101,list,null,out var receipt)==XaiverProvokePermit.Permit,"fresh initial source");
Check(XaiverTimelineProvokeTarget.Check(scope,2251,true,101,list,null,out _)==XaiverProvokePermit.StaleObservation,"stale source");
Check(XaiverTimelineProvokeTarget.Check(scope with{ObservedAt=2251},2251,true,101,list,null,out _)==XaiverProvokePermit.StaleObservation,"first observation too late for cue");
Check(XaiverTimelineProvokeTarget.Check(scope with{ObservedAt=2251},2251,true,101,list,receipt,out _)==XaiverProvokePermit.Permit,"fresh subsequent observation retains same instance");
Check(XaiverTimelineProvokeTarget.Check(scope with{ObservedAt=2251},2251,true,999,[new(999,1482,123,true)],receipt,out _)==XaiverProvokePermit.InstanceChanged,"different observed instance after initial receipt");
Console.WriteLine("PASS source-linked native Provoke: actual action target, distinct sync, legacy diagnostic, no consent, wrong/absent/ambiguous/dead/changed target, PvE and duty custody, cancellation, fresh same-instance evidence");
