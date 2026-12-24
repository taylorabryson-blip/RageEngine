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

        /// 0.74: the skin, scalp and hair that came out is a real piece of him - his own skin on the outside, meat on
        /// the underside. Often it stays hanging off the wound by a few tendons, swinging, until they tear;
        /// otherwise it's blown clean off.
        GameObject TornPiece74(NpcState s, RagdollPart head, HeadDeform.Piece p, Vector3 at, Vector3 outward, Vector3 throwDir, float thick = 0.004f, float hangChance = 0.65f)
        {
            // 0.95: a piece is only what the wound took - anything stretched bigger is a broken cut, never a sheet of skin
            if (p == null || p.v.Count < 3) return null;
            { var bb = new Bounds(p.v[0], Vector3.zero); foreach (var q in p.v) bb.Encapsulate(q); if (bb.size.magnitude > 0.16f || (bb.center - at).magnitude > 0.1f) return null; }
            var c = s.creature;
            Vector3 mid = Vector3.zero; foreach (var v in p.v) mid += v; mid /= p.v.Count;
            var verts = new List<Vector3>(p.v.Count * 2); var uvs = new List<Vector2>(p.uv.Count * 2);
            foreach (var v in p.v) verts.Add(v - mid);
            uvs.AddRange(p.uv);
            // the underside: the same skin pushed in a few millimetres, facing inward, in raw meat
            int n = p.v.Count; Vector3 inward = -outward * thick;
            foreach (var v in p.v) verts.Add(v - mid + inward);
            foreach (var u in p.uv) uvs.Add(u * 2.3f);
            var mesh = new Mesh { name = "RageEngine_TornScalp" };
            if (verts.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(verts); mesh.SetUVs(0, uvs);
            mesh.subMeshCount = p.tris.Count + 1;
            var under = new List<int>();
            for (int i = 0; i < p.tris.Count; i++)
            {
                mesh.SetTriangles(p.tris[i], i, false);
                var t = p.tris[i];
                for (int k = 0; k + 2 < t.Count; k += 3) { under.Add(t[k] + n); under.Add(t[k + 2] + n); under.Add(t[k + 1] + n); }
            }
            if (thick > 0.006f)
            {   // 0.93: a thick chunk has torn sides: the open edge joined to the underside, both ways round
                var edges = new Dictionary<long, int>(); var dirE = new Dictionary<long, (int, int)>();
                foreach (var t in p.tris) for (int k = 0; k + 2 < t.Count; k += 3) for (int q = 0; q < 3; q++)
                {
                    int ea = t[k + q], eb = t[k + (q + 1) % 3]; long key = ea < eb ? ((long)ea << 32) | (uint)eb : ((long)eb << 32) | (uint)ea;
                    edges[key] = edges.TryGetValue(key, out int cnt) ? cnt + 1 : 1; dirE[key] = (ea, eb);
                }
                foreach (var kv in edges)
                {
                    if (kv.Value != 1) continue;
                    var (ea, eb) = dirE[kv.Key];
                    under.Add(ea); under.Add(eb + n); under.Add(eb); under.Add(ea); under.Add(ea + n); under.Add(eb + n);
                    under.Add(ea); under.Add(eb); under.Add(eb + n); under.Add(ea); under.Add(eb + n); under.Add(ea + n);
                }
            }
            mesh.SetTriangles(under, p.tris.Count, false);
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            var mats = new List<Material>(p.mats); mats.Add(organMat44("RE_FleshChunk"));

            var go = new GameObject("RageEngine_TornPiece");
            go.transform.position = mid; go.transform.rotation = Quaternion.identity;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterials = mats.ToArray(); mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var bc = go.AddComponent<BoxCollider>(); bc.size = Vector3.Max(mesh.bounds.size, Vector3.one * 0.012f); bc.center = mesh.bounds.center;
            if (c.ragdoll != null) foreach (var b in c.ragdoll.GetComponentsInChildren<Collider>()) if (b != null) Physics.IgnoreCollision(bc, b, true);
            var rb = go.AddComponent<Rigidbody>(); rb.mass = 0.04f; rb.drag = 0.4f; rb.angularDrag = 0.6f; rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            goreModels.Add(go);
            Object.Destroy(go, 90f);

            var headRb = head.physicBody != null ? head.physicBody.rigidBody : null;
            bool hang = headRb != null && Random.value < hangChance;
            if (hang)
            {
                // a few tendons keep it on: it flops out of the wound and swings, and tears off if yanked hard
                var j = go.AddComponent<ConfigurableJoint>();
                j.connectedBody = headRb; j.autoConfigureConnectedAnchor = false;
                Vector3 edge = at + Vector3.ProjectOnPlane(Random.onUnitSphere, outward).normalized * 0.02f;
                j.anchor = go.transform.InverseTransformPoint(edge);
                j.connectedAnchor = headRb.transform.InverseTransformPoint(edge);
                j.xMotion = j.yMotion = j.zMotion = ConfigurableJointMotion.Limited;
                j.angularXMotion = j.angularYMotion = j.angularZMotion = ConfigurableJointMotion.Free;
                j.linearLimit = new SoftJointLimit { limit = Random.Range(0.04f, 0.09f) };
                j.linearLimitSpring = new SoftJointLimitSpring { spring = 60f, damper = 2f };
                j.breakForce = Random.Range(6f, 14f);
                rb.AddForce((throwDir + outward).normalized * Random.Range(0.6f, 1.4f), ForceMode.VelocityChange);
                for (int i = 0; i < Random.Range(3, 6); i++)
                {
                    Vector3 o = Random.insideUnitSphere * 0.008f;
                    FibreT71(head.transform, edge + o, go.transform, edge + o * 0.8f, Random.Range(0.0012f, 0.0024f), s, Random.Range(0.08f, 0.16f), Random.value < 0.4f);
                }
                Log($"{WhoIs(s)}: piece of his head hangs off by tendons");
            }
            else
            {
                rb.AddForce((throwDir + Random.insideUnitSphere * 0.3f).normalized * Random.Range(2.5f, 5f) + Vector3.up, ForceMode.VelocityChange);
                rb.AddTorque(Random.insideUnitSphere * 12f, ForceMode.VelocityChange);
                for (int i = 0; i < Random.Range(1, 3); i++) FibreT71(go.transform, mid + Random.insideUnitSphere * 0.01f, null, Vector3.zero, 0.0015f, null, -1f, true);
            }
            return go;
        }

        static Transform HeadMeshBone73(RagdollPart head) => head.meshBone != null ? head.meshBone : head.bone != null ? head.bone.mesh : null;

        /// Blows a chunk out of the head at `at`, facing out along `outward`. Returns true if the whole head went.
        bool HeadChunk73(NpcState s, RagdollPart head, Vector3 at, Vector3 outward, Vector3 throwDir, float radius)
        {
            var c = s.creature;
            if (s.headPopped49 || head == null) return s.headPopped49;
            var bone = HeadMeshBone73(head);
            if (bone == null) return false;
            int cut = 0; float gone;
            if (Carve75(s, head, at, outward, throwDir, radius, 0.45f, 0.6f)) { cut = 1; gone = AddHeadLoss75(s, radius); }   // 0.75: carved for real
            else
            {
                gone = HeadDeform.Chunk(c, bone, at, radius, Random.Range(0, 1000), out cut);
                if (cut == 0) return false;
                var torn = HeadDeform.LastPiece; HeadDeform.LastPiece = null;
                if (torn != null) { if (On("chunk.piece")) try { TornPiece74(s, head, torn, at, outward, throwDir); } catch (System.Exception __ge) { Fail42("chunk.piece", __ge); } }
                // 0.78: behind it, his real skull - broken open where the bite went - and the brain inside
                { if (On("anatomy.open")) try { Open78(s, at, radius, -outward, radius * 1.6f); } catch (System.Exception __ge) { Fail42("anatomy.open", __ge); } }
                // 0.92: the crater itself - torn scalp at the lip, wet meat going down to the broken skull (no mesh cap)
                { if (On("chunk.plug")) try { WoundPlug92(s, head, at, outward, radius * 1.05f, true, radius * 1.3f); } catch (System.Exception __ge) { Fail42("chunk.plug", __ge); } }
            }
            s.headCrushed = true;
            // what comes out of it
            Vector3 fly = (throwDir * 0.7f + outward * 0.5f).normalized;
            // 0.83: the bigger the bite, the more of that side goes flying - out the side that was hit
            int bits = Mathf.RoundToInt(radius * 140f);
            SpawnGoreModels(at, fly, "RE_Skull_Frag", Random.Range(2, 4) + bits, SkullMat(), 1.4f, c);
            SpawnGoreModels(at, fly, "RE_Brain", Random.Range(1, 3) + bits / 2, BrainMat(), 1.2f, c);
            if (Variants68("RE_ScalpFlap") > 0) SpawnGoreModels(at, fly, "RE_ScalpFlap", 1 + bits / 4, organMat44("RE_ScalpFlap"), 1.1f, c);
            Mist79(at, fly, 0.8f + radius * 15f);
            { if (On("chunk.open")) try { Open78(s, at, radius, -outward, radius * 1.8f); if (radius >= 0.04f) RevealBrain78(s); } catch (System.Exception __ge) { Fail42("chunk.open", __ge); } }
            TissueBurst68(at, fly, 1.2f, c, true);
            Guard("chunk.fibres", () => { for (int i = 0; i < Random.Range(2, 5); i++) Fibre71(head, at + Random.insideUnitSphere * radius * 0.7f, null, Vector3.zero, Random.Range(0.0012f, 0.0022f), s, -1f, Random.value < 0.5f); });
            Stamp(c, at, radius * 1.6f, "blood_splatter", 0.9f, true);
            Guard("chunk.spray", () => { BloodAt62(at, fly, head.transform); BloodAt62(at, fly + Random.insideUnitSphere * 0.4f, head.transform); });
            GroundBlood(at + fly * Random.Range(0.5f, 1.1f), "blood_ground_splat", Random.Range(0.45f, 0.7f), c);
            Sfx.Play("NRE_Squelch", head.transform, 1f, Random.Range(0.9f, 1.1f));
            s.bleedRate += 0.6f * bleedingRate;
            Log($"{WhoIs(s)}: chunk blown out of his head ({gone:P0} of the head gone)");
            if (gone > 0.72f) { HeadPop49(s, head, at, -outward); return true; }   // 0.83: most of it has to go before the rest does
            return false;
        }

        /// A gunshot to the head (from BulletWound62). Returns true when it handled the whole shot.
        bool HeadShot73(NpcState s, RagdollPart head, Vector3 entry, Vector3 dir)
        {
            var c = s.creature;
            // 0.83: one shotgun blast is one wound - the first pellet tears the chunk, the rest of the load only
            // pocks the head around it (each pellet used to tear its own chunk, so one blast took the whole head)
            if (Time.time - s.headShotAt83 < 0.15f)
            {
                { if (On("headshot.pellet")) try { BloodBurst78(entry, -dir, head.transform, 0.5f, c); Stamp(c, entry, 0.02f, "bullet_entry", 1f); } catch (System.Exception __ge) { Fail42("headshot.pellet", __ge); } }
                return true;
            }
            s.headShotAt83 = Time.time;
            var g = PlayerGunItem65();
            int kind = g != null ? GunKind61(g.data.id, g.data.displayName) : 1;
            string gn = g != null ? (g.data.id + " " + g.data.displayName).ToLowerInvariant() : "";
            bool shotgun = gn.Contains("shotgun") || gn.Contains("scattergun");
            bool big = shotgun || kind != 0 || gn.Contains("magnum") || gn.Contains("deagle") || gn.Contains("desert eagle") || gn.Contains(".44") || gn.Contains("50") || gn.Contains("sniper") || gn.Contains("rifle");
            float dist = Player.local != null && Player.local.creature != null ? Vector3.Distance(Player.local.creature.transform.position, entry) : 5f;
            Vector3 hc = head.transform.position;
            HeadDeform.Block = false;
            bool popped = false;
            // 0.98: a shotgun up close, or a heavy round point-blank: the head goes like a watermelon
            if (!s.headLives78 && ((shotgun && dist < 2.5f) || (big && kind != 0 && dist < 1.2f) || (shotgun && dist < 5f && Random.value < 0.5f)))
            { HeadPop49(s, head, entry, dir); Mist79(hc, dir, 2.5f); RageMoment("head blown apart"); return true; }
            if (NoHeadMesh10)
            {   // 1.0: the chunk that round takes (Crater10), the decal and the kill follow in Bullet62
                bool all10 = false; { if (On("crater10")) try { all10 = HeadCrater10(s, head, entry, dir, shotgun, big, dist); } catch (System.Exception __ge) { Fail42("crater10", __ge); } }
                if (all10 && !s.headLives78) { HeadPop49(s, head, entry, dir); return true; }
                return false;
            }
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
                    if (!popped && !Carve75(s, head, entry, (entry - hc).normalized, -dir, 0.011f, 0.6f, 0f)) { if (On("headshot.entry")) try { HeadDeform.Hole(c, entry, dir, 0.011f, 0.05f); Open78(s, entry, 0.011f, dir, (exit - entry).magnitude); } catch (System.Exception __ge) { Fail42("headshot.entry", __ge); } }   // a neat hole going in
                }
                else
                    popped = HeadChunk73(s, head, entry + dir * 0.01f, (entry - hc).normalized, -dir, big ? 0.05f : 0.032f);
            }
            AddBleed62(s, head, entry, 0.4f, true);
            if (s.headLives78 && !popped) { if (On("headshot.lives")) try
                {
                    // 0.84: not always out cold - sometimes he reels, clutching his head, and stays on his feet
                    if (Random.value < 0.5f) Knockout(s, dir, true, true);
                    else { s.daze = Mathf.Max(s.daze, 1.6f); s.pain = 1f; Scream(s, true); BuckleLeg(s, Random.value < 0.5f ? RagdollPart.Type.LeftLeg : RagdollPart.Type.RightLeg, 1f); StartClutch(s, head, entry, null, false, true); }
                    s.bleedRate += 0.5f * bleedingRate; Log($"{WhoIs(s)}: shot in the head - and lives");
                } catch (System.Exception __ge) { Fail42("headshot.lives", __ge); } }
            else if (!c.isKilled) { if (On("headshot.kill")) try { c.Kill(); } catch (System.Exception __ge) { Fail42("headshot.kill", __ge); } }
            RageMoment(popped ? "head shot off" : "head shot");
            return true;
        }

        /// From CrushHead: a heavy blow that doesn't crush the whole skull still knocks a piece of it out.
        void BluntChunk73(NpcState s, RagdollPart head, Vector3 point, Vector3 dir, float severity)
        {
            if (!headPop65 || s.headPopped49 || head == null || NoHeadMesh10) return;
            Vector3 o = (point - head.transform.position).sqrMagnitude > 1e-6f ? (point - head.transform.position).normalized : -dir;
            float k = Mathf.Clamp01((severity / Mathf.Max(1f, headCrushForce) - 1.15f) / 0.45f);
            HeadChunk73(s, head, point, o, (o + dir * 0.3f).normalized, Mathf.Lerp(0.035f, 0.055f, k));
        }
    }
}
