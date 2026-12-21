// Rage Engine 0.62 - bullet wounds and real bleeding.
//   BULLET WOUNDS  A bullet leaves a real bullet hole: a small dark entry wound with a bruised, scraped rim (powder
//                  burns up close), a hole in his clothes with blood soaking out round it, and - if it goes through - a
//                  torn, bigger exit wound on the far side with blood spraying out of it and onto the ground behind him,
//                  flesh and bone chips with it. A shot that only skims him leaves a graze. No dents.
//                  He reacts to where it hit: a leg gives under him, a shot arm can lose its weapon, a body shot doubles
//                  him over clutching it, a lung shot has him coughing blood.
//   BLEEDING       Every cut, stab and bullet hole bleeds, and bleeding takes his health away - what you see pooling is
//                  what he's losing. Ordinary wounds add up to at most 1x bleeding. Opening an artery (the side of the
//                  neck, the inside of the thigh, the inside of the upper arm, the wrist, behind the knee) lets it climb
//                  to 5x: it pumps out in spurts with his heartbeat and drops him fast.
using ThunderRoad;
using UnityEngine;
using Random = UnityEngine.Random;

namespace RageEngine
{
    public sealed partial class RageEngineScript
    {
        const float BleedCap62 = 1f, ArteryCap62 = 5f;

        [ModOptionCategory("Gore", 3), ModOptionOrder(2)]
        [ModOption("Head shots", "Head shots blow chunks out of the head.", defaultValueIndex = 1)]
        public static bool headPop65 = true;

