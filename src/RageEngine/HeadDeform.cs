// Rage Engine 0.15 - skull crushing by real mesh deformation. 0.10-0.14 squashed the head's bone scale, which
// deformed the whole head and could stick on a re-used (pooled) NPC. Now the NPC gets its own copy of its skinned
// mesh, and only the vertices skinned to the head are pushed in around the impact - a dent shaped by the blow, with
// a jagged rim - while skull chunks and gore fly out. The original mesh is always put back when the NPC despawns.
using System.Collections.Generic;
using ThunderRoad;
using UnityEngine;

namespace RageEngine
{
    internal static class HeadDeform
    {
        sealed class Swap { public SkinnedMeshRenderer r; public Mesh original, copy; public bool[] gone; public Vector3[] rest; public List<Material> capMats; public Material[] origMats; public int skin; public float lastCap = -10f; }
        static readonly Dictionary<Creature, List<Swap>> swaps = new Dictionary<Creature, List<Swap>>();
        static bool loggedUnreadable;

        /// Caves the head in around point. dir = direction of the blow (into the head). radius/depth in metres.
        /// Returns how many renderers were deformed.
        public static bool Block;                                                                     // 0.62: set while a bullet hit is being handled - bullets don't dent
        public static int Dent(Creature c, Transform headBone, Vector3 point, Vector3 dir, float radius, float depth)
        {
            if (c == null || headBone == null || Block || !RageEngineScript.headCrush) return 0;
            int done = 0;
            if (!swaps.TryGetValue(c, out var list)) { list = new List<Swap>(); swaps[c] = list; }
            foreach (var r in c.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (r == null || r.sharedMesh == null) continue;
                var bones = r.bones;
                int hi = -1;
                for (int i = 0; i < bones.Length; i++) if (bones[i] == headBone) { hi = i; break; }
                if (hi < 0) continue;
                var swap = list.Find(x => x.r == r);
                Mesh src = swap != null ? swap.copy : r.sharedMesh;
                if (!src.isReadable)
                {
                    if (!loggedUnreadable) { loggedUnreadable = true; RageEngineScript.Log($"head mesh {src.name} is not readable - dent skipped (chunks only)"); }
                    continue;
                }
                var bw = src.boneWeights;
                var bind = src.bindposes;
                if (bw == null || bw.Length != src.vertexCount || hi >= bind.Length) continue;

                // world -> head bone local -> mesh (bind) space
                Matrix4x4 toMesh = bind[hi].inverse * headBone.worldToLocalMatrix;
                Vector3 p = toMesh.MultiplyPoint3x4(point);
                Vector3 d = toMesh.MultiplyVector(dir);
                float scale = d.magnitude;                                      // world metres -> mesh units
                if (scale < 1e-6f) continue;
                d /= scale;
                float rad = radius * scale, dep = depth * scale;

                if (swap == null)
                {
                    var copy = Object.Instantiate(r.sharedMesh);
                    copy.name = r.sharedMesh.name + "_RageEngineCrushed";
                    swap = new Swap { r = r, original = r.sharedMesh, copy = copy };
                    list.Add(swap);
                    src = copy;
                }
                var v = src.vertices;
                // 0.82: never cave in further than a skull really goes - piled-up dents used to push the face out through
                // the back of the head and turn it inside out
                if (swap.rest == null || swap.rest.Length != v.Length) swap.rest = swap.original != null && swap.original.vertexCount == v.Length ? swap.original.vertices : (Vector3[])v.Clone();
                float capM = 0.032f * scale;
                int moved = 0;
                for (int i = 0; i < v.Length; i++)
                {
                    float w = HeadWeight(bw[i], hi);
                    if (w < 0.2f) continue;
                    float dist = Vector3.Distance(v[i], p);
                    if (dist > rad) continue;
                    float f = 1f - dist / rad;
                    f = f * f * (3f - 2f * f);                                  // smooth bowl
                    // jagged rim: broken skull plates don't cave smoothly
                    float jag = 0.75f + 0.5f * Mathf.PerlinNoise(v[i].x * 90f / scale, v[i].z * 90f / scale);
                    v[i] += d * (dep * f * jag * w);
                    Vector3 off = v[i] - swap.rest[i];
                    if (off.sqrMagnitude > capM * capM) v[i] = swap.rest[i] + off.normalized * capM;
                    moved++;
                }
                if (moved == 0) continue;
                src.vertices = v;
                src.RecalculateNormals();
                src.RecalculateBounds();
                r.sharedMesh = src;
                done++;
            }
            return done;
        }

