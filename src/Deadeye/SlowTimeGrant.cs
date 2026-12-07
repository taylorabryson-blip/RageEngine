// Deadeye - your slow-mo becomes Deadeye, so you need slow-mo. In Crystal Hunt slow-mo (Slow Time) normally comes with the
// Mind tree; a Deadeye run starts with it (it's in the Deadeye kit), and if you learn Deadeye some other way you're given it.
using System;
using System.Collections;
using System.Reflection;
using ThunderRoad;

namespace Deadeye
{
    internal static class SlowTimeGrant
    {
        const string SlowTimeId = "SlowTime";
        static bool gaveUp; static float nextTry;

        static IList Contents(Creature c)
        {
            var t = c.GetType();
            object cont = t.GetField("container", BindingFlags.Public | BindingFlags.Instance)?.GetValue(c)
                       ?? t.GetProperty("container", BindingFlags.Public | BindingFlags.Instance)?.GetValue(c);
            if (cont == null) return null;
            return cont.GetType().GetField("contents", BindingFlags.Public | BindingFlags.Instance)?.GetValue(cont) as IList;
        }

        internal static bool InContainer(Creature c, string id)
        {
            try
            {
                var list = Contents(c); if (list == null) return false;
                foreach (var x in list) if (x != null && (x.GetType().GetField("referenceID")?.GetValue(x) as string) == id) return true;
            }
            catch { }
            return false;
        }

        internal static void Ensure(Creature c)
        {
            if (gaveUp || UnityEngine.Time.unscaledTime < nextTry) return;
            nextTry = UnityEngine.Time.unscaledTime + 5f;
            bool has = InContainer(c, SlowTimeId);
            try { if (!has && c.HasSkill(SlowTimeId)) has = true; } catch { }
            if (has) return;
            // find the Slow Time data in the catalog and add it to the player's own container
            CatalogData data = null;
            foreach (var catName in new[] { "Spell", "Skill" })
            {
                try
                {
                    var list = Catalog.GetDataList((Category)Enum.Parse(typeof(Category), catName));
                    if (list != null) foreach (var d in list) if (d != null && d.id == SlowTimeId) { data = d; break; }
                }
                catch { }
                if (data != null) break;
            }
            if (data == null) { gaveUp = true; DeadeyeScript.Log("Slow Time not in the catalog"); return; }
            var t = c.GetType();
            object cont = t.GetField("container", BindingFlags.Public | BindingFlags.Instance)?.GetValue(c)
                       ?? t.GetProperty("container", BindingFlags.Public | BindingFlags.Instance)?.GetValue(c);
            if (cont == null) { gaveUp = true; DeadeyeScript.Log("no player container to add Slow Time to"); return; }
            foreach (var name in new[] { "AddSpellContent", "AddSkillContent" })
                foreach (var m in cont.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance))
                {
                    if (m.Name != name) continue;
                    var ps = m.GetParameters();
                    if (ps.Length == 0 || !ps[0].ParameterType.IsInstanceOfType(data)) continue;
                    var args = new object[ps.Length];
                    args[0] = data;
                    for (int i = 1; i < ps.Length; i++) args[i] = ps[i].HasDefaultValue ? ps[i].DefaultValue : null;
                    m.Invoke(cont, args);
                    DeadeyeScript.Log("gave you Slow Time (" + name + ") so your slow-mo can become Deadeye");
                    gaveUp = true;
                    return;
                }
            gaveUp = true;
            DeadeyeScript.Log("couldn't add Slow Time: no add method on the player's container");
        }
    }
}
