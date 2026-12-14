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
            bool leg = Has(t, RagdollPart.Type.LeftLeg | RagdollPart.Type.RightLeg | RagdollPart.Type.LeftFoot | RagdollPart.Type.RightFoot);
            bool arm = Has(t, RagdollPart.Type.LeftArm | RagdollPart.Type.RightArm | RagdollPart.Type.LeftHand | RagdollPart.Type.RightHand);
            s.pain = Mathf.Max(s.pain, graze ? 0.6f : 1f);
            if (leg)
            {
                BuckleLeg(s, Has(t, RagdollPart.Type.LeftLeg | RagdollPart.Type.LeftFoot) ? RagdollPart.Type.LeftLeg : RagdollPart.Type.RightLeg, graze ? 0.6f : 1.2f);
                if (!graze || Random.value < 0.5f) Scream(s, true);
                StartClutch(s, part, p, null, false, !graze);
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
                StartClutch(s, part, p, side == Side.Left ? Side.Right : Side.Left, false, false);
            }
        }
    }
}
