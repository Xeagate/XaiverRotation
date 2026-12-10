import test from 'node:test';
import assert from 'node:assert/strict';
import {readFile} from 'node:fs/promises';
import '../ptl-model.js';
const M=globalThis.XaiverPtl;

test('editor specs and shared example are stable',async()=>{
  assert.equal(Object.keys(M.syncs).length,12);
  assert.equal(Object.keys(M.nodes).length,7);
  assert.equal(Object.keys(M.conditions).length,15);
  assert.equal(Object.keys(M.actions).length,23);
  const sample=JSON.parse(await readFile(new URL('../../docs/examples/timeline/xaiver-pr-cast-sync.json',import.meta.url),'utf8'));
  assert.deepEqual(M.checkShape(sample),M.sample());
  assert.deepEqual(M.errors(sample),[]);
});
test('entry offsets are exclusive and optional annotations do not split functional anchors',()=>{
  const d=M.sample();
  d.Anchors.push({...M.anchor(1,'備註'),IsTechnicalAnchor:true});
  assert.deepEqual(M.errors(d),[]);
  d.Entries[0].Offset=15;assert.match(M.errors(d).join(),/15 秒/);
  d.Entries[0].Offset=14.9998;assert.match(M.errors(d).join(),/15 秒/);
  d.Entries[0].Offset=.5;d.Anchors[0].Sync.Type='None';assert.match(M.errors(d).join(),/InCombat/);
  d.Anchors[0].Sync.Type='InCombat';d.Anchors[1].IsEndAnchor=true;assert.match(M.errors(d).join(),/中段/);
});
test('copied subtrees retain data and always remap node IDs',()=>{
  const d=M.sample(),source=d.Entries[1].EntryGroup,clone=M.copyBranch(source,d);
  assert.notEqual(clone.Id,source.Id);
  assert.ok(clone.Children.every((c,i)=>c.Id!==source.Children[i].Id));
  assert.deepEqual(clone.Children.at(-1).Actions,source.Children.at(-1).Actions);
  assert.equal(M.catalog({123:{n:'本機名稱'}})[123],'本機名稱');
  assert.throws(()=>M.set({},'__proto__.x',true));
  assert.throws(()=>M.checkShape({...d,Anchors:[null]}));
});

test('the unified Xaiver editor preserves the native opener format and validates short GCDs',async()=>{
  const native=JSON.parse(await readFile(new URL('../../docs/examples/timeline/xaiver-native-editor-sample.json',import.meta.url),'utf8'));
  assert.deepEqual(M.nativeShape(native),M.nativeSample());
  assert.deepEqual(M.nativeErrors(native),[]);
  assert.notEqual(native.executeOpener,true);
  native.opener[0].gcdSeconds=1.5;
  native.opener[0].weaves.push({name:'第二插技',offsetSeconds:1.5});
  assert.match(M.nativeErrors(native).join(),/最多 1 筆/);
  assert.match(M.nativeErrors(native).join(),/落在當格/);
  native.executeOpener=true;
  native.opener[0].actionId='1e2';
  assert.match(M.nativeErrors(native).join(),/缺有效技能 ID/);
  assert.throws(()=>M.nativeShape(M.sample()));
});

test('editor validation shares the same acceptance fixtures as the game importer',async()=>{
  const fixtures=JSON.parse(await readFile(new URL('../../tests/fixtures/timeline-editor-import-parity.json',import.meta.url),'utf8'));
  assert.ok(fixtures.length>=14);
  for(const fixture of fixtures){
    const doc=JSON.parse(await readFile(new URL('../../docs/examples/timeline/'+fixture.base,import.meta.url),'utf8'));
    for(const [path,value] of Object.entries(fixture.edits)){
      const parts=path.split('/');
      const parent=parts.slice(0,-1).reduce((x,key)=>x[key],doc);
      parent[parts.at(-1)]=value;
    }
    const issues=doc.schemaVersion===1?M.nativeErrors(doc):M.errors(doc);
    assert.equal(issues.length===0,fixture.accepted,fixture.name+': '+issues.join('｜'));
    if(fixture.feedback)assert.ok(issues.join('｜').includes(fixture.feedback),fixture.name);
  }
});

test('Windows project launcher opens the full Xaiver timeline editor',async()=>{
  const command=await readFile(new URL('../../scripts/start-timeline.cmd',import.meta.url),'utf8');
  assert.match(command,/Start-Process 'http:\/\/127\.0\.0\.1:4173\/ptl\.html'/);
});

