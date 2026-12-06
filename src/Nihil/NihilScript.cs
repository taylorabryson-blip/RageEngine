// Nihil Force for Blade & Sorcery: Nomad - the power of nothing. A spell in your spell wheel (no crystal, no tree).
// Charge it and the void sits in your palm. Hold it near someone and it drinks them in. Gestures while charged:
//   up = Rise (the dead stand up for you)   left = Ignite (black flame)   right = Dust   down = Command your risen
//   palm to your eyes = Void Sight (see through walls + danger sense)
// The spell JSON keeps a vanilla class with every effect off; all of Nihil happens here, so a game update can't break the spell itself.
using System;
using System.Collections.Generic;
using System.Reflection;
using ThunderRoad;
using UnityEngine;

namespace Nihil
{
    public sealed partial class NihilScript : ThunderScript
    {
        public const string Version = "0.1.2";
        public const string SpellId = "Nihil";
        internal static NihilScript instance;
        internal static string modFolder;

        static readonly HashSet<string> disabled = new HashSet<string>();
        internal static void Guard(string feature, Action a)
        {
            if (disabled.Contains(feature)) return;
            try { a(); }
            catch (Exception e)
            {
                if (e is MissingMethodException || e is MissingFieldException || e is TypeLoadException || e is MissingMemberException)
                { disabled.Add(feature); Debug.LogWarning($"[Nihil] '{feature}' turned off: not in this game version ({e.Message})"); }
                else Debug.LogWarning($"[Nihil] {feature}: {e.GetType().Name} {e.Message}");
            }
        }
        internal static void Log(string m) => Debug.Log("[Nihil] " + m);

        // ------------------------------------------------------------------ lifecycle
        public override void ScriptLoaded(ModManager.ModData modData)
        {
            base.ScriptLoaded(modData);
            instance = this;
            try { modFolder = modData.fullPath; } catch { }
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
            Guard("hook.existing", () => { if (Creature.allActive != null) foreach (var c in Creature.allActive) Powers.Hook(c); });
            Log($"Nihil Force {Version} enabled");
        }

        public override void ScriptDisable()
        {
            Guard("events.kill", () => EventManager.onCreatureKill -= OnKill);
            Guard("events.spawn", () => EventManager.onCreatureSpawn -= OnSpawn);
            Guard("events.despawn", () => EventManager.onCreatureDespawn -= OnDespawn);
            Guard("events.unload", () => EventManager.onLevelUnload -= OnLevelUnload);
            Teardown();
            base.ScriptDisable();
        }

        static void Teardown()
        {
            Guard("teardown", () => { Powers.Clear(); Sight.Clear(); Fx.Clear(); left.Reset(); right.Reset(); Sfx.Hum(0f, 0f); });
        }

        void OnLevelUnload(LevelData level, LevelData.Mode mode, EventTime t) { if (t == EventTime.OnStart) Teardown(); }
        void OnSpawn(Creature c) => Guard("hook", () => Powers.Hook(c));
        void OnDespawn(Creature c, EventTime t) { if (t == EventTime.OnStart) Guard("hook", () => Powers.Unhook(c)); }
        void OnKill(Creature c, Player p, CollisionInstance hit, EventTime t) { if (t == EventTime.OnEnd) Guard("kill", () => Powers.OnKilled(c)); }

        // ------------------------------------------------------------------ main loop
        static float nextGrant;
        public override void ScriptUpdate()
        {
            if (Time.unscaledTime >= nextGrant) { nextGrant = Time.unscaledTime + 2f; Guard("grant", Grant); }
            Guard("hands", TickHands);
            Guard("powers", Powers.Tick);
            Guard("sight", Sight.Tick);
        }
        public override void ScriptFixedUpdate() { Guard("pull", Powers.Fixed); }
        public override void ScriptLateUpdate()
        {
            Guard("orbs", LateOrbs);
            Guard("sight.late", Sight.Late);
            Guard("fx", Fx.Late);
        }

