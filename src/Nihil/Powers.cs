// Nihil Force - what the darkness does with one hand: the pull, Rise, the pool of risen, Ignite and Dust.
//  - Rise: the dead get up as a brand-new body (clean health, clean brain, your side) and go straight for your enemies.
//  - The pool: pull one of your risen into your hand and it's stored. Swipe up with no body in front of you to call it back.
//  - Wounds are remembered while NPCs live, so the risen burn with black flame exactly where they were hurt.
// Nihil never touches a creature's materials or renderers (0.5.1: the old dust tint did, and broke NPC textures game-wide).
// What it does change (colors through the game's own color system, colliders) is put back before the body goes back to
// the game's pool, so no other NPC ever spawns black or broken.
using System.Collections.Generic;
using ThunderRoad;
using UnityEngine;

namespace Nihil
{
    internal static class Powers
    {
        internal const int PlayerFaction = 2;

        // ------------------------------------------------------------------ wounds
        internal struct Wound { public RagdollPart.Type part; public Vector3 local; }
        static readonly Dictionary<Creature, List<Wound>> wounds = new Dictionary<Creature, List<Wound>>();
        static readonly Dictionary<Creature, Creature.DamageEvent> handlers = new Dictionary<Creature, Creature.DamageEvent>();

        internal static void Hook(Creature c)
        {
            if (c == null || c.isPlayer || handlers.ContainsKey(c)) return;
            Creature.DamageEvent h = (hit, t) => NihilScript.Guard("wound", () => OnDamaged(c, hit, t));
            c.OnDamageEvent += h; handlers[c] = h;
        }
        internal static void Unhook(Creature c)
        {
            if (c == null) return;
            Restore(c);
            if (handlers.TryGetValue(c, out var h)) { try { c.OnDamageEvent -= h; } catch { } handlers.Remove(c); }
            wounds.Remove(c);
            if (risen.TryGetValue(c, out var r)) { r.StopFx(); risen.Remove(c); }
            if (burning.TryGetValue(c, out var b)) { foreach (var f in b.flames) f.Stop(); burning.Remove(c); }
            dissolving.Remove(c);
            Moves.Forget(c);
            Risen2.Forget(c);
            Darkness.Forget(c);
        }
        static void OnDamaged(Creature c, CollisionInstance hit, EventTime t)
        {
            if (t != EventTime.OnEnd || hit == null) return;
            Darkness.OnHit(c, hit);
            if (IsRisen(c)) return;
            var part = hit.damageStruct.hitRagdollPart; if (part == null) return;
            if (!wounds.TryGetValue(c, out var l)) wounds[c] = l = new List<Wound>();
            var local = part.transform.InverseTransformPoint(hit.contactPoint);
            foreach (var w in l) if (w.part == part.type && (w.local - local).sqrMagnitude < 0.01f) return;
            if (l.Count >= 8) l.RemoveAt(0);
            l.Add(new Wound { part = part.type, local = local });
        }

        // ------------------------------------------------------------------ helpers
        internal static Creature Me => Player.local != null ? Player.local.creature : null;
        internal static bool IsRisen(Creature c) => c != null && risen.ContainsKey(c);
        internal static bool Valid(Creature c) => c != null && !c.isPlayer && c.ragdoll != null && c.gameObject.activeInHierarchy && !dissolving.ContainsKey(c);
        internal static bool Enemy(Creature c) => Valid(c) && !c.isKilled && !IsRisen(c) && c.factionId != PlayerFaction;
        internal static Vector3 Center(Creature c)
        {
            var rp = c.ragdoll != null ? c.ragdoll.rootPart : null;
            var hp = c.ragdoll != null ? c.ragdoll.headPart : null;
            if (rp != null && hp != null) return Vector3.Lerp(rp.transform.position, hp.transform.position, 0.45f);
            return c.transform.position + Vector3.up;
        }
        internal static RagdollPart Part(Creature c, RagdollPart.Type t)
        {
            if (c?.ragdoll?.parts == null) return null;
            foreach (var p in c.ragdoll.parts) if (p != null && p.type == t) return p;
            return null;
        }
        internal static List<Vector3> Points(Creature c)
        {
            var pts = new List<Vector3>();
            if (c?.ragdoll?.parts != null) foreach (var p in c.ragdoll.parts) if (p != null) pts.Add(p.transform.position);
            if (pts.Count == 0 && c != null) pts.Add(Center(c));
            return pts;
        }

        /// The creature that best matches where you're looking: small angle first, then distance.
        internal static Creature Pick(Transform head, float maxDeg, float maxDist, System.Func<Creature, bool> ok)
        {
            if (Creature.allActive == null) return null;
            Creature best = null; float bestScore = float.MaxValue;
            foreach (var c in Creature.allActive)
            {
                if (!ok(c)) continue;
                var to = Center(c) - head.position; float d = to.magnitude; if (d > maxDist) continue;
                float ang = Vector3.Angle(head.forward, to);
                if (ang > maxDeg && d > 2.2f) continue;
                float score = ang + d * 2f;
                if (score < bestScore) { bestScore = score; best = c; }
            }
            return best;
        }
        internal static Creature NearestEnemy(Vector3 from, float maxDist)
        {
            Creature best = null; float bd = maxDist;
            if (Creature.allActive != null) foreach (var c in Creature.allActive) if (Enemy(c)) { float d = Vector3.Distance(c.transform.position, from); if (d < bd) { bd = d; best = c; } }
            return best;
        }

