// Rage Engine 0.71 - fibres that behave like string. Cutting a limb leaves thin strands of sinew, tendon and muscle
// fibre stretched between the stump and the limb: they sag, swing and stretch as the two pull apart, then snap one by
// one, and the snapped ends hang and sway from the cut. Holes get a few torn fibres across them too.
// Each strand is a little rope (simulated points, drawn as a thin tapered line), not a solid model.
using System.Collections.Generic;
using ThunderRoad;
using UnityEngine;
using Random = UnityEngine.Random;

namespace RageEngine
{
    public sealed partial class RageEngineScript
    {
        sealed class FibreRope71
        {
            public Transform a, b; public Vector3 la, lb;              // pinned ends (b null = hanging free)
            public Vector3[] p, q;                                       // points, previous points
            public float rest, snapAt, born, width;
            public LineRenderer lr; public NpcState s;
            public int heldBy = -1, heldIdx; public Vector3 heldAt;                  // 0.78: in your hand
        }
        static readonly List<FibreRope71> fibres71 = new List<FibreRope71>();
        const int FibrePts71 = 8, MaxFibres71 = 60;

        static Material fibreMat71;
        static Material FibreMat71(bool red)
        {
            var m = organMat44(red ? "RE_MuscleStrip" : "RE_Tendon");
            return m;
        }

        /// A strand between two points on two parts (or a hanging one if b is null).
        void Fibre71(RagdollPart pa, Vector3 wa, RagdollPart pb, Vector3 wb, float width, NpcState s, float snapLen = -1f, bool red = false)
            => FibreT71(pa != null ? pa.transform : null, wa, pb != null ? pb.transform : null, wb, width, s, snapLen, red);

        void FibreT71(Transform pa, Vector3 wa, Transform pb, Vector3 wb, float width, NpcState s, float snapLen = -1f, bool red = false)
        {
            if (ExternalGore || pa == null) return;
            while (fibres71.Count >= MaxFibres71) KillFibre71(0);
            var f = new FibreRope71 { a = pa, la = pa.InverseTransformPoint(wa), s = s, born = Time.time, width = width };
            if (pb != null) { f.b = pb; f.lb = pb.InverseTransformPoint(wb); }
            Vector3 end = pb != null ? wb : wa + Vector3.down * Random.Range(0.04f, 0.1f);
            f.rest = Mathf.Max(0.01f, Vector3.Distance(wa, end)) * (pb != null ? 1.05f : 1f);
            f.snapAt = snapLen > 0f ? snapLen : Random.Range(0.12f, 0.45f);
            f.p = new Vector3[FibrePts71]; f.q = new Vector3[FibrePts71];
            for (int i = 0; i < FibrePts71; i++) { f.p[i] = Vector3.Lerp(wa, end, i / (FibrePts71 - 1f)); f.q[i] = f.p[i]; }
            var go = new GameObject("RageEngine_Fibre");
            f.lr = go.AddComponent<LineRenderer>();
            f.lr.positionCount = FibrePts71; f.lr.useWorldSpace = true; f.lr.numCapVertices = 1;
            f.lr.sharedMaterial = FibreMat71(red); f.lr.textureMode = LineTextureMode.Stretch;
            f.lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; f.lr.receiveShadows = false;
            f.lr.widthCurve = new AnimationCurve(new Keyframe(0f, width * 1.4f), new Keyframe(0.5f, width * 0.7f), new Keyframe(1f, pb != null ? width * 1.4f : width * 0.3f));
            f.lr.SetPositions(f.p);
            fibres71.Add(f);
        }

        void KillFibre71(int i)
        {
            var f = fibres71[i];
            if (f.lr != null) Object.Destroy(f.lr.gameObject);
            fibres71.RemoveAt(i);
        }

