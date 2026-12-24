// Rage Engine 0.95 - Euphoria gunshot reactions (GTA IV / RDR2 style active ragdoll). A bullet is a real push that
// physics answers, and the body then tries to save itself:
//   HIT       an impulse at the exact point it went in: a shoulder shot spins him, a gut shot folds him, a head shot
//             snaps the head, a leg shot takes the knee. The struck region's muscles let go for a moment while the
//             hips and legs brace, so the spine bends with the hit instead of the whole man toppling.
//   STAGGER   he steps to catch himself along the bullet's line - one step for a pistol round, a stumbling run of
//             them for a rifle, a shotgun up close or a man already reeling - arms flung out for balance.
//   WOUND     a moment later a hand goes to where it hurts.
//   GOING     shots stack on a "can't take more" meter (where they hit, what hit him, how hurt he already is). When
//   DOWN      it's full he doesn't just switch to a ragdoll: the knees go first, he sags, then falls along the shot -
//             and his hands go out to catch the ground.
//   GROUND    alive on the ground he writhes: holds the wound, kicks, rolls, lifts his head, groans - then either
//             gets back up or doesn't.
//   DEAD      the shot that kills him turns him with its push as he drops (Crumple76 does the drop), and every bullet
//             after that still moves the body.
using ThunderRoad;
using UnityEngine;
using Random = UnityEngine.Random;
using Effect = ThunderRoad.BrainModuleHitReaction.PushBehaviour.Effect;

