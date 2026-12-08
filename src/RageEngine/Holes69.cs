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
        [ModOption("Real bullet holes (test)", "TEST: bullets cut real holes in the body's skin and clothes, with torn flesh inside - a through-and-through shot leaves a hole you can see through. May cost frame rate on big fights.", defaultValueIndex = 0)]
        public static bool holes69 = false;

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

        /// From BulletWound62.
        void Hole69(NpcState s, RagdollPart part, Vector3 entry, Vector3 dir, Vector3 exit, bool through, bool big)
        {
            if (!holes69 || ExternalGore || part == null) return;
            float radius = big ? Random.Range(0.045f, 0.06f) : Random.Range(0.022f, 0.03f);
            float len = through ? Vector3.Distance(entry, exit) + 0.06f : 0.1f;
            int n = HeadDeform.Hole(s.creature, entry, dir, radius, len);
            if (n == 0) return;
            // the torn flesh lining the hole
            var go = new GameObject("RageEngine_WoundTunnel");
            go.transform.SetParent(part.transform, false);
            go.transform.position = entry - dir * 0.01f;
            go.transform.rotation = Quaternion.LookRotation(dir);
            go.transform.localScale = new Vector3(radius * 0.95f, radius * 0.95f, len) * (1f / Mathf.Max(0.0001f, part.transform.lossyScale.x));
            go.AddComponent<MeshFilter>().sharedMesh = Tunnel69();
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = organMat44("RE_MuscleStrip"); mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            s.boneMeshes.Add(go);
            Log($"{WhoIs(s)}: real hole cut ({n} mesh{(n == 1 ? "" : "es")}{(through ? ", straight through" : "")})");
        }
    }
}
