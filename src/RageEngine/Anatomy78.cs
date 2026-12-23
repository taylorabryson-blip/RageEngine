// Rage Engine 0.78 - what's actually inside him. The first time he's opened up, he gets a body to go with it: every
// major organ and the skeleton, each in its real place and riding on the part it belongs to (brain and skull in the
// head, tongue on the jaw, heart and lungs behind the ribs, liver, stomach, spleen, pancreas, kidneys and the gut
// below, spine down his back, pelvis, and the long bones in every limb), plus a lining of raw flesh just under his
// skin. Nothing of it is shown until a wound opens onto it, so it never pokes through him.
// Through a wound you see meat, and the organs and bones that are really behind it - and a bullet goes through those
// too. Open him up far enough and what's behind falls out, hanging by its vessels. Loose organs and strands can be
// grabbed and pulled.
using System.Collections.Generic;
using ThunderRoad;
using UnityEngine;
using Random = UnityEngine.Random;

namespace RageEngine
{
    public sealed partial class RageEngineScript
    {
        public static bool anatomy78 = true;

        sealed class Bit78
        {
            public GameObject go; public MeshRenderer r; public MeshFilter mf; public string name; public bool organ, loose, holed;
            public RagdollPart part; public float born;
        }
        sealed class Body78 { public readonly List<Bit78> bits = new List<Bit78>(); public readonly List<GameObject> shells = new List<GameObject>(); public int life; }
        static readonly Dictionary<NpcState, Body78> bodies78 = new Dictionary<NpcState, Body78>();
        static readonly Dictionary<Mesh, Mesh> shellCache78 = new Dictionary<Mesh, Mesh>();
        static Material innerMat78;
        static Material InnerMat78()
        {
            if (innerMat78 != null) return innerMat78;
            innerMat78 = Mats.MakeTextured(GoreTex.MeshTex("RE_InnerFlesh.png") ?? TexGen.Bone(), null, Color.white, 0.8f, false);
            // 0.83: one-sided, whatever the game's material was - from outside the lining must never show
            if (innerMat78.HasProperty("_Cull")) innerMat78.SetFloat("_Cull", 2f);
            if (innerMat78.HasProperty("_CullMode")) innerMat78.SetFloat("_CullMode", 2f);
            if (innerMat78.HasProperty("_RenderFace")) innerMat78.SetFloat("_RenderFace", 2f);
            innerMat78.doubleSidedGI = false;
            return innerMat78;
        }
        const int MaxBodies78 = 3;                                                // 0.86: lighter

        static Material BitMat78(string name) => name.StartsWith("RE_Bone") ? BoneMat26() : organMat44(OrganTex93(name));
        /// 0.93: the left lung and kidney share their right twin's texture.
        internal static string OrganTex93(string name) => name == "RE_Organ_LungL" ? "RE_Organ_Lung" : name == "RE_Organ_KidneyL" ? "RE_Organ_Kidney" : name;

        // ------------------------------------------------------------------ building him
        Body78 Body78Of(NpcState s, bool make)
        {
            if (bodies78.TryGetValue(s, out var b)) { if (b.life == s.life54) return b; Clear78(s); }
            if (!make || !anatomy78 || ExternalGore) return null;
            // only a handful of opened-up bodies at once: the oldest goes back to normal
            if (bodies78.Count >= MaxBodies78)
            {
                NpcState oldest = null; float t = float.MaxValue;
                foreach (var kv in bodies78) { float bt = kv.Value.bits.Count > 0 ? kv.Value.bits[0].born : 0f; if (bt < t) { t = bt; oldest = kv.Key; } }
                if (oldest != null) Clear78(oldest);
            }
            b = new Body78 { life = s.life54 };
            bodies78[s] = b;
            { if (On("anatomy.build")) try { Build78(s, b); } catch (System.Exception __ge) { Fail42("anatomy.build", __ge); } }
            // 0.86: no inner lining any more - holes are closed on his own skin now (the lining read as ham)
            return b;
        }

        void Clear78(NpcState s)
        {
            if (!bodies78.TryGetValue(s, out var b)) return;
            foreach (var x in b.bits) if (x.go != null && !x.loose) Object.Destroy(x.go);
            foreach (var g in b.shells) if (g != null) Object.Destroy(g);
            bodies78.Remove(s);
        }