        /// 0.69 (test): punches a real hole through the body's skin and clothes along a bullet's path - the triangles
        /// the bullet passes through are taken out of his own copy of the mesh. Returns how many renderers were cut.
        /// 0.92: the furthest the last Hole() cut reached from the bullet's line (metres).
        public static float LastHoleReach;
        /// 0.93: set before Hole() to get the skin it cut out back in LastPiece (a torn-off chunk of him).
        public static bool WantPiece;
        public static int Hole(Creature c, Vector3 entry, Vector3 dir, float radius, float length)
        {
            LastHoleReach = 0f;
            bool want = WantPiece; WantPiece = false; LastPiece = null;
            var piece = want ? new Piece() : null;
            if (c == null) return 0;
            int done = 0;
            if (!swaps.TryGetValue(c, out var list)) { list = new List<Swap>(); swaps[c] = list; }
            Vector3 a = entry - dir * 0.05f, b = entry + dir * length;
            var baked = new Mesh();
            foreach (var r in c.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (r == null || r.sharedMesh == null || !r.enabled) continue;
                var swap = list.Find(x => x.r == r);
                Mesh src = swap != null ? swap.copy : r.sharedMesh;
                if (!src.isReadable) { if (!loggedUnreadable) { loggedUnreadable = true; RageEngineScript.Log($"mesh {src.name} is not readable - no hole"); } continue; }
                if (!r.bounds.Intersects(new Bounds((a + b) * 0.5f, new Vector3(Mathf.Abs(b.x - a.x), Mathf.Abs(b.y - a.y), Mathf.Abs(b.z - a.z)) + Vector3.one * radius * 2f))) continue;
                r.BakeMesh(baked, true);
                var bv = baked.vertices;
                if (bv.Length != src.vertexCount) continue;
                var m = r.transform.localToWorldMatrix;
                Vector3 ab = b - a; float abl = ab.sqrMagnitude;
                var hit = new bool[bv.Length]; int nh = 0;
                var wv = new Vector3[bv.Length]; var near = new bool[bv.Length]; int nn = 0;
                float r2 = radius * radius, near2 = Mathf.Max(radius * 3f, 0.045f); near2 *= near2;
                for (int i = 0; i < bv.Length; i++)
                {
                    Vector3 w = wv[i] = m.MultiplyPoint3x4(bv[i]);
                    float t = Mathf.Clamp01(Vector3.Dot(w - a, ab) / abl);
                    // ragged edge: the radius wobbles around the hole
                    float rr = r2 * (0.75f + 0.5f * Mathf.PerlinNoise(w.x * 140f, w.z * 140f + w.y * 70f));
                    float d2 = (a + ab * t - w).sqrMagnitude;
                    if (d2 < rr) { hit[i] = true; nh++; }
                    if (d2 < near2) { near[i] = true; nn++; }
                }
                if (nh == 0 && nn == 0) continue;
                if (swap == null)
                {
                    var copy = Object.Instantiate(r.sharedMesh);
                    copy.name = r.sharedMesh.name + "_RageEngineHoles";
                    swap = new Swap { r = r, original = r.sharedMesh, copy = copy };
                    list.Add(swap);
                    src = copy;
                }
                int cut = 0;
                var goneTris = new List<int>();
                int capSubs = CapSubCount(swap);
                Vector2[] pUv = want ? src.uv : null; var pMats = want ? r.sharedMaterials : null; var pMap = want ? new Dictionary<int, int>() : null;
                for (int sm = 0; sm < src.subMeshCount - capSubs; sm++)
                {
                    var tris = src.GetTriangles(sm);
                    var keep = new List<int>(tris.Length);
                    List<int> pt = null;
                    void Take(int k0) {
                        if (!want) return;
                        if (pt == null) { pt = new List<int>(); piece.tris.Add(pt); piece.mats.Add(sm < pMats.Length ? pMats[sm] : pMats.Length > 0 ? pMats[0] : null); }
                        for (int q = 0; q < 3; q++) { int vi = tris[k0 + q]; if (!pMap.TryGetValue(vi, out int ni)) { ni = piece.v.Count; pMap[vi] = ni; piece.v.Add(wv[vi]); piece.uv.Add(pUv != null && vi < pUv.Length ? pUv[vi] : Vector2.zero); } pt.Add(ni); }
                    }
                    for (int k = 0; k + 2 < tris.Length; k += 3)
                    {
                        int h = (hit[tris[k]] ? 1 : 0) + (hit[tris[k + 1]] ? 1 : 0) + (hit[tris[k + 2]] ? 1 : 0);
                        if (h >= 2) { cut++; goneTris.Add(tris[k]); goneTris.Add(tris[k + 1]); goneTris.Add(tris[k + 2]); Take(k); continue; }
                        // 0.83: small bullets - the triangle the bullet actually goes through always goes, however big
                        // it is (a pistol's hole used to be smaller than the mesh's triangles, so nothing was cut)
                        if ((near[tris[k]] || near[tris[k + 1]] || near[tris[k + 2]]) && SegTri(a, b, wv[tris[k]], wv[tris[k + 1]], wv[tris[k + 2]])) { cut++; goneTris.Add(tris[k]); goneTris.Add(tris[k + 1]); goneTris.Add(tris[k + 2]); Take(k); continue; }
                        keep.Add(tris[k]); keep.Add(tris[k + 1]); keep.Add(tris[k + 2]);
                    }
                    if (keep.Count != tris.Length) src.SetTriangles(keep, sm, false);
                }
                if (cut == 0) continue;
                // 0.92: how far out the cut actually reaches (it follows his triangles) - the wound plug's lip covers it
                foreach (int gi in goneTris) { Vector3 w = wv[gi]; float tt = Mathf.Clamp01(Vector3.Dot(w - a, ab) / abl); LastHoleReach = Mathf.Max(LastHoleReach, (a + ab * tt - w).magnitude); }
                // 0.92: no more mesh caps (their fan could stretch into a huge sheet) - Wound92 puts a wound plug in the hole
                r.sharedMesh = src;
                done++;
            }
            Object.Destroy(baked);
            if (want && piece.v.Count >= 3) LastPiece = piece;
            return done;
        }

