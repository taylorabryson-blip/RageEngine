// Rage Engine 0.98 - motion-captured reactions and deaths (the Mixamo clips in Clips98).
//   ALIVE, ON HIS FEET   a hit plays a real flinch over his upper body (his legs stay the game's, so he never slides
//                        or gets stuck): chest, head and arms go where the capture says, then ease back.
//   SHOT DEAD / DOWN     the body is a ragdoll, and every limb is steered toward the capture's pose with muscle-like
//                        torque while his hips are held up and carried the way the actor's were - so he falls the
//                        way a man falls, but it's still physics: walls, stairs, more bullets all still act on him.
//                        The muscles fade out over the clip and he ends limp.
// Each one belongs to one life of one body: it lives on the body only while it plays and is destroyed with it.
using System.Collections.Generic;
using ThunderRoad;
using UnityEngine;
using Random = UnityEngine.Random;

namespace RageEngine
{
    internal sealed class Clip98
    {
        internal const int N = 13;
        internal readonly string name; internal readonly float len; readonly float[][] f;
        internal Clip98(string name, float len, string s)
        {
            this.name = name; this.len = len; var r = s.Split(';'); f = new float[r.Length][];
            for (int i = 0; i < r.Length; i++) { var c = r[i].Split(','); f[i] = new float[c.Length]; for (int j = 0; j < c.Length; j++) f[i][j] = int.Parse(c[j], System.Globalization.CultureInfo.InvariantCulture) * 0.001f; }
        }
        static readonly int[] swap = { 0, 1, 2, 3, 4, 7, 8, 5, 6, 11, 12, 9, 10 };
        /// Directions in his facing frame at time t (held on the last frame), and hips (height, forward, right) in leg lengths.
        internal Vector3 At(float t, bool mirror, Vector3[] into)
        {
            float x = Mathf.Clamp01(len > 0f ? t / len : 1f) * (f.Length - 1); int a = Mathf.Min((int)x, f.Length - 1), b = Mathf.Min(a + 1, f.Length - 1); float k = x - a;
            var A = f[a]; var B = f[b];
            for (int i = 0; i < N; i++)
            {
                int src = mirror ? swap[i] : i;
                var v = new Vector3(Mathf.Lerp(A[src * 3], B[src * 3], k), Mathf.Lerp(A[src * 3 + 1], B[src * 3 + 1], k), Mathf.Lerp(A[src * 3 + 2], B[src * 3 + 2], k));
                if (mirror) v = (i == 0 || i == 2) ? new Vector3(v.x, -v.y, -v.z) : new Vector3(-v.x, v.y, v.z);
                into[i] = v.normalized;
            }
            var h = new Vector3(Mathf.Lerp(A[N * 3], B[N * 3], k), Mathf.Lerp(A[N * 3 + 1], B[N * 3 + 1], k), Mathf.Lerp(A[N * 3 + 2], B[N * 3 + 2], k));
            if (mirror) h.z = -h.z;
            return h;
        }
    }

    /// The physical one: a ragdoll steered toward a captured fall.
    public sealed class MocapDrive98 : MonoBehaviour
    {
        internal static int live;
        Creature c; Clip98 clip; bool mirror; float t0, leg = 0.9f, ground, mass, strength = 1f; Quaternion face; Vector3 start;
        RagdollPart root, chest, neck, head, uaL, faL, haL, uaR, faR, haR, thL, caL, foL, thR, caR, foR;
        readonly Vector3[] d = new Vector3[Clip98.N];
        internal string ClipName => clip != null ? clip.name : "";

        internal static MocapDrive98 Play(Creature c, Clip98 clip, bool mirror, Vector3 facing, float strength = 1f)
        {
            if (c == null || clip == null || c.ragdoll == null || c.ragdoll.parts == null) return null;
            foreach (var old in c.gameObject.GetComponents<MocapDrive98>()) Object.Destroy(old);
            var m = c.gameObject.AddComponent<MocapDrive98>();
            if (!m.Init(c, clip, mirror, facing, strength)) { Object.Destroy(m); return null; }
            return m;
        }

