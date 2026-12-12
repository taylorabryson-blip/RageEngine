// Nihil Force 0.7 - the new abilities.
//  Darkness hand: Eruption (up), Dark Spear shot (push), a spear of darkness to hold (second charge + swipe right),
//                 absorbing objects (the pull takes swords, props, anything) for the Army hand to throw.
//  Army hand:     Void Slash (swipe right), Launch (hold out: everything you absorbed flies where you look),
//                 and the souls on its wrist - one pale light per person you've taken, your army.
using System.Collections.Generic;
using ThunderRoad;
using UnityEngine;

namespace Nihil
{
    internal static class Abilities
    {
        static NihilScript.HandState DarkHand => NihilScript.IsDarkness(NihilScript.right) ? NihilScript.right : NihilScript.left;
        static NihilScript.HandState ArmyHand => NihilScript.IsDarkness(NihilScript.right) ? NihilScript.left : NihilScript.right;

        static Vector3 GazePoint(Transform head, float max, out Creature hitCreature)
        {
            hitCreature = Powers.Pick(head, 12f, max, Powers.Enemy);
            if (hitCreature != null) return hitCreature.transform.position;
            var me = Powers.Me; Vector3 at = head.position + head.forward * Mathf.Min(max, 10f); float best = float.MaxValue;
            foreach (var h in Physics.RaycastAll(head.position, head.forward, max, ~0, QueryTriggerInteraction.Ignore))
            {
                if (h.collider == null || h.collider.GetComponentInParent<Creature>() == me) continue;
                if (h.distance < best) { best = h.distance; at = h.point; }
            }
            if (Physics.Raycast(at + Vector3.up * 0.5f, Vector3.down, out var fl, 8f, ~0, QueryTriggerInteraction.Ignore)) at = fl.point;
            return at;
        }

        // ------------------------------------------------------------------ Eruption: black fire out of the ground
        internal static void Eruption(NihilScript.HandState hs, Transform head)
        {
            var at = GazePoint(head, 25f, out _);
            Fx.Add(new Risen2.GroundFire(at, 2.2f, 2.5f));
            Fx.Add(new Risen2.GroundFire(at, 0.5f, 2.2f, 2.2f));            // the pillar in the middle
            int n = 0;
            if (Creature.allActive != null)
                foreach (var c in new List<Creature>(Creature.allActive))
                {
                    if (!Powers.Enemy(c) || Vector3.Distance(c.transform.position, at) > 2.6f) continue;
                    var cc = c; n++;
                    Powers.SetOnFire(cc);
                    NihilScript.Guard("erupt.hit", () =>
                    {
                        cc.Damage(12f); cc.ragdoll.SetState(Ragdoll.State.Destabilized);
                        if (cc.ragdoll.parts != null) foreach (var p in cc.ragdoll.parts) if (p != null && p.physicBody != null) p.physicBody.AddForce(Vector3.up * 7f + Random.insideUnitSphere, ForceMode.VelocityChange);
                    });
                }
            Sfx.PlayAt("NF_Ignite", at + Vector3.up, 1f);
            NihilScript.Haptic(hs, 0.8f);
            NihilScript.Log($"eruption ({n} caught)");
        }

