import test from 'node:test'
import assert from 'node:assert/strict'
import {readFile} from 'node:fs/promises'
import {validateTimeline} from '../timeline-model.js'
const valid={schemaVersion:1,title:'Test',durationSeconds:60,events:[{id:'a',name:'Raidwide',category:'boss',startSeconds:10,durationSeconds:3}]}
test('accepts a valid timeline',()=>assert.deepEqual(validateTimeline(valid),{valid:true,errors:[]}))
test('rejects unsupported schema and invalid duration',()=>{const r=validateTimeline({...valid,schemaVersion:2,durationSeconds:0});assert.equal(r.valid,false);assert.ok(r.errors.length>=2)})
test('rejects duplicate IDs, unknown category and out-of-range events',()=>{const r=validateTimeline({...valid,events:[...valid.events,{...valid.events[0],category:'other',startSeconds:59,id:'a'}]});assert.equal(r.valid,false);assert.ok(r.errors.some(x=>x.includes('不可重複')));assert.ok(r.errors.some(x=>x.includes('不支援')));assert.ok(r.errors.some(x=>x.includes('超出時間軸長度')))})
test('rejects unknown properties and blank names',()=>{const r=validateTimeline({...valid,unexpected:true,events:[{...valid.events[0],name:'',extra:1}]});assert.equal(r.valid,false);assert.ok(r.errors.some(x=>x.includes('未知欄位')));assert.ok(r.errors.some(x=>x.includes('非空字串')))})
test('UI exposes pan controls, keyboard editing and validation',async()=>{const app=await readFile(new URL('../app.js',import.meta.url),'utf8'),html=await readFile(new URL('../index.html',import.meta.url),'utf8');assert.match(app,/keydown/);assert.match(app,/panLeft/);assert.match(app,/validateTimeline/);assert.match(html,/id="panRight"/);assert.match(html,/aria-live="polite"/)})

test('rejects empty exports that cannot be loaded by the plugin',()=>{
  assert.equal(validateTimeline({...valid,events:[]}).valid,false)
})
test('bounds the ruler duration and plugin node count',()=>{
  assert.equal(validateTimeline({...valid,durationSeconds:Number.MAX_VALUE}).valid,false)
  const events=Array.from({length:1401},(_,i)=>({...valid.events[0],id:String(i)}))
  assert.equal(validateTimeline({...valid,events}).valid,false)
  assert.equal(validateTimeline({...valid,events:events.slice(0,1400)}).valid,true)
})
test('matches plugin millisecond rounding for duration and end bounds',()=>{
  const check=(plan,start,duration)=>validateTimeline({...valid,durationSeconds:plan,events:[
    {...valid.events[0],startSeconds:start,durationSeconds:duration}]}).valid
  assert.equal(check(1,0,.0004),false)
  assert.equal(check(1,.9985,.0015),false)
  assert.equal(check(.3,.1,.2),true)
})
