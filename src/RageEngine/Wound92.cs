// Rage Engine 0.92 - bullet holes, done properly.
//   ENTRY   a small round hole sitting ON his skin (or his shirt): a raised, abraded lip around a wet, dark-red opening
//           that goes black in the middle, painted over a fresh entry-wound mark (abrasion ring, bruise, sometimes powder
//           tattooing and a trickle of blood). Small rounds don't cut his mesh at all - nothing can tear or stretch.
//   EXIT /  the mesh really opens, and a torn tunnel of meat sits in the opening (lip over the cut edge, wet walls going
//   BIG     down to a dark bottom), with a stellate exit tear painted round it, strands and a blood spray.
// Every plug is a small separate model parented to the body part, so it moves with him and is cleaned up with him.
using System.Collections.Generic;
using ThunderRoad;
using UnityEngine;
using Random = UnityEngine.Random;

namespace RageEngine
{
    public sealed partial class RageEngineScript
    {
        /// 0.98: cutting his triangles out made square, blocky holes on a low-poly body - holes are round wound models now.
        internal static bool CutHoles98 = false;
        static readonly Mesh[] plugClosed92 = new Mesh[4], plugOpen92 = new Mesh[4];

        /// A wound plug: rings from the outer lip (tucked just under the surface) in to the middle. +Z is out of his body.
        static Mesh Plug92(bool open, int variant)
        {
            var cache = open ? plugOpen92 : plugClosed92;
            variant = Mathf.Abs(variant) % cache.Length;
            if (cache[variant] != null) return cache[variant];
            var rnd = new System.Random(variant * 31 + (open ? 7 : 3));
            // radius and height of each ring (in units of the hole's radius)
            float[] rr = open ? new[] { 1.0f, 0.86f, 0.7f, 0.55f, 0.48f, 0.4f, 0.28f, 0.12f, 0f }
                              : new[] { 1.0f, 0.84f, 0.66f, 0.5f, 0.36f, 0.2f, 0f };
            float[] zz = open ? new[] { -0.12f, 0.1f, 0.05f, -0.25f, -0.7f, -1.2f, -1.6f, -1.85f, -1.9f }
                              : new[] { -0.12f, 0.12f, 0.08f, 0.04f, 0.025f, 0.02f, 0.02f };
            const int seg = 20;
            float[] wob = new float[seg];
            for (int k = 0; k < seg; k++) wob[k] = 1f + (float)(rnd.NextDouble() - 0.5) * 0.22f;
            var V = new List<Vector3>(); var UV = new List<Vector2>(); var T = new List<int>();
            for (int j = 0; j < rr.Length; j++)
                for (int k = 0; k <= seg; k++)
                {
                    int kk = k % seg;
                    float th = Mathf.PI * 2f * k / seg;
                    float w = j <= 1 ? wob[kk] * (1f + (float)(rnd.NextDouble() - 0.5) * 0.08f) : Mathf.Lerp(wob[kk], 1f, 0.6f);
                    float r = rr[j] * w;
                    V.Add(new Vector3(Mathf.Cos(th) * r, Mathf.Sin(th) * r, zz[j]));
                    UV.Add(new Vector2((float)k / seg, (float)j / (rr.Length - 1)));
                }
            int row = seg + 1;
            for (int j = 0; j < rr.Length - 1; j++)
                for (int k = 0; k < seg; k++)
                {
                    int a = j * row + k, b = a + row;
                    T.AddRange(new[] { a, a + 1, b, a + 1, b + 1, b });
                    if (open && j >= 2) T.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });     // tunnel walls seen from any side
                }
            var m = new Mesh { name = open ? "RageEngine_WoundOpen" : "RageEngine_WoundEntry" };
            m.SetVertices(V); m.SetUVs(0, UV); m.SetTriangles(T, 0); m.RecalculateNormals(); m.RecalculateBounds();
            return cache[variant] = m;
        }

        /// Puts a wound plug on him at `at`, facing `normal` (out of his body), `radius` metres across the lip.
        GameObject WoundPlug92(NpcState s, RagdollPart part, Vector3 at, Vector3 normal, float radius, bool open, float depth = 0f)
        {
            if (part == null || part.transform == null) return null;
            if (s.boneMeshes.Count > 160) return null;                                             // keep it light
            var rot = Quaternion.FromToRotation(Vector3.forward, normal) * Quaternion.AngleAxis(Random.Range(0f, 360f), Vector3.forward);
            float zs = open ? Mathf.Max(radius, depth > 0f ? depth / 1.9f : radius) : radius;
            var go = Piece71(part, Plug92(open, Random.Range(0, 4)), organMat44("RE_Wound92"), at + normal * 0.0012f, rot, new Vector3(radius, radius, zs), s);
            if (go != null) go.name = open ? "RageEngine_WoundOpen" : "RageEngine_WoundEntry";
            return go;
        }

        /// From Hole69 (and head chunks): the whole bullet wound.
        void BulletHole92(NpcState s, RagdollPart part, Vector3 entry, Vector3 dir, Vector3 exit, bool through, bool big)
        {
            var c = s.creature;
            // ---- the way in
            bool onSkin = SkinPaint.SurfaceAt(c, entry, dir, out var ePos, out var eN, out bool eCloth);
            if (!onSkin) { ePos = entry; Vector3 o = entry - part.transform.position; eN = o.sqrMagnitude > 1e-6f ? o.normalized : -dir; }
            // 0.94: every bullet opens him - and a shotgun up close blows a crater out of him
            var gun94 = PlayerGunItem65();
            string gname94 = gun94 != null ? (gun94.data.id + " " + gun94.data.displayName).ToLowerInvariant() : "";
            bool shotgun94 = gname94.Contains("shotgun") || gname94.Contains("scatter") || gname94.Contains("blunderbuss");
            float range94 = gun94 != null ? Vector3.Distance(gun94.transform.position, ePos) : 10f;
            bool blast94 = shotgun94 && range94 < 3f;
            float rin = blast94 ? Random.Range(0.028f, 0.042f) * Mathf.Lerp(1.3f, 0.8f, range94 / 3f) : big ? Random.Range(0.016f, 0.022f) : Random.Range(0.010f, 0.013f);
            int cutIn = 0;
            HeadDeform.WantPiece = blast94;
            if (CutHoles98) cutIn = HeadDeform.Hole(c, ePos, dir, rin, blast94 ? 0.16f : 0.12f);
            // 0.98: a spurt out of the way in, and a shotgun up close throws meat out of it
            { if (On("spray98")) try { BloodBurst78(ePos, (-dir + eN).normalized, part.transform, blast94 ? 1.6f : big ? 0.8f : 0.55f, c); if (blast94 || big) Mist79(ePos, (-dir + eN).normalized, blast94 ? 1.4f : 0.6f); } catch (System.Exception __ge) { Fail42("spray98", __ge); } }
            if (blast94 && cutIn == 0) { if (On("blast94")) try { SpawnGoreModels(ePos, (-dir * 0.4f + eN).normalized, "RE_FleshChunk", Random.Range(4, 8), organMat44("RE_FleshChunk"), 1.6f, c); TissueBurst68(ePos, (-dir + eN).normalized, 3f, c, true); } catch (System.Exception __ge) { Fail42("blast94", __ge); } }
            var inPiece94 = HeadDeform.LastPiece; HeadDeform.LastPiece = null;
            if (cutIn > 0)
            {
                if (Has(part.type, RagdollPart.Type.Torso)) { if (On("anatomy.open")) try { Open78(s, ePos, rin, dir, 0f); } catch (System.Exception __ge) { Fail42("anatomy.open", __ge); } }
                if (inPiece94 != null) { if (On("blast94")) try { TornPiece74(s, part, inPiece94, ePos, eN, (-dir + eN + Random.insideUnitSphere * 0.5f).normalized, 0.014f, 0f); } catch (System.Exception __ge) { Fail42("blast94", __ge); } }
                if (blast94) { if (On("blast94")) try { SpawnGoreModels(ePos, (-dir * 0.4f + eN).normalized, "RE_FleshChunk", Random.Range(2, 4), organMat44("RE_FleshChunk"), 1.6f, c); for (int i = 0; i < 3; i++) RageEngineScript.Blood(part.transform); } catch (System.Exception __ge) { Fail42("blast94", __ge); } }
            }
            // 1.0: decals only - no wound models on him

            // three stages: a hole, a torn hole, the chunk
            int stage10 = Has(part.type, RagdollPart.Type.Head) ? 1 : Stage10(s, part, ePos); bool limb10 = !Has(part.type, RagdollPart.Type.Torso | RagdollPart.Type.Head | RagdollPart.Type.Neck);
            bool open10 = false;
            if (!Has(part.type, RagdollPart.Type.Head | RagdollPart.Type.LeftHand | RagdollPart.Type.RightHand | RagdollPart.Type.LeftFoot | RagdollPart.Type.RightFoot) && (blast94 || stage10 >= 3 || (stage10 == 2 && big)))
            { if (On("crater10")) try { float R10 = limb10 ? 0.027f : blast94 ? Random.Range(0.045f, 0.056f) : 0.032f; open10 = Crater10(s, part, ePos, eN, R10, R10 * (limb10 ? 0.7f : 0.9f), limb10 ? "RE_CraterLimb" : "RE_CraterBody", (-dir + eN).normalized); } catch (System.Exception __ge) { Fail42("crater10", __ge); } }
            if (!open10 && stage10 > 1) Stamp(c, ePos, stage10 == 2 ? 0.032f : 0.048f, "torn_flesh", 1f);
            if (!open10) Stamp(c, ePos, rin * 4.2f, "gunshot_entry", 1f);
            if (eCloth) Stamp(c, ePos, rin * 3f, "bullet_cloth", 1f, true);
            // ---- the way out
            if (through)
            {
                bool outOn = SkinPaint.SurfaceAt(c, exit, -dir, out var xPos, out var xN, out bool xCloth);
                if (!outOn) { xPos = exit; Vector3 o = exit - part.transform.position; xN = o.sqrMagnitude > 1e-6f ? o.normalized : dir; }
                float rout = blast94 ? Random.Range(0.045f, 0.065f) : big ? Random.Range(0.028f, 0.04f) : Random.Range(0.017f, 0.024f);
                HeadDeform.WantPiece = true;
                int cutOut = CutHoles98 ? HeadDeform.Hole(c, xPos + dir * 0.004f, -dir, rout * 0.85f, 0.09f) : 0;
                // 0.98: the exit is where it all comes out - spray, mist, meat and (sometimes) bone, on the wall behind him
                { if (On("spray98")) try
                {
                    BloodBurst78(xPos, dir, part.transform, blast94 ? 2.2f : big ? 1.4f : 1f, c);
                    Mist79(xPos, dir, blast94 ? 2f : big ? 1.2f : 0.7f);
                    if (cutOut == 0) SpawnGoreModels(xPos, dir, "RE_FleshChunk", blast94 ? Random.Range(5, 9) : big ? Random.Range(2, 4) : Random.Range(1, 3), organMat44("RE_FleshChunk"), 1.5f, c);
                    if (blast94 || (big && Random.value < 0.5f) || Random.value < 0.2f) SpawnGoreModels(xPos, dir, "RE_BoneChip", Random.Range(1, 3), organMat44("RE_BoneChip"), 1.4f, c);
                    if (blast94 || big) SpawnGoreModels(xPos, dir, "RE_MuscleStrip", 1, organMat44("RE_MuscleStrip"), 1.2f, c);
                } catch (System.Exception __ge) { Fail42("spray98", __ge); } }
                var outPiece94 = HeadDeform.LastPiece; HeadDeform.LastPiece = null;
                // 0.94: what the bullet tore out of him flies out of the exit - a real piece of him, his own skin on it
                if (cutOut > 0 && outPiece94 != null) { if (On("exit94")) try { TornPiece74(s, part, outPiece94, xPos, xN, (dir * 2f + xN + Random.insideUnitSphere * 0.4f).normalized, 0.012f, 0f); } catch (System.Exception __ge) { Fail42("exit94", __ge); } }
                if (cutOut > 0) { if (On("exit94")) try { SpawnGoreModels(xPos, dir, "RE_FleshChunk", blast94 ? Random.Range(3, 5) : big ? Random.Range(1, 3) : 1, organMat44("RE_FleshChunk"), 1.4f, c); } catch (System.Exception __ge) { Fail42("exit94", __ge); } }
                { if (On("wall94")) try { WallBlood94(xPos, dir, blast94 ? 0.75f : big ? 0.5f : 0.32f, c); } catch (System.Exception __ge) { Fail42("wall94", __ge); } }
                // the cut follows his triangles, so the lip is made big enough to cover its edge
                // 1.0: decals only - no wound models

                bool xOpen10 = false;
                if (!blast94 && !Has(part.type, RagdollPart.Type.Head | RagdollPart.Type.LeftHand | RagdollPart.Type.RightHand | RagdollPart.Type.LeftFoot | RagdollPart.Type.RightFoot) && Random.value < (big ? 0.85f : 0.35f)) { if (On("crater10")) try { xOpen10 = Crater10(s, part, xPos, xN, limb10 ? 0.026f : big ? Random.Range(0.036f, 0.046f) : 0.028f, limb10 ? 0.018f : big ? 0.034f : 0.024f, limb10 ? "RE_CraterLimb" : "RE_CraterBody", dir); } catch (System.Exception __ge) { Fail42("crater10", __ge); } }
                if (!xOpen10 && !(Has(part.type, RagdollPart.Type.Head) && s.craters10.Count > 0)) Stamp(c, xPos, rout * 3.4f, "gunshot_exit", 1f);
                if (xCloth) Stamp(c, xPos, rout * 2.5f, "bullet_cloth", 1f, true);
                if (cutOut > 0 || blast94 || big)
                {
                    { if (On("anatomy.open")) try { Open78(s, xPos, rout, -dir, 0f); } catch (System.Exception __ge) { Fail42("anatomy.open", __ge); } }
                    if (big && Has(part.type, RagdollPart.Type.Torso)) { if (On("anatomy.spill")) try { Spill78(s, xPos, rout, xN); } catch (System.Exception __ge) { Fail42("anatomy.spill", __ge); } }
                    { if (On("hole.fibres")) try { for (int i = 0; i < Random.Range(2, 4); i++) Fibre71(part, xPos + Random.insideUnitSphere * rout * 0.5f, part, xPos + xN * 0.01f + Random.insideUnitSphere * rout * 0.5f, 0.0012f, s, 0.05f); } catch (System.Exception __ge) { Fail42("hole.fibres", __ge); } }
                }
            }
            Log($"{WhoIs(s)}: bullet wound ({(big ? "big" : "small")}{(through ? ", in and out" : "")}{(cutIn > 0 ? ", opened" : "")})");
        }
    }
}
