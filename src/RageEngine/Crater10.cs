// Rage Engine 1.0 - procedural chunks, wounds that get worse, and the neck.
//   CHUNK     where a round tears him open, that exact piece of him comes off: smooth torn edge, skull and brain (or jaw,
//             or meat and bone) underneath, sized by the gun, the range and the angle. The piece flies off with his own
//             skin on it. If the hole couldn't be closed cleanly nothing is cut and he only gets the decal.
//   STAGES    a second round in the same spot makes the wound bigger, a third tears the chunk out.
//   NECK      a head that's blown off comes off the game's own way, and the neck is finished with meat, windpipe,
//             spine and cord, set on the real cut.
using System.Collections.Generic;
using ThunderRoad;
using UnityEngine;
using Random = UnityEngine.Random;

namespace RageEngine
{
    public sealed partial class RageEngineScript
    {
        internal sealed class Spot10 { public RagdollPart part; public Vector3 local; public float r; public int hits; }
        static int craterFrame10 = -1;

        static Material CraterMat10(string key)
        {
            if (craterMats10.TryGetValue(key, out var m) && m != null) return m;
            var tx = GoreTex.MeshTex(key + ".png"); return craterMats10[key] = tx != null ? Mats.MakeTextured(tx, null, Color.white, 0.55f, false) : organMat44("RE_FleshChunk");
        }
        static readonly Dictionary<string, Material> craterMats10 = new Dictionary<string, Material>();

        static Spot10 Near10(List<Spot10> l, RagdollPart part, Vector3 at, float extra)
        {
            foreach (var x in l) if (x.part == part && (part.transform.TransformPoint(x.local) - at).magnitude < x.r + extra) return x;
            return null;
        }

        /// How many rounds have now landed in this spot (1, 2, 3...).
        static int Stage10(NpcState s, RagdollPart part, Vector3 at)
        {
            var x = Near10(s.stages10, part, at, 0.028f);
            if (x == null) { if (s.stages10.Count > 24) s.stages10.RemoveAt(0); s.stages10.Add(new Spot10 { part = part, local = part.transform.InverseTransformPoint(at), r = 0.012f, hits = 1 }); return 1; }
            return ++x.hits;
        }

        sealed class Work10 { public SkinnedMeshRenderer r; public Mesh src; public Carve.Store st; public CraterCore10.Cut cut; public List<string> names = new List<string>(); public List<(int shape, float weight)> frames = new List<(int, float)>(); public float dist; public bool hair; }