        /// His torso as a frame: hips to the base of the neck, his right, his front, and how broad he is.
        static bool Frame78(Creature c, out Vector3 hips, out Vector3 up, out Vector3 right, out Vector3 fwd, out float len, out float k)
        {
            hips = up = right = fwd = Vector3.zero; len = 0.5f; k = 1f;
            if (c.ragdoll == null || c.ragdoll.parts == null) return false;
            var chest = ChestPart(c); if (chest == null) return false;
            Vector3 h = Vector3.zero; int n = 0; Vector3 neck = c.ragdoll.headPart != null ? c.ragdoll.headPart.transform.position - c.transform.up * 0.1f : chest.transform.position + c.transform.up * 0.25f;
            Vector3 la = Vector3.zero, ra = Vector3.zero;
            foreach (var p in c.ragdoll.parts)
            {
                if (p == null) continue;
                if ((p.type == RagdollPart.Type.LeftLeg || p.type == RagdollPart.Type.RightLeg) && p.parentPart != null && !Has(p.parentPart.type, RagdollPart.Type.LeftLeg | RagdollPart.Type.RightLeg)) { h += p.transform.position; n++; }
                else if (p.type == RagdollPart.Type.Neck) neck = p.transform.position;
                if (p.type == RagdollPart.Type.LeftArm && p.parentPart != null && !Has(p.parentPart.type, RagdollPart.Type.LeftArm)) la = p.transform.position;
                if (p.type == RagdollPart.Type.RightArm && p.parentPart != null && !Has(p.parentPart.type, RagdollPart.Type.RightArm)) ra = p.transform.position;
            }
            hips = n > 0 ? h / n : chest.transform.position - c.transform.up * 0.35f;
            up = neck - hips; len = up.magnitude;
            if (len < 0.2f) { up = c.transform.up; len = 0.55f; } else up /= len;
            right = Vector3.ProjectOnPlane(c.transform.right, up).normalized;
            fwd = Vector3.Cross(right, up);
            float sw = la != Vector3.zero && ra != Vector3.zero ? Vector3.Distance(la, ra) : 0.36f;
            k = Mathf.Clamp(sw / 0.36f, 0.8f, 1.3f);
            return true;
        }

        /// Life size, longest side, for an average man (metres) - every model is fitted to this, then to him.
        static readonly Dictionary<string, float> fit78 = new Dictionary<string, float>
        {
            { "RE_Organ_Brain", 0.165f }, { "RE_Bone_Skull", 0.2f }, { "RE_Bone_Jaw", 0.11f }, { "RE_Organ_Tongue", 0.085f }, { "RE_Organ_Trachea", 0.13f },
            { "RE_Organ_Esophagus", 0.25f }, { "RE_Organ_Thyroid", 0.05f }, { "RE_Organ_Aorta", 0.34f }, { "RE_Organ_Gallbladder", 0.085f }, { "RE_Organ_Pancreas", 0.16f },
            { "RE_Organ_Colon", 0.26f }, { "RE_Organ_Appendix", 0.08f }, { "RE_Organ_Adrenal", 0.04f }, { "RE_Organ_Heart", 0.125f }, { "RE_Organ_Lung", 0.235f }, { "RE_Organ_LungL", 0.245f }, { "RE_Organ_KidneyL", 0.11f },
            { "RE_Organ_Liver", 0.24f }, { "RE_Organ_Stomach", 0.22f }, { "RE_Organ_Spleen", 0.12f }, { "RE_Organ_Kidney", 0.11f }, { "RE_Organ_Intestine", 0.19f },
            { "RE_Organ_Bladder", 0.085f }, { "RE_Bone_Ribcage", 0.3f }, { "RE_Bone_Pelvis", 0.27f }, { "RE_Bone_Scapula", 0.15f }, { "RE_Bone_Patella", 0.045f },
            { "RE_Bone_Hand", 0.1f }, { "RE_Bone_Foot", 0.2f },
        };

