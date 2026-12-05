// Deadeye - gun logic. Works with gun mods: finds the barrel, knows a bullet hit from a sword hit, keeps bullets from
// launching NPCs across the room (a real round jolts a body, it doesn't throw it), and in Deadeye every shot you fire
// goes to your next painted X.
using System.Collections.Generic;
using ThunderRoad;
using UnityEngine;

namespace Deadeye
{
    internal static class Guns
    {
        static readonly Dictionary<string, bool> gunById = new Dictionary<string, bool>();
        static readonly Dictionary<Item, Transform> muzzles = new Dictionary<Item, Transform>();
        static readonly string[] gunWords = { "gun", "pistol", "rifle", "revolver", "shotgun", "smg", "carbine", "musket", "firearm", "handgun", "magnum", "uzi", "glock", "beretta", "deagle", "sniper", "colt", "winchester", "blunderbuss", "flintlock" };
        static readonly string[] bulletWords = { "bullet", "projectile", "ammo", "cartridge", "pellet", "buckshot", "slug" };
        static readonly string[] muzzleWords = { "muzzle", "barrel", "firepoint", "fire_point", "shootpoint", "shoot_point", "bulletspawn", "bullet_spawn", "projectilespawn", "spawnpoint", "fire" };

        static string Name(Item it)
        {
            var d = it.data; if (d == null) return it.name != null ? it.name.ToLowerInvariant() : "";
            return ((d.id ?? "") + " " + (d.displayName ?? "")).ToLowerInvariant();
        }
        static bool Has(string s, string[] words) { foreach (var w in words) if (s.Contains(w)) return true; return false; }

        internal static bool IsGun(Item it)
        {
            if (it == null || it.data == null) return false;
            string id = it.data.id ?? "";
            if (gunById.TryGetValue(id, out bool g)) return g;
            g = false;
            var ai = it.data.moduleAI;
            if (ai != null && ai.primaryClass == ItemModuleAI.WeaponClass.Firearm) g = true;
            else { string n = Name(it); g = Has(n, gunWords) && !n.Contains("gunpowder"); }
            gunById[id] = g;
            return g;
        }

        static bool IsBullet(Item it)
        {
            if (it == null) return false;
            if (Has(Name(it), bulletWords)) return true;
            return it.physicBody != null && it.physicBody.mass < 0.06f && it.physicBody.velocity.sqrMagnitude > 900f;
        }

        internal static Item HeldGun(Creature c)
        {
            if (c == null) return null;
            foreach (var h in new[] { c.handRight, c.handLeft })
                if (h != null && h.grabbedHandle != null && h.grabbedHandle.item != null && IsGun(h.grabbedHandle.item)) return h.grabbedHandle.item;
            return null;
        }

        /// Where the gun shoots from and which way. Gun mods usually have a "Muzzle"/"FirePoint" child; otherwise the item's own forward.
        internal static void Barrel(Item gun, out Vector3 o, out Vector3 d)
        {
            if (!muzzles.TryGetValue(gun, out var m))
            {
                m = null;
                foreach (var t in gun.GetComponentsInChildren<Transform>(true))
                {
                    string n = t.name.ToLowerInvariant();
                    if (Has(n, muzzleWords) && t != gun.transform) { m = t; if (n.Contains("muzzle")) break; }
                }
                if (m == null && gun.flyDirRef != null) m = gun.flyDirRef;
                muzzles[gun] = m;
                if (muzzles.Count > 64) muzzles.Clear();
            }
            if (m != null) { o = m.position; d = m.forward; }
            else { o = gun.transform.position; d = gun.transform.forward; }
        }

        // ------------------------------------------------------------------ is this hit a gunshot?
        static float lastPlayerShot = -10f;

        internal static bool IsGunHit(CollisionInstance hit, out bool byPlayer)
        {
            byPlayer = false;
            var col = hit.sourceCollider;
            Item src = col != null ? col.GetComponentInParent<Item>() : null;
            bool pierce = hit.damageStruct.damageType == DamageType.Pierce;
            float speed = hit.impactVelocity.magnitude;
            bool gun = false;
            if (src != null)
            {
                if (IsGun(src) || IsBullet(src)) gun = true;
                else if (pierce && speed > 45f && (src.physicBody == null || src.physicBody.mass < 0.15f)) gun = true;   // a tiny thing, very fast
                if (gun)
                {
                    var h = src.mainHandler != null ? src.mainHandler : src.lastHandler;
                    byPlayer = (h != null && h.creature != null && h.creature.isPlayer) || Time.unscaledTime - lastPlayerShot < 0.4f;
                }
            }
            else if (Time.unscaledTime - lastPlayerShot < 0.4f && (pierce || speed > 30f))
            {
                gun = true; byPlayer = true;                 // raycast guns: no bullet object, the hit lands right after your trigger pull
            }
            return gun;
        }

        // ------------------------------------------------------------------ no flying from bullets
        static readonly Dictionary<Creature, float> joltUntil = new Dictionary<Creature, float>();
        internal static void Jolt(Creature c)
        {
            if (c == null || DeadeyeScript.gunHits != "real") return;
            joltUntil[c] = Time.unscaledTime + 0.45f;
        }

        static readonly List<Creature> over = new List<Creature>();
        internal static void Fixed()
        {
            if (joltUntil.Count == 0) return;
            over.Clear();
            float now = Time.unscaledTime;
            foreach (var kv in joltUntil)
            {
                var c = kv.Key;
                if (c == null || now > kv.Value || c.ragdoll == null || c.ragdoll.parts == null) { over.Add(c); continue; }
                // a bullet hit may jolt a body ~3 m/s at most; any more came from a gun mod's huge push
                const float Cap = 3.2f, SpinCap = 10f;
                foreach (var p in c.ragdoll.parts)
                {
                    if (p == null || p.physicBody == null) continue;
                    var pb = p.physicBody;
                    Vector3 v = pb.velocity;
                    if (v.sqrMagnitude > Cap * Cap) pb.velocity = v.normalized * Cap;
                    Vector3 w = pb.angularVelocity;
                    if (w.sqrMagnitude > SpinCap * SpinCap) pb.angularVelocity = w.normalized * SpinCap;
                }
            }
            foreach (var c in over) joltUntil.Remove(c);
        }

        // ------------------------------------------------------------------ trigger pulls on a gun you hold
        static readonly bool[] was = new bool[2];
        internal static void Tick()
        {
            var pl = Player.local; if (pl == null || pl.creature == null) return;
            for (int s = 0; s < 2; s++)
            {
                var h = s == 0 ? pl.creature.handRight : pl.creature.handLeft;
                bool down = false; Item gun = null;
                if (h != null && h.playerHand != null && h.playerHand.controlHand != null && h.grabbedHandle != null && h.grabbedHandle.item != null && IsGun(h.grabbedHandle.item))
                { gun = h.grabbedHandle.item; down = h.playerHand.controlHand.usePressed; }
                if (down && !was[s])
                {
                    lastPlayerShot = Time.unscaledTime;
                    if (DeadeyeScript.state == DeadeyeScript.State.Active) Marks.GunShot(pl, gun);
                }
                was[s] = down;
            }
        }
    }
}
