'use strict';
// A mod as a script you can read and write, and back into nodes. Both say exactly the same: nothing is lost on the way.
const LIB9={"Light beam":"33c44a6fb2ea32416a07","Thin beam":"5611217ef1bbad181c37","Heavy beam":"e89a870a1908302bcb51","Fiery beam":"93997d8acd3c64721382","Hum beam":"13d899028b7fbbc2f0bd","Pulse beam":"d5aa40db7110c1893042","Ray gun":"1794b2ff56d8a6ef8ab5","Big laser":"0216a5c61e5d482fee64","Deep laser":"4f90492980945164a03b","Sharp laser":"08b101cf494d92ac4532","Quick laser":"3fd404e6cda58e020a22","Energy shot":"6b19db612082bc02e602","Energy shot 2":"346f758043dbd8b25883","Force field":"f62d0186c3d61945b5c1","Force field 2":"0dcbc29558b235cdd594","Shield up":"f41b5f777d198319e32a","Energy field":"195095a9dbb4ed86e60f","Energy field 2":"b21cc2591346628f9cc0","Power drain":"9e10f05244232a95b7e3","Skill":"a118287b27f07a4d15ab","Rage":"b89be96b34473616a0a9","Power swell":"f5a46957d50249bd842c","Thruster":"e9d6556ab123330d638b","Rocket burn":"0cbc8ebf652d47767c7a","Engine hum":"0481e537c08103329cee","Teleport":"fc13adfe9cf435d02cb3","Warp out":"bc193ffe3fae36d5095b","Blink":"ba29f396dde1ac6174d7","Blink 2":"96c5b08d5b2981a7a498","Portal":"bdb2aac423c5d9e9e1c8","Time goes back":"e564352f65d3558ed8cc","Glitch":"7abf8ea6d09bc87f735e","Glitch 2":"c08476b680839afbbd6f","Broken signal":"3726d1f27800246a11b4","Static":"d304a2573ce8e34cae73","Atomize":"b83649999e9d3c1f7913","Scan":"4ef43bcf195ab74c47a8","Weird bend":"90e5b888b35abec169a6","Weird wobble":"1985a92aaed596eb5dc3","Weird drop":"32f38352ac95cbed4c35","Flame":"602e0b23b11a586bfd6c","Flamethrower":"670ad20e5de7d5bf2cad","Fireball":"cdcc9b1323e5ac2743b6","Crackling fire":"aa5af473672713e61cc5","Fire idle":"0c4fd8982698c3c4b19e","Lighter":"8b081e8314e85c93aa20","Fizz":"cf2511a90e2f18da0a11","Freeze":"e3dbae571a3a9e87d36f","Ice cracks":"bd7ab9ad93814deaf7b5","Ice breaks":"6cfa718d6abb34be9552","Ice shatters":"5a1510d6d8682d0cd6c2","Glass breaks":"03c7b64ad0af6c793f4e","Big glass breaks":"b9abe18a6d488744ffdd","Glass rain":"5a105e26eaf3649ccb17","Glass smash":"52f3b9523d44d373b85c","Lightning strike":"9971058f5d59b5f9d1a8","Spark":"06b0f4465fdc5dddd897","Electric scream":"259f344ca11d891f3dc6","Lamp flicker":"3521066b93f73c126a74","Crunchy explosion":"178289fcc25f667a7a56","Hard explosion":"3b90865c47c144ad9874","Deep boom":"5bd2842d276943874f2f","Deeper boom":"77315dd74ca095f12e6a","Blast":"1c05bda64a0a453aa526","Explosion":"b9e10c9e2ac3f745b255","Far explosion":"adf381b5eb3f45ca557f","Chunky explosion":"b3bf2f121cd31423a9c3","Space explosion":"9ce748fe0e4386a352cd","Crash":"a22f09478ebe8319acb7","Earth spell":"fc0c48305e561d63613d","Earthquake":"1330ddb785c6d3ff1495","Stone hit":"1f54185a29f22f3b4a91","Things break":"726e9d3f3ffe5869da7d","Things break 2":"41512b653ccc84b0c5fc","Rubble falls":"d03585b3ac96d30118ce","Wood splits":"ec62bf6e3dd8b7300fd1","Bones burst":"527234127974efcf55ff","Bone crunch":"97e1c21f1d46bc6ee241","Heavy hit":"862b8e8d0b0e39ed1376","Meat hit":"98096e3c6f47d5129c45","Meat hit 2":"5f1a7a94ffd560488749","Punch":"d3c373e0eb38e14965c7","Punch 2":"64e3679f260644c18e1e","Punch 3":"bdb317c1c78a109598d6","Metal hit":"bbd7012e28b2e1d5a564","Metal hit 2":"69f3ed8ee3f06e9d1cc5","Slam":"b3393967d2c0f014d59d","Thump":"48187b1416ee5192dd67","Mech stomp":"6c59e56fce790e1dba1d","Light sword":"fdb72a5e01b2dca3c8aa","Blade":"8b33623af6e6cf4e6eca","Blade 2":"c71b74b9251c4c78a5e5","Swish":"9c1b48e595b146f10eb5","Whoosh":"9e30be6a9f6d53bab19b","Whoosh 2":"13255e62d2f1e1154098","Flight":"f25f775121babf280b68","Wind":"c589b90c878aceef5790","Space wind":"1acc613ca15dbc1ba97e","Chain":"e9525220d752726863b7","Metal ding":"290dcee5ebe79ee0bf8e","Magic":"fe5abc3088a186d7baac","Magic 2":"2071a9bdc87e1d6ea181","Magic 3":"b334f7ece6de23363c98","Magic 4":"7a4a900466f867c04679","Magic 5":"36854fcfa0d25bb4ba15","Holy choir":"589aef865d09ea24b419","Healing":"ac1d7ea336edb7b3bc12","Chime":"f3d1556e907654f74cd0","Bell":"4f113ee4b770430b357c","Gong":"4093b4795d8832c5164f","Gong 2":"28dc0cc7bc4497622de4","Menacing":"0085f6dbc3fad405dd87","Spooky":"d684be0b06c1680667e6","Demon growl":"01f5d76a5630d402fb6f","Demon call":"90aec3a09b0a2444a989","Spirit shout":"c636b5b4987b77537d39","Beast growl":"3b2499f3df46734641a6","Roar":"399e933dd73aa68c707f","Roar 2":"2449c8697d11fac05ec7","Roar 3":"6f3970440d8278cde2bb","Dinosaur":"9b2da083a1d62487c322","Ghost moan":"45a8880b75e15f77c989","Ghost aaah":"21e58b4c489d21a201d7","Evil laugh":"82ecf3bdc7f11fa93ba3","Scream":"f97c04c642e9e73e34d4","Heartbeat":"7957d29c3f207f728951","Fast heartbeat":"0597d5c3f37282f51913","Splash":"21690198dc1cc9d44eae","Big splash":"ad93665378f5c94988c1","Bubbles":"fa24c11a951c11a76647","Slime":"bdd1c6e95b621a486a87","Slime 2":"53d1a43581292e1cc9e6"};
const LIBN=Object.fromEntries(Object.entries(LIB9).map(([n,i])=>[i,n]));
const TGW=['You','The one you hit','Close by','Everyone'],BWH=['At the hit','Your right hand','Your left hand','Around you','On every enemy','In front of you','Your mouth'],YN9=['no','yes'];
const at9=(i,d,m)=>[p=>Math.floor(p[i]/d)%m,(p,v)=>{p[i]+=(v-Math.floor(p[i]/d)%m)*d}],bit9=b=>[p=>p[9]&b?1:0,(p,v)=>{p[9]=p[9]&~b|(v?b:0)}];
// what every piece is called in a script: its number, its usual values, how long it usually lasts, then its words. e = one of a list, n = a number, t = seconds, m = meters
const SP={
 change:[1,[0,100],60,{what:['e',0,()=>VRN],to:['n',1],ease:['t',2]}],push:[2,[0,60,1,35,30],0,{way:['e',0,()=>DIRN],power:['n',1],who:['e',2,()=>WHOH],reach:['m',3],lift:['n',4]}],
 damage:[3,[30,1,30],0,{amount:['n',0],who:['e',1,()=>WHOH],reach:['m',2]}],set_on:[4,[1,1,35],60,{what:['e',0,()=>STN],who:['e',1,()=>WHOH],reach:['m',2]}],
 particles:[5,[0,0,30,50,40,40,60,0,0],0,{shape:['e',0,()=>SPN],flies:['e',1,()=>FLN],where:['e',8,()=>BWH],count:['n',2],speed:['n',3],size:['n',4],life:['t',5],falls:['n',6],spin:['n',7]},2],
 impact:[6,[4,60,60,0,0,20,0,0,100,0],8,{shape:['e',0,()=>LAN],size:['n',1],amount:['n',2],does:['e',at9(9,1000,10),()=>LCN],where:['e',at9(9,100,10),()=>LWN],turn:['n',3],spin:['n',4],grow:['n',5],x:['n',6],y:['n',7],solid:['n',8],look:['n',at9(9,1,100)]},2],
 words:[7,[0,50,0,0],24,{text:['say'],size:['n',1],x:['n',2],y:['n',3]},2],sound:[8,[10,90],0,{name:['snd',0],volume:['n',1]}],weapon:[9,[0],0,{does:['e',0,()=>['Power on','Power off','Call it','Drop it','Throw it']]}],
 buzz:[10,[80,0],4,{power:['n',0],hand:['e',1,()=>['Both','Right','Left']]}],meter:[11,[0,0,10],0,{which:['e',0,()=>['Meter 1','Meter 2']],does:['e',1,()=>['Add','Take away','Set to']],amount:['n',2]}],
 damage_timer:[15,[12,10,1,35,0,0,0,1,9,45],80,{damage:['n',0],every:['t',1],who:['e',2,()=>WHOH],reach:['m',3],spreads:['n',4],also:['e',5,()=>ALN],part:['e',6,()=>PTN],look:['e',7,()=>['Nothing',...SPN]],flies:['e',8,()=>FLN],size:['n',9]},2],
 aura:[16,[0,7,20,40,40,0,50,1,35,0],80,{shape:['e',0,()=>SPN],flies:['e',1,()=>FLN],where:['e',7,()=>WHA],count:['n',2],speed:['n',3],size:['n',4],spin:['n',5],falls:['n',6],reach:['m',8],part:['e',9,()=>PTN]},2],
 body:[17,[0,50,0,35,0],40,{what:['e',0,()=>BON],power:['n',1],who:['e',2,()=>WHOH],reach:['m',3],part:['e',4,()=>PTN]}],
 zone:[18,[25,10,15,0,1,30,0,1,40],80,{where:['e',6,()=>ZAT],size:['n',0],damage:['n',2],every:['t',1],sets_on:['e',3,()=>['Nothing',...STN.slice(1)]],pulls:['e',4,()=>ZPN],power:['n',5],look:['e',7,()=>['Nothing',...SPN]],look_size:['n',8]},2],
 fly:[19,[5,60,2,1],60,{way:['e',0,()=>FWN],speed:['n',1],until:['e',2,()=>['Its time is up','You let go of the button','You press it again']],after:['e',3,()=>['You fall','You hang in the air']]}],heal:[20,[25],0,{amount:['n',0]}],
 after_images:[21,[0,5,4,35,0],30,{who:['e',0,()=>WHON],count:['n',1],every:['t',2],reach:['m',3],colored:['e',4,()=>YN9]},1],cut:[22,[0,0,12,60,0],6,{what:['e',0,()=>CPN],with:['e',1,()=>CHN],size:['n',2],force:['n',3],only_finished:['e',4,()=>YN9]}],
 shoot:[23,[0,0,60,5,25,20,100,0,0,0],0,{what:['e',1,()=>GLN],from:['e',0,()=>GFN],speed:['n',2],size:['n',3],damage:['n',4],push:['n',5],count:['n',at9(6,100,100)],spread:['n',at9(6,1,100)],falls:['n',7],sets_on:['e',at9(8,1,10),()=>['Nothing',...STN.slice(1)]],blast:['n',at9(8,10,10)],through:['e',bit9(1),()=>YN9],cuts:['e',bit9(2),()=>YN9],follows:['e',bit9(4),()=>YN9],magazine:['n',[p=>MAGN[p[9]>>4],(p,v)=>{const k=Math.max(0,MAGN.indexOf(v));p[9]=p[9]&15|k<<4}]]},2],
 animation:[24,[0,100,0,35,0,0],0,{number:['e',0,()=>['1','2','3','4']],speed:['n',1],who:['e',2,()=>WHON],reach:['m',3],repeats:['e',4,()=>YN9],cannot_be_stopped:['e',5,()=>YN9]}],
 big_effect:[25,[0,0,30,50,20,95],40,{what:['e',0,()=>BGN],where:['e',1,()=>BGW],size:['m',2],amount:['n',3],spin:['n',4],solid:['n',5]},2],tag:[26,[0,1,0,35],100,{does:['e',0,()=>['Put it on','Take it off','Flip it']],who:['e',1,()=>TGW],name:['tag',2],reach:['m',3]}],
 blood:[28,[0,10,100,30,0,0],0,{what:['e',0,()=>GOR],count:['n',1],size:['n',2],way:['e',4,()=>GOD],reach:['m',3],who:['e',5,()=>WHOH]}]};
