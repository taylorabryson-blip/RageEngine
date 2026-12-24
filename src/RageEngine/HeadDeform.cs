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
        sealed class Swap { public SkinnedMeshRenderer r; public Mesh original, copy; public bool[] gone; public Vector3[] rest; public List<Material> capMats; public Material[] origMats; public int skin; public float lastCap = -10f; public GameObject inner; }

        // 0.98: the game re-dresses pooled bodies. A swap whose copy is no longer on the renderer belongs to a dead
        // life - throw it away, never put its old face back.
        static Swap Live(List<Swap> list, SkinnedMeshRenderer r)
        {
            var sw = list.Find(x => x.r == r);
            if (sw == null) return null;
            if (r != null && r.sharedMesh == sw.copy) return sw;
            if (sw.copy != null) Object.Destroy(sw.copy);
            if (sw.inner != null) Object.Destroy(sw.inner);
            list.Remove(sw);
            return null;
        }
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
                var swap = Live(list, r);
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
                    MakeInner(swap);   // 0.94: the inside of him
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
                var swap = Live(list, r);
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
                    MakeInner(swap);   // 0.94: the inside of him
                    src = copy;
                }
                int capSubs = CapSubCount(swap);
                // 0.94: his triangles are bigger than a bullet hole - split them up round the hole first, so the hole is round
                // and the size of the wound, not the shape of whatever triangle happened to be there
                for (int pass = 0; pass < 2; pass++)
                {
                    Vector3[] nwv = null;
                    { var s0 = src; var w0 = wv; RageEngineScript.Guard("refine94", () => nwv = RefineAround(s0, w0, a, b, radius, capSubs)); }
                    if (nwv == null || nwv == wv) break;
                    wv = nwv; hit = new bool[wv.Length]; near = new bool[wv.Length];
                    for (int i = 0; i < wv.Length; i++)
                    {
                        Vector3 w = wv[i]; float t = Mathf.Clamp01(Vector3.Dot(w - a, ab) / abl);
                        float rr = r2 * (0.75f + 0.5f * Mathf.PerlinNoise(w.x * 140f, w.z * 140f + w.y * 70f));
                        float d2 = (a + ab * t - w).sqrMagnitude;
                        hit[i] = d2 < rr; near[i] = d2 < near2;
                    }
                }
                int cut = 0;
                var goneTris = new List<int>();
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
                        if (h == 1 || (h == 0 && (near[tris[k]] || near[tris[k + 1]] || near[tris[k + 2]])))
                        {   // 0.94: judged by its middle - a round hole, not a jagged one
                            Vector3 cc = (wv[tris[k]] + wv[tris[k + 1]] + wv[tris[k + 2]]) / 3f; float ct = Mathf.Clamp01(Vector3.Dot(cc - a, ab) / abl);
                            float crr = r2 * (0.75f + 0.5f * Mathf.PerlinNoise(cc.x * 140f, cc.z * 140f + cc.y * 70f));
                            if ((a + ab * ct - cc).sqrMagnitude < crr) h = 2;
                        }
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
                var swap = Live(list, r);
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
                    MakeInner(swap);   // 0.94: the inside of him
                    src = copy;
                }
                if (swap != null && (swap.gone == null || swap.gone.Length != src.vertexCount)) { var g0 = swap.gone; swap.gone = new bool[src.vertexCount]; if (g0 != null) System.Array.Copy(g0, swap.gone, Mathf.Min(g0.Length, swap.gone.Length)); }   // 0.94: holes can add vertices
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
            if (swaps.TryGetValue(c, out var list)) { var sw = Live(list, r); if (sw != null) return sw.original; }
            return r.sharedMesh;
        }

        /// 0.75: his own editable copy of this renderer's mesh (made once, shared by every kind of damage).
        /// 1.0: his mesh was rebuilt (a chunk came out) - notes about the old vertices are worthless now.
        internal static void Rebuilt10(Creature c, SkinnedMeshRenderer r) { if (c != null && swaps.TryGetValue(c, out var l)) { var sw = l.Find(x => x.r == r); if (sw != null) { sw.gone = null; sw.rest = null; } } }

        public static Mesh Editable(Creature c, SkinnedMeshRenderer r)
        {
            if (!swaps.TryGetValue(c, out var list)) { list = new List<Swap>(); swaps[c] = list; }
            var swap = Live(list, r);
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
                bool ours = sw.r != null && sw.r.sharedMesh == sw.copy;                  // 0.98: only undo what is still ours
                if (ours && sw.original != null) sw.r.sharedMesh = sw.original;
                if (ours && sw.origMats != null) sw.r.sharedMaterials = sw.origMats;
                if (sw.copy != null) Object.Destroy(sw.copy);
                if (sw.inner != null) Object.Destroy(sw.inner);
            }
            swaps.Remove(c);
        }

        // ---------------------------------------------------------------- 0.94: splitting his triangles round a hole
        /// Splits every triangle near the hole (and the edges they share, so there are no cracks) into smaller ones.
        /// New vertices take the average of their edge: position, normal, uv, skin weights, face shapes. Returns the
        /// world positions of all vertices (old + new), or the same array if nothing needed splitting.
        static Vector3[] RefineAround(Mesh src, Vector3[] wv, Vector3 a, Vector3 b, float radius, int capSubs)
        {
            int vc = src.vertexCount;
            if (!RageEngineScript.Refine94 || vc != wv.Length || vc > 60000 || src.blendShapeCount > 0) return wv;   // 0.95: never rebuild a face mesh (its expressions live in it)
            Vector3 ab = b - a; float abl = Mathf.Max(1e-8f, ab.sqrMagnitude);
            float reach = radius * 2.4f + 0.01f, reach2 = reach * reach, minEdge2 = (radius * 0.55f) * (radius * 0.55f);
            float D2(Vector3 w) { float t = Mathf.Clamp01(Vector3.Dot(w - a, ab) / abl); return (a + ab * t - w).sqrMagnitude; }
            int subs = src.subMeshCount - capSubs;
            var tris = new int[subs][];
            var split = new Dictionary<long, int>();
            for (int sm = 0; sm < subs; sm++)
            {
                var t = tris[sm] = src.GetTriangles(sm);
                for (int k = 0; k + 2 < t.Length; k += 3)
                {
                    int i0 = t[k], i1 = t[k + 1], i2 = t[k + 2];
                    Vector3 p0 = wv[i0], p1 = wv[i1], p2 = wv[i2];
                    bool close = D2(p0) < reach2 || D2(p1) < reach2 || D2(p2) < reach2 || D2((p0 + p1 + p2) / 3f) < reach2 || SegTri(a, b, p0, p1, p2);
                    if (!close) continue;
                    if ((p1 - p0).sqrMagnitude < minEdge2 && (p2 - p1).sqrMagnitude < minEdge2 && (p0 - p2).sqrMagnitude < minEdge2) continue;
                    split[EKey(i0, i1)] = -1; split[EKey(i1, i2)] = -1; split[EKey(i2, i0)] = -1;
                }
            }
            if (split.Count == 0) return wv;
            // ---- read everything
            var V = new List<Vector3>(); src.GetVertices(V);
            var N = new List<Vector3>(); src.GetNormals(N); bool hasN = N.Count == vc;
            var T = new List<Vector4>(); src.GetTangents(T); bool hasT = T.Count == vc;
            var C = new List<Color>(); src.GetColors(C); bool hasC = C.Count == vc;
            var UV = new List<Vector4>[4];
            for (int ch = 0; ch < 4; ch++) { var l = new List<Vector4>(); src.GetUVs(ch, l); UV[ch] = l.Count == vc ? l : null; }
            var BW = new List<BoneWeight>(src.boneWeights); bool hasBW = BW.Count == vc;
            var bind = src.bindposes;
            int nShapes = src.blendShapeCount;
            var shapes = new List<(string name, List<(float w, Vector3[] dv, Vector3[] dn, Vector3[] dt)> frames)>();
            for (int s = 0; s < nShapes; s++)
            {
                var fr = new List<(float, Vector3[], Vector3[], Vector3[])>();
                for (int f = 0; f < src.GetBlendShapeFrameCount(s); f++)
                {
                    var dv = new Vector3[vc]; var dn = new Vector3[vc]; var dt = new Vector3[vc];
                    src.GetBlendShapeFrameVertices(s, f, dv, dn, dt);
                    fr.Add((src.GetBlendShapeFrameWeight(s, f), dv, dn, dt));
                }
                shapes.Add((src.GetBlendShapeName(s), fr));
            }
            var W = new List<Vector3>(wv);
            var keys = new List<long>(split.Keys);
            var mids = new List<(int, int)>();
            foreach (var key in keys)
            {
                int i0 = (int)(key >> 32), i1 = (int)(key & 0xffffffff);
                int ni = V.Count; split[key] = ni; mids.Add((i0, i1));
                V.Add((V[i0] + V[i1]) * 0.5f); W.Add((W[i0] + W[i1]) * 0.5f);
                if (hasN) N.Add(((N[i0] + N[i1]) * 0.5f).normalized);
                if (hasT) { var tt = (T[i0] + T[i1]) * 0.5f; var t3 = new Vector3(tt.x, tt.y, tt.z).normalized; T.Add(new Vector4(t3.x, t3.y, t3.z, T[i0].w)); }
                if (hasC) C.Add(Color.Lerp(C[i0], C[i1], 0.5f));
                for (int ch = 0; ch < 4; ch++) if (UV[ch] != null) UV[ch].Add((UV[ch][i0] + UV[ch][i1]) * 0.5f);
                if (hasBW) BW.Add(MixWeights(BW[i0], BW[i1]));
            }
            // ---- re-triangulate (1, 2 or 3 split edges per triangle; no T-junctions)
            var newTris = new List<int>[subs];
            for (int sm = 0; sm < subs; sm++)
            {
                var t = tris[sm]; var o = newTris[sm] = new List<int>(t.Length + 64);
                for (int k = 0; k + 2 < t.Length; k += 3)
                {
                    int A = t[k], B = t[k + 1], Cc = t[k + 2];
                    int mab = split.TryGetValue(EKey(A, B), out int x1) ? x1 : -1, mbc = split.TryGetValue(EKey(B, Cc), out int x2) ? x2 : -1, mca = split.TryGetValue(EKey(Cc, A), out int x3) ? x3 : -1;
                    int n = (mab >= 0 ? 1 : 0) + (mbc >= 0 ? 1 : 0) + (mca >= 0 ? 1 : 0);
                    void Add(int p, int q, int r) { o.Add(p); o.Add(q); o.Add(r); }
                    if (n == 0) Add(A, B, Cc);
                    else if (n == 3) { Add(A, mab, mca); Add(mab, B, mbc); Add(mca, mbc, Cc); Add(mab, mbc, mca); }
                    else if (n == 1)
                    {
                        if (mab >= 0) { Add(A, mab, Cc); Add(mab, B, Cc); }
                        else if (mbc >= 0) { Add(A, B, mbc); Add(A, mbc, Cc); }
                        else { Add(A, B, mca); Add(mca, B, Cc); }
                    }
                    else
                    {
                        if (mab >= 0 && mbc >= 0) { Add(mab, B, mbc); Add(A, mab, mbc); Add(A, mbc, Cc); }
                        else if (mbc >= 0 && mca >= 0) { Add(mbc, Cc, mca); Add(A, B, mbc); Add(A, mbc, mca); }
                        else { Add(A, mab, mca); Add(mab, B, Cc); Add(mab, Cc, mca); }
                    }
                }
            }
            var capTris = new int[capSubs][];
            for (int k = 0; k < capSubs; k++) capTris[k] = src.GetTriangles(subs + k);
            // ---- write it back
            int total = src.subMeshCount;
            src.Clear(false);
            if (V.Count > 65000) src.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            src.SetVertices(V);
            if (hasN) src.SetNormals(N);
            if (hasT) src.SetTangents(T);
            if (hasC) src.SetColors(C);
            for (int ch = 0; ch < 4; ch++) if (UV[ch] != null) src.SetUVs(ch, UV[ch]);
            if (hasBW) src.boneWeights = BW.ToArray();
            src.bindposes = bind;
            src.subMeshCount = total;
            for (int sm = 0; sm < subs; sm++) src.SetTriangles(newTris[sm], sm, false);
            for (int k = 0; k < capSubs; k++) src.SetTriangles(capTris[k], subs + k, false);
            src.ClearBlendShapes();
            int add = V.Count - vc;
            foreach (var (name, frames) in shapes)
                foreach (var (w, dv, dn, dt) in frames)
                {
                    var v2 = new Vector3[V.Count]; var n2 = new Vector3[V.Count]; var t2 = new Vector3[V.Count];
                    System.Array.Copy(dv, v2, vc); System.Array.Copy(dn, n2, vc); System.Array.Copy(dt, t2, vc);
                    for (int m = 0; m < add; m++) { var (i0, i1) = mids[m]; v2[vc + m] = (dv[i0] + dv[i1]) * 0.5f; n2[vc + m] = (dn[i0] + dn[i1]) * 0.5f; t2[vc + m] = (dt[i0] + dt[i1]) * 0.5f; }
                    src.AddBlendShapeFrame(name, w, v2, n2, t2);
                }
            src.RecalculateBounds();
            return W.ToArray();
        }

        static BoneWeight MixWeights(BoneWeight p, BoneWeight q)
        {
            var d = new Dictionary<int, float>();
            void Put(int i, float w) { if (w <= 0f) return; d[i] = (d.TryGetValue(i, out float o) ? o : 0f) + w * 0.5f; }
            Put(p.boneIndex0, p.weight0); Put(p.boneIndex1, p.weight1); Put(p.boneIndex2, p.weight2); Put(p.boneIndex3, p.weight3);
            Put(q.boneIndex0, q.weight0); Put(q.boneIndex1, q.weight1); Put(q.boneIndex2, q.weight2); Put(q.boneIndex3, q.weight3);
            var l = new List<KeyValuePair<int, float>>(d); l.Sort((x, y) => y.Value.CompareTo(x.Value));
            float sum = 0f; for (int i = 0; i < l.Count && i < 4; i++) sum += l[i].Value; if (sum <= 0f) sum = 1f;
            var r = new BoneWeight();
            if (l.Count > 0) { r.boneIndex0 = l[0].Key; r.weight0 = l[0].Value / sum; }
            if (l.Count > 1) { r.boneIndex1 = l[1].Key; r.weight1 = l[1].Value / sum; }
            if (l.Count > 2) { r.boneIndex2 = l[2].Key; r.weight2 = l[2].Value / sum; }
            if (l.Count > 3) { r.boneIndex3 = l[3].Key; r.weight3 = l[3].Value / sum; }
            return r;
        }

        // ---------------------------------------------------------------- 0.94: the inside of him
        // His body is a shell: cut a hole in it and you looked through a window at the inside of nothing. Now the first
        // time a part of him is opened, a second copy of that mesh is put on the same skeleton turned inside out, in raw
        // meat. From outside it can't be seen (it faces inwards); through any hole you see wet red flesh lining him, with
        // his organs in it - never daylight. It moves with him like his skin does.
        static readonly Dictionary<Mesh, Mesh> inverted = new Dictionary<Mesh, Mesh>();
        public static System.Func<Material> InnerMat;

        static bool InnerWanted(SkinnedMeshRenderer r)
        {
            string n = r.name.ToLowerInvariant();
            return !(n.Contains("hair") || n.Contains("beard") || n.Contains("eye") || n.Contains("lash") || n.Contains("mouth") || n.Contains("teeth") || n.Contains("tongue") || n.Contains("vfx") || n.Contains("brow"));
        }

        static Mesh Inverted(Mesh src)
        {
            if (inverted.TryGetValue(src, out var m) && m != null) return m;
            if (!src.isReadable) return null;
            m = new Mesh { name = src.name + "_RageEngineInside" };
            if (src.vertexCount > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.vertices = src.vertices;
            var nr = src.normals; for (int i = 0; i < nr.Length; i++) nr[i] = -nr[i];
            if (nr.Length == src.vertexCount) m.normals = nr;
            var uv = src.uv; if (uv.Length == src.vertexCount) m.uv = uv;
            m.boneWeights = src.boneWeights;
            m.bindposes = src.bindposes;
            var all = new List<int>();
            for (int sm = 0; sm < src.subMeshCount; sm++) { var t = src.GetTriangles(sm); for (int k = 0; k + 2 < t.Length; k += 3) { all.Add(t[k]); all.Add(t[k + 2]); all.Add(t[k + 1]); } }
            m.SetTriangles(all, 0, true);
            // 0.95: his face moves (talking, screaming, blinking) - the inside moves with it
            int vc = src.vertexCount;
            for (int s = 0; s < src.blendShapeCount; s++)
                for (int f = 0; f < src.GetBlendShapeFrameCount(s); f++)
                {
                    var dv = new Vector3[vc]; var dn = new Vector3[vc]; var dt = new Vector3[vc];
                    src.GetBlendShapeFrameVertices(s, f, dv, dn, dt);
                    for (int i = 0; i < vc; i++) dn[i] = -dn[i];
                    m.AddBlendShapeFrame(src.GetBlendShapeName(s), src.GetBlendShapeFrameWeight(s, f), dv, dn, dt);
                }
            return inverted[src] = m;
        }

        static void MakeInner(Swap sw)
        {
            if (!RageEngineScript.InnerFlesh94 || sw.inner != null || sw.r == null || sw.original == null || !InnerWanted(sw.r)) return;
            RageEngineScript.Guard("inner94", () =>
            {
                var mesh = Inverted(sw.original); if (mesh == null) return;
                var go = new GameObject("RageEngine_Inside");
                go.transform.SetParent(sw.r.transform.parent, false);
                go.transform.localPosition = sw.r.transform.localPosition; go.transform.localRotation = sw.r.transform.localRotation; go.transform.localScale = sw.r.transform.localScale;
                var ir = go.AddComponent<SkinnedMeshRenderer>();
                ir.bones = sw.r.bones; ir.rootBone = sw.r.rootBone; ir.sharedMesh = mesh;
                ir.localBounds = sw.r.localBounds; ir.updateWhenOffscreen = false;
                ir.quality = sw.r.quality;
                ir.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; ir.receiveShadows = false;
                var mat = InnerMat != null ? InnerMat() : null; if (mat != null) ir.sharedMaterial = mat;
                go.AddComponent<RageEngine.InnerFollow94>().Set(sw.r, ir);
                sw.inner = go;
            });
        }
    }

    /// Keeps the inside on and off with his own renderer (LODs, hidden bodies, despawn).
    public sealed class InnerFollow94 : MonoBehaviour
    {
        SkinnedMeshRenderer outer, inner;
        public void Set(SkinnedMeshRenderer o, SkinnedMeshRenderer i) { outer = o; inner = i; }
        void LateUpdate()
        {
            if (outer == null) { Destroy(gameObject); return; }
            bool on = outer.enabled && outer.gameObject.activeInHierarchy;
            if (inner.enabled != on) inner.enabled = on;
            if (!on || inner.sharedMesh == null) return;
            int n = Mathf.Min(outer.sharedMesh != null ? outer.sharedMesh.blendShapeCount : 0, inner.sharedMesh.blendShapeCount);
            for (int i = 0; i < n; i++) { float w = outer.GetBlendShapeWeight(i); if (inner.GetBlendShapeWeight(i) != w) inner.SetBlendShapeWeight(i, w); }
        }
    }
}