using System.Numerics;
using Xaiver.Dalamud;
using XaiverRotation.Engine;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Game.ClientState.Objects.Types;

static void Expect(bool value, string label)
{
    if (!value) throw new Exception(label);
}

NativeTargetRelationSmoke.Run();

var actor = new Actor { GameObjectId = 1 };
Plugin.ObjectTable.LocalPlayer=actor;
var ally = new Actor { GameObjectId = 2 };
var old = new Enemy { GameObjectId = 10, Position = new(5, 0, 0) };
var near = new Enemy { GameObjectId = 20, Position = new(4, 0, 0), TargetObjectId = 2 };
var unengaged = new Enemy { GameObjectId = 30, Position = new(2, 0, 0), StatusFlags = StatusFlags.None };
var outsider = new Enemy { GameObjectId = 40, Position = new(2, 0, 0), TargetObjectId = 99 };
var unknownTarget = new Enemy { GameObjectId = 50, Position = new(2, 0, 0), TargetObjectId = 0 };
var immune = new Enemy { GameObjectId = 60, Position = new(2, 0, 0), Immune = true };
Plugin.PartyList.Add(new(ally));
Plugin.ObjectTable.AddRange(new IGameObject[] { actor, ally, old, near, unengaged, outsider, unknownTarget, immune });
Plugin.TargetManager.Target = old;

// Actual target classifier and selector, not the previous permissive mock.
int identityFailures=0,identityChecks=0;
void IdentityCheck(bool ok,string reason){identityChecks++;if(!ok){identityFailures++;Console.WriteLine("INVALID INITIAL IDENTITY: "+reason);}}
var targetSnapshot=Plugin.ObjectTable.ToArray();
Plugin.ObjectTable.Clear();Plugin.ObjectTable.Add(actor);
var invalidHostile=new Enemy {GameObjectId=XaiverTargetRanking.NoNativeTarget,Address=200,
 Position=new(2,0,0),StatusFlags=StatusFlags.InCombat|StatusFlags.Hostile,CurrentHp=100,MaxHp=100};
Plugin.ObjectTable.Add(invalidHostile);Plugin.TargetManager.Target=invalidHostile;
IdentityCheck(!XaiverPveTarget.CanDamage(invalidHostile),"native no-target sentinel cannot classify as attackable");
IdentityCheck(XaiverTargetSelector.Select(actor,XaiverTargetPriority.Manual,0) is null,"manual no-target sentinel cannot enter live attack");
IdentityCheck(XaiverTargetSelector.Select(actor,XaiverTargetPriority.HighestHp,0) is null,"auto scan no-target sentinel cannot enter live attack");
invalidHostile.GameObjectId=999;invalidHostile.Address=0;
IdentityCheck(!XaiverPveTarget.CanDamage(invalidHostile),"zero address hostile flag cannot establish actor");
IdentityCheck(XaiverTargetSelector.Select(actor,XaiverTargetPriority.HighestHp,0) is null,"zero address cannot win target ranking");
invalidHostile.Address=200;invalidHostile.GameObjectId=0;
IdentityCheck(!XaiverPveTarget.CanDamage(invalidHostile),"zero ID hostile flag cannot establish actor");
invalidHostile.GameObjectId=999;
IdentityCheck(XaiverTargetSelector.Select(actor,XaiverTargetPriority.HighestHp,0)==invalidHostile,"real candidate unchanged");
actor.GameObjectId=XaiverTargetRanking.NoNativeTarget;
IdentityCheck(!XaiverPveTarget.CanDamage(invalidHostile),"sentinel local actor cannot authorize damage");
actor.GameObjectId=1;actor.Address=0;
IdentityCheck(!XaiverPveTarget.CanDamage(invalidHostile),"zero-address local actor cannot authorize damage");
actor.Address=100;
IdentityCheck(!new XaiverAutoRun(32,XaiverTargetRanking.NoNativeTarget,999,123).IsValid &&
    !new XaiverAutoRun(32,1,XaiverTargetRanking.NoNativeTarget,123).IsValid,"session cannot arm from sentinel identities");
