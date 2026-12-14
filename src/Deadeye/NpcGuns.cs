// Deadeye - NPCs with guns. Any enemy human that spawns may be handed a revolver (or a shotgun from the Shotgun Pack) in place of
// his weapon, and given the gunslinger brain so he really shoots. How often: the "NPC guns" setting. Needs VY's guns installed.
using System.Collections.Generic;
using ThunderRoad;
using UnityEngine;

namespace Deadeye
{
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
                if (!p.force && Random.value > Chance) continue;
                Look();
                bool shotgun = shotguns.Count > 0 && (colt == null || (p.force ? p.shotgun : Random.value < 0.3f));
                var data = shotgun ? shotguns[Random.Range(0, shotguns.Count)] : colt;
                if (data == null) continue;
                Arm(c, data, shotgun ? "BrainDeadeyeShotgunner" : "BrainDeadeyeGunslinger");
            }
        }

        static void Arm(Creature c, ItemData data, string brain)
        {
            var hand = c.handRight; if (hand == null) return;
            DeadeyeScript.Guard("npcgun.drop", () =>
            {
                var old = hand.grabbedHandle != null ? hand.grabbedHandle.item : null;
                if (old != null) { hand.UnGrab(false); old.Despawn(); }
            });
            data.SpawnAsync(item =>
            {
                if (item == null) return;
                if (c == null || c.isKilled || hand.grabbedHandle != null) { DeadeyeScript.Guard("npcgun.despawn", () => item.Despawn()); return; }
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
