// Nihil Force for Blade & Sorcery: Nomad - the power of nothing. Absorb the Nihil crystal core (or pick the Nihil Force
// starting kit in Crystal Hunt) and the spell is in your wheel.
// Charge it and the void sits in your palm. Hold it near someone and it drinks them in. Gestures while charged:
//   up = Rise (the dead stand up and fight for you; with no body in front of you it calls one back from your pool)
//   left = Ignite (black flame)   right = Dust   palm to your eyes = Void Sight (see through walls + danger sense)
//   hold it on one of your risen to pull them into your pool. Both hands together: Domain, Void Ball, Reap, Eclipse (Moves.cs).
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
        public const string Version = "0.4.0";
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
            Guard("teardown", () => { RestoreVanilla(); Powers.Clear(); Sight.Clear(); Fx.Clear(); left.Reset(); right.Reset(); both.Reset(); Merged = false; Sfx.Hum(0f, 0f); });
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

        /// Reports once what loaded, then keeps Nihil in the player's spells (the crystal unlocks it too).
        static bool granted, reported;
        static bool InCatalog(string category, string id)
        {
            try { var list = Catalog.GetDataList((Category)Enum.Parse(typeof(Category), category)); if (list != null) foreach (var d in list) if (d != null && d.id == id) return true; } catch { }
            return false;
        }
        static void Grant()
        {
            if (!reported)
            {
                var sp = Catalog.GetData<SkillData>(SpellId, false);
                if (sp == null) return;                                                     // catalog not ready yet
                reported = true;
                Log($"catalog: spell Nihil={(sp != null)} ({sp?.GetType().Name}), tree NihilForce={InCatalog("SkillTree", "NihilForce")}, crystal={Catalog.GetData<ItemData>("CrystalNihilT1", false) != null}");
            }
            Guard("starterkit", StarterKit.TryAdd);
            var c = Player.local != null ? Player.local.creature : null;
            if (c == null) { granted = false; return; }
            if (c.HasSkill(SpellId)) { if (!granted) Log("player has Nihil Force"); granted = true; return; }
            var data = Catalog.GetData<SkillData>(SpellId, false);
            foreach (var m in c.GetType().GetMethods(BindingFlags.Instance | BindingFlags.Public))
            {
                if (m.Name != "TryAddSkill" && m.Name != "AddSkill") continue;
                var ps = m.GetParameters(); if (ps.Length == 0) continue;
                object first = ps[0].ParameterType == typeof(string) ? (object)SpellId : ps[0].ParameterType.IsInstanceOfType(data) ? data : null;
                if (first == null) continue;
                var args = new object[ps.Length]; args[0] = first;
                for (int i = 1; i < ps.Length; i++) args[i] = ps[i].HasDefaultValue ? ps[i].DefaultValue : (ps[i].ParameterType.IsValueType ? Activator.CreateInstance(ps[i].ParameterType) : null);
                try { m.Invoke(c, args); } catch (Exception e) { Log($"{m.Name}: {e.InnerException?.Message ?? e.Message}"); continue; }
                if (c.HasSkill(SpellId)) { Log($"Nihil Force added to your spells ({m.Name})"); granted = true; return; }
            }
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

        /// Both hands charged and brought together: the darkness merges, and the two-hand moves are live.
        internal static bool Merged;
        internal static readonly HandState both = new HandState { side = Side.Right };
        static float mergeTime;

        static void TickHands()
        {
            var pl = Player.local; var c = pl != null ? pl.creature : null;
            var cam = Fx.Cam;
            if (c == null || cam == null) { left.Reset(); right.Reset(); both.Reset(); Merged = false; Sfx.Hum(0f, 0f); RestoreVanilla(); return; }
            var head = cam.transform;
            var gl = TickHand(left, c.handLeft, head);
            var gr = TickHand(right, c.handRight, head);
            if (!left.casting && !right.casting) RestoreVanilla();

            // merge: both charged, hands together for a quarter second; stays merged until they part
            bool bothOn = left.casting && right.casting;
            float gap = bothOn ? Vector3.Distance(left.orbPos, right.orbPos) : 99f;
            if (!Merged) { mergeTime = bothOn && gap < 0.3f ? mergeTime + Time.unscaledDeltaTime : 0f; if (mergeTime > 0.25f) { Merged = true; Log("merged"); Haptic(left, 0.6f); Haptic(right, 0.6f); Sfx.PlayAt("NF_Pull", left.orbPos, 0.7f); } }
            else if (!bothOn || gap > 0.55f) { Merged = false; mergeTime = 0f; both.Reset(); }

            if (Merged)
            {
                both.casting = true; both.charge = Mathf.Min(left.charge, right.charge);
                both.orbPos = (left.orbPos + right.orbPos) * 0.5f; both.aim = head.forward; both.hand = right.hand;
                if (both.orb == null || both.orb.dead) both.orb = Fx.Add(new Fx.Orb { scale = 1.9f });
                both.orb.on = true; both.orb.charge = both.charge; both.orb.pos = both.orbPos;
                if (left.orb != null) left.orb.on = false; if (right.orb != null) right.orb.on = false;
                var g = both.Track(head, Time.unscaledTime);
                if (g != Gesture.None && g != Gesture.Eyes) { Log($"both hands: {g}"); Moves.Do(g, both, head); }
            }
            else if (bothOn && gap < 0.6f) { }      // hands coming together to merge: that's not a swipe
            else
            {
                if (gl != Gesture.None) { Log($"left hand: {gl}"); Powers.Do(gl, left, head); }
                if (gr != Gesture.None) { Log($"right hand: {gr}"); Powers.Do(gr, right, head); }
            }
            float ch = Mathf.Max(left.casting ? left.charge : 0f, right.casting ? right.charge : 0f);
            Sfx.Hum(ch, Mathf.Max(Powers.PullStrength(left), Powers.PullStrength(right)));
            Guard("moves", Moves.Tick);
            Guard("risen2", Risen2.Tick);
        }

        static bool loggedCaster;
        static Gesture TickHand(HandState hs, RagdollHand hand, Transform head)
        {
            hs.hand = hand;
            var ci = ReadCaster(hs.side, hand);
            var spell = ci.spell; string id = ci.id; bool firing = ci.firing; float charge = ci.charge;
            bool nihil = id == SpellId && firing;
            if (!loggedCaster && ci.caster != null && spell != null) { loggedCaster = true; Log($"caster ok ({(disabled.Contains("caster.typed") ? "reflection" : "typed")}): spell={id} firing={firing} charge={charge:0.00} source={(ci.src != null)}"); }
            if (!nihil) { if (hs.casting) { hs.Reset(); } return Gesture.None; }

            var src = ci.src;
            Guard("hidevanilla", () => HideVanilla(spell));
            hs.casting = true; hs.charge = charge;
            hs.orbPos = src != null ? src.position : hand.transform.position;
            Vector3 palm = Vector3.zero; try { palm = hand.PalmDir; } catch { }
            hs.aim = palm.sqrMagnitude > 0.5f ? palm.normalized : head.forward;
            if (hs.orb == null || hs.orb.dead) hs.orb = Fx.Add(new Fx.Orb());
            hs.orb.on = !Merged; hs.orb.charge = charge; hs.orb.pos = hs.orbPos;
            return hs.Track(head, Time.unscaledTime);
        }

        /// The spell is the game's Gravity spell underneath; its purple orb and sparks are hidden so only Nihil's darkness shows.
        static readonly Dictionary<Type, List<FieldInfo>> effectFields = new Dictionary<Type, List<FieldInfo>>();
        static readonly List<Renderer> hiddenR = new List<Renderer>(); static readonly List<Light> hiddenL = new List<Light>(); static readonly List<AudioSource> hiddenA = new List<AudioSource>();
        /// The game reuses its effects, so everything hidden is switched back on as soon as Nihil isn't being cast.
        static void RestoreVanilla()
        {
            if (hiddenR.Count == 0 && hiddenL.Count == 0 && hiddenA.Count == 0) return;
            foreach (var r in hiddenR) if (r != null) r.enabled = true;
            foreach (var l in hiddenL) if (l != null) l.enabled = true;
            foreach (var a in hiddenA) if (a != null) a.mute = false;
            hiddenR.Clear(); hiddenL.Clear(); hiddenA.Clear();
        }
        static void HideVanilla(object spell)
        {
            if (spell == null) return;
            var t = spell.GetType();
            if (!effectFields.TryGetValue(t, out var list))
            {
                list = new List<FieldInfo>();
                for (var tt = t; tt != null; tt = tt.BaseType)
                    foreach (var f in tt.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                        if (f.FieldType.Name == "EffectInstance") list.Add(f);
                effectFields[t] = list;
                Log($"hiding {list.Count} vanilla effects on {t.Name}");
            }
            foreach (var f in list)
            {
                var ei = f.GetValue(spell); if (ei == null) continue;
                if (!(Get(ei, "effects") is System.Collections.IEnumerable effects)) continue;
                foreach (var e in effects)
                {
                    if (!(e is Component comp) || comp == null) continue;
                    foreach (var r in comp.GetComponentsInChildren<Renderer>(true)) if (r.enabled) { r.enabled = false; hiddenR.Add(r); }
                    foreach (var l in comp.GetComponentsInChildren<Light>(true)) if (l.enabled) { l.enabled = false; hiddenL.Add(l); }
                    foreach (var a in comp.GetComponentsInChildren<AudioSource>(true)) if (!a.mute) { a.mute = true; hiddenA.Add(a); }
                }
            }
        }

        static readonly HandState[] allHands = { left, right, both };      // no new array every frame (Quest GC)

        /// What a hand's spell caster is doing. Reads the game's SpellCaster directly (fast, compiled against the stub);
        /// if this game version renamed any of it, "caster.typed" switches itself off and the old reflection path takes over.
        internal struct CastInfo { public object caster, spell; public string id; public bool firing; public float charge; public Transform src; }
        internal static CastInfo ReadCaster(Side side, RagdollHand hand)
        {
            var ci = new CastInfo();
            var c = Player.local != null ? Player.local.creature : null;
            if (!disabled.Contains("caster.typed"))
            {
                try { ReadTyped(c, side, hand, ref ci); return ci; }        // no lambda here: this runs every frame
                catch (Exception e) when (e is MissingMethodException || e is MissingFieldException || e is TypeLoadException || e is MissingMemberException)
                { disabled.Add("caster.typed"); Debug.LogWarning($"[Nihil] typed caster read off, using reflection ({e.Message})"); ci = new CastInfo(); }
            }
            object caster = Get(c != null ? c.mana : null, side == Side.Left ? "casterLeft" : "casterRight") ?? Get(hand, "caster");
            var spell = Get(caster, "spellInstance");
            ci.caster = caster; ci.spell = spell; ci.id = Get(spell, "id") as string;
            ci.firing = Get(caster, "isFiring") is bool f && f;
            ci.charge = Get(spell, "currentCharge") is float ch ? ch : 0f;
            ci.src = Get(caster, "magicSource") as Transform;
            return ci;
        }
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static void ReadTyped(Creature c, Side side, RagdollHand hand, ref CastInfo ci)
        {
            SpellCaster sc = null;
            if (c != null && c.mana != null) sc = side == Side.Left ? c.mana.casterLeft : c.mana.casterRight;
            if (sc == null && hand != null) sc = hand.caster;
            ci.caster = sc; if (sc == null) return;
            var sp = sc.spellInstance;
            ci.spell = sp; ci.id = sp != null ? sp.id : null; ci.firing = sc.isFiring; ci.src = sc.magicSource;
            ci.charge = sp is SpellCastCharge ch ? ch.currentCharge : 0f;
        }

        static void LateOrbs()
        {
            // the orb follows the hand after the physics/IK step, so it doesn't lag a frame behind
            foreach (var hs in allHands)
            {
                if (hs.orb == null) continue;
                hs.orb.pull = Powers.PullStrength(hs);
                if (!hs.casting) { hs.orb.on = false; continue; }
                if (hs == both) { hs.orb.pos = (left.orb != null ? left.orb.pos : hs.orbPos) * 0.5f + (right.orb != null ? right.orb.pos : hs.orbPos) * 0.5f; continue; }
                var src = ReadCaster(hs.side, hs.hand).src;
                if (src != null) hs.orb.pos = src.position;
            }
        }

        internal static void Haptic(HandState hs, float k)
        {
            Guard("haptic", () => { var h = hs.hand; if (h != null && h.playerHand != null && h.playerHand.controlHand != null) h.playerHand.controlHand.HapticShort(k); });
        }
    }
}
