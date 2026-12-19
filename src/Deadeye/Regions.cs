// Deadeye - the West's own places on the Crystal Hunt map (data in mod/Deadeye/Levels, MapData, EnemyConfigs; made by
// tools/deadeye/regions.py). The game picks each day's arena pins from its CrystalHuntLevelInstancesModule.arenasLevelInfo list,
// so Native Canyon and Frontier Town are added to that list - like the Rakta dojo or the Khar-Tib desert - and one more arena is
// allowed per day so they don't push the others out. All by reflection: if a game update renames something, this just logs it.
using System;
using System.Collections;
using System.Reflection;
using ThunderRoad;
using UnityEngine;

namespace Deadeye
{
    public sealed partial class DeadeyeScript
    {
        [ModOptionCategory(CatExtras, 1), ModOptionOrder(4)]
        [ModOption("West on the Crystal Hunt map", "Native Canyon and Frontier Town show up on the Crystal Hunt map as their own places (their own map tabs), like the Rakta or Khar-Tib arenas. Applies from the next day on the map.", defaultValueIndex = 1)]
        public static bool westRegions = true;
    }

    internal static class Regions
    {
        const BindingFlags F = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        static bool done;
        static readonly (string level, string config)[] places = { ("DeadeyeNativeCanyon", "DeadeyeNatives"), ("DeadeyeFrontierTown", "DeadeyeFrontier") };

        static object Get(object o, string n) { if (o == null) return null; var t = o.GetType(); var f = t.GetField(n, F); if (f != null) return f.GetValue(o); var p = t.GetProperty(n, F); return p != null && p.CanRead ? p.GetValue(o) : null; }
        static void Set(object o, string n, object v) { var t = o.GetType(); var f = t.GetField(n, F); if (f != null) { f.SetValue(o, v); return; } var p = t.GetProperty(n, F); if (p != null && p.CanWrite) p.SetValue(o, v); }

        internal static void TryAdd()
        {
            if (done || !DeadeyeScript.westRegions) return;
            IList modes = null;
            try
            {
                var cat = (Category)Enum.Parse(typeof(Category), "GameMode");
                modes = Catalog.GetDataList(cat);
            }
            catch (Exception e) { done = true; DeadeyeScript.Log("regions: no game modes in the catalog - " + e.Message); return; }
            if (modes == null || modes.Count == 0) return;                                // catalog not ready yet: try again later
            done = true;
            foreach (var gm in modes)
            {
                if (gm == null || (Get(gm, "id") as string) != "CrystalHunt") continue;
                if (!(Get(gm, "modules") is IList mods)) { DeadeyeScript.Log("regions: Crystal Hunt has no modules list"); return; }
                foreach (var m in mods)
                {
                    if (m == null || m.GetType().Name != "CrystalHuntLevelInstancesModule") continue;
                    if (!(Get(m, "arenasLevelInfo") is IList arenas)) { DeadeyeScript.Log("regions: no arena list"); return; }
                    var et = arenas.GetType().IsGenericType ? arenas.GetType().GetGenericArguments()[0] : null;
                    if (et == null) { DeadeyeScript.Log("regions: arena list type unknown"); return; }
                    int added = 0;
                    foreach (var (level, config) in places)
                    {
                        bool have = false; foreach (var a in arenas) if ((Get(a, "levelId") as string) == level) have = true;
                        if (have) continue;
                        if (Catalog.GetData<LevelData>(level, false) == null) { DeadeyeScript.Log("regions: level " + level + " isn't in the catalog"); continue; }
                        var info = Activator.CreateInstance(et);
                        Set(info, "levelId", level); Set(info, "modeId", "WaveAssault"); Set(info, "staticEnemyConfigDataId", config); Set(info, "staticLootConfigDataId", "");
                        arenas.Add(info); added++;
                    }
                    if (added > 0 && Get(m, "maxNumberOfArenasAllowedPerDay") is int mx) Set(m, "maxNumberOfArenasAllowedPerDay", mx + 1);
                    DeadeyeScript.Log($"regions: Crystal Hunt arenas now {arenas.Count} (+{added}: Native Canyon, Frontier Town)");
                    return;
                }
            }
            DeadeyeScript.Log("regions: Crystal Hunt's level module wasn't found");
        }
    }
}
