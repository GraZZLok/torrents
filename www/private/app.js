'use strict';
// Автор: GraZZLok, https://github.com/GraZZLok/torrents
// Интерфейс поверх официального Web API qBittorrent. Названия раздач приходят из сети, поэтому вставляются только как текст.
const $=s=>document.querySelector(s);
const el=(tag,props={},...kids)=>{const e=document.createElement(tag);for(const[k,v]of Object.entries(props)){if(k==='class')e.className=v;else if(k.startsWith('on'))e.addEventListener(k.slice(2),v);else if(k in e&&k!=='list')e[k]=v;else e.setAttribute(k,v)}e.append(...kids.filter(x=>x!=null));return e};
const ICON={all:'M4 5h12M4 10h12M4 15h12',down:'M10 3v10M5.5 9 10 13.5 14.5 9M4 17h12',seed:'M10 14V4M5.5 8.500 10 4l4.500 4.500M4 17h12',done:'m4 10.500 4 4 8-9',stop:'M7 5v10M13 5v10',play:'M7 4.500v11l9-5.500z',error:'M10 5v6M10 14.500v.1',check:'M15.500 7A6 6 0 1 0 16 11M16 3.500V7h-3.500',del:'M4 6h12M8 6V4h4v2M6 6l.700 10h6.600L14 6',wait:'M10 3a7 7 0 1 0 0 14 7 7 0 0 0 0-14M10 6.500V10l2.500 1.500',x:'m5 5 10 10M15 5 5 15',up:'m5 12 5-5 5 5',dn:'m5 8 5 5 5-5',power:'M10 3v7M6 5.500a6 6 0 1 0 8 0',folder:'M3 6V5h5l1.500 2H17v9H3z',tag:'M4 4h6l6.500 6.500-6 6L4 10zM7.500 7.500v.1'};
const icon=n=>{const s=document.createElementNS('http://www.w3.org/2000/svg','svg');s.setAttribute('viewBox','0 0 20 20');s.setAttribute('aria-hidden','true');const p=document.createElementNS(s.namespaceURI,'path');p.setAttribute('d',ICON[n]);s.append(p);return s};
const nf=(n,d=1)=>n.toLocaleString('ru-RU',{maximumFractionDigits:d});
const size=b=>{if(!(b>0))return'0 Б';const u=['Б','КБ','МБ','ГБ','ТБ'];let i=0;while(b>=1024&&i<4){b/=1024;i++}return nf(b,b<10&&i>1?2:b<100&&i>1?1:0)+' '+u[i]};
// Проценты с десятыми, вниз: 100 % только у полностью готового
const pct=p=>p>=1?'100':p<=0?'0':(Math.floor(p*1000)/10).toLocaleString('ru-RU',{minimumFractionDigits:1});
const speedParts=b=>{b/=1024;return b>=1000?[nf(b/1024,1),'МБ/с']:[nf(b,0),'КБ/с']};
const speed=b=>speedParts(b).join(' ');
const time=s=>{if(s<0||s>=8640000)return'';if(s<60)return'< 1 мин';const d=Math.floor(s/86400),h=Math.floor(s%86400/3600),m=Math.floor(s%3600/60);return d?`${d} д ${h} ч`:h?`${h} ч ${m} мин`:`${m} мин`};
const plural=(n,a,b,c)=>{const x=n%100,y=n%10;return x>10&&x<20?c:y===1?a:y>1&&y<5?b:c};
const date=t=>t>0?new Date(t*1000).toLocaleString('ru-RU',{day:'numeric',month:'long',year:'numeric',hour:'2-digit',minute:'2-digit'}):'–';

const S={rid:0,t:new Map(),srv:{},cats:{},filter:'all',cat:null,q:'',sort:localStorage.sort2||'queue',shell:{},power:'none',sel:new Set(),anchor:null,tab:'main',order:[],hist:[]};
const rows=new Map();

async function api(path,data,files){
  const o={credentials:'same-origin'};
  if(data){o.method='POST';if(files){o.body=new FormData();for(const[k,v]of Object.entries(data))o.body.append(k,v);files.forEach((f,i)=>o.body.append('torrents',f,i+'_'+f.name))}else o.body=new URLSearchParams(data)}
  const r=await fetch('api/v2/'+path,o);const text=await r.text();
  if(!r.ok){const e=new Error(text||'Ошибка '+r.status);e.status=r.status;throw e}
  try{return JSON.parse(text)}catch{return text}
}
function toast(text){const t=el('div',{class:'toast'},text);$('#toasts').append(t);setTimeout(()=>t.remove(),4500)}
async function act(path,data,ok){try{await api(path,data);if(ok)toast(ok);await sync()}catch(e){toast('Не получилось: '+(e.message||'нет связи с qBittorrent'))}}

const group=t=>{const s=t.state;
  if(s==='error'||s==='missingFiles'||s==='unknown')return'error';
  if(s.startsWith('checking')||s==='moving')return'check';
  if(s==='stoppedUP')return'done';if(s==='stoppedDL')return'stop';
  if(s==='queuedDL')return'wait';
  return/UP$|^uploading$/.test(s)?'seed':'down'};
const LABEL={error:'Ошибка',missingFiles:'Файлы не найдены',unknown:'Неизвестное состояние',checkingDL:'Проверяет файлы',checkingUP:'Проверяет файлы',checkingResumeData:'Загружает данные',moving:'Переносит файлы',stoppedUP:'Готово',stoppedDL:'На паузе',uploading:'Раздаётся',forcedUP:'Раздаётся',stalledUP:'Готово, ждёт скачивающих',queuedUP:'Готово, в очереди',downloading:'Скачивается',forcedDL:'Скачивается',metaDL:'Получает список файлов',forcedMetaDL:'Получает список файлов',stalledDL:'Ищет раздающих',queuedDL:'В очереди',allocating:'Готовит место'};
const FILTERS=[['all','Все','all',()=>true],['down','Скачиваются','down',t=>group(t)==='down'],['wait','В очереди','wait',t=>group(t)==='wait'],['seed','Раздаются','seed',t=>group(t)==='seed'],['done','Готовые','done',t=>t.progress>=1],['stop','На паузе','stop',t=>group(t)==='stop'],['error','С ошибкой','error',t=>group(t)==='error']];
const stopped=t=>t.state.startsWith('stopped');

/* ---- окно программы ---- */
const host=window.chrome&&window.chrome.webview;const shell=(cmd,o={})=>host&&host.postMessage({cmd,...o});
let pickN=0;const picks=new Map();const pickFolder=path=>new Promise(r=>{const id=String(++pickN);picks.set(id,r);shell('pick',{id,path})});
if(host)host.addEventListener('message',e=>{const m=e.data;
  if(m.ev==='open')enqueue(m.link?{link:m.link}:{file:new File([Uint8Array.from(atob(m.data),c=>c.charCodeAt(0))],m.name)});
  else if(m.ev==='picked'){picks.get(m.id)?.(m.path);picks.delete(m.id)}
  else if(m.ev==='toast')toast(m.text);else if(m.ev==='update')updated(m);
  else if(m.ev==='state'){S.shell=m;S.power=m.power;renderPower()}});
