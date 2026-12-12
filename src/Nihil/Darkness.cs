// Nihil Force - darkness-fruit powers.
//  Hand on the floor (charged, crouch and touch the ground):
//    RIGHT hand = Ground Pull: darkness spreads under you and drags everyone nearby across the floor to your feet, fast.
//    LEFT hand  = Army: every body around you and every risen in your pool climbs out of the dark at once.
//  RIGHT hand swipe up at a living enemy = Swap places with them.
//  RIGHT hand swipe down = a Hole of darkness opens in the ground where you look; whoever stands on it sinks.
//  Dark Fist: with Nihil selected on a hand but not charging, the empty fist smoulders with darkness. Punches leave black
//  burns that keep burning for a few seconds.
//  Puppet strings: every risen has strands of darkness rising from its head and arms, so you can see what moves it.
using System.Collections.Generic;
using ThunderRoad;
using UnityEngine;

namespace Nihil
{
    internal static class Darkness
    {
        // ------------------------------------------------------------------ hand on the floor
        internal static bool OnFloor(NihilScript.HandState hs)
        {
            var me = Powers.Me; if (me == null || !hs.casting) return false;
            return hs.orbPos.y - me.transform.position.y < 0.35f;
        }

        static readonly Dictionary<NihilScript.HandState, float> floorTime = new Dictionary<NihilScript.HandState, float>();
        static Moves.Hole sink; static Vector3 sinkAt;
        static readonly Dictionary<Creature, bool> dragged = new Dictionary<Creature, bool>();
        static float armyCool;

        internal static void Tick(Transform head)
        {
            float dt = Time.unscaledDeltaTime;
            TickFloor(NihilScript.right, dt, head, NihilScript.IsDarkness(NihilScript.right));
            TickFloor(NihilScript.left, dt, head, NihilScript.IsDarkness(NihilScript.left));
            TickFists();
            TickBurns(dt);
        }

        static void TickFloor(NihilScript.HandState hs, float dt, Transform head, bool isRight)
        {
            bool on = OnFloor(hs) && hs.charge >= 0.4f && !NihilScript.Merged;
            floorTime.TryGetValue(hs, out var t); t = on ? t + dt : 0f; floorTime[hs] = t;
            if (isRight)
            {
                // the Darkness hand on the floor: a sinkhole opens in front of you and drags everyone nearby into it
                bool pulling = on && t > 0.25f;
                if (pulling)
                {
                    var me = Powers.Me; var flat = Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized;
                    if (sink == null || Time.unscaledTime > sink.until) sink = Moves.OpenHole(me.transform.position + flat * 2.2f + Vector3.up * 0.02f, 3.5f, 1f);
                    sink.until = Time.unscaledTime + 0.6f;                       // stays open while your hand is down
                    sinkAt = sink.at;
                    if (Creature.allActive != null)
                        foreach (var c in Creature.allActive)
                        {
                            if (!Powers.Valid(c) || Powers.IsRisen(c) || dragged.ContainsKey(c)) continue;
                            if (!c.isKilled && c.factionId == Powers.PlayerFaction) continue;
                            if (Vector3.Distance(c.transform.position, sinkAt) > 16f || Mathf.Abs(c.transform.position.y - sinkAt.y) > 3f) continue;
                            var cc = c;
                            NihilScript.Guard("ground.ragdoll", () => cc.ragdoll.SetState(Ragdoll.State.Destabilized));
                            NihilScript.Guard("ground.fear", () => { if (!cc.isKilled) cc.brain?.instance?.GetModule<BrainModuleFear>(false)?.Panic(4f); });
                            dragged[c] = true;
                        }
                    NihilScript.Haptic(hs, 0.2f);
                }
                else { sink = null; dragged.Clear(); }
                return;
            }
            // left hand on the floor: the Army
            if (on && t > 0.4f && Time.unscaledTime > armyCool) { armyCool = Time.unscaledTime + 8f; Army(hs, head); }
        }

