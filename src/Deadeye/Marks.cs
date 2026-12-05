// Deadeye - weak spots (glowing patches on the body), criticals, painting, lock-on throws, gun shots and the release.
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
            public Visuals.Quad glow, x;
            public Vector3 anchor, shown, up;      // anchor = on the body; shown = pulled toward you onto the body's surface
            public bool valid, painted, consumed; public int order; public float hover, paintedAt, hitFlash;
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

        static Vector2 PatchSize(Kind k)
        {
            switch (k)
            {
                case Kind.Head: return new Vector2(0.27f, 0.31f);
                case Kind.Throat: return new Vector2(0.15f, 0.085f);
                case Kind.Heart: return new Vector2(0.2f, 0.21f);
                default: return new Vector2(0.15f, 0.15f);
            }
        }
        static float Radius(Kind k) => k == Kind.Head ? 0.14f : k == Kind.Heart ? 0.12f : k == Kind.Throat ? 0.08f : 0.09f;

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
            if (s.glow != null) { Visuals.Put(s.glow); s.glow = null; }
            if (s.x != null) { Visuals.Put(s.x); s.x = null; }
        }

        internal static void OnBegin() { paints.Clear(); queue.Clear(); releasing = false; nextScan = 0f; }

        internal static void OnEnd()
        {
            foreach (var tg in targets.Values) foreach (var s in tg.spots) HideSpot(s);
            targets.Clear(); paints.Clear(); queue.Clear(); releasing = false;
            ignored.Clear();
            HideAim();
        }

        internal static void Abort() { queue.Clear(); releasing = false; homing.Clear(); homingSince.Clear(); HideAim(); }

        static void HideAim()
        {
            Visuals.AimLine(0, false, default, default, default); Visuals.AimLine(1, false, default, default, default);
            if (reticle != null) { Visuals.Put(reticle); reticle = null; }
        }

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

        static void Locate(Spot s, Vector3 camPos)
        {
            var tg = s.tg; var c = tg.c; s.valid = false;
            if (c == null || s.part == null || s.part.transform == null) return;
            Vector3 head = tg.head != null ? tg.head.transform.position : s.part.transform.position;
            Vector3 chestP = tg.chest != null ? tg.chest.transform.position : head - Vector3.up * 0.45f;
            Vector3 bodyUp = head - chestP; bodyUp = bodyUp.sqrMagnitude > 1e-4f ? bodyUp.normalized : Vector3.up;
            s.up = bodyUp;
            float pull;
            switch (s.kind)
            {
                case Kind.Head: s.anchor = head + bodyUp * 0.03f; pull = 0.1f; break;
                case Kind.Throat:
                    s.anchor = tg.neck != null ? Vector3.Lerp(tg.neck.transform.position, head, 0.3f) : head - bodyUp * 0.12f; pull = 0.07f; break;
                case Kind.Heart:
                    {
                        Vector3 top = tg.neck != null ? tg.neck.transform.position : head - bodyUp * 0.2f;
                        s.anchor = Vector3.Lerp(chestP, top, 0.25f) - c.transform.right * 0.055f; pull = 0.12f; break;
                    }
                case Kind.KneeL: case Kind.KneeR:
                    s.anchor = s.part.transform.position; pull = 0.07f;
                    if (s.part.parentPart != null) s.up = (s.part.parentPart.transform.position - s.anchor).normalized;
                    break;
                default:
                    {
                        var h = s.kind == Kind.HandL ? c.handLeft : c.handRight;
                        if (!Armed(h) && !s.painted) return;
                        s.anchor = s.part.transform.position; pull = 0.05f; break;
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
            if (active && level >= 3) Paint(pl, cam); else HideAim();
            if (level >= 3 && (active || releasing) && paints.Count > 0 && now >= nextThrowScan) { nextThrowScan = now + 0.04f; FindThrows(); }
            if (releasing) TickRelease(pl, cam);
        }

        static void Scan(Player pl, Transform cam)
        {
            var all = Creature.allActive; if (all == null) return;
            Vector3 cp = cam.position, fwd = cam.forward;
            int myFaction = pl.creature.factionId;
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
                bool inView = dist < 40f && Vector3.Dot(fwd, d / Mathf.Max(0.01f, dist)) > 0.25f;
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
            if (hc != null && hc.isPlayer) return true;
            var it = hit.collider.GetComponentInParent<Item>();
            if (it != null && it.mainHandler != null && it.mainHandler.creature != null && it.mainHandler.creature.isPlayer) return true;
            return false;
        }

        // ------------------------------------------------------------------ painting (level III)
        // Hold the spell/use button with anything in your hand and sweep it over the glowing spots: each one you cross gets an X.
        // (A gun's trigger fires it, so with a gun you paint just by aiming at a spot for a moment.)
        struct Ray { public Vector3 o, d; public RagdollHand h; public int i; public bool held, gun; }
        static readonly List<Ray> rays = new List<Ray>(2);
        static Spot locked; static Visuals.Quad reticle;

        static bool Held(RagdollHand h)
        {
            if (h == null || h.playerHand == null || h.playerHand.controlHand == null) return false;
            var ch = h.playerHand.controlHand;
            return ch.usePressed || ch.castPressed;
        }

        static void AimRays(Player pl, Transform cam)
        {
            rays.Clear();
            bool hold = DeadeyeScript.paintMode == "hold";
            if (DeadeyeScript.paintWith == "eyes")
            {
                bool any = Held(pl.creature.handRight) || Held(pl.creature.handLeft);
                rays.Add(new Ray { o = cam.position, d = cam.forward, h = pl.creature.handRight, i = -1, held = !hold || any });
                return;
            }
            for (int s = 0; s < 2; s++)
            {
                var h = s == 0 ? pl.creature.handRight : pl.creature.handLeft; if (h == null) continue;
                var r = new Ray { h = h, i = s, held = !hold || Held(h) };
                var it = h.grabbedHandle != null ? h.grabbedHandle.item : null;
                if (it != null && Guns.IsGun(it)) { Guns.Barrel(it, out r.o, out r.d); r.gun = true; r.held = true; }
                else if (it != null && it.flyDirRef != null) { r.o = it.flyDirRef.position; r.d = it.flyDirRef.forward; }
                else { r.o = h.transform.position; r.d = h.PointDir; }
                rays.Add(r);
            }
        }

        /// How far (degrees) the ray misses the spot's whole glowing area. 0 = it's on it.
        static float Miss(Vector3 o, Vector3 d, Spot s)
        {
            Vector3 to = s.anchor - o; float dist = to.magnitude;
            if (dist < 0.3f) return 999f;
            return Mathf.Max(0f, Vector3.Angle(d, to) - Mathf.Atan2(Radius(s.kind), dist) * Mathf.Rad2Deg);
        }

        static void Paint(Player pl, Transform cam)
        {
            AimRays(pl, cam);
            float dt = Time.unscaledDeltaTime, help = DeadeyeScript.AimHelp;
            Spot best = null; Ray bestRay = default; float bestMiss = float.MaxValue;
            foreach (var tg in targets.Values)
            {
                if (!tg.visible) continue;
                foreach (var s in tg.spots)
                {
                    if (!s.valid || s.painted || s.consumed || !KindShown(s.kind, 3)) continue;
                    foreach (var r in rays)
                    {
                        float m = Miss(r.o, r.d, s);
                        float allow = s == locked ? help * 1.8f : help;          // sticky: once you're on it, it holds
                        if (m <= allow && m < bestMiss - (s == locked ? 0f : 0.5f)) { bestMiss = m; best = s; bestRay = r; }
                    }
                }
            }
            // faint aim lines from what you're holding
            if (DeadeyeScript.paintWith != "eyes" && DeadeyeScript.aimLines)
            {
                var lc = DeadeyeScript.PaintColor(); bool u0 = false, u1 = false;
                foreach (var r in rays)
                {
                    if (r.i < 0) continue;
                    lc.a = r.held ? 0.55f : 0.25f;
                    Visuals.AimLine(r.i, true, r.o, r.o + r.d * 2.4f, lc);
                    if (r.i == 0) u0 = true; else u1 = true;
                }
                if (!u0) Visuals.AimLine(0, false, default, default, default);
                if (!u1) Visuals.AimLine(1, false, default, default, default);
            }
            else { Visuals.AimLine(0, false, default, default, default); Visuals.AimLine(1, false, default, default, default); }

            foreach (var tg in targets.Values) foreach (var s in tg.spots) if (s != best) s.hover = Mathf.Max(0f, s.hover - dt * 4f);
            locked = best;
            if (best == null || paints.Count >= MaxPaints) { if (reticle != null) { Visuals.Put(reticle); reticle = null; } return; }

            // a ring on the spot you're aiming at - it closes in while you hold
            float dwell = bestRay.gun || DeadeyeScript.paintMode != "hold" ? 0.12f : 0.03f;
            if (bestRay.held) best.hover += dt;
            if (reticle == null) reticle = Visuals.Get(3);
            float u = Mathf.Clamp01(best.hover / dwell);
            var pc = DeadeyeScript.PaintColor(); pc.a = bestRay.held ? 0.95f : 0.5f;
            Visuals.Place(reticle, best.shown, Visuals.SizeAt(Vector3.Distance(cam.position, best.shown)) * Mathf.Lerp(2.4f, 1.3f, u), pc, cam);

            if (best.hover < dwell) return;
            best.painted = true; best.order = paints.Count; best.paintedAt = Time.unscaledTime; best.hover = 0f;
            paints.Add(best); locked = null;
            Core.Spend(0.04f);
            Sfx.Play2D("DE_Paint", 0.75f, 1f + 0.04f * best.order);
            var bh = bestRay.h;
            if (bh != null && bh.playerHand != null && bh.playerHand.controlHand != null) bh.playerHand.controlHand.HapticShort(0.4f);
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
                    bool showGlow = on && s.valid && tg.visible && !s.consumed && KindShown(s.kind, level);
                    bool showX = (on || releasing) && s.valid && s.painted && !s.consumed;
                    if (showGlow)
                    {
                        if (s.glow == null) s.glow = Visuals.Get(2);
                        float pulse = 1f + 0.06f * Mathf.Sin(now * 4f + (int)s.kind);
                        float hov = s == locked ? 1f : 0f;
                        float flash = Mathf.Clamp01((s.hitFlash - now) / 0.25f);
                        var sz = PatchSize(s.kind) * pulse;
                        var c = s.painted ? Color.Lerp(mc, pc, 0.5f) : mc;
                        c.a = Mathf.Clamp01(0.5f + 0.3f * hov + 0.5f * flash) * fade;
                        Visuals.PlacePatch(s.glow, s.shown, sz.x, sz.y, s.up, c, cam);
                    }
                    else if (s.glow != null) { Visuals.Put(s.glow); s.glow = null; }

                    if (showX)
                    {
                        if (s.x == null) s.x = Visuals.Get(true);
                        float u = Mathf.Clamp01((now - s.paintedAt) / 0.14f);
                        var c = pc; c.a = Mathf.Max(0.35f, fade);
                        Visuals.Place(s.x, s.shown, Visuals.SizeAt(Vector3.Distance(cp, s.shown)) * 1.25f * Mathf.Lerp(2.2f, 1f, u), c, cam, Mathf.Lerp(-35f, 0f, u));
                    }
                    else if (s.x != null) { Visuals.Put(s.x); s.x = null; }
                }
            }
            Visuals.TickEffects(cam);
        }

        // ------------------------------------------------------------------ criticals (level II+): hitting a lit-up spot while in Deadeye
        internal static void TryCrit(Creature c, RagdollPart part, Vector3 contact, float dmg, bool gun)
        {
            if (c.isKilled || !targets.TryGetValue(c, out var tg)) return;
            var pl = Player.local; if (pl == null || pl.head == null || pl.head.cam == null) return;
            int level = DeadeyeScript.Level;
            Spot hitSpot = null;
            foreach (var s in tg.spots)
            {
                if (!KindShown(s.kind, level) || s.consumed) continue;
                Locate(s, pl.head.cam.transform.position); if (!s.valid) continue;
                float r = Radius(s.kind) + (gun ? 0.04f : 0.06f);
                bool match;
                switch (s.kind)
                {
                    case Kind.Head: match = part.type == RagdollPart.Type.Head; break;
                    case Kind.Throat: match = part.type == RagdollPart.Type.Neck || (part.type == RagdollPart.Type.Head && Vector3.Distance(contact, s.anchor) < 0.08f); break;
                    case Kind.Heart: match = part.type == RagdollPart.Type.Torso && Vector3.Distance(contact, s.anchor) < r + 0.04f; break;
                    case Kind.KneeL: case Kind.KneeR: match = (part.type == RagdollPart.Type.LeftLeg || part.type == RagdollPart.Type.RightLeg) && Vector3.Distance(contact, s.anchor) < r + 0.06f; break;
                    default: match = (part == s.part || part.type == RagdollPart.Type.LeftArm || part.type == RagdollPart.Type.RightArm) && Vector3.Distance(contact, s.anchor) < r + 0.08f; break;
                }
                if (match) { hitSpot = s; break; }
            }
            if (hitSpot == null) return;

            float pw = DeadeyeScript.StrikePower;
            float mult = hitSpot.kind == Kind.Head ? 1.5f : 1f;
            float extra = Mathf.Max(0f, dmg) * mult * pw + c.maxHealth * (hitSpot.kind == Kind.Head ? 0.3f : 0.18f) * pw;
            DeadeyeScript.ApplyDamage(c, extra);
            Effect(c, hitSpot, (hitSpot.anchor - pl.head.cam.transform.position).normalized);
            hitSpot.hitFlash = Time.unscaledTime + 0.25f;
            Visuals.Burst(hitSpot.shown, DeadeyeScript.MarkColor(), Visuals.SizeAt(Vector3.Distance(pl.head.cam.transform.position, hitSpot.shown)) * 1.4f, false);
            Sfx.PlayAt("DE_Crit", hitSpot.anchor, 0.9f);
            DeadeyeScript.Haptic(0.35f);
            Core.Add(0.08f);
            if (hitSpot.painted) { hitSpot.consumed = true; paints.Remove(hitSpot); }
        }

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

        // ------------------------------------------------------------------ guns: each shot you fire in Deadeye goes to your next paint
        internal static bool GunShot(Player pl, Item gun)
        {
            if (DeadeyeScript.Level < 3 || pl.head == null || pl.head.cam == null) return false;
            Spot next = null;
            foreach (var s in paints) if (!s.consumed && s.homing == null && s.tg.c != null && !s.tg.c.isKilled) { next = s; break; }
            if (next == null) return false;
            Guns.Barrel(gun, out var muzzle, out _);
            Strike(pl, pl.head.cam.transform, next, true, muzzle, false);
            return true;
        }

        // ------------------------------------------------------------------ lock-on throws: anything you throw (or shoot) flies to your next paint
        static void FindThrows()
        {
            var all = Item.allActive; if (all == null) return;
            foreach (var it in all)
            {
                if (it == null || !it.isFlying || it.mainHandler != null || homing.ContainsKey(it) || ignored.Contains(it) || it.physicBody == null) continue;
                var lh = it.lastHandler;
                if (lh == null || lh.creature == null || !lh.creature.isPlayer) continue;
                Vector3 v = it.physicBody.velocity;
                if (v.sqrMagnitude < 9f) continue;                          // a real throw, not a drop
                // next paint in order; a throw clearly aimed at a different one takes that one instead
                Spot best = null, first = null; float bestAng = 25f;
                foreach (var s in paints)
                {
                    if (s.consumed || s.homing != null || !s.valid) continue;
                    if (first == null) first = s;
                    float a = Vector3.Angle(v, s.anchor - it.transform.position);
                    if (a < bestAng) { bestAng = a; best = s; }
                }
                if (best == null) best = first;
                if (best == null) { ignored.Add(it); continue; }
                best.homing = it; homing[it] = best; homingSince[it] = Time.unscaledTime;
                Sfx.Play2D("DE_Whoosh", 0.3f, 0.9f);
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
                    if (!timeout && Vector3.Distance(it.transform.position, s.anchor) < 0.7f) { s.consumed = true; paints.Remove(s); }
                    else s.homing = null;
                    done.Add(it); continue;
                }
                var rb = it.physicBody.rigidBody; if (rb == null) { done.Add(it); continue; }
                Locate(s, Player.local != null && Player.local.head != null && Player.local.head.cam != null ? Player.local.head.cam.transform.position : s.anchor);
                Vector3 v = rb.velocity;
                Vector3 to = s.anchor - rb.worldCenterOfMass; float dist = to.magnitude;
                // a lock-on: it keeps a good speed, turns hard toward the spot and doesn't drop with gravity
                float speed = Mathf.Max(v.magnitude, Mathf.Clamp(dist * 3f, 10f, 22f));
                float turn = speed > 30f ? 60f : 22f;
                Vector3 dir = Vector3.RotateTowards(v.normalized, to / Mathf.Max(0.01f, dist), turn * dt, 0f);
                rb.velocity = dir * speed - Physics.gravity * dt;
                if (it.flyDirRef != null) rb.MoveRotation(Quaternion.FromToRotation(it.flyDirRef.forward, dir) * rb.rotation);
            }
            foreach (var it in done) { homing.Remove(it); if (it != null) homingSince.Remove(it); }
        }

        // ------------------------------------------------------------------ the release: every paint left gets hit
        static Item releaseGun;
        internal static void BeginRelease()
        {
            queue.Clear();
            HideAim();
            var pl = Player.local;
            releaseGun = pl != null && pl.creature != null ? Guns.HeldGun(pl.creature) : null;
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
                bool gun = releaseGun != null;
                nextStrike = now + (gun ? 0.14f : 0.085f);          // a gun fans the hammer, a blade is quicker
                var s = queue.Dequeue();
                Vector3 from = default;
                if (gun) Guns.Barrel(releaseGun, out from, out _);
                Strike(pl, cam, s, gun, from, gun);
                releaseDoneAt = now + (queue.Count > 0 ? 1f : 0.3f);
                return;
            }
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
                if (Guns.IsGun(it)) { ranged = true; continue; }
                var ai = it.data != null ? it.data.moduleAI : null;
                if (ai != null)
                {
                    var wc = ai.primaryClass;
                    if (wc == ItemModuleAI.WeaponClass.Bow || wc == ItemModuleAI.WeaponClass.Arrow || wc == ItemModuleAI.WeaponClass.Crossbow ||
                        wc == ItemModuleAI.WeaponClass.Bolt || wc == ItemModuleAI.WeaponClass.Throwable) ranged = true;
                }
            }
            if (ranged) return DamageType.Pierce;
            if (melee) return k == Kind.Throat || k == Kind.HandL || k == Kind.HandR ? DamageType.Slash : k == Kind.KneeL || k == Kind.KneeR ? DamageType.Blunt : DamageType.Pierce;
            return DamageType.Blunt;
        }

        static void Strike(Player pl, Transform cam, Spot s, bool gun, Vector3 muzzle, bool shotSound)
        {
            var c = s.tg.c;
            if (c == null || c.isKilled || s.consumed) return;
            Locate(s, cam.position); if (!s.valid) return;
            s.consumed = true;
            Vector3 from = gun ? muzzle : (pl.creature.handRight != null ? pl.creature.handRight.transform.position : cam.position - cam.up * 0.3f);
            Vector3 dir = (s.anchor - from).normalized;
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
            var type = gun ? DamageType.Pierce : StrikeType(pl, s.kind);
            var ds = new DamageStruct { damageType = type, damage = amount, pushLevel = s.kind == Kind.KneeL || s.kind == Kind.KneeR ? 2 : 0, hitRagdollPart = s.part };
            var ci = new CollisionInstance { damageStruct = ds, contactPoint = s.anchor, contactNormal = -dir, impactVelocity = dir * (gun ? 3f : 2f + 6f * frac) };
            DeadeyeScript.Guard("strike", () => DeadeyeScript.ApplyDamage(c, ci));
            DeadeyeScript.Guard("strike.push", () => { if (s.part.physicBody != null) s.part.physicBody.AddForce(dir * (gun ? 0.6f + 0.9f * frac : 1.5f + 2.5f * frac), ForceMode.VelocityChange); });
            Effect(c, s, dir);
            if (gun) Guns.Jolt(c);

            Visuals.StreakLine(from, s.anchor, DeadeyeScript.PaintColor());
            Visuals.Burst(s.shown, DeadeyeScript.PaintColor(), Visuals.SizeAt(Vector3.Distance(cam.position, s.shown)) * 1.5f, true);
            Sfx.PlayAt("DE_Strike", s.anchor, 1f);
            if (shotSound) Sfx.PlayAt("DE_Gunshot", from, 1f);
            else if (!gun) Sfx.Play2D("DE_Whoosh", 0.35f, 1.1f);
            DeadeyeScript.Haptic(gun ? 0.8f : 0.6f);
            paints.Remove(s);
        }
    }
}
