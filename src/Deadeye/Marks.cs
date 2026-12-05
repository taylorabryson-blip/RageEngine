// Deadeye - weak spots, criticals, painting, guided throws/shots and the release.
using System.Collections.Generic;
using ThunderRoad;
using UnityEngine;

namespace Deadeye
{
    internal static class Marks
    {
        internal enum Kind { Head, Throat, Heart, KneeL, KneeR, HandL, HandR }

        sealed class Spot
        {
            public Target tg; public Kind kind; public RagdollPart part;
            public Visuals.Quad dot, x;
            public Vector3 anchor, shown;          // anchor = on the body; shown = pulled toward you so it sits in front of the body
            public bool valid, painted, consumed; public int order; public float hover, paintedAt;
            public Item homing;
        }
        sealed class Target
        {
            public Creature c; public readonly List<Spot> spots = new List<Spot>();
            public RagdollPart head, neck, chest, kneeL, kneeR;
            public bool visible; public float nextLos, lastSeen;
        }

        static readonly Dictionary<Creature, Target> targets = new Dictionary<Creature, Target>();
        static readonly Dictionary<Creature, float> lastPlayerHit = new Dictionary<Creature, float>();
        static readonly List<Spot> paints = new List<Spot>();
        static readonly Dictionary<Item, Spot> homing = new Dictionary<Item, Spot>();
        static readonly Dictionary<Item, float> homingSince = new Dictionary<Item, float>();
        static readonly HashSet<Item> ignored = new HashSet<Item>();
        static float nextScan, nextThrowScan;
        const int MaxPaints = 6, MaxTargets = 10;

        internal static bool Busy => homing.Count > 0 || Visuals.Animating || releasing;
        static bool releasing; static readonly Queue<Spot> queue = new Queue<Spot>(); static float nextStrike, releaseDoneAt;
        internal static bool Releasing => releasing;

        // ------------------------------------------------------------------ bookkeeping
        internal static void NotePlayerHit(Creature c) => lastPlayerHit[c] = Time.unscaledTime;
        internal static bool RecentlyHitByPlayer(Creature c) => lastPlayerHit.TryGetValue(c, out var t) && Time.unscaledTime - t < 3f;

        internal static void Forget(Creature c)
        {
            if (c == null || !targets.TryGetValue(c, out var tg)) return;
            foreach (var s in tg.spots) { HideSpot(s); paints.Remove(s); }
            targets.Remove(c);
        }

        static void HideSpot(Spot s)
        {
            if (s.dot != null) { Visuals.Put(s.dot); s.dot = null; }
            if (s.x != null) { Visuals.Put(s.x); s.x = null; }
        }

        internal static void OnBegin()
        {
            paints.Clear(); queue.Clear(); releasing = false; nextScan = 0f;
        }

        internal static void OnEnd()
        {
            foreach (var tg in targets.Values) foreach (var s in tg.spots) HideSpot(s);
            targets.Clear(); paints.Clear(); queue.Clear(); releasing = false;
            ignored.Clear();
            // thrown weapons already on their way keep flying to their paint
        }

        internal static void Abort() { queue.Clear(); releasing = false; homing.Clear(); homingSince.Clear(); }

        // ------------------------------------------------------------------ body anchors
        static void FindParts(Target tg)
        {
            var rd = tg.c.ragdoll; if (rd == null || rd.parts == null) return;
            tg.head = rd.headPart;
            foreach (var p in rd.parts)
            {
                if (p == null) continue;
                if (p.type == RagdollPart.Type.Neck) tg.neck = p;
                else if (p.type == RagdollPart.Type.Torso) { if (tg.chest == null || p.transform.position.y > tg.chest.transform.position.y) tg.chest = p; }
                else if (p.type == RagdollPart.Type.LeftLeg && p.parentPart != null && p.parentPart.type == RagdollPart.Type.LeftLeg) tg.kneeL = p;
                else if (p.type == RagdollPart.Type.RightLeg && p.parentPart != null && p.parentPart.type == RagdollPart.Type.RightLeg) tg.kneeR = p;
            }
        }