        internal static void Fixed()
        {
            var me = Powers.Me; if (me == null || dragged.Count == 0) return;
            var feet = sinkAt;
            foreach (var c in dragged.Keys)
            {
                if (c == null || c.ragdoll?.parts == null) continue;
                var to = Vector3.ProjectOnPlane(feet - Powers.Center(c), Vector3.up); float d = to.magnitude;
                var want = d > 0.3f ? to / d * Mathf.Min(11f, 3f + d * 1.2f) : Vector3.zero;        // across the floor, fast, into the sinkhole
                foreach (var part in c.ragdoll.parts)
                {
                    if (part == null || part.physicBody == null) continue;
                    var v = part.physicBody.velocity;
                    var dv = new Vector3(want.x - v.x, 0f, want.z - v.z) * 0.35f;
                    part.physicBody.AddForce(dv, ForceMode.VelocityChange);
                }
            }
        }

        /// Every body nearby and every risen in your pool climbs out of the dark at once (up to 12 risen).
        static void Army(NihilScript.HandState hs, Transform head)
        {
            int n = 0; const int Cap = 12;
            if (Creature.allActive != null)
                foreach (var c in new List<Creature>(Creature.allActive))
                {
                    if (Powers.RisenCount + n >= Cap) break;
                    if (!Powers.Valid(c) || !c.isKilled || Powers.IsRisen(c)) continue;
                    if (Vector3.Distance(c.transform.position, head.position) > 22f) continue;
                    Powers.Rise(c, army: true); n++;
                }
            var me = Powers.Me; var fwd = Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized;
            int k = 0;
            while (Powers.pool.Count > 0 && Powers.RisenCount + n < Cap)
            {
                var s = Powers.pool[Powers.pool.Count - 1]; Powers.pool.RemoveAt(Powers.pool.Count - 1);
                float a = (k++ - 3f) * 25f;
                var pos = me.transform.position + Quaternion.Euler(0, a, 0) * fwd * Random.Range(2f, 3.5f);
                Powers.SpawnRisen(s, pos, Quaternion.LookRotation(fwd).eulerAngles.y, army: true); n++;
                var pts = new List<Vector3>(); for (int i = 0; i < 5; i++) pts.Add(pos + Vector3.up * (0.2f + i * 0.35f)); Fx.Add(new Fx.AshBurst(pts, 0.3f));
            }
            if (n == 0) { NihilScript.Haptic(hs, 0.15f); return; }
            Fx.Add(new Risen2.GroundFire(me.transform.position, 4f, 2f));
            Sfx.PlayAt("NF_Rise", me.transform.position + Vector3.up, 1f); Sfx.Play2D("NF_SightOn", 0.8f);
            NihilScript.Haptic(hs, 1f);
            NihilScript.Log($"army: {n} rise");
        }

        // ------------------------------------------------------------------ Swap places with an enemy (right hand up at the living)
        internal static bool SwapEnemy(Transform head)
        {
            var e = Powers.Pick(head, 20f, 30f, Powers.Enemy); if (e == null) return false;
            Risen2.Swap(e);
            return true;
        }