IdentityCheck(!new XaiverTargetSample(XaiverTargetRanking.NoNativeTarget,100,100).IsValid,"ranking samples reject sentinel");
var invalidPick=new XaiverAutoTargetSync();invalidPick.ModeChanged(true,0);
IdentityCheck(!invalidPick.TryTakeVisibleSelection(true,false,false,XaiverTargetRanking.NoNativeTarget,0) &&
    invalidPick.Pending,"invalid native sentinel cannot consume one permitted visible pick");
IdentityCheck(invalidPick.TryTakeVisibleSelection(true,false,false,999,0),"valid next pick still consumes the original receipt");
// Invalid party-slot identity must not poison the actual eligible candidate ranking.
var staleParty=new Actor{GameObjectId=XaiverTargetRanking.NoNativeTarget,Address=0};
Plugin.PartyList.Add(new(staleParty));
var bogus=new Enemy{GameObjectId=998,Address=201,Position=new(2,0,0),
    CurrentHp=1000,MaxHp=1000,TargetObjectId=XaiverTargetRanking.NoNativeTarget};
Plugin.ObjectTable.Add(bogus);
IdentityCheck(XaiverTargetSelector.Select(actor,XaiverTargetPriority.HighestHp,0)==invalidHostile,
    "invalid sentinel party slot cannot make a no-target NPC outrank real engaged enemy");
staleParty.GameObjectId=777;bogus.TargetObjectId=777;
IdentityCheck(!XaiverTargetSelector.CanContinueAuto(actor,bogus) &&
    XaiverTargetSelector.Select(actor,XaiverTargetPriority.HighestHp,0)==invalidHostile,
    "zero-address party slot cannot authorize a new engaged NPC");
staleParty.Address=222;staleParty.IsDead=true;
IdentityCheck(!XaiverTargetSelector.CanContinueAuto(actor,bogus) &&
    XaiverTargetSelector.Select(actor,XaiverTargetPriority.HighestHp,0)==invalidHostile,
    "dead party slot with stale positive HP cannot authorize engagement");
staleParty.IsDead=false;staleParty.GameObjectId=0;bogus.TargetObjectId=0;
IdentityCheck(XaiverTargetSelector.Select(actor,XaiverTargetPriority.HighestHp,0)==invalidHostile,
    "zero native party ID cannot confer engagement");
staleParty.GameObjectId=777;bogus.TargetObjectId=777;
IdentityCheck(XaiverTargetSelector.CanContinueAuto(actor,bogus) &&
    XaiverTargetSelector.Select(actor,XaiverTargetPriority.HighestHp,0)==bogus,
    "valid living party actor still authorizes its engaged target");
Plugin.PartyList.RemoveAt(Plugin.PartyList.Count-1);
// A native no-target placeholder is the same lack of selection as zero,
// not a deliberate new visible player selection.
var placeholder=new XaiverAutoTargetSync();
placeholder.ModeChanged(true,XaiverTargetRanking.NoNativeTarget);
placeholder.ObserveSelected(0,false);
IdentityCheck(placeholder.Pending,"placeholder-to-null cannot cancel startup receipt");
placeholder.ModeChanged(true,invalidHostile.GameObjectId);
placeholder.ObserveSelected(invalidHostile.GameObjectId,true);
invalidHostile.CurrentHp=0;
var sentinelLoss=XaiverTargetSelector.ObserveSelectionLoss(actor,invalidHostile.GameObjectId,
    XaiverTargetRanking.NoNativeTarget);
IdentityCheck(sentinelLoss==XaiverAutoTargetLoss.NativeUnavailable,"genuine native death while placeholder visible is recognized");
placeholder.ObserveSelected(XaiverTargetRanking.NoNativeTarget,false,sentinelLoss);
IdentityCheck(placeholder.Pending&&placeholder.TryTakeVisibleSelection(true,false,false,bogus.GameObjectId,
    XaiverTargetRanking.NoNativeTarget),"positive lost-native receipt survives sentinel and can select once");
