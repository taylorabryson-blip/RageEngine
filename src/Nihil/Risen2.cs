// Nihil Force - more power over your risen (left hand), the Shadow Step (right hand) and the Deity (both hands, keep charging).
//  Left hand:  up at one of your risen = Swap places with it   down = Rally (all risen rise up around you)
//              swipe out (left) = Sacrifice (the risen you look at bursts into black fire)   swipe in (right) = Frenzy
//  Right hand: down = Shadow Step (sink into the floor, come out where you're looking)
//  Both hands merged, held still at full charge for 2.5 s = the Deity rises out of the floor in front of you: every enemy runs.
using System.Collections.Generic;
using ThunderRoad;
using UnityEngine;

namespace Nihil
{
    internal static class Risen2
    {
        static Quaternion Yaw(Vector3 dir) { dir = Vector3.ProjectOnPlane(dir, Vector3.up); return dir.sqrMagnitude < 1e-4f ? Quaternion.identity : Quaternion.LookRotation(dir.normalized); }
        static void Smoke(Vector3 feet)
        {
            var pts = new List<Vector3>(); for (int i = 0; i < 7; i++) pts.Add(feet + Vector3.up * (0.15f + i * 0.28f) + Random.insideUnitSphere * 0.15f);
            Fx.Add(new Fx.AshBurst(pts, 0.35f));
        }
        static Vector3 Floor(Vector3 near)
        {
            if (Physics.Raycast(near + Vector3.up * 1.2f, Vector3.down, out var h, 6f, ~0, QueryTriggerInteraction.Ignore) && h.collider.GetComponentInParent<Creature>() == null) return h.point;
            return near;
        }

        // ------------------------------------------------------------------ Swap: trade places with one of your risen
        internal static void Swap(Creature r)
        {
            var me = Powers.Me; var pl = Player.local; if (me == null || pl == null) return;
            Vector3 myFeet = me.transform.position, itsFeet = r.transform.position;
            var head = Fx.Cam != null ? Fx.Cam.transform : pl.head.transform;
            Smoke(myFeet); Smoke(itsFeet);
            NihilScript.Guard("swap.player", () => pl.Teleport(itsFeet + Vector3.up * 0.05f, Yaw(head.forward), false, false));
            NihilScript.Guard("swap.risen", () => r.Teleport(myFeet + Vector3.up * 0.05f, Yaw(itsFeet - myFeet)));
            Sfx.PlayAt("NF_SightOff", itsFeet + Vector3.up, 1f);
            NihilScript.Log("swap");
        }

