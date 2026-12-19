// Deadeye - marking (Mastery), lock-on, fanning, criticals.
// Aim anywhere on an enemy - an eye, his throat, his heart, a foot - hold the spell button and pull the trigger: the mark goes
// exactly where you aimed. Anything you throw, or a bullet your gun fires, flies to your next mark.
using System.Collections.Generic;
using ThunderRoad;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Deadeye
{
    internal static class Marks
    {
        sealed class Spot
        {
            public Creature c; public RagdollPart part;                         // set when the mark is on an enemy
            public Transform on; public Vector3 local;                          // the exact point, in the space of whatever it's on (null = a fixed spot in the world)
            public Visuals.Quad x;
            public Vector3 anchor, shown;
            public bool valid, consumed, manual; public int order; public float paintedAt;   // manual: placed by hand on an exact spot
            public Item homing;
        }
        sealed class Target { public Creature c; public bool visible; public float nextLos; }

        static readonly Dictionary<Creature, Target> targets = new Dictionary<Creature, Target>();
        static readonly Dictionary<Creature, float> lastPlayerHit = new Dictionary<Creature, float>();
        static readonly List<Spot> paints = new List<Spot>();
        static readonly Dictionary<Item, Spot> homing = new Dictionary<Item, Spot>();
        static readonly Dictionary<Item, float> homingSince = new Dictionary<Item, float>();
        static readonly HashSet<Item> seen = new HashSet<Item>();
        static readonly Dictionary<Item, float> held = new Dictionary<Item, float>();
        static readonly List<Item> recent = new List<Item>();
        static float lastSeenHeld(Item it) => held.TryGetValue(it, out var t) ? t : -10f;
        static void NoteHeld(Player pl)
        {
            foreach (var h in new[] { pl.creature.handRight, pl.creature.handLeft })
                if (h != null && h.grabbedHandle != null && h.grabbedHandle.item != null) held[h.grabbedHandle.item] = Time.unscaledTime;
            if (held.Count > 64) held.Clear();
        }
        static float nextScan, nextThrowScan, lingerUntil;
        const int MaxTargets = 14;
        // how many marks you can hold: 3 at tier 1, +3 for every tier after (3 / 6 / 9 / 12)
        internal static int MaxPaints => 3 + 3 * Mathf.Max(0, DeadeyeScript.Level - 1);

        static bool On => DeadeyeScript.state == DeadeyeScript.State.Active;
        static bool Lingering => !On && Time.unscaledTime < lingerUntil;

        internal static void NotePlayerHit(Creature c) => lastPlayerHit[c] = Time.unscaledTime;
        internal static bool RecentlyHitByPlayer(Creature c) => lastPlayerHit.TryGetValue(c, out var t) && Time.unscaledTime - t < 3f;

        internal static void Forget(Creature c)
        {
            if (c == null) return;
            for (int i = paints.Count - 1; i >= 0; i--) if (paints[i].c == c) { Hide(paints[i]); paints.RemoveAt(i); }
            targets.Remove(c);
        }
        static void Hide(Spot s) { if (s.x != null) { Visuals.Put(s.x); s.x = null; } }
        static void Drop(Spot s) { s.consumed = true; Hide(s); paints.Remove(s); }

        internal static void Clear()
        {
            foreach (var s in paints) Hide(s);
            targets.Clear(); paints.Clear(); homing.Clear(); homingSince.Clear(); bulletSpeed.Clear(); seen.Clear(); fan.Clear(); fanAt = -1f;
            lingerUntil = 0f;
        }

        internal static void OnBegin() { if (!Lingering) { foreach (var s in paints) Hide(s); paints.Clear(); } nextScan = 0f; seen.Clear(); }

        /// Deadeye is over: your marks stay up for a few seconds so what you throw or shoot next still locks on.
        internal static void OnEnd(bool hard)
        {
            if (hard || paints.Count == 0) { Clear(); return; }
            lingerUntil = Time.unscaledTime + 4f;
        }

        static bool Armed(RagdollHand h) => h != null && h.grabbedHandle != null && h.grabbedHandle.item != null;

        static void Locate(Spot s, Vector3 camPos)
        {
            if (s.c != null) s.valid = s.part != null && s.part.transform != null && !s.c.isKilled;
            else s.valid = s.on == null || s.on.gameObject.activeInHierarchy;
            if (!s.valid) return;
            s.anchor = s.on != null ? s.on.TransformPoint(s.local) : s.local;
            Vector3 toCam = camPos - s.anchor; float d = toCam.magnitude;
            s.shown = d > 0.01f ? s.anchor + toCam / d * Mathf.Min(0.03f + d * 0.01f, d * 0.5f) : s.anchor;
        }

        /// Is any mark still waiting (for Quick Draw to stay up while you have marks)?
        internal static bool Flying => homing.Count > 0;
        internal static bool HasMarks { get { foreach (var s in paints) if (!s.consumed) return true; return false; } }

        // ------------------------------------------------------------------ every frame
        internal static void Tick(bool active)
        {
            var pl = Player.local; if (pl == null || pl.creature == null || pl.head == null || pl.head.cam == null) return;
            var cam = pl.head.cam.transform; float now = Time.unscaledTime;
            NoteHeld(pl);
            if (!active && !Lingering && homing.Count == 0 && fan.Count == 0) { if (paints.Count > 0 || targets.Count > 0) Clear(); return; }
            if (active && DeadeyeScript.Level >= 1)
            {
                if (now >= nextScan) { nextScan = now + 0.2f; Scan(pl, cam); }
                if (DeadeyeScript.Manual) Mark(pl, cam); else AutoMark(pl, cam, now);
            }
            TickFan(pl, cam);
            TickRapid(now);
            if ((active || Lingering) && DeadeyeScript.Level >= 1 && now >= nextThrowScan) { nextThrowScan = now + 0.03f; FindThrows(); }
        }

        static void Scan(Player pl, Transform cam)
        {
            var all = Creature.allActive; if (all == null) return;
            Vector3 cp = cam.position, fwd = cam.forward;
            int me = pl.creature.factionId;
            List<Creature> drop = null;
            foreach (var kv in targets) if (kv.Key == null || kv.Key.isKilled || !kv.Key.gameObject.activeInHierarchy) (drop ??= new List<Creature>()).Add(kv.Key);
            if (drop != null) foreach (var c in drop) Forget(c);
            var order = new List<Creature>();
            foreach (var c0 in all) if (c0 != null && !c0.isPlayer && !c0.isKilled) order.Add(c0);
            order.Sort((a, b) => (a.transform.position - cp).sqrMagnitude.CompareTo((b.transform.position - cp).sqrMagnitude));
            foreach (var c in order)
            {
                if (!c.loaded || c.factionId == me || c.ragdoll == null || c.ragdoll.headPart == null) continue;
                Vector3 d = c.ragdoll.headPart.transform.position - cp; float dist = d.magnitude;
                bool inView = Vector3.Dot(fwd, d / Mathf.Max(0.01f, dist)) > 0.2f;          // no distance limit: if you can see him, you can mark him
                targets.TryGetValue(c, out var tg);
                if (tg == null) { if (!inView || targets.Count >= MaxTargets) continue; tg = new Target { c = c }; targets[c] = tg; }
                if (!inView) { tg.visible = false; continue; }
                if (Time.unscaledTime >= tg.nextLos) { tg.nextLos = Time.unscaledTime + 0.2f; tg.visible = Sight.Clear(cp + fwd * 0.25f, c, dist); }
            }
        }

        // ------------------------------------------------------------------ marking: aim, hold the spell button, pull the trigger
        static void AimOf(RagdollHand h, out Vector3 o, out Vector3 d)
        {
            var it = h.grabbedHandle != null ? h.grabbedHandle.item : null;
            if (it != null && Guns.IsGun(it)) { Guns.Barrel(it, out o, out d); return; }
            if (it != null && it.flyDirRef != null) { o = it.flyDirRef.position; d = it.flyDirRef.forward; return; }
            o = h.transform.position; d = h.PointDir;
        }

        struct Aim { public Creature c; public RagdollPart part; public Transform on; public Vector3 point; public bool ok; }

        static readonly List<Anatomy.Organ> organs = new List<Anatomy.Organ>();
        static RaycastHit[] rayHits = new RaycastHit[32];
        static readonly Comparer<RaycastHit> byDistance = Comparer<RaycastHit>.Create((a, b) => a.distance.CompareTo(b.distance));

        /// Exactly what you're aiming at: the ray hits his body (any part - eye, neck, foot). A near miss snaps to the closest
        /// vital point or body part within a small margin, so a shaky hand still lands it.
        static Aim Aimed(Vector3 o, Vector3 d)
        {
            int n = Physics.RaycastNonAlloc(o + d * 0.05f, d, rayHits, 600f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            System.Array.Sort(rayHits, 0, n, byDistance);
            Aim world = default;
            for (int i = 0; i < n; i++)
            {
                var col = rayHits[i].collider; if (col == null) continue;
                var rp = col.GetComponentInParent<RagdollPart>();
                if (rp != null)
                {
                    var cc = rp.ragdoll != null ? rp.ragdoll.creature : null;
                    if (cc == null || cc.isPlayer) continue;                       // your own arm
                    if (!cc.isKilled && targets.TryGetValue(cc, out var tg) && tg.visible)
                        return new Aim { c = cc, part = rp, on = rp.transform, point = rayHits[i].point, ok = true };
                    world = new Aim { on = rp.transform, point = rayHits[i].point, ok = true };   // a body that isn't an enemy: still a spot
                    break;
                }
                var it = col.GetComponentInParent<Item>();
                if (it != null)
                {
                    if (it.mainHandler != null && it.mainHandler.creature != null && it.mainHandler.creature.isPlayer) continue;   // what you're holding
                    world = new Aim { on = it.transform, point = rayHits[i].point, ok = true };   // a crate, a bottle, a weapon on the floor
                    break;
                }
                // the world itself: a wall, the floor, a door - moving things carry the mark with them
                var rb = col.attachedRigidbody;
                world = new Aim { on = rb != null ? rb.transform : null, point = rayHits[i].point, ok = true };
                break;
            }
            // a near miss on an enemy in front of what the ray hit still counts as him
            Aim best = default; float bestMiss = float.MaxValue;
            foreach (var tg in targets.Values)
            {
                if (!tg.visible || tg.c == null || tg.c.ragdoll == null) continue;
                Anatomy.Organs(tg.c, organs);
                foreach (var org in organs) Try(tg.c, NearestPart(tg.c, org.pos), org.pos, o, d, ref best, ref bestMiss);
                foreach (var p in tg.c.ragdoll.parts) if (p != null && p.transform != null) Try(tg.c, p, p.transform.position, o, d, ref best, ref bestMiss);
            }
            if (best.ok && (!world.ok || Vector3.Distance(o, best.point) < Vector3.Distance(o, world.point) + 0.3f)) return best;
            return world;
        }

        static void Try(Creature c, RagdollPart part, Vector3 p, Vector3 o, Vector3 d, ref Aim best, ref float bestMiss)
        {
            if (part == null) return;
            Vector3 to = p - o; float dist = to.magnitude; if (dist < 0.4f) return;
            float help = Mathf.Clamp(Mathf.Atan2(0.45f, dist) * Mathf.Rad2Deg, 1.2f, 10f);   // forgiving: a near miss still marks him
            float miss = Vector3.Angle(d, to);
            if (miss <= help && miss < bestMiss) { bestMiss = miss; best = new Aim { c = c, part = part, on = part.transform, point = p, ok = true }; }
        }

        static RagdollPart NearestPart(Creature c, Vector3 p)
        {
            RagdollPart best = null; float bd = float.MaxValue;
            foreach (var rp in c.ragdoll.parts) if (rp != null) { float dd = (rp.transform.position - p).sqrMagnitude; if (dd < bd) { bd = dd; best = rp; } }
            return best;
        }

        static readonly bool[] trigWas = new bool[2], spellWas = new bool[2];
        static readonly string[] onWhat = new string[2];

        static void Mark(Player pl, Transform cam)
        {
            for (int i = 0; i < 2; i++)
            {
                var h = i == 0 ? pl.creature.handRight : pl.creature.handLeft;
                if (h == null || h.playerHand == null || h.playerHand.controlHand == null) continue;
                var ch = h.playerHand.controlHand;
                bool spell = ch.alternateUsePressed, trig = ch.usePressed;
                bool spellEdge = spell && !spellWas[i], trigEdge = trig && !trigWas[i];
                spellWas[i] = spell; trigWas[i] = trig;
                var held = h.grabbedHandle != null ? h.grabbedHandle.item : null;
                bool gunHand = held != null && Guns.IsGun(held);
                // in Deadeye a hand that isn't holding a gun also marks with its trigger - so one hand can mark while the other
                // holds what you're about to throw at the mark
                bool trigMark = !gunHand && trigEdge;
                if (!spell && !trigMark) { onWhat[i] = null; continue; }

                AimOf(h, out var o, out var d);
                var a = Aimed(o, d);
                // a light buzz whenever what you're aiming at changes (a different body part / vital point)
                string what = !a.ok ? null : a.c != null ? a.c.GetInstanceID() + ":" + Anatomy.Classify(a.c, a.part, a.point).name : "world";
                if (what != null && what != onWhat[i]) ch.HapticShort(0.1f);
                onWhat[i] = what;

                var it = h.grabbedHandle != null ? h.grabbedHandle.item : null;
                // any hand marks the same way - gun, knife, bottle or empty: press the spell button. (A non-gun used to need the
                // spell button held plus a trigger pull, and the game takes that trigger pull for the item's own use, so it never marked.)
                bool mark = spellEdge || trigMark;
                if (!mark || !a.ok) continue;
                if (paints.Count >= MaxPaints) { ch.HapticShort(0.6f); Sfx.Play2D("DE_Paint", 0.35f, 0.55f); continue; }   // out of marks
                bool dup = false;
                foreach (var s in paints) { Locate(s, cam.position); if (!s.consumed && s.valid && Vector3.Distance(s.anchor, a.point) < 0.05f) { dup = true; break; } }
                if (dup) continue;
                if (!Core.Spend(DeadeyeScript.MarkCost)) { ch.HapticShort(1f); Sfx.Play2D("DE_Paint", 0.4f, 0.6f); continue; }   // not enough Deadeye left
                var sp = new Spot { c = a.c, part = a.part, on = a.on, local = a.on != null ? a.on.InverseTransformPoint(a.point) : a.point, order = paints.Count, paintedAt = Time.unscaledTime, manual = true };
                paints.Add(sp);
                Sfx.Play2D("DE_Paint", 1f, 1f + 0.04f * sp.order);
                ch.HapticShort(0.45f);
            }
        }

        // ------------------------------------------------------------------ Outlaw Precision (tier 1): aim a weapon at an enemy and he's marked for you,
        // on his head or his heart (whichever you're closer to aiming at). Keep aiming to stack another mark.
        static readonly Dictionary<Creature, float> aimSince = new Dictionary<Creature, float>(), lastAuto = new Dictionary<Creature, float>();
        static Creature aimingAt;
        static void AutoMark(Player pl, Transform cam, float now)
        {
            Creature seen = null; Vector3 o = default, d = default; RagdollHand hand = null;
            foreach (var h in new[] { pl.creature.handRight, pl.creature.handLeft })
            {
                var it = h != null && h.grabbedHandle != null ? h.grabbedHandle.item : null;
                if (it == null) continue;
                AimOf(h, out o, out d);
                var a = Aimed(o, d);
                if (a.ok && a.c != null) { seen = a.c; hand = h; break; }
            }
            if (seen == null && hand == null) AutoMarkGolem(pl, now);
            if (seen != aimingAt) { aimingAt = seen; if (seen != null) aimSince[seen] = now; }
            if (seen == null || paints.Count >= MaxPaints) return;
            float dwell = DeadeyeScript.OneMan ? 0.1f : 0.2f;
            if (now - aimSince[seen] < dwell) return;
            if (lastAuto.TryGetValue(seen, out var la) && now - la < 0.5f) return;
            // head or heart
            Anatomy.Organs(seen, organs);
            Vector3 best = default; float bestAng = 999f; string name = null;
            foreach (var org in organs)
            {
                if (org.name != "Brain" && org.name != "Heart") continue;
                float ang = Vector3.Angle(d, org.pos - o);
                if (ang < bestAng) { bestAng = ang; best = org.pos; name = org.name; }
            }
            if (name == null) return;
            if (!Core.Spend(DeadeyeScript.MarkCost)) { aimSince[seen] = now + 1f; return; }
            var part = NearestPart(seen, best);
            if (part == null) return;
            lastAuto[seen] = now; aimSince[seen] = now;
            var sp = new Spot { c = seen, part = part, on = part.transform, local = part.transform.InverseTransformPoint(best), order = paints.Count, paintedAt = now };
            paints.Add(sp);
            Sfx.Play2D("DE_Paint", 1f, 1f + 0.04f * sp.order);
            if (hand != null && hand.playerHand != null && hand.playerHand.controlHand != null) hand.playerHand.controlHand.HapticShort(0.45f);
            if (lastAuto.Count > 64) { lastAuto.Clear(); aimSince.Clear(); }
        }

        // the golem's crystals: aim at one and it's marked like an enemy
        static Transform golemAim; static float golemSince, golemLast;
        static void AutoMarkGolem(Player pl, float now)
        {
            Transform best = null; Vector3 bo = default; float bestAng = 3f;
            foreach (var h in new[] { pl.creature.handRight, pl.creature.handLeft })
            {
                var it = h != null && h.grabbedHandle != null ? h.grabbedHandle.item : null;
                if (it == null) continue;
                AimOf(h, out var o, out var d);
                foreach (var t in Extras.GolemSpots)
                {
                    if (t == null) continue;
                    float ang = Vector3.Angle(d, t.position - o);
                    if (ang < bestAng) { bestAng = ang; best = t; bo = o; }
                }
            }
            if (best != golemAim) { golemAim = best; golemSince = now; }
            if (best == null || now - golemSince < 0.2f || now - golemLast < 0.5f || paints.Count >= MaxPaints) return;
            if (!Core.Spend(DeadeyeScript.MarkCost)) { golemSince = now + 1f; return; }
            golemLast = now; golemSince = now;
            paints.Add(new Spot { c = null, part = null, on = best, local = Vector3.zero, order = paints.Count, paintedAt = now });
            Sfx.Play2D("DE_Paint", 1f, 1f);
        }

        // ------------------------------------------------------------------ in Deadeye your gun fires faster: a trigger pull the gun itself
        // doesn't answer (still cycling) is answered by Deadeye with the gun's own bullet - quicker the further you are.
        static readonly Dictionary<Item, float> rapidAt = new Dictionary<Item, float>(), lastRapid = new Dictionary<Item, float>();
        static readonly List<Item> rapidDone = new List<Item>();
        static void TickRapid(float now)
        {
            if (rapidAt.Count == 0) return;
            rapidDone.Clear();
            foreach (var kv in rapidAt)
            {
                var gun = kv.Key;
                if (gun == null || !On) { rapidDone.Add(gun); continue; }
                if (now - kv.Value < 0.07f) continue;                                   // give the gun's own bullet a moment
                rapidDone.Add(gun);
                if (Guns.CaughtSince(gun, kv.Value)) continue;                         // it fired by itself
                if (lastRapid.TryGetValue(gun, out var lr) && now - lr < DeadeyeScript.ShotInterval) continue;
                if (gun.mainHandler == null) continue;
                if (!Guns.Ammo.Take(gun)) continue;                                  // no extra round: an empty gun stays empty
                lastRapid[gun] = now;
                FireReal(gun, NextMarkFor(gun));
            }
            foreach (var g in rapidDone) rapidAt.Remove(g);
        }

        static Spot NextMarkFor(Item gun)
        {
            Guns.Barrel(gun, out var o, out var d);
            return NextMark(o, d);
        }

        /// One real bullet (or a shotgun's spread) from this gun's muzzle: to a mark, or straight down the barrel.
        static void FireReal(Item gun, Spot s)
        {
            string id = Guns.BulletId(gun);
            var data = id != null ? Catalog.GetData<ItemData>(id, false) : null;
            if (data == null) return;
            Guns.Barrel(gun, out var muzzle, out var bdir);
            var cam = Player.local != null && Player.local.head != null ? Player.local.head.transform.position : muzzle;
            if (s != null) { Locate(s, cam); if (!s.valid) s = null; }
            Vector3 dir = s != null ? (s.anchor - muzzle).normalized : bdir;
            float speed = Guns.Speed(gun);
            int count = Guns.Pellets(gun) ? 6 : 1;
            if (s != null) s.homing = gun;
            for (int i = 0; i < count; i++)
            {
                var jitter = count > 1 ? Random.insideUnitSphere * 0.03f : Vector3.zero;
                DeadeyeScript.Guard("rapid.spawn", () => data.SpawnAsync(b =>
                {
                    if (b == null || b.physicBody == null) { if (s != null && s.homing == gun) s.homing = null; return; }
                    claimed[b] = Time.unscaledTime;
                    Guns.Ours(b);
                    if (s != null && !s.consumed) { if (s.homing == gun) s.homing = null; Steer(b, s, speed, count > 1); }
                    else if (b.physicBody.rigidBody != null) b.physicBody.rigidBody.velocity = (dir + Random.insideUnitSphere * (count > 1 ? 0.04f : 0f)).normalized * speed;
                }, muzzle + dir * 0.12f + jitter, Quaternion.LookRotation(dir)));
            }
            Sfx.PlayAt(Guns.ShotSound(gun), muzzle, 1f);
            DeadeyeScript.Haptic(0.7f);
        }

        // ------------------------------------------------------------------ what a Deadeye-guided hit does at a point
        static void Strike(Creature c, RagdollPart part, Vector3 point, Vector3 dir, bool gun)
        {
            var h = Anatomy.Classify(c, part, point);
            float frac = h.frac;
            var ds = new DamageStruct { damageType = DamageType.Pierce, damage = Mathf.Max(c.maxHealth * frac, 20f * frac), pushLevel = 0, hitRagdollPart = part };
            var ci = new CollisionInstance { damageStruct = ds, contactPoint = point, contactNormal = -dir, impactVelocity = dir * 3f };
            DeadeyeScript.Guard("fan", () => DeadeyeScript.ApplyDamage(c, ci));
            Guns.Calm(c, 3f);
            Effects(c, part, dir);
        }

        static void Effects(Creature c, RagdollPart part, Vector3 dir)
        {
            if (Anatomy.IsLeg(part.type)) DeadeyeScript.Guard("knee", () => c.ForceStagger(dir, BrainModuleHitReaction.PushBehaviour.Effect.Destabilize, part.type));
            else { var hh = Anatomy.HandFor(c, part.type); if (Armed(hh)) DeadeyeScript.Guard("disarm", () => hh.UnGrab(false)); }
        }

        // ------------------------------------------------------------------ fanning: holding a gun, one trigger pull covers every mark
        // Your real bullets take their marks first (they fly to them); Deadeye shoots only the marks left.
        static readonly Queue<Spot> fan = new Queue<Spot>();
        static float nextFan, fanAt = -1f; static Item fanGun;

        internal static void GunTrigger(Item gun)
        {
            if (On && DeadeyeScript.Level >= 1) { rapidAt[gun] = Time.unscaledTime; Core.Use(DeadeyeScript.ShotCost); }      // every shot in Deadeye costs core
            if (!On || DeadeyeScript.Level < 1 || fan.Count > 0 || fanAt > 0f) return;
            if (NextMarkFor(gun) == null) return;                                // just aiming and shooting: no fan, no tracking
            fanGun = gun;
            fanAt = Time.unscaledTime + 0.15f;
        }

        static void TickFan(Player pl, Transform cam)
        {
            if (fanAt > 0f && Time.unscaledTime >= fanAt)
            {
                fanAt = -1f;
                bool real = Guns.BulletId(fanGun) != null;
                // the bullet you fired took its mark already; the gun fires one real bullet for every mark left (ray guns: a hit per mark)
                foreach (var m in paints) if (!m.consumed && m.homing == null && (real || (m.c != null && !m.c.isKilled))) fan.Enqueue(m);
                nextFan = Time.unscaledTime;
            }
            if (fan.Count == 0 || Time.unscaledTime < nextFan) return;
            nextFan = Time.unscaledTime + (DeadeyeScript.OneMan ? 0.05f : 0.09f);
            var s = fan.Dequeue();
            if (s.consumed || s.homing != null || fanGun == null) return;
            if (Guns.BulletId(fanGun) != null && !Guns.Ammo.Take(fanGun)) { fan.Clear(); Sfx.PlayAt("DE_Paint", s.anchor, 0.4f); return; }   // out of rounds: the rest of the marks wait
            Locate(s, cam.position); if (!s.valid) return;
            Guns.Barrel(fanGun, out var muzzle, out _);
            Vector3 dir = (s.anchor - muzzle).normalized;
            string id = Guns.BulletId(fanGun);
            var data = id != null ? Catalog.GetData<ItemData>(id, false) : null;
            if (data != null)
            {
                float speed = Guns.Speed(fanGun);
                var gun = fanGun;
                s.homing = gun;                                                      // reserved until the bullet exists
                int count = Guns.Pellets(gun) ? 6 : 1;
                for (int i = 0; i < count; i++)
                {
                    var jitter = count > 1 ? Random.insideUnitSphere * 0.03f : Vector3.zero;
                    DeadeyeScript.Guard("fan.spawn", () => data.SpawnAsync(b =>
                    {
                        if (b == null || b.physicBody == null) { if (s.homing == gun) s.homing = null; return; }
                        claimed[b] = Time.unscaledTime;
                        if (s.consumed) return;
                        if (s.homing == gun) s.homing = null;
                        Steer(b, s, speed, count > 1);
                    }, muzzle + dir * 0.12f + jitter, Quaternion.LookRotation(dir)));
                }
                Sfx.PlayAt(Guns.ShotSound(fanGun), muzzle, 1f);
                DeadeyeScript.Haptic(0.8f);
                return;
            }
            Strike(s.c, s.part, s.anchor, dir, true);
            Visuals.StreakLine(muzzle, s.anchor, new Color(1f, 0.85f, 0.6f));
            Visuals.Impact(s.shown, DeadeyeScript.MarkColor(), Visuals.SizeAt(Vector3.Distance(cam.position, s.shown)) * 0.9f, 0.7f, cam.position - s.shown);
            Sfx.PlayAt(Guns.ShotSound(fanGun), muzzle, 1f);
            Sfx.PlayAt("DE_Strike", s.anchor, 1f);
            DeadeyeScript.Haptic(0.8f);
            Drop(s);
        }

        // ------------------------------------------------------------------ drawing the X's (small: it marks a point, not a zone)
        internal static void Late()
        {
            var pl = Player.local; if (pl == null || pl.head == null || pl.head.cam == null) return;
            var cam = pl.head.cam.transform; float now = Time.unscaledTime;
            bool show = On || Lingering;
            var pc = DeadeyeScript.MarkColor();
            for (int i = paints.Count - 1; i >= 0; i--)
            {
                var s = paints[i];
                Locate(s, cam.position);
                if (!s.valid) { Drop(s); continue; }
                if (!show || s.consumed) { Hide(s); continue; }
                if (s.x == null) s.x = Visuals.Get(true);
                float u = Mathf.Clamp01((now - s.paintedAt) / 0.14f);
                var c = pc; c.a = On ? 1f : Mathf.Clamp01((lingerUntil - now) / 1f) * 0.9f + 0.1f;
                float size = Mathf.Clamp(0.03f + Vector3.Distance(cam.position, s.shown) * 0.013f, 0.034f, 0.4f);   // bigger marks
                Visuals.Place(s.x, s.shown, size * Mathf.Lerp(2.2f, 1f, u), c, cam, Mathf.Lerp(-35f, 0f, u));
            }
            Visuals.TickEffects(cam);
        }

        // ------------------------------------------------------------------ criticals (Marked): a hit on a vital point or a limb while in Deadeye
        internal static void DeadHit(Creature c, RagdollPart part, Vector3 contact, bool gun)
        {
            var h = Anatomy.Classify(c, part, contact);
            int marked = 0; bool precise = false;
            for (int i = paints.Count - 1; i >= 0; i--)
            {
                var s = paints[i]; if (s.c != c || s.on == null) continue;
                float dd = Vector3.Distance(s.on.TransformPoint(s.local), contact);
                if (dd < 0.25f) { if (s.manual && dd < 0.08f) precise = true; Drop(s); marked++; }   // precise: right on a hand-placed mark
            }
            if (marked == 0 && !gun) return;
            Vector3 dir = Player.local != null && Player.local.head != null ? (contact - Player.local.head.transform.position).normalized : Vector3.forward;
            DeadeyeScript.Guard("dismember", () => Dismember.OnMarkedHit(c, part, contact, dir, h.name, gun, precise, marked > 0));
        }

        internal static void Crit(Creature c, RagdollPart part, Vector3 contact, float dmg, bool gun)
        {
            var h = Anatomy.Classify(c, part, contact);
            // the mark you hit is done
            int marked = 0; bool precise = false;
            for (int i = paints.Count - 1; i >= 0; i--)
            {
                var s = paints[i]; if (s.c != c || s.on == null) continue;
                float dd = Vector3.Distance(s.on.TransformPoint(s.local), contact);
                if (dd < 0.25f) { if (s.manual && dd < 0.08f) precise = true; Drop(s); marked++; }   // precise: right on a hand-placed mark
            }
            Vector3 dir = Player.local != null && Player.local.head != null ? (contact - Player.local.head.transform.position).normalized : Vector3.forward;
            if (marked > 0) DeadeyeScript.Guard("dismember", () => Dismember.OnMarkedHit(c, part, contact, dir, h.name, gun, precise));
            if (marked > 0 && DeadeyeScript.Level >= 2) Chain.Hit();
            else if (gun) DeadeyeScript.Guard("dismember", () => Dismember.OnMarkedHit(c, part, contact, dir, h.name, gun, false, false));   // unmarked gun hits in Deadeye can still take a limb
            if (marked > 0) DeadeyeScript.Guard("wound", () => Dismember.Wound(c, part, contact, h.grade >= Anatomy.Grade.Critical));
            if (h.grade == Anatomy.Grade.None) return;
            if (DeadeyeScript.Level == 1 && !(h.name == "Head" || h.name == "Heart" || h.name == "Eye" || h.name == "Throat")) return;   // tier 1 only knows head and heart
            if (h.grade == Anatomy.Grade.Lethal)                                       // red: a sure kill
            {
                DeadeyeScript.ApplyDamage(c, c.currentHealth + c.maxHealth);
                Visuals.Impact(contact, DeadeyeScript.LethalColor(), 0.1f, 1f, -dir);
            }
            else if (h.grade == Anatomy.Grade.Critical)                                // orange: might kill
            {
                bool dies = Random.value < h.frac * 0.6f;
                DeadeyeScript.ApplyDamage(c, dies ? c.currentHealth + c.maxHealth : Mathf.Max(0f, dmg) * 1.2f + c.maxHealth * 0.35f * h.frac);
                Visuals.Impact(contact, DeadeyeScript.CriticalColor(), 0.09f, 0.8f, -dir);
            }
            else                                                                        // yellow: injures
            {
                DeadeyeScript.ApplyDamage(c, Mathf.Max(0f, dmg) * 0.5f + c.maxHealth * 0.06f);
                Effects(c, part, dir);
                Visuals.Impact(contact, DeadeyeScript.InjuryColor(), 0.08f, 0.55f, -dir);
            }
            Sfx.PlayAt("DE_Crit", contact, 0.9f);
            DeadeyeScript.Haptic(0.35f);
            if (DeadeyeScript.ColdBlood) Core.Add(0.06f);
        }

        // ------------------------------------------------------------------ lock-on: what you throw or shoot goes to the next mark
        static void FindThrows()
        {
            // 0.34: only what you held a moment ago can be a throw - not every item in the level (sandbox has hundreds)
            recent.Clear(); float rn = Time.unscaledTime; foreach (var kv in held) if (kv.Key != null && rn - kv.Value < 1.5f) recent.Add(kv.Key);
            if (recent.Count == 0) return;
            var all = recent;
            bool havePaints = false; foreach (var s in paints) if (!s.consumed && s.homing == null) { havePaints = true; break; }
            var camPos = Player.local != null && Player.local.head != null ? Player.local.head.transform.position : Vector3.zero;
            foreach (var it in all)
            {
                if (it == null || it.mainHandler != null || seen.Contains(it) || it.physicBody == null) continue;
                var lh = it.lastHandler;
                bool thrown = lh != null && lh.creature != null && lh.creature.isPlayer;
                if (!thrown || bulletSpeed.ContainsKey(it)) continue;
                Vector3 v = it.physicBody.velocity;
                if (v.sqrMagnitude < 9f) continue;
                seen.Add(it);
                if (thrown && Time.unscaledTime - lastSeenHeld(it) > 1.5f) continue;
                if (!havePaints) { if (thrown && On) it.physicBody.velocity = v * DeadeyeScript.ThrowSpeedUp; continue; }
                Spot best = null; float bestAng = 25f;                               // only a mark you threw toward
                foreach (var s in paints)
                {
                    if (s.consumed || s.homing != null) continue;
                    Locate(s, camPos); if (!s.valid) continue;
                    float a = Vector3.Angle(v, s.anchor - it.transform.position);
                    if (a < bestAng) { bestAng = a; best = s; }
                }
                if (best == null) continue;
                best.homing = it; homing[it] = best; homingSince[it] = Time.unscaledTime;
                havePaints = false; foreach (var s in paints) if (!s.consumed && s.homing == null) { havePaints = true; break; }
            }
            if (seen.Count > 256) seen.Clear();
        }

        static readonly List<Item> done = new List<Item>();
        static readonly Dictionary<Item, float> bulletSpeed = new Dictionary<Item, float>();
        static readonly Dictionary<Item, float> claimed = new Dictionary<Item, float>();   // pooled bullets come back: remember when, not just which
        static readonly List<Item> shotDone = new List<Item>();

        /// Right after you pull the trigger, find the bullet your gun just spawned and give it a mark. Runs every physics step,
        /// so the bullet is steered before it has gone anywhere.
        static readonly Dictionary<Item, Spot> pullMark = new Dictionary<Item, Spot>();
        static void CatchBullets()
        {
            if (Guns.shotAt.Count == 0) { pullMark.Clear(); return; }
            float now = Time.unscaledTime;
            shotDone.Clear();
            var all = Item.allActive;
            foreach (var kv in Guns.shotAt)
            {
                var gun = kv.Key;
                if (gun == null || now - kv.Value > 0.4f) { shotDone.Add(gun); continue; }
                if (all == null || !(On || Lingering) || DeadeyeScript.Level < 1) continue;
                Guns.Barrel(gun, out var muzzle, out var bdir);
                string id = Guns.BulletId(gun);
                bool spread = Guns.Pellets(gun);
                int caught = 0;
                foreach (var it in all)
                {
                    if (it == null || it == gun || it.mainHandler != null || it.physicBody == null || homing.ContainsKey(it) || it.data == null) continue;
                    if (claimed.TryGetValue(it, out var ct) && now - ct < 1f) continue;
                    if (id != null) { if (it.data.id != id) continue; }
                    else
                    {
                        string n = (it.data.id ?? "").ToLowerInvariant();
                        if (n.Contains("casing") || n.Contains("shell")) continue;
                        if (it.physicBody.velocity.sqrMagnitude < 225f) continue;
                    }
                    if (Vector3.Distance(it.transform.position, muzzle) > 2.5f) continue;
                    claimed[it] = now;
                    Guns.NoteCaught(gun);                                                  // the gun fired by itself (rapid fire stays out of it)
                    var bullet = it; DeadeyeScript.Guard("imbue.bullet", () => GunImbue.OnBullet(gun, bullet));   // a spell on the gun rides the bullet
                    if (!pullMark.TryGetValue(gun, out var s) || s == null || s.consumed)
                    {
                        s = NextMark(it.transform.position, bdir);
                        if (s == null) continue;
                        pullMark[gun] = s;
                    }
                    float sp = Mathf.Max(it.physicBody.velocity.magnitude, 60f);
                    Guns.Learn(gun, it, it.physicBody.velocity.magnitude);
                    Guns.NoteCaught(gun);
                    Steer(it, s, Mathf.Max(sp, Guns.Speed(gun)), spread);
                    caught++;
                    if (!spread) break;
                }
                if (caught > 0 && !spread) shotDone.Add(gun);
            }
            foreach (var g in shotDone) { Guns.shotAt.Remove(g); pullMark.Remove(g); }
            if (claimed.Count > 256) claimed.Clear();
        }

        static Spot NextMark(Vector3 from, Vector3 dir)
        {
            var camPos = Player.local != null && Player.local.head != null ? Player.local.head.transform.position : from;
            Spot best = null; float bestAng = 15f;
            foreach (var s in paints)
            {
                if (s.consumed || s.homing != null) continue;
                Locate(s, camPos); if (!s.valid) continue;
                float a = Vector3.Angle(dir, s.anchor - from);
                if (a < bestAng) { bestAng = a; best = s; }
            }
            return best;
        }

        static void Steer(Item b, Spot s, float speed, bool shared = false)
        {
            if (!shared || s.homing == null) s.homing = b;
            homing[b] = s; homingSince[b] = Time.unscaledTime; bulletSpeed[b] = speed;
            Guns.Ours(b);
            var rb = b.physicBody.rigidBody;
            if (rb != null) { Vector3 dir = (s.anchor - rb.worldCenterOfMass).normalized; rb.velocity = dir * speed; }
        }

        internal static void Fixed()
        {
            CatchBullets();
            if (homing.Count == 0) return;
            done.Clear();
            float dt = Time.fixedDeltaTime;
            foreach (var kv in homing)
            {
                var it = kv.Key; var s = kv.Value;
                if (it == null || s == null || s.consumed) { if (s != null) s.homing = null; done.Add(it); continue; }
                Locate(s, it.transform.position);
                bool timeout = Time.unscaledTime - homingSince[it] > 4f;
                bool isBullet = bulletSpeed.TryGetValue(it, out float bs);
                if (!s.valid || it.mainHandler != null || timeout || (Time.unscaledTime - homingSince[it] > 0.25f && it.physicBody.velocity.sqrMagnitude < (isBullet ? 25f : 2f)))
                {
                    if (s.valid && !timeout && Vector3.Distance(it.transform.position, s.anchor) < 0.8f) Drop(s);
                    else s.homing = null;
                    done.Add(it); continue;
                }
                var rb = it.physicBody.rigidBody; if (rb == null) { done.Add(it); continue; }
                Vector3 to = s.anchor - rb.worldCenterOfMass; float dist = to.magnitude;
                if (dist < 0.03f) continue;
                Vector3 dir = to / dist;
                float cur = rb.velocity.magnitude;
                if (isBullet) rb.velocity = dir * Mathf.Max(bs * 1.35f, 120f);    // a bullet locks onto its mark every physics step, faster than it left the barrel
                else if (cur > 40f) rb.velocity = dir * cur;
                else { float speed = Mathf.Clamp(dist * 7f, 18f, 40f); rb.velocity = Vector3.Lerp(rb.velocity, dir * speed, 0.85f) - Physics.gravity * dt; }   // thrown: pulled hard onto the mark
                if (it.flyDirRef != null) rb.MoveRotation(Quaternion.Slerp(rb.rotation, Quaternion.FromToRotation(it.flyDirRef.forward, dir) * rb.rotation, 0.5f));
            }
            foreach (var it in done) { homing.Remove(it); if (it != null) { homingSince.Remove(it); bulletSpeed.Remove(it); } }
        }
    }
}
