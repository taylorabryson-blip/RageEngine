// Rage Engine 1.1 - keeping him in one piece, and knowing what happened.
//   JOINTS   on a body that's down, every joint is watched. Physics may bend it, but a part that has come away from the
//            one it hangs on is put back and slowed to its speed, so a hand or a foot can't drift off with his skin.
//   SKIN     if skin is ever drawn between two parts that really are apart (a limb that was cut off under clothes the
//            game doesn't cut), the stretched triangles are taken out: the limb goes with its sleeve, nothing is smeared.
//   LOG      RageEngine-log.txt in the game's files folder, written line by line, so it survives a crash. The heavy steps
//            say when they start and end; if the last run died inside one, that one step stays off for the next run.
using System.Collections.Generic;
using System.IO;
using ThunderRoad;
using UnityEngine;

namespace RageEngine
{
    internal static class Trace11
    {
        static StreamWriter w; static int lines, errors;
        internal static void Open(string version)
        {
            string p = Path.Combine(Application.persistentDataPath, "RageEngine-log.txt"), old = Path.Combine(Application.persistentDataPath, "RageEngine-log-previous.txt"), died = null;
            try
            {
                if (File.Exists(p))
                {
                    var open = new List<string>();
                    foreach (var l in File.ReadAllLines(p)) { if (l.StartsWith(">> ")) open.Add(l.Substring(3)); else if (l.StartsWith("<< ") && open.Count > 0) open.RemoveAt(open.Count - 1); }
                    if (open.Count > 0) died = open[open.Count - 1];
                    File.Copy(p, old, true);
                }
            }
            catch { }
            w = new StreamWriter(new FileStream(p, FileMode.Create, FileAccess.Write, FileShare.ReadWrite)) { AutoFlush = true };
            Line($"Rage Engine {version} on {SystemInfo.deviceModel}, {SystemInfo.systemMemorySize} MB");
            if (died != null) { Line($"the last run ended inside '{died}'"); if (died != "hit") RageEngineScript.SkipOnce11(died); }
            Application.logMessageReceived += (msg, stack, type) => { if (type == LogType.Exception && errors++ < 40) Line("game exception: " + msg + " | " + (stack ?? "").Replace("\n", " < ")); };
            Application.lowMemory += () => Line("THE HEADSET SAYS IT IS LOW ON MEMORY");
        }
        internal static void Line(string s) { if (w == null || lines > 6000) return; lines++; try { w.WriteLine(s.StartsWith(">> ") || s.StartsWith("<< ") ? s : Time.realtimeSinceStartup.ToString("0.0") + "  " + s); } catch { w = null; } }
        internal static void Mark(string s) { if (w == null) return; try { w.WriteLine(s); } catch { w = null; } }
    }

    /// using var x = new Step11("name"): if the game dies in between, the log's last open step says where.
    internal readonly struct Step11 : System.IDisposable
    {
        readonly string n; internal Step11(string name) { n = name; Trace11.Mark(">> " + n); }
        public void Dispose() { if (n != null) Trace11.Mark("<< " + n); }
    }

    public sealed partial class RageEngineScript
    {
        static int hitDepth11;
        internal static void SkipOnce11(string feature) { disabled.Add(feature); Trace11.Line($"'{feature}' stays off for this run"); }

        // ---------------------------------------------------------------- joints
        sealed class Hang11 { public RagdollPart part, parent; public CharacterJoint joint; public Vector3 a, b; public bool lost; }
        sealed class Body11 { public Creature c; public List<Hang11> hangs = new List<Hang11>(); public float skinUntil, nextSkin, nextLog; public int gen; }
        static readonly Dictionary<Creature, Body11> bodies11 = new Dictionary<Creature, Body11>();
        static readonly List<Creature> gone11 = new List<Creature>();

        static Body11 Body(Creature c)
        {
            if (bodies11.TryGetValue(c, out var b)) return b;
            b = new Body11 { c = c };
            if (c.ragdoll != null && c.ragdoll.parts != null)
                foreach (var p in c.ragdoll.parts)
                {
                    var j = p != null ? p.characterJoint : null; if (j == null || j.connectedBody == null || p.isSliced) continue;
                    var par = j.connectedBody.GetComponent<RagdollPart>(); if (par == null) continue;
                    j.enableProjection = true; j.projectionDistance = 0.02f; j.projectionAngle = 20f;      // physics' own cure for a joint that's pulled apart
                    b.hangs.Add(new Hang11 { part = p, parent = par, joint = j, a = j.anchor, b = j.connectedAnchor });
                }
            return bodies11[c] = b;
        }

        internal static void Watch11(Creature c, float secs) { if (c != null) { var b = Body(c); b.skinUntil = Mathf.Max(b.skinUntil, Time.time + secs); } }

        /// After each physics step.
        void Joints11()
        {
            for (int i = 0; i < MaxTracked; i++) { var s = pool[i]; if (s != null && s.active && s.creature != null) { Body(s.creature); Hold11(bodies11[s.creature]); } }
            if (Time.frameCount % 60 != 0) return;
            gone11.Clear(); foreach (var kv in bodies11) if (kv.Key == null || !kv.Key.gameObject.activeInHierarchy) gone11.Add(kv.Key);
            foreach (var c in gone11) bodies11.Remove(c);
        }
        internal static void Forget11(Creature c) { if (c != null) bodies11.Remove(c); }

