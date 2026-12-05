// Deadeye for Blade & Sorcery: Nomad - Red Dead style Deadeye: the world slows, turns amber, your heart pounds,
// weak spots light up and (at Mastery) you paint them and let it all go at once.
// A standalone mod. Works on its own; when Rage Engine is installed its hit reactions take every Deadeye strike.
// Uses only game API already verified against the real ThunderRoad.dll (the shared ThunderRoadStub).
using System;
using System.Collections.Generic;
using ThunderRoad;
using UnityEngine;

namespace Deadeye
{
    public sealed partial class DeadeyeScript : ThunderScript
    {
        public const string Version = "0.2.0";
        internal static DeadeyeScript instance;
        internal static string modFolder;
        internal static ModManager.ModData myModData;
        internal static bool rageEngine;      // Rage Engine is loaded: its HitDirector reacts to our strikes

        // ------------------------------------------------------------------ guards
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
            Guard("detect", () =>
            {
                if (ModManager.loadedMods == null) return;
                foreach (var m in ModManager.loadedMods)
                    if (m != null && m.Name != null && m.Name.IndexOf("Rage Engine", StringComparison.OrdinalIgnoreCase) >= 0) rageEngine = true;
            });
            Guard("events.kill", () => EventManager.onCreatureKill += OnKill);
            Guard("events.spawn", () => EventManager.onCreatureSpawn += OnSpawn);
            Guard("events.despawn", () => EventManager.onCreatureDespawn += OnDespawn);
            Guard("events.unload", () => EventManager.onLevelUnload += OnLevelUnload);
            Guard("hook.existing", () => { if (Creature.allActive != null) foreach (var c in Creature.allActive) Hook(c); });
            Log($"Deadeye {Version} enabled (Rage Engine {(rageEngine ? "found" : "not installed")})");
        }

        public override void ScriptDisable()
        {
            Guard("events.kill", () => EventManager.onCreatureKill -= OnKill);
            Guard("events.spawn", () => EventManager.onCreatureSpawn -= OnSpawn);
            Guard("events.despawn", () => EventManager.onCreatureDespawn -= OnDespawn);
            Guard("events.unload", () => EventManager.onLevelUnload -= OnLevelUnload);
            foreach (var c in new List<Creature>(hooked)) Unhook(c);
            ForceEnd(true);
            base.ScriptDisable();
        }

        void OnLevelUnload(LevelData level, LevelData.Mode mode, EventTime t)
        {
            if (t != EventTime.OnStart) return;
            ForceEnd(true);
            hooked.Clear();
            Visuals.Teardown();
        }

