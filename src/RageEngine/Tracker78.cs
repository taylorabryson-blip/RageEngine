// Rage Engine 0.78 - every gun counts, however slow its bullets. Many gun mods fire pellets so slow (or so light)
// that the game never calls it a hit on a body - only fast rounds got through. Now, while you hold a gun, Rage Engine
// watches what leaves it and follows each round's flight itself: whatever it passes through is shot, at any speed.
// Plus a burst of blood when a limb comes off or a head splits.
using System.Collections.Generic;
using ThunderRoad;
using UnityEngine;
using Random = UnityEngine.Random;

namespace RageEngine
{
    public sealed partial class RageEngineScript
    {
        sealed class Round78 { public Rigidbody rb; public Vector3 last; public float until; }
        static readonly Dictionary<int, Round78> rounds78 = new Dictionary<int, Round78>();
        static readonly Dictionary<int, float> seen78 = new Dictionary<int, float>();
        static readonly Dictionary<int, Vector3> pending78 = new Dictionary<int, Vector3>();
        static readonly Dictionary<int, float> handled78 = new Dictionary<int, float>();      // rounds already counted as a hit
        static readonly Collider[] near78 = new Collider[96];
        static readonly RaycastHit[] hits78 = new RaycastHit[16];
        static readonly List<int> drop78 = new List<int>();
        static float nextTidy78;

        void TickTracker78()
        {
            float now = Time.time;
            if (now > nextTidy78)
            {
                nextTidy78 = now + 0.25f;   // 0.94: guns re-use (pool) their bullets - a round seen before is a new round soon after
                drop78.Clear(); foreach (var kv in seen78) if (now - kv.Value > 0.3f) drop78.Add(kv.Key); foreach (var k in drop78) seen78.Remove(k);
                drop78.Clear(); foreach (var kv in handled78) if (now - kv.Value > 0.5f) drop78.Add(kv.Key); foreach (var k in drop78) handled78.Remove(k);
            }
            if (!PlayerGun61()) { if (rounds78.Count > 0) rounds78.Clear(); pending78.Clear(); return; }
            if (pending78.Count > 64) pending78.Clear();
            var pc = Player.local != null ? Player.local.creature : null; if (pc == null) return;
            // new rounds leaving either gun
            for (int h = 0; h < 2; h++)
            {
                var hand = h == 0 ? pc.handLeft : pc.handRight;
                var g = hand != null && hand.grabbedHandle != null ? hand.grabbedHandle.item : null;
                if (g == null || !IsGun60(g)) continue;
                Vector3 gp = g.transform.position;
                int n = Physics.OverlapSphereNonAlloc(gp, 2.5f, near78, ~0, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < n; i++)
                {
                    var col = near78[i]; var rb = col != null ? col.attachedRigidbody : null;
                    if (rb == null) continue;
                    int id = rb.GetInstanceID();
                    if (rounds78.ContainsKey(id)) continue;
                    if (seen78.ContainsKey(id) && rb.velocity.sqrMagnitude < 9f) continue;   // 0.94: a pooled round that was lying idle is fired again - follow it
                    if (col.bounds.size.magnitude > 0.3f || rb.GetComponentInParent<Creature>() != null || rb.GetComponentInParent<RagdollPart>() != null) { seen78[id] = now; continue; }
                    var it = rb.GetComponentInParent<Item>();
                    if (it == g || (it != null && (it.mainHandler != null || it.holder != null || it.isTelekinesisGrabbed))) { seen78[id] = now; continue; }
                    var v = rb.velocity;
                    if (rb.isKinematic)
                    {
                        // moved by its gun's own code, not by physics: watch it a frame to see if it's flying
                        if (!pending78.TryGetValue(id, out var p0)) { pending78[id] = rb.position; continue; }
                        v = (rb.position - p0) / Mathf.Max(0.005f, Time.deltaTime); pending78.Remove(id);
                    }
                    if (v.sqrMagnitude < 9f) { seen78[id] = now; continue; }                               // lying about, not fired
                    if (Vector3.Dot(v, rb.position - gp) <= 0f) continue;                                  // coming in, not going out
                    rounds78[id] = new Round78 { rb = rb, last = rb.position, until = now + 2.5f };
                }
            }
            if (rounds78.Count == 0) return;
            // follow each one: anything it passes through this frame is shot
            drop78.Clear();
            foreach (var kv in rounds78)
            {
                var r = kv.Value;
                if (r.rb == null || now > r.until) { drop78.Add(kv.Key); continue; }
                Vector3 cur = r.rb.position, seg = cur - r.last; float len = seg.magnitude;
                if (len > 1e-4f)
                {
                    Vector3 dir = seg / len;
                    int n = Physics.SphereCastNonAlloc(r.last, 0.02f, dir, hits78, len + 0.04f, ~0, QueryTriggerInteraction.Ignore);
                    RagdollPart best = null; RaycastHit bh = default; float bd = float.MaxValue;
                    for (int i = 0; i < n; i++)
                    {
                        var hc = hits78[i].collider; if (hc == null || hc.attachedRigidbody == r.rb) continue;
                        var part = hc.GetComponentInParent<RagdollPart>();
                        if (part == null || part.ragdoll == null || part.ragdoll.creature == null || part.ragdoll.creature.isPlayer) continue;
                        if (hits78[i].distance < bd) { bd = hits78[i].distance; best = part; bh = hits78[i]; }
                    }
                    if (best != null)
                    {
                        Vector3 at = bh.point == Vector3.zero ? r.last : bh.point;
                        var bp = best; var nrm = bh.normal; int id = kv.Key;
                        { if (On("tracker78.hit")) try { Shot78(bp, at, nrm, dir, id); } catch (System.Exception __ge) { Fail42("tracker78.hit", __ge); } }
                        drop78.Add(kv.Key); continue;
                    }
                }
                r.last = cur;
            }
            foreach (var k in drop78) rounds78.Remove(k);
        }

