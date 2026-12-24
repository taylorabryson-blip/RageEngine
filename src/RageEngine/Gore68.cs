// Rage Engine 0.68 - more gore.
//   57 new modelled pieces: torn flesh chunks, bone splinters, tendons, muscle strips, blood vessels, skin flaps, fat
//   and gristle. Exit wounds, head shots and blown-off limbs throw a mix of them.
//   TENDONS     A cut-off limb leaves tendons, muscle strips and vessels hanging from the stump - and from the limb.
//   GUNS TEAR   A heavy hit - a shotgun up close, a rifle, a big handgun - can blow a limb clean off. Small guns can too,
//               rarely. Big body shots tear chunks out of him.
using System.Collections.Generic;
using ThunderRoad;
using UnityEngine;
using Random = UnityEngine.Random;

namespace RageEngine
{
    public sealed partial class RageEngineScript
    {
        public static bool gunLimbs68 = true;

        static readonly Dictionary<string, int> variants68 = new Dictionary<string, int>();
        internal static int Variants68(string prefix)
        {
            if (variants68.TryGetValue(prefix, out int n)) return n;
            n = 0; while (BoneModels.Get(prefix + "_" + (n + 1)) != null) n++;
            return variants68[prefix] = n;
        }

        /// A mixed spray of torn tissue: flesh, muscle, fat, skin, gristle (bone if there's bone).
        internal static void TissueBurst68(Vector3 at, Vector3 dir, float amount, Creature c, bool bone)
        {
            if (ExternalGore) return;
            int k = Mathf.Max(1, Mathf.RoundToInt(amount));
            // 0.78: a few real pieces, not a shower of them
            SpawnGoreModels(at, dir, "RE_FleshChunk", Random.Range(1, k + 1), organMat44("RE_FleshChunk"), 1f, c);
            if (Random.value < 0.5f) SpawnGoreModels(at, dir, "RE_MuscleStrip", 1, organMat44("RE_MuscleStrip"), 0.9f, c);
            if (Random.value < 0.35f) SpawnGoreModels(at, dir, "RE_SkinFlap", 1, organMat44("RE_SkinFlap"), 0.9f, c);
            if (Random.value < 0.3f) SpawnGoreModels(at, dir, "RE_FatGlob", 1, organMat44("RE_FatGlob"), 0.8f, c);
            if (bone && Random.value < 0.5f) SpawnGoreModels(at, dir, "RE_BoneChip", Random.Range(1, Mathf.Min(3, k + 1)), organMat44("RE_BoneChip"), 1.1f, c);
        }

        /// Pieces left hanging off a cut: tendons, muscle strips, vessels, pointing down from the cut face.
        internal static void Dangle68(RagdollPart part, Vector3 at, int count, NpcState s)
        {
            if (ExternalGore || part == null) return;
            string[] kinds = { "RE_Tendon", "RE_Tendon", "RE_MuscleStrip", "RE_Vessel", "RE_Tendon", "RE_MuscleStrip" };
            for (int i = 0; i < count; i++)
            {
                string k = kinds[Random.Range(0, kinds.Length)];
                int nv = Variants68(k); if (nv == 0) continue;
                var mesh = BoneModels.Get(k + "_" + Random.Range(1, nv + 1)); if (mesh == null) continue;
                var go = new GameObject("RageEngine_Dangle");
                go.transform.SetParent(part.transform, false);
                go.transform.position = at + Random.insideUnitSphere * 0.02f;
                go.transform.rotation = Quaternion.Euler(Random.Range(-20f, 20f), Random.Range(0f, 360f), Random.Range(-20f, 20f));   // hangs down
                go.transform.localScale = Vector3.one * Random.Range(0.8f, 1.2f);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = organMat44(k); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                if (s != null) s.boneMeshes.Add(go);
                Object.Destroy(go, 240f);
            }
        }