        bool Init(Creature c, Clip98 clip, bool mirror, Vector3 facing, float strength)
        {
            this.c = c; this.clip = clip; this.mirror = mirror; this.strength = strength; t0 = Time.time;
            var rag = c.ragdoll; root = rag.rootPart; head = rag.headPart;
            var an = c.animator;
            RagdollPart P(HumanBodyBones hb)
            {
                if (an == null || !an.isHuman) return null;
                var t = an.GetBoneTransform(hb); if (t == null) return null;
                foreach (var p in rag.parts) if (p != null && (p.meshBone == t || (p.bone != null && p.bone.mesh == t))) return p;
                return null;
            }
            chest = P(HumanBodyBones.UpperChest) ?? P(HumanBodyBones.Chest) ?? P(HumanBodyBones.Spine); neck = P(HumanBodyBones.Neck);
            uaL = P(HumanBodyBones.LeftUpperArm); faL = P(HumanBodyBones.LeftLowerArm); haL = P(HumanBodyBones.LeftHand);
            uaR = P(HumanBodyBones.RightUpperArm); faR = P(HumanBodyBones.RightLowerArm); haR = P(HumanBodyBones.RightHand);
            thL = P(HumanBodyBones.LeftUpperLeg); caL = P(HumanBodyBones.LeftLowerLeg); foL = P(HumanBodyBones.LeftFoot);
            thR = P(HumanBodyBones.RightUpperLeg); caR = P(HumanBodyBones.RightLowerLeg); foR = P(HumanBodyBones.RightFoot);
            if (root == null || chest == null || thL == null || thR == null || caL == null || caR == null) return false;
            leg = Mathf.Clamp((caL.transform.position - thL.transform.position).magnitude + ((foL != null ? foL.transform.position : caL.transform.position) - caL.transform.position).magnitude, 0.6f, 1.2f);
            facing.y = 0f; if (facing.sqrMagnitude < 1e-4f) facing = c.transform.forward; facing.y = 0f;
            face = Quaternion.LookRotation(facing.normalized);
            start = root.transform.position;
            ground = Physics.Raycast(start + Vector3.up * 0.2f, Vector3.down, out var h, 3f, ~0, QueryTriggerInteraction.Ignore) && h.collider.GetComponentInParent<Creature>() == null ? h.point.y : start.y - leg * 1.05f;
            mass = 0f; foreach (var p in rag.parts) if (p != null && p.physicBody != null) mass += p.physicBody.mass;
            live++;
            return true;
        }

        void OnDestroy() { live = Mathf.Max(0, live - 1); }

        void FixedUpdate()
        {
            if (c == null || clip == null || c.ragdoll == null) { Destroy(this); return; }
            float t = Time.time - t0;
            if (t > clip.len + 0.4f || c.ragdoll.state == Ragdoll.State.Standing && !c.isKilled) { Destroy(this); return; }
            bool held = false; try { held = c.ragdoll.isGrabbed || c.ragdoll.isTkGrabbed || (c.ragdoll.handlers != null && c.ragdoll.handlers.Count > 0); } catch { }
            if (held) { Destroy(this); return; }                                                                   // you've got hold of him: he's yours
            // the muscles: full through most of the fall, then they let go
            float w = strength * (t < clip.len * 0.7f ? 1f : Mathf.Clamp01(1f - (t - clip.len * 0.7f) / (clip.len * 0.3f + 0.4f)));
            if (w <= 0.01f) return;
            var hp = clip.At(t, mirror, d);
            Vector3 W(int i) => face * d[i];
            // hips: held up and carried as the actor's were
            var rb = root.physicBody;
            if (rb != null)
            {
                Vector3 want = start + face * new Vector3(hp.z, 0f, hp.y) * leg; want.y = ground + hp.x * leg;
                Vector3 pos = root.transform.position, v = rb.velocity;
                Vector3 acc = new Vector3((want.x - pos.x) * 40f - v.x * 9f, 0f, (want.z - pos.z) * 40f - v.z * 9f);
                acc = Vector3.ClampMagnitude(acc, 14f);
                float ay = Mathf.Clamp((want.y - pos.y) * 60f - v.y * 10f, -12f, 20f);
                rb.AddForce((acc + Vector3.up * ay) * mass * w * 0.85f, ForceMode.Force);
                // the rest of him doesn't just hang off the hips
                foreach (var p in c.ragdoll.parts) if (p != null && p != root && p.physicBody != null) p.physicBody.AddForce(Vector3.up * 9.81f * w * 0.55f, ForceMode.Acceleration);
            }
            // the pose
            Frame(root, thR.transform.position - thL.transform.position, chest.transform.position - root.transform.position, W(0), W(1), w);
            if (uaL != null && uaR != null) Frame(chest, uaR.transform.position - uaL.transform.position, (neck ?? head ?? chest).transform.position - chest.transform.position, W(2), W(3), w);
            if (neck != null && head != null) Turn(neck, head.transform.position - neck.transform.position, W(4), w * 0.8f);
            Limb(uaL, faL, W(5), w); Limb(faL, haL, W(6), w * 0.8f); Limb(uaR, faR, W(7), w); Limb(faR, haR, W(8), w * 0.8f);
            Limb(thL, caL, W(9), w); Limb(caL, foL, W(10), w); Limb(thR, caR, W(11), w); Limb(caR, foR, W(12), w);
        }

        static void Limb(RagdollPart a, RagdollPart b, Vector3 want, float w) { if (a != null && b != null) Turn(a, b.transform.position - a.transform.position, want, w); }