        // ------------------------------------------------------------------ Dark Spear: push your hand out, a spear of dark energy shoots
        sealed class Bolt : Fx.Effect
        {
            readonly Fx.Layer dark = new Fx.Layer("Bolt", Fx.Blend.Alpha, false, Fx.Void);
            readonly Fx.Layer smoke = new Fx.Layer("BoltSmoke", Fx.Blend.Alpha, false, Fx.Smoke);
            internal Vector3 pos, dir; float traveled, end; readonly HashSet<Creature> hit = new HashSet<Creature>();
            struct Puff { public Vector3 p; public float t, s; }
            readonly List<Puff> trail = new List<Puff>();
            internal Bolt(Vector3 from, Vector3 d)
            {
                pos = from; dir = d.normalized; end = 45f;
                var me = Powers.Me; float best = end;
                foreach (var h in Physics.RaycastAll(from, dir, end, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (h.collider == null) continue;
                    var hc = h.collider.GetComponentInParent<Creature>();
                    if (hc != null) continue;                                   // goes through bodies, stops at walls
                    if (h.collider.GetComponentInParent<Item>() != null) continue;
                    if (h.distance < best) best = h.distance;
                }
                end = best;
            }
            internal override void Late(float dt, Camera cam)
            {
                dark.Clear(); smoke.Clear();
                float step = 60f * dt;
                if (traveled < end)
                {
                    var from = pos; float go = Mathf.Min(step, end - traveled); pos += dir * go; traveled += go;
                    if (Creature.allActive != null)
                        foreach (var c in new List<Creature>(Creature.allActive))
                        {
                            if (!Powers.Valid(c) || Powers.IsRisen(c) || hit.Contains(c)) continue;
                            var ctr = Powers.Center(c); var seg = pos - from;
                            float k = Mathf.Clamp01(Vector3.Dot(ctr - from, seg) / Mathf.Max(1e-4f, seg.sqrMagnitude));
                            if (Vector3.Distance(ctr, from + seg * k) > 0.8f) continue;
                            hit.Add(c); var cc = c;
                            Powers.SetOnFire(cc);
                            NihilScript.Guard("spear.hit", () =>
                            {
                                if (!cc.isKilled) cc.Damage(40f);
                                cc.ragdoll.SetState(Ragdoll.State.Destabilized);
                                if (cc.ragdoll.parts != null) foreach (var p in cc.ragdoll.parts) if (p != null && p.physicBody != null) p.physicBody.AddForce(dir * 11f + Vector3.up * 1.5f, ForceMode.VelocityChange);
                            });
                        }
                    for (float s = 0f; s < go; s += 0.35f) trail.Add(new Puff { p = from + dir * s + Random.insideUnitSphere * 0.04f, s = Random.Range(0.12f, 0.22f) });
                    if (traveled >= end) { var pts = new List<Vector3> { pos }; Fx.Add(new Fx.AshBurst(pts, 1.2f)); Sfx.PlayAt("NF_Dust", pos, 0.8f); }
                }
                // the spear head: a long point of black fire
                if (traveled < end)
                    for (int i = 0; i < 5; i++)
                        dark.Add(new Fx.Q { p = pos - dir * (i * 0.28f), w = 0.22f - i * 0.03f, h = 0.9f, uv = Fx.Cell(i == 0 ? Fx.TongueThin : Fx.Tongue), along = true, dir = dir });
                for (int i = trail.Count - 1; i >= 0; i--)
                {
                    var t = trail[i]; t.t += dt; if (t.t > 0.6f) { trail.RemoveAt(i); continue; }
                    t.p += Vector3.up * dt * 0.4f; trail[i] = t;
                    smoke.Add(new Fx.Q { p = t.p, w = t.s * (1f + t.t), h = t.s * (1f + t.t), uv = Fx.Cell(Fx.PuffA + Mathf.Min(5, 1 + (int)(t.t * 8f))), rot = t.t * 3f });
                }
                if (traveled >= end && trail.Count == 0) { dark.Build(cam, 0); smoke.Build(cam, 0); dead = true; return; }
                dark.Build(cam, 1f); smoke.Build(cam, 1f);
            }
            internal override void Destroy() { dark.Destroy(); smoke.Destroy(); }
        }

        internal static void DarkSpear(NihilScript.HandState hs, Transform head)
        {
            var dir = Vector3.Slerp(hs.vel.normalized, head.forward, 0.6f);
            Fx.Add(new Bolt(hs.orbPos + dir * 0.2f, dir));
            Sfx.PlayAt("NF_Ignite", hs.orbPos, 1f);
            NihilScript.Haptic(hs, 0.9f);
        }

        // ------------------------------------------------------------------ a spear of darkness to hold (second charge + swipe right)
        sealed class DarkWeapon { public Item item; public List<Renderer> hidden = new List<Renderer>(); public List<Fx.Flame> flames = new List<Fx.Flame>(); public float since, lastHeld; }
        static readonly List<DarkWeapon> weapons = new List<DarkWeapon>();
        internal static bool IsDarkWeapon(Item it) { foreach (var w in weapons) if (w.item == it) return true; return false; }