        /// From BulletWound62: does this shot take the limb off?
        bool GunLimb68(NpcState s, RagdollPart part, Vector3 p, Vector3 dir)
        {
            if (!gunLimbs68 || part == null || part.isSliced) return false;
            if (Tank(s) && !Mega90()) return false;                                                   // 0.90: super soldiers keep their limbs
            var t = part.type;
            if (!Has(t, RagdollPart.Type.LeftArm | RagdollPart.Type.RightArm | RagdollPart.Type.LeftLeg | RagdollPart.Type.RightLeg | RagdollPart.Type.LeftHand | RagdollPart.Type.RightHand | RagdollPart.Type.LeftFoot | RagdollPart.Type.RightFoot)) return false;
            var g = PlayerGunItem65();
            string gn = g != null ? (g.data.id + " " + g.data.displayName).ToLowerInvariant() : "";
            int kind = g != null ? GunKind61(g.data.id, g.data.displayName) : 1;
            bool shotgun = gn.Contains("shotgun") || gn.Contains("12g") || gn.Contains("gauge") || gn.Contains("sawed") || gn.Contains("sawn");
            bool bigPistol = gn.Contains("magnum") || gn.Contains("deagle") || gn.Contains("desert eagle") || gn.Contains(".44") || gn.Contains(".50");
            var pc = Player.local != null ? Player.local.creature : null;
            float dist = pc != null ? Vector3.Distance(pc.transform.position, p) : 10f;
            float chance = shotgun ? Mathf.Lerp(0.75f, 0.15f, Mathf.InverseLerp(3f, 12f, dist))
                         : kind == 2 ? 0.5f : kind == 1 ? 0.25f : bigPistol ? 0.15f : 0.04f;
            bool extremity = Has(t, RagdollPart.Type.LeftHand | RagdollPart.Type.RightHand | RagdollPart.Type.LeftFoot | RagdollPart.Type.RightFoot);
            if (extremity) chance = shotgun ? Mathf.Lerp(1.4f, 0.5f, Mathf.InverseLerp(2f, 10f, dist)) : kind != 0 || bigPistol ? 0.9f : 0.45f;   // 0.98: a hand is small - a real round wrecks it
            // 0.87: one roll per blast (every pellet used to roll - a shotgun took a leg off nearly every time), and legs
            // are thick: they hold on far more often than arms
            if (Time.time - s.limbRollAt87 < 0.2f) return false;
            s.limbRollAt87 = Time.time;
            if (Has(t, RagdollPart.Type.LeftLeg | RagdollPart.Type.RightLeg)) chance *= 0.35f;
            chance *= 0.7f;
            if (Random.value > chance) return false;
            bool ok = false;
            using var step11 = new Step11("gun.slice");
            if (part.sliceAllowed) { if (On("gun.slice")) try { ok = part.TrySlice(); } catch (System.Exception __ge) { Fail42("gun.slice", __ge); } }
            if (!ok) return false;                                                                    // 1.0: never squeeze a part that's still on him (that stretched his whole leg)
            TissueBurst68(p, dir, shotgun ? 3f : 2f, s.creature, true);
            if (extremity) { if (On("melon98")) try { Watermelon98(s, part, p, dir, shotgun); } catch (System.Exception __ge) { Fail42("melon98", __ge); } }
            Log($"{WhoIs(s)}: {t} BLOWN OFF by the shot");
            return true;
        }

        /// 0.98: a hand or foot that takes a real round doesn't come off clean - it bursts. What's left of it
        /// collapses to nothing and the pieces fly: meat, bone, skin, a red mist and blood up the wall.
        void Watermelon98(NpcState s, RagdollPart part, Vector3 p, Vector3 dir, bool shotgun)
        {
            var c = s.creature;
            Transform mesh = part.meshBone != null ? part.meshBone : part.bone != null ? part.bone.mesh : null;
            if (HideCut10(part)) { } else if (mesh != null) { var small = mesh.localScale * 0.02f; mesh.localScale = small; crushedHeads.Add((mesh, small)); }
            Vector3 o = (dir + Random.insideUnitSphere * 0.4f).normalized;
            SpawnGoreModels(p, o, "RE_FleshChunk", Random.Range(6, 11), organMat44("RE_FleshChunk"), 2f, c);
            SpawnGoreModels(p, o, "RE_BoneChip", Random.Range(4, 8), organMat44("RE_BoneChip"), 2.2f, c);
            SpawnGoreModels(p, o, "RE_SkinFlap", Random.Range(1, 3), organMat44("RE_SkinFlap"), 1.6f, c);
            SpawnGoreModels(p, o, "RE_MuscleStrip", Random.Range(1, 3), organMat44("RE_MuscleStrip"), 1.6f, c);
            Mist79(p, o, 2.4f); Mist79(p, -o + Vector3.up * 0.5f, 1.2f);
            BloodBurst78(p, o, part.transform, 2f, c);
            for (int i = 0; i < 3; i++) WallBlood94(p, o, shotgun ? 0.7f : 0.5f, c);
            Sfx.PlayAt("NRE_GoreTear", p, 1f); Sfx.PlayAt("NRE_Squelch", p, 1f); Sfx.PlayAt("NRE_BoneCrunch", p, 0.9f);
            Log($"{WhoIs(s)}: {part.type} BURST");
        }
    }
}