        static Target Make(Creature c)
        {
            var tg = new Target { c = c };
            FindParts(tg);
            if (tg.head == null) return null;
            void Add(Kind k, RagdollPart p) { if (p != null) tg.spots.Add(new Spot { tg = tg, kind = k, part = p }); }
            Add(Kind.Head, tg.head);
            Add(Kind.Throat, tg.neck != null ? tg.neck : tg.head);
            Add(Kind.Heart, tg.chest);
            Add(Kind.KneeL, tg.kneeL); Add(Kind.KneeR, tg.kneeR);
            Add(Kind.HandL, c.handLeft); Add(Kind.HandR, c.handRight);
            return tg;
        }

        static bool Armed(RagdollHand h) => h != null && h.grabbedHandle != null && h.grabbedHandle.item != null;

        /// Where each weak spot sits on the body right now.
        static void Locate(Spot s, Vector3 camPos)
        {
            var tg = s.tg; var c = tg.c; s.valid = false;
            if (s.part == null || s.part.transform == null) return;
            Vector3 head = tg.head != null ? tg.head.transform.position : s.part.transform.position;
            float pull;
            switch (s.kind)
            {
                case Kind.Head: s.anchor = head + Vector3.up * 0.04f; pull = 0.13f; break;
                case Kind.Throat:
                    s.anchor = tg.neck != null ? Vector3.Lerp(tg.neck.transform.position, head, 0.3f) : head - Vector3.up * 0.12f; pull = 0.08f; break;
                case Kind.Heart:
                    {
                        Vector3 top = tg.neck != null ? tg.neck.transform.position : head - Vector3.up * 0.2f;
                        Vector3 chest = tg.chest.transform.position;
                        s.anchor = Vector3.Lerp(chest, top, 0.25f) - c.transform.right * 0.055f; pull = 0.15f; break;
                    }
                case Kind.KneeL: case Kind.KneeR: s.anchor = s.part.transform.position; pull = 0.08f; break;
                default:
                    {
                        var h = s.kind == Kind.HandL ? c.handLeft : c.handRight;
                        if (!Armed(h) && !s.painted) return;
                        s.anchor = s.part.transform.position; pull = 0.06f; break;
                    }
            }
            Vector3 toCam = camPos - s.anchor; float d = toCam.magnitude;
            s.shown = d > 0.01f ? s.anchor + toCam / d * Mathf.Min(pull, d * 0.5f) : s.anchor;
            s.valid = true;
        }

        static bool KindShown(Kind k, int level)
        {
            if (level < 2) return false;
            if (k == Kind.Head || k == Kind.Throat || k == Kind.Heart) return true;
            return level >= 3;
        }

        // ------------------------------------------------------------------ every frame while Deadeye is on
        internal static void Tick(bool active)
        {
            var pl = Player.local; if (pl == null || pl.creature == null || pl.head == null || pl.head.cam == null) return;
            var cam = pl.head.cam.transform; float now = Time.unscaledTime;
            int level = DeadeyeScript.Level;

            if (active && level >= 2 && now >= nextScan) { nextScan = now + 0.15f; Scan(pl, cam); }
            if (active && level >= 3) Paint(pl, cam);
            if (level >= 3 && (active || releasing) && paints.Count > 0 && now >= nextThrowScan) { nextThrowScan = now + 0.05f; FindThrows(); }
            if (releasing) TickRelease(pl, cam);
        }

