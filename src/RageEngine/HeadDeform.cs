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
        public static int Hole(Creature c, Vector3 entry, Vector3 dir, float radius, float length)
        {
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
                for (int sm = 0; sm < src.subMeshCount - capSubs; sm++)
                {
                    var tris = src.GetTriangles(sm);
                    var keep = new List<int>(tris.Length);
                    for (int k = 0; k + 2 < tris.Length; k += 3)
                    {
                        int h = (hit[tris[k]] ? 1 : 0) + (hit[tris[k + 1]] ? 1 : 0) + (hit[tris[k + 2]] ? 1 : 0);
                        if (h >= 2) { cut++; goneTris.Add(tris[k]); goneTris.Add(tris[k + 1]); goneTris.Add(tris[k + 2]); continue; }
                        // 0.83: small bullets - the triangle the bullet actually goes through always goes, however big
                        // it is (a pistol's hole used to be smaller than the mesh's triangles, so nothing was cut)
                        if ((near[tris[k]] || near[tris[k + 1]] || near[tris[k + 2]]) && SegTri(a, b, wv[tris[k]], wv[tris[k + 1]], wv[tris[k + 2]])) { cut++; goneTris.Add(tris[k]); goneTris.Add(tris[k + 1]); goneTris.Add(tris[k + 2]); continue; }
                        keep.Add(tris[k]); keep.Add(tris[k + 1]); keep.Add(tris[k + 2]);
                    }
                    if (keep.Count != tris.Length) src.SetTriangles(keep, sm, false);
                }
                if (cut == 0) continue;
                // 0.84: the hole isn't left open onto nothing - its edge is turned in to a short tunnel of meat with a
                // closed bottom, part of his own mesh, so it bends and moves with him
                if (CapOk(r, swap, src)) try { CapHole(r, swap, src, goneTris, wv, Mathf.Clamp(radius * 2.2f, 0.025f, 0.05f), CapWall, CapBottom); } catch (System.Exception e) { RageEngineScript.Log("cap: " + e.Message); }
                r.sharedMesh = src;
                done++;
            }
            Object.Destroy(baked);
            return done;
        }

        // ---------------------------------------------------------------- 0.84: closing holes
        internal static Material CapWall, CapBottom, CapSkull, CapBrain;
        /// 0.86: only his skin is closed with meat (closing a hole in his shirt put meat on the shirt), not too often
        /// (each one rebuilds the mesh), and not on meshes so full of face shapes that it'd hitch.
        static bool CapOk(SkinnedMeshRenderer r, Swap sw, Mesh m)
        {
            if (sw == null || m == null || m.blendShapeCount > 24) return false;
            if (Time.time - sw.lastCap < 0.25f) return false;
            if (sw.skin == 0)
            {
                bool fingers = false, head = false; var bones = r.bones;
                // his skin is the mesh his fingers are actually part of (a shirt lists every bone, but none of its vertices
                // hang off a finger)
                if (bones != null && m.isReadable)
                {
                    var fb = new bool[bones.Length]; bool any = false;
                    for (int i = 0; i < bones.Length; i++) { if (bones[i] == null) continue; string n = bones[i].name.ToLowerInvariant(); if (n.Contains("finger") || n.Contains("thumb") || n.Contains("index")) { fb[i] = true; any = true; } }
                    if (any) { var bw = m.boneWeights; int k = 0; for (int i = 0; i < bw.Length && k < 20; i += 3) if (bw[i].boneIndex0 < fb.Length && fb[bw[i].boneIndex0] && bw[i].weight0 > 0.5f) k++; fingers = k >= 20; }
                }
                string rn = r.name.ToLowerInvariant(); head = (rn.Contains("head") || rn.Contains("face")) && !rn.Contains("helm") && !rn.Contains("hood") && !rn.Contains("mask") && !rn.Contains("hair");
                sw.skin = (fingers && !rn.Contains("glove")) || head ? 1 : 2;
            }
            if (sw.skin != 1) return false;
            sw.lastCap = Time.time;
            return true;
        }

        static int CapSubCount(Swap sw) => sw != null && sw.capMats != null ? sw.capMats.Count : 0;

        /// Closes a hole cut in a skinned mesh: every edge where kept skin meets removed skin gets a wall running
        /// inward (copies of the rim, pushed in along the skin's normal and drawn together), and the inner ring is closed
        /// with a bottom. The new vertices carry the rim's bone weights (and its blend shapes), so it deforms with him.
        static void CapHole(SkinnedMeshRenderer r, Swap sw, Mesh m, List<int> gone, Vector3[] world, float depthM, Material wallMat, Material bottomMat)
        {
            if (gone.Count < 3 || wallMat == null) return;
            // edges of what's left
            int capSubs = CapSubCount(sw);
            var keptEdges = new HashSet<long>();
            for (int sm = 0; sm < m.subMeshCount - capSubs; sm++)
            {
                var t = m.GetTriangles(sm);
                for (int k = 0; k + 2 < t.Length; k += 3) { keptEdges.Add(EKey(t[k], t[k + 1])); keptEdges.Add(EKey(t[k + 1], t[k + 2])); keptEdges.Add(EKey(t[k + 2], t[k])); }
            }
            // the rim: edges of removed triangles that are still edges of kept ones (once each, in removed-triangle order)
            var rim = new List<int>(); var seen = new HashSet<long>();
            for (int k = 0; k + 2 < gone.Count; k += 3)
                for (int e = 0; e < 3; e++)
                {
                    int a = gone[k + e], b = gone[k + (e + 1) % 3]; long key = EKey(a, b);
                    if (keptEdges.Contains(key) && seen.Add(key)) { rim.Add(a); rim.Add(b); }
                }
            if (rim.Count < 6) return;
            var V = m.vertices; var N = m.normals; bool hasN = N != null && N.Length == V.Length;
            // metres -> mesh units, from the rim itself
            float units = 1f; { int a = rim[0], b = rim[1]; float wd = (world[a] - world[b]).magnitude; if (wd > 1e-5f) units = (V[a] - V[b]).magnitude / wd; }
            float depth = depthM * units;
            // the middle of the hole (mesh space) and its inward direction
            Vector3 mid = Vector3.zero, nIn = Vector3.zero; var rimVerts = new HashSet<int>(rim);
            foreach (int i in rimVerts) { mid += V[i]; if (hasN) nIn -= N[i]; }
            mid /= rimVerts.Count; nIn = nIn.sqrMagnitude > 1e-8f ? nIn.normalized : Vector3.zero;
            var pos = new List<Vector3>(); var nrm = new List<Vector3>(); var uv = new List<Vector2>(); var srcIdx = new List<int>();
            var inner = new Dictionary<int, int>();
            int baseCount = V.Length;
            int AddV(Vector3 p, Vector3 n, Vector2 u, int src) { pos.Add(p); nrm.Add(n); uv.Add(u); srcIdx.Add(src); return baseCount + pos.Count - 1; }
            var rimCopy = new Dictionary<int, int>(); float acc = 0f;
            foreach (int i in rimVerts)
            {
                Vector3 n = hasN ? -N[i] : nIn;
                Vector3 inP = Vector3.Lerp(V[i] + n * depth, mid + nIn * depth, 0.35f);
                acc += 0.37f;
                rimCopy[i] = AddV(V[i] + n * depth * 0.04f, -n, new Vector2(acc, 0f), i);          // the lip, just inside
                inner[i] = AddV(inP, -n, new Vector2(acc, 1f), i);
            }
            // bottom centre takes the weights of the rim vertex nearest the middle
            int near = rim[0]; float nd = float.MaxValue; foreach (int i in rimVerts) { float d = (V[i] - mid).sqrMagnitude; if (d < nd) { nd = d; near = i; } }
            int centre = AddV(mid + nIn * depth * 1.1f, -nIn, new Vector2(0.5f, 0.5f), near);
            var wall = new List<int>(); var bottom = new List<int>();
            for (int k = 0; k + 1 < rim.Count; k += 2)
            {
                int a = rim[k], b = rim[k + 1];
                int la = rimCopy[a], lb = rimCopy[b], ia = inner[a], ib = inner[b];
                // both faces: seen from the hole whichever way the mesh winds
                wall.AddRange(new[] { la, lb, ib, la, ib, ia, la, ib, lb, la, ia, ib });
                bottom.AddRange(new[] { ia, ib, centre, ia, centre, ib });
            }
            AppendVerts(m, pos, nrm, uv, srcIdx);
            AddCapTris(r, sw, m, wallMat, wall);
            AddCapTris(r, sw, m, bottomMat ?? wallMat, bottom);
        }
        static long EKey(int a, int b) => a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;

        static void AddCapTris(SkinnedMeshRenderer r, Swap sw, Mesh m, Material mat, List<int> tris)
        {
            if (sw.capMats == null) sw.capMats = new List<Material>();
            int idx = sw.capMats.IndexOf(mat);
            if (idx < 0)
            {
                if (sw.origMats == null) sw.origMats = r.sharedMaterials;
                sw.capMats.Add(mat);
                m.subMeshCount += 1;
                m.SetTriangles(tris, m.subMeshCount - 1, false);
                var mats = new List<Material>(r.sharedMaterials); while (mats.Count < m.subMeshCount - 1) mats.Add(mats.Count > 0 ? mats[mats.Count - 1] : mat); mats.Add(mat);
                r.sharedMaterials = mats.ToArray();
            }
            else
            {
                int sm = m.subMeshCount - sw.capMats.Count + idx;
                var t = new List<int>(); m.GetTriangles(t, sm); t.AddRange(tris); m.SetTriangles(t, sm, false);
            }
        }

        /// Adds vertices to a skinned mesh, keeping every channel and blend shape whole (new ones copy their source's).
        static void AppendVerts(Mesh m, List<Vector3> pos, List<Vector3> nrm, List<Vector2> uv0, List<int> src)
        {
            int n0 = m.vertexCount, add = pos.Count; if (add == 0) return;
            var tris = new List<int>[m.subMeshCount];
            for (int sm = 0; sm < tris.Length; sm++) { tris[sm] = new List<int>(); m.GetTriangles(tris[sm], sm); }
            var V = new List<Vector3>(); m.GetVertices(V); V.AddRange(pos);
            var N = new List<Vector3>(); m.GetNormals(N); bool hasN = N.Count == n0; if (hasN) N.AddRange(nrm);
            var T = new List<Vector4>(); m.GetTangents(T); bool hasT = T.Count == n0; if (hasT) foreach (int i in src) T.Add(T[i]);
            var uvs = new List<Vector4>[4];
            for (int ch = 0; ch < 4; ch++)
            {
                var l = new List<Vector4>(); m.GetUVs(ch, l); if (l.Count != n0) continue;
                if (ch == 0) foreach (var u in uv0) l.Add(new Vector4(u.x, u.y, 0f, 0f)); else foreach (int i in src) l.Add(l[i]);
                uvs[ch] = l;
            }
            var C = new List<Color>(); m.GetColors(C); bool hasC = C.Count == n0; if (hasC) foreach (int i in src) C.Add(C[i]);
            var bw = m.boneWeights; bool hasBW = bw != null && bw.Length == n0;
            BoneWeight[] bw2 = null; if (hasBW) { bw2 = new BoneWeight[n0 + add]; System.Array.Copy(bw, bw2, n0); for (int i = 0; i < add; i++) bw2[n0 + i] = bw[src[i]]; }
            var bind = m.bindposes;
            // blend shapes: every frame, the new vertices move like the rim they came from
            var names = new List<string>(); var frames = new List<(int s, float w, Vector3[] v, Vector3[] n, Vector3[] t)>();
            for (int b = 0; b < m.blendShapeCount; b++)
            {
                names.Add(m.GetBlendShapeName(b));
                for (int f = 0; f < m.GetBlendShapeFrameCount(b); f++)
                {
                    var dv = new Vector3[n0]; var dn = new Vector3[n0]; var dt = new Vector3[n0];
                    m.GetBlendShapeFrameVertices(b, f, dv, dn, dt);
                    var ev = new Vector3[n0 + add]; var en = new Vector3[n0 + add]; var et = new Vector3[n0 + add];
                    System.Array.Copy(dv, ev, n0); System.Array.Copy(dn, en, n0); System.Array.Copy(dt, et, n0);
                    for (int i = 0; i < add; i++) { ev[n0 + i] = dv[src[i]]; en[n0 + i] = dn[src[i]]; et[n0 + i] = dt[src[i]]; }
                    frames.Add((b, m.GetBlendShapeFrameWeight(b, f), ev, en, et));
                }
            }
            for (int sm = 0; sm < tris.Length; sm++) m.SetTriangles(new int[0], sm, false);
            if (n0 + add > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(V);
            if (hasN) m.SetNormals(N);
            if (hasT) m.SetTangents(T);
            for (int ch = 0; ch < 4; ch++) if (uvs[ch] != null) m.SetUVs(ch, uvs[ch]);
            if (hasC) m.SetColors(C);
            if (hasBW) m.boneWeights = bw2;
            m.bindposes = bind;
            for (int sm = 0; sm < tris.Length; sm++) m.SetTriangles(tris[sm], sm, false);
            if (frames.Count > 0)
            {
                m.ClearBlendShapes();
                foreach (var f in frames) m.AddBlendShapeFrame(names[f.s], f.w, f.v, f.n, f.t);
            }
            m.RecalculateBounds();
        }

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
                        if (CapOk(r, swap, src)) try { CapHole(r, swap, src, goneT, worldV, Mathf.Clamp(radius * 0.9f, 0.03f, 0.06f), CapSkull ?? CapWall, CapBrain ?? CapBottom); } catch (System.Exception e) { RageEngineScript.Log("cap: " + e.Message); }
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