        // ------------------------------------------------------------------ Shadow Step: sink into the floor, come out where you look
        internal static void ShadowStep(NihilScript.HandState hs, Transform head)
        {
            var me = Powers.Me; var pl = Player.local; if (me == null || pl == null) return;
            var dir = head.forward; Vector3 to = head.position + dir * 12f;
            foreach (var h in Physics.RaycastAll(head.position, dir, 12f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (h.collider == null || h.collider.GetComponentInParent<Creature>() == me) continue;
                if (h.distance + 0.6f < Vector3.Distance(head.position, to)) to = h.point - dir * 0.6f;
            }
            var feet = Floor(to);
            if (Vector3.Distance(feet, me.transform.position) < 1.2f) { NihilScript.Haptic(hs, 0.15f); return; }
            Smoke(me.transform.position); Smoke(feet);
            NihilScript.Guard("step", () => pl.Teleport(feet + Vector3.up * 0.05f, Yaw(head.forward), false, false));
            Sfx.PlayAt("NF_SightOff", feet + Vector3.up, 1f);
            NihilScript.Haptic(hs, 0.7f);
            NihilScript.Log("shadow step");
        }

        // ------------------------------------------------------------------ Rally: every risen rises up from the floor around you
        internal static void Rally(NihilScript.HandState hs)
        {
            var me = Powers.Me; if (me == null || Powers.risen.Count == 0) { NihilScript.Haptic(hs, 0.15f); return; }
            int i = 0, n = Powers.risen.Count;
            var head = Fx.Cam != null ? Fx.Cam.transform : me.transform;
            foreach (var kv in new List<KeyValuePair<Creature, Powers.Risen>>(Powers.risen))
            {
                var r = kv.Key; if (r == null || r.isKilled) continue;
                float a = (i++ + 0.5f) / n * Mathf.PI * 1.4f - Mathf.PI * 0.7f;           // a half ring in front of you
                var off = Quaternion.Euler(0f, a * Mathf.Rad2Deg, 0f) * Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized * 2f;
                var feet = Floor(me.transform.position + off);
                Smoke(r.transform.position); Smoke(feet);
                NihilScript.Guard("rally", () => r.Teleport(feet + Vector3.up * 0.05f, Yaw(off)));
            }
            Sfx.PlayAt("NF_Rise", me.transform.position + Vector3.up, 0.9f);
            NihilScript.Haptic(hs, 0.7f);
            NihilScript.Log("rally");
        }

        // ------------------------------------------------------------------ Sacrifice: a risen bursts into black fire
        internal static void Sacrifice(NihilScript.HandState hs, Transform head)
        {
            var r = Powers.Pick(head, 30f, 40f, c => Powers.IsRisen(c) && !c.isKilled);
            if (r == null) { NihilScript.Haptic(hs, 0.15f); return; }
            var at = Powers.Center(r); int hit = 0;
            if (Creature.allActive != null)
                foreach (var c in new List<Creature>(Creature.allActive))
                {
                    if (!Powers.Enemy(c) || Vector3.Distance(Powers.Center(c), at) > 5f) continue;
                    var cc = c; hit++;
                    Powers.SetOnFire(cc);
                    NihilScript.Guard("sacrifice.hit", () =>
                    {
                        cc.Damage(30f);
                        cc.ragdoll.SetState(Ragdoll.State.Destabilized);
                        var push = (Powers.Center(cc) - at).normalized * 7f + Vector3.up * 3f;
                        if (cc.ragdoll.parts != null) foreach (var p in cc.ragdoll.parts) if (p != null && p.physicBody != null) p.physicBody.AddForce(push, ForceMode.VelocityChange);
                    });
                }
            var pts = new List<Vector3>(); for (int i = 0; i < 16; i++) pts.Add(at + Random.insideUnitSphere * 1.6f);
            Fx.Add(new Fx.AshBurst(pts, 3f));
            Fx.Add(new GroundFire(at, 5f, 3f));
            Sfx.PlayAt("NF_Ignite", at, 1f); Sfx.PlayAt("NF_Dust", at, 1f);
            Powers.Dissolve(r, Vector3.zero, false, quiet: true);
            NihilScript.Haptic(hs, 1f);
            NihilScript.Log($"sacrifice: {hit} caught");
        }

        // ------------------------------------------------------------------ Frenzy: all risen go berserk for 10 s
        static float frenzyUntil; static readonly object FrenzyKey = new object();
        static readonly Dictionary<Creature, List<Fx.Flame>> frenzied = new Dictionary<Creature, List<Fx.Flame>>();
        internal static bool FrenzyOn => Time.unscaledTime < frenzyUntil;

        internal static void Frenzy(NihilScript.HandState hs)
        {
            if (Powers.risen.Count == 0) { NihilScript.Haptic(hs, 0.15f); return; }
            frenzyUntil = Time.unscaledTime + 10f;
            foreach (var r in Powers.risen.Keys)
            {
                if (r == null || r.isKilled || frenzied.ContainsKey(r)) continue;
                var fl = new List<Fx.Flame>();
                foreach (var t in new[] { RagdollPart.Type.LeftHand, RagdollPart.Type.RightHand, RagdollPart.Type.Head })
                { var p = Powers.Part(r, t); if (p != null) fl.Add(Fx.Add(new Fx.Flame(p.transform, Vector3.zero, t == RagdollPart.Type.Head ? 0.1f : 0.08f, 10f))); }
                frenzied[r] = fl;
                var rr = r;
                NihilScript.Guard("frenzy.move", () => rr.locomotion?.globalMoveSpeedMultiplier?.Add(FrenzyKey, 1.5f));
                NihilScript.Guard("frenzy.anim", () => { if (NihilScript.Get(rr, "animator") is Animator a && a != null) a.speed = 1.35f; });
            }
            Sfx.PlayAt("NF_SightOn", hs.orbPos, 1f);
            NihilScript.Haptic(hs, 0.8f);
            NihilScript.Log("frenzy");
        }
        static void EndFrenzy(Creature r)
        {
            if (r == null) return;
            if (frenzied.TryGetValue(r, out var fl)) foreach (var f in fl) f.Stop();
            frenzied.Remove(r);
            NihilScript.Guard("frenzy.move", () => r.locomotion?.globalMoveSpeedMultiplier?.Remove(FrenzyKey));
            NihilScript.Guard("frenzy.anim", () => { if (NihilScript.Get(r, "animator") is Animator a && a != null) a.speed = 1f; });
        }

        // ------------------------------------------------------------------ the Deity: keep charging with both hands merged
        static DeityFx deity; static float deityCool, chargeHeld, scareNext;
        internal static void TickDeity(float dt)
        {
            var b = NihilScript.both;
            bool building = NihilScript.Merged && b.charge >= 0.9f && b.still > 0.2f && deity == null && Time.unscaledTime > deityCool;
            chargeHeld = building ? chargeHeld + dt : 0f;
            if (building && b.orb != null) b.orb.pull = Mathf.Clamp01(chargeHeld / 2.5f);      // the darkness swells as it builds
            if (building && chargeHeld > 1f && (int)(chargeHeld * 4f) != (int)((chargeHeld - dt) * 4f)) { NihilScript.Haptic(NihilScript.left, chargeHeld / 3f); NihilScript.Haptic(NihilScript.right, chargeHeld / 3f); }
            if (chargeHeld >= 2.5f) Summon();
            if (deity == null) return;
            if (deity.dead) { deity = null; return; }
            if (deity.risen && Time.unscaledTime >= scareNext)
            {
                scareNext = Time.unscaledTime + 1f;
                Scare(deity.feet);
            }
        }

        static void Summon()
        {
            chargeHeld = 0f; deityCool = Time.unscaledTime + 30f;
            var me = Powers.Me; var cam = Fx.Cam; if (me == null || cam == null) return;
            var fwd = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized; if (fwd.sqrMagnitude < 0.1f) fwd = Vector3.forward;
            // it rises out of the floor in front of you, towering, facing you
            var feet = Floor(me.transform.position + fwd * 7f);
            deity = Fx.Add(new DeityFx { feet = feet, facing = -fwd, life = 16f });
            Sfx.Play2D("NF_Rise", 1f); Sfx.Play2D("NF_SightOn", 1f);
            NihilScript.Haptic(NihilScript.left, 1f); NihilScript.Haptic(NihilScript.right, 1f);
            NihilScript.Log("the Deity rises");
        }

        /// Every enemy that can see it breaks and runs.
        static void Scare(Vector3 from)
        {
            if (Creature.allActive == null) return;
            foreach (var c in Creature.allActive)
            {
                if (!Powers.Enemy(c) || Vector3.Distance(c.transform.position, from) > 80f) continue;
                var cc = c;
                NihilScript.Guard("deity.fear", () => cc.brain?.instance?.GetModule<BrainModuleFear>(false)?.Panic(6f));
            }
        }

        internal static void Tick()
        {
            float dt = Time.unscaledDeltaTime;
            TickDeity(dt);
            if (frenzied.Count > 0)
            {
                List<Creature> end = null;
                foreach (var r in frenzied.Keys) if (!FrenzyOn || r == null || r.isKilled || !Powers.IsRisen(r)) (end ??= new List<Creature>()).Add(r);
                if (end != null) foreach (var r in end) EndFrenzy(r);
            }
        }
        internal static void Forget(Creature c) { if (c != null && frenzied.ContainsKey(c)) EndFrenzy(c); }
        internal static void Clear()
        {
            foreach (var r in new List<Creature>(frenzied.Keys)) EndFrenzy(r);
            frenzied.Clear(); frenzyUntil = 0f;
            if (deity != null) deity.dead = true; deity = null; chargeHeld = 0f;
        }

        // ================================================================== looks
        /// Black fire spreading over the ground for a moment (Sacrifice).
        internal sealed class GroundFire : Fx.Effect
        {
            readonly List<Fx.Flame> flames = new List<Fx.Flame>(); readonly List<GameObject> anchors = new List<GameObject>();
            float t; readonly float life;
            internal GroundFire(Vector3 at, float radius, float life, float flameScale = 1f)
            {
                this.life = life;
                for (int i = 0; i < 10; i++)
                {
                    var p = Floor(at + Quaternion.Euler(0, i * 36f + Random.Range(-12f, 12f), 0) * Vector3.forward * Random.Range(0.5f, radius));
                    var go = new GameObject("Nihil_GroundFire"); go.transform.SetParent(Fx.Root, false); go.transform.position = p; anchors.Add(go);
                    flames.Add(Fx.Add(new Fx.Flame(go.transform, Vector3.zero, Random.Range(0.18f, 0.3f) * flameScale, life)));
                }
            }
            internal override void Late(float dt, Camera cam) { t += dt; if (t > life + 2f) dead = true; }
            internal override void Destroy() { foreach (var f in flames) f.Stop(); foreach (var g in anchors) if (g != null) Object.Destroy(g); }
        }

        /// The Deity: a towering figure of black smoke, 11 m tall, two pale eyes. It rises out of the floor, looms, and sinks away.
        internal sealed class DeityFx : Fx.Effect
        {
            readonly Fx.Layer body = new Fx.Layer("DeityBody", Fx.Blend.Alpha, false, Fx.Void);
            readonly Fx.Layer smoke = new Fx.Layer("DeitySmoke", Fx.Blend.Alpha, false, Fx.Smoke);
            readonly Fx.Layer eyes = new Fx.Layer("DeityEyes", Fx.Blend.Add, false, new Color(0.75f, 0.75f, 0.78f, 1f));
            internal Vector3 feet, facing = Vector3.forward; internal float life; internal bool risen;
            float t;
            // the shape: (height from the feet, sideways offset, puff size) for one side; mirrored for the other
            static readonly Vector3[] shape = {
                new Vector3(0.3f, 0f, 3.2f), new Vector3(1.4f, 0f, 2.8f), new Vector3(2.6f, 0f, 2.5f), new Vector3(3.8f, 0f, 2.4f),      // the robe of smoke
                new Vector3(5.0f, 0f, 2.4f), new Vector3(6.2f, 0f, 2.5f), new Vector3(7.2f, 0f, 2.6f),                                    // the chest
                new Vector3(7.8f, 1.5f, 1.9f), new Vector3(7.0f, 2.3f, 1.4f), new Vector3(5.8f, 2.7f, 1.2f), new Vector3(4.6f, 2.8f, 1.1f), new Vector3(3.6f, 2.7f, 1.3f), // shoulder, arm, claw
                new Vector3(8.6f, 0f, 1.5f),                                                                                               // the neck
                new Vector3(9.7f, 0f, 2.1f), new Vector3(10.4f, 0.4f, 1.3f),                                                              // the head and its hood
            };
            internal override void Late(float dt, Camera cam)
            {
                t += dt;
                body.Clear(); smoke.Clear(); eyes.Clear();
                if (cam == null) return;
                float rise = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 2.5f));
                float sink = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - (life - 2f)) / 2f));
                risen = rise >= 1f && sink <= 0f;
                if (t > life) { body.Build(cam, 0); smoke.Build(cam, 0); eyes.Build(cam, 0); dead = true; return; }
                float lift = (rise - 1f - sink) * 11f;                               // rises out of the floor, sinks back into it
                var right = Vector3.Cross(Vector3.up, facing).normalized;
                var basePos = feet + Vector3.up * lift;
                for (int i = 0; i < shape.Length; i++)
                    for (int side = -1; side <= 1; side += 2)
                    {
                        var s = shape[i]; if (s.y == 0f && side > 0) continue;
                        float breathe = Mathf.Sin(t * 1.3f + i) * 0.15f;
                        var p = basePos + Vector3.up * (s.x + breathe) + right * (s.y * side) + facing * Mathf.Sin(t * 0.7f + i * 0.5f) * 0.25f;
                        if (p.y < feet.y - 0.2f) continue;                           // still under the floor
                        for (int k = 0; k < 3; k++)
                        {
                            var j = new Vector3(Mathf.Sin(t * 2.1f + i * 3 + k), Mathf.Cos(t * 1.7f + i + k * 2), Mathf.Sin(t * 1.3f + k)) * s.z * 0.2f;
                            body.Add(new Fx.Q { p = p + j, w = s.z * 1.5f, h = s.z * 1.6f, uv = Fx.Cell(Fx.PuffA + k % 2), rot = t * 0.3f + i + k });
                        }
                        smoke.Add(new Fx.Q { p = p + Vector3.up * s.z * 0.6f, w = s.z * 1.9f, h = s.z * 2.2f, uv = Fx.Cell(Fx.PuffA + 2 + i % 3), rot = -t * 0.2f + i });
                    }
                // smoke boiling off it, drifting up
                for (int i = 0; i < 14; i++)
                {
                    float k = Mathf.Repeat(t * 0.25f + i / 14f, 1f);
                    var p = basePos + Vector3.up * (2f + k * 10f) + right * Mathf.Sin(i * 2.3f) * 2.5f * (1f + k);
                    if (p.y < feet.y) continue;
                    smoke.Add(new Fx.Q { p = p, w = 2.5f + k * 3f, h = 2.5f + k * 3f, uv = Fx.Cell(Fx.PuffA + Mathf.Min(5, 2 + (int)(k * 4))), rot = t * 0.1f + i });
                }
                // two pale eyes, half-lidded, that blink now and then
                var headAt = basePos + Vector3.up * 9.75f + facing * 0.9f;
                float blink = Mathf.Repeat(t, 5f) < 0.15f ? 0.1f : 1f;
                if (headAt.y > feet.y + 0.5f)
                    for (int side = -1; side <= 1; side += 2)
                        eyes.Add(new Fx.Q { p = headAt + right * 0.45f * side, w = 0.55f, h = 0.16f * blink, uv = Fx.Cell(Fx.Spark), rot = side * 0.15f });
                float a = 1f - sink;
                body.Build(cam, a); smoke.Build(cam, a * 0.9f); eyes.Build(cam, a);
            }
            internal override void Destroy() { body.Destroy(); smoke.Destroy(); eyes.Destroy(); }
        }
    }
}
