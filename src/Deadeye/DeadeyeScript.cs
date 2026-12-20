// Deadeye for Blade & Sorcery: Nomad - Red Dead style Deadeye, unlocked through its own crystal / skill tree.
// Your slow-mo becomes Deadeye: the world goes dark, enemies light up with their lethal (red) and injury (yellow) zones,
// you move faster than the world, and at Mastery you mark targets and everything you throw or shoot locks on.
// Works on its own; with Rage Engine installed its hit reactions handle every hit.
using System;
using System.Collections.Generic;
using ThunderRoad;
using UnityEngine;

namespace Deadeye
{
    /// The Deadeye skills (loaded from Skills/Skill_Deadeye*.json). They hold no logic: Deadeye checks which ones you own.
    public class DeadeyeSkill : SkillData { }

    public sealed partial class DeadeyeScript : ThunderScript
    {
        public const string Version = "0.35.2";
        internal static DeadeyeScript instance;
        internal static string modFolder;
        internal static bool MusicDip => state == State.Active;
        internal static ModManager.ModData myModData;

        static readonly HashSet<string> disabled = new HashSet<string>();
        static readonly System.Collections.Generic.Dictionary<string, int> errCount = new System.Collections.Generic.Dictionary<string, int>();
        static readonly System.Collections.Generic.List<string> pausedTillLevel = new System.Collections.Generic.List<string>();
        internal static void ResumePaused() { foreach (var f in pausedTillLevel) disabled.Remove(f); pausedTillLevel.Clear(); errCount.Clear(); }
        internal static void Guard(string feature, Action a)
        {
            if (disabled.Contains(feature)) return;
            try { a(); }
            catch (Exception e)
            {
                if (e is MissingMethodException || e is MissingFieldException || e is TypeLoadException || e is MissingMemberException)
                { disabled.Add(feature); Debug.LogWarning($"[Deadeye] '{feature}' turned off: not in this game version ({e.Message})"); }
                else
                {
                    // a part that keeps failing every frame would flood the log (slow on Quest) and drag the game down:
                    // log it a few times, then switch that part off until the next level
                    errCount.TryGetValue(feature, out int n); errCount[feature] = ++n;
                    if (n <= 3) Debug.LogWarning($"[Deadeye] {feature}: {e.GetType().Name} {e.Message}");
                    if (n == 20) { disabled.Add(feature); pausedTillLevel.Add(feature); Debug.LogWarning($"[Deadeye] '{feature}' keeps failing - off until the next level"); }
                }
            }
        }
        internal static void Log(string m) => Debug.Log("[Deadeye] " + m);

        // ------------------------------------------------------------------ the skill tree (4 tiers)
        // T1 Outlaw Precision (auto-marking, head + heart)   T2 Deadeye (manual marking anywhere, every vital point)
        // T3 Gunslinger (fast draw = Quick Draw, one-hand anything), Eagle Eyes (throwables + chests)
        // T4 One Man Stand Down (instant, fast), Hunter's Sight (through walls), Faster Reactions (auto on incoming), Dirt and Grit (+40% HP)
        internal const string SkOutlaw = "DeadeyeCore", SkManual = "DeadeyeMastery", SkGunslinger = "DeadeyeGunslingerSkill", SkEagle = "DeadeyeEagleEyes",
            SkOneMan = "DeadeyeOneManStandDown", SkSight = "DeadeyeHuntersSight", SkReactions = "DeadeyeFasterReactions", SkGrit = "DeadeyeDirtAndGrit",
            SkEyeForEye = "DeadeyeEyeForAnEye", SkPerfectTiming = "DeadeyePerfectTiming", SkCountRounds = "DeadeyeCountRounds",
            SkColdBlood = "DeadeyeColdBlood", SkIronNerves = "DeadeyeIronNerves", SkSteadyHand = "DeadeyeSteadyHand", SkSlowSteady = "DeadeyeSlowAndSteady";
        internal const string SkCore = SkOutlaw;   // tree check
        internal static int Level;               // 0 = no Deadeye, 1..4 = the highest tier you've reached
        internal static bool Gunslinger, EagleEyes, OneMan, HuntersSight, FasterReactions, DirtAndGrit;
        // kept for older code paths; the new tree has no such skills
        internal static bool ColdBlood, SteadyHand, IronNerves, SlowAndSteady, EyeForEye, PerfectTiming, CountRounds, SecondWind, Executioner;
        /// Moving in Deadeye: faster than the world always; with One Man Stand Down (full mastery) you move like butter -
        /// nearly your full speed while everyone else crawls.
        internal static float PlayerSpeed => OneMan ? Mathf.Lerp(PlayerSpeedUp, 1f / Mathf.Max(0.05f, WorldScale), 0.85f) : PlayerSpeedUp;
        /// Adaptive Eyesight: how far you can sense men through walls (grows with mastery).
        internal static float EyesightRadius => Level >= 4 ? 30f : Level == 3 ? 22f : 15f;
        internal static bool QuickDraw => Gunslinger;
        internal static bool Manual => Level >= 2;
        static bool treeLoaded; static float nextSkillCheck;

