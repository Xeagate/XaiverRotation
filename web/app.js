import {validateTimeline,TIMELINE_CATEGORIES} from './timeline-model.js'
const state={events:[],selected:null,zoom:100,snap:true,title:'Untitled Timeline',duration:120},history=[],future=[]
const tracks=document.querySelector('#tracks'),ruler=document.querySelector('#ruler'),status=document.querySelector('#status'),inspector=document.querySelector('#eventInspector'),emptyInspector=document.querySelector('#emptyInspector'),scroller=document.querySelector('#timelineScroll')
const labels={boss:'Boss 機制',player:'玩家事件',mitigation:'減傷',manual:'手動標記',simulated:'模擬事件'}
const px=()=>7*state.zoom/100, ms=v=>Math.round(v*1000)
const snap=v=>state.snap?Math.max(0,Math.round(v*2)/2):Math.max(0,v)
const boundStart=(value,length)=>Math.min(ms(snap(value)),Math.max(0,ms(state.duration)-ms(length)))/1000
const boundDuration=(value,start)=>{
 const max=ms(state.duration)-ms(start), min=Math.min(100,max)
 return Math.max(min,Math.min(max,ms(value)))/1000
}
const maxFileBytes=1_000_000
function snapshot(){return JSON.stringify({events:state.events,selected:state.selected,title:state.title,duration:state.duration})}
function saveHistory(previous=snapshot()){history.push(previous);if(history.length>100)history.shift();future.length=0;buttons()}
function restore(raw){const d=JSON.parse(raw);Object.assign(state,d);render()}
function buttons(){document.querySelector('#undo').disabled=!history.length;document.querySelector('#redo').disabled=!future.length}
function selected(){return state.events.find(x=>x.id===state.selected)}
function updateInspector(){const e=selected();inspector.hidden=!e;emptyInspector.hidden=!!e;if(!e)return;for(const [id,key] of [['editName','name'],['editCategory','category'],['editStart','startSeconds'],['editDuration','durationSeconds']])document.querySelector('#'+id).value=e[key]}
function render(){const width=state.duration*px();tracks.replaceChildren();ruler.replaceChildren();ruler.style.width=width+'px'
 for(let t=0;t<=state.duration;t+=10){const tick=document.createElement('span');tick.className='tick';tick.style.left=t*px()+'px';tick.textContent=t+'s';ruler.append(tick)}
 for(const cat of TIMELINE_CATEGORIES){const lane=document.createElement('div');lane.className='track';lane.style.width=width+'px';lane.dataset.category=cat;const label=document.createElement('span');label.className='lane-label';label.textContent=labels[cat];lane.append(label)
  for(const e of state.events.filter(x=>x.category===cat)){const block=document.createElement('button');block.className='event'+(state.selected===e.id?' selected':'');block.style.left=e.startSeconds*px()+'px';block.style.width=Math.max(14,e.durationSeconds*px())+'px';block.textContent=e.name;block.title='拖曳移動；拖曳右側把手調整長度';block.setAttribute('aria-pressed',String(state.selected===e.id));block.addEventListener('click',()=>{state.selected=e.id;updateInspector();render()})
   const handle=document.createElement('span');handle.className='resize';handle.setAttribute('aria-label','調整事件長度');block.append(handle)
   block.addEventListener('pointerdown',ev=>{
    if(ev.button!==0)return
    ev.preventDefault();ev.stopPropagation()
    const previous=snapshot()
    state.selected=e.id
    const resizing=ev.target===handle,x=ev.clientX,start=e.startSeconds,len=e.durationSeconds
    block.setPointerCapture(ev.pointerId)
    const move=mv=>{
     const delta=(mv.clientX-x)/px()
     if(resizing)e.durationSeconds=boundDuration(Math.round((len+delta)*10)/10,e.startSeconds)
     else e.startSeconds=boundStart(start+delta,e.durationSeconds)
     block.style.left=e.startSeconds*px()+'px';block.style.width=Math.max(14,e.durationSeconds*px())+'px'
    }
    const finish=evt=>{
     block.removeEventListener('pointermove',move);block.removeEventListener('pointerup',finish);block.removeEventListener('pointercancel',finish)
     if(evt.type==='pointercancel'){e.startSeconds=start;e.durationSeconds=len}
     else if(e.startSeconds!==start||e.durationSeconds!==len){saveHistory(previous);status.textContent='事件位置／長度已更新'}
     render()
    }
    block.addEventListener('pointermove',move);block.addEventListener('pointerup',finish,{once:true});block.addEventListener('pointercancel',finish,{once:true})
   })
   lane.append(block)}tracks.append(lane)}
 updateInspector();buttons()}
