// Rage Engine 0.94 - Rage Engine is a gore core (plus its serums and toxins, and the Euphoria reactions that keep a
// man on his feet). The whole menu is two switches:
//   CORE   Rage Engine        - Rage Engine's gore
//          Another core mod   - Rage Engine's gore off, so another core mod does it (serums, toxins, Euphoria stay)
//          Both               - Rage Engine's gore running alongside another core mod
//          Off                - no gore from Rage Engine at all
//   BLOOD  Rage Engine's      - Rage Engine's blood: spray, splatter on the floor and walls, pools
//          A blood mod's      - Rage Engine makes no blood, so a blood mod can
// Rage Engine's own NPC AI (guarding, dodging, tiring, weapon pickups, brawling, random stats) is gone for good: the
// game's AI (or an AI mod) runs them.
using ThunderRoad;
using UnityEngine;

namespace RageEngine
{
    public sealed partial class RageEngineScript
    {
        public static ModOptionString[] coreValues94 = {
            new ModOptionString("Rage Engine", null, "rage"), new ModOptionString("Another core mod", null, "other"),
            new ModOptionString("Both", null, "both"), new ModOptionString("Off", null, "off") };
        [ModOptionCategory("Rage Engine", 0), ModOptionOrder(0)]
        [ModOption("Core", "Whose gore: Rage Engine's, another core mod's, both at once, or none. Euphoria reactions and health bars work either way.", valueSourceName = nameof(coreValues94), defaultValueIndex = 0)]
        public static string core94 = "rage";

        public static ModOptionString[] bloodValues94 = { new ModOptionString("Rage Engine's", null, "rage"), new ModOptionString("A blood mod's", null, "mod") };
        [ModOptionCategory("Rage Engine", 0), ModOptionOrder(1)]
        [ModOption("Blood", "Rage Engine's blood (spray, splatter on floors and walls, pools), or none from Rage Engine so a blood mod can do it.", valueSourceName = nameof(bloodValues94), defaultValueIndex = 0)]
        public static string blood94 = "rage";

        /// 0.97: rebuilding his mesh round every hole - off (each rebuild is a full mesh re-upload: crash risk).
        public static bool Refine94 = false;
        /// 0.94: the inside-out flesh lining (HeadDeform.MakeInner).
        public static bool InnerFlesh94 = false;   // 0.97: it showed through the skin - removed
        static readonly bool innerInit94 = (HeadDeform.InnerMat = () => organMat44("RE_InnerFlesh")) != null;

        /// Every frame, before anything reads them: the two switches drive the old settings.
        static void Core94()
        {
            bool gore = core94 == "rage" || core94 == "both";
            string want = !gore ? "other" : blood94 == "mod" ? "rage_noblood" : "rageblood";
            if (goreSource != want) goreSource = want;
            if (aiOn70) aiOn70 = false;                         // Rage Engine's AI: gone
            if (chokes51) chokes51 = false;
        }

        /// 0.94: blood thrown out of an exit wound lands on whatever is behind him - a wall, a door, the floor.
        static void WallBlood94(Vector3 from, Vector3 dir, float size, Creature ignore)
        {
            if (ExternalGore || NoBlood67) return;
            Vector3 d = (dir + Random.insideUnitSphere * 0.15f).normalized;
            int n = Physics.RaycastNonAlloc(from + d * 0.05f, d, wallHits94, 3.5f, ~0, QueryTriggerInteraction.Ignore);
            RaycastHit best = default; float bd = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                var h = wallHits94[i];
                if (h.collider == null || (h.rigidbody != null && !h.rigidbody.isKinematic) || h.collider.GetComponentInParent<Creature>() != null) continue;
                if (h.distance < bd) { bd = h.distance; best = h; }
            }
            if (bd == float.MaxValue) { GroundSplat94(from + d * Random.Range(0.4f, 1f), size); return; }
            Splat94(best.point, best.normal, size * Mathf.Lerp(0.7f, 1.4f, bd / 3.5f), "blood_splatter");
        }
        static readonly RaycastHit[] wallHits94 = new RaycastHit[12];

        static void GroundSplat94(Vector3 at, float size)
        {
            if (Physics.Raycast(at + Vector3.up * 0.3f, Vector3.down, out var h, 3f, ~0, QueryTriggerInteraction.Ignore) && (h.rigidbody == null || h.rigidbody.isKinematic))
                Splat94(h.point, h.normal, size, "blood_ground_splat");
        }

        static void Splat94(Vector3 point, Vector3 normal, float size, string prefix)
        {
            var mat = DecalMat(GoreTex.Pick(prefix) ?? GoreTex.Pick("blood_splatter")); if (mat == null) return;
            while (bloodDecals.Count > 0 && (bloodDecals.Count >= PerfDecals || bloodDecals[0] == null)) { if (bloodDecals[0] != null) Object.Destroy(bloodDecals[0]); bloodDecals.RemoveAt(0); }
            var go = new GameObject("RageEngine_BloodDecal");
            go.transform.position = point + normal * 0.004f;
            go.transform.rotation = Quaternion.FromToRotation(Vector3.up, normal) * Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            go.transform.localScale = Vector3.one * size;
            go.AddComponent<MeshFilter>().sharedMesh = Quad();
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            bloodDecals.Add(go);
            Object.Destroy(go, 240f);
        }
    }
}
