// Rage Engine 0.93 - chunks. Any hard interaction can tear a piece out of him: a heavy punch or kick, a blunt weapon,
// being slammed into a wall or the floor, or you grabbing him and yanking your hand away. The piece is cut out of his
// own mesh (his skin and clothes on the outside, raw muscle underneath, torn sides), the hole it leaves is an open
// wound, and the piece is a real object: it hangs off by tendons or drops, and you can pick it up and throw it.
// A chunk is never what kills him: it hurts and bleeds, nothing more. Capped per man and overall so it stays light.
using System.Collections.Generic;
using ThunderRoad;
using UnityEngine;

namespace RageEngine
{
    public sealed partial class RageEngineScript
    {
        [ModOptionCategory("Gore", 2), ModOptionOrder(1)]
        [ModOption("Chunks", "Hard hits, slams and yanks can tear chunks out of a man. A chunk alone never kills.", defaultValueIndex = 1)]
        public static bool chunks93 = true;

        const int MaxChunksPerMan93 = 10;
        static readonly List<GameObject> chunks93Live = new List<GameObject>();

        /// force: 0..1 how hard. Returns the piece (or null).
        GameObject TryChunk93(NpcState s, RagdollPart part, Vector3 point, Vector3 dir, float force, string cause, bool sure = false)
        {
            if (!chunks93 || ExternalGore || s == null || part == null) return null;
            var c = s.creature; if (c == null || (Tank(s) && !sure)) return null;
            float now = Time.time;
            if (now < s.nextChunk93 || s.chunkCount93 >= MaxChunksPerMan93) return null;
            if (!sure && Random.value > Mathf.Clamp01(force) * 0.85f) return null;
            if (dir.sqrMagnitude < 1e-4f) dir = (part.transform.position - point).normalized;
            if (!SkinPaint.SurfaceAt(c, point, dir, out var pos, out var nrm, out bool cloth)) { pos = point; nrm = -dir; }
            float r = Mathf.Lerp(0.018f, 0.04f, Mathf.Clamp01(force)) * Random.Range(0.85f, 1.15f);
            bool head = Has(part.type, RagdollPart.Type.Head | RagdollPart.Type.Neck);
            if (head) r *= 0.75f;
            // a gouge, not a tunnel: in along the surface normal, a few centimetres
            HeadDeform.WantPiece = true;
            int cut = HeadDeform.Hole(c, pos + nrm * 0.004f, -nrm, r, head ? 0.02f : 0.035f);
            var piece = HeadDeform.LastPiece; HeadDeform.LastPiece = null;
            if (cut <= 0) return null;
            s.nextChunk93 = now + 0.35f; s.chunkCount93++;
            float lip = Mathf.Clamp(Mathf.Max(r * 1.5f, HeadDeform.LastHoleReach * 1.15f), 0f, 0.06f);
            WoundPlug92(s, part, pos, nrm, lip, true, head ? 0.02f : 0.035f);
            Stamp(c, pos, r * 2.4f, "torn_flesh", 1f);
            if (cloth) Stamp(c, pos, r * 2f, "bullet_cloth", 1f, true);
            { if (On("bleed")) try { AddBleed62(s, part, pos, 0.12f + 0.15f * force, false); } catch (System.Exception __ge) { Fail42("bleed", __ge); } }
            for (int i = 0; i < 2; i++) { if (On("blood")) try { RageEngineScript.Blood(part.transform); } catch (System.Exception __ge) { Fail42("blood", __ge); } }
            Sfx.Play("NRE_GoreTear", part.transform, Mathf.Lerp(0.6f, 1f, force)); Sfx.Play("NRE_Squelch", part.transform, 0.7f, Random.Range(0.85f, 1.05f));
            if (!c.isKilled) { s.pain = Mathf.Min(1f, s.pain + 0.4f); Scream(s, false); StartClutch(s, part, pos, null, false, false); if (s.clutching) s.clutchUntil = now + Random.Range(1.2f, 2.5f); }
            // what was under the hole shows (a deep gouge in the belly can show what's in there)
            if (Has(part.type, RagdollPart.Type.Torso)) { if (On("anatomy.open")) try { Open78(s, pos, r, -nrm, 0f); } catch (System.Exception __ge) { Fail42("anatomy.open", __ge); } }
            GameObject go = null;
            if (piece != null) { if (On("chunk.piece")) try { go = TornPiece74(s, part, piece, pos, nrm, (dir + nrm).normalized, Mathf.Lerp(0.008f, 0.018f, force), sure ? 0f : 0.45f); } catch (System.Exception __ge) { Fail42("chunk.piece", __ge); } }
            if (go != null)
            {
                go.name = "RageEngine_Chunk";
                chunks93Live.Add(go);
                while (chunks93Live.Count > 0 && (chunks93Live.Count > PerfGorePieces || chunks93Live[0] == null)) { if (chunks93Live[0] != null) Object.Destroy(chunks93Live[0]); chunks93Live.RemoveAt(0); }
            }
            Log($"{WhoIs(s)}: chunk torn out of the {part.type} ({cause})");
            RageMoment("chunk");
            return go;
        }

