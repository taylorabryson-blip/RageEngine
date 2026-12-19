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
            ScanUI();
        }

        // ---- the map screen itself: its tab images are found and given our symbols (the game loads them straight into the UI)
        static System.Type imgT; static PropertyInfo spriteP; static float nextScan; static bool uiLogged;
        static readonly System.Collections.Generic.Dictionary<System.Type, FieldInfo[]> dataFields = new System.Collections.Generic.Dictionary<System.Type, FieldInfo[]>();
        static void ScanUI()
        {
            if (Time.unscaledTime < nextScan) return; nextScan = Time.unscaledTime + 1.5f;
            if (imgT == null)
            {
                foreach (var a in System.AppDomain.CurrentDomain.GetAssemblies()) { imgT = a.GetType("UnityEngine.UI.Image", false); if (imgT != null) break; }
                if (imgT == null) return; spriteP = imgT.GetProperty("sprite");
            }
            var all = Object.FindObjectsOfType(imgT);
            foreach (var o in all)
            {
                var img = o as Component; if (img == null) continue;
                var sp = spriteP.GetValue(img) as Sprite; if (sp == null || sp == natives || sp == frontier) continue;
                var sn = sp.name ?? "";
                if (sn.IndexOf("Madlu", System.StringComparison.OrdinalIgnoreCase) < 0 && sn.IndexOf("KharTib", System.StringComparison.OrdinalIgnoreCase) < 0) continue;
                string id = OwnerId(img.transform);
                if (!uiLogged) { uiLogged = true; DeadeyeScript.Log($"map icons: tab image {sn} on {img.name} belongs to {id ?? "(no map data found)"}"); }
                if (id == "DeadeyeNatives") spriteP.SetValue(img, natives);
                else if (id == "DeadeyeFrontier") spriteP.SetValue(img, frontier);
            }
        }
        /// The map data a UI element shows: a field holding catalog data on it or on one of its parents.
        static string OwnerId(Transform t)
        {
            for (int up = 0; t != null && up < 6; up++, t = t.parent)
                foreach (var comp in t.GetComponents<Component>())
                {
                    if (comp == null) continue; var ty = comp.GetType();
                    if (!dataFields.TryGetValue(ty, out var fs))
                    {
                        var list = new System.Collections.Generic.List<FieldInfo>();
                        for (var b = ty; b != null && b != typeof(MonoBehaviour); b = b.BaseType)
                            foreach (var f in b.GetFields(F | BindingFlags.DeclaredOnly)) if (typeof(CatalogData).IsAssignableFrom(f.FieldType) || f.FieldType == typeof(string)) list.Add(f);
                        dataFields[ty] = fs = list.ToArray();
                    }
                    foreach (var f in fs)
                    {
                        var v = f.GetValue(comp); var id = v is CatalogData d ? d.id : v as string;
                        if (id == "DeadeyeNatives" || id == "DeadeyeFrontier") return id;
                    }
                }
            return null;
        }
    }
}