        // ---------------------------------------------------------------- 0.84: closing holes
        internal static Material CapWall, CapBottom, CapSkull, CapBrain;

        static int CapSubCount(Swap sw) => sw != null && sw.capMats != null ? sw.capMats.Count : 0;

        static long EKey(int a, int b) => a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;



        /// 0.73: blows a chunk out of the head - every triangle of skin, scalp, hair and anything else skinned to the
        /// head inside a lumpy, ragged blob around centre is taken out of his own copy of the mesh. Repeated hits keep
        /// eating away at it. Returns how much of the head is gone in total (0..1).
        /// The bit that was torn out, in world space: skin/scalp/hair triangles with their own materials.
        public sealed class Piece { public List<Vector3> v = new List<Vector3>(); public List<Vector2> uv = new List<Vector2>(); public List<List<int>> tris = new List<List<int>>(); public List<Material> mats = new List<Material>(); }
        public static Piece LastPiece;

        public static float Chunk(Creature c, Transform headBone, Vector3 centre, float radius, int seed, out int cut)
        {
            cut = 0;
            var piece = new Piece(); LastPiece = null;
            if (c == null || headBone == null) return 0f;
            if (!swaps.TryGetValue(c, out var list)) { list = new List<Swap>(); swaps[c] = list; }
            int total = 0, gone = 0;
            var baked = new Mesh();
            float sx = seed * 0.37f, sy = seed * 0.71f;
            foreach (var r in c.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (r == null || r.sharedMesh == null) continue;
                var bones = r.bones; int hi = -1;
                for (int i = 0; i < bones.Length; i++) if (bones[i] == headBone) { hi = i; break; }
                if (hi < 0) continue;
                var swap = list.Find(x => x.r == r);
                Mesh src = swap != null ? swap.copy : r.sharedMesh;
                if (!src.isReadable) { if (!loggedUnreadable) { loggedUnreadable = true; RageEngineScript.Log($"head mesh {src.name} is not readable - no head chunks"); } continue; }
                var bw = src.boneWeights;
                if (bw == null || bw.Length != src.vertexCount) continue;
                bool[] hit = null; int nh = 0; Vector3[] worldV = null;
                if (r.enabled && r.bounds.Intersects(new Bounds(centre, Vector3.one * radius * 3f)))
                {
                    r.BakeMesh(baked, true);
                    var bv = baked.vertices;
                    if (bv.Length == src.vertexCount)
                    {
                        var m = r.transform.localToWorldMatrix;
                        worldV = new Vector3[bv.Length]; for (int i = 0; i < bv.Length; i++) worldV[i] = m.MultiplyPoint3x4(bv[i]);
                        hit = new bool[bv.Length];
                        for (int i = 0; i < bv.Length; i++)
                        {
                            if (HeadWeight(bw[i], hi) < 0.35f) continue;
                            Vector3 o = m.MultiplyPoint3x4(bv[i]) - centre; float d = o.magnitude;
                            if (d > radius * 1.35f) continue;
                            Vector3 n = d > 1e-5f ? o / d : Vector3.up;
                            // big lobes so it's a torn-out bite, not a circle, plus a fine ragged edge
                            float lobe = 0.7f + 0.5f * Mathf.PerlinNoise(sx + n.x * 2.3f + n.z * 1.1f, sy + n.y * 2.3f - n.x * 0.9f);
                            float rag = 0.88f + 0.24f * Mathf.PerlinNoise(o.x * 160f + sx, o.y * 160f + o.z * 90f);
                            if (d < radius * lobe * rag) { hit[i] = true; nh++; }
                        }
                    }
                }
                if (nh > 0 && swap == null)
                {
                    var copy = Object.Instantiate(r.sharedMesh);
                    copy.name = r.sharedMesh.name + "_RageEngineChunked";
                    swap = new Swap { r = r, original = r.sharedMesh, copy = copy };
                    list.Add(swap);
                    src = copy;
                }
                if (swap != null && swap.gone == null) swap.gone = new bool[src.vertexCount];
                if (nh > 0)
                {
                    int cr = 0;
                    var srcUv = src.uv; var mats = r.sharedMaterials; var remap = new Dictionary<int, int>();
                    var goneT = new List<int>(); int capN = CapSubCount(swap);
                    for (int sm = 0; sm < src.subMeshCount - capN; sm++)
                    {
                        var tris = src.GetTriangles(sm);
                        var keep = new List<int>(tris.Length);
                        List<int> pt = null;
                        for (int k = 0; k + 2 < tris.Length; k += 3)
                        {
                            if (hit[tris[k]] || hit[tris[k + 1]] || hit[tris[k + 2]])
                            {
                                cr++; goneT.Add(tris[k]); goneT.Add(tris[k + 1]); goneT.Add(tris[k + 2]);
                                if (pt == null) { pt = new List<int>(); piece.tris.Add(pt); piece.mats.Add(sm < mats.Length ? mats[sm] : mats.Length > 0 ? mats[0] : null); }
                                for (int q = 0; q < 3; q++)
                                {
                                    int vi = tris[k + q];
                                    if (!remap.TryGetValue(vi, out int ni)) { ni = piece.v.Count; remap[vi] = ni; piece.v.Add(worldV[vi]); piece.uv.Add(srcUv != null && vi < srcUv.Length ? srcUv[vi] : Vector2.zero); }
                                    pt.Add(ni);
                                }
                                continue;
                            }
                            keep.Add(tris[k]); keep.Add(tris[k + 1]); keep.Add(tris[k + 2]);
                        }
                        if (keep.Count != tris.Length) src.SetTriangles(keep, sm, false);
                    }
                    for (int i = 0; i < hit.Length; i++) if (hit[i]) swap.gone[i] = true;
                    if (cr > 0)
                    {
                        // 0.84: the bite is closed: broken skull round the inside, brain at the bottom
                        r.sharedMesh = src; cut += cr;
                    }
                }
                for (int i = 0; i < bw.Length; i++)
                {
                    if (HeadWeight(bw[i], hi) < 0.35f) continue;
                    total++;
                    if (swap != null && swap.gone != null && i < swap.gone.Length && swap.gone[i]) gone++;
                }
            }
            Object.Destroy(baked);
            if (piece.v.Count >= 3) LastPiece = piece;
            return total > 0 ? (float)gone / total : 0f;
        }

