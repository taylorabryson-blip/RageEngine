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
            if (hs.side == Side.Left)
            {
                // LEFT hand = your risen
                switch (g)
                {
                    case NihilScript.Gesture.Up: RiseOrSummon(hs, head); break;            // body: rise / risen: swap places / nothing: call one from the pool
                    case NihilScript.Gesture.Down: Risen2.Rally(hs); break;               // all risen come to you
                    case NihilScript.Gesture.Left: Risen2.Sacrifice(hs, head); break;     // the risen you look at bursts into black fire
                    case NihilScript.Gesture.Right: Risen2.Frenzy(hs); break;             // all risen go berserk
                }
                return;
            }
            // RIGHT hand = the darkness itself
            switch (g)
            {
                case NihilScript.Gesture.Up:                                              // body: rise / living enemy: swap places with them
                    if (Moves.RiseReaped(head)) { NihilScript.Haptic(hs, 0.9f); break; }
                    { var corpse = Pick(head, 50f, 10f, c => Valid(c) && c.isKilled && !IsRisen(c));
                      if (corpse != null) { Rise(corpse); NihilScript.Haptic(hs, 0.8f); }
                      else if (Darkness.SwapEnemy(head)) NihilScript.Haptic(hs, 0.8f);
                      else NihilScript.Haptic(hs, 0.15f); }
                    break;
                case NihilScript.Gesture.Left: Ignite(hs, head); break;
                case NihilScript.Gesture.Right: DustGesture(hs, head); break;
                case NihilScript.Gesture.Down: Darkness.Hole(hs, head); break;            // a hole of darkness opens where you look
            }
        }

        // ------------------------------------------------------------------ the pull: hold the darkness near someone
        sealed class Pull { public Creature victim; public float k; public Fx.Tether tether; public bool ragdolled; public float drain; public bool drained; public Vector3 hold; }
        static readonly Dictionary<NihilScript.HandState, Pull> pulls = new Dictionary<NihilScript.HandState, Pull>();
        internal static float PullStrength(NihilScript.HandState hs) => pulls.TryGetValue(hs, out var p) && p.victim != null ? p.k : 0f;
        static readonly Dictionary<NihilScript.HandState, float> emptyHold = new Dictionary<NihilScript.HandState, float>();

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

        static void TickPull(NihilScript.HandState hs, float dt, Transform head)
        {
            pulls.TryGetValue(hs, out var p);
            bool holding = hs.casting && !NihilScript.Merged && hs.charge >= 0.5f && hs.still > 0.3f && !Darkness.OnFloor(hs);
            if (p != null && p.victim != null && (!holding || !Valid(p.victim) || Vector3.Distance(Center(p.victim), hs.orbPos) > 12f))
            { EndPull(p); p = null; pulls.Remove(hs); }
            if (!holding) { emptyHold[hs] = 0f; return; }
            if (p == null)
            {
                // casters first (their spell gets eaten), then enemies and bodies; one of your risen only if you point right at it
                Creature best = null, bestRisen = null; float bestS = float.MaxValue, bestRD = float.MaxValue;
                if (Creature.allActive != null)
                    foreach (var c in Creature.allActive)
                    {
                        if (!Valid(c)) continue;
                        var to = Center(c) - hs.orbPos; float d = to.magnitude; float ang = Vector3.Angle(hs.aim, to);
                        if (IsRisen(c)) { if (d < 8f && ang < 20f && d < bestRD) { bestRD = d; bestRisen = c; } continue; }
                        bool caster = !c.isKilled && Casting(c);
                        bool inReach = d < 3f || (d < 10f && ang < 25f) || (caster && d < 20f && ang < 30f);
                        float score = d - (caster ? 10f : 0f);
                        if (inReach && score < bestS) { bestS = score; best = c; }
                    }
                if (best == null) best = bestRisen;
                if (best == null)
                {
                    // nobody around: the darkness waits. If you have risen stored, it tells you they're ready to be called.
                    emptyHold.TryGetValue(hs, out var e); e += dt; emptyHold[hs] = e;
                    if (e > 0.4f && e - dt <= 0.4f && pool.Count > 0) { NihilScript.Haptic(hs, 0.35f); Sfx.PlayAt("NF_SightOff", hs.orbPos, 0.5f); }
                    return;
                }
                emptyHold[hs] = 0f;
                bool drainFirst = !best.isKilled && !IsRisen(best) && Casting(best);
                p = new Pull { victim = best, tether = Fx.Add(new Fx.Tether { pale = drainFirst }), drained = !drainFirst };
                pulls[hs] = p;
                Sfx.PlayAt("NF_Pull", hs.orbPos, 0.8f);
            }
            var center = Center(p.victim);
            // 1. a caster: their spell is pulled out of their hand first (a pale stream), then they come
            if (!p.drained)
            {
                p.drain += dt;
                p.tether.from = CastingHand(p.victim); p.tether.to = hs.orbPos; p.tether.strength = Mathf.Clamp01(p.drain * 2f);
                NihilScript.Haptic(hs, 0.15f + 0.3f * p.drain);
                if (p.drain < 0.7f) return;
                Drain(p.victim); p.drained = true; p.tether.pale = false;
                Sfx.PlayAt("NF_SightOff", hs.orbPos, 0.9f); NihilScript.Haptic(hs, 0.8f);
                if (!Valid(p.victim)) return;
            }
            // 2. pulled in and held floating in front of you (not destroyed: they drop when you let go)
            p.k = Mathf.Min(1f, p.k + dt * 1.3f);
            var flat = Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized;
            p.hold = hs.orbPos + flat * 1.1f + Vector3.down * 0.2f;
            p.tether.from = center; p.tether.to = hs.orbPos; p.tether.strength = p.k * (Vector3.Distance(center, p.hold) > 0.8f ? 1f : 0.35f);
            if (!p.ragdolled && p.k > 0.35f)
            {
                p.ragdolled = true;
                NihilScript.Guard("pull.ragdoll", () => p.victim.ragdoll.SetState(Ragdoll.State.Destabilized));
                if (!IsRisen(p.victim)) NihilScript.Guard("pull.fear", () => { if (!p.victim.isKilled) p.victim.brain?.instance?.GetModule<BrainModuleFear>(false)?.Panic(3f); });
            }
            NihilScript.Haptic(hs, 0.08f + 0.18f * p.k);
            // your own risen goes into the pool when it reaches you
            if (IsRisen(p.victim) && Vector3.Distance(center, hs.orbPos) < 1.3f)
            {
                var v = p.victim; EndPull(p); pulls.Remove(hs);
                Store(v, hs.orbPos); NihilScript.Haptic(hs, 0.9f);
            }
        }
        static void EndPull(Pull p) { if (p.tether != null) p.tether.on = false; p.victim = null; }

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
                var at = it.transform.position;
                NihilScript.Guard("absorb", () => it.Despawn());
                Fx.Add(new Fx.AshBurst(new[] { at }, 0.3f, hs.orbPos, true));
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
            var target = Pick(head, 25f, 30f, c => Valid(c) && !IsRisen(c));
            if (target == null) return;
            var me = Me; if (me == null) return;
            if (!target.isKilled && Casting(target)) Drain(target);
            NihilScript.Guard("yank.ragdoll", () => target.ragdoll.SetState(Ragdoll.State.Destabilized));
            var to = (me.transform.position + Vector3.up * 1.1f + Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized * 0.8f) - Center(target);
            var vel = to.normalized * Mathf.Clamp(to.magnitude * 2.4f, 11f, 24f) + Vector3.up * 2.5f;
            if (target.ragdoll?.parts != null) foreach (var part in target.ragdoll.parts) if (part != null && part.physicBody != null) part.physicBody.AddForce(vel - part.physicBody.velocity, ForceMode.VelocityChange);
            if (!target.isKilled) NihilScript.Guard("yank.hurt", () => target.Damage(8f));
            var t = Fx.Add(new Fx.Tether { from = Center(target), to = (NihilScript.left.orbPos + NihilScript.right.orbPos) * 0.5f, strength = 1f });
            fadeTethers.Add(new KeyValuePair<Fx.Tether, float>(t, Time.unscaledTime + 0.35f));
            Sfx.PlayAt("NF_Pull", Center(target), 1f); Sfx.PlayAt("NF_Ignite", head.position, 0.7f);
            NihilScript.Haptic(NihilScript.left, 1f); NihilScript.Haptic(NihilScript.right, 1f);
            NihilScript.Log("yank: " + target.name);
        }

        internal static void Fixed()
        {
            float dt = Time.fixedDeltaTime;
            foreach (var kv in pulls)
            {
                var p = kv.Value;
                if (p.victim == null || !p.ragdolled || p.victim.ragdoll?.parts == null) continue;
                // the whole body moves as one toward the hold point in front of you, gravity cancelled
                var delta = p.hold - Center(p.victim); float d = delta.magnitude;
                var want = d > 0.05f ? delta / d * Mathf.Min(12f, d * 4f) : Vector3.zero;
                foreach (var part in p.victim.ragdoll.parts)
                {
                    if (part == null || part.physicBody == null) continue;
                    var vel = part.physicBody.velocity;
                    var dv = (want - vel) * Mathf.Clamp01(Mathf.Lerp(4f, 18f, p.k) * dt) + Vector3.up * 9.81f * dt * p.k;
                    part.physicBody.AddForce(dv, ForceMode.VelocityChange);
                }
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
        internal sealed class Stored { public CreatureData data; public Dictionary<Creature.ColorModifier, Color> colors; public List<Wound> wounds; }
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

        static void Summon(Transform head)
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
            pool.Add(new Stored { data = c.data, colors = r.look ?? new Dictionary<Creature.ColorModifier, Color>(), wounds = r.woundList });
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
            Moves.Clear();                                                  // the pool stays: your risen follow you between levels
        }
    }
}
