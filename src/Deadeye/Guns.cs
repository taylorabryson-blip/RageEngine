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

        // ------------------------------------------------------------------ no flying: for a moment after a hit, body parts can't move faster than a real hit would push them
        sealed class CalmWin { public float until, cap; }
        static readonly Dictionary<Creature, CalmWin> calm = new Dictionary<Creature, CalmWin>();
        internal static void Calm(Creature c, float cap)
        {
            if (c == null) return;
            if (calm.TryGetValue(c, out var w)) { w.until = Time.unscaledTime + 0.4f; w.cap = Mathf.Min(w.cap, cap); }
            else calm[c] = new CalmWin { until = Time.unscaledTime + 0.4f, cap = cap };
        }

        static readonly List<Creature> over = new List<Creature>();
        internal static void Fixed()
        {
            if (calm.Count == 0) return;
            over.Clear();
            float now = Time.unscaledTime;
            foreach (var kv in calm)
            {
                var c = kv.Key;
                if (c == null || now > kv.Value.until || c.ragdoll == null || c.ragdoll.parts == null) { over.Add(c); continue; }
                float cap = kv.Value.cap, spin = cap * 3f;
                foreach (var p in c.ragdoll.parts)
                {
                    if (p == null || p.physicBody == null) continue;
                    var pb = p.physicBody;
                    Vector3 v = pb.velocity;
                    if (v.sqrMagnitude > cap * cap) pb.velocity = v.normalized * cap;
                    Vector3 w = pb.angularVelocity;
                    if (w.sqrMagnitude > spin * spin) pb.angularVelocity = w.normalized * spin;
                }
            }
            foreach (var c in over) calm.Remove(c);
        }

        // ------------------------------------------------------------------ trigger pulls on a gun you hold (so we know a ray gun's hit is yours)
        static readonly bool[] was = new bool[2];
        internal static float LastShot => lastPlayerShot;
        internal static void Tick()
        {
            var pl = Player.local; if (pl == null || pl.creature == null) return;
            for (int s = 0; s < 2; s++)
            {
                var h = s == 0 ? pl.creature.handRight : pl.creature.handLeft;
                bool down = false;
                if (h != null && h.playerHand != null && h.playerHand.controlHand != null && h.grabbedHandle != null && h.grabbedHandle.item != null && IsGun(h.grabbedHandle.item))
                    down = h.playerHand.controlHand.usePressed;
                if (down && !was[s]) { lastPlayerShot = Time.unscaledTime; Marks.GunTrigger(h.grabbedHandle.item); }
                was[s] = down;
            }
        }

        /// A new fast projectile that just left the barrel of a gun you're holding (either hand; gun mods spawn bullets with no thrower).
        internal static bool FromPlayersGun(Item it)
        {
            if (it == null || it.physicBody == null) return false;
            if (Time.unscaledTime - lastPlayerShot > 0.5f) return false;
            if (it.physicBody.velocity.sqrMagnitude < 225f) return false;
            var c = Player.local != null ? Player.local.creature : null; if (c == null) return false;
            foreach (var h in new[] { c.handRight, c.handLeft })
            {
                var g = h != null && h.grabbedHandle != null ? h.grabbedHandle.item : null;
                if (g == null || g == it || !IsGun(g)) continue;
                Barrel(g, out var o, out _);
                if (Vector3.Distance(it.transform.position, o) < 3f) return true;
            }
            return false;
        }
    }
}