        Bit78 Put78(Creature c, Body78 b, string name, Vector3 at, Quaternion rot, Vector3 scale, RagdollPart parent, bool fit = true)
        {
            var mesh = BoneModels.Get(name);
            if (mesh == null || parent == null) return null;
            if (fit && fit78.TryGetValue(name, out var want))
            {
                var e = mesh.bounds.size; float have = Mathf.Max(e.x, Mathf.Max(e.y, e.z));
                if (have > 1e-4f) scale *= want / have;
            }
            var go = new GameObject("RageEngine_" + name);
            go.transform.SetPositionAndRotation(at, rot);
            go.transform.localScale = scale;
            go.transform.SetParent(parent.transform, true);
            var mf = go.AddComponent<MeshFilter>(); mf.sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = BitMat78(name);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            r.enabled = false;                                                                           // hidden until a wound opens onto it
            var bit = new Bit78 { go = go, r = r, mf = mf, name = name, organ = name.StartsWith("RE_Organ"), part = parent, born = Time.time };
            b.bits.Add(bit);
            return bit;
        }

        /// A long bone laid along a segment (its longest side along it), as thick as the man is broad.
        void Long78(Creature c, Body78 b, string name, Vector3 a, Vector3 z, RagdollPart parent, float k, float side = 0f, Vector3 sideDir = default)
        {
            var mesh = BoneModels.Get(name); if (mesh == null) return;
            Vector3 ext = mesh.bounds.size; Vector3 ax = ext.x >= ext.y && ext.x >= ext.z ? Vector3.right : ext.y >= ext.z ? Vector3.up : Vector3.forward;
            float L = Vector3.Scale(ext, ax).magnitude; if (L < 1e-4f) return;
            Vector3 d = z - a; float want = d.magnitude * 0.92f; if (want < 0.02f) return;
            Quaternion rot = Quaternion.FromToRotation(ax, d.normalized);
            float along = want / L;
            Vector3 sc = Vector3.one * k * 0.8f; sc = Vector3.Scale(sc, Vector3.one - ax) + ax * along;   // 0.86: slimmer, so it stays inside him
            Put78(c, b, name, (a + z) * 0.5f + sideDir * side, rot, sc, parent, false);
        }

        static RagdollPart Nearest78(Creature c, Vector3 p, RagdollPart.Type mask)
        {
            RagdollPart best = null; float bd = float.MaxValue;
            foreach (var rp in c.ragdoll.parts) { if (rp == null || !Has(rp.type, mask)) continue; float d = (rp.transform.position - p).sqrMagnitude; if (d < bd) { bd = d; best = rp; } }
            return best;
        }
        static RagdollPart Child78(Creature c, RagdollPart part)
        {
            foreach (var rp in c.ragdoll.parts) if (rp != null && rp.parentPart == part) return rp;
            return null;
        }