        // ------------------------------------------------------------------ gestures (one hand)
        internal static void Do(NihilScript.Gesture g, NihilScript.HandState hs, Transform head)
        {
            if (g == NihilScript.Gesture.Eyes) { Sight.Toggle(hs); return; }
            // holding someone in the Black Vortex: throw, slam or toss them
            if (pulls.TryGetValue(hs, out var held) && held.victim != null && held.atHand > 0.05f)
            {
                var v = held.victim; var part = held.part; EndPull(held); pulls.Remove(hs);
                Vector3 dir;
                switch (g)
                {
                    case NihilScript.Gesture.Push: dir = (Vector3.Slerp(hs.vel.normalized, head.forward, 0.5f) + Vector3.up * 0.15f).normalized * (hs.level >= 2 ? 26f : 18f); break;
                    case NihilScript.Gesture.Down: dir = Vector3.down * 22f; break;
                    case NihilScript.Gesture.Up: dir = Vector3.up * 16f + head.forward * 3f; break;
                    default: dir = Vector3.ProjectOnPlane(hs.vel, Vector3.up).normalized * 16f + Vector3.up * 3f; break;
                }
                Throw(v, dir, g == NihilScript.Gesture.Down);
                NihilScript.Haptic(hs, 1f);
                return;
            }
            switch (g)
            {
                case NihilScript.Gesture.Push: Abilities.DarkMatter(hs, head); break;                     // a compressed ball of darkness that crushes where it lands
                case NihilScript.Gesture.Up:                                                             // someone you swallowed comes back out as your risen
                    if (pool.Count == 0) { NihilScript.Haptic(hs, 0.15f); break; }
                    if (hs.level >= 2) Abilities.Liberation(hs, head, people: true, items: false);      // second charge: all of them
                    else { Summon(head); NihilScript.Haptic(hs, 0.8f); }
                    break;
                case NihilScript.Gesture.Down: Darkness.Hole(hs, head); break;                           // a Black Hole opens where you look
                case NihilScript.Gesture.Right: DustGesture(hs, head); break;                            // disintegrate
                case NihilScript.Gesture.Left: Abilities.Liberation(hs, head, people: false, items: true); break;   // spit out everything you swallowed at them
            }
        }

        /// Thrown out of the Black Vortex: flung hard, and hurt when they land.
        static void Throw(Creature v, Vector3 vel, bool slam)
        {
            if (v == null) return;
            NihilScript.Guard("throw", () =>
            {
                v.ragdoll.SetState(Ragdoll.State.Destabilized);
                if (v.ragdoll.parts != null) foreach (var p in v.ragdoll.parts) if (p != null && p.physicBody != null) p.physicBody.AddForce(vel - p.physicBody.velocity, ForceMode.VelocityChange);
                if (!v.isKilled && !IsRisen(v)) v.Damage(slam ? 25f : 12f);
            });
            if (slam) { var at = Center(v); Fx.Add(new Fx.AshBurst(new[] { at + Vector3.down * 0.8f }, 1.2f)); }
            Sfx.PlayAt("NF_Ignite", Center(v), 1f);
            NihilScript.Log(slam ? "slam" : "throw");
        }

        // ------------------------------------------------------------------ the pull: hold the darkness near someone
        sealed class Pull
        {
            public Creature victim; public Item item; public RagdollPart part; public Fx.Flame mark;
            public float k, drain, atHand, burn; public Fx.Tether tether; public bool ragdolled, drained; public Fx.Choke choke;
        }
        static readonly Dictionary<NihilScript.HandState, Pull> pulls = new Dictionary<NihilScript.HandState, Pull>();
        internal static float PullStrength(NihilScript.HandState hs) => pulls.TryGetValue(hs, out var p) && (p.victim != null || p.item != null) ? p.k : 0f;
        static readonly Dictionary<NihilScript.HandState, float> emptyHold = new Dictionary<NihilScript.HandState, float>();

        internal static void DrainOnTouch(Creature c) { if (c != null && !c.isKilled && Casting(c)) Drain(c); }

        /// Is this creature charging a spell right now?
        static bool Casting(Creature c)
        {
            if (c == null || c.mana == null) return false;
            foreach (var side in new[] { "casterLeft", "casterRight" })
            {
                var caster = NihilScript.Get(c.mana, side);
                if (NihilScript.Get(caster, "isFiring") is bool f && f) return true;
                if (NihilScript.Get(NihilScript.Get(caster, "spellInstance"), "currentCharge") is float ch && ch > 0.05f) return true;
            }
            return false;
        }
        static Vector3 CastingHand(Creature c)
        {
            foreach (var side in new[] { "casterLeft", "casterRight" })
            {
                var caster = NihilScript.Get(c.mana, side);
                if (NihilScript.Get(caster, "isFiring") is bool f && f && NihilScript.Get(caster, "magicSource") is Transform t && t != null) return t.position;
            }
            return Center(c);
        }

        /// Their spell is torn out of their hands and their focus flows into yours.
        static void Drain(Creature c)
        {
            if (c == null || c.mana == null) return;
            foreach (var side in new[] { "casterLeft", "casterRight" })
            {
                var caster = NihilScript.Get(c.mana, side); if (caster == null) continue;
                var spell = NihilScript.Get(caster, "spellInstance");
                NihilScript.Set(spell, "currentCharge", 0f);
                NihilScript.Guard("drain.fire", () => { var m = caster.GetType().GetMethod("Fire", new[] { typeof(bool) }); if (m != null && NihilScript.Get(caster, "isFiring") is bool f && f) m.Invoke(caster, new object[] { false }); });
            }
            float took = 0f;
            NihilScript.Guard("drain.focus", () =>
            {
                if (NihilScript.Get(c.mana, "currentFocus") is float f) { took = f; NihilScript.Set(c.mana, "currentFocus", 0f); }
                var me = Me; if (me?.mana == null) return;
                if (NihilScript.Get(me.mana, "currentFocus") is float mine)
                {
                    float max = NihilScript.Get(me.mana, "MaxFocus") is float mx && mx > 0f ? mx : 100f;
                    NihilScript.Set(me.mana, "currentFocus", Mathf.Min(max, mine + Mathf.Max(took, max * 0.15f)));
                }
            });
            NihilScript.Log($"drained {c.name}'s spell and focus ({took:0})");
        }