        // ------------------------------------------------------------------ creature hooks (critical hits)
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
        }

        void OnKill(Creature c, Player p, CollisionInstance hit, EventTime t)
        {
            if (t != EventTime.OnEnd || c == null || c.isPlayer) return;
            Guard("kill", () =>
            {
                bool ours = p != null || Marks.RecentlyHitByPlayer(c);
                Marks.Forget(c);
                if (!ours || !modEnabled) return;
                float gain = Level >= 3 ? 0.3f : Level == 2 ? 0.22f : 0.15f;
                if (state == State.Active) gain *= 0.5f;                 // a kill mid-Deadeye still feeds it, a little
                Core.Add(gain);
            });
        }

        // ------------------------------------------------------------------ main loop
        public override void ScriptUpdate()
        {
            if (!modEnabled) { if (state != State.Idle) ForceEnd(false); return; }
            Guard("settings", Settings.Tick);
            Guard("core", () => Core.Tick(state == State.Active));
            Guard("input", PollActivation);
            Guard("guns", Guns.Tick);
            Guard("state", TickState);
            if (state != State.Idle) Guard("marks", () => Marks.Tick(state == State.Active));
        }

        public override void ScriptLateUpdate()
        {
            Guard("visuals", () => Visuals.Late(Intensity));
            if (state != State.Idle || Marks.Busy) Guard("marks.late", Marks.Late);
            Guard("meter", () => Visuals.Meter(Core.Shown, state != State.Idle || Time.unscaledTime < Core.showUntil));
        }

        public override void ScriptFixedUpdate()
        {
            if (modEnabled) Guard("guns.fixed", Guns.Fixed);
            if (state != State.Idle || Marks.Busy) Guard("homing", Marks.Fixed);
        }

        // ------------------------------------------------------------------ the Deadeye state machine
        internal enum State { Idle, Active, Releasing }
        internal enum Owner { None, Own, Game }
        internal static State state = State.Idle;
        internal static Owner owner = Owner.None;
        static float fade;                       // 0..1 screen effect strength (real time)
        internal static float Intensity => fade;
        static float stateSince;
        static AnimationCurve curve;

        static TimeManager.SlowMotionState lastSlow = TimeManager.SlowMotionState.Disabled;
        static float foreignSince = -1f, foreignFocus;
        static bool ownSlowmo;                   // we called SetSlowMotion and it is still ours

        static Mana PlayerMana => Player.local != null && Player.local.creature != null ? Player.local.creature.mana : null;

        void TickState()
        {
            float now = Time.unscaledTime, dt = Time.unscaledDeltaTime;
            var slow = TimeManager.slowMotionState;

            // screen effect fades in fast, out a touch slower
            float target = state == State.Idle ? 0f : 1f;
            fade = Mathf.MoveTowards(fade, target, dt * (target > fade ? 4.5f : 2.8f));
            Sfx.Heartbeat(state != State.Idle ? fade : 0f);

            switch (state)
            {
                case State.Idle:
                    // "Game slow-mo becomes Deadeye": the player's own slow-mo (it drains focus) turns into Deadeye
                    if (UseGameSlowmo && slow != TimeManager.SlowMotionState.Disabled && !ownSlowmo)
                    {
                        if (lastSlow == TimeManager.SlowMotionState.Disabled) { foreignSince = now; var m = PlayerMana; foreignFocus = m != null ? m.currentFocus : 0f; }
                        if (foreignSince > 0f && now - foreignSince > 0.08f)
                        {
                            var m = PlayerMana;
                            bool focusDrains = m != null && m.currentFocus < foreignFocus - 0.0001f;
                            bool infinite = false; try { infinite = Mana.infiniteFocus; } catch { }
                            if (focusDrains || infinite) { Begin(Owner.Game); foreignSince = -1f; }
                            else if (now - foreignSince > 0.6f) foreignSince = -1f;   // someone else's slow-mo (a Rage moment, Boxer) - leave it alone
                        }
                    }
                    else foreignSince = -1f;
                    break;

                case State.Active:
                    if (owner == Owner.Game)
                    {
                        if (slow == TimeManager.SlowMotionState.Disabled || slow == TimeManager.SlowMotionState.Stopping) Release("slow-mo ended");
                    }
                    else
                    {
                        if (Core.Value <= 0f && !InfiniteCore) Release("core empty");
                        else if (slow == TimeManager.SlowMotionState.Disabled && now - stateSince > 0.5f) { ownSlowmo = false; Release("slow-mo stopped"); }
                    }
                    break;

                case State.Releasing:
                    if (!Marks.Releasing) Exit();
                    break;
            }
            lastSlow = slow;
        }

        internal static void Begin(Owner who)
        {
            if (state != State.Idle) return;
            state = State.Active; owner = who; stateSince = Time.unscaledTime;
            if (who == Owner.Own)
            {
                if (curve == null) curve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
                if (TimeManager.slowMotionState == TimeManager.SlowMotionState.Disabled)
                {
                    TimeManager.SetSlowMotion(true, SlowScale, curve, null, true, false);
                    ownSlowmo = true;
                }
            }
            Core.OnBegin();
            Marks.OnBegin();
            Sfx.Play2D("DE_Enter", 0.9f);
            Haptic(0.5f);
            Log($"Deadeye on ({who}, level {Level})");
        }

        internal static void Release(string why)
        {
            if (state != State.Active) return;
            state = State.Releasing; stateSince = Time.unscaledTime;
            Marks.BeginRelease();
            Log("release: " + why);
        }

        static void Exit()
        {
            state = State.Idle;
            if (ownSlowmo)
            {
                ownSlowmo = false;
                if (TimeManager.slowMotionState != TimeManager.SlowMotionState.Disabled) Guard("slowmo.stop", TimeManager.StopSlowMotion);
            }
            owner = Owner.None;
            Marks.OnEnd();
            Sfx.Play2D("DE_Exit", 0.8f);
            Core.showUntil = Time.unscaledTime + 2.5f;
        }

        internal static void ForceEnd(bool hard)
        {
            if (state == State.Idle) { if (hard) { fade = 0f; Sfx.Heartbeat(0f); } return; }
            Marks.Abort();
            state = State.Releasing;
            Exit();
            if (hard) { fade = 0f; Sfx.Heartbeat(0f); }
        }

        // ------------------------------------------------------------------ temple tap: empty hand at the side of your head + trigger
        static readonly bool[] trigWas = new bool[2];
        static float lastToggle;

        void PollActivation()
        {
            if (!UseTempleTap) return;
            var pl = Player.local; if (pl == null || pl.creature == null || pl.head == null || pl.head.cam == null) return;
            var cam = pl.head.cam.transform;
            for (int s = 0; s < 2; s++)
            {
                var hand = s == 0 ? pl.creature.handRight : pl.creature.handLeft;
                if (hand == null || hand.playerHand == null || hand.playerHand.controlHand == null) continue;
                bool trig = hand.playerHand.controlHand.usePressed;
                bool edge = trig && !trigWas[s];
                trigWas[s] = trig;
                if (!edge || hand.grabbedHandle != null) continue;
                Vector3 local = cam.InverseTransformPoint(hand.transform.position);
                // beside the temple: a little to the side, about eye height, not in front of the face
                bool atTemple = Mathf.Abs(local.x) > 0.04f && Mathf.Abs(local.x) < 0.24f && local.y > -0.10f && local.y < 0.14f && local.z > -0.14f && local.z < 0.12f;
                if (!atTemple || Time.unscaledTime - lastToggle < 0.4f) continue;
                lastToggle = Time.unscaledTime;
                if (state == State.Idle)
                {
                    if (Core.Value >= 0.12f || InfiniteCore) Begin(Owner.Own);
                    else { Sfx.Play2D("DE_Paint", 0.5f, 0.7f); hand.playerHand.controlHand.HapticShort(0.2f); Core.showUntil = Time.unscaledTime + 2f; }
                }
                else if (state == State.Active)
                {
                    if (owner == Owner.Game) { Guard("slowmo.stop", TimeManager.StopSlowMotion); Release("temple tap"); }
                    else Release("temple tap");
                }
            }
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

        // ------------------------------------------------------------------ critical hits during Deadeye
        static bool applying;
        static void OnNpcDamaged(Creature c, CollisionInstance hit, EventTime time)
        {
            if (time != EventTime.OnEnd || hit == null || applying || !modEnabled) return;
            Guard("crit", () =>
            {
                bool gun = Guns.IsGunHit(hit, out bool playerGun);
                if (gun) Guns.Jolt(c);                                   // bullets jolt, they don't launch
                bool fromPlayer = PlayerSource(hit, out _) || playerGun;
                if (!fromPlayer) return;
                Marks.NotePlayerHit(c);
                if (state != State.Active && !(state == State.Releasing && Marks.Releasing)) return;
                float dmg = hit.damageStruct.damage;
                var part = hit.damageStruct.hitRagdollPart;
                applying = true;
                try
                {
                    // level I: every hit in Deadeye lands harder
                    if (dmg > 0.5f && !c.isKilled) c.Damage(dmg * 0.25f * StrikePower);
                    if (Level >= 2 && part != null) Marks.TryCrit(c, part, hit.contactPoint, dmg, gun);
                }
                finally { applying = false; }
            });
        }

        /// Damage from Deadeye itself (strikes, crits) - our own damage handler ignores it.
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

        internal static bool PlayerSource(CollisionInstance hit, out Item item)
        {
            item = null;
            var col = hit.sourceCollider; if (col == null) return false;
            item = col.GetComponentInParent<Item>();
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
