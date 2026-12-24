// Rage Engine 0.75 - real carving. A chunk is a jagged, many-sided lump of the body (a convex shape made of 9 tilted
// cuts around the wound). Every triangle of skin, clothes, hair, eyes and teeth that crosses it is cut exactly along
// those faces: what's outside stays on him (skinned, still animates, keeps its blend shapes), what's inside comes away
// as a real piece. Where the cut goes through him the faces are filled with what is actually there at that depth -
// skin and fat on the outside, then muscle, bone where the bone runs, and for the head scalp, skull and then brain.
// The same fill closes the underside of the piece that came off, so you can look into the wound and at the chunk.
using System.Collections.Generic;
using ThunderRoad;
using UnityEngine;

namespace RageEngine
{
    internal static class Carve
    {
        public enum Layer { Skin, Muscle, Bone, Skull, Brain }
        public delegate Layer LayerAt(Vector3 world, float depthFromSkin);

        public sealed class Result
        {
            public int cut;                                   // triangles cut or removed on the body
            public Mesh debris; public Vector3 debrisMid; public List<Material> debrisMats = new List<Material>();
            public Mesh cap; public GameObject capGo; public List<Layer> capLayers = new List<Layer>();
        }

        // ---------------------------------------------------------------- the shape
        public struct Plane3 { public Vector3 n; public float d; public float Dist(Vector3 p) => Vector3.Dot(n, p) - d; }

        /// A jagged lump around centre: 8 corner directions plus one random, tilted and pushed in and out at random.
        public static Plane3[] Lump(Vector3 centre, float radius, Vector3 stretchDir, float stretch)
        {
            var dirs = new List<Vector3>();
            for (int i = 0; i < 8; i++) dirs.Add(new Vector3((i & 1) == 0 ? 1 : -1, (i & 2) == 0 ? 1 : -1, (i & 4) == 0 ? 1 : -1).normalized);
            dirs.Add(Random.onUnitSphere);
            var rot = Random.rotation;
            var ps = new Plane3[dirs.Count];
            for (int i = 0; i < dirs.Count; i++)
            {
                Vector3 n = (rot * dirs[i] + Random.insideUnitSphere * 0.32f).normalized;
                float r = radius * Random.Range(0.68f, 1.08f);
                if (stretchDir != Vector3.zero) r *= 1f + (stretch - 1f) * Mathf.Abs(Vector3.Dot(n, stretchDir));
                ps[i] = new Plane3 { n = n, d = Vector3.Dot(n, centre) + r };
            }
            return ps;
        }

        // ---------------------------------------------------------------- vertex store (every channel a mesh has)
        internal sealed class Store
        {
            public List<Vector3> pos = new List<Vector3>(), nrm = new List<Vector3>(), world = new List<Vector3>();
            public List<Vector4> tan = new List<Vector4>();
            public List<Vector4>[] uv = new List<Vector4>[4];
            public List<Color> col = new List<Color>();
            public List<BoneWeight> bw = new List<BoneWeight>();
            public List<Vector3[]> bsV = new List<Vector3[]>(), bsN = new List<Vector3[]>(), bsT = new List<Vector3[]>();
            public List<List<Vector3>> bsVx = new List<List<Vector3>>(), bsNx = new List<List<Vector3>>(), bsTx = new List<List<Vector3>>();
            public int baseCount;
            public bool hasN, hasT, hasC, hasBW;
            public int Count => pos.Count;

            public int Lerp(int a, int b, float t)
            {
                pos.Add(Vector3.Lerp(pos[a], pos[b], t));
                world.Add(Vector3.Lerp(world[a], world[b], t));
                if (hasN) nrm.Add(Vector3.Lerp(nrm[a], nrm[b], t).normalized);
                if (hasT) { var ta = tan[a]; var tb = tan[b]; var x = Vector3.Lerp(ta, tb, t).normalized; tan.Add(new Vector4(x.x, x.y, x.z, ta.w)); }
                for (int c = 0; c < 4; c++) if (uv[c] != null) uv[c].Add(Vector4.Lerp(uv[c][a], uv[c][b], t));
                if (hasC) col.Add(Color.Lerp(col[a], col[b], t));
                if (hasBW) bw.Add(LerpBW(bw[a], bw[b], t));
                for (int k = 0; k < bsV.Count; k++)
                {
                    bsVx[k].Add(Vector3.Lerp(Get(bsV[k], bsVx[k], a), Get(bsV[k], bsVx[k], b), t));
                    bsNx[k].Add(Vector3.Lerp(Get(bsN[k], bsNx[k], a), Get(bsN[k], bsNx[k], b), t));
                    bsTx[k].Add(Vector3.Lerp(Get(bsT[k], bsTx[k], a), Get(bsT[k], bsTx[k], b), t));
                }
                return pos.Count - 1;
            }
            Vector3 Get(Vector3[] baseArr, List<Vector3> extra, int i) => i < baseCount ? baseArr[i] : extra[i - baseCount];
        }

