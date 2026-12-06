// Deadeye - marking (Mastery), lock-on, criticals.
// Hold the spell button while Deadeye is on and sweep what you're holding over enemies: each lit spot you cross gets an X.
// Then anything you throw (or a bullet your gun fires) flies to the next X. Nothing is ever fired for you.
using System.Collections.Generic;
using ThunderRoad;
using UnityEngine;

namespace Deadeye
{
    internal static class Marks
    {
        internal enum Kind { Head, Heart, KneeL, KneeR, HandL, HandR, World }

        sealed class Spot
        {
            public Creature c; public Kind kind; public RagdollPart part;
            public Visuals.Quad x;
            public Vector3 anchor, shown;
            public bool valid, painted, consumed; public int order; public float hover, paintedAt;
            public Item homing;
            public bool world; public Vector3 worldPos;          // a mark on anything (a wall, a crystal, a lever): throws fly there
        }
        sealed class Target
        {
            public Creature c; public readonly List<Spot> spots = new List<Spot>();
            public RagdollPart head, neck, chest;
            public bool visible; public float nextLos;
        }

        static readonly Dictionary<Creature, Target> targets = new Dictionary<Creature, Target>();
        static readonly Dictionary<Creature, float> lastPlayerHit = new Dictionary<Creature, float>();
        static readonly List<Spot> paints = new List<Spot>();
        static readonly Dictionary<Item, Spot> homing = new Dictionary<Item, Spot>();
        static readonly Dictionary<Item, float> homingSince = new Dictionary<Item, float>();
        static readonly HashSet<Item> seen = new HashSet<Item>();
        static readonly HashSet<Item> bullets = new HashSet<Item>();
        static readonly Dictionary<Item, float> held = new Dictionary<Item, float>();
        static float lastSeenHeld(Item it) => held.TryGetValue(it, out var t) ? t : -10f;
        static void NoteHeld(Player pl)
        {
            foreach (var h in new[] { pl.creature.handRight, pl.creature.handLeft })
                if (h != null && h.grabbedHandle != null && h.grabbedHandle.item != null) held[h.grabbedHandle.item] = Time.unscaledTime;
            if (held.Count > 64) held.Clear();
        }
        static float nextScan, nextThrowScan, lingerUntil;
        const int MaxTargets = 14;
        static int MaxPaints => DeadeyeScript.Executioner ? 12 : 8;
        static readonly List<Spot> worldSpots = new List<Spot>();

        static bool On => DeadeyeScript.state == DeadeyeScript.State.Active;
        static bool Lingering => !On && Time.unscaledTime < lingerUntil;

        static float Radius(Kind k) => k == Kind.Head ? 0.14f : k == Kind.Heart ? 0.15f : 0.11f;

        internal static void NotePlayerHit(Creature c) => lastPlayerHit[c] = Time.unscaledTime;
        internal static bool RecentlyHitByPlayer(Creature c) => lastPlayerHit.TryGetValue(c, out var t) && Time.unscaledTime - t < 3f;

        internal static void Forget(Creature c)
        {
            if (c == null || !targets.TryGetValue(c, out var tg)) return;
            foreach (var s in tg.spots) { Hide(s); paints.Remove(s); }
            targets.Remove(c);
        }
        static void Hide(Spot s) { if (s.x != null) { Visuals.Put(s.x); s.x = null; } }

        internal static void Clear()
        {
            foreach (var tg in targets.Values) foreach (var s in tg.spots) Hide(s);
            foreach (var w in worldSpots) Hide(w); worldSpots.Clear();
            targets.Clear(); paints.Clear(); homing.Clear(); homingSince.Clear(); seen.Clear(); fan.Clear(); bullets.Clear(); bounces.Clear();
            HideAim(); lingerUntil = 0f;
        }

        internal static void OnBegin() { if (!Lingering) { paints.Clear(); foreach (var w in worldSpots) Hide(w); worldSpots.Clear(); } nextScan = 0f; seen.Clear(); }

        /// Deadeye is over: your marks stay up for a few seconds so what you throw next still locks on.
        internal static void OnEnd(bool hard)
        {
            HideAim();
            if (hard || paints.Count == 0) { Clear(); return; }
            lingerUntil = Time.unscaledTime + 4f;
        }

        static void HideAim() { onSpot[0] = onSpot[1] = null; }

