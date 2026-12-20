// Deadeye - NPCs with guns. Any enemy human that spawns may be handed a revolver (or a shotgun from the Shotgun Pack) in place of
// his weapon, and given the gunslinger brain so he really shoots. How often: the "NPC guns" setting. Needs VY's guns installed.
using System.Collections.Generic;
using ThunderRoad;
using UnityEngine;

namespace Deadeye
{
    public sealed partial class DeadeyeScript
    {
        [ModOptionCategory(CatExtras, 1), ModOptionOrder(12)]
        [ModOption("Quick draw", "NPCs carry their guns holstered on the hip and draw when the fight starts - quickdraws in a blink. Off: guns are in their hands from the start.", defaultValueIndex = 1)]
        public static bool quickDraw = true;
    }

    internal static class NpcGuns
    {
        sealed class Pending { public Creature c; public float at; public bool force, shotgun; }
        static readonly List<Pending> pending = new List<Pending>();
        static ItemData colt; static readonly List<ItemData> shotguns = new List<ItemData>(); static bool looked;
        static readonly string[] ShotgunIds = { "CoachGun", "DoubleBarrelShotgun", "SawOffShotgun", "DoubleBarrelShotgun2" };

        internal static float Chance => DeadeyeScript.npcGuns == "off" ? 0f : InWestern ? 1f : DeadeyeScript.npcGuns == "some" ? 0.3f : DeadeyeScript.npcGuns == "all" ? 1f : 0.6f;
        /// Maps with "Western" in their id: every outlaw carries iron.
        static bool InWestern
        {
            get
            {
                var id = Level.current != null && Level.current.data != null ? Level.current.data.id : null;
                return id != null && id.IndexOf("Western", System.StringComparison.OrdinalIgnoreCase) >= 0;
            }
        }

        internal static void OnSpawn(Creature c)
        {
            if (c == null || c.isPlayer || Chance <= 0f) return;
            if (c.data == null || c.data.id == null || c.data.id.IndexOf("Human", System.StringComparison.OrdinalIgnoreCase) < 0) return;
            pending.Add(new Pending { c = c, at = Time.time + 1.2f });                 // after he has drawn his own weapon
        }

        /// The Frontier: this man always carries iron (lawmen, bounty hunters, quickdraws), drawn after `delay` seconds.
        internal static void ArmNow(Creature c, bool shotgun, float delay)
        {
            if (c == null) return;
            pending.RemoveAll(p => p.c == c);
            pending.Add(new Pending { c = c, at = Time.time + delay, force = true, shotgun = shotgun });
        }

        /// A brave's own weapon, from a mod that may be installed: the first of these ids that exists, in his right hand.
        internal static void ArmWithAny(Creature c, string[] ids, float delay)
        {
            ItemData d = null; foreach (var id in ids) { d = Catalog.GetData<ItemData>(id, false); if (d != null) break; }
            if (d == null || c == null) return;
            pendingItems.Add((c, Time.time + delay, d));
        }
        static readonly List<(Creature c, float at, ItemData d)> pendingItems = new List<(Creature, float, ItemData)>();

        static void Look()
        {
            if (looked) return; looked = true;
            var items = Catalog.GetDataList(Category.Item); if (items == null) return;
            foreach (var d in items)
            {
                if (!(d is ItemData it)) continue;
                var pf = it.GetType().GetField("prefabAddress")?.GetValue(it) as string;
                if (pf == "vy.ColtPolice") colt = it;
                foreach (var id in ShotgunIds) if (it.id == id) shotguns.Add(it);
            }
            DeadeyeScript.Log($"NPC guns: revolver {(colt != null ? "yes" : "no")}, shotguns {shotguns.Count}");
        }