        static void Scan(Player pl, Transform cam)
        {
            var all = Creature.allActive; if (all == null) return;
            Vector3 cp = cam.position, fwd = cam.forward;
            int myFaction = pl.creature.factionId;
            // drop the dead and the gone (paints on them go too)
            List<Creature> drop = null;
            foreach (var kv in targets) if (kv.Key == null || kv.Key.isKilled || !kv.Key.gameObject.activeInHierarchy) (drop ??= new List<Creature>()).Add(kv.Key);
            if (drop != null) foreach (var c in drop)
                {
                    var t = targets[c];
                    foreach (var s in t.spots) { HideSpot(s); paints.Remove(s); }
                    targets.Remove(c);
                }

            foreach (var c in all)
            {
                if (c == null || c.isPlayer || c.isKilled || !c.loaded || c.factionId == myFaction) continue;
                if (c.ragdoll == null || c.ragdoll.headPart == null) continue;
                Vector3 hp = c.ragdoll.headPart.transform.position, d = hp - cp;
                float dist = d.magnitude;
                bool inView = dist < 32f && Vector3.Dot(fwd, d / Mathf.Max(0.01f, dist)) > 0.3f;
                targets.TryGetValue(c, out var tg);
                if (tg == null)
                {
                    if (!inView || targets.Count >= MaxTargets) continue;
                    tg = Make(c); if (tg == null) continue;
                    targets[c] = tg; tg.nextLos = 0f;
                }
                if (!inView) { tg.visible = false; continue; }
                if (Time.unscaledTime >= tg.nextLos)
                {
                    tg.nextLos = Time.unscaledTime + 0.2f;
                    tg.visible = LineOfSight(cp + fwd * 0.25f, hp, c, dist);
                    if (tg.visible) tg.lastSeen = Time.unscaledTime;
                }
            }
        }