const POWER=[['none','Ничего не делать'],['shutdown','Выключить компьютер','выключение'],['sleep','Перевести в сон','сон'],['hibernate','Перевести в гибернацию','гибернация'],['restart','Перезагрузить','перезагрузка'],['logoff','Выйти из Windows','выход из Windows'],['exit','Закрыть торренты','закрытие']];
function renderPower(){const b=$('#power');b.hidden=!host;const on=S.power!=='none';b.setAttribute('aria-pressed',on);const k=S.power+S.shell.scope;if(b.dataset.k!==k){b.dataset.k=k;const p=POWER.find(p=>p[0]===S.power),w=S.shell.scope==='seed'?' раздачи':' загрузок';b.title=on?'После'+w+': '+p[1].toLowerCase():'Что сделать, когда всё скачается';b.lastElementChild.replaceChildren(...(on?['После',el('span',{class:'opt'},w),': '+p[2]]:['После загрузок']))}$('#armed').hidden=!on||[...S.t.values()].some(t=>t.progress<1&&!stopped(t)&&group(t)!=='error')||S.shell.scope==='seed'}
function askPower(){
  const mk=(name,val,text,cur)=>{const i=el('input',{type:'radio',name,value:val,checked:cur===val});return el('label',{class:'check'},i,text)};
  const a=POWER.map(([v,n])=>mk('pw',v,n,S.power)),s=[mk('ps','down','Когда всё скачается','down'),mk('ps','seed','Когда закончатся и загрузки, и раздачи','down')];if(S.shell.scope==='seed'){s[1].firstChild.checked=true;}
  dialog('Что сделать после загрузок',[...a,el('h3',{},'Когда'),...s,el('p',{class:'hint'},'Перед выключением будет минута, чтобы отменить. Сработает один раз. Раздачи на паузе и с ошибкой не учитываются.')],'Готово',()=>{shell('power',{action:D.querySelector('[name=pw]:checked').value,scope:D.querySelector('[name=ps]:checked').value})})}

/* ---- связь ---- */
let busy=false,timer;
async function sync(){
  if(busy)return;busy=true;clearTimeout(timer);
  try{
    const m=await api('sync/maindata?rid='+S.rid);S.rid=m.rid;
    if(m.full_update){S.t.clear();S.cats={}}
    for(const[h,d]of Object.entries(m.torrents||{})){const o=S.t.get(h);if(o&&o.progress<1&&d.progress===1&&!m.full_update)toast('Скачано: '+o.name);S.t.set(h,Object.assign(o||{hash:h},d))}
    for(const h of m.torrents_removed||[]){S.t.delete(h);S.sel.delete(h)}
    Object.assign(S.cats,m.categories||{});for(const c of m.categories_removed||[])delete S.cats[c];
    Object.assign(S.srv,m.server_state||{});$('#offline').hidden=true;
    S.hist.push([S.srv.dl_info_speed||0,S.srv.up_info_speed||0]);if(S.hist.length>150)S.hist.shift();
    render();await loadInfo();if(!S.ready){S.ready=true;loadDisk();shell('ready');next()}
  }catch(e){if(e.status===403){if(!host){location.reload();return}shell('login')}S.rid=0;$('#offline').hidden=false}
  finally{busy=false;timer=setTimeout(sync,1500)}
}

/* ---- список ---- */
// Диск папки по умолчанию: qBittorrent сообщает свободное место именно на нём
async function loadDisk(){try{const p=await api('app/defaultSavePath');S.disk=/^[a-z]:/i.test(p)?p[0].toUpperCase():'';sideKey='';render()}catch{}}
// Шапку окна рисует программа, поэтому сообщаем ей ширину боковых панелей и затемнение
let frameKey='';function frame(){if(!host)return;const r=devicePixelRatio||1,o={l:Math.round($('#side').offsetWidth*r),r:Math.round($('#info').offsetWidth*r),dim:D.open?1:0},k=JSON.stringify(o);if(k!==frameKey){frameKey=k;shell('frame',o)}}
function render(){renderSide();renderTop();renderList();renderBulk()}
function renderSide(){
  const all=[...S.t.values()];
  $('#filters').replaceChildren(...FILTERS.filter(f=>f[0]!=='error'||S.filter==='error'||all.some(f[3])).map(([id,name,ic,fn])=>navBtn(id===S.filter&&S.cat===null,ic,name,all.filter(fn).length,()=>{S.filter=id;S.cat=null})));
  const cs=Object.keys(S.cats).sort((a,b)=>a.localeCompare(b,'ru'));
  $('#cats').replaceChildren(...(cs.length?[el('h2',{},'Категории'),...cs.map(c=>navBtn(S.cat===c,'tag',c,all.filter(t=>t.category===c).length,()=>{S.cat=c;S.filter='all'}))]:[]));
  if(S.srv.free_space_on_disk!=null)$('#disk').textContent=(S.disk?`Диск ${S.disk}: свободно `:'Свободно ')+size(S.srv.free_space_on_disk);
}
let sideKey='';
const _side=renderSide;renderSide=function(){const k=JSON.stringify([S.filter,S.cat,S.cats,S.srv.free_space_on_disk>>26,FILTERS.map(f=>[...S.t.values()].filter(f[3]).length),[...S.t.values()].map(t=>t.category)]);if(k!==sideKey){sideKey=k;const a=document.activeElement,i=a&&a.dataset?a.dataset.nav:null;_side();if(i)document.querySelector(`[data-nav="${CSS.escape(i)}"]`)?.focus()}};
function navBtn(cur,ic,name,n,go){const b=el('button',{class:'nav',title:name,onclick(){go();S.sel.clear();closeInfo();render();$('#list').scrollTop=0}},icon(ic),el('span',{},name),el('em',{},String(n)));b.dataset.nav=name;b.setAttribute('aria-current',cur);return b}
function renderTop(){
  const d=S.srv.dl_info_speed||0,u=S.srv.up_info_speed||0;
  [$('#dl').textContent,$('#dlu').textContent]=speedParts(d);[$('#ul').textContent,$('#ulu').textContent]=speedParts(u);
  $('#turtle').setAttribute('aria-pressed',!!S.srv.use_alt_speed_limits);
  document.title=d>1024?'↓ '+speed(d)+' · Торренты':'Торренты';drawGraph();if(host)renderPower();
}
function drawGraph(){
  const c=$('#graph'),r=devicePixelRatio||1,w=c.clientWidth,h=c.clientHeight;if(!w)return;c.width=w*r;c.height=h*r;const x=c.getContext('2d');x.scale(r,r);
  const css=getComputedStyle(document.documentElement),max=Math.max(65536,...S.hist.map(p=>Math.max(p[0],p[1])))*1.15,step=w/149;
  for(const[i,col,a]of[[1,css.getPropertyValue('--ok'),.10],[0,css.getPropertyValue('--hot'),.24]]){
    const pts=S.hist.map((p,n)=>[w-(S.hist.length-1-n)*step,h-p[i]/max*(h-12)]);if(pts.length<2)continue;
    x.beginPath();x.moveTo(pts[0][0],h);pts.forEach(p=>x.lineTo(...p));x.lineTo(w,h);x.globalAlpha=a;x.fillStyle=col;x.fill();
    x.beginPath();pts.forEach((p,n)=>n?x.lineTo(...p):x.moveTo(...p));x.globalAlpha=i?.35:.8;x.strokeStyle=col;x.lineWidth=1.5;x.stroke();
  }
}
const qp=t=>t.priority>0?t.priority:t.progress<1?1e6:2e6;
const SORT={queue:(a,b)=>qp(a)-qp(b)||b.added_on-a.added_on,added:(a,b)=>b.added_on-a.added_on,name:(a,b)=>a.name.localeCompare(b.name,'ru',{numeric:true}),progress:(a,b)=>b.progress-a.progress,speed:(a,b)=>(b.dlspeed+b.upspeed)-(a.dlspeed+a.upspeed),size:(a,b)=>b.size-a.size};
function visible(){const f=FILTERS.find(f=>f[0]===S.filter)[3],q=S.q.trim().toLowerCase();return[...S.t.values()].filter(t=>f(t)&&(S.cat===null||t.category===S.cat)&&(!q||t.name.toLowerCase().includes(q))).sort((a,b)=>SORT[S.sort](a,b)||a.hash.localeCompare(b.hash))}
const set=(n,v)=>{if(n.textContent!==v)n.textContent=v};
function makeRow(h){
  const r=el('div',{class:'row',role:'option',id:'t'+h});r.dataset.h=h;
  r.st=el('button',{class:'st',tabIndex:-1,onclick(e){e.stopPropagation();const t=S.t.get(h);act(stopped(t)||group(t)==='error'?'torrents/start':'torrents/stop',{hashes:h})}});
  r.nm=el('div',{class:'nm'});r.sub=el('div',{class:'sub'});r.d=el('div',{class:'d'});r.u=el('div',{class:'u'});r.pc=el('div',{class:'pc'});
  r.append(r.st,el('div',{},r.nm,r.sub),el('div',{class:'sp'},r.d,r.u),r.pc);return r}