        void Build78(NpcState s, Body78 b)
        {
            var c = s.creature;
            if (!Frame78(c, out var hips, out var up, out var right, out var fwd, out var len, out var k)) return;
            var rot = Quaternion.LookRotation(fwd, up);
            const RagdollPart.Type Core = RagdollPart.Type.Torso | RagdollPart.Type.Neck;
            Vector3 P(float t, float x, float z) => hips + up * (t * len) + right * (x * k) + fwd * (z * k);
            void O(string n, float t, float x, float z, float sc = 1f, bool mirror = false, float yaw = 0f)
            {
                Vector3 at = P(t, x, z);
                Put78(c, b, n, at, rot * Quaternion.Euler(0f, yaw, 0f), new Vector3(mirror ? -sc * k : sc * k, sc * k, sc * k), Nearest78(c, at, Core));
            }
            // ---- chest
            O("RE_Bone_Ribcage", 0.7f, 0f, 0f, 1.02f);
            O("RE_Organ_Heart", 0.69f, -0.02f, 0.03f, 0.95f);
            O("RE_Organ_Lung", 0.71f, 0.07f, -0.005f, 0.95f);
            O("RE_Organ_LungL", 0.71f, -0.075f, -0.005f, 0.95f);   // 0.93: the real left lung, not a mirrored right one
            O("RE_Organ_Trachea", 0.9f, 0f, 0.03f);
            O("RE_Organ_Esophagus", 0.76f, 0f, -0.035f);
            O("RE_Organ_Aorta", 0.62f, -0.01f, -0.02f);
            O("RE_Organ_Thyroid", 0.97f, 0f, 0.045f);
            O("RE_Bone_Scapula", 0.8f, 0.1f, -0.095f, 1f, false, 15f);
            O("RE_Bone_Scapula", 0.8f, -0.1f, -0.095f, 1f, true, -15f);
            // ---- belly
            O("RE_Organ_Liver", 0.52f, 0.045f, 0.02f, 0.9f);
            O("RE_Organ_Gallbladder", 0.47f, 0.06f, 0.06f);
            O("RE_Organ_Stomach", 0.52f, -0.05f, 0.03f, 0.9f);
            O("RE_Organ_Spleen", 0.53f, -0.1f, -0.035f, 0.85f);
            O("RE_Organ_Pancreas", 0.46f, -0.01f, -0.01f, 0.9f);
            O("RE_Organ_Kidney", 0.43f, 0.06f, -0.065f, 0.85f);
            O("RE_Organ_KidneyL", 0.45f, -0.06f, -0.065f, 0.85f);
            O("RE_Organ_Adrenal", 0.5f, 0.055f, -0.062f);
            O("RE_Organ_Adrenal", 0.51f, -0.055f, -0.062f, 1f, true);
            O("RE_Organ_Colon", 0.31f, 0f, 0.02f, 0.95f);
            O("RE_Organ_Intestine", 0.3f, 0.035f, 0.045f, 0.75f);
            O("RE_Organ_Intestine", 0.27f, -0.035f, 0.045f, 0.75f, true, 40f);
            O("RE_Organ_Appendix", 0.2f, 0.07f, 0.04f);
            O("RE_Organ_Bladder", 0.11f, 0f, 0.05f, 0.85f);
            O("RE_Bone_Pelvis", 0.03f, 0f, -0.01f, 1.05f);
            // ---- spine, stretched from the hips to the base of the skull, down his back
            {
                var mesh = BoneModels.Get("RE_Bone_Spine");
                if (mesh != null)
                {
                    float want = len * 1.18f, have = Mathf.Max(0.01f, mesh.bounds.size.y);
                    Vector3 at = P(0.56f, 0f, -0.085f);
                    Put78(c, b, "RE_Bone_Spine", at, rot, new Vector3(k, want / have, k), Nearest78(c, at, Core), false);
                }
            }
            // ---- head
            var head = c.ragdoll.headPart;
            var eyes = c.centerEyes;
            if (head != null && eyes != null)
            {
                Vector3 hu = eyes.up, hf = eyes.forward;
                var hr = Quaternion.LookRotation(hf, hu);
                Put78(c, b, "RE_Bone_Skull", eyes.position - hf * 0.035f + hu * 0.005f, hr, Vector3.one * k, head);
                Put78(c, b, "RE_Organ_Brain", eyes.position - hf * 0.06f + hu * 0.04f, hr, Vector3.one * 0.95f * k, head);
                var jawPart = head;
                Transform jt = c.jaw;
                var jb = Put78(c, b, "RE_Bone_Jaw", eyes.position - hu * 0.085f + hf * 0.005f, hr, Vector3.one * k, jawPart);
                var tg = Put78(c, b, "RE_Organ_Tongue", eyes.position - hu * 0.075f + hf * 0.025f, hr, Vector3.one * 0.9f * k, jawPart);
                if (jt != null) { if (jb != null) jb.go.transform.SetParent(jt, true); if (tg != null) tg.go.transform.SetParent(jt, true); }
            }
            // ---- limbs: the long bones, hands and feet
            foreach (var p in c.ragdoll.parts)
            {
                if (p == null) continue;
                var ch = Child78(c, p);
                bool arm = Has(p.type, RagdollPart.Type.LeftArm | RagdollPart.Type.RightArm), leg = Has(p.type, RagdollPart.Type.LeftLeg | RagdollPart.Type.RightLeg);
                bool upper = p.parentPart != null && !Has(p.parentPart.type, p.type);
                if (arm && ch != null) Long78(c, b, upper ? "RE_Bone_Humerus" : "RE_Bone_Forearm", p.transform.position, ch.transform.position, p, k);
                if (leg && ch != null)
                {
                    if (upper) Long78(c, b, "RE_Bone_Femur", p.transform.position, ch.transform.position, p, k);
                    else
                    {
                        Long78(c, b, "RE_Bone_Shin", p.transform.position, ch.transform.position, p, k);
                        Long78(c, b, "RE_Bone_Fibula", p.transform.position, ch.transform.position, p, k, 0.022f * k, Has(p.type, RagdollPart.Type.LeftLeg) ? -right : right);
                        Put78(c, b, "RE_Bone_Patella", p.transform.position + fwd * 0.045f * k, rot, Vector3.one * k, p);
                    }
                }
                if (Has(p.type, RagdollPart.Type.LeftHand | RagdollPart.Type.RightHand))
                    Put78(c, b, "RE_Bone_Hand", p.transform.position + p.transform.forward * 0.0f, p.transform.rotation, Vector3.one * k, p);
                if (Has(p.type, RagdollPart.Type.LeftFoot | RagdollPart.Type.RightFoot))
                    Put78(c, b, "RE_Bone_Foot", p.transform.position + fwd * 0.04f * k - up * 0.03f, rot, Vector3.one * k, p);
                // collarbones: base of the neck out to each shoulder
                if (arm && upper) Long78(c, b, "RE_Bone_Clavicle", P(0.93f, 0f, 0.04f), p.transform.position + fwd * 0.02f, Nearest78(c, P(0.9f, 0f, 0f), Core), k);
            }
            Log($"{WhoIs(s)}: insides built ({b.bits.Count} organs and bones)");
        }

