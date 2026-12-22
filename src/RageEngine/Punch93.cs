// Rage Engine 0.93 - the punch-through, for real: the fist tears a real hole in his skin (the mesh is cut, not painted),
// the wound is an open cavity you can see into, his organs show inside it, and what your fist went through - his heart,
// a lung, his stomach - comes out in your hand when you pull your arm back. The hole stays open on the body.
using ThunderRoad;
using UnityEngine;

namespace RageEngine
{
    public sealed partial class RageEngineScript
    {
        void PunchHole93(NpcState s, Impale49 im, RagdollPart chest, Vector3 point, Vector3 dir, float speed)
        {
            var c = s.creature;
            if (!SkinPaint.SurfaceAt(c, point, dir, out var pos, out var nrm, out bool cloth)) { pos = point; nrm = -dir; }
            float r = Mathf.Clamp(0.04f + (speed - punchThroughSpeed) * 0.004f, 0.04f, 0.06f);   // about a fist
            int cut = HeadDeform.Hole(c, pos, dir, r, 0.16f);
            float lip = cut > 0 ? Mathf.Clamp(Mathf.Max(r * 1.6f, HeadDeform.LastHoleReach * 1.15f), 0f, 0.09f) : r * 1.3f;
            WoundPlug92(s, chest, pos, nrm, lip, true, 0.14f);
            Stamp(c, pos, r * 2.6f, "torn_flesh", 1f);
            if (cloth) Stamp(c, pos, r * 2.2f, "bullet_cloth", 1f, true);
            // what's inside shows through the hole, and the hole stays reachable for your other hand
            { if (On("anatomy.open")) try { Open78(s, pos, r * 1.4f, dir, 0.18f); } catch (System.Exception __ge) { Fail42("anatomy.open", __ge); } }
            AddWound49(c, chest, pos);
            // what the fist went through: the first organ along its path
            string organ = null;
            for (float d = 0.05f; d <= 0.15f && organ == null; d += 0.025f)
                organ = OrganAt49(c, chest, pos + dir * d, Region49(c, chest, pos), true);
            im.organ93 = organ;
            if (organ != null) { if (On("organs93")) try { OrganHit93(s, organ, "punched through"); } catch (System.Exception __ge) { Fail42("organs93", __ge); } }
            // a big enough punch comes out of his back
            if (speed > punchThroughSpeed + 2.5f && SkinPaint.SurfaceAt(c, pos + dir * 0.45f, -dir, out var bpos, out var bn, out _))
            {
                int bc = HeadDeform.Hole(c, bpos, -dir, r * 0.9f, 0.12f);
                WoundPlug92(s, chest, bpos, bn, bc > 0 ? Mathf.Clamp(HeadDeform.LastHoleReach * 1.15f, r, 0.09f) : r, bc > 0, 0.14f);
                Stamp(c, bpos, r * 2.8f, "torn_flesh", 1f);
            }
            Log($"{WhoIs(s)}: fist through the chest ({(cut > 0 ? "opened" : "no cut")}{(organ != null ? ", through his " + organ.Replace("RE_Organ_", "").ToLower() : "")})");
        }

        /// Pulling your arm back out: the organ your fist went through comes with it, in your grip.
        void PullOut93(Impale49 im, Vector3 front, Vector3 n)
        {
            if (im.organ93 == null || im.hand == null) return;
            var go = Organ49(im.organ93, im.hand.transform.position, n, im.c, 0f);
            if (go != null)
            {
                var rb = go.GetComponent<Rigidbody>(); if (rb != null) rb.isKinematic = true;
                foreach (var col in go.GetComponentsInChildren<Collider>()) col.enabled = false;
                go.transform.SetParent(im.hand.transform, true);
                int k = im.hand.side == Side.Left ? 0 : 1;
                if (held49[k] == null) held49[k] = new Held49 { go = go, hand = im.hand, at = Time.time, torn = true, name = im.organ93, p = front };
            }
            if (im.s != null) { if (On("organs93")) try { OrganLost93(im.s, im.organ93, "torn out by your fist"); } catch (System.Exception __ge) { Fail42("organs93", __ge); } }
        }
    }
}