        /// The Darkness hand held out still: whoever (or whatever) you point at is dragged to your hand by the limb nearest
        /// you, with black fire where the darkness has hold of them. At your hand they're absorbed: people become souls for
        /// your army, objects are stored for the Army hand to launch. A caster's spell is torn out of their hands first.
        static void TickPull(NihilScript.HandState hs, float dt, Transform head)
        {
            pulls.TryGetValue(hs, out var p);
            bool holding = hs.casting && !NihilScript.Merged && hs.charge >= 0.5f && (hs.still > 0.3f || (p != null && p.atHand > 0.05f)) && !Darkness.OnFloor(hs);
            bool lost = p != null && (p.victim != null ? !Valid(p.victim) || Vector3.Distance(p.part != null ? p.part.transform.position : Center(p.victim), hs.orbPos) > 14f
                                                       : p.item == null || !p.item.gameObject.activeInHierarchy || p.item.IsHanded());
            if (p != null && (!holding || lost)) { EndPull(p); p = null; pulls.Remove(hs); }
            if (!holding) { emptyHold[hs] = 0f; return; }
            if (p == null)
            {
                p = PickPull(hs);
                if (p == null) return;
                pulls[hs] = p;
                Sfx.PlayAt("NF_Pull", hs.orbPos, 0.8f);
            }
            // a caster: their spell comes out of their hand first (a pale stream), then they come
            if (p.victim != null && !p.drained)
            {
                p.drain += dt;
                p.tether.from = CastingHand(p.victim); p.tether.to = hs.orbPos; p.tether.strength = Mathf.Clamp01(p.drain * 2f);
                NihilScript.Haptic(hs, 0.15f + 0.3f * p.drain);
                if (p.drain < 0.7f) return;
                Drain(p.victim); p.drained = true; p.tether.pale = false;
                Sfx.PlayAt("NF_SightOff", hs.orbPos, 0.9f); NihilScript.Haptic(hs, 0.8f);
                if (!Valid(p.victim)) return;
            }
            p.k = Mathf.Min(1f, p.k + dt * 1.6f);
            Vector3 grip = p.victim != null ? (p.part != null ? p.part.transform.position : Center(p.victim)) : p.item.transform.position;
            p.tether.from = grip; p.tether.to = hs.orbPos; p.tether.strength = p.k * 0.8f;
            if (p.victim != null && !p.ragdolled)
            {
                p.ragdolled = true;
                NihilScript.Guard("pull.ragdoll", () => p.victim.ragdoll.SetState(Ragdoll.State.Destabilized));
                if (!IsRisen(p.victim)) NihilScript.Guard("pull.fear", () => { if (!p.victim.isKilled) p.victim.brain?.instance?.GetModule<BrainModuleFear>(false)?.Panic(3f); });
            }
            NihilScript.Haptic(hs, 0.08f + 0.15f * p.k);
            // at your hand: objects are swallowed; a person is held by the throat in the darkness (squeeze grip to swallow them,
            // or throw / slam them with a swipe). Their magic dies the moment the darkness touches them.
            bool atHand = Vector3.Distance(grip, hs.orbPos) < (p.item != null ? 0.4f : 0.55f);
            if (atHand) p.atHand += dt; else if (p.atHand < 0.05f) p.atHand = 0f;
            if (p.item != null) { if (p.atHand > 0.15f) { var it = p.item; EndPull(p); pulls.Remove(hs); Abilities.AbsorbItem(it, hs.orbPos); NihilScript.Haptic(hs, 0.7f); } }
            else if (p.atHand > 0.05f)
            {
                if (p.choke == null && p.part != null) { p.choke = Fx.Add(new Fx.Choke(p.part.transform)); if (!IsRisen(p.victim) && !p.victim.isKilled) Drain(p.victim); Sfx.PlayAt("NF_Pull", hs.orbPos, 0.9f); NihilScript.Haptic(hs, 0.9f); }
                p.burn += dt * 3f;
                if (p.burn >= 1f && !p.victim.isKilled && !IsRisen(p.victim)) { float d = Mathf.Floor(p.burn); p.burn -= d; var v0 = p.victim; NihilScript.Guard("choke.burn", () => v0.Damage(d)); }
                bool gripNow = false;
                NihilScript.Guard("pull.grip", () => { var ch = hs.hand?.playerHand?.controlHand; gripNow = ch != null && ch.gripPressed; });
                if (gripNow)
                {
                    var v = p.victim; EndPull(p); pulls.Remove(hs);
                    if (IsRisen(v)) Store(v, hs.orbPos); else AbsorbSoul(v, hs.orbPos);
                    NihilScript.Haptic(hs, 1f);
                }
            }
        }