invalidHostile.CurrentHp=100;
placeholder.ModeChanged(true,invalidHostile.GameObjectId);placeholder.ObserveSelected(invalidHostile.GameObjectId,true);
sentinelLoss=XaiverTargetSelector.ObserveSelectionLoss(actor,invalidHostile.GameObjectId,XaiverTargetRanking.NoNativeTarget);
placeholder.ObserveSelected(XaiverTargetRanking.NoNativeTarget,false,sentinelLoss);
IdentityCheck(!placeholder.Pending,"manual clear of live enemy to sentinel remains no replacement");
var placeholderNpc=new Enemy {GameObjectId=XaiverTargetRanking.NoNativeTarget,Address=0};
Plugin.TargetManager.Target=placeholderNpc;invalidHostile.TargetObjectId=0;
IdentityCheck(XaiverTargetSelector.CanRecoverNativeReturn(actor,invalidHostile,invalidHostile.GameObjectId,invalidHostile.GameObjectId),
    "proven temporary return treats the exact reserved placeholder as absent");
IdentityCheck(!XaiverTargetSelector.CanRecoverNativeReturn(actor,invalidHostile,0,invalidHostile.GameObjectId),
    "placeholder alone cannot create a native return receipt");
Plugin.ObjectTable.Clear();Plugin.ObjectTable.AddRange(targetSnapshot);Plugin.TargetManager.Target=old;
Console.WriteLine($"Native initial identity checks={identityChecks}, errors={identityFailures}");
Expect(identityFailures==0,$"initial native identity matrix {identityChecks} checks, {identityFailures} failures");
var sync = new XaiverAutoTargetSync();
sync.ModeChanged(true, old.GameObjectId);
void Observe()
{
    var current = Plugin.TargetManager.Target;
    var id = current?.GameObjectId ?? 0;
    var eligible = current is IBattleNpc visible && XaiverTargetSelector.CanContinueAuto(actor, visible);
    var knownLost = !eligible ? XaiverTargetSelector.ObserveSelectionLoss(actor, sync.SelectionLossSubject, id) : XaiverAutoTargetLoss.None;
    sync.ObserveSelected(id, eligible, knownLost);
}

Observe();
Expect(XaiverTargetSelector.CanContinueAuto(actor, old) && !sync.Pending, "Preserve a manually selected eligible enemy.");
old.Position = new(21, 0, 0); // DRK maximum measured from hitbox edge = 20y.
Observe();
Expect(!sync.Pending && XaiverTargetSelector.CanContinueAuto(actor, old), "Exact 20y edge remains eligible.");
old.Position = new(21.01f, 0, 0);
Observe();
Expect(sync.Pending && !XaiverTargetSelector.CanContinueAuto(actor, old), "Moving beyond the DRK range must authorize a replacement.");
var candidate = XaiverTargetSelector.Select(actor, XaiverTargetPriority.HighestHp, old.GameObjectId);
Expect(ReferenceEquals(candidate, near) && XaiverTargetSelector.CanContinueAuto(actor, near),
    "Only the actual already-engaged party enemy can win; unengaged/unknown/outsider/immune cannot.");
Expect(!sync.TryTakeVisibleSelection(true, false, true, near.GameObjectId, old.GameObjectId) &&
    sync.TryTakeVisibleSelection(true, false, false, near.GameObjectId, old.GameObjectId),
    "Confirmed loss grants one visible re-selection, never during timeline ownership.");
Observe();
Expect(!sync.Pending, "Rejected hard selection may not retry every frame.");
Plugin.TargetManager.Target = near; // client reports success/new player selection.
Observe();
Expect(!sync.Pending && sync.PreviouslyEligibleSelection == near.GameObjectId, "New valid target establishes a fresh receipt.");
near.Position = new(25, 0, 0);
Plugin.TargetManager.Target = null;
Observe();
Expect(!sync.Pending, "A manual clear of a live distant enemy is not a confirmed loss.");
near.Position = new(4, 0, 0);
Plugin.TargetManager.Target = near;
Observe();
near.Position = new(25, 0, 0);
Observe();
Expect(sync.Pending && XaiverTargetSelector.ObserveSelectionLoss(actor, near.GameObjectId, near.GameObjectId) == XaiverAutoTargetLoss.Range,
    "Visible range loss grants fresh pending receipt.");
Plugin.TargetManager.Target = null;
Observe();
Expect(!sync.Pending && !sync.TryTakeVisibleSelection(true, false, false, old.GameObjectId, 0),
    "Manual clear cancels an earlier still-pending range-only receipt.");
