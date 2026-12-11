(() => {
  'use strict';
  const M=globalThis.XaiverPtl,$=id=>document.getElementById(id);
  let mode='ptl', native=M.nativeBlank(), nativeDirty=false;
  let doc=M.newDocument(), aid=doc.Anchors[0].Guid, eid=null, current=null, drag=null, dirty=false, phaseFilter='all';
  const nativeNames=JSON.parse($('ptl-native-names')?.textContent??'{}');
  let names=M.catalog(nativeNames);
  const E=(tag,text)=>{const e=document.createElement(tag);if(text!=null)e.textContent=text;return e;};
  const tell=s=>{$('notice').textContent=s;};
  function jumpTo(issue) {
    const e=doc.Entries[issue.entryIndex],a=doc.Anchors[issue.anchorIndex];
    phaseFilter='all';locatorAnchor=a;locatorEntry=e;
    aid=a?.Guid;eid=e?.Guid;current=null;draw();
    const parts=issue.path.split('/');
    let pane;
    while(parts.length>1&&!pane){
      const path=parts.join('/');
      pane=[...$('ptl-layout').querySelectorAll('[data-issue-path]')].find(x=>x.dataset.issuePath===path);
      parts.pop();
    }
    for(let ancestor=pane;ancestor;ancestor=ancestor.parentElement)
      if(ancestor instanceof HTMLDetailsElement)ancestor.open=true;
    pane??=e?$('entry'):a?$('anchor'):$('anchors');
    const focus=pane.querySelector('summary, input, select, button');focus?.focus({preventScroll:true});
    pane.scrollIntoView({block:'nearest'});
  }
  function help() {
    const id=mode==='ptl'?'validation':'native-validation',box=$(id);box.replaceChildren();
    if(mode==='native'){
      const problems=M.nativeErrors(native);
      if(problems.length){const list=E('ul');list.className='error';for(const p of problems)list.append(E('li',p));box.append(list);}
      else {const p=E('p','起手、插技和提示校驗通過。');p.className='success';box.append(p);}
      $('save').disabled=problems.length>0;return;
    }
    const problems=M.diagnostics(doc),errors=problems.filter(p=>p.severity==='error').length;
    const header=E('p',problems.length?`${errors} 項錯誤・${problems.length-errors} 項播放警告`:'錨點、區間與行為組校驗通過。');
    header.className=errors?'error':problems.length?'warning':'success';box.append(header);
    if(problems.length){
      const list=E('ul');list.className='issues';
      for(const p of problems){
        const row=E('li'),tag=E('strong',p.severity==='error'?'錯誤 · 阻止匯出':'警告 · 保留但可能不播放');
        tag.className=p.severity;row.append(tag,E('p',p.message));
        const label=[p.anchor,p.group,p.node].filter(Boolean).join(' › ');
        row.append(E('code',p.path));
        if(p.anchorIndex!=null||p.entryIndex!=null)row.append(B(label||'定位問題',()=>jumpTo(p)));
        list.append(row);
      }
      box.append(list);
    }
    $('save').disabled=errors>0;
  }
  const touch=()=>{if(mode==='ptl')dirty=true;else nativeDirty=true;help();};
  const B=(text,fn)=>{const b=E('button',text);b.type='button';b.onclick=fn;return b;};
  function field(parent,label,value,update,options) {
    const wrap=E('label'),legend=E('span',label);
    const input=E(options?.list?'select':options?.kind==='*'?'textarea':'input');
    wrap.append(legend,input);
    if(options?.list){
      const list=options.list;
      if(value!=null && !Object.hasOwn(list,value))input.append(new Option(`保留：${value}`,value));
      for(const [key,title] of Object.entries(list))input.append(new Option(title,key));
    } else if(options?.kind!=='*')input.type=options?.kind==='#'?'number':options?.kind==='?'?'checkbox':'text';
    if(options?.kind==='#') input.step='any';
    if(input.type==='checkbox')input.checked=!!value;
    else input.value=options?.kind==='*'?JSON.stringify(value??[],null,2):value??'';
    let h;
    if(label.includes('ActionId') || label.endsWith('skillId') || label==='技能 ID') {
      h=E('div',names[value]??(value?`未知技能 #${value}`:''));h.className='hint';wrap.append(h);
    }
    const change=()=>{try {
      const v=input.type==='checkbox'?input.checked:input.type==='number'?
        (input.value===''?null:input.valueAsNumber):options?.kind==='*'?JSON.parse(input.value):input.value;
      update(v);touch();input.setCustomValidity('');
      if(h)h.textContent=names[v]??(v?`未知技能 #${v}`:'');
    } catch(ex) {input.setCustomValidity(ex.message);input.reportValidity();tell(ex.message);}};
    input.addEventListener(input.tagName==='SELECT'||input.type==='checkbox'||options?.kind==='*'?'change':'input',change);
    parent.append(wrap);
  }
  const F=(parent,label,obj,path,kind,list)=>path==='Enabled'&&kind==='?'
    ?field(parent,label,M.enabled(obj),v=>M.setEnabled(obj,v),{kind})
    :field(parent,label,M.get(obj,path),v=>M.set(obj,path,v),{kind,list});
  function switchDoc(next) {
    if(next?.schemaVersion===1&&!Array.isArray(next?.Anchors)){
      native=M.nativeShape(next);native.Meta??={};mode='native';nativeDirty=false;
    }else{doc=M.checkShape(next);phaseFilter='all';clearLocator();aid=M.functional(doc)[0]?.Guid??doc.Anchors[0]?.Guid;eid=null;current=null;mode='ptl';dirty=false;}
    draw();
  }
  function protect(action,to=mode) {
    if(!(to==='ptl'?dirty:nativeDirty)||confirm('此模式有尚未匯出的修改，要繼續嗎？'))action();
  }
  function moveChildren(array,from,to) {if(to<0||to>=array.length||from===to)return;array.splice(to,0,array.splice(from,1)[0]);touch();draw();}
  let locatorAnchor,locatorEntry;
  const activeAnchor=()=>doc.Anchors.includes(locatorAnchor)?locatorAnchor:doc.Anchors.find(a=>M.guidEquals(a.Guid,aid));
  const activeEntry=()=>doc.Entries.includes(locatorEntry)?locatorEntry:doc.Entries.find(e=>e.Guid===eid);
  function clearLocator(){locatorAnchor=undefined;locatorEntry=undefined;}
  const group=e=>e.EntryGroup??e.EntryGroupDef;
  function selectAnchor(id){clearLocator();aid=id;eid=null;current=null;draw();}
  function dnd(el,kind,list,indexOrObject,onDrop) {
    el.draggable=true;
    el.addEventListener('dragstart',ev=>{ev.stopPropagation();drag={kind,list,item:indexOrObject};ev.dataTransfer.setData('text/plain',kind);ev.dataTransfer.effectAllowed='move';});
    el.addEventListener('dragend',()=>{drag=null;});
    el.addEventListener('dragover',ev=>{if(drag){ev.stopPropagation();ev.preventDefault();}});
    el.addEventListener('drop',ev=>{ev.stopPropagation();ev.preventDefault();if(drag)onDrop(drag);drag=null;});
  }
  function draw() {
    $('ptl-layout').hidden=mode!=='ptl';$('native-layout').hidden=mode!=='native';
    $('mode-ptl').setAttribute('aria-pressed',String(mode==='ptl'));
    $('mode-native').setAttribute('aria-pressed',String(mode==='native'));
    if(mode==='native'){drawNative();help();return;}
    const phase=M.anchorPhaseView(doc), picker=$('phase-filter');
    if(!phase.groups.get(phaseFilter)?.includes(activeAnchor()) && phaseFilter!=='all')phaseFilter='all';
    picker.replaceChildren(...phase.options.map(p=>new Option(p.label,p.key)));
    picker.value=phaseFilter;
    picker.disabled=phase.options.length===1;
    picker.onchange=()=>{
      const selected=activeAnchor(), rows=phase.groups.get(picker.value);
      phaseFilter=picker.value;
      if(rows?.length&&!rows.includes(selected)){
        locatorAnchor=rows[0];locatorEntry=undefined;aid=rows[0].Guid;eid=null;current=null;
      }
      draw();
    };
    const a=activeAnchor(), e=activeEntry();
    for(const id of ['meta','anchors','anchor','entries','entry'])$(id).replaceChildren();
    F($('meta'),'檔名',doc.Meta,'Name');F($('meta'),'職業 ID（0 不限）',doc.Meta,'JobId','#');
    F($('meta'),'區域 ID（0 不限）',doc.Meta,'TerritoryId','#');
    for (const x of phase.groups.get(phaseFilter)) {
      const r=E('div'),b=B(`${x.Time??'?'} 秒 · ${x.Name??'未命名'}${x.IsEndAnchor?'〔結束〕':''}`,()=>selectAnchor(x.Guid));r.className='row';
      if(M.guidEquals(x.Guid,aid))b.className='active'; r.append(b);
      r.ondragover=ev=>{if(drag?.kind==='entry')ev.preventDefault();};
      r.ondrop=ev=>{if(drag?.kind==='entry'){ev.preventDefault();clearLocator();drag.item.StartAnchorGuid=x.Guid;aid=x.Guid;eid=drag.item.Guid;drag=null;touch();draw();}};
      $('anchors').append(r);
    }
    if(a){
      const o=$('anchor'),box=E('div');o.dataset.issuePath='/Anchors/'+doc.Anchors.indexOf(a);box.className='fields';o.append(E('h3','所選錨點'),box);
      F(box,'名稱',a,'Name');F(box,'時間（秒）',a,'Time','#');
      if(M.diagnostics(doc).some(p=>p.code==='anchor-guid'&&p.anchorIndex===doc.Anchors.indexOf(a)))o.append(B('重新產生錨點識別碼',()=>{
        a.Guid=M.guid();aid=a.Guid;touch();draw();
        tell('已更新此錨點的識別碼；舊識別碼若仍屬其他錨點，其行為組不會被移動。需要時可手動重新掛載。');
      }));
      for(const [k,l] of Object.entries({Enabled:'啟用同步',IsPhaseAnchor:'階段',IsEndAnchor:'結束',IsTechnicalAnchor:'技術標記',IsCommentAnchor:'註解標記'}))
        field(box,l,k==='Enabled'?M.enabled(a):(a[k]??false),
          v=>{if(k==='Enabled')M.setEnabled(a,v);else a[k]=v;draw();},{kind:'?'});
      field(box,'同步規則',a.Sync?.Type??'None',v=>{a.Sync={...M.sync(v),...a.Sync,Type:v};draw();},{list:M.syncs});
      if(a.Sync&&a.Sync.Type!=='None'){
        const s=a.Sync;
        for(const [k,l] of Object.entries({WindowBefore:'提前範圍（秒）',WindowAfter:'延後範圍（秒）',MatchTime:'指定匹配時間',JumpTargetTime:'指定跳轉時間'}))F(box,l,s,k,'#');
        F(box,'強制跳時（只保存）',s,'IsForceJump','?');
        const rule=String(s.Type).toLowerCase();
        if(rule==='actioneffect')F(box,'技能 ID',s,'Params.ActionId');
        if(rule==='caststart'){
          field(box,'技能 ID',M.castActionText(s),v=>M.setCastActionText(s,v));
          field(box,'NPC 名稱 ID（留空僅匹配已選取目標）',M.npc(s),v=>{
            M.setNpc(s,v);
          },{kind:'#'});
        }
        F(box,'同步 Params（JSON）',s,'Params','*');
        const l=E('p',['InCombat','CastStart'].includes(s.Type)?'Xaiver 可讀取進入戰鬥或敵人讀條；未填 NPC 名稱 ID 時只匹配已選取的目標。':'此規則可以編輯與保存，Xaiver 目前不播放。');
        l.className='muted';o.append(l);
      }
      o.append(B('重新整理順序',draw),B('刪除錨點',()=>{
        if(doc.Entries.some(x=>M.guidEquals(x.StartAnchorGuid,a.Guid))){tell('先移走或刪除這個錨點的行為組。');return;}
        doc.Anchors=doc.Anchors.filter(x=>x!==a);aid=doc.Anchors[0]?.Guid;touch();draw();
      }));
    }
    const entries=doc.Entries.filter(x=>M.guidEquals(x.StartAnchorGuid,aid)).sort((a,b)=>a.Offset-b.Offset);
    const orphan=doc.Entries.filter(x=>!doc.Anchors.some(v=>M.guidEquals(v.Guid,x.StartAnchorGuid)));
    for(const x of [...entries,...orphan]) {
      const r=E('div'),b=B(`+${x.Offset??'?'} 秒 · ${x.Name??'行為組'}${orphan.includes(x)?'（未掛載）':''}`,()=>{locatorEntry=x;eid=x.Guid;current=null;draw();});
      r.className='row';if(eid===x.Guid)b.className='active';r.append(b);
      dnd(r,'entry',null,x,()=>{});$('entries').append(r);
    }
    $('save-preset').disabled=!e;
    $('add-preset').disabled=$('add-entry').disabled=!a||!M.functional(doc).slice(0,-1).includes(a);
    if(e) {
      const o=$('entry'),box=E('div');o.dataset.issuePath='/Entries/'+doc.Entries.indexOf(e);box.className='fields';o.append(E('h3','所選行為組'),box);
      F(box,'名稱',e,'Name');F(box,'偏移（秒）',e,'Offset','#');F(box,'啟用',e,'Enabled','?');
      if(M.diagnostics(doc).some(p=>p.code==='group-guid'&&p.entryIndex===doc.Entries.indexOf(e)))o.append(B('重新產生行為組識別碼',()=>{
        e.Guid=M.guid();eid=e.Guid;touch();draw();
      }));
      field(box,'掛載錨點',doc.Anchors.find(a=>M.guidEquals(a.Guid,e.StartAnchorGuid))?.Guid??e.StartAnchorGuid,v=>{e.StartAnchorGuid=v;aid=v;locatorAnchor=undefined;draw();},
        {list:Object.fromEntries(M.functional(doc).slice(0,-1).map(x=>[x.Guid,x.Name??x.Guid]))});
      o.append(B('刪除行為組',()=>{doc.Entries=doc.Entries.filter(x=>x!==e);eid=null;current=null;touch();draw();}));
      o.append(renderNode(group(e),null,0,o.dataset.issuePath+(e.EntryGroup!=null?'/EntryGroup':'/EntryGroupDef')));
    }
    help();
  }
  function renderNativeList(container, title, doc, key, initial, render, limit=100) {
    container.append(E('h3',title));
    const list=doc[key]??[];
    for(const [i,item] of list.entries()){
      const panel=E('div');panel.className='item';
      const box=E('div');box.className='fields';panel.append(E('small',title+' #'+(i+1)),box);
      render(box,item);
      const bar=E('div');bar.className='toolbar';
      if(key==='opener')bar.append(B('↑',()=>moveChildren(list,i,i-1)),B('↓',()=>moveChildren(list,i,i+1)));
      bar.append(B('移除',()=>{list.splice(i,1);if(!list.length&&key==='opener')delete doc[key];touch();draw();}));
      panel.append(bar);container.append(panel);
    }
    const add=B('＋ '+title,()=>{(doc[key]??=[]).push(initial(list.length));touch();draw();});
    add.disabled=list.length>=limit;container.append(add);
  }
  function drawNative() {
    for(const id of ['native-meta','native-countdown','native-slots','native-events'])$(id).replaceChildren();
    F($('native-meta'),'標題',native,'title');F($('native-meta'),'時間軸長度（秒）',native,'durationSeconds','#');
    F($('native-meta'),'職業 ID',native,'Meta.JobId','#');F($('native-meta'),'區域 ID（0 不限）',native,'Meta.TerritoryId','#');
    field($('native-meta'),'輸出起手執行設定（遊戲內仍需預備）',native.executeOpener,v=>{
      if(v&&!confirm('這會在 JSON 裡標記需要執行的起手；Xaiver 裡還是要通過原生檢查並手動預備。確定？')){draw();return;}
      if(v)native.executeOpener=true;else delete native.executeOpener;draw();
    },{kind:'?'});
    renderNativeList($('native-countdown'),'倒數',native,'countdown',()=>({name:'手動準備',secondsRemaining:3}),(b,n)=>{
      F(b,'提示名稱',n,'name');F(b,'倒數剩餘秒數',n,'secondsRemaining','#');
      F(b,'技能 ID',n,'actionId','#');F(b,'藥水物品 ID',n,'itemId','#');F(b,'高品質',n,'hq','?');F(b,'預讀條',n,'precast','?');
    },20);
    renderNativeList($('native-slots'),'GCD',native,'opener',()=>({gcd:'新 GCD',gcdSeconds:2.5,weaves:[]}),(b,n)=>{
      F(b,'名稱',n,'gcd');F(b,'GCD 秒數',n,'gcdSeconds','#');F(b,'技能 ID',n,'actionId','#');F(b,'以自己為目標',n,'self','?');
      const nested=E('div');nested.className='item';b.append(nested);
      renderNativeList(nested,'插技',n,'weaves',i=>({name:'新插技',offsetSeconds:i===0?.7:1.4}),(w,x)=>{
        F(w,'技能名稱',x,'name');F(w,'插入秒數',x,'offsetSeconds','#');F(w,'技能 ID',x,'actionId','#');F(w,'以自己為目標',x,'self','?');
      },M.weaveLimit(n.gcdSeconds));
    },100);
    renderNativeList($('native-events'),'提示',native,'events',()=>({id:M.guid(),name:'新提示',category:'manual',startSeconds:0,durationSeconds:.5}),(b,n)=>{
      F(b,'提示名稱',n,'name');F(b,'進入戰鬥後秒數',n,'startSeconds','#');F(b,'提示長度（秒）',n,'durationSeconds','#');
      F(b,'分類',n,'category',null,{manual:'手動',player:'玩家',boss:'首領',mitigation:'減傷',simulated:'模擬'});
    });
  }
  function renderSpec(o,n,kind){
    const plural=kind==='condition'?'Conditions':'Actions',single=kind==='condition'?'Condition':'Action';
    const specs=kind==='condition'?M.conditions:M.actions;
    const list=n[plural]??(n[single]?[n[single]]:[]);
    if(!n[plural]){n[plural]=list;delete n[single];}
    for(const [i,x] of list.entries()) {
      const b=E('div');b.className='item';
      field(b,kind==='condition'?'條件規格':'動作規格',x.Type,v=>{x.Type=v;draw();},
        {list:Object.fromEntries(Object.entries(specs).map(([k,[title]])=>[k,`${title} · ${k}`]))});
      const fields=E('div');fields.className='fields';b.append(fields);
      const spec=Object.entries(specs).find(([k])=>k.toLowerCase()===String(x.Type??'').toLowerCase())?.[1];
      for(const item of spec?.slice(1)??[]) {
        const [path,type]=item.split(':');
        if(path==='Skills'||path==='QtStates'){
          const rows=Array.isArray(x[path])?x[path]:[];
          for(const [index,data] of rows.entries()){
            if(!data||typeof data!=='object')continue;
            const pane=E('div');pane.className='item';pane.append(E('small',`${path} #${index+1}`));
            if(path==='Skills'){F(pane,'技能 ID',data,'ActionId','#');F(pane,'類型',data,'SkillType',null,M.skillTypes);F(pane,'目標',data,'Target');}
            else {F(pane,'名稱',data,'Name');F(pane,'啟用',data,'Enabled','?');}
            pane.append(B('刪除此列',()=>{rows.splice(index,1);touch();draw();}));b.append(pane);
          }
          b.append(B(path==='Skills'?'＋ 技能列':'＋ 設定列',()=>{
            x[path]=rows;rows.push(path==='Skills'?{ActionId:0,SkillType:'OffGcd',Target:'Target'}:{Name:'',Enabled:true});touch();draw();
          }));
        }else if(path==='NpcNameId')field(fields,'NPC 名稱 ID（留空僅匹配已選取目標）',M.npc(x),v=>{
          M.setNpc(x,v);
        },{kind:'#'});
        else F(fields,path,x,path,type,path==='SkillType'?M.skillTypes:null);
      }
      field(b,'完整規格 JSON（保留外掛和進階欄位）',x,v=>{
        if(!v||typeof v!=='object'||Array.isArray(v))throw new Error('規格必須是 JSON 物件。');
        list[i]=v;draw();
      },{kind:'*'});
      b.append(B('移除',()=>{list.splice(i,1);touch();draw();}));o.append(b);
    }
    const b=B(kind==='condition'?'＋ 條件':'＋ 動作',()=>{list.push(kind==='condition'?{Type:'caststart',ActionId:0}:{Type:'showhint',Message:''});touch();draw();});
    o.append(b);
  }
  function renderNode(n,siblings,index,path) {
    const section=E('details');section.open=true;section.className='node';section.dataset.issuePath=path;
    const title=E('summary',`${M.nodes[n.Type]??n.Type} · ${n.Name??'未命名'}`);section.append(title);
    if(siblings && siblings.length>1)dnd(title,'node',siblings,index,d=>{if(d.kind==='node'&&d.list===siblings)moveChildren(siblings,d.item,index);});
    const toolbar=E('div');toolbar.className='toolbar';section.append(toolbar);
    toolbar.append(B('選取',()=>{current=n;tell(`已選取：${n.Name??n.Type}`);}),B('複製節點',()=>copy({kind:'node',value:n})));
    if(siblings)toolbar.append(B('↑',()=>moveChildren(siblings,index,index-1)),B('↓',()=>moveChildren(siblings,index,index+1)),
      B('移除',()=>{siblings.splice(index,1);current=null;touch();draw();}));
    const box=E('div');box.className='fields';section.append(box);
    F(box,'節點名稱',n,'Name');F(box,'啟用',n,'Enabled','?');
    if(n.Type==='delay') F(box,'延遲毫秒',n,'DelayMs','#');
    if(n.Type==='csharprunningaction'){F(box,'持續秒數',n,'Duration','#');F(box,'C# 原文（只保存）',n,'Script');}
    if(n.Type==='condition'){
      F(box,'判斷模式',n,'Mode',null,{auto:'自動',wait:'等待',immediate:'立即'});
      F(box,'所有條件都需成立',n,'UseAndLogic','?');
    }
    if(['condition','branch'].includes(n.Type))renderSpec(section,n,'condition');
    if(n.Type==='action')renderSpec(section,n,'action');
    if(['serial','parallel'].includes(n.Type)) {
      const row=E('div'),kind=E('select');row.className='toolbar';
      for(const [k,l] of Object.entries(M.nodes))kind.append(new Option(l,k));
      row.append(kind,B('＋ 子節點',()=>{(n.Children??=[]).push(M.makeNode(kind.value,M.maxNodeId(doc)+1));touch();draw();}));
      section.append(row);
    }
    if(n.Type==='branch' && !n.Children?.length) section.append(B('建立兩個分支',()=>{
      n.Children=M.makeNode('branch',M.maxNodeId(doc)+1).Children;touch();draw();}));
    for(const [i,c] of (n.Children??[]).entries())section.append(renderNode(c,n.Type==='branch'?null:n.Children,i,path+'/Children/'+i));
    return section;
  }
  function copy(data) {
    $('clip').value=JSON.stringify(data,null,2);
    navigator.clipboard?.writeText($('clip').value).catch(()=>{});
    tell('已放入傳輸欄，也可手動複製。換檔不會清空傳輸欄。');
  }
  function paste(kind) {
    const c=$('clip').value.trim();
    if(c.length>1_000_000)throw new Error('傳輸內容不得超過 1 MB。');
    const p=JSON.parse(c);
    if(p.kind!==kind||!p.value)throw new Error('傳輸欄的資料類型不符。');
    if(kind==='group'){
      const a=activeAnchor();if(!a||!M.functional(doc).slice(0,-1).includes(a))throw new Error('請先選擇非結束的功能錨點。');
      M.checkShape({...M.newDocument(),Entries:[p.value]});
      const e={...structuredClone(p.value),Guid:M.guid(),StartAnchorGuid:a.Guid,EntryGroup:M.copyBranch(group(p.value),doc)};
      delete e.EntryGroupDef;locatorEntry=e;eid=e.Guid;current=e.EntryGroup;doc.Entries.push(e);
    }else{
      const parent=current??(activeEntry()?group(activeEntry()):null);
      if(!parent||!['serial','parallel'].includes(parent.Type))throw new Error('請先選取串行或並行節點。');
      M.checkShape({...M.newDocument(),Entries:[{EntryGroup:p.value}]});
      (parent.Children??=[]).push(M.copyBranch(p.value,doc));
    }
    touch();draw();
  }
  $('mode-ptl').onclick=()=>{mode='ptl';draw();};
  $('mode-native').onclick=()=>{mode='native';draw();};
  $('new').onclick=()=>protect(()=>{switchDoc(mode==='ptl'?M.newDocument():M.nativeBlank());tell('已開新檔。');});
  $('sample').onclick=()=>protect(()=>{
    if(mode==='native'){switchDoc(M.nativeSample());tell('載入機工士三格起手範例；此範例只顯示提示。');}
    else{switchDoc(M.sample());tell('範例中的讀條 900001 是示意 ID，請換成對應副本的真實 ID。');}
  });
  $('open').onchange=async ev=>{
    const file=ev.target.files[0];ev.target.value='';if(!file)return;
    if(file.size>1_000_000){tell('PTL 檔案不能超過 1 MB。');return;}
    try {const next=JSON.parse((await file.text()).replace(/^\uFEFF/,''));protect(()=>{switchDoc(next);tell('已讀取 '+file.name+(mode==='ptl'?'。請查看右側的匯入診斷。':''));},next?.schemaVersion===1&&!Array.isArray(next?.Anchors)?'native':'ptl');}
    catch(ex){tell(ex.path?`未匯入：${ex.path} · ${ex.message}，原稿未變更。`:`未匯入：${ex.message}`);}
  };
  $('names').onchange=async ev=>{
    const file=ev.target.files[0];ev.target.value='';if(!file)return;
    try {if(file.size>12_000_000)throw new Error('技能名稱表上限 12 MB。');names=M.catalog(JSON.parse((await file.text()).replace(/^\uFEFF/,'')),names);draw();tell('已讀取技能名稱表。');}
    catch(ex){tell(ex.message);}
  };
  $('save').onclick=()=>{
    try{const active=mode==='ptl'?M.checkShape(doc):M.nativeShape(native);
      const problems=mode==='ptl'?M.errors(active):M.nativeErrors(active);
      if(problems.length){help();return;}
      const body=JSON.stringify(active,null,2);
      if(new Blob([body]).size>1_000_000)throw new Error('輸出超過插件的 1 MB 匯入上限。');
      const url=URL.createObjectURL(new Blob([body],{type:'application/json'}));
      const a=E('a');a.href=url;a.download=(String(active.Meta?.Name??active.title??'Xaiver').replace(/[^\p{L}\p{N} -]/gu,'_')||'Xaiver')+'.json';a.click();
      setTimeout(()=>URL.revokeObjectURL(url),1500);if(mode==='ptl')dirty=false;else nativeDirty=false;tell('已匯出。遊戲內請使用「匯入 JSON 檔」。');
    }catch(ex){tell(ex.message);}
  };
  $('add-anchor').onclick=()=>{
    const end=M.functional(doc).at(-1);
    const a=M.anchor(end?.IsEndAnchor&&end.Time>0?end.Time/2:20);
    while(M.functional(doc).some(b=>Math.round(b.Time*1000)===Math.round(a.Time*1000)))a.Time+=.01;
    clearLocator();doc.Anchors.push(a);aid=a.Guid;eid=null;touch();draw();
  };
  $('add-entry').onclick=()=>{
    if($('add-entry').disabled)return;
    const e={Guid:M.guid(),Name:'新行為組',Enabled:true,StartAnchorGuid:aid,Offset:0,EntryGroup:M.makeNode('serial',M.maxNodeId(doc)+1)};
    locatorEntry=e;doc.Entries.push(e);eid=e.Guid;current=e.EntryGroup;touch();draw();
  };
  const presetsKey='xaiver-ptl-custom-presets:v1';
  let customPresets=[];
  try {
    const saved=JSON.parse(localStorage.getItem(presetsKey)??'[]');
    if(Array.isArray(saved))for(const p of saved.slice(0,20))
      try{customPresets.push(M.customPreset(p.name,p.node));}catch{/* Ignore invalid entries from storage. */}
  }catch{/* Built-in presets remain available if storage is disabled. */}
  function drawPresets(value) {
    const select=$('preset');select.replaceChildren();
    for(const [key,name] of Object.entries(M.presets))select.append(new Option(name,key));
    for(const [i,p] of customPresets.entries())select.append(new Option('自訂 · '+p.name,'custom:'+i));
    if(value!=null)select.value=value;
    $('delete-preset').disabled=!select.value.startsWith('custom:');
  }
  function persistPresets(next) {
    localStorage.setItem(presetsKey,JSON.stringify(next));customPresets=next;
  }
  drawPresets();
  $('preset').onchange=()=>{$('delete-preset').disabled=!$('preset').value.startsWith('custom:');};
  $('save-preset').onclick=()=>{
    const e=activeEntry();
    if(!e){tell('先選取要儲存的提示行為組。');return;}
    const name=window.prompt('請輸入本機提示範本名稱',e.Name??'');
    if(name===null)return;
    try{
      const p=M.customPreset(name,group(e)), next=[...customPresets];
      let i=next.findIndex(x=>x.name===p.name);
      if(i>=0){if(!confirm('要覆蓋同名的本機範本嗎？'))return;next[i]=p;}
      else {if(next.length>=20)throw new Error('最多儲存 20 個本機範本，請先刪除一個。');i=next.length;next.push(p);}
      persistPresets(next);drawPresets('custom:'+i);tell('已將此提示行為組儲存在目前瀏覽器。');
    }catch(ex){tell('未儲存範本：'+ex.message);}
  };
  $('delete-preset').onclick=()=>{
    const i=Number($('preset').value.split(':')[1]);
    if(!Number.isInteger(i)||!customPresets[i]||!confirm('要刪除此本機範本嗎？已插入的行為組不受影響。'))return;
    try{persistPresets(customPresets.filter((_,index)=>index!==i));drawPresets();tell('已移除本機範本。');}
    catch(ex){tell('未移除範本：'+ex.message);}
  };
  $('add-preset').onclick=()=>{
    if($('add-preset').disabled)return;
    try {
      const key=$('preset').value;
      const e=key.startsWith('custom:')?M.insertCustomPreset(customPresets[Number(key.slice(7))],doc,aid):M.makePreset(key,doc,aid);
      M.checkShape({...doc,Entries:[...doc.Entries,e]});
      locatorEntry=e;doc.Entries.push(e);eid=e.Guid;current=e.EntryGroup;touch();draw();
      tell('已插入可編輯的提示範本，不會代按技能。');
    }catch(ex){tell(ex.message);}
  };
  $('copy-group').onclick=()=>{const e=activeEntry();if(e)copy({kind:'group',value:e});else tell('請先選擇行為組。');};
  $('paste-group').onclick=()=>{try{paste('group');}catch(ex){tell(ex.message);}};
  $('paste-node').onclick=()=>{try{paste('node');}catch(ex){tell(ex.message);}};
  draw();
})();
