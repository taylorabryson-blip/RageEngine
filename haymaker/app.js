'use strict';
// Haymaker Mod Menu Helper. A mod is a short list of settings; the headset fetches them with the same phone code.
const API='https://alvgpdwnztywpctwsrje.supabase.co/rest/v1/rpc/',KEY='sb_publishable_TiF4IznyEO7y0aRcXgbQzw_dlpQacnv';
const ART=['gloves','fire_katana','ice_sword','thunder_hammer','bat','slow_motion','fast','bones','flash','plain','axe'];
const DYE=[['Classic','#8a8f99'],['Red','#e0261a'],['Gold','#f3a51c'],['Blue','#2f7bff'],['Green','#2fc04a'],['Purple','#9a3ff0'],['Pink','#ff5fb0'],['White','#f4f4f8'],['Orange','#ff6a12']];
const pct=v=>v+'%',cz=v=>v?v+'%':'OFF';
const SET={
 power:{l:'Punch power',lo:100,hi:500,s:25,d:100,f:pct},guard:{l:'Punch through guards',t:1,d:0},bones:{l:'Bone break chance',lo:0,hi:100,s:10,d:0,f:cz},knock:{l:'Knockback',h:'How far they fly',lo:0,hi:300,s:25,d:0,f:cz},
 weapon:{l:'Weapon',c:['None','Katana','Sword','Bat','Hammer','Axe'],d:0},hand:{l:'Which hand',c:['Right','Left','Both'],d:0,n:m=>m.weapon},wsize:{l:'Weapon size',lo:50,hi:200,s:10,d:100,f:pct,n:m=>m.weapon},wcol:{l:'Weapon color',y:1,d:0,n:m=>m.weapon},magic:{l:'Trigger power',h:'Pull the trigger in game to switch it on',c:['None','Fire','Ice','Lightning'],d:0,n:m=>m.weapon},
 speed:{l:'Enemy speed',lo:25,hi:200,s:5,d:100,f:pct},tough:{l:'Enemy toughness',lo:25,hi:400,s:25,d:100,f:pct},
 combo:{l:'Combo time',h:'Land this many hits in a row and everyone slows down',lo:0,hi:10,s:1,d:0,f:v=>v?v+' HITS':'OFF'},secs:{l:'How long it lasts',lo:10,hi:80,s:5,d:35,f:v=>(v/10).toFixed(1)+' SEC',n:m=>m.combo},words:{l:'Combo time words',t:1,d:1,n:m=>m.combo},
 gloves:{l:'Boxing gloves',t:1,d:0},glovecol:{l:'Glove color',y:1,d:0,n:m=>m.gloves},trail:{l:'Punch trail',t:1,d:0},trailcol:{l:'Trail color',y:1,d:0,n:m=>m.trail||m.weapon},impact:{l:'Knockout flash',t:1,d:0},
 metal:{l:'Metal hits',t:1,d:0},swing:{l:'Swing whoosh',t:1,d:0}};
