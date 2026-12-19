// Deadeye - clothes and gear made from the user's own models, worn by NPCs without a Unity build.
// tools/deadeye/gear_blender.py fits each piece onto the game's real male and female bodies (from the official SDK) and writes it as
// a skinned garment (mod/Deadeye/Gear/<HumanMale|HumanFemale>_<Name>.deg): vertices in the rig's armature space, skin weights by bone
// name, and where a few of the rig's bones sit. Here the garment is turned into a mesh in the body's own mesh space - the bones'
// bind poses say where those same bones sit there, which fixes the transform exactly - and skinned to the NPC's own bones, so it moves
// with him like anything he wears. One mesh per garment and body is shared by every NPC wearing it.
//   Shaman    - deer skull headdress, beads, bangles, pipe          War Chief - warbonnet
//   Frontier  - cowboy hat and boots (when the Wild West Armor Pack isn't dressing them already)
using System.Collections.Generic;
using System.IO;
using ThunderRoad;
using UnityEngine;

namespace Deadeye
{
    internal static class Gear
    {
        const string Prefix = "Deadeye_Gear_";
        sealed class Garment
        {
            public string[] refNames; public Vector3[] refPos; public string[] bones; public string albedo, normal; public float rough, metal; public bool cutout;
            public Vector3[] v, n; public Vector2[] uv; public byte[] bi; public float[] bw; public int[] tris;
            public Matrix4x4[] bind;                       // 0.35: the garment's own bind pose per bone (garments taken from rigged clothes)
        }
        static readonly Dictionary<string, Garment> files = new Dictionary<string, Garment>();
        static readonly Dictionary<(string, Mesh), Mesh> meshes = new Dictionary<(string, Mesh), Mesh>();
        static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
        static readonly HashSet<string> missing = new HashSet<string>();