namespace RageEngine
{
    public sealed partial class RageEngineScript
    {
        /// From HandleHit, for every bullet (every pellet).
        void Shot95(NpcState s, RagdollPart part, Vector3 point, Vector3 dir)
        {
            var c = s.creature; if (c == null || c.ragdoll == null || part == null) return;
            float now = Time.time;
            if (dir.sqrMagnitude < 1e-4f) dir = (part.transform.position - (PlayerTarget() != null ? PlayerTarget().position : part.transform.position - c.transform.forward)).normalized;
            dir.Normalize();
            var gun = PlayerGunItem65();
            string gname = gun != null ? (gun.data.id + " " + gun.data.displayName).ToLowerInvariant() : "";
            bool shotgun = gname.Contains("shotgun") || gname.Contains("scatter") || gname.Contains("blunderbuss");
            bool big = BigGun78();
            float range = gun != null ? Vector3.Distance(gun.transform.position, point) : 10f;
            // what the round carries (N*s at the hit point); a shotgun's pellets each carry a share
            float j = shotgun ? Mathf.Lerp(7f, 2.5f, range / 12f) : big ? 11f : 6.5f;
            var t = part.type;
            bool head = Has(t, RagdollPart.Type.Head | RagdollPart.Type.Neck), trunk = Has(t, RagdollPart.Type.Torso), leg = Has(t, LegParts), arm = Has(t, ArmParts);

            // ---- the push, always - alive, falling or dead
            if (part.physicBody != null)
            {
                part.physicBody.AddForceAtPosition(dir * j, point, ForceMode.Impulse);
                if (head && part.parentPart != null && part.parentPart.physicBody != null) part.parentPart.physicBody.AddForce(dir * j * 0.35f, ForceMode.Impulse);
            }
            if (c.isKilled) return;

            // ---- once per blast (not once per pellet), the body's answer
            if (now < s.shotNext95) { s.shotMeter95 += 0.06f; return; }
            s.shotNext95 = now + 0.12f;
            float hp = HpFrac(c);
            float where = head ? 1.5f : trunk ? 1f : leg ? 1.15f : 0.45f;
            float hard = shotgun ? Mathf.Lerp(2.2f, 0.9f, range / 10f) : big ? 1.4f : 1f;
            float decay = Mathf.Max(0f, now - s.shotMeterAt95) * 0.14f;
            s.shotMeter95 = Mathf.Max(0f, s.shotMeter95 - decay) + 0.3f * where * hard * Mathf.Lerp(1.6f, 0.8f, hp) / Mathf.Max(0.5f, s.toughness) * (Tank(s) ? 0.35f : 1f) * (Pumped(s) ? 0.5f : 1f);
            s.shotMeterAt95 = now;
            s.lastShotDir95 = dir; s.lastShotPart95 = part; s.lastShotPoint95 = point;
            bool standing = c.ragdoll.state == Ragdoll.State.Standing;
            Vector3 flat = Vector3.ProjectOnPlane(dir, Vector3.up); flat = flat.sqrMagnitude > 0.01f ? flat.normalized : -c.transform.forward;

            if (!standing)
            {   // already down: the hit shoves him and he curls round it
                s.writheUntil95 = Mathf.Max(s.writheUntil95, now + Random.Range(3f, 6f));
                if (Random.value < 0.6f) Speak(s, "pain");
                return;
            }

            // ---- the region gives (the rest braces)
            float sev = Mathf.Clamp(0.7f * hard * where, 0.5f, 2.2f);
            if (trunk || head)
            {
                // 1.0: only what was hit goes weak, and it's back in 0.8 s - the rest of him keeps standing
                Loosen(s, head ? RagdollPart.Type.Head | RagdollPart.Type.Neck : RagdollPart.Type.Torso, head ? 0.9f : Mathf.Clamp(0.25f + 0.12f * sev, 0.3f, 0.5f), 0.8f);
                s.coreUntil = Mathf.Max(s.coreUntil, now + 0.6f);
                // which way the hit turns him: off-centre spins him round, a low hit folds him over it
                var chest = ChestPart(c);
                if (chest != null && chest.physicBody != null)
                {
                    Vector3 off = point - chest.transform.position;
                    Vector3 spin = Vector3.Cross(off, dir) * (j * 0.6f);
                    chest.physicBody.AddTorque(Vector3.ClampMagnitude(spin, 6f), ForceMode.Impulse);
                    bool gut = trunk && point.y < chest.transform.position.y - 0.08f;
                    if (gut) { chest.physicBody.AddForce((c.transform.forward * 0.4f - Vector3.up * 0.2f + dir * 0.4f) * j * 0.5f, ForceMode.Impulse); s.gutFold95 = now + 0.8f; }
                }
                ShoveBody(s, flat, j / 70f * 1.4f);
            }
            if (arm) Loosen(s, LimbOf(t), 0.95f, 0.8f);
            // 1.0: no more shoving his knee into the floor (it pinned men to the ground and stretched the leg)
            s.balance = Mathf.Max(0.45f, s.balance - 0.06f * sev);
            s.pain = Mathf.Max(s.pain, 0.8f);

            // ---- arms out for balance once he's reeling
            if (s.shotMeter95 > 0.45f) { Loosen(s, ArmParts, 0.55f, 0.7f); s.flail95 = now + 0.7f; }

            // ---- the steps
            if (s.shotMeter95 >= 2.2f || (leg && s.shotMeter95 >= 1.8f) || (shotgun && range < 2f && trunk && hp < 0.6f))   // 1.0: he stays on his feet until he really can't
            { GoDown95(s, flat); return; }
            if (now >= s.nextStagger)
            {
                s.nextStagger = now + (s.shotMeter95 > 0.6f ? 0.35f : 0.7f);
                var e = s.shotMeter95 > 1.3f || (shotgun && range < 4f) ? Effect.StaggerFull : s.shotMeter95 > 0.5f || big ? Effect.StaggerMedium : Effect.StaggerLight;
                Stagger(s, flat, e, head ? RagdollPart.Type.Head : leg ? LimbOf(t) : RagdollPart.Type.Torso);
                if (s.shotMeter95 > 1f) MaybeStumble(s, flat, 1f + s.shotMeter95);
            }
            // ---- 0.98: the flinch, motion-captured (upper body only - his feet stay his own)
            { if (On("mocap98")) try { MocapFlinch98(s, big || (shotgun && range < 8f) || s.shotMeter95 > 0.6f || head, dir); } catch (System.Exception __ge) { Fail42("mocap98", __ge); } }
            // ---- a hand to the wound, a beat later
            if (!arm) { s.clutchAt95 = now + Random.Range(0.25f, 0.45f); }
            if (Random.value < 0.7f) Scream(s, s.shotMeter95 > 0.5f);
        }

