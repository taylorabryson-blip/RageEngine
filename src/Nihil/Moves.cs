// Nihil Force - the two-hand moves. Charge Nihil in both hands and bring them together: the darkness merges.
// Then: slam down = Domain (a black sea opens under everyone and they sink), left = Void Ball (a dense ball of darkness
// between your hands; push it away to throw it, everything it hits turns to ash), right = Reap (souls are torn out of
// everyone in front of you; swipe up right after and they all rise for you), up = Eclipse (a black sun: enemies slow,
// your risen speed up and heal).
using System.Collections.Generic;
using ThunderRoad;
using UnityEngine;

namespace Nihil
{
    internal static class Moves
    {
        internal static void Do(NihilScript.Gesture g, NihilScript.HandState both, Transform head)
        {
            switch (g)
            {
                case NihilScript.Gesture.Down: Domain(both); break;
                case NihilScript.Gesture.Left: Ball(both); break;
                case NihilScript.Gesture.Right: Reap(both, head); break;
                case NihilScript.Gesture.Up: if (!RiseReaped(head)) Eclipse(head); break;
                case NihilScript.Gesture.Push: if (ball != null) break; Abilities.Liberation(null, head, people: true, items: true); NihilScript.Haptic(NihilScript.left, 1f); NihilScript.Haptic(NihilScript.right, 1f); break;   // everything comes back out
            }
        }

        // =================================================================== Domain: the black sea
        static DomainFx domain; static float domainUntil, domainNextGrab; static Vector3 domainAt; static float domainRadius;
        const float DomainMax = 16f, DomainTime = 9f;
        sealed class Sinking { public Creature c; public List<Collider> off = new List<Collider>(); public float planeY; public Fx.Flame smoke; }
        static readonly Dictionary<Creature, Sinking> sinking = new Dictionary<Creature, Sinking>();

        static void Domain(NihilScript.HandState both)
        {
            var me = Powers.Me; if (me == null) return;
            domainAt = me.transform.position; domainUntil = Time.unscaledTime + DomainTime; domainRadius = 0f;
            if (domain == null || domain.dead) domain = Fx.Add(new DomainFx());
            domain.center = domainAt; domain.on = true;
            Sfx.PlayAt("NF_Rise", domainAt + Vector3.up, 1f); Sfx.PlayAt("NF_Hum", domainAt, 1f);
            NihilScript.Haptic(NihilScript.left, 1f); NihilScript.Haptic(NihilScript.right, 1f);
            NihilScript.Log("Domain");
        }

        static void TickDomain(float now, float dt)
        {
            bool active = domain != null && now < domainUntil;
            if (domain != null)
            {
                float left = domainUntil - now;
                domainRadius = active ? Mathf.Min(DomainMax, domainRadius + dt * 22f) * Mathf.Clamp01(left / 0.8f + 0.0001f) : 0f;
                domain.radius = domainRadius; domain.on = active;
                if (!active) domain = null;
            }
            if (active) SwallowItems(domainAt, domainRadius);
            if (active && now >= domainNextGrab)
            {
                domainNextGrab = now + 0.2f;
                if (Creature.allActive != null)
                    foreach (var c in Creature.allActive)
                    {
                        if (!Powers.Valid(c) || Powers.IsRisen(c) || sinking.ContainsKey(c)) continue;
                        if (!c.isKilled && c.factionId == Powers.PlayerFaction) continue;
                        var p = c.transform.position; p.y = domainAt.y;
                        if (Vector3.Distance(p, domainAt) > domainRadius || Mathf.Abs(c.transform.position.y - domainAt.y) > 2.5f) continue;
                        Sink(c, domainAt.y);
                    }
            }
            TickHoles(now);
            // the sunk are gone once they're under
            List<Creature> under = null;
            foreach (var kv in sinking)
            {
                var c = kv.Key;
                if (c == null) { (under ??= new List<Creature>()).Add(c); continue; }
                if (Powers.Center(c).y < kv.Value.planeY - 2.2f) (under ??= new List<Creature>()).Add(c);
            }
            if (under != null) foreach (var c in under)
            {
                var s = sinking[c];
                if (c != null)
                {
                    // swallowed: the body is gone, the person is kept in the darkness (bring them back with Liberation)
                    NihilScript.Guard("domain.soul", () => Powers.AddSoul(c));
                    NihilScript.Guard("domain.kill", () => { if (!c.isKilled) c.Kill(); });
                    RestoreBody(c);
                    NihilScript.Guard("domain.despawn", () => c.Despawn(0f));
                }
                s.smoke?.Stop(); sinking.Remove(c);
            }
        }

