'use strict';
// Side to side pages, sounds you can hear, and the library: everything you ever brought in, ready to use again.
// ---- pages next to each other: slide with a finger or tap a name
function swiper(names,make,at,on,cls=''){
 const strip=el('div',{class:'strip '+cls,role:'tablist'}),pager=el('div',{class:'pager '+cls}),panes=names.map((n,i)=>el('div',{class:'pane',role:'tabpanel','aria-label':n}));let cur=Math.max(0,Math.min(names.length-1,at)),quiet=0;
 const chips=names.map((n,i)=>{const b=btn(n,()=>{if(i===cur&&panes[i].scrollTop>4)panes[i].scrollTo({top:0,behavior:'smooth'});else S.go(i)},'small '+(i===cur?'go':'off'));b.setAttribute('role','tab');return b}),paint=()=>{chips.forEach((b,i)=>{b.className='btn small '+(i===cur?'go':'off');b.setAttribute('aria-selected',i===cur)});const b=chips[cur];if(strip.clientWidth)strip.scrollTo({left:b.offsetLeft-(strip.clientWidth-b.offsetWidth)/2,behavior:'smooth'})};
 const S={strip,pager,panes,chips,get at(){return cur},fill(i=cur){const y=panes[i].scrollTop;panes[i].replaceChildren(...[make(i)].flat(3).filter(Boolean));panes[i].scrollTop=y},go(i,fast){cur=i;quiet=Date.now()+(fast?0:450);paint();on&&on(i);S.fill(i);pager.scrollTo({left:i*pager.clientWidth,behavior:fast?'instant':'smooth'})}};
 let t=0;pager.addEventListener('scroll',e=>{if(e.target!==pager)return;if(pager.scrollTop)pager.scrollTop=0;clearTimeout(t);t=setTimeout(()=>{if(!pager.clientWidth)return;const i=Math.round(pager.scrollLeft/pager.clientWidth);if(i!==cur&&Date.now()>quiet){cur=i;paint();on&&on(i);S.fill(i)}},90)});
 new ResizeObserver(()=>{pager.scrollTo({left:cur*pager.clientWidth,behavior:'instant'});paint()}).observe(pager);
 strip.append(...chips);pager.append(...panes);names.forEach((n,i)=>S.fill(i));return S}
// ---- always a way back up: phones can leave the page pushed up after the keyboard closes
let upBtn=null,topEl=null;addEventListener('DOMContentLoaded',()=>{upBtn=el('button',{class:'toTop','aria-label':'Back to the top',onclick:()=>{const p=topOf();p&&p.scrollTo({top:0,behavior:'smooth'});scrollTo(0,0)}},'\u25B2');document.body.append(upBtn)});
function topOf(){return document.body.classList.contains('ed')?(topEl&&topEl.isConnected?topEl:null):document.scrollingElement}
function unstick(){if(!document.body.classList.contains('ed'))return;if(scrollY)scrollTo(0,0);for(const e of[document.body,$('main')])if(e&&e.scrollTop)e.scrollTop=0}
document.addEventListener('scroll',e=>{const t=e.target===document?document.scrollingElement:e.target;if(t!==document.scrollingElement&&!t.classList?.contains('pane'))return;topEl=t;upBtn?.classList.toggle('on',t.scrollTop>260)},{capture:true,passive:true});
document.addEventListener('gesturestart',e=>{if(document.body.classList.contains('ed')&&!e.target.closest('.view,.pad,.stage'))e.preventDefault()},{passive:false});
document.addEventListener('focusout',()=>setTimeout(unstick,60));addEventListener('orientationchange',()=>setTimeout(unstick,200));if(window.visualViewport)visualViewport.addEventListener('resize',()=>{if(!document.activeElement?.matches('input,textarea'))unstick()});
document.addEventListener('click',()=>setTimeout(()=>{const p=topOf();upBtn?.classList.toggle('on',!!p&&p.scrollTop>260)},380));
function showEd(...k){show(...k);document.body.classList.add('ed')}
// ---- sounds
const SFX={};let hush=false; // muting lasts until the page is opened again, so nobody is left without sound by an old tap
function store0(k){try{return localStorage.getItem('hm_'+k)||''}catch{return''}}
// A phone only lets sound start inside a tap. The player gets its time to wake up, and only a later tap may swap it for a new one,
// so a slow phone is never cut off while it is still starting
function wake(){try{const s=navigator.audioSession;if(s&&s.type!=='playback')s.type='playback';}catch{} // heard even when the ring switch of an iPhone is off
 try{const now=performance.now();let a=AC;if(a){const run=a.state==='running';if(run&&a.currentTime!==a._c)a._bad=0;else if(!a._bad)a._bad=now;a._c=a.currentTime;
   if(a.state==='closed'||a._bad&&now-a._bad>1500){AC=null;try{a.close()}catch{}}}
  a=audio();if(a.state!=='running'){if(!a._bad)a._bad=now;const p=a.resume&&a.resume();p&&p.catch&&p.catch(()=>{})}
  if(!a._on){a._on=1;const q=a.createBufferSource();q.buffer=a.createBuffer(1,1,22050);q.connect(a.destination);q.start()}
  const c0=a.currentTime;clearTimeout(a._w);a._w=setTimeout(()=>{a._mute=a.state==='running'&&a.currentTime===c0},350)}catch{}try{bless()}catch{}}
