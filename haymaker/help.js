'use strict';
// How to: every step in plain words, with a picture, and a button that takes you there
const HELP=[
 ['First time? Start here','What you need, and in what order',null,[
  ['Get it on your Quest','Haymaker has to be changed once on the headset. That is the only part that needs a cable. See "Put it on the Quest".',null,['Put it on the Quest',1]],
  ['Link this phone','The headset shows a code, you type it here.','code',['Link your phone',3]],
  ['Make something','Pick a start, change it, switch it on. The headset gets it in a few seconds.','node',['Make your first mod',4]],
  ['Play','In the game: MODS on the main menu, or hold both thumbsticks in for a second during a fight.','list',['In the game',7]]]],
 ['Put it on the Quest','Once, with a cable',null,[
  ['Own the game','You need Haymaker VR from the store, installed and started once. This site never gives out the game itself, only what is added to it.'],
  ['Turn on developer mode','In the Meta Horizon app on your phone: your headset, Headset settings, Developer mode. Meta asks you to sign up as a developer first. That is free. Restart the headset after.'],
  ['Plug it into a Windows computer','Use a USB cable that carries data. Put the headset on and press Allow.'],
  ['Unzip the download, then run Mod Menu Installer','Right click the zip and pick Extract All. It does not work from inside the zip, or without the data folder next to it. It saves your progress first, takes your own copy of the game from your Quest and adds the mod menu to it, and puts your progress back.'],
  ['Done','From now on you never need the computer for making, changing or adding mods. Only a new version of the mod menu needs the cable again.'],
  ['Where is the installer?','It is not on this page yet. Ask whoever gave you this page for the zip.']]],
 ['No computer?','What works with only a phone',null,[
  ['With any phone','Making mods, maps, weapons and sounds, switching them on and off, adding mods from others. All of that is this page plus Wi-Fi, and iPhone and Android both work.'],
  ['The one thing a phone cannot do yet','The first install. Borrow a Windows computer for it, once. A friend, a school or a library one is fine if it lets you run the installer. After that you do not need it.'],
  ['iPhone','An iPhone can never do the first install, because Apple does not let web pages use the cable. Everything after it works on an iPhone.']]],
 ['Link your phone','A code from the headset',()=>go('link'),[
  ['Open Haymaker','On the main menu press MODS, then PHONE.','code'],
  ['Type the code here','Press Link at the top of this page and type the 12 letters and numbers.'],
  ['See LIVE','When the headset is on and in the game, the button at the top says Live. What you change here is there a few seconds later.'],
  ['Keep the code to yourself','Whoever has it can change your mods. Make a new code on the same page and everyone else is shut out.']]],
 ['Make your first mod','When this happens, do that',()=>go('make'),[
  ['Pick a start','Press Make and tap one. It works right away.'],
  ['Open Moves','Every move is a line of boxes. The green one is when it starts. Under it is what happens.','node'],
  ['Tap a box to change it','Hold a box to move it somewhere else. The round + adds something.'],
  ['Add another move','Press + New. "When this, do that" asks two questions and you are done.','new'],
  ['Try it','The dummy at the top shows it to you before you put the headset on.'],
  ['Switch it on','ON at the top. Now it is in your game.']]],
 ['Make a meter','Fill it, then something big happens',()=>go('make'),[
  ['Press + New, then A meter','It is in Moves of any mod.','new'],
  ['Three questions','What fills it, what happens, and when it goes off. Then press Make it.','meter'],
  ['In the game','The meter is a bar over your left wrist.'],
  ['Use it for more','"If" lets a move go on only when the meter is high enough. "Wait until" holds a move until it is.']]],
 ['Make a map','Floors, stairs, bottles and lamps',()=>go('make'),[
  ['Pick Your own map or The bodega','Then draw with your finger. One square is one meter.','map'],
  ['Go up','Stairs add the next layer by themselves. Tap them again to turn them. On layer 2 you can erase floor to make a balcony.','two'],
  ['Put things on things','Lamps hang from the ceiling, so other things fit under them. Bottles and junk stand on tables, crates, shelves and half walls.'],
  ['Look around in 3D view','Then press Use it.'],
  ['Play on it','In the game: MODS, SANDBOX MAP, pick yours. Then start Sandbox.','list']]],
 ['In the game','Menus, weapons and flying',null,[
  ['The mod menu','MODS on the main menu. In any fight, hold both thumbsticks in for a second.','list'],
  ['Weapons','Squeeze to grab one. Let go over your shoulder, at your hip or at your belt and it stays there. You feel a small buzz when your hand is in the right place. Let go anywhere else and it drops.'],
  ['Flying (Viltrumite)','X turns it on and off. Left stick goes where you look. A goes up, B goes down, squeeze both hands to go faster.'],
  ['Something is stuck on','Press the same button again, or switch the mod off in the menu.']]],
 ['Things that never end','Timers without a limit',()=>go('make'),[
  ['Tap ∞','It is next to every time you can set. The thing goes on until you stop it.','end'],
  ['Stop it again','Do the same button, stick or clap again. Or use the piece "Stop a move".'],
  ['Any number you like','Tap the time itself and type it, in seconds.'],
  ['Wait without a time','Under Rules there is "Wait until". It waits as long as it takes.']]],
 ['Share a mod','And add ones from others',()=>go('online'),[
  ['Get one','Press Online, find one, press Add to my mods. It comes switched off.'],
  ['Give one','Open your mod, then Details, then Share with everyone. Somebody checks it before it shows up.'],
  ['Lock it if you like','Then people can play it, but not change it or take pieces from it.']]]];
let helpAt=-1;
function pHelp(k=-1){
 helpAt=k;scrollTo(0,0);const t=HELP[k];
 if(!t)return show(el('div',{class:'top'},el('h2',{},'How to')),el('div',{class:'things hlp'},HELP.map(([n,d],i)=>el('button',{type:'button',class:'panel hc',onclick:()=>pHelp(i)},el('b',{},n),el('small',{},d)))));
 const next=HELP[k+1];show(el('div',{class:'top'},btn('Back',()=>pHelp(),'small'),el('h2',{},t[0])),el('ol',{class:'steps'},t[3].map(([h,d,pic,to])=>el('li',{class:'panel'},el('b',{},h),el('p',{},d),pic?el('img',{src:'img/h_'+pic+'.jpg?v=1',alt:'',loading:'lazy'}):null,to?btn(to[0],()=>pHelp(to[1]),'small'):null))),el('div',{class:'acts2'},t[2]?btn('Take me there',t[2],'go'):null,next?btn('Next: '+next[0],()=>pHelp(k+1)):btn('All topics',()=>pHelp())));
}