        /// Every frame: a few relaxation passes of a simple rope - gravity, length, pinned ends; snaps when stretched too far.
        void TickFibres71()
        {
            if (fibres71.Count == 0) return;
            float dt = Mathf.Min(Time.deltaTime, 0.033f), now = Time.time;
            Vector3 g = Physics.gravity * dt * dt;
            for (int i = fibres71.Count - 1; i >= 0; i--)
            {
                var f = fibres71[i];
                if (f.a == null || f.lr == null || now - f.born > 180f) { KillFibre71(i); continue; }
                Vector3 A = f.a.TransformPoint(f.la);
                bool pinnedB = f.b != null;
                Vector3 B = pinnedB ? f.b.TransformPoint(f.lb) : Vector3.zero;
                if (pinnedB && Vector3.Distance(A, B) > f.rest + f.snapAt)
                {
                    // snap: the strand breaks somewhere along it - each side keeps a hanging remnant
                    int cut = Random.Range(2, FibrePts71 - 2);
                    Vector3 mid = f.p[cut];
                    Transform tb = f.b; Vector3 lb = f.lb; float w = f.width; var s = f.s;
                    f.b = null; f.rest = Mathf.Max(0.02f, Vector3.Distance(A, mid));
                    f.lr.widthCurve = new AnimationCurve(new Keyframe(0f, f.width * 1.4f), new Keyframe(1f, f.width * 0.25f));
                    pinnedB = false;
                    if (Random.value < 0.7f && tb != null)                                                       // the other half hangs off the limb
                    {
                        Vector3 wb = tb.TransformPoint(lb); FibreT71(tb, wb, null, Vector3.zero, w, s);
                    }
                }
                // verlet
                for (int k = 1; k < FibrePts71; k++)
                {
                    Vector3 cur = f.p[k];
                    f.p[k] += (f.p[k] - f.q[k]) * 0.96f + g;
                    f.q[k] = cur;
                }
                float seg = f.rest / (FibrePts71 - 1);
                bool held = f.heldBy >= 0;
                for (int it = 0; it < 4; it++)
                {
                    f.p[0] = A;
                    if (pinnedB) f.p[FibrePts71 - 1] = B;
                    if (held) f.p[f.heldIdx] = f.heldAt;
                    for (int k = 0; k < FibrePts71 - 1; k++)
                    {
                        Vector3 d = f.p[k + 1] - f.p[k]; float l = d.magnitude;
                        if (l < 1e-5f) continue;
                        float diff = (l - seg) / l;
                        bool fixA = k == 0, fixB = pinnedB && k + 1 == FibrePts71 - 1;
                        if (fixA && fixB) continue;
                        if (fixA) f.p[k + 1] -= d * diff;
                        else if (fixB) f.p[k] += d * diff;
                        else { f.p[k] += d * diff * 0.5f; f.p[k + 1] -= d * diff * 0.5f; }
                    }
                }
                f.p[0] = A; if (pinnedB) f.p[FibrePts71 - 1] = B;
                if (held)
                {
                    // pulled: it stretches thin, then snaps at your hand
                    f.p[f.heldIdx] = f.heldAt;
                    float L = 0f; for (int q = 0; q < FibrePts71 - 1; q++) L += Vector3.Distance(f.p[q], f.p[q + 1]);
                    float stretch = L / Mathf.Max(0.01f, f.rest);
                    f.lr.widthMultiplier = Mathf.Clamp(1f / Mathf.Sqrt(Mathf.Max(1f, stretch)), 0.35f, 1f);
                    if (stretch > 2.4f)
                    {
                        f.heldBy = -1; f.b = null; f.lr.widthMultiplier = 1f;
                        f.rest = Mathf.Max(0.02f, Vector3.Distance(A, f.heldAt) * 0.6f);
                        Sfx.Play("NRE_Squelch", f.a, 0.5f, Random.Range(1.2f, 1.5f));
                    }
                }
                f.lr.SetPositions(f.p);
            }
        }

        /// A limb came off: sinew stretched between the stump and the limb, plus loose fibres hanging off both.
        void CutFibres71(RagdollPart stump, RagdollPart limb, Vector3 at, NpcState s)
        {
            if (ExternalGore || stump == null || limb == null) return;
            // 0.80: more of them, and some thick red meat-strings that stretch a long way before they go
            int n = Random.Range(10, 17);
            for (int i = 0; i < n; i++)
            {
                Vector3 o = Random.insideUnitSphere * 0.04f;
                float r = Random.value;
                bool meat = r < 0.3f, vessel = !meat && r < 0.45f;
                float w = meat ? Random.Range(0.004f, 0.0075f) : vessel ? Random.Range(0.0025f, 0.0035f) : Random.Range(0.0012f, 0.0024f);
                float snap = meat ? Random.Range(0.25f, 0.6f) : Random.Range(0.12f, 0.45f);
                Fibre71(stump, at + o, limb, at + o * 0.9f + Random.insideUnitSphere * 0.012f, w, s, snap, meat || vessel);
            }
            for (int i = 0; i < Random.Range(4, 7); i++) Fibre71(stump, at + Random.insideUnitSphere * 0.035f, null, Vector3.zero, Random.Range(0.0014f, 0.004f), s, -1f, Random.value < 0.45f);
            for (int i = 0; i < Random.Range(3, 5); i++) Fibre71(limb, at + Random.insideUnitSphere * 0.035f, null, Vector3.zero, Random.Range(0.0014f, 0.004f), null, -1f, Random.value < 0.45f);
        }

        void ClearFibres71(NpcState s)
        {
            for (int i = fibres71.Count - 1; i >= 0; i--) if (fibres71[i].s == s) KillFibre71(i);
        }
    }
}
