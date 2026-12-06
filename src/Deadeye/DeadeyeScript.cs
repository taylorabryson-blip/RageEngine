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
        public const string Version = "0.7.0";
        internal static DeadeyeScript instance;
        internal static string modFolder;
        internal static ModManager.ModData myModData;

        static readonly HashSet<string> disabled = new HashSet<string>();
        internal static void Guard(string feature, Action a)
        {
            if (disabled.Contains(feature)) return;
            try { a(); }
            catch (Exception e)
            {
                if (e is MissingMethodException || e is MissingFieldException || e is TypeLoadException || e is MissingMemberException)
                { disabled.Add(feature); Debug.LogWarning($"[Deadeye] '{feature}' turned off: not in this game version ({e.Message})"); }
                else Debug.LogWarning($"[Deadeye] {feature}: {e.GetType().Name} {e.Message}");
            }
        }
        internal static void Log(string m) => Debug.Log("[Deadeye] " + m);

        // ------------------------------------------------------------------ the skill tree
        internal const string SkCore = "DeadeyeCore", SkColdBlood = "DeadeyeColdBlood", SkMarked = "DeadeyeMarked", SkSteady = "DeadeyeSteadyHand", SkMastery = "DeadeyeMastery", SkQuickDraw = "DeadeyeQuickDraw", SkLockdown = "DeadeyeLockdown",
            SkSixthSense = "DeadeyeSixthSense", SkDeadCalm = "DeadeyeDeadCalm", SkExecutioner = "DeadeyeExecutioner";
        static readonly string[] allSkills = { SkCore, SkColdBlood, SkSixthSense, SkMarked, SkSteady, SkQuickDraw, SkDeadCalm, SkMastery, SkLockdown, SkExecutioner };
        internal static int Level;               // 0 = no Deadeye, 1 = Deadeye, 2 = Marked, 3 = Mastery
        internal static bool ColdBlood, SteadyHand, QuickDrawOn, Lockdown, SixthSense, DeadCalm, Executioner;
        /// How much of the tree you own, 0..1. The world starts out only lightly tinted and gets darker as you master Deadeye.
        internal static float Mastery01 = 1f;
        static bool treeLoaded; static float nextSkillCheck;

        static void TickSkills()
        {
            if (Time.unscaledTime < nextSkillCheck) return;
            nextSkillCheck = Time.unscaledTime + 0.5f;
            var c = Player.local != null ? Player.local.creature : null;
            if (c == null) return;
            treeLoaded = Catalog.GetData<SkillData>(SkCore, false) != null;
            if (!treeLoaded) { Level = 3; ColdBlood = SteadyHand = QuickDrawOn = Lockdown = SixthSense = DeadCalm = Executioner = true; Mastery01 = 1f; return; }      // tree didn't load: everything on, so the mod still works
            Level = c.HasSkill(SkMastery) ? 3 : c.HasSkill(SkMarked) ? 2 : c.HasSkill(SkCore) ? 1 : 0;
            ColdBlood = c.HasSkill(SkColdBlood);
            SteadyHand = c.HasSkill(SkSteady);
            QuickDrawOn = Level >= 2 && c.HasSkill(SkQuickDraw);
            Lockdown = Level >= 3 && c.HasSkill(SkLockdown);
            SixthSense = Level >= 1 && c.HasSkill(SkSixthSense);
            DeadCalm = Level >= 2 && c.HasSkill(SkDeadCalm);
            Executioner = Level >= 3 && c.HasSkill(SkExecutioner);
            int owned = 0; foreach (var id in allSkills) if (c.HasSkill(id)) owned++;
            Mastery01 = owned / (float)allSkills.Length;
            HookPlayer(c);
        }

        // ------------------------------------------------------------------ lifecycle
        public override void ScriptLoaded(ModManager.ModData modData)
        {
            base.ScriptLoaded(modData);
            instance = this;
            try { modFolder = modData.fullPath; } catch { }
            myModData = modData;
            Guard("sounds", () => Sfx.LoadAll(modFolder));
        }

        public override void ScriptEnable()
        {
            base.ScriptEnable();
            instance = this;
            Guard("events.kill", () => EventManager.onCreatureKill += OnKill);
            Guard("events.spawn", () => EventManager.onCreatureSpawn += OnSpawn);
            Guard("events.despawn", () => EventManager.onCreatureDespawn += OnDespawn);
            Guard("events.unload", () => EventManager.onLevelUnload += OnLevelUnload);
            Guard("hook.existing", () => { if (Creature.allActive != null) foreach (var c in Creature.allActive) Hook(c); });
            Log($"Deadeye {Version} enabled");
        }

        public override void ScriptDisable()
        {
            Guard("events.kill", () => EventManager.onCreatureKill -= OnKill);
            Guard("events.spawn", () => EventManager.onCreatureSpawn -= OnSpawn);
            Guard("events.despawn", () => EventManager.onCreatureDespawn -= OnDespawn);
            Guard("events.unload", () => EventManager.onLevelUnload -= OnLevelUnload);
            foreach (var c in new List<Creature>(hooked)) Unhook(c);
            if (playerHooked != null && playerHandler != null) { try { playerHooked.OnDamageEvent -= playerHandler; } catch { } playerHooked = null; }
            End(true);
            base.ScriptDisable();
        }

        void OnLevelUnload(LevelData level, LevelData.Mode mode, EventTime t)
        {
            if (t != EventTime.OnStart) return;
            End(true);
            Marks.Clear();
            Highlight.ClearAll();
            QuickDraw.Clear();
            hooked.Clear(); handlers.Clear();
            Visuals.Teardown();
        }

        // ------------------------------------------------------------------ creature hooks
        static readonly HashSet<Creature> hooked = new HashSet<Creature>();
        static readonly Dictionary<Creature, Creature.DamageEvent> handlers = new Dictionary<Creature, Creature.DamageEvent>();

        void OnSpawn(Creature c) => Guard("hook", () => Hook(c));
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

        // ------------------------------------------------------------------ Dead Calm (tier 2 side skill): in Deadeye, hits on you drain the core first
        // A full core soaks up to half your max health; each hit is cut by 75% while there's core to pay for it.
        static Creature playerHooked; static Creature.DamageEvent playerHandler;
        static float calmBefore = -1f, calmIntended;
        static void HookPlayer(Creature c)
        {
            if (c == playerHooked) return;
            if (playerHooked != null && playerHandler != null) { try { playerHooked.OnDamageEvent -= playerHandler; } catch { } }
            playerHooked = c;
            playerHandler = (hit, time) => Guard("deadcalm", () => OnPlayerDamaged(c, hit, time));
            c.OnDamageEvent += playerHandler;
        }
        static void OnPlayerDamaged(Creature me, CollisionInstance hit, EventTime time)
        {
            if (hit == null) return;
            if (time == EventTime.OnStart)
            {
                calmBefore = -1f;
                if (!DeadCalm || state != State.Active || Core.Value <= 0f) return;
                float dmg = hit.damageStruct.damage; if (dmg <= 0f) return;
                float pool = Mathf.Max(1f, me.maxHealth * 0.5f);              // a full core = half your health
                float soak = Mathf.Min(dmg * 0.75f, Core.Value * pool);
                if (soak <= 0f) return;
                hit.damageStruct.damage = dmg - soak;
                Core.Value = Mathf.Clamp01(Core.Value - soak / pool); Core.showUntil = Time.unscaledTime + 2f;
                calmBefore = me.currentHealth; calmIntended = dmg - soak;
                Sfx.Play2D("DE_Paint", 0.35f, 0.6f);
                return;
            }
            // OnEnd: if the game took the raw number anyway, give the soaked part back
            if (calmBefore >= 0f && !me.isKilled && calmBefore - me.currentHealth > calmIntended + 0.5f) me.currentHealth = calmBefore - calmIntended;
            calmBefore = -1f;
        }

        void OnKill(Creature c, Player p, CollisionInstance hit, EventTime t)
        {
            if (t != EventTime.OnEnd || c == null || c.isPlayer) return;
            Guard("kill", () =>
            {
                bool ours = p != null || Marks.RecentlyHitByPlayer(c);
                bool marked = Marks.WasMarked(c);
                Marks.Forget(c);
                Highlight.Forget(c);
                if (ours && ColdBlood && Level >= 1) Core.Add(state == State.Active ? 0.12f : 0.25f);
                if (ours && marked && Executioner) Core.Add(0.1f);                 // Executioner: a marked kill gives core back
            });
        }

        static float nextKitTry;
        // ------------------------------------------------------------------ main loop
        public override void ScriptUpdate()
        {
            Guard("skills", TickSkills);
            if (Time.unscaledTime >= nextKitTry) { nextKitTry = Time.unscaledTime + 3f; Guard("starterkit", StarterKit.TryAdd); }
            Guard("settings", Settings.Tick);
            Guard("core", () => Core.Tick(state == State.Active));
            Guard("state", TickState);
            Guard("guns", Guns.Tick);
            Guard("quickdraw", QuickDraw.Tick);
            Guard("marks", () => Marks.Tick(state == State.Active));
        }

        public override void ScriptLateUpdate()
        {
            Guard("visuals", () => Visuals.Late(fade));
            Guard("highlight", () => Highlight.Late(state == State.Active, fade));
            Guard("marks.late", Marks.Late);
            Guard("wrist", () => Visuals.Wrist(Core.Value, Level >= 1));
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
        static float foreignSince = -1f, foreignFocus; static bool thisSlowmoSeen; static float slowGrace = -1f;
        static TimeManager.SlowMotionState lastSlow = TimeManager.SlowMotionState.Disabled;
        static bool speedAdded;

        static Mana PlayerMana => Player.local != null && Player.local.creature != null ? Player.local.creature.mana : null;

        void TickState()
        {
            float now = Time.unscaledTime, dt = Time.unscaledDeltaTime;
            var slow = TimeManager.slowMotionState;
            float target = state == State.Active ? 1f : 0f;
            fade = Mathf.MoveTowards(fade, target, dt * (target > fade ? 4.5f : 2.8f));
            Sfx.Heartbeat(heartbeat ? fade : 0f);

            if (slow == TimeManager.SlowMotionState.Disabled) thisSlowmoSeen = false;
            if (state == State.Idle)
            {
                // the player's own slow-mo drains focus (or focus is infinite); a Rage moment or Boxer's slow-mo doesn't
                if (Level >= 1 && slow != TimeManager.SlowMotionState.Disabled && slow != TimeManager.SlowMotionState.Stopping && !thisSlowmoSeen)
                {
                    if (lastSlow == TimeManager.SlowMotionState.Disabled || foreignSince < 0f) { foreignSince = now; var m = PlayerMana; foreignFocus = m != null ? m.currentFocus : 0f; }
                    if (now - foreignSince > 0.08f)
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
                if ((slow == TimeManager.SlowMotionState.Disabled && Time.unscaledTime > slowGrace) || slow == TimeManager.SlowMotionState.Stopping) End(false);   // (Quick Draw's slow-mo may take a frame to start)
                else if (Core.Value <= 0f) End(false);                 // core empty: Deadeye fades, plain slow-mo carries on
                else if (Level < 1) End(false);
            }
            lastSlow = slow;
        }

        static void Begin()
        {
            if (state != State.Idle) return;
            state = State.Active;
            Marks.OnBegin();
            Sfx.Play2D("DE_Enter", 0.9f);
            Haptic(0.5f);
            Guard("speed", () =>
            {
                var loco = Player.local != null ? Player.local.locomotion : null;
                if (loco != null && loco.globalMoveSpeedMultiplier != null) { loco.globalMoveSpeedMultiplier.Add(instance, PlayerSpeedUp); speedAdded = true; }
            });
            Log($"Deadeye on (level {Level})");
        }

        /// Quick Draw: Deadeye starts from drawing a gun, with its own slow-mo (no focus drain to wait for).
        internal static void BeginQuickDraw()
        {
            if (state != State.Idle || Level < 1) return;
            thisSlowmoSeen = true; foreignSince = -1f; slowGrace = Time.unscaledTime + 0.4f;
            Begin();
        }

        static void End(bool hard)
        {
            if (speedAdded)
            {
                speedAdded = false;
                Guard("speed", () => { var loco = Player.local != null ? Player.local.locomotion : null; if (loco != null && loco.globalMoveSpeedMultiplier != null) loco.globalMoveSpeedMultiplier.Remove(instance); });
            }
            if (state == State.Idle) { if (hard) { fade = 0f; Sfx.Heartbeat(0f); } return; }
            state = State.Idle;
            Marks.OnEnd(hard);
            if (!hard) Sfx.Play2D("DE_Exit", 0.8f);
            Core.showUntil = Time.unscaledTime + 2.5f;
            if (hard) { fade = 0f; Sfx.Heartbeat(0f); }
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
                Marks.NotePlayerHit(c);
                if (state != State.Active || Level < 2) return;
                var part = hit.damageStruct.hitRagdollPart;
                if (part == null || c.isKilled) return;
                applying = true;
                try { Marks.Crit(c, part, hit.contactPoint, hit.damageStruct.damage, gun); }
                finally { applying = false; }
            });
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
