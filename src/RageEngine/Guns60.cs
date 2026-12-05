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
        [ModOptionCategory("NPCs", 2), ModOptionOrder(11)]
        [ModOption("NPC guns", "How many fighters carry a gun instead of their weapon - any gun in the game, mod guns included. They aim, fire in bursts and fight with it up close. Anyone can pick one up and use it. Does nothing if there are no guns in your game.", valueSourceName = nameof(gunValues60), defaultValueIndex = 1)]
        public static string npcGuns60 = "1";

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

        /// Was this hit a gunshot? A bullet in flight, a gun's own hit (guns that shoot by ray), or something far too fast for a hand.
        internal static bool IsGunHit60(CollisionInstance hit)
        {
            if (hit == null) return false;
            float v = hit.impactVelocity.magnitude;
            var col = hit.sourceCollider;
            if (col == null) return v > 45f || hit.damageStruct.damageType == DamageType.Pierce && hit.damageStruct.damage > 0f && v < 0.01f;   // ray guns report no collider
            var it = col.GetComponentInParent<Item>();
            if (it == null) return v > 60f;
            if (IsGun60(it)) return it.mainHandler == null || Vector3.Distance(hit.contactPoint, it.transform.position) > 1.2f;   // a ray gun's hit, made by the gun itself (not a pistol-whip)
            var d = it.data;
            var ai = d != null ? d.moduleAI : null;
            if (ai != null && (ai.primaryClass == ItemModuleAI.WeaponClass.Arrow || ai.primaryClass == ItemModuleAI.WeaponClass.Bolt)) return false;   // arrows push like arrows
            if (it.mainHandler != null) return false;
            if (d != null && (Has60(d.id, BulletWords60) || Has60(d.displayName, BulletWords60)) && !Has60(d.id, new[] { "fireball", "snowball", "ballista" })) return true;
            return v > 55f;
        }

        // ================================================================== no knockback
        void GunHitStart60(CollisionInstance hit)
        {
            if (!IsGunHit60(hit)) return;
            hit.damageStruct.pushLevel = 0;                                                             // the game's own push
            var part = hit.damageStruct.hitRagdollPart;
            if (part != null && part.ragdoll != null && TryGet(part.ragdoll.creature, out var s)) { s.gunCalm60 = Time.time + 0.35f; s.gunShot60 = Time.frameCount; }
        }

        /// Every frame: anyone just shot keeps his body where it was - no part flies faster than he could move it himself.
        void GunCalm60()
        {
            float now = Time.time;
            for (int i = 0; i < MaxTracked; i++)
            {
                var s = pool[i];
                if (!s.active || s.gunCalm60 <= now || s.creature == null || s.creature.ragdoll == null || s.creature.ragdoll.parts == null) continue;
                var c = s.creature;
                float cap = c.isKilled ? 2.2f : 3f;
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
            if (s.gunLoadout60 || npcGuns60 == "0" || now - s.trackedAt < 2.6f) return;
            s.gunLoadout60 = true;
            var c = s.creature;
            if (c.isKilled || s.ally || c.ragdoll.state != Ragdoll.State.Standing) return;
            if (Random.value > (npcGuns60 == "2" ? 0.33f : 0.14f)) return;
            if (gunPool60 == null) BuildGunPool60();
            if (gunPool60 == null) return;
            var ok = gunPool60.FindAll(d => !deadGuns60.Contains(d.id));
            if (ok.Count == 0) return;
            var r = Hand(c, Side.Right);
            var held = r != null && r.grabbedHandle != null ? r.grabbedHandle.item : null;
            if (held == null || held.data == null || held.data.type != ItemData.Type.Weapon || IsGun60(held)) return;   // unarmed stays unarmed
            var l = Hand(c, Side.Left);
            var off = l != null && l.grabbedHandle != null ? l.grabbedHandle.item : null;
            if (off != null && off != held && off.data != null && off.data.type == ItemData.Type.Weapon && Random.value < 0.6f) Guard("gun60.off", () => { l.UnGrab(false); off.Despawn(); });
            Swap47(s, r, Side.Right, held, ok[Random.Range(0, ok.Count)]);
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
            if (gun == null || c.isKilled || s.knockedOut || s.surrendered || s.ally || c.ragdoll.state != Ragdoll.State.Standing || s.despUntil43 > now)
            { if (s.gunAiming60) StopAim60(s); return; }
            // a shot fired last time? (recoil, a bullet out of the barrel, or a man hit)
            if (s.gunCheck60 > 0f && now >= s.gunCheck60) { s.gunCheck60 = 0f; ShotCheck60(s, gun); if (HeldGun60(s, out hand) == null) return; }
            if (s.gunTriggerDown60 && now >= s.gunTriggerUp60) { s.gunTriggerDown60 = false; Guard("gun60.up", () => PullTrigger60(gun, hand, false)); }
            var pc = Player.local != null ? Player.local.creature : null;
            if (pc == null || pc.isKilled || pc.ragdoll == null) { if (s.gunAiming60) StopAim60(s); return; }
            var head = pc.ragdoll.headPart != null ? pc.ragdoll.headPart.transform.position : pc.transform.position + Vector3.up * 1.6f;
            Vector3 target = head - Vector3.up * (Random.value < 0.25f ? 0.05f : 0.35f);               // mostly centre mass
            float d = Vector3.Distance(c.transform.position, pc.transform.position);
            bool sees = now - s.seenAt < 1.2f;
            if (!sees || d < 2.6f || d > 35f) { if (s.gunAiming60) StopAim60(s); return; }             // up close he swings it like any weapon
            if (!s.gunAiming60) { s.gunAiming60 = true; s.gunReady60 = now + Mathf.Lerp(1.3f, 0.6f, s.prof43); s.gunBurst60 = 0; SetMelee(s, false, now + 0.6f); }
            else SetMelee(s, false, now + 0.6f);
            s.gunAimAt60 = target + Random.insideUnitSphere * Mathf.Lerp(0.45f, 0.12f, s.prof43) * Mathf.Clamp(d / 10f, 0.4f, 1.6f) * (1f + s.wear44);
            s.gunHand60 = hand.side;
            if (now < s.gunReady60 || s.gunTriggerDown60) return;
            var muzzle = Muzzle60(gun);
            Vector3 to = (s.gunAimAt60 - muzzle.position);
            if (Vector3.Angle(muzzle.forward, to) > 12f) return;                                         // still bringing it round
            if (!ClearShot60(c, gun, muzzle.position, s.gunAimAt60, pc)) return;
            // fire
            s.gunVel60 = gun.physicBody != null ? gun.physicBody.angularVelocity : Vector3.zero;
            s.gunItems60 = Item.allActive != null ? Item.allActive.Count : 0;
            s.gunFiredAt60 = now; s.gunPlayerHp60 = pc.currentHealth;
            bool pulled = false;
            Guard("gun60.fire", () => pulled = PullTrigger60(gun, hand, true));
            if (!pulled) { DropGun60(s, gun, hand, "has no trigger an NPC can pull"); return; }
            s.gunTriggerDown60 = true; s.gunTriggerUp60 = now + 0.09f;
            s.gunCheck60 = now + 0.25f;
            s.gunBurst60++;
            int burst = s.prof43 >= 0.6f ? 3 : 2;
            s.gunReady60 = s.gunBurst60 % burst == 0 ? now + Random.Range(1.4f, 2.6f) * (1f + s.wear44) : now + Random.Range(0.28f, 0.5f);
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
            bool fired = FireableOf60(gun) != null;
            if (!fired && gun.physicBody != null && (gun.physicBody.angularVelocity - s.gunVel60).magnitude > 2.5f) fired = true;   // recoil
            if (!fired && Item.allActive != null && Item.allActive.Count > s.gunItems60) fired = true;                               // a bullet came out
            if (!fired && Player.local != null && Player.local.creature != null && Player.local.creature.currentHealth < s.gunPlayerHp60 - 0.01f) fired = true;              // it hit you
            if (fired) { s.gunMiss60 = 0; return; }
            if (++s.gunMiss60 >= 3)
            {
                deadGuns60.Add(gun.data.id);
                var hand = Hand(s.creature, s.gunHand60);
                DropGun60(s, gun, hand, "won't fire in an NPC's hands");
            }
        }

        void DropGun60(NpcState s, Item gun, RagdollHand hand, string why)
        {
            StopAim60(s);
            if (hand != null) Guard("gun60.drop", () => hand.UnGrab(false));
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
            float now = Time.time;
            for (int i = 0; i < MaxTracked; i++)
            {
                var s = pool[i];
                if (!s.active || !s.gunAiming60 || s.creature == null || s.creature.isKilled) continue;
                Guard("gun60.aim", () => HoldAim60(s, now));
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