        /// A lining of raw flesh just inside his skin: his own body mesh, pulled in a few millimetres and turned inside
        /// out. From outside you never see it; through any hole you see meat instead of nothing.
        void Shells78(NpcState s, Body78 b)
        {
            var c = s.creature;
            // 0.83: only his skin gets a lining - never his clothes (a lining inside a shirt showed through as ham).
            // His skin is the mesh his fingers are part of; his head is the one named for it.
            SkinnedMeshRenderer skin = null; int best = 0;
            foreach (var r in c.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (r == null || r.sharedMesh == null || !r.enabled) continue;
                string n = r.name.ToLowerInvariant();
                if (n.Contains("hair") || n.Contains("brow") || n.Contains("lash") || n.Contains("eye") || n.Contains("teeth") || n.Contains("tongue") || n.Contains("beard")) continue;
                if ((n.Contains("head") || n.Contains("face")) && !n.Contains("helm") && !n.Contains("hood") && !n.Contains("mask")) { Shell78(c, r, b); continue; }
                int fingers = FingerVerts83(r);
                if (fingers > best) { best = fingers; skin = r; }
            }
            if (skin != null && best > 20) Shell78(c, skin, b);
        }

        static int FingerVerts83(SkinnedMeshRenderer r)
        {
            var bones = r.bones; if (bones == null) return 0;
            var fb = new bool[bones.Length]; bool any = false;
            for (int i = 0; i < bones.Length; i++) { if (bones[i] == null) continue; string n = bones[i].name.ToLowerInvariant(); if (n.Contains("finger") || n.Contains("thumb") || n.Contains("index") || n.Contains("pinky")) { fb[i] = true; any = true; } }
            if (!any || !r.sharedMesh.isReadable) return 0;
            int k = 0; var bw = r.sharedMesh.boneWeights;
            for (int i = 0; i < bw.Length; i += 2) { var w = bw[i]; if ((w.boneIndex0 < fb.Length && fb[w.boneIndex0] && w.weight0 > 0.5f)) k++; }
            return k;
        }

