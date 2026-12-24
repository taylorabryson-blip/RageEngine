// Rage Engine 0.61 - faces stay right on reused bodies.
//   The game reuses bodies. A face Rage Engine changed (a hanging jaw, a turned or shrunk eye, a caved-in head, a
//   tinted iris, a pain grimace) was put back when the man was let go - but a body cleared away before that, or a rest
//   pose measured while something was still off, carried the damage into the next man and it built up over time.
//   Now every body's true face is measured the first time Rage Engine ever sees it, and put back exactly every time
//   that body comes back - and every "rest" Rage Engine uses comes from that first look.
using System.Collections.Generic;
using ThunderRoad;
using UnityEngine;

namespace RageEngine
{
    public sealed partial class RageEngineScript
    {
        sealed class FaceRest61
        {
            public Transform jaw; public Quaternion jawRot;
            public Transform[] eyes; public Quaternion[] eyeRot; public Vector3[] eyeScale;
            public Transform head; public Vector3 headScale;
            public Color iris; public bool hasIris;
            public List<KeyValuePair<SkinnedMeshRenderer, int>> shapes = new List<KeyValuePair<SkinnedMeshRenderer, int>>();
            public List<float> shapeW = new List<float>();
        }
        static readonly Dictionary<Creature, FaceRest61> faces61 = new Dictionary<Creature, FaceRest61>();

        static FaceRest61 Face61(Creature c)
        {
            if (c == null) return null;
            if (faces61.TryGetValue(c, out var f)) return f;
            if (faces61.Count > 300) { var dead = new List<Creature>(); foreach (var k in faces61.Keys) if (k == null) dead.Add(k); foreach (var k in dead) faces61.Remove(k); }
            f = new FaceRest61();
            if (c.jaw != null) { f.jaw = c.jaw; f.jawRot = c.jaw.localRotation; }
            int n = c.allEyes != null ? c.allEyes.Count : 0;
            f.eyes = new Transform[n]; f.eyeRot = new Quaternion[n]; f.eyeScale = new Vector3[n];
            for (int e = 0; e < n; e++) if (c.allEyes[e] != null) { var t = c.allEyes[e].transform; f.eyes[e] = t; f.eyeRot[e] = t.localRotation; f.eyeScale[e] = t.localScale; }
            var hp = c.ragdoll != null ? c.ragdoll.headPart : null;
            var hm = hp != null ? (hp.meshBone != null ? hp.meshBone : hp.bone != null ? hp.bone.mesh : null) : null;
            if (hm != null) { f.head = hm; f.headScale = hm.localScale; }
            try { f.iris = c.GetColor(Creature.ColorModifier.EyesIris); f.hasIris = true; } catch { }
            foreach (var r in c.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (r == null || r.sharedMesh == null || r.name.ToLowerInvariant().IndexOf("head") < 0) continue;
                for (int i = 0; i < r.sharedMesh.blendShapeCount; i++)
                {
                    string nm = r.sharedMesh.GetBlendShapeName(i).ToLowerInvariant();
                    if (nm.Contains("pain") || nm.Contains("hurt") || nm.Contains("frown") || nm.Contains("squint") || nm.Contains("angry") || nm.Contains("grimace"))
                    { f.shapes.Add(new KeyValuePair<SkinnedMeshRenderer, int>(r, i)); f.shapeW.Add(r.GetBlendShapeWeight(i)); }
                }
            }
            faces61[c] = f;
            return f;
        }

        /// A body coming (back) into play: its face exactly as it was the first time we saw it.
        static void FaceTrack61(Creature c)
        {
            bool known = faces61.ContainsKey(c);
            var f = Face61(c);
            if (!known || f == null) return;
            if (f.jaw != null) f.jaw.localRotation = f.jawRot;
            for (int e = 0; e < f.eyes.Length; e++) if (f.eyes[e] != null) { f.eyes[e].localRotation = f.eyeRot[e]; f.eyes[e].localScale = f.eyeScale[e]; }
            if (f.head != null && f.head.localScale.sqrMagnitude < 0.5f) f.head.localScale = Vector3.one;   // only undo a crush
            for (int i = 0; i < f.shapes.Count; i++) if (f.shapes[i].Key != null) f.shapes[i].Key.SetBlendShapeWeight(f.shapes[i].Value, 0f);
            // 0.98: no more forcing the LAST man's iris / face onto this one. Forget him and read this man fresh.
            faces61.Remove(c);
            Face61(c);
        }

        internal static Quaternion JawRest61(Creature c) { var f = Face61(c); return f != null && f.jaw == c.jaw && f.jaw != null ? f.jawRot : c.jaw.localRotation; }
        internal static Quaternion EyeRest61(Creature c, int e) { var f = Face61(c); return f != null && e < f.eyes.Length && f.eyes[e] != null ? f.eyeRot[e] : c.allEyes[e].transform.localRotation; }
        internal static Vector3 EyeScale61(Creature c, int e) { var f = Face61(c); return f != null && e < f.eyes.Length && f.eyes[e] != null ? f.eyeScale[e] : c.allEyes[e].transform.localScale; }
        internal static Vector3 HeadScale61(Creature c, Transform mesh) { var f = Face61(c); return f != null && f.head == mesh ? f.headScale : mesh.localScale; }
        static Color Iris61(Creature c) { var f = Face61(c); return f != null && f.hasIris ? f.iris : c.GetColor(Creature.ColorModifier.EyesIris); }
    }
}