        // ---- progression: the further you are, the slower the world, the faster your gun, the cheaper a mark, the bigger the bar
        internal static float WorldScale => Level >= 4 ? 0.18f : Level == 3 ? 0.25f : Level == 2 ? 0.35f : 0.45f;
        internal static float ShotInterval => (Level >= 4 ? 0.12f : Level == 3 ? 0.18f : Level == 2 ? 0.25f : 0.35f) * (OneMan ? 0.8f : 1f);
        /// Each shot fired in Deadeye (in segments): cheaper the higher you go.
        internal static float ShotCost => Level >= 4 ? 0.15f : Level == 3 ? 0.2f : Level == 2 ? 0.25f : 0.3f;
        internal static float MarkCost => (Level >= 4 ? 0.2f : Level == 3 ? 0.35f : Level == 2 ? 0.5f : 0.6f) * (Core.Boosted ? 0.5f : 1f) * (SteadyHand ? 0.5f : 1f);   // in bar segments; Steady Hand halves it
        internal static int Segments => Level <= 0 ? 3 : 3 + 4 * (Level - 1);          // 3, then +4 for every tier mastered
        internal const float SegmentSeconds = 1.25f;

        static void TickSkills()
        {
            if (Time.unscaledTime < nextSkillCheck) return;
            nextSkillCheck = Time.unscaledTime + 0.5f;
            var c = Player.local != null ? Player.local.creature : null;
            if (c == null) return;
            treeLoaded = TreeInCatalog();
            if (!treeChecked) { Level = 0; Gunslinger = EagleEyes = OneMan = HuntersSight = FasterReactions = DirtAndGrit = ColdBlood = IronNerves = SteadyHand = SlowAndSteady = EyeForEye = PerfectTiming = CountRounds = false; return; }
            if (!treeLoaded) { Level = 4; Gunslinger = EagleEyes = OneMan = HuntersSight = FasterReactions = DirtAndGrit = ColdBlood = IronNerves = SteadyHand = SlowAndSteady = EyeForEye = PerfectTiming = CountRounds = true; return; }
            EyeForEye = Learned(c, SkEyeForEye); PerfectTiming = Learned(c, SkPerfectTiming); CountRounds = Learned(c, SkCountRounds);
            ColdBlood = Learned(c, SkColdBlood); IronNerves = Learned(c, SkIronNerves); SteadyHand = Learned(c, SkSteadyHand); SlowAndSteady = Learned(c, SkSlowSteady);
            Gunslinger = Learned(c, SkGunslinger); EagleEyes = Learned(c, SkEagle);
            OneMan = Learned(c, SkOneMan); HuntersSight = Learned(c, SkSight); FasterReactions = Learned(c, SkReactions); DirtAndGrit = Learned(c, SkGrit);
            // the tree has 3 tiers; power grows in 4 steps: tier 1, tier 2, the Gunslinger, then any tier-3 capstone
            Level = (OneMan || FasterReactions || DirtAndGrit || SlowAndSteady) ? 4 : Gunslinger ? 3 : (Learned(c, SkManual) || EagleEyes || HuntersSight || IronNerves || SteadyHand || EyeForEye || PerfectTiming) ? 2 : Learned(c, SkOutlaw) ? 1 : 0;
            if (Level >= 1) Guard("slowtime", () => SlowTimeGrant.Ensure(c));
        }

        // the tree is in the game's catalog (looked up by id in the skill list, so a custom skill class can't hide it)
        static bool treeChecked, treeFound;
        static bool TreeInCatalog()
        {
            if (treeChecked) return treeFound;
            try { if (Catalog.GetData<SkillData>(SkCore, false) != null) treeFound = true; } catch { }
            if (!treeFound)
            {
                try
                {
                    var cat = (Category)Enum.Parse(typeof(Category), "Skill");
                    var list = Catalog.GetDataList(cat);
                    if (list == null || list.Count == 0) return false;          // catalog not ready yet: check again later
                    foreach (var d in list) if (d != null && d.id == SkCore) { treeFound = true; break; }
                }
                catch { }
            }
            treeChecked = true;
            Log(treeFound ? "skill tree found" : "skill tree NOT found: every Deadeye skill is on");
            return treeFound;
        }