// Место считаем сами: в нумерации qBittorrent бывают служебные торренты
const rank=t=>[...S.t.values()].filter(x=>x.progress<1&&x.priority>0&&x.priority<=t.priority&&!stopped(x)).length;
function describe(t){
  const g=group(t),a=[(t.state==='queuedDL'&&t.priority>0?`В очереди, ${rank(t)}-й по счёту`:LABEL[t.state]||t.state)];if(t.force_start)a.push('вне очереди');if(t.dl_limit>0&&t.progress<1)a.push('не быстрее '+speed(t.dl_limit));
  if(t.size>0)a.push(t.progress<1?`${size(t.completed)} из ${size(t.size)}`:size(t.size));
  if(g==='down'&&t.dlspeed>0&&time(t.eta))a.push('осталось '+time(t.eta));
  if(g==='down'&&t.num_seeds)a.push(`${t.num_seeds} ${plural(t.num_seeds,'раздающий','раздающих','раздающих')}`);
  if(g==='seed'&&t.uploaded>0)a.push('отдано '+size(t.uploaded));
  return a}
function renderList(){
  const v=visible(),L=$('#list');S.order=v.map(t=>t.hash);const live=new Set(S.order);
  for(const h of[...S.sel])if(!live.has(h))S.sel.delete(h);
  for(const[h,r]of rows)if(!live.has(h)){r.remove();rows.delete(h)}
  v.forEach((t,i)=>{
    let r=rows.get(t.hash);if(!r)rows.set(t.hash,r=makeRow(t.hash));if(L.children[i]!==r)L.insertBefore(r,L.children[i]||null);
    const g=group(t),ic=g==='down'||g==='seed'||g==='check'?'stop':g==='stop'?'play':g,hv=stopped(t)||g==='error'?'play':'stop';
    if(r.dataset.g!==g){r.dataset.g=g;r.st.replaceChildren(icon(ic),icon(hv));const n=stopped(t)?'Запустить':g==='error'?'Повторить':'Поставить на паузу';r.st.title=n;r.st.setAttribute('aria-label',n)}
    set(r.nm,t.name);r.nm.title=t.name;const ds=describe(t),dk=ds.join(' · ');if(r.sub.title!==dk){r.sub.title=dk;r.sub.replaceChildren(...ds.map(x=>el('span',{},x)))}set(r.d,t.progress<1&&t.dlspeed>=512?'↓ '+speed(t.dlspeed):'');set(r.u,t.upspeed>=512?'↑ '+speed(t.upspeed):'');
    const p=pct(t.progress);if(r.p!==p){r.p=p;r.pc.replaceChildren(p,el('small',{},' %'))}
    r.style.setProperty('--p',t.progress);r.setAttribute('aria-selected',S.sel.has(t.hash));
  });
  const E=$('#empty');E.hidden=v.length>0;
  if(!v.length){const none=!S.t.size;const k=none?'a':'b';if(E.dataset.k!==k){E.dataset.k=k;E.replaceChildren(el('h2',{},none?'Пока пусто':'Ничего не нашлось'),el('div',{},none?'Перетащи сюда торрент-файл или нажми Ctrl+V с магнет-ссылкой.':'Выбери другой раздел или измени поиск.'))}}
}
function renderBulk(){
  const b=$('#bulk'),n=S.sel.size;b.hidden=n<1;if(b.dataset.n===n+':'+S.srv.queueing)return canDo();b.dataset.n=n+':'+S.srv.queueing;
  const btn=(ic,name,fn,c='')=>el('button',{class:'ib '+c,'data-do':ic,title:name,'aria-label':name,onclick:fn},icon(ic));
  b.replaceChildren(el('span',{class:'cnt'},'Выбрано: '+n),...(S.srv.queueing?[btn('up','Выше в очереди (Alt+↑)',()=>move('increase')),btn('dn','Ниже в очереди (Alt+↓)',()=>move('decrease'))]:[]),btn('play','Запустить',()=>act('torrents/start',{hashes:hs()})),btn('stop','Поставить на паузу',()=>act('torrents/stop',{hashes:hs()})),btn('del','Удалить',askDelete,'del'));canDo()}
// Что сейчас имеет смысл нажимать для выбранных торрентов
function can(){const s=[...S.sel].map(h=>S.t.get(h)).filter(Boolean),q=[...S.t.values()].filter(t=>t.progress<1&&t.priority>0).sort((a,b)=>a.priority-b.priority).map(t=>S.sel.has(t.hash)),n=q.filter(Boolean).length;
  return{up:n>0&&!q.slice(0,n).every(Boolean),dn:n>0&&!q.slice(-n).every(Boolean),play:s.some(t=>stopped(t)||group(t)==='error'),stop:s.some(t=>!stopped(t)),force:s.some(t=>t.progress<1&&!t.force_start)}}
function canDo(){const c=can();for(const b of $('#bulk').querySelectorAll('[data-do]'))if(b.dataset.do in c)b.disabled=!c[b.dataset.do]}
const move=d=>act('torrents/'+d+'Prio',{hashes:hs()});
const hs=()=>[...S.sel].join('|');
function select(h,e={}){
  if(e.shiftKey&&S.anchor&&S.order.includes(S.anchor)){const a=S.order.indexOf(S.anchor),b=S.order.indexOf(h);S.sel=new Set(S.order.slice(Math.min(a,b),Math.max(a,b)+1))}
  else if(e.ctrlKey||e.metaKey){S.sel.has(h)?S.sel.delete(h):S.sel.add(h);S.anchor=h}
  else{S.sel=new Set([h]);S.anchor=h}
  S.cur=h;$('#list').setAttribute('aria-activedescendant','t'+h);renderList();renderBulk();S.sel.size===1?openInfo([...S.sel][0]):closeInfo()}
$('#list').addEventListener('click',e=>{const r=e.target.closest('.row');if(r)select(r.dataset.h,e);else{S.sel.clear();closeInfo();renderList();renderBulk()}});
$('#list').addEventListener('dblclick',e=>{const r=e.target.closest('.row');if(r&&host&&!e.target.closest('button'))shell('reveal',{path:S.t.get(r.dataset.h).content_path})});
$('#list').addEventListener('contextmenu',e=>{const r=e.target.closest('.row');if(!r)return;e.preventDefault();if(!S.sel.has(r.dataset.h))select(r.dataset.h);menu(e.clientX,e.clientY)});
$('#list').addEventListener('keydown',e=>{
  if(e.target.closest('button')&&(e.key===' '||e.key==='Enter'))return;
  const i=S.order.indexOf(S.cur),k=e.key;
  if(e.altKey&&(k==='ArrowDown'||k==='ArrowUp')&&S.sel.size&&S.srv.queueing){e.preventDefault();move(k==='ArrowUp'?'increase':'decrease')}
  else if(k==='ArrowDown'||k==='ArrowUp'){e.preventDefault();const h=S.order[Math.max(0,Math.min(S.order.length-1,i+(k==='ArrowDown'?1:-1)))];if(h){select(h,{shiftKey:e.shiftKey});rows.get(h).scrollIntoView({block:'nearest'})}}
  else if(k==='Delete'&&S.sel.size)askDelete();
  else if(k===' '&&S.sel.size){e.preventDefault();act([...S.sel].every(h=>stopped(S.t.get(h)))?'torrents/start':'torrents/stop',{hashes:hs()})}
  else if((e.ctrlKey||e.metaKey)&&e.code==='KeyA'){e.preventDefault();S.sel=new Set(S.order);closeInfo();renderList();renderBulk()}
  else if(k==='Escape'){S.sel.clear();closeInfo();renderList();renderBulk()}});

