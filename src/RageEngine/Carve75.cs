// Rage Engine 0.75 - what the carving does in the fight: bullets carve real craters into him (bigger and through
// for big guns), head shots carve chunks out of the head down to the skull and brain, and the pieces that come away
// are real - his own skin outside, meat inside - hanging off by tendons or flying.
using System.Collections.Generic;
using ThunderRoad;
using UnityEngine;
using Random = UnityEngine.Random;

namespace RageEngine
{
    public sealed partial class RageEngineScript
    {
        [ModOptionCategory("Gore", 1), ModOptionOrder(34)]
        [ModOption("Carved wounds (test)", "Test: bullets and head shots carve the body's model itself. Off = the normal wounds.", defaultValueIndex = 0)]
        public static bool carve75 = false;

        static readonly Dictionary<NpcState, float> headGone75 = new Dictionary<NpcState, float>();
        static readonly Dictionary<NpcState, (float t, int n)> lastCarve75 = new Dictionary<NpcState, (float, int)>();
        static float carveBudgetT75; static int carveBudget75;

        static Material LayerMat75(Carve.Layer l)
        {
            switch (l)
            {
                case Carve.Layer.Skin: return organMat44("RE_Flesh");
                case Carve.Layer.Bone: return organMat44("RE_Bone");
                case Carve.Layer.Skull: return SkullMat();
                case Carve.Layer.Brain: return BrainMat();
                default: return organMat44("RE_FleshChunk");
            }
        }