        // ------------------------------------------------------------------ the hits that do it
        /// From Combat25Hit: punches, kicks, blunt weapons. (Blades cut - they don't tear chunks.)
        void ChunkHit93(NpcState s, RagdollPart part, Vector3 point, Vector3 dir, float speed, bool fist, bool kick, float mass, DamageType dt)
        {
            if (dt != DamageType.Blunt) return;
            float f;
            if (fist) f = (speed - 6.5f) / 4f;                 // a hard punch
            else if (kick) f = (speed - 6f) / 4f;
            else f = (speed * Mathf.Clamp(mass, 0.5f, 6f) - 9f) / 14f;   // a mace or a hammer
            if (f <= 0f) return;
            TryChunk93(s, part, point, dir, Mathf.Clamp01(f), fist ? "punch" : kick ? "kick" : "blunt hit");
        }

        /// From HandleSlam: thrown or slammed into the world.
        void ChunkSlam93(NpcState s, RagdollPart part, Vector3 point, Vector3 dir, float slam)
        {
            if (slam < 3f) return;
            TryChunk93(s, part, point, dir, Mathf.Clamp01((slam - 3f) / 3f), "slammed");
        }

        // ------------------------------------------------------------------ tearing a piece off with your hand
        readonly float[] tearNext93 = new float[2];
        readonly float[] grabAt93 = new float[2];
        readonly HandleRagdoll[] grabWas93 = new HandleRagdoll[2];

        /// Every frame: you're holding part of him and yank your hand away hard - a piece of him comes away in it.
        void TickTear93()
        {
            if (!chunks93 || ExternalGore) return;
            var pc = Player.local != null ? Player.local.creature : null; if (pc == null) return;
            float now = Time.time;
            for (int k = 0; k < 2; k++)
            {
                var hand = k == 0 ? pc.handLeft : pc.handRight; if (hand == null) continue;
                var hr = hand.grabbedHandle as HandleRagdoll;
                if (hr != grabWas93[k]) { grabWas93[k] = hr; grabAt93[k] = now; }
                if (hr == null || hr.ragdollPart == null || hr.ragdollPart.ragdoll == null || now < tearNext93[k] || now - grabAt93[k] < 0.25f) continue;
                var c = hr.ragdollPart.ragdoll.creature; if (c == null || c.isPlayer || !TryGet(c, out var s)) continue;
                var part = hr.ragdollPart;
                if (hand.physicBody == null || part.physicBody == null) continue;
                Vector3 rel = hand.physicBody.velocity - part.physicBody.velocity;
                Vector3 away = hand.transform.position - part.transform.position;
                if (rel.magnitude < 3.8f || Vector3.Dot(rel.normalized, away.normalized) < 0.5f) continue;
                tearNext93[k] = now + 1f;
                Vector3 at = hand.grip != null ? hand.grip.position : hand.transform.position;
                var held = hand; var hk = k;
                GameObject go = null;
                { if (On("tear93")) try { go = TryChunk93(s, part, at, (part.transform.position - at).normalized, Mathf.Clamp01((rel.magnitude - 3.8f) / 3f) + 0.5f, "torn off by hand", true); } catch (System.Exception __ge) { Fail42("tear93", __ge); } }
                if (go == null) continue;
                Guard("ungrab", () => held.UnGrab(false));
                TakeInHand93(go, held, hk);
                if (breakHaptics) Haptics.Pulse(held.side, 1f, 2);
            }
        }

        /// The piece goes into your hand (held the way ripped organs are: let go of grip to throw it).
        void TakeInHand93(GameObject go, RagdollHand hand, int k)
        {
            if (go == null || hand == null || held49[k] != null) return;
            foreach (var j in go.GetComponents<Joint>()) Object.Destroy(j);
            var rb = go.GetComponent<Rigidbody>(); if (rb != null) rb.isKinematic = true;
            foreach (var col in go.GetComponentsInChildren<Collider>()) col.enabled = false;
            go.transform.position = hand.grip != null ? hand.grip.position : hand.transform.position;
            go.transform.SetParent(hand.transform, true);
            held49[k] = new Held49 { go = go, hand = hand, at = Time.time, torn = true, name = "chunk", p = go.transform.position };
        }

        /// 0.93: an empty hand closing on a loose piece (a chunk, an organ, a torn-off bit) picks it up.
        bool PickUpPiece93(RagdollHand hand, int k, Vector3 palm)
        {
            GameObject best = null; float bd = 0.09f * 0.09f;
            void Look(List<GameObject> list) { foreach (var g in list) { if (g == null || g.GetComponent<Rigidbody>() == null) continue; var col = g.GetComponent<Collider>(); Vector3 cp = col != null ? col.ClosestPoint(palm) : g.transform.position; float d = (cp - palm).sqrMagnitude; if (d < bd) { bd = d; best = g; } } }
            Look(chunks93Live); Look(goreModels); Look(loose78);
            if (best == null) return false;
            TakeInHand93(best, hand, k);
            Sfx.Play("NRE_Squelch", best.transform, 0.5f, 1.1f);
            return true;
        }
    }
}