        /// The legs go, he sags, then over he goes along the shot - hands out.
        void GoDown95(NpcState s, Vector3 flat)
        {
            var c = s.creature; float now = Time.time;
            if (s.downStage95 != 0) return;
            s.downStage95 = 1; s.downAt95 = now; s.downDir95 = flat;
            AllowFallAlways(s, 3f);
            // 1.0: no forced knee drop / sink - he goes over, he isn't pushed into the ground
            Loosen(s, RagdollPart.Type.Torso | RagdollPart.Type.Neck | RagdollPart.Type.Head, 0.7f, 0.6f);
            LoseGrip(s, 2f);
            Scream(s, true);
            Log($"{WhoIs(s)}: shot - his legs go (meter {s.shotMeter95:0.00})");
        }

        /// 20 Hz near the player: the fall, catching it, writhing, the hand to the wound.
        void TickShot95(NpcState s, float now)
        {
            var c = s.creature; if (c == null || c.ragdoll == null) return;
            if (c.isKilled) { s.downStage95 = 0; s.writheUntil95 = 0f; return; }
            // hand to the wound
            if (s.clutchAt95 > 0f && now >= s.clutchAt95)
            {
                s.clutchAt95 = 0f;
                if (s.lastShotPart95 != null && c.ragdoll.state == Ragdoll.State.Standing) { StartClutch(s, s.lastShotPart95, s.lastShotPoint95, null, false, false); if (s.clutching) s.clutchUntil = now + Random.Range(1.5f, 3.5f); }
            }
            // arms thrown out while he reels
            if (now < s.flail95 && Random.value < 0.5f) Flail95(c, 1.2f);
            // gut shot: he folds over it
            if (now < s.gutFold95) { var ch = ChestPart(c); if (ch != null && ch.physicBody != null) ch.physicBody.AddForce((c.transform.forward - Vector3.up * 0.5f) * 25f, ForceMode.Force); }
            switch (s.downStage95)
            {
                case 1:   // sagging at the knees
                    if (now - s.downAt95 > Random.Range(0.3f, 0.45f))
                    {
                        s.downStage95 = 2; s.downAt95 = now;
                        AllowFallAlways(s, 4f);
                        bool ok = false; Guard("shot95.fall", () => { c.ragdoll.SetState(Ragdoll.State.Destabilized); ok = true; });
                        if (ok) PushBody(c, s.downDir95 * 0.8f, 1.2f);
                        if (ok && MocapAlive10) { if (On("mocap98")) try { var lp = s.lastShotPart95; bool lg = lp != null && Has(lp.type, LegParts); var g98 = PlayerGunItem65(); bool sg = g98 != null && (g98.data.id + g98.data.displayName).ToLowerInvariant().Contains("shotgun");
                            MocapDown98(s, sg ? Clips98.BlownBack : lg ? Clips98.DeathCrouchHead : Clips98.Dying, 0.8f); } catch (System.Exception __ge) { Fail42("mocap98", __ge); } }
                        s.writheUntil95 = now + Random.Range(4f, 9f) * Mathf.Lerp(1.4f, 0.8f, HpFrac(c));
                    }
                    break;
                case 2:   // falling: the hands go out to the ground ahead of him
                    if (now - s.downAt95 < 0.8f) { Brace95(c, s.downDir95); break; }
                    s.downStage95 = 3; break;
            }
            // on the ground, alive
            if (now < s.writheUntil95 && c.ragdoll.state != Ragdoll.State.Standing)
            {
                AllowFallAlways(s, 0.5f);
                if (now >= s.writheNext95) { s.writheNext95 = now + Random.Range(0.5f, 1.3f); Writhe95(s); }
            }
            else if (s.downStage95 == 3 && now >= s.writheUntil95) s.downStage95 = 0;
        }