        /// Nihil is always in your wheel: if the player doesn't have the spell yet, give it to them.
        static bool granted;
        static void Grant()
        {
            var c = Player.local != null ? Player.local.creature : null;
            if (c == null) { granted = false; return; }
            if (c.HasSkill(SpellId)) { granted = true; return; }
            bool ok = false;
            var m = c.GetType().GetMethod("TryAddSkill", new[] { typeof(string) });
            if (m != null) { var r = m.Invoke(c, new object[] { SpellId }); ok = r is bool b && b; }
            if (!ok) { var m2 = c.GetType().GetMethod("AddSkill", new[] { typeof(string) }); if (m2 != null) { m2.Invoke(c, new object[] { SpellId }); ok = true; } }
            if (ok && !granted) Log("Nihil Force added to the spell wheel");
            granted = ok;
        }

        // ------------------------------------------------------------------ reflection: the spell caster on each hand
        static readonly Dictionary<string, MemberInfo> members = new Dictionary<string, MemberInfo>();
        internal static object Get(object o, string name)
        {
            if (o == null) return null;
            var t = o.GetType(); string key = t.FullName + "." + name;
            if (!members.TryGetValue(key, out var mi))
            {
                const BindingFlags f = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.FlattenHierarchy;
                for (var tt = t; tt != null && mi == null; tt = tt.BaseType)
                    mi = (MemberInfo)tt.GetField(name, f) ?? tt.GetProperty(name, f);
                members[key] = mi;
            }
            if (mi is FieldInfo fi) return fi.GetValue(o);
            if (mi is PropertyInfo pi) return pi.GetValue(o);
            return null;
        }
        internal static bool Set(object o, string name, object v)
        {
            if (o == null) return false;
            Get(o, name);
            if (!members.TryGetValue(o.GetType().FullName + "." + name, out var mi) || mi == null) return false;
            try { if (mi is FieldInfo fi) fi.SetValue(o, v); else if (mi is PropertyInfo pi && pi.CanWrite) pi.SetValue(o, v); else return false; return true; }
            catch { return false; }
        }

        // ------------------------------------------------------------------ hands: charge, hold and gestures
        internal enum Gesture { None, Up, Down, Left, Right, Eyes }

        internal sealed class HandState
        {
            internal Side side;
            internal bool casting;            // charging Nihil right now
            internal float charge;
            internal Vector3 orbPos;
            internal Vector3 aim;             // where the palm points
            internal RagdollHand hand;
            internal Fx.Orb orb;
            readonly Queue<KeyValuePair<float, Vector3>> trail = new Queue<KeyValuePair<float, Vector3>>();
            internal float coolUntil, eyeTime; internal bool armed = true, eyeLock;
            internal float still;             // seconds held fairly still (for the pull)
            internal Vector3 vel;
            internal void Reset() { casting = false; charge = 0f; trail.Clear(); if (orb != null) orb.on = false; still = 0f; }