near.Position = new(4, 0, 0);
Plugin.TargetManager.Target = near;
Observe();
near.TargetObjectId = 0;
Observe();
Expect(!sync.Pending && sync.PreviouslyEligibleSelection == near.GameObjectId, "Loss of enemy target evidence is unknown, not a hard-retarget authorization.");
// The already-running attack session must retain the same still-damageable
// visible enemy when its native target is absent. This does not make that
// enemy a fresh auto-pick or extra AoE/interrupt target for any job.
var oldJob = actor.ClassJob;
foreach (var job in XaiverRoleLab.Jobs)
{
    actor.ClassJob = new(job.Row);
    Expect(!XaiverTargetSelector.CanContinueAuto(actor, near), $"{job.Code} general cohort still requires party-target evidence.");
    Expect(XaiverTargetSelector.CanKeepObservedVisible(actor, near, sync.PreviouslyEligibleSelection, near.GameObjectId),
        $"{job.Code} retain only current proven session target.");
    Expect(!XaiverTargetSelector.CanKeepObservedVisible(actor, near, 0, near.GameObjectId) &&
        !XaiverTargetSelector.CanKeepObservedVisible(actor, near, near.GameObjectId, 0) &&
        !XaiverTargetSelector.CanKeepObservedVisible(actor, near, old.GameObjectId, near.GameObjectId),
        $"{job.Code} no missing or wrong previous receipt and no new session.");
}
actor.ClassJob = oldJob;
// All 21 bound jobs: a known, selected hostile may temporarily lose its
// eligibility; no visible replacement receipt from a self target or immunity.
// Returning native party evidence restores normal eligibility without restart.
foreach (var job in XaiverRoleLab.Jobs.Where(j=>XaiverRotationEngine.FindPve(j.Row)!=null))
{
    actor.ClassJob = new(job.Row);
    var selection=new XaiverAutoTargetSync();
    Plugin.TargetManager.Target=near;
    near.TargetObjectId=ally.GameObjectId;
    selection.ModeChanged(true,near.GameObjectId);
    Expect(XaiverTargetSelector.CanContinueAuto(actor,near),$"{job.Code} initial eligible");
    selection.ObserveSelected(near.GameObjectId,true);
    near.TargetObjectId=near.GameObjectId;
    Expect(!XaiverTargetSelector.CanContinueAuto(actor,near) &&
        !XaiverTargetSelector.CanKeepObservedVisible(actor,near,selection.PreviouslyEligibleSelection,near.GameObjectId),
        $"{job.Code} actual hard self target still not entitled");
    selection.ObserveSelected(near.GameObjectId,false,XaiverTargetSelector.ObserveSelectionLoss(actor,selection.SelectionLossSubject,near.GameObjectId));
    Expect(!selection.Pending && selection.PreviouslyEligibleSelection==near.GameObjectId,$"{job.Code} self target preserves receipt but not new pick");
    near.TargetObjectId=ally.GameObjectId; near.Immune=true;
    Expect(!XaiverTargetSelector.CanContinueAuto(actor,near),$"{job.Code} confirmed immunity remains blocked");
    near.Immune=false;
    Expect(XaiverTargetSelector.CanContinueAuto(actor,near),$"{job.Code} same target after mechanic becomes legal");
    selection.ObserveSelected(near.GameObjectId,true);
    Expect(!selection.Pending && selection.PreviouslyEligibleSelection==near.GameObjectId,$"{job.Code} no restart or replacement needed");
}
actor.ClassJob=oldJob;
near.TargetObjectId = 0xE0000000;
Expect(XaiverTargetSelector.CanKeepObservedVisible(actor,near,near.GameObjectId,near.GameObjectId),"Native no-target sentinel is absent, not outsider.");
near.TargetObjectId = 99;
Expect(!XaiverTargetSelector.CanKeepObservedVisible(actor,near,near.GameObjectId,near.GameObjectId),"Positive outsider target is not absence.");
// Same previously eligible selected boss switches its aggro to a verified
// other-party alliance member. This must not enable new scan/AoE candidates.
var allianceTank = new Actor { GameObjectId = 99, StatusFlags = StatusFlags.AllianceMember };
Plugin.ObjectTable.Add(allianceTank);
Plugin.PartyList.IsAlliance = true;
Plugin.Condition.Bound = true;
var roster = new Member(allianceTank, 555, allianceTank.EntityId, 100, new(123));
Plugin.PartyList.Alliance.Add(roster);
Expect(!XaiverTargetSelector.CanContinueAuto(actor,near), "Alliance evidence cannot broaden generic cohort");
Expect(XaiverTargetSelector.Select(actor,XaiverTargetPriority.HighestHp,near.GameObjectId)!=near,
    "Alliance evidence cannot authorize fresh auto-pick");