        static Pull PickPull(NihilScript.HandState hs)
        {
            var me = Me;
            Creature best = null; float bestS = float.MaxValue;
            if (Creature.allActive != null)
                foreach (var c in Creature.allActive)
                {
                    if (!Valid(c)) continue;
                    var to = Center(c) - hs.orbPos; float d = to.magnitude; float ang = Vector3.Angle(hs.aim, to);
                    bool caster = !c.isKilled && !IsRisen(c) && Casting(c);
                    bool inReach = IsRisen(c) ? d < 10f && ang < 18f : d < 3f || (d < 14f && ang < 25f) || (caster && d < 20f && ang < 30f);
                    float score = d + ang * 0.1f - (caster ? 10f : 0f);
                    if (inReach && score < bestS) { bestS = score; best = c; }
                }
            Item bestItem = null;
            if (Item.allActive != null)
                foreach (var it in Item.allActive)
                {
                    if (it == null || it.physicBody == null || !it.gameObject.activeInHierarchy) continue;
                    if (it.lastHandler != null && it.lastHandler.creature == me && it.IsHanded()) continue;   // never your own held weapon
                    if (it.GetComponentInParent<Creature>() != null) continue;                               // worn / holstered
                    if (Abilities.IsDarkWeapon(it)) continue;
                    var to = it.transform.position - hs.orbPos; float d = to.magnitude; float ang = Vector3.Angle(hs.aim, to);
                    if (!(d < 2.5f || (d < 12f && ang < 15f))) continue;
                    float score = d + ang * 0.1f + 1.5f;
                    if (score < bestS) { bestS = score; bestItem = it; best = null; }
                }
            if (best == null && bestItem == null)
            {
                emptyHold.TryGetValue(hs, out var e); e += Time.unscaledDeltaTime; emptyHold[hs] = e;
                return null;
            }
            emptyHold[hs] = 0f;
            var p = new Pull { victim = best, item = bestItem, tether = Fx.Add(new Fx.Tether()) };
            if (best != null)
            {
                bool drainFirst = !best.isKilled && !IsRisen(best) && Casting(best);
                p.drained = !drainFirst; p.tether.pale = drainFirst;
                // the darkness takes hold of the limb nearest your hand, and burns there
                float bd = float.MaxValue;
                if (best.ragdoll?.parts != null) foreach (var part in best.ragdoll.parts) { if (part == null || part.physicBody == null) continue; float d = Vector3.Distance(part.transform.position, hs.orbPos); if (d < bd) { bd = d; p.part = part; } }
                if (p.part != null) p.mark = Fx.Add(new Fx.Flame(p.part.transform, Vector3.zero, 0.07f, -1f));
            }
            else NihilScript.Guard("pull.disarm", () => { var m = bestItem.GetType().GetMethod("ForceUngrabAll"); if (m != null && m.GetParameters().Length == 0) m.Invoke(bestItem, null); });
            return p;
        }

        static void EndPull(Pull p) { if (p.tether != null) p.tether.on = false; p.mark?.Stop(); p.choke?.Stop(); p.victim = null; p.item = null; }

        /// A person taken into your hand: their soul joins your army (shown on your Army wrist), their body comes apart into the dark.
        internal static void AbsorbSoul(Creature c, Vector3 into, bool quiet = false)
        {
            if (c == null || c.data == null) return;
            var s = new Stored { data = c.data, colors = Colors(c), wounds = wounds.TryGetValue(c, out var wl) ? new List<Wound>(wl) : null, soul = SoulColor(c) };
            pool.Add(s);
            Dissolve(c, into, true, quiet);
            if (!quiet) { Sfx.PlayAt("NF_Pull", into, 1f); NihilScript.Log($"absorbed a soul ({pool.Count})"); }
        }
        /// Every soul has its own pale tint.
        static Color SoulColor(Creature c)
        {
            float h = Mathf.Abs((c.name ?? "x").GetHashCode() % 1000) / 1000f;
            return Color.HSVToRGB(h, 0.35f, 1f);
        }

        // ------------------------------------------------------------------ eating spells: incoming spells die in your open hand
        static void Absorb(NihilScript.HandState hs)
        {
            if (!hs.casting || hs.charge < 0.3f || Item.allActive == null) return;
            var me = Me;
            foreach (var it in new List<Item>(Item.allActive))
            {
                if (it == null || it.physicBody == null || it.IsHanded()) continue;
                if (it.lastHandler != null && it.lastHandler.creature == me) continue;
                var v = it.physicBody.velocity; if (v.sqrMagnitude < 36f) continue;
                var d = it.transform.position - hs.orbPos; float dist = d.magnitude;
                if (dist > 4.5f || Vector3.Angle(hs.aim, d) > 55f || Vector3.Dot(v, -d) <= 0f) continue;
                Abilities.AbsorbItem(it, hs.orbPos);                         // kept in the darkness: Liberation sends it back
                NihilScript.Guard("absorb.focus", () =>
                {
                    if (me?.mana != null && NihilScript.Get(me.mana, "currentFocus") is float f)
                    { float max = NihilScript.Get(me.mana, "MaxFocus") is float mx && mx > 0f ? mx : 100f; NihilScript.Set(me.mana, "currentFocus", Mathf.Min(max, f + max * 0.1f)); }
                });
                Sfx.PlayAt("NF_SightOff", hs.orbPos, 0.8f); NihilScript.Haptic(hs, 0.7f);
                NihilScript.Log("ate a spell/projectile: " + it.name);
            }
        }