        /// Does the segment a-b pass through the triangle?
        static bool SegTri(Vector3 a, Vector3 b, Vector3 p0, Vector3 p1, Vector3 p2)
        {
            Vector3 d = b - a, e1 = p1 - p0, e2 = p2 - p0, h = Vector3.Cross(d, e2);
            float det = Vector3.Dot(e1, h); if (Mathf.Abs(det) < 1e-10f) return false;
            float f = 1f / det; Vector3 s = a - p0; float u = f * Vector3.Dot(s, h); if (u < 0f || u > 1f) return false;
            Vector3 q = Vector3.Cross(s, e1); float v = f * Vector3.Dot(d, q); if (v < 0f || u + v > 1f) return false;
            float t = f * Vector3.Dot(e2, q); return t >= 0f && t <= 1f;
        }

        static float HeadWeight(BoneWeight b, int hi)
        {
            float w = 0f;
            if (b.boneIndex0 == hi) w += b.weight0;
            if (b.boneIndex1 == hi) w += b.weight1;
            if (b.boneIndex2 == hi) w += b.weight2;
            if (b.boneIndex3 == hi) w += b.weight3;
            return w;
        }

        /// 0.78: the mesh he had before any damage.
        public static Mesh Original(Creature c, SkinnedMeshRenderer r)
        {
            if (swaps.TryGetValue(c, out var list)) { var sw = list.Find(x => x.r == r); if (sw != null) return sw.original; }
            return r.sharedMesh;
        }

        /// 0.75: his own editable copy of this renderer's mesh (made once, shared by every kind of damage).
        public static Mesh Editable(Creature c, SkinnedMeshRenderer r)
        {
            if (!swaps.TryGetValue(c, out var list)) { list = new List<Swap>(); swaps[c] = list; }
            var swap = list.Find(x => x.r == r);
            if (swap != null) { if (r.sharedMesh != swap.copy) r.sharedMesh = swap.copy; return swap.copy; }
            var copy = Object.Instantiate(r.sharedMesh); copy.name = r.sharedMesh.name + "_RageEngine";
            list.Add(new Swap { r = r, original = r.sharedMesh, copy = copy });
            return copy;
        }

        /// Puts the creature's original meshes back (despawn / re-use).
        public static void Restore(Creature c)
        {
            Carve.Restore(c);
            if (c == null || !swaps.TryGetValue(c, out var list)) return;
            foreach (var sw in list)
            {
                if (sw.r != null && sw.original != null) sw.r.sharedMesh = sw.original;
                if (sw.r != null && sw.origMats != null) sw.r.sharedMaterials = sw.origMats;
                if (sw.copy != null) Object.Destroy(sw.copy);
            }
            swaps.Remove(c);
        }
    }
}