for(const n of['touchend','click','keydown'])addEventListener(n,()=>{if(AC)wake()},{capture:true,passive:true});
// the second way: ordinary players, each opened inside a tap, for phones whose sound engine sleeps, is stuck or was taken away
const POOL=[];let quiet='';
function wav(u8,rate){const n=u8.length,b=new ArrayBuffer(44+n*2),d=new DataView(b),t=(o,x)=>[...x].forEach((c,i)=>d.setUint8(o+i,c.charCodeAt(0)));t(0,'RIFF');d.setUint32(4,36+n*2,true);t(8,'WAVEfmt ');d.setUint32(16,16,true);d.setUint16(20,1,true);d.setUint16(22,1,true);d.setUint32(24,rate,true);d.setUint32(28,rate*2,true);d.setUint16(32,2,true);d.setUint16(34,16,true);t(36,'data');d.setUint32(40,n*2,true);for(let i=0;i<n;i++)d.setInt16(44+i*2,u8[i]*32767,true);return URL.createObjectURL(new Blob([b],{type:'audio/wav'}))}
function bless(){if(POOL.length)return;quiet=wav(new Float32Array(800),8000);for(let i=0;i<8;i++){const p=new Audio();p.preload='auto';p.playsInline=true;p.src=quiet;const q=p.play();q&&q.catch&&q.catch(()=>{});POOL.push(p)}}
let poolN=0;function plain(src,vol=1){if(!POOL.length)bless();const p=POOL[poolN++%POOL.length];try{p.pause();p.src=src;p.volume=Math.max(0,Math.min(1,vol));const q=p.play();window.plainN=(window.plainN||0)+1;return q&&q.catch?q.catch(()=>{}):q}catch{}}
const alive=a=>a.state==='running'&&!a._mute;
async function sfxLoad(n){if(!SFX[n])SFX[n]=(async()=>{const b=await(await fetch('snd/'+n+'.mp3?v=1')).arrayBuffer();return audio().decodeAudioData(b)})().catch(()=>{SFX[n]=null});return SFX[n]}
async function sfx(n,vol=1){if(hush)return;const file='snd/'+n+'.mp3?v=1';try{window.heard=(window.heard||0)+1;if(!alive(audio())){sfxLoad(n);return plain(file,vol)}const b=await sfxLoad(n),a=audio();if(!b||!alive(a))return plain(file,vol);const s=a.createBufferSource(),g=a.createGain();g.gain.value=vol;s.buffer=b;s.connect(g).connect(a.destination);s.start()}catch{plain(file,vol)}}
const OWNS=['psnd','snd2','snd3','snd4'],ownKey=p=>OWNS[p>12?p-12:0],isOwn=p=>p===0||p>12;
async function ownSfx(id,vol=1){if(hush||!id)return;try{playSound(await fetchFile(id),vol);window.heard=(window.heard||0)+1}catch{}}
// ---- the library
const GROUPS=[['Sounds',['hsnd','ssnd','psnd']],['Glove pictures',['gtex']],['Weapon pictures',['wtex']],['Drawings',['ipic']],['Weapons',['wmesh']],['Enemies',['body']],['Maps',['map']]],groupOf=k=>GROUPS.find(g=>g[1].includes(k))||GROUPS[0];
let shelf=null;async function getShelf(fresh){if(!shelf||fresh)shelf=await api('hm_library',{code});return shelf}
const nameOf=f=>f.name.replace(/\.[a-z0-9]+$/i,'').replace(/[_-]+/g,' ').trim().slice(0,40);
function trisOf(kind,u){ // colored triangles of a saved 3D thing, for its picture
 const d=new DataView(u.buffer,u.byteOffset);if(kind==='wmesh')return unpack(u).t;const pal=(a,i)=>[u[a+i*4+2],u[a+i*4+1],u[a+i*4]];
 if(kind==='body'){const nv=d.getUint16(8,true),ni=d.getUint16(10,true),o=16+19*12,ix=o+nv*14,px=(ix+ni*2+3&~3)+1024,t=[],V1=k=>{const a=o+k*14;return{p:[-d.getInt16(a+2,true)*.05,d.getInt16(a+4,true)*.05,d.getInt16(a,true)*.05],u:d.getUint16(a+6,true)/65535,v:d.getUint16(a+8,true)/65535*8}};for(let k=0;k<ni;k+=3){const q=[0,1,2].map(z=>V1(d.getUint16(ix+(k+z)*2,true))),m=(q[0].v+q[1].v+q[2].v)/3,X=Math.min(255,(q[0].u+q[1].u+q[2].u)/3*256|0),Y=Math.min(255,(m%1)*256|0);t.push([q[0].p,q[1].p,q[2].p,pal(px-1024,u[px+Y*256+X])])}return t}
 return null}