        const float Kp = 320f, Kd = 30f, Max = 600f;
        static void Turn(RagdollPart p, Vector3 cur, Vector3 want, float w)
        {
            var rb = p.physicBody; if (rb == null || cur.sqrMagnitude < 1e-6f) return;
            Spin(rb, Quaternion.FromToRotation(cur, want), w);
        }
        static void Frame(RagdollPart p, Vector3 right, Vector3 up, Vector3 wantRight, Vector3 wantUp, float w)
        {
            var rb = p.physicBody; if (rb == null) return;
            Vector3 f = Vector3.Cross(right, up), g = Vector3.Cross(wantRight, wantUp); if (f.sqrMagnitude < 1e-8f || g.sqrMagnitude < 1e-8f) return;
            Spin(rb, Quaternion.LookRotation(g, wantUp) * Quaternion.Inverse(Quaternion.LookRotation(f, up)), w);
        }
        static void Spin(PhysicBody rb, Quaternion q, float w)
        {
            q.ToAngleAxis(out float ang, out Vector3 axis); if (ang > 180f) ang -= 360f;
            if (float.IsNaN(axis.x) || axis.sqrMagnitude < 1e-6f) axis = Vector3.zero;
            Vector3 acc = axis * (ang * Mathf.Deg2Rad * Kp) - rb.angularVelocity * Kd;
            rb.AddTorque(Vector3.ClampMagnitude(acc, Max) * w, ForceMode.Acceleration);
        }
    }

    public sealed partial class RageEngineScript
    {
        internal static bool mocap98 = true;
        /// 1.0: captured falls only for the dead. A living man is never pulled toward a pose (it pinned men to the ground).
        internal static bool MocapAlive10 = false;
        /// 1.0: no holes or chunks cut out of his head mesh (dents and the full head burst stay).
        internal static bool NoHeadMesh10 = true;

        // ---------------------------------------------------------------- deaths and knock-downs (physics)
        /// Shot dead: which capture, from where the bullet came and what it hit.
        internal static bool MocapDeath98(NpcState s)
        {
            var c = s.creature; if (!mocap98 || c == null || s.lastShotPart95 == null) return false;
            Vector3 dir = s.lastShotDir95; dir.y = 0f; if (dir.sqrMagnitude < 1e-4f) dir = -c.transform.forward; dir.Normalize();
            Vector3 fw = c.transform.forward; fw.y = 0f; fw.Normalize(); Vector3 rt = Vector3.Cross(Vector3.up, fw);
            float along = Vector3.Dot(dir, fw), side = Vector3.Dot(dir, rt);        // along > 0: the bullet came from behind him
            var t = s.lastShotPart95.type;
            bool head = Has(t, RagdollPart.Type.Head | RagdollPart.Type.Neck), leg = Has(t, LegParts);
            var gun = PlayerGunItem65(); string gn = gun != null ? (gun.data.id + " " + gun.data.displayName).ToLowerInvariant() : "";
            bool shotgun = gn.Contains("shotgun") || gn.Contains("scatter") || gn.Contains("blunderbuss");
            float range = gun != null ? Vector3.Distance(gun.transform.position, c.transform.position) : 10f;
            bool blast = (shotgun && range < 5f) || (BigGun78() && range < 3f);
            Clip98 k; bool mirror = Random.value < 0.5f;
            if (Mathf.Abs(side) > 0.65f && !blast) { k = Clips98.DeathLeft; mirror = side > 0f; }             // pushed to his left = falls to his left
            else if (along > 0.3f) k = head ? Clips98.DeathBackHead : Clips98.DeathForward;                     // from behind: forward onto his face
            else if (blast) k = leg ? Clips98.KneelBlownBack : Clips98.BlownBack;                               // a blast takes him off his feet
            else if (head) k = Random.value < 0.75f ? Clips98.DeathFrontHead : Clips98.DeathCrouchHead;
            else if (leg) k = Clips98.DeathCrouchHead;
            else { float r = Random.value; k = r < 0.4f ? Clips98.Dying : r < 0.7f ? Clips98.DeathForward : Clips98.DeathFrontHead; }
            var m = MocapDrive98.Play(c, k, mirror, fw);
            if (m != null) Log($"{WhoIs(s)}: shot dead - mocap fall '{k.name}'{(mirror ? " (mirrored)" : "")}");
            return m != null;
        }

        /// Alive but going down (legs gone, blown over, knocked out).
        internal static void MocapDown98(NpcState s, Clip98 k, float strength = 0.85f)
        {
            var c = s.creature; if (!mocap98 || c == null) return;
            Vector3 fw = c.transform.forward; fw.y = 0f;
            var m = MocapDrive98.Play(c, k, Random.value < 0.5f, fw, strength);
            if (m != null) Log($"{WhoIs(s)}: goes down - mocap '{k.name}'");
        }