        internal static void SummonSpear(NihilScript.HandState hs, Transform head)
        {
            var data = Catalog.GetData<ItemData>("SpearBoar", false) ?? Catalog.GetData<ItemData>("SpearCommon", false);
            if (data == null) { NihilScript.Log("no spear in the catalog"); return; }
            var pos = hs.orbPos + head.forward * 0.45f; var rot = Quaternion.LookRotation(head.forward);
            NihilScript.Guard("spear.spawn", () => data.SpawnAsync(it =>
            {
                if (it == null) return;
                var w = new DarkWeapon { item = it, since = Time.unscaledTime, lastHeld = Time.unscaledTime };
                // the steel is hidden and the shape is drawn in black fire along it (put back before the game reuses the item)
                var b = new Bounds(); bool first = true;
                foreach (var r in it.GetComponentsInChildren<Renderer>())
                {
                    if (r == null || !r.enabled) continue;
                    foreach (var corner in Corners(r.bounds)) { var l = it.transform.InverseTransformPoint(corner); if (first) { b = new Bounds(l, Vector3.zero); first = false; } else b.Encapsulate(l); }
                    r.enabled = false; w.hidden.Add(r);
                }
                var ext = b.size; int axis = ext.x > ext.y ? (ext.x > ext.z ? 0 : 2) : (ext.y > ext.z ? 1 : 2);
                for (int i = 0; i <= 8; i++)
                {
                    var l = b.center; float k = i / 8f;
                    l[axis] = Mathf.Lerp(b.min[axis], b.max[axis], k);
                    w.flames.Add(Fx.Add(new Fx.Flame(it.transform, l, i >= 7 ? 0.05f : 0.035f, -1f)));
                }
                weapons.Add(w);
                if (it.physicBody != null) it.physicBody.velocity = Vector3.zero;
            }, pos, rot));
            Sfx.PlayAt("NF_Rise", pos, 0.9f);
            NihilScript.Haptic(hs, 1f);
            NihilScript.Log("spear of darkness");
        }
        static IEnumerable<Vector3> Corners(Bounds b)
        {
            for (int i = 0; i < 8; i++) yield return b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
        }
        static void TickWeapons()
        {
            float now = Time.unscaledTime;
            for (int i = weapons.Count - 1; i >= 0; i--)
            {
                var w = weapons[i];
                if (w.item == null || !w.item.gameObject.activeInHierarchy) { foreach (var f in w.flames) f.Stop(); weapons.RemoveAt(i); continue; }
                bool held = false; NihilScript.Guard("spear.held", () => held = w.item.IsHanded());
                if (held) w.lastHeld = now;
                if (now - w.lastHeld > 10f && now - w.since > 3f) { Unmake(w); weapons.RemoveAt(i); }       // left alone for 10 s: it goes back to the dark
            }
        }
        static void Unmake(DarkWeapon w)
        {
            foreach (var f in w.flames) f.Stop();
            foreach (var r in w.hidden) if (r != null) r.enabled = true;                                 // restore before the game pools it
            if (w.item != null) { var at = w.item.transform.position; Fx.Add(new Fx.AshBurst(new[] { at }, 0.4f)); var it = w.item; NihilScript.Guard("spear.despawn", () => it.Despawn()); }
        }

        // ------------------------------------------------------------------ objects: absorbed by the Darkness hand, launched by the Army hand
        internal static readonly List<string> stored = new List<string>();
        internal static void AbsorbItem(Item it, Vector3 into)
        {
            if (it == null) return;
            string id = null; NihilScript.Guard("absorb.id", () => id = it.data?.id);
            var at = it.transform.position;
            NihilScript.Guard("absorb.despawn", () => it.Despawn());
            if (!string.IsNullOrEmpty(id) && stored.Count < 30) stored.Add(id);
            Fx.Add(new Fx.AshBurst(new[] { at }, 0.3f, into, true));
            Sfx.PlayAt("NF_SightOff", into, 0.8f);
            NihilScript.Log($"absorbed {id} ({stored.Count} stored)");
        }