        /// Has the player learned this skill? Asks the game, and also looks in the player's own skill list.
        internal static bool Learned(Creature c, string id)
        {
            try { if (c.HasSkill(id)) return true; } catch { }
            return SlowTimeGrant.InContainer(c, id);
        }

        // ------------------------------------------------------------------ lifecycle
        public override void ScriptLoaded(ModManager.ModData modData)
        {
            base.ScriptLoaded(modData);
            instance = this;
            try { modFolder = modData.fullPath; } catch { }
            myModData = modData;
            Guard("sounds", () => Sfx.LoadAll(modFolder));
            Guard("loadscreen.boot", LoadScreen.Boot);                              // 0.34: the western screen from the very first load
        }

        public override void ScriptEnable()
        {
            base.ScriptEnable();
            instance = this;
            Guard("events.kill", () => EventManager.onCreatureKill += OnKill);
            Guard("events.spawn", () => EventManager.onCreatureSpawn += OnSpawn);
            Guard("events.loading", () => { EventManager.onLevelUnload += OnLevelUnloadLS; EventManager.onLevelLoad += OnLevelLoadLS; });
            Guard("events.despawn", () => EventManager.onCreatureDespawn += OnDespawn);
            Guard("events.unload", () => EventManager.onLevelUnload += OnLevelUnload);
            Guard("hook.existing", () => { if (Creature.allActive != null) foreach (var c in Creature.allActive) Hook(c); });
            Log($"Deadeye {Version} enabled");
        }

        public override void ScriptDisable()
        {
            Guard("events.kill", () => EventManager.onCreatureKill -= OnKill);
            Guard("events.spawn", () => EventManager.onCreatureSpawn -= OnSpawn);
            Guard("events.loading", () => { EventManager.onLevelUnload -= OnLevelUnloadLS; EventManager.onLevelLoad -= OnLevelLoadLS; });
            Guard("events.despawn", () => EventManager.onCreatureDespawn -= OnDespawn);
            Guard("events.unload", () => EventManager.onLevelUnload -= OnLevelUnload);
            foreach (var c in new List<Creature>(hooked)) Unhook(c);
            End(true);
            base.ScriptDisable();
        }

        void OnLevelUnload(LevelData level, LevelData.Mode mode, EventTime t)
        {
            if (t != EventTime.OnStart) return;
            End(true); ResumePaused(); BountyHunters.OnLevelUnload();
            Marks.Clear();
            Highlight.ClearAll(); Extras.OnLevelChange();
            hooked.Clear(); handlers.Clear();
            Visuals.Teardown();
        }

        // ------------------------------------------------------------------ creature hooks
        static readonly HashSet<Creature> hooked = new HashSet<Creature>();
        static readonly Dictionary<Creature, Creature.DamageEvent> handlers = new Dictionary<Creature, Creature.DamageEvent>();

        void OnLevelUnloadLS(LevelData d, LevelData.Mode m, EventTime t) { if (t == EventTime.OnStart) { Guard("honor.unload", Honor.OnLevelUnload); Guard("frontier.unload", Frontier.OnLevelUnload); Guard("natives.unload", Natives.OnLevelUnload); Guard("loadscreen.show", LoadScreen.Show); Music.LoadingStarted(); } }
        void OnLevelLoadLS(LevelData d, LevelData.Mode m, EventTime t)
        {
            if (t == EventTime.OnStart) { Guard("loadscreen.show", LoadScreen.Show); Music.LoadingStarted(); }       // every load, from the menu too
            else { Guard("loadscreen.hide", LoadScreen.Hide); Music.LoadingEnded(); }
        }
        void OnSpawn(Creature c) { Guard("hook", () => Hook(c)); Guard("natives.spawn", () => Natives.OnSpawn(c)); Guard("npcguns.spawn", () => NpcGuns.OnSpawn(c)); Guard("frontier.spawn", () => Frontier.OnSpawn(c)); }
        void OnDespawn(Creature c, EventTime t) { if (t == EventTime.OnStart) Guard("hook", () => Unhook(c)); }