        // ------------------------------------------------------------------ Yank: both hands charged, pull them back hard toward you
        internal static void Yank(Transform head)
        {
            var me = Me; if (me == null || Creature.allActive == null) return;
            var mid = (NihilScript.left.orbPos + NihilScript.right.orbPos) * 0.5f;
            var targets = new List<Creature>();
            foreach (var c in Creature.allActive)
            {
                if (!Valid(c) || IsRisen(c)) continue;
                var to = Center(c) - head.position; if (to.magnitude > 30f || Vector3.Angle(head.forward, to) > 35f) continue;
                targets.Add(c);
            }
            targets.Sort((a, b) => Vector3.Distance(Center(a), head.position).CompareTo(Vector3.Distance(Center(b), head.position)));
            if (targets.Count > 6) targets.RemoveRange(6, targets.Count - 6);
            if (targets.Count == 0) return;
            int i = 0;
            foreach (var target in targets)
            {
                var tt = target;
                if (!tt.isKilled && Casting(tt)) Drain(tt);
                NihilScript.Guard("yank.ragdoll", () => tt.ragdoll.SetState(Ragdoll.State.Destabilized));
                var side = Vector3.Cross(Vector3.up, head.forward).normalized * ((i++ % 3) - 1) * 0.7f;
                var to = (me.transform.position + Vector3.up * 1.1f + Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized * 1.2f + side) - Center(tt);
                var vel = to.normalized * Mathf.Clamp(to.magnitude * 2.4f, 11f, 24f) + Vector3.up * 2.5f;
                if (tt.ragdoll?.parts != null) foreach (var part in tt.ragdoll.parts) if (part != null && part.physicBody != null) part.physicBody.AddForce(vel - part.physicBody.velocity, ForceMode.VelocityChange);
                if (!tt.isKilled) NihilScript.Guard("yank.hurt", () => tt.Damage(8f));
                var t = Fx.Add(new Fx.Tether { from = Center(tt), to = mid, strength = 1f });
                fadeTethers.Add(new KeyValuePair<Fx.Tether, float>(t, Time.unscaledTime + 0.45f));
            }
            Sfx.PlayAt("NF_Pull", mid, 1f); Sfx.PlayAt("NF_Ignite", head.position, 0.7f);
            NihilScript.Haptic(NihilScript.left, 1f); NihilScript.Haptic(NihilScript.right, 1f);
            NihilScript.Log($"black vortex: {targets.Count} pulled in");
        }

        /// A body taken by the Black Hole: its soul goes into the darkness (no dissolve - the caller removes the body).
        internal static void AddSoul(Creature c)
        {
            if (c == null || c.data == null) return;
            if (risen.TryGetValue(c, out var r)) { pool.Add(new Stored { data = c.data, colors = r.look ?? new Dictionary<Creature.ColorModifier, Color>(), wounds = r.woundList, soul = SoulColor(c) }); r.StopFx(); risen.Remove(c); Restore(c, r); return; }
            pool.Add(new Stored { data = c.data, colors = Colors(c), wounds = wounds.TryGetValue(c, out var wl) ? new List<Wound>(wl) : null, soul = SoulColor(c) });
        }

        static Vector3 Toward(Vector3 from, Vector3 to, Vector3 vel, float k, float dt)
        {
            var delta = to - from; float d = delta.magnitude;
            var want = d > 0.05f ? delta / d * Mathf.Min(16f, d * 6f) : Vector3.zero;
            return (want - vel) * Mathf.Clamp01(Mathf.Lerp(6f, 22f, k) * dt) + Vector3.up * 9.81f * dt;
        }

        internal static void Fixed()
        {
            float dt = Time.fixedDeltaTime;
            foreach (var kv in pulls)
            {
                var p = kv.Value; var hs = kv.Key;
                Rigidbody body = null; Vector3 at;
                if (p.item != null && p.item.physicBody != null) { at = p.item.transform.position; var dv0 = Toward(at, hs.orbPos, p.item.physicBody.velocity, p.k, dt); p.item.physicBody.AddForce(dv0, ForceMode.VelocityChange); continue; }
                if (p.victim == null || !p.ragdolled || p.part == null || p.part.physicBody == null) continue;
                // the limb the darkness holds is dragged straight to your hand; the rest of the body hangs off it
                var dv = Toward(p.part.transform.position, hs.orbPos, p.part.physicBody.velocity, p.k, dt);
                p.part.physicBody.AddForce(dv, ForceMode.VelocityChange);
                if (p.victim.ragdoll?.parts != null)
                    foreach (var part in p.victim.ragdoll.parts)
                        if (part != null && part != p.part && part.physicBody != null) part.physicBody.AddForce(dv * 0.25f, ForceMode.VelocityChange);
                _ = body;
            }
            Moves.Fixed();
            Darkness.Fixed();
        }

        // ------------------------------------------------------------------ the risen
        internal sealed class Risen
        {
            public float since, nextThink; public List<Fx.Flame> flames = new List<Fx.Flame>(); public Darkness.Strings strings;
            public void StopFx() { foreach (var f in flames) f.Stop(); strings?.Stop(); }
            public Dictionary<Creature.ColorModifier, Color> original, look; public List<Wound> woundList;
        }
        internal static readonly Dictionary<Creature, Risen> risen = new Dictionary<Creature, Risen>();
        internal static int RisenCount => risen.Count;

        /// A risen in storage: enough to rebuild them exactly.
        internal sealed class Stored { public CreatureData data; public Dictionary<Creature.ColorModifier, Color> colors; public List<Wound> wounds; public Color soul = Color.white; }
        internal static readonly List<Stored> pool = new List<Stored>();

        static Dictionary<Creature.ColorModifier, Color> Colors(Creature c)
        {
            var d = new Dictionary<Creature.ColorModifier, Color>();
            foreach (Creature.ColorModifier m in System.Enum.GetValues(typeof(Creature.ColorModifier))) NihilScript.Guard("colors", () => d[m] = c.GetColor(m));
            return d;
        }