/* ---- меню ---- */
function menu(x,y){
  const m=$('#menu'),one=S.sel.size===1?S.t.get([...S.sel][0]):null;
  const c=can(),it=(name,fn,cl='',on=true)=>el('button',{role:'menuitem',class:cl,disabled:!on,onclick(){m.hidden=true;fn()}},name);
  const copy=(v,msg)=>navigator.clipboard.writeText(v).then(()=>toast(msg),()=>toast('Не удалось скопировать'));
  m.replaceChildren(...[it('Запустить',()=>act('torrents/start',{hashes:hs()}),'',c.play),it('Поставить на паузу',()=>act('torrents/stop',{hashes:hs()}),'',c.stop),it('Скачать сейчас, вне очереди',()=>act('torrents/setForceStart',{hashes:hs(),value:'true'}),'',c.force),el('hr'),
    ...(S.srv.queueing?[it('В начало очереди',()=>move('top'),'',c.up),it('Выше',()=>move('increase'),'',c.up),it('Ниже',()=>move('decrease'),'',c.dn),it('В конец очереди',()=>move('bottom'),'',c.dn),el('hr')]:[]),
    host&&one&&it('Открыть папку',()=>shell('reveal',{path:one.content_path})),it('Ограничения…',askLimits),
    one&&it('Копировать путь к файлам',()=>copy(one.content_path,'Путь скопирован')),one&&it('Копировать магнет-ссылку',()=>copy(one.magnet_uri,'Ссылка скопирована')),
    it('Категория…',askCategory),one&&it('Переименовать…',()=>askRename(one)),one&&it('Перенести в другую папку…',()=>askMove(one)),it(one&&one.seq_dl?'Качать в обычном порядке':'Качать по порядку',()=>act('torrents/toggleSequentialDownload',{hashes:hs()})),
    it('Проверить файлы заново',()=>act('torrents/recheck',{hashes:hs()},'Проверка началась')),it('Обновить трекеры',()=>act('torrents/reannounce',{hashes:hs()},'Запрос отправлен')),el('hr'),it('Удалить…',askDelete,'del')].filter(Boolean));
  m.hidden=false;m.style.left=Math.min(x,innerWidth-m.offsetWidth-8)+'px';m.style.top=Math.max(8,Math.min(y,innerHeight-m.offsetHeight-8))+'px';m.querySelector('button:enabled').focus()}
addEventListener('pointerdown',e=>{if(!e.target.closest('#menu'))$('#menu').hidden=true});
$('#menu').addEventListener('keydown',e=>{const b=[...e.currentTarget.querySelectorAll('button:enabled')],i=b.indexOf(document.activeElement);if(e.key==='ArrowDown'||e.key==='ArrowUp'){e.preventDefault();b[(i+(e.key==='ArrowDown'?1:-1)+b.length)%b.length].focus()}if(e.key==='Escape'){e.currentTarget.hidden=true;$('#list').focus()}});

/* ---- подробности ---- */
function openInfo(h){if(S.info===h)return;S.info=h;S.cache={};buildInfo();loadInfo()}
function closeInfo(){S.info=null;$('#info').hidden=true}
function buildInfo(){
  const t=S.t.get(S.info);const I=$('#info');I.hidden=false;
  I.replaceChildren(el('div',{class:'ih'},el('h2',{title:t.name},t.name),el('button',{class:'ib',title:'Закрыть','aria-label':'Закрыть',onclick(){S.sel.clear();closeInfo();renderList();renderBulk()}},icon('x'))),
    el('div',{class:'tabs',role:'tablist'},...[['main','Обзор'],['files','Файлы'],['peers','Источники']].map(([id,n])=>{const b=el('button',{role:'tab',onclick(){S.tab=id;S.cache={};buildInfo();loadInfo()}},n);b.setAttribute('aria-selected',S.tab===id);return b})),
    el('div',{class:'ib2',id:'ib'},el('div',{class:'none'},'Загружаю…')))}
async function loadInfo(){
  const h=S.info,tab=S.tab;if(!h)return;if(!S.t.has(h)){closeInfo();return}
  try{
    let d;if(tab==='main')d=await Promise.all([api('torrents/properties?hash='+h),api('torrents/pieceStates?hash='+h)]);
    else if(tab==='files')d=await api('torrents/files?hash='+h);
    else d=await Promise.all([api('sync/torrentPeers?rid=0&hash='+h),api('torrents/trackers?hash='+h)]);
    if(S.info!==h||S.tab!==tab)return;const k=JSON.stringify(d);if(S.cache.k===k)return;S.cache.k=k;
    const B=$('#ib'),top=B.scrollTop,focus=B.contains(document.activeElement)?document.activeElement.dataset.i:null;
    B.replaceChildren(...({main:viewMain,files:viewFiles,peers:viewPeers})[tab](S.t.get(h),d));B.scrollTop=top;if(focus!=null)B.querySelector(`[data-i="${focus}"]`)?.focus();if(tab==='main')drawPieces(d[1]);
  }catch(e){if(S.info===h&&!S.cache.k)$('#ib').replaceChildren(el('div',{class:'none'},'Не удалось загрузить данные.'))}}
function viewMain(t,[p,st]){
  const kv=[['Состояние',LABEL[t.state]||t.state],['Размер',size(t.size)],['Скачано',size(p.total_downloaded)],['Отдано',size(p.total_uploaded)],['Рейтинг',nf(p.share_ratio||0,2)],['Раздают',`${p.seeds} из ${Math.max(p.seeds,p.seeds_total)}`],['Качают',`${p.peers} из ${Math.max(p.peers,p.peers_total)}`],['Папка',p.save_path],['Добавлен',date(p.addition_date)],['Завершён',date(p.completion_date)]];
  if(t.category)kv.splice(1,0,['Категория',t.category]);if(p.comment)kv.push(['Описание',p.comment]);
  return[el('canvas',{id:'pieces'}),el('div',{class:'cap'},st.length?`Готово ${st.filter(x=>x===2).length} из ${st.length} частей`:'Список частей ещё не получен'),el('dl',{},...kv.flatMap(([a,b])=>[el('dt',{},a),el('dd',{},String(b))]))]}
function drawPieces(st){
  const c=$('#pieces');if(!c||!st.length)return;const r=devicePixelRatio||1,w=c.clientWidth*r,h=c.clientHeight*r;c.width=w;c.height=h;const x=c.getContext('2d'),css=getComputedStyle(document.documentElement),ok=css.getPropertyValue(st.every(s=>s===2)?'--ok':'--hot'),w8=css.getPropertyValue('--warn');
  for(let i=0;i<w;i++){const a=Math.floor(i/w*st.length),b=Math.max(a+1,Math.floor((i+1)/w*st.length));let d=0,g=0;for(let j=a;j<b;j++){if(st[j]===2)d++;else if(st[j]===1)g++}if(d){x.globalAlpha=d/(b-a);x.fillStyle=ok;x.fillRect(i,0,1,h)}if(g){x.globalAlpha=1;x.fillStyle=w8;x.fillRect(i,0,1,h)}}}
function viewFiles(t,fs){
  if(!fs.length)return[el('div',{class:'none'},'Список файлов появится, когда найдётся хотя бы один раздающий.')];
  const root=fs.length>1&&fs.every(f=>f.name.split('/')[0]===fs[0].name.split('/')[0])?fs[0].name.split('/')[0].length+1:0;
  return fs.map(f=>{const c=el('input',{type:'checkbox',checked:f.priority>0,title:'Скачивать этот файл','aria-label':'Скачивать '+f.name,onchange(){S.cache.k=null;act('torrents/filePrio',{hash:t.hash,id:f.index,priority:c.checked?1:0})}});c.dataset.i=f.index;
    return el('label',{class:'file'+(f.priority?'':' off')},c,el('span',{},f.name.slice(root)),el('b',{},pct(f.progress)+' %'),el('small',{},size(f.size)),f.priority?prio(t,f):null)})}
