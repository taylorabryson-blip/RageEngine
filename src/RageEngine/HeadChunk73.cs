// Rage Engine 0.73 - heads come apart a piece at a time. A gunshot to the head blows a real chunk out of it where the
// bullet comes out (a shotgun or magnum takes a bigger bite, close shotgun blasts tear the side they hit too). The
// hole shows broken skull round the edge and brain inside, with scalp, bone and brain thrown out. Shot after shot keeps
// eating away at the head until there's not enough left and the rest goes.
// Heavy blunt blows that don't quite crush the skull knock chunks out the same way.
using System.Collections.Generic;
using ThunderRoad;
using UnityEngine;
using Random = UnityEngine.Random;

namespace RageEngine
{
    public sealed partial class RageEngineScript
    {
        static Mesh rim73;
        /// A broken ring of skull: a thick band with a jagged, uneven outer edge.
        static Mesh Rim73()
        {
            if (rim73 != null) return rim73;
            const int seg = 22;
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            for (int k = 0; k <= seg; k++)
            {
                float th = Mathf.PI * 2f * k / seg;
                float jag = k == seg ? 1f : 1f + 0.22f * Mathf.Sin(th * 5f) + 0.12f * Mathf.Sin(th * 13f + 1f);
                float c = Mathf.Cos(th), s = Mathf.Sin(th);
                v.Add(new Vector3(c * 0.78f, s * 0.78f, -0.28f)); uv.Add(new Vector2(k / (float)seg, 0f));        // inner, deep
                v.Add(new Vector3(c * 0.8f, s * 0.8f, 0f)); uv.Add(new Vector2(k / (float)seg, 0.3f));            // inner lip
                v.Add(new Vector3(c * jag, s * jag, -0.04f)); uv.Add(new Vector2(k / (float)seg, 1f));           // broken outer edge
            }
            for (int k = 0; k < seg; k++)
            {
                int a = k * 3, b = a + 3;
                for (int r = 0; r < 2; r++)
                    t.AddRange(new[] { a + r, b + r, a + r + 1, a + r + 1, b + r, b + r + 1, a + r, a + r + 1, b + r, a + r + 1, b + r + 1, b + r });
            }
            rim73 = new Mesh { name = "RageEngine_SkullRim" };
            rim73.SetVertices(v); rim73.SetUVs(0, uv); rim73.SetTriangles(t, 0); rim73.RecalculateNormals(); rim73.RecalculateBounds();
            return rim73;
        }

        static Transform HeadMeshBone73(RagdollPart head) => head.meshBone != null ? head.meshBone : head.bone != null ? head.bone.mesh : null;

        /// Blows a chunk out of the head at `at`, facing out along `outward`. Returns true if the whole head went.
        bool HeadChunk73(NpcState s, RagdollPart head, Vector3 at, Vector3 outward, Vector3 throwDir, float radius)
        {
            var c = s.creature;
            if (s.headPopped49 || head == null) return s.headPopped49;
            var bone = HeadMeshBone73(head);
            if (bone == null) return false;
            int cut = 0;
            float gone = HeadDeform.Chunk(c, bone, at, radius, Random.Range(0, 1000), out cut);
            if (cut == 0) return false;
            s.headCrushed = true;
            // so you see skull and brain, not the inside of an empty mesh
            Vector3 inPt = at - outward * radius * 0.45f;
            Quaternion face = Quaternion.LookRotation(outward) * Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
            Piece71(head, Bowl71(), BrainMat(), inPt, face, Vector3.one * radius * 1.2f, s);           // covers the widest the bite can reach
            Piece71(head, Rim73(), SkullMat(), at - outward * radius * 0.4f, face, new Vector3(radius * 1.15f, radius * 1.15f, radius * 0.8f), s);     // sits just under the skin
            // what comes out of it
            Vector3 fly = (throwDir * 0.7f + outward * 0.5f).normalized;
            SpawnGoreModels(at, fly, "RE_Skull_Frag", Random.Range(2, 5), SkullMat(), 1.3f, c);
            SpawnGoreModels(at, fly, "RE_Brain", Random.Range(1, 3), BrainMat(), 1.1f, c);
            TissueBurst68(at, fly, 1.2f, c, true);
            Guard("chunk.fibres", () => { for (int i = 0; i < Random.Range(2, 5); i++) Fibre71(head, at + Random.insideUnitSphere * radius * 0.7f, null, Vector3.zero, Random.Range(0.0012f, 0.0022f), s, -1f, Random.value < 0.5f); });
            Stamp(c, at, radius * 1.6f, "blood_splatter", 0.9f, true);
            Guard("chunk.spray", () => { BloodAt62(at, fly, head.transform); BloodAt62(at, fly + Random.insideUnitSphere * 0.4f, head.transform); });
            GroundBlood(at + fly * Random.Range(0.5f, 1.1f), "blood_ground_splat", Random.Range(0.45f, 0.7f), c);
            Sfx.Play("NRE_Squelch", head.transform, 1f, Random.Range(0.9f, 1.1f));
            s.bleedRate += 0.6f * bleedingRate;
            Log($"{WhoIs(s)}: chunk blown out of his head ({cut} tris, {gone:P0} of the head gone)");
            if (gone > 0.45f) { HeadPop49(s, head, at, -outward); return true; }
            return false;
        }