        static void RiseOrSummon(NihilScript.HandState hs, Transform head)
        {
            if (Moves.RiseReaped(head)) { NihilScript.Haptic(hs, 0.9f); return; }       // right after Reap: everyone rises at once
            var corpse = Pick(head, 50f, 10f, c => Valid(c) && c.isKilled && !IsRisen(c));
            if (corpse != null) { Rise(corpse); NihilScript.Haptic(hs, 0.8f); return; }
            var mine = Pick(head, 25f, 40f, c => IsRisen(c) && !c.isKilled);
            if (mine != null) { Risen2.Swap(mine); NihilScript.Haptic(hs, 0.8f); return; }
            if (pool.Count > 0) { Summon(head); NihilScript.Haptic(hs, 0.8f); return; }
            NihilScript.Haptic(hs, 0.15f);
        }

        /// The body is rebuilt fresh where it lies (full health, clean brain, your side); the old body goes up in black smoke.
        internal static void Rise(Creature corpse, bool army = false)
        {
            var data = corpse.data; if (data == null) return;
            var w = wounds.TryGetValue(corpse, out var wl) ? new List<Wound>(wl) : new List<Wound>();
            var colors = Colors(corpse);
            var pos = corpse.ragdoll.rootPart != null ? corpse.ragdoll.rootPart.transform.position : corpse.transform.position;
            pos.y = corpse.transform.position.y;
            float yaw = Me != null ? Quaternion.LookRotation(Vector3.ProjectOnPlane(Me.transform.position - pos, Vector3.up).normalized + Vector3.forward * 1e-4f).eulerAngles.y : corpse.transform.eulerAngles.y;
            Sfx.PlayAt("NF_Rise", Center(corpse), 1f);
            Fx.Add(new Fx.AshBurst(Points(corpse), 0.35f));
            Dissolve(corpse, Vector3.zero, false, quiet: true);
            SpawnRisen(new Stored { data = data, colors = colors, wounds = w }, pos, yaw, army);
        }

        internal static void Summon(Transform head)
        {
            var s = pool[pool.Count - 1]; pool.RemoveAt(pool.Count - 1);
            var fwd = Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized; if (fwd.sqrMagnitude < 0.1f) fwd = Vector3.forward;
            var pos = head.position + fwd * 2.2f; pos.y = Me != null ? Me.transform.position.y : head.position.y - 1.6f;
            Sfx.PlayAt("NF_Rise", pos + Vector3.up, 1f);
            var pts = new List<Vector3>(); for (int i = 0; i < 6; i++) pts.Add(pos + Vector3.up * (0.2f + i * 0.3f));
            Fx.Add(new Fx.AshBurst(pts, 0.3f));
            SpawnRisen(s, pos, Quaternion.LookRotation(-fwd).eulerAngles.y);
            NihilScript.Log($"summoned a risen from the pool ({pool.Count} left)");
        }

        internal static void SpawnRisen(Stored s, Vector3 pos, float yaw, bool army = false)
        {
            if (!army) MakeRoom();
            NihilScript.Guard("rise.spawn", () => s.data.SpawnAsync(pos, yaw, null, true, null, nc =>
            {
                if (nc == null) return;
                nc.SetFaction(PlayerFaction);
                var original = Colors(nc);
                NihilScript.Guard("rise.colors", () => { foreach (var kv in s.colors) nc.SetColor(kv.Value, kv.Key, false); });
                MakeRisen(nc, s.wounds, original, s.colors);
                NihilScript.Log($"risen: {nc.name}");
            }));
        }

        /// At the max, the oldest risen goes into the pool (not lost) to make room.
        static void MakeRoom()
        {
            while (risen.Count >= NihilScript.MaxRisen)
            {
                Creature oldest = null; float t = float.MaxValue;
                foreach (var kv in risen) if (kv.Value.since < t) { t = kv.Value.since; oldest = kv.Key; }
                if (oldest == null) break;
                Store(oldest, Center(oldest) + Vector3.up);
            }
        }

        static void MakeRisen(Creature c, List<Wound> w, Dictionary<Creature.ColorModifier, Color> original, Dictionary<Creature.ColorModifier, Color> look)
        {
            var r = new Risen { since = Time.unscaledTime, original = original, look = look, woundList = w };
            risen[c] = r;
            wounds.Remove(c);
            NihilScript.Guard("risen.look", () =>
            {
                var skin = c.GetColor(Creature.ColorModifier.Skin);
                c.SetColor(Color.Lerp(skin, new Color(0.15f, 0.15f, 0.16f), 0.55f), Creature.ColorModifier.Skin, false);
                c.SetColor(new Color(0.8f, 0.8f, 0.82f), Creature.ColorModifier.EyesIris, false);
                c.SetColor(new Color(0.01f, 0.01f, 0.01f), Creature.ColorModifier.EyesSclera, true);
            });
            int n = 0;
            if (w != null) foreach (var wd in w)
            {
                var part = Part(c, wd.part); if (part == null) continue;
                r.flames.Add(Fx.Add(new Fx.Flame(part.transform, wd.local, 0.075f, -1f)));
                if (++n >= 6) break;
            }
            if (n == 0) { var t = Part(c, RagdollPart.Type.Torso); if (t != null) r.flames.Add(Fx.Add(new Fx.Flame(t.transform, Vector3.zero, 0.07f, -1f))); }
            // the strings: strands of darkness rising from the head and hands, so you can see what moves them
            var anchors = new List<Transform>();
            foreach (var pt in new[] { RagdollPart.Type.Head, RagdollPart.Type.LeftHand, RagdollPart.Type.RightHand }) { var pp = Part(c, pt); if (pp != null) anchors.Add(pp.transform); }
            if (anchors.Count > 0) r.strings = Fx.Add(new Darkness.Strings(anchors.ToArray()));
            Think(c, r, true);
        }