        // ================================================================== bullets
        void BulletWound62(NpcState s, CollisionInstance hit, RagdollPart part)
        {
            var c = s.creature;
            Vector3 p = hit.contactPoint;
            Vector3 dir = hit.impactVelocity.sqrMagnitude > 4f ? hit.impactVelocity.normalized : Vector3.zero;
            if (dir == Vector3.zero)
            {
                var pc = Player.local != null ? Player.local.creature : null;
                Vector3 from = pc != null && pc.ragdoll != null && pc.ragdoll.headPart != null ? pc.ragdoll.headPart.transform.position : p - c.transform.forward;
                dir = (p - from).normalized;
            }
            var t = part.type;
            bool head = Has(t, RagdollPart.Type.Head), neck = Has(t, RagdollPart.Type.Neck), torso = Has(t, RagdollPart.Type.Torso);
            bool limb = !head && !neck && !torso;
            Vector3 outward = (p - part.transform.position); outward = outward.sqrMagnitude > 1e-6f ? outward.normalized : -dir;
            bool graze = limb && Mathf.Abs(Vector3.Dot(dir, outward)) < 0.22f && Random.value < 0.7f;
            // ---- the hole
            // 0.90: a bullet clipping the edge of an arm or a shoulder tears a chunk out of it
            bool armPart = Has(t, RagdollPart.Type.LeftArm | RagdollPart.Type.RightArm), chunk90 = false;
            if (armPart && !ExternalGore && !(Tank(s) && !Mega90()) && (graze || Mathf.Abs(Vector3.Dot(dir, outward)) < 0.45f))
            {
                bool took = false;
                float cr92 = Random.Range(0.02f, 0.03f);
                { if (On("arm90.chunk")) try { took = Carve75(s, part, p, outward, (dir + outward * 0.6f).normalized, cr92 * 1.3f, 0.55f, 0.35f); } catch (System.Exception __ge) { Fail42("arm90.chunk", __ge); } }
                // 0.92: without the carver - his skin really opens there, a torn crater fills it and the chunk flies off
                if (!took && holes69)
                {
                    { if (On("arm92.chunk")) try
                        {
                            Vector3 sp = p, sn = outward;
                            if (!SkinPaint.SurfaceAt(c, p, dir, out sp, out sn, out _)) { sp = p; sn = outward; }
                            if (HeadDeform.Hole(c, sp, dir, cr92 * 0.8f, 0.05f) > 0)
                            {
                                WoundPlug92(s, part, sp, sn, Mathf.Clamp(Mathf.Max(cr92 * 1.5f, HeadDeform.LastHoleReach * 1.15f), 0f, 0.06f), true, cr92 * 1.4f);
                                Stamp(c, sp, cr92 * 3.2f, "torn_flesh", 1f);
                                SpawnGoreModels(sp, (dir + sn).normalized, "RE_FleshChunk", 1, organMat44("RE_FleshChunk"), 1f, c);
                                took = true;
                            }
                        }
                        catch (System.Exception __ge) { Fail42("arm92.chunk", __ge); } }
                }
                if (took)
                {
                    s.armChunks90++; chunk90 = true;
                    { if (On("arm90.burst")) try { TissueBurst68(p, (dir + outward).normalized, 1f, c, false); } catch (System.Exception __ge) { Fail42("arm90.burst", __ge); } }
                    AddBleed62(s, part, p, 0.35f, true);
                    Sfx.Play("NRE_Squelch", part.transform, 0.9f, Random.Range(0.95f, 1.1f));
                }
            }
            if (limb && !c.isKilled) { if (On("shotlimb83")) try { ShotLimb83(s, part, p, graze); } catch (System.Exception __ge) { Fail42("shotlimb83", __ge); } }   // 0.83
            if (graze && chunk90) { Log($"{WhoIs(s)}: bullet takes a chunk out of his {t}"); return; }
            if (graze)
            {
                Stamp(c, p, 0.045f, "bullet_graze", 1f);
                Stamp(c, p, 0.05f, "bullet_cloth", 0.9f, true);
                AddBleed62(s, part, p, 0.12f, false);
                Sfx.Play("NRE_BulletHit", part.transform, 0.7f);
                Log($"{WhoIs(s)}: bullet GRAZES his {t}");
                return;
            }
            if (!holes69 || ExternalGore) { Stamp(c, p, Random.Range(0.016f, 0.022f), "gunshot_entry", 1f); Stamp(c, p, 0.035f, "bullet_cloth", 1f, true); }   // 0.92: else BulletHole92 marks it
            Stamp(c, p + Random.insideUnitSphere * 0.01f, 0.03f, "blood_splatter", 0.45f);
            Sfx.Play("NRE_BulletHit", part.transform, 1f, Random.Range(0.92f, 1.08f));
            { if (On("bullet.mist")) try { BloodAt62(p, -dir, part.transform); } catch (System.Exception __ge) { Fail42("bullet.mist", __ge); } }                                 // a little back-spatter at the hole
            if (s.woundSpots.Count >= 12) s.woundSpots.RemoveAt(0);
            s.woundSpots.Add(new WoundSpot { part = part, local = part.transform.InverseTransformPoint(p), born = Time.time, heavy = true });

            // ---- 0.65: a head shot with real force behind it takes the head off
            // ---- 0.73: a head shot blows a chunk out of the head; enough of them and the head goes
            // ---- 0.90: a super soldier's head holds against ordinary guns - a hole and a hard knock, no chunk, no pop,
            // no instant kill (the game's own damage still counts). Only a monster of a gun (Mega90) still takes it apart.
            bool armoured = (head || neck) && Tank(s) && !Mega90();
            if (armoured)
            {
                { if (On("bullet.tank")) try { HeadDeform.Hole(c, p, dir, 0.007f, 0.025f); AddBleed62(s, part, p, 0.15f, false); s.daze = Mathf.Max(s.daze, 0.5f); } catch (System.Exception __ge) { Fail42("bullet.tank", __ge); } }
                if (Time.time >= s.nextShrugLog) { s.nextShrugLog = Time.time + 2f; Log($"{WhoIs(s)}: head shot - the serum holds"); }
                return;
            }
            if (head && headPop65 && !ExternalGore)
            {
                bool done = false;
                { if (On("bullet.headchunk")) try { done = HeadShot73(s, part, p, dir); } catch (System.Exception __ge) { Fail42("bullet.headchunk", __ge); } }
                if (done) return;
            }

            if (head && !c.isKilled && !s.headLives78) { if (On("bullet.headkill")) try { c.Kill(); } catch (System.Exception __ge) { Fail42("bullet.headkill", __ge); } }                              // 0.76: shot in the head = dead
            // ---- 0.68: a heavy hit can take the limb off
            if (limb && GunLimb68(s, part, p, dir)) { AddBleed62(s, part, p, 0.6f, true); return; }

            // ---- through and through?
            bool through = false; Vector3 exit = p;
            float passChance = head ? 0.7f : neck ? 0.9f : torso ? 0.5f : 0.85f;
            if (Random.value < passChance && ExitPoint62(part, p, dir, out exit) && (exit - p).magnitude < 0.45f)
            {
                through = true;
                if (!holes69 || ExternalGore) { Stamp(c, exit, Random.Range(0.03f, 0.045f), "gunshot_exit", 1f); Stamp(c, exit, 0.055f, "bullet_cloth", 1f, true); }
                Stamp(c, exit + dir * 0.01f, 0.07f, "blood_splatter", 0.75f, true);
                Sfx.Play("NRE_Squelch", part.transform, 0.8f, Random.Range(0.95f, 1.15f));
                Guard("bullet.spray", () => { BloodAt62(exit, dir, part.transform); BloodAt62(exit, dir + Random.insideUnitSphere * 0.3f, part.transform); });
                { if (On("bullet.ground")) try { GroundBlood(exit + dir * Random.Range(0.4f, 0.9f), "blood_ground_splat", Random.Range(0.35f, 0.55f), c); } catch (System.Exception __ge) { Fail42("bullet.ground", __ge); } }
                Guard("bullet.chunks", () =>
                {
                    TissueBurst68(exit, dir, 1f, c, head || Random.value < 0.15f);   // 0.78: a little torn tissue (what is inside shows through the hole)
                    if (head) { SpawnGoreModels(exit, dir, "RE_Skull_Frag", Random.Range(1, 3), SkullMat(), 1.1f, c); SpawnGoreModels(exit, dir, "RE_Brain", 1, BrainMat(), 0.9f, c); }
                });
                if (s.woundSpots.Count >= 12) s.woundSpots.RemoveAt(0);
                s.woundSpots.Add(new WoundSpot { part = part, local = part.transform.InverseTransformPoint(exit), born = Time.time, heavy = true });
            }

            // ---- 0.69 / 0.92: the bullet hole itself (Wound92)
            { var g69 = PlayerGunItem65(); string gn69 = g69 != null ? (g69.data.id + " " + g69.data.displayName).ToLowerInvariant() : "";
              bool big69 = g69 != null && (GunKind61(g69.data.id, g69.data.displayName) != 0 || gn69.Contains("shotgun"));
              { if (On("hole69")) try { Hole69(s, part, p, dir, exit, through, big69); } catch (System.Exception __ge) { Fail42("hole69", __ge); } } }

            // ---- bleeding (an exit wound bleeds more)
            float bleed = head ? 0.3f : torso ? 0.4f : 0.25f;
            if (through) bleed *= 1.5f;
            AddBleed62(s, part, p, bleed, true);

            // ---- how he takes it
            if (c.isKilled) { Log($"{WhoIs(s)}: shot in the {t}{(through ? " - through and through" : "")}"); return; }
            if (Has(t, RagdollPart.Type.LeftLeg | RagdollPart.Type.RightLeg | RagdollPart.Type.LeftFoot | RagdollPart.Type.RightFoot))
            {
                s.legWounded = true;
                Loosen(s, Has(t, RagdollPart.Type.LeftLeg | RagdollPart.Type.LeftFoot) ? RagdollPart.Type.LeftLeg | RagdollPart.Type.LeftFoot : RagdollPart.Type.RightLeg | RagdollPart.Type.RightFoot, 0.75f, 0.9f);
                SetMelee(s, false, Time.time + 0.9f);
            }
            else if (Has(t, RagdollPart.Type.LeftArm | RagdollPart.Type.RightArm | RagdollPart.Type.LeftHand | RagdollPart.Type.RightHand))
            {
                Side side = Has(t, RagdollPart.Type.LeftArm | RagdollPart.Type.LeftHand) ? Side.Left : Side.Right;
                Loosen(s, side == Side.Left ? RagdollPart.Type.LeftArm | RagdollPart.Type.LeftHand : RagdollPart.Type.RightArm | RagdollPart.Type.RightHand, 0.8f, 1.2f);
            }
            else if (torso)
            {
                StartClutch(s, part, p, null, false, false);
                if (s.clutching) s.clutchUntil = Time.time + Random.Range(1.5f, 3f);
                var chest = ChestPart(c) ?? part;
                string organ = OrganAt49(c, chest, p + dir * 0.06f, Region49(c, chest, p));
                if (organ == "RE_Organ_Lung" && !s.bloodInAirway) { s.bloodInAirway = true; s.nextCoughTime = Time.time + Random.Range(1f, 2.5f); }
            }
            s.pain = Mathf.Min(1f, s.pain + 0.5f * painIntensity);
            Scream(s, false);
            Log($"{WhoIs(s)}: shot in the {t}{(through ? " - through and through" : " - the bullet stays in")}");
        }