        // ------------------------------------------------------------------ body spots
        static Target Make(Creature c)
        {
            var rd = c.ragdoll; if (rd == null || rd.parts == null || rd.headPart == null) return null;
            var tg = new Target { c = c, head = rd.headPart };
            RagdollPart kneeL = null, kneeR = null;
            foreach (var p in rd.parts)
            {
                if (p == null) continue;
                if (p.type == RagdollPart.Type.Neck) tg.neck = p;
                else if (p.type == RagdollPart.Type.Torso) { if (tg.chest == null || p.transform.position.y > tg.chest.transform.position.y) tg.chest = p; }
                else if (p.type == RagdollPart.Type.LeftLeg && p.parentPart != null && p.parentPart.type == RagdollPart.Type.LeftLeg) kneeL = p;
                else if (p.type == RagdollPart.Type.RightLeg && p.parentPart != null && p.parentPart.type == RagdollPart.Type.RightLeg) kneeR = p;
            }
            void Add(Kind k, RagdollPart p) { if (p != null) tg.spots.Add(new Spot { c = c, kind = k, part = p }); }
            Add(Kind.Head, tg.head); Add(Kind.Heart, tg.chest); Add(Kind.KneeL, kneeL); Add(Kind.KneeR, kneeR);
            Add(Kind.HandL, c.handLeft); Add(Kind.HandR, c.handRight);
            return tg;
        }

        /// Where a mark is right now. World marks don't belong to anyone; body marks need their NPC alive and tracked.
        static bool TryLocate(Spot s, Vector3 from)
        {
            if (s.world) { Locate(s, null, from); return true; }
            if (s.c == null || s.c.isKilled || !targets.TryGetValue(s.c, out var tg)) return false;
            Locate(s, tg, from); return s.valid;
        }
        static bool Open(Spot s) => !s.consumed && s.homing == null && (s.world || (s.c != null && !s.c.isKilled));
        internal static bool WasMarked(Creature c)
        {
            if (c == null || !targets.TryGetValue(c, out var tg)) return false;
            foreach (var s in tg.spots) if (s.painted) return true;
            return false;
        }

        static bool Armed(RagdollHand h) => h != null && h.grabbedHandle != null && h.grabbedHandle.item != null;

        static void Locate(Spot s, Target tg, Vector3 camPos)
        {
            s.valid = false;
            if (s.world)
            {
                s.anchor = s.worldPos;
                Vector3 tc = camPos - s.anchor; float dd = tc.magnitude;
                s.shown = dd > 0.01f ? s.anchor + tc / dd * Mathf.Min(0.12f, dd * 0.5f) : s.anchor;
                s.valid = true; return;
            }
            if (s.part == null || s.part.transform == null) return;
            float pull;
            switch (s.kind)
            {
                case Kind.Head: s.anchor = s.part.transform.position + Vector3.up * 0.03f; pull = 0.11f; break;
                case Kind.Heart:
                    {
                        Vector3 top = tg.neck != null ? tg.neck.transform.position : tg.head.transform.position - Vector3.up * 0.2f;
                        s.anchor = Vector3.Lerp(s.part.transform.position, top, 0.25f) - tg.c.transform.right * 0.05f; pull = 0.13f; break;
                    }
                case Kind.KneeL: case Kind.KneeR: s.anchor = s.part.transform.position; pull = 0.08f; break;
                default:
                    {
                        var h = s.kind == Kind.HandL ? tg.c.handLeft : tg.c.handRight;
                        if (!Armed(h) && !s.painted) return;
                        s.anchor = s.part.transform.position; pull = 0.06f; break;
                    }
            }
            Vector3 toCam = camPos - s.anchor; float d = toCam.magnitude;
            pull = Mathf.Max(pull + 0.25f, d * 0.08f);                       // well in front of the body, so it's never hidden in it
            s.shown = d > 0.01f ? s.anchor + toCam / d * Mathf.Min(pull, d * 0.6f) : s.anchor;
            s.valid = true;
        }