        static float nextLaunch;
        static void TickLaunch(Transform head)
        {
            var hs = ArmyHand;
            bool holding = hs.casting && !NihilScript.Merged && hs.charge >= 0.5f && hs.still > 0.3f && !Darkness.OnFloor(hs);
            if (!holding || stored.Count == 0 || Time.unscaledTime < nextLaunch) return;
            nextLaunch = Time.unscaledTime + 0.28f;
            var id = stored[stored.Count - 1]; stored.RemoveAt(stored.Count - 1);
            var data = Catalog.GetData<ItemData>(id, false); if (data == null) return;
            var target = GazePoint(head, 40f, out var tc); if (tc != null) target = Powers.Center(tc);
            var from = hs.orbPos + hs.aim * 0.35f; var dir = (target - from).normalized;
            NihilScript.Guard("launch", () => data.SpawnAsync(it =>
            {
                if (it == null || it.physicBody == null) return;
                it.transform.rotation = Quaternion.LookRotation(dir);
                it.physicBody.velocity = dir * 28f;
                Fx.Add(new Fx.Flame(it.transform, Vector3.zero, 0.06f, 0.8f));
            }, from, Quaternion.LookRotation(dir)));
            Sfx.PlayAt("NF_Ignite", from, 0.5f);
            NihilScript.Haptic(hs, 0.5f);
        }

        // ------------------------------------------------------------------ Void Slash (Army hand, swipe right)
        sealed class Slash : Fx.Effect
        {
            readonly Fx.Layer dark = new Fx.Layer("Slash", Fx.Blend.Alpha, false, Fx.Void);
            readonly Fx.Layer smoke = new Fx.Layer("SlashSmoke", Fx.Blend.Alpha, false, Fx.Smoke);
            readonly Vector3 origin, fwd, side; float t; readonly HashSet<Creature> hit = new HashSet<Creature>();
            internal Slash(Vector3 o, Vector3 f) { origin = o; fwd = Vector3.ProjectOnPlane(f, Vector3.up).normalized; side = Vector3.Cross(Vector3.up, fwd); }
            internal override void Late(float dt, Camera cam)
            {
                t += dt; dark.Clear(); smoke.Clear();
                if (t > 0.9f) { dark.Build(cam, 0); smoke.Build(cam, 0); dead = true; return; }
                float dist = Mathf.Min(t, 0.75f) * 20f, half = 1.6f + dist * 0.1f;
                var c = origin + fwd * dist;
                // a flat crescent of black fire sweeping forward
                for (int i = -7; i <= 7; i++)
                {
                    float k = i / 7f; var p = c + side * k * half - fwd * (k * k) * 0.8f;
                    dark.Add(new Fx.Q { p = p, w = 0.35f * (1f - Mathf.Abs(k) * 0.6f), h = 0.7f, uv = Fx.Cell(Fx.Tongue), along = true, dir = fwd + Vector3.up * 0.3f });
                    smoke.Add(new Fx.Q { p = p - fwd * 0.4f, w = 0.5f, h = 0.5f, uv = Fx.Cell(Fx.PuffA + 3), rot = t * 4f + i });
                }
                if (t < 0.75f && Creature.allActive != null)
                    foreach (var cr in new List<Creature>(Creature.allActive))
                    {
                        if (!Powers.Enemy(cr) || hit.Contains(cr)) continue;
                        var rel = Powers.Center(cr) - c; rel.y *= 0.5f;
                        if (Mathf.Abs(Vector3.Dot(rel, fwd)) > 1.2f || Mathf.Abs(Vector3.Dot(rel, side)) > half + 0.3f || Mathf.Abs(rel.y) > 1.2f) continue;
                        hit.Add(cr); var cc = cr;
                        Powers.SetOnFire(cc);
                        NihilScript.Guard("slash.hit", () =>
                        {
                            cc.Damage(28f); cc.ragdoll.SetState(Ragdoll.State.Destabilized);
                            if (cc.ragdoll.parts != null) foreach (var p in cc.ragdoll.parts) if (p != null && p.physicBody != null) p.physicBody.AddForce(fwd * 8f + Vector3.up * 2f, ForceMode.VelocityChange);
                        });
                    }
                float a = Mathf.Clamp01((0.9f - t) * 4f);
                dark.Build(cam, a); smoke.Build(cam, a * 0.8f);
            }
            internal override void Destroy() { dark.Destroy(); smoke.Destroy(); }
        }
        internal static void VoidSlash(NihilScript.HandState hs, Transform head)
        {
            var me = Powers.Me; var at = me != null ? me.transform.position + Vector3.up * 1.1f : hs.orbPos;
            Fx.Add(new Slash(at, head.forward));
            Sfx.PlayAt("NF_Ignite", hs.orbPos, 1f);
            NihilScript.Haptic(hs, 0.9f);
        }