        /// Risen fight for you on their own: always your side, always hunting the nearest enemy, never you.
        static void Think(Creature c, Risen r, bool force)
        {
            if (!force && Time.unscaledTime < r.nextThink) return;
            r.nextThink = Time.unscaledTime + 0.5f;
            if (c.isKilled) return;
            if (c.factionId != PlayerFaction) c.SetFaction(PlayerFaction);
            NihilScript.Guard("risen.heal", () => { if (c.currentHealth < c.maxHealth) c.Heal(Mathf.Max(2f, c.maxHealth * (Moves.EclipseOn ? 0.1f : 0.04f))); });
            var b = c.brain; if (b == null) return;
            var t = b.currentTarget;
            bool bad = t == null || t.isKilled || t.isPlayer || IsRisen(t) || t.factionId == PlayerFaction || !t.gameObject.activeInHierarchy;
            if (!bad && !force) return;
            var e = NearestEnemy(c.transform.position, 40f);
            NihilScript.Guard("risen.target", () =>
            {
                NihilScript.Set(b, "currentTarget", e);
                if (e != null) b.SetState(Brain.State.Combat);
            });
        }

        /// Into the pool: the risen goes into your hand and can be called back later.
        internal static void Store(Creature c, Vector3 into)
        {
            if (!risen.TryGetValue(c, out var r)) return;
            pool.Add(new Stored { data = c.data, colors = r.look ?? new Dictionary<Creature.ColorModifier, Color>(), wounds = r.woundList, soul = SoulColor(c) });
            r.StopFx();
            risen.Remove(c);
            Restore(c, r);
            Fx.Add(new Fx.AshBurst(Points(c), 0.5f, into, true));
            Sfx.PlayAt("NF_Pull", into, 0.9f);
            NihilScript.Guard("store.despawn", () => c.Despawn(0f));
            NihilScript.Log($"stored a risen ({pool.Count} in the pool)");
        }

        internal static void OnKilled(Creature c)
        {
            if (c == null) return;
            if (risen.TryGetValue(c, out var r)) { r.StopFx(); dustLater[c] = Time.unscaledTime + 1.2f; }   // a risen that falls again crumbles
        }
        static readonly Dictionary<Creature, float> dustLater = new Dictionary<Creature, float>();

        // ------------------------------------------------------------------ Ignite (swipe left)
        sealed class Burn { public float until, dmg; public List<Fx.Flame> flames = new List<Fx.Flame>(); }
        static readonly Dictionary<Creature, Burn> burning = new Dictionary<Creature, Burn>();
        static readonly RagdollPart.Type[] burnParts = { RagdollPart.Type.Head, RagdollPart.Type.Torso, RagdollPart.Type.LeftArm, RagdollPart.Type.RightArm, RagdollPart.Type.LeftLeg, RagdollPart.Type.RightLeg };

        static void Ignite(NihilScript.HandState hs, Transform head)
        {
            var target = Pick(head, 40f, 16f, Enemy);
            if (target == null) { NihilScript.Haptic(hs, 0.15f); return; }
            SetOnFire(target);
            var to = Center(target);
            var tether = Fx.Add(new Fx.Tether { from = hs.orbPos, to = to, strength = 1f });
            fadeTethers.Add(new KeyValuePair<Fx.Tether, float>(tether, Time.unscaledTime + 0.25f));
            Sfx.PlayAt("NF_Ignite", to, 1f);
            NihilScript.Haptic(hs, 0.6f);
        }

        internal static void SetOnFire(Creature target)
        {
            if (!burning.TryGetValue(target, out var b))
            {
                b = new Burn(); burning[target] = b;
                foreach (var t in burnParts)
                {
                    var p = Part(target, t); if (p == null) continue;
                    b.flames.Add(Fx.Add(new Fx.Flame(p.transform, Vector3.zero, t == RagdollPart.Type.Torso ? 0.16f : 0.11f, 8f)));
                }
            }
            b.until = Time.unscaledTime + 8f;
            NihilScript.Guard("ignite.fear", () => target.brain?.instance?.GetModule<BrainModuleFear>(false)?.Panic(5f));
        }
        internal static readonly List<KeyValuePair<Fx.Tether, float>> fadeTethers = new List<KeyValuePair<Fx.Tether, float>>();

        // ------------------------------------------------------------------ Dust (swipe right)
        static void DustGesture(NihilScript.HandState hs, Transform head)
        {
            var target = Pick(head, 30f, 22f, Valid);
            if (target == null) { NihilScript.Haptic(hs, 0.15f); return; }
            Dissolve(target, Vector3.zero, false);
            NihilScript.Haptic(hs, 0.7f);
        }

        sealed class Dis { public float t; public Vector3 suck; public bool toward, quiet; public Dictionary<Creature.ColorModifier, Color> colors; }
        static readonly Dictionary<Creature, Dis> dissolving = new Dictionary<Creature, Dis>();

