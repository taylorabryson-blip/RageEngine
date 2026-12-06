// Nihil Force - what the void does: the pull, Rise, Ignite, Dust and Command. Wounds are remembered while NPCs live,
// so the risen burn with black flame exactly where they were hurt.
using System.Collections.Generic;
using ThunderRoad;
using UnityEngine;

namespace Nihil
{
    internal static class Powers
    {
        const int PlayerFaction = 2;

        // ------------------------------------------------------------------ wounds
        struct Wound { public RagdollPart.Type part; public Vector3 local; }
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
            if (handlers.TryGetValue(c, out var h)) { try { c.OnDamageEvent -= h; } catch { } handlers.Remove(c); }
            wounds.Remove(c);
            if (risen.Remove(c)) RemoveFlames(c);
            burning.Remove(c);
        }
        static void OnDamaged(Creature c, CollisionInstance hit, EventTime t)
        {
            if (t != EventTime.OnEnd || hit == null) return;
            var part = hit.damageStruct.hitRagdollPart; if (part == null) return;
            if (!wounds.TryGetValue(c, out var l)) wounds[c] = l = new List<Wound>();
            var local = part.transform.InverseTransformPoint(hit.contactPoint);
            foreach (var w in l) if (w.part == part.type && (w.local - local).sqrMagnitude < 0.01f) return;
            if (l.Count >= 8) l.RemoveAt(0);
            l.Add(new Wound { part = part.type, local = local });
        }

        // ------------------------------------------------------------------ helpers
        static Creature Me => Player.local != null ? Player.local.creature : null;
        internal static bool IsRisen(Creature c) => c != null && risen.ContainsKey(c);
        static bool Valid(Creature c) => c != null && !c.isPlayer && c.ragdoll != null && c.gameObject.activeInHierarchy && !dissolving.ContainsKey(c);
        static bool Enemy(Creature c) => Valid(c) && !c.isKilled && !IsRisen(c) && c.factionId != PlayerFaction;
        internal static Vector3 Center(Creature c)
        {
            var rp = c.ragdoll != null ? c.ragdoll.rootPart : null;
            var hp = c.ragdoll != null ? c.ragdoll.headPart : null;
            if (rp != null && hp != null) return Vector3.Lerp(rp.transform.position, hp.transform.position, 0.45f);
            return c.transform.position + Vector3.up;
        }
        static RagdollPart Part(Creature c, RagdollPart.Type t)
        {
            if (c?.ragdoll?.parts == null) return null;
            foreach (var p in c.ragdoll.parts) if (p != null && p.type == t) return p;
            return null;
        }

        /// The creature that best matches where you're looking: small angle first, then distance.
        static Creature Pick(Transform head, float maxDeg, float maxDist, System.Func<Creature, bool> ok)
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

        // ------------------------------------------------------------------ gestures
        internal static void Do(NihilScript.Gesture g, NihilScript.HandState hs, Transform head)
        {
            switch (g)
            {
                case NihilScript.Gesture.Up: Rise(hs, head); break;
                case NihilScript.Gesture.Left: Ignite(hs, head); break;
                case NihilScript.Gesture.Right: DustGesture(hs, head); break;
                case NihilScript.Gesture.Down: Command(hs, head); break;
                case NihilScript.Gesture.Eyes: Sight.Toggle(hs); break;
            }
        }

        // ------------------------------------------------------------------ the pull: hold the orb near someone
        sealed class Pull { public Creature victim; public float k; public Fx.Tether tether; public bool ragdolled; public float near; }
        static readonly Dictionary<NihilScript.HandState, Pull> pulls = new Dictionary<NihilScript.HandState, Pull>();
        internal static float PullStrength(NihilScript.HandState hs) => pulls.TryGetValue(hs, out var p) && p.victim != null ? p.k : 0f;