        /// A gunshot to the head (from BulletWound62). Returns true when it handled the whole shot.
        bool HeadShot73(NpcState s, RagdollPart head, Vector3 entry, Vector3 dir)
        {
            var c = s.creature;
            var g = PlayerGunItem65();
            int kind = g != null ? GunKind61(g.data.id, g.data.displayName) : 1;
            string gn = g != null ? (g.data.id + " " + g.data.displayName).ToLowerInvariant() : "";
            bool shotgun = gn.Contains("shotgun") || gn.Contains("scattergun");
            bool big = shotgun || kind != 0 || gn.Contains("magnum") || gn.Contains("deagle") || gn.Contains("desert eagle") || gn.Contains(".44") || gn.Contains("50") || gn.Contains("sniper") || gn.Contains("rifle");
            float dist = Player.local != null && Player.local.creature != null ? Vector3.Distance(Player.local.creature.transform.position, entry) : 5f;
            Vector3 hc = head.transform.position;
            HeadDeform.Block = false;
            bool popped = false;
            // close-range shotgun: the side it hits is torn away as well
            if (shotgun && dist < 4f)
            {
                Vector3 o = (entry - hc).sqrMagnitude > 1e-6f ? (entry - hc).normalized : -dir;
                popped = HeadChunk73(s, head, entry, o, -dir + o, Random.Range(0.055f, 0.075f) * (dist < 1.5f ? 1.3f : 1f));
            }
            if (!popped)
            {
                if (ExitPoint62(head, entry, dir, out var exit) && (exit - entry).magnitude < 0.35f)
                {
                    Vector3 o = (exit - hc).sqrMagnitude > 1e-6f ? (exit - hc).normalized : dir;
                    float r = big ? Random.Range(0.05f, 0.07f) : Random.Range(0.03f, 0.045f);
                    Stamp(c, exit, r * 1.2f, "gunshot_exit", 1f);
                    popped = HeadChunk73(s, head, exit, o, dir, r);
                    if (!popped) Guard("headshot.entry", () => HeadDeform.Hole(c, entry, dir, 0.012f, 0.05f));   // a neat hole going in
                }
                else
                    popped = HeadChunk73(s, head, entry + dir * 0.01f, (entry - hc).normalized, -dir, big ? 0.05f : 0.032f);
            }
            AddBleed62(s, head, entry, 0.4f, true);
            if (!c.isKilled) Guard("headshot.kill", () => c.Kill());
            RageMoment(popped ? "head shot off" : "head shot");
            return true;
        }

        /// From CrushHead: a heavy blow that doesn't crush the whole skull still knocks a piece of it out.
        void BluntChunk73(NpcState s, RagdollPart head, Vector3 point, Vector3 dir, float severity)
        {
            if (!headPop65 || s.headPopped49 || head == null) return;
            Vector3 o = (point - head.transform.position).sqrMagnitude > 1e-6f ? (point - head.transform.position).normalized : -dir;
            float k = Mathf.Clamp01((severity / Mathf.Max(1f, headCrushForce) - 1.15f) / 0.45f);
            HeadChunk73(s, head, point, o, (o + dir * 0.3f).normalized, Mathf.Lerp(0.035f, 0.055f, k));
        }
    }
}