        static BoneWeight LerpBW(BoneWeight a, BoneWeight b, float t)
        {
            var idx = new int[8]; var w = new float[8]; int n = 0;
            void Add(int i, float ww) { if (ww <= 0f) return; for (int k = 0; k < n; k++) if (idx[k] == i) { w[k] += ww; return; } idx[n] = i; w[n] = ww; n++; }
            Add(a.boneIndex0, a.weight0 * (1 - t)); Add(a.boneIndex1, a.weight1 * (1 - t)); Add(a.boneIndex2, a.weight2 * (1 - t)); Add(a.boneIndex3, a.weight3 * (1 - t));
            Add(b.boneIndex0, b.weight0 * t); Add(b.boneIndex1, b.weight1 * t); Add(b.boneIndex2, b.weight2 * t); Add(b.boneIndex3, b.weight3 * t);
            for (int i = 0; i < n; i++) for (int j = i + 1; j < n; j++) if (w[j] > w[i]) { (w[i], w[j]) = (w[j], w[i]); (idx[i], idx[j]) = (idx[j], idx[i]); }
            float sum = 0f; for (int i = 0; i < Mathf.Min(4, n); i++) sum += w[i];
            if (sum <= 0f) return a;
            var r = new BoneWeight();
            if (n > 0) { r.boneIndex0 = idx[0]; r.weight0 = w[0] / sum; }
            if (n > 1) { r.boneIndex1 = idx[1]; r.weight1 = w[1] / sum; }
            if (n > 2) { r.boneIndex2 = idx[2]; r.weight2 = w[2] / sum; }
            if (n > 3) { r.boneIndex3 = idx[3]; r.weight3 = w[3] / sum; }
            return r;
        }

        // ---------------------------------------------------------------- clipping
        /// Splits every triangle against the lump. kept[sm] = what stays, gone[sm] = what's inside.
        static int Clip(Store st, Plane3[] P, List<int>[] tris, List<int>[] kept, List<int>[] gone)
        {
            var cache = new Dictionary<long, int>();
            int touched = 0;
            var poly = new List<int>(8); var outP = new List<int>(8); var inP = new List<int>(8);
            for (int sm = 0; sm < tris.Length; sm++)
            {
                var T = tris[sm];
                for (int k = 0; k + 2 < T.Count; k += 3)
                {
                    int a = T[k], b = T[k + 1], c = T[k + 2];
                    bool outside = false;
                    for (int i = 0; i < P.Length && !outside; i++)
                        if (P[i].Dist(st.world[a]) > 0f && P[i].Dist(st.world[b]) > 0f && P[i].Dist(st.world[c]) > 0f) outside = true;
                    if (outside) { kept[sm].Add(a); kept[sm].Add(b); kept[sm].Add(c); continue; }
                    touched++;
                    poly.Clear(); poly.Add(a); poly.Add(b); poly.Add(c);
                    bool alive = true;
                    for (int i = 0; i < P.Length && alive; i++)
                    {
                        outP.Clear(); inP.Clear();
                        for (int e = 0; e < poly.Count; e++)
                        {
                            int p = poly[e], q = poly[(e + 1) % poly.Count];
                            float dp = P[i].Dist(st.world[p]), dq = P[i].Dist(st.world[q]);
                            if (dp > 0f) outP.Add(p); else inP.Add(p);
                            if ((dp > 0f) != (dq > 0f))
                            {
                                int lo = Mathf.Min(p, q), hi = Mathf.Max(p, q);
                                long key = ((long)lo << 36) ^ ((long)hi << 8) ^ i;
                                if (!cache.TryGetValue(key, out int x))
                                {
                                    float dl = lo == p ? dp : dq, dh = lo == p ? dq : dp;
                                    x = st.Lerp(lo, hi, dl / (dl - dh));
                                    cache[key] = x;
                                }
                                outP.Add(x); inP.Add(x);
                            }
                        }
                        for (int f = 1; f + 1 < outP.Count; f++) { kept[sm].Add(outP[0]); kept[sm].Add(outP[f]); kept[sm].Add(outP[f + 1]); }
                        if (inP.Count < 3) { alive = false; break; }
                        poly.Clear(); poly.AddRange(inP);
                    }
                    if (alive) for (int f = 1; f + 1 < poly.Count; f++) { gone[sm].Add(poly[0]); gone[sm].Add(poly[f]); gone[sm].Add(poly[f + 1]); }
                }
            }
            return touched;
        }

