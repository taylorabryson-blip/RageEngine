// Rage Engine 0.83 - how a man reacts to being shot in a limb. Shot in the leg: the knee gives, he screams and grabs
// it. Shot in the arm, elbow or hand: whatever that hand held falls out of it, he screams and grabs the arm with the
// other hand.
using ThunderRoad;
using UnityEngine;
using Random = UnityEngine.Random;

namespace RageEngine
{
    public sealed partial class RageEngineScript
    {
        void ShotLimb83(NpcState s, RagdollPart part, Vector3 p, bool graze)
        {
            var c = s.creature;
            var t = part.type;
            // 0.87: one reaction per blast, not one per pellet
            if (Time.time - s.limbShotAt87 < 0.2f) return;
            s.limbShotAt87 = Time.time;
            bool leg = Has(t, RagdollPart.Type.LeftLeg | RagdollPart.Type.RightLeg | RagdollPart.Type.LeftFoot | RagdollPart.Type.RightFoot);
            bool arm = Has(t, RagdollPart.Type.LeftArm | RagdollPart.Type.RightArm | RagdollPart.Type.LeftHand | RagdollPart.Type.RightHand);
            s.pain = Mathf.Max(s.pain, graze ? 0.6f : 1f);
            if (leg)
            {
                // the knee dips; it takes a few hits to the legs (or a broken bone) before he actually goes down
                if (Time.time > s.legHitDecay87) s.legHits87 = 0;
                s.legHits87++; s.legHitDecay87 = Time.time + 6f;
                float buckle = graze ? 0.4f : s.legHits87 >= 3 ? 1.3f : 0.65f;
                BuckleLeg(s, Has(t, RagdollPart.Type.LeftLeg | RagdollPart.Type.LeftFoot) ? RagdollPart.Type.LeftLeg : RagdollPart.Type.RightLeg, buckle);
                if (!graze || Random.value < 0.5f) Scream(s, true);
                StartClutch(s, part, p, null, false, false);
                Log($"{WhoIs(s)}: shot in the {t} - grabs it");
            }
            else if (arm)
            {
                var side = Has(t, RagdollPart.Type.LeftArm | RagdollPart.Type.LeftHand) ? Side.Left : Side.Right;
                if (!graze)
                {
                    var h = Hand(c, side);
                    if (h != null && h.grabbedHandle != null && !(h.grabbedHandle is HandleRagdoll)) { if (On("disarm83")) try { h.UnGrab(false); Log($"{WhoIs(s)}: shot in the {t} - drops what he held"); } catch (System.Exception __ge) { Fail42("disarm83", __ge); } }
                }
                if (!graze || Random.value < 0.5f) Scream(s, true);
                if (!graze) HurtArm84(s, side, Random.Range(30f, 60f));
                StartClutch(s, part, p, side == Side.Left ? Side.Right : Side.Left, false, false);
            }
        }
        // ------------------------------------------------------------------ 0.84: a useless arm
        /// That arm is done for now: it hangs tucked against his belly, holds nothing, and whenever his other hand is
        /// free it holds the hurt arm. It lasts until it wears off, he's out, or he's dead.
        internal void HurtArm84(NpcState s, Side side, float seconds)
        {
            s.armHurt84 = side == Side.Left ? 1 : 2;
            s.armHurtUntil84 = Mathf.Max(s.armHurtUntil84, Time.time + seconds);
            s.armNext84 = 0f;
            Log($"{WhoIs(s)}: {(side == Side.Left ? "left" : "right")} arm useless for {seconds:0}s");
        }

        void TickArm84(NpcState s, float now)
        {
            if (s.armHurt84 == 0) return;
            var c = s.creature; var ik = c.ragdoll != null ? c.ragdoll.ik : null;
            var side = s.armHurt84 == 1 ? Side.Left : Side.Right;
            if (c.isKilled || s.knockedOut || now > s.armHurtUntil84 || ik == null)
            {
                if (ik != null && !(s.clutching && s.clutchSide == side)) { ik.SetHandAnchor(side, null); ik.SetHandState(side, false, false); }
                s.armHurt84 = 0; return;
            }
            if (now < s.armNext84) return;
            s.armNext84 = now + 0.8f;
            // it can't hold anything
            var h = Hand(c, side);
            if (h != null && h.grabbedHandle != null && !(h.grabbedHandle is HandleRagdoll)) { if (On("arm84.drop")) try { h.UnGrab(false); } catch (System.Exception __ge) { Fail42("arm84.drop", __ge); } }
            // tucked in against his belly (unless that hand is pressed on a wound of its own)
            var chest = ChestPart(c);
            if (chest != null && !(s.clutching && s.clutchSide == side))
            {
                if (s.tuck84 == null) s.tuck84 = new GameObject("RageEngine_ArmTuck").transform;
                s.tuck84.SetParent(chest.transform, false);
                Vector3 fw = c.transform.forward, rt = c.transform.right;
                s.tuck84.position = chest.transform.position + fw * 0.17f - c.transform.up * 0.14f + rt * (side == Side.Left ? -0.07f : 0.07f);
                s.tuck84.rotation = Quaternion.LookRotation(side == Side.Left ? rt : -rt, fw);
                ik.SetHandAnchor(side, s.tuck84); ik.SetHandState(side, true, true);
            }
            // the other hand holds it whenever it's free (it lets go to fight)
            var other = side == Side.Left ? Side.Right : Side.Left;
            if (!s.clutching && HandFree(c, other) && !s.onAdrenaline)
            {
                RagdollPart arm = null;
                foreach (var p in c.ragdoll.parts) if (p != null && p.type == (side == Side.Left ? RagdollPart.Type.LeftArm : RagdollPart.Type.RightArm) && p.parentPart != null && p.parentPart.type == p.type) { arm = p; break; }
                if (arm != null) StartClutch(s, arm, arm.transform.position, other, false, false);
            }
        }
    }
}