function addEvent(){const name=document.querySelector('#eventName').value.trim()||'未命名事件',startSeconds=snap(Number(document.querySelector('#eventTime').value)||0),durationSeconds=Math.max(.1,Number(document.querySelector('#eventDuration').value)||.1),category=document.querySelector('#eventCategory').value;if(ms(startSeconds)+ms(durationSeconds)>ms(state.duration)){status.textContent='事件超出時間軸長度，請調整開始或持續秒數';return}saveHistory();const e={id:crypto.randomUUID(),name,startSeconds,durationSeconds,category};state.events.push(e);state.selected=e.id;state.events.sort((a,b)=>a.startSeconds-b.startSeconds);render();status.textContent='已新增：'+name}
document.querySelector('#add').addEventListener('click',addEvent)
document.querySelector('#applyEdit').addEventListener('click',()=>{const e=selected();if(!e)return;const start=snap(Number(document.querySelector('#editStart').value)),len=Number(document.querySelector('#editDuration').value);if(!Number.isFinite(start)||start<0||!Number.isFinite(len)||len<=0||ms(len)<=0||ms(start)+ms(len)>ms(state.duration)){status.textContent='開始與持續秒數必須有效，且不可超出時間軸';return}saveHistory();e.name=document.querySelector('#editName').value.trim()||'未命名事件';e.category=document.querySelector('#editCategory').value;e.startSeconds=start;e.durationSeconds=len;render();status.textContent='事件資料已更新'})
document.querySelector('#deleteEvent').addEventListener('click',()=>{if(!state.selected)return;saveHistory();state.events=state.events.filter(x=>x.id!==state.selected);state.selected=null;render();status.textContent='事件已刪除'})
document.querySelector('#zoom').addEventListener('input',e=>{state.zoom=Number(e.target.value);document.querySelector('#zoomValue').value=state.zoom+'%';render()})
document.querySelector('#snap').addEventListener('change',e=>state.snap=e.target.checked)
document.querySelector('#undo').addEventListener('click',()=>{if(!history.length)return;future.push(snapshot());restore(history.pop());status.textContent='已復原'})
document.querySelector('#redo').addEventListener('click',()=>{if(!future.length)return;history.push(snapshot());restore(future.pop());status.textContent='已重做'})
document.querySelector('#panLeft').addEventListener('click',()=>scroller.scrollBy({left:-300,behavior:'smooth'}))
document.querySelector('#panRight').addEventListener('click',()=>scroller.scrollBy({left:300,behavior:'smooth'}))
document.querySelector('#export').addEventListener('click',()=>{
 const data={schemaVersion:1,title:state.title,durationSeconds:state.duration,events:state.events},check=validateTimeline(data)
 if(!check.valid){status.textContent='無法匯出：'+check.errors.join('；');return}
 const json=new Blob([JSON.stringify(data,null,2)],{type:'application/json'})
 if(json.size>maxFileBytes){status.textContent='無法匯出：檔案不可超過 1 MB';return}
 const url=URL.createObjectURL(json),a=document.createElement('a')
 a.href=url;a.download='timeline-draft.json';a.click();setTimeout(()=>URL.revokeObjectURL(url),1500)
 status.textContent='已匯出並通過資料驗證'
})
document.querySelector('#importFile').addEventListener('change',async ev=>{
 const file=ev.target.files?.[0];ev.target.value='';if(!file)return
 try{
  if(file.size>maxFileBytes)throw new Error('檔案不可超過 1 MB')
  const data=JSON.parse(await file.text()),check=validateTimeline(data);if(!check.valid)throw Error(check.errors.join('；'))
  saveHistory();state.events=data.events;state.title=data.title;state.duration=data.durationSeconds;state.selected=null;render()
  status.textContent='已匯入並通過資料驗證'
 }catch(err){status.textContent='匯入失敗：'+err.message}
})
document.addEventListener('keydown',ev=>{const target=ev.target,typing=target instanceof HTMLInputElement||target instanceof HTMLSelectElement||target instanceof HTMLTextAreaElement;if(typing)return
 if((ev.ctrlKey||ev.metaKey)&&ev.key.toLowerCase()==='z'){ev.preventDefault();document.querySelector(ev.shiftKey?'#redo':'#undo').click();return}
 if((ev.ctrlKey||ev.metaKey)&&ev.key.toLowerCase()==='y'){ev.preventDefault();document.querySelector('#redo').click();return}
 const e=selected();if(!e)return
 if(ev.key==='Delete'||ev.key==='Backspace'){ev.preventDefault();document.querySelector('#deleteEvent').click();return}
 if(['ArrowLeft','ArrowRight'].includes(ev.key)){
  ev.preventDefault()
  const normalStep=ev.shiftKey?.5:.1
  const step=!ev.altKey&&state.snap?(ev.shiftKey?1:.5):normalStep
  const delta=ev.key==='ArrowRight'?step:-step
  const key=ev.altKey?'durationSeconds':'startSeconds'
  const value=ev.altKey?boundDuration(e.durationSeconds+delta,e.startSeconds):boundStart(e.startSeconds+delta,e.durationSeconds)
  if(value===e[key])return
  saveHistory();e[key]=value;render();status.textContent='鍵盤已調整選取事件'
 }
})
scroller.addEventListener('keydown',ev=>{if(ev.key===' '&&!['INPUT','BUTTON'].includes(ev.target.tagName)){ev.preventDefault();scroller.scrollBy({left:240,behavior:'smooth'})}})
render()
