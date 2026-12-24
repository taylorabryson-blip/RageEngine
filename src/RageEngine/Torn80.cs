// Rage Engine 0.80 - limbs don't just pop off clean. Often what's shot or hacked off stays hanging from him by skin,
// sinew and the strings of meat - swinging, dragging, stretching - until it tears free. Blood pumps from the stump
// and drips from the limb.
using ThunderRoad;
using UnityEngine;
using Random = UnityEngine.Random;

namespace RageEngine
{
    public sealed partial class RageEngineScript
    {
        void Torn80(NpcState s, RagdollPart stump, RagdollPart limb)
        {
            var c = s.creature;
            Vector3 at = limb.transform.position;
            // the stump pumps; the limb drips
            AddBleed62(s, stump, at, 0.9f, true);
            { if (On("torn.drip")) try { BloodAt62(at, (at - stump.transform.position).normalized + Vector3.down, limb.transform); } catch (System.Exception __ge) { Fail42("torn.drip", __ge); } }
            Stamp(c, at, 0.09f, "blood_splatter", 0.95f, true);
            // hanging on by what's left
            bool gunned = Time.time - s.gunHitAt76 < 0.3f;
            if (Random.value > (gunned ? 0.6f : 0.35f)) return;
            var a = stump.physicBody != null ? stump.physicBody.rigidBody : null;
            var b = limb.physicBody != null ? limb.physicBody.rigidBody : null;
            if (a == null || b == null) return;
            var j = b.gameObject.AddComponent<ConfigurableJoint>();
            j.connectedBody = a; j.autoConfigureConnectedAnchor = false;
            j.anchor = b.transform.InverseTransformPoint(at); j.connectedAnchor = a.transform.InverseTransformPoint(at);
            j.xMotion = j.yMotion = j.zMotion = ConfigurableJointMotion.Limited;
            j.angularXMotion = j.angularYMotion = j.angularZMotion = ConfigurableJointMotion.Free;
            j.linearLimit = new SoftJointLimit { limit = Random.Range(0.04f, 0.1f) };
            j.linearLimitSpring = new SoftJointLimitSpring { spring = 400f, damper = 20f };
            j.enableCollision = false;
            j.breakForce = Random.Range(180f, 450f) * Mathf.Max(1f, b.mass);
            torn80.Add(j);
            Log($"{WhoIs(s)}: his {limb.type} hangs on by a thread");
        }
        static readonly string[] gore80 = { "RageEngine_Guts", "RageEngine_Chunk", "RageEngine_WoundFlesh", "RageEngine_WoundFill", "RageEngine_Vomit", "RageEngine_TornPiece",
            "RageEngine_Spray", "RageEngine_Shard", "RageEngine_Organ", "RageEngine_RE_", "RageEngine_Inside", "RageEngine_Hole", "RageEngine_GorePiece", "RageEngine_Eyeball",
            "RageEngine_Dangle", "RageEngine_Crater", "RageEngine_BulletWound", "RageEngine_BloodBurst", "RageEngine_Point", "RageEngine_Knot", "RageEngine_Nerve", "RageEngine_Bone" };

        /// A body the game hands out again gets its own face and skin back first: the last man's dented, holed or
        /// carved meshes, painted wounds, popped eyes, crushed head and anything stuck in him all go.
        void Fresh80(Creature c)
        {
            RestoreEyes49(c);
            for (int i = crushedHeads.Count - 1; i >= 0; i--) { var t = crushedHeads[i].t; if (t == null) { crushedHeads.RemoveAt(i); continue; } if (t.IsChildOf(c.transform)) { t.localScale = Vector3.one; crushedHeads.RemoveAt(i); } }   // 0.98: was putting the CRUSHED size back on the next man
            HeadDeform.Restore(c);
            SkinPaint.Restore(c);
            ForgetMocap98(c); Forget11(c);
            ForgetSkin(c);
            foreach (var t in c.GetComponentsInChildren<Transform>(true))
            {
                if (t == null || t == c.transform) continue;
                string n = t.name;
                if (!n.StartsWith("RageEngine_")) continue;
                foreach (var g in gore80) if (n.StartsWith(g)) { Object.Destroy(t.gameObject); break; }
            }
            foreach (var j in c.GetComponentsInChildren<ConfigurableJoint>(true)) if (torn80.Contains(j)) { torn80.Remove(j); Object.Destroy(j); }
            if (c.allEyes != null) foreach (var e in c.allEyes) if (e != null) { e.closeAmount = 0f; e.SetClose(); }
        }

        static readonly System.Collections.Generic.List<ConfigurableJoint> torn80 = new System.Collections.Generic.List<ConfigurableJoint>();
    }
}