        void Shell78(Creature c, SkinnedMeshRenderer r, Body78 b)
        {
            var src = HeadDeform.Original(c, r);
            if (src == null || !src.isReadable) return;
            if (!shellCache78.TryGetValue(src, out var shell))
            {
                shell = Object.Instantiate(src); shell.name = src.name + "_RageEngineInside";
                // millimetres in the mesh's own units
                float unitsPerM = src.bounds.size.magnitude / Mathf.Max(1e-4f, r.bounds.size.magnitude);
                var v = shell.vertices; var nn = shell.normals;
                if (nn == null || nn.Length != v.Length) { shell.RecalculateNormals(); nn = shell.normals; }
                // 0.80: which way is "in"? Some meshes' normals point into the body - pushing "in" along them blew
                // the lining up outside his skin and turned him to ham. Check against the middle of the mesh.
                Vector3 mid = Vector3.zero; for (int i = 0; i < v.Length; i++) mid += v[i]; mid /= Mathf.Max(1, v.Length);
                float outward = 0f; int step = Mathf.Max(1, v.Length / 400);
                for (int i = 0; i < v.Length; i += step) outward += Vector3.Dot(nn[i], (v[i] - mid).normalized);
                float sign = outward >= 0f ? 1f : -1f;
                for (int i = 0; i < v.Length; i++) { v[i] -= nn[i] * sign * 0.003f * unitsPerM; nn[i] = -nn[i] * sign; }
                shell.vertices = v; shell.normals = nn;
                for (int sm = 0; sm < shell.subMeshCount; sm++)
                {
                    var t = shell.GetTriangles(sm);
                    for (int i = 0; i + 2 < t.Length; i += 3) { int x = t[i + 1]; t[i + 1] = t[i + 2]; t[i + 2] = x; }
                    shell.SetTriangles(t, sm, false);
                }
                shellCache78[src] = shell;
            }
            var go = new GameObject("RageEngine_Inside");
            go.transform.SetParent(r.transform.parent, false);
            go.transform.localPosition = r.transform.localPosition; go.transform.localRotation = r.transform.localRotation; go.transform.localScale = r.transform.localScale;
            var sr = go.AddComponent<SkinnedMeshRenderer>();
            sr.sharedMesh = shell; sr.bones = r.bones; sr.rootBone = r.rootBone; sr.localBounds = r.localBounds; sr.updateWhenOffscreen = r.updateWhenOffscreen;
            var mats = new Material[shell.subMeshCount]; for (int i = 0; i < mats.Length; i++) mats[i] = InnerMat78();
            sr.sharedMaterials = mats; sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; sr.receiveShadows = false;
            b.shells.Add(go);
        }

        // ------------------------------------------------------------------ wounds opening onto it
        /// A wound at p: what's right behind it shows. A bullet path (dir, len > 0) also goes through what it passes.
        internal void Open78(NpcState s, Vector3 p, float radius, Vector3 dir, float len)
        {
            if (!anatomy78 || s == null || s.creature == null) return;
            var b = Body78Of(s, true); if (b == null) return;
            // 0.86: only an organ right behind a real opening shows - never bones (a stab used to show the whole
            // ribcage, spine and pelvis through him), and never from a pinprick
            if (radius < 0.025f && len <= 0f) return;
            float reach = radius + 0.03f;
            foreach (var x in b.bits)
            {
                if (x.go == null || x.loose) continue;
                bool bone = !x.organ;
                if (!bone && x.name != "RE_Organ_Brain" && (x.go.transform.position - p).sqrMagnitude < reach * reach) x.r.enabled = true;
                if (len > 0f && x.r.enabled) { if (On("anatomy.hole")) try { if (HoleBit78(x, p, dir, len, Mathf.Max(0.008f, radius * 0.6f)) && x.organ) OrganHit93(s, x.name, "shot through"); } catch (System.Exception __ge) { Fail42("anatomy.hole", __ge); } }
            }
        }

        /// 0.86: a limb cut off shows its own bone at the cut - only that limb's.
        internal void RevealBones78(NpcState s, RagdollPart part)
        {
            var b = Body78Of(s, true); if (b == null) return;
            foreach (var x in b.bits) if (x.go != null && !x.loose && !x.organ && x.part == part) x.r.enabled = true;
        }
        /// 0.86: the head opened up: the brain shows through it.
        internal void RevealBrain78(NpcState s)
        {
            var b = Body78Of(s, true); if (b == null) return;
            foreach (var x in b.bits) if (x.go != null && !x.loose && x.name == "RE_Organ_Brain") x.r.enabled = true;
        }