        static void Hook(Creature c)
        {
            if (c == null || c.isPlayer || hooked.Contains(c)) return;
            Creature.DamageEvent h = (hit, time) => OnNpcDamaged(c, hit, time);
            c.OnDamageEvent += h;
            handlers[c] = h; hooked.Add(c);
        }
        static void Unhook(Creature c)
        {
            if (c == null) return;
            if (handlers.TryGetValue(c, out var h)) { try { c.OnDamageEvent -= h; } catch { } handlers.Remove(c); }
            hooked.Remove(c);
            Marks.Forget(c);
            Highlight.Forget(c);
        }

        void OnKill(Creature c, Player p, CollisionInstance hit, EventTime t)
        {
            if (t != EventTime.OnEnd || c == null || c.isPlayer) return;
            Guard("kill", () =>
            {
                bool ours = p != null || Marks.RecentlyHitByPlayer(c);
                Guard("honor.kill", () => Honor.OnKilled(c, ours));
                Guard("frontier.kill", () => Frontier.OnKilled(c, ours));
                if (ours) Guard("honor.thirst", () => Honor.Bloodthirst(c));
                Guard("natives.kill", () => Natives.OnKilled(c));
                Marks.Forget(c);
                Highlight.Forget(c);
                if (ours && ColdBlood && Level >= 1) Core.Add(state == State.Active ? 0.12f : 0.25f);
                if (ours && Level >= 1 && state == State.Active) Sfx.Play2D("DE_Strike", 0.25f, 0.8f);
            });
        }

        static float nextKitTry;
        // ------------------------------------------------------------------ main loop
        static bool zoneMigrated; static float nextHideCheck;
        /// 0.35: the zones start Solid - once, for players who had Glow saved from before; their choice after that stands.
        static void MigrateZone()
        {
            if (Time.unscaledTime < 8f || string.IsNullOrEmpty(modFolder)) return;
            zoneMigrated = true;
            var dir = System.IO.Path.GetDirectoryName(modFolder.TrimEnd('/', '\\')); if (string.IsNullOrEmpty(dir)) return;
            var flag = System.IO.Path.Combine(dir, "Deadeye_zone_solid.flag");
            if (System.IO.File.Exists(flag)) return;
            try { System.IO.File.WriteAllText(flag, "0.35"); } catch { }
            if (zoneStyle != "solid") { zoneStyle = "solid"; Log("zones: set to Solid (0.35 default)"); }
        }
        public override void ScriptUpdate()
        {
            Guard("skills", TickSkills);
            Guard("playerhook", HookPlayer);
            if (!zoneMigrated) Guard("zone.migrate", MigrateZone);
            if (Time.unscaledTime >= nextKitTry) { nextKitTry = Time.unscaledTime + 3f; Guard("starterkit", StarterKit.TryAdd); Guard("regions", Regions.TryAdd); Guard("treeicon", TreeIcon.Tick); Guard("mapicons", MapIcons.Tick); }
            Guard("loadscreen.probe", LoadScreen.Probe);
            Guard("dress", Dress.Tick);
            Guard("westmap", WestMap.Tick);
            Guard("settings", Settings.Tick);
            Guard("imbue", GunImbue.Tick);
            Guard("honor", Honor.Tick);
            Guard("rounds", RoundCount.Tick);
            Guard("shop", ShopGuns.Tick);
            Guard("frontier", () => Frontier.Tick(state == State.Active, Time.timeScale));
            Guard("natives", () => Natives.Tick(state == State.Active));
            Guard("snakeoil", SnakeOilLook.Tick);
            Guard("gear.retries", Gear.TickRetries);
            if (Time.unscaledTime >= nextHideCheck) { nextHideCheck = Time.unscaledTime + 1.5f; Guard("gear.hidden", Gear.KeepHidden); }
            Guard("honor.reset", TickHonorReset);
            Guard("core", () => Core.Tick(state == State.Active));
            Guard("state", TickState);
            Guard("quickdraw", TickQuickDraw);
            Guard("abilities", TickAbilities);
            Guard("npcguns", NpcGuns.Tick);
            Guard("loadscreen", LoadScreen.Tick);
            Guard("menuscreen", LoadScreen.MenuTick);
            Guard("bounty", BountyHunters.Tick);
            Guard("music", Music.Tick);
            Guard("guns", Guns.Tick);
            Guard("marks", () => Marks.Tick(state == State.Active));
        }