        internal static void Dissolve(Creature c, Vector3 suck, bool toward, bool quiet = false)
        {
            if (c == null || dissolving.ContainsKey(c)) return;
            foreach (var kv in pulls) if (kv.Value.victim == c) EndPull(kv.Value);
            if (risen.TryGetValue(c, out var r)) { r.StopFx(); risen.Remove(c); Restore(c, r); }
            dustLater.Remove(c);
            NihilScript.Guard("dust.kill", () => { if (!c.isKilled) c.Kill(); });
            var d = new Dis { suck = suck, toward = toward, quiet = quiet };
            // the body goes dark through the game's own color system (skin, hair, eyes), never by touching its materials or
            // renderers, and the original colors are put back before the game reuses the body
            d.colors = Colors(c);
            NihilScript.Guard("dust.dark", () =>
            {
                var dark = new Color(0.02f, 0.02f, 0.022f);
                foreach (var m in new[] { Creature.ColorModifier.Hair, Creature.ColorModifier.HairSecondary, Creature.ColorModifier.EyesIris, Creature.ColorModifier.EyesSclera }) NihilScript.Guard("dust.dark." + m, () => c.SetColor(dark, m, false));
                c.SetColor(dark, Creature.ColorModifier.Skin, true);
            });
            dissolving[c] = d;
            if (burning.TryGetValue(c, out var b)) { foreach (var f in b.flames) f.Stop(); burning.Remove(c); }
            if (!quiet) Sfx.PlayAt("NF_Dust", Center(c), 1f);
        }

        /// Puts back everything Nihil changed on a creature before the game reuses it.
        static void Restore(Creature c, Risen r = null)
        {
            if (c == null) return;
            if (r == null) risen.TryGetValue(c, out r);
            if (r?.original != null) NihilScript.Guard("restore.colors", () => { foreach (var kv in r.original) c.SetColor(kv.Value, kv.Key, false); c.SetColor(r.original.ContainsKey(Creature.ColorModifier.Skin) ? r.original[Creature.ColorModifier.Skin] : Color.white, Creature.ColorModifier.Skin, true); });
            if (dissolving.TryGetValue(c, out var d) && d.colors != null)
                NihilScript.Guard("restore.dust", () => { foreach (var kv in d.colors) c.SetColor(kv.Value, kv.Key, false); c.SetColor(d.colors.ContainsKey(Creature.ColorModifier.Skin) ? d.colors[Creature.ColorModifier.Skin] : Color.white, Creature.ColorModifier.Skin, true); });
            Moves.RestoreBody(c);
        }

        // ------------------------------------------------------------------ per frame
        internal static void Tick()
        {
            float now = Time.unscaledTime, dt = Time.unscaledDeltaTime;
            var head = Fx.Cam != null ? Fx.Cam.transform : null;
            if (head != null) { TickPull(NihilScript.left, dt, head); TickPull(NihilScript.right, dt, head); }
            NihilScript.Guard("absorb.l", () => Absorb(NihilScript.left));
            NihilScript.Guard("absorb.r", () => Absorb(NihilScript.right));

            var done = new List<Creature>();
            foreach (var kv in burning)
            {
                var c = kv.Key; var b = kv.Value;
                if (c == null || now > b.until || IsRisen(c)) { done.Add(c); continue; }
                if (c.isKilled) continue;
                b.dmg += dt * 6f;
                if (b.dmg >= 1f) { float d = Mathf.Floor(b.dmg); b.dmg -= d; NihilScript.Guard("burn.damage", () => c.Damage(d)); }
            }
            foreach (var c in done) { if (c != null && burning.TryGetValue(c, out var b) && IsRisen(c)) foreach (var f in b.flames) f.Stop(); burning.Remove(c); }

            var rl = new List<KeyValuePair<Creature, Risen>>(risen);
            foreach (var kv in rl) if (kv.Key != null && !kv.Key.isKilled) Think(kv.Key, kv.Value, false);

            for (int i = fadeTethers.Count - 1; i >= 0; i--)
            {
                var t = fadeTethers[i].Key; float left = fadeTethers[i].Value - now;
                if (left <= 0f || t.dead) { t.on = false; fadeTethers.RemoveAt(i); } else t.strength = Mathf.Clamp01(left * 4f);
            }

            List<Creature> crumble = null;
            foreach (var kv in dustLater) if (now >= kv.Value) (crumble ??= new List<Creature>()).Add(kv.Key);
            if (crumble != null) foreach (var c in crumble) { dustLater.Remove(c); if (c != null) Dissolve(c, Vector3.zero, false); }

            List<Creature> gone = null;
            foreach (var kv in dissolving)
            {
                var d = kv.Value; d.t += dt;
                if (d.t >= 0.55f) (gone ??= new List<Creature>()).Add(kv.Key);
            }
            if (gone != null) foreach (var c in gone)
            {
                var d = dissolving[c];
                if (c != null)
                {
                    if (!d.quiet) Fx.Add(new Fx.AshBurst(Points(c), 0.6f, d.suck, d.toward));
                    Restore(c);                                            // clean before the game pools it
                    NihilScript.Guard("dust.despawn", () => c.Despawn(0f));
                }
                dissolving.Remove(c);
            }
        }

        internal static void Clear()
        {
            foreach (var p in pulls.Values) EndPull(p);
            foreach (var c in new List<Creature>(dissolving.Keys)) Restore(c);
            foreach (var kv in new List<KeyValuePair<Creature, Risen>>(risen)) Restore(kv.Key, kv.Value);
            pulls.Clear(); risen.Clear(); burning.Clear(); dissolving.Clear(); dustLater.Clear(); fadeTethers.Clear(); wounds.Clear(); handlers.Clear(); emptyHold.Clear();
            Risen2.Clear();
            Darkness.Clear();
            Abilities.Clear();
            Moves.Clear();                                                  // the pool stays: your risen follow you between levels
        }
    }
}