function prio(t,f){const s=el('select',{class:'prio','aria-label':'Важность',onchange(){S.cache.k=null;act('torrents/filePrio',{hash:t.hash,id:f.index,priority:s.value})}},...[[1,'Обычная важность'],[6,'Высокая'],[7,'Самая высокая']].map(([v,n])=>el('option',{value:v,selected:(f.priority===4?1:f.priority)===v},n)));s.dataset.i='p'+f.index;return s}
// Ответы трекеров приходят на разных языках и с кусками системных ошибок Windows
const TR=[[/timed? ?out|тайм-?аут|превышен|истек/i,'не ответил вовремя'],[/temporary failure|try again|временная ошибка/i,'адрес сейчас не находится'],[/хост неизвестен|host not found|no such host|not known|имя не разреш|запрошенное имя/i,'адрес не найден'],[/refused|отверг/i,'отказал в подключении'],[/unreachable|недоступ/i,'нет пути к серверу'],[/reset|aborted|разорва|принудительно|end of file|\beof\b/i,'оборвал соединение'],[/unregistered|not registered|torrent not found|info_?hash not found|не зарегистр/i,'не знает эту раздачу'],[/certificate|ssl|tls/i,'проблема с сертификатом'],[/\b50[0-9]\b|bad gateway|service unavailable/i,'сервер трекера сломан'],[/\b40[13]\b|forbidden|unauthorized/i,'доступ запрещён'],[/\b404\b/i,'страница трекера не найдена']];
const trMsg=m=>{m=(m||'').trim();return(TR.find(r=>r[0].test(m))||[0,m])[1]};
function viewPeers(t,[p,tr]){
  const ps=Object.values(p.peers||{}).sort((a,b)=>(b.dl_speed+b.up_speed)-(a.dl_speed+a.up_speed)),real=tr.filter(x=>/^(https?|udp|wss?):/.test(x.url));const ST=['отключён','ещё не опрошен','работает','опрашивается','не отвечает','ошибка','недоступен'];
  const host=u=>{try{return new URL(u.replace(/^udp:/,'http:')).host}catch{return u}};
  return[el('h3',{},'Подключены сейчас: '+ps.length),...(ps.length?ps.slice(0,100).map(x=>el('div',{class:'peer'},el('span',{},x.ip),el('span',{},pct(x.progress)+' %'),el('small',{},[x.country_code&&x.country,x.client].filter(Boolean).join(' · ')),el('small',{},[x.dl_speed?'↓ '+speed(x.dl_speed):'',x.up_speed?'↑ '+speed(x.up_speed):''].filter(Boolean).join('  ')))):[el('div',{class:'none'},'Пока никого.')]),
    el('h3',{},'Трекеры: '+real.length),...(real.length?real.map(x=>el('div',{class:'peer'},el('span',{},host(x.url)),el('small',{},ST[x.status]||''),el('small',{class:'msg',title:x.msg||''},x.status===2?x.msg||'':trMsg(x.msg)))):[el('div',{class:'none'},'У этой раздачи нет трекеров.')])]}

/* ---- окна ---- */
const D=$('#dlg');D.addEventListener('click',e=>{if(e.target===D&&e.offsetY<0)D.close()});
function dialog(title,body,okText,onOk,danger){
  const ok=el('button',{class:'primary'+(danger?' danger':''),type:'button'},okText);
  const go=async()=>{if(ok.disabled)return;ok.disabled=true;try{if(await onOk()!==false)D.close()}catch(e){toast('Не получилось: '+(e.message||'нет связи с qBittorrent'))}ok.disabled=false};
  ok.onclick=go;D.onkeydown=e=>{if(e.key==='Enter'&&e.target.tagName==='INPUT'){e.preventDefault();go()}};
  D.className='';D.replaceChildren(el('h2',{},title),...body,el('div',{class:'foot'},el('button',{class:'ghost',type:'button',onclick:()=>D.close()},'Отмена'),ok));if(!D.open)D.showModal();frame();return ok}
const field=(name,input)=>el('label',{class:'field'},el('span',{},name),input);
const check=(name,on)=>{const i=el('input',{type:'checkbox',checked:on});return Object.assign(el('label',{class:'check'},i,name),{i})};
// Очередь на добавление: каждый торрент получает своё окно, одинаковые настройки можно применить ко всем сразу.
const inbox=[];let adding=false;
function enqueue(x){inbox.push(x);if(adding&&D.more)D.more();else next()}
async function next(){
  if(adding||!S.ready||!inbox.length)return;if(D.open){D.addEventListener('close',()=>setTimeout(next),{once:true});return}
  adding=true;try{await addOne(inbox.shift())}catch(e){toast('Не получилось: '+(e.message||'нет связи с qBittorrent'))}finally{adding=false;D.more=null;if(inbox.length)setTimeout(next)}}
const already=h=>{if(!S.t.has(h))return false;toast('Уже есть в списке: '+S.t.get(h).name);S.filter='all';S.cat=null;S.q=$('#search').value='';render();select(h);rows.get(h)?.scrollIntoView({block:'nearest'});return true};
const recent=()=>{try{return JSON.parse(localStorage.folders||'[]')}catch{return[]}};
function fileTree(files,onChange){
  // Папки сворачиваются, галочка на папке меняет всё внутри
  const root={d:new Map(),f:[]};files.forEach((f,i)=>{const p=f.path.split('/');let n=root;for(const s of p.slice(0,-1)){if(!n.d.has(s))n.d.set(s,{d:new Map(),f:[]});n=n.d.get(s)}n.f.push([p[p.length-1],i])});
  const on=files.map(()=>true),boxes=[],folders=[];const all=n=>[...n.f.map(x=>x[1]),...[...n.d.values()].flatMap(all)];
  const refresh=()=>{boxes.forEach((b,i)=>b.checked=on[i]);for(const[b,ids]of folders){const k=ids.filter(i=>on[i]).length;b.checked=k===ids.length;b.indeterminate=k>0&&k<ids.length}onChange()};
  const draw=(n,box,lvl)=>{for(const[name,c]of[...n.d].sort((a,b)=>a[0].localeCompare(b[0],'ru',{numeric:true}))){const ids=all(c),b=el('input',{type:'checkbox','aria-label':'Папка '+name});b.onclick=e=>e.stopPropagation();b.onchange=()=>{ids.forEach(i=>on[i]=b.checked);refresh()};folders.push([b,ids]);
      const det=el('details',{open:files.length<=60||lvl===0},el('summary',{},b,el('span',{},name),el('small',{},size(ids.reduce((s,i)=>s+files[i].length,0)))));draw(c,det,lvl+1);box.append(det)}
    for(const[name,i]of n.f.sort((a,b)=>a[0].localeCompare(b[0],'ru',{numeric:true}))){const b=el('input',{type:'checkbox'});b.onchange=()=>{on[i]=b.checked;refresh()};boxes[i]=b;box.append(el('label',{class:'tf'},b,el('span',{},name),el('small',{},size(files[i].length))))}};
  const box=el('div',{class:'tree'});draw(root,box,0);refresh();
  return{box,on,all:v=>{on.fill(v);refresh()},bytes:()=>files.reduce((s,f,i)=>s+(on[i]?f.length:0),0)}}