        static void Sink(Creature c, float planeY)
        {
            var s = new Sinking { c = c, planeY = planeY };
            NihilScript.Guard("domain.ragdoll", () => c.ragdoll.SetState(Ragdoll.State.Destabilized));
            NihilScript.Guard("domain.fear", () => { if (!c.isKilled) c.brain?.instance?.GetModule<BrainModuleFear>(false)?.Panic(8f); });
            if (c.ragdoll?.parts != null)
                foreach (var part in c.ragdoll.parts)
                {
                    if (part == null) continue;
                    foreach (var col in part.GetComponentsInChildren<Collider>()) if (col != null && col.enabled && col.GetComponentInParent<Item>() == null) { col.enabled = false; s.off.Add(col); }
                }
            var torso = Powers.Part(c, RagdollPart.Type.Torso);
            if (torso != null) s.smoke = Fx.Add(new Fx.Flame(torso.transform, Vector3.zero, 0.2f, -1f));
            sinking[c] = s;
        }

        // =================================================================== Holes: a pit of darkness opened in the ground
        internal sealed class Hole { public Vector3 at; public float r, until; public DomainFx fx; }
        static readonly List<Hole> holes = new List<Hole>();
        internal static Hole OpenHole(Vector3 at, float radius, float seconds)
        {
            var fx = Fx.Add(new DomainFx { center = at, radius = 0.1f, on = true });
            var h = new Hole { at = at, r = radius, until = Time.unscaledTime + seconds, fx = fx };
            holes.Add(h);
            Sfx.PlayAt("NF_Pull", at + Vector3.up, 1f);
            NihilScript.Log("hole opened");
            return h;
        }
        /// Loose objects inside a black hole slide to its middle and are swallowed into the darkness.
        internal static void SwallowItems(Vector3 at, float radius)
        {
            if (Item.allActive == null || radius < 0.3f) return;
            var me = Powers.Me;
            foreach (var it in new List<Item>(Item.allActive))
            {
                if (it == null || it.physicBody == null || !it.gameObject.activeInHierarchy || it.IsHanded() || Abilities.IsDarkWeapon(it)) continue;
                if (it.GetComponentInParent<Creature>() != null) continue;
                var p = it.transform.position; var flat = new Vector3(p.x - at.x, 0f, p.z - at.z);
                if (flat.magnitude > radius || Mathf.Abs(p.y - at.y) > 1.5f) continue;
                if (flat.magnitude < 0.8f) { Abilities.AbsorbItem(it, at); continue; }
                var want = -flat.normalized * 3f + Vector3.down * 0.5f;
                it.physicBody.AddForce((want - it.physicBody.velocity) * 0.2f, ForceMode.VelocityChange);
            }
        }

