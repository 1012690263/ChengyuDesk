'use strict';
const studioArt={};
function enamel(id,a,b,c,paths){
 const name='cy-'+id;
 studioArt[id]=`<svg viewBox="0 0 48 48" fill="none"><defs>
 <linearGradient id="${name}" x2=".34" y2="1"><stop stop-color="${a}"/><stop offset="1" stop-color="${b}"/></linearGradient>
 <linearGradient id="${name}b" x2=".75" y2="1"><stop stop-color="${b}"/><stop offset="1" stop-color="${c}"/></linearGradient></defs>${paths.replaceAll('COLOR',`url(#${name})`).replaceAll('DEEP',`url(#${name}b)`)}</svg>`;
}
enamel('screen','#80e1ff','#2482ec','#1b3aab','<path d="M21 35h6l2 6h5v2H14v-2h5z" fill="#7a8a99"/><rect x="2" y="6" width="44" height="31" rx="3.5" fill="#1b2634"/><rect x="4" y="8" width="40" height="26" rx="2" fill="COLOR"/><path d="M5 33q19-20 25-10t14-5v16H5" fill="DEEP"/><path d="M23 15l4-1v6h-4zm-5 1 4-.8V20h-4zm0 5h4v5l-4-.75zm5 0h4v6l-4-.8z" fill="white"/>');
function docFolder(id,a,b,c,symbol){enamel(id,a,b,c,'<path d="M2 10q0-4 4-4h12l5 4h18q4 0 4 4v23q0 4-4 4H6q-4 0-4-4z" fill="DEEP"/><rect x="5" y="12" width="38" height="21" rx="2" fill="#ffffff"/><path d="M2 17h17l4-3h21q3 0 3 3l-2 20q-.5 4-5 4H7q-4 0-4-4z" fill="COLOR"/>'+symbol)}
docFolder('download','#ffec90','#ffb62e','#ef7e0e','<path d="M24 20v11m-5-4 5 5 5-5m-10 8h10" stroke="#b56604" stroke-opacity=".74" stroke-linecap="round" stroke-linejoin="round" stroke-width="2.6"/>');
docFolder('folder','#ffe58c','#ffb427','#ed7b16','');
enamel('file','#66c6ff','#2185ed','#1a41b4','<path d="M11 3h20l10 10v29a3 3 0 0 1-3 3H11q-3 0-3-3V6q0-3 3-3" fill="#f9fcff"/><path d="M31 3v10h10" fill="#b7d3ff"/><path d="M15 18h19m-19 5h19m-19 5h19m-19 5h12" stroke="COLOR" stroke-width="2.2"/><rect x="4" y="19" width="22" height="22" rx="4" fill="DEEP"/><path d="M10 25l2.5 10 3-8 2.5 8 2.7-10" stroke="white" stroke-linejoin="round" stroke-width="2.3"/>');
enamel('image','#85dcff','#2184e6','#5841cd','<rect x="3" y="5" width="42" height="38" rx="8" fill="COLOR"/><circle cx="15" cy="16" r="5" fill="#fef6b1"/><path d="M3 34l11-12 11 10 8-13q2-3 4 0l8 9v7q0 8-8 8H11q-8 0-8-8" fill="DEEP"/><path d="M5 39l12-9q2-2 5 0l16 13H11q-4 0-6-4" fill="#99e4fe"/>');
enamel('calc','#425d80','#17365b','#0a152e','<rect x="7" y="2" width="34" height="44" rx="7" fill="COLOR"/><rect x="10" y="5" width="28" height="11" rx="4" fill="#d9eef9"/><g fill="#e6ecfa">'+Array.from({length:9},(_,i)=>`<rect x="${11+i%3*9}" y="${19+Math.floor(i/3)*8.2}" width="7.5" height="6.5" rx="2" fill="${i===8?'#6ee8ff':'#dae5fc'}"/>`).join('')+'</g>');
enamel('note','#77daff','#2581ed','#114bc3','<rect x="5" y="5" width="38" height="40" rx="6" fill="DEEP"/><rect x="7" y="6" width="34" height="35" rx="4" fill="#f7fdff"/><rect x="5" y="4" width="38" height="10" rx="4" fill="COLOR"/><path d="M13 20h22M13 25h22M13 30h22M13 35h12" stroke="#7eabd3" stroke-width="1.8"/><path d="M13 3v6m7-6v6m8-6v6m7-6v6" stroke="#344d69" stroke-width="3" stroke-linecap="round"/>');
enamel('snip','#fcada5','#ec494d','#aa153c','<path d="M11 31L39 4q2 6-3 10L14 34M34 32L7 4q-2 6 3 10l21 21" fill="#436287" stroke="#648db1" stroke-width="2"/><circle cx="23" cy="21" r="3.2" fill="white"/><g stroke="COLOR" stroke-width="5"><circle cx="12" cy="36" r="7"/><circle cx="34" cy="36" r="7"/></g>');
enamel('settings','#c0d5ed','#647692','#304158','<g fill="DEEP">'+Array.from({length:8},(_,i)=>`<rect transform="rotate(${i*45} 24 24)" x="19.5" y="2" width="9" height="13" rx="2.5"/>`).join('')+'</g><circle cx="24" cy="24" r="17.5" fill="COLOR"/><circle cx="24" cy="24" r="11" fill="#384a63"/><circle cx="24" cy="24" r="7" fill="#bff3ff" stroke="#76cdff" stroke-width="2"/>');
function fitStudio(){
 const unit=Math.min(1.45,Math.max(.63,Math.min(innerWidth/1470,innerHeight/935)));
 document.documentElement.style.setProperty('--unit',unit);
 const tinyZoom=innerHeight<915?Math.max(.48,Math.min(1,(innerHeight-34)/895)):1;
 document.documentElement.style.setProperty('--tiny-zoom',tinyZoom.toFixed(3));
 document.body.classList.toggle('slim',innerWidth<1010||innerHeight<620);
 document.body.classList.toggle('tiny',innerWidth<800||innerHeight<515);
}
function prepareStudio(){
 Object.assign(glyphs,{
   wifi:'<path d="M2 8q10-8 20 0M5 12q7-6 14 0M8 16q4-3 8 0M12 20h.1"/>',
   bluetooth:'<path d="M6 17 17 7l-5-5v20l5-5L6 7"/>',
   sound:'<path d="M3 9h4l5-5v16l-5-5H3zM16 9q3 3 0 6M19 6q6 6 0 12"/>',
   silent:'<path d="M3 9h4l5-5v16l-5-5H3zM16 9l6 6m0-6-6 6"/>',
   power:'<rect x="2" y="7" width="18" height="10" rx="2"/><path d="M22 11v2M5 10v4m3-4v4m3-4v4m3-4v4"/>',
   diagonal:'<path d="M6 18 18 6H8m10 0v10"/>',
   sun:'<circle cx="12" cy="12" r="4"/><path d="M12 2v2m0 16v2M2 12h2m16 0h2M5 5l1 1m12 12 1 1M5 19l1-1M18 6l1-1"/>',
   chevronUp:'<path d="m6 15 6-6 6 6"/>',
   leaf:'<path d="M12 20C-5 11 6 1 12 8c6-7 17 3 0 12Z"/>'
 });
 document.body.classList.toggle('windowed',!ctx.full);
 if(!document.getElementById('hint'))installStudio();
 seedShortcuts();
}
function seedShortcuts(){
 const picks=ctx.desktop.filter(i=>i.kind==='app'&&!/卸载|清理|安装|uninstall|setup/i.test(i.name)&&!/\.exe$/i.test(i.path));
 const choose=(...patterns)=>patterns.map(re=>picks.find(it=>re.test(it.name))).filter(Boolean);
 const [pc,dl,docs,pics,desk,music,trash,settings,calc,notepad,,task]=toolItems();
 const tray=unique([...choose(/^微信$|^WeChat$/i,/^steam$/i,/^网易云音乐|^汽水音乐|^QQ音乐|^Spotify/i,/^QQ$/i,/edge|chrome/i),...picks,pc,dl,docs,pics].filter(Boolean));
 const rail=unique([pc,dl,...choose(/edge|chrome/i,/微信|WeChat/i,/QQ/i,/steam/i,/visual studio/i,/wps/i),...picks,settings].filter(Boolean));
 const tower=unique([...choose(/wps|office/i,/visual studio/i,/edge|chrome/i),task,notepad,settings,calc].filter(Boolean));
 if(!state.shelf){
  const used=new Set(home().groups.flatMap(g=>g.items||[]).map(it=>it.path.toLowerCase()));
  const allocate=(pool,n)=>{
   const uniquePool=unique(pool.filter(Boolean));
   const slots=[...uniquePool.filter(it=>!used.has(it.path.toLowerCase())),...uniquePool.filter(it=>used.has(it.path.toLowerCase()))].slice(0,n);
   slots.forEach(it=>used.add(it.path.toLowerCase()));return slots;
  };
  const stars=allocate(tray,4);
  const side=allocate(tower,3);
  const strip=allocate([pc,...rail],5);
  const keyItems=[desk,dl,docs,pics,music].filter(Boolean).map((it,i)=>({...it,key:'QWERT'[i]}));
  state.shelf={keys:keyItems,rail:strip,stars,side};
 }
 if(Array.isArray(state.shelf.keys)){
  state.shelf.keys.forEach((it,i)=>{if(it&&it.key===undefined)it.key='QWERT'[i]||''});
 }
 state.stickers=state.stickers||[0,1];
 state.todos=state.todos||{};
}
function installStudio(){
 const tooltip=document.createElement('div');tooltip.id='hint';document.body.append(tooltip);
 let tipTimer;
 const hideTip=()=>{clearTimeout(tipTimer);tooltip.classList.remove('shown')};
 document.addEventListener('pointerover',e=>{
   const b=e.target.closest('#desktop button[title],#desktop button[data-tip]');
   if(!b||b.contains(e.relatedTarget)||layoutDraft)return;
   if(b.title){b.dataset.tip=b.title.split('\n')[0];b.setAttribute('aria-label',b.dataset.tip);b.removeAttribute('title')}
   hideTip();tipTimer=setTimeout(()=>{
     if(!b.matches(':hover')||!b.isConnected||menus.firstChild||over.firstChild||!b.dataset.tip)return;
     tooltip.textContent=b.dataset.tip;const r=b.getBoundingClientRect(),w=tooltip.offsetWidth;
     let x=(r.left+r.right-w)/2,y=r.top-35;
     if(b.closest('#top')){x=r.right+12;y=r.top+(r.height-28)/2}
     if(y<4)y=r.bottom+8;
     tooltip.style.left=Math.max(8,Math.min(x,innerWidth-w-7))+'px';tooltip.style.top=y+'px';
     tooltip.classList.add('shown');
   },290);
 });
 for(const n of ['pointerout','pointerdown','wheel','keydown'])document.addEventListener(n,hideTip,true);
 makeGlow();
 setInterval(pollDevices,12000);
 setInterval(pollWindows,1600);
 setInterval(pollSmtc,2400);
 window.addEventListener('focus',()=>{pollDevices();pollWindows();pollSmtc()});
 document.addEventListener('visibilitychange',()=>document.body.classList.toggle('paused',document.hidden||!!window.__sleeping));
}
function shelfMount(root,name){
 if(!root)return;
 const list=state.shelf[name];root.replaceChildren();
 list.forEach((item,i)=>{
  const b=document.createElement('button');b.className='shelfItem';
  b.title=item.name;
  const kLabel=(item.key!==undefined?item.key:'QWERT'[i]||'').toUpperCase();
  b.innerHTML=name==='keys'?`<kbd>${esc(kLabel||'·')}</kbd><span>${esc(item.name)}</span>`:icon(item);
  root.appendChild(b);
  bindLaunch(b,()=>openItem(item));
  const set=it=>{list[i]={...it,key:name==='keys'?kLabel:undefined};commit()};
  b.oncontextmenu=e=>{
   e.preventDefault();e.stopPropagation();
   const isStars=name==='stars';
   menu(e.clientX,e.clientY,[
    ['打开 '+item.name,()=>openItem(item),'diagonal'],'-',
    name==='keys'&&['更改触发快捷键',()=>ask('输入单个字母或数字（留空取消热键）',kLabel,v=>{list[i].key=v.trim().slice(0,1).toUpperCase();commit()}),'tune'],
    ['更换应用（全盘搜索）',()=>search(null,set),'home'],
    ['浏览本地程序 / 文件',async()=>{const [it]=await pick('files');if(it)set(it)},'file'],
    ['选择文件夹',async()=>{const [it]=await pick('folder');if(it)set(it)},'folder'],
    name!=='keys'&&['更换图标',async()=>{const [it]=await pick('image');if(it)set({...item,icon:it.path})},'image'],
    isStars&&'-',
    isStars&&[(state.prefs.starShape!=='square'?'✓ ':'')+'外形：圆形玻璃气泡',()=>{state.prefs.starShape='circle';commit()},'tune'],
    isStars&&[(state.prefs.starShape==='square'?'✓ ':'')+'外形：圆角玻璃方块',()=>{state.prefs.starShape='square';commit()},'tune'],
    isStars&&['新增一个星标气泡',()=>search(null,it=>{list.push({...it});commit()}),'plus'],
    isStars&&list.length>1&&['移除此气泡',()=>{list.splice(i,1);commit()},'close'],
    name==='keys'&&'-',
    name==='keys'&&['移除此快捷项',()=>{list.splice(i,1);commit()},'close']
   ]);
  };
  b.ondrop=async e=>{
    if(layoutDraft)return;
    e.stopPropagation();e.preventDefault();clearDrag();
    const f=[...e.dataTransfer.files];
    if(dragInfo?.item)set(dragInfo.item);
    else if(f.length){const [it]=await call('drop','',f);if(it)set(it)}
    dragInfo=null;
  };
 });
}
function editQuickLaunch(){
 const list=state.shelf.keys;
 const body=dialog('管理快速启动（支持自定义按键与任意应用/文件）',`
  <div class="ql-list">${list.map((it,i)=>{
   const k=(it.key!==undefined?it.key:'QWERT'[i]||'').toUpperCase();
   return `<div class="row ql-row" data-qi="${i}">
    <input class="field ql-key" maxlength="1" value="${esc(k)}" title="单键热键 (A-Z / 0-9)" placeholder="无">
    <div class="stretch"><b>${esc(it.name)}</b><small>${esc(it.path)}</small></div>
    <button class="action ql-pick" type="button">更换</button>
    <button class="mini ql-del" type="button" title="移除">${svg('close')}</button>
   </div>`;
  }).join('')||'<p class="helptext">暂无快捷启动项，点下方添加。</p>'}</div>
  <div class="buttons" style="justify-content:space-between">
   <div class="row">
    <button class="action" id="qlAddApp" type="button">${svg('plus')}添加应用</button>
    <button class="action" id="qlAddFile" type="button">${svg('file')}本地程序/文件</button>
    <button class="action" id="qlAddDir" type="button">${svg('folder')}文件夹</button>
   </div>
   <button class="primary cancel" type="button">完成</button>
  </div>`);
 $$('.ql-row',body).forEach((row,i)=>{
  $('.ql-key',row).oninput=e=>{
   const ch=e.target.value.replace(/[^a-zA-Z0-9]/g,'').slice(0,1).toUpperCase();
   e.target.value=ch;list[i].key=ch;save();if($('.hotkeys'))shelfMount($('.hotkeys'),'keys');
  };
  $('.ql-pick',row).onclick=()=>search(null,it=>{list[i]={...it,key:list[i].key||''};commit();editQuickLaunch()});
  $('.ql-del',row).onclick=()=>{list.splice(i,1);commit();editQuickLaunch()};
 });
 const nextKey=()=>'QWERTYUIOPASDFGHJKLZXCVBNM'.split('').find(ch=>!list.some(it=>(it.key||'').toUpperCase()===ch))||'';
 $('#qlAddApp',body).onclick=()=>search(null,it=>{list.push({...it,key:nextKey()});commit();editQuickLaunch()});
 $('#qlAddFile',body).onclick=async()=>{const [it]=await pick('files');if(it){list.push({...it,key:nextKey()});commit();editQuickLaunch()}};
 $('#qlAddDir',body).onclick=async()=>{const [it]=await pick('folder');if(it){list.push({...it,key:nextKey()});commit();editQuickLaunch()}};
}
function runShelfKey(e){
 if(e.ctrlKey||e.metaKey||e.shiftKey||e.altKey||e.repeat||page().type!=='home'||!state.prefs.shortcuts||!$('.hotkeys')?.offsetWidth)return false;
 const ch=(e.key||'').toUpperCase();
 if(!/^[A-Z0-9]$/.test(ch))return false;
 const idx=state.shelf.keys.findIndex((it,i)=>((it.key!==undefined?it.key:'QWERT'[i]||'').toUpperCase())===ch);
 if(idx<0||!state.shelf.keys[idx])return false;
 const b=$$('.hotkeys button')[idx];if(!b)return false;
 b.animate([{scale:'1'},{scale:'.93'},{scale:'1'}],{duration:230});openItem(state.shelf.keys[idx]);return true;
}
const railTargetMap=new Map(), winIconCache=new Map();
let railRunningOrder=[], railLastSig='';

function exeBase(p){
 if(!p||p.startsWith('@')||p.startsWith('steam:'))return '';
 const seg=String(p).replace(/\\/g,'/').split('/').pop()||'';
 const low=seg.toLowerCase();
 if(!low.endsWith('.exe'))return '';
 const stem=low.slice(0,-4);
 if(['explorer','launcher','update','setup','uninstall','helper','svchost','rundll32','cmd','powershell'].includes(stem))return '';
 return stem;
}
function friendlyProcName(proc,title){
 const low=String(proc||'').toLowerCase();
 const map={
  msedge:'Edge 浏览器',chrome:'Chrome 浏览器',firefox:'Firefox',explorer:'文件资源管理器',
  code:'Visual Studio Code',wechat:'微信',weixin:'微信',qq:'QQ',cloudmusic:'网易云音乐',
  qqmusic:'QQ 音乐',sodamusic:'汽水音乐',spotify:'Spotify',steam:'Steam',steamwebhelper:'Steam',
  wps:'WPS Office',et:'WPS 表格',wpp:'WPS 演示',winword:'Word',excel:'Excel',powerpnt:'PowerPoint',
  taskmgr:'任务管理器',notepad:'记事本',windowsterminal:'终端',blender:'Blender',
  'clash-verge':'Clash Verge',antigravity:'Antigravity',systemsettings:'系统设置',calculatorapp:'计算器'
 };
 return map[low]||proc||(title||'应用').slice(0,22);
}
async function ensureRailTargets(){
 const list=state?.shelf?.rail||[];
 const missing=list.map(i=>i.path).filter(p=>p&&!p.startsWith('@')&&!p.startsWith('steam:')&&!railTargetMap.has(p.toLowerCase()));
 if(!missing.length)return;
 try{
  const resolved=await call('resolveTargets',JSON.stringify(missing));
  let changed=false;
  for(const [k,v] of Object.entries(resolved||{})){
   railTargetMap.set(k.toLowerCase(),String(v||'').toLowerCase());
   changed=true;
  }
  if(changed){railLastSig='';paintRailTasks(true)}
 }catch{}
}
function openTaskPopover(anchor,appName,wins,pinItem){
 const r=anchor.getBoundingClientRect();
 menus.innerHTML='<div class="menu task-pop"></div>';
 const box=menus.firstChild;
 box.onpointerdown=e=>e.stopPropagation();
 const launchItem=pinItem||(wins[0]?.path?{name:appName,path:wins[0].path,kind:'app'}:null);
 box.innerHTML=`<div class="cp-head"><b>${esc(appName)}</b><span class="stretch"></span><span class="cp-val">${wins.length} 个窗口</span></div>
  <div class="cp-list">${wins.map((w,i)=>`<div class="task-row ${w.active?'is-active':''} ${w.minimized?'is-min':''}">
   <button type="button" class="cp-item stretch" data-ti="${i}">
    <span class="cp-dot"></span><span class="stretch"><b>${esc(w.title)}</b><small>${w.active?'当前活动窗口':w.minimized?'已最小化 · 点击还原':'点击切换'}</small></span>
   </button>
   <button type="button" class="mini task-close" data-tc="${i}" title="关闭此窗口">${svg('close')}</button>
  </div>`).join('')}</div>
  ${launchItem?`<button type="button" class="cp-foot" id="tpNew">打开新窗口 ${svg('plus')}</button>`:''}`;
 const place=()=>{
  const w=box.offsetWidth||280,h=box.offsetHeight||180;
  const x=Math.min(innerWidth-w-10,r.right+10);
  const y=Math.max(10,Math.min(r.top-10,innerHeight-h-12));
  box.style.left=x+'px';box.style.top=y+'px';
 };
 place();
 $$('[data-ti]',box).forEach(b=>b.onclick=async()=>{
  const w=wins[Number(b.dataset.ti)];
  menus.replaceChildren();
  await call('focusWindow',w.hwnd);
  setTimeout(()=>{winSig='';pollWindows()},180);
 });
 $$('[data-tc]',box).forEach(b=>b.onclick=async e=>{
  e.stopPropagation();
  const w=wins[Number(b.dataset.tc)];
  await call('closeWindow',w.hwnd);
  menus.replaceChildren();
  setTimeout(()=>{winSig='';pollWindows()},260);
 });
 $('#tpNew',box)?.addEventListener('click',()=>{menus.replaceChildren();openItem(launchItem)});
}
function paintRailTasks(force=false){
 const root=$('#pins');if(!root||!state?.shelf)return;
 const pins=state.shelf.rail;
 const groups=new Map();
 for(const w of winCache){
  const key=w.appKey||w.path?.toLowerCase()||w.proc?.toLowerCase()||('hwnd:'+w.hwnd);
  if(!groups.has(key))groups.set(key,{key,proc:w.proc||'',procLower:(w.proc||'').toLowerCase(),path:w.path||'',pathLower:(w.path||'').toLowerCase(),cls:w.cls||'',wins:[]});
  groups.get(key).wins.push(w);
 }
 // Keep stable taskbar ordering for live unpinned running apps (no jumping on Alt+Tab!)
 railRunningOrder=railRunningOrder.filter(k=>groups.has(k));
 for(const key of groups.keys())if(!railRunningOrder.includes(key))railRunningOrder.push(key);

 const claimed=new Set();
 const pinnedRows=pins.map((pin,idx)=>{
  const pLow=(pin.path||'').toLowerCase();
  let matched=null;
  if(pLow==='@pc'&&groups.has('explorer')&&!claimed.has('explorer')){
   matched=groups.get('explorer');
  }else{
   const target=railTargetMap.get(pLow)||pLow;
   const tBase=exeBase(target);
   for(const g of groups.values()){
    if(claimed.has(g.key))continue;
    if((target&&g.pathLower&&g.pathLower===target)||(tBase&&g.procLower===tBase)){matched=g;break}
   }
  }
  if(matched)claimed.add(matched.key);
  return {pin,idx,wins:matched?matched.wins:[]};
 });
 const runningRows=railRunningOrder.filter(k=>!claimed.has(k)).map(k=>groups.get(k)).filter(Boolean);

 const sig=JSON.stringify([
  pinnedRows.map(r=>[r.pin.path,r.pin.icon||'',r.wins.map(w=>w.hwnd+(w.active?'A':'')+(w.minimized?'M':''))]),
  runningRows.map(g=>[g.key,g.wins.map(w=>w.hwnd+(w.active?'A':'')+(w.minimized?'M':''))])
 ]);
 if(!force&&sig===railLastSig)return;
 railLastSig=sig;
 root.replaceChildren();

 const makeBtn=(item,wins,pinIdx)=>{
  const isPinned=pinIdx>=0;
  const running=wins.length>0;
  const active=wins.some(w=>w.active);
  const allMin=running&&wins.every(w=>w.minimized);
  const b=document.createElement('button');
  b.className='shelfItem rail-item'+(running?' is-running':'')+(active?' is-active':'')+(allMin?' is-min':'')+(isPinned?' is-pinned':' is-live');
  const titleHint=running?(wins.length>1?`${item.name}（${wins.length} 个窗口）`:`${item.name} · ${wins[0].title}`):item.name;
  b.title=titleHint;
  b.innerHTML=icon(item)+(wins.length>1?`<em class="rail-cnt">${wins.length}</em>`:'');
  root.appendChild(b);

  // Fallback window icon extraction when an elevated/UWP process path is unavailable
  if(!item.path&&running&&wins[0]?.hwnd){
   const key=wins[0].hwnd;
   const applyIcon=data=>{
    if(!data||!b.isConnected)return;
    const art=$('.art',b);if(!art)return;
    let pic=$('.iconPic',art);
    if(!pic){pic=document.createElement('img');pic.className='iconPic';art.prepend(pic)}
    pic.src=data;
   };
   if(winIconCache.has(key))applyIcon(winIconCache.get(key));
   else call('winIcon',key).then(d=>{if(d){winIconCache.set(key,d);applyIcon(d)}}).catch(()=>{});
  }

  // Native taskbar left-click: launch if idle, toggle/focus if 1 window, open window picker if >1 windows
  b.onclick=async e=>{
   if(!running){openItem(item);return}
   if(wins.length===1){
    await call('toggleWindow',wins[0].hwnd);
    setTimeout(()=>{winSig='';pollWindows()},180);
   }else{
    e.stopPropagation();
    openTaskPopover(b,item.name,wins,isPinned?item:null);
   }
  };
  b.onauxclick=e=>{
   if(e.button===1&&item.path){e.preventDefault();openItem(item)}
  };
  const setPin=it=>{pins[pinIdx]={...it};railTargetMap.delete((it.path||'').toLowerCase());railLastSig='';commit()};
  b.oncontextmenu=e=>{
   e.preventDefault();e.stopPropagation();
   const entries=[];
   if(running){
    if(wins.length===1){
     entries.push([wins[0].minimized?'还原并切换窗口':'切换到此窗口',async()=>{await call('focusWindow',wins[0].hwnd);setTimeout(()=>{winSig='';pollWindows()},180)},'right']);
     if(!wins[0].minimized)entries.push(['最小化窗口',async()=>{await call('minimizeWindow',wins[0].hwnd);setTimeout(()=>{winSig='';pollWindows()},180)},'minus']);
    }else{
     wins.slice(0,5).forEach(w=>entries.push([(w.active?'● ':'')+w.title.slice(0,22),async()=>{await call('focusWindow',w.hwnd);setTimeout(()=>{winSig='';pollWindows()},180)},'window']));
    }
    entries.push('-');
   }
   if(item.path)entries.push([running?'打开新窗口':'打开 '+item.name,()=>openItem(item),'diagonal']);
   if(isPinned){
    entries.push(['更换应用（全盘搜索）',()=>search(null,setPin),'home']);
    entries.push(['浏览本地程序 / 文件',async()=>{const [it]=await pick('files');if(it)setPin(it)},'file']);
    entries.push(['更换图标',async()=>{const [it]=await pick('image');if(it)setPin({...item,icon:it.path})},'image']);
    entries.push(['从左侧栏取消固定',()=>{pins.splice(pinIdx,1);railLastSig='';commit()},'close']);
   }else if(item.path){
    entries.push(['固定到左侧栏',()=>{pins.push({name:item.name,path:item.path,kind:'app'});railLastSig='';commit();toast('已固定「'+item.name+'」到左侧任务栏')},'plus']);
   }
   if(running){
    entries.push('-');
    entries.push([wins.length>1?`关闭全部 ${wins.length} 个窗口`:'关闭窗口',async()=>{
     for(const w of wins)await call('closeWindow',w.hwnd);
     setTimeout(()=>{winSig='';pollWindows()},280);
    },'close']);
   }
   menu(e.clientX,e.clientY,entries);
  };
  if(isPinned){
   b.ondrop=async e=>{
    if(layoutDraft)return;
    e.stopPropagation();e.preventDefault();clearDrag();
    const f=[...e.dataTransfer.files];
    if(dragInfo?.item)setPin(dragInfo.item);
    else if(f.length){const [it]=await call('drop','',f);if(it)setPin(it)}
    dragInfo=null;
   };
  }
 };

 pinnedRows.forEach(r=>makeBtn(r.pin,r.wins,r.idx));
 if(runningRows.length){
  const sep=document.createElement('i');sep.className='rail-sep';sep.title='正在运行的应用';
  root.appendChild(sep);
  runningRows.forEach(g=>{
   const name=friendlyProcName(g.proc,g.wins[0]?.title);
   const item={name,path:g.path||'',kind:g.key==='explorer'?'folder':'app'};
   makeBtn(item,g.wins,-1);
  });
 }
 loadIcons();
 window.prismEngine?.refresh();
}
function syncRailConfig(){
 if(!ctx||!state?.shelf)return;
 const p=state.prefs;
 call('railConfig',JSON.stringify({
  floatingRail:p.floatingRail!==false,
  hideSystemTaskbar:!!p.hideSystemTaskbar,
  railAutoHide:!!p.railAutoHide,
  dark:p.theme==='dark',
  pins:(state.shelf.rail||[]).map(it=>({name:it.name||'',path:it.path||'',icon:it.icon||'',kind:it.kind||''}))
 })).then(res=>{
  if(res&&typeof res.active==='boolean')document.body.classList.toggle('has-native-rail',res.active);
 }).catch(()=>{});
}
function paintRail(){
 if(!state.shelf)seedShortcuts();
 const root=$('#pins');
 if(root&&!root.dataset.dropBound){
  root.dataset.dropBound='1';
  root.ondragover=e=>{if(!layoutDraft){e.preventDefault();e.dataTransfer.dropEffect='copy'}};
  root.ondrop=async e=>{
   if(layoutDraft||e.target.closest('.is-pinned'))return;
   e.stopPropagation();e.preventDefault();clearDrag();
   const add=it=>{if(!it?.path)return;if(!state.shelf.rail.some(x=>x.path.toLowerCase()===it.path.toLowerCase())){state.shelf.rail.push({...it});railLastSig='';commit();toast('已固定到左侧任务栏')}};
   const f=[...e.dataTransfer.files];
   if(dragInfo?.item)add(dragInfo.item);
   else if(f.length){const [it]=await call('drop','',f);add(it)}
   dragInfo=null;
  };
 }
 paintRailTasks(true);
 ensureRailTargets();
 syncRailConfig();
 $('#railStatus').innerHTML=`<button class="trayBtn" title="后台托盘（查看并关闭最小化到右下角的应用）">${svg('chevronUp')}</button><button class="signal" title="网络设置">${svg('wifi')}</button><button class="battery" title="电源设置">${svg('power')}<small></small></button>`;
 $('.trayBtn').onclick=e=>{e.stopPropagation();openControlPopover(e.currentTarget,'tray')};
 $('.signal').onclick=e=>{e.stopPropagation();openControlPopover(e.currentTarget,'wifi')};$('.battery').onclick=()=>call('device','battery');
 if(lastPower)paintMeters(lastPower);
}
function leftStudio(p){
 return `${p.calendar?'<section class="panel glass daybook" data-id="daybook"></section>':''}
  <div class="pair">
  ${p.shortcuts?`<section class="panel glass shortcuts" data-id="quick"><h3><span>快速启动</span><span class="stretch"></span><button class="mini ql-edit" type="button" title="编辑快速启动项与热键">${svg('tune')}</button></h3><div class="hotkeys"></div></section>`:''}
  ${p.clock?'<section class="panel glass clock timepiece" title="点击查看日历"></section>':''}
  </div>
  ${p.windows!==false?'<section class="panel glass winlist" data-id="winlist"></section>':''}
  ${p.stickers?'<div class="companions"><section class="panel sticker" data-id="cat"><button title="更换贴纸"></button></section><section class="panel sticker" data-id="bird"><button title="更换贴纸"></button></section></div>':''}
  ${p.shortcuts?'<section class="panel stars" data-id="stars"></section>':''}`;
}
function backdropHtml(p){
 if(p.backdropType===false)return '';
 const style=p.backdropStyle||'hollow';
 const pos=p.backdropPos||'right';
 return `<aside class="backdrop-type" data-style="${esc(style)}" data-pos="${esc(pos)}" aria-hidden="true"></aside>`;
}
function paintBackdropType(){
 const el=$('.backdrop-type');if(!el)return;
 const p=state.prefs;
 el.dataset.style=p.backdropStyle||'hollow';
 el.dataset.pos=p.backdropPos||'right';
 const now=new Date();
 const months=['JAN','FEB','MAR','APR','MAY','JUN','JUL','AUG','SEP','OCT','NOV','DEC'];
 const weeks=['SUNDAY','MONDAY','TUESDAY','WEDNESDAY','THURSDAY','FRIDAY','SATURDAY'];
 const dateLine=`${String(now.getDate()).padStart(2,'0')} ${months[now.getMonth()]} ${now.getFullYear()}`;
 const custom=(p.backdropText||'').trim();
 const hero=custom||weeks[now.getDay()];
 const sub=(p.backdropSub||'').trim()||'CHENGYU PRISM · 4.0';
 const sig=dateLine+'|'+hero+'|'+sub;
 if(el.dataset.sig===sig)return;
 el.dataset.sig=sig;
 el.innerHTML=`<div class="bt-date">${esc(dateLine)}</div><div class="bt-hero">${esc(hero)}</div><div class="bt-sub">${esc(sub)}</div>`;
}
function systemPanel(p){
 return `<div class="devices">
 <div class="sysStack">
 ${p.controls?`<section class="panel glass connection" data-id="connection">
  <button data-pop="wifi"><i>${svg('wifi')}</i><span><b id="wifiName">网络</b><small id="linkSpeed"></small></span>${svg('right')}</button>
  <button data-pop="bluetooth"><i>${svg('bluetooth')}</i><span><b>蓝牙</b><small id="btSub"></small></span>${svg('right')}</button>
  <div class="volume"><button class="mute" title="静音或取消静音" data-admin="mute">${svg('sound')}</button><input type="range" min="0" max="100" value="0" aria-label="音量" id="volume"><button data-pop="sound" id="level" title="音量快速面板">–</button></div>
 </section>`:''}
 </div>
 ${p.controls?`<div class="sysSide"><section class="panel glass toggles" data-id="toggles">
 <button data-pop="display" title="调节屏幕亮度">${svg('sun')}</button><button data-pop="sound" title="音量快速面板">${svg('sound')}</button>
 <button id="openTrash" title="回收站">${svg('recycle')}</button></section></div>`:''}
 </div>`;
}


let lastPower,activeDate,deviceInfo,volumeTimer,winCache=[],winSig='',binInfo={count:0,bytes:0};
const samples=[[],[],[]];
function mountStudio(){
 const p=state.prefs;
 if(p.stats)$('.sysStack').append($('.stats'));
 if(p.calendar)paintWeek();
 if(p.clock){$('.timepiece').onclick=()=>openDay(new Date())}
 if(p.shortcuts){shelfMount($('.hotkeys'),'keys');const st=$('.stars');if(st)st.dataset.shape=p.starShape||'circle';shelfMount(st,'stars');$('.ql-edit')?.addEventListener('click',e=>{e.stopPropagation();editQuickLaunch()})}
 if(p.windows!==false){paintWindows(true);pollWindows()}
 paintBackdropType();
 if(p.controls){
  const col=$('.sysSide');
  const sideArr=state.shelf.side||[];
  for(let i=0;i<sideArr.length;i++){
   let it=sideArr[i];if(!it)continue;
   const slot=document.createElement('section');
   slot.className='panel glass oneApp';slot.dataset.id='single'+i;slot.dataset.shape=p.sideShape||'square';col.append(slot);
   const b=document.createElement('button');b.className='shelfItem';b.innerHTML=icon(it);b.title=it.name;slot.append(b);bindLaunch(b,()=>openItem(it));
   b.oncontextmenu=e=>{
    e.stopPropagation();e.preventDefault();
    menu(e.clientX,e.clientY,[
     ['打开 '+it.name,()=>openItem(it),'diagonal'],'-',
     ['更换应用（全盘搜索）',()=>search(null,ni=>{state.shelf.side[i]=ni;commit()}),'home'],
     ['浏览本地程序 / 文件',async()=>{const [ni]=await pick('files');if(ni){state.shelf.side[i]=ni;commit()}},'file'],
     ['更换图标',async()=>{const [f]=await pick('image');if(f){it.icon=f.path;commit()}},'image'],
     ['切换圆形 / 方形外观',()=>{p.sideShape=p.sideShape==='circle'?'square':'circle';commit()},'tune'],
     '-',
     ['移除此图标',()=>{state.shelf.side.splice(i,1);commit()},'close']
    ]);
   };
  }
  const trashBtn=$('#openTrash');
  trashBtn.onclick=()=>call('open','@bin');
  trashBtn.oncontextmenu=e=>{
   e.preventDefault();e.stopPropagation();
   menu(e.clientX,e.clientY,[
    ['打开回收站',()=>call('open','@bin'),'recycle'],
    binInfo.count>0&&['清空回收站（'+binInfo.count+' 项）',()=>confirmAction('清空回收站',`确定要永久清空回收站中的 ${binInfo.count} 个项目吗？此操作不可撤销。`,async()=>{binInfo=await call('emptyBin');paintBin();toast('回收站已清空')},'清空'),'close']
   ]);
  };
  paintBin();
  $$('[data-admin]').forEach(b=>b.onclick=async()=>{await call('device',b.dataset.admin);setTimeout(pollDevices,280)});
  $$('[data-pop]').forEach(b=>b.onclick=e=>{e.stopPropagation();openControlPopover(b,b.dataset.pop)});
  $('#volume').oninput=e=>{
   const n=e.target.value;
   $('#level').textContent=n; e.target.style.setProperty('--volume',n+'%');
   clearTimeout(volumeTimer);
   volumeTimer=setTimeout(async()=>{await call('device','level:'+n);pollDevices()},75);
  };
 }
 if(p.stickers){
  state.stickerCustom=state.stickerCustom||{};
  $$('.sticker').forEach((card,i)=>{
   const b=$('button',card);
   const custom=state.stickerCustom[i]||{};
   card.dataset.shape=custom.shape||'glass';
   const paintSticker=()=>{
    const c=state.stickerCustom[i]||{};
    card.dataset.shape=c.shape||'glass';
    if(c.img){
     b.dataset.custom='1';
     b.innerHTML=`<img class="sticker-img" src="${esc(media(c.img))}" alt="">`;
    }else{
     delete b.dataset.custom;
     b.innerHTML='';
     b.dataset.sprite=state.stickers[i];
    }
   };
   const choose=index=>{
    if(state.stickerCustom[i])delete state.stickerCustom[i].img;
    state.stickers[i]=index;save();paintSticker();
    b.animate([{scale:'.81',rotate:'-6deg'},{scale:'1.12',rotate:'4deg'},{scale:'1',rotate:'0deg'}],{duration:380,easing:'ease-out'});
   };
   const setCustom=patch=>{state.stickerCustom[i]={...(state.stickerCustom[i]||{}),...patch};save();paintSticker()};
   paintSticker();
   b.onclick=()=>{
    if(state.stickerCustom[i]?.img){
     b.animate([{scale:'.92'},{scale:'1.08'},{scale:'1'}],{duration:300,easing:'ease-out'});
     return;
    }
    let next=(state.stickers[i]+1)%4;
    if(next===state.stickers[1-i])next=(next+1)%4;
    choose(next);
   };
   b.ondragover=e=>{if(e.dataTransfer.types.includes('Files')){e.preventDefault();e.stopPropagation()}};
   b.ondrop=async e=>{
    e.preventDefault();e.stopPropagation();clearDrag();
    const [f]=await call('drop','',[...e.dataTransfer.files]);
    if(f&&f.kind==='image'){setCustom({img:f.path});toast('已更换自定义贴纸')}
   };
   b.oncontextmenu=e=>{
    e.preventDefault();e.stopPropagation();
    const sh=state.stickerCustom[i]?.shape||'glass';
    menu(e.clientX,e.clientY,[
     ['上传自定义图片 / GIF',async()=>{const [f]=await pick('image');if(f){setCustom({img:f.path});toast('已更换自定义贴纸')}},'image'],
     state.stickerCustom[i]?.img&&['还原内置贴纸',()=>choose(state.stickers[i]||0),'refresh'],
     '-',
     [(sh==='glass'?'✓ ':'')+'透明玻璃方卡',()=>setCustom({shape:'glass'})],
     [(sh==='circle'?'✓ ':'')+'圆形玻璃徽章',()=>setCustom({shape:'circle'})],
     [(sh==='frameless'?'✓ ':'')+'无框纯透明贴纸',()=>setCustom({shape:'frameless'})],
     '-',
     ...['三花猫','纸鹤少女','雪精灵','垂耳兔'].map((v,k)=>[v,()=>choose(k)]),
     '-',
     ['在桌面新建自由贴纸…',()=>createFreeSticker({x:e.clientX+60,y:e.clientY}),'plus'],
     ['隐藏左侧贴纸区',()=>{p.stickers=false;commit()},'close']
    ]);
   };
  });
 }
 renderFreeWidgets();
 if(deviceInfo)showDevices();
 pollDevices();
}

// =========================================================================
// FREE-FORM CUSTOM FLOATING WIDGETS (Custom Stickers & Standalone Icon Bubbles)
// =========================================================================
function normPos(at,w,h){
 const pad=Math.min(16,innerWidth*.02), top=12;
 const clamp01=n=>Math.min(1,Math.max(0,n));
 const sx=Math.max(1,innerWidth-2*pad-w), sy=Math.max(1,innerHeight-top-pad-h);
 const x=at&&typeof at.x==='number'?at.x:innerWidth*0.5;
 const y=at&&typeof at.y==='number'?at.y:innerHeight*0.44;
 return {x:clamp01((x-w/2-pad)/sx),y:clamp01((y-h/2-top)/sy)};
}
function createFreeSticker(at=null){
 let chosenShape='glass', chosenSprite=0, chosenImg='';
 const shapes=[['glass','透明玻璃卡'],['circle','圆形徽章'],['frameless','无框纯贴纸'],['polaroid','拍立得相框']];
 const body=dialog('新建自由贴纸（支持透明 PNG / GIF 动图）',`
  <div class="sectionTitle" style="margin-top:0">1. 选择贴纸图案</div>
  <div class="row" style="gap:8px;margin-bottom:10px">
   <button class="primary" id="fsUpload" type="button">${svg('image')}选择本地图片 / GIF</button>
   <span id="fsFileLabel" class="stretch" style="font-size:12px;color:var(--muted);overflow:hidden;text-overflow:ellipsis;white-space:nowrap">或选用下方内置贴纸</span>
  </div>
  <div class="fs-sprites">${['三花猫','纸鹤少女','雪精灵','垂耳兔'].map((nm,i)=>`<button type="button" data-sp="${i}" class="${i===0?'active':''}"><i data-sprite="${i}"></i><span>${nm}</span></button>`).join('')}</div>
  <div class="sectionTitle">2. 外框形态</div>
  <div class="shape-chips">${shapes.map(([id,lbl])=>`<button type="button" data-sh="${id}" class="${id===chosenShape?'active':''}">${lbl}</button>`).join('')}</div>
  <div class="buttons"><button class="action cancel">取消</button><button class="primary" id="fsCreate">放到桌面</button></div>`);
 $$('[data-sp]',body).forEach(b=>b.onclick=()=>{
  chosenImg='';chosenSprite=Number(b.dataset.sp);
  $('#fsFileLabel',body).textContent='已选内置贴纸：'+b.textContent;
  $$('[data-sp]',body).forEach(x=>x.classList.toggle('active',x===b));
 });
 $$('[data-sh]',body).forEach(b=>b.onclick=()=>{
  chosenShape=b.dataset.sh;
  $$('[data-sh]',body).forEach(x=>x.classList.toggle('active',x===b));
 });
 $('#fsUpload',body).onclick=async()=>{
  const [f]=await pick('image');if(!f)return;
  chosenImg=f.path;
  $('#fsFileLabel',body).textContent='已选图片：'+f.name;
  $$('[data-sp]',body).forEach(x=>x.classList.remove('active'));
 };
 $('#fsCreate',body).onclick=()=>{
  closeDialog();
  state.widgets=state.widgets||[];
  const pos=normPos(at,132,132);
  state.widgets.push({id:uid(),type:'sticker',shape:chosenShape,image:chosenImg,sprite:chosenSprite,size:132,rot:chosenShape==='polaroid'?-3:0,caption:'',x:pos.x,y:pos.y});
  save();if(page().type==='home')renderFreeWidgets();
  toast('已添加自由贴纸，直接按住拖动可调整位置');
 };
}
function createFreeBubble(at=null){
 let chosenShape='circle';
 const shapes=[['circle','圆形玻璃气泡'],['square','圆角玻璃方块'],['pill','横排胶囊（带名称）']];
 const body=dialog('新建悬浮单图标（可自由拖拽摆放）',`
  <div class="sectionTitle" style="margin-top:0">选择外观形态</div>
  <div class="shape-chips">${shapes.map(([id,lbl])=>`<button type="button" data-sh="${id}" class="${id===chosenShape?'active':''}">${lbl}</button>`).join('')}</div>
  <div class="sectionTitle">选择要放置的应用或文件</div>
  <div class="row" style="gap:8px;margin-top:8px">
   <button class="primary" id="fbApp" type="button">${svg('home')}从全盘应用选择</button>
   <button class="action" id="fbFile" type="button">${svg('file')}本地程序 / 文件</button>
   <button class="action" id="fbDir" type="button">${svg('folder')}文件夹</button>
  </div>
  <div class="buttons"><button class="action cancel">取消</button></div>`);
 $$('[data-sh]',body).forEach(b=>b.onclick=()=>{
  chosenShape=b.dataset.sh;
  $$('[data-sh]',body).forEach(x=>x.classList.toggle('active',x===b));
 });
 const placeIt=it=>{
  if(!it)return;
  state.widgets=state.widgets||[];
  const w=chosenShape==='pill'?150:72, h=chosenShape==='pill'?48:72;
  const pos=normPos(at,w,h);
  state.widgets.push({id:uid(),type:'bubble',shape:chosenShape,size:72,item:{...it},x:pos.x,y:pos.y});
  save();if(page().type==='home')renderFreeWidgets();
  toast('已创建悬浮图标，按住拖动可自由摆放');
 };
 $('#fbApp',body).onclick=()=>search(null,it=>placeIt(it));
 $('#fbFile',body).onclick=async()=>{const [f]=await pick('files');closeDialog();placeIt(f)};
 $('#fbDir',body).onclick=async()=>{const [f]=await pick('folder');closeDialog();placeIt(f)};
}
function renderFreeWidgets(){
 const host=$('#floats');if(!host)return;
 $$('.free-widget',host).forEach(n=>n.remove());
 const list=state.widgets||[];
 if(!list.length)return;
 const pad=Math.min(16,innerWidth*.02), top=12, zoom=parseFloat(getComputedStyle(host).zoom)||1;
 list.forEach(w=>{
  const node=document.createElement('section');
  node.className=`panel free-widget fw-${w.type} fw-shape-${w.shape||'glass'}${w.shape!=='frameless'?' glass':''}`;
  node.dataset.id=w.id;
  node.dataset.tilt=String(w.rot||0);
  const sz=w.size||(w.type==='sticker'?132:72);
  if(w.type==='sticker'){
   node.style.width=sz+'px';
   if(w.shape==='polaroid')node.style.height='auto';
   else node.style.height=sz+'px';
   node.innerHTML=w.image
    ?`<div class="fw-media"><img src="${esc(media(w.image))}" alt=""></div>${w.shape==='polaroid'?`<div class="fw-cap">${esc(w.caption||'双击或右键编辑配文')}</div>`:''}`
    :`<div class="fw-media"><i class="fw-sp" data-sprite="${w.sprite??0}"></i></div>${w.shape==='polaroid'?`<div class="fw-cap">${esc(w.caption||'双击或右键编辑配文')}</div>`:''}`;
  }else{
   if(w.shape==='pill'){node.style.width='auto';node.style.height=Math.round(sz*0.66)+'px'}
   else{node.style.width=sz+'px';node.style.height=sz+'px'}
   node.style.setProperty('--fw-ico',Math.round(sz*(w.shape==='pill'?0.42:0.54))+'px');
   node.innerHTML=`<button type="button" class="fw-btn" title="${esc(w.item?.name||'')}">${icon(w.item||{name:'应用',path:''})}${w.shape==='pill'?`<span class="fw-lbl">${esc(w.item?.name||'')}</span>`:''}</button>`;
  }
  host.append(node);

  const place=()=>{
   const nw=node.offsetWidth||sz, nh=node.offsetHeight||sz;
   const sx=Math.max(1,innerWidth-2*pad-nw), sy=Math.max(1,innerHeight-top-pad-nh);
   node.style.left=(pad+(w.x??0.5)*sx)/zoom+'px';
   node.style.top=(top+(w.y??0.5)*sy)/zoom+'px';
  };
  place();

  // Direct drag-to-move right on the desktop (click launches app; drag > 6px moves freely!)
  let dragged=false;
  node.onpointerdown=e=>{
   if(e.button!==0||layoutDraft||state.prefs.locked)return;
   const r=node.getBoundingClientRect();
   const sx=e.clientX, sy=e.clientY, dX=e.clientX-r.left, dY=e.clientY-r.top;
   dragged=false;
   node.setPointerCapture?.(e.pointerId);
   const onMove=ev=>{
    if(!dragged&&Math.hypot(ev.clientX-sx,ev.clientY-sy)<6)return;
    dragged=true;
    node.classList.add('moving');
    const nw=node.offsetWidth||sz, nh=node.offsetHeight||sz;
    const spanX=Math.max(1,innerWidth-2*pad-nw), spanY=Math.max(1,innerHeight-top-pad-nh);
    const clamp01=n=>Math.min(1,Math.max(0,n));
    w.x=clamp01((ev.clientX-dX-pad)/spanX);
    w.y=clamp01((ev.clientY-dY-top)/spanY);
    place();
   };
   const onUp=()=>{
    node.removeEventListener('pointermove',onMove);
    node.removeEventListener('pointerup',onUp);
    node.removeEventListener('pointercancel',onUp);
    if(dragged){
     node.classList.remove('moving');
     save();
     window.prismEngine?.refresh();
    }
   };
   node.addEventListener('pointermove',onMove);
   node.addEventListener('pointerup',onUp);
   node.addEventListener('pointercancel',onUp);
  };

  if(w.type==='bubble'){
   const btn=$('.fw-btn',node);
   btn.onclick=e=>{if(dragged){dragged=false;return}if(!state.prefs.double&&w.item)openItem(w.item)};
   btn.ondblclick=e=>{e.stopPropagation();if(state.prefs.double&&w.item)openItem(w.item)};
  }else if(w.shape==='polaroid'){
   node.ondblclick=e=>{e.stopPropagation();ask('编辑拍立得配文',w.caption||'',v=>{w.caption=v;save();renderFreeWidgets()})};
  }

  node.ondragover=e=>{if(e.dataTransfer.types.includes('Files')){e.preventDefault();e.stopPropagation()}};
  node.ondrop=async e=>{
   e.preventDefault();e.stopPropagation();clearDrag();
   const [f]=await call('drop','',[...e.dataTransfer.files]);
   if(!f)return;
   if(w.type==='sticker'&&f.kind==='image'){w.image=f.path;save();renderFreeWidgets();toast('已更换贴纸图片')}
   else if(w.type==='bubble'){w.item=f;save();renderFreeWidgets();toast('已更换悬浮图标')}
  };

  const update=patch=>{Object.assign(w,patch);save();renderFreeWidgets()};
  const remove=()=>{state.widgets=(state.widgets||[]).filter(x=>x.id!==w.id);save();renderFreeWidgets()};
  const dup=()=>{state.widgets.push({...structuredClone(w),id:uid(),x:Math.min(0.95,(w.x||0.5)+0.04),y:Math.min(0.95,(w.y||0.5)+0.04)});save();renderFreeWidgets()};

  node.oncontextmenu=e=>{
   e.preventDefault();e.stopPropagation();
   if(w.type==='sticker'){
    menu(e.clientX,e.clientY,[
     ['更换本地图片 / GIF',async()=>{const [f]=await pick('image');if(f)update({image:f.path})},'image'],
     w.shape==='polaroid'&&['编辑底部配文',()=>ask('编辑配文',w.caption||'',v=>update({caption:v})),'note'],
     '-',
     [(w.shape==='glass'?'✓ ':'')+'透明玻璃卡',()=>update({shape:'glass'})],
     [(w.shape==='circle'?'✓ ':'')+'圆形玻璃徽章',()=>update({shape:'circle'})],
     [(w.shape==='frameless'?'✓ ':'')+'无框纯透明贴纸',()=>update({shape:'frameless'})],
     [(w.shape==='polaroid'?'✓ ':'')+'拍立得相框',()=>update({shape:'polaroid'})],
     '-',
     [(sz===96?'✓ ':'')+'小尺寸',()=>update({size:96})],
     [(sz===132?'✓ ':'')+'中尺寸',()=>update({size:132})],
     [(sz===172?'✓ ':'')+'大尺寸',()=>update({size:172})],
     [(sz===220?'✓ ':'')+'特大尺寸',()=>update({size:220})],
     '-',
     ['旋转：左倾 / 摆正 / 右倾',()=>update({rot:w.rot===-6?0:w.rot===0?6:-6}),'refresh'],
     ['复制此贴纸',dup,'plus'],
     ['删除此贴纸',remove,'close']
    ]);
   }else{
    menu(e.clientX,e.clientY,[
     ['打开 '+(w.item?.name||'应用'),()=>w.item&&openItem(w.item),'diagonal'],'-',
     ['更换应用（全盘搜索）',()=>search(null,it=>update({item:it})),'home'],
     ['浏览本地程序 / 文件',async()=>{const [f]=await pick('files');if(f)update({item:f})},'file'],
     ['更换自定义图标',async()=>{const [f]=await pick('image');if(f)update({item:{...w.item,icon:f.path}})},'image'],
     '-',
     [(w.shape==='circle'?'✓ ':'')+'圆形玻璃气泡',()=>update({shape:'circle'})],
     [(w.shape==='square'?'✓ ':'')+'圆角玻璃方块',()=>update({shape:'square'})],
     [(w.shape==='pill'?'✓ ':'')+'横排胶囊（带名称）',()=>update({shape:'pill'})],
     '-',
     [(sz===56?'✓ ':'')+'小尺寸',()=>update({size:56})],
     [(sz===72?'✓ ':'')+'中尺寸',()=>update({size:72})],
     [(sz===92?'✓ ':'')+'大尺寸',()=>update({size:92})],
     '-',
     ['复制此悬浮图标',dup,'plus'],
     ['删除此悬浮图标',remove,'close']
    ]);
   }
  };
 });
 loadIcons();
 window.prismEngine?.refresh();
}
function paintMeters(s){
 if(lastPower!==s){
  [s.cpu,s.memory,s.disk].forEach((value,i)=>{
   if(value<0)return;
   samples[i].push(value);if(samples[i].length>18)samples[i].shift();
  });
 }
 lastPower=s;
 $$('.meter').forEach((row,i)=>{
  const hist=samples[i];if(!hist.length)return;
  const values=hist.length>1?hist:[hist[0],hist[0]];
  const points=values.map((v,j)=>[2+30*j/(values.length-1),18-.16*v]);
  let trend=$('.trend',row);
  if(!trend){trend=document.createElementNS('http://www.w3.org/2000/svg','svg');trend.setAttribute('viewBox','0 0 34 20');trend.classList.add('trend');row.append(trend)}
  trend.innerHTML=`<polyline points="${points.map(p=>p.join(',')).join(' ')}" stroke="currentColor" stroke-width="1.25" stroke-linejoin="round" fill="none"/><circle cx="32" cy="${points[points.length-1][1]}" r="1.55" fill="currentColor"/>`;
 });
 const b=$('.battery');if(!b)return;
 $('small',b).textContent=s.battery>=0?s.battery+'%':'';
 b.classList.toggle('plugged',!!deviceInfo?.charging);
}
async function pollDevices(){
 if(!ctx||!visible||document.hidden||window.__sleeping)return;
 deviceInfo=await call('connections');showDevices();
 try{binInfo=await call('bin')||{count:0,bytes:0};paintBin()}catch{}
}
function paintBin(){
 const b=$('#openTrash');if(!b)return;
 const full=binInfo&&binInfo.count>0;
 b.classList.toggle('bin-full',!!full);
 b.dataset.tip=full?`回收站 · ${binInfo.count} 项（右键清空）`:'回收站（空）';
 b.setAttribute('aria-label',b.dataset.tip);
}
async function pollSmtc(){
 if(!ctx||!visible||document.hidden||window.__sleeping||!$('.turntable'))return;
 try{
  const data=await call('smtc');
  window.updateSmtc?.(audio,data);
 }catch{}
}
async function pollWindows(){
 if(!ctx||!visible||document.hidden||window.__sleeping||layoutDraft)return;
 try{
  const list=await call('windows');
  if(!Array.isArray(list))return;
  const sig=list.map(w=>w.hwnd+':'+(w.minimized?1:0)+':'+(w.active?1:0)+':'+w.title).join('|');
  winCache=list;
  if(sig!==winSig){
   winSig=sig;
   paintRailTasks(false);
   if($('.winlist'))paintWindows(false);
  }
 }catch{}
}
function paintWindows(force){
 const box=$('.winlist');if(!box)return;
 if(force)winSig=winCache.map(w=>w.hwnd+':'+(w.minimized?1:0)+':'+(w.active?1:0)+':'+w.title).join('|');
 const list=winCache;
 const shown=list.slice(0,3);
 const extra=Math.max(0,list.length-shown.length);
 box.innerHTML=`<h3>${svg('window')}<span>窗口</span><span class="win-count">${list.length}</span><span class="stretch"></span>
 ${extra?`<button class="mini win-more" title="查看全部打开窗口">+${extra}</button>`:''}
 <button class="mini win-refresh" title="刷新窗口列表">${svg('refresh')}</button></h3>
 <div class="win-rows">${shown.length?shown.map(w=>`<div class="win-row ${w.minimized?'is-min':''}" data-hwnd="${esc(w.hwnd)}" title="${esc(w.title)}">
  <button class="win-btn" type="button">
   <span class="win-ico">${w.path?`<img class="iconPic" data-path="${esc(w.path)}">`:''}<span class="win-dot"></span></span>
   <span class="win-title">${esc(w.title)}</span>
  </button>
  <button class="win-x" type="button" title="关闭窗口">${svg('close')}</button>
 </div>`).join(''):'<div class="win-empty">暂无其他打开的窗口</div>'}</div>`;
 $('.win-refresh',box).onclick=e=>{e.stopPropagation();winSig='';pollWindows()};
 $('.win-more',box)?.addEventListener('click',e=>{e.stopPropagation();openAllWindows()});
 $$('.win-row',box).forEach((row,i)=>{
  const w=shown[i];
  $('.win-btn',row).onclick=()=>call('focusWindow',w.hwnd);
  $('.win-x',row).onclick=async e=>{e.stopPropagation();await call('closeWindow',w.hwnd);setTimeout(()=>{winSig='';pollWindows()},260)};
  row.oncontextmenu=e=>{
   e.preventDefault();e.stopPropagation();
   menu(e.clientX,e.clientY,[
    ['切换到此窗口',()=>call('focusWindow',w.hwnd),'right'],
    ['最小化窗口',async()=>{await call('minimizeWindow',w.hwnd);setTimeout(()=>{winSig='';pollWindows()},200)},'minus'],
    '-',
    ['关闭窗口',async()=>{await call('closeWindow',w.hwnd);setTimeout(()=>{winSig='';pollWindows()},260)},'close']
   ]);
  };
 });
 loadIcons();
 requestAnimationFrame(()=>window.prismEngine?.refresh());
}
function openAllWindows(){
 const list=winCache;
 const body=dialog('已打开的窗口 · '+list.length,`<div class="results">${list.length?list.map(w=>`<div class="row">
  <button class="pickrow stretch" data-hwnd="${esc(w.hwnd)}">${w.path?icon({name:w.proc||w.title,path:w.path,kind:'app'}):svg('window')}<div class="stretch"><b>${esc(w.title)}</b><small>${esc(w.proc||'应用窗口')}${w.minimized?' · 已最小化':''}</small></div></button>
  <button class="mini" title="关闭窗口">${svg('close')}</button>
 </div>`).join(''):'<p class="helptext">当前没有其他已打开的窗口。</p>'}</div>`);
 $$('.results .row',body).forEach((row,i)=>{
  const w=list[i];
  $('.pickrow',row).onclick=()=>{closeDialog();call('focusWindow',w.hwnd)};
  $('.mini',row).onclick=async()=>{await call('closeWindow',w.hwnd);setTimeout(async()=>{winSig='';await pollWindows();if(body.isConnected)openAllWindows()},260)};
 });
}
function showDevices(){
 const d=deviceInfo;
 $('.signal')?.classList.toggle('offline',!d.online);
 if(!$('#wifiName'))return;
 $('#wifiName').textContent=d.ssid||d.adapter;
 $('#linkSpeed').textContent=d.speed>0?d.speed+' Mbps':(d.online?'已连接':'未连接');
 $('[data-pop=wifi]')?.classList.toggle('connected',d.online);
 const btSub=$('#btSub');
 if(btSub)btSub.textContent=d.btConnected>0?(d.btPrimary||'已连接 '+d.btConnected+' 台'):'点击管理蓝牙';
 if(!$('#volume').matches(':active')){
  $('#volume').disabled=d.volume<0;$('#volume').value=Math.max(0,d.volume);
  $('#volume').style.setProperty('--volume',Math.max(0,d.volume)+'%');
  $('#level').textContent=d.volume<0?'–':d.volume;
 }
 $('.mute').innerHTML=svg(d.muted?'silent':'sound');
}

// Inline Glass Control Popovers (Wi-Fi / Bluetooth / Brightness / Sound) — right next to the clicked button!
let brightTimer;
async function openControlPopover(anchor,kind){
 const r=anchor.getBoundingClientRect();
 menus.innerHTML='<div class="menu ctrl-pop"></div>';
 const box=menus.firstChild;
 box.onpointerdown=e=>e.stopPropagation();
 const place=()=>{
  const w=box.offsetWidth||266,h=box.offsetHeight||220;
  let x=r.left-w-10;
  if(x<12)x=Math.min(innerWidth-w-12,r.right+10);
  let y=Math.max(12,Math.min(r.top-20,innerHeight-h-14));
  box.style.left=x+'px';box.style.top=y+'px';
 };

 if(kind==='display'){
  let val=deviceInfo&&deviceInfo.brightness>=0?deviceInfo.brightness:await call('brightness','').catch(()=>-1);
  if(typeof val!=='number'||val<0)val=-1;
  box.innerHTML=`<div class="cp-head">${svg('sun')}<b>屏幕亮度</b><span class="stretch"></span><span class="cp-val">${val>=0?val+'%':'不支持'}</span></div>
   ${val>=0?`<div class="cp-slider-row"><input id="cpBright" type="range" min="0" max="100" value="${val}"></div>
   <div class="cp-pills">${[25,50,75,100].map(n=>`<button type="button" data-bv="${n}">${n}%</button>`).join('')}</div>`:
   '<p class="cp-note">当前显示器未开放 WMI 亮度接口（外接台式显示器请使用显示器按键或系统设置）。</p>'}
   <button type="button" class="cp-foot" id="cpOpenSys">打开 Windows 显示设置 ${svg('diagonal')}</button>`;
  place();
  const applyBright=n=>{
   const v=Math.max(0,Math.min(100,Number(n)));
   const inp=$('#cpBright',box);if(inp)inp.value=v;
   const lbl=$('.cp-val',box);if(lbl)lbl.textContent=v+'%';
   if(deviceInfo)deviceInfo.brightness=v;
   clearTimeout(brightTimer);
   brightTimer=setTimeout(()=>call('brightness',String(v)).catch(()=>{}),45);
  };
  $('#cpBright',box)?.addEventListener('input',e=>applyBright(e.target.value));
  $$('[data-bv]',box).forEach(b=>b.onclick=()=>applyBright(b.dataset.bv));
  $('#cpOpenSys',box).onclick=()=>{menus.replaceChildren();call('device','display')};
  return;
 }

 if(kind==='sound'){
  const vol=deviceInfo&&deviceInfo.volume>=0?deviceInfo.volume:50;
  const muted=!!deviceInfo?.muted;
  box.innerHTML=`<div class="cp-head">${svg(muted?'silent':'sound')}<b>音量控制</b><span class="stretch"></span><span class="cp-val">${muted?'已静音':vol+'%'}</span></div>
   <div class="cp-slider-row"><button type="button" class="mini" id="cpMute" title="静音">${svg(muted?'silent':'sound')}</button><input id="cpVol" type="range" min="0" max="100" value="${vol}"></div>
   <div class="cp-pills">${[0,30,60,100].map(n=>`<button type="button" data-vv="${n}">${n===0?'静音':n+'%'}</button>`).join('')}</div>
   <button type="button" class="cp-foot" id="cpOpenSys">选择音频输出设备 / 系统声音 ${svg('diagonal')}</button>`;
  place();
  const applyVol=n=>{
   const v=Math.max(0,Math.min(100,Number(n)));
   $('#cpVol',box).value=v;
   $('.cp-val',box).textContent=v+'%';
   const main=$('#volume');if(main){main.value=v;main.style.setProperty('--volume',v+'%');$('#level').textContent=v}
   clearTimeout(volumeTimer);
   volumeTimer=setTimeout(async()=>{await call('device','level:'+v);pollDevices()},55);
  };
  $('#cpVol',box).oninput=e=>applyVol(e.target.value);
  $$('[data-vv]',box).forEach(b=>b.onclick=()=>applyVol(b.dataset.vv));
  $('#cpMute',box).onclick=async()=>{await call('device','mute');setTimeout(async()=>{await pollDevices();if(box.isConnected)openControlPopover(anchor,'sound')},220)};
  $('#cpOpenSys',box).onclick=()=>{menus.replaceChildren();call('device','sound')};
  return;
 }

 if(kind==='wifi'){
  box.innerHTML=`<div class="cp-head">${svg('wifi')}<b>Wi-Fi 网络</b><span class="stretch"></span><span class="cp-note">扫描中…</span></div>`;
  place();
  const info=await call('wifiDetails').catch(()=>({enabled:false,canToggle:false,networks:[]}));
  if(!box.isConnected)return;
  box.innerHTML=`<div class="cp-head">${svg('wifi')}<b>Wi-Fi</b><span class="stretch"></span>
   ${info.canToggle?`<label class="cp-switch"><input id="cpWifiSw" type="checkbox" ${info.enabled?'checked':''}></label>`:''}</div>
   <div class="cp-list">${info.networks?.length?info.networks.map(n=>`<button type="button" class="cp-item ${n.connected?'on':''}" data-ssid="${esc(n.ssid)}" data-prof="${esc(n.profile)}" data-conn="${n.connected?1:0}">
    <span class="cp-dot"></span><span class="stretch"><b>${esc(n.ssid)}</b><small>${n.connected?'已连接 · 点击断开':n.hasProfile?'已保存 · 点击连接':'需首次输密连接'}</small></span>
    <span class="cp-sig">${n.signal}%</span></button>`).join(''):`<p class="cp-note">${info.enabled?'未扫描到附近 Wi-Fi 网络':'Wi-Fi 已关闭'}</p>`}</div>
   <button type="button" class="cp-foot" id="cpOpenSys">打开 Windows 网络设置 ${svg('diagonal')}</button>`;
  place();
  $('#cpWifiSw',box)?.addEventListener('change',async e=>{
   await call('radioToggle','wifi:'+(e.target.checked?'1':'0'));
   toast(e.target.checked?'正在开启 Wi-Fi…':'已关闭 Wi-Fi');
   setTimeout(async()=>{await pollDevices();if(box.isConnected)openControlPopover(anchor,'wifi')},900);
  });
  $$('.cp-item',box).forEach(btn=>btn.onclick=async()=>{
   if(btn.dataset.conn==='1'){
    await call('wifiDisconnect');toast('已断开 '+btn.dataset.ssid);
    setTimeout(async()=>{await pollDevices();if(box.isConnected)openControlPopover(anchor,'wifi')},700);
   }else if(btn.dataset.prof){
    const ok=await call('wifiConnect',btn.dataset.prof);
    toast(ok?'正在连接 '+btn.dataset.ssid+'…':'连接失败，请检查网络');
    setTimeout(async()=>{await pollDevices();if(box.isConnected)openControlPopover(anchor,'wifi')},1200);
   }else{
    menus.replaceChildren();call('device','wifi');
   }
  });
  $('#cpOpenSys',box).onclick=()=>{menus.replaceChildren();call('device','wifi')};
  return;
 }

 if(kind==='bluetooth'){
  box.innerHTML=`<div class="cp-head">${svg('bluetooth')}<b>蓝牙设备</b><span class="stretch"></span><span class="cp-note">读取中…</span></div>`;
  place();
  const info=await call('btDetails').catch(()=>({enabled:false,canToggle:false,devices:[]}));
  if(!box.isConnected)return;
  box.innerHTML=`<div class="cp-head">${svg('bluetooth')}<b>蓝牙</b><span class="stretch"></span>
   ${info.canToggle?`<label class="cp-switch"><input id="cpBtSw" type="checkbox" ${info.enabled?'checked':''}></label>`:''}</div>
   <div class="cp-list">${info.devices?.length?info.devices.map(d=>`<div class="cp-item static ${d.connected?'on':''}">
    <span class="cp-dot"></span><span class="stretch"><b>${esc(d.name)}</b><small>${d.connected?'已连接':'已配对'}</small></span></div>`).join(''):
    `<p class="cp-note">${info.enabled?'暂未检测到已配对的蓝牙设备':'蓝牙已关闭'}</p>`}</div>
   <button type="button" class="cp-foot" id="cpOpenSys">配对新设备 / 蓝牙设置 ${svg('diagonal')}</button>`;
  place();
  $('#cpBtSw',box)?.addEventListener('change',async e=>{
   await call('radioToggle','bluetooth:'+(e.target.checked?'1':'0'));
   toast(e.target.checked?'已开启蓝牙':'已关闭蓝牙');
   setTimeout(async()=>{await pollDevices();if(box.isConnected)openControlPopover(anchor,'bluetooth')},800);
  });
  $('#cpOpenSys',box).onclick=()=>{menus.replaceChildren();call('device','bluetooth')};
  return;
 }

 if(kind==='tray'){
  box.classList.add('tray-pop');
  box.innerHTML=`<div class="cp-head">${svg('chevronUp')}<b>后台托盘</b><span class="stretch"></span><span class="cp-note">读取中…</span></div>`;
  place();
  const apps=await call('trayApps').catch(()=>[]);
  if(!box.isConnected)return;
  const list=Array.isArray(apps)?apps:[];
  box.innerHTML=`<div class="cp-head">${svg('chevronUp')}<b>后台托盘</b><span class="tray-cnt">${list.length} 项</span><span class="stretch"></span>
   <button type="button" class="mini" id="trayRef" title="刷新">${svg('refresh')}</button>
   <button type="button" class="tray-nat" id="trayNat" title="临时显示 Windows 原生任务栏与系统托盘">原生栏 ↗</button></div>
   <div class="tray-grid">${list.length?list.map((a,i)=>`<div class="tray-cell${a.mono===1?' is-mono-light':a.mono===-1?' is-mono-dark':''}" data-ti="${i}" title="${esc(a.name)} (${esc(a.exe)})\n左键唤出 · 右键更多 · 点 × 退出">
    <button type="button" class="tray-open">${a.icon?`<img src="${esc(a.icon)}" alt="">`:`<span class="tray-fb">${esc((a.name||'?').slice(0,1).toUpperCase())}</span>`}</button>
    <button type="button" class="tray-x" title="彻底退出「${esc(a.name)}」后台进程">×</button>
   </div>`).join(''):'<p class="cp-note" style="grid-column:1/-1;text-align:center;padding:16px 0">暂无隐藏到后台托盘的应用</p>'}</div>
   <div class="tray-foot" id="trayFoot">左键唤出界面 · 右键菜单 · 点 × 退出后台</div>`;
  place();
  const foot=$('#trayFoot',box);
  const quitOne=async(a,force)=>{
   foot.textContent='正在退出「'+a.name+'」…';
   const ok=await call('trayQuit',`${a.pid}\t${a.exe}\t${force?'1':'0'}`).catch(()=>false);
   toast(ok?`已退出后台应用「${a.name}」`:`无法结束「${a.name}」（可能需要管理员权限）`);
   if(box.isConnected)openControlPopover(anchor,'tray');
  };
  $('#trayRef',box).onclick=()=>openControlPopover(anchor,'tray');
  $('#trayNat',box).onclick=()=>{menus.replaceChildren();call('peekNativeTaskbar');toast('已临时显示 Windows 原生任务栏与系统托盘（12 秒后自动隐藏）')};
  $$('.tray-cell',box).forEach((cell,i)=>{
   const a=list[i];
   cell.onmouseenter=()=>{foot.textContent=`${a.name} · 左键唤出 / 右键菜单 / × 退出`};
   cell.onmouseleave=()=>{foot.textContent='左键唤出界面 · 右键菜单 · 点 × 退出后台'};
   $('.tray-open',cell).onclick=()=>{menus.replaceChildren();call('trayActivate',`${a.pid}\t${a.path}\t${a.exe}`)};
   $('.tray-x',cell).onclick=e=>{e.stopPropagation();quitOne(a,true)};
   cell.oncontextmenu=e=>{
    e.preventDefault();e.stopPropagation();
    menu(e.clientX,e.clientY,[
     ['打开 / 唤出 '+a.name,()=>call('trayActivate',`${a.pid}\t${a.path}\t${a.exe}`),'diagonal'],
     a.path&&['在文件夹中定位程序',()=>call('trayReveal',a.path),'folder'],
     '-',
     ['优雅关闭窗口',()=>quitOne(a,false),'minus'],
     ['彻底退出后台进程',()=>quitOne(a,true),'close']
    ]);
   };
  });
 }
}
const dayID=d=>[d.getFullYear(),d.getMonth()+1,d.getDate()].join('-');
function paintWeek(){
 const box=$('.daybook');if(!box)return;
 const now=new Date(),start=(now.getDay()+6)%7;
 activeDate=dayID(now);
 const dates=Array.from({length:7},(_,i)=>new Date(now.getFullYear(),now.getMonth(),now.getDate()+i-start));
 const todo=(state.todos[activeDate]||[]).filter(t=>!t.done);
 box.innerHTML=`<h3><button class="dayTitle">${now.getMonth()+1}月 <small>${now.getFullYear()}</small></button>
 <span class="stretch"></span><button class="plan">${todo.length?'待办 '+todo.length:'待办'}${svg('plus')}</button></h3>
 <div class="week">${dates.map((d,i)=>`<button class="${start===i?'today':''} ${state.todos[dayID(d)]?.some(t=>!t.done)?'busy':''}" title="${d.getMonth()+1}月${d.getDate()}日 · 待办清单"><small>${'一二三四五六日'[i]}</small><b>${d.getDate()}</b></button>`).join('')}</div>`;
 $('.plan',box).onclick=$('.dayTitle',box).onclick=()=>openDay(new Date());
 $$('.week button',box).forEach((b,i)=>b.onclick=()=>openDay(dates[i]));
}
function openDay(date){
 const key=dayID(date), list=state.todos[key]||[];
 const done=()=>{state.todos[key]=list;save();paintWeek();openDay(date)};
 const body=dialog(`${date.getMonth()+1}月${date.getDate()}日 · 星期${'日一二三四五六'[date.getDay()]}`,
 `<div class="row"><button id="prevDay" class="round">${svg('left')}</button><div class="stretch">待办　${list.filter(t=>t.done).length} / ${list.length}</div><button id="today" class="action">今天</button><button id="nextDay" class="round">${svg('right')}</button></div>
 <div class="agenda">${list.map(t=>`<div class="row"><label class="stretch"><input type="checkbox" ${t.done?'checked':''}><span>${esc(t.name)}</span></label><button class="mini" title="移除">${svg('close')}</button></div>`).join('')}</div>
 <div class="row"><input id="todoText" class="field" maxlength="200" placeholder="添加待办事项"><button class="primary" id="newTask">${svg('plus')}添加</button></div>`);
 $('#prevDay').onclick=()=>{date.setDate(date.getDate()-1);openDay(date)};
 $('#nextDay').onclick=()=>{date.setDate(date.getDate()+1);openDay(date)};
 $('#today').onclick=()=>openDay(new Date());
 $$('.agenda .row',body).forEach((row,i)=>{
  $('input',row).onchange=e=>{list[i].done=e.target.checked;done()};
  $('button',row).onclick=()=>{list.splice(i,1);done()};
 });
 const input=$('#todoText');input.focus();
 $('#newTask').onclick=()=>{if(input.value.trim()){list.push({name:input.value.trim(),done:false});done()}};
 input.onkeydown=e=>{if(e.key==='Enter'&&!e.isComposing)$('#newTask').click()};
}
function updateWatch(el){
 const now=new Date();
 if(activeDate!==dayID(now)&&$('.daybook'))paintWeek();
 const two=n=>String(n).padStart(2,'0');
 const hh=two(now.getHours()), mm=two(now.getMinutes()), ss=two(now.getSeconds());
 const digits=hh+mm;
 if(el.dataset.digits!==digits){
  el.dataset.digits=digits;
  const days='日一二三四五六';
  el.innerHTML=`<div class="scope"><i></i><i></i><i></i><i></i></div>
  <small class="clock-meta">星期${days[now.getDay()]} · ${now.getMonth()+1}月${now.getDate()}日</small>
  <div class="clock-hero" role="img" aria-label="${hh}点${mm}分"><span class="clock-hm">${hh}<span class="clock-colon">:</span>${mm}</span><sup class="clock-sup">${ss}</sup></div>
  <div class="seconds"><i></i><b>${ss}</b></div>`;
 }
 const sup=$('.clock-sup',el);
 if(sup)sup.textContent=ss;
 $('.seconds i',el).style.setProperty('--seconds',100*now.getSeconds()/59+'%');
 $('.seconds b',el).textContent=ss;
 paintBackdropType();
}
function setPetals(){
 $('#petals')?.remove();const p=state.prefs;
 if(!p.animate||!p.petals||p.wall!=='sakura'||matchMedia('(prefers-reduced-motion: reduce)').matches)return;
 const box=document.createElement('div');box.id='petals';
 box.innerHTML=Array.from({length:11},(_,i)=>`<i style="--start:${(i*37)%118-8}vw;--fall:${15+i%6*2.1}s;--lag:${-(i*7%22)-2}s;--r:${5+i%4*2.1}px;--swing:${3+i%5}vw"><b></b></i>`).join('');
 $('#desktop').append(box);
}
function makeGlow(){
 // Handled purely by GPU-composited prism.js + CSS :hover (zero redundant pointermove overhead).
}