        static void TickPull(NihilScript.HandState hs, float dt)
        {
            pulls.TryGetValue(hs, out var p);
            bool holding = hs.casting && hs.charge >= 0.5f && hs.still > 0.3f;
            if (p != null && p.victim != null && (!holding || !Valid(p.victim) || Vector3.Distance(Center(p.victim), hs.orbPos) > 9f))
            { EndPull(p); p = null; pulls.Remove(hs); }
            if (!holding) return;
            if (p == null)
            {
                // near the orb anywhere, or further away in front of your palm
                Creature best = null; float bestD = float.MaxValue;
                if (Creature.allActive != null)
                    foreach (var c in Creature.allActive)
                    {
                        if (!Valid(c) || IsRisen(c)) continue;
                        var to = Center(c) - hs.orbPos; float d = to.magnitude;
                        bool inReach = d < 3f || (d < 8f && Vector3.Angle(hs.aim, to) < 25f);
                        if (inReach && d < bestD) { bestD = d; best = c; }
                    }
                if (best == null) return;
                p = new Pull { victim = best, tether = Fx.Add(new Fx.Tether()) };
                pulls[hs] = p;
                Sfx.PlayAt("NF_Pull", hs.orbPos, 0.8f);
            }
            p.k = Mathf.Min(1f, p.k + dt * 1.3f);
            var center = Center(p.victim);
            p.tether.from = center; p.tether.to = hs.orbPos; p.tether.strength = p.k;
            if (!p.ragdolled && p.k > 0.35f)
            {
                p.ragdolled = true;
                NihilScript.Guard("pull.ragdoll", () => p.victim.ragdoll.SetState(Ragdoll.State.Destabilized));
                NihilScript.Guard("pull.fear", () => { if (!p.victim.isKilled) p.victim.brain?.instance?.GetModule<BrainModuleFear>(false)?.Panic(3f); });
            }
            NihilScript.Haptic(hs, 0.1f + 0.25f * p.k);
            // swallowed: the body reaches the orb
            if (Vector3.Distance(center, hs.orbPos) < 0.65f) p.near += dt; else p.near = 0f;
            if (p.near > 0.15f)
            {
                var v = p.victim; EndPull(p); pulls.Remove(hs);
                Dissolve(v, hs.orbPos, true);
                NihilScript.Haptic(hs, 0.9f);
            }
        }
        static void EndPull(Pull p) { if (p.tether != null) p.tether.on = false; p.victim = null; }

        internal static void Fixed()
        {
            float dt = Time.fixedDeltaTime;
            foreach (var kv in pulls)
            {
                var p = kv.Value; var hs = kv.Key;
                if (p.victim == null || !p.ragdolled || p.victim.ragdoll?.parts == null) continue;
                foreach (var part in p.victim.ragdoll.parts)
                {
                    if (part == null || part.physicBody == null) continue;
                    var to = hs.orbPos - part.transform.position; float d = Mathf.Max(0.3f, to.magnitude);
                    float accel = Mathf.Lerp(4f, 22f, p.k) * Mathf.Clamp(3f / d, 0.6f, 2.2f);
                    var vel = part.physicBody.velocity;
                    var want = to.normalized * Mathf.Min(14f, d * 4f);
                    // steer toward the orb, cancel gravity, damp the swing
                    var dv = (want - vel) * Mathf.Clamp01(accel * dt * 0.6f) + Vector3.up * 9.81f * dt * p.k;
                    part.physicBody.AddForce(dv, ForceMode.VelocityChange);
                }
            }
        }

        // ------------------------------------------------------------------ Rise (swipe up)
        sealed class Risen { public float since; public List<Fx.Flame> flames = new List<Fx.Flame>(); }
        static readonly Dictionary<Creature, Risen> risen = new Dictionary<Creature, Risen>();
        internal static int RisenCount => risen.Count;