test('PTL diagnostics identify anchor, group, child and specific skill row; unsupported content only warns',()=>{
  const d=M.sample(),group=d.Entries[1].EntryGroup;
  d.Anchors[1].Sync.NpcNameId='123';
  d.Entries[1].Offset=45;
  group.Children[1].DelayMs=-1;
  group.Children[2].Actions[0].Skills[1].ActionId=0;
  group.Children[2].Actions.push({Type:'csharpaction',Script:'do not execute'});
  const issues=M.diagnostics(d);
  assert.deepEqual(issues.map(x=>[x.severity,x.code,x.path]),[
    ['error','cast-npc-id','/Anchors/1/Sync'],
    ['error','group-offset','/Entries/1/Offset'],
    ['error','delay-range','/Entries/1/EntryGroup/Children/1/DelayMs'],
    ['error','skill-id','/Entries/1/EntryGroup/Children/2/Actions/0/Skills/1/ActionId'],
    ['warning','unsupported-action','/Entries/1/EntryGroup/Children/2/Actions/1']
  ]);
  assert.deepEqual([issues[3].anchor,issues[3].group,issues[3].node],[d.Anchors[1].Name,d.Entries[1].Name,group.Children[2].Name]);
  d.Anchors[1].Sync.NpcNameId=123;
  d.Entries[1].Offset=1.5;
  group.Children[1].DelayMs=0;
  group.Children[2].Actions[0].Skills[1].ActionId=2878;
  assert.equal(M.errors(d).length,0);
  assert.equal(M.diagnostics(d)[0].severity,'warning');
  group.Children[2].Actions=[null];
  assert.equal(M.diagnostics(d)[0].path,'/Entries/1/EntryGroup/Children/2/Actions/0');
  assert.throws(()=>M.checkShape(d),{path:'/Entries/1/EntryGroup/Children/2/Actions/0'});
});

test('PTL accepts only positive numeric cast NPC filters, also for waiting conditions',()=>{
  const d=M.sample(),a=d.Anchors[1],group=d.Entries[1].EntryGroup;
  a.Sync.Params.npcNameId=234;
  assert.equal(M.npc(a.Sync),234);
  a.Sync.NpcNameId=123;
  assert.ok(M.diagnostics(d).some(x=>x.code==='cast-npc-id'));
  M.setNpc(a.Sync,123);
  assert.equal(a.Sync.Params.npcNameId,undefined);
  group.Children.push({...M.makeNode('condition',99),Conditions:[{Type:'caststart',ActionId:1,NpcNameId:null}]});
  assert.ok(M.diagnostics(d).some(x=>x.code==='condition-npc-id'));
  M.setNpc(group.Children.at(-1).Conditions[0],null);
  assert.equal(M.errors(d).length,0);
});

test('four built-in and locally saved custom presets insert independent prompt-only groups',()=>{
  const d=M.sample(),anchor=d.Anchors[0].Guid;
  for(const key of Object.keys(M.presets)){
    const group=M.makePreset(key,d,anchor);
    assert.ok(group.EntryGroup.Children.every(x=>x.Actions.every(a=>a.Type==='showhint')));
    d.Entries.push(group);
  }
  const e=d.Entries.at(-1),first=M.maxNodeId(d),saved=M.customPreset('自訂單插',e.EntryGroup);
  const x=M.insertCustomPreset(saved,d,d.Anchors[1].Guid);
  assert.equal(x.Name,'自訂單插');
  assert.notEqual(x.Guid,e.Guid);
  assert.ok(x.EntryGroup.Id>first);
  assert.ok(x.EntryGroup.Children[0].Id>x.EntryGroup.Id);
  x.EntryGroup.Children[0].Actions[0].Message='new';
  assert.notEqual(saved.node.Children[0].Actions[0].Message,'new');
  d.Entries.push(x);
  assert.equal(M.errors(d).length,0);
  assert.throws(()=>M.makePreset('potion',d,d.Anchors.at(-1).Guid),/非結束/);
  assert.throws(()=>M.customPreset('不支援',{Type:'action',Actions:[{Type:'csharpaction',Script:'x'}]}),/只支援/);
});

test('CastStart field shows effective ID aliases and a manual edit replaces only those aliases', () => {
  const rule={Type:'CastStart', ActionId:601, Params:{regex:'602|603', NpcNameId:123}};
  assert.equal(M.castActionText(rule), '602|603');
  M.setCastActionText(rule, '604|605');
  assert.deepEqual(rule,{Type:'CastStart', ActionId:'604|605', Params:{NpcNameId:123}});
  M.setCastActionText(rule, '');
  assert.equal(M.castActionText(rule), '');
  assert.deepEqual(rule.Params,{NpcNameId:123});
});

test('new timeline uses the full combat label without changing old timeline names or sync keys', () => {
  const blank=M.newDocument();
  assert.equal(blank.Anchors[0].Name, '進入戰鬥');
  assert.equal(blank.Anchors[0].Sync.Type, 'InCombat');
  const legacy=structuredClone(blank);
  legacy.Anchors[0].Name='進'+'戰';
  assert.equal(M.checkShape(legacy).Anchors[0].Name, legacy.Anchors[0].Name);
  assert.deepEqual(M.errors(legacy), []);
});