        // ------------------------------------------------------------------ the souls on your Army wrist
        static readonly Dictionary<int, Fx.Sprite> soulLayers = new Dictionary<int, Fx.Sprite>();
        static Fx.Sprite band;
        static float spin;
        static void TickWrist()
        {
            var cam = Fx.Cam; var hs = ArmyHand; var hand = hs.hand;
            if (hand == null) { var me = Powers.Me; if (me != null) hand = NihilScript.IsDarkness(NihilScript.right) ? me.handLeft : me.handRight; }
            foreach (var l in soulLayers.Values) l.Begin(); band?.Begin();
            int n = Mathf.Min(Powers.pool.Count, 16);
            if (hand != null && cam != null && n > 0)
            {
                var elbow = hand.parentPart != null ? hand.parentPart.transform.position : hand.transform.position - hand.transform.forward * 0.25f;
                var wrist = Vector3.Lerp(hand.transform.position, elbow, 0.22f);
                var axis = (hand.transform.position - elbow).normalized;
                var a = Vector3.Cross(axis, Vector3.up); if (a.sqrMagnitude < 0.01f) a = Vector3.Cross(axis, Vector3.forward); a.Normalize();
                var b2 = Vector3.Cross(axis, a);
                spin += Time.unscaledDeltaTime * 0.8f;
                if (band == null) band = new Fx.Sprite("WristBand", Fx.Blend.Alpha, false, new Color(0f, 0f, 0f, 0.7f));
                for (int i = 0; i < n; i++)
                {
                    float ang = spin + i * Mathf.PI * 2f / n;
                    var p = wrist + (a * Mathf.Cos(ang) + b2 * Mathf.Sin(ang)) * 0.052f;
                    var col = Powers.pool[Powers.pool.Count - 1 - i].soul;
                    int key = Mathf.RoundToInt(col.RGBToHSV2() * 8f) % 8;
                    if (!soulLayers.TryGetValue(key, out var layer))
                    { var c8 = Color.HSVToRGB(key / 8f, 0.35f, 1f); c8.a = 0.95f; layer = new Fx.Sprite("Soul" + key, Fx.Blend.Add, false, c8); soulLayers[key] = layer; }
                    float pulse = 1f + Mathf.Sin(Time.unscaledTime * 3f + i) * 0.15f;
                    layer.Add(new Fx.Q { p = p, w = 0.022f * pulse, h = 0.022f * pulse, uv = Fx.Cell(Fx.Spark) });
                    band.Add(new Fx.Q { p = p, w = 0.03f, h = 0.03f, uv = Fx.Cell(Fx.PuffA + 2) });
                }
            }
            foreach (var l in soulLayers.Values) l.End(cam, 1f); band?.End(cam, 1f);
        }

        // ------------------------------------------------------------------ frame
        internal static void Tick(Transform head)
        {
            NihilScript.Guard("weapons", TickWeapons);
            NihilScript.Guard("launch", () => TickLaunch(head));
            NihilScript.Guard("wrist", TickWrist);
        }
        internal static void Clear()
        {
            foreach (var w in weapons) Unmake(w); weapons.Clear();
        }
    }

    internal static class ColorExt
    {
        internal static float RGBToHSV2(this Color c) { Color.RGBToHSV(c, out var h, out _, out _); return h; }
    }
}