        /// The bullet goes through an organ or a bone too: its own copy loses what was in the bullet's way.
        static bool HoleBit78(Bit78 x, Vector3 p, Vector3 dir, float len, float rad)
        {
            var bounds = x.r.bounds;
            // quick: does the line pass near it at all?
            Vector3 cpt = p + dir * Mathf.Clamp(Vector3.Dot(bounds.center - p, dir), 0f, len);
            if (bounds.SqrDistance(cpt) > rad * rad) return false;
            var m = x.mf.sharedMesh;
            if (!x.holed) { m = Object.Instantiate(m); x.mf.sharedMesh = m; x.holed = true; }
            var tr = x.go.transform;
            Vector3 a = tr.InverseTransformPoint(p), z = tr.InverseTransformPoint(p + dir * len);
            float lr = rad / Mathf.Max(1e-4f, tr.lossyScale.magnitude / 1.732f);
            var v = m.vertices; var t = m.triangles; var keep = new List<int>(t.Length);
            Vector3 ab = z - a; float ab2 = Mathf.Max(1e-9f, ab.sqrMagnitude);
            bool cut = false;
            for (int i = 0; i + 2 < t.Length; i += 3)
            {
                Vector3 ctr = (v[t[i]] + v[t[i + 1]] + v[t[i + 2]]) / 3f;
                float u = Mathf.Clamp01(Vector3.Dot(ctr - a, ab) / ab2);
                float rr = lr * (0.85f + 0.3f * Mathf.PerlinNoise(ctr.x * 90f, ctr.y * 90f + ctr.z * 50f));
                if ((a + ab * u - ctr).sqrMagnitude < rr * rr) { cut = true; continue; }
                keep.Add(t[i]); keep.Add(t[i + 1]); keep.Add(t[i + 2]);
            }
            return cut;   // 0.95: organs aren't cut open (a hole in one showed it was hollow) - the hit still counts
        }

        /// Opened up far enough: what's right behind the wound falls out - organs slide out and hang by their vessels.
        internal void Spill78(NpcState s, Vector3 p, float radius, Vector3 outward, bool bonesToo = false)
        {
            if (!anatomy78) return;
            var b = Body78Of(s, true); if (b == null) return;
            // 0.95: only gut slips out of a wound, and only a wound big enough for it - a lung or a heart doesn't come
            // out through a hole an inch wide. (A torso torn clean apart still spills everything: SpillPart78.)
            if (radius < 0.03f || Random.value > 0.6f) return;
            float reach = radius + 0.02f;
            foreach (var x in b.bits)
            {
                if (x.go == null || x.loose || !x.organ) continue;
                if (x.name != "RE_Organ_Intestine" && x.name != "RE_Organ_Colon" && x.name != "RE_Organ_Gut" && x.name != "RE_Organ_Appendix") continue;
                if (x.r.bounds.SqrDistance(p) > reach * reach) continue;
                Loosen78(s, x, p, outward);
                break;
            }
        }

        void Loosen78(NpcState s, Bit78 x, Vector3 from, Vector3 outward)
        {
            var c = s.creature;
            x.loose = true; x.r.enabled = true;
            var go = x.go; var part = x.part;
            go.transform.SetParent(null, true);
            var bc = go.AddComponent<BoxCollider>(); var mb = x.mf.sharedMesh.bounds; bc.size = mb.size * 0.8f; bc.center = mb.center;
            if (c.ragdoll != null) foreach (var col in c.ragdoll.GetComponentsInChildren<Collider>()) if (col != null) Physics.IgnoreCollision(bc, col, true);
            var rb = go.AddComponent<Rigidbody>(); rb.mass = 0.3f; rb.drag = 0.8f; rb.angularDrag = 2f; rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            rb.velocity = outward * Random.Range(0.4f, 1.1f) + Vector3.down * 0.2f;
            goreModels.Add(go); Object.Destroy(go, 120f);
            loose78.Add(go);
            // still attached: vessels and tissue from the organ back into him, stretching as it hangs, snapping if pulled
            if (part != null)
            {
                var prb = part.physicBody != null ? part.physicBody.rigidBody : null;
                if (prb != null && x.name != "RE_Bone_Ribcage")
                {
                    var j = go.AddComponent<ConfigurableJoint>(); j.connectedBody = prb; j.autoConfigureConnectedAnchor = false;
                    j.anchor = Vector3.zero; j.connectedAnchor = prb.transform.InverseTransformPoint(from);
                    j.xMotion = j.yMotion = j.zMotion = ConfigurableJointMotion.Limited;
                    j.linearLimit = new SoftJointLimit { limit = Random.Range(0.08f, 0.2f) };
                    j.linearLimitSpring = new SoftJointLimitSpring { spring = 40f, damper = 3f };
                    j.breakForce = Random.Range(30f, 70f);
                }
                for (int i = 0; i < Random.Range(3, 6); i++)
                {
                    Vector3 o = Random.insideUnitSphere * 0.02f;
                    FibreT71(part.transform, from + o, go.transform, go.transform.position + o, Random.Range(0.0018f, 0.0035f), s, Random.Range(0.18f, 0.35f), Random.value < 0.6f);
                }
            }
            Log($"{WhoIs(s)}: {x.name.Replace("RE_Organ_", "").Replace("RE_Bone_", "")} falls out");
            if (x.organ) { if (On("organs93")) try { OrganLost93(s, x.name, "hanging out of him"); } catch (System.Exception __ge) { Fail42("organs93", __ge); } }
        }