        static void Rise(NihilScript.HandState hs, Transform head)
        {
            var corpse = Pick(head, 50f, 10f, c => Valid(c) && c.isKilled);
            if (corpse == null) { NihilScript.Haptic(hs, 0.15f); return; }
            // too many: the oldest risen goes back to the void
            while (risen.Count >= NihilScript.MaxRisen)
            {
                Creature oldest = null; float t = float.MaxValue;
                foreach (var kv in risen) if (kv.Value.since < t) { t = kv.Value.since; oldest = kv.Key; }
                if (oldest == null) break;
                RemoveFlames(oldest); risen.Remove(oldest); Dissolve(oldest, Vector3.zero, false);
            }
            var w = wounds.TryGetValue(corpse, out var wl) ? new List<Wound>(wl) : new List<Wound>();
            bool sliced = corpse.ragdoll.isSliced;
            if (!sliced && corpse.ragdoll.parts != null) foreach (var p in corpse.ragdoll.parts) if (p != null && p.isSliced) { sliced = true; break; }
            Sfx.PlayAt("NF_Rise", Center(corpse), 1f);
            NihilScript.Haptic(hs, 0.8f);
            var pos = corpse.transform.position;
            Burst(corpse, 0.28f, 1.4f);

            if (!sliced)
            {
                // whole body: bring this one back
                NihilScript.Guard("rise.resurrect", () =>
                {
                    float hp = corpse.maxHealth > 1f ? corpse.maxHealth : 50f;
                    corpse.Resurrect(hp, Me);
                    corpse.SetFaction(PlayerFaction);
                    NihilScript.Guard("rise.brain", () => { if (corpse.brain != null && corpse.brain.instance == null && corpse.data != null) corpse.brain.Load(corpse.data.brainId); });
                    NihilScript.Guard("rise.getup", () => corpse.ragdoll.SetState(Ragdoll.State.Destabilized));
                    MakeRisen(corpse, w);
                    NihilScript.Log($"risen: {corpse.name} (resurrected)");
                });
                return;
            }
            // cut apart: a whole copy stands up where the pieces lie, and the pieces go to the void
            var data = corpse.data; float yaw = corpse.transform.eulerAngles.y;
            var colors = new Dictionary<Creature.ColorModifier, Color>();
            foreach (Creature.ColorModifier m in System.Enum.GetValues(typeof(Creature.ColorModifier))) NihilScript.Guard("rise.color", () => colors[m] = corpse.GetColor(m));
            Dissolve(corpse, Vector3.zero, false);
            if (data == null) return;
            NihilScript.Guard("rise.spawn", () => data.SpawnAsync(pos, yaw, null, true, null, nc =>
            {
                if (nc == null) return;
                NihilScript.Guard("rise.newcolor", () => { foreach (var kv in colors) nc.SetColor(kv.Value, kv.Key, false); nc.SetColor(colors.ContainsKey(Creature.ColorModifier.Skin) ? colors[Creature.ColorModifier.Skin] : Color.gray, Creature.ColorModifier.Skin, true); });
                nc.SetFaction(PlayerFaction);
                MakeRisen(nc, w);
                NihilScript.Log($"risen: {nc.name} (rebuilt)");
            }));
        }

        static void MakeRisen(Creature c, List<Wound> w)
        {
            var r = new Risen { since = Time.unscaledTime };
            risen[c] = r;
            wounds.Remove(c);
            NihilScript.Guard("risen.look", () =>
            {
                var skin = c.GetColor(Creature.ColorModifier.Skin);
                c.SetColor(Color.Lerp(skin, new Color(0.16f, 0.13f, 0.18f), 0.55f), Creature.ColorModifier.Skin, false);
                c.SetColor(new Color(0.32f, 0.03f, 0.75f), Creature.ColorModifier.EyesIris, false);
                c.SetColor(new Color(0.02f, 0.0f, 0.04f), Creature.ColorModifier.EyesSclera, true);
            });
            // black flame in every wound they died with
            int n = 0;
            foreach (var wd in w)
            {
                var part = Part(c, wd.part); if (part == null) continue;
                r.flames.Add(Fx.Add(new Fx.Flame(part.transform, wd.local, 0.075f, -1f)));
                if (++n >= 6) break;
            }
            if (n == 0) { var t = Part(c, RagdollPart.Type.Torso); if (t != null) r.flames.Add(Fx.Add(new Fx.Flame(t.transform, Vector3.zero, 0.07f, -1f))); }
        }
        static void RemoveFlames(Creature c) { if (risen.TryGetValue(c, out var r)) foreach (var f in r.flames) f.Stop(); }