const TABS={Hitting:['power','guard','bones','knock'],Weapon:['weapon','hand','wsize','wcol','magic'],Enemies:['speed','tough'],'Slow mo':['combo','secs','words'],Looks:['gloves','glovecol','trail','trailcol','impact'],Sound:['metal','swing']};
const START=[['Brawler','Heavy fists that break guards',{art:0,power:250,guard:1,bones:30,gloves:1,glovecol:1,trail:1,swing:1,metal:1}],['Katana','Pull the trigger and it lights on fire',{art:1,weapon:1,magic:1,power:200,guard:1,bones:40}],['Ice sword','Freezes people slow',{art:2,weapon:2,magic:2,power:175,bones:30}],['Hammer','Sends them flying, with lightning',{art:3,weapon:4,magic:3,power:300,knock:200}],['Big bat','Home run',{art:4,weapon:3,wsize:130,power:250,knock:300}],['Axe','Heavy chops',{art:10,weapon:5,power:300,bones:80,guard:1}],['Slow motion','Combos slow time',{art:5,combo:3,secs:40,words:1,trail:1,trailcol:2}],['Surprise me','A random mod',null],['Empty','Start from nothing',{art:9}]];
const store={get:k=>{try{return localStorage.getItem('hm_'+k)||''}catch{return mem[k]||''}},set:(k,v)=>{mem[k]=v;try{localStorage.setItem('hm_'+k,v)}catch{}}},mem={};
let code=store.get('code'),mine=[],admin=false,view='mods',cur=null,tab='Hitting',timer=0,turn=0;
const $=s=>document.querySelector(s);
function el(t,a={},...k){const e=document.createElement(t);for(const[n,v]of Object.entries(a)){if(n==='class')e.className=v;else if(n.startsWith('on'))e.addEventListener(n.slice(2),v);else if(v!==false&&v!=null)e.setAttribute(n,v===true?'':v)}for(const c of k.flat())if(c!=null&&c!==false)e.append(c);return e}
const btn=(t,f,c='')=>el('button',{class:'btn '+c,type:'button',onclick:f},t);
async function api(fn,body={}){let r;try{r=await fetch(API+fn,{method:'POST',headers:{apikey:KEY,'Content-Type':'application/json'},body:JSON.stringify(body)})}catch{throw Error('No internet right now')}const j=await r.json().catch(()=>null);if(!r.ok)throw Error(j&&j.message||'Something went wrong');return j}
let tt=0;function say(t){const x=$('#toast');x.textContent=t;x.classList.add('on');clearTimeout(tt);tt=setTimeout(()=>x.classList.remove('on'),2600)}
const clean=(s,n)=>s.normalize('NFKD').replace(/[\u2018\u2019]/g,"'").replace(/[^ -~]/g,'').slice(0,n);
function parse(b){const m={name:'',by:'',about:'',art:9};for(const k in SET)m[k]=SET[k].d;for(const l of b.split('\n')){const i=l.indexOf('='),k=l.slice(0,i),v=l.slice(i+1);if(k==='name'||k==='by'||k==='about')m[k]=v;else if(k==='art')m.art=Math.min(10,Math.max(0,parseInt(v)||0));else if(SET[k])m[k]=Math.round(+v)||0}return m}
const text=m=>['name='+m.name,'by='+m.by,'about='+m.about,'art='+m.art,...Object.keys(SET).map(k=>k+'='+m[k])].join('\n');
const picture=r=>/^\/9j\/[A-Za-z0-9+/=]+$/.test(r.art||'')?'data:image/jpeg;base64,'+r.art:r.pic?from565(r.pic):'img/'+ART[parse(r.body).art]+'.jpg';
const pics={};function from565(b){if(pics[b.slice(0,60)+b.length+b.slice(-200)])return pics[b.slice(0,60)+b.length+b.slice(-200)];const s=atob(b),c=el('canvas');c.width=160;c.height=90;const x=c.getContext('2d'),d=x.createImageData(160,90);for(let i=0;i<14400;i++){const v=s.charCodeAt(i*2)|s.charCodeAt(i*2+1)<<8;d.data.set([(v>>11)*255/31,(v>>5&63)*255/63,(v&31)*255/31,255],i*4)}x.putImageData(d,0,0);return pics[b.slice(0,60)+b.length+b.slice(-200)]=c.toDataURL()}
const tidyCode=c=>c.toUpperCase().replace(/[^A-Z0-9]/g,'').slice(0,12),dash=c=>c.replace(/(.{4})(?=.)/g,'$1-');
function show(...k){const p=$('#page');p.replaceChildren(...k.filter(Boolean));bar()}
function bar(){
 const L=$('#linkBtn');L.textContent=code?'Linked':'Link headset';L.className='btn small '+(code?'go':'');L.onclick=()=>go('link');
 const N=[['mods','My mods'],['make','Make'],['online','Online']];if(admin)N.push(['approve','Approve']);
 $('#nav').replaceChildren(...N.map(([v,t])=>btn(t,()=>go(v),view===v||view==='edit'&&v==='mods'?'go':'')));
}
function go(v,x){if(timer){clearTimeout(timer);timer=0;push()}view=v;turn++;scrollTo(0,0);({mods:pMods,make:pMake,online:()=>pOnline(x||'',0),approve:pApprove,link:pLink,edit:pEdit})[v]()}
const wait=()=>show(el('div',{class:'spin',role:'img','aria-label':'Loading'}));
async function load(){const r=await api('hm_mine',{code});mine=r.mods;admin=r.admin}
async function pMods(){
 if(!code)return pLink();const t=turn;if(!mine.length)wait();try{await load()}catch(e){if(t===turn)show(el('div',{class:'panel empty'},el('p',{},e.message),btn('Try again',()=>go('mods'))));return}if(t!==turn)return;
 show(el('div',{class:'top'},el('h2',{},'My mods')),mine.length?el('div',{class:'cards'},mine.map(r=>card(r,()=>{cur=r;tab=parse(r.body).weapon?'Weapon':'Hitting';go('edit')}))):el('div',{class:'panel empty'},el('p',{},'Nothing here yet.'),el('p',{class:'dim'},'In the headset, open MODS, press PHONE and turn the link on. Or make your first mod now.'),btn('Make a mod',()=>go('make'),'go')));
}
function card(r,open,extra){const m=parse(r.body),st={waiting:['Waiting for an OK',''],shared:['Shared with everyone','ok'],refused:['Not accepted','']}[r.state];
 return el(open?'button':'div',{class:'card'+(open?'':' plain'),type:open?'button':null,onclick:open||(()=>{})},el('img',{class:'pic',src:picture(r),alt:'',loading:'lazy'}),el('h3',{},m.name||'No name'),el('p',{class:'by'},'By '+(m.by||'unknown')+(r.gets?' · '+r.gets+' got it':'')),el('p',{class:'about'},m.about||'No description yet.'),st?el('span',{class:'tag '+st[1]},st[0]):null,extra||null)}
