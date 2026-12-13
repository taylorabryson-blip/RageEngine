// Deadeye - where the vital points are inside an NPC: brain, eyes, throat, heart, lungs, liver, stomach, spleen, kidneys, guts.
// Positions use the same body frame as Rage Engine's organ placement (hips -> neck axis, his right, his front), so a hit
// Deadeye calls "liver" is where Rage Engine pulls a liver out of.
using System.Collections.Generic;
using ThunderRoad;
using UnityEngine;

namespace Deadeye
{
    internal static class Anatomy
    {
        internal struct Organ { public string name; public Vector3 pos, up, lateral; public float radius, frac; public bool torso; }

        // t = height between hips (0) and neck (1), x = his right (+), z = his front (+); radius in metres; frac = share of his health a Deadeye shot takes
        static readonly (string n, float t, float x, float z, float r, float f)[] torso = {
            ("Heart",      0.69f, -0.035f,  0.03f, 0.055f, 1.00f),
            ("Lung",       0.74f, -0.085f,  0.00f, 0.070f, 0.85f),
            ("Lung",       0.74f,  0.085f,  0.00f, 0.070f, 0.85f),
            ("Liver",      0.50f,  0.070f,  0.02f, 0.070f, 0.85f),
            ("Stomach",    0.50f, -0.060f,  0.04f, 0.055f, 0.60f),
            ("Spleen",     0.47f, -0.110f, -0.03f, 0.035f, 0.70f),
            ("Kidney",     0.42f, -0.050f, -0.06f, 0.040f, 0.80f),
            ("Kidney",     0.42f,  0.050f, -0.06f, 0.040f, 0.80f),
            ("Guts",       0.25f,  0.000f,  0.04f, 0.090f, 0.50f),
        };

        internal struct Frame { public Vector3 hips, axis, right, fwd, head, headUp, neck; public float len; public bool ok; }

        internal static Frame BodyFrame(Creature c)
        {
            var f = new Frame();
            var rd = c.ragdoll; if (rd == null || rd.parts == null || rd.headPart == null) return f;
            Vector3 hips = Vector3.zero; int n = 0; Vector3 neck = rd.headPart.transform.position - c.transform.up * 0.1f;
            foreach (var p in rd.parts)
            {
                if (p == null) continue;
                if ((p.type == RagdollPart.Type.LeftLeg || p.type == RagdollPart.Type.RightLeg) && (p.parentPart == null || p.parentPart.type != p.type)) { hips += p.transform.position; n++; }
                else if (p.type == RagdollPart.Type.Neck) neck = p.transform.position;
            }
            if (n == 0) return f;
            f.hips = hips / n; f.neck = neck;
            Vector3 axis = neck - f.hips; f.len = axis.magnitude;
            if (f.len < 0.2f) { f.axis = c.transform.up; f.len = 0.55f; } else f.axis = axis / f.len;
            f.right = Vector3.ProjectOnPlane(c.transform.right, f.axis).normalized;
            f.fwd = Vector3.Cross(f.right, f.axis);
            f.head = rd.headPart.transform.position;
            Vector3 hu = f.head - neck; f.headUp = hu.sqrMagnitude > 1e-4f ? hu.normalized : f.axis;
            f.ok = true;
            return f;
        }

        /// Every vital point of this NPC, in world space.
        internal static void Organs(Creature c, List<Organ> into)
        {
            into.Clear();
            var f = BodyFrame(c); if (!f.ok) return;
            foreach (var o in torso)
                into.Add(new Organ { name = o.n, pos = f.hips + f.axis * (o.t * f.len) + f.right * o.x + f.fwd * o.z, up = f.axis, lateral = Mathf.Abs(o.x) > 0.01f ? f.right * Mathf.Sign(o.x) : Vector3.zero, radius = o.r, frac = o.f, torso = true });
            Vector3 faceFwd = Vector3.ProjectOnPlane(f.fwd, f.headUp).normalized, faceRight = Vector3.Cross(f.headUp, faceFwd);
            into.Add(new Organ { name = "Brain", up = f.headUp, pos = f.head + f.headUp * 0.04f, radius = 0.07f, frac = 1f });
            into.Add(new Organ { name = "Eye", up = f.headUp, pos = f.head + faceFwd * 0.085f + f.headUp * 0.03f - faceRight * 0.032f, radius = 0.02f, frac = 1f });
            into.Add(new Organ { name = "Eye", up = f.headUp, pos = f.head + faceFwd * 0.085f + f.headUp * 0.03f + faceRight * 0.032f, radius = 0.02f, frac = 1f });
            into.Add(new Organ { name = "Throat", up = f.headUp, pos = Vector3.Lerp(f.neck, f.head, 0.25f) + faceFwd * 0.045f, radius = 0.04f, frac = 0.9f });
        }

