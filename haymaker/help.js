'use strict';
// How to: every step in plain words, with a picture, and a button that takes you there
const HELP=[
 ['First time? Start here','What you need, and in what order',null,[
  ['Get it on your Quest','Once. You can do it right in the headset, or with a computer if you want to keep your progress.',null,['Get the mod menu',-2]],
  ['Link this phone','The headset shows a code, you type it here.','code',['Link your phone',3]],
  ['Make something','Pick a start, change it, switch it on. The headset gets it in a few seconds.','node',['Make your first mod',4]],
  ['Play','In the game: MODS on the main menu, or hold both thumbsticks in for a second during a fight.','list',['In the game',7]]]],
 ['Install it in the headset','No computer and no phone needed',()=>pGet(),[
  ['Own the game','You need Haymaker VR from the store, installed and started once. This page never gives out the game itself, only what is added to it.'],
  ['Open this page in the Quest browser','In the headset, not on your phone. Press How to, then Get the mod menu, then the one for the headset.'],
  ['Open the download','On the headset: Files, then Downloads. Press the three dots next to Haymaker-Mod-Installer.apk, then Open with, then Package Installer. If it asks, allow it. If your headset does not show Package Installer, update the headset, or use a computer.'],
  ['Start Haymaker Mod Installer','It is in your library, in the Unknown Sources list. It reads the Haymaker you own and makes a modded copy.','app'],
  ['Three buttons','Make it, remove the normal game, install the modded one. Removing the normal game erases your progress on this headset. If you want to keep it, use a computer.','app2'],
  ['Done','Open Haymaker. MODS is right under SANDBOX.'],
  ['Which version of Haymaker?','Any. Normal or experimental, it does not matter. The mod menu fits itself to the Haymaker on your headset. After a game update from the store, just make it again. The mod menu itself updates on its own. If it ever says it could not fit itself, send us a picture of that screen.']]],
 ['Install it with a computer','Windows and a cable. Keeps your progress',()=>pGet(),[
  ['Own the game','You need Haymaker VR from the store, installed and started once.'],
  ['Turn on developer mode','In the Meta Horizon app on your phone: your headset, Headset settings, Developer mode. If Meta asks you to sign up as a developer, do that first. Restart the headset after.'],
  ['Plug it into the computer','Use a USB cable that carries data. Put the headset on and press Allow.'],
  ['Unzip the download, then run Mod Menu Installer','Right click the zip and pick Extract All. It does not work from inside the zip, or without the data folder next to it. It saves your progress first, takes your own copy of the game from your Quest, adds the mod menu to it, and puts your progress back.'],
  ['Done','You are done with the computer. New versions of the mod menu come by themselves from now on.']]],
 ['Link your phone','A code from the headset',()=>go('link'),[
  ['Open Haymaker','On the main menu press MODS, then PHONE.','code'],
  ['Type the code here','Press Link at the top of this page and type the 12 letters and numbers.'],
  ['See LIVE','When the headset is on and in the game, the button at the top says Live. What you change here is there a few seconds later.'],
  ['Keep the code to yourself','Whoever has it can change your mods. Make a new code on the same page and everyone else is shut out.']]],
 ['Make your first mod','When this happens, do that',()=>go('make'),[
  ['Pick a start','Press Make and tap one. It works right away.'],
  ['Open Nodes','Everything the mod does is a box here, and you can open every one. The blue ones are always on. The rest is a line of boxes for each move. The green one is when it starts. Under it is what happens.','node'],
  ['Tap a box to change it','Hold a box to move it somewhere else. The round + adds something.'],
  ['Add another move','Press + New. "When this, do that" asks two questions and you are done.','new'],
  ['Try it','The dummy at the top shows it to you before you put the headset on.'],
  ['Switch it on','ON at the top. Now it is in your game.']]],
 ['Make everything in the headset','No phone needed',null,[
  ['Open a mod','In the game: MODS, tap a mod, then NODES, then OPEN THE NODES. Or press MAKE MOD first.'],
  ['The same boxes as here','Green is when it starts, the boxes under it are what happens, with the waits between them. Tap one to change everything about it.'],
  ['Ready moves and sounds','READY MOVES adds a finished move you can change. In a Sound box, tap the name to open the sound library.'],
  ['Pick a map','MODS, then MAPS. Or in the game itself: Sandbox, MAP, and go one past the holodeck. A map mod that you switch on is picked by itself.']]],
 ['Fight a friend','Two headsets, over the internet',null,[
  ['You both need v2.4 or newer','The headset gets it by itself when you open the game with internet, and restarts the game from the main menu.'],
  ['Go somewhere quiet','Both start a sandbox without enemies. Then hold both thumbsticks in for a second to open MODS, and press OPEN next to MULTIPLAYER.'],
  ['One opens a room','He reads out the five letters. The other one presses TYPE A CODE.'],
  ['Pick who you are','HE SEES YOU AS: our fighters, the models of your mods, or anyone from the game you have fought before.'],
  ['Only with people you know','The headsets talk straight to each other, so the other one could find out your internet address. If it does not connect, try the same Wi-Fi.']]],
 ['Hit or miss, air, crouch, tags','One move that ends in different ways',()=>go('make'),[
  ['Take a ready one','In Nodes press + New and pick Hit or miss, or Air, crouch, stand. Then change what happens.','if'],
  ['Ask a question','Press the + where the question goes, open Rules, and pick If it landed, If in the air, If you crouch, If you are hurt, or If a move is active.'],
  ['Yes and no','Everything under the question happens when it is true. Tap the red no to pick or make the move that plays instead, like a miss with its own sound and effect.'],
  ['Tags','A tag is a note only your mod sees. Put one on yourself or on the one you hit, then ask for it in any move. That is how you build modes you switch on and off, or a mark that blows up on the next punch.'],
  ['Test it','Press Try it. In the box of the question you can set what the preview should take as true.']]],
 ['Take the map apart','Doors, sinks, mirrors, shelves',null,[
  ['Hit it','Mirrors and windows break with one punch. Sinks, toilets and boxes take two, doors three. Weapons, shots, thrown things and people flying into them count too.','break'],
  ['Rip it off','Squeeze the grip on a door or a sink and pull hard. It comes off in your hand and hits like a weapon until it falls apart.'],
  ['Broken glass','A piece of glass drops to the floor. Pick it up. One stab finishes them, then it is gone.'],
  ['Your own maps','Crates, tables, shelves and glass that you put on your map break as well.']]],
 ['Make a gun or a sword that shoots','Bullets, rockets, beams, slashes',()=>go('make'),[
  ['Pick a start','Press Make. Pistol, Machine gun, Shotgun, Blaster and Sword slashes work right away. Make your own gun lets you build the gun first.'],
  ['Build the gun','Pick what it is, then change the parts, the size and the colors. Or press 3D file and bring your own model, then choose A gun.','gun'],
  ['Choose what flies out','In Nodes, tap the box called Bullet. Change what flies, how fast, how big, how much it hurts, how many at once, and how many shots before it reloads.','shot'],
  ['Any move can shoot','Press the round + and open Shoot. It can come from your fists, your eyes, your weapon, the sky, or from an enemy.'],
  ['In the game','Squeeze to grab the gun, pull the trigger of that hand to shoot.']]],
 ['Make an enemy with powers','His look, his attacks, his animations',()=>go('make'),[
  ['Pick Heavyweight, Street fighter, or Your own enemy','Two of them are ready to fight. You can open and change all of it.'],
  ['Bring a 3D model','.glb, .fbx, .dae, .vrm, .obj, or a .zip. It keeps its details up close.','foe'],
  ['Or start from the rig','Download the rig, open it in Blender, change or replace the body and keep the bones. Export as .glb and bring it back. Models from the game itself are not ours to give out, so the rig has the same bones instead.'],
  ['Give him an attack','In Nodes, When: An enemy does it, every few seconds. Under it: an animation, a beam, fire, anything.']]],
 ['Bring your own animations','From Mixamo or Blender',()=>go('make'),[
  ['On mixamo.com','It is free. Pick an animation, press Download. Format: FBX Binary. With or without skin, both work.'],
  ['Here','Open your mod, then Enemies, then Animation 1, then Choose file. Any phone or computer works.','anim'],
  ['From Blender','Export as .glb with the animation in it. The usual bone names work: Mixamo, Rigify, Unreal and Unity.'],
  ['Decide when','The piece Animation plays it. Put damage, sounds or shots next to it so it becomes a real attack. Up to 4 in one mod.']]],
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
 if(!t)return show(el('div',{class:'top'},el('h2',{},'How to')),btn('Get the mod menu',()=>pGet(),'go wide'),el('div',{style:'height:12px'}),btn('What\'s new',()=>go('news'),'wide'),el('div',{class:'things hlp',style:'margin-top:14px'},HELP.map(([n,d],i)=>el('button',{type:'button',class:'panel hc',onclick:()=>pHelp(i)},el('b',{},n),el('small',{},d)))));
 const next=HELP[k+1];show(el('div',{class:'top'},btn('Back',()=>pHelp(),'small'),el('h2',{},t[0])),el('ol',{class:'steps'},t[3].map(([h,d,pic,to])=>el('li',{class:'panel'},el('b',{},h),el('p',{},d),pic?el('img',{src:'img/h_'+pic+'.jpg?v=1',alt:'',loading:'lazy'}):null,to?btn(to[0],()=>to[1]===-2?pGet():pHelp(to[1]),'small'):null))),el('div',{class:'acts2'},t[2]?btn('Take me there',t[2],'go'):null,next?btn('Next: '+next[0],()=>pHelp(k+1)):btn('All topics',()=>pHelp())));
}
// the two installers. Neither has any of the game in it: both add to the copy that person bought
const inQuest=/OculusBrowser|Quest/.test(navigator.userAgent);
function pGet(){
 scrollTo(0,0);const dl=(f,t,c)=>el('a',{class:'btn '+c,href:'get/'+f+'?v=230',download:f},t),A=el('div',{class:'panel stack'},el('h3',{class:'sub'},'In the headset'),el('p',{style:'margin:0'},'No computer, no phone. Download it with the browser on your Quest.'),el('p',{class:'dim',style:'margin:0'},'New, so tell us if it does not work for you. It erases your progress in the game.'),inQuest?dl('Haymaker-Mod-Installer.apk','Download (6 MB)','go wide'):el('div',{class:'note',style:'margin:0'},'Open this page in the browser on your Quest to download it there.'),inQuest?null:dl('Haymaker-Mod-Installer.apk','Download here anyway','small'),btn('Show me how',()=>pHelp(1),'small')),
 B=el('div',{class:'panel stack'},el('h3',{class:'sub'},'With a Windows computer'),el('p',{style:'margin:0'},'Needs a USB cable. Keeps your progress.'),dl('Haymaker-Mod-Menu.zip','Download the zip (5 MB)',inQuest?'small':'go wide'),btn('Show me how',()=>pHelp(2),'small'));
 show(el('div',{class:'top'},btn('Back',()=>pHelp(),'small'),el('h2',{},'Get the mod menu')),el('div',{class:'stack'},A,B,el('p',{class:'dim'},'You need your own Haymaker VR from the store, normal or experimental, any version. The game itself is not in these files. This is a fan project. It is free, and it is not made by or connected to the makers of Haymaker or Meta.'),el('p',{class:'dim'},'The mod menu updates itself. Only files signed by its makers are used. While you play it sends a random number, its version and how long you play, so its makers can see how many people play. No name and nothing else. You can switch both off in the headset: MODS, then What\'s new. Versions before 2.2 are counted while the phone link is on.')));
}