async function addOne(it){
  let meta=null;if(it.file){const r=await api('torrents/parseMetadata',{x:1},[it.file]).catch(e=>{throw e.status===415?new Error(it.file.name+' — это не торрент-файл'):e});meta=Array.isArray(r)?r[0]:Object.values(r)[0];if(already(meta.infohash_v1||meta.hash)||already(meta.hash))return}
  const p=await api('app/preferences');const last=localStorage.lastFolder||p.save_path;
  const sp=el('input',{value:last,spellcheck:false});sp.setAttribute('list','fl');const fl=el('datalist',{id:'fl'},...[...new Set([p.save_path,...recent()])].map(v=>el('option',{value:v})));
  const br=el('button',{class:'side',type:'button',onclick:async()=>{const v=await pickFolder(sp.value);if(v){sp.value=v;info()}}},'Обзор…');br.hidden=!host;sp.oninput=()=>info();
  const cat=el('select',{},el('option',{value:''},'Без категории'),...Object.keys(S.cats).map(c=>el('option',{value:c},c)));
  const num=()=>el('input',{type:'number',min:0,value:0});const dl=num(),ul=num();
  const when=el('select',{},el('option',{value:'end'},p.queueing_enabled?'Поставить в конец очереди':'Начать сразу'),...(p.queueing_enabled?[el('option',{value:'top'},'Поставить в начало очереди'),el('option',{value:'force'},'Скачать сейчас, вне очереди')]:[]),el('option',{value:'stop'},'Добавить на паузе'));
  const seq=check('Качать по порядку, чтобы смотреть видео до конца загрузки',false),skip=check('Не проверять файлы, если они уже скачаны',false);
  const head=el('div',{class:'ah'}),filesBox=el('div',{class:'fb'}),foot=el('div',{class:'space'});let tree=null;
  const info=()=>{const n=tree?tree.bytes():0,same=(sp.value[0]||'').toLowerCase()===(p.save_path[0]||'').toLowerCase(),free=S.srv.free_space_on_disk;foot.textContent=tree?`Выбрано ${size(n)}`+(same?`, свободно ${size(free)}`:''):'';foot.classList.toggle('bad',!!tree&&same&&n>free);if(same&&tree&&n>free)foot.textContent+='. Места не хватит'};
  const show=()=>{
    const nm=meta&&meta.info?meta.info.name:it.file?it.file.name:(()=>{try{return new URLSearchParams(it.link.split('?')[1]).get('dn')||it.link.slice(0,70)}catch{return it.link.slice(0,70)}})();
    head.replaceChildren(el('b',{},nm));
    if(meta&&meta.info){const fs=(meta.info.files&&meta.info.files.length?meta.info.files:[{path:meta.info.name,length:meta.info.length}]);tree=fileTree(fs,()=>tree&&info());
      const fi=el('input',{type:'search',placeholder:'Найти файл',spellcheck:false,oninput(){const q=fi.value.toLowerCase();tree.box.querySelectorAll('.tf').forEach(l=>l.hidden=!l.textContent.toLowerCase().includes(q))}});
      filesBox.replaceChildren(...(fs.length>1?[el('div',{class:'fh'},el('b',{},`Файлы: ${fs.length}`),fs.length>12?fi:null,el('button',{type:'button',onclick:()=>tree.all(true)},'Все'),el('button',{type:'button',onclick:()=>tree.all(false)},'Ни одного')),tree.box]:[]))}
    else filesBox.replaceChildren(el('div',{class:'none'},'Получаю список файлов. Можно добавить, не дожидаясь.'));info()};
  const collect=()=>{const path=sp.value.trim();if(!path){toast('Укажи папку');return null}
    return{savepath:path,autoTMM:'false',category:cat.value,stopped:String(when.value==='stop'),addToTopOfQueue:String(when.value==='top'),forced:String(when.value==='force'),sequentialDownload:String(seq.i.checked),skip_checking:String(skip.i.checked),dlLimit:ulim(dl.value),upLimit:ulim(ul.value)}};
  const send=async(x,o,prio)=>{o={...o};const go=o.stopped==='false',forced=o.forced;if(prio&&x.file){o.stopped='true';o.forced='false'}else if(prio)o.filePriorities=prio;if(x.link)o.urls=x.link;let r;try{r=await api('torrents/add',o,x.file?[x.file]:[])}catch(e){if(e.status===409)throw new Error('этот торрент уже есть в списке');if(e.status===415)throw new Error('это не торрент-файл');throw e}if(r&&r.failure_count)throw new Error('этот торрент уже есть в списке');
    if(prio&&x.file){ // qBittorrent не принимает выбор файлов вместе с самим файлом: добавляем на паузе, снимаем лишнее и запускаем
      const hash=(r.added_torrent_ids||[])[0]||meta.hash,skipIds=prio.split(',').flatMap((v,i)=>v==='0'?[i]:[]).join('|');let ok=false;
      for(let i=0;i<20&&!ok;i++){try{await api('torrents/filePrio',{hash,id:skipIds,priority:0});ok=(await api('torrents/files?hash='+hash)).some(f=>f.priority===0)}catch{}if(!ok)await new Promise(r=>setTimeout(r,250))}
      if(!ok){toast('Не удалось снять лишние файлы, торрент оставлен на паузе');return}
      if(go)await api(forced==='true'?'torrents/setForceStart':'torrents/start',forced==='true'?{hashes:hash,value:'true'}:{hashes:hash})}};
  const save=o=>{localStorage.lastFolder=o.savepath;localStorage.folders=JSON.stringify([o.savepath,...recent().filter(v=>v!==o.savepath)].slice(0,8))};
  const done=new Promise(r=>D.addEventListener('close',r,{once:true}));let dead=false;done.then(()=>dead=true);
  const more=el('button',{class:'ghost more',type:'button',onclick:async()=>{if(tree&&!tree.on.some(Boolean)){toast('Выбери хотя бы один файл');return}const o=collect();if(!o)return;more.disabled=true;const rest=[it,...inbox.splice(0)];let ok=0;for(const x of rest)try{await send(x,o,x===it&&tree&&tree.on.includes(false)?tree.on.map(v=>v?1:0).join(','):'');ok++}catch(e){toast((x.file?x.file.name:'Ссылка')+': '+e.message)}save(o);if(ok)toast('Добавлено: '+ok);D.close();sync()}});
  D.more=()=>{more.hidden=!inbox.length;more.textContent='Добавить все: '+(inbox.length+1)};
  dialog('Добавить торрент',[head,el('div',{class:'field'},el('span',{},'Куда сохранить'),el('div',{class:'line'},sp,br),fl),el('div',{class:'two'},field('Когда качать',when),field('Категория',cat)),filesBox,foot,
    el('details',{class:'extra'},el('summary',{},'Ограничения и дополнительно'),el('div',{class:'two'},field('Загрузка, КБ/с (0 — без предела)',dl),field('Раздача, КБ/с (0 — без предела)',ul)),seq,skip)],'Добавить',async()=>{
    if(tree&&!tree.on.some(Boolean)){toast('Выбери хотя бы один файл');return false}const o=collect();if(!o)return false;
    await send(it,o,tree&&tree.on.includes(false)?tree.on.map(v=>v?1:0).join(','):'');save(o);toast('Добавлено');S.filter='all';S.cat=null;sync()});
  D.classList.add('wide');D.querySelector('.foot').prepend(more);D.more();show();D.querySelector('.foot .primary').focus();
  if(it.link)(async()=>{for(let i=0;i<150&&!dead;i++){try{const r=await api('torrents/fetchMetadata',{source:it.link});if(dead)return;if(r.hash&&already(r.infohash_v1||r.hash)){D.close();return}if(r.info){meta=r;show();return}}catch(e){if(!dead)filesBox.replaceChildren(el('div',{class:'none'},'Список файлов получить не удалось, но добавить можно.'));return}await new Promise(r=>setTimeout(r,1200))}
    if(!dead)filesBox.replaceChildren(el('div',{class:'none'},'Пока никто не отдал список файлов. Можно добавить так, загрузка начнётся, когда найдутся раздающие.'))})();
  await done}