        /// Where the bullet comes out: cast back along its path from beyond the part to the part's own colliders.
        static bool ExitPoint62(RagdollPart part, Vector3 entry, Vector3 dir, out Vector3 exit)
        {
            exit = entry;
            Vector3 start = entry + dir * 0.7f;
            var ray = new Ray(start, -dir);
            float best = float.MaxValue; bool found = false;
            foreach (var col in part.GetComponentsInChildren<Collider>())
            {
                if (col == null || col.isTrigger || col.GetComponentInParent<RagdollPart>() != part) continue;
                if (col.Raycast(ray, out var h, 0.7f) && h.distance < best) { best = h.distance; exit = h.point; found = true; }
            }
            return found && (exit - entry).sqrMagnitude > 0.0004f;
        }

        static readonly System.Collections.Generic.List<GameObject> sprayPts62 = new System.Collections.Generic.List<GameObject>();
        /// Blood spraying out of a point along a direction (the game's blood effect, aimed).
        static void BloodAt62(Vector3 at, Vector3 dir, Transform follow)
        {
            while (sprayPts62.Count > 0 && (sprayPts62.Count >= 16 || sprayPts62[0] == null)) { if (sprayPts62[0] != null) Object.Destroy(sprayPts62[0]); sprayPts62.RemoveAt(0); }
            var go = new GameObject("RageEngine_BloodPoint");
            go.transform.SetPositionAndRotation(at, Quaternion.LookRotation(dir.sqrMagnitude > 1e-6f ? dir : Vector3.up));
            if (follow != null) go.transform.SetParent(follow, true);
            RageEngineScript.Blood(go.transform);
            sprayPts62.Add(go);
            Object.Destroy(go, 6f);
        }

