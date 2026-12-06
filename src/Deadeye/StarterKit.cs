// Deadeye - adds a "Deadeye" choice to Crystal Hunt's starting kits (Deadeye crystal + throwing daggers).
// The game mode isn't overwritten: the choice is added to its list at runtime, so other mods and game updates are left alone.
using System;
using System.Collections;
using System.Reflection;
using ThunderRoad;

namespace Deadeye
{
    internal static class StarterKit
    {
        internal const string ContainerId = "CrystalHuntStartingEquipmentDeadeye";
        static bool done;

        internal static void TryAdd()
        {
            if (done) return;
            object gmCat;
            try { gmCat = Enum.Parse(typeof(Category), "GameMode"); } catch { done = true; DeadeyeScript.Log("starter kit: no GameMode catalog category"); return; }
            var list = Catalog.GetDataList((Category)gmCat);
            if (list == null || list.Count == 0) return;                     // catalog not ready yet; try again later
            done = true;
            bool have = false;
            var cons = Catalog.GetDataList(Category.Container);
            if (cons != null) foreach (var x in cons) if (x != null && x.id == ContainerId) { have = true; break; }
            if (!have) { DeadeyeScript.Log("starter kit container not loaded"); return; }
            foreach (var d in list)
            {
                if (d == null || d.id != "CrystalHunt") continue;
                var f = d.GetType().GetField("playerInventoryStart", BindingFlags.Public | BindingFlags.Instance);
                if (!(f?.GetValue(d) is IList starts) || starts.Count == 0) { DeadeyeScript.Log("starter kit: CrystalHunt has no playerInventoryStart list"); return; }
                foreach (var s in starts) if ((s.GetType().GetField("containerID")?.GetValue(s) as string) == ContainerId) return;
                var template = starts[1 < starts.Count ? 1 : 0];                // Body's entry
                var t = template.GetType();
                var mine = Activator.CreateInstance(t);
                foreach (var fi in t.GetFields(BindingFlags.Public | BindingFlags.Instance)) fi.SetValue(mine, fi.GetValue(template));
                Set(t, mine, "containerID", ContainerId);
                Set(t, mine, "titleTextID", null);
                Set(t, mine, "titleText", "Deadeye");
                Set(t, mine, "descriptionTextID", null);
                Set(t, mine, "descriptionText", "Start with the Deadeye crystal core and a pouch of throwing daggers. Slow the world, mark your targets, let them fly.");
                starts.Add(mine);
                DeadeyeScript.Log("added the Deadeye starting kit to Crystal Hunt");
                return;
            }
        }
        static void Set(Type t, object o, string field, object v) { var f = t.GetField(field); if (f != null) f.SetValue(o, v); }
    }
}