Plugin.TargetManager.Target=null;
Expect(!XaiverTargetSelector.CanRecoverNativeReturn(actor,near,near.GameObjectId,near.GameObjectId),
    "Alliance evidence cannot authorize write after selection lost");
Plugin.TargetManager.Target=near;
Expect(XaiverTargetSelector.CanKeepObservedVisible(actor,near,near.GameObjectId,near.GameObjectId),
    "Previously eligible same visible boss must retain with exact current alliance roster proof");
Expect(!XaiverTargetSelector.CanKeepObservedVisible(actor,near,0,near.GameObjectId), "No new target grant");
Expect(!XaiverTargetSelector.CanKeepObservedVisible(actor,near,near.GameObjectId,old.GameObjectId), "No cross session grant");
foreach (var job in XaiverRoleLab.Jobs.Where(j=>XaiverRotationEngine.FindPve(j.Row)!=null))
{
    actor.ClassJob=new(job.Row);
    Expect(XaiverTargetSelector.CanKeepObservedVisible(actor,near,near.GameObjectId,near.GameObjectId), $"{job.Code} same alliance continuity");
    Expect(!XaiverTargetSelector.CanContinueAuto(actor,near), $"{job.Code} no generic extension");
}
actor.ClassJob=oldJob;
void NotAlliance(string label) => Expect(!XaiverTargetSelector.CanKeepObservedVisible(actor,near,near.GameObjectId,near.GameObjectId),label);
Plugin.PartyList.IsAlliance=false; NotAlliance("Not alliance"); Plugin.PartyList.IsAlliance=true;
Plugin.Condition.Bound=false; NotAlliance("Not bound to duty"); Plugin.Condition.Bound=true;
Plugin.PartyList.GroupManagerAddress=0; NotAlliance("No native group"); Plugin.PartyList.GroupManagerAddress=1;
allianceTank.StatusFlags=StatusFlags.None; NotAlliance("No live alliance flag"); allianceTank.StatusFlags=StatusFlags.AllianceMember;
allianceTank.StatusFlags|=StatusFlags.Hostile; NotAlliance("Hostile is not ally"); allianceTank.StatusFlags=StatusFlags.AllianceMember;
allianceTank.CurrentHp=0; NotAlliance("Dead live ally"); allianceTank.CurrentHp=100;
allianceTank.IsDead=true; NotAlliance("Dead flag"); allianceTank.IsDead=false;
Plugin.PartyList.Alliance[0]=roster with {CurrentHP=0}; NotAlliance("Dead roster ally");
Plugin.PartyList.Alliance[0]=roster with {Territory=new(124)}; NotAlliance("Wrong territory");
Plugin.PartyList.Alliance[0]=roster with {ContentId=0}; NotAlliance("Missing content ID");
Plugin.PartyList.Alliance[0]=roster with {EntityId=98}; NotAlliance("Mismatched entity ID");
Plugin.PartyList.Alliance[0]=roster with {GameObject=ally}; NotAlliance("Mismatched live roster object");
Plugin.PartyList.Alliance[0]=roster;
Plugin.PartyList.Alliance.Add(roster); NotAlliance("Ambiguous duplicate roster"); Plugin.PartyList.Alliance.RemoveAt(1);
Plugin.ObjectTable.Remove(allianceTank); NotAlliance("Missing live object");
Plugin.ObjectTable.Add(allianceTank);
Plugin.PartyList.Alliance.Clear(); NotAlliance("Missing native roster");
Plugin.PartyList.Alliance.Add(roster);
Plugin.TargetManager.Target=null; NotAlliance("Explicitly cleared selection");
Plugin.TargetManager.Target=near;
near.Immune=true; NotAlliance("Immune boss"); near.Immune=false;
near.StatusFlags=StatusFlags.None; NotAlliance("Enemy not in combat"); near.StatusFlags=StatusFlags.InCombat;
Plugin.Condition.InCombat=false; NotAlliance("Player left combat"); Plugin.Condition.InCombat=true;
Plugin.ClientState.IsPvP=true; NotAlliance("PvP"); Plugin.ClientState.IsPvP=false;
Plugin.PartyList.Alliance.Clear();
Plugin.PartyList.IsAlliance=false; Plugin.Condition.Bound=false; Plugin.ObjectTable.Remove(allianceTank);
near.TargetObjectId = 0;
Plugin.TargetManager.Target = null;
Expect(!XaiverTargetSelector.CanKeepObservedVisible(actor,near,near.GameObjectId,near.GameObjectId),"Manual clear never retains.");
Plugin.TargetManager.Target = near;
near.Immune = true;
Expect(!XaiverTargetSelector.CanKeepObservedVisible(actor,near,near.GameObjectId,near.GameObjectId),"Immune boss never retains.");
near.Immune = false;
near.IsTargetable = false;
Expect(!XaiverTargetSelector.CanKeepObservedVisible(actor,near,near.GameObjectId,near.GameObjectId),"Untargetable boss never retains.");
near.IsTargetable = true;
near.CurrentHp = 0;
Expect(!XaiverTargetSelector.CanKeepObservedVisible(actor,near,near.GameObjectId,near.GameObjectId),"Defeated boss never retains.");
near.CurrentHp = 100;
near.StatusFlags = StatusFlags.None;
Expect(!XaiverTargetSelector.CanKeepObservedVisible(actor,near,near.GameObjectId,near.GameObjectId),"Out-of-combat enemy never retains.");
near.StatusFlags = StatusFlags.InCombat;
Plugin.Condition.InCombat = false;
Expect(!XaiverTargetSelector.CanKeepObservedVisible(actor,near,near.GameObjectId,near.GameObjectId),"Player combat ended never retains.");
Plugin.Condition.InCombat = true;
near.Position = new(22,0,0);
Expect(!XaiverTargetSelector.CanKeepObservedVisible(actor,near,near.GameObjectId,near.GameObjectId),"Out of native reach never retains.");
near.Position = new(4,0,0);
actor.CurrentHp = 0;
Expect(!XaiverTargetSelector.CanKeepObservedVisible(actor,near,near.GameObjectId,near.GameObjectId),"Player dead never retains.");
actor.CurrentHp = 100;
Plugin.ClientState.IsPvP = true;
Expect(!XaiverTargetSelector.CanKeepObservedVisible(actor,near,near.GameObjectId,near.GameObjectId),"No PvP continuation.");
Plugin.ClientState.IsPvP = false;

