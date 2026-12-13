// Rage Engine 0.69 (TEST) - real holes. A bullet takes the skin and clothes out along its path, so you can see into
// (and, through and through, right through) him. Inside the hole is a tunnel of torn flesh so it isn't empty.
// Gore tab -> "Real bullet holes (test)". Off by default while it's being tested.
using System.Collections.Generic;
using ThunderRoad;
using UnityEngine;
using Random = UnityEngine.Random;

namespace RageEngine
{
    public sealed partial class RageEngineScript
    {
        [ModOptionCategory("Gore", 1), ModOptionOrder(33)]
        [ModOption("Real bullet holes", "Bullets cut real holes in the body's skin and clothes, with torn flesh inside - a through-and-through shot leaves a hole you can see through. May cost frame rate on big fights.", defaultValueIndex = 1)]
        public static bool holes69 = true;

        static Mesh tunnel69;
        static Mesh Tunnel69()
        {
            if (tunnel69 != null) return tunnel69;
            const int seg = 10, rings = 6;
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            for (int j = 0; j <= rings; j++)
                for (int k = 0; k <= seg; k++)
                {
                    float th = Mathf.PI * 2f * k / seg, z = (float)j / rings;
                    float wob = 1f + 0.18f * Mathf.Sin(th * 3f + j * 1.7f);
                    v.Add(new Vector3(Mathf.Cos(th) * wob, Mathf.Sin(th) * wob, z)); uv.Add(new Vector2((float)k / seg, z * 2f));
                }
            for (int j = 0; j < rings; j++)
                for (int k = 0; k < seg; k++)
                {
                    int a = j * (seg + 1) + k, b = a + seg + 1;
                    t.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1, a, a + 1, b, a + 1, b + 1, b });     // both sides
                }
            tunnel69 = new Mesh { name = "RageEngine_WoundTunnel" };
            tunnel69.SetVertices(v); tunnel69.SetUVs(0, uv); tunnel69.SetTriangles(t, 0); tunnel69.RecalculateNormals(); tunnel69.RecalculateBounds();
            return tunnel69;
        }

        static Mesh bowl71;
        /// A torn-meat crater: a ragged, lumpy bowl (open side out) that fills a hole so you see flesh, not a void.
        static Mesh Bowl71()
        {
            if (bowl71 != null) return bowl71;
            const int seg = 14, rings = 6;
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            for (int j = 0; j <= rings; j++)
                for (int k = 0; k <= seg; k++)
                {
                    float th = Mathf.PI * 2f * k / seg, ph = Mathf.PI * 0.5f * j / rings;          // 0 = centre (deepest), rings = rim
                    float lump = 1f + 0.22f * Mathf.Sin(th * 5f + j * 2.3f) * Mathf.Sin(j * 1.7f + th * 2f);
                    float rr = Mathf.Sin(ph) * lump, z = -Mathf.Cos(ph) * 0.8f * lump;
                    if (j == rings) rr *= 1f + 0.18f * Mathf.Sin(th * 7f);                            // ragged rim
                    v.Add(new Vector3(Mathf.Cos(th) * rr, Mathf.Sin(th) * rr, z));
                    uv.Add(new Vector2(0.5f + Mathf.Cos(th) * rr * 0.45f, 0.4f + Mathf.Sin(th) * rr * 0.35f));
                }
            for (int j = 0; j < rings; j++)
                for (int k = 0; k < seg; k++)
                {
                    int a0 = j * (seg + 1) + k, b0 = a0 + seg + 1;
                    t.AddRange(new[] { a0, b0, a0 + 1, a0 + 1, b0, b0 + 1, a0, a0 + 1, b0, a0 + 1, b0 + 1, b0 });
                }
            bowl71 = new Mesh { name = "RageEngine_WoundBowl" };
            bowl71.SetVertices(v); bowl71.SetUVs(0, uv); bowl71.SetTriangles(t, 0); bowl71.RecalculateNormals(); bowl71.RecalculateBounds();
            return bowl71;
        }

        GameObject Piece71(RagdollPart part, Mesh mesh, string mat, Vector3 at, Quaternion rot, Vector3 scale, NpcState s) => Piece71(part, mesh, organMat44(mat), at, rot, scale, s);
        GameObject Piece71(RagdollPart part, Mesh mesh, Material mat, Vector3 at, Quaternion rot, Vector3 scale, NpcState s)
        {
            var go = new GameObject("RageEngine_WoundFlesh");
            go.transform.SetParent(part.transform, false);
            go.transform.SetPositionAndRotation(at, rot);
            Vector3 ls = part.transform.lossyScale; float inv = 1f / Mathf.Max(0.0001f, (ls.x + ls.y + ls.z) / 3f);
            go.transform.localScale = scale * inv;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            s.boneMeshes.Add(go);
            return go;
        }

        /// From BulletWound62.
        void Hole69(NpcState s, RagdollPart part, Vector3 entry, Vector3 dir, Vector3 exit, bool through, bool big)
        {
            if (!holes69 || ExternalGore || part == null) return;
            float radius = big ? Random.Range(0.045f, 0.06f) : Random.Range(0.02f, 0.028f);
            float len = through ? Vector3.Distance(entry, exit) + 0.06f : 0.1f;
            // 0.75: carved for real - a small crater going in, and a torn-out crater coming out
            Vector3 cen = part.transform.position;
            Vector3 outIn = (entry - cen).sqrMagnitude > 1e-6f ? (entry - cen).normalized : -dir;
            bool carved = Carve75(s, part, entry, outIn, -dir, big ? Random.Range(0.022f, 0.03f) : Random.Range(0.012f, 0.016f), 0.55f, 0f);
            if (through)
            {
                Vector3 outEx = (exit - cen).sqrMagnitude > 1e-6f ? (exit - cen).normalized : dir;
                bool carvedEx = Carve75(s, part, exit, outEx, dir, big ? Random.Range(0.04f, 0.055f) : Random.Range(0.022f, 0.032f), 0.4f, big ? 0.5f : 0.25f);
                carved |= carvedEx;
            }
            if (carved) { Log($"{WhoIs(s)}: bullet carved{(through ? " in and out" : "")}"); return; }
            // 0.78: a neat hole going in, a torn one coming out - and inside, his own meat, organs and bone
            float rin = big ? Random.Range(0.016f, 0.022f) : Random.Range(0.009f, 0.013f);
            float rout = big ? Random.Range(0.04f, 0.055f) : Random.Range(0.02f, 0.028f);
            int n = HeadDeform.Hole(s.creature, entry, dir, rin, len);
            if (through) n += HeadDeform.Hole(s.creature, exit - dir * 0.035f, dir, rout, 0.09f);
            if (n == 0) return;
            { if (On("anatomy.open")) try { Open78(s, entry, rin, dir, through ? Vector3.Distance(entry, exit) : 0.12f); } catch (System.Exception __ge) { Fail42("anatomy.open", __ge); } }
            if (through) { if (On("anatomy.open")) try { Open78(s, exit, rout, -dir, 0f); } catch (System.Exception __ge) { Fail42("anatomy.open", __ge); } }
            if (through && big && Has(part.type, RagdollPart.Type.Torso))
            {
                Vector3 outEx = (exit - cen).sqrMagnitude > 1e-6f ? (exit - cen).normalized : dir;
                { if (On("anatomy.spill")) try { Spill78(s, exit, rout, outEx); } catch (System.Exception __ge) { Fail42("anatomy.spill", __ge); } }
            }
            if (through) { if (On("hole.fibres")) try { for (int i = 0; i < Random.Range(1, 3); i++) Fibre71(part, exit + Random.insideUnitSphere * rout * 0.5f, part, exit + Random.insideUnitSphere * rout * 0.5f, 0.0013f, s, 0.06f); } catch (System.Exception __ge) { Fail42("hole.fibres", __ge); } }
            Log($"{WhoIs(s)}: real hole cut ({n} mesh{(n == 1 ? "" : "es")}{(through ? ", straight through" : "")})");
        }
    }
}
