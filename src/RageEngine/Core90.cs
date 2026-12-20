// Rage Engine 0.90 - small shared helpers that used to live in files that were cut in the 0.90 rework.
using System;
using ThunderRoad;
using UnityEngine;

namespace RageEngine
{
    public sealed partial class RageEngineScript
    {
        static bool Contains(string s, string sub) => s != null && s.IndexOf(sub, StringComparison.OrdinalIgnoreCase) >= 0;

        static ItemData FindItem(Func<ItemData, bool> pred)
        {
            var list = Catalog.GetDataList(Category.Item);
            if (list == null) return null;
            foreach (var cd in list) if (cd is ItemData d && pred(d)) return d;
            return null;
        }

        static float megaAt90 = -1f; static bool mega90;
        /// 0.90: the player's gun is a monster (rocket / launcher / nuke / minigun / railgun / anti-materiel / .50 BMG).
        /// The only thing that still pops a super soldier's head or blows his limbs off.
        internal static bool Mega90()
        {
            if (Time.time - megaAt90 < 0.25f) return mega90;
            megaAt90 = Time.time; mega90 = false;
            var g = PlayerGunItem65();
            if (g == null || g.data == null) return false;
            string n = ((g.data.id ?? "") + " " + (g.data.displayName ?? "")).ToLowerInvariant();
            foreach (var k in new[] { "nuke", "mega", "rocket", "rpg", "launcher", "bazooka", "grenade", "minigun", "gatling", "railgun", "cannon", "antimateriel", "anti-materiel", "anti materiel", "antimaterial", "barrett", "m82", ".50 bmg", "50bmg", "50 cal", "50cal", "explosive" })
                if (n.Contains(k)) { mega90 = true; break; }
            return mega90;
        }

        static readonly System.Collections.Generic.Dictionary<int, int> faction90 = new System.Collections.Generic.Dictionary<int, int>();
        /// Which faction (1 Eraden, 2 Outlaws, 3 Wildfolk, 4 The Eye, 5 Rakta, 6 Sentari, 7 Khar-Tib, 0 other) - from the game's faction name.
        internal static int FactionOf56(Creature c)
        {
            if (c == null) return 0;
            int id = c.factionId;
            if (faction90.TryGetValue(id, out int t)) return t;
            string n = (FactionName28(id) ?? "").ToLowerInvariant();
            t = n.Contains("eraden") || n.Contains("soldier") ? 1 : n.Contains("outlaw") || n.Contains("bandit") || n.Contains("pirate") || n.Contains("scaveng") ? 2
              : n.Contains("wild") || n.Contains("tribal") || n.Contains("druid") ? 3 : n.Contains("eye") || n.Contains("cult") ? 4 : n.Contains("rakta") ? 5
              : n.Contains("sentar") ? 6 : n.Contains("khar") || n.Contains("tib") || n.Contains("desert") ? 7 : 0;
            faction90[id] = t;
            return t;
        }
    }
}