function askAdd(){
  const ta=el('textarea',{placeholder:'magnet:?xt=…',spellcheck:false}),inp=el('input',{type:'file',accept:'.torrent',multiple:true,hidden:true});
  const take=fs=>{D.close();fs.forEach(file=>enqueue({file}))};inp.onchange=()=>take([...inp.files]);D.addFiles=take;
  dialog('Добавить торрент',[el('button',{class:'pick',type:'button',onclick:()=>inp.click()},'Выбрать торрент-файлы или перетащить сюда'),inp,field('Или магнет-ссылка, каждая с новой строки',ta)],'Дальше',()=>{const l=ta.value.split('\n').map(s=>s.trim()).filter(Boolean);if(!l.length){toast('Выбери файл или вставь ссылку');return false}setTimeout(()=>l.forEach(link=>enqueue({link})))});ta.focus()}
function askDelete(){
  const n=S.sel.size;if(!n)return;const hashes=hs(),one=n===1?S.t.get(hashes).name:'';const c=check('Удалить и скачанные файлы с диска',false);const ok=dialog(n===1?'Удалить из списка?':`Удалить из списка: ${n}?`,[el('p',{},one||'Выбранные торренты пропадут из списка.'),c],'Удалить',async()=>{await api('torrents/delete',{hashes,deleteFiles:String(c.i.checked)});S.sel.clear();closeInfo();sync()},true);
  c.i.onchange=()=>{ok.textContent=c.i.checked?'Удалить вместе с файлами':'Удалить'}}
function askMove(t){const i=el('input',{value:t.save_path,spellcheck:false});dialog('Перенести файлы',[field('Новая папка',i)],'Перенести',()=>api('torrents/setLocation',{hashes:t.hash,location:i.value.trim()}).then(sync));i.select()}
function askRename(t){const i=el('input',{value:t.name,spellcheck:false});dialog('Переименовать в списке',[field('Название',i)],'Сохранить',()=>api('torrents/rename',{hash:t.hash,name:i.value.trim()}).then(sync));i.select()}
const ulim=v=>Math.max(0,Math.round(+v||0))*1024;
function askLimits(){const hashes=hs(),t=S.t.get([...S.sel][0]),k=v=>v>0?Math.round(v/1024):0,num=(v,step=1)=>el('input',{type:'number',min:0,step,value:v});
  const d=num(k(t.dl_limit)),u=num(k(t.up_limit)),r=num(t.ratio_limit>=0?t.ratio_limit:'',.1),m=num(t.seeding_time_limit>=0?t.seeding_time_limit:'');r.placeholder=m.placeholder='как в настройках';
  dialog('Ограничения',[el('p',{},hashes.includes('|')?'Для всех выбранных: '+S.sel.size:t.name),el('div',{class:'two'},field('Загрузка, КБ/с (0 — без предела)',d),field('Раздача, КБ/с (0 — без предела)',u),field('Раздавать до рейтинга',r),field('Раздавать не дольше, минут',m))],'Сохранить',async()=>{
    await api('torrents/setDownloadLimit',{hashes,limit:ulim(d.value)});await api('torrents/setUploadLimit',{hashes,limit:ulim(u.value)});
    await api('torrents/setShareLimits',{hashes,ratioLimit:r.value===''?-2:+r.value,seedingTimeLimit:m.value===''?-2:Math.round(+m.value),inactiveSeedingTimeLimit:t.inactive_seeding_time_limit??-2,shareLimitAction:t.share_limit_action||'Default',shareLimitsMode:t.share_limits_mode||'Default'});sync()})}
function askCategory(){const hashes=hs(),i=el('input',{value:S.t.get([...S.sel][0]).category||'',placeholder:'Например, Игры'});i.setAttribute('list','cl');const dl=el('datalist',{id:'cl'},...Object.keys(S.cats).map(c=>el('option',{value:c})));
  dialog('Категория',[field('Название. Оставь пустым, чтобы убрать',i),dl],'Сохранить',async()=>{const c=i.value.trim();if(c&&!(c in S.cats))await api('torrents/createCategory',{category:c,savePath:''});await api('torrents/setCategory',{hashes,category:c});sync()});i.select()}
// О программе
const upd=el('div',{class:'hint'}),chk=el('button',{class:'side',type:'button',onclick(){chk.disabled=true;upd.textContent='Проверяю…';shell('check')}},'Проверить обновления');
function updated(m){chk.disabled=false;upd.replaceChildren(m.state==='same'?'У тебя последняя версия.':m.state==='error'?'Не получилось проверить. Посмотри, есть ли интернет, и попробуй ещё раз.':el('button',{class:'primary',type:'button',onclick(){D.close();shell('upgrade')}},'Обновить до '+m.version))}
function about(){const link=(to,n)=>el('button',{class:'side',type:'button',onclick:()=>shell('link',{to})},n);upd.replaceChildren();
  return[el('div',{class:'me'},el('img',{src:'icon.svg',alt:'',width:56,height:56}),el('div',{},el('b',{},'Торренты'),el('span',{},'Версия '+(S.shell.version||'')),el('span',{},'Автор: GraZZLok'))),el('div',{class:'line'},chk,link('site','Сайт'),link('repo','GitHub')),upd,
    el('p',{class:'hint'},'Файлы качает qBittorrent, отдельная свободная программа. «Торренты» сделаны независимо, к её разработчикам не относятся.')]}