        // ---------------------------------------------------------------- flinches (on his feet, animation bones)
        internal static void MocapFlinch98(NpcState s, bool heavy, Vector3 dir)
        {
            var c = s.creature; if (!mocap98 || c == null || c.animator == null || !c.animator.isHuman) return;
            Vector3 rt = c.transform.right; float side = Vector3.Dot(dir, rt);
            s.flinch98 = heavy ? Clips98.HitHeavy : Clips98.HitLight; s.flinchAt98 = Time.time; s.flinchMirror98 = side > 0.25f ? true : side < -0.25f ? false : Random.value < 0.5f;
            s.flinchLen98 = heavy ? Random.Range(0.9f, 1.4f) : s.flinch98.len;
        }

        static readonly Vector3[] fd98 = new Vector3[Clip98.N];
        /// LateUpdate: after the game has animated him, his upper body goes where the capture says.
        static void LateFlinch98(NpcState s)
        {
            var k = s.flinch98; var c = s.creature; if (k == null) return;
            float t = Time.time - s.flinchAt98;
            if (c == null || c.isKilled || c.ragdoll == null || c.ragdoll.state != Ragdoll.State.Standing || t > s.flinchLen98) { s.flinch98 = null; return; }
            var an = c.animator; if (an == null || !an.isHuman) { s.flinch98 = null; return; }
            float w = 0.5f * Mathf.Clamp01(t / 0.06f) * Mathf.Clamp01((s.flinchLen98 - t) / 0.3f); if (w <= 0f) return;
            k.At(t, s.flinchMirror98, fd98);
            Vector3 fwd = c.transform.forward; fwd.y = 0f; var face = Quaternion.LookRotation(fwd.normalized);
            Vector3 W(int i) => face * fd98[i];
            Transform T(HumanBodyBones b) => an.GetBoneTransform(b);
            var chest = T(HumanBodyBones.UpperChest) ?? T(HumanBodyBones.Chest) ?? T(HumanBodyBones.Spine); var neck = T(HumanBodyBones.Neck); var head = T(HumanBodyBones.Head);
            var uaL = T(HumanBodyBones.LeftUpperArm); var faL = T(HumanBodyBones.LeftLowerArm); var haL = T(HumanBodyBones.LeftHand);
            var uaR = T(HumanBodyBones.RightUpperArm); var faR = T(HumanBodyBones.RightLowerArm); var haR = T(HumanBodyBones.RightHand);
            var spine = T(HumanBodyBones.Spine);
            if (chest == null || neck == null || head == null || uaL == null || uaR == null) { s.flinch98 = null; return; }
            Frame98(chest, uaR.position - uaL.position, neck.position - chest.position, W(2), W(3), w * 0.5f);   // 1.0: no spine bend - his weight stays over his feet
            Point98(neck, head.position + (head.position - neck.position), W(4), w * 0.7f);
            if (faL != null && haL != null && !s.clutching) { Point98(uaL, faL.position, W(5), w); Point98(faL, haL.position, W(6), w); }
            if (faR != null && haR != null && !HoldsWeapon98(c)) { Point98(uaR, faR.position, W(7), w); Point98(faR, haR.position, W(8), w); }
        }
        static bool HoldsWeapon98(Creature c) { try { var h = c.handRight; return h != null && h.grabbedHandle != null; } catch { return false; } }
        static void Point98(Transform b, Vector3 child, Vector3 want, float w)
        {
            Vector3 cur = child - b.position; if (cur.sqrMagnitude < 1e-8f || w <= 0f) return;
            b.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(cur, want), w) * b.rotation;
        }
        static void Frame98(Transform b, Vector3 right, Vector3 up, Vector3 wantRight, Vector3 wantUp, float w)
        {
            Vector3 f = Vector3.Cross(right, up), g = Vector3.Cross(wantRight, wantUp); if (f.sqrMagnitude < 1e-8f || g.sqrMagnitude < 1e-8f) return;
            b.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.LookRotation(g, wantUp) * Quaternion.Inverse(Quaternion.LookRotation(f, up)), w) * b.rotation;
        }

        void LateMocap98()
        {
            for (int i = 0; i < MaxTracked; i++) { var s = pool[i]; if (s != null && s.active && s.flinch98 != null) { if (On("flinch98")) try { LateFlinch98(s); } catch (System.Exception __ge) { Fail42("flinch98", __ge); } } }
        }

        /// A new life of a reused body: nothing of the last man's fall stays on it.
        static void ForgetMocap98(Creature c) { if (c != null) foreach (var m in c.gameObject.GetComponents<MocapDrive98>()) Object.Destroy(m); }
    }
}