        internal static void Tick()
        {
            if (holstered.Count > 0) TickDraws();
            for (int i = pendingItems.Count - 1; i >= 0; i--)
            {
                var p = pendingItems[i];
                if (p.c == null || p.c.isKilled) { pendingItems.RemoveAt(i); continue; }
                if (Time.time < p.at) continue;
                pendingItems.RemoveAt(i);
                if (Guns.HeldGun(p.c) == null) Arm(p.c, p.d, null);
            }
            if (pending.Count == 0) return;
            float now = Time.time;
            for (int i = pending.Count - 1; i >= 0; i--)
            {
                var p = pending[i];
                if (p.c == null || p.c.isKilled) { pending.RemoveAt(i); continue; }
                if (now < p.at) continue;
                pending.RemoveAt(i);
                var c = p.c;
                if (Player.local != null && Player.local.creature != null && c.factionId == Player.local.creature.factionId) continue;   // friends keep theirs
                if (Guns.HeldGun(c) != null) continue;                                    // already a gunslinger
                if (!p.force && (Natives.braves.ContainsKey(c) || (Natives.Container(c) ?? "").StartsWith("DeadeyeNative"))) continue;   // braves carry their own weapons
                if (!p.force && Random.value > Chance) continue;
                Look();
                bool shotgun = shotguns.Count > 0 && (colt == null || (p.force ? p.shotgun : Random.value < 0.3f));
                var data = shotgun ? shotguns[Random.Range(0, shotguns.Count)] : colt;
                if (data == null) continue;
                Arm(c, data, shotgun ? "BrainDeadeyeShotgunner" : "BrainDeadeyeGunslinger");
            }
        }

        // ------------------------------------------------------------------ quick draw (0.35)
        // A gun goes in his hip holster, not his hand. When the fight starts he draws it - a quickdraw in a blink, anyone else in
        // a second or so - and if the game's own brain hasn't drawn it by then, Deadeye puts it in his hand.
        sealed class Holstered { public Creature c; public Item gun; public object holder; public float drawAt = -1f; public float speed; public string brain; }
        static readonly List<Holstered> holstered = new List<Holstered>();
        static readonly System.Reflection.BindingFlags F = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
        /// How fast this man draws (seconds after the fight starts): set by the Frontier for its quickdraws.
        internal static readonly Dictionary<Creature, float> drawSpeed = new Dictionary<Creature, float>();

        static Component HipHolder(Creature c)
        {
            Component best = null;
            foreach (var h in c.GetComponentsInChildren<Holder>(true))
            {
                if (h == null) continue; var n = h.name.ToLowerInvariant();
                if (!n.Contains("hip")) continue;
                if (n.Contains("right")) return h;
                best = best ?? h;
            }
            return best;
        }
        static System.Collections.IList Items(object holder) => holder?.GetType().GetField("items", F)?.GetValue(holder) as System.Collections.IList;
        static bool Call(object o, string name, Item item)
        {
            if (o == null) return false;
            foreach (var m in o.GetType().GetMethods(F))
            {
                if (m.Name != name) continue; var ps = m.GetParameters();
                if (ps.Length == 0 || !typeof(Item).IsAssignableFrom(ps[0].ParameterType)) continue;
                var args = new object[ps.Length]; args[0] = item;
                bool ok = true;
                for (int i = 1; i < ps.Length; i++) { if (ps[i].HasDefaultValue) args[i] = ps[i].DefaultValue; else if (ps[i].ParameterType == typeof(bool)) args[i] = false; else { ok = false; break; } }
                if (!ok) continue;
                try { m.Invoke(o, args); return true; } catch (System.Exception e) { DeadeyeScript.Log($"quick draw: {name} - {(e.InnerException ?? e).Message}"); return false; }
            }
            return false;
        }
        static bool InFight(Creature c) { try { return c.brain != null && c.brain.state == Brain.State.Combat; } catch { return false; } }

