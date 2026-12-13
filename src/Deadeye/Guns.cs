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
                m = Spawner(gun);
                if (m == null)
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
            if (fireDir.TryGetValue(gun, out var ld)) d = gun.transform.TransformDirection(ld);
        }

        // ------------------------------------------------------------------ the gun's own bullet: gun mods (VY's guns and others) fire by spawning a
        // bullet item from an ItemSpawner at the barrel. We read which item that is, so Deadeye can catch it and fire more of the same.
        static readonly Dictionary<Item, string> bulletIds = new Dictionary<Item, string>();
        static readonly Dictionary<Item, Transform> spawners = new Dictionary<Item, Transform>();
        static readonly string[] notBullet = { "casing", "shell", "case", "loader", "pouch", "mag", "clip", "ammo" };

        static Transform Spawner(Item gun)
        {
            if (spawners.TryGetValue(gun, out var t)) return t;
            t = null; string id = null; int best = -1;
            foreach (var mb in gun.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (mb == null || mb.GetType().Name != "ItemSpawner") continue;
                var ty = mb.GetType();
                string sid = null;
                foreach (var fn in new[] { "referenceId", "itemId" })
                {
                    sid = ty.GetField(fn)?.GetValue(mb) as string ?? ty.GetProperty(fn)?.GetValue(mb) as string;
                    if (!string.IsNullOrEmpty(sid)) break;
                }
                if (string.IsNullOrEmpty(sid)) continue;
                string low = sid.ToLowerInvariant();
                if (low.Contains("casing") || low.Contains("shell") || low.Contains("loader") || low.Contains("pouch") || low.Contains("mag")) continue;   // what's ejected, not fired
                int score = low.Contains("pellet") || low.Contains("bullet") ? 3 : low.EndsWith("_fire") || low.Contains("shot") || low.Contains("slug") ? 2 : low.Contains("fire") ? 1 : 0;
                if (Catalog.GetData<ItemData>(sid, false) == null) score -= 10;           // an ammo type that isn't installed
                if (score > best) { best = score; t = mb.transform; id = sid; }
            }
            spawners[gun] = t;
            if (id != null) { bulletIds[gun] = id; DeadeyeScript.Log($"{gun.data?.id} fires '{id}'"); }
            if (spawners.Count > 64) { spawners.Clear(); bulletIds.Clear(); }
            return t;
        }

        /// Red Dead's own shot for this kind of gun (Sounds/DE_Shot*), else the plain revolver shot.
        static readonly string[] rifleWords = { "rifle", "carbine", "winchester", "sniper", "musket", "repeater", "springfield", "lancaster", "henry", "litchfield", "evans", "bolt" };
        static readonly string[] pistolWords = { "pistol", "mauser", "volcanic", "glock", "beretta", "deagle", "handgun", "semiauto", "m1899", "flintlock" };
        internal static string ShotSound(Item gun)
        {
            string key = "DE_ShotRevolver";
            if (Pellets(gun)) key = "DE_ShotShotgun";
            else
            {
                var id = ((gun?.data?.id ?? "") + " " + (gun?.data?.displayName ?? "")).ToLowerInvariant();
                if (id.Contains("shotgun") || id.Contains("sawed") || id.Contains("blunderbuss")) key = "DE_ShotShotgun";
                else foreach (var w in rifleWords) if (id.Contains(w)) { key = "DE_ShotRifle"; break; }
                if (key == "DE_ShotRevolver") foreach (var w in pistolWords) if (id.Contains(w)) { key = "DE_ShotPistol"; break; }
            }
            return Sfx.Has(key) ? key : "DE_Gunshot";
        }

        /// A shotgun fires a spread of pellets per pull.
        internal static bool Pellets(Item gun) { var id = BulletId(gun); return id != null && id.ToLowerInvariant().Contains("pellet"); }

        /// The item id this gun fires (from its bullet spawner, or learned from a bullet we caught). Null for ray guns.
        internal static string BulletId(Item gun)
        {
            if (gun == null) return null;
            Spawner(gun);
            return bulletIds.TryGetValue(gun, out var id) ? id : null;
        }
        static readonly Dictionary<Item, Vector3> fireDir = new Dictionary<Item, Vector3>();
        internal static void Learn(Item gun, Item bullet, float speed)
        {
            if (gun == null || bullet == null || bullet.data == null) return;
            if (bullet.physicBody != null && speed > 15f && !Pellets(gun))             // a single bullet's path is the barrel's true line
                fireDir[gun] = gun.transform.InverseTransformDirection(bullet.physicBody.velocity.normalized);
            if (!bulletIds.ContainsKey(gun)) bulletIds[gun] = bullet.data.id;
            if (speed > 20f) speeds[gun] = speed;
        }
        static readonly Dictionary<Item, float> speeds = new Dictionary<Item, float>();
        internal static float Speed(Item gun) => gun != null && speeds.TryGetValue(gun, out var v) ? v : 90f;

        // bullets Deadeye steered or fired for you: their hits are yours
        static readonly Dictionary<Item, float> ours = new Dictionary<Item, float>();
        internal static void Ours(Item b) { if (b == null) return; ours[b] = Time.unscaledTime; lastPlayerShot = Time.unscaledTime; if (ours.Count > 128) ours.Clear(); }
        static bool IsOurs(Item b) => b != null && ours.TryGetValue(b, out var t) && Time.unscaledTime - t < 5f;

        static readonly Dictionary<Item, float> caught = new Dictionary<Item, float>();
        internal static void NoteCaught(Item gun) { if (gun != null) caught[gun] = Time.unscaledTime; }
        internal static bool CaughtSince(Item gun, float t) => gun != null && caught.TryGetValue(gun, out var c) && c >= t - 0.01f;

        // trigger pulls waiting for their bullet to appear
        internal static readonly Dictionary<Item, float> shotAt = new Dictionary<Item, float>();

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
                if (IsOurs(src)) { byPlayer = true; return true; }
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
        /// The rounds in a gun, read from its own script: Deadeye only fires the extra shots (fanning, rapid fire) the gun really has,
        /// and takes each one out of it. A gun whose count can't be found gets no extra shots: only its own bullets, which it pays for itself.
        internal static class Ammo
        {
            sealed class Counter { public object owner; public System.Reflection.FieldInfo f; public System.Reflection.PropertyInfo p; }
            static readonly Dictionary<Item, Counter> found = new Dictionary<Item, Counter>();
            static readonly string[] want = { "currentammo", "ammocount", "currentrounds", "roundsleft", "roundsloaded", "loadedrounds", "bulletsleft", "bulletcount", "shotsleft", "ammo", "rounds", "bullets", "loaded", "cartridges", "chambered" };
            static readonly string[] skip = { "max", "capacity", "id", "type", "size", "total", "per", "spare", "reserve", "index" };
            static Counter Find(Item gun)
            {
                if (found.TryGetValue(gun, out var c)) return c;
                c = null; int bestRank = int.MaxValue;
                const System.Reflection.BindingFlags F = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
                foreach (var mb in gun.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (mb == null || mb is Item) continue;
                    var ty = mb.GetType(); if (ty.Namespace != null && ty.Namespace.StartsWith("UnityEngine")) continue;
                    foreach (var f in ty.GetFields(F))
                        if (f.FieldType == typeof(int)) Consider(mb, f, null, f.Name, ref c, ref bestRank);
                    foreach (var p in ty.GetProperties(F))
                        if (p.PropertyType == typeof(int) && p.CanRead && p.CanWrite && p.GetIndexParameters().Length == 0) Consider(mb, null, p, p.Name, ref c, ref bestRank);
                }
                found[gun] = c;
                DeadeyeScript.Log(c != null ? $"ammo: {Name(gun)} counts rounds in {c.owner.GetType().Name}.{(c.f != null ? c.f.Name : c.p.Name)} = {Get(c)}"
                                            : $"ammo: {Name(gun)} has no round count Deadeye can read - only its own shots are guided");
                return c;
            }
            static void Consider(object owner, System.Reflection.FieldInfo f, System.Reflection.PropertyInfo p, string name, ref Counter c, ref int bestRank)
            {
                var n = name.ToLowerInvariant().Trim('_', 'm');
                foreach (var s in skip) if (n.Contains(s)) return;
                for (int r = 0; r < want.Length; r++)
                    if (n == want[r] || n.EndsWith(want[r]))
                    {
                        if (r < bestRank) { bestRank = r; c = new Counter { owner = owner, f = f, p = p }; }
                        return;
                    }
            }
            static int Get(Counter c) { try { return c.f != null ? (int)c.f.GetValue(c.owner) : (int)c.p.GetValue(c.owner); } catch { return 0; } }
            static void Set(Counter c, int v) { try { if (c.f != null) c.f.SetValue(c.owner, v); else c.p.SetValue(c.owner, v); } catch { } }
            /// Rounds left in the gun, or -1 if it can't be read.
            internal static int Left(Item gun) { if (gun == null) return -1; var c = Find(gun); return c == null || c.owner == null ? -1 : Get(c); }
            /// Takes one round for a Deadeye shot. False: the gun is empty, or its rounds can't be counted.
            internal static bool Take(Item gun)
            {
                var c = gun != null ? Find(gun) : null; if (c == null || c.owner == null) return false;
                int n = Get(c); if (n <= 0) return false;
                Set(c, n - 1); return true;
            }
        }

        internal static void Tick()
        {
            var pl = Player.local; if (pl == null || pl.creature == null) return;
            for (int s = 0; s < 2; s++)
            {
                var h = s == 0 ? pl.creature.handRight : pl.creature.handLeft;
                bool down = false;
                if (h != null && h.playerHand != null && h.playerHand.controlHand != null && h.grabbedHandle != null && h.grabbedHandle.item != null && IsGun(h.grabbedHandle.item))
                {
                    var it = h.grabbedHandle.item;
                    bool grip = (it.mainHandleRight == null && it.mainHandleLeft == null) || h.grabbedHandle == it.mainHandleRight || h.grabbedHandle == it.mainHandleLeft;
                    down = grip && h.playerHand.controlHand.usePressed;
                }
                if (down && !was[s]) { lastPlayerShot = Time.unscaledTime; shotAt[h.grabbedHandle.item] = Time.unscaledTime; Marks.GunTrigger(h.grabbedHandle.item); }
                was[s] = down;
            }
        }
    }
}