        /// A round Rage Engine followed hit him: it counts as a real gunshot - damage, wound, everything.
        void Shot78(RagdollPart part, Vector3 at, Vector3 normal, Vector3 dir, int roundId)
        {
            handled78[roundId] = Time.time;
            var c = part.ragdoll.creature;
            if (!TryGet(c, out var s)) return;
            if (s.gunRound94 == roundId && Time.time - s.gunHitAt76 < 0.05f) return;                    // 0.94: the game already counted THIS round (every pellet of a shotgun counts)
            var ci = new CollisionInstance();
            var ds = ci.damageStruct; ds.damageType = DamageType.Pierce; ds.damage = 20f; ds.hitRagdollPart = part; ds.pushLevel = 0; ci.damageStruct = ds;
            ci.contactPoint = at; ci.contactNormal = normal.sqrMagnitude > 0.1f ? normal : -dir; ci.impactVelocity = dir * 8f; ci.intensity = 1f;
            GunHitStart60(ci);                                                                         // caps and floors - a bullet hurts
            synth78 = ci; synthSeen78 = false;
            float dmg = ci.damageStruct.damage;
            // 0.79: the damage is applied directly - handing it to the game's own hit code threw bodies across the map
            if (!c.isKilled) { c.currentHealth -= dmg; if (c.currentHealth <= 0f) { try { c.Kill(); } catch (System.Exception e) { Fail42("tracker78.kill", e); } } }
            HandleHit(ci);
            synth78 = null;
            Log($"{WhoIs(s)}: shot (round followed by Rage Engine, {part.type})");
        }
        static CollisionInstance synth78; static bool synthSeen78;

        /// The game's own hit for a round Rage Engine already counted: ignored.
        static bool AlreadyShot78(CollisionInstance hit)
        {
            if (hit == synth78) { synthSeen78 = true; return false; }
            var rb = hit.sourceCollider != null ? hit.sourceCollider.attachedRigidbody : null;
            return rb != null && handled78.TryGetValue(rb.GetInstanceID(), out float at) && Time.time - at < 0.25f;   // 0.94: only this flight, not the next time the gun re-uses it
        }

        // ------------------------------------------------------------------ blood burst
        /// A limb torn off, a head split: blood bursts out all at once, sprayed in every direction and thrown across
        /// the floor, then settles into the bleeding.
        internal static void BloodBurst78(Vector3 at, Vector3 dir, Transform follow, float power, Creature c)
        {
            if (ExternalGore || NoBlood67) return;
            int n = Mathf.Clamp(Mathf.RoundToInt(6 * power), 4, 12);
            for (int i = 0; i < n; i++)
            {
                Vector3 d = (dir.normalized * 0.7f + Random.onUnitSphere).normalized;
                BurstPoint78(at + d * 0.015f, d, follow);
            }
            for (int i = 0; i < Mathf.RoundToInt(3 * power) + 2; i++)
            {
                Vector3 off = Vector3.ProjectOnPlane(dir + Random.insideUnitSphere, Vector3.up).normalized * Random.Range(0.25f, 1.4f * power);
                { if (On("burst.floor")) try { GroundBlood(at + off, "blood_ground_splat", Random.Range(0.3f, 0.65f), c); } catch (System.Exception __ge) { Fail42("burst.floor", __ge); } }
            }
            if (c != null) { if (On("burst.body")) try { Stamp(c, at, 0.12f * power, "blood_splatter", 0.9f, true); } catch (System.Exception __ge) { Fail42("burst.body", __ge); } }
            if (follow != null) Sfx.Play("NRE_Squelch", follow, 1f, Random.Range(0.8f, 0.95f));
        }
        static readonly List<GameObject> burstPts78 = new List<GameObject>();
        static void BurstPoint78(Vector3 at, Vector3 dir, Transform follow)
        {
            while (burstPts78.Count > 0 && (burstPts78.Count >= 24 || burstPts78[0] == null)) { if (burstPts78[0] != null) Object.Destroy(burstPts78[0]); burstPts78.RemoveAt(0); }
            var go = new GameObject("RageEngine_BloodBurst");
            go.transform.SetPositionAndRotation(at, Quaternion.LookRotation(dir));
            if (follow != null) go.transform.SetParent(follow, true);
            Blood(go.transform);
            burstPts78.Add(go);
            Object.Destroy(go, 1.6f);                                                                  // a burst, not a fountain
        }
    }
}