            internal Gesture Track(Transform head, float now)
            {
                // positions relative to the head, so walking or turning doesn't look like a swipe
                var rel = orbPos - head.position;
                trail.Enqueue(new KeyValuePair<float, Vector3>(now, rel));
                while (trail.Count > 0 && now - trail.Peek().Key > 0.2f) trail.Dequeue();
                var first = trail.Peek();
                float span = Mathf.Max(0.016f, now - first.Key);
                var d = rel - first.Value;
                vel = d / span;
                float speed = vel.magnitude;
                still = speed < 0.9f ? still + Time.unscaledDeltaTime : 0f;

                // palm to the eyes
                float eyeDist = Vector3.Distance(orbPos, head.position);
                if (eyeDist > 0.36f) eyeLock = false;
                if (!eyeLock && eyeDist < 0.24f) { eyeTime += Time.unscaledDeltaTime; if (eyeTime > 0.3f) { eyeTime = 0f; eyeLock = true; return Gesture.Eyes; } }
                else eyeTime = 0f;

                if (!armed) { if (speed < 0.8f) armed = true; return Gesture.None; }
                if (now < coolUntil || charge < 0.35f) return Gesture.None;
                if (d.magnitude < 0.26f || speed < 1.7f) return Gesture.None;
                var right = Vector3.ProjectOnPlane(head.right, Vector3.up).normalized;
                float h = Vector3.Dot(d, right), v = Vector3.Dot(d, Vector3.up);
                Gesture g = Gesture.None;
                if (Mathf.Abs(v) > Mathf.Abs(h) * 1.25f && Mathf.Abs(v) > d.magnitude * 0.65f) g = v > 0 ? Gesture.Up : Gesture.Down;
                else if (Mathf.Abs(h) > Mathf.Abs(v) * 1.25f && Mathf.Abs(h) > d.magnitude * 0.65f) g = h > 0 ? Gesture.Right : Gesture.Left;
                if (g != Gesture.None) { armed = false; coolUntil = now + 0.45f; trail.Clear(); still = 0f; }
                return g;
            }
        }
        internal static readonly HandState left = new HandState { side = Side.Left }, right = new HandState { side = Side.Right };

        static void TickHands()
        {
            var pl = Player.local; var c = pl != null ? pl.creature : null;
            var cam = Fx.Cam;
            if (c == null || cam == null) { left.Reset(); right.Reset(); Sfx.Hum(0f, 0f); return; }
            var mana = c.mana;
            TickHand(left, c.handLeft, Get(mana, "casterLeft"), cam.transform);
            TickHand(right, c.handRight, Get(mana, "casterRight"), cam.transform);
            float ch = Mathf.Max(left.casting ? left.charge : 0f, right.casting ? right.charge : 0f);
            Sfx.Hum(ch, Mathf.Max(Powers.PullStrength(left), Powers.PullStrength(right)));
        }

        static void TickHand(HandState hs, RagdollHand hand, object caster, Transform head)
        {
            hs.hand = hand;
            if (caster == null) { var cc = Get(hand, "caster"); caster = cc; }
            var spell = Get(caster, "spellInstance");
            string id = Get(spell, "id") as string;
            bool firing = Get(caster, "isFiring") is bool f && f;
            float charge = Get(spell, "currentCharge") is float ch ? ch : 0f;
            bool nihil = id == SpellId && firing;
            if (!nihil) { if (hs.casting) { hs.Reset(); } return; }

            var src = Get(caster, "magicSource") as Transform;
            hs.casting = true; hs.charge = charge;
            hs.orbPos = src != null ? src.position : hand.transform.position;
            Vector3 palm = Vector3.zero; try { palm = hand.PalmDir; } catch { }
            hs.aim = palm.sqrMagnitude > 0.5f ? palm.normalized : head.forward;
            if (hs.orb == null || hs.orb.dead) hs.orb = Fx.Add(new Fx.Orb());
            hs.orb.on = true; hs.orb.charge = charge; hs.orb.pos = hs.orbPos;

            var g = hs.Track(head, Time.unscaledTime);
            if (g != Gesture.None) { Log($"{hs.side} hand: {g}"); Powers.Do(g, hs, head); }
        }

        static void LateOrbs()
        {
            // the orb follows the hand after the physics/IK step, so it doesn't lag a frame behind
            foreach (var hs in new[] { left, right })
            {
                if (hs.orb == null) continue;
                hs.orb.pull = Powers.PullStrength(hs);
                if (!hs.casting) { hs.orb.on = false; continue; }
                var caster = Get(Player.local?.creature?.mana, hs.side == Side.Left ? "casterLeft" : "casterRight");
                var src = Get(caster, "magicSource") as Transform;
                if (src != null) hs.orb.pos = src.position;
            }
        }

        internal static void Haptic(HandState hs, float k)
        {
            Guard("haptic", () => { var h = hs.hand; if (h != null && h.playerHand != null && h.playerHand.controlHand != null) h.playerHand.controlHand.HapticShort(k); });
        }
    }
}
