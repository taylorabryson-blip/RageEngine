// Rage Engine 0.60 - guns.
//   NO KNOCKBACK  A bullet (any gun mod's, or the game's own musket) wounds, breaks and kills like before but doesn't
//                 throw the man: the game's push is taken off the shot, Rage Engine's own reactions only flinch him,
//                 and his body is held in place for a moment after the hit so nothing launches him - alive or dead.
//   NPC GUNNERS   Fighters can carry and use any gun in the game - mod guns included, found by what they are, not by
//                 a list. A gunner raises it, aims at you, takes his time and fires, in short bursts. Up close he fights
//                 with it like any weapon. Anyone who picks a gun up off the floor can use it too.
//                 He fires a gun the way the gun was built to be fired: the game's AI trigger if the gun has one,
//                 otherwise the same trigger pull your hand gives it. A gun that doesn't answer is dropped.
using System;
using System.Collections.Generic;
using System.Reflection;
using ThunderRoad;
using UnityEngine;
using Random = UnityEngine.Random;

namespace RageEngine
{
    public sealed partial class RageEngineScript
    {
        public static ModOptionString[] gunValues60 = { new ModOptionString("Off", null, "0"), new ModOptionString("Some (1 in 7)", null, "1"), new ModOptionString("Lots (1 in 3)", null, "2") };
        // 0.78: NPCs never use guns (it clashed with Deadeye) - the option is gone
        public static string npcGuns60 = "0";

        static readonly string[] GunWords60 = { "gun", "rifle", "pistol", "revolver", "shotgun", "musket", "blaster", "carbine", "smg", "uzi", "glock", "deagle", "ak47", "ak-47", "m4a1", "m16", "mp5", "sniper", "firearm", "handcannon", "flintlock", "launcher", "minigun", "magnum", "colt" };
        static readonly string[] NotGunWords60 = { "ammo", "magazine", "mag_", "bullet", "round", "shell", "cartridge", "clip", "scope", "holster", "attachment", "silencer", "suppressor", "laser", "sight", "case", "box", "stock", "barrel_", "part", "gunpowder", "gunblade", "shotgunshell" };
        static readonly string[] BulletWords60 = { "bullet", "round", "slug", "pellet", "cartridge", "projectile", "9mm", "556", "762", "45acp", "buckshot", "ball", "shot" };
        static readonly Dictionary<ItemData, bool> gunData60 = new Dictionary<ItemData, bool>();
        static readonly HashSet<string> deadGuns60 = new HashSet<string>();                     // guns that never fired for an NPC this session
        static List<ItemData> gunPool60;

        // ================================================================== what's a gun
        static bool Has60(string s, string[] words) { if (string.IsNullOrEmpty(s)) return false; s = s.ToLowerInvariant(); foreach (var w in words) if (s.Contains(w)) return true; return false; }