test('native opener rejects auto countdown collisions at playback precision, not manual reminders',()=>{
  const d=M.nativeSample();
  d.executeOpener=true;
  d.countdown=[
    {name:'第一筆',secondsRemaining:4,actionId:2876},
    {name:'第二筆',secondsRemaining:4.0004,actionId:2878}
  ];
  assert.match(M.nativeErrors(d).join(),/同一倒數時間/);
  d.countdown[1].secondsRemaining=4.001;
  assert.deepEqual(M.nativeErrors(d),[]);
  d.executeOpener=false;
  d.countdown[1].secondsRemaining=4;
  assert.deepEqual(M.nativeErrors(d),[]);
});

test('native opener checks runtime boolean flags without coercing them',()=>{
  const d=M.nativeSample();
  d.executeOpener=true;
  d.countdown=[{name:'藥物', secondsRemaining:4, itemId:7, hq:'false'},
    {name:'預讀', secondsRemaining:2, actionId:2878, precast:1}];
  d.opener[0].self='false';
  d.opener[0].weaves[0].self=null;
  for(const field of ['hq','precast','self'])assert.match(M.nativeErrors(d).join(),new RegExp(field+'.*布林值'));
  d.countdown[0].hq=false;
  d.countdown[1].precast=false;
  d.opener[0].self=false;
  d.opener[0].weaves[0].self=true;
  assert.deepEqual(M.nativeErrors(d),[]);
});

test('PTL diagnoses invalid runtime job or territory scopes, including legacy Job',()=>{
  for(const [name,bad] of [['JobId',-1],['jobId',1.5],['TerritoryId','cat'],['Job',4_294_967_296]]){
    const d=M.sample();
    d.Meta[name]=bad;
    if(name==='jobId')delete d.Meta.JobId;
    assert.ok(M.diagnostics(d).some(x=>x.code==='scope-id'),name);
  }
  const d=M.sample();
  d.Meta.Job='31';
  d.Meta.TerritoryId=4_294_967_295;
  assert.deepEqual(M.errors(d),[]);
});

test('PTL honors IsEnabled when checking the first anchor and other disabled synchronizers',()=>{
  const d=M.sample();
  d.Anchors[0].IsEnabled=false;
  assert.ok(M.diagnostics(d).some(x=>x.code==='first-anchor'));
  d.Anchors[0].IsEnabled=true;
  d.Anchors[1].IsEnabled=false;
  delete d.Anchors[1].Sync.Params.ActionId;
  assert.ok(!M.diagnostics(d).some(x=>x.code==='cast-action-id'));
});

test('conflicting nonzero job scopes cannot silently favor one alias',()=>{
  const d=M.sample();
  d.Meta.JobId=30;
  d.Meta.Job='31';
  assert.ok(M.diagnostics(d).some(x=>x.code==='scope-conflict'));
  d.Meta.Job='30';
  assert.deepEqual(M.errors(d),[]);
  const n=M.nativeSample();
  n.Meta.Job=30;
  assert.match(M.nativeErrors(n).join(),/職業 ID.*不一致/);
});

test('editing an imported disabled alias changes the effective playback state',()=>{
  const row={Enabled:true,isEnabled:false,Other:42};
  assert.equal(M.enabled(row),false);
  M.setEnabled(row,true);
  assert.equal(M.enabled(row),true);
  assert.deepEqual(row,{Enabled:true,isEnabled:true,Other:42});
  M.setEnabled(row,false);
  assert.equal(M.enabled(row),false);
});

test('phase view groups anchors without modifying the editable timeline',()=>{
  const doc=M.newDocument();
  const [initial,end]=doc.Anchors;
  const p1={...M.anchor(10,'P1'),IsPhaseAnchor:true};
  const p2={...M.anchor(20,'P2'),IsPhaseAnchor:true};
  const comment={...M.anchor(12,'註記'),IsCommentAnchor:true,IsPhaseAnchor:true};
  const tool=M.anchor(22,'工具');
  const unknown=M.anchor(null,'待填時間');
  doc.Anchors=[end,p2,comment,tool,initial,p1,unknown];
  const original=structuredClone(doc);
  const {options,groups}=M.anchorPhaseView(doc);
  assert.deepEqual(options.map(x=>x.key),['all','before','phase:5','phase:1']);
  assert.deepEqual(groups.get('before'),[initial]);
  assert.deepEqual(groups.get('phase:5'),[p1,comment]);
  assert.deepEqual(groups.get('phase:1'),[p2,tool,end]);
  assert.equal(groups.get('all').length,7);
  assert.deepEqual(doc,original);
});