        public override void ScriptLateUpdate()
        {
            Guard("visuals", () => Visuals.Late(fade));
            Guard("highlight", () => Highlight.Late(state == State.Active, fade));
            Guard("extras", () => Extras.Late(state == State.Active, fade));
            Guard("marks.late", Marks.Late);
            Guard("wrist", () => Visuals.Wrist(Core.Value, false));                    // no meter on the wrist: the one in view does the job
            Guard("hudmeter", () => Visuals.HudMeter(Core.Value, Level >= 1 && (state == State.Active || Time.unscaledTime < Core.showUntil)));
        }

        public override void ScriptFixedUpdate()
        {
            Guard("calm", Guns.Fixed);
            Guard("homing", Marks.Fixed);
        }

        // ------------------------------------------------------------------ state: your slow-mo becomes Deadeye
        internal enum State { Idle, Active }
        internal static State state = State.Idle;
        static float fade;
        internal static float Intensity => fade;
        static float foreignSince = -1f, foreignFocus; static bool thisSlowmoSeen;
        static TimeManager.SlowMotionState lastSlow = TimeManager.SlowMotionState.Disabled;
        static bool speedAdded;

        static Mana PlayerMana => Player.local != null && Player.local.creature != null ? Player.local.creature.mana : null;

        void TickState()
        {
            float now = Time.unscaledTime, dt = Time.unscaledDeltaTime;
            var slow = TimeManager.slowMotionState;
            float target = state == State.Active ? 1f : 0f;
            fade = Mathf.MoveTowards(fade, target, dt * (target > fade ? FadeIn : FadeOut));
            Sfx.Heartbeat(heartbeat ? fade : 0f);
            Sfx.Ambient(state == State.Active && fade > 0.6f && heartbeat);

            if (slow == TimeManager.SlowMotionState.Disabled) thisSlowmoSeen = false;
            if (state == State.Idle)
            {
                // the player's own slow-mo drains focus (or focus is infinite); a Rage moment or Boxer's slow-mo doesn't
                if (Level >= 1 && slow != TimeManager.SlowMotionState.Disabled && slow != TimeManager.SlowMotionState.Stopping && !thisSlowmoSeen)
                {
                    if (lastSlow == TimeManager.SlowMotionState.Disabled || foreignSince < 0f) { foreignSince = now; var m = PlayerMana; foreignFocus = m != null ? m.currentFocus : 0f; }
                    if (now - foreignSince > NoticeDelay)
                    {
                        var m = PlayerMana;
                        bool drains = m != null && m.currentFocus < foreignFocus - 0.0001f;
                        bool infinite = false; try { infinite = Mana.infiniteFocus; } catch { }
                        if (drains || infinite)
                        {
                            thisSlowmoSeen = true; foreignSince = -1f;
                            if (Core.Value >= 0.08f) Begin();
                            else { Sfx.Play2D("DE_Paint", 0.5f, 0.7f); Core.showUntil = now + 2f; }
                        }
                        else if (now - foreignSince > 0.6f) { thisSlowmoSeen = true; foreignSince = -1f; }
                    }
                }
                else foreignSince = -1f;
            }
            else
            {
                if (infiniteDeadeye) { var fm = PlayerMana; if (fm != null && fm.MaxFocus > 0f) fm.currentFocus = fm.MaxFocus; }   // infinite: your focus never runs dry either, so slow-mo holds
                if (slow == TimeManager.SlowMotionState.Disabled || slow == TimeManager.SlowMotionState.Stopping) End(false);
                else if (Core.Value <= 0f) End(false);                 // core empty: Deadeye fades, plain slow-mo carries on
                else if (Level < 1) End(false);
            }
            lastSlow = slow;
        }

        /// A shaman's dart: Deadeye won't start again until then.
        internal static float nerfUntil;
        internal static void KnockOut() { if (state == State.Active) End(true); }
        static void Begin()
        {
            if (state != State.Idle) return;
            if (Time.unscaledTime < nerfUntil) { Sfx.Play2D("DE_Paint", 0.6f, 0.55f); Core.showUntil = Time.unscaledTime + 2f; return; }   // the dart's poison still holds it down
            state = State.Active;
            Visuals.Flash(OneMan ? 0.25f : 0.45f);
            Marks.OnBegin();
            Sfx.Play2D(RdrSounds ? "DE_RdrEnter" : "DE_Enter", 0.9f, OneMan ? 1.15f : 1f);
            Guard("worldscale", () => TimeManager.SetSlowMotion(true, WorldScale, EnterCurve, null, true, false));
            Haptic(0.5f);
            Guard("speed", () =>
            {
                var loco = Player.local != null ? Player.local.locomotion : null;
                if (loco != null && loco.globalMoveSpeedMultiplier != null) { loco.globalMoveSpeedMultiplier.Add(instance, PlayerSpeed); speedAdded = true; }
            });
            Log($"Deadeye on (level {Level})");
        }