        internal enum Grade { None, Injury, Critical, Lethal }   // yellow injures, orange might kill, red always kills
        internal struct Hit { public Grade grade; public string name; public float frac; }

        static readonly List<Organ> tmp = new List<Organ>();

        /// What is at this point of his body? (a point on the skin counts for the organ right behind it)
        internal static Hit Classify(Creature c, RagdollPart part, Vector3 p)
        {
            var t = part != null ? part.type : RagdollPart.Type.Torso;
            if (t == RagdollPart.Type.Head || t == RagdollPart.Type.Neck)
            {
                Organs(c, tmp);
                foreach (var o in tmp) if (o.name == "Eye" && Vector3.Distance(p, o.pos) < 0.04f) return new Hit { grade = Grade.Lethal, name = "Eye", frac = 1f };
                if (t == RagdollPart.Type.Neck) return new Hit { grade = Grade.Lethal, name = "Throat", frac = 0.9f };
                return new Hit { grade = Grade.Lethal, name = "Head", frac = 1f };
            }
            if (t == RagdollPart.Type.Torso)
            {
                var f = BodyFrame(c);
                if (f.ok)
                {
                    Vector3 d = p - f.hips;
                    float tt = Vector3.Dot(d, f.axis) / f.len, x = Vector3.Dot(d, f.right), z = Vector3.Dot(d, f.fwd);
                    Hit best = default; float bestK = 1f;
                    foreach (var o in torso)
                    {
                        // the organ runs through the body front to back for a hit's purposes, but back organs need a hit from behind
                        if (o.z < -0.03f && z > 0.02f) continue;
                        float dh = (tt - o.t) * f.len, dx = x - o.x;
                        float k = Mathf.Sqrt(dh * dh + dx * dx) / (o.r + 0.02f);
                        if (k < bestK) { bestK = k; best = new Hit { grade = o.n == "Heart" ? Grade.Lethal : Grade.Critical, name = o.n, frac = o.f }; }
                    }
                    if (bestK < 1f) return best;
                }
                return new Hit { grade = Grade.None, name = "Body", frac = 0.3f };
            }
            if (t == RagdollPart.Type.LeftFoot || t == RagdollPart.Type.RightFoot) return new Hit { grade = Grade.Injury, name = "Foot", frac = 0.15f };
            if (t == RagdollPart.Type.LeftLeg || t == RagdollPart.Type.RightLeg) return new Hit { grade = Grade.Injury, name = "Leg", frac = 0.2f };
            if (t == RagdollPart.Type.LeftHand || t == RagdollPart.Type.RightHand) return new Hit { grade = Grade.Injury, name = "Hand", frac = 0.12f };
            return new Hit { grade = Grade.Injury, name = "Arm", frac = 0.15f };
        }

        /// The sure kills: red. Everything else vital is orange.
        internal static bool Sure(string name) => name == "Heart" || name == "Brain" || name == "Head" || name == "Eye" || name == "Throat";

        internal static bool IsLeg(RagdollPart.Type t) => t == RagdollPart.Type.LeftLeg || t == RagdollPart.Type.RightLeg || t == RagdollPart.Type.LeftFoot || t == RagdollPart.Type.RightFoot;
        internal static RagdollHand HandFor(Creature c, RagdollPart.Type t) =>
            t == RagdollPart.Type.LeftArm || t == RagdollPart.Type.LeftHand ? c.handLeft : t == RagdollPart.Type.RightArm || t == RagdollPart.Type.RightHand ? c.handRight : null;
    }
}