let shooter=null;const PICT={};
async function picOf(it){if(PICT[it.id])return PICT[it.id];const u=await fetchFile(it.id);let c;if(['gtex','wtex'].includes(it.kind))c=from565b(u,256);else if(it.kind==='ipic')c=await drawing(it.id);else{if(!shooter){shooter=new Viewer(el('canvas'));shooter.spin=false}const v=shooter;v.zoom=1;v.long=undefined;v.set(it.kind==='map'?await(async()=>{const R=await openHmp(u);return R.T.filter(t=>!t.air&&t.p.some(p=>p[2]<230)).slice(0,60000).map(t=>[...t.p.map(p=>[p[1],p[2],-p[0]]),t.col.map(c=>Math.min(255,c*1.6))])})():trisOf(it.kind,u));v.yaw=it.kind==='body'?-.35:v.long?.25:-.6;v.tilt=it.kind==='map'?.75:it.kind==='body'?.08:.35;v.draw();c=el('canvas');c.width=320;c.height=200;const k=Math.min(320/v.cv.width,200/v.cv.height);c.getContext('2d').drawImage(v.cv,160-v.cv.width*k/2,100-v.cv.height*k/2,v.cv.width*k,v.cv.height*k)}return PICT[it.id]=c.toDataURL()}
function thingCard(it,...acts){
 const g=groupOf(it.kind)[0],snd=g==='Sounds',face=snd?el('button',{type:'button',class:'libpic snd','aria-label':'Play',onclick:()=>{wake();fetchFile(it.id).then(playSound).catch(e=>say(e.message))}},el('i',{})):el('img',{class:'libpic',alt:''});if(!snd)picOf(it).then(s=>face.src=s).catch(()=>{});
 return el('div',{class:'thing'},face,el('div',{class:'tn'},el('b',{},it.name||g.replace(/s$/,'')+' '+new Date(it.made*1000).toLocaleDateString(undefined,{month:'short',day:'numeric'})),el('small',{},it.uses?'In '+it.uses+(it.uses===1?' mod':' mods'):'Not in a mod')),acts.length?el('div',{class:'ta'},acts):null)}