        /// What's at a point inside him, for the fill: skin and fat at the surface, muscle under it, bone where the
        /// bone runs; in the head scalp, skull, and brain where the brain actually sits.
        static Carve.LayerAt Layers75(Creature c, RagdollPart part)
        {
            var t = part.type;
            if (Has(t, RagdollPart.Type.Head))
            {
                var eyes = c.centerEyes;
                Vector3 up = eyes != null ? eyes.up : part.transform.up, fw = eyes != null ? eyes.forward : c.transform.forward;
                Vector3 bc = (eyes != null ? eyes.position : part.transform.position) + up * 0.03f - fw * 0.07f;
                Vector3 rt = Vector3.Cross(up, fw);
                return (p, d) =>
                {
                    Vector3 o = p - bc;
                    float e = Sq(Vector3.Dot(o, fw) / 0.07f) + Sq(Vector3.Dot(o, rt) / 0.06f) + Sq(Vector3.Dot(o, up) / 0.055f);
                    if (d < 0.005f) return Carve.Layer.Skin;
                    if (e < 1f && d > 0.011f) return Carve.Layer.Brain;
                    if (d < 0.013f || e < 1.25f) return Carve.Layer.Skull;
                    return Carve.Layer.Muscle;
                };
            }
            // the bone: from this part to the next one down the limb
            RagdollPart child = null;
            if (c.ragdoll != null) foreach (var p in c.ragdoll.parts) if (p != null && p.parentPart == part) { child = p; break; }
            bool leg = Has(t, RagdollPart.Type.LeftLeg | RagdollPart.Type.RightLeg);
            bool arm = Has(t, RagdollPart.Type.LeftArm | RagdollPart.Type.RightArm);
            bool neck = Has(t, RagdollPart.Type.Neck);
            float boneR = leg ? 0.016f : arm ? 0.011f : neck ? 0.012f : 0f;
            Transform a = part.transform, b = child != null ? child.transform : null;
            if (neck && c.ragdoll != null && c.ragdoll.headPart != null) b = c.ragdoll.headPart.transform;
            return (p, d) =>
            {
                if (d < 0.004f) return Carve.Layer.Skin;
                if (boneR > 0f && b != null)
                {
                    Vector3 A = a.position, ab = b.position - A; float tt = Mathf.Clamp01(Vector3.Dot(p - A, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
                    if ((A + ab * tt - p).magnitude < boneR) return Carve.Layer.Bone;
                }
                return Carve.Layer.Muscle;
            };
        }
        static float Sq(float x) => x * x;

        /// Carves a chunk out of him at `at`. depthIn: how far into him the lump sits (0 = half out, 1 = all in).
        /// Returns false if nothing could be carved (then the old way is used).
        bool Carve75(NpcState s, RagdollPart part, Vector3 at, Vector3 outward, Vector3 throwDir, float radius, float depthIn, float hangChance)
        {
            var c = s.creature;
            if (!carve75 || c == null || part == null) return false;
            // keep it smooth: not many carves at once
            if (Time.time > carveBudgetT75) { carveBudgetT75 = Time.time + 1f; carveBudget75 = 6; }
            if (carveBudget75 <= 0) return false;
            if (lastCarve75.TryGetValue(s, out var lt) && Time.time - lt.t < 0.1f) { if (lt.n >= 3) return false; lastCarve75[s] = (lt.t, lt.n + 1); }   // in and out of one shot is fine; full-auto spam isn't
            else lastCarve75[s] = (Time.time, 1);
            carveBudget75--;
            Vector3 centre = at - outward * radius * Mathf.Lerp(-0.1f, 0.9f, depthIn);
            var P = Carve.Lump(centre, radius, outward, 0.8f);
            Carve.Result res = null;
            float t0 = Time.realtimeSinceStartup;
            { if (On("carve")) try { res = Carve.Cut(c, P, part.transform, Layers75(c, part)); } catch (System.Exception __ge) { Fail42("carve", __ge); } }
            if (res == null) return false;
            if (res.capGo != null)
            {
                var mats = new Material[res.capLayers.Count];
                for (int i = 0; i < mats.Length; i++) mats[i] = LayerMat75(res.capLayers[i]);
                var mr = res.capGo.AddComponent<MeshRenderer>(); mr.sharedMaterials = mats; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                s.boneMeshes.Add(res.capGo);
            }
            if (res.debris != null)
            {
                var mats = new List<Material>(res.debrisMats);
                foreach (var l in res.capLayers) mats.Add(LayerMat75(l));
                { if (On("carve.piece")) try { Piece75(s, part, res.debris, mats, res.debrisMid, at, outward, throwDir, radius, hangChance); } catch (System.Exception __ge) { Fail42("carve.piece", __ge); } }
            }
            Log($"{WhoIs(s)}: carved {res.cut} tris out of his {part.type} ({(Time.realtimeSinceStartup - t0) * 1000f:0} ms)");
            return true;
        }

        /// The chunk that came out: hanging off the wound by tendons, or blown away.
        void Piece75(NpcState s, RagdollPart part, Mesh mesh, List<Material> mats, Vector3 mid, Vector3 at, Vector3 outward, Vector3 throwDir, float radius, float hangChance)
        {
            var c = s.creature;
            var go = new GameObject("RageEngine_Chunk");
            go.transform.position = mid;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterials = mats.ToArray(); mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var bc = go.AddComponent<BoxCollider>(); bc.size = Vector3.Max(mesh.bounds.size, Vector3.one * 0.01f); bc.center = mesh.bounds.center;
            if (c.ragdoll != null) foreach (var b in c.ragdoll.GetComponentsInChildren<Collider>()) if (b != null) Physics.IgnoreCollision(bc, b, true);
            var rb = go.AddComponent<Rigidbody>(); rb.mass = Mathf.Clamp(radius * radius * radius * 900f, 0.01f, 0.5f); rb.drag = 0.3f; rb.angularDrag = 0.5f;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            goreModels.Add(go); Object.Destroy(go, 90f);
            var partRb = part.physicBody != null ? part.physicBody.rigidBody : null;
            if (partRb != null && radius > 0.022f && Random.value < hangChance)
            {
                Vector3 edge = at + Vector3.ProjectOnPlane(Random.onUnitSphere, outward).normalized * radius * 0.6f;
                var j = go.AddComponent<ConfigurableJoint>();
                j.connectedBody = partRb; j.autoConfigureConnectedAnchor = false;
                j.anchor = go.transform.InverseTransformPoint(edge); j.connectedAnchor = partRb.transform.InverseTransformPoint(edge);
                j.xMotion = j.yMotion = j.zMotion = ConfigurableJointMotion.Limited;
                j.linearLimit = new SoftJointLimit { limit = Random.Range(0.03f, 0.08f) };
                j.linearLimitSpring = new SoftJointLimitSpring { spring = 60f, damper = 2f };
                j.breakForce = Random.Range(6f, 16f) * Mathf.Max(1f, rb.mass * 20f);
                rb.AddForce((throwDir + outward).normalized * Random.Range(0.6f, 1.4f), ForceMode.VelocityChange);
                for (int i = 0; i < Random.Range(3, 7); i++)
                {
                    Vector3 o = Random.insideUnitSphere * radius * 0.25f;
                    FibreT71(part.transform, edge + o, go.transform, edge + o * 0.8f, Random.Range(0.0012f, 0.0026f), s, Random.Range(0.07f, 0.16f), Random.value < 0.45f);
                }
            }
            else
            {
                rb.AddForce((throwDir + Random.insideUnitSphere * 0.3f).normalized * Random.Range(2.5f, 5f) + Vector3.up, ForceMode.VelocityChange);
                rb.AddTorque(Random.insideUnitSphere * 12f, ForceMode.VelocityChange);
                if (radius > 0.02f) FibreT71(go.transform, mid + Random.insideUnitSphere * 0.008f, null, Vector3.zero, 0.0015f, null, -1f, true);
            }
        }

        /// How much of his head is gone so far (0..1), and add a chunk of this size.
        float AddHeadLoss75(NpcState s, float radius)
        {
            headGone75.TryGetValue(s, out var g);
            g += Mathf.Pow(radius / 0.085f, 3f) * 0.75f;
            headGone75[s] = g;
            return g;
        }
        void ForgetCarve75(NpcState s) { headGone75.Remove(s); lastCarve75.Remove(s); }
    }
}