        /// A torso part came clean off: everything in that part goes with it or falls out of it.
        internal void SpillPart78(NpcState s, RagdollPart part)
        {
            if (!bodies78.TryGetValue(s, out var b) && (b = Body78Of(s, true)) == null) return;
            int n = 0;
            foreach (var x in b.bits)
            {
                if (x.go == null || x.loose) continue;
                if (x.part == part && x.organ) x.r.enabled = true;
                if (x.organ && x.part == part && x.name != "RE_Organ_Brain" && Random.value < 0.6f && n < 4) { Loosen78(s, x, x.go.transform.position, (x.go.transform.position - part.transform.position).normalized); n++; }
            }
        }

        // ------------------------------------------------------------------ grabbing it
        static readonly List<GameObject> loose78 = new List<GameObject>();
        readonly GameObject[] grabbed78 = new GameObject[2];
        readonly bool[] grip78 = new bool[2];
        readonly Vector3[] lastPalm78 = new Vector3[2];

        /// Loose organs and pieces can be picked up with an empty hand and pulled (the vessels stretch and snap),
        /// thrown, or dropped.
        void TickGrab78()
        {
            var pc = Player.local != null ? Player.local.creature : null; if (pc == null) return;
            for (int i = loose78.Count - 1; i >= 0; i--) if (loose78[i] == null) loose78.RemoveAt(i);
            for (int k = 0; k < 2; k++)
            {
                var hand = k == 0 ? pc.handLeft : pc.handRight; if (hand == null) continue;
                bool grip = false;
                try { grip = hand.playerHand != null && hand.playerHand.controlHand != null && hand.playerHand.controlHand.gripPressed; } catch { }
                bool pressed = grip && !grip78[k]; grip78[k] = grip;
                Vector3 palm = hand.grip != null ? hand.grip.position : hand.transform.position;
                var g = grabbed78[k];
                if (g != null)
                {
                    var rb = g.GetComponent<Rigidbody>();
                    if (!grip || rb == null) { grabbed78[k] = null; if (rb != null) rb.velocity = (palm - lastPalm78[k]) / Mathf.Max(0.005f, Time.deltaTime); }
                    else { rb.velocity = (palm - g.transform.position) / Mathf.Max(0.01f, Time.deltaTime) * 0.5f; rb.angularVelocity *= 0.5f; }
                }
                else if (pressed && hand.grabbedHandle == null && held49[k] == null)
                {
                    GameObject best = null; float bd = 0.09f * 0.09f;
                    foreach (var o in loose78) { if (o == null) continue; var r = o.GetComponent<Renderer>(); float d = r != null ? r.bounds.SqrDistance(palm) : (o.transform.position - palm).sqrMagnitude; if (d < bd) { bd = d; best = o; } }
                    if (best != null) { grabbed78[k] = best; try { hand.playerHand.controlHand.HapticShort(0.6f); } catch { } }
                    else
                    {
                        // a strand: pinch it anywhere along its length
                        FibreRope71 bf = null; int bi = 0; float bs = 0.045f * 0.045f;
                        foreach (var f in fibres71)
                            for (int q = 1; q < FibrePts71 - 1; q++) { float d = (f.p[q] - palm).sqrMagnitude; if (d < bs) { bs = d; bf = f; bi = q; } }
                        if (bf != null) { bf.heldBy = k; bf.heldIdx = bi; bf.heldAt = palm; try { hand.playerHand.controlHand.HapticShort(0.4f); } catch { } }
                    }
                }
                foreach (var f in fibres71) if (f.heldBy == k) { if (grip) f.heldAt = palm; else f.heldBy = -1; }
                lastPalm78[k] = palm;
            }
        }
    }
}