        static void TickHoles(float now)
        {
            for (int i = holes.Count - 1; i >= 0; i--)
            {
                var h = holes[i];
                bool open = now < h.until;
                h.fx.radius = open ? Mathf.MoveTowards(h.fx.radius, h.r, Time.unscaledDeltaTime * 8f) : 0f; h.fx.on = open;
                if (!open) { holes.RemoveAt(i); continue; }
                SwallowItems(h.at, h.fx.radius);
                if (Creature.allActive == null) continue;
                foreach (var c in Creature.allActive)
                {
                    if (!Powers.Valid(c) || Powers.IsRisen(c) || sinking.ContainsKey(c)) continue;
                    if (!c.isKilled && c.factionId == Powers.PlayerFaction) continue;
                    var p = c.transform.position; p.y = h.at.y;
                    if (Vector3.Distance(p, h.at) > h.fx.radius || Mathf.Abs(c.transform.position.y - h.at.y) > 2f) continue;
                    Sink(c, h.at.y);
                }
            }
        }

        /// Puts a body's colliders back before the game reuses it.
        internal static void RestoreBody(Creature c)
        {
            if (c == null || !sinking.TryGetValue(c, out var s)) return;
            foreach (var col in s.off) if (col != null) col.enabled = true;
            s.off.Clear();
        }

        // =================================================================== Void Ball
        sealed class BallState { public Fx.Orb orb; public bool held = true; public Vector3 pos, vel; public float life; }
        static BallState ball;

        static void Ball(NihilScript.HandState both)
        {
            if (ball != null) return;
            ball = new BallState { orb = Fx.Add(new Fx.Orb { scale = 3.6f, on = true, charge = 1f }), pos = both.orbPos };
            Sfx.PlayAt("NF_Pull", both.orbPos, 1f);
            NihilScript.Log("Void Ball");
        }