        /// Takes the chunk out of him. outward: straight out of his skin there. False = nothing was changed.
        bool Crater10(NpcState s, RagdollPart part, Vector3 at, Vector3 outward, float R, float D, string tex, Vector3 throwDir)
        {
            var c = s.creature; if (c == null || part == null || part.isSliced || ExternalGore || s.craters10.Count >= 5 || craterFrame10 == Time.frameCount) return false;
            if (Near10(s.craters10, part, at, R * 0.9f) != null) return false;                       // that bit is already gone
            craterFrame10 = Time.frameCount; using var step11 = new Step11("crater10"); float clock = Time.realtimeSinceStartup;
            bool head = Has(part.type, RagdollPart.Type.Head); var box = new Bounds(at, Vector3.one * (R + D) * 2.4f);
            var all = new List<Work10>(); var baked = new Mesh();
            try
            {
                foreach (var r in c.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    if (r == null || !r.enabled || r.sharedMesh == null || !r.bounds.Intersects(box)) continue;
                    var src = r.sharedMesh; if (!src.isReadable || src.vertexCount > 40000) { Log($"chunk: '{r.name}' can't be cut ({(src.isReadable ? "too big" : "locked mesh")})"); continue; }
                    r.BakeMesh(baked, true); var bv = baked.vertices; if (bv.Length != src.vertexCount) continue;
                    var w = new Work10 { r = r, src = src, st = new Carve.Store(), dist = float.MaxValue }; var st = w.st; var m = r.transform.localToWorldMatrix;
                    string nm = r.name.ToLowerInvariant(); w.hair = nm.Contains("hair") || nm.Contains("lash") || nm.Contains("brow") || nm.Contains("beard") || nm.Contains("eye") || nm.Contains("teeth") || nm.Contains("mouth");
                    bool near = false; float rr = (R + D) * (R + D) * 6f; src.GetVertices(st.pos);
                    for (int i = 0; i < bv.Length; i++) { var p = m.MultiplyPoint3x4(bv[i]); st.world.Add(p); if ((p - at).sqrMagnitude < rr) near = true; }
                    if (!near) continue;
                    src.GetNormals(st.nrm); st.hasN = st.nrm.Count == st.pos.Count; src.GetTangents(st.tan); st.hasT = st.tan.Count == st.pos.Count;
                    for (int ch = 0; ch < 4; ch++) { var l = new List<Vector4>(); src.GetUVs(ch, l); if (l.Count == st.pos.Count) st.uv[ch] = l; }
                    src.GetColors(st.col); st.hasC = st.col.Count == st.pos.Count; var bw = src.boneWeights; st.hasBW = bw != null && bw.Length == st.pos.Count; if (st.hasBW) st.bw.AddRange(bw);
                    st.baseCount = st.pos.Count;
                    for (int b = 0; b < src.blendShapeCount; b++)
                    {
                        w.names.Add(src.GetBlendShapeName(b));
                        for (int f = 0; f < src.GetBlendShapeFrameCount(b); f++)
                        {
                            var dv = new Vector3[st.baseCount]; var dn = new Vector3[st.baseCount]; var dt = new Vector3[st.baseCount]; src.GetBlendShapeFrameVertices(b, f, dv, dn, dt);
                            st.bsV.Add(dv); st.bsN.Add(dn); st.bsT.Add(dt); st.bsVx.Add(new List<Vector3>()); st.bsNx.Add(new List<Vector3>()); st.bsTx.Add(new List<Vector3>()); w.frames.Add((b, src.GetBlendShapeFrameWeight(b, f)));
                        }
                    }
                    var tris = new List<int>[src.subMeshCount]; for (int sm = 0; sm < tris.Length; sm++) { tris[sm] = new List<int>(); src.GetTriangles(tris[sm], sm); }
                    w.cut = CraterCore10.Run(st.world, st.Lerp, tris, at, outward, R, D, s.craters10.Count * 17 + c.GetInstanceID() % 97, head, !w.hair);
                    if (w.cut == null) continue;
                    foreach (var g in w.cut.gone) foreach (int i in g) w.dist = Mathf.Min(w.dist, (st.world[i] - at).sqrMagnitude);
                    all.Add(w);
                }
            }
            finally { Destroy10(baked); }
            Work10 main = null; foreach (var w in all) if (!w.hair && (main == null || w.dist < main.dist)) main = w;      // the layer the round really went through
            if (main == null || !main.cut.closed || main.cut.capT.Count == 0) { Log($"{WhoIs(s)}: chunk SKIPPED on his {part.type} ({(main == null ? "no mesh there" : "edge wouldn't close")})"); return false; }

            foreach (var w in all) Write10(c, w);
            // ---- what's underneath
            var bone = part.meshBone != null ? part.meshBone : part.transform; var cu = main.cut; var mat = CraterMat10(tex);
            var go = new GameObject("RageEngine_Crater"); go.transform.SetParent(bone, false);
            var lv = new List<Vector3>(cu.capV.Count); foreach (var v in cu.capV) lv.Add(go.transform.InverseTransformPoint(v));
            var cm = new Mesh { name = "RageEngine_Crater" }; cm.SetVertices(lv); cm.SetUVs(0, cu.capU); cm.SetTriangles(cu.capT, 0); cm.RecalculateNormals(); cm.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh = cm; var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            s.boneMeshes.Add(go); s.craters10.Add(new Spot10 { part = part, local = part.transform.InverseTransformPoint(at), r = R });
            { if (On("crater.piece")) try { Piece10(main, mat, at, outward, throwDir, c, R); } catch (System.Exception __ge) { Fail42("crater.piece", __ge); } }
            { if (On("crater.fx")) try
            {
                Stamp(c, at, R * 2.6f, "blood_splatter", 0.9f); BloodBurst78(at, outward, bone, Mathf.Clamp(R / 0.03f, 0.8f, 2.2f), c); Mist79(at, throwDir, Mathf.Clamp(R / 0.03f, 0.8f, 2f)); WallBlood94(at, throwDir, R * 10f, c);
                if (head && tex == "RE_CraterHead") { SpawnGoreModels(at, throwDir, "RE_Skull_Frag", Random.Range(2, 5), SkullMat(), 1.3f, c); SpawnGoreModels(at, throwDir, "RE_Brain", Random.Range(1, 3), BrainMat(), 1.1f, c); }
                else SpawnGoreModels(at, throwDir, "RE_BoneChip", Random.Range(1, 4), organMat44("RE_BoneChip"), 1.3f, c);
            } catch (System.Exception __ge) { Fail42("crater.fx", __ge); } }
            Log($"{WhoIs(s)}: a {R * 200f:0} cm chunk out of his {part.type} ({(Time.realtimeSinceStartup - clock) * 1000f:0} ms{(main.cut.patched ? ", patched rim" : "")})");
            return true;
        }
        static void Destroy10(Object o) { if (o != null) Object.Destroy(o); }

        static void Write10(Creature c, Work10 w)
        {
            var st = w.st; var m = HeadDeform.Editable(c, w.r); var bind = m.bindposes; int subs = m.subMeshCount;
            m.Clear(false); if (st.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(st.pos); if (st.hasN) m.SetNormals(st.nrm); if (st.hasT) m.SetTangents(st.tan); for (int ch = 0; ch < 4; ch++) if (st.uv[ch] != null) m.SetUVs(ch, st.uv[ch]); if (st.hasC) m.SetColors(st.col);
            if (st.hasBW) m.boneWeights = st.bw.ToArray(); m.bindposes = bind; m.subMeshCount = subs;
            for (int sm = 0; sm < subs; sm++) m.SetTriangles(w.cut.keep[sm], sm, false);
            m.ClearBlendShapes();
            for (int f = 0; f < w.frames.Count; f++)
            {
                Vector3[] Grow(Vector3[] a, List<Vector3> x) { var o = new Vector3[st.Count]; System.Array.Copy(a, o, st.baseCount); x.CopyTo(o, st.baseCount); return o; }
                m.AddBlendShapeFrame(w.names[w.frames[f].shape], w.frames[f].weight, Grow(st.bsV[f], st.bsVx[f]), Grow(st.bsN[f], st.bsNx[f]), Grow(st.bsT[f], st.bsTx[f]));
            }
            m.RecalculateBounds(); w.r.sharedMesh = m; HeadDeform.Rebuilt10(c, w.r);
        }

        /// The piece that came off: his skin on one side, the same torn meat on the other. No gaps in it.
        static void Piece10(Work10 w, Material inside, Vector3 at, Vector3 outward, Vector3 throwDir, Creature c, float R)
        {
            var V = new List<Vector3>(); var U = new List<Vector2>(); var map = new Dictionary<int, int>(); var subs = new List<List<int>>(); var mats = new List<Material>(); var own = w.r.sharedMaterials; Vector3 mid = Vector3.zero;
            for (int sm = 0; sm < w.cut.gone.Length; sm++)
            {
                if (w.cut.gone[sm].Count == 0) continue; var t = new List<int>();
                foreach (int i in w.cut.gone[sm]) { if (!map.TryGetValue(i, out int k)) { map[i] = k = V.Count; V.Add(w.st.world[i]); mid += w.st.world[i]; var u = w.st.uv[0] != null ? w.st.uv[0][i] : Vector4.zero; U.Add(new Vector2(u.x, u.y)); } t.Add(k); }
                subs.Add(t); mats.Add(sm < own.Length ? own[sm] : inside);
            }
            if (V.Count == 0) return; mid /= V.Count; int b0 = V.Count; V.AddRange(w.cut.capV); U.AddRange(w.cut.capU);
            var under = new List<int>(); for (int i = 0; i + 2 < w.cut.capT.Count; i += 3) { under.Add(b0 + w.cut.capT[i]); under.Add(b0 + w.cut.capT[i + 2]); under.Add(b0 + w.cut.capT[i + 1]); }
            subs.Add(under); mats.Add(inside); for (int i = 0; i < V.Count; i++) V[i] -= mid;
            var m = new Mesh { name = "RageEngine_Chunk" }; m.SetVertices(V); m.SetUVs(0, U); m.subMeshCount = subs.Count; for (int i = 0; i < subs.Count; i++) m.SetTriangles(subs[i], i, false); m.RecalculateNormals(); m.RecalculateBounds();
            while (goreModels.Count > 0 && (goreModels.Count >= PerfGorePieces || goreModels[0] == null)) { if (goreModels[0] != null) Object.Destroy(goreModels[0]); goreModels.RemoveAt(0); }
            var go = new GameObject("RageEngine_Chunk"); go.transform.position = mid + outward * 0.015f; go.AddComponent<MeshFilter>().sharedMesh = m;
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterials = mats.ToArray(); mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var bc = go.AddComponent<BoxCollider>(); bc.size = Vector3.Max(m.bounds.size, Vector3.one * 0.01f); bc.center = m.bounds.center; foreach (var b in c.ragdoll.GetComponentsInChildren<Collider>()) if (b != null) Physics.IgnoreCollision(bc, b, true);
            var rb = go.AddComponent<Rigidbody>(); rb.mass = 0.08f; rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.AddForce((throwDir.normalized + outward * 0.4f + Random.insideUnitSphere * 0.3f).normalized * Random.Range(3f, 6f) + Vector3.up, ForceMode.VelocityChange); rb.AddTorque(Random.insideUnitSphere * 14f, ForceMode.VelocityChange);
            goreModels.Add(go); Object.Destroy(go, 60f); Object.Destroy(m, 61f);
        }

        // ---------------------------------------------------------------- heads
        /// A shot to the head that didn't take the whole head: the chunk, by gun, range and angle. True = the head is gone after all.
        bool HeadCrater10(NpcState s, RagdollPart head, Vector3 entry, Vector3 dir, bool shotgun, bool big, float dist)
        {
            var c = s.creature; if (!SkinPaint.SurfaceAt(c, entry, dir, out var p, out var n, out _)) { p = entry; n = entry - head.transform.position; n = n.sqrMagnitude > 1e-6f ? n.normalized : -dir; }
            Vector3 mid = head.transform.position; bool through = ExitPoint62(head, entry, dir, out var ex); float path = through ? (ex - entry).magnitude : 0.2f;
            Vector3 at = p, o = n; float R;
            if (shotgun) { R = Mathf.Lerp(0.055f, 0.034f, Mathf.Clamp01((dist - 2.5f) / 6f)); }
            else if (path < 0.09f || -Vector3.Dot(dir, n) < 0.45f)
            {   // the corner of his head: that corner goes
                Vector3 q = through ? (entry + ex) * 0.5f : p, away = q - (mid + (c.centerEyes != null ? c.centerEyes.up : Vector3.up) * 0.06f); away = away.sqrMagnitude > 1e-6f ? away.normalized : n;
                if (SkinPaint.SurfaceAt(c, q + away * 0.03f, -away, out var gp, out var gn, out _)) { at = gp; o = gn; } R = big ? Random.Range(0.042f, 0.05f) : Random.Range(0.03f, 0.036f);
            }
            else
            {   // clean through: small hole in, the back of his head comes out
                if (!through) ex = entry + dir * 0.17f;
                if (!SkinPaint.SurfaceAt(c, ex, -dir, out var xp, out var xn, out _)) { xp = ex; xn = ex - mid; xn = xn.sqrMagnitude > 1e-6f ? xn.normalized : dir; }
                at = xp; o = xn; R = big ? Random.Range(0.044f, 0.056f) : Random.Range(0.025f, 0.033f);
            }
            var e = c.centerEyes; Vector3 up = e != null ? e.up : head.transform.up; bool face = e != null && Vector3.Dot(at - e.position, up) < -0.015f;
            bool again = Near10(s.craters10, head, at, R * 0.9f) != null;
            if (Crater10(s, head, at, o, R, R * 0.82f, face ? "RE_CraterJaw" : "RE_CraterHead", shotgun ? (-dir + o) : (dir + o * 0.5f))) s.headLoss10 += R * R * 160f;
            else if (again) s.headLoss10 += 0.34f;
            return s.headLoss10 > 1f;                                                             // not enough left to hold together
        }

        // ---------------------------------------------------------------- the neck
        /// Before the head comes off: where the cut will be, kept relative to the neck.
        internal static NeckStump10 PlanNeck10(NpcState s, RagdollPart head)
        {
            var c = s.creature; var neck = PartOf(c, RagdollPart.Type.Neck) ?? head.parentPart; if (neck == null || neck == head) return null;
            Vector3 pos = head.transform.position, dir = Vector3.up; try { head.GetSlicePositionAndDirection(out pos, out dir); } catch (System.Exception e) { Fail42("neck.plane", e); }
            var bone = neck.meshBone != null ? neck.meshBone : neck.transform; Vector3 up = (head.transform.position - bone.position); up = up.sqrMagnitude > 1e-6f ? up.normalized : c.transform.up;
            if (dir.sqrMagnitude < 0.01f) dir = up; dir.Normalize(); if (Vector3.Dot(dir, up) < 0f) dir = -dir; if (Vector3.Dot(dir, up) < 0.5f) dir = up;
            Vector3 fw = Vector3.ProjectOnPlane(c.centerEyes != null ? c.centerEyes.forward : c.transform.forward, dir); if (fw.sqrMagnitude < 1e-4f) fw = Vector3.ProjectOnPlane(c.transform.up, dir);
            var go = new GameObject("RageEngine_NeckStump"); go.transform.SetParent(bone, false); go.transform.position = pos; go.transform.rotation = Quaternion.LookRotation(fw.normalized, dir);
            var n = go.AddComponent<NeckStump10>(); n.c = c; n.neck = neck; n.head = head; n.at = Time.time + 0.12f; s.boneMeshes.Add(go); return n;
        }
        internal static void NeckModel10(Transform t, string model, Material m)
        {
            var mesh = BoneModels.Get(model); if (mesh == null) { Log("neck: model " + model + " missing"); return; }
            var g = new GameObject(model); g.transform.SetParent(t, false); g.AddComponent<MeshFilter>().sharedMesh = mesh; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        internal static void DressNeck10(Transform t) { NeckModel10(t, "RE_NeckStump", CraterMat10("RE_NeckStump")); NeckModel10(t, "RE_NeckSpine", organMat44("RE_Bone")); NeckModel10(t, "RE_NeckCord", organMat44("RE_Tendon")); }
        internal static void NeckSpurt10(Transform t, float k, Creature c) { BloodBurst78(t.position, t.up, t, k, c); }

        /// The severed bit has burst: hide what the game cut off, and only that.
        internal static bool HideCut10(RagdollPart part)
        {
            if (part == null || !part.isSliced || part.slicedMeshRoot == null) return false; bool any = false;
            foreach (var r in part.slicedMeshRoot.GetComponentsInChildren<Renderer>(true)) if (r != null) { r.enabled = false; any = true; }
            return any;
        }
    }

    /// Sits on the neck and, once the game has made its cut, fits the stump to the hole that's really there.
    public sealed class NeckStump10 : MonoBehaviour
    {
        internal Creature c; internal RagdollPart neck, head; internal float at; bool done; float next; int spurts;
        void Update()
        {
            if (c == null) { Destroy(gameObject); return; }
            if (!done)
            {
                if (Time.time < at) return; done = true;
                try { RageEngineScript.HideCut10(head); Fit(); RageEngineScript.DressNeck10(transform); } catch (System.Exception e) { RageEngineScript.Fail42("neck.fit", e); }
                next = Time.time;
            }
            if (spurts < 9 && Time.time >= next) { spurts++; next = Time.time + 0.28f + spurts * 0.05f; try { RageEngineScript.NeckSpurt10(transform, Mathf.Lerp(1.5f, 0.4f, spurts / 9f), c); } catch { spurts = 99; } }
        }
        /// The top of what's left of his neck, measured: how high, where the middle is, how wide.
        void Fit()
        {
            var baked = new Mesh(); var pts = new List<Vector3>();
            foreach (var r in c.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (r == null || !r.enabled || r.sharedMesh == null || (head != null && head.slicedMeshRoot != null && r.transform.IsChildOf(head.slicedMeshRoot))) continue;
                string n = r.name.ToLowerInvariant(); if (n.Contains("hair") || n.Contains("eye") || n.Contains("lash") || n.Contains("torso") || n.Contains("cloth")) continue;
                r.BakeMesh(baked, true); var m = r.transform.localToWorldMatrix;
                foreach (var v in baked.vertices) { var l = Quaternion.Inverse(transform.rotation) * (m.MultiplyPoint3x4(v) - transform.position); if (l.x * l.x + l.z * l.z < 0.0072f && l.y > -0.07f && l.y < 0.05f) pts.Add(l); }
            }
            Destroy(baked); if (pts.Count < 12) { RageEngineScript.Log("neck: nothing to measure, using the cut the game reported"); return; }
            pts.Sort((a, b) => b.y.CompareTo(a.y)); float top = pts[Mathf.Min(pts.Count / 25, pts.Count - 1)].y; Vector3 mid = Vector3.zero; int k = 0;
            foreach (var p in pts) if (p.y > top - 0.01f) { mid += p; k++; } if (k < 6) return; mid /= k; float w = 0f; foreach (var p in pts) if (p.y > top - 0.01f) w = Mathf.Max(w, new Vector2(p.x - mid.x, p.z - mid.z).magnitude);
            float sc = Mathf.Clamp(w / 0.055f, 0.8f, 1.35f); transform.position += transform.rotation * new Vector3(mid.x, top - 0.001f, mid.z); transform.localScale = Vector3.one * sc;
            RageEngineScript.Log($"neck: stump fitted ({w * 100f:0.0} cm wide side to middle, {top * 100f:0.0} cm from the planned cut)");
        }
    }
}
