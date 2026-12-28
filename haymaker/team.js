'use strict';
// Running the site: who can do what, handing it over, and getting it back.
const CAN={check:['Check mods','Say yes or no to mods from other people'],take:['Take mods down','Remove a shared mod from the list'],post:['Share without checking','Their own mods go up right away'],team:['Run the team','Invite, change and remove admins']};
let role='',can=[],waiting=0;
const may=w=>role==='owner'||can.includes(w),dash4=c=>c.replace(/(.{4})(?=.)/g,'$1-'),cleanWord=c=>c.toUpperCase().replace(/[^A-Z0-9]/g,'').slice(0,24);
const oops=e=>say(e.message);
function manageTop(on){const t=[];if(may('check')||may('take'))t.push(['approve','Check mods'+(waiting?' ('+waiting+')':'')]);t.push(['team','Team']);if(role==='owner')t.push(['players','Players'],['updates','Updates']);return el('div',{},el('div',{class:'top'},el('h2',{},'Manage')),el('div',{class:'two'},t.map(([v,n])=>btn(n,()=>go(v),'small '+(on===v?'go':'off')))))}
// two taps for anything that is hard to undo
function sureBtn(t,ask,f,c){let s=0;const b=btn(t,async()=>{if(!s){s=1;b.textContent=ask;setTimeout(()=>{s=0;b.textContent=t},5000);return}b.disabled=true;try{await f()}catch(e){b.disabled=false;oops(e)}},c);return b}
function secret(title,word,lines,done){show(el('div',{class:'top'},el('h2',{},title)),el('div',{class:'stack'},el('div',{class:'panel stack'},el('div',{class:'code big long'},dash4(word)),btn('Copy',async()=>{try{await navigator.clipboard.writeText(dash4(word));say('Copied')}catch{say('Hold your finger on it to copy')}},'go wide'),...lines.map(l=>el('p',{style:'margin:0'},l)),btn('Done',done,'wide'))))}
const ticks=(list,on,lock)=>Object.keys(CAN).filter(k=>!lock||!lock(k)).map(k=>{const b=btn('',()=>{const i=list.indexOf(k);i<0?list.push(k):list.splice(i,1);d();on&&on()}),d=()=>{const v=list.includes(k);b.textContent=v?'On':'Off';b.className='btn small '+(v?'go':'off');b.setAttribute('aria-pressed',v)};b.setAttribute('aria-label',CAN[k][0]);d();return el('div',{class:'row'},el('div',{},el('b',{},CAN[k][0]),el('small',{},CAN[k][1])),b)});
async function pTeam(){
 const t=turn;wait();let T;try{T=await api('hm_team',{code})}catch(e){if(t===turn)show(el('div',{class:'panel empty'},e.message));return}if(t!==turn)return;
 const me=T.me,own=me.role==='owner',run=own||me.can.includes('team'),again=()=>go('team');role=me.role;can=me.can;
 const what=p=>p.role==='owner'?'Owner, can do everything':p.can.length?p.can.map(c=>CAN[c][0]).join(', '):'Nothing yet';
 const person=p=>{const edit=run&&p.role!=='owner'&&!p.me&&(own||!p.can.includes('team')),box=el('div',{class:'fullw'});let open=0;
  const more=btn('Change',()=>{open=!open;more.textContent=open?'Close':'Change';const c=[...p.can];box.replaceChildren(...(open?[...ticks(c,null,k=>!own&&(k==='team'||!me.can.includes(k)&&!p.can.includes(k))),el('div',{class:'acts2',style:'margin-top:14px'},btn('Save',async()=>{try{await api('hm_member',{code,id:p.id,can:c,remove:false});say('Saved');again()}catch(e){oops(e)}},'small go'),sureBtn('Remove from team','Sure? Tap again',async()=>{await api('hm_member',{code,id:p.id,can:[],remove:true});say(p.name+' is off the team');again()},'small bad'))]:[]))},'small');
  return el('div',{class:'row own'},el('div',{},el('b',{},p.name+(p.me?' (you)':'')),el('small',{},what(p)),p.founder&&p.role!=='owner'?el('small',{},'Started this site'):null),edit?el('div',{class:'acts2'},more):null,box)};
 const inv=i=>el('div',{class:'row own'},el('div',{},el('b',{},i.name),el('small',{},(i.role==='owner'?'Ownership offer':'Admin invite')+', runs out in '+Math.max(1,Math.round(i.left/3600))+' h')),el('div',{class:'acts2'},btn('Cancel',async()=>{try{await api('hm_uninvite',{code,id:i.id});say('Cancelled');again()}catch(e){oops(e)}},'small bad')));
 const o=[manageTop('team'),el('div',{class:'stack',style:'margin-top:22px'})],S=o[1];
 if(own&&!T.key)S.append(el('div',{class:'panel stack warn'},el('h3',{class:'sub'},'Make your recovery key'),el('p',{style:'margin:0'},'It gets the site back if you lose your phone, if someone steals your code, or if you hand the site to a faker. Do this first.'),btn('Make the key',()=>newKey(''),'go wide')));
 S.append(el('div',{class:'panel'},el('h3',{class:'sub'},'Team'),T.team.map(person)));
 if(T.invites.length)S.append(el('div',{class:'panel'},el('h3',{class:'sub'},'Waiting for an answer'),T.invites.map(inv)));
 if(run){const n=el('input',{type:'text',placeholder:'Their name',maxlength:24,'aria-label':'Their name',autocomplete:'off'}),c=['check'].filter(k=>own||me.can.includes(k));
  S.append(el('details',{class:'panel'},el('summary',{},'Add an admin'),el('div',{class:'stack',style:'margin-top:18px'},n,el('div',{},ticks(c,null,k=>!own&&(k==='team'||!me.can.includes(k)))),btn('Make an invite',async()=>{try{const nm=n.value.trim(),r=await api('hm_invite',{code,name:nm,can:c,owner:false});secret('Invite for '+nm,r.invite,['Send this to '+nm+' only. It works once, for 2 days.','They open this site, press Link headset, then "I have an invite or recovery key".'],again)}catch(e){oops(e)}},'go wide'))))}
 if(own){const n=el('input',{type:'text',placeholder:'Name of the new owner',maxlength:24,'aria-label':'Name of the new owner',autocomplete:'off'});
  S.append(el('details',{class:'panel'},el('summary',{},'Hand over ownership'),el('div',{class:'stack',style:'margin-top:18px'},
   el('p',{style:'margin:0'},'The new owner can do everything, and you become an admin. '+(me.founder?'You can take it back with your recovery key. The new owner is told that.':'')),
   el('p',{class:'dim',style:'margin:0'},'Make sure it is really them. Ask them to message you from the game\'s official account first.'),n,
   sureBtn('Make the offer','Sure? Tap again',async()=>{const nm=n.value.trim(),r=await api('hm_invite',{code,name:nm,can:[],owner:true});secret('Offer for '+nm,r.invite,['Nothing changes until '+nm+' accepts. You can cancel it on the Team page before that.','It works once, for 2 days.'],again)},'wide'))))}
 if(me.founder&&T.key){const k=el('input',{type:'text',class:'code',placeholder:'Your recovery key',autocomplete:'off',autocapitalize:'characters',spellcheck:'false','aria-label':'Your recovery key'});
  S.append(el('details',{class:'panel'},el('summary',{},'Recovery key'),el('div',{class:'stack',style:'margin-top:18px'},el('p',{style:'margin:0'},'You have one. To swap it for a new one, type the old one here.'),k,btn('Make a new key',()=>newKey(k.value),'wide'),own?null:sureBtn('Give up the key for good','Sure? You can never take the site back',async()=>{await api('hm_letgo',{code,word:k.value});say('Done. The handover is final');again()},'wide bad'))))}
 if(!own)S.append(sureBtn('Leave the team','Sure? Tap again',async()=>{await api('hm_member',{code,id:me.id,can:[],remove:true});role='';can=[];admin=false;go('mods');say('You left the team')},'wide'));
 S.append(el('details',{class:'panel'},el('summary',{class:'dim'},'What happened'),el('div',{style:'margin-top:14px'},T.log.length?T.log.map(l=>el('div',{class:'row'},el('div',{},el('b',{},l.what),el('small',{},new Date(l.at*1000).toLocaleString(undefined,{month:'short',day:'numeric',hour:'numeric',minute:'2-digit'}))))):el('p',{class:'dim'},'Nothing yet.'))));
 show(...o);
}
async function newKey(old){try{const r=await api('hm_newkey',{code,old});secret('Your recovery key',r.key,['Save it now, somewhere only you can see. A password manager or a paper note works. A screenshot is less safe.','It is shown once. Anyone who has it can take the site.'],()=>go('team'))}catch(e){oops(e)}}
// on the link page, for everyone: an invite has 16 letters, a recovery key 24
function wordBox(){
 const i=el('input',{type:'text',class:'code',placeholder:'Invite or recovery key',autocomplete:'off',autocapitalize:'characters',spellcheck:'false','aria-label':'Invite or recovery key'});
 const ready=async()=>{if(!code){code=[...crypto.getRandomValues(new Uint8Array(12))].map(x=>'ABCDEFGHJKLMNPQRSTUVWXYZ23456789'[x&31]).join('');await load();store.set('code',code);pulse()}};
 const use=async()=>{const w=cleanWord(i.value);try{
  if(w.length===24){await ready();const r=await api('hm_takeback',{code,word:w});await load();return secret('You own the site again',r.key,['Whoever had it is off the team, and so is anyone they added.','This is your new recovery key. The old one stopped working, so save this one now.'],()=>go('team'))}
  if(w.length!==16)return say('An invite has 16 letters and numbers, a recovery key has 24');
  await ready();const r=await api('hm_join',{code,invite:w,yes:false}),big=r.role==='owner';
  show(el('div',{class:'top'},el('h2',{},big?'Take over this site?':'Join the team?')),el('div',{class:'panel stack'},el('p',{style:'margin:0'},r.from+(big?' wants to hand the Haymaker Mod Menu Helper website to you.':' invited you to help run the mod list.')),
   big?el('p',{style:'margin:0'},'You will run the mod list and the team.'):el('div',{},r.can.map(c=>el('div',{class:'row'},el('div',{},el('b',{},CAN[c][0]),el('small',{},CAN[c][1]))))),
   big&&r.key?el('p',{style:'margin:0'},'Good to know: the person who started this site keeps a recovery key and can take ownership back with it.'):null,
   btn(big?'Accept ownership':'Join',async()=>{try{await api('hm_join',{code,invite:w,yes:true});await load();go('team');say(big?'The site is yours now':'Welcome to the team')}catch(e){oops(e)}},'go wide'),btn('Not now',()=>go('link'),'wide')))
 }catch(e){oops(e)}};
 return el('details',{class:'panel'},el('summary',{class:'dim'},'I have an invite or recovery key'),el('div',{class:'stack',style:'margin-top:18px'},i,btn('Use it',use,'wide')));
}