        static void End(bool hard)
        {
            Chain.Reset();
            if (speedAdded)
            {
                speedAdded = false;
                Guard("speed", () => { var loco = Player.local != null ? Player.local.locomotion : null; if (loco != null && loco.globalMoveSpeedMultiplier != null) loco.globalMoveSpeedMultiplier.Remove(instance); });
            }
            if (state == State.Idle) { if (hard) { fade = 0f; Sfx.Heartbeat(0f); } return; }
            state = State.Idle;
            if (burstUntil > 0f || ownUntil > 0f) { burstUntil = -1f; ownUntil = -1f; quickItem = null; if (TimeManager.slowMotionState != TimeManager.SlowMotionState.Disabled) Guard("slowmo.stop", TimeManager.StopSlowMotion); }
            if (!hard) Visuals.Flash(0.2f);
            // tier 3+: the world snaps back to speed instead of the game's slow wind-down
            if (!hard && (instantOnOff || Level >= 3) && TimeManager.slowMotionState == TimeManager.SlowMotionState.Stopping)
                Guard("slowmo.snap", () => TimeManager.SetSlowMotion(false, 1f, InstantCurve, null, true, false));
            Marks.OnEnd(hard);
            if (!hard) Sfx.Play2D(RdrSounds ? "DE_RdrExit" : "DE_Exit", 0.8f);
            Core.showUntil = Time.unscaledTime + 2.5f;
            if (hard) { fade = 0f; Sfx.Heartbeat(0f); }
        }

        // ------------------------------------------------------------------ Quick Draw: draw a weapon with enemies in sight and Deadeye kicks in;
        // it stays on while the weapon is in your hand and ends when you put it back (holster it or let it go), or the core runs out.
        static float burstUntil = -1f, quickReadyAt, quickGoneSince = -1f;
        const float QuickDrawFocusSeconds = 9f;        // a full focus bar lasts this long in Quick Draw
        static Item quickItem;
        static AnimationCurve burstCurve;
        static readonly Item[] heldWas = new Item[2];
        static readonly Dictionary<Item, float> lastHeldAt = new Dictionary<Item, float>();

        static void TickQuickDraw()
        {
            float now = Time.unscaledTime;
            var pl = Player.local; if (pl == null || pl.creature == null) return;
            if (state == State.Active && burstUntil > 0f)
            {
                // Quick Draw starts slow-mo itself, so it pays for it out of your focus like your own slow-mo does
                var fm = PlayerMana; bool inf = false; try { inf = Mana.infiniteFocus; } catch { }
                if (fm != null && !inf && fm.MaxFocus > 0f)
                {
                    fm.currentFocus = Mathf.Max(0f, fm.currentFocus - fm.MaxFocus * Time.unscaledDeltaTime / QuickDrawFocusSeconds);
                    Core.showUntil = now + 0.5f;
                    if (fm.currentFocus <= 0f) { End(false); return; }
                }
                bool inHand = false;
                foreach (var hh in new[] { pl.creature.handRight, pl.creature.handLeft })
                    if (hh != null && hh.grabbedHandle != null && hh.grabbedHandle.item != null && (hh.grabbedHandle.item == quickItem || IsWeapon(hh.grabbedHandle.item))) inHand = true;
                bool thrownAway = quickItem != null && quickItem.isFlying;             // a throw keeps Deadeye up until it lands
                if (inHand || thrownAway || Marks.Flying) quickGoneSince = -1f;
                else if (quickGoneSince < 0f) quickGoneSince = now;
                if (quickGoneSince > 0f && now - quickGoneSince > 0.3f)                // weapon put away: Deadeye ends
                {
                    burstUntil = -1f; quickGoneSince = -1f; quickItem = null;
                    if (TimeManager.slowMotionState != TimeManager.SlowMotionState.Disabled) Guard("slowmo.stop", TimeManager.StopSlowMotion);
                }
            }
            for (int i = 0; i < 2; i++)
            {
                var h = i == 0 ? pl.creature.handRight : pl.creature.handLeft;
                var it = h != null && h.grabbedHandle != null ? h.grabbedHandle.item : null;
                bool drawn = it != null && it != heldWas[i] && (!lastHeldAt.TryGetValue(it, out var t) || now - t > 2f);
                heldWas[i] = it;
                if (it != null) lastHeldAt[it] = now;
                if (!drawn || !QuickDraw || !autoStart || Level < 1 || state != State.Idle || now < quickReadyAt) continue;
                if (TimeManager.slowMotionState != TimeManager.SlowMotionState.Disabled || Core.Value < 0.2f || !IsWeapon(it) || !EnemyInSight(pl)) continue;
                TimeManager.SetSlowMotion(true, WorldScale, InstantCurve, null, true, false);       // a gunslinger's draw is instant
                thisSlowmoSeen = true;
                Begin();
                burstUntil = now; quickItem = it; quickGoneSince = -1f;    // on until the weapon goes back
                quickReadyAt = now + 3f;
                Log("Quick Draw");
            }
            if (lastHeldAt.Count > 64) lastHeldAt.Clear();
        }

