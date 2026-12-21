// Rage Engine 0.92 - bullet holes, done properly.
//   ENTRY   a small round hole sitting ON his skin (or his shirt): a raised, abraded lip around a wet, dark-red opening
//           that goes black in the middle, painted over a fresh entry-wound mark (abrasion ring, bruise, sometimes powder
//           tattooing and a trickle of blood). Small rounds don't cut his mesh at all - nothing can tear or stretch.
//   EXIT /  the mesh really opens, and a torn tunnel of meat sits in the opening (lip over the cut edge, wet walls going
//   BIG     down to a dark bottom), with a stellate exit tear painted round it, strands and a blood spray.
// Every plug is a small separate model parented to the body part, so it moves with him and is cleaned up with him.
using System.Collections.Generic;
using ThunderRoad;
using UnityEngine;
using Random = UnityEngine.Random;

namespace RageEngine
{
    public sealed partial class RageEngineScript
    {
        static readonly Mesh[] plugClosed92 = new Mesh[4], plugOpen92 = new Mesh[4];

        /// A wound plug: rings from the outer lip (tucked just under the surface) in to the middle. +Z is out of his body.
        static Mesh Plug92(bool open, int variant)
        {
            var cache = open ? plugOpen92 : plugClosed92;
            variant = Mathf.Abs(variant) % cache.Length;
            if (cache[variant] != null) return cache[variant];
            var rnd = new System.Random(variant * 31 + (open ? 7 : 3));
            // radius and height of each ring (in units of the hole's radius)
            float[] rr = open ? new[] { 1.0f, 0.86f, 0.7f, 0.55f, 0.48f, 0.4f, 0.28f, 0.12f, 0f }
                              : new[] { 1.0f, 0.84f, 0.66f, 0.5f, 0.36f, 0.2f, 0f };
            float[] zz = open ? new[] { -0.12f, 0.1f, 0.05f, -0.25f, -0.7f, -1.2f, -1.6f, -1.85f, -1.9f }
                              : new[] { -0.12f, 0.12f, 0.08f, 0.04f, 0.025f, 0.02f, 0.02f };
            const int seg = 20;
            float[] wob = new float[seg];
            for (int k = 0; k < seg; k++) wob[k] = 1f + (float)(rnd.NextDouble() - 0.5) * 0.22f;
            var V = new List<Vector3>(); var UV = new List<Vector2>(); var T = new List<int>();
            for (int j = 0; j < rr.Length; j++)
                for (int k = 0; k <= seg; k++)
                {
                    int kk = k % seg;
                    float th = Mathf.PI * 2f * k / seg;
                    float w = j <= 1 ? wob[kk] * (1f + (float)(rnd.NextDouble() - 0.5) * 0.08f) : Mathf.Lerp(wob[kk], 1f, 0.6f);
                    float r = rr[j] * w;
                    V.Add(new Vector3(Mathf.Cos(th) * r, Mathf.Sin(th) * r, zz[j]));
                    UV.Add(new Vector2((float)k / seg, (float)j / (rr.Length - 1)));
                }
            int row = seg + 1;
            for (int j = 0; j < rr.Length - 1; j++)
                for (int k = 0; k < seg; k++)
                {
                    int a = j * row + k, b = a + row;
                    T.AddRange(new[] { a, a + 1, b, a + 1, b + 1, b });
                    if (open && j >= 2) T.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });     // tunnel walls seen from any side
                }
            var m = new Mesh { name = open ? "RageEngine_WoundOpen" : "RageEngine_WoundEntry" };
            m.SetVertices(V); m.SetUVs(0, UV); m.SetTriangles(T, 0); m.RecalculateNormals(); m.RecalculateBounds();
            return cache[variant] = m;
        }

        /// Puts a wound plug on him at `at`, facing `normal` (out of his body), `radius` metres across the lip.
        GameObject WoundPlug92(NpcState s, RagdollPart part, Vector3 at, Vector3 normal, float radius, bool open, float depth = 0f)
        {
            if (part == null || part.transform == null) return null;
            if (s.boneMeshes.Count > 160) return null;                                             // keep it light
            var rot = Quaternion.FromToRotation(Vector3.forward, normal) * Quaternion.AngleAxis(Random.Range(0f, 360f), Vector3.forward);
            float zs = open ? Mathf.Max(radius, depth > 0f ? depth / 1.9f : radius) : radius;
            var go = Piece71(part, Plug92(open, Random.Range(0, 4)), organMat44("RE_Wound92"), at + normal * 0.0012f, rot, new Vector3(radius, radius, zs), s);
            if (go != null) go.name = open ? "RageEngine_WoundOpen" : "RageEngine_WoundEntry";
            return go;
        }

        /// From Hole69 (and head chunks): the whole bullet wound.
        void BulletHole92(NpcState s, RagdollPart part, Vector3 entry, Vector3 dir, Vector3 exit, bool through, bool big)
        {
            var c = s.creature;
            // ---- the way in
            bool onSkin = SkinPaint.SurfaceAt(c, entry, dir, out var ePos, out var eN, out bool eCloth);
            if (!onSkin) { ePos = entry; Vector3 o = entry - part.transform.position; eN = o.sqrMagnitude > 1e-6f ? o.normalized : -dir; }
            float rin = big ? Random.Range(0.011f, 0.015f) : Random.Range(0.0065f, 0.0085f);
            int cutIn = 0;
            if (big) cutIn = HeadDeform.Hole(c, ePos, dir, rin * 0.9f, 0.1f);                      // a big round really opens him
            WoundPlug92(s, part, ePos, eN, cutIn > 0 ? Mathf.Clamp(Mathf.Max(rin * 1.9f, HeadDeform.LastHoleReach * 1.15f), 0f, 0.05f) : rin, cutIn > 0, 0.05f);
            Stamp(c, ePos, rin * 4.2f, "gunshot_entry", 1f);
            if (eCloth) Stamp(c, ePos, rin * 3f, "bullet_cloth", 1f, true);
            // ---- the way out
            if (through)
            {
                bool outOn = SkinPaint.SurfaceAt(c, exit, -dir, out var xPos, out var xN, out bool xCloth);
                if (!outOn) { xPos = exit; Vector3 o = exit - part.transform.position; xN = o.sqrMagnitude > 1e-6f ? o.normalized : dir; }
                float rout = big ? Random.Range(0.022f, 0.032f) : Random.Range(0.012f, 0.017f);
                int cutOut = HeadDeform.Hole(c, xPos + dir * 0.004f, -dir, rout * 0.85f, 0.09f);
                // the cut follows his triangles, so the lip is made big enough to cover its edge
                WoundPlug92(s, part, xPos, xN, cutOut > 0 ? Mathf.Clamp(Mathf.Max(rout * 1.7f, HeadDeform.LastHoleReach * 1.15f), 0f, 0.065f) : rout, cutOut > 0, Vector3.Distance(entry, exit) * 0.4f + 0.03f);
                Stamp(c, xPos, rout * 3.4f, "gunshot_exit", 1f);
                if (xCloth) Stamp(c, xPos, rout * 2.5f, "bullet_cloth", 1f, true);
                if (cutOut > 0)
                {
                    { if (On("anatomy.open")) try { Open78(s, xPos, rout, -dir, 0f); } catch (System.Exception __ge) { Fail42("anatomy.open", __ge); } }
                    if (big && Has(part.type, RagdollPart.Type.Torso)) { if (On("anatomy.spill")) try { Spill78(s, xPos, rout, xN); } catch (System.Exception __ge) { Fail42("anatomy.spill", __ge); } }
                    { if (On("hole.fibres")) try { for (int i = 0; i < Random.Range(2, 4); i++) Fibre71(part, xPos + Random.insideUnitSphere * rout * 0.5f, part, xPos + xN * 0.01f + Random.insideUnitSphere * rout * 0.5f, 0.0012f, s, 0.05f); } catch (System.Exception __ge) { Fail42("hole.fibres", __ge); } }
                }
            }
            Log($"{WhoIs(s)}: bullet wound ({(big ? "big" : "small")}{(through ? ", in and out" : "")}{(cutIn > 0 ? ", opened" : "")})");
        }
    }
}
