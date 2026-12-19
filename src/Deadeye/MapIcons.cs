// Deadeye - the West's own symbols on the Crystal Hunt map: a feather on the Native lands' tab, a lawman's star on the Frontier's
// (the catalog can only point at the game's own icons without Unity, so the loaded sprites are swapped at runtime).
using System.Reflection;
using ThunderRoad;
using UnityEngine;

namespace Deadeye
{
    internal static class MapIcons
    {
        const BindingFlags F = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        static Sprite natives, frontier; static bool logged; static object cat; static bool noCat;
        static Sprite Make(string file)
        {
            var t = Visuals.LoadTexture(file); if (t == null) return null;
            return Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 100f);
        }
        internal static void Tick()
        {
            if (noCat) return;
            if (cat == null) { try { cat = System.Enum.Parse(typeof(Category), "MapData"); } catch { noCat = true; DeadeyeScript.Log("map icons: no MapData category"); return; } }
            if (natives == null) { natives = Make("DE_MapNatives.png"); frontier = Make("DE_MapFrontier.png"); if (natives == null) return; }
            var list = Catalog.GetDataList((Category)cat); if (list == null) return;
            var sb = logged ? null : new System.Text.StringBuilder();
            foreach (var d in list)
            {
                if (d == null) continue;
                var want = d.id == "DeadeyeNatives" ? natives : d.id == "DeadeyeFrontier" ? frontier : null; if (want == null) continue;
                for (var t = d.GetType(); t != null && t != typeof(object); t = t.BaseType)
                    foreach (var f in t.GetFields(F | BindingFlags.DeclaredOnly))
                    {
                        if (f.FieldType != typeof(Sprite)) continue;
                        var n = f.Name.ToLowerInvariant(); if (!(n.Contains("bookmark") || n.Contains("icon"))) continue;
                        if (!ReferenceEquals(f.GetValue(d), want)) { try { f.SetValue(d, want); } catch { } }
                        sb?.Append(d.id).Append('.').Append(f.Name).Append(' ');
                    }
            }
            if (sb != null) { logged = true; DeadeyeScript.Log("map icons: " + (sb.Length > 0 ? sb.ToString() : "no sprite fields on the map data")); }
        }
    }
}