        internal static void OnKilled(Creature c)
        {
            if (c == null) return;
            if (risen.ContainsKey(c)) { RemoveFlames(c); risen.Remove(c); dustLater[c] = Time.unscaledTime + 1.2f; }   // a risen that falls again crumbles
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
            var to = Center(target);
            var tether = Fx.Add(new Fx.Tether { from = hs.orbPos, to = to, strength = 1f }); tether.on = true;
            fadeTethers.Add(new KeyValuePair<Fx.Tether, float>(tether, Time.unscaledTime + 0.25f));
            Sfx.PlayAt("NF_Ignite", to, 1f);
            NihilScript.Haptic(hs, 0.6f);
            NihilScript.Guard("ignite.fear", () => target.brain?.instance?.GetModule<BrainModuleFear>(false)?.Panic(5f));
        }
        static readonly List<KeyValuePair<Fx.Tether, float>> fadeTethers = new List<KeyValuePair<Fx.Tether, float>>();

        // ------------------------------------------------------------------ Dust (swipe right)
        static void DustGesture(NihilScript.HandState hs, Transform head)
        {
            var target = Pick(head, 30f, 22f, Valid);
            if (target == null) { NihilScript.Haptic(hs, 0.15f); return; }
            if (risen.ContainsKey(target)) { RemoveFlames(target); risen.Remove(target); }
            Dissolve(target, Vector3.zero, false);
            NihilScript.Haptic(hs, 0.7f);
        }

        sealed class Dis { public float t; public Vector3 suck; public bool toward; public Renderer[] rends; }
        static readonly Dictionary<Creature, Dis> dissolving = new Dictionary<Creature, Dis>();
        static readonly MaterialPropertyBlock mpb = new MaterialPropertyBlock();

        internal static void Dissolve(Creature c, Vector3 suck, bool toward)
        {
            if (c == null || dissolving.ContainsKey(c)) return;
            pullsDrop(c);
            NihilScript.Guard("dust.kill", () => { if (!c.isKilled) c.Kill(); });
            Renderer[] r = null; NihilScript.Guard("dust.rend", () => r = c.GetComponentsInChildren<Renderer>());
            dissolving[c] = new Dis { suck = suck, toward = toward, rends = r };
            if (burning.TryGetValue(c, out var b)) { foreach (var f in b.flames) f.Stop(); burning.Remove(c); }
            Sfx.PlayAt("NF_Dust", Center(c), 1f);
        }
        static void pullsDrop(Creature c) { foreach (var kv in pulls) if (kv.Value.victim == c) EndPull(kv.Value); }

        static void Burst(Creature c, float spread, float scale)
        {
            var pts = new List<Vector3>();
            if (c.ragdoll?.parts != null) foreach (var p in c.ragdoll.parts) if (p != null) pts.Add(p.transform.position);
            if (pts.Count == 0) pts.Add(Center(c));
            Fx.Add(new Fx.AshBurst(pts, spread * scale));
        }