        static Garment Load(string file)
        {
            if (files.TryGetValue(file, out var g)) return g;
            files[file] = null;
            string p = Path.Combine(DeadeyeScript.modFolder ?? "", "Gear", file + ".deg");
            if (!File.Exists(p)) { if (missing.Add(file)) DeadeyeScript.Log("gear: no " + file); return null; }
            return files[file] = Read(p);
        }
        static Garment Read(string p)
        {
            Garment g;
            using (var r = new BinaryReader(File.OpenRead(p)))
            {
                if (new string(r.ReadChars(4)) != "DEG1") return null;
                string S() { int n = r.ReadInt32(); return System.Text.Encoding.UTF8.GetString(r.ReadBytes(n)); }
                g = new Garment();
                int nr = r.ReadInt32(); g.refNames = new string[nr]; g.refPos = new Vector3[nr];
                for (int i = 0; i < nr; i++) { g.refNames[i] = S(); g.refPos[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); }
                int nb = r.ReadInt32(); g.bones = new string[nb]; for (int i = 0; i < nb; i++) g.bones[i] = S();
                g.albedo = S(); g.normal = S(); g.rough = r.ReadSingle(); g.metal = r.ReadSingle(); g.cutout = r.ReadInt32() != 0;
                int nv = r.ReadInt32(), nt = r.ReadInt32();
                g.v = new Vector3[nv]; g.n = new Vector3[nv]; g.uv = new Vector2[nv]; g.bi = new byte[nv * 4]; g.bw = new float[nv * 4]; g.tris = new int[nt * 3];
                for (int i = 0; i < nv; i++) g.v[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                for (int i = 0; i < nv; i++) g.n[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                for (int i = 0; i < nv; i++) g.uv[i] = new Vector2(r.ReadSingle(), r.ReadSingle());
                for (int i = 0; i < nv; i++) { for (int k = 0; k < 4; k++) g.bi[i * 4 + k] = r.ReadByte(); for (int k = 0; k < 4; k++) g.bw[i * 4 + k] = r.ReadSingle(); }
                for (int i = 0; i < nt * 3; i++) g.tris[i] = r.ReadInt32();
                if (r.BaseStream.Position + 8 <= r.BaseStream.Length && new string(r.ReadChars(4)) == "BIND")
                {
                    int nbp = r.ReadInt32(); g.bind = new Matrix4x4[nbp];
                    for (int i = 0; i < nbp; i++) { var m = new Matrix4x4(); for (int k = 0; k < 16; k++) m[k / 4, k % 4] = r.ReadSingle(); g.bind[i] = m; }
                }
            }
            return g;
        }

        // ------------------------------------------------------------------ armature space -> the body's mesh space
        /// Least squares: the affine map that takes the rig's bone positions (armature space, from Blender) to where the bind poses put
        /// the same bones in this body's mesh space. Needs four bones that aren't all in one plane (head, feet, toes, knees...).
        static bool Fit(Garment g, SkinnedMeshRenderer body, out Matrix4x4 A)
        {
            A = Matrix4x4.identity;
            var bp = body.sharedMesh.bindposes; var bones = body.bones;
            var src = new List<Vector3>(); var dst = new List<Vector3>();
            for (int i = 0; i < g.refNames.Length; i++)
            {
                int k = IndexOf(bones, g.refNames[i]); if (k < 0 || k >= bp.Length) continue;
                src.Add(g.refPos[i]); dst.Add(bp[k].inverse.MultiplyPoint3x4(Vector3.zero));
            }
            if (src.Count < 4) return false;
            // normal equations: [x y z 1] rows -> solve (X^T X) a = X^T d for each output axis
            var M = new double[4, 4]; var R = new double[3, 4];
            for (int i = 0; i < src.Count; i++)
            {
                double[] x = { src[i].x, src[i].y, src[i].z, 1 };
                for (int a = 0; a < 4; a++) { for (int b = 0; b < 4; b++) M[a, b] += x[a] * x[b]; R[0, a] += x[a] * dst[i].x; R[1, a] += x[a] * dst[i].y; R[2, a] += x[a] * dst[i].z; }
            }
            var inv = Invert4(M); if (inv == null) return false;
            for (int row = 0; row < 3; row++)
                for (int col = 0; col < 4; col++)
                {
                    double s = 0; for (int k = 0; k < 4; k++) s += inv[col, k] * R[row, k];
                    A[row, col] = (float)s;
                }
            A[3, 0] = 0; A[3, 1] = 0; A[3, 2] = 0; A[3, 3] = 1;
            return true;
        }
        static double[,] Invert4(double[,] m)
        {
            var a = new double[4, 8];
            for (int i = 0; i < 4; i++) { for (int j = 0; j < 4; j++) a[i, j] = m[i, j]; a[i, 4 + i] = 1; }
            for (int c = 0; c < 4; c++)
            {
                int p = c; for (int r = c + 1; r < 4; r++) if (System.Math.Abs(a[r, c]) > System.Math.Abs(a[p, c])) p = r;
                if (System.Math.Abs(a[p, c]) < 1e-12) return null;
                for (int j = 0; j < 8; j++) { var t = a[c, j]; a[c, j] = a[p, j]; a[p, j] = t; }
                double d = a[c, c]; for (int j = 0; j < 8; j++) a[c, j] /= d;
                for (int r = 0; r < 4; r++) if (r != c) { double f = a[r, c]; for (int j = 0; j < 8; j++) a[r, j] -= f * a[c, j]; }
            }
            var o = new double[4, 4]; for (int i = 0; i < 4; i++) for (int j = 0; j < 4; j++) o[i, j] = a[i, 4 + j];
            return o;
        }
        static int IndexOf(Transform[] bones, string name)
        {
            for (int i = 0; i < bones.Length; i++) if (bones[i] != null && bones[i].name == name) return i;
            return -1;
        }

        static Mesh Build(string file, Garment g, SkinnedMeshRenderer body, out Transform[] boneList, out string why)
        {
            boneList = null; why = null;
            var bones = body.bones; var bp = body.sharedMesh.bindposes;
            var idx = new int[g.bones.Length];
            for (int i = 0; i < g.bones.Length; i++) { idx[i] = IndexOf(bones, g.bones[i]); if (idx[i] < 0) { why = "the body has no bone " + g.bones[i]; return null; } }
            boneList = new Transform[g.bones.Length]; for (int i = 0; i < idx.Length; i++) boneList[i] = bones[idx[i]];
            if (meshes.TryGetValue((file, body.sharedMesh), out var have)) return have;
            Matrix4x4 A = Matrix4x4.identity;
            Matrix4x4[] via = null, viaN = null;
            if (g.bind != null && g.bind.Length == g.bones.Length)
            {
                // 0.35: carried over bone by bone - each part of the garment sits on its own bone exactly as it sat on the body it was
                // made for, so it follows this body's proportions and rest pose (feet in the boots, arms in the sleeves)
                via = new Matrix4x4[g.bones.Length];
                for (int i = 0; i < via.Length; i++) via[i] = bp[idx[i]].inverse * g.bind[i];
                viaN = new Matrix4x4[via.Length]; for (int i = 0; i < via.Length; i++) viaN[i] = via[i].inverse.transpose;
                int hips = System.Array.IndexOf(g.bones, "Hips"); A = via[hips >= 0 ? hips : 0];
            }
            else if (!Fit(g, body, out A)) { why = "not enough of the rig's bones to place it"; return null; }
            var L = (Matrix4x4)A; var N = L.inverse.transpose;
            int nv = g.v.Length;
            var v = new Vector3[nv]; var n = new Vector3[nv]; var bw = new BoneWeight[nv];
            for (int i = 0; i < nv; i++)
            {
                if (via != null)
                {
                    Vector3 p = Vector3.zero, q = Vector3.zero;
                    for (int k = 0; k < 4; k++)
                    {
                        float w = g.bw[i * 4 + k]; if (w <= 0f) continue; var M = via[g.bi[i * 4 + k]];
                        p += w * M.MultiplyPoint3x4(g.v[i]); q += w * viaN[g.bi[i * 4 + k]].MultiplyVector(g.n[i]);
                    }
                    v[i] = p; n[i] = q.normalized;
                }
                else { v[i] = A.MultiplyPoint3x4(g.v[i]); n[i] = N.MultiplyVector(g.n[i]).normalized; }
                bw[i] = new BoneWeight { boneIndex0 = g.bi[i * 4], weight0 = g.bw[i * 4], boneIndex1 = g.bi[i * 4 + 1], weight1 = g.bw[i * 4 + 1],
                                         boneIndex2 = g.bi[i * 4 + 2], weight2 = g.bw[i * 4 + 2], boneIndex3 = g.bi[i * 4 + 3], weight3 = g.bw[i * 4 + 3] };
            }
            var tris = (int[])g.tris.Clone();
            float det = A.m00 * (A.m11 * A.m22 - A.m12 * A.m21) - A.m01 * (A.m10 * A.m22 - A.m12 * A.m20) + A.m02 * (A.m10 * A.m21 - A.m11 * A.m20);
            if (det < 0) for (int t = 0; t < tris.Length; t += 3) { int s = tris[t + 1]; tris[t + 1] = tris[t + 2]; tris[t + 2] = s; }   // mirrored: keep the outside out
            var mesh = new Mesh { name = "Deadeye_" + file };
            if (nv > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.vertices = v; mesh.normals = n; mesh.uv = g.uv; mesh.triangles = tris; mesh.boneWeights = bw;
            var bind = new Matrix4x4[idx.Length]; for (int i = 0; i < idx.Length; i++) bind[i] = bp[idx[i]];
            mesh.bindposes = bind;
            mesh.RecalculateBounds(); mesh.RecalculateTangents();
            mesh.UploadMeshData(true);                                                          // to the GPU, no copy kept
            meshes[(file, body.sharedMesh)] = mesh;
            DeadeyeScript.Log($"gear: {file} built ({nv} verts, {tris.Length / 3} tris, scale {new Vector3(A.m00, A.m11, A.m22)})");
            return mesh;
        }

        /// A static prop (mod/Deadeye/Props/<name>.deg, no rig bones): its mesh and material, shared.
        internal static bool Prop(string name, out Mesh mesh, out Material mat) => Static("Props", name, out mesh, out mat);
        /// A static mesh from mod/Deadeye/<folder>/<name>.deg. readable = kept on the CPU too (needed by a MeshCollider / the navmesh).
        internal static bool Static(string folder, string name, out Mesh mesh, out Material mat, bool readable = false, bool wantMat = true)
        {
            mesh = null; mat = null;
            string key = folder + "/" + name;
            if (!files.TryGetValue(key, out var g))
            {
                files[key] = null;
                string p = Path.Combine(DeadeyeScript.modFolder ?? "", folder, name + ".deg");
                if (!File.Exists(p)) { DeadeyeScript.Log("static mesh: no " + key); return false; }
                g = Read(p); files[key] = g;
            }
            if (g == null) return false;
            if (!meshes.TryGetValue((key, null), out mesh))
            {
                mesh = new Mesh { name = "Deadeye_" + name };
                if (g.v.Length > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.vertices = g.v; mesh.normals = g.n; mesh.uv = g.uv; mesh.triangles = g.tris;
                mesh.RecalculateBounds(); if (!readable) mesh.UploadMeshData(true);
                meshes[(key, null)] = mesh;
            }
            if (!wantMat) return true;
            mat = Mat(g, Color.white, null);
            return mat != null;
        }

        /// The game's own lit material (from what NPCs wear), copied and given our textures - the surest way to get a shader the
        /// game really has on the Quest; Unity's URP Lit if there's none to copy.
        static Material donor; static bool donorLooked, noShaderLogged;
        internal static void NoteDonor(Creature c)
        {
            if (donor != null || c == null) return;
            foreach (var r in c.GetComponentsInChildren<Renderer>(false))
            {
                if (r == null || r.name.StartsWith("Deadeye")) continue;
                foreach (var m in r.sharedMaterials)
                {
                    if (m == null || m.shader == null || m.renderQueue > 2450) continue;
                    var sn = (m.shader.name + " " + m.name).ToLowerInvariant();
                    if (!sn.Contains("lit") || sn.Contains("skin") || sn.Contains("hair") || sn.Contains("eye") || sn.Contains("head") || sn.Contains("body")) continue;
                    if (!(m.HasProperty("_BaseMap") || m.HasProperty("_MainTex"))) continue;
                    donor = m; DeadeyeScript.Log($"gear: drawn with {m.shader.name} (from {m.name})"); return;
                }
            }
            foreach (var r in c.GetComponentsInChildren<Renderer>(false))                      // second pass: any opaque textured material
            {
                if (r == null || r.name.StartsWith("Deadeye")) continue;
                foreach (var m in r.sharedMaterials)
                {
                    if (m == null || m.shader == null || m.renderQueue > 2450) continue;
                    var sn = (m.shader.name + " " + m.name).ToLowerInvariant();
                    if (sn.Contains("eye") || sn.Contains("hair") || sn.Contains("unlit") || sn.Contains("particle")) continue;
                    if (!(m.HasProperty("_BaseMap") || m.HasProperty("_MainTex"))) continue;
                    donor = m; DeadeyeScript.Log($"gear: drawn with {m.shader.name} (from {m.name}, second pass)"); return;
                }
            }
        }
        static Material Mat(Garment g, Color tint, string albedo)
        {
            albedo = albedo ?? g.albedo;
            string key = albedo + "|" + g.normal + "|" + ColorUtility.ToHtmlStringRGB(tint) + "|" + (donor != null ? donor.shader.name : "urp");
            if (mats.TryGetValue(key, out var m)) return m;
            if (donor != null) m = new Material(donor);
            else
            {
                if (!donorLooked) { donorLooked = true; DeadeyeScript.Log("gear: no game material to copy yet - URP Lit"); }
                Shader sh = null;
                foreach (var sn in new[] { "ThunderRoad/Lit", "Universal Render Pipeline/Lit", "Universal Render Pipeline/Simple Lit", "Universal Render Pipeline/Baked Lit", "Standard" })
                    if ((sh = Shader.Find(sn)) != null) break;
                if (sh == null) { if (!noShaderLogged) { noShaderLogged = true; DeadeyeScript.Log("gear: no shader to draw with yet - will retry"); } return null; }
                m = new Material(sh);
            }
            m.name = "Deadeye_Gear_" + albedo;
            var tex = Visuals.LoadTexture(albedo, TextureWrapMode.Repeat);
            if (tex != null) { m.mainTexture = tex; foreach (var t in new[] { "_BaseMap", "_MainTex", "_BaseColorMap", "_Albedo" }) if (m.HasProperty(t)) { m.SetTexture(t, tex); m.SetTextureScale(t, Vector2.one); m.SetTextureOffset(t, Vector2.zero); } }
            var nt = string.IsNullOrEmpty(g.normal) ? null : Visuals.LoadTexture(g.normal, TextureWrapMode.Repeat);
            foreach (var t in new[] { "_BumpMap", "_NormalMap" }) if (m.HasProperty(t)) m.SetTexture(t, nt);
            if (nt != null) m.EnableKeyword("_NORMALMAP"); else m.DisableKeyword("_NORMALMAP");
            foreach (var t in new[] { "_MetallicGlossMap", "_MaskMap", "_OcclusionMap", "_DetailAlbedoMap", "_DetailNormalMap", "_EmissionMap" }) if (m.HasProperty(t)) m.SetTexture(t, null);
            m.color = tint; if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", tint);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 1f - g.rough);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 1f - g.rough);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", g.metal);
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", Color.black);
            m.DisableKeyword("_EMISSION");
            if (g.cutout) { if (m.HasProperty("_AlphaClip")) m.SetFloat("_AlphaClip", 1f); if (m.HasProperty("_Cutoff")) m.SetFloat("_Cutoff", 0.5f); m.EnableKeyword("_ALPHATEST_ON"); }
            return mats[key] = m;
        }

        /// The body part that carries the whole rig (the one with the most bones).
        static SkinnedMeshRenderer Body(Creature c)
        {
            SkinnedMeshRenderer best = null;
            foreach (var r in c.GetComponentsInChildren<SkinnedMeshRenderer>(false))
            {
                if (r == null || r.sharedMesh == null || r.name.StartsWith("Deadeye")) continue;
                if (best == null || r.bones.Length > best.bones.Length) best = r;
            }
            return best;
        }

        /// Put a garment on an NPC (once). False if it couldn't be.
        internal static bool Wear(Creature c, string name) => Wear(c, name, Color.white, null);
        internal static bool Wear(Creature c, string name, Color tint, string albedo = null)
        {
            if (c == null || !DeadeyeScript.gearOn) return false;
            string who = c.data != null && c.data.gender == CreatureData.Gender.Female ? "HumanFemale" : "HumanMale";
            string file = who + "_" + name;
            foreach (Transform t in c.GetComponentsInChildren<Transform>(true)) if (t.name == Prefix + name) return true;
            var g = Load(file); if (g == null) return false;
            var body = Body(c); if (body == null) return false;
            var mesh = Build(file, g, body, out var boneList, out var why);
            if (mesh == null) { if (missing.Add(file + "|" + why)) DeadeyeScript.Log($"gear: {file} - {why}"); return false; }
            NoteDonor(c);
            var mat = Mat(g, tint, albedo); if (mat == null) return false;
            var go = new GameObject(Prefix + name);
            var tr = go.transform; tr.SetParent(body.transform.parent, false);
            tr.localPosition = body.transform.localPosition; tr.localRotation = body.transform.localRotation; tr.localScale = body.transform.localScale;
            var r = go.AddComponent<SkinnedMeshRenderer>();
            r.sharedMesh = mesh; r.bones = boneList; r.rootBone = body.rootBone; r.sharedMaterial = mat;
            r.quality = SkinQuality.Bone4; r.updateWhenOffscreen = false; r.localBounds = body.localBounds;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;                // like the game's NPC clothes on Quest
            return true;
        }

        // ---- try again: an NPC's body may not be fully built the moment he spawns
        static readonly List<(Creature c, System.Func<bool> act, int left, float at)> retries = new List<(Creature, System.Func<bool>, int, float)>();
        /// Run `act` now; if it fails, again every 0.75 s up to 8 times (while he lives).
        internal static void Try(Creature c, System.Func<bool> act)
        {
            bool ok = false; DeadeyeScript.Guard("gear.try", () => ok = act());
            if (!ok) retries.Add((c, act, 8, Time.time + 0.75f));
        }
        internal static void TickRetries()
        {
            for (int i = retries.Count - 1; i >= 0; i--)
            {
                var r = retries[i];
                if (r.c == null || r.c.isKilled) { retries.RemoveAt(i); continue; }
                if (Time.time < r.at) continue;
                bool ok = false; DeadeyeScript.Guard("gear.retry", () => ok = r.act());
                if (ok || r.left <= 1) { retries.RemoveAt(i); if (!ok) DeadeyeScript.Log($"gear: gave up dressing {r.c.data?.id}"); continue; }
                retries[i] = (r.c, r.act, r.left - 1, Time.time + 0.75f);
            }
        }

        /// A pooled body comes back without anything we gave it last time (and with its own body showing again).
        internal static void Clear(Creature c)
        {
            if (c == null) return;
            foreach (var t in c.GetComponentsInChildren<Transform>(true)) if (t != null && t.name.StartsWith(Prefix)) Object.Destroy(t.gameObject);
            ShowBody(c);
        }

        // ---- a whole outfit that is a body of its own (the Natives' braves): the NPC's own skin and clothes are hidden under it
        static readonly Dictionary<Creature, List<Renderer>> hidden = new Dictionary<Creature, List<Renderer>>();
        internal static bool BodyHidden(Creature c) => c != null && hidden.ContainsKey(c);
        /// Hide only the NPC's own worn pieces whose names say they're in the way (a helmet under a cowboy hat, say).
        internal static void HideWorn(Creature c, params string[] words)
        {
            if (c == null) return;
            if (!hidden.TryGetValue(c, out var list)) hidden[c] = list = new List<Renderer>();
            foreach (var r in c.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (r == null || r.name.StartsWith(Prefix) || !r.enabled || r.GetComponentInParent<Item>() != null) continue;
                string n = (r.name + " " + (r.sharedMaterial != null ? r.sharedMaterial.name : "")).ToLowerInvariant();
                foreach (var w in words) if (n.Contains(w)) { r.enabled = false; list.Add(r); break; }
            }
            if (list.Count == 0) hidden.Remove(c); else wornOnly.Add(c);
        }
        static readonly HashSet<Creature> wornOnly = new HashSet<Creature>();
        internal static void HideBody(Creature c)
        {
            if (c == null) return;
            wornOnly.Remove(c);
            if (!hidden.TryGetValue(c, out var list)) hidden[c] = list = new List<Renderer>();
            foreach (var r in c.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (r == null || r.name.StartsWith(Prefix) || !r.enabled) continue;
                if (r.GetComponentInParent<Item>() != null) continue;                           // a held or holstered weapon stays
                r.enabled = false; list.Add(r);
            }
        }
        internal static void ShowBody(Creature c)
        {
            if (c == null || !hidden.TryGetValue(c, out var list)) return;
            foreach (var r in list) if (r != null) r.enabled = true;
            hidden.Remove(c); wornOnly.Remove(c);
        }
        /// The game turns body parts back on now and then (wardrobe, LOD); keep them off while the outfit is worn.
        internal static void KeepHidden()
        {
            List<Creature> gone = null;
            foreach (var kv in hidden)
            {
                if (kv.Key == null) { (gone ??= new List<Creature>()).Add(kv.Key); continue; }
                if (wornOnly.Contains(kv.Key)) { foreach (var r in kv.Value) if (r != null && r.enabled) r.enabled = false; continue; }
                HideBody(kv.Key);
            }
            if (gone != null) foreach (var c in gone) { hidden.Remove(c); wornOnly.Remove(c); }
        }
    }

    public sealed partial class DeadeyeScript
    {
        [ModOptionCategory(CatExtras, 1), ModOptionOrder(44)]
        [ModOption("Western gear", "Shamans wear a deer skull, beads, bangles and a pipe; war chiefs a feathered warbonnet; the Frontier's men a cowboy hat and boots - made from real models, worn by the NPCs themselves.", defaultValueIndex = 1)]
        public static bool gearOn = true;
    }
}