near.TargetObjectId = 2;
near.Position = new(float.NaN, 0, 0);
Observe();
Expect(!sync.Pending, "Non-finite geometry cannot authorize a hard retarget.");
near.Position = new(4, 0, 0);
Observe();
near.IsTargetable = false;
if (XaiverTargetSelector.ObserveSelectionLoss(actor, near.GameObjectId, near.GameObjectId) != XaiverAutoTargetLoss.NativeUntargetableAlive)
    throw new Exception("Native untargetable state is positive loss evidence.");
Plugin.TargetManager.Target = null;
Observe();
Expect(sync.Pending, "Client clears a confirmed unavailable target.");
near.IsTargetable = true;
Plugin.TargetManager.Target = near;
Observe();
Expect(!sync.Pending, "New manual selection cancels a pending lost-target receipt.");
Plugin.ObjectTable.Remove(near);
Plugin.TargetManager.Target = null;
Observe();
Expect(sync.Pending && XaiverTargetSelector.Select(actor, XaiverTargetPriority.HighestHp, near.GameObjectId) is null,
    "A missing previously valid instance grants a receipt but does not fabricate any new target.");
Expect(!sync.TryTakeVisibleSelection(true, false, false, 0, 0), "No candidate = no visible selection.");
near.Position = new(4, 0, 0);
near.CurrentHp = 100;
Plugin.ObjectTable.Add(near);
Plugin.TargetManager.Target = near;
Observe();
near.CurrentHp = 0;
Plugin.TargetManager.Target = null;
Observe();
Expect(sync.Pending, "Confirmed previous defeat plus client clear grants one replacement.");
old.Position = new(3, 0, 0);
candidate = XaiverTargetSelector.Select(actor, XaiverTargetPriority.LowestHp, near.GameObjectId);
Expect(ReferenceEquals(candidate, old), "Next legitimate engaged enemy can be selected after the defeated target.");
Expect(sync.TryTakeVisibleSelection(true, false, false, old.GameObjectId, 0) &&
    !sync.TryTakeVisibleSelection(true, false, false, old.GameObjectId, 0), "No repeated write for single confirmed loss.");