        // ------------------------------------------------------------------ Command (swipe down)
        static void Command(NihilScript.HandState hs, Transform head)
        {
            if (risen.Count == 0) { NihilScript.Haptic(hs, 0.15f); return; }
            var target = Pick(head, 25f, 35f, Enemy);
            if (target == null)
            {
                // nobody in sight: the closest enemy to you
                float best = 25f; var me = Me != null ? Me.transform.position : head.position;
                if (Creature.allActive != null) foreach (var c in Creature.allActive) if (Enemy(c)) { float d = Vector3.Distance(c.transform.position, me); if (d < best) { best = d; target = c; } }
            }
            if (target == null) { NihilScript.Haptic(hs, 0.15f); return; }
            foreach (var kv in risen)
            {
                var r = kv.Key; if (r == null || r.isKilled || r.brain == null) continue;
                NihilScript.Guard("command.target", () => { NihilScript.Set(r.brain, "currentTarget", target); r.brain.SetState(Brain.State.Combat); });
                var t = Fx.Add(new Fx.Tether { from = Center(r), to = Center(target), strength = 0.8f });
                fadeTethers.Add(new KeyValuePair<Fx.Tether, float>(t, Time.unscaledTime + 0.35f));
            }
            Fx.Add(new Fx.Flame(target.ragdoll.headPart != null ? target.ragdoll.headPart.transform : target.transform, Vector3.up * 0.25f, 0.09f, 1.4f));
            Sfx.PlayAt("NF_Command", Center(target), 0.9f);
            NihilScript.Haptic(hs, 0.5f);
        }

        // ------------------------------------------------------------------ per frame
        internal static void Tick()
        {
            float now = Time.unscaledTime, dt = Time.unscaledDeltaTime;
            TickPull(NihilScript.left, dt);
            TickPull(NihilScript.right, dt);

            // burning: damage over time while the flames last
            var done = new List<Creature>();
            foreach (var kv in burning)
            {
                var c = kv.Key; var b = kv.Value;
                if (c == null || now > b.until) { done.Add(c); continue; }
                if (c.isKilled) continue;
                b.dmg += dt * 6f;
                if (b.dmg >= 1f) { float d = Mathf.Floor(b.dmg); b.dmg -= d; NihilScript.Guard("burn.damage", () => c.Damage(d)); }
            }
            foreach (var c in done) burning.Remove(c);

            for (int i = fadeTethers.Count - 1; i >= 0; i--)
            {
                var t = fadeTethers[i].Key; float left = fadeTethers[i].Value - now;
                if (left <= 0f || t.dead) { t.on = false; fadeTethers.RemoveAt(i); } else t.strength = Mathf.Clamp01(left * 4f);
            }

            // crumbling risen
            List<Creature> crumble = null;
            foreach (var kv in dustLater) if (now >= kv.Value) (crumble ??= new List<Creature>()).Add(kv.Key);
            if (crumble != null) foreach (var c in crumble) { dustLater.Remove(c); if (c != null) Dissolve(c, Vector3.zero, false); }

            // dissolving: darken into the void, then burst into ash
            List<Creature> gone = null;
            foreach (var kv in dissolving)
            {
                var c = kv.Key; var d = kv.Value; d.t += dt;
                float k = Mathf.Clamp01(d.t / 0.55f);
                if (d.rends != null) foreach (var r in d.rends)
                {
                    if (r == null) continue;
                    r.GetPropertyBlock(mpb);
                    var col = Color.Lerp(Color.white, Fx.Void, k);
                    mpb.SetColor("_BaseColor", col); mpb.SetColor("_Color", col); r.SetPropertyBlock(mpb);
                }
                if (d.t >= 0.55f) (gone ??= new List<Creature>()).Add(c);
            }
            if (gone != null) foreach (var c in gone)
            {
                var d = dissolving[c]; dissolving.Remove(c);
                if (c == null) continue;
                var pts = new List<Vector3>();
                if (c.ragdoll?.parts != null) foreach (var p in c.ragdoll.parts) if (p != null) pts.Add(p.transform.position);
                if (pts.Count == 0) pts.Add(Center(c));
                Fx.Add(new Fx.AshBurst(pts, 0.6f, d.suck, d.toward));
                NihilScript.Guard("dust.despawn", () => c.Despawn(0f));
            }
        }

        internal static void Clear()
        {
            foreach (var p in pulls.Values) EndPull(p);
            pulls.Clear(); risen.Clear(); burning.Clear(); dissolving.Clear(); dustLater.Clear(); fadeTethers.Clear(); wounds.Clear(); handlers.Clear();
        }
    }
}