        /// Put the gun in his holster (true), or leave it to the hand (false: no holster, or the fight is already on).
        static bool Holster(Creature c, Item gun, string brain)
        {
            if (!DeadeyeScript.quickDraw || InFight(c)) return false;
            var h = HipHolder(c); if (h == null) return false;
            var inIt = Items(h);
            if (inIt != null)
                for (int i = inIt.Count - 1; i >= 0; i--)
                    if (inIt[i] is Item old && old != null) { if (Guns.IsGun(old)) { gun.Despawn(); return true; } Call(h, "UnSnap", old); old.Despawn(); }
            if (!Call(h, "Snap", gun)) return false;
            float sp = drawSpeed.TryGetValue(c, out var v) ? v : Random.Range(0.7f, 1.4f);
            holstered.Add(new Holstered { c = c, gun = gun, holder = h, speed = sp, brain = brain });
            return true;
        }
        static void TickDraws()
        {
            for (int i = holstered.Count - 1; i >= 0; i--)
            {
                var hs = holstered[i]; var c = hs.c;
                if (c == null || c.isKilled || hs.gun == null) { holstered.RemoveAt(i); continue; }
                if (Guns.HeldGun(c) != null) { holstered.RemoveAt(i); continue; }                 // the game's brain drew it himself
                if (!InFight(c)) { hs.drawAt = -1f; continue; }
                if (hs.drawAt < 0f) { hs.drawAt = Time.time + hs.speed; continue; }
                if (Time.time < hs.drawAt) continue;
                holstered.RemoveAt(i);
                var hand = c.handRight; if (hand == null) continue;
                var gun = hs.gun;
                if (hand.grabbedHandle != null)                                                 // his blade goes to the ground: iron comes out
                    DeadeyeScript.Guard("quickdraw.drop", () => hand.UnGrab(false));
                DeadeyeScript.Guard("quickdraw.draw", () =>
                {
                    Call(hs.holder, "UnSnap", gun);
                    var handle = gun.mainHandleRight != null ? gun.mainHandleRight : gun.handles != null && gun.handles.Count > 0 ? gun.handles[0] : null;
                    if (handle != null) hand.Grab(handle, true);
                    if (hs.brain != null && Catalog.GetData<BrainData>(hs.brain, false) != null && c.brain != null) c.brain.Load(hs.brain);
                    DeadeyeScript.Log($"quick draw: {c.data?.id} drew in {hs.speed:0.00}s");
                });
            }
        }

        static void Arm(Creature c, ItemData data, string brain)
        {
            var hand = c.handRight; if (hand == null) return;
            if (!(DeadeyeScript.quickDraw && !InFight(c) && HipHolder(c) != null))
                DeadeyeScript.Guard("npcgun.drop", () =>
                {
                    var old = hand.grabbedHandle != null ? hand.grabbedHandle.item : null;
                    if (old != null) { hand.UnGrab(false); old.Despawn(); }
                });
            data.SpawnAsync(item =>
            {
                if (item == null) return;
                if (c == null || c.isKilled) { DeadeyeScript.Guard("npcgun.despawn", () => item.Despawn()); return; }
                bool hol = false;
                if (Guns.IsGun(item)) DeadeyeScript.Guard("npcgun.holster", () => hol = Holster(c, item, brain));
                if (hol) { DeadeyeScript.Log($"holstered {data.id} on {c.data?.id}"); return; }
                if (hand.grabbedHandle != null) { DeadeyeScript.Guard("npcgun.despawn", () => item.Despawn()); return; }
                var handle = item.mainHandleRight != null ? item.mainHandleRight : item.handles != null && item.handles.Count > 0 ? item.handles[0] : null;
                if (handle == null) { DeadeyeScript.Guard("npcgun.despawn", () => item.Despawn()); return; }
                bool ok = false;
                DeadeyeScript.Guard("npcgun.grab", () => { hand.Grab(handle, true); ok = hand.grabbedHandle != null; });
                if (!ok) { DeadeyeScript.Guard("npcgun.despawn", () => item.Despawn()); return; }
                if (brain != null && Catalog.GetData<BrainData>(brain, false) != null && c.brain != null) DeadeyeScript.Guard("npcgun.brain", () => c.brain.Load(brain));
                DeadeyeScript.Log($"armed {c.data?.id} with {data.id}");
            }, hand.transform.position, hand.transform.rotation, null, false);
        }
    }
}