// The .426 stall is reproduced against the ordinary selector: the initial
// exact living selection becomes untargetable, the game clears its target,
// then the same hostile returns without a current Native TargetObjectId.
near.CurrentHp = 100;
near.IsTargetable = true;
near.Immune = false;
near.Position = new(2,0,0);
near.StatusFlags = StatusFlags.InCombat;
foreach(var role in XaiverRoleLab.Jobs)
{
    actor.ClassJob=new(role.Row);
    Plugin.TargetManager.Target=near;
    near.TargetObjectId=2;
    sync.ModeChanged(true,near.GameObjectId);
    Observe();
    near.IsTargetable=false;
    Plugin.TargetManager.Target=null;
    Observe();
    Expect(sync.ReturnableNativeLoss==near.GameObjectId, $"{role.Code}: actual living untargetable clear produces exact temporary receipt");
    Expect(!XaiverTargetSelector.CanRecoverNativeReturn(actor,near,sync.ReturnableNativeLoss,near.GameObjectId),"hidden target remains nonattackable");
    near.TargetObjectId=0;
    near.IsTargetable=true;
    Observe();
    Expect(sync.ReturnableNativeLoss==near.GameObjectId &&
        !XaiverTargetSelector.CanContinueAuto(actor,near), $"{role.Code}: generic selector still refuses absent target");
    Expect(XaiverTargetSelector.CanRecoverNativeReturn(actor,near,sync.ReturnableNativeLoss,near.GameObjectId),
        $"{role.Code}: same confirmed return only");
    Expect(!XaiverTargetSelector.CanRecoverNativeReturn(actor,near,0,near.GameObjectId) &&
        !XaiverTargetSelector.CanRecoverNativeReturn(actor,near,sync.ReturnableNativeLoss,old.GameObjectId) &&
        !XaiverTargetSelector.CanRecoverNativeReturn(actor,unknownTarget,sync.ReturnableNativeLoss,near.GameObjectId),
        "no wrong receipt/session or new target");
    near.TargetObjectId=99;
    Expect(!XaiverTargetSelector.CanRecoverNativeReturn(actor,near,sync.ReturnableNativeLoss,near.GameObjectId),"positive outsider refused");
    near.TargetObjectId=0xE0000000;
    near.Immune=true;
    Expect(!XaiverTargetSelector.CanRecoverNativeReturn(actor,near,sync.ReturnableNativeLoss,near.GameObjectId),"returned immune refused");
    near.Immune=false;
    near.StatusFlags=StatusFlags.None;
    Expect(!XaiverTargetSelector.CanRecoverNativeReturn(actor,near,sync.ReturnableNativeLoss,near.GameObjectId),"out of combat target refused");
    near.StatusFlags=StatusFlags.InCombat;
    near.Position=new(100,0,0);
    Expect(!XaiverTargetSelector.CanRecoverNativeReturn(actor,near,sync.ReturnableNativeLoss,near.GameObjectId),"out of range refused");
    near.Position=new(2,0,0);
    Plugin.Condition.InCombat=false;
    Expect(!XaiverTargetSelector.CanRecoverNativeReturn(actor,near,sync.ReturnableNativeLoss,near.GameObjectId),"no new pull");
    Plugin.Condition.InCombat=true;
    Plugin.ClientState.IsPvP=true;
    Expect(!XaiverTargetSelector.CanRecoverNativeReturn(actor,near,sync.ReturnableNativeLoss,near.GameObjectId),"no PvP");
    Plugin.ClientState.IsPvP=false;
    actor.CurrentHp=0;
    Expect(!XaiverTargetSelector.CanRecoverNativeReturn(actor,near,sync.ReturnableNativeLoss,near.GameObjectId),"dead actor refused");
    actor.CurrentHp=100;
    Plugin.TargetManager.Target=old;
    Expect(!XaiverTargetSelector.CanRecoverNativeReturn(actor,near,sync.ReturnableNativeLoss,near.GameObjectId),"manual visible choice wins");
    Plugin.TargetManager.Target=null;
    Expect(!sync.TryTakeVisibleSelection(true,true,false,near.GameObjectId,0) &&
        !sync.TryTakeVisibleSelection(true,false,true,near.GameObjectId,0) &&
        sync.TryTakeVisibleSelection(true,false,false,near.GameObjectId,0) &&
        !sync.TryTakeVisibleSelection(true,false,false,near.GameObjectId,0),"one native return write, not training/timeline");
    Plugin.TargetManager.Target=near;
    sync.ObserveSelected(near.GameObjectId,eligible:true);
    Expect(XaiverTargetSelector.CanKeepObservedVisible(actor,near,sync.PreviouslyEligibleSelection,near.GameObjectId),
        "successful readback continues the already verified session");
    near.IsTargetable=false;Plugin.TargetManager.Target=null;Observe();
    Expect(sync.ReturnableNativeLoss==near.GameObjectId,"a later distinct actual loss may grant another exact receipt");
    near.IsTargetable=true;
}
actor.ClassJob=oldJob;
// Ordinary manual clears, death/despawn and known live old target on clear
// never grant the narrow return allowance. Existing general policy remains.
void StartReturnTest()
{
    near.CurrentHp=100;near.IsTargetable=true;near.TargetObjectId=2;
    Plugin.TargetManager.Target=near;sync.ModeChanged(true,near.GameObjectId);Observe();
}
StartReturnTest();Plugin.TargetManager.Target=null;Observe();
Expect(sync.ReturnableNativeLoss==0,"manual clear live target is no native return receipt");
StartReturnTest();near.IsTargetable=false;Observe();near.IsTargetable=true;Plugin.TargetManager.Target=null;Observe();
Expect(sync.ReturnableNativeLoss==0,"prior hidden receipt cannot grant special return after already live clear");
StartReturnTest();near.CurrentHp=0;Plugin.TargetManager.Target=null;Observe();
Expect(sync.ReturnableNativeLoss==0,"defeat never authorizes special return");
StartReturnTest();near.IsTargetable=false;Plugin.TargetManager.Target=null;Observe();
Plugin.ObjectTable.Remove(near);Observe();
Expect(sync.ReturnableNativeLoss==0,"despawn invalidates narrow living receipt");
Plugin.ObjectTable.Add(near);
StartReturnTest();near.IsTargetable=false;Plugin.TargetManager.Target=null;Observe();
near.CurrentHp=0;Observe();
Expect(sync.ReturnableNativeLoss==0,"death invalidates narrow living receipt");
StartReturnTest();near.IsTargetable=false;Plugin.TargetManager.Target=null;Observe();
sync.ModeChanged(false,0);Expect(sync.ReturnableNativeLoss==0,"manual mode resets return authorization");
// Single selected engaged striking dummy: the real selector's outer
// 5m preference is only a ranking band, not a hard range limit.
actor.ClassJob = new(20);
var dummy = new Enemy { GameObjectId=77, NameId=541, TargetObjectId=0 };
Plugin.ObjectTable.Clear();
Plugin.ObjectTable.Add(actor);
Plugin.ObjectTable.Add(dummy);
Plugin.TargetManager.Target=dummy;
foreach (float radius in new[]{0f,1.5f,3f})
foreach (float distance in new[]{4.99f,5f,5.01f,6f,8f,10f,10.01f,20f,20.01f})
{
    dummy.HitboxRadius=radius;
    dummy.Position=new(distance+radius,0,0);
    bool expected = dummy.Position.X - radius <= 20f;
    Expect(XaiverTargetSelector.CanContinueAuto(actor,dummy)==expected,$"MNK solo dummy {distance} radius {radius}");
    foreach (bool area in new[]{false,true})
        Expect(ReferenceEquals(XaiverTargetSelector.Select(actor, XaiverTargetPriority.HighestHp,
            dummy.GameObjectId, area:area),dummy)==expected,"MNK solo dummy range independent of group preference");
}
Console.WriteLine("PASS: actual XaiverTargetSelector + visible selection receipt for DRK pulling movement, range, death, despawn, manual clear, and safe engaged candidate ranking and same observed active-session absent-target continuity across 21 jobs.");
