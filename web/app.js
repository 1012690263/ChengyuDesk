'use strict';
const $ = (q, root=document) => root.querySelector(q);
const $$ = (q, root=document) => [...root.querySelectorAll(q)];
const esc = s => String(s ?? '').replace(/[&<>"']/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]));
const media = path=>'/media?path='+encodeURIComponent(path);
const uid=()=>crypto.randomUUID();
const audio=$('#audio'), dock=$('#dock'), stage=$('#stage'), over=$('#over'), menus=$('#menus');
const port=window.chrome.webview, pending=new Map();
let serial=0, ctx, state, startApps=[], steam=[], current=0, canvas=null, undo=null, lastWheel=0, dragInfo=null, visible=true;
let toastTimer, mappingCache=new Map(), musicIndex=0, lastRefresh=0;
const prefs={theme:'light',wall:'sakura',custom:null,livePassThrough:true,wallPicked:false,floatingRail:true,hideSystemTaskbar:true,railAutoHide:false,alpha:22,blur:8,radius:13,curve:78,tilt:85,prismGlow:true,hideSystemIcons:true,syncDesktop:true,autoSleep:true,windows:true,backdropType:true,backdropStyle:'hollow',backdropPos:'right',backdropText:'',backdropSub:'',iconFilter:'normal',iconFilterStrength:85,iconFilterShine:75,iconFilterKeepColor:40,matrixSize:3,matrixCols:3,matrixRows:3,appIcon:true,scale:100,uniform:false,labels:false,shortcuts:true,stickers:true,controls:true,calendar:true,petals:true,clock:true,stats:true,notes:false,player:true,locked:false,scroll:true,animate:true,double:false,windowed:false,monitor:'',intro:null,iconPack:{}};
function call(action,arg='',files){
 const id=++serial;
 return new Promise((resolve,reject)=>{
   pending.set(id,{resolve,reject});
   try{
     if(files) port.postMessageWithAdditionalObjects({id,action,arg},files);
     else port.postMessage({id,action,arg});
   }catch(err){pending.delete(id);reject(err)}
 });
}
port.addEventListener('message',({data:m})=>{
 if(m.evt){
   if(!ctx||!state) return;
   if(m.evt==='mode'){
     document.body.classList.toggle('windowed',!m.full);
     document.body.classList.toggle('embedded',!!m.embedded);
     ctx.full=m.full;ctx.embedded=!!m.embedded;ctx.display=m.display;
     if(typeof m.hideSystemIcons==='boolean'){ctx.hideSystemIcons=m.hideSystemIcons;state.prefs.hideSystemIcons=m.hideSystemIcons}
     state.prefs.windowed=!ctx.full;state.prefs.monitor=m.display;
     $('#size').innerHTML=svg(ctx.full?'shrink':'expand');save();
   }
   if(m.evt==='desktop'){
     ctx.embedded=!!m.embedded;ctx.hideSystemIcons=!!m.hideSystemIcons;
     state.prefs.hideSystemIcons=ctx.hideSystemIcons;
     document.body.classList.toggle('embedded',ctx.embedded);save();
   }
   if(m.evt==='settings'){if(layoutDraft)finishLayout(false);zen(false);settings()}
   if(m.evt==='wallpaper'){ctx.wallpaper=m.path;if(state.prefs.wall==='system')wallpaper()}
   if(m.evt==='visible'){visible=m.value;document.body.classList.toggle('paused',!visible||!!window.__sleeping);pauseVideo();if(visible&&!window.__sleeping)refreshMapped()}
   if(m.evt==='sleep'){window.__sleeping=!!m.value;document.body.classList.toggle('paused',!visible||window.__sleeping);pauseVideo();if(!window.__sleeping&&visible){updateStats();pollWindows?.();pollSmtc?.()}}
   if(m.evt==='windows'){pollWindows?.()}
   if(m.evt==='toast'&&m.text){toast(m.text)}
   if(m.evt==='railState'){
     document.body.classList.toggle('has-native-rail',!!m.active);
     if(typeof m.hideSystemTaskbar==='boolean')state.prefs.hideSystemTaskbar=m.hideSystemTaskbar;
     if(typeof m.railAutoHide==='boolean')state.prefs.railAutoHide=m.railAutoHide;
     if(typeof m.floatingRail==='boolean')state.prefs.floatingRail=m.floatingRail;
     for(const k of ['floatingRail','railAutoHide','hideSystemTaskbar']){
       const cb=$(`[data-pref="${k}"]`,over);if(cb)cb.checked=!!state.prefs[k];
     }
     save();
   }
   if(m.evt==='railAction'){
     zen(false);
     if(m.action==='search')search();
     if(m.action==='matrix')toggleMatrix();
     if(m.action==='layout')editLayout();
     if(m.action==='add'){
       if(canvas)canvas.menu(innerWidth-300,90);
       else if(page().type==='game')menu(84,Math.max(80,innerHeight-220),[['添加游戏',async()=>addGames(await pick('files')),'game'],['刷新 Steam',refreshGames,'refresh']]);
       else menu(84,Math.max(80,innerHeight-340),addEntries());
     }
     if(m.action==='calendar')openDay?.(new Date());
     if(m.action==='wifi'){const btn=$('[data-pop="wifi"]')||$('.signal');if(btn)openControlPopover?.(btn,'wifi')}
     if(m.action==='pin'&&m.arg){
       const [nm,pth]=m.arg.split('\t');
       if(pth&&!state.shelf.rail.some(x=>x.path.toLowerCase()===pth.toLowerCase())){
         state.shelf.rail.push({name:nm||'应用',path:pth,kind:'app'});
         commit();toast('已固定「'+(nm||'应用')+'」到左侧任务栏');
       }
     }
     if(m.action==='unpin'){
       const idx=Number(m.arg);
       if(idx>=0&&idx<state.shelf.rail.length){state.shelf.rail.splice(idx,1);commit()}
     }
   }
   if(m.evt==='focus'&&Date.now()-lastRefresh>5000){refreshMapped();lastRefresh=Date.now()}
   return;
 }
 const p=pending.get(m.id);
 if(p){pending.delete(m.id);if(m.error)p.reject(new Error(m.error));else p.resolve(m.data)}
});
window.addEventListener('unhandledrejection',e=>{toast(e.reason?.message||'操作没有完成');console.error(e.reason)});
function toast(s){const el=$('#toast');el.textContent=s;el.classList.add('show');clearTimeout(toastTimer);toastTimer=setTimeout(()=>el.classList.remove('show'),2700)}
function save(){
 try{localStorage.setItem('chengyu-v1',JSON.stringify(state))}
 catch{toast('布局保存失败，请检查可用磁盘空间')}
}
const page=()=>state.pages[current], home=()=>state.pages[0];
const group=(name,items=[],path='')=>({id:uid(),name,items,path});
const pick=(type)=>call('pick',type);
function toolItems(){
 const f=ctx.folders;
 return [['此电脑','@pc','screen',0],['下载',f.download,'download',1],['文档',f.docs,'file',2],['图片',f.pictures,'image',3],
 ['桌面',f.desktop,'folder',2],['音乐',f.music,'music',4],['回收站','@bin','recycle',5],['系统设置','@settings','settings',5],
 ['计算器','@calc','calc',0],['记事本','@notepad','note',1],['截图','@snip','snip',4],['任务管理器','@task','stat',3]]
 .filter(x=>x[1]).map(([name,path,glyph,tone])=>({name,path,glyph,tone,kind:path.startsWith('@')?'tool':'folder'}));
}
function initialState(){
 const tools=toolItems();
 mappingCache.set('@desktop',ctx.desktop.slice());
 const desktopGroup={...group('我的桌面',[],'@desktop'),desktopSync:true};
 const commonTools=[tools[0],tools[1],tools[2],tools[3],tools[8],tools[9],tools[10],tools[7]].filter(Boolean);
 const groups=[desktopGroup,group('常用位置与工具',commonTools)];
 return {version:4.1,prefs:{...prefs},pages:[{name:'桌面',type:'home',groups},{name:'游戏',type:'game'},{name:'画布',type:'board',data:{}},{name:'3D格子',type:'matrix'}],music:[],note:'',manual:[],hidden:[],gameEdits:{},order:[]};
}
function appearance(){
 const root=document.documentElement,p=state.prefs;
 root.classList.toggle('still',!p.animate);
 for(const [key,v] of Object.entries({alpha:p.alpha/100,blur:p.blur+'px',radius:p.radius+'px',scale:p.scale/100,'if-str':(p.iconFilterStrength??85)/100,'if-shine':(p.iconFilterShine??75)/100,'if-keep':(p.iconFilterKeepColor??40)/100}))root.style.setProperty('--'+key,v);
 root.classList.toggle('dark',p.theme==='dark');
 root.classList.toggle('noLabels',!p.labels);root.classList.toggle('uniform',p.uniform);
 root.dataset.iconFilter=p.iconFilter||'normal';
 paintBackdropType?.();
 syncRailConfig?.();
 window.prismEngine?.refresh();
}
function backgroundMedia(item){
 let el=document.createElement(item.kind==='video'?'video':'img');
 if(item.kind==='video'){el.muted=true;el.loop=true;el.autoplay=true;el.playsInline=true}
 el.onerror=()=>{el.remove();toast('无法加载媒体文件，请检查路径或编码格式')};
 el.src=media(item.path);
 return el;
}
function wallpaper(){
 const p=state.prefs, wall=$('#wall');
 const isLive=p.wall==='live';
 document.documentElement.classList.toggle('live-wall',isLive);
 document.body.classList.toggle('live-wall',isLive);
 call('transparent',isLive?'1':'0').catch(()=>{});
 wall.replaceChildren();
 wall.dataset.image=p.wall;
 setPetals();
 if(isLive)return;
 if(p.wall==='custom'&&p.custom)wall.append(backgroundMedia(p.custom));
 if(p.wall==='system'&&ctx.wallpaper)wall.append(backgroundMedia({path:ctx.wallpaper}));
}
function pauseVideo(){
 let v=$('#wall video');if(!v)return;
 if(!visible||document.hidden||window.__sleeping)v.pause();else v.play().catch(()=>{});
}
document.addEventListener('visibilitychange',pauseVideo);
function intro(){
 const item=state.prefs.intro;if(!item)return;
 const wrap=document.createElement('div');wrap.className='intro';
 const child=backgroundMedia(item);wrap.append(child);document.body.append(wrap);
 const end=()=>wrap.remove();wrap.onclick=end;child.addEventListener('error',end);
 child.loop=false;child.onended=end;setTimeout(end,item.kind==='video'?8000:2000);
}
const colors=[['#4fc6ff','#3268e9'],['#57e2bd','#00a09b'],['#ffda74','#f39826'],['#b097ff','#705de1'],['#ff9c94','#e74975'],['#a1b9d2','#506787']];
function icon(item){
 let file=item.icon||state.prefs.iconPack[item.name.toLowerCase()];
 if(!file&&item.glyph&&studioArt[item.glyph])return '<span class="art vector">'+studioArt[item.glyph]+'</span>';
 const tone=item.tone??(item.kind==='folder'?2:item.kind==='audio'?4:item.kind==='image'?3:item.name.length%6);
 const glyph=item.glyph||({folder:'folder',doc:'file',file:'file',audio:'music',image:'image',game:'game',video:'play'})[item.kind];
 const bg=colors[tone]||colors[0];
 return `<span class="art">${file?`<img class="iconPic custom" src="${esc(media(file))}">`:!item.glyph&&!item.path.startsWith('steam:')?`<img class="iconPic" data-path="${esc(item.path)}">`:''}<span class="badge" style="--c1:${bg[0]};--c2:${bg[1]}">${glyph?svg(glyph):esc(item.name.slice(0,1))}</span></span>`;
}
const imgCache=new Map(),recentIcons=new Map();
try{
 const saved=JSON.parse(localStorage.getItem('chengyu-icon-cache')||'[]');
 for(const [path,img] of saved)if(typeof img==='string'&&img.startsWith('data:image/png;base64,'))recentIcons.set(path,img);
}catch{}
let flushIcons;
const iconObserver=new IntersectionObserver(rows=>{
 for(const row of rows){
   if(!row.isIntersecting)continue;
   const img=row.target,path=img.dataset.path;
   iconObserver.unobserve(img);delete img.dataset.path;
   if(!imgCache.has(path)){
     if(imgCache.size>260)imgCache.delete(imgCache.keys().next().value);
     imgCache.set(path,call(state.prefs.appIcon?'appIcon':'icon',path).catch(()=>''));
   }
   imgCache.get(path).then(data=>{
     if(!data||!img.isConnected)return;
     img.src=data;
     if(img.closest('#desktop')&&recentIcons.get(path)!==data&&data.length<70000){
       recentIcons.set(path,data);
       if(recentIcons.size>42)recentIcons.delete(recentIcons.keys().next().value);
       clearTimeout(flushIcons);flushIcons=setTimeout(()=>{try{localStorage.setItem('chengyu-icon-cache',JSON.stringify([...recentIcons]))}catch{}},250);
     }
   });
 }
},{rootMargin:'50px'});
function loadIcons(){
 $$('img[data-path]').forEach(i=>{const src=recentIcons.get(i.dataset.path);if(src)i.src=src;iconObserver.observe(i)});
 $$('.iconPic.custom').forEach(i=>i.onerror=()=>i.remove());
}
function openItem(item){call('open',item.path)}
function bindLaunch(node,fn){
 node.onclick=e=>{if(e.detail===0||(!state.prefs.double&&e.detail===1))fn()};
 node.ondblclick=e=>{e.stopPropagation();if(state.prefs.double)fn()};
}
function menu(x,y,entries){
 menus.innerHTML='<div class="menu"></div>';
 const box=menus.firstChild;
 for(const entry of entries.filter(Boolean)){
   if(entry==='-'){box.append(document.createElement('hr'));continue}
   const [name,fn,ic]=entry, b=document.createElement('button');
   b.innerHTML=(ic?svg(ic):'')+esc(name);
   b.onclick=e=>{e.stopPropagation();menus.replaceChildren();fn(e)};
   box.append(b);
 }
 box.style.left=Math.max(8,Math.min(x,innerWidth-box.offsetWidth-9))+'px';
 box.style.top=Math.max(8,Math.min(y,innerHeight-box.offsetHeight-9))+'px';
}
function popBy(btn,entries){let r=btn.getBoundingClientRect();menu(r.left,r.bottom+7,entries)}
document.addEventListener('pointerdown',e=>{if(!menus.contains(e.target))menus.replaceChildren()},true);
function closeDialog(){over.replaceChildren()}
function dialog(title,html,cls=''){
 menus.replaceChildren();
 over.innerHTML=`<section class="dialog ${cls}" role="dialog" aria-label="${esc(title)}"><h2>${esc(title)}<span class="stretch"></span><button class="round cancel" title="关闭">${svg('close')}</button></h2><div class="dialogBody">${html}</div></section>`;
 $$('.cancel',over).forEach(b=>b.onclick=closeDialog);
 loadIcons();return $('.dialogBody',over);
}
over.onclick=e=>{if(e.target===over)closeDialog()};
function ask(title,value,fn){
 dialog(title,`<input class="field" maxlength="50" value="${esc(value)}"><div class="buttons"><button class="action cancel">取消</button><button class="primary">确定</button></div>`);
 const input=$('.field',over);input.focus();input.select();
 $('.primary',over).onclick=()=>{const v=input.value.trim();if(!v){input.focus();return}closeDialog();fn(v)};
 input.onkeydown=e=>{if(e.key==='Enter'&&!e.isComposing)$('.primary',over).click()};
}
function confirmAction(title,description,fn,action='确定'){
 dialog(title,`<p>${esc(description)}</p><div class="buttons"><button class="action cancel">取消</button><button class="primary">${esc(action)}</button></div>`);
 $('.primary',over).onclick=()=>{closeDialog();fn()};
}
function commit(){save();render()}
function go(index){
 if(!state.pages[index])return;
 const dir=index>=current?1:-1;
 current=index;closeDialog();menus.replaceChildren();render(dir);
}
function render(direction=0){
 canvas?.destroy();canvas=null;
 iconObserver.disconnect();
 const p=page();
 document.body.dataset.view=p.type;
 stage.replaceChildren();stage.classList.remove('enter');
 if(state.prefs.animate&&direction){
   stage.style.setProperty('--dir',(direction*38)+'px');
   stage.style.setProperty('--dir-sign',direction>=0?'1':'-1');
   void stage.offsetWidth;stage.classList.add('enter');
 }
 dock.innerHTML=state.pages.map((it,i)=>`<button data-page="${i}" aria-label="${esc(it.name)}" title="${esc(it.name)}" class="${current===i?'selected':''}"><i></i><span>${svg(it.type)}${esc(it.name)}</span></button>`).join('')+
 `<em></em><button class="addPage" title="新建页面">${svg('plus')}</button>`;
 $$('[data-page]',dock).forEach((b,i)=>{
   b.onclick=()=>go(i);
   b.oncontextmenu=e=>{e.preventDefault();e.stopPropagation();menu(e.clientX,e.clientY,[
     ['重命名页面',()=>ask('重命名页面',state.pages[i].name,v=>{state.pages[i].name=v.slice(0,10);commit()})],
     i>2&&state.pages[i].type==='board'&&['移除页面',()=>confirmAction('移除页面','本页的布局和便签将被移除，原文件不受影响。',()=>{state.pages.splice(i,1);current=0;commit()},'移除')]])};
 });
 $('.selected',dock).scrollIntoView({inline:'nearest',block:'nearest'});
 $('.addPage',dock).onclick=createPage;
 $('#matrixBtn')?.classList.toggle('rail-active',p.type==='matrix');
 paintRail();
 if(p.type==='home')drawHome();
 if(p.type==='game')drawGames();
 if(p.type==='board'){
   canvas=window.mountCanvas(stage,p.data,{save,pick,savePng:d=>call('savePng',d),pasteClipboard:()=>call('pasteClipboard'),pinned:home().groups.flatMap(g=>g.items).slice(0,5),open:openItem,icon,loadIcons,media,toast,menu});
   save();
 }
 if(p.type==='matrix')window.prismEngine?.renderMatrix(stage);
 loadIcons();
 window.prismEngine?.refresh();
}
function createPage(){
 ask('新建画布页','新画布',name=>{state.pages.push({name:name.slice(0,10),type:'board',data:{cards:[]}});save();go(state.pages.length-1)});
}


function drawHome(){
 const p=state.prefs;
 stage.innerHTML=`${backdropHtml(p)}<div class="lane left">${leftStudio(p)}
 ${p.stats?`<section class="glass panel stats">${['CPU','内存','系统盘'].map((name,i)=>`<div class="meter"><div class="gauge"><svg viewBox="0 0 60 60" fill="none" stroke-width="5.5"><circle cx="30" cy="30" r="26" stroke="var(--line)"/><circle cx="30" cy="30" r="26" stroke="${['#2879ee','#12b5a1','#966bee'][i]}" stroke-linecap="round" pathLength="100" stroke-dasharray="0 100"/></svg><strong>—</strong></div>${name}</div>`).join('')}</section>`:''}
 ${p.notes?`<section class="glass panel notes"><h3>${svg('note')}随手记</h3><textarea placeholder="记下一件小事…" maxlength="3000">${esc(state.note)}</textarea></section>`:''}
 ${p.player?`<section class="glass panel player"><button class="record" title="选择本地音乐"></button><div class="stretch">
 <div class="song"><button class="stretch songName" title="选择本地音乐"></button><button class="mini playlist" title="播放列表">${svg('list')}</button></div>
 <input class="track" type="range" min="0" max="1000" value="0" aria-label="播放进度">
 <div class="playbar"><button class="mini prev" title="上一曲">${svg('prev')}</button><button class="round play" title="播放或暂停">${svg('play')}</button><button class="mini next" title="下一曲">${svg('next')}</button></div>
 </div></section>`:''}</div><div class="lane right"><div id="groups"></div>${systemPanel(p)}</div><div id="floats"></div>`;
 mountStudio();clock();updateStats();drawGroups();
 if(p.notes)$('.notes textarea').oninput=e=>{state.note=e.target.value;save()};
 if(p.player){
   window.enhancePlayer?.($('.player'),audio);
   $('.record').onclick=$('.songName').onclick=()=>{
     if(window.turntableSmtcActive?.(audio)){call('smtcControl','toggle').then(()=>setTimeout(()=>pollSmtc?.(),240));return}
     addMusic(true);
   };
   $('.playlist').onclick=playlist;
   $('.play').onclick=()=>{
     if(window.turntableSmtcActive?.(audio)){call('smtcControl','toggle').then(()=>setTimeout(()=>pollSmtc?.(),240));return}
     audio.paused?playMusic(musicIndex):audio.pause();
   };
   $('.prev').onclick=()=>{
     if(window.turntableSmtcActive?.(audio)){call('smtcControl','prev').then(()=>setTimeout(()=>pollSmtc?.(),320));return}
     playMusic(musicIndex-1);
   };
   $('.next').onclick=()=>{
     if(window.turntableSmtcActive?.(audio)){call('smtcControl','next').then(()=>setTimeout(()=>pollSmtc?.(),320));return}
     playMusic(musicIndex+1);
   };
   $('.track').oninput=e=>{if(isFinite(audio.duration))audio.currentTime=audio.duration*e.target.value/1000};
   paintMusic();
   pollSmtc?.();
 }
 refreshMapped();
}
function clock(){
 if(!visible||document.hidden||window.__sleeping)return;
 const el=$('.clock');if(!el)return;
 if(el.classList.contains('timepiece')){updateWatch(el);return}
 const now=new Date(),w=(now.getDay()+6)%7,days='一二三四五六日';
 const time=[now.getHours(),now.getMinutes()].map(n=>String(n).padStart(2,'0')).join(':');
 if(el.dataset.time===time)return;
 el.dataset.time=time;
 el.innerHTML=`<div class="time">${time}</div><div class="date">${now.getMonth()+1}月${now.getDate()}日　星期${days[w]}</div><div class="week">${[...days].map((name,i)=>{
   const d=new Date(now);d.setDate(now.getDate()+i-w);
   return `<div class="${i===w?'today':''}"><small>${name}</small><b>${d.getDate()}</b></div>`;
 }).join('')}</div>`;
}
async function updateStats(){
 if(!visible||document.hidden||window.__sleeping||(!$('.stats')&&!$('#railStatus')))return;
 const s=await call('stats');paintMeters(s);
 $$('.meter').forEach((el,i)=>{
   const n=[s.cpu,s.memory,s.disk][i];
   $('strong',el).innerHTML=n<0?'—':n+'<small>%</small>';
   $('circle:last-child',el).setAttribute('stroke-dasharray',Math.max(n,0)+' 100');
   if(i===2)el.title=`系统盘剩余 ${s.freeGB} GB，共 ${s.totalGB} GB`;
 });
}
function paintMusic(){
 if(!$('.player'))return;
 const item=state.music[musicIndex];
 $('.songName').textContent=item?item.name.replace(/\.[^.]+$/,''):'添加本地音乐';
 $('.songName').title=item?.name||'选择音乐文件';
 $('.player').classList.toggle('playing',!audio.paused);
 $('.play').innerHTML=svg(audio.paused?'play':'pause');
 progress();window.paintTurntable?.(audio,item);
}
function progress(){
 const bar=$('.track');if(!bar)return;
 const n=audio.duration?audio.currentTime/audio.duration:0;
 bar.value=n*1000;bar.style.setProperty('--played',n*100+'%');
}
async function addMusic(play){
 const files=await pick('audio');if(!files.length)return;
 state.music=unique([...state.music,...files]);save();
 if(play)playMusic(state.music.findIndex(i=>i.path===files[0].path));else{paintMusic();playlist()}
}
function playMusic(index){
 const list=state.music;
 if(!list.length)return addMusic(true);
 musicIndex=(index+list.length)%list.length;
 const url=media(list[musicIndex].path);
 if(audio.getAttribute('src')!==url)audio.src=url;
 audio.play().catch(e=>{if(e.name!=='AbortError')toast('音乐无法播放，请检查文件和格式')});
 paintMusic();
}
function playlist(){
 dialog('播放列表',`<button class="action" id="addMusic">${svg('plus')}选择音乐</button><div class="results">${state.music.map((m,i)=>`<div class="row"><button class="pickrow stretch">${svg(i===musicIndex&&!audio.paused?'pause':'play')}<b>${esc(m.name)}</b></button><button class="mini" title="移除">${svg('close')}</button></div>`).join('')}</div>`);
 $('#addMusic').onclick=()=>addMusic(false);
 $$('.results .row').forEach((row,i)=>{
   $('.pickrow',row).onclick=()=>{if(musicIndex===i&&!audio.paused)audio.pause();else playMusic(i);closeDialog()};
   $('.mini',row).onclick=()=>{
     if(i===musicIndex){audio.pause();audio.removeAttribute('src');audio.load();musicIndex=0}
     else if(i<musicIndex)musicIndex--;
     state.music.splice(i,1);save();paintMusic();playlist();
   };
 });
}
audio.onplay=audio.onpause=paintMusic;audio.ontimeupdate=progress;audio.onended=()=>playMusic(musicIndex+1);
function itemsFor(g){
 if(!g.path)return g.items;
 if(g.path==='@desktop')return mappingCache.get('@desktop')||ctx?.desktop||[];
 return mappingCache.get(g.path)||[];
}
function unique(items){return [...new Map(items.map(i=>[i.path.toLowerCase(),i])).values()]}
function tile(item){
 return `<button class="tile" title="${esc(item.name+'\n'+item.path)}">${icon(item)}<span class="caption">${esc(item.name)}</span></button>`;
}
function drawGroups(){
 const lane=$('#groups');if(!lane)return;
 $$('#floats .group').forEach(el=>el.remove());
 const groups=home().groups;
 lane.innerHTML=groups.map((g,i)=>{
   const items=itemsFor(g);
   const expanded=!!g.expanded;
   const shown=expanded?items:items.slice(0,8);
   const header=`<h3 draggable="${!state.prefs.locked}">${svg(g.path?'folder':i===0?'home':i===1?'folder':'board')}<span>${esc(g.name)}</span><span class="stretch"></span>${items.length>8?`<button class="mini moreItems" style="width:auto;padding:0 7px" title="${expanded?'收起到前 8 项':'查看全部 '+items.length+' 项'}">${expanded?'收起':items.length+' '+svg('right')}</button>`:''}
   <button class="mini groupAdd" title="${g.path?'刷新或打开源文件夹':'添加应用 / 文件到此分组'}">${svg(g.path?'folder':'plus')}</button><button class="mini more" title="分组菜单">${svg('dots')}</button></h3>`;
   const sh=g.shape||'rect';
   return `<section class="${sh==='bubbles'?'':'glass '}panel group ${expanded?'is-expanded':''}" data-id="${g.id}" data-shape="${esc(sh)}">${header}${items.length?`<div class="grid">${shown.map(tile).join('')}</div>`:`<button class="addTile">${g.path?'打开源文件夹':'＋ 添加应用或文件'}</button>`}</section>`;
 }).join('')+(!groups.length?'<button class="glass panel create">＋ 新建分组</button>':'');
 if(!groups.length){$('.create').onclick=()=>newGroup();placePanels();return}
 $$('.group',lane).forEach((node,i)=>{
   const g=groups[i], items=itemsFor(g), shown=g.expanded?items:items.slice(0,8);
   $('.groupAdd',node).onclick=e=>{
     if(g.path){
       popBy(e.currentTarget,[
         ['查看全部项目 ('+items.length+')',()=>browse(g),'home'],
         ['打开真实文件夹',()=>call('open',g.path==='@desktop'?ctx.folders.desktop:g.path),'folder'],
         ['立即刷新同步',()=>refreshMapped(true),'refresh']
       ]);
     }else{
       popBy(e.currentTarget,addEntries(g));
     }
   };
   $('.more',node).onclick=e=>popBy(e.currentTarget,groupEntries(g));
   node.oncontextmenu=e=>{e.stopPropagation();e.preventDefault();menu(e.clientX,e.clientY,groupEntries(g))};
   const expand=$('.moreItems',node);
   if(expand)expand.onclick=()=>browse(g);
   $('h3',node).ondblclick=e=>{if(!e.target.closest('button'))browse(g)};
   const empty=$('.addTile',node);if(empty)empty.onclick=()=>$('.groupAdd',node).click();
   bindTiles(node,g,shown);
   $('h3',node).ondragstart=e=>startDrag(e,{group:g});
 });
 placePanels();loadIcons();
 window.prismEngine?.refresh();
}
function bindTiles(node,g,items){
 $$('.tile',node).forEach((b,j)=>{
   const item=items[j];
   bindLaunch(b,()=>openItem(item));
   b.oncontextmenu=e=>{e.stopPropagation();e.preventDefault();menu(e.clientX,e.clientY,itemEntries(item,g))};
   b.draggable=!g.path&&!state.prefs.locked&&node!==$('.dialogBody');
   b.ondragstart=e=>startDrag(e,{source:g,item});
 });
}
function browse(g){
 const arr=itemsFor(g);
 const toolbar=`<div class="row" style="margin-bottom:10px;gap:8px">
  ${arr.length>12?`<div class="searchbox stretch">${svg('search')}<input id="brFilter" class="field" placeholder="筛选此分组中的 ${arr.length} 个项目…" autocomplete="off"></div>`:'<span class="stretch"></span>'}
  ${g.path?`<button class="action" id="brOpenDir" type="button">${svg('folder')}打开源文件夹</button><button class="action" id="brRefresh" type="button">${svg('refresh')}刷新</button>`:`<button class="action" id="brAdd" type="button">${svg('plus')}添加项目</button>`}
 </div>`;
 const body=dialog(g.name+' · '+arr.length,`${toolbar}<div class="grid" id="brGrid">${arr.map(tile).join('')}</div>`,'browse');
 const grid=$('#brGrid',body);
 const paint=list=>{grid.innerHTML=list.map(tile).join('')||'<p class="helptext">没有匹配的项目</p>';bindTiles(grid,g,list);loadIcons()};
 bindTiles(grid,g,arr);
 $('#brFilter',body)?.addEventListener('input',e=>{
   const q=e.target.value.trim().toLowerCase();
   paint(q?arr.filter(it=>it.name.toLowerCase().includes(q)):arr);
 });
 $('#brAdd',body)?.addEventListener('click',()=>search(g));
 $('#brOpenDir',body)?.addEventListener('click',()=>call('open',g.path==='@desktop'?ctx.folders.desktop:g.path));
 $('#brRefresh',body)?.addEventListener('click',async()=>{await refreshMapped(true);browse(g)});
}
function groupEntries(g){
 const sh=g.shape||'rect';
 const setShape=v=>{snapshot();g.shape=v;commit()};
 return [['展开全部',()=>browse(g),'home'],['重命名分组',()=>ask('重命名分组',g.name,v=>{g.name=v;commit()})],
 g.path?['刷新映射',()=>refreshMapped(true),'refresh']:['按名称排序',()=>{g.items.sort((a,b)=>a.name.localeCompare(b.name,'zh-CN'));commit()}],
 !g.path&&['添加应用（全盘搜索）',()=>search(g),'home'],
 !g.path&&['添加本地文件',async()=>addTo(g,await pick('files')),'plus'],
 '-',
 [(sh==='rect'?'✓ ':'')+'形态：标准矩形卡片 (4列)',()=>setShape('rect')],
 [(sh==='bubbles'?'✓ ':'')+'形态：悬浮圆形气泡阵 (无底框)',()=>setShape('bubbles')],
 [(sh==='pill'?'✓ ':'')+'形态：灵动横排胶囊条',()=>setShape('pill')],
 [(sh==='tall'?'✓ ':'')+'形态：精致竖排窄栏 (2列)',()=>setShape('tall')],
 [(sh==='square'?'✓ ':'')+'形态：大图标方阵 (2×2)',()=>setShape('square')],
 '-',
 ['新建分组',()=>newGroup(),'folder'],['移除分组',()=>confirmAction('移除「'+g.name+'」','只移除本软件中的分组，不会删除或移动原文件。',()=>{snapshot();home().groups=home().groups.filter(s=>s!==g);if(state.layout)delete state.layout[g.id];commit();toast('已移除分组，Ctrl + Z 可撤销')},'移除')]];
}
function itemEntries(item,g){
 const movable=g&&!g.path;
 return [['打开',()=>openItem(item),'right'],!item.path.startsWith('@')&&!item.path.startsWith('steam:')&&['打开所在位置',()=>call('locate',item.path),'folder'],
 movable&&['重命名',()=>ask('重命名图标',item.name,v=>{item.name=v;closeDialog();commit()})],
 movable&&['自定义图标',async()=>{const [file]=await pick('image');if(file){item.icon=file.path;closeDialog();commit()}},'image'],
 movable&&item.icon&&['恢复图标',()=>{delete item.icon;closeDialog();commit()}],
 ['添加到其他分组',()=>chooseTarget([item]),'plus'],
 ['放到画布',()=>{go(2);canvas.addItems([item])},'board'],
 item.kind==='app'&&['添加到游戏',()=>{addGames([item]);go(1)},'game'],
 movable&&'-',movable&&['移除图标',()=>{snapshot();g.items.splice(g.items.indexOf(item),1);closeDialog();commit();toast('已移除图标，Ctrl + Z 可撤销')},'close']];
}
function snapshot(){undo=JSON.stringify({groups:home().groups,layout:state.layout||{}})}
function undoLayout(){
 if(!undo){toast('没有可撤销的整理操作');return}
 const snap=JSON.parse(undo);
 home().groups=Array.isArray(snap)?snap:snap.groups;
 if(!Array.isArray(snap)&&snap.layout)state.layout=snap.layout;
 undo=null;commit();toast('已恢复上一次布局');
}
function addTo(g,items){
 if(!items.length)return;
 if(!g||g.path)return chooseTarget(items);
 snapshot();
 const incoming=items.filter(i=>!g.items.some(v=>v.path.toLowerCase()===i.path.toLowerCase())).map(i=>({...i}));
 const count=incoming.length;
 if(count){
   // Prepend newly added items if group already has >=8 items so they appear immediately!
   if(g.items.length>=8)g.items=unique([...incoming,...g.items]);
   else g.items=unique([...g.items,...incoming]);
 }
 save();go(0);
 const target=$('.group[data-id="'+g.id+'"]');
 target?.scrollIntoView({block:'nearest'});
 toast(count?`已添加 ${count} 项到「${g.name}」${g.items.length>8?'（点击标题数字可看全部）':''}`:'分组中已有这些项目');
}
function chooseTarget(items){
 if(!items.length)return;
 const arr=home().groups.filter(g=>!g.path&&!g.auto);
 dialog('添加到分组',arr.map(g=>`<button class="pickrow">${svg('folder')}${esc(g.name)}</button>`).join('')+`<button class="action" id="targetNew">${svg('plus')}新建分组</button>`);
 $$('.pickrow',over).forEach((b,i)=>b.onclick=()=>addTo(arr[i],items));
 $('#targetNew').onclick=()=>newGroup(items);
}
function newGroup(items=[],at=null){
 let chosenShape='rect';
 const shapes=[['rect','标准卡片'],['bubbles','圆形气泡阵'],['pill','灵动胶囊条'],['tall','精致竖栏'],['square','大图方阵']];
 const body=dialog('新建分组（支持自定义形态）',`
  <input class="field" maxlength="50" value="新分组" placeholder="输入分组名称">
  <div class="sectionTitle">选择分组外观形态</div>
  <div class="shape-chips">${shapes.map(([id,lbl])=>`<button type="button" data-gsh="${id}" class="${id===chosenShape?'active':''}">${lbl}</button>`).join('')}</div>
  <div class="buttons"><button class="action cancel">取消</button><button class="primary">确定</button></div>`);
 const input=$('.field',body);input.focus();input.select();
 $$('[data-gsh]',body).forEach(b=>b.onclick=()=>{
  chosenShape=b.dataset.gsh;
  $$('[data-gsh]',body).forEach(x=>x.classList.toggle('active',x===b));
 });
 $('.primary',body).onclick=()=>{
   const name=input.value.trim();if(!name){input.focus();return}
   closeDialog();
   snapshot();
   const g={...group(name,items.map(i=>({...i}))),shape:chosenShape};
   home().groups.unshift(g);
   if(at&&typeof at.x==='number'&&typeof at.y==='number'){
     const pad=Math.min(16,innerWidth*.02), top=12, estW=chosenShape==='tall'?140:chosenShape==='pill'?320:260, estH=140;
     const clamp01=n=>Math.min(1,Math.max(0,n));
     const spanX=Math.max(1,innerWidth-2*pad-estW), spanY=Math.max(1,innerHeight-top-pad-estH);
     state.layout=state.layout||{};
     state.layout[g.id]={x:clamp01((at.x-estW/2-pad)/spanX),y:clamp01((at.y-28-top)/spanY)};
   }
   save();go(0);
 };
 input.onkeydown=e=>{if(e.key==='Enter'&&!e.isComposing)$('.primary',body).click()};
}
async function mapFolder(at=null){
 const [folder]=await pick('folder');if(!folder)return;
 const list=await call('folder',folder.path);
 snapshot();mappingCache.set(folder.path,list);
 const g=group(folder.name,[],folder.path);
 home().groups.unshift(g);
 if(at&&typeof at.x==='number'&&typeof at.y==='number'){
   const pad=Math.min(16,innerWidth*.02), top=12, estW=260, estH=150;
   const clamp01=n=>Math.min(1,Math.max(0,n));
   const spanX=Math.max(1,innerWidth-2*pad-estW), spanY=Math.max(1,innerHeight-top-pad-estH);
   state.layout=state.layout||{};
   state.layout[g.id]={x:clamp01((at.x-estW/2-pad)/spanX),y:clamp01((at.y-28-top)/spanY)};
 }
 save();go(0);
 toast('已映射文件夹'+(at?'（已放到点击位置）':'')+'，将自动刷新');
}
let refreshing=false;
async function refreshMapped(force=false){
 if(!state||refreshing||layoutDraft||!visible||window.__sleeping||page().type!=='home')return;
 refreshing=true;let dirty=false;
 try{
   for(const g of home().groups.filter(g=>g.path)){
     try{
       const arr=await call('folder',g.path);
       if(JSON.stringify(arr)!==JSON.stringify(mappingCache.get(g.path))){mappingCache.set(g.path,arr);dirty=true}
       if(force)toast('已刷新文件夹');
     }catch(e){if(force)toast(e.message)}
   }
   if(dirty&&!dragInfo&&!layoutDraft)drawGroups();
 }finally{refreshing=false}
}
async function organize(){
 ctx.desktop=await call('desktop');
 mappingCache.set('@desktop',ctx.desktop.slice());
 const defs=[
   ['app','桌面应用',i=>i.kind==='app'],
   ['folder','桌面文件夹',i=>i.kind==='folder'],
   ['doc','文档资料',i=>i.kind==='doc'],
   ['media','图片与音视频',i=>['image','video','audio'].includes(i.kind)],
   ['file','压缩包与其他文件',i=>i.kind==='file']
 ];
 const cats=defs.map(([id,name,pred])=>({id,name,items:ctx.desktop.filter(pred)})).filter(c=>c.items.length);
 if(!cats.length){toast('真实桌面暂无可整理的文件');return}
 const body=dialog('一键分类整理 Windows 桌面',`
  <p>扫描到你真实桌面上共有 <b>${ctx.desktop.length}</b> 个项目。勾选你想生成独立分组的类别（<b>不会移动或删除原始文件</b>，随时可 Ctrl + Z 撤销）：</p>
  <div class="org-list">${cats.map((c,i)=>`<label class="org-row"><input type="checkbox" data-oi="${i}" checked><span class="stretch"><b>${esc(c.name)}</b><small>${esc(c.items.slice(0,4).map(x=>x.name).join('、'))}${c.items.length>4?' 等':''}</small></span><span class="org-cnt">${c.items.length} 项</span></label>`).join('')}</div>
  <div class="buttons"><button class="action cancel">取消</button><button class="primary" id="orgRun">生成所选分组</button></div>`);
 $('#orgRun',body).onclick=()=>{
   const picked=$$('[data-oi]:checked',body).map(cb=>cats[Number(cb.dataset.oi)]);
   if(!picked.length){toast('请至少勾选一个分类');return}
   closeDialog();
   snapshot();
   const created=picked.map(c=>({...group(c.name,c.items.map(x=>({...x}))),auto:true}));
   home().groups=[...created,...home().groups.filter(g=>!g.auto)];
   save();go(0);
   toast(`已生成 ${created.length} 个分类分组，按 Ctrl + Z 可撤销`);
 };
}


function games(){
 const arr=unique([...steam,...state.manual]).filter(i=>!state.hidden.includes(i.path)).map(i=>({...i,...state.gameEdits[i.path]}));
 const rank=i=>state.order.indexOf(i.path)===-1?99999:state.order.indexOf(i.path);
 return arr.sort((a,b)=>rank(a)-rank(b));
}
function addGames(items){
 if(!items.length)return;
 state.manual=unique([...state.manual,...items.map(i=>({...i,name:i.name.replace(/\.exe$/i,'')}))]);
 state.hidden=state.hidden.filter(p=>!items.some(i=>p===i.path));save();
 if(page().type==='game'){drawGames();loadIcons()}
}
async function refreshGames(){
 steam=await call('games');
 if(page().type==='game'){drawGames();loadIcons()}
}
function drawGames(){
 const arr=games();
 stage.innerHTML=`<section class="glass gameSpace ${arr.length<=2?'compactGames':''}"><div class="gameHead"><h2>游戏库</h2><small>${arr.length} 项</small><span class="stretch"></span>
 ${state.hidden.length?'<button class="action" id="restore">显示已隐藏项</button>':''}
 <button class="action" id="sync" title="刷新 Steam">${svg('refresh')}<span>刷新 Steam</span></button>
 <button class="primary gameAdd">${svg('plus')}添加游戏</button></div>
 <div class="gameGrid">${arr.map((it,i)=>`<button class="gameCard ${it.cover?'':'noCover'}" draggable="${!state.prefs.locked}" data-g="${i}" title="${esc(it.name)}">${icon(it)}${it.cover?`<img src="${esc(media(it.cover))}">`:''}
 <span class="legend">${svg('play')}<b>${esc(it.name)}</b></span></button>`).join('')}
 ${arr.length===2?'':'<button class="gameCard newGame gameAdd">'+svg('plus')+'添加游戏</button>'}</div></section>`;
 $('#sync').onclick=async()=>{await refreshGames();toast(`识别到 ${steam.length} 个 Steam 条目`)};
 if($('#restore'))$('#restore').onclick=()=>{state.hidden=[];commit()};
 $$('.gameAdd').forEach(b=>b.onclick=async()=>addGames(await pick('files')));
 $$('[data-g]').forEach((b,i)=>{
   const it=arr[i];
   const patch=obj=>{state.gameEdits[it.path]={...state.gameEdits[it.path],...obj};commit()};
   bindLaunch(b,()=>openItem(it));
   const cover=$(':scope > img',b);
   if(cover)cover.onerror=()=>{cover.remove();b.classList.add('noCover')};
   b.oncontextmenu=e=>{
     e.preventDefault();e.stopPropagation();
     menu(e.clientX,e.clientY,[
       ['启动',()=>openItem(it),'play'],
       ['更换竖版封面',async()=>{const [file]=await pick('image');if(file){patch({cover:file.path});toast('已更换竖版封面')}},'image'],
       ['更换底部横图',async()=>{const [file]=await pick('image');if(file){patch({hero:file.path});toast('已更换底部横图')}},'image'],
       ['重命名',()=>ask('重命名游戏',it.name,v=>patch({name:v}))],
       state.gameEdits[it.path]&&['还原名称和封面',()=>{delete state.gameEdits[it.path];commit()}],
       ['添加到桌面',()=>chooseTarget([it]),'home'],'-',
       [it.path.startsWith('steam:')?'隐藏游戏':'移除游戏',()=>{
         if(it.path.startsWith('steam:'))state.hidden.push(it.path);
         else{state.manual=state.manual.filter(f=>f.path!==it.path);delete state.gameEdits[it.path]}
         commit();
       },'close']
     ]);
   };
   b.ondragstart=e=>startDrag(e,{game:it});
 });
 window.polishGallery?.(stage,arr);
}
// Safe recursive-descent math expression evaluator (no eval/Function)
function evalMath(raw){
 const s=String(raw||'').trim().replace(/[×xX]/g,'*').replace(/÷/g,'/').replace(/（/g,'(').replace(/）/g,')').replace(/，/g,',');
 if(!s||s.length>80||!/[+\-*/%^()]|\b(sqrt|abs|round|sin|cos|pi)\b/i.test(s))return null;
 if(!/^[0-9a-zA-Z.+\-*/%^(),\s]+$/.test(s))return null;
 const tokens=s.match(/\d+(?:\.\d+)?|[a-zA-Z]+|[+\-*/%^()]/g);
 if(!tokens||tokens.join('')!==s.replace(/\s+/g,''))return null;
 let pos=0;
 const peek=()=>tokens[pos], take=()=>tokens[pos++];
 function expr(){
  let val=term();
  while(peek()==='+'||peek()==='-'){const op=take(),rhs=term();val=op==='+'?val+rhs:val-rhs}
  return val;
 }
 function term(){
  let val=power();
  while(peek()==='*'||peek()==='/'||peek()==='%'){const op=take(),rhs=power();val=op==='*'?val*rhs:op==='/'?val/rhs:val%rhs}
  return val;
 }
 function power(){
  let val=unary();
  if(peek()==='^'){take();val=Math.pow(val,power())}
  return val;
 }
 function unary(){
  if(peek()==='-'){take();return -unary()}
  if(peek()==='+'){take();return unary()}
  return atom();
 }
 function atom(){
  const t=peek();
  if(t===undefined)throw Error('eof');
  if(t==='('){take();const v=expr();if(take()!==')')throw Error('paren');return v}
  if(/^\d/.test(t)){take();return Number(t)}
  const fn=take().toLowerCase();
  if(fn==='pi')return Math.PI;
  if(fn==='e')return Math.E;
  if(take()!=='(')throw Error('fn');
  const arg=expr();
  if(take()!==')')throw Error('fn');
  if(fn==='sqrt')return Math.sqrt(arg);
  if(fn==='abs')return Math.abs(arg);
  if(fn==='round')return Math.round(arg);
  if(fn==='sin')return Math.sin(arg);
  if(fn==='cos')return Math.cos(arg);
  throw Error('unknown');
 }
 try{
  const out=expr();
  if(pos!==tokens.length||!Number.isFinite(out))return null;
  const text=Number.isInteger(out)?String(out):String(Number(out.toFixed(6)));
  return text;
 }catch{return null}
}
function parseDirectUrl(raw){
 const s=String(raw||'').trim();
 if(!s||/\s/.test(s))return null;
 if(/^https?:\/\/[^\s/$.?#].[^\s]*$/i.test(s))return s;
 if(/^[a-z0-9-]+(\.[a-z0-9-]+)+(\/[^\s]*)?$/i.test(s)&&/\.(com|cn|net|org|io|dev|ai|tv|cc|app|me|co|gg|edu|gov)(\/|$)/i.test(s))return 'https://'+s;
 return null;
}
function search(target=null,selectedItem=null){
 const picking=!!(target||selectedItem);
 const body=dialog(selectedItem?'选择应用或文件（支持全盘浏览）':target?'添加到「'+target.name+'」':'极速搜索 · 应用 / 文件 / 计算 / 网页',`
  <div class="row" style="gap:8px">
   <div class="searchbox stretch">${svg('search')}<input class="field" placeholder="${picking?'搜索 C/D/E 盘已安装应用、桌面文件或工具…':'输入应用名、算式如 1920/1.5、网址或搜索词…'}" autocomplete="off"></div>
   ${picking?`<button class="action search-browse" id="srBrowseFile" type="button" title="直接从 D盘 / E盘 等任意目录选择程序或文件">${svg('folder')}浏览本地</button>`:''}
  </div>
  ${picking?`<div class="search-tabs"><button type="button" data-scat="all" class="active">全部</button><button type="button" data-scat="app">已安装应用</button><button type="button" data-scat="desktop">真实桌面</button><button type="button" data-scat="tool">系统工具</button></div>`:''}
  <div class="results"></div>`,'find');
 const input=$('input',body), results=$('.results',body);
 let currentRow=0, matches=[], cat='all';
 if($('#srBrowseFile',body)){
   $('#srBrowseFile',body).onclick=async()=>{
     const files=await pick('files');
     if(!files||!files.length)return;
     closeDialog();
     if(selectedItem)selectedItem(files[0]);
     else if(target)addTo(target,files);
   };
 }
 $$('[data-scat]',body).forEach(btn=>btn.onclick=()=>{
   cat=btn.dataset.scat;
   $$('[data-scat]',body).forEach(b=>b.classList.toggle('active',b===btn));
   update();
 });
 function selectRow(i){
   const rows=$$('.pickrow',results);
   if(!rows.length)return;
   currentRow=(i+rows.length)%rows.length;
   rows.forEach((el,j)=>el.classList.toggle('current',j===currentRow));rows[currentRow].scrollIntoView({block:'nearest'});
 }
 async function choose(it){
   if(!it)return;
   if(it._calc){await call('copyText',it._calc);closeDialog();toast('计算结果已复制：'+it._calc);return}
   if(it._url){closeDialog();call('openUrl',it._url);return}
   if(selectedItem){closeDialog();selectedItem(it);return}
   if(target)addTo(target,[it]);else{closeDialog();openItem(it)}
 }
 function update(){
   const raw=input.value.trim();
   const words=raw.toLowerCase().split(/\s+/);
   const pool=cat==='app'?unique([...startApps,...games(),...ctx.desktop.filter(i=>i.kind==='app')])
     :cat==='desktop'?unique([...ctx.desktop])
     :cat==='tool'?toolItems()
     :unique([...startApps,...ctx.desktop,...games(),...toolItems(),...home().groups.flatMap(g=>itemsFor(g))]);
   const fileMatches=pool.filter(it=>words.every(w=>it.name.toLowerCase().includes(w))).sort((a,b)=>{
     const score=it=>it.name.toLowerCase().indexOf(words[0])*10+(it.kind==='app'?0:1);
     return score(a)-score(b);
   }).slice(0,140);
   matches=[];
   if(!target&&!selectedItem&&raw){
     const calcVal=evalMath(raw);
     if(calcVal!==null)matches.push({_calc:calcVal,name:'= '+calcVal,sub:'即时计算结果 · 按 Enter 复制到剪贴板'});
     const directUrl=parseDirectUrl(raw);
     if(directUrl)matches.push({_url:directUrl,name:'在浏览器打开 '+directUrl,sub:'直达网址'});
   }
   matches.push(...fileMatches);
   if(!target&&!selectedItem&&raw){
     matches.push({_url:'https://www.baidu.com/s?wd='+encodeURIComponent(raw),name:'百度搜索「'+raw+'」',sub:'使用默认浏览器网页搜索'});
     matches.push({_url:'https://search.bilibili.com/all?keyword='+encodeURIComponent(raw),name:'B站搜索「'+raw+'」',sub:'在哔哩哔哩搜索视频与教程'});
   }
   results.innerHTML=matches.map(it=>{
     if(it._calc)return `<button class="pickrow calc-row"><span class="art vector">${studioArt.calc}</span><div class="stretch"><b>${esc(it.name)}</b><small>${esc(it.sub)}</small></div>${svg('check')}</button>`;
     if(it._url)return `<button class="pickrow web-row"><span class="art"><span class="badge" style="--c1:#38bdf8;--c2:#2563eb">${svg('search')}</span></span><div class="stretch"><b>${esc(it.name)}</b><small>${esc(it.sub)}</small></div>${svg('diagonal')}</button>`;
     return `<button class="pickrow">${icon(it)}<div class="stretch"><b>${esc(it.name)}</b><small>${esc(it.path.startsWith('@')?'Windows 系统工具':it.path)}</small></div>${svg(target?'plus':'right')}</button>`;
   }).join('')||'<p class="helptext">没有找到匹配项，可从“添加”菜单选择本地文件。</p>';
   $$('.pickrow',results).forEach((b,i)=>{
     b.onclick=()=>choose(matches[i]);
     if(!matches[i]._calc&&!matches[i]._url)b.oncontextmenu=e=>{e.preventDefault();menu(e.clientX,e.clientY,itemEntries(matches[i]))};
   });
   selectRow(0);loadIcons();
 }
 input.oninput=update;
 input.onkeydown=e=>{
   if(e.isComposing)return;
   if(e.key==='Enter'){e.preventDefault();choose(matches[currentRow])}
   if(['ArrowUp','ArrowDown'].includes(e.key)){e.preventDefault();selectRow(currentRow+(e.key==='ArrowDown'?1:-1))}
 };
 input.focus();update();
 Promise.all([call('desktop'),call('apps')]).then(([d,a])=>{ctx.desktop=d;startApps=a;if(body.isConnected)update()});
}
function addEntries(g){
 return [
   [g?'从应用列表添加':'选择应用',()=>search(g||firstGroup()),'home'],
   ['添加文件',async()=>addTo(g,await pick('files')),'file'],
   ['添加文件夹',async()=>addTo(g,await pick('folder')),'folder'],
   !g&&'-',
   !g&&['新建自由贴纸（图片 / 动图）',()=>createFreeSticker(),'image'],
   !g&&['新建悬浮单图标（圆形气泡）',()=>createFreeBubble(),'plus'],
   !g&&['新建多形态分组',()=>newGroup(),'folder'],
   !g&&['映射文件夹',()=>mapFolder(),'folder'],
   !g&&['管理小组件',()=>settings(1),'stat'],
   !g&&['一键整理桌面',organize,'magic']
 ];
}
function firstGroup(){
 const arr=home().groups.find(g=>!g.path&&!g.auto);
 if(arr)return arr;
 const g=group('常用应用');home().groups.unshift(g);save();return g;
}
function desktopEntries(at=null){
 const isLive=state.prefs.wall==='live';
 const liveLabel=ctx.liveWallpaper?.engine||'Wallpaper Engine';
 return [
   ['搜索应用与文件',()=>search(),'search'],
   ['一键整理桌面',organize,'magic'],
   ['映射文件夹'+(at?'（在此位置）':''),()=>mapFolder(at),'folder'],
   ['新建分组'+(at?'（在此位置）':''),()=>newGroup([],at),'plus'],
   ['新建自由贴纸（自定义图片/动图）',()=>createFreeSticker(at),'image'],
   ['新建悬浮单图标（圆形气泡）',()=>createFreeBubble(at),'home'],
   undo&&['撤销上一步',undoLayout],
   '-',
   [isLive?'切回内置壁纸（樱风来信）':'透明叠加动态壁纸（'+liveLabel+'）',()=>{
     state.prefs.wall=isLive?'sakura':'live';
     state.prefs.wallPicked=true;
     save();wallpaper();
     toast(isLive?'已切回内置壁纸':'已开启透明叠加模式，布局直接铺在动态壁纸上方');
   },'image'],
   ['调整桌面布局',editLayout,'move'],
   ['只看壁纸',()=>zen(true),'image'],
   ['个性化设置',()=>settings(),'tune'],
   ['快捷键与帮助',()=>settings(3),'help'],
   '-',
   ['置于其他窗口下方',()=>call('lower'),'down'],
   ['隐藏到托盘',()=>call('hide'),'minus'],
   ['退出澄屿桌面',()=>call('quit'),'close']
 ];
}
function startDrag(e,info){
 if(state.prefs.locked){e.preventDefault();return}
 dragInfo=info;e.dataTransfer.effectAllowed='move';e.dataTransfer.setData('text/plain','Chengyu');
 const el=e.currentTarget;
 requestAnimationFrame(()=>{if(dragInfo)el.classList.add('dragging')});
}
function clearDrag(){
 $$('.dragging,.hit').forEach(el=>el.classList.remove('dragging','hit'));$('#dropzone').classList.remove('show');
}
function reorder(arr,src,dst){
 if(!src||src===dst||!arr.includes(src))return;
 const pos=arr.indexOf(dst);
 arr.splice(arr.indexOf(src),1);arr.splice(pos===-1?arr.length:pos,0,src);
}
let lastDrag;
document.ondragover=e=>{
 e.preventDefault();
 if(over.firstChild)return;
 const el=e.target.closest('.tile,.group,[data-g],[data-scene]');
 $$('.hit').forEach(n=>n.classList.remove('hit'));
 if(dragInfo){if(el)el.classList.add('hit');e.dataTransfer.dropEffect='move'}
 else if(e.dataTransfer.types.includes('Files')){
   e.dataTransfer.dropEffect='copy';$('#dropzone').classList.toggle('show',!el);el?.classList.add('hit');
   clearTimeout(lastDrag);lastDrag=setTimeout(clearDrag,250);
 }
};
document.ondragend=()=>{clearDrag();dragInfo=null};
document.ondrop=async e=>{
 e.preventDefault();clearDrag();
 if(layoutDraft||over.firstChild)return;
 const d=dragInfo;dragInfo=null;
 const groups=home().groups;
 const g=groups.find(g=>g.id===e.target.closest('.group')?.dataset.id);
 const to=e.target.closest('[data-g]');
 const toScene=e.target.closest('[data-scene]');
 if(!d){
   if(document.body.classList.contains('zen'))zen(false);
   const files=[...e.dataTransfer.files];
   if(!files.length)return;
   const items=await call('drop','',files);
   if(!items.length){toast('未能读取拖入的文件，请用添加菜单选择');return}
   if(canvas)return canvas.addItems(items,e.clientX,e.clientY);
   if(page().type==='game'){
     if(toScene&&items[0].kind==='image'){
       const k=games()[Number(toScene.dataset.scene)].path;
       state.gameEdits[k]={...state.gameEdits[k],hero:items[0].path};commit();toast('已更换底部横图');
     }else if(to&&items[0].kind==='image'){
       const k=games()[Number(to.dataset.g)].path;
       state.gameEdits[k]={...state.gameEdits[k],cover:items[0].path};commit();toast('已更换竖版封面');
     }else addGames(items);
   }else addTo(g||firstGroup(),items);
   return;
 }
 if(d.game&&to){
   const arr=games().map(i=>i.path);reorder(arr,d.game.path,arr[Number(to.dataset.g)]);state.order=arr;commit();
 }
 if(!g)return;
 if(d.group){snapshot();reorder(groups,d.group,g);commit();return}
 if(!d.item||g.path)return;
 const target=g.items[$$('.tile',e.target.closest('.group')).indexOf(e.target.closest('.tile'))];
 snapshot();
 if(g===d.source)reorder(g.items,d.item,target);
 else{
   d.source.items.splice(d.source.items.indexOf(d.item),1);
   g.items.splice(target?g.items.indexOf(target):g.items.length,0,d.item);g.items=unique(g.items);
 }
 save();drawGroups();
};


const themePresets=[
 {id:'sakura-day',name:'樱花晴空',desc:'通透浅色 · 环抱曲面',patch:{theme:'light',wall:'sakura',alpha:22,blur:8,radius:13,curve:78,tilt:85,prismGlow:true,petals:true,iconFilter:'normal',backdropType:true,backdropStyle:'hollow',backdropPos:'right'}},
 {id:'cyber-night',name:'赛博暗夜',desc:'深邃黑曜 · 霓虹棱镜',patch:{theme:'dark',wall:'sakura',alpha:26,blur:9,radius:13,curve:86,tilt:92,prismGlow:true,petals:true,iconFilter:'holo',iconFilterStrength:88,iconFilterShine:82,iconFilterKeepColor:38,backdropType:true,backdropStyle:'prism',backdropPos:'right'}},
 {id:'coast-breeze',name:'晴日海岸',desc:'清新海风 · 晶面玻璃',patch:{theme:'light',wall:'coast',alpha:24,blur:9,radius:15,curve:68,tilt:76,prismGlow:true,petals:false,iconFilter:'crystal',iconFilterStrength:80,iconFilterShine:75,iconFilterKeepColor:50,backdropType:true,backdropStyle:'solid',backdropPos:'bottom'}},
 {id:'minimal-focus',name:'极简办公',desc:'柔和微曲 · 零干扰',patch:{theme:'light',wall:'coast',alpha:34,blur:10,radius:12,curve:44,tilt:55,prismGlow:true,petals:false,iconFilter:'morandi',iconFilterStrength:65,iconFilterShine:60,iconFilterKeepColor:55,backdropType:false}}
];
function applyThemePatch(patch){
 const keepLive=state.prefs.wall==='live';
 Object.assign(state.prefs,patch);
 if(keepLive)state.prefs.wall='live';
 save();appearance();wallpaper();setPetals();if(!canvas)render();
}
async function applyDesktopSync(enable){
 const groups=home().groups;
 const idx=groups.findIndex(g=>g.desktopSync||g.path==='@desktop'||(ctx.folders?.desktop&&g.path&&g.path.toLowerCase()===ctx.folders.desktop.toLowerCase()));
 if(enable){
   const list=await call('folder','@desktop').catch(()=>ctx.desktop||[]);
   mappingCache.set('@desktop',list);
   if(idx<0){
     groups.unshift({...group('我的桌面',[],'@desktop'),desktopSync:true});
   }else{
     groups[idx].path='@desktop';groups[idx].desktopSync=true;
   }
 }else if(idx>=0&&groups[idx].desktopSync){
   groups.splice(idx,1);
 }
 save();if(page().type==='home')drawGroups();
}
function settings(tab=0){
 const p=state.prefs;
 const names=['壁纸与主题','桌面组件','图标与操作','使用帮助'];
 const line=(name,control)=>`<label class="line">${name}${control}</label>`;
 const toggle=(name,key)=>line(name,`<input type="checkbox" data-pref="${key}" ${p[key]?'checked':''}>`);
 const range=(name,key,min,max)=>line(name,`<input type="range" min="${min}" max="${max}" data-pref="${key}" value="${p[key]}">`);
 const action=(id,text)=>`<button class="action" id="${id}">${text}</button>`;
 let content='';
 if(tab===0){
 const lw=ctx.liveWallpaper||{};
 const isLive=p.wall==='live';
 content=`<div class="sectionTitle">动态壁纸穿透（Steam Wallpaper Engine / Lively）</div>
 <div class="live-wall-card ${isLive?'active':''}">
  <div class="lw-top">
   <span class="lw-dot ${lw.running?'on':''}"></span>
   <div class="stretch">
    <b>${lw.running?`已检测到 ${esc(lw.engine||'Wallpaper Engine')} 正在运行`:'透明叠加底层动态壁纸'}</b>
    <small>${isLive?'当前已开启透明穿透：桌面布局直接浮于动态壁纸上方（支持视频 / 场景 / 网页 / 3D / 音频响应）':'开启后本软件背景变为真透明，让 Steam Wallpaper Engine / Lively / 系统壁纸直接在布局后方运行'}</small>
   </div>
   <button type="button" class="${isLive?'primary':'action'}" id="toggleLiveWall">${isLive?'已开启 ✓':'一键透明叠加'}</button>
  </div>
  <div class="lw-actions">
   ${toggle('空白处鼠标交互透传给动态壁纸','livePassThrough')}
   <div class="row" style="gap:6px;margin-top:4px">
    ${!lw.running?`<button type="button" class="action" id="launchWE">${svg('play')}${lw.canLaunch?'启动 Wallpaper Engine':'打开 Steam Wallpaper Engine'}</button>`:''}
    <button type="button" class="action" id="refreshLW">${svg('refresh')}重新检测</button>
   </div>
  </div>
 </div>
 <div class="sectionTitle">桌面壁纸</div><div class="walls walls-5">
 <button data-wall="live"><div class="live-thumb">${svg('screen')}<small>LIVE</small></div><span>动态壁纸穿透</span></button>
 <button data-wall="sakura"><img src="sakura.png"><span>樱风来信</span></button>
 <button data-wall="coast"><img src="coast.png"><span>晴日海岸</span></button>
 <button data-wall="system">${ctx.wallpaper?`<img src="${esc(media(ctx.wallpaper))}">`:svg('screen')}<span>系统壁纸</span></button>
 <button data-wall="custom">${p.custom&&p.custom.kind==='image'?`<img src="${esc(media(p.custom.path))}">`:svg('plus')}<span>图片或视频</span></button></div>
 <div class="sectionTitle">一键主题预设</div>
 <div class="theme-presets">${themePresets.map(t=>`<button type="button" data-preset="${t.id}"><b>${t.name}</b><small>${t.desc}</small></button>`).join('')}</div>
 <div class="row" style="margin-bottom:12px">${action('exportTheme','导出当前主题 (.cytheme)')}${action('importTheme','导入主题方案')}</div>
 ${line('玻璃主题',`<select id="theme"><option value="light">晴空浅色</option><option value="dark">深海暗色</option></select>`)}
 <div class="sectionTitle">棱镜曲面与 3D 动效</div>
 ${range('曲面屏弧度','curve',0,100)}${range('鼠标 3D 倾斜强度','tilt',0,100)}
 ${toggle('棱镜色散与光效','prismGlow')}
 <div class="sectionTitle">光学玻璃材质</div>
 ${range('面板不透明度','alpha',10,96)}${range('背景模糊','blur',0,32)}${range('面板圆角','radius',4,36)}
 ${toggle('樱花飘落','petals')}
 ${line('启动画面',`<span class="row">${p.intro?action('clearIntro','清除'):''}${action('intro',p.intro?'更换':'选择图片或视频')}</span>`)}
 <div class="helptext">开启动态壁纸穿透后，双击空白处可隐藏所有组件纯享壁纸；如觉得文字在亮色动态壁纸上不够清晰，可微调「面板不透明度」或切换深海暗色主题。</div>`;
 }
 if(tab===1)content=`${toggle('时钟','clock')}${toggle('日历与待办','calendar')}${toggle('快捷启动','shortcuts')}${toggle('活跃窗口列表','windows')}${toggle('桌面贴纸','stickers')}${toggle('控制中心','controls')}${toggle('系统状态','stats')}${toggle('随手记','notes')}${toggle('本地音乐 / 全局黑胶播放器','player')}
 <div class="sectionTitle">背景科技艺术字</div>
 ${toggle('显示背景艺术字','backdropType')}
 ${line('艺术字风格',`<select id="backdropStyle"><option value="hollow">镂空描边</option><option value="prism">棱镜渐变</option><option value="solid">极简半透</option></select>`)}
 ${line('艺术字位置',`<select id="backdropPos"><option value="right">右翼景深</option><option value="bottom">底居中宽幅</option><option value="top">顶居中视野</option></select>`)}
 ${line('主文案（留空显示星期）',`<input id="backdropText" class="field" style="width:52%" maxlength="24" placeholder="自动显示 SUNDAY / MONDAY…" value="${esc(p.backdropText||'')}">`)}
 ${line('副文案（留空显示默认）',`<input id="backdropSub" class="field" style="width:52%" maxlength="36" placeholder="CHENGYU PRISM · 4.0" value="${esc(p.backdropSub||'')}">`)}
 <div class="sectionTitle">系统与桌面集成</div>
 ${toggle('独立悬浮左侧任务栏（全屏 / 最大化窗口也在左侧显示）','floatingRail')}
 ${toggle('自动隐藏左侧任务栏（鼠标移到屏幕左边缘自动滑出）','railAutoHide')}
 ${toggle('隐藏 Windows 原生任务栏（退出或暂隐时自动恢复）','hideSystemTaskbar')}
 ${toggle('实时同步真实桌面文件夹（我的桌面分组）','syncDesktop')}
 ${toggle('隐藏原系统桌面图标（退出自动恢复）','hideSystemIcons')}
 ${line('开机自动启动澄屿桌面',`<input type="checkbox" id="autoStartToggle" ${ctx.autoStart?'checked':''}>`)}
 ${toggle('全屏游戏 / 观影时自动静默休眠','autoSleep')}
 ${line('显示器',`<select id="monitor">${ctx.screens.map(s=>`<option value="${esc(s.id)}">${esc(s.label)}</option>`).join('')}</select>`)}
 ${line('运行模式',action('winmode',ctx.full?'切换到独立小窗':'嵌入系统桌面层'))}
 ${line('分类整理 Windows 桌面',action('arrange','一键整理'))}
 ${line('恢复初始设置与常用分组',action('reset','恢复默认'))}
 <div class="helptext">布局和播放列表仅保存在本机。开启「实时同步真实桌面」后，保存到桌面的新文件会自动显示。</div>`;
 if(tab===2){
 const filterPresets=[['normal','原色质感'],['crystal','晶面玻璃'],['holo','镭射全息'],['cyber','赛博霓虹'],['ceramic','磨砂白瓷'],['chrome','暗夜镀铬'],['morandi','莫兰迪柔雾'],['mono','极简银灰']];
 const sampleIcons=unique([...home().groups.flatMap(g=>itemsFor(g)),...toolItems()]).slice(0,5);
 const fRange=(name,key)=>`<label class="line">${name}<span class="row" style="width:54%;justify-content:flex-end"><input type="range" style="flex:1" min="0" max="100" data-pref="${key}" value="${p[key]??75}"><span class="slider-val" data-val="${key}">${((p[key]??75)/100).toFixed(2)}</span></span></label>`;
 content=`${range('图标大小','scale',72,122)}
 <div class="sectionTitle">图标滤镜工坊</div>
 <div class="filter-studio">
   <div class="filter-preview">${sampleIcons.map(it=>icon(it)).join('')}</div>
   <div class="filter-chips">${filterPresets.map(([id,label])=>`<button type="button" data-filter="${id}" class="${(p.iconFilter||'normal')===id?'active':''}">${label}</button>`).join('')}</div>
   ${fRange('强度','iconFilterStrength')}${fRange('闪耀度','iconFilterShine')}${fRange('保留原色','iconFilterKeepColor')}
 </div>
 ${toggle('显示图标名称','labels')}${toggle('优先使用应用原图标','appIcon')}${toggle('统一白色图标底板','uniform')}
 ${line('图标包 · '+Object.keys(p.iconPack).length+' 个',`<span class="row">${Object.keys(p.iconPack).length?action('clearPack','清除'):''}${action('pack','导入文件夹')}</span>`)}
 <div class="helptext">将 PNG、ICO 等图片命名为对应的应用名，例如「微信.png」。也可右键单个图标单独设置。</div>
 ${toggle('双击打开应用和文件','double')}${toggle('锁定图标和分组顺序','locked')}${toggle('空白处滚轮翻页','scroll')}${toggle('页面切换与 3D 动效','animate')}`;
 }
 if(tab===3)content=`<div class="helptext"><b>澄屿桌面 4.0 · 棱镜空间完全体</b>　3D 曲面桌面 · 全局黑胶媒体 · 矢量画布白板</div>
 ${line('隐藏或唤回桌面',ctx.hotkey?'<kbd>Ctrl + Alt + 空格</kbd>':'全局热键被占用，可用托盘图标')}
 ${line('极速搜索 / 计算器 / 直达网页','<kbd>Ctrl + K</kbd>')}${line('切换 3D 棱镜格子','<kbd>Ctrl + M</kbd>')}
 ${line('画布粘贴剪贴板截图 / 文字','<kbd>Ctrl + V</kbd>')}
 ${line('隐藏或恢复所有面板','双击空白处')}
 ${line('切换页面','<kbd>← / →</kbd>')}${line('撤销上一步操作','<kbd>Ctrl + Z</kbd>')}
 <div class="helptext">左下角黑胶唱片已自动联动 Windows 全局播放（网易云、QQ音乐、汽水音乐、Spotify、浏览器音视频），同步封面歌名并支持切歌控制。<br><br>画布支持 Ctrl + V 直接粘贴截图、卡片箭头连线、矢量白纸手绘、局部橡皮擦、文本框以及一键全屏专注绘制。</div>`;
 over.innerHTML=`<section class="dialog settings" role="dialog" aria-label="个性化设置"><aside class="side"><h2>个性化设置</h2>
 ${names.map((name,i)=>`<button class="${tab===i?'active':''}">${svg(['image','home','tune','help'][i])}${name}</button>`).join('')}
 <span class="stretch"></span><small>澄屿桌面　4.0</small></aside>
 <article><h2>${names[tab]}<span class="stretch"></span><button class="round cancel" title="关闭">${svg('close')}</button></h2>${content}</article></section>`;
 $$('.side button').forEach((b,i)=>b.onclick=()=>settings(i));
 $('.cancel',over).onclick=closeDialog;
 loadIcons();
 $$('[data-pref]').forEach(input=>input.oninput=()=>{
   const k=input.dataset.pref;p[k]=input.type==='checkbox'?input.checked:Number(input.value);
   const readout=$(`[data-val="${k}"]`,over);
   if(readout)readout.textContent=(p[k]/100).toFixed(2);
   save();appearance();
   if(k==='petals'||k==='animate')setPetals();
   if(k==='hideSystemIcons')call('hideIcons',p[k]?'1':'0');
   if(k==='floatingRail'||k==='hideSystemTaskbar'||k==='railAutoHide')syncRailConfig?.();
   if(k==='syncDesktop')applyDesktopSync(p[k]);
   if(k==='autoSleep')call('autoSleep',p[k]?'1':'0');
   if(k==='appIcon'){imgCache.clear();recentIcons.clear();localStorage.removeItem('chengyu-icon-cache');render()}
   if(['clock','stats','notes','player','locked','calendar','controls','stickers','shortcuts','windows','backdropType'].includes(k)&&!canvas)render();
 });
 if(tab===0){
   $$('[data-preset]',over).forEach(b=>b.onclick=()=>{
     const preset=themePresets.find(t=>t.id===b.dataset.preset);
     if(!preset)return;
     applyThemePatch(preset.patch);
     toast('已切换主题预设「'+preset.name+'」');
     settings(0);
   });
   $('#exportTheme').onclick=async()=>{
     const keys=['theme','wall','alpha','blur','radius','curve','tilt','prismGlow','petals','iconFilter','iconFilterStrength','iconFilterShine','iconFilterKeepColor','backdropType','backdropStyle','backdropPos','backdropText','backdropSub','scale','labels','uniform'];
     const payload={format:'chengyu-theme',version:4,exportedAt:new Date().toISOString(),prefs:Object.fromEntries(keys.map(k=>[k,p[k]]))};
     const saved=await call('saveTheme',JSON.stringify(payload,null,2));
     if(saved)toast('主题方案已导出：'+saved);
   };
   $('#importTheme').onclick=async()=>{
     const raw=await call('loadTheme');
     if(!raw)return;
     try{
       const obj=JSON.parse(raw);
       const src=obj&&typeof obj.prefs==='object'?obj.prefs:obj;
       const allowed=['theme','wall','alpha','blur','radius','curve','tilt','prismGlow','petals','iconFilter','iconFilterStrength','iconFilterShine','iconFilterKeepColor','backdropType','backdropStyle','backdropPos','backdropText','backdropSub','scale','labels','uniform'];
       const patch={};
       for(const k of allowed)if(k in src&&src[k]!==undefined)patch[k]=src[k];
       if(patch.wall==='custom'&&!p.custom)patch.wall='sakura';
       applyThemePatch(patch);
       toast('已成功导入主题方案');
       settings(0);
     }catch{toast('主题文件格式无效，无法解析')}
   };
   $('#theme').value=p.theme;
   $('#theme').onchange=e=>{p.theme=e.target.value;save();appearance()};
   $('#toggleLiveWall',over)?.addEventListener('click',()=>{
     p.wall=p.wall==='live'?'sakura':'live';p.wallPicked=true;
     save();wallpaper();settings(0);
     toast(p.wall==='live'?'已开启透明叠加：布局直接铺在动态壁纸上方':'已切回内置壁纸');
   });
   $('#launchWE',over)?.addEventListener('click',async()=>{
     const ok=await call('launchWE');
     toast(ok?'正在启动 Wallpaper Engine，稍后点击重新检测':'未找到 Steam Wallpaper Engine');
     setTimeout(async()=>{ctx.liveWallpaper=await call('liveWallpaper');if(over.firstChild)settings(0)},3000);
   });
   $('#refreshLW',over)?.addEventListener('click',async()=>{
     ctx.liveWallpaper=await call('liveWallpaper');
     toast(ctx.liveWallpaper?.running?`检测到 ${ctx.liveWallpaper.engine} 正在运行`:'暂未检测到运行中的动态壁纸软件');
     settings(0);
   });
   $$('[data-wall]').forEach(b=>{
     b.classList.toggle('active',p.wall===b.dataset.wall);
     b.onclick=async()=>{
       if(b.dataset.wall==='custom'){const [file]=await pick('wallpaper');if(!file)return;p.custom=file}
       if(b.dataset.wall==='system'&&!ctx.wallpaper){toast('没有检测到系统壁纸');return}
       p.wall=b.dataset.wall;p.wallPicked=true;save();wallpaper();settings(0);
     };
   });
   $('#intro').onclick=async()=>{const [file]=await pick('wallpaper');if(file){p.intro=file;save();settings(0)}};
   if(p.intro)$('#clearIntro').onclick=()=>{p.intro=null;save();settings(0)};
 }
 if(tab===1){
   $('#backdropStyle').value=p.backdropStyle||'hollow';
   $('#backdropStyle').onchange=e=>{p.backdropStyle=e.target.value;save();appearance()};
   $('#backdropPos').value=p.backdropPos||'right';
   $('#backdropPos').onchange=e=>{p.backdropPos=e.target.value;save();appearance()};
   $('#backdropText').oninput=e=>{p.backdropText=e.target.value;save();paintBackdropType()};
   $('#backdropSub').oninput=e=>{p.backdropSub=e.target.value;save();paintBackdropType()};
   $('#autoStartToggle').onchange=async e=>{
     ctx.autoStart=await call('autoStart',e.target.checked?'1':'0');
     e.target.checked=!!ctx.autoStart;
     toast(ctx.autoStart?'已开启开机自启动':'已关闭开机自启动');
   };
   $('#monitor').value=ctx.display;
   $('#monitor').onchange=async e=>{await call('mode',e.target.value);settings(1)};
   $('#winmode').onclick=async()=>{await call('mode',ctx.full?'window':'full');settings(1)};
   $('#arrange').onclick=organize;
   $('#reset').onclick=()=>confirmAction('恢复默认设置','重置外观、操作偏好和桌面分组。画布、便签内容、游戏和播放列表会保留。',()=>{
     snapshot();state.layout={};state.prefs={...prefs};home().groups=initialState().pages[0].groups;state.shelf=null;state.stickers=null;seedShortcuts();
     call('mode','full');appearance();wallpaper();save();go(0);
   },'恢复');
 }
 if(tab===2){
   $$('[data-filter]',over).forEach(btn=>btn.onclick=()=>{
     p.iconFilter=btn.dataset.filter;
     $$('[data-filter]',over).forEach(b=>b.classList.toggle('active',b===btn));
     save();appearance();
   });
   $('#pack').onclick=async()=>{
     const [d]=await pick('folder');if(!d)return;
     const items=(await call('folder',d.path)).filter(it=>it.kind==='image');
     if(!items.length){toast('这个文件夹里没有可用的图标');return}
     p.iconPack=Object.fromEntries(items.map(it=>[it.name.replace(/\.[^.]+$/,'').toLowerCase(),it.path]));
     commit();settings(2);toast(`已载入 ${items.length} 个图标`);
   };
   if($('#clearPack'))$('#clearPack').onclick=()=>{p.iconPack={};commit();settings(2)};
 }
}
function zen(toggle){
 document.body.classList.toggle('zen',toggle);
 $('#desktop').inert=toggle;
 if(toggle){closeDialog();menus.replaceChildren();document.activeElement.blur()}
}
function fitWindow(){
 const z=Math.min(1,innerWidth/810,innerHeight/567);
 fitStudio();
 document.documentElement.style.setProperty('--compact',String(z));
 if($('#floats'))requestAnimationFrame(()=>{placePanels();renderFreeWidgets?.()});
 requestAnimationFrame(()=>window.prismEngine?.refresh());
}
function toggleMatrix(){
 const idx=state.pages.findIndex(p=>p.type==='matrix');
 if(idx<0){state.pages.push({name:'3D格子',type:'matrix'});save();go(state.pages.length-1);return}
 go(current===idx?0:idx);
}
function wire(){
 fitWindow();window.addEventListener('resize',fitWindow);
 $$('[data-svg]').forEach(n=>n.replaceWith(document.createRange().createContextualFragment(svg(n.dataset.svg))));
 $('#brand').onclick=e=>popBy(e.currentTarget,desktopEntries());
 $('#search').onclick=()=>search();
 $('#matrixBtn').onclick=toggleMatrix;
 $('#add').onclick=e=>{
   if(canvas)canvas.menu(innerWidth-300,90);
   else if(page().type==='game')popBy(e.currentTarget,[['添加游戏',async()=>addGames(await pick('files')),'game'],['刷新 Steam',refreshGames,'refresh']]);
   else popBy(e.currentTarget,addEntries());
 };
 $('#settings').onclick=async()=>{ctx.screens=await call('screens');settings()};
 $('#layout').onclick=editLayout;
 $('#min').onclick=()=>call('hide');$('#close').onclick=()=>call('quit');
 $('#size').onclick=()=>call('mode',ctx.full?'window':'full');
 $('#drag').onmousedown=e=>{if(!ctx.full&&e.button===0)call('drag')};
 $('#drag').ondblclick=e=>{e.stopPropagation();$('#size').click()};
 document.oncontextmenu=e=>{
   e.preventDefault();if(over.firstChild||menus.contains(e.target))return;
   if(document.body.classList.contains('zen')){zen(false);return}
   menu(e.clientX,e.clientY,desktopEntries({x:e.clientX,y:e.clientY}));
 };
 document.ondblclick=e=>{
   if(layoutDraft||over.firstChild||menus.firstChild||e.target.closest('button,.panel,.cyc-card,input,textarea,.gameSpace,.prism-matrix-shell,.prism-matrix-hud,#top,#dock'))return;
   zen(!document.body.classList.contains('zen'));
 };
 // Mouse interaction passthrough on empty background when Wallpaper Engine / live wallpaper overlay is active
 let lastWpMove=0;
 const isEmptyWallpaperTarget=target=>state?.prefs?.wall==='live'&&state.prefs.livePassThrough!==false&&!layoutDraft&&!over.firstChild&&!menus.firstChild&&page()?.type!=='board'&&!target?.closest?.('.panel,#top,#dock,.dialog,.menu,.prism-matrix-shell,.prism-matrix-hud,.gameSpace,.cyc-card,button,input,textarea');
 document.addEventListener('pointermove',e=>{
   if(!isEmptyWallpaperTarget(e.target))return;
   const now=performance.now();
   if(now-lastWpMove<32)return;
   lastWpMove=now;
   call('wpPointer','move:'+(e.buttons&1)).catch(()=>{});
 },{passive:true});
 document.addEventListener('pointerdown',e=>{
   if(e.button!==0||!isEmptyWallpaperTarget(e.target))return;
   call('wpPointer','down:1').catch(()=>{});
 },{passive:true});
 document.addEventListener('pointerup',e=>{
   if(e.button!==0||!isEmptyWallpaperTarget(e.target))return;
   call('wpPointer','up:0').catch(()=>{});
 },{passive:true});
 document.addEventListener('wheel',e=>{
   if(layoutDraft||over.firstChild||menus.firstChild||document.body.classList.contains('zen')||!state.prefs.scroll||e.ctrlKey)return;
   const scroller=e.target.closest('.lane,.gameGrid,textarea');
   if(scroller&&scroller.scrollHeight>scroller.clientHeight+1)return;
   if(!e.deltaY||Date.now()-lastWheel<410||e.target.closest('#dock'))return;
   lastWheel=Date.now();go((current+Math.sign(e.deltaY)+state.pages.length)%state.pages.length);
 },{passive:true});
 document.addEventListener('keydown',e=>{
   if(e.isComposing)return;
   if(layoutDraft){if(e.key==='Escape')finishLayout(false);if(e.key==='Enter')finishLayout(true);return}
   if(e.key==='Escape'){
     if($('.intro'))$('.intro').remove();
     else if(menus.firstChild)menus.replaceChildren();
     else if(over.firstChild)closeDialog();
     else if(document.body.classList.contains('zen'))zen(false);
     else if(e.target.matches('textarea,input'))e.target.blur();
     else if(!ctx.embedded)call('hide');
     return;
   }
   if(e.target.matches('input,textarea,select')||over.firstChild||menus.firstChild)return;
   if(e.ctrlKey&&e.key.toLowerCase()==='k'){e.preventDefault();zen(false);search();return}
   if(e.ctrlKey&&e.key.toLowerCase()==='m'){e.preventDefault();zen(false);toggleMatrix();return}
   if(document.body.classList.contains('zen'))return;
   if(page().type==='board'&&canvas&&(e.ctrlKey&&['v','z','y'].includes(e.key.toLowerCase())||['Delete','Home'].includes(e.key))){
     canvas.handleKey(e);return;
   }
   if(runShelfKey(e))return;
   if(e.key==='ArrowLeft'||e.key==='ArrowRight'){
     e.preventDefault();go((current+(e.key==='ArrowLeft'?-1:1)+state.pages.length)%state.pages.length);
   }
   if(e.ctrlKey&&e.key.toLowerCase()==='z'&&current===0){e.preventDefault();undoLayout()}
   if(e.key==='F5'){imgCache.clear();refreshGames();refreshMapped(true);render()}
 });
}
async function init(){
 ctx=await call('init');
 try{state=JSON.parse(localStorage.getItem('chengyu-v1'))}catch{}
 if(!state?.pages?.length)state=initialState();
 if((state.version||1)<3){
   localStorage.setItem('chengyu-backup-'+(state.version||1),JSON.stringify(state));
   const p=state.prefs||{};
   if(p.wall==='coast')p.wall='sakura';
   if(p.alpha===55||p.alpha===23)p.alpha=prefs.alpha;
   if(p.radius===25||p.radius===11)p.radius=prefs.radius;
   if(p.blur===26||p.blur===9)p.blur=prefs.blur;
   p.labels=false;
   if(!state.pages.some(pg=>pg.type==='matrix'))state.pages.push({name:'3D格子',type:'matrix'});
   if((state.version||1)<2){state.priorLayout=state.layout;state.layout={}}
   state.version=3;
 }
 if(state.version===3){
   if(state.prefs?.blur===11)state.prefs.blur=prefs.blur;
   if(state.prefs?.alpha===20)state.prefs.alpha=prefs.alpha;
   state.version=3.1;
 }
 if((state.version||1)<4.1){
   const p=state.prefs||{};
   if(p.matrixCols==null&&p.matrixSize){p.matrixCols=p.matrixSize;p.matrixRows=p.matrixSize}
   p.syncDesktop=true;
   const groups=home().groups;
   const hasDesk=groups.some(g=>g.desktopSync||g.path==='@desktop'||(ctx.folders?.desktop&&g.path&&g.path.toLowerCase()===ctx.folders.desktop.toLowerCase()));
   mappingCache.set('@desktop',ctx.desktop.slice());
   if(!hasDesk)groups.unshift({...group('我的桌面',[],'@desktop'),desktopSync:true});
   state.version=4.1;
 }
 state.prefs={...prefs,...state.prefs};
 if(ctx.embedded&&ctx.liveWallpaper?.running&&!state.prefs.wallPicked&&state.prefs.wall!=='live'){
   state.prefs.wall='live';
   setTimeout(()=>toast(`已检测到 ${ctx.liveWallpaper.engine||'Wallpaper Engine'} 运行中，自动透明叠加在其上方`),1100);
 }
 prepareStudio();
 document.body.classList.toggle('embedded',!!ctx.embedded);
 call('hideIcons',state.prefs.hideSystemIcons===false?'0':'1');
 call('autoSleep',state.prefs.autoSleep===false?'0':'1');
 const {monitor,windowed}=state.prefs;
 if(monitor&&monitor!==ctx.display&&ctx.screens.some(s=>s.id===monitor))await call('mode',monitor);
 if(windowed)await call('mode','window');
 wire();appearance();wallpaper();render(1);intro();save();
 pollWindows?.();
 refreshGames();call('apps').then(a=>startApps=a);
 setInterval(clock,1000);setInterval(updateStats,3200);setInterval(refreshMapped,12000);
 setTimeout(updateStats,550);
 addEventListener('pagehide',save);
 document.documentElement.dataset.ready='1';
}



// Floating panels keep their relative position when the work area or DPI changes.
let layoutDraft=null, moving=null;
function keyFor(el){return el.dataset.id||['clock','stats','player','notes'].find(c=>el.classList.contains(c))}
function boundsFor(el){
 const r=el.getBoundingClientRect();
 const w=el.offsetWidth||r.width, h=el.offsetHeight||r.height;
 const pad=Math.min(16,innerWidth*.02), top=12;
 return {pad,top,x:Math.max(1,innerWidth-2*pad-w),y:Math.max(1,innerHeight-top-pad-h)};
}
function floatPanel(el){
 if(el.parentElement.id==='floats')return;
 if(el.parentElement.id==='groups'){
   $('#floats').append(el);
   return;
 }
 const slot=document.createElement('div');slot.className='slot';
 slot.style.width=el.offsetWidth+'px';
 slot.style.height=el.offsetHeight+'px';if(el.classList.contains('player'))slot.style.marginTop='auto';
 el.replaceWith(slot);$('#floats').append(el);
}
function positionPanel(el,pos){
 const a=boundsFor(el),zoom=parseFloat(getComputedStyle($('#floats')).zoom)||1;
 el.style.left=(a.pad+pos.x*a.x)/zoom+'px';el.style.top=(a.top+pos.y*a.y)/zoom+'px';
}
function placePanels(){
 if(!$('#floats'))return;
 const layout=layoutDraft||state.layout||{};
 for(const el of $$('.panel',stage)){
   const pos=layout[keyFor(el)];if(!pos)continue;
   floatPanel(el);positionPanel(el,pos);
 }
 window.prismEngine?.refresh();
}
function editLayout(){
 closeDialog();menus.replaceChildren();go(0);
 layoutDraft=structuredClone(state.layout||{});
 document.body.classList.add('editing');
 stage.classList.remove('enter');
 dock.innerHTML=`<button class="reset">${svg('refresh')}恢复排列</button><em></em><button class="cancel">取消</button><button class="selected">${svg('check')}完成</button>`;
 $('.reset',dock).onclick=()=>{layoutDraft={};drawHome()};
 $('.cancel',dock).onclick=()=>finishLayout(false);
 $('.selected',dock).onclick=()=>finishLayout(true);
 window.prismEngine?.refresh();
}
function finishLayout(accept){
 if(accept){
   state.layout=layoutDraft;
   for(const w of (state.widgets||[])){
     if(layoutDraft&&layoutDraft[w.id]){w.x=layoutDraft[w.id].x;w.y=layoutDraft[w.id].y;delete state.layout[w.id]}
   }
 }
 document.body.classList.remove('editing');layoutDraft=null;moving=null;commit();
}
document.addEventListener('pointerdown',e=>{
 if(!layoutDraft||e.button!==0||e.target.closest('#dock'))return;
 const el=e.target.closest('.panel');if(!el||!keyFor(el))return;
 e.preventDefault();e.stopPropagation();
 const r=el.getBoundingClientRect();
 moving={el,id:e.pointerId,dX:e.clientX-r.left,dY:e.clientY-r.top};
 stage.setPointerCapture?.(e.pointerId);
},true);
document.addEventListener('pointermove',e=>{
 if(!moving||moving.id!==e.pointerId||!(e.buttons&1))return;
 const {el,dX,dY}=moving;
 floatPanel(el);el.classList.add('moving');
 const a=boundsFor(el);
 const clamp=n=>Math.min(1,Math.max(0,n));
 const pos={x:clamp((e.clientX-dX-a.pad)/a.x),y:clamp((e.clientY-dY-a.top)/a.y)};
 layoutDraft[keyFor(el)]=pos;positionPanel(el,pos);
});
for(const type of ['pointerup','pointercancel','lostpointercapture'])document.addEventListener(type,e=>{
 if(moving&&moving.id===e.pointerId){moving.el.classList.remove('moving');moving=null}
});
for(const type of ['click','contextmenu','dragstart'])document.addEventListener(type,e=>{
 if(layoutDraft&&!e.target.closest('#dock')){e.preventDefault();e.stopPropagation()}
},true);
init().catch(err=>{toast('启动失败，'+err.message);console.error(err)});