        static void Flail95(Creature c, float k)
        {
            foreach (var p in c.ragdoll.parts)
            {
                if (p == null || p.physicBody == null || !Has(p.type, RagdollPart.Type.LeftArm | RagdollPart.Type.RightArm)) continue;
                p.physicBody.AddForce((Random.onUnitSphere + Vector3.up * 0.6f) * k, ForceMode.VelocityChange);
            }
        }

        /// Catching the fall: both hands reach for the ground ahead.
        static void Brace95(Creature c, Vector3 flat)
        {
            var root = c.ragdoll.rootPart; if (root == null) return;
            Vector3 aim = root.transform.position + flat * 0.45f;
            if (Physics.Raycast(aim + Vector3.up * 0.5f, Vector3.down, out var h, 2.5f, ~0, QueryTriggerInteraction.Ignore)) aim = h.point;
            foreach (var p in c.ragdoll.parts)
            {
                if (p == null || p.physicBody == null || !Has(p.type, RagdollPart.Type.LeftHand | RagdollPart.Type.RightHand)) continue;
                Vector3 want = aim + c.transform.right * (p.type == RagdollPart.Type.LeftHand ? -0.18f : 0.18f) - p.transform.position;
                Vector3 v = Vector3.ClampMagnitude(want * 6f, 3f);
                p.physicBody.velocity = Vector3.Lerp(p.physicBody.velocity, v, 0.5f);
            }
        }

        /// Alive and down: the hands go to the wound, the legs kick, he rolls, lifts his head, groans.
        void Writhe95(NpcState s)
        {
            var c = s.creature;
            int what = Random.Range(0, 5);
            switch (what)
            {
                case 0:   // hand to the wound
                    if (s.lastShotPart95 != null && s.lastShotPart95.physicBody != null)
                        foreach (var p in c.ragdoll.parts)
                            if (p != null && p.physicBody != null && Has(p.type, RagdollPart.Type.LeftHand | RagdollPart.Type.RightHand) && Random.value < 0.6f)
                                p.physicBody.velocity = Vector3.ClampMagnitude((s.lastShotPoint95 - p.transform.position) * 5f, 2.5f);
                    break;
                case 1:   // a leg kicks out / draws up
                    foreach (var p in c.ragdoll.parts)
                        if (p != null && p.physicBody != null && Has(p.type, RagdollPart.Type.LeftLeg | RagdollPart.Type.RightLeg) && Random.value < 0.5f)
                            p.physicBody.AddForce((Random.insideUnitSphere + c.transform.up * 0.3f) * 1.6f, ForceMode.VelocityChange);
                    break;
                case 2:   // rolls toward the wound
                    { var ch = ChestPart(c); if (ch != null && ch.physicBody != null) ch.physicBody.AddTorque(c.transform.forward * Random.Range(-2.5f, 2.5f), ForceMode.VelocityChange); }
                    break;
                case 3:   // lifts his head, looks at it
                    { var hd = c.ragdoll.headPart; if (hd != null && hd.physicBody != null) hd.physicBody.AddForce(Vector3.up * 1.4f, ForceMode.VelocityChange); }
                    break;
                default:  // curls up
                    foreach (var p in c.ragdoll.parts)
                        if (p != null && p.physicBody != null && Has(p.type, LegParts | ArmParts))
                            p.physicBody.AddForce((ChestPart(c) != null ? (ChestPart(c).transform.position - p.transform.position).normalized : Vector3.zero) * 0.9f, ForceMode.VelocityChange);
                    break;
            }
            if (Random.value < 0.45f) Speak(s, Random.value < 0.3f ? "choke" : "pain");
        }
    }
}
