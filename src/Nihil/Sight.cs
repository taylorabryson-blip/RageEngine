// Nihil Force - Void Sight (palm to your eyes while Nihil is charged; again to close it).
// The world sinks into violet dark, every body nearby shows through the walls, and danger pulses white:
// rings on whoever is coming for you or anything flying at you, faster the closer it is, and a white beat across your view.
using System.Collections.Generic;
using ThunderRoad;
using UnityEngine;

namespace Nihil
{
    internal static class Sight
    {
        internal static bool active;
        static float fade;
        static Fx.Sprite dim, pulse, xEnemy, xRisen, xDead;
        static readonly Fx.Sprite[] rings = new Fx.Sprite[3];
        static readonly List<Vector3> threats = new List<Vector3>();
        static float nearest;   // 0 = nothing, 1 = right on you

        internal static void Toggle(NihilScript.HandState hs)
        {
            active = !active;
            Sfx.Play2D(active ? "NF_SightOn" : "NF_SightOff", 0.85f);
            NihilScript.Haptic(hs, 0.5f);
            NihilScript.Log("Void Sight " + (active ? "on" : "off"));
        }

        static void Make()
        {
            if (dim != null) return;
            dim = new Fx.Sprite("SightDim", Fx.Blend.Alpha, true, new Color(0.02f, 0.0f, 0.05f, 0.55f));
            pulse = new Fx.Sprite("SightPulse", Fx.Blend.Add, true, new Color(1f, 1f, 1f, 1f));
            xEnemy = new Fx.Sprite("XEnemy", Fx.Blend.Add, true, new Color(0.62f, 0.04f, 0.26f, 1f));
            xRisen = new Fx.Sprite("XRisen", Fx.Blend.Add, true, new Color(0.34f, 0.06f, 0.85f, 1f));
            xDead = new Fx.Sprite("XDead", Fx.Blend.Add, true, new Color(0.10f, 0.05f, 0.22f, 1f));
            for (int i = 0; i < 3; i++) rings[i] = new Fx.Sprite("Ring" + i, Fx.Blend.Add, true, new Color(1f, 1f, 1f, 1f - i * 0.33f));
        }

        internal static void Tick()
        {
            threats.Clear(); nearest = 0f;
            if (!active && fade <= 0f) return;
            var me = Player.local != null ? Player.local.creature : null; var cam = Fx.Cam;
            if (me == null || cam == null) return;
            var head = cam.transform.position;
            if (Creature.allActive != null)
                foreach (var c in Creature.allActive)
                {
                    if (c == null || c.isPlayer || c.isKilled || Powers.IsRisen(c) || c.factionId == 2 || c.brain == null) continue;
                    float d = Vector3.Distance(c.transform.position, head); if (d > 25f) continue;
                    bool hunting = c.brain.state == Brain.State.Combat || c.brain.currentTarget == me;
                    if (!hunting) continue;
                    threats.Add(Powers.Center(c));
                    nearest = Mathf.Max(nearest, 1f - d / 25f);
                }
            if (Item.allActive != null)
                foreach (var it in Item.allActive)
                {
                    if (it == null || it.physicBody == null || it.IsHanded()) continue;
                    if (it.lastHandler != null && it.lastHandler.creature == me) continue;
                    var v = it.physicBody.velocity; if (v.sqrMagnitude < 25f) continue;
                    var to = head - it.transform.position; float d = to.magnitude; if (d > 14f) continue;
                    if (Vector3.Angle(v, to) > 14f) continue;
                    threats.Add(it.transform.position);
                    nearest = Mathf.Max(nearest, 1f - d / 14f);
                }
        }

        internal static void Late()
        {
            fade = Mathf.MoveTowards(fade, active ? 1f : 0f, Time.unscaledDeltaTime * 3f);
            if (fade <= 0f) { if (dim != null) { var c0 = Fx.Cam; dim.Begin(); dim.End(c0, 0); pulse.Begin(); pulse.End(c0, 0); xEnemy.Begin(); xEnemy.End(c0, 0); xRisen.Begin(); xRisen.End(c0, 0); xDead.Begin(); xDead.End(c0, 0); foreach (var r in rings) { r.Begin(); r.End(c0, 0); } } return; }
            Make();
            var cam = Fx.Cam; if (cam == null) return;
            var ct = cam.transform; float now = Time.unscaledTime;

            // the world goes dark violet, and beats white when danger is close
            var front = ct.position + ct.forward * 0.25f;
            dim.Begin(); dim.Add(new Fx.Q { p = front, w = 3f, h = 3f, uv = Fx.Cell(Fx.Block), flat = true, orient = ct.rotation }); dim.End(cam, fade);
            float beatHz = Mathf.Lerp(0.8f, 2.6f, nearest);
            float beat = nearest > 0f ? Mathf.Pow(Mathf.Max(0f, Mathf.Sin(now * beatHz * Mathf.PI * 2f)), 6f) : 0f;
            pulse.Begin(); pulse.Add(new Fx.Q { p = front, w = 3f, h = 3f, uv = Fx.Cell(Fx.Halo), flat = true, orient = ct.rotation }); pulse.End(cam, fade * beat * 0.16f * (0.4f + nearest));

            // bodies through the walls
            xEnemy.Begin(); xRisen.Begin(); xDead.Begin();
            if (Creature.allActive != null)
                foreach (var c in Creature.allActive)
                {
                    if (c == null || c.isPlayer || c.ragdoll?.parts == null) continue;
                    if (Vector3.Distance(c.transform.position, ct.position) > 40f) continue;
                    var layer = Powers.IsRisen(c) ? xRisen : c.isKilled ? xDead : xEnemy;
                    foreach (var p in c.ragdoll.parts)
                    {
                        if (p == null) continue;
                        float w = Width(p.type);
                        if (p.parentPart != null && !p.isSliced)
                        {
                            var a = p.transform.position; var b = p.parentPart.transform.position; var mid = (a + b) * 0.5f;
                            layer.Add(new Fx.Q { p = mid, w = w, h = Vector3.Distance(a, b) + w * 0.8f, uv = Fx.Cell(Fx.Halo), along = true, dir = a - b });
                        }
                        else layer.Add(new Fx.Q { p = p.transform.position, w = w * 1.2f, h = w * 1.2f, uv = Fx.Cell(Fx.Halo) });
                    }
                }
            xEnemy.End(cam, fade); xRisen.End(cam, fade); xDead.End(cam, fade * 0.8f);

            // danger rings
            foreach (var r in rings) r.Begin();
            for (int i = 0; i < threats.Count; i++)
            {
                var p = threats[i]; float d = Vector3.Distance(p, ct.position);
                float period = Mathf.Lerp(0.35f, 1.2f, Mathf.Clamp01(d / 25f));
                float k = Mathf.Repeat(now / period + i * 0.37f, 1f);
                float size = Mathf.Lerp(0.3f, 1.9f, k) * Mathf.Clamp(d / 6f, 0.6f, 2.5f);
                rings[Mathf.Min(2, (int)(k * 3f))].Add(new Fx.Q { p = p, w = size, h = size, uv = Fx.Cell(Fx.Ring) });
            }
            foreach (var r in rings) r.End(cam, fade);
        }

        static float Width(RagdollPart.Type t)
        {
            if ((t & RagdollPart.Type.Head) != 0) return 0.34f;
            if ((t & RagdollPart.Type.Torso) != 0) return 0.46f;
            if ((t & (RagdollPart.Type.LeftLeg | RagdollPart.Type.RightLeg)) != 0) return 0.24f;
            return 0.2f;
        }

        internal static void Clear() { active = false; fade = 0f; }
    }
}