        // ---------------------------------------------------------------- skinned renderers
        static readonly Dictionary<Creature, List<GameObject>> caps = new Dictionary<Creature, List<GameObject>>();

        /// Carves the lump out of every skinned mesh on the creature. Returns null if nothing was touched.
        public static Result Cut(Creature c, Plane3[] P, Transform capParent, LayerAt layer, int vertCap = 300000)
        {
            if (c == null || P == null) return null;
            var res = new Result();
            // bounds of the lump, roughly
            Vector3 mid = Vector3.zero; float rad = 0f;
            var faces = Faces(P);
            int fc = 0; foreach (var f in faces) foreach (var v in f) { mid += v; fc++; }
            if (fc == 0) return null;
            mid /= fc; foreach (var f in faces) foreach (var v in f) rad = Mathf.Max(rad, (v - mid).magnitude);
            var lumpBounds = new Bounds(mid, Vector3.one * rad * 2f);

            var baked = new Mesh();
            // the surface the fill is worked out from: the main skin mesh as it was before this cut, plus earlier fills
            var surf = new List<Vector3>(); var surfT = new List<int>(); int bestScore = -1;
            var dbV = new List<Vector3>(); var dbUV = new List<Vector2>(); var dbT = new List<List<int>>();

            foreach (var r in c.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (r == null || !r.enabled || r.sharedMesh == null) continue;
                if (!r.bounds.Intersects(lumpBounds)) continue;
                Mesh src = r.sharedMesh;
                if (!src.isReadable) { RageEngineScript.Log($"carve: {src.name} not readable"); continue; }
                if (src.vertexCount > vertCap) continue;
                r.BakeMesh(baked, true);
                var bv = baked.vertices;
                if (bv.Length != src.vertexCount) continue;
                var m = r.transform.localToWorldMatrix;
                var st = new Store();
                src.GetVertices(st.pos);
                for (int i = 0; i < bv.Length; i++) st.world.Add(m.MultiplyPoint3x4(bv[i]));
                // quick check: anything inside at all?
                bool any = false;
                for (int i = 0; i < st.world.Count && !any; i++) { bool ins = true; for (int p = 0; p < P.Length && ins; p++) if (P[p].Dist(st.world[i]) > 0f) ins = false; if (ins) any = true; }
                var tris = new List<int>[src.subMeshCount];
                for (int sm = 0; sm < tris.Length; sm++) { tris[sm] = new List<int>(); src.GetTriangles(tris[sm], sm); }
                if (!any && !CrossesAny(st.world, tris, P)) continue;

                src.GetNormals(st.nrm); st.hasN = st.nrm.Count == st.pos.Count;
                src.GetTangents(st.tan); st.hasT = st.tan.Count == st.pos.Count;
                for (int ch = 0; ch < 4; ch++) { var l = new List<Vector4>(); src.GetUVs(ch, l); if (l.Count == st.pos.Count) st.uv[ch] = l; }
                src.GetColors(st.col); st.hasC = st.col.Count == st.pos.Count;
                var bwa = src.boneWeights; st.hasBW = bwa != null && bwa.Length == st.pos.Count; if (st.hasBW) st.bw.AddRange(bwa);
                st.baseCount = st.pos.Count;
                var shapeNames = new List<string>(); var shapeFrames = new List<(int shape, float weight)>();
                for (int b = 0; b < src.blendShapeCount; b++)
                    for (int f = 0; f < src.GetBlendShapeFrameCount(b); f++)
                    {
                        var dv = new Vector3[st.baseCount]; var dn = new Vector3[st.baseCount]; var dt = new Vector3[st.baseCount];
                        src.GetBlendShapeFrameVertices(b, f, dv, dn, dt);
                        st.bsV.Add(dv); st.bsN.Add(dn); st.bsT.Add(dt);
                        st.bsVx.Add(new List<Vector3>()); st.bsNx.Add(new List<Vector3>()); st.bsTx.Add(new List<Vector3>());
                        shapeFrames.Add((b, src.GetBlendShapeFrameWeight(b, f)));
                    }
                for (int b = 0; b < src.blendShapeCount; b++) shapeNames.Add(src.GetBlendShapeName(b));

                // the fill surface: the biggest mesh this cut touches is the skin
                int score = src.vertexCount + (r.name.ToLowerInvariant().Contains("hair") || r.name.ToLowerInvariant().Contains("lash") || r.name.ToLowerInvariant().Contains("brow") ? -1000000 : 0);
                var worldBefore = new List<Vector3>(st.world); var trisBefore = new List<int>();
                foreach (var tl in tris) trisBefore.AddRange(tl);

                var kept = new List<int>[tris.Length]; var gone = new List<int>[tris.Length];
                for (int sm = 0; sm < tris.Length; sm++) { kept[sm] = new List<int>(tris[sm].Count); gone[sm] = new List<int>(); }
                int touched = Clip(st, P, tris, kept, gone);
                if (touched == 0) continue;
                if (score > bestScore) { bestScore = score; surf = worldBefore; surfT = trisBefore; }

                // the piece that came off, in world space, with this mesh's own materials
                var mats = r.sharedMaterials;
                var remap = new Dictionary<int, int>();
                for (int sm = 0; sm < gone.Length; sm++)
                {
                    if (gone[sm].Count == 0) continue;
                    var dt = new List<int>();
                    foreach (int vi in gone[sm])
                    {
                        if (!remap.TryGetValue(vi, out int ni)) { ni = dbV.Count; remap[vi] = ni; dbV.Add(st.world[vi]); var u = st.uv[0] != null ? st.uv[0][vi] : Vector4.zero; dbUV.Add(new Vector2(u.x, u.y)); }
                        dt.Add(ni);
                    }
                    dbT.Add(dt); res.debrisMats.Add(sm < mats.Length ? mats[sm] : mats.Length > 0 ? mats[0] : null);
                }

                // write his mesh back (into his own copy - the original is put back when he despawns)
                src = HeadDeform.Editable(c, r);
                var bind = src.bindposes;
                for (int sm = 0; sm < src.subMeshCount; sm++) src.SetTriangles(new int[0], sm, false);
                if (st.Count > 65000) src.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                src.SetVertices(st.pos);
                if (st.hasN) src.SetNormals(st.nrm);
                if (st.hasT) src.SetTangents(st.tan);
                for (int ch = 0; ch < 4; ch++) if (st.uv[ch] != null) src.SetUVs(ch, st.uv[ch]);
                if (st.hasC) src.SetColors(st.col);
                if (st.hasBW) src.boneWeights = st.bw.ToArray();
                src.bindposes = bind;
                for (int sm = 0; sm < kept.Length; sm++) src.SetTriangles(kept[sm], sm, false);
                if (st.bsV.Count > 0)
                {
                    src.ClearBlendShapes();
                    int fi = 0;
                    for (int b = 0; b < shapeNames.Count; b++)
                    {
                        for (; fi < shapeFrames.Count && shapeFrames[fi].shape == b; fi++)
                        {
                            var dv = new Vector3[st.Count]; var dn = new Vector3[st.Count]; var dtg = new Vector3[st.Count];
                            System.Array.Copy(st.bsV[fi], dv, st.baseCount); st.bsVx[fi].CopyTo(dv, st.baseCount);
                            System.Array.Copy(st.bsN[fi], dn, st.baseCount); st.bsNx[fi].CopyTo(dn, st.baseCount);
                            System.Array.Copy(st.bsT[fi], dtg, st.baseCount); st.bsTx[fi].CopyTo(dtg, st.baseCount);
                            src.AddBlendShapeFrame(shapeNames[b], shapeFrames[fi].weight, dv, dn, dtg);
                        }
                    }
                }
                src.RecalculateBounds();
                r.sharedMesh = src;
                res.cut += touched;
            }
            Object.Destroy(baked);
            if (res.cut == 0) return null;

            // earlier fills on him are carved too, and count as surface for this one
            if (caps.TryGetValue(c, out var old))
                for (int i = old.Count - 1; i >= 0; i--)
                {
                    var go = old[i]; if (go == null) { old.RemoveAt(i); continue; }
                    var mf = go.GetComponent<MeshFilter>(); if (mf == null || mf.sharedMesh == null) continue;
                    var om = mf.sharedMesh; var tr = go.transform;
                    var ov = om.vertices; int baseI = surf.Count;
                    foreach (var v in ov) surf.Add(tr.TransformPoint(v));
                    var ot = om.triangles; for (int k = 0; k + 2 < ot.Length; k += 6) { surfT.Add(ot[k] + baseI); surfT.Add(ot[k + 1] + baseI); surfT.Add(ot[k + 2] + baseI); }   // one side of each
                    ClipRigid(go, P);
                }

            // fill the faces of the lump that run through him
            var capV = new List<Vector3>(); var capUV = new List<Vector2>(); var capT = new Dictionary<Layer, List<int>>();
            for (int i = 0; i < faces.Count; i++) if (faces[i].Count >= 3) Fill(P[i], faces[i], surf, surfT, layer, capV, capUV, capT);

            if (capV.Count > 0 && capParent != null)
            {
                var go = new GameObject("RageEngine_WoundFill");
                go.transform.SetParent(capParent, false);
                go.transform.localPosition = Vector3.zero; go.transform.localRotation = Quaternion.identity; go.transform.localScale = Vector3.one;
                var lv = new List<Vector3>(capV.Count); foreach (var v in capV) lv.Add(go.transform.InverseTransformPoint(v));
                var cm = new Mesh { name = "RageEngine_WoundFill" };
                if (lv.Count > 65000) cm.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                cm.SetVertices(lv); cm.SetUVs(0, capUV);
                cm.subMeshCount = capT.Count; int s = 0;
                foreach (var kv in capT) { cm.SetTriangles(kv.Value, s++, false); res.capLayers.Add(kv.Key); }
                cm.RecalculateNormals(); cm.RecalculateBounds();
                go.AddComponent<MeshFilter>().sharedMesh = cm;
                res.cap = cm; res.capGo = go;
                if (!caps.TryGetValue(c, out var cl)) { cl = new List<GameObject>(); caps[c] = cl; }
                cl.Add(go);
            }

            // the piece: its skin plus the same fill, so its underside is meat too
            if (dbV.Count >= 3)
            {
                Vector3 dm = Vector3.zero; foreach (var v in dbV) dm += v; dm /= dbV.Count;
                var verts = new List<Vector3>(); foreach (var v in dbV) verts.Add(v - dm);
                var uvs = new List<Vector2>(dbUV);
                int o = verts.Count;
                foreach (var v in capV) verts.Add(v - dm); uvs.AddRange(capUV);
                var dmsh = new Mesh { name = "RageEngine_Chunk" };
                if (verts.Count > 65000) dmsh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                dmsh.SetVertices(verts); dmsh.SetUVs(0, uvs);
                dmsh.subMeshCount = dbT.Count + capT.Count;
                int s = 0;
                foreach (var t in dbT) dmsh.SetTriangles(t, s++, false);
                foreach (var kv in capT) { var t = new List<int>(kv.Value.Count); foreach (int x in kv.Value) t.Add(x + o); dmsh.SetTriangles(t, s++, false); }
                dmsh.RecalculateNormals(); dmsh.RecalculateBounds();
                res.debris = dmsh; res.debrisMid = dm;
            }
            return res;
        }