async function addSound(f,kind='hsnd'){const s=await readSound(f);wake();playSound(s.u);const id=await keepFile(kind,s.u,nameOf(f));if(s.cut)say('Added. Only the first 2 seconds are used');return id}
const soundFile=(done,busy)=>el('input',{type:'file',accept:'audio/*,.mp3,.wav,.ogg,.m4a,.aac',hidden:true,onchange:async e=>{const x=e.target.files[0];e.target.value='';if(!x)return;busy&&busy(1);try{await done(await addSound(x))}catch(q){say(q.message)}busy&&busy(0)}});
// choose something you already have, or bring in something new
function choosy(kinds,title,extra){return new Promise(res=>{
 const box=el('div',{class:'sheet',role:'dialog','aria-label':title}),list=el('div',{class:'things'},el('div',{class:'spin'})),end=v=>{back.remove();res(v)},back=el('div',{class:'back',onclick:e=>{if(e.target===back)end(null)}},box),snd=kinds.includes('hsnd'),up=snd?soundFile(id=>end({id,kind:'hsnd'})):null;
 box.append(el('div',{class:'top'},el('h2',{},title),btn('Close',()=>end(null),'small')),snd?el('div',{class:'acts2'},up,btn('Upload a sound file',()=>{wake();up.click()},'go')):extra?el('div',{class:'acts2'},btn(extra,()=>end({make:1}),'go')):'',list);document.body.append(back);
 getShelf(1).then(L=>{L=L.filter(x=>kinds.includes(x.kind));list.replaceChildren(...(L.length?L.map(it=>thingCard(it,btn('Use',()=>end(it),'small go'))):[el('p',{class:'dim'},snd?'No sounds yet. Upload one: mp3, wav or m4a, up to 2 seconds.':'Nothing here yet.')]))}).catch(e=>list.replaceChildren(el('p',{class:'dim'},e.message)))})}
let libAt=0;
async function pLibrary(){
 if(!code)return pLink();const t=turn;wait();let L;try{L=await getShelf(1)}catch(e){if(t===turn)show(el('div',{class:'panel empty'},e.message));return}if(t!==turn)return;
 const G=GROUPS.map(g=>[g[0],L.filter(x=>g[1].includes(x.kind))]),HELP={'Sounds':'Upload a sound here and use it in any mod.','Glove pictures':'Pictures you wrap around gloves show up here.','Weapon pictures':'Pictures you wrap around weapons show up here.','Drawings':'Drawings from the sandbox show up here.','Weapons':'Weapons you build or bring in show up here.','Enemies':'Enemy models you make or bring in show up here.','Maps':'Maps you draw or bring in show up here.'};
 const S=swiper(G.map(([n,l])=>n+(l.length?' '+l.length:'')),i=>{const[n,l]=G[i],up=n==='Sounds'?soundFile(async()=>{libAt=0;go('library')}):null;
  return[up?el('div',{class:'acts2',style:'margin-bottom:16px'},up,btn('Upload a sound file',()=>{wake();up.click()},'go')):null,l.length?el('div',{class:'things'},l.map(it=>{let sure=0;const rn=btn('Rename',()=>{const i2=el('input',{type:'text',maxlength:40,value:it.name,'aria-label':'Name'}),ok=async()=>{it.name=clean(i2.value,40).trim();c.replaceWith(c=thingCard(it,rn,rm));try{await api('hm_shelf_name',{code,id:it.id,name:it.name})}catch(e){say(e.message)}};i2.onkeydown=e=>{if(e.key==='Enter')ok()};i2.onblur=ok;c.querySelector('.tn b').replaceWith(i2);i2.focus()},'small'),rm=btn('Remove',async()=>{if(!sure){sure=1;rm.textContent='Sure?';setTimeout(()=>{sure=0;rm.textContent='Remove'},3000);return}try{await api('hm_shelf_drop',{code,id:it.id});l.splice(l.indexOf(it),1);S.fill(i);say(it.uses?'Removed here. Mods that use it keep it':'Removed')}catch(e){say(e.message)}},'small bad');let c=thingCard(it,rn,rm);return c})):el('div',{class:'panel empty'},el('p',{class:'dim',style:'margin:0'},HELP[n]))]},libAt,i=>libAt=i);
 showEd(el('div',{class:'top'},el('h2',{},'Library')),S.strip,S.pager)}