const SPT=Object.fromEntries(Object.entries(SP).map(([n,s])=>[s[0],n]));
const nz9=s=>String(s).toLowerCase().replace(/[^a-z0-9]+/g,''),q9=s=>'"'+String(s).replace(/"/g,"'")+'"',sec9=v=>v>=32767?'endless':+(v/20).toFixed(2)+'s';
const get9=(d,p)=>Array.isArray(d)?d[0](p):p[d],put9=(d,p,v)=>{Array.isArray(d)?d[1](p,v):p[d]=v};
function blank9(n){const s=SP[n],b=P(s[0],0,s[2],s[1]);return b}
function say9(m,b){const n=SPT[b.t],s=SP[n],D=blank9(n),o=[];if(b.t===T_VAR)D.p[1]=null;
 Object.entries(s[3]).forEach(([k,f],i)=>{let v;if(f[0]==='say')v=q9(b.say||'');else if(f[0]==='snd'){const own=isOwn(b.p[0]),id=own?m[ownKey(b.p[0])]:'';v=q9(own?LIBN[id]||(b.p[0]?SNN[b.p[0]]:'My own'):SNN[b.p[0]])}else if(f[0]==='tag')v=q9(tagN(m,b.p[2]));else{const x=get9(f[1],b.p);if(i&&x===get9(f[1],D.p))return;v=f[0]==='e'?q9(f[2]()[x]??x):f[0]==='t'?sec9(x):f[0]==='m'?+(x/10).toFixed(1)+'m':String(x)}o.push(i?k+': '+v:v)});
 if(s[4]&&b.c1!==0xF3A51C)o.push('color: '+hx(b.c1));if(s[4]>1&&b.c2!==0x141416)o.push('color2: '+hx(b.c2));if(b.len!==s[2])o.push('lasts: '+sec9(b.len));return n+'('+o.join(', ')+')'}
const CV9={4:'at_least',5:'at_least',6:'at_least',7:'at_least',11:'within',15:'percent',16:'percent',17:'percent',18:'move',19:'tag',20:'tag',21:'percent'};
const cond9=(m,c,n)=>{const k=CV9[c];return k?', '+k+': '+(k==='move'?q9(m.moves[n]?.name||'?'):k==='tag'?q9(tagN(m,n)):k==='within'?+((n||8)/10).toFixed(1)+'s':k==='percent'?n+'%':n):''};
function toScript(m){const o=['// '+(m.name||'MY MOD'),''],set=Object.keys(SET).filter(k=>!SET[k].old&&m[k]!==SET[k].d);for(const k of set){const s=SET[k],v=m[k];o.push(k+' = '+(s.t?v?'on':'off':s.y?q9(DYE[v][0]):s.c?q9(s.c[v]):v>=32767?'endless':v)+'   // '+s.l)}if(set.length)o.push('');
 for(const v of m.moves){let h='move '+q9(v.name)+' (when: '+q9(EVN[v.w]);if(v.w===6)h+=', hits: '+v.n;if(v.w===13||v.w===32)h+=', every: '+v.n+'s';if(v.w===23||v.w===24)h+=', at: '+v.n;if(v.cond)h+=', only_if: '+q9(CDN[v.cond])+cond9(m,v.cond,v.cn);if(v.odds<100)h+=', chance: '+v.odds+'%';if(v.cool)h+=', rest: '+v.cool/2+'s';o.push(h+')');
  let t=0;const L=v.b.map((b,i)=>({b,i})).sort((a,c)=>a.b.at-c.b.at||a.i-c.i);for(const{b}of L){if(b.at>t){o.push('  wait '+sec9(b.at-t));t=b.at}const p=b.p;
   if(b.t===T_CHECK)o.push('  '+(p[3]?'wait_until':'if')+'('+q9(CDN[p[0]])+cond9(m,p[0],p[1])+(p[2]&&!p[3]?', else: '+q9(m.moves[p[2]-1]?.name||'?'):'')+')');
   else if(b.t===T_RUN)o.push('  '+(p[1]?'stop':'run')+'('+q9(m.moves[p[0]]?.name||'?')+')');else if(b.t===T_LOOP)o.push('  again('+(p[0]>199?'endless':p[0])+(p[1]?', from: '+sec9(p[1]):'')+')');
   else if(b.t===T_ROLL)o.push('  roll('+[0,1,2,3].filter(k=>p[k]).map(k=>p[k]+'% -> '+(p[4+k]>1?q9(m.moves[p[4+k]-2]?.name||'?'):p[4+k]?'nothing':'go_on')).join(', ')+(p[8]?', each_miss: '+p[8]+'%':'')+')');
   else o.push('  '+say9(m,b))}o.push('end','')}return o.join('\n').trimEnd()+'\n'}
// ---- back: every line is looked at on its own, so one mistake never takes the rest with it
function args9(s){const o=[];let c='',q=0,d=0;for(const h of s){if(h==='"')q^=1;if(!q&&h===','){o.push(c);c='';continue}c+=h}if(c.trim())o.push(c);return o.map(x=>{x=x.trim();const m=/^([A-Za-z_]\w*)\s*[:=]\s*([\s\S]*)$/.exec(x);return m?[m[1].toLowerCase(),m[2].trim()]:[null,x]})}
const str9=s=>{const m=/^"([\s\S]*)"$/.exec(s.trim())||/^'([\s\S]*)'$/.exec(s.trim());return m?m[1]:s.trim()};
function pick9(L,s,what){const w=nz9(str9(s)),N=L.map(x=>x==null?'\u0000':nz9(x));let k=N.indexOf(w);if(k>=0)return k;if(w){const a=N.map((x,i)=>x.startsWith(w)?i:-1).filter(i=>i>=0);if(a.length)return a[0];const b=N.map((x,i)=>x.includes(w)?i:-1).filter(i=>i>=0);if(b.length===1)return b[0]}throw Error('I do not know "'+str9(s)+'"'+(what?' for '+what:'')+'. Pick one of: '+L.filter(x=>x!=null&&x!=='').slice(0,40).join(', '))}
const num9=(s,w)=>{const x=parseFloat(str9(s));if(!isFinite(x))throw Error((w||'This')+' needs a number, not '+s);return x},time9=(s,w)=>/^"?(endless|forever)/i.test(s.trim())?32767:Math.round(num9(s,w)*20);
const yes9=s=>/^(on|yes|true|1)$/i.test(str9(s))?1:/^(off|no|false|0)$/i.test(str9(s))?0:null;
function fromScript(src,old){const m=parse(''),E=[],err=(n,t)=>E.push([n,t]);for(const k of['name','by','about','art','on','lock','from'])if(old)m[k]=old[k];if(old){m.more=[...old.more];for(const k of Object.keys(FILES))m[k]=old[k]}for(const k in SET)m[k]=SET[k].d;m.moves=[];m.says=[];m.tags=[];
 const later=[],L=src.replace(/\r/g,'').replace(/[\u201c\u201d]/g,'"').replace(/[\u2018\u2019]/g,"'").replace(/\u2192/g,'->').split('\n');let v=null,t=0;
 const tag=s=>{const n=clean(str9(s),12).toUpperCase();if(!n)throw Error('A tag needs a name');let k=m.tags.indexOf(n);if(k<0){for(k=0;k<8&&m.tags[k];k++);if(k>7)throw Error('A mod can hold 8 tags');m.tags[k]=n}return k};
 const move=(s,set,n)=>{const w=nz9(str9(s));later.push([n,()=>{let k=m.moves.findIndex(q=>nz9(q.name)===w);if(k<0)k=m.moves.findIndex(q=>nz9(q.name)===nz9(clean(str9(s),16)));if(k<0)throw Error('There is no move called "'+str9(s)+'"');set(k)}])};
 const snd=s=>{const n=nz9(str9(s)),k=SNN.findIndex(x=>nz9(x)===n);if(k>=0)return k;const l=Object.keys(LIB9).find(x=>nz9(x)===n)||Object.keys(LIB9).find(x=>nz9(x).startsWith(n));if(!l)throw Error('There is no sound called "'+str9(s)+'". Look at the list of words under the script');const id=LIB9[l],S=[0,13,14,15];let q=S.find(x=>m[ownKey(x)]===id);if(q==null){const used=new Set(m.moves.flatMap(z=>z.b.filter(b=>b.t===T_SOUND).map(b=>b.p[0])));q=S.find(x=>!used.has(x)&&!src.toLowerCase().includes('"'+SNN[x].toLowerCase()+'"'));if(q==null)throw Error('A mod can hold 4 sounds from the library, and this is number 5');m[ownKey(q)]=id}return q};
 const cond=(A,n,put)=>{const c=pick9(CDN,A[0][1],'the question');put(c,CDD[c]||0);const k=CV9[c],a=A.find((x,i)=>i&&(x[0]===k||k==='percent'&&(x[0]==='chance'||x[0]==='at_most')||k==='at_least'&&x[0]==='value'));if(a){if(k==='move')move(a[1],i=>put(c,i),n);else put(c,k==='tag'?tag(a[1]):k==='within'?Math.round(num9(a[1],'within')*10):Math.round(num9(a[1],k)))}else if(k==='tag'||k==='move')throw Error('This question needs '+k+': "NAME"');return c};
 L.forEach((raw,i)=>{const n=i+1;let s=raw.trim();if(!s||/^(\/\/|--|#)/.test(s))return;{let q=0,k=0;for(;k<s.length;k++){if(s[k]==='"')q^=1;if(!q&&(s.startsWith('//',k)||s.startsWith(' --',k)))break}s=s.slice(0,k).trim().replace(/;$/,'')}if(!s||/^(end|\}|\)|\{)$/i.test(s)){if(/^(end|\})$/i.test(s))v=null;return}
  try{let q=/^(?:move|function|on)\s+("[^"]*"|'[^']*'|\w+)\s*(?:\((.*)\))?\s*[:{]?$/i.exec(s);
   if(q){if(m.moves.length>=NMV)throw Error('A mod can hold '+NMV+' moves');v={name:clean(str9(q[1]),16).toUpperCase()||'MOVE',w:18,n:1,cond:0,cn:0,odds:100,cool:0,b:[]};t=0;m.moves.push(v);const A=args9(q[2]||''),f=(...k)=>A.find(a=>k.includes(a[0]));const w=f('when')||A.find(a=>!a[0]);if(w)v.w=pick9(EVN,w[1],'when');v.n=v.w===6?3:v.w===13?10:v.w===32?5:v.w===23||v.w===24?100:1;const N=f('hits','every','at');if(N)v.n=lim(num9(N[1],N[0]),1,32000);const C=f('chance');if(C)v.odds=lim(num9(C[1],'chance'),1,100);const R=f('rest','cooldown','cool');if(R)v.cool=lim(num9(R[1],'rest')*2,0,32000);
    const O=A.findIndex(a=>a[0]==='only_if');if(O>=0){const z=v;cond([[null,A[O][1]],...A.slice(O+1)],n,(c,x)=>{z.cond=c;z.cn=x})}const bad=A.find(a=>a[0]&&!['when','hits','every','at','chance','rest','cooldown','cool','only_if','at_least','within','percent','move','tag','value','at_most'].includes(a[0]));if(bad)throw Error('A move does not know the word "'+bad[0]+'"');return}
   q=/^([a-z]\w*)\s*=\s*(.+)$/i.exec(s);if(q&&!/\(/.test(q[1])){let k=q[1].toLowerCase();if(!SET[k])k=Object.keys(SET).find(x=>nz9(SET[x].l)===nz9(k));if(!k||SET[k].old)throw Error('There is no setting called "'+q[1]+'"');const d=SET[k],y=yes9(q[2]);m[k]=d.t?y??(num9(q[2])?1:0):d.y?pick9(DYE.map(x=>x[0]),q[2],d.l):d.c?pick9(d.c,q[2],d.l):/endless/i.test(q[2])?32767:y===0&&/[a-z]/i.test(q[2])?d.lo:lim(num9(q[2],d.l),d.lo,k==='secs'||k==='bleed'||k==='stun'?32767:d.hi);return}
   if(!v)throw Error('This has to be inside a move. Start one with: move "NAME" (when: "A punch lands")');
   q=/^wait\s*\(?\s*([\d.]+)\s*s?(?:ec\w*)?\s*\)?$/i.exec(s);if(q){t=lim(t+num9(q[1])*20,0,32000);return}
   q=/^([a-z_]\w*)\s*\((.*)\)$/i.exec(s)||/^([a-z_]\w*)\s*$/i.exec(s);if(!q)throw Error('I cannot read this. A line looks like: push("Up", power: 80)');if(pieces(m)>=NBK)throw Error('A mod can hold '+NBK+' pieces');const w=q[1].toLowerCase(),A=args9(q[2]||''),z=v,add=(T,len,p)=>{const b=P(T,t,len,p);z.b.push(b);return b};
   if(w==='if'||w==='wait_until'){if(!A.length)throw Error('What should be true?');const b=P(T_CHECK,t,0,[0,0,0,w==='if'?0:1]);cond(A,n,(c,x)=>{b.p[0]=c;b.p[1]=x});const e=A.find(a=>a[0]==='else'||a[0]==='if_not');if(e&&w==='if'&&!/^"?(stop|nothing)/i.test(e[1]))move(e[1],k=>b.p[2]=k+1,n);z.b.push(b);return}
   if(w==='run'||w==='stop'){const b=add(T_RUN,0,[0,w==='run'?0:1]);move(A[0]?.[1]||'',k=>b.p[0]=k,n);return}
   if(w==='again'||w==='loop'||w==='repeat'){const f=A.find(a=>a[0]==='from'),x=A.find(a=>!a[0]||a[0]==='times')?.[1]||'3';add(T_LOOP,0,[/endless|forever/i.test(x)?200:lim(num9(x),1,200),f?time9(f[1]):0]);return}
   if(w==='roll'||w==='gacha'||w==='chance'){const b=P(T_ROLL,t,0,[0,0,0,0,1,1,1,1,0]);let k=0;for(const[a,x]of A){if(a){if(['each_miss','luck','pity'].includes(a))b.p[8]=lim(num9(x),0,100);else throw Error('A roll does not know the word "'+a+'"');continue}const g=/^([\d.]+)\s*%?\s*(?:->|=>|:)\s*(.+)$/.exec(x);if(!g)throw Error('An outcome looks like: 20% -> "BIG HIT"');if(k>3)throw Error('A roll can have 4 outcomes');const j=k++;b.p[j]=lim(+g[1],0,100);if(/^"?go.?on/i.test(g[2]))b.p[4+j]=0;else if(!/^"?nothing"?$/i.test(g[2]))move(g[2],h=>b.p[4+j]=h+2,n)}if(!k)throw Error('A roll needs outcomes, like: 20% -> "BIG HIT", 80% -> nothing');z.b.push(b);return}
   const S=SP[w];if(!S)throw Error('I do not know "'+w+'". Look at the list of words under the script');const b=blank9(w);b.at=t;const K=Object.keys(S[3]);let pos=0;if(w==='change'&&A[0]){const x=pick9(VRN,A[0][1],'what');b.p[0]=x;b.p[1]=VDEF[x]}
   for(const[a,x]of A){if(a==='color'||a==='colour'||a==='color2'){const c=/^"?#?([0-9a-f]{6})"?$/i.exec(x);if(!c)throw Error('A color looks like #ff6a12');b[a==='color2'?'c2':'c1']=parseInt(c[1],16);continue}if(a==='lasts'||a==='for'){b.len=time9(x,'lasts');continue}const k=a||K[pos++],f=S[3][k];if(!f)throw Error(w+' does not know the word "'+(a||x)+'". It knows: '+K.join(', ')+(S[4]?', color':'')+', lasts');
    if(f[0]==='say')b.say=clean(str9(x),20).toUpperCase();else if(f[0]==='snd')b.p[0]=snd(x);else if(f[0]==='tag')b.p[2]=tag(x);else put9(f[1],b.p,f[0]==='e'?(()=>{const l=f[2](),y=l===YN9?yes9(x):null;return y??pick9(l,x,k)})():f[0]==='t'?time9(x,k):f[0]==='m'?Math.round(num9(x,k)*10):Math.round(num9(x,k)))}
   if(w==='words'&&new Set([...m.moves.flatMap(q=>q.b.filter(c=>c.t===T_WORDS).map(c=>c.say)),b.say]).size>NSY)throw Error('A mod can hold '+NSY+' different texts');z.b.push(tidyP(b))}catch(e){err(n,e.message)}});
 for(const[n,f]of later)try{f()}catch(e){err(n,e.message)}for(const q of m.moves)q.b.forEach(tidyP);return{m,errors:E.sort((a,b)=>a[0]-b[0])}}
// the list of words, made from the same table
function words9(){const u=(n,f)=>'  '+n+': '+(f[0]==='e'?f[2]().filter(x=>x!=null).join(' | '):f[0]==='t'?'seconds, like 0.5s':f[0]==='m'?'meters, like 3.5m':f[0]==='say'?'your text':f[0]==='tag'?'a name':f[0]==='snd'?SNN.filter((x,i)=>i&&(i<13||i>15)).join(' | ')+' | '+Object.keys(LIB9).join(' | '):'a number');
 return[['When a move starts',EVN.filter(Boolean).map(x=>'  '+x).join('\n')],['Rules','wait 0.5s\nif("It landed", else: "OTHER MOVE")\nwait_until("Meter 1 is at least", at_least: 50)\nroll(20% -> "BIG HIT", 80% -> nothing, each_miss: 5%)\nrun("OTHER MOVE")\nstop("OTHER MOVE")\nagain(3, from: 0.1s)\nagain(endless)\n\nWhat you can ask:\n'+CDN.map(x=>'  '+x).join('\n')],['Settings',Object.entries(SET).filter(([k,s])=>!s.old).map(([k,s])=>k+' = '+(s.t?'on | off':s.y?DYE.map(x=>x[0]).join(' | '):s.c?s.c.join(' | '):s.lo+' to '+s.hi)+'   // '+s.l).join('\n')],...Object.entries(SP).map(([n,s])=>[n+'(...)',Object.entries(s[3]).map(([k,f])=>u(k,f)).join('\n')+(s[4]?'\n  color: #ff6a12'+(s[4]>1?'\n  color2: #ffffff':''):'')+(s[2]?'\n  lasts: seconds, or endless':'')])]}
function pScript(){
 if(!code)return pLink();const r=cur,m=r?parse(r.body):null,T=el('textarea',{class:'scr9',spellcheck:'false',autocapitalize:'off',autocorrect:'off',autocomplete:'off','aria-label':'The script of this mod'}),E=el('div',{class:'errs'});
 const key='sc_'+(r?r.file:'new');T.value=m&&(m.moves.length||Object.keys(SET).some(k=>m[k]!==SET[k].d))?toScript(m):store.get(key)||'// Change this, then press Turn into nodes\npower = 150\n\nmove "BIG HIT" (when: "A heavy punch lands", rest: 1s)\n  roll(30% -> "LUCKY", 70% -> nothing, each_miss: 10%)\nend\n\nmove "LUCKY" (when: "Only when another move runs it")\n  big_effect("Explosion", size: 1.8m)\n  sound("Explosion")\n  push("Away from you", power: 90)\n  wait 0.2s\n  words("LUCKY!")\nend\n';
 const jump=n=>{const L=T.value.split('\n'),a=L.slice(0,n-1).join('\n').length+(n>1?1:0);T.focus();T.setSelectionRange(a,a+L[n-1].length);T.scrollTop=Math.max(0,(n-4)*23)};
 const show9=L=>E.replaceChildren(...L.map(([n,t])=>el('button',{type:'button',onclick:()=>jump(n)},el('b',{},'Line '+n+': '),t)));let tm=0;T.addEventListener('input',()=>{store.set(key,T.value);clearTimeout(tm);tm=setTimeout(()=>show9(fromScript(T.value,m).errors.slice(0,6)),900)});
 const use=btn('Turn into nodes',async()=>{const{m:n,errors}=fromScript(T.value,m);show9(errors);if(errors.length){say(errors.length===1?'One line needs a fix':errors.length+' lines need a fix');E.scrollIntoView({block:'center'});return}if(!n.moves.length&&!Object.keys(SET).some(k=>n[k]!==SET[k].d))return say('There is nothing in it yet');use.disabled=true;try{mi=0;bi=-1;tab='Nodes';if(r){nView=null;edited(r,n);go('edit')}else{if(!mine.length)await load();const t=/^\s*(?:\/\/|#|--)\s*(.{1,24})/.exec(T.value);n.name=clean(t&&!/change this/i.test(t[1])?t[1]:'MY SCRIPT',24).trim().toUpperCase()||'MY SCRIPT';n.by=store.get('by');n.on=1;n.about=describe(n)||'Written as a script.';cur=await api('hm_save',{code,file:fileFor(n.name),body:text(n)});rev=Math.max(rev,cur.rev);mine.unshift(cur);store.set(key,'');go('edit')}say('Your script is nodes now')}catch(e){use.disabled=false;say(e.message)}},'go wide');
 show(el('div',{class:'top'},btn('Back',()=>go(r?'edit':'make'),'small'),el('h2',{},r?'Script':'Write a script')),el('p',{class:'dim'},r?'This is your mod, written out. Change it here or in the nodes: both are the same mod.':'Write it or paste it, then turn it into nodes.'),T,E,use,el('div',{class:'acts2',style:'margin-top:12px'},btn('Copy',async()=>{try{await navigator.clipboard.writeText(T.value);say('Copied')}catch{T.select();say('Hold the text and press Copy')}}),btn('Paste',async()=>{try{const t=await navigator.clipboard.readText();if(!t.trim())return say('There is nothing to paste');T.value=t;T.dispatchEvent(new Event('input'));say('Pasted')}catch{T.focus();say('Hold the box and press Paste')}}),r&&m.moves.length?btn('Undo my changes',()=>{T.value=toScript(m);show9([])},'small'):null),
  el('details',{class:'mo',style:'margin-top:22px'},el('summary',{},'All words you can use'),el('div',{class:'words9'},words9().map(([h,b])=>el('details',{class:'pw'},el('summary',{},el('b',{},h)),el('div',{class:'pwb'},el('pre',{},b)))))))}
// ---- the big ready made mods, written as scripts. Open one and press Script to see how it is done
const READY9={
flash:{name:'BLACK FLASH',about:'Every heavy punch rolls the dice. Land a Black Flash and you are in the zone: harder hits and much better odds.',src:`
power = 130
move "HEAVY HIT" (when: "A heavy punch lands", rest: 0.5s)
  if("You have the tag", tag: "ZONE", else: "FIRST ROLL")
  roll(60% -> "BLACK FLASH", 40% -> "NOT YET", each_miss: 20%)
end
move "FIRST ROLL" (when: "Only when another move runs it")
  roll(20% -> "BLACK FLASH", 80% -> "NOT YET", each_miss: 5%)
end
move "NOT YET" (when: "Only when another move runs it")
  particles("Bolt", flies: "Burst", count: 10, speed: 45, size: 28, life: 0.5s, color: #d8141c, color2: #0a0a0e)
end
move "BLACK FLASH" (when: "Only when another move runs it")
  change("Game clock", 5, ease: 0.1s, lasts: 0.35s)
  impact("Whole page", solid: 96, does: "Snaps to the second color", grow: 0, amount: 0, color: #0a0a0e, color2: #f4f4f8, lasts: 0.45s)
  impact("Thin lightning", size: 55, amount: 90, grow: 30, does: "Shakes", color: #d8141c, lasts: 0.45s)
  impact("Cracks", size: 40, amount: 60, grow: 40, does: "Snaps to the second color", look: 5, color: #ffffff, color2: #0a0a0e, lasts: 0.45s)
  big_effect("Shockwave", where: "At the hit", size: 2.6m, amount: 70, solid: 100, color: #d8141c, color2: #0a0a0e, lasts: 0.8s)
  sound("Lightning strike", volume: 100)
  buzz(100, lasts: 0.4s)
  wait 0.05s
  impact("Thin lightning", size: 70, amount: 70, look: 11, does: "Shakes", color: #0a0a0e, lasts: 0.45s)
  sound("Deep boom", volume: 100)
  wait 0.05s
  damage(60, who: "The one you hit", reach: 3m)
  push("Away from you", power: 100, who: "The one you hit", lift: 25)
  blood("Splatter on the walls", count: 10, reach: 4m)
  body("Break a bone", who: "The one you hit", lasts: 0.2s)
  particles("Bolt", flies: "Burst", count: 44, speed: 80, size: 45, life: 1s, color: #d8141c, color2: #0a0a0e)
  tag("Put it on", who: "You", name: "ZONE", lasts: 12s)
  change("Punch power", 260, lasts: 12s)
  aura("Bolt", flies: "Around him", where: "Your right hand", count: 12, speed: 80, size: 26, color: #d8141c, color2: #0a0a0e, lasts: 12s)
  aura("Bolt", flies: "Around him", where: "Your left hand", count: 12, speed: 80, size: 26, color: #d8141c, color2: #0a0a0e, lasts: 12s)
  words("BLACK FLASH", size: 60, color: #d8141c, color2: #0a0a0e, lasts: 1.2s)
end`},
gore:{name:'GORE',about:'Blood everywhere: walls, floor, bodies, your hands. Teeth fly, pools spread. Turn all of it up or down under Gore.',src:`
blood = 300
splat = 75
pool = 200
wet = 80
teeth = 40
move "HEAVY HIT" (when: "A heavy punch lands")
  blood("Splatter on the walls", count: 8, size: 80, reach: 4.5m)
  blood("Spray in the air", count: 16, reach: 4m)
end
move "HEAD SHOT" (when: "You hit the head")
  blood("Spray in the air", count: 18, reach: 5m)
  roll(35% -> "TEETH", 65% -> nothing, each_miss: 10%)
end
move "TEETH" (when: "Only when another move runs it")
  blood("Teeth fly out", count: 3)
  sound("Crunch", volume: 60)
end
move "KNOCKOUT" (when: "Someone is knocked out")
  blood("Splatter on the walls", count: 24, size: 110, way: "All around", reach: 4m)
  sound("Splat", volume: 80)
  wait 0.6s
  blood("Pool under him", count: 3)
end
move "FINISHED" (when: "Someone dies", rest: 1s)
  blood("Spray in the air", count: 24, way: "Up", reach: 6m)
  blood("Splatter on the walls", count: 10, way: "All around", reach: 3m)
  again(5, from: 0s)
  wait 0.25s
  blood("Pool under him", count: 5)
end
move "CUTS" (when: "Your weapon hits")
  blood("Splatter on the walls", count: 10, size: 70, reach: 5m)
  blood("Blood on his body", count: 3)
end
move "SOAKED" (when: "You land a combo", hits: 5)
  blood("Blood on your hands", count: 5)
  sound("Meat hit", volume: 70)
end`},
gauntlet:{name:'INFINITY GAUNTLET',about:'Six stones. Trigger: Power. Stick click: Space. X: Reality. B: Soul. A: Time. Y: Mind. Raise your fist and smack for the snap.',src:`
power = 300
guard = on
gloves = on
glovecol = "Gold"
move "TITAN" (when: "Always, while the mod is on")
  change("Your health", 500)
  change("Grab strength", 100)
end
move "POWER STONE" (when: "You pull the right trigger", only_if: "Your hands are empty", rest: 3s)
  aura("Ball", flies: "Suck in", where: "Your right hand", count: 30, speed: 70, size: 30, color: #c04dff, color2: #ffffff, lasts: 0.6s)
  sound("Power swell")
  wait 0.6s
  shoot("Beam", from: "Your right fist", size: 26, damage: 90, push: 90, blast: 5, through: yes, color: #f2d0ff, color2: #9a1ff0, lasts: 1.2s)
  big_effect("Distortion", where: "Your right hand", size: 0.8m, amount: 60, spin: 40, color: #ffffff, color2: #9a1ff0, lasts: 1.2s)
  sound("Beam", volume: 100)
  buzz(100, hand: "Right", lasts: 1.2s)
end
move "SPACE STONE" (when: "You click the left stick", rest: 1s)
  big_effect("Portal", where: "In front of you", size: 1.2m, amount: 60, spin: 60, color: #40a0ff, color2: #1030c0, lasts: 0.8s)
  sound("Portal")
  wait 0.1s
  fly("Blink", speed: 80)
  particles("Ball", flies: "Ring", where: "Around you", count: 30, speed: 60, size: 25, life: 0.8s, color: #9ad0ff, color2: #1030ff)
end
move "SPACE PULL" (when: "You pull the left trigger", only_if: "Your hands are empty", rest: 2s)
  push("To you", power: 90, who: "Everyone", lift: 20)
  zone(where: "In front of you", size: 30, damage: 0, pulls: "To the middle", power: 90, sets_on: "Nothing", look: "Nothing", lasts: 1.2s)
  big_effect("Black hole", where: "In front of you", size: 1.8m, amount: 70, spin: 50, solid: 100, color: #40a0ff, color2: #050010, lasts: 1.4s)
  sound("Portal")
end
move "REALITY STONE" (when: "You press X", rest: 4s)
  impact("Shards", size: 75, amount: 70, color: #ff2a2a, lasts: 0.4s)
  big_effect("Glitch", where: "Around you", size: 2m, amount: 70, color: #ff2020, color2: #400000, lasts: 0.8s)
  sound("Weird bend")
  roll(30% -> "TO STONE", 30% -> "NO WEIGHT", 25% -> "GLASS", 15% -> "RIBBONS")
end
move "TO STONE" (when: "Only when another move runs it")
  body("Turn him to stone", who: "Close by", reach: 6m, lasts: 12s)
end
move "NO WEIGHT" (when: "Only when another move runs it")
  body("Float", who: "Everyone", lasts: 5s)
  body("Spin", who: "Everyone", power: 25, lasts: 5s)
end
move "GLASS" (when: "Only when another move runs it")
  change("Enemy toughness", 10, lasts: 8s)
  change("Bone breaks", 100, lasts: 8s)
  words("MADE OF GLASS", color: #ff5a5a, lasts: 1.2s)
end
move "RIBBONS" (when: "Only when another move runs it")
  body("Rip him in half", who: "Close by", reach: 5m)
  particles("Petal", flies: "Rain", where: "On every enemy", count: 40, size: 40, life: 3s, color: #ff2a2a, color2: #ffffff)
end
move "SOUL STONE" (when: "You press B", rest: 5s)
  after_images(who: "Everyone", count: 6, every: 0.2s, reach: 8m, colored: yes, color: #ff8a1a, lasts: 1.5s)
  damage_timer(6, every: 0.4s, who: "Everyone", also: "Slows him", look: "Ball", flies: "Suck in", size: 40, color: #ffb050, color2: #ff6a00, lasts: 3s)
  sound("Spirit shout")
  wait 1s
  heal(30)
end
move "TIME STONE" (when: "You press A", rest: 6s)
  change("Game clock", 0, ease: 0.2s, lasts: 5s)
  impact("Clock", size: 55, amount: 0, grow: 0, spin: -60, color: #3dff7a, lasts: 0.6s)
  aura("Star", flies: "Halo", where: "Your right hand", count: 24, size: 24, color: #3dff7a, color2: #e0ffe8, lasts: 5s)
end
move "REWIND" (when: "You click the right stick", rest: 8s)
  change("Game clock", -170, ease: 0.25s, lasts: 3s)
  particles("Star", flies: "Suck in", where: "In front of you", count: 44, size: 30, life: 2s, color: #3dff7a, color2: #ffffff)
end
move "MIND STONE" (when: "You press Y", rest: 8s)
  body("Freeze him", who: "Half of them", reach: 8m, lasts: 6s)
  body("Slow him down", who: "Everyone", power: 20, reach: 8m, lasts: 6s)
  aura("Star", flies: "Halo", where: "Everyone", part: "Head", count: 16, size: 26, color: #ffe04a, color2: #ffffff, lasts: 6s)
end
move "FIST UP" (when: "You hold a fist in the air", rest: 2s)
  tag("Put it on", who: "You", name: "SNAP", lasts: 6s)
  aura("Ball", flies: "Around him", where: "Your right hand", count: 36, speed: 60, size: 28, color: #ffd040, color2: #c04dff, lasts: 6s)
  words("SMACK TO SNAP", size: 40, color: #ffd040, lasts: 1.5s)
end
move "THE SNAP" (when: "You smack your fists together", rest: 10s)
  if("You have the tag", tag: "SNAP")
  tag("Take it off", who: "You", name: "SNAP")
  change("Game clock", 8, ease: 0.2s, lasts: 1s)
  impact("Whole page", solid: 96, grow: 0, amount: 0, does: "Fades into the second color", color: #ffffff, color2: #ffd040, lasts: 0.8s)
  sound("Metal", volume: 100)
  buzz(100, lasts: 1s)
  wait 1s
  body("Turn him to dust", who: "Half of them", reach: 10m, lasts: 3s)
  sound("Air slash", volume: 90)
end`},
dabura:{name:'DABURA KARABA',about:'Light is bullets, spears, pillars and pure speed. Trigger: barrage and spears. A, sticks: speed. B: darkness. Y: awaken. Smack: his domain.',src:`
power = 250
guard = on
move "WARRIOR" (when: "Always, while the mod is on")
  change("Your health", 350)
  change("Grab strength", 80)
end
move "LIGHT BARRAGE" (when: "You pull the right trigger", only_if: "Your hands are empty")
  shoot("Ball of energy", from: "Your right fist", speed: 60, size: 7, damage: 9, push: 10, count: 2, spread: 4, color: #ffffff, color2: #ffd76a)
  sound("Energy shot", volume: 60)
  buzz(35, hand: "Right", lasts: 0.05s)
  wait 0.1s
  if("You keep the trigger pulled")
  wait 0.05s
  again(endless)
end
move "RAIN OF LIGHT" (when: "You hold a fist in the air", rest: 5s)
  big_effect("Light rays", where: "Up in the sky", size: 5m, amount: 60, spin: 6, color: #fffbe6, color2: #ffd76a, lasts: 2.5s)
  wait 0.3s
  shoot("Spear", from: "The sky above him", speed: 45, size: 14, damage: 14, push: 20, count: 5, spread: 14, follows: yes, color: #ffffff, color2: #ffd76a)
  sound("Air slash", volume: 60)
  wait 0.2s
  again(9, from: 0.3s)
end
move "LIGHT SPEARS" (when: "You pull the left trigger", only_if: "Your hands are empty", rest: 1.5s)
  particles("Spark", flies: "Suck in", where: "Your left hand", count: 24, speed: 60, size: 24, life: 0.4s, color: #ffffff, color2: #ffd76a)
  wait 0.2s
  shoot("Spear", from: "Your left fist", speed: 55, size: 30, damage: 70, push: 80, through: yes, color: #ffffff, color2: #ffd76a)
  shoot("Spear", from: "Your eyes", speed: 48, size: 18, damage: 20, push: 25, count: 4, spread: 30, follows: yes, color: #ffffff, color2: #ffe7a0)
  sound("Big laser", volume: 80)
  buzz(100, hand: "Left", lasts: 0.25s)
end
move "LIGHT PILLARS" (when: "You press X", rest: 4s)
  big_effect("Light beam", where: "In front of you", size: 1.6m, amount: 80, spin: 20, solid: 90, color: #ffffff, color2: #ffd040, lasts: 1.6s)
  zone(where: "In front of you", size: 22, damage: 14, every: 0.2s, pulls: "Up", power: 70, sets_on: "Stun", look: "Spark", look_size: 40, color: #ffffff, color2: #ffd76a, lasts: 1.6s)
  sound("Big laser")
  wait 0.4s
  body("Pin to the floor", who: "Close by", reach: 6m, lasts: 2.5s)
  aura("Spark", flies: "Shield", where: "Close by", reach: 6m, count: 40, speed: 20, size: 30, color: #ffffff, color2: #ffd76a, lasts: 2.5s)
end
move "FLASH STEP" (when: "You click the left stick", rest: 1s)
  after_images(who: "The one you hit", count: 1)
  fly("Blink", speed: 90)
  big_effect("Shockwave", where: "Around you", size: 2.4m, amount: 60, color: #ffffff, color2: #ffd76a, lasts: 0.6s)
  sound("Blink")
end
move "LIGHT DASH" (when: "You press A", rest: 0.5s)
  fly("Where you look", speed: 100, after: "You hang in the air", lasts: 0.4s)
  particles("Spark", flies: "Ring", where: "Around you", count: 30, speed: 70, size: 30, life: 0.5s, color: #ffffff, color2: #ffd76a)
  sound("Blink", volume: 70)
end
move "SUB LIGHT SPEED" (when: "You click the right stick", rest: 12s)
  change("Game clock", 12, ease: 0.25s, lasts: 5s)
  big_effect("Warp lines", where: "Around you", size: 2m, amount: 70, spin: 60, color: #ffffff, color2: #ffd76a, lasts: 1.5s)
  aura("Spark", flies: "Licks up", where: "You", count: 30, speed: 60, size: 24, color: #ffffff, color2: #ffd76a, lasts: 5s)
  sound("Holy choir", volume: 50)
end
move "WARRIORS JAB" (when: "A punch lands")
  particles("Spark", flies: "Burst", count: 14, speed: 60, size: 26, life: 0.4s, color: #ffffff, color2: #ffd76a)
  meter("Meter 1", amount: 5)
end
move "HEAVY CROSS" (when: "A heavy punch lands", rest: 0.5s)
  big_effect("Shockwave", where: "At the hit", size: 1.4m, amount: 60, color: #ffffff, color2: #ffd040, lasts: 0.5s)
  damage(25, who: "The one you hit")
  push("Away from you", power: 80, who: "The one you hit")
  sound("Boom", volume: 60)
end
move "RISING STRIKE" (when: "You land a combo", hits: 4)
  push("Up", power: 100, who: "The one you hit", lift: 60)
  impact("Sweep", size: 60, amount: 50, turn: 330, spin: 60, color: #fff6cc, lasts: 0.4s)
  words("COMBINATION", size: 35, color: #ffd76a)
end
move "PALM DISCHARGE" (when: "You hit with an open hand", rest: 1s)
  big_effect("Explosion", where: "At the hit", size: 1.8m, amount: 70, color: #ffffff, color2: #ffd040, lasts: 0.7s)
  damage(80, who: "The one you hit")
  push("Outward", power: 100, who: "Close by", reach: 3.5m, lift: 40)
  sound("Boom")
  buzz(100, lasts: 0.4s)
end
move "DARKNESS" (when: "You press B", rest: 5s)
  shoot("Ball of energy", from: "Your right fist", speed: 16, size: 34, damage: 60, push: 40, blast: 6, color: #1a0b2e, color2: #6a2bd0)
  zone(where: "In front of you", size: 32, damage: 6, every: 0.3s, pulls: "To the middle", power: 60, sets_on: "Nothing", look: "Smoke", look_size: 70, color: #1a0b2e, color2: #4a1a90, lasts: 4s)
  sound("Thud")
end
move "REVERSED CURSE" (when: "You get hit", only_if: "Your health is at most", percent: 40, rest: 8s)
  heal(35)
  aura("Spark", flies: "Licks up", where: "You", count: 30, size: 26, color: #ffffff, color2: #9affc0, lasts: 2s)
end
move "MAXIMUM LIGHT" (when: "You press Y", only_if: "Meter 1 is at least", at_least: 60, rest: 5s)
  meter("Meter 1", does: "Set to", amount: 0)
  change("Punch power", 600, lasts: 15s)
  aura("Spark", flies: "Shield", where: "You", count: 44, speed: 50, size: 34, color: #ffffff, color2: #ffd040, lasts: 15s)
  words("MAXIMUM LIGHT", color: #ffd040, lasts: 1.5s)
end
move "DOMAIN EXPANSION" (when: "You smack your fists together", rest: 30s)
  impact("Whole page", solid: 98, grow: 0, amount: 0, does: "Snaps to the second color", color: #05030a, color2: #fffbe6, lasts: 0.7s)
  big_effect("Dome", where: "Around you", size: 6m, amount: 80, spin: 15, color: #ffffff, color2: #1a0b2e, lasts: 12s)
  impact("Dark edge", size: 60, amount: 70, grow: 0, solid: 70, color: #0a0514, lasts: 3s)
  words("BETWEEN DARK AND LIGHT", size: 40, color: #fffbe6, color2: #1a0b2e, lasts: 3s)
  sound("Holy choir")
  body("Slow him down", who: "Everyone", power: 15, lasts: 12s)
  wait 1s
  shoot("Spear", from: "The sky above him", speed: 60, size: 20, damage: 16, push: 15, count: 4, spread: 12, follows: yes, color: #ffffff, color2: #ffd76a)
  particles("Smoke", flies: "Suck in", where: "On every enemy", count: 16, size: 50, life: 0.6s, color: #1a0b2e, color2: #6a2bd0)
  wait 0.6s
  again(16, from: 1s)
end`}};
const readyMod=k=>{const{m,errors}=fromScript(READY9[k].src,null);if(errors.length)console.error(k,errors);const o={moves:m.moves,tags:m.tags};for(const s in SET)o[s]=m[s];for(const s of OWNS)if(m[s])o[s]=m[s];return o};