        // ------------------------------------------------------------------ every frame
        internal static void Tick(bool active)
        {
            var pl = Player.local; if (pl == null || pl.creature == null || pl.head == null || pl.head.cam == null) return;
            var cam = pl.head.cam.transform; float now = Time.unscaledTime;
            NoteHeld(pl);
            if (!active && !Lingering && homing.Count == 0) { if (paints.Count > 0 || targets.Count > 0) Clear(); return; }
            if (active && DeadeyeScript.Level >= 3)
            {
                if (now >= nextScan) { nextScan = now + 0.2f; Scan(pl, cam); }
                Mark(pl, cam);
            }
            else HideAim();
            TickFan(pl, cam);
            if ((active || Lingering) && DeadeyeScript.Level >= 3 && now >= nextThrowScan) { nextThrowScan = now + 0.03f; FindThrows(); }
        }

        static void Scan(Player pl, Transform cam)
        {
            var all = Creature.allActive; if (all == null) return;
            Vector3 cp = cam.position, fwd = cam.forward;
            int me = pl.creature.factionId;
            List<Creature> drop = null;
            foreach (var kv in targets) if (kv.Key == null || kv.Key.isKilled || !kv.Key.gameObject.activeInHierarchy) (drop ??= new List<Creature>()).Add(kv.Key);
            if (drop != null) foreach (var c in drop) { foreach (var s in targets[c].spots) { Hide(s); paints.Remove(s); } targets.Remove(c); }
            var order = new List<Creature>();
            foreach (var c0 in all) if (c0 != null && !c0.isPlayer && !c0.isKilled) order.Add(c0);
            order.Sort((a, b) => (a.transform.position - cp).sqrMagnitude.CompareTo((b.transform.position - cp).sqrMagnitude));
            foreach (var c in order)
            {
                if (c == null || c.isPlayer || c.isKilled || !c.loaded || c.factionId == me || c.ragdoll == null || c.ragdoll.headPart == null) continue;
                Vector3 d = c.ragdoll.headPart.transform.position - cp; float dist = d.magnitude;
                bool inView = Vector3.Dot(fwd, d / Mathf.Max(0.01f, dist)) > 0.2f;          // no distance limit: if you can see him, you can mark him
                targets.TryGetValue(c, out var tg);
                if (tg == null) { if (!inView || targets.Count >= MaxTargets) continue; tg = Make(c); if (tg == null) continue; targets[c] = tg; }
                if (!inView) { tg.visible = false; continue; }
                if (Time.unscaledTime >= tg.nextLos) { tg.nextLos = Time.unscaledTime + 0.2f; tg.visible = Sight.Clear(cp + fwd * 0.25f, c, dist); }
            }
        }

        // ------------------------------------------------------------------ marking: hold the spell button and sweep

        static bool SpellHeld(RagdollHand h) => h != null && h.playerHand != null && h.playerHand.controlHand != null && h.playerHand.controlHand.alternateUsePressed;

        static void AimOf(RagdollHand h, out Vector3 o, out Vector3 d)
        {
            var it = h.grabbedHandle != null ? h.grabbedHandle.item : null;
            if (it != null && Guns.IsGun(it)) { Guns.Barrel(it, out o, out d); return; }
            if (it != null && it.flyDirRef != null) { o = it.flyDirRef.position; d = it.flyDirRef.forward; return; }
            o = h.transform.position; d = h.PointDir;
        }

        // Aim, hold the spell button, and pull the trigger: one mark per pull, on the spot you're aiming at.
        // Holding a gun, its trigger shoots, so with a gun each press of the spell button marks instead.
        // Nothing is drawn while you aim (no line, no ring): a short buzz tells you you're on a spot.
        static readonly bool[] trigWas = new bool[2], spellWas = new bool[2];
        static readonly Spot[] onSpot = new Spot[2];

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
                if (!spell) { onSpot[i] = null; continue; }

                AimOf(h, out var o, out var d);
                Spot best = Aimed(o, d, cam.position, onSpot[i]);
                if (best != onSpot[i] && best != null) ch.HapticShort(0.12f);          // you're on a spot
                onSpot[i] = best;