        // ================================================================== bleeding
        /// Every cut, stab and bullet bleeds by where it is; an artery lifts the cap to 5x.
        void Bleed62(NpcState s, CollisionInstance hit, RagdollPart part, bool gun)
        {
            if (!bleedingEnabled || bleedingRate <= 0f || gun) return;                                       // bullets do theirs in BulletWound62
            var ds = hit.damageStruct;
            if (ds.damageType == DamageType.Blunt || ds.penetration == DamageStruct.Penetration.None && ds.damageType != DamageType.Slash) return;
            if (ds.damage < woundThreshold * 0.25f) return;
            var t = part.type;
            float baseRate = Has(t, RagdollPart.Type.Neck) ? 0.3f : Has(t, RagdollPart.Type.Torso) ? 0.2f : Has(t, RagdollPart.Type.Head) ? 0.15f : 0.12f;
            baseRate *= Mathf.Clamp(ds.damage / Mathf.Max(1f, woundThreshold), 0.5f, 2f);
            AddBleed62(s, part, hit.contactPoint, baseRate, true);
        }

        /// Adds bleeding at a spot; checks whether it opened an artery.
        void AddBleed62(NpcState s, RagdollPart part, Vector3 p, float rate, bool canArtery)
        {
            if (!bleedingEnabled || bleedingRate <= 0f) return;
            s.bleedRate += rate * bleedingRate;
            if (canArtery && !s.artery62 && IsArtery62(s.creature, part, p))
            {
                s.artery62 = true;
                s.arteryPart62 = part; s.arteryLocal62 = part.transform.InverseTransformPoint(p);
                s.bleedRate += Random.Range(1.6f, 2.6f) * bleedingRate;
                s.nextSpurt62 = Time.time + 0.2f;
                Log($"{WhoIs(s)}: ARTERY opened ({part.type}) - bleeding out fast");
            }
            float cap = (s.artery62 ? ArteryCap62 : BleedCap62) * bleedingRate;
            if (s.bleedRate > cap) s.bleedRate = cap;
        }