        // ------------------------------------------------------------------ a Hole where you look (right hand down)
        internal static void Hole(NihilScript.HandState hs, Transform head)
        {
            var me = Powers.Me;
            Vector3? at = null;
            foreach (var h in Physics.RaycastAll(head.position, head.forward, 30f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (h.collider == null || h.collider.GetComponentInParent<Creature>() == me) continue;
                if (at == null || h.distance < Vector3.Distance(head.position, at.Value)) at = h.point;
            }
            var spot = at ?? head.position + head.forward * 8f;
            // a creature in the way: the hole opens under it
            if (Physics.Raycast(spot + Vector3.up * 0.5f, Vector3.down, out var fl, 6f, ~0, QueryTriggerInteraction.Ignore) && fl.collider.GetComponentInParent<Creature>() == null) spot = fl.point;
            else { var c = Powers.Pick(head, 15f, 30f, Powers.Enemy); if (c != null) spot = c.transform.position; }
            Moves.OpenHole(spot + Vector3.up * 0.02f, 2.8f, 8f);
            NihilScript.Haptic(hs, 0.8f);
        }

        // ------------------------------------------------------------------ Dark Fist
        static readonly Dictionary<Side, Fx.Flame> fistFx = new Dictionary<Side, Fx.Flame>();
        static readonly Dictionary<Side, bool> imbued = new Dictionary<Side, bool>();
        static void TickFists()
        {
            var me = Powers.Me; if (me == null || me.mana == null) return;
            Fist(Side.Left, me.handLeft, NihilScript.Get(me.mana, "casterLeft"), NihilScript.left);
            Fist(Side.Right, me.handRight, NihilScript.Get(me.mana, "casterRight"), NihilScript.right);
        }
        static void Fist(Side side, RagdollHand hand, object caster, NihilScript.HandState hs)
        {
            var spell = NihilScript.Get(caster, "spellInstance");
            bool on = hand != null && NihilScript.Get(spell, "id") as string == NihilScript.SpellId && !hs.casting && hand.grabbedHandle == null;
            imbued[side] = on;
            fistFx.TryGetValue(side, out var f);
            if (on && (f == null || f.dead)) fistFx[side] = Fx.Add(new Fx.Flame(hand.transform, Vector3.zero, 0.045f, -1f));
            else if (!on && f != null) { f.Stop(); fistFx.Remove(side); }
        }

        /// Called from every creature hit: a Dark Fist punch leaves a black burn that keeps burning.
        sealed class Scorch { public Creature c; public float until, dmg; }
        static readonly List<Scorch> scorches = new List<Scorch>();
        internal static void OnHit(Creature c, CollisionInstance hit)
        {
            var me = Powers.Me; if (me == null || c == null || c.isPlayer || Powers.IsRisen(c)) return;
            var part = hit.damageStruct.hitRagdollPart; if (part == null) return;
            foreach (var kv in imbued)
            {
                if (!kv.Value) continue;
                var hand = kv.Key == Side.Left ? me.handLeft : me.handRight; if (hand == null) continue;
                if (Vector3.Distance(hand.transform.position, hit.contactPoint) > 0.45f) continue;
                var local = part.transform.InverseTransformPoint(hit.contactPoint);
                Fx.Add(new Fx.Flame(part.transform, local, 0.06f, 5f));
                scorches.Add(new Scorch { c = c, until = Time.unscaledTime + 4f });
                Sfx.PlayAt("NF_Ignite", hit.contactPoint, 0.6f);
                return;
            }
        }
        static void TickBurns(float dt)
        {
            float now = Time.unscaledTime;
            for (int i = scorches.Count - 1; i >= 0; i--)
            {
                var s = scorches[i];
                if (s.c == null || now > s.until || s.c.isKilled) { scorches.RemoveAt(i); continue; }
                s.dmg += dt * 3f;
                if (s.dmg >= 1f) { float d = Mathf.Floor(s.dmg); s.dmg -= d; var c = s.c; NihilScript.Guard("scorch", () => c.Damage(d)); }
            }
        }

        internal static void Forget(Creature c) { dragged.Remove(c); scorches.RemoveAll(x => x.c == c); }
        internal static void Clear()
        {
            dragged.Clear(); scorches.Clear(); floorTime.Clear();
            sink = null;
            foreach (var f in fistFx.Values) f?.Stop(); fistFx.Clear(); imbued.Clear();
        }

        // ------------------------------------------------------------------ puppet strings on the risen
        /// Strands of darkness rising from a risen's head and arms, drifting up and fading out like marionette strings.
        internal sealed class Strings : Fx.Effect
        {
            readonly Fx.Layer dark = new Fx.Layer("Strings", Fx.Blend.Alpha, false, Fx.Void);
            readonly Transform[] anchors; bool stopping; float t, fade = 1f;
            internal Strings(params Transform[] a) { anchors = a; }
            internal void Stop() => stopping = true;
            internal override void Late(float dt, Camera cam)
            {
                t += dt; if (stopping) fade -= dt * 2f;
                dark.Clear();
                if (fade <= 0f) { dark.Build(cam, 0); dead = true; return; }
                for (int a = 0; a < anchors.Length; a++)
                {
                    var tr = anchors[a]; if (tr == null) continue;
                    var from = tr.position;
                    for (int i = 0; i < 9; i++)
                    {
                        float k = i / 9f;
                        var sway = new Vector3(Mathf.Sin(t * 1.3f + a * 2f + k * 4f), 0f, Mathf.Cos(t * 1.1f + a + k * 3f)) * 0.18f * k;
                        var p = from + Vector3.up * (0.1f + k * 2.6f) + sway;
                        dark.Add(new Fx.Q { p = p, w = 0.05f + k * 0.05f, h = 0.4f, uv = Fx.Cell(Fx.PuffA + Mathf.Min(5, 1 + (int)(k * 5))), along = true, dir = Vector3.up + sway });
                    }
                }
                dark.Build(cam, fade);
            }
            internal override void Destroy() => dark.Destroy();
        }
    }
}