function pMake(){
 if(!code)return pLink();
 show(el('div',{class:'top'},el('h2',{},'Pick a start')),el('p',{class:'dim'},'It works right away. Change anything after.'),el('div',{class:'cards'},START.map(([n,d,s])=>el('button',{class:'card',type:'button',onclick:e=>create(n,d,s,e.currentTarget)},el('img',{class:'pic',src:'img/'+ART[s?s.art:9]+'.jpg',alt:''}),el('h3',{},n),el('p',{class:'about'},d)))));
}
function fileFor(n){const b=(n.toLowerCase().replace(/[^a-z0-9]+/g,'_').replace(/^_|_$/g,'')||'mod').slice(0,26),has=f=>mine.some(m=>m.file===f)||gone.has(f);let f=b+'.mod',i=2;while(has(f))f=b+'_'+i+++'.mod';return f}
const gone=new Set;const dice=n=>Math.floor(Math.random()*n);
async function create(n,d,s,b){
 b.disabled=true;const m=parse('');m.by=store.get('by')||'ME';m.name=n==='Empty'?'MY MOD':n.toUpperCase();m.about=n==='Empty'?'':d+'.';
 if(s)Object.assign(m,s);else{m.name=['CRIMSON','FROZEN','MEGA','STREET','GOLDEN','WILD','SHADOW','TURBO'][dice(8)]+' '+['REAPER','TITAN','VIPER','STORM','BRAWL','GHOST','DRAGON','FURY'][dice(8)];const w=dice(6);Object.assign(m,{weapon:w,power:150+dice(9)*25,bones:dice(8)*10,guard:dice(2),knock:dice(3)?0:50+dice(8)*25,trail:1,trailcol:dice(9),swing:1});if(w)Object.assign(m,{wcol:dice(9),wsize:70+dice(10)*10,magic:1+dice(3),hand:dice(5)?dice(2):2,art:[0,1,2,4,3,10][w]});else Object.assign(m,{gloves:1,glovecol:1+dice(8),art:0});if(!dice(3))Object.assign(m,{combo:2+dice(5),secs:30})}
 try{if(!mine.length)await load();let base=m.name,i=2;while(mine.some(x=>parse(x.body).name===m.name))m.name=(base+' '+i++).slice(0,24);cur=await api('hm_save',{code,file:fileFor(m.name),body:text(m),pic:'',art:''});mine.unshift(cur);tab=m.weapon?'Weapon':'Hitting';go('edit');say('Made. It shows up in the headset by itself')}catch(e){b.disabled=false;say(e.message)}
}
let job=Promise.resolve(),pending=null;
function push(){if(!pending)return job;const p=pending;pending=null;job=job.then(async()=>{const s=$('#saved');try{const r=await api('hm_save',{code,...p});Object.assign(p.row,r);const i=mine.findIndex(x=>x.file===r.file);if(i>=0)mine[i]=p.row;if(s)s.textContent='Saved'}catch(e){if(s)s.textContent='Not saved';say(e.message)}});return job}
function edited(r,m,x={}){r.body=text(m);const s=$('#saved');if(s)s.textContent='Saving...';pending={...(pending&&pending.file===r.file?pending:{}),file:r.file,body:r.body,...x};Object.defineProperty(pending,'row',{value:r,enumerable:false});clearTimeout(timer);timer=setTimeout(()=>{timer=0;push()},700)}
function pEdit(){
 const r=cur,m=parse(r.body),img=el('img',{class:'pic',src:picture(r),alt:'Picture of this mod'}),title=el('h2',{},m.name),file=el('input',{type:'file',accept:'image/*',hidden:true,onchange:async e=>{const f=e.target.files[0];e.target.value='';if(!f)return;try{const p=await shrink(f);r.art=p.art;img.src=picture(r);edited(r,m,p);dropBtn.hidden=false}catch{say('That picture could not be read')}}});
 const dropBtn=btn('Remove picture',()=>{r.art='';img.src=picture(r);edited(r,m,{pic:'',art:''});dropBtn.hidden=true});dropBtn.hidden=!r.art;
 const rows=el('div'),tabs=el('div',{class:'tabs',role:'tablist'});
 const draw=()=>{tabs.replaceChildren(...Object.keys(TABS).map(t=>btn(t,()=>{tab=t;draw()},'small '+(t===tab?'go':'off'))));rows.replaceChildren(...TABS[tab].map(k=>line(k,m,()=>edited(r,m),draw)))};draw();
 const field=(k,n,l,big)=>{const i=el(big?'textarea':'input',{type:big?null:'text',maxlength:n,oninput:()=>{m[k]=clean(i.value,n).replace(/\n/g,' ');if(k==='name'){m.name=m.name.toUpperCase();title.textContent=m.name||'NO NAME'}if(k==='by')store.set('by',m.by);edited(r,m)}});i.value=m[k];return el('label',{class:'f'},l,i)};
 let sure=0;const del=btn('Delete',async()=>{if(!sure){sure=1;del.textContent='Sure?';setTimeout(()=>{sure=0;del.textContent='Delete'},3500);return}clearTimeout(timer);timer=0;pending=null;try{await job;await api('hm_delete',{code,file:r.file});gone.add(r.file);mine=mine.filter(x=>x!==r);go('mods');say('Deleted')}catch(e){say(e.message)}},'bad');
 const out=r.state==='shared'||r.state==='waiting',share=btn(out?'Stop sharing':'Share with everyone',async()=>{share.disabled=true;try{clearTimeout(timer);timer=0;await push();Object.assign(r,await api('hm_share',{code,file:r.file,wanted:!out}));say(out?'Not shared anymore':r.state==='shared'?'Shared':'Sent. It shows online after an OK');pEdit()}catch(e){share.disabled=false;say(e.message)}});
 const again=r.state==='shared'?btn('Update shared one',async()=>{again.disabled=true;try{clearTimeout(timer);timer=0;await push();Object.assign(r,await api('hm_share',{code,file:r.file,wanted:true}));say(r.state==='shared'?'Updated for everyone':'Sent for an OK');pEdit()}catch(e){again.disabled=false;say(e.message)}}):null;
 const copy=btn('Copy',async()=>{copy.disabled=true;try{await push();const c={...m,name:(m.name.slice(0,21)+' 2')};cur=await api('hm_save',{code,file:fileFor(c.name),body:text(c),pic:r.art&&img.naturalWidth?small(img):'',art:r.art||''});mine.unshift(cur);go('edit');say('Copied')}catch(e){copy.disabled=false;say(e.message)}});
 show(el('div',{class:'top'},btn('Back',()=>go('mods'),'small'),title,el('span',{id:'saved',class:'saved'})),el('div',{class:'edit'},
  el('div',{class:'shot stack'},el('div',{},img,file,btn(r.art?'Change picture':'Add picture',()=>file.click(),'wide'),dropBtn),el('div',{class:'panel stack'},field('name',24,'Name'),field('about',160,'Description',1),field('by',20,'Made by'))),
  el('div',{class:'stack'},el('div',{class:'panel'},tabs,rows),el('div',{class:'acts',style:'margin:0'},copy,share,again,del),{waiting:el('p',{class:'dim'},'Waiting for an OK before everyone can see it.'),refused:el('p',{class:'dim'},'This one was not accepted. You can change it and share again.')}[r.state]||null)));
}
function line(k,m,save,draw){
 const s=SET[k],dead=s.n&&!s.n(m),lab=el('div',{},el('b',{},s.l),s.h?el('small',{},s.h):null),c='row'+(dead?' dead':'');
 if(s.t){const b=btn(m[k]?'On':'Off',()=>{m[k]^=1;save();draw()},m[k]?'go':'off');b.setAttribute('aria-pressed',!!m[k]);b.setAttribute('aria-label',s.l);return el('div',{class:c},lab,b)}
 if(s.y)return el('div',{class:c},lab,el('div',{class:'sw fullw'},DYE.map(([n,h],i)=>el('button',{type:'button',class:m[k]===i?'on':'',style:'background:'+h,title:n,'aria-label':n,onclick:()=>{m[k]=i;save();draw()}},i?'':'–'))));
 if(s.c)return el('div',{class:c},lab,el('div',{class:'pick fullw'},s.c.map((n,i)=>btn(n,()=>{m[k]=i;if(k==='weapon'&&[0,1,2,3,4,9,10].includes(m.art))m.art=[m.art,1,2,4,3,10][i];save();draw();const p=document.querySelector('.shot .pic');if(p&&!cur.art)p.src=picture(cur)},'small '+(m[k]===i?'go':'off')))));
 const v=el('span',{class:'val'},s.f(m[k])),i=el('input',{type:'range',min:s.lo,max:s.hi,step:s.s,'aria-label':s.l}),paint=()=>i.style.setProperty('--p',(m[k]-s.lo)/(s.hi-s.lo)*100+'%');i.value=m[k];paint();
 i.addEventListener('input',()=>{let n=+i.value;if(k==='combo'&&n===1){n=m[k]>1?0:2;i.value=n}m[k]=n;v.textContent=s.f(n);paint();save()});i.addEventListener('change',()=>{if(k==='combo')draw()});return el('div',{class:c},lab,v,el('div',{class:'fullw'},i));
}
function cover(src,w,h){const c=el('canvas');c.width=w;c.height=h;const W=src.naturalWidth||src.width,H=src.naturalHeight||src.height,k=Math.max(w/W,h/H),x=c.getContext('2d');x.imageSmoothingQuality='high';x.fillStyle='#111';x.fillRect(0,0,w,h);x.drawImage(src,(w-W*k)/2,(h-H*k)/2,W*k,H*k);return c}
function small(src){const d=cover(cover(src,480,270),160,90).getContext('2d').getImageData(0,0,160,90).data;let s='';for(let i=0;i<14400;i++){const v=(d[i*4]>>3)<<11|(d[i*4+1]>>2)<<5|d[i*4+2]>>3;s+=String.fromCharCode(v&255,v>>8)}return btoa(s)}
async function shrink(f){const u=URL.createObjectURL(f);try{const i=new Image;i.src=u;await i.decode();let q=.82,a;do{a=cover(i,640,360).toDataURL('image/jpeg',q).split(',')[1];q-=.12}while(a.length>150000&&q>.2);return{pic:small(i),art:a}}finally{URL.revokeObjectURL(u)}}
async function pOnline(find,page){
 const t=++turn;wait();let L;try{L=await api('hm_shelf',{find,page})}catch(e){if(t===turn)show(el('div',{class:'panel empty'},el('p',{},e.message),btn('Try again',()=>pOnline(find,page))));return}if(t!==turn)return;
 const more=L.length>12;L=L.slice(0,12);const q=el('input',{type:'text',placeholder:'Search mods','aria-label':'Search mods',onkeydown:e=>{if(e.key==='Enter')pOnline(q.value,0)}});q.value=find;
 show(el('div',{class:'top'},el('h2',{},'Online mods')),el('div',{class:'search'},q,btn('Find',()=>pOnline(q.value,0))),L.length?el('div',{class:'cards'},L.map(r=>{const b=btn('Add to my mods',async()=>{if(!code)return go('link');b.disabled=true;try{if(!mine.length)await load();const m=parse(r.body);mine.unshift(await api('hm_save',{code,file:fileFor(m.name),body:text(m),pic:r.pic||'',art:r.art||''}));fetch(API+'hm_count',{method:'POST',headers:{apikey:KEY,'Content-Type':'text/plain'},body:String(r.id)}).catch(()=>{});b.textContent='Added';say('Added. It shows up in the headset')}catch(e){b.disabled=false;say(e.message)}},'go');return card(r,null,el('div',{class:'acts'},b))})):el('div',{class:'panel empty'},el('p',{},find?'Nothing found.':'No shared mods yet.'),el('p',{class:'dim'},find?'Try a shorter word.':'Open one of yours and press Share with everyone.')),(page||more)?el('div',{class:'acts',style:'margin-top:22px'},page?btn('Back',()=>pOnline(find,page-1)):null,more?btn('More',()=>pOnline(find,page+1)):null):null);
}
async function pApprove(){
 const t=turn;wait();let L;try{L=await api('hm_waiting',{code})}catch(e){if(t===turn)show(el('div',{class:'panel empty'},e.message));return}if(t!==turn)return;
 const do_=(r,ok)=>async()=>{try{await api('hm_judge',{code,mod_id:r.id,ok});say(ok?'Everyone can see it now':'Taken off');go('approve')}catch(e){say(e.message)}};
 show(el('div',{class:'top'},el('h2',{},'Approve mods')),L.length?el('div',{class:'cards'},L.map(r=>card(r,null,el('div',{class:'acts'},r.state==='waiting'?btn('OK, share it',do_(r,true),'go'):null,btn(r.state==='waiting'?'No':'Take down',do_(r,false),'bad'))))):el('div',{class:'panel empty'},'Nothing is waiting.'));
}
function pLink(){
 view='link';const i=el('input',{type:'text',class:'code',placeholder:'XXXX-XXXX-XXXX',autocomplete:'off',autocapitalize:'characters',spellcheck:'false','aria-label':'Code from the headset',oninput:()=>{i.value=dash(tidyCode(i.value))},onkeydown:e=>{if(e.key==='Enter')ok()}});if(code)i.value=dash(code);
 const ok=async()=>{const c=tidyCode(i.value);if(c.length!==12)return say('The code has 12 letters and numbers');try{const r=await api('hm_mine',{code:c});code=c;store.set('code',c);mine=r.mods;admin=r.admin;go('mods');say(mine.length?'Linked':'Linked. Turn the link on in the headset to bring your mods here')}catch(e){say(e.message)}};
 const w=el('input',{type:'text',placeholder:'Owner word',autocomplete:'off','aria-label':'Owner word'});
 show(el('div',{class:'top'},el('h2',{},'Link your headset')),el('div',{class:'stack'},el('div',{class:'panel stack'},el('ol',{},el('li',{},'Put the headset on and open Haymaker.'),el('li',{},'Press MODS, then PHONE.'),el('li',{},'Turn the link on and type the code here.')),i,btn(code?'Use this code':'Link',ok,'go wide'),el('p',{class:'dim',style:'margin:0'},'Anyone with your code can change your mods, so keep it to yourself.'),code?btn('Unlink this device',()=>{code='';mine=[];admin=false;store.set('code','');go('link')},'bad'):null),
  code&&!admin?el('details',{class:'panel'},el('summary',{class:'dim'},'I run the mod list'),el('div',{class:'stack',style:'margin-top:16px'},w,btn('Unlock approving',async()=>{try{await api('hm_claim',{code,word:w.value});admin=true;go('approve')}catch(e){say(e.message)}}))):null));
}
bar();go(code?'mods':'link');if(code)load().then(bar).catch(()=>{});
document.addEventListener('visibilitychange',()=>{if(document.hidden){if(timer){clearTimeout(timer);timer=0;push()}}else if(code&&view==='mods')pMods()});