        static bool LineOfSight(Vector3 from, Vector3 to, Creature c, float dist)
        {
            if (!Physics.Linecast(from, to, out var hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return true;
            if (hit.distance > dist - 0.6f) return true;
            var hc = hit.collider.GetComponentInParent<Creature>();
            if (hc == c) return true;
            if (hc != null && hc.isPlayer) return true;                 // your own arm in the way
            var it = hit.collider.GetComponentInParent<Item>();
            if (it != null && it.mainHandler != null && it.mainHandler.creature != null && it.mainHandler.creature.isPlayer) return true;
            return false;
        }

        // ------------------------------------------------------------------ painting (level III)
        static readonly List<(Vector3 o, Vector3 d, RagdollHand h)> rays = new List<(Vector3, Vector3, RagdollHand)>(2);

        static void AimRays(Player pl, Transform cam)
        {
            rays.Clear();
            if (DeadeyeScript.paintWith == "eyes") { rays.Add((cam.position, cam.forward, pl.creature.handRight)); return; }
            for (int s = 0; s < 2; s++)
            {
                var h = s == 0 ? pl.creature.handRight : pl.creature.handLeft; if (h == null) continue;
                if (h.grabbedHandle != null && h.grabbedHandle.item != null)
                {
                    var it = h.grabbedHandle.item;
                    if (it.flyDirRef != null) { rays.Add((it.flyDirRef.position, it.flyDirRef.forward, h)); continue; }
                }
                rays.Add((h.transform.position, h.PointDir, h));
            }
        }

        static void Paint(Player pl, Transform cam)
        {
            AimRays(pl, cam);
            float dt = Time.unscaledDeltaTime;
            Spot best = null; RagdollHand bestHand = null; float bestScore = float.MaxValue;
            foreach (var tg in targets.Values)
            {
                if (!tg.visible) continue;
                foreach (var s in tg.spots)
                {
                    if (!s.valid || s.painted || !KindShown(s.kind, 3)) continue;
                    foreach (var r in rays)
                    {
                        Vector3 to = s.shown - r.o; float dist = to.magnitude; if (dist < 0.3f) continue;
                        float ang = Vector3.Angle(r.d, to);
                        float tol = Mathf.Max(3.2f, Mathf.Atan2(0.075f, dist) * Mathf.Rad2Deg);
                        if (ang < tol && ang / tol < bestScore) { bestScore = ang / tol; best = s; bestHand = r.h; }
                    }
                }
            }
            foreach (var tg in targets.Values) foreach (var s in tg.spots) if (s != best) s.hover = Mathf.Max(0f, s.hover - dt * 3f);
            if (best == null || paints.Count >= MaxPaints) return;
            best.hover += dt;
            if (best.hover < 0.12f) return;
            best.painted = true; best.order = paints.Count; best.paintedAt = Time.unscaledTime; best.hover = 0f;
            paints.Add(best);
            Core.Spend(0.04f);
            Sfx.Play2D("DE_Paint", 0.75f, 1f + 0.04f * best.order);
            if (bestHand != null && bestHand.playerHand != null && bestHand.playerHand.controlHand != null) bestHand.playerHand.controlHand.HapticShort(0.4f);
        }

        // ------------------------------------------------------------------ drawing (LateUpdate, after the bodies moved)
        internal static void Late()
        {
            var pl = Player.local; if (pl == null || pl.head == null || pl.head.cam == null) return;
            var cam = pl.head.cam.transform; Vector3 cp = cam.position; float now = Time.unscaledTime;
            int level = DeadeyeScript.Level;
            bool on = DeadeyeScript.state == DeadeyeScript.State.Active;
            Color mc = DeadeyeScript.MarkColor(), pc = DeadeyeScript.PaintColor();
            float fade = DeadeyeScript.Intensity;

            foreach (var tg in targets.Values)
            {
                foreach (var s in tg.spots)
                {
                    Locate(s, cp);
                    bool showDot = on && s.valid && tg.visible && !s.painted && KindShown(s.kind, level);
                    bool showX = (on || releasing) && s.valid && s.painted && !s.consumed;
                    float size = Visuals.SizeAt(Vector3.Distance(cp, s.shown));
                    if (showDot)
                    {
                        if (s.dot == null) s.dot = Visuals.Get(false);
                        float pulse = 1f + 0.08f * Mathf.Sin(now * 5f + (int)s.kind);
                        float k = s.kind == Kind.Head ? 1.1f : s.kind == Kind.Heart ? 1f : 0.8f;
                        float hov = Mathf.Clamp01(s.hover / 0.12f);
                        var c = mc; c.a = (0.75f + 0.25f * hov) * fade;
                        Visuals.Place(s.dot, s.shown, size * k * pulse * (1f + 0.5f * hov), c, cam);
                    }
                    else if (s.dot != null) { Visuals.Put(s.dot); s.dot = null; }

                    if (showX)
                    {
                        if (s.x == null) s.x = Visuals.Get(true);
                        float u = Mathf.Clamp01((now - s.paintedAt) / 0.14f);
                        var c = pc; c.a = Mathf.Max(0.35f, fade);
                        Visuals.Place(s.x, s.shown, size * 1.25f * Mathf.Lerp(2.2f, 1f, u), c, cam, Mathf.Lerp(-35f, 0f, u));
                    }
                    else if (s.x != null) { Visuals.Put(s.x); s.x = null; }
                }
            }
            Visuals.TickEffects(cam);
        }

        // ------------------------------------------------------------------ criticals (level II+): hitting a weak spot while in Deadeye
        internal static void TryCrit(Creature c, RagdollPart part, Vector3 contact, float dmg, Item weapon)
        {
            if (c.isKilled || !targets.TryGetValue(c, out var tg)) return;
            var pl = Player.local; if (pl == null || pl.head == null || pl.head.cam == null) return;
            int level = DeadeyeScript.Level;
            Spot hitSpot = null;
            foreach (var s in tg.spots)
            {
                if (!KindShown(s.kind, level) || s.consumed) continue;
                Locate(s, pl.head.cam.transform.position); if (!s.valid) continue;
                bool match;
                switch (s.kind)
                {
                    case Kind.Head: match = part.type == RagdollPart.Type.Head; break;
                    case Kind.Throat: match = part.type == RagdollPart.Type.Neck || (part.type == RagdollPart.Type.Head && Vector3.Distance(contact, s.anchor) < 0.08f); break;
                    case Kind.Heart: match = part.type == RagdollPart.Type.Torso && Vector3.Distance(contact, s.anchor) < 0.17f; break;
                    case Kind.KneeL: case Kind.KneeR: match = (part.type == RagdollPart.Type.LeftLeg || part.type == RagdollPart.Type.RightLeg) && Vector3.Distance(contact, s.anchor) < 0.18f; break;
                    default: match = (part == s.part || part.type == RagdollPart.Type.LeftArm || part.type == RagdollPart.Type.RightArm) && Vector3.Distance(contact, s.anchor) < 0.2f; break;
                }
                if (match) { hitSpot = s; break; }
            }
            if (hitSpot == null) return;

            float pw = DeadeyeScript.StrikePower;
            float mult = hitSpot.kind == Kind.Head ? 1.5f : 1f;                       // extra on top of the hit itself
            float extra = Mathf.Max(0f, dmg) * mult * pw + c.maxHealth * (hitSpot.kind == Kind.Head ? 0.3f : 0.18f) * pw;
            DeadeyeScript.ApplyDamage(c, extra);
            Effect(c, hitSpot, (hitSpot.anchor - pl.head.cam.transform.position).normalized);
            Visuals.Burst(hitSpot.shown, DeadeyeScript.MarkColor(), Visuals.SizeAt(Vector3.Distance(pl.head.cam.transform.position, hitSpot.shown)) * 1.4f, false);
            Sfx.PlayAt("DE_Crit", hitSpot.anchor, 0.9f);
            DeadeyeScript.Haptic(0.35f);
            Core.Add(0.08f);
            if (hitSpot.painted) { hitSpot.consumed = true; paints.Remove(hitSpot); }
        }

        /// What a weak spot does beyond damage: knees drop him, a weapon hand lets go.
        static void Effect(Creature c, Spot s, Vector3 dir)
        {
            if (s.kind == Kind.KneeL || s.kind == Kind.KneeR)
                DeadeyeScript.Guard("knee", () => c.ForceStagger(dir, BrainModuleHitReaction.PushBehaviour.Effect.Destabilize, s.part.type));
            else if (s.kind == Kind.HandL || s.kind == Kind.HandR)
            {
                var h = s.kind == Kind.HandL ? c.handLeft : c.handRight;
                if (Armed(h)) DeadeyeScript.Guard("disarm", () => h.UnGrab(false));
            }
        }

        // ------------------------------------------------------------------ guided throws and shots (level III)
        static void FindThrows()
        {
            var all = Item.allActive; if (all == null) return;
            foreach (var it in all)
            {
                if (it == null || !it.isFlying || it.mainHandler != null || homing.ContainsKey(it) || ignored.Contains(it)) continue;
                var lh = it.lastHandler;
                if (lh == null || lh.creature == null || !lh.creature.isPlayer || it.physicBody == null) continue;
                Vector3 v = it.physicBody.velocity; if (v.sqrMagnitude < 16f) continue;
                Spot best = null; float bestAng = 50f;
                foreach (var s in paints)
                {
                    if (s.consumed || s.homing != null || !s.valid) continue;
                    float a = Vector3.Angle(v, s.anchor - it.transform.position);
                    if (a < bestAng) { bestAng = a; best = s; }
                }
                if (best == null) { ignored.Add(it); continue; }
                best.homing = it; homing[it] = best; homingSince[it] = Time.unscaledTime;
            }
        }

        static readonly List<Item> done = new List<Item>();
        internal static void Fixed()
        {
            if (homing.Count == 0) return;
            done.Clear();
            float dt = Time.fixedDeltaTime;
            foreach (var kv in homing)
            {
                var it = kv.Key; var s = kv.Value;
                if (it == null || s == null || s.tg.c == null || s.consumed) { done.Add(it); continue; }
                bool timeout = Time.unscaledTime - homingSince[it] > 4f;
                if (!it.isFlying || it.mainHandler != null || timeout)
                {
                    if (!timeout && it.physicBody != null && Vector3.Distance(it.transform.position, s.anchor) < 0.7f)
                    { s.consumed = true; paints.Remove(s); }
                    else s.homing = null;
                    done.Add(it); continue;
                }
                var rb = it.physicBody.rigidBody; if (rb == null) { done.Add(it); continue; }
                Vector3 v = rb.velocity; float speed = Mathf.Max(v.magnitude, 12f);
                Vector3 want = (s.anchor - rb.worldCenterOfMass).normalized;
                Vector3 dir = Vector3.RotateTowards(v.normalized, want, 14f * dt, 0f);
                rb.velocity = dir * speed;
                if (it.flyDirRef != null) rb.MoveRotation(Quaternion.FromToRotation(it.flyDirRef.forward, dir) * rb.rotation);
            }
            foreach (var it in done) { homing.Remove(it); if (it != null) homingSince.Remove(it); }
        }

        // ------------------------------------------------------------------ the release: every paint left gets hit
        internal static void BeginRelease()
        {
            queue.Clear();
            if (DeadeyeScript.Level >= 3 && DeadeyeScript.release == "all")
                foreach (var s in paints) if (!s.consumed && s.homing == null) queue.Enqueue(s);
            releasing = queue.Count > 0 || homing.Count > 0;
            nextStrike = Time.unscaledTime + 0.06f;
            releaseDoneAt = Time.unscaledTime + 0.3f;
        }

        static void TickRelease(Player pl, Transform cam)
        {
            float now = Time.unscaledTime;
            if (queue.Count > 0)
            {
                if (now < nextStrike) return;
                nextStrike = now + 0.085f;
                var s = queue.Dequeue();
                Strike(pl, cam, s);
                releaseDoneAt = now + (queue.Count > 0 ? 1f : 0.3f);
                return;
            }
            // wait (briefly) for guided weapons still in the air
            if (homing.Count > 0 && now < releaseDoneAt + 1.2f) return;
            if (now >= releaseDoneAt) releasing = false;
        }

        static DamageType StrikeType(Player pl, Kind k)
        {
            bool ranged = false, melee = false;
            foreach (var h in new[] { pl.creature.handRight, pl.creature.handLeft })
            {
                if (!Armed(h)) continue;
                var it = h.grabbedHandle.item; melee = true;
                var ai = it.data != null ? it.data.moduleAI : null;
                if (ai != null)
                {
                    var wc = ai.primaryClass;
                    if (wc == ItemModuleAI.WeaponClass.Bow || wc == ItemModuleAI.WeaponClass.Arrow || wc == ItemModuleAI.WeaponClass.Crossbow ||
                        wc == ItemModuleAI.WeaponClass.Bolt || wc == ItemModuleAI.WeaponClass.Firearm || wc == ItemModuleAI.WeaponClass.Throwable) ranged = true;
                }
            }
            if (ranged) return DamageType.Pierce;
            if (melee) return k == Kind.Throat || k == Kind.HandL || k == Kind.HandR ? DamageType.Slash : k == Kind.KneeL || k == Kind.KneeR ? DamageType.Blunt : DamageType.Pierce;
            return DamageType.Blunt;
        }

        static void Strike(Player pl, Transform cam, Spot s)
        {
            var c = s.tg.c;
            if (c == null || c.isKilled || s.consumed) return;
            Locate(s, cam.position); if (!s.valid) return;
            s.consumed = true;
            Vector3 dir = (s.anchor - cam.position).normalized;
            float frac;
            switch (s.kind)
            {
                case Kind.Head: frac = 1.0f; break;
                case Kind.Heart: frac = 0.85f; break;
                case Kind.Throat: frac = 0.7f; break;
                case Kind.KneeL: case Kind.KneeR: frac = 0.22f; break;
                default: frac = 0.08f; break;
            }
            float pw = DeadeyeScript.StrikePower;
            float amount = Mathf.Max(c.maxHealth * frac * pw, 18f * frac * pw);
            var ds = new DamageStruct { damageType = StrikeType(pl, s.kind), damage = amount, pushLevel = s.kind == Kind.KneeL || s.kind == Kind.KneeR ? 2 : 0, hitRagdollPart = s.part };
            var ci = new CollisionInstance { damageStruct = ds, contactPoint = s.anchor, contactNormal = -dir, impactVelocity = dir * (2f + 6f * frac) };
            DeadeyeScript.Guard("strike", () => DeadeyeScript.ApplyDamage(c, ci));
            DeadeyeScript.Guard("strike.push", () => { if (s.part.physicBody != null) s.part.physicBody.AddForce(dir * (1.5f + 2.5f * frac), ForceMode.VelocityChange); });
            Effect(c, s, dir);

            var from = pl.creature.handRight != null ? pl.creature.handRight.transform.position : cam.position - cam.up * 0.3f;
            Visuals.StreakLine(from, s.anchor, DeadeyeScript.PaintColor());
            Visuals.Burst(s.shown, DeadeyeScript.PaintColor(), Visuals.SizeAt(Vector3.Distance(cam.position, s.shown)) * 1.5f, true);
            Sfx.PlayAt("DE_Strike", s.anchor, 1f);
            Sfx.Play2D("DE_Whoosh", 0.35f, 1.1f);
            DeadeyeScript.Haptic(0.6f);
            paints.Remove(s);
        }
    }
}