        /// The big vessels: side of the neck, inside of the thigh up high, inside of the upper arm / armpit, the wrist,
        /// behind the knee. A hit there has a fair chance of opening one.
        static bool IsArtery62(Creature c, RagdollPart part, Vector3 p)
        {
            var t = part.type;
            Vector3 mid = c.ragdoll.rootPart != null ? c.ragdoll.rootPart.transform.position : c.transform.position + Vector3.up;
            Vector3 toMid = Vector3.ProjectOnPlane(mid - part.transform.position, Vector3.up);
            bool inner = toMid.sqrMagnitude > 1e-4f && Vector3.Dot(p - part.transform.position, toMid.normalized) > 0.005f;
            if (Has(t, RagdollPart.Type.Neck))
                return Mathf.Abs(Vector3.Dot(p - part.transform.position, c.transform.right)) > 0.015f ? Random.value < 0.6f : Random.value < 0.25f;   // carotid, either side
            if (Has(t, RagdollPart.Type.LeftLeg | RagdollPart.Type.RightLeg))
            {
                float hipDrop = mid.y - p.y;
                if (hipDrop < 0.28f && inner) return Random.value < 0.45f;                                    // femoral, inner thigh
                if (Vector3.Dot(p - part.transform.position, c.transform.forward) < -0.02f && hipDrop > 0.4f && hipDrop < 0.6f) return Random.value < 0.25f;   // behind the knee
                return false;
            }
            if (Has(t, RagdollPart.Type.LeftArm | RagdollPart.Type.RightArm))
                return inner ? Random.value < 0.3f : false;                                                    // brachial / armpit
            if (Has(t, RagdollPart.Type.LeftHand | RagdollPart.Type.RightHand))
                return Vector3.Distance(p, part.transform.position) < 0.06f && Random.value < 0.3f;          // the wrist
            return false;
        }

        /// 10x a second: an open artery spurts with his heartbeat until his heart stops.
        void Artery62(NpcState s, float now)
        {
            if (!s.artery62 || s.arteryPart62 == null || now < s.nextSpurt62) return;
            var c = s.creature;
            if (c.isKilled && s.diedAt62 <= 0f) s.diedAt62 = now;
            if (c.isKilled && now - s.diedAt62 > 8f) return;                                                  // the heart's stopped
            float beat = c.isKilled ? 1.4f : Mathf.Lerp(0.75f, 0.45f, Mathf.Clamp01(s.pain + s.fatigue * 0.5f));
            s.nextSpurt62 = now + beat;
            Vector3 p = s.arteryPart62.transform.TransformPoint(s.arteryLocal62);
            Vector3 outv = (p - s.arteryPart62.transform.position); outv = outv.sqrMagnitude > 1e-6f ? outv.normalized : c.transform.forward;
            { if (On("artery.spurt")) try { BloodAt62(p, outv + Vector3.up * 0.3f, s.arteryPart62.transform); } catch (System.Exception __ge) { Fail42("artery.spurt", __ge); } }
            if (Random.value < 0.35f) { if (On("artery.ground")) try { GroundBlood(p + outv * 0.5f, "blood_ground_splat", Random.Range(0.2f, 0.35f), c); } catch (System.Exception __ge) { Fail42("artery.ground", __ge); } }
        }
    }
}