async function askSettings(at=0){
  let p;try{p=await api('app/preferences')}catch{toast('Нет связи с qBittorrent');return}
  const kb=v=>v>0?Math.round(v/1024):0,num=(v,step=1)=>el('input',{type:'number',min:0,step,value:v}),int=(i,min=0)=>Math.max(min,Math.round(+i.value||0));
  const text=v=>el('input',{value:v,spellcheck:false}),sel=(v,o)=>el('select',{},...o.map(([k,n])=>el('option',{value:k,selected:String(k)===String(v)},n)));
  const dir=(name,i)=>{const b=el('button',{class:'side',type:'button',onclick:async()=>{const v=await pickFolder(i.value);if(v)i.value=v}},'Обзор…');b.hidden=!host;return el('div',{class:'field'},el('span',{},name),el('div',{class:'line'},i,b))};
  const dep=(c,...x)=>{const f=()=>x.forEach(e=>e.hidden=!c.i.checked);c.i.addEventListener('change',f);f();return[c,...x]};
  const light=check('Светлая тема',document.documentElement.dataset.theme==='light');light.i.onchange=()=>theme(light.i.checked);
  const opt=(key,name)=>{const c=check(name,!!S.shell[key]);c.i.onchange=()=>shell('opt',{key,value:c.i.checked?'1':'0'});return c};
  const path=text(p.save_path),tmpOn=check('Незаконченные загрузки держать в отдельной папке',p.temp_path_enabled),tmp=text(p.temp_path),ext=check('Помечать незаконченные файлы (.!qB)',p.incomplete_files_ext),pre=check('Сразу занимать место под весь файл',p.preallocate_all);
  const q=check('Качать по очереди, а не всё сразу',p.queueing_enabled),qd=num(p.max_active_downloads),qu=num(p.max_active_uploads),slow=check('Если загрузка стоит без скорости, пускать следующую',p.dont_count_slow_torrents);
  const dl=num(kb(p.dl_limit)),ul=num(kb(p.up_limit)),adl=num(kb(p.alt_dl_limit)),aul=num(kb(p.alt_up_limit)),sch=check('Включать тихий режим по расписанию',p.scheduler_enabled);
  const tm=(h,m)=>el('input',{type:'time',value:String(h).padStart(2,'0')+':'+String(m).padStart(2,'0')}),from=tm(p.schedule_from_hour,p.schedule_from_min),to=tm(p.schedule_to_hour,p.schedule_to_min),days=sel(p.scheduler_days,[[0,'Каждый день'],[1,'По будням'],[2,'По выходным'],[3,'Понедельник'],[4,'Вторник'],[5,'Среда'],[6,'Четверг'],[7,'Пятница'],[8,'Суббота'],[9,'Воскресенье']]);
  const rt=check('Останавливать по рейтингу',p.max_ratio_enabled),rn=num(p.max_ratio>=0?p.max_ratio:1,.1),st=check('Останавливать по времени раздачи',p.max_seeding_time_enabled),sn=num(p.max_seeding_time>=0?p.max_seeding_time:1440),act_=sel(p.max_ratio_act,[[0,'Остановить раздачу'],[1,'Убрать из списка, файлы оставить'],...(p.max_ratio_act>1?[[p.max_ratio_act,'Как задано в qBittorrent']]:[])]);
  const port=num(p.listen_port),upnp=check('Открывать порт на роутере автоматически',p.upnp),mc=num(p.max_connec>0?p.max_connec:0),mt=num(p.max_connec_per_torrent>0?p.max_connec_per_torrent:0),enc=sel(p.encryption,[[0,'Разрешено'],[1,'Обязательно'],[2,'Выключено']]),dht=check('Искать источники без трекеров (DHT)',p.dht),pex=check('Узнавать об источниках от других (PeX)',p.pex),lsd=check('Искать в локальной сети',p.lsd);
  const pages=[['Общие',[light,...(host?[opt('tray','Крестик сворачивает в трей, загрузки продолжаются'),opt('notify','Сообщать, когда загрузка закончилась'),opt('awake','Не давать компьютеру уснуть, пока идёт загрузка'),opt('magnet','Открывать магнет-ссылки из браузера в этой программе')]:[])]],
    ['Папки',[dir('Куда сохранять по умолчанию',path),...dep(tmpOn,dir('Папка для незаконченных',tmp)),ext,pre]],
    ['Очередь',dep(q,el('div',{class:'two'},field('Качать одновременно',qd),field('Раздавать одновременно',qu)),slow,el('p',{class:'hint'},'При 1 загрузке следующая начнётся, когда закончится текущая. Порядок меняется стрелками над списком или Alt+↑ и Alt+↓.'))],
    ['Скорость',[el('div',{class:'two'},field('Предел загрузки, КБ/с (0 — без предела)',dl),field('Предел раздачи, КБ/с (0 — без предела)',ul),field('Тихий режим: загрузка, КБ/с',adl),field('Тихий режим: раздача, КБ/с',aul)),...dep(sch,el('div',{class:'three'},field('С',from),field('До',to),field('Дни',days)))]],
    ['Раздача',[...dep(rt,field('Отдано во сколько раз больше скачанного',rn)),...dep(st,field('Сколько минут раздавать',sn)),field('Что делать, когда предел достигнут',act_)]],
    ['Сеть',[el('div',{class:'two'},field('Порт',port),field('Шифрование',enc),field('Всего соединений (0 — без предела)',mc),field('Соединений на раздачу (0 — без предела)',mt)),upnp,dht,pex,lsd]],...(host?[['О программе',about()]]:[])];
  const body=el('div',{class:'page'}),nav=el('div',{class:'tabs',role:'tablist'});const go=i=>{[...nav.children].forEach((b,n)=>b.setAttribute('aria-selected',n===i));body.replaceChildren(...pages[i][1])};
  nav.append(...pages.map(([n],i)=>el('button',{type:'button',role:'tab',onclick:()=>go(i)},n)));
  dialog('Настройки',[nav,body],'Сохранить',async()=>{
    if(!path.value.trim()){toast('Укажи папку для загрузок');return false}const pt=int(port);if(pt<1||pt>65535){toast('Порт должен быть от 1 до 65535');return false}
    const o={save_path:path.value.trim(),temp_path_enabled:tmpOn.i.checked,incomplete_files_ext:ext.i.checked,preallocate_all:pre.i.checked,queueing_enabled:q.i.checked,dl_limit:ulim(dl.value),up_limit:ulim(ul.value),alt_dl_limit:ulim(adl.value),alt_up_limit:ulim(aul.value),scheduler_enabled:sch.i.checked,max_ratio_enabled:rt.i.checked,max_seeding_time_enabled:st.i.checked,max_ratio_act:+act_.value,listen_port:pt,upnp:upnp.i.checked,max_connec:int(mc)||-1,max_connec_per_torrent:int(mt)||-1,encryption:+enc.value,dht:dht.i.checked,pex:pex.i.checked,lsd:lsd.i.checked};
    if(tmpOn.i.checked)o.temp_path=tmp.value.trim();
    if(q.i.checked){o.max_active_downloads=int(qd,1);o.max_active_uploads=int(qu,1);o.max_active_torrents=o.max_active_downloads+o.max_active_uploads;o.dont_count_slow_torrents=slow.i.checked}
    if(sch.i.checked){[o.schedule_from_hour,o.schedule_from_min]=from.value.split(':').map(Number);[o.schedule_to_hour,o.schedule_to_min]=to.value.split(':').map(Number);o.scheduler_days=+days.value}
    if(rt.i.checked)o.max_ratio=Math.max(0,+rn.value||0);if(st.i.checked)o.max_seeding_time=int(sn);
    await api('app/setPreferences',{json:JSON.stringify(o)});toast('Сохранено');loadDisk();sync()});D.classList.add('wide');go(at<0?pages.length-1:at)}
function theme(l){if(l){document.documentElement.dataset.theme='light';localStorage.theme='light';shell('opt',{key:'light',value:'1'})}else{delete document.documentElement.dataset.theme;localStorage.theme='dark';shell('opt',{key:'light',value:'0'})}drawGraph();S.cache={};loadInfo()}

/* ---- события ---- */
$('#add').onclick=()=>askAdd();$('#power').onclick=askPower;if(host)addEventListener('contextmenu',e=>{if(!/INPUT|TEXTAREA/.test(e.target.tagName))e.preventDefault()});$('#settings').onclick=()=>askSettings();$('#author').onclick=()=>host?askSettings(-1):0;$('#turtle').onclick=()=>act('transfer/toggleSpeedLimitsMode',{});
$('#search').oninput=e=>{S.q=e.target.value;renderList();renderBulk()};$('#sort').value=S.sort;$('#sort').onchange=e=>{S.sort=localStorage.sort2=e.target.value;renderList()};
addEventListener('paste',e=>{if(D.open||/INPUT|TEXTAREA/.test(e.target.tagName))return;const t=(e.clipboardData.getData('text')||'').trim();if(/^(magnet:\?|https?:\/\/)/i.test(t)){e.preventDefault();t.split(/\s+/).forEach(link=>enqueue({link}))}});
let depth=0;const hasFiles=e=>e.dataTransfer&&[...e.dataTransfer.types].some(t=>t==='Files'||t==='text/uri-list');
addEventListener('dragenter',e=>{if(hasFiles(e)){depth++;$('#drop').hidden=D.open&&!adding&&!D.addFiles}});addEventListener('dragleave',e=>{if(hasFiles(e)&&--depth<=0){depth=0;$('#drop').hidden=true}});addEventListener('dragover',e=>e.preventDefault());
addEventListener('drop',e=>{e.preventDefault();depth=0;$('#drop').hidden=true;const f=[...e.dataTransfer.files].filter(f=>/\.torrent$/i.test(f.name)),u=e.dataTransfer.getData('text/uri-list');if(D.open&&D.addFiles&&f.length)return D.addFiles(f);if(D.open&&!adding)return;if(f.length)f.forEach(file=>enqueue({file}));else if(/^magnet:/i.test(u))enqueue({link:u});else toast('Это не торрент-файл')});
D.addEventListener('close',()=>{D.addFiles=null;D.onkeydown=null;frame()});
if(host){const o=new ResizeObserver(frame);o.observe($('#side'));o.observe($('#info'));frame()}
addEventListener('keydown',e=>{if((e.ctrlKey||e.metaKey)&&e.code==='KeyF'){e.preventDefault();$('#search').focus()}});addEventListener('resize',drawGraph);
if(localStorage.theme==='light')document.documentElement.dataset.theme='light';
S.cache={};sync();