        internal static bool IsGunData60(ItemData d)
        {
            if (d == null || d.id == null) return false;
            if (gunData60.TryGetValue(d, out bool known)) return known;
            bool gun = false;
            try
            {
                var ai = d.moduleAI;
                if (ai != null && (ai.primaryClass == ItemModuleAI.WeaponClass.Firearm || ai.secondaryClass == ItemModuleAI.WeaponClass.Firearm)) gun = true;
                if (!gun)
                {
                    var f = typeof(ItemData).GetField("modules", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    if (f != null && f.GetValue(d) is System.Collections.IEnumerable mods)
                        foreach (var m in mods) if (m != null && Has60(m.GetType().Name, new[] { "firearm", "gun", "rifle", "pistol", "revolver", "shotgun", "musket", "blaster", "shooter" }) && !Has60(m.GetType().Name, new[] { "gunblade" })) { gun = true; break; }
                }
                if (!gun && (d.type == ItemData.Type.Weapon || d.type == ItemData.Type.Misc || d.type == ItemData.Type.Tool))
                    gun = (Has60(d.id, GunWords60) || Has60(d.displayName, GunWords60)) && !Has60(d.id, NotGunWords60) && !Has60(d.displayName, NotGunWords60);
                if (gun && ai != null && (ai.primaryClass == ItemModuleAI.WeaponClass.Bow || ai.primaryClass == ItemModuleAI.WeaponClass.Arrow || ai.primaryClass == ItemModuleAI.WeaponClass.Bolt)) gun = false;
            }
            catch { }
            gunData60[d] = gun;
            return gun;
        }

        internal static bool IsGun60(Item it) => it != null && it.data != null && IsGunData60(it.data);

        static readonly Dictionary<ItemData, float> size80 = new Dictionary<ItemData, float>();
        /// How big an item is, end to end (metres), from all its colliders. Cached per kind of item.
        static float ItemSize80(Item it)
        {
            if (it == null || it.data == null) return 1f;
            if (size80.TryGetValue(it.data, out var sz)) return sz;
            var cols = it.GetComponentsInChildren<Collider>();
            if (cols.Length == 0) return size80[it.data] = 1f;
            var b = cols[0].bounds; foreach (var cc in cols) if (cc != null) b.Encapsulate(cc.bounds);
            return size80[it.data] = b.size.magnitude;
        }

        /// Was this hit a gunshot? A bullet in flight, a gun's own hit (guns that shoot by ray), or something far too fast for a hand.
        internal static bool IsGunHit60(CollisionInstance hit)
        {
            if (hit == null) return false;
            float v = hit.impactVelocity.magnitude;
            var col = hit.sourceCollider;
            bool playerGun = PlayerGun61();
            if (col == null && playerGun) return true;                                                  // 0.61: a gun in your hand and a hit with no source = your shot
            if (col == null) return v > 30f || hit.damageStruct.damageType == DamageType.Pierce && hit.damageStruct.damage > 0f;   // ray guns report no collider (0.71: any pierce with no source)
            var it = col.GetComponentInParent<Item>();
            if (it == null)
            {
                // 0.76: pellets and bullets that aren't items (lots of shotguns): anything loose that isn't a body
                if (col.GetComponentInParent<Creature>() != null || col.GetComponentInParent<RagdollPart>() != null) return false;
                if (playerGun) return true;
                return v > 25f && col.bounds.size.magnitude < 0.3f;
            }
            // a ray gun's hit is reported as coming from the gun itself - even point blank. It's only a pistol-whip if the
            // gun's own body is really at the spot it hit, at hand speed (0.79: point-blank shots were counted as whips)
            if (IsGun60(it)) return it.mainHandler == null || col.bounds.SqrDistance(hit.contactPoint) > 0.08f * 0.08f || v > 15f;
            var d = it.data;
            var ai = d != null ? d.moduleAI : null;
            // 0.80: shotgun mods (VY's Shotgun Pack and others) make their pellets "arrows" - a pellet is no arrow:
            // anything arrow-class that's small, or named like shot, is a bullet. Real arrows and bolts stay arrows.
            if (ai != null && (ai.primaryClass == ItemModuleAI.WeaponClass.Arrow || ai.primaryClass == ItemModuleAI.WeaponClass.Bolt))
                return ItemSize80(it) < 0.16f || (d != null && (Has60(d.id, BulletWords60) || Has60(d.displayName, BulletWords60)));
            if (it.mainHandler != null) return false;
            // 0.65: with a gun in your hand, anything flying that isn't a thrown weapon is your bullet - however slow
            // (Deadeye slows bullets right down in its slow time, so speed can't decide it)
            if (playerGun && (ai == null || ai.primaryClass != ItemModuleAI.WeaponClass.Throwable) && it.data != null && it.data.type != ItemData.Type.Weapon && it.data.type != ItemData.Type.Shield) return true;
            // 0.76: some gun mods make their pellets "weapons" - small, loose and not something you threw = a bullet
            bool thrownByYou = it.lastHandler != null && it.lastHandler.creature != null && it.lastHandler.creature.isPlayer;
            if (playerGun && !thrownByYou && (ai == null || ai.primaryClass != ItemModuleAI.WeaponClass.Throwable) && col.bounds.size.magnitude < 0.3f) return true;
            if (d != null && (Has60(d.id, BulletWords60) || Has60(d.displayName, BulletWords60)) && !Has60(d.id, new[] { "fireball", "snowball", "ballista" })) return true;
            // 0.71: anything small flying fast and loose is a bullet - however the gun mod names it (pistols fire slower than the old cut-off)
            if (v > 12f && (ai == null || ai.primaryClass != ItemModuleAI.WeaponClass.Throwable) && col.bounds.size.magnitude < 0.18f) return true;
            return v > 40f;
        }

        // ================================================================== no knockback
        static int pgFrame61 = -1; static bool pgLast61;
        /// 0.65: the gun in your hand (for how hard it hits).
        internal static Item PlayerGunItem65()
        {
            var pc = Player.local != null ? Player.local.creature : null;
            if (pc == null) return null;
            foreach (var h in new[] { pc.handRight, pc.handLeft })
                if (h != null && h.grabbedHandle != null && IsGun60(h.grabbedHandle.item)) return h.grabbedHandle.item;
            return null;
        }
        static bool PlayerGun61()
        {
            if (pgFrame61 == Time.frameCount) return pgLast61;
            pgFrame61 = Time.frameCount; pgLast61 = false;
            var pc = Player.local != null ? Player.local.creature : null;
            if (pc == null) return false;
            var hl = pc.handLeft; var hr = pc.handRight;                                                  // 0.77: no array every frame
            pgLast61 = (hl != null && hl.grabbedHandle != null && IsGun60(hl.grabbedHandle.item)) || (hr != null && hr.grabbedHandle != null && IsGun60(hr.grabbedHandle.item));
            return pgLast61;
        }

        /// The most one bullet takes off him: a head shot about 70% of his health, the body a third, a limb a fifth.
        internal static float GunCap61(Creature c, RagdollPart part)
        {
            float max = Mathf.Max(1f, c.maxHealth);
            if (part == null) return max * 0.33f;
            if (part.type == RagdollPart.Type.Head) return max * 2f;                                   // 0.76: a bullet in the head kills
            if (part.type == RagdollPart.Type.Neck) return max * 0.8f;
            if (part.type == RagdollPart.Type.Torso) return max * 0.45f;                                // two or three in the body and he's done
            return max * 0.22f;
        }

        /// A gun that hits hard: shotguns, magnums, rifles.
        static bool BigGun78()
        {
            var g = PlayerGunItem65(); if (g == null || g.data == null) return false;
            string n = (g.data.id + " " + g.data.displayName).ToLowerInvariant();
            return GunKind61(g.data.id, g.data.displayName) != 0 || n.Contains("shotgun") || n.Contains("magnum") || n.Contains("deagle") || n.Contains("desert eagle") || n.Contains(".44") || n.Contains(".50");
        }

        /// 0.76: shot dead, he drops - no flying backwards. For a moment the body keeps nothing of the bullet's push: it
        /// can only fall, the knees go first and he folds down where he stood, then it's an ordinary limp body.
        void Crumple76(NpcState s, float now)
        {
            var c = s.creature;
            if (!c.isKilled) return;
            if (!s.crumpled76)
            {
                if (s.gunHitAt76 <= 0f || now - s.gunHitAt76 > 0.6f) return;
                if (DeathsHandledElsewhere) { s.crumpled76 = true; s.crumpleUntil76 = 0f; return; }   // 0.90: a death mod (Realistic Deaths...) plays the fall
                bool mo98 = false; { if (On("mocap98")) try { mo98 = MocapDeath98(s); } catch (System.Exception __ge) { Fail42("mocap98", __ge); } }
                if (mo98) { s.crumpled76 = true; s.crumpleUntil76 = 0f; return; }                       // 0.98: he falls the way the capture falls
                s.crumpled76 = true; s.crumpleUntil76 = now + Random.Range(0.6f, 0.9f);
                // 0.90: no forced knee fold (it jack-knifed them like a lawn chair) - he just goes, the way he was standing
                // 0.84: not every man falls the same way
                int how = Random.Range(0, 4);
                Vector3 fw = c.transform.forward, rt = c.transform.right;
                foreach (var p in c.ragdoll.parts)
                {
                    if (p == null || p.physicBody == null) continue;
                    bool top = Has(p.type, RagdollPart.Type.Torso | RagdollPart.Type.Head | RagdollPart.Type.Neck);
                    switch (how)
                    {
                        case 1: if (top) p.physicBody.angularVelocity += Vector3.up * Random.Range(-3f, 3f); break;                                    // twists as he goes
                        case 2: if (top) p.physicBody.velocity += fw * 0.6f; else if (Has(p.type, RagdollPart.Type.LeftLeg | RagdollPart.Type.RightLeg)) p.physicBody.velocity -= fw * 0.3f; break;   // sits down hard, slumps forward
                        case 3: if (top) p.physicBody.velocity += rt * (Random.value < 0.5f ? -0.7f : 0.7f); break;                                // goes over sideways
                    }
                }
                Log($"{WhoIs(s)}: shot dead - drops ({(how == 0 ? "knees" : how == 1 ? "twists" : how == 2 ? "slumps" : "sideways")})");
            }
            if (now > s.crumpleUntil76) return;
            float dt = Mathf.Min(Time.deltaTime, 0.05f), k = Mathf.Exp(-9f * dt);
            foreach (var p in c.ragdoll.parts)
            {
                if (p == null || p.physicBody == null) continue;
                var v = p.physicBody.velocity;
                Vector3 h = new Vector3(v.x, 0f, v.z) * k;                                                       // sideways momentum dies away
                float y = v.y > 0f ? v.y * k : v.y;                                                              // he can't be lifted, only fall
                if (h.sqrMagnitude > 1.6f * 1.6f) h = h.normalized * 1.6f;   // 0.95: the killing shot still turns and carries him a little
                p.physicBody.velocity = new Vector3(h.x, y, h.z);
                p.physicBody.angularVelocity *= k;
            }
        }

        /// After the hit: if the gun took off more than a bullet should (its own code, not the game's), give it back.
        internal static void GunAfter61(NpcState s, RagdollPart part)
        {
            var c = s.creature;
            if (c == null || c.isKilled || s.gunHpBefore61 <= 0f) return;
            float floor = s.gunHpBefore61 - GunCap61(c, part);
            if (c.currentHealth < floor) c.currentHealth = Mathf.Max(floor, 0.5f);
            s.gunHpBefore61 = 0f;
        }
        void GunHitStart60(CollisionInstance hit)
        {
            if (hit == synth78) return;                                                                  // 0.78: already done
            if (AlreadyShot78(hit)) { hit.damageStruct.damage = 0f; hit.damageStruct.pushLevel = 0; return; }
            if (!IsGunHit60(hit)) return;
            hit.damageStruct.pushLevel = 0;                                                             // the game's own push
            var part = hit.damageStruct.hitRagdollPart;
            if (part != null && part.ragdoll != null && TryGet(part.ragdoll.creature, out var s))
            {
                s.gunCalm60 = Time.time + 0.45f; s.gunShot60 = Time.frameCount; s.gunHitAt76 = Time.time;
                var c = s.creature;
                s.gunHpBefore61 = c.currentHealth;
                // 0.78: now and then a man lives through a head shot - a glancing one, a lucky angle, a small gun
                s.headLives78 = part.type == RagdollPart.Type.Head && !BigGun78() && Random.value < 0.25f;
                float cap = s.headLives78 ? c.maxHealth * 0.5f : GunCap61(c, part);
                if (hit.damageStruct.damage > cap) hit.damageStruct.damage = cap;
                // 0.76: and a bullet always really hurts, whatever the gun mod's numbers - a few in the body put him down
                float mx = Mathf.Max(1f, c.maxHealth);
                float floor = s.headLives78 ? mx * 0.3f : part.type == RagdollPart.Type.Head ? mx * 2f : part.type == RagdollPart.Type.Neck ? mx * 0.5f : part.type == RagdollPart.Type.Torso ? mx * 0.3f : mx * 0.12f;
                if (hit.damageStruct.damage < floor) hit.damageStruct.damage = floor;                          // 0.61: a bullet hurts - it doesn't one-shot a man in the arm
            }
        }

        /// Every frame: anyone just shot keeps his body where it was - no part flies faster than he could move it himself.
        void GunCalm60()
        {
            float now = Time.time;
            bool pg = PlayerGun61();
            for (int i = 0; i < MaxTracked; i++)
            {
                var s = pool[i];
                // 0.61: some guns shove the body with their own code, no hit at all - with a gun in your hand, a sudden fling is that
                if (pg && s.active && s.gunCalm60 <= now && s.creature != null && s.creature.ragdoll != null && s.creature.ragdoll.parts != null && now - s.heldAt49 > 1.5f)
                    foreach (var p in s.creature.ragdoll.parts)
                        if (p != null && p.physicBody != null && (p.type == RagdollPart.Type.Torso || p.type == RagdollPart.Type.Head) && p.physicBody.velocity.sqrMagnitude > 7f * 7f) { s.gunCalm60 = now + 0.3f; break; }
                if (s.active && s.creature != null && s.creature.ragdoll != null && s.creature.ragdoll.parts != null) { if (On("crumple76")) try { Crumple76(s, now); } catch (System.Exception __ge) { Fail42("crumple76", __ge); } }
                if (!s.active || s.gunCalm60 <= now || s.creature == null || s.creature.ragdoll == null || s.creature.ragdoll.parts == null) continue;
                var c = s.creature;
                float cap = c.isKilled ? 1.8f : 2.6f;
                foreach (var p in c.ragdoll.parts)
                {
                    if (p == null || p.physicBody == null) continue;
                    if (!c.isKilled && (p is RagdollHand || p.type == RagdollPart.Type.LeftArm || p.type == RagdollPart.Type.RightArm)) continue;   // his own arms still move
                    var v = p.physicBody.velocity;
                    if (v.sqrMagnitude > cap * cap) p.physicBody.velocity = v.normalized * cap;
                    var w = p.physicBody.angularVelocity;
                    if (w.sqrMagnitude > 64f) p.physicBody.angularVelocity = w.normalized * 8f;
                }
            }
        }

        // ================================================================== gunners
        static void BuildGunPool60()
        {
            gunPool60 = new List<ItemData>();
            var list = Catalog.GetDataList(Category.Item);
            if (list == null) return;
            foreach (var cd in list)
            {
                if (!(cd is ItemData d) || d.id == null || d.id.StartsWith("RE_")) continue;
                string id = d.id.ToLowerInvariant();
                if (id.Contains("test") || id.Contains("debug") || id.Contains("dummy") || id.Contains("ballista") || id.Contains("turret") || id.Contains("mounted")) continue;
                if (IsGunData60(d)) gunPool60.Add(d);
            }
            Debug.Log($"[RageEngine] NPC guns: {gunPool60.Count} guns in the game" + (gunPool60.Count > 0 ? $" ({string.Join(", ", gunPool60.ConvertAll(x => x.id).ToArray())})" : ""));
        }

        /// Some fighters swap their weapon (or bow) for a gun.
        void GunLoadout60(NpcState s, float now)
        {
            if (s.gunLoadout60 || (npcGuns60 == "0" && !s.gunslinger61) || now - s.trackedAt < 2.6f) return;
            var c = s.creature;
            if (s.gunslinger61 && c.ragdoll.state != Ragdoll.State.Standing && now - s.trackedAt < 8f) return;   // he gets his gun once he's on his feet
            s.gunLoadout60 = true;
            if (c.isKilled || s.ally || c.ragdoll.state != Ragdoll.State.Standing) return;
            if (!s.gunslinger61 && Random.value > (npcGuns60 == "2" ? 0.33f : 0.14f)) return;
            if (gunPool60 == null) BuildGunPool60();
            if (gunPool60 == null) return;
            var ok = gunPool60.FindAll(d => !deadGuns60.Contains(d.id));
            if (ok.Count == 0) return;
            var r = Hand(c, Side.Right);
            var held = r != null && r.grabbedHandle != null ? r.grabbedHandle.item : null;
            if (IsGun60(held)) return;
            if (!s.gunslinger61 && (held == null || held.data == null || held.data.type != ItemData.Type.Weapon)) return;   // unarmed stays unarmed (gunslingers always get one)
            if (s.gunslinger61) { var sides = ok.FindAll(d => GunKind61(d.id, d.displayName) == 0); if (sides.Count > 0 && Random.value < 0.75f) ok = sides; }   // a gunslinger carries a sidearm
            var l = Hand(c, Side.Left);
            var off = l != null && l.grabbedHandle != null ? l.grabbedHandle.item : null;
            if (off != null && off != held && off.data != null && off.data.type == ItemData.Type.Weapon && Random.value < 0.6f) Guard("gun60.off", () => { l.UnGrab(false); off.Despawn(); });
            Swap47(s, r, Side.Right, held, ok[Random.Range(0, ok.Count)]);
        }

        /// 0 sidearm, 1 long gun, 2 sniper - how far he keeps from you and how he fires (after the hand-tuned gunmen brains people made for the game).
        static int GunKind61(string id, string name)
        {
            string n = ((id ?? "") + " " + (name ?? "")).ToLowerInvariant();
            if (Has60(n, new[] { "sniper", "marksman", "dmr", "awp", "barrett", "kar98", "mosin", "longrifle", "long rifle", "springfield", "remington700", "m24", "svd", "dragunov" })) return 2;
            if (Has60(n, new[] { "pistol", "revolver", "glock", "deagle", "desert eagle", "colt", "1911", "m9", "beretta", "magnum", "handgun", "derringer", "flintlock pistol", "sidearm", "usp", "p226", "makarov", "tokarev", "peacemaker", "single action" })) return 0;
            return 1;
        }
        static readonly float[] KeepAway61 = { 3.75f, 4.5f, 8f };

        /// Holding a gun: he keeps his distance, strafes and backs off like a gunman. Put back when he isn't.
        static void GunMove61(NpcState s, Item gun)
        {
            var mv = s.move54 ?? s.creature.brain?.instance?.GetModule<BrainModuleMove>(false);
            if (mv == null) return;
            if (gun != null)
            {
                if (!s.gunMoveSet61) { s.gunMoveSet61 = true; s.mvClose61 = mv.tooCloseDistance; s.mvStrMin61 = mv.strafeMinDelay; s.mvStrMax61 = mv.strafeMaxDelay; s.mvBack61 = mv.locomotionBackwardSpeedMultiplier; }
                int k = GunKind61(gun.data.id, gun.data.displayName);
                Vector3 back = -Vector3.ProjectOnPlane(s.creature.transform.forward, Vector3.up).normalized;
                bool room = GroundAt65(s.creature.transform.position + back * 1.6f);                       // 0.65: no backing off a ledge
                mv.tooCloseDistance = room ? KeepAway61[k] : s.mvClose61; mv.strafeMinDelay = 0f; mv.strafeMaxDelay = 2.5f; mv.locomotionBackwardSpeedMultiplier = Mathf.Max(s.mvBack61, 0.9f);
            }
            else if (s.gunMoveSet61)
            {
                s.gunMoveSet61 = false; mv.tooCloseDistance = s.mvClose61; mv.strafeMinDelay = s.mvStrMin61; mv.strafeMaxDelay = s.mvStrMax61; mv.locomotionBackwardSpeedMultiplier = s.mvBack61;
            }
        }

        static Item HeldGun60(NpcState s, out RagdollHand hand)
        {
            hand = null;
            foreach (var side in new[] { Side.Right, Side.Left })
            {
                var h = Hand(s.creature, side);
                var it = h != null && h.grabbedHandle != null ? h.grabbedHandle.item : null;
                if (IsGun60(it) && !deadGuns60.Contains(it.data.id)) { hand = h; return it; }
            }
            return null;
        }

        /// The gun's barrel: the game's AI aim point, a muzzle/fire point by name, or the item's own flight direction.
        static Transform Muzzle60(Item gun)
        {
            var fire = FireableOf60(gun);
            if (fire != null)
            {
                var at = fire.GetType().GetField("aimTransform")?.GetValue(fire) as Transform;
                if (at != null) return at;
            }
            foreach (var t in gun.GetComponentsInChildren<Transform>(true))
                if (t != null && Has60(t.name, new[] { "muzzle", "firepoint", "fire_point", "barrelend", "barrel_end", "shootpoint", "bulletspawn", "spawnpoint", "projectilespawn", "raycastpoint", "firepos" })) return t;
            return gun.flyDirRef != null ? gun.flyDirRef : gun.transform;
        }

        static readonly Dictionary<Item, Component> fireable60 = new Dictionary<Item, Component>();
        static Component FireableOf60(Item gun)
        {
            if (fireable60.TryGetValue(gun, out var f)) return f;
            f = null;
            foreach (var mb in gun.GetComponentsInChildren<MonoBehaviour>(true)) if (mb != null && mb.GetType().Name == "AIFireable") { f = mb; break; }
            if (fireable60.Count > 200) fireable60.Clear();
            fireable60[gun] = f;
            return f;
        }

        static void InvokeUnityEvent60(Component c, string field)
        {
            if (c == null) return;
            var ev = c.GetType().GetField(field)?.GetValue(c);
            ev?.GetType().GetMethod("Invoke", Type.EmptyTypes)?.Invoke(ev, null);
        }

        /// Pull the trigger the way the gun listens for it.
        static bool PullTrigger60(Item gun, RagdollHand hand, bool start)
        {
            var fire = FireableOf60(gun);
            if (fire != null) { if (start) { InvokeUnityEvent60(fire, "reloadEvent"); InvokeUnityEvent60(fire, "aimEvent"); InvokeUnityEvent60(fire, "fireEvent"); } return true; }
            // the same event your hand's trigger raises
            var f = typeof(Item).GetField("OnHeldActionEvent", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (!(f?.GetValue(gun) is Delegate del)) return false;
            var pars = del.Method.GetParameters();
            if (pars.Length != 3) return false;
            object act = Enum.Parse(pars[2].ParameterType, start ? "UseStart" : "UseStop");
            foreach (var d in del.GetInvocationList())
                try { d.DynamicInvoke(hand, hand.grabbedHandle, act); } catch (Exception e) { Debug.Log($"[RageEngine] gun trigger: {gun.data?.id}: {e.InnerException?.Message ?? e.Message}"); }
            return true;
        }

        /// 10x a second per NPC: aim, wait, fire in bursts; drop a gun that won't shoot.
        void Gunner60(NpcState s, float now)
        {
            var c = s.creature;
            var gun = HeldGun60(s, out var hand);
            { if (On("gun61.move")) try { GunMove61(s, c.isKilled ? null : gun); } catch (System.Exception __ge) { Fail42("gun61.move", __ge); } }
            if (gun == null || c.isKilled || s.knockedOut || s.surrendered || s.ally || c.ragdoll.state != Ragdoll.State.Standing || s.despUntil43 > now)
            { if (s.gunAiming60) StopAim60(s); return; }
            // a shot fired last time? (recoil, a bullet out of the barrel, or a man hit)
            if (s.gunCheck60 > 0f && now >= s.gunCheck60) { s.gunCheck60 = 0f; ShotCheck60(s, gun); if (HeldGun60(s, out hand) == null) return; }
            if (s.gunTriggerDown60 && now >= s.gunTriggerUp60) { s.gunTriggerDown60 = false; { if (On("gun60.up")) try { PullTrigger60(gun, hand, false); } catch (System.Exception __ge) { Fail42("gun60.up", __ge); } } }
            var pc = Player.local != null ? Player.local.creature : null;
            if (pc == null || pc.isKilled || pc.ragdoll == null) { if (s.gunAiming60) StopAim60(s); return; }
            var head = pc.ragdoll.headPart != null ? pc.ragdoll.headPart.transform.position : pc.transform.position + Vector3.up * 1.6f;
            Vector3 target = head - Vector3.up * (Random.value < 0.25f ? 0.05f : 0.35f);               // mostly centre mass
            float d = Vector3.Distance(c.transform.position, pc.transform.position);
            bool sees = now - s.seenAt < 2.5f || c.brain != null && c.brain.currentTarget == pc;   // 0.61: the fight counts too
            int kind = GunKind61(gun.data.id, gun.data.displayName);
            if (!sees || d < KeepAway61[kind] * 0.6f || d > (kind == 2 ? 70f : 40f)) { if (s.gunAiming60) StopAim60(s); return; }   // right on him he swings it like any weapon
            if (!s.gunAiming60) { s.gunAiming60 = true; s.gunReady60 = now + Mathf.Lerp(1.3f, 0.6f, s.prof43) * (kind == 2 ? 1.8f : 1f); s.gunBurst60 = 0; SetMelee(s, false, now + 0.6f); }
            else SetMelee(s, false, now + 0.6f);
            s.gunAimAt60 = target + Random.insideUnitSphere * Mathf.Lerp(0.45f, 0.12f, s.prof43) * Mathf.Clamp(d / 10f, 0.4f, 1.6f) * (1f + s.wear44) * (kind == 2 ? 0.4f : kind == 1 ? 1.1f : 1f);
            s.gunHand60 = hand.side;
            if (now < s.gunReady60 || s.gunTriggerDown60) return;
            var muzzle = Muzzle60(gun);
            Vector3 to = (s.gunAimAt60 - muzzle.position);
            float off = Vector3.Angle(muzzle.forward, to);
            if (off > 35f && now - s.gunReady60 < 1.2f) return;                                          // still bringing it round (0.61: he doesn't wait forever on it)
            if (!ClearShot60(c, gun, muzzle.position, s.gunAimAt60, pc)) return;
            // fire
            s.gunVel60 = gun.physicBody != null ? gun.physicBody.angularVelocity : Vector3.zero;
            s.gunItems60 = Item.allActive != null ? Item.allActive.Count : 0;
            s.gunFiredAt60 = now; s.gunPlayerHp60 = pc.currentHealth;
            bool pulled = false;
            { if (On("gun60.fire")) try { pulled = PullTrigger60(gun, hand, true); } catch (System.Exception __ge) { Fail42("gun60.fire", __ge); } }
            s.gunTriggerDown60 = pulled; s.gunTriggerUp60 = now + 0.09f;
            s.gunCheck60 = now + 0.12f;                                                                  // 0.61: if the gun didn't go off by itself, he fires it anyway
            s.gunBurst60++;
            // 0.61: a sidearm fires single shots, a long gun short bursts, a sniper one careful shot - 1 to 4 s between, like the game's own gunmen
            int burst = kind == 1 ? (s.prof43 >= 0.6f ? 3 : 2) : 1;
            s.gunReady60 = s.gunBurst60 % burst == 0 ? now + (kind == 2 ? Random.Range(2.5f, 4f) : kind == 0 ? Random.Range(0.9f, 2.2f) : Random.Range(1.4f, 3f)) * (1f + s.wear44) : now + Random.Range(0.13f, 0.22f);
            NoiseAt(s, muzzle.position);
            Log($"{WhoIs(s)}: fires his {gun.data.id} at you ({d:0.0} m)");
        }

        void NoiseAt(NpcState s, Vector3 p) { Guard("gun60.noise", () => { try { NoiseManager.AddNoise(p, 1f, s.creature); } catch { } }); }

        static bool ClearShot60(Creature c, Item gun, Vector3 from, Vector3 to, Creature target)
        {
            Vector3 d = to - from; float len = d.magnitude;
            if (len < 0.1f) return true;
            var hits = Physics.RaycastAll(from, d / len, len, ~0, QueryTriggerInteraction.Ignore);
            foreach (var h in hits)
            {
                if (h.collider == null) continue;
                if (h.collider.GetComponentInParent<Item>() == gun) continue;
                var cr = h.collider.GetComponentInParent<Creature>();
                if (cr == c) continue;
                if (cr == target) return true;
                if (cr != null && cr.factionId == c.factionId && !cr.isKilled) return false;              // won't shoot through his own
                if (cr == null && h.distance < len - 0.4f) return false;                                  // a wall in the way
            }
            return true;
        }

        void ShotCheck60(NpcState s, Item gun)
        {
            bool fired = FireableOf60(gun) != null && s.gunMiss60 < 2;
            if (!fired && gun.physicBody != null && (gun.physicBody.angularVelocity - s.gunVel60).magnitude > 2.5f) fired = true;   // recoil
            if (!fired && Item.allActive != null && Item.allActive.Count > s.gunItems60) fired = true;                               // a bullet came out
            if (!fired && Player.local != null && Player.local.creature != null && Player.local.creature.currentHealth < s.gunPlayerHp60 - 0.01f) fired = true;   // it hit you
            if (fired) { s.gunMiss60 = 0; return; }
            // 0.61: the gun only listens to a player's trigger - so he fires the shot himself: the gun's own sound and flash, a real bullet's path
            s.gunMiss60++;
            { if (On("gun61.shot")) try { OwnShot61(s, gun); } catch (System.Exception __ge) { Fail42("gun61.shot", __ge); } }
        }

        /// A shot fired for a gun that won't take an NPC's trigger: its own fire sound and muzzle flash if it has them
        /// (a real gunshot recording if not), a straight bullet path with his aim's spread, a wound where it lands.
        void OwnShot61(NpcState s, Item gun)
        {
            var muzzle = Muzzle60(gun);
            Vector3 from = muzzle.position, dir = (s.gunAimAt60 - from).normalized;
            // sound
            bool played = false;
            foreach (var a in gun.GetComponentsInChildren<AudioSource>(true))
            {
                if (a == null || a.clip == null) continue;
                string n = (a.clip.name + " " + a.gameObject.name).ToLowerInvariant();
                if (Has60(n, new[] { "reload", "empty", "dry", "click", "mag", "slide", "cock", "holster", "grab", "drop", "case", "shell" })) continue;
                if (!Has60(n, new[] { "shot", "fire", "bang", "shoot", "blast", "gun" })) continue;
                a.PlayOneShot(a.clip, Mathf.Max(0.6f, a.volume)); played = true; break;
            }
            if (!played) Sfx.Play("NRE_Gunshot", muzzle, 1f, Random.Range(0.94f, 1.06f));
            foreach (var ps in gun.GetComponentsInChildren<ParticleSystem>(true))
                if (ps != null && Has60(ps.gameObject.name, new[] { "muzzle", "flash", "smoke", "fire", "shot" })) { ps.gameObject.SetActive(true); ps.Play(true); }
            if (gun.physicBody != null) gun.physicBody.AddTorque(-muzzle.right * 1.5f, ForceMode.VelocityChange);   // the kick
            // the bullet
            var hits = Physics.RaycastAll(from, dir, 60f, ~0, QueryTriggerInteraction.Ignore);
            System.Array.Sort(hits, (x, y) => x.distance.CompareTo(y.distance));
            var me = s.creature;
            foreach (var h in hits)
            {
                if (h.collider == null || h.collider.GetComponentInParent<Item>() == gun) continue;
                var cr = h.collider.GetComponentInParent<Creature>();
                if (cr == me) continue;
                Sfx.Play("NRE_BulletHit", h.collider.transform, 0.9f);
                if (cr != null && !cr.isKilled)
                {
                    var rp = h.collider.GetComponentInParent<RagdollPart>();
                    bool head = rp != null && (rp.type == RagdollPart.Type.Head || rp.type == RagdollPart.Type.Neck);
                    float dmg = cr.isPlayer ? cr.maxHealth * (head ? 0.3f : 0.14f) : Mathf.Min(GunCap61(cr, rp), cr.maxHealth * (head ? 0.6f : 0.25f));
                    var hc = cr; { if (On("gun61.dmg")) try { hc.Damage(dmg); } catch (System.Exception __ge) { Fail42("gun61.dmg", __ge); } }
                    Log($"{WhoIs(s)}: his shot hits {(cr.isPlayer ? "you" : cr.name)}{(head ? " in the head" : "")} ({dmg:0})");
                }
                break;
            }
        }

        void DropGun60(NpcState s, Item gun, RagdollHand hand, string why)
        {
            StopAim60(s);
            if (hand != null) { if (On("gun60.drop")) try { hand.UnGrab(false); } catch (System.Exception __ge) { Fail42("gun60.drop", __ge); } }
            s.gunMiss60 = 0;
            Log($"{WhoIs(s)}: drops the {gun?.data?.id} - it {why}");
        }

        void StopAim60(NpcState s)
        {
            s.gunAiming60 = false;
            var ik = s.creature != null && s.creature.ragdoll != null ? s.creature.ragdoll.ik : null;
            if (ik != null && s.despUntil43 <= Time.time) Guard("gun60.ik", () => { ik.SetHandAnchor(s.gunHand60, null); ik.SetHandState(s.gunHand60, false, false); });
            SetMelee(s, true, 0f);
        }

        /// Every frame: the gun hand holds the barrel on his aim point.
        void GunAim60()
        {
            if (npcGuns60 == "0") return;                                                                 // 0.78: no NPC gunners
            float now = Time.time;
            for (int i = 0; i < MaxTracked; i++)
            {
                var s = pool[i];
                if (!s.active || !s.gunAiming60 || s.creature == null || s.creature.isKilled) continue;
                { if (On("gun60.aim")) try { HoldAim60(s, now); } catch (System.Exception __ge) { Fail42("gun60.aim", __ge); } }
            }
        }

        void HoldAim60(NpcState s, float now)
        {
            var c = s.creature; var ik = c.ragdoll.ik;
            var hand = Hand(c, s.gunHand60);
            var gun = hand != null && hand.grabbedHandle != null ? hand.grabbedHandle.item : null;
            if (ik == null || gun == null) { s.gunAiming60 = false; return; }
            if (s.gunAnchor60 == null) s.gunAnchor60 = new GameObject("RageEngine_GunAim").transform;
            var head = c.ragdoll.headPart != null ? c.ragdoll.headPart.transform : c.transform;
            float sg = s.gunHand60 == Side.Left ? -1f : 1f;
            Vector3 fwd = Vector3.ProjectOnPlane(c.transform.forward, Vector3.up).normalized, right = Vector3.Cross(Vector3.up, fwd);
            Vector3 eye = head.position - Vector3.up * 0.12f + right * sg * 0.12f;
            Vector3 aim = (s.gunAimAt60 - eye).normalized;
            if (Vector3.Dot(aim, fwd) < 0.2f) aim = Vector3.Slerp(fwd, aim, 0.5f).normalized;           // can't aim behind himself - he turns first
            Vector3 handPos = eye + aim * 0.48f - Vector3.up * 0.05f;
            // turn the hand so the barrel (not the hand) points along the aim
            var muzzle = Muzzle60(gun);
            Quaternion fix = Quaternion.FromToRotation(muzzle.forward, aim);
            Quaternion want = fix * hand.transform.rotation;
            float kick = now - s.gunFiredAt60 < 0.12f ? (0.12f - (now - s.gunFiredAt60)) * 2.5f : 0f;  // a little recoil
            s.gunAnchor60.position = Vector3.Lerp(s.gunAnchor60.position == Vector3.zero ? hand.transform.position : s.gunAnchor60.position, handPos + Vector3.up * kick * 0.2f - aim * kick * 0.3f, 0.35f);
            s.gunAnchor60.rotation = Quaternion.Slerp(s.gunAnchor60.rotation, want, 0.35f);
            ik.SetHandAnchor(s.gunHand60, s.gunAnchor60); ik.SetHandState(s.gunHand60, true, true);
            // face the target
            Vector3 flat = Vector3.ProjectOnPlane(s.gunAimAt60 - c.transform.position, Vector3.up);
            if (flat.sqrMagnitude > 0.01f) c.transform.rotation = Quaternion.RotateTowards(c.transform.rotation, Quaternion.LookRotation(flat), 90f * Time.deltaTime);
        }
    }
}