        static bool IsWeapon(Item it)
        {
            if (Guns.IsGun(it)) return true;
            var ai = it.data != null ? it.data.moduleAI : null;
            return ai != null && ai.primaryClass != ItemModuleAI.WeaponClass.None && ai.primaryClass != ItemModuleAI.WeaponClass.Shield && ai.primaryClass != ItemModuleAI.WeaponClass.Wand;
        }

        static bool EnemyInSight(Player pl)
        {
            if (pl.head == null || pl.head.cam == null || Creature.allActive == null) return false;
            var cam = pl.head.cam.transform; int me = pl.creature.factionId;
            foreach (var c in Creature.allActive)
            {
                if (c == null || c.isPlayer || c.isKilled || c.factionId == me || c.ragdoll == null || c.ragdoll.headPart == null) continue;
                Vector3 d = c.ragdoll.headPart.transform.position - cam.position; float dist = d.magnitude;
                if (dist > 40f || Vector3.Dot(cam.forward, d / Mathf.Max(0.01f, dist)) < 0.4f) continue;
                if (Sight.Clear(cam.position + cam.forward * 0.25f, c, dist)) return true;
            }
            return false;
        }

        internal static void Haptic(float k)
        {
            var pl = Player.local; if (pl == null || pl.creature == null) return;
            Guard("haptic", () =>
            {
                var r = pl.creature.handRight; var l = pl.creature.handLeft;
                if (r != null && r.playerHand != null && r.playerHand.controlHand != null) r.playerHand.controlHand.HapticShort(k);
                if (l != null && l.playerHand != null && l.playerHand.controlHand != null) l.playerHand.controlHand.HapticShort(k);
            });
        }

        // ------------------------------------------------------------------ hits
        // In slow-mo you move fast compared to the world, and the game turns that speed straight into damage and push.
        // So any hit you land while time is slowed is brought back to what the same swing/throw/shot would do at normal speed.
        static bool applying;
        sealed class Pending { public float before, intended; }
        static readonly Dictionary<Creature, Pending> pending = new Dictionary<Creature, Pending>();

        // ------------------------------------------------------------------ Iron Nerves: you take less damage while in Deadeye
        static Creature hookedPlayer; static Creature.DamageEvent playerHandler; static float playerBefore = -1f, playerIntended;
        static void HookPlayer()
        {
            var c = Player.local != null ? Player.local.creature : null;
            if (c == hookedPlayer) return;
            if (hookedPlayer != null && playerHandler != null) { try { hookedPlayer.OnDamageEvent -= playerHandler; } catch { } }
            hookedPlayer = c; playerHandler = null;
            if (c == null) return;
            playerHandler = (hit, time) => Guard("ironnerves", () => OnPlayerDamaged(c, hit, time));
            c.OnDamageEvent += playerHandler;
        }
        static void OnPlayerDamaged(Creature c, CollisionInstance hit, EventTime time)
        {
            if (hit == null) return;
            if (time == EventTime.OnStart)
            {
                playerBefore = -1f;
                if (state != State.Active || !IronNerves) return;
                hit.damageStruct.damage *= 0.6f;
                playerBefore = c.currentHealth; playerIntended = Mathf.Max(0f, hit.damageStruct.damage);
                return;
            }
            Natives.OnPlayerHit(hit);
            if (playerBefore < 0f) return;
            float lost = playerBefore - c.currentHealth;
            if (!c.isKilled && lost > playerIntended + 0.5f) c.currentHealth = playerBefore - playerIntended;
            playerBefore = -1f;
        }

