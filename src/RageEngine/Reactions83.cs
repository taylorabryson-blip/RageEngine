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
                { if (On("arm90")) try { ArmShot90(s, part, p, graze); } catch (System.Exception __ge) { Fail42("arm90", __ge); } }
            }
        }

        // ------------------------------------------------------------------ 0.90: can he still use that arm?
        /// A bullet in the arm (or a chunk torn off its edge, or the shoulder) - then the body decides, like a person
        /// would: most of the time he keeps his grip and flinches; a worse wound makes the hand open and he drops what
        /// he holds; a shattered shoulder or the arm shot again and again and it's useless - it hangs and he holds it.
        void ArmShot90(NpcState s, RagdollPart part, Vector3 p, bool graze)
        {
            var c = s.creature;
            var t = part.type;
            var side = Has(t, RagdollPart.Type.LeftArm | RagdollPart.Type.LeftHand) ? Side.Left : Side.Right;
            bool upper = part.parentPart != null && Has(part.parentPart.type, RagdollPart.Type.Torso);
            bool shoulder = upper && (p - part.transform.position).sqrMagnitude < 0.09f * 0.09f;
            bool hand = Has(t, RagdollPart.Type.LeftHand | RagdollPart.Type.RightHand);
            float hurt = (graze ? 0.3f : 0.6f) + (shoulder ? 0.25f : 0f) + (hand ? 0.15f : 0f) + 0.12f * Mathf.Min(4, s.armChunks90)
                       + 0.3f * (1f - HpFrac(c)) - (Tank(s) ? 0.6f : 0f) - (s.will44 ? 0.15f : 0f) - (s.onAdrenaline ? 0.3f : 0f);
            float roll = hurt * 0.8f + Random.value * 0.45f;
            var h = Hand(c, side);
            bool holding = h != null && h.grabbedHandle != null && !(h.grabbedHandle is HandleRagdoll);
            if (roll > 1.0f)
            {
                if (holding) { if (On("disarm83")) try { h.UnGrab(false); } catch (System.Exception __ge) { Fail42("disarm83", __ge); } }
                HurtArm84(s, side, Random.Range(25f, 55f));
                Scream(s, true);
                StartClutch(s, part, p, side == Side.Left ? Side.Right : Side.Left, false, false);
                Log($"{WhoIs(s)}: shot in the {(shoulder ? "shoulder" : t.ToString())} - the arm's done");
            }
            else if (roll > 0.62f)
            {
                if (holding) { if (On("disarm83")) try { h.UnGrab(false); } catch (System.Exception __ge) { Fail42("disarm83", __ge); } }
                Loosen(s, side == Side.Left ? RagdollPart.Type.LeftArm | RagdollPart.Type.LeftHand : RagdollPart.Type.RightArm | RagdollPart.Type.RightHand, 0.85f, Random.Range(1.5f, 3f));
                if (!graze || Random.value < 0.5f) Scream(s, true);
                StartClutch(s, part, p, side == Side.Left ? Side.Right : Side.Left, false, false);
                if (s.clutching) s.clutchUntil = Time.time + Random.Range(1f, 2f);
                Log($"{WhoIs(s)}: shot in the {(shoulder ? "shoulder" : t.ToString())} - the hand opens{(holding ? ", drops it" : "")}");
            }
            else
            {
                Loosen(s, side == Side.Left ? RagdollPart.Type.LeftArm | RagdollPart.Type.LeftHand : RagdollPart.Type.RightArm | RagdollPart.Type.RightHand, 0.5f, 0.5f);
                SetMelee(s, false, Time.time + 0.5f);
                if (Random.value < 0.4f) Speak(s, "pain");
                Log($"{WhoIs(s)}: shot in the {(shoulder ? "shoulder" : t.ToString())} - keeps his grip");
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