        static bool CrossesAny(List<Vector3> w, List<int>[] tris, Plane3[] P)
        {
            // a triangle can straddle the lump without a vertex inside (big triangles) - test its centre and edges' midpoints
            foreach (var T in tris)
                for (int k = 0; k + 2 < T.Count; k += 3)
                {
                    Vector3 a = w[T[k]], b = w[T[k + 1]], c = w[T[k + 2]];
                    if (Inside(P, (a + b + c) / 3f) || Inside(P, (a + b) * 0.5f) || Inside(P, (b + c) * 0.5f) || Inside(P, (a + c) * 0.5f)) return true;
                }
            return false;
        }
        static bool Inside(Plane3[] P, Vector3 x) { foreach (var p in P) if (p.Dist(x) > 0f) return false; return true; }

        /// Fills (and earlier chunks' fills) get carved too, so a new chunk doesn't leave an old fill floating.
        static void ClipRigid(GameObject go, Plane3[] P)
        {
            var mf = go.GetComponent<MeshFilter>(); var m = mf.sharedMesh; var tr = go.transform;
            var st = new Store(); m.GetVertices(st.pos);
            foreach (var v in st.pos) st.world.Add(tr.TransformPoint(v));
            var l = new List<Vector4>(); m.GetUVs(0, l); if (l.Count == st.pos.Count) st.uv[0] = l;
            st.baseCount = st.pos.Count;
            var tris = new List<int>[m.subMeshCount];
            for (int sm = 0; sm < tris.Length; sm++) { tris[sm] = new List<int>(); m.GetTriangles(tris[sm], sm); }
            var kept = new List<int>[tris.Length]; var gone = new List<int>[tris.Length];
            for (int sm = 0; sm < tris.Length; sm++) { kept[sm] = new List<int>(); gone[sm] = new List<int>(); }
            if (Clip(st, P, tris, kept, gone) == 0) return;
            for (int sm = 0; sm < m.subMeshCount; sm++) m.SetTriangles(new int[0], sm, false);
            m.SetVertices(st.pos); if (st.uv[0] != null) m.SetUVs(0, st.uv[0]);
            for (int sm = 0; sm < kept.Length; sm++) m.SetTriangles(kept[sm], sm, false);
            m.RecalculateNormals(); m.RecalculateBounds();
        }