        static void OnNpcDamaged(Creature c, CollisionInstance hit, EventTime time)
        {
            if (hit == null || applying) return;
            Guard("hit", () =>
            {
                bool gun = Guns.IsGunHit(hit, out bool playerGun);
                bool fromPlayer = PlayerSource(hit) || playerGun;
                float ts = Time.timeScale;
                if (time == EventTime.OnStart)
                {
                    if (gun) { if (hit.damageStruct.pushLevel > 0) hit.damageStruct.pushLevel = 0; Guns.Calm(c, 3f); }
                    if (fromPlayer && c.isKilled) Honor.CorpseHit(c);
                    if (fromPlayer) { Honor.BeforeHit(c); if (state == State.Active) hit.damageStruct.damage *= Honor.DamageBonus; hit.damageStruct.damage *= Frontier.DamageTaken(c) * Natives.DamageTaken(c); }
                    if (fromPlayer && ts < 0.95f)
                    {
                        float k = Mathf.Clamp(ts * 1.6f, 0.4f, 1f);
                        hit.damageStruct.damage *= k;
                        hit.impactVelocity *= Mathf.Clamp(ts * 1.3f, 0.3f, 1f);
                        if (hit.damageStruct.pushLevel > 1) hit.damageStruct.pushLevel = 1;
                        pending[c] = new Pending { before = c.currentHealth, intended = Mathf.Max(0f, hit.damageStruct.damage) };
                        Guns.Calm(c, gun ? 3f : 4.5f);
                    }
                    return;
                }
                // OnEnd
                if (pending.TryGetValue(c, out var pd))
                {
                    pending.Remove(c);
                    float lost = pd.before - c.currentHealth;
                    if (!c.isKilled && lost > pd.intended + 0.5f) c.currentHealth = pd.before - pd.intended;   // the game used the raw number: give the rest back
                }
                if (!fromPlayer) return;
                Honor.OnPlayerHit(c);
                Marks.NotePlayerHit(c);
                Headshot(c, hit);
                if (state != State.Active || Level < 1) return;
                var part = hit.damageStruct.hitRagdollPart;
                if (part == null) return;
                if (c.isKilled) { Marks.DeadHit(c, part, hit.contactPoint, gun); return; }   // he died to this shot: marks still blow him apart
                applying = true;
                try { Marks.Crit(c, part, hit.contactPoint, hit.damageStruct.damage, gun); }
                finally { applying = false; }
            });
        }

        // ------------------------------------------------------------------ headshots pay you back: focus and Deadeye core
        static readonly Dictionary<Creature, float> lastHeadshot = new Dictionary<Creature, float>();
        static void Headshot(Creature c, CollisionInstance hit)
        {
            if (Level < 1) return;
            var part = hit.damageStruct.hitRagdollPart;
            if (part == null) return;
            var h = Anatomy.Classify(c, part, hit.contactPoint);
            if (h.grade != Anatomy.Grade.Lethal || !(h.name == "Head" || h.name == "Eye" || h.name == "Throat")) return;
            float now = Time.unscaledTime;
            if (lastHeadshot.TryGetValue(c, out var t) && now - t < 0.4f) return;          // one reward per shot, not per pellet
            lastHeadshot[c] = now;
            if (lastHeadshot.Count > 64) lastHeadshot.Clear();
            Core.Add(state == State.Active ? 0.10f : 0.18f);
            var m = PlayerMana;
            if (m != null && m.MaxFocus > 0f) m.currentFocus = Mathf.Min(m.MaxFocus, m.currentFocus + m.MaxFocus * 0.15f);
            if (EyeForEye) { Core.Add(state == State.Active ? 0.12f : 0.15f); Sfx.Play2D("DE_Bell", 0.7f, 1f); }   // Eye for an Eye: the bell, and more core
            else Sfx.Play2D("DE_Paint", 0.35f, 1.25f);
        }

        internal static void ApplyDamage(Creature c, CollisionInstance ci)
        {
            applying = true;
            try { c.Damage(ci); } finally { applying = false; }
        }
        internal static void ApplyDamage(Creature c, float amount)
        {
            applying = true;
            try { c.Damage(amount); } finally { applying = false; }
        }

        internal static bool PlayerSource(CollisionInstance hit)
        {
            var col = hit.sourceCollider; if (col == null) return false;
            var item = col.GetComponentInParent<Item>();
            if (item != null)
            {
                var h = item.mainHandler != null ? item.mainHandler : item.lastHandler;
                return h != null && h.creature != null && h.creature.isPlayer;
            }
            var rp = col.GetComponentInParent<RagdollPart>();
            return rp != null && rp.ragdoll != null && rp.ragdoll.creature != null && rp.ragdoll.creature.isPlayer;
        }
    }
}