                var it = h.grabbedHandle != null ? h.grabbedHandle.item : null;
                bool gun = it != null && Guns.IsGun(it);
                bool mark = gun ? spellEdge : trigEdge;
                if (!mark || paints.Count >= MaxPaints) continue;
                if (best == null) { best = WorldMark(o, d, pl); if (best == null) continue; }
                best.painted = true; best.order = paints.Count; best.paintedAt = Time.unscaledTime;
                paints.Add(best); onSpot[i] = null;
                Sfx.Play2D("DE_Paint", 0.75f, 1f + 0.04f * best.order);
                ch.HapticShort(0.45f);
            }
        }

        // Nothing lit where you aim: mark the spot itself - a wall, a crystal, a lever - and what you throw goes there.
        static Spot WorldMark(Vector3 o, Vector3 d, Player pl)
        {
            var hits = Physics.RaycastAll(o, d, 80f, ~0, QueryTriggerInteraction.Ignore);
            if (hits == null || hits.Length == 0) return null;
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (var h in hits)
            {
                if (h.collider == null || h.distance < 0.3f) continue;
                var cr = h.collider.GetComponentInParent<Creature>();
                if (cr != null && cr.isPlayer) continue;                                         // your own body
                var it = h.collider.GetComponentInParent<Item>();
                if (it != null && (it.mainHandler != null || lastSeenHeld(it) > Time.unscaledTime - 0.5f)) continue;   // what you're holding
                var w = new Spot { world = true, kind = Kind.World, worldPos = h.point + h.normal * 0.05f };
                worldSpots.Add(w);
                return w;
            }
            return null;
        }

        static Spot Aimed(Vector3 o, Vector3 d, Vector3 camPos, Spot current)
        {
            Spot best = null; float bestMiss = float.MaxValue;
            foreach (var tg in targets.Values)
            {
                if (!tg.visible) continue;
                foreach (var s in tg.spots)
                {
                    Locate(s, tg, camPos);
                    if (!s.valid || s.painted || s.consumed) continue;
                    Vector3 to = s.anchor - o; float dist = to.magnitude; if (dist < 0.4f) continue;
                    float help = Mathf.Clamp(Mathf.Atan2(DeadeyeScript.AimAreaMetres, dist) * Mathf.Rad2Deg, 1.2f, 9f);
                    float miss = Mathf.Max(0f, Vector3.Angle(d, to) - Mathf.Atan2(Radius(s.kind), dist) * Mathf.Rad2Deg);
                    if (miss <= (s == current ? help * 1.5f : help) && miss < bestMiss) { bestMiss = miss; best = s; }
                }
            }
            return best;
        }

        // ------------------------------------------------------------------ fanning: holding a gun, one trigger pull hits every mark
        // Like Red Dead: you mark, you pull the trigger once, and the gun you're holding works through every mark in a blink.
        // Only with a gun in your hand and only when you actually pull its trigger.
        static readonly Queue<Spot> fan = new Queue<Spot>();
        static float nextFan; static Item fanGun;

        static float fanAt = -1f;
        internal static void GunTrigger(Item gun)
        {
            if (!On || DeadeyeScript.Level < 3 || fan.Count > 0 || fanAt > 0f) return;
            fanGun = gun;
            fanAt = Time.unscaledTime + 0.15f;          // first let the real bullet(s) of this shot take their marks
        }

        static void TickFan(Player pl, Transform cam)
        {
            if (fanAt > 0f && Time.unscaledTime >= fanAt)
            {
                fanAt = -1f;
                foreach (var m in paints) if (!m.consumed && m.homing == null && m.c != null && !m.c.isKilled) fan.Enqueue(m);
                nextFan = Time.unscaledTime;
            }
            if (fan.Count == 0 || Time.unscaledTime < nextFan) return;
            nextFan = Time.unscaledTime + 0.09f;
            var s = fan.Dequeue();
            if (s.consumed || s.c == null || s.c.isKilled || fanGun == null || !targets.TryGetValue(s.c, out var tg)) return;
            Locate(s, tg, cam.position); if (!s.valid) return;
            Guns.Barrel(fanGun, out var muzzle, out _);
            Vector3 dir = (s.anchor - muzzle).normalized;
            var c = s.c;
            float frac = s.kind == Kind.Head ? 1f : s.kind == Kind.Heart ? 0.85f : s.kind == Kind.KneeL || s.kind == Kind.KneeR ? 0.25f : 0.1f;
            var ds = new DamageStruct { damageType = DamageType.Pierce, damage = Mathf.Max(c.maxHealth * frac, 20f * frac), pushLevel = 0, hitRagdollPart = s.part };
            var ci = new CollisionInstance { damageStruct = ds, contactPoint = s.anchor, contactNormal = -dir, impactVelocity = dir * 3f };
            DeadeyeScript.Guard("fan", () => DeadeyeScript.ApplyDamage(c, ci));
            Guns.Calm(c, 3f);
            if (s.kind == Kind.KneeL || s.kind == Kind.KneeR) DeadeyeScript.Guard("knee", () => c.ForceStagger(dir, BrainModuleHitReaction.PushBehaviour.Effect.Destabilize, s.part.type));
            else if (s.kind == Kind.HandL || s.kind == Kind.HandR) { var hh = s.kind == Kind.HandL ? c.handLeft : c.handRight; if (Armed(hh)) DeadeyeScript.Guard("disarm", () => hh.UnGrab(false)); }
            s.consumed = true; paints.Remove(s);
            Visuals.StreakLine(muzzle, s.anchor, new Color(1f, 0.85f, 0.6f));
            Visuals.Burst(s.shown, DeadeyeScript.MarkColor(), Visuals.SizeAt(Vector3.Distance(cam.position, s.shown)) * 1.5f, true);
            Sfx.PlayAt("DE_Gunshot", muzzle, 1f);
            Sfx.PlayAt("DE_Strike", s.anchor, 1f);
            DeadeyeScript.Haptic(0.8f);
        }

        // ------------------------------------------------------------------ drawing the X's
        internal static void Late()
        {
            var pl = Player.local; if (pl == null || pl.head == null || pl.head.cam == null) return;
            var cam = pl.head.cam.transform; float now = Time.unscaledTime;
            bool show = On || Lingering;
            var pc = DeadeyeScript.MarkColor();
            foreach (var tg in targets.Values)
                foreach (var s in tg.spots)
                {
                    if (show && s.painted && !s.consumed) Locate(s, tg, cam.position);
                    if (show && s.painted && !s.consumed && s.valid)
                    {
                        if (s.x == null) s.x = Visuals.Get(true);
                        float u = Mathf.Clamp01((now - s.paintedAt) / 0.14f);
                        var c = pc; c.a = On ? 1f : Mathf.Clamp01((lingerUntil - now) / 1f) * 0.9f + 0.1f;
                        Visuals.Place(s.x, s.shown, Visuals.SizeAt(Vector3.Distance(cam.position, s.shown)) * 1.6f * Mathf.Lerp(2.2f, 1f, u), c, cam, Mathf.Lerp(-35f, 0f, u));
                    }
                    else Hide(s);
                }
            foreach (var s in worldSpots)
            {
                if (show && s.painted && !s.consumed)
                {
                    Locate(s, null, cam.position);
                    if (s.x == null) s.x = Visuals.Get(true);
                    float u = Mathf.Clamp01((now - s.paintedAt) / 0.14f);
                    var c = pc; c.a = On ? 1f : Mathf.Clamp01((lingerUntil - now) / 1f) * 0.9f + 0.1f;
                    Visuals.Place(s.x, s.shown, Visuals.SizeAt(Vector3.Distance(cam.position, s.shown)) * 1.3f * Mathf.Lerp(2.2f, 1f, u), c, cam, Mathf.Lerp(-35f, 0f, u));
                }
                else Hide(s);
            }
            worldSpots.RemoveAll(s => s.consumed && s.x == null);
            Visuals.TickEffects(cam);
        }

        // ------------------------------------------------------------------ criticals (Marked): a hit on a lit zone while in Deadeye
        internal static void Crit(Creature c, RagdollPart part, Vector3 contact, float dmg, bool gun)
        {
            var t = part.type;
            bool lethal = t == RagdollPart.Type.Head || t == RagdollPart.Type.Neck;
            if (t == RagdollPart.Type.Torso)
            {
                RagdollPart chest = null;
                foreach (var p in c.ragdoll.parts) if (p != null && p.type == RagdollPart.Type.Torso && (chest == null || p.transform.position.y > chest.transform.position.y)) chest = p;
                lethal = part == chest;
                if (!lethal) return;                               // belly/hips: a normal hit
            }
            float pw = 1f;
            Vector3 dir = Player.local != null && Player.local.head != null ? (contact - Player.local.head.transform.position).normalized : Vector3.forward;
            if (lethal)
            {
                float extra = Mathf.Max(0f, dmg) * (t == RagdollPart.Type.Head ? 1.5f : 1f) * pw + c.maxHealth * (t == RagdollPart.Type.Head ? 0.35f : 0.2f) * pw;
                DeadeyeScript.ApplyDamage(c, extra);
                Visuals.Burst(contact, DeadeyeScript.LethalColor(), 0.12f, false);
            }
            else
            {
                DeadeyeScript.ApplyDamage(c, Mathf.Max(0f, dmg) * 0.5f + c.maxHealth * 0.06f);
                if (t == RagdollPart.Type.LeftLeg || t == RagdollPart.Type.RightLeg || t == RagdollPart.Type.LeftFoot || t == RagdollPart.Type.RightFoot)
                    DeadeyeScript.Guard("knee", () => c.ForceStagger(dir, BrainModuleHitReaction.PushBehaviour.Effect.Destabilize, part.type));
                else
                {
                    var h = (t == RagdollPart.Type.LeftArm || t == RagdollPart.Type.LeftHand) ? c.handLeft : (t == RagdollPart.Type.RightArm || t == RagdollPart.Type.RightHand) ? c.handRight : null;
                    if (Armed(h)) DeadeyeScript.Guard("disarm", () => h.UnGrab(false));
                }
                Visuals.Burst(contact, DeadeyeScript.InjuryColor(), 0.1f, false);
            }
            Sfx.PlayAt("DE_Crit", contact, 0.9f);
            DeadeyeScript.Haptic(0.35f);
            if (DeadeyeScript.ColdBlood) Core.Add(0.06f);
            // the X on that body part is done
            if (targets.TryGetValue(c, out var tg))
                foreach (var s in tg.spots)
                    if (s.painted && !s.consumed && (s.part == part || (s.kind == Kind.Head && t == RagdollPart.Type.Neck))) { s.consumed = true; paints.Remove(s); }
        }

        // ------------------------------------------------------------------ lock-on: what you throw or shoot goes to the next X
        static void FindThrows()
        {
            var all = Item.allActive; if (all == null) return;
            bool havePaints = false; foreach (var s in paints) if (Open(s)) { havePaints = true; break; }
            foreach (var it in all)
            {
                if (it == null || it.mainHandler != null || seen.Contains(it) || it.physicBody == null) continue;
                var lh = it.lastHandler;
                bool thrown = lh != null && lh.creature != null && lh.creature.isPlayer;
                bool bullet = !thrown && Guns.FromPlayersGun(it);
                if (!thrown && !bullet) continue;
                Vector3 v = it.physicBody.velocity;
                if (v.sqrMagnitude < 9f) continue;                  // a real throw, not a drop
                seen.Add(it);
                if (thrown && Time.unscaledTime - lastSeenHeld(it) > 1.5f) continue;          // an old item lying around, not a throw
                if (!havePaints) { if (thrown && On) it.physicBody.velocity = v * DeadeyeScript.ThrowSpeedUp; continue; }   // your arm is quicker than the world in Deadeye
                Spot best = null, first = null; float bestAng = 20f;
                foreach (var s in paints)
                {
                    if (!Open(s)) continue;
                    if (first == null) first = s;
                    if (!TryLocate(s, it.transform.position)) continue;
                    float a = Vector3.Angle(v, s.anchor - it.transform.position);
                    if (a < bestAng) { bestAng = a; best = s; }
                }
                if (best == null) best = first;
                if (best == null) continue;
                best.homing = it; homing[it] = best; homingSince[it] = Time.unscaledTime;
                if (bullet) bullets.Add(it); else bullets.Remove(it);
                havePaints = false; foreach (var s in paints) if (Open(s)) { havePaints = true; break; }
            }
            if (seen.Count > 256) seen.Clear();
        }

        // ------------------------------------------------------------------ Lockdown (tier 3 side skill): a throw that takes down its mark swaps straight to the next one
        // Only things you threw (bullets stop where they hit). Up to 3 jumps per throw; it waits a moment for the kill to land.
        sealed class Bounce_ { public Item it; public Creature c; public float at; public int hops; }
        static readonly List<Bounce_> bounces = new List<Bounce_>();
        static readonly Dictionary<Item, int> hopsOf = new Dictionary<Item, int>();
        const int MaxHops = 3;

        static void Bounce(Item it, Creature c)
        {
            if (!DeadeyeScript.Lockdown || it == null || c == null || bullets.Contains(it)) return;
            hopsOf.TryGetValue(it, out int hops);
            if (hops >= MaxHops) return;
            foreach (var b in bounces) if (b.it == it) return;
            bounces.Add(new Bounce_ { it = it, c = c, at = Time.unscaledTime, hops = hops });
        }

        static readonly List<Bounce_> bounceDone = new List<Bounce_>();
        static void TickLockdown()
        {
            bounceDone.Clear();
            float now = Time.unscaledTime;
            foreach (var b in bounces)
            {
                if (b.it == null || b.it.mainHandler != null || b.it.physicBody == null || now - b.at > 0.6f) { bounceDone.Add(b); continue; }
                if (b.c == null || !b.c.isKilled) continue;                         // not dead (yet): no lockdown
                bounceDone.Add(b);
                Spot next = null; float bestD = float.MaxValue; Vector3 p = b.it.transform.position;
                foreach (var s in paints)
                {
                    if (s.consumed || s.homing != null || s.c == null || s.c == b.c || s.c.isKilled || !targets.TryGetValue(s.c, out var tg)) continue;
                    Locate(s, tg, p); if (!s.valid) continue;
                    float d = (s.anchor - p).sqrMagnitude;
                    if (d < bestD) { bestD = d; next = s; }
                }
                if (next == null) continue;
                var it = b.it;
                DeadeyeScript.Guard("lockdown.free", () => { if (it.isPenetrating) it.FullyUnpenetrate(); });
                Vector3 dir = (next.anchor - p).normalized;
                it.physicBody.velocity = dir * 16f;
                next.homing = it; homing[it] = next; homingSince[it] = now;
                hopsOf[it] = b.hops + 1; if (hopsOf.Count > 64) hopsOf.Clear();
                Visuals.StreakLine(p, next.anchor, DeadeyeScript.MarkColor());
                Sfx.PlayAt("DE_Whoosh", p, 0.9f);
                DeadeyeScript.Haptic(0.3f);
            }
            foreach (var b in bounceDone) bounces.Remove(b);
        }

        static readonly List<Item> done = new List<Item>();
        internal static void Fixed()
        {
            if (bounces.Count > 0) TickLockdown();
            if (homing.Count == 0) return;
            done.Clear();
            float dt = Time.fixedDeltaTime;
            foreach (var kv in homing)
            {
                var it = kv.Key; var s = kv.Value;
                if (it == null || s == null || s.consumed || !TryLocate(s, it != null ? it.transform.position : Vector3.zero))
                {
                    if (s != null) { s.homing = null; if (s.consumed && it != null && s.c != null) Bounce(it, s.c); }     // a crit took the mark: it may fly on
                    done.Add(it); continue;
                }
                bool timeout = Time.unscaledTime - homingSince[it] > 4f;
                if (it.mainHandler != null || timeout || !s.valid || (Time.unscaledTime - homingSince[it] > 0.25f && it.physicBody.velocity.sqrMagnitude < 2f))
                {
                    if (!timeout && Vector3.Distance(it.transform.position, s.anchor) < 0.8f) { s.consumed = true; paints.Remove(s); if (s.c != null) Bounce(it, s.c); }
                    else s.homing = null;
                    done.Add(it); continue;
                }
                var rb = it.physicBody.rigidBody; if (rb == null) { done.Add(it); continue; }
                // a true lock-on: it flies straight to the mark at a steady speed, whatever the throw was
                Vector3 to = s.anchor - rb.worldCenterOfMass; float dist = to.magnitude;
                if (dist < 0.05f) continue;
                Vector3 dir = to / dist;
                float cur = rb.velocity.magnitude;
                if (cur > 40f) rb.velocity = dir * cur;                          // a bullet: straight onto the mark at its own speed
                else { float speed = Mathf.Clamp(dist * 5f, 14f, 30f); rb.velocity = Vector3.Lerp(rb.velocity, dir * speed, 0.6f) - Physics.gravity * dt; }
                if (it.flyDirRef != null) rb.MoveRotation(Quaternion.Slerp(rb.rotation, Quaternion.FromToRotation(it.flyDirRef.forward, dir) * rb.rotation, 0.5f));
            }
            foreach (var it in done) { homing.Remove(it); if (it != null) homingSince.Remove(it); }
        }
    }
}