        static void TickBall(float dt, Transform head)
        {
            if (ball == null) return;
            var b = ball;
            if (b.held)
            {
                var both = NihilScript.both;
                bool stillHeld = NihilScript.left.casting && NihilScript.right.casting;
                b.pos = (NihilScript.left.orbPos + NihilScript.right.orbPos) * 0.5f;
                var v = both.vel; float fwd = Vector3.Dot(v, head.forward);
                if (fwd > 2.2f || !stillHeld)
                {
                    b.held = false;
                    var dir = fwd > 2.2f ? Vector3.Slerp(v.normalized, head.forward, 0.4f) : head.forward;
                    b.vel = dir.normalized * Mathf.Max(16f, v.magnitude * 6f);
                    Sfx.PlayAt("NF_Ignite", b.pos, 1f);
                    NihilScript.Haptic(NihilScript.left, 0.8f); NihilScript.Haptic(NihilScript.right, 0.8f);
                }
                b.orb.pos = b.pos; b.orb.pull = 0.6f;
                return;
            }
            b.life += dt;
            var step = b.vel * dt; float dist = step.magnitude;
            bool boom = b.life > 5f;
            if (!boom && dist > 0f)
            {
                var me = Powers.Me;
                foreach (var h in Physics.SphereCastAll(b.pos, 0.3f, step / dist, dist, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (h.collider == null) continue;
                    var hc = h.collider.GetComponentInParent<Creature>();
                    if (hc != null && (hc == me || Powers.IsRisen(hc))) continue;
                    var hi = h.collider.GetComponentInParent<Item>();
                    if (hi != null && hi.IsHanded() && hi.mainHandler != null && hi.mainHandler.creature == me) continue;
                    b.pos = h.point; boom = true; break;
                }
            }
            if (!boom)
            {
                b.pos += step;
                if (Creature.allActive != null) foreach (var c in Creature.allActive) if (Powers.Enemy(c) && Vector3.Distance(Powers.Center(c), b.pos) < 1.4f) { boom = true; break; }
            }
            b.orb.pos = b.pos;
            if (!boom) return;
            // vaporized: everything near the impact turns to ash
            int n = 0;
            if (Creature.allActive != null)
                foreach (var c in new List<Creature>(Creature.allActive))
                    if (Powers.Valid(c) && !Powers.IsRisen(c) && Vector3.Distance(Powers.Center(c), b.pos) < 4.5f) { Powers.Dissolve(c, Vector3.zero, false); n++; }
            var pts = new List<Vector3>(); for (int i = 0; i < 14; i++) pts.Add(b.pos + Random.insideUnitSphere * 1.5f);
            Fx.Add(new Fx.AshBurst(pts, 2.2f));
            Sfx.PlayAt("NF_Dust", b.pos, 1f);
            b.orb.on = false; b.orb.dead = true; ball = null;
            NihilScript.Log($"Void Ball hit, {n} vaporized");
        }

        // =================================================================== Reap
        sealed class Soul { public Creature c; public Vector3 p; public float t, speed; }
        static readonly List<Soul> souls = new List<Soul>();
        static readonly List<Creature> reaped = new List<Creature>();
        static float reapedUntil;
        static Fx.Sprite soulFx;

        static void Reap(NihilScript.HandState both, Transform head)
        {
            int n = 0;
            if (Creature.allActive != null)
                foreach (var c in Creature.allActive)
                {
                    if (!Powers.Enemy(c)) continue;
                    var to = Powers.Center(c) - head.position;
                    if (to.magnitude > 18f || Vector3.Angle(head.forward, to) > 70f) continue;
                    var cc = c;
                    NihilScript.Guard("reap.freeze", () => cc.ragdoll.SetState(Ragdoll.State.Destabilized));
                    souls.Add(new Soul { c = c, p = Powers.Center(c), speed = Random.Range(0.9f, 1.4f) });
                    if (++n >= 8) break;
                }
            if (n == 0) { NihilScript.Haptic(NihilScript.left, 0.15f); NihilScript.Haptic(NihilScript.right, 0.15f); return; }
            reaped.Clear(); reapedUntil = Time.unscaledTime + 7f;
            Sfx.PlayAt("NF_Pull", both.orbPos, 1f); Sfx.PlayAt("NF_SightOn", both.orbPos, 0.8f);
            NihilScript.Log($"Reap: {n}");
        }

        static void TickReap(float dt, Camera cam)
        {
            if (soulFx == null && souls.Count > 0) soulFx = new Fx.Sprite("Souls", Fx.Blend.Alpha, false, new Color(0.86f, 0.86f, 0.9f, 0.9f));
            if (soulFx == null) return;
            soulFx.Begin();
            var into = (NihilScript.left.orbPos + NihilScript.right.orbPos) * 0.5f;
            if (!NihilScript.left.casting && !NihilScript.right.casting && Powers.Me != null) into = Powers.Center(Powers.Me);
            for (int i = souls.Count - 1; i >= 0; i--)
            {
                var s = souls[i];
                if (s.c == null) { souls.RemoveAt(i); continue; }
                s.t += dt * s.speed;
                var from = Powers.Center(s.c);
                float k = Mathf.Clamp01(s.t);
                // the soul is pulled out first, then flies to your hands
                var p = k < 0.3f ? Vector3.Lerp(from, from + Vector3.up * 0.4f, k / 0.3f) : Vector3.Lerp(from + Vector3.up * 0.4f, into, (k - 0.3f) / 0.7f);
                s.p = p;
                for (int j = 0; j < 4; j++)
                {
                    var tail = Vector3.Lerp(p, from, j * 0.08f);
                    soulFx.Add(new Fx.Q { p = tail + Random.insideUnitSphere * 0.03f, w = 0.22f - j * 0.04f, h = 0.32f - j * 0.05f, uv = Fx.Cell(Fx.PuffA + 1 + j), rot = s.t * 3f + j });
                }
                if (s.t >= 1f)
                {
                    var c = s.c;
                    souls.RemoveAt(i);
                    NihilScript.Guard("reap.soul", () => Powers.AbsorbSoul(c, into, quiet: true));   // their soul joins your army
                    NihilScript.Haptic(NihilScript.left, 0.4f); NihilScript.Haptic(NihilScript.right, 0.4f);
                }
            }
            soulFx.End(cam, 1f);
        }

        /// Right after a Reap, swiping up (one hand or both) raises every reaped body at once.
        internal static bool RiseReaped(Transform head)
        {
            return false;   // 0.7: reaped souls go straight into your army (summon them with the Army hand)
#pragma warning disable CS0162
            if (Time.unscaledTime > reapedUntil || reaped.Count == 0) return false;
            int n = 0;
            foreach (var c in reaped) if (Powers.Valid(c) && c.isKilled && !Powers.IsRisen(c)) { Powers.Rise(c); n++; }
            reaped.Clear();
            if (n > 0) NihilScript.Log($"mass rise: {n}");
            return n > 0;
#pragma warning restore CS0162
        }

        // =================================================================== Eclipse
        static EclipseFx eclipse; static float eclipseUntil, eclipseNext;
        internal static bool EclipseOn => eclipse != null && Time.unscaledTime < eclipseUntil;
        static readonly object EclipseKey = new object();
        static readonly HashSet<Creature> slowed = new HashSet<Creature>(), hasted = new HashSet<Creature>();

        static void Eclipse(Transform head)
        {
            eclipseUntil = Time.unscaledTime + 12f;
            var fwd = Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized; if (fwd.sqrMagnitude < 0.1f) fwd = Vector3.forward;
            if (eclipse == null || eclipse.dead) eclipse = Fx.Add(new EclipseFx());
            eclipse.dir = (fwd + Vector3.up * 0.75f).normalized; eclipse.on = true;
            Sfx.Play2D("NF_SightOn", 1f); Sfx.Play2D("NF_Rise", 0.8f);
            NihilScript.Log("Eclipse");
        }

        static void TickEclipse(float now)
        {
            if (eclipse == null) return;
            if (now >= eclipseUntil) { eclipse.on = false; eclipse = null; EndEclipse(); return; }
            if (now < eclipseNext) return;
            eclipseNext = now + 1f;
            var me = Powers.Me; if (me == null || Creature.allActive == null) return;
            foreach (var c in Creature.allActive)
            {
                if (c == null || c.isPlayer || c.isKilled) continue;
                if (Powers.IsRisen(c)) { if (hasted.Add(c)) Speed(c, 1.35f, 1.25f); }
                else if (Powers.Enemy(c) && Vector3.Distance(c.transform.position, me.transform.position) < 40f) { if (slowed.Add(c)) Speed(c, 0.55f, 0.6f); }
            }
        }
        static void Speed(Creature c, float move, float anim)
        {
            NihilScript.Guard("eclipse.move", () => c.locomotion?.globalMoveSpeedMultiplier?.Add(EclipseKey, move));
            NihilScript.Guard("eclipse.anim", () => { if (NihilScript.Get(c, "animator") is Animator a && a != null) a.speed = anim; });
        }
        static void Unspeed(Creature c)
        {
            if (c == null) return;
            NihilScript.Guard("eclipse.move", () => c.locomotion?.globalMoveSpeedMultiplier?.Remove(EclipseKey));
            NihilScript.Guard("eclipse.anim", () => { if (NihilScript.Get(c, "animator") is Animator a && a != null) a.speed = 1f; });
        }
        static void EndEclipse()
        {
            foreach (var c in slowed) Unspeed(c); foreach (var c in hasted) Unspeed(c);
            slowed.Clear(); hasted.Clear();
        }

        // =================================================================== frame hooks
        internal static void Tick()
        {
            float now = Time.unscaledTime, dt = Time.unscaledDeltaTime; var cam = Fx.Cam;
            TickDomain(now, dt);
            if (cam != null) TickBall(Time.deltaTime > 0f ? Time.deltaTime : dt, cam.transform);
            TickReap(dt, cam);
            TickEclipse(now);
        }

        internal static void Fixed()
        {
            float dt = Time.fixedDeltaTime;
            foreach (var kv in sinking)
            {
                var c = kv.Key; if (c == null || c.ragdoll?.parts == null) continue;
                foreach (var part in c.ragdoll.parts)
                {
                    if (part == null || part.physicBody == null) continue;
                    var v = part.physicBody.velocity;
                    var want = new Vector3(v.x * 0.85f, -1.1f, v.z * 0.85f);
                    part.physicBody.AddForce(want - v, ForceMode.VelocityChange);
                }
            }
            // reaped bodies hang in the air while their souls are torn out
            foreach (var s in souls)
            {
                if (s.c?.ragdoll?.parts == null || s.t > 0.95f) continue;
                foreach (var part in s.c.ragdoll.parts)
                {
                    if (part == null || part.physicBody == null) continue;
                    var v = part.physicBody.velocity;
                    part.physicBody.AddForce(-v * 0.3f + Vector3.up * (9.81f * dt + 0.02f), ForceMode.VelocityChange);
                }
            }
        }

        internal static void Forget(Creature c)
        {
            if (c == null) return;
            RestoreBody(c);
            if (sinking.TryGetValue(c, out var s)) { s.smoke?.Stop(); sinking.Remove(c); }
            if (slowed.Remove(c) | hasted.Remove(c)) Unspeed(c);
            souls.RemoveAll(x => x.c == c); reaped.Remove(c);
        }

        internal static void Clear()
        {
            foreach (var c in new List<Creature>(sinking.Keys)) Forget(c);
            EndEclipse();
            sinking.Clear(); souls.Clear(); reaped.Clear();
            foreach (var h in holes) h.fx.on = false; holes.Clear();
            if (domain != null) domain.on = false; domain = null;
            if (eclipse != null) eclipse.on = false; eclipse = null;
            if (ball != null) { ball.orb.on = false; ball.orb.dead = true; ball = null; }
            if (soulFx != null) { soulFx.Destroy(); soulFx = null; }
        }

        // =================================================================== looks
        /// The black sea: dark water spreading from your feet. Slow swells roll across it, faint grey glints catch on the
        /// waves in a band toward you (like moonlight on a night ocean), and fog lies low around its edge.
        internal sealed class DomainFx : Fx.Effect
        {
            readonly Fx.Layer pool = new Fx.Layer("DomainPool", Fx.Blend.Alpha, false, new Color(0.003f, 0.003f, 0.004f, 0.97f));
            readonly Fx.Layer swell = new Fx.Layer("DomainSwell", Fx.Blend.Alpha, false, new Color(0.035f, 0.035f, 0.04f, 0.9f));
            readonly Fx.Layer glint = new Fx.Layer("DomainGlint", Fx.Blend.Alpha, false, new Color(0.55f, 0.56f, 0.58f, 1f));
            readonly Fx.Layer fog = new Fx.Layer("DomainFog", Fx.Blend.Alpha, false, Fx.Smoke);
            readonly Fx.Layer arms = new Fx.Layer("DomainArms", Fx.Blend.Alpha, false, Fx.Void);
            internal Vector3 center; internal float radius; internal bool on;
            float show, t;
            struct Puff { public float ang, r, size, h, speed; public int cell; }
            readonly List<Puff> puffs = new List<Puff>();
            internal override void Late(float dt, Camera cam)
            {
                t += dt;
                show = Mathf.MoveTowards(show, on ? 1f : 0f, dt * 2f);
                pool.Clear(); swell.Clear(); glint.Clear(); fog.Clear();
                if ((show <= 0f && !on) || cam == null) { pool.Build(cam, 0); swell.Build(cam, 0); glint.Build(cam, 0); fog.Build(cam, 0); arms.Build(cam, 0); if (!on) dead = true; return; }
                float r = Mathf.Max(radius, 0.01f);
                var surf = center + Vector3.up * 0.04f; var flat = Quaternion.Euler(90f, 0f, 0f);
                pool.Add(new Fx.Q { p = surf, w = r * 2.15f, h = r * 2.15f, uv = Fx.Cell(Fx.Disc), flat = true, orient = flat });
                // swells: long soft ridges drifting across the water
                var drift = new Vector3(0.6f, 0f, 0.8f);
                for (int i = 0; i < 18; i++)
                {
                    float u = Mathf.Repeat(i * 0.618f + t * 0.05f, 1f) * 2f - 1f, v = Mathf.Repeat(i * 0.379f, 1f) * 2f - 1f;
                    var p = surf + new Vector3(u, 0f, v) * r * 0.8f + Vector3.up * 0.01f;
                    if (Vector3.Distance(p, surf) > r * 0.9f) continue;
                    swell.Add(new Fx.Q { p = p, w = r * 0.45f, h = r * 0.08f, uv = Fx.Cell(Fx.PuffA + 1), flat = true, orient = flat * Quaternion.Euler(0f, 0f, 35f + Mathf.Sin(t * 0.3f + i) * 8f) });
                }
                // glints: a band of grey shimmer running from the far side of the sea toward you
                var toCam = Vector3.ProjectOnPlane(cam.transform.position - center, Vector3.up); var away = toCam.sqrMagnitude > 0.01f ? -toCam.normalized : Vector3.forward;
                var side = Vector3.Cross(Vector3.up, away);
                for (int i = 0; i < 40; i++)
                {
                    if (Mathf.Repeat(Mathf.Sin(i * 12.9898f + Mathf.Floor(t * 6f + i) * 78.233f) * 43758.5f, 1f) < 0.45f) continue;   // flicker
                    float along = Mathf.Repeat(i * 0.137f, 1f) * r * 0.95f, across = (Mathf.Repeat(i * 0.731f, 1f) - 0.5f) * (0.6f + along * 0.12f);
                    var p = surf + away * along + side * across + Vector3.up * 0.015f;
                    glint.Add(new Fx.Q { p = p, w = 0.25f + along * 0.02f, h = 0.035f, uv = Fx.Cell(Fx.Streak), flat = true, orient = Quaternion.LookRotation(Vector3.down, away) * Quaternion.Euler(0, 0, 90f) });
                }
                // fog lying low on the edge
                while (puffs.Count < 40) puffs.Add(new Puff { ang = Random.Range(0f, 6.28f), r = Random.Range(0.75f, 1.02f), size = Random.Range(1.5f, 3.5f), h = Random.Range(0.05f, 0.5f), speed = Random.Range(0.03f, 0.12f), cell = Random.Range(1, 4) });
                for (int i = 0; i < puffs.Count; i++)
                {
                    var p = puffs[i]; p.ang += p.speed * dt; puffs[i] = p;
                    var at = center + new Vector3(Mathf.Cos(p.ang), 0f, Mathf.Sin(p.ang)) * p.r * r + Vector3.up * (p.h + Mathf.Sin(t + i) * 0.08f);
                    fog.Add(new Fx.Q { p = at, w = p.size, h = p.size * 0.5f, uv = Fx.Cell(Fx.PuffA + p.cell), rot = t * 0.15f + i });
                }
                // arms of darkness reaching up out of the edge, swaying, as if feeling for something to pull down
                arms.Clear();
                int nArms = Mathf.Clamp((int)(r * 1.6f), 4, 18);
                for (int a = 0; a < nArms; a++)
                {
                    float ang = a * 6.283f / nArms + Mathf.Sin(t * 0.3f + a) * 0.2f;
                    var root = center + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * r * Mathf.Lerp(0.75f, 0.98f, Mathf.Repeat(a * 0.37f, 1f));
                    float hgt = Mathf.Lerp(0.6f, 1.6f, Mathf.Repeat(a * 0.61f, 1f)) * (0.7f + 0.3f * Mathf.Sin(t * 1.7f + a * 2f));
                    var prev = root;
                    for (int j = 1; j <= 7; j++)
                    {
                        float k = j / 7f;
                        var sway = new Vector3(Mathf.Sin(t * 2f + a + k * 3f), 0f, Mathf.Cos(t * 1.6f + a * 1.3f + k * 2f)) * 0.25f * k;
                        var p = root + Vector3.up * hgt * k + sway - (root - center).normalized * k * 0.4f;
                        arms.Add(new Fx.Q { p = (p + prev) * 0.5f, w = Mathf.Lerp(0.28f, 0.06f, k), h = Vector3.Distance(p, prev) + 0.12f, uv = Fx.Cell(j < 6 ? Fx.PuffA + 1 : Fx.TongueThin), along = true, dir = p - prev });
                        prev = p;
                    }
                }
                pool.Build(cam, show); swell.Build(cam, show); glint.Build(cam, show * 0.55f); fog.Build(cam, show * 0.9f); arms.Build(cam, show);
            }
            internal override void Destroy() { pool.Destroy(); swell.Destroy(); glint.Destroy(); fog.Destroy(); arms.Destroy(); }
        }

        /// The black sun: a black disc high in the sky with a boiling black corona, and the whole world dimmed.
        internal sealed class EclipseFx : Fx.Effect
        {
            readonly Fx.Layer sun = new Fx.Layer("EclipseSun", Fx.Blend.Alpha, true, Fx.Void);
            readonly Fx.Layer corona = new Fx.Layer("EclipseCorona", Fx.Blend.Alpha, true, Fx.Smoke);
            readonly Fx.Layer rim = new Fx.Layer("EclipseRim", Fx.Blend.Add, true, new Color(0.5f, 0.5f, 0.52f, 1f));
            readonly Fx.Layer dim = new Fx.Layer("EclipseDim", Fx.Blend.Alpha, true, new Color(0f, 0f, 0f, 0.42f));
            internal Vector3 dir = Vector3.up; internal bool on;
            float show, t;
            internal override void Late(float dt, Camera cam)
            {
                t += dt; show = Mathf.MoveTowards(show, on ? 1f : 0f, dt * 1.2f);
                sun.Clear(); corona.Clear(); rim.Clear(); dim.Clear();
                if (cam == null) return;
                if (show <= 0f && !on) { sun.Build(cam, 0); corona.Build(cam, 0); rim.Build(cam, 0); dim.Build(cam, 0); dead = true; return; }
                var ct = cam.transform; var c = ct.position + dir * 60f; float size = 15f;
                dim.Add(new Fx.Q { p = ct.position + ct.forward * 0.25f, w = 3f, h = 3f, uv = Fx.Cell(Fx.Block), flat = true, orient = ct.rotation });
                rim.Add(new Fx.Q { p = c, w = size * 1.12f, h = size * 1.12f, uv = Fx.Cell(Fx.Ring), rot = t * 0.1f });
                for (int i = 0; i < 20; i++)
                {
                    float a = i / 20f * 6.283f + t * 0.15f * (i % 2 == 0 ? 1 : -1);
                    var off = (ct.right * Mathf.Cos(a) + ct.up * Mathf.Sin(a)) * size * (0.5f + 0.08f * Mathf.Sin(t * 2f + i));
                    corona.Add(new Fx.Q { p = c + off, w = size * 0.55f, h = size * 0.55f, uv = Fx.Cell(Fx.PuffA + 1 + i % 3), rot = t * 0.3f + i });
                }
                sun.Add(new Fx.Q { p = c, w = size, h = size, uv = Fx.Cell(Fx.Disc), rot = 0f });
                dim.Build(cam, show); corona.Build(cam, show); rim.Build(cam, show * 0.35f); sun.Build(cam, show);
            }
            internal override void Destroy() { sun.Destroy(); corona.Destroy(); rim.Destroy(); dim.Destroy(); }
        }
    }
}