        // ---------------------------------------------------------------- faces of the lump
        static List<List<Vector3>> Faces(Plane3[] P)
        {
            var res = new List<List<Vector3>>();
            for (int i = 0; i < P.Length; i++)
            {
                Vector3 n = P[i].n, o = n * P[i].d;
                Vector3 u = Vector3.Cross(n, Mathf.Abs(n.y) < 0.9f ? Vector3.up : Vector3.right).normalized, w = Vector3.Cross(n, u);
                float big = 2f;
                var poly = new List<Vector3> { o + (u + w) * big, o + (u - w) * big, o + (-u - w) * big, o + (-u + w) * big };
                for (int j = 0; j < P.Length && poly.Count >= 3; j++)
                {
                    if (j == i) continue;
                    var np = new List<Vector3>();
                    for (int e = 0; e < poly.Count; e++)
                    {
                        Vector3 a = poly[e], b = poly[(e + 1) % poly.Count];
                        float da = P[j].Dist(a), db = P[j].Dist(b);
                        if (da <= 0f) np.Add(a);
                        if ((da > 0f) != (db > 0f)) np.Add(Vector3.Lerp(a, b, da / (da - db)));
                    }
                    poly = np;
                }
                res.Add(poly);
            }
            return res;
        }

        // ---------------------------------------------------------------- the fill
        /// The part of one face of the lump that lies inside his body, gridded and marched so its edge follows his
        /// skin, each bit filled with what's at that depth.
        static void Fill(Plane3 pl, List<Vector3> face, List<Vector3> surf, List<int> surfT, LayerAt layer, List<Vector3> V, List<Vector2> UV, Dictionary<Layer, List<int>> T)
        {
            Vector3 n = pl.n;
            Vector3 u = Vector3.Cross(n, Mathf.Abs(n.y) < 0.9f ? Vector3.up : Vector3.right).normalized, w = Vector3.Cross(n, u);
            Vector3 o = face[0];
            Vector2 To2(Vector3 p) => new Vector2(Vector3.Dot(p - o, u), Vector3.Dot(p - o, w));
            var f2 = new List<Vector2>(); foreach (var p in face) f2.Add(To2(p));
            Vector2 mn = f2[0], mx = f2[0]; foreach (var p in f2) { mn = Vector2.Min(mn, p); mx = Vector2.Max(mx, p); }
            // his surface cut by this plane: a set of 2D segments
            var segA = new List<Vector2>(); var segB = new List<Vector2>();
            for (int k = 0; k + 2 < surfT.Count; k += 3)
            {
                Vector3 a = surf[surfT[k]], b = surf[surfT[k + 1]], c = surf[surfT[k + 2]];
                float da = pl.Dist(a), db = pl.Dist(b), dc = pl.Dist(c);
                if ((da > 0f && db > 0f && dc > 0f) || (da <= 0f && db <= 0f && dc <= 0f)) continue;
                var pts = new List<Vector2>(2);
                if ((da > 0f) != (db > 0f)) pts.Add(To2(Vector3.Lerp(a, b, da / (da - db))));
                if ((db > 0f) != (dc > 0f)) pts.Add(To2(Vector3.Lerp(b, c, db / (db - dc))));
                if ((dc > 0f) != (da > 0f)) pts.Add(To2(Vector3.Lerp(c, a, dc / (dc - da))));
                if (pts.Count == 2) { segA.Add(pts[0]); segB.Add(pts[1]); }
            }
            if (segA.Count < 3) return;
            float size = Mathf.Max(mx.x - mn.x, mx.y - mn.y);
            int N = Mathf.Clamp(Mathf.CeilToInt(size / 0.0025f), 6, 28);
            float cx = (mx.x - mn.x) / N, cy = (mx.y - mn.y) / N;
            if (cx < 1e-5f || cy < 1e-5f) return;
            // inside his body: count crossings each way along the row and the column, majority vote (open seams don't fool it)
            // inside his body: count his surface crossings left, right, down and up from each grid point and take the
            // majority, so an open seam in the mesh (neck hole, eye sockets) can't fool it
            var votes = new int[N + 1, N + 1];
            var rowX = new List<float>[N + 1]; var colY = new List<float>[N + 1];
            for (int j = 0; j <= N; j++)
            {
                float y = mn.y + j * cy; var xs = rowX[j] = new List<float>();
                for (int s = 0; s < segA.Count; s++) { var a = segA[s]; var b = segB[s]; if ((a.y > y) != (b.y > y)) xs.Add(a.x + (y - a.y) * (b.x - a.x) / (b.y - a.y)); }
                for (int i = 0; i <= N; i++) { float x = mn.x + i * cx; int l = 0, r = 0; foreach (var q in xs) if (q < x) l++; else r++; votes[i, j] += (l & 1) + (r & 1); }
            }
            for (int i = 0; i <= N; i++)
            {
                float x = mn.x + i * cx; var ys = colY[i] = new List<float>();
                for (int s = 0; s < segA.Count; s++) { var a = segA[s]; var b = segB[s]; if ((a.x > x) != (b.x > x)) ys.Add(a.y + (x - a.x) * (b.y - a.y) / (b.x - a.x)); }
                for (int j = 0; j <= N; j++) { float y = mn.y + j * cy; int d = 0, up = 0; foreach (var q in ys) if (q < y) d++; else up++; votes[i, j] += (d & 1) + (up & 1); }
            }
            var ok = new bool[N + 1, N + 1];
            for (int i = 0; i <= N; i++) for (int j = 0; j <= N; j++) ok[i, j] = votes[i, j] >= 3;
            // where the edge of the fill meets his skin: the real crossing on that grid line if there is one
            Vector2 Cross(Vector2 pa, Vector2 pb, int i, int j, bool horizontal)
            {
                var list = horizontal ? rowX[j] : colY[i];
                float lo = horizontal ? Mathf.Min(pa.x, pb.x) : Mathf.Min(pa.y, pb.y), hi = horizontal ? Mathf.Max(pa.x, pb.x) : Mathf.Max(pa.y, pb.y);
                float mid = (lo + hi) * 0.5f, best = float.MaxValue, at = mid;
                foreach (var q in list) if (q > lo && q < hi && Mathf.Abs(q - mid) < best) { best = Mathf.Abs(q - mid); at = q; }
                return horizontal ? new Vector2(at, pa.y) : new Vector2(pa.x, at);
            }
            // depth from his skin at a point: distance to the nearest surface segment
            float Depth(Vector2 p)
            {
                float best = 1f;
                for (int s = 0; s < segA.Count; s++)
                {
                    Vector2 a = segA[s], ab = segB[s] - a; float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-9f, ab.sqrMagnitude));
                    float d = (a + ab * t - p).sqrMagnitude; if (d < best) best = d;
                }
                return Mathf.Sqrt(best);
            }
            Vector3 To3(Vector2 p) => o + u * p.x + w * p.y;
            // march: each cell becomes the polygon of its corners that are in (with half-way points on mixed edges)
            var cell = new List<Vector2>(8);
            for (int i = 0; i < N; i++)
                for (int j = 0; j < N; j++)
                {
                    bool c0 = ok[i, j], c1 = ok[i + 1, j], c2 = ok[i + 1, j + 1], c3 = ok[i, j + 1];
                    if (!c0 && !c1 && !c2 && !c3) continue;
                    Vector2 p0 = new Vector2(mn.x + i * cx, mn.y + j * cy), p1 = p0 + new Vector2(cx, 0), p2 = p0 + new Vector2(cx, cy), p3 = p0 + new Vector2(0, cy);
                    cell.Clear();
                    void Edge(bool ca, Vector2 pa, bool cb, Vector2 pb, int ei, int ej, bool hz) { if (ca) cell.Add(pa); if (ca != cb) cell.Add(Cross(pa, pb, ei, ej, hz)); }
                    Edge(c0, p0, c1, p1, i, j, true); Edge(c1, p1, c2, p2, i + 1, j, false); Edge(c2, p2, c3, p3, i, j + 1, true); Edge(c3, p3, c0, p0, i, j, false);
                    // and cut exactly to the face of the lump, so neighbouring faces meet with no gap
                    ClipConvex(cell, f2);
                    if (cell.Count < 3) continue;
                    Vector2 ctr = Vector2.zero; foreach (var q in cell) ctr += q; ctr /= cell.Count;
                    var L = layer(To3(ctr), Depth(ctr));
                    if (!T.TryGetValue(L, out var tl)) { tl = new List<int>(); T[L] = tl; }
                    int b0 = V.Count;
                    foreach (var q in cell)
                    {
                        // torn, lumpy meat instead of a flat face: pushed in by noise, but not at the skin or where faces meet
                        float amp = Mathf.Min(Mathf.Min(EdgeDist(f2, q), Depth(q)) * 0.9f, 0.007f);
                        float nz = Mathf.PerlinNoise(q.x * 140f + n.x * 37f, q.y * 140f + n.z * 37f) * 0.7f + Mathf.PerlinNoise(q.x * 420f + 5f, q.y * 420f + n.y * 50f) * 0.3f;
                        V.Add(To3(q) + n * amp * nz); UV.Add(q / 0.045f);
                    }
                    for (int f = 1; f + 1 < cell.Count; f++)
                    {
                        tl.Add(b0); tl.Add(b0 + f); tl.Add(b0 + f + 1);           // both sides: the wound and the chunk
                        tl.Add(b0); tl.Add(b0 + f + 1); tl.Add(b0 + f);
                    }
                }
        }
        static float EdgeDist(List<Vector2> f, Vector2 p)
        {
            float best = float.MaxValue;
            for (int e = 0; e < f.Count; e++)
            {
                Vector2 a = f[e], ab = f[(e + 1) % f.Count] - a; float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-12f, ab.sqrMagnitude));
                best = Mathf.Min(best, (a + ab * t - p).magnitude);
            }
            return best;
        }
        static void ClipConvex(List<Vector2> poly, List<Vector2> clip)
        {
            float sgn = Mathf.Sign(Cross2(clip));
            var tmp = new List<Vector2>(poly.Count + 4);
            for (int e = 0; e < clip.Count && poly.Count >= 3; e++)
            {
                Vector2 a = clip[e], ed = clip[(e + 1) % clip.Count] - a;
                float S(Vector2 p) { var c = p - a; return (ed.x * c.y - ed.y * c.x) * sgn; }
                tmp.Clear();
                for (int k = 0; k < poly.Count; k++)
                {
                    Vector2 p = poly[k], q = poly[(k + 1) % poly.Count]; float sp = S(p), sq = S(q);
                    if (sp >= 0f) tmp.Add(p);
                    if ((sp >= 0f) != (sq >= 0f)) tmp.Add(Vector2.Lerp(p, q, sp / (sp - sq)));
                }
                poly.Clear(); poly.AddRange(tmp);
            }
        }
        static float Cross2(List<Vector2> f) { float s = 0f; for (int i = 0; i < f.Count; i++) { var a = f[i]; var b = f[(i + 1) % f.Count]; s += a.x * b.y - b.x * a.y; } return s; }
        static bool InConvex(List<Vector2> f, Vector2 p)
        {
            float sgn = Mathf.Sign(Cross2(f));
            for (int e = 0; e < f.Count; e++) { Vector2 a = f[e], b = f[(e + 1) % f.Count]; Vector2 ed = b - a, c = p - a; if ((ed.x * c.y - ed.y * c.x) * sgn < -1e-7f) return false; }
            return true;
        }

        // ---------------------------------------------------------------- reset
        public static void Restore(Creature c)
        {
            if (c == null) return;
            if (caps.TryGetValue(c, out var cl)) { foreach (var g in cl) if (g != null) Object.Destroy(g); caps.Remove(c); }
        }
    }
}