        static void Hold11(Body11 b)
        {
            var rag = b.c.ragdoll; if (rag == null || (rag.state != Ragdoll.State.Destabilized && rag.state != Ragdoll.State.Inert)) return;
            foreach (var h in b.hangs)
            {
                if (h.part == null || h.parent == null || h.part.isSliced || h.part.physicBody == null || h.parent.physicBody == null) continue;
                Vector3 to = h.parent.transform.TransformPoint(h.b) - h.part.transform.TransformPoint(h.a); float gap = to.magnitude;
                if (float.IsNaN(gap)) continue;
                if (gap < (rag.isGrabbed || rag.isTkGrabbed ? 0.14f : 0.05f)) continue;             // held by you: he may stretch a little
                if (gap > 1.5f && !h.lost) { h.lost = true; Trace11.Line($"{h.part.type} was {gap:0.0} m away from him"); }
                h.part.transform.position += to; h.part.physicBody.velocity = h.parent.physicBody.velocity;
                foreach (var m in b.c.GetComponents<MocapDrive98>()) Object.Destroy(m);                            // the fall that was playing lets go of him
                b.skinUntil = Mathf.Max(b.skinUntil, Time.time + 1f);
                if (Time.time > b.nextLog) { b.nextLog = Time.time + 1f; Trace11.Line($"{h.part.type} had come {gap * 100f:0} cm out of its joint - put back (joint {(h.joint == null ? "gone" : "there")})"); }
            }
        }

        // ---------------------------------------------------------------- skin
        static Mesh skinBake11;
        void Skin11()
        {
            foreach (var kv in bodies11)
            {
                var b = kv.Value; if (b.c == null || Time.time > b.skinUntil || Time.time < b.nextSkin) continue;
                b.nextSkin = Time.time + 0.4f; Trim11(b.c); break;                                          // one body a frame
            }
        }
        static readonly List<Vector3> now11 = new List<Vector3>(), rest11 = new List<Vector3>();
        static void Trim11(Creature c)
        {
            if (skinBake11 == null) skinBake11 = new Mesh();
            foreach (var r in c.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (r == null || !r.enabled || r.sharedMesh == null || !r.sharedMesh.isReadable) continue;
                var src = r.sharedMesh; r.BakeMesh(skinBake11, true); skinBake11.GetVertices(now11); src.GetVertices(rest11); if (now11.Count != rest11.Count) continue;
                float scale = Mathf.Max(0.01f, r.transform.lossyScale.x); int cut = 0; List<int>[] keep = null;
                {   // some meshes are stored in another size than they're drawn: compare like with like
                    var t0 = src.GetTriangles(0); var q = new List<float>(); for (int i = 0; i + 1 < t0.Length; i += Mathf.Max(3, t0.Length / 600 * 3)) { float o = (rest11[t0[i]] - rest11[t0[i + 1]]).magnitude; if (o > 1e-7f) q.Add((now11[t0[i]] - now11[t0[i + 1]]).magnitude / o); }
                    if (q.Count < 8) continue; q.Sort(); float k = q[q.Count / 2]; for (int i = 0; i < rest11.Count; i++) rest11[i] *= k;
                }
                bool Long(int a, int b) { float n = (now11[a] - now11[b]).magnitude * scale; return n > 0.09f && n > (rest11[a] - rest11[b]).magnitude * scale * 2.2f + 0.05f; }
                for (int sm = 0; sm < src.subMeshCount; sm++)
                {
                    var t = src.GetTriangles(sm); List<int> k = null;
                    for (int i = 0; i + 2 < t.Length; i += 3)
                    {
                        bool bad = Long(t[i], t[i + 1]) || Long(t[i + 1], t[i + 2]) || Long(t[i + 2], t[i]);
                        if (bad && k == null) { k = new List<int>(t.Length); for (int q = 0; q < i; q++) k.Add(t[q]); }
                        if (bad) cut++; else if (k != null) { k.Add(t[i]); k.Add(t[i + 1]); k.Add(t[i + 2]); }
                    }
                    if (k != null) { if (keep == null) keep = new List<int>[src.subMeshCount]; keep[sm] = k; }
                }
                if (cut == 0) continue;
                var m = HeadDeform.Editable(c, r); for (int sm = 0; sm < keep.Length; sm++) if (keep[sm] != null) m.SetTriangles(keep[sm], sm, false);
                r.sharedMesh = m; Trace11.Line($"{cut} stretched triangles taken out of '{r.name}'");
            }
        }

        // ---------------------------------------------------------------- getting ready before the first hit
        static bool warm11;
        void Warm11()
        {
            if (warm11 || Time.timeSinceLevelLoad < 1f) return;
            if (GoreTex.Trickle()) return;
            foreach (var k in new[] { "RE_CraterHead", "RE_CraterBody", "RE_CraterLimb", "RE_CraterJaw", "RE_NeckStump" }) if (!craterMats10.ContainsKey(k)) { CraterMat10(k); return; }
            warm11 = true; Trace11.Line("everything loaded, ready for a fight");
        }
    }
}
