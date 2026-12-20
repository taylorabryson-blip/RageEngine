// Rage Engine 0.90 - real icons for the syringes, injectors, vials and toxin oils in the item book.
// The items are clones of vanilla items, so the game would show the base item's icon. While a menu canvas is open near
// you, every item-book entry that belongs to one of ours gets its own rendered icon (Textures/Icons/RE_Icon_<id>.png)
// put on its icon image. Everything goes through reflection on the UI, so a game build that lays the book out
// differently just keeps its own icons. Costs nothing while no canvas is open near you.
using System;
using System.Collections.Generic;
using System.Reflection;
using ThunderRoad;
using UnityEngine;
using Object = UnityEngine.Object;

namespace RageEngine
{
    public sealed partial class RageEngineScript
    {
        static readonly Dictionary<string, Texture2D> icons90 = new Dictionary<string, Texture2D>();
        static readonly Dictionary<string, Sprite> sprites90 = new Dictionary<string, Sprite>();
        static readonly Dictionary<Type, MemberInfo> itemMember90 = new Dictionary<Type, MemberInfo>();
        static Canvas[] canvases90 = new Canvas[0];
        static float nextCanvasScan90, nextIconPass90;
        static readonly List<MonoBehaviour> uiTmp90 = new List<MonoBehaviour>();

        static bool HasIcon90(string id) => id != null && (id.StartsWith("RE_Bio_") || id.StartsWith("RE_Vial_") || id.StartsWith("RE_Custom_") || id.StartsWith("RE_Oil_") || id.StartsWith("RE_Toxin_"));

        static Texture2D Icon90(string id)
        {
            if (icons90.TryGetValue(id, out var t)) return t;
            t = null;
            try
            {
                string p = System.IO.Path.Combine(modFolder ?? "", "Textures", "Icons", "RE_Icon_" + id + ".png");
                if (System.IO.File.Exists(p))
                {
                    t = new Texture2D(2, 2, TextureFormat.RGBA32, false) { name = "RE_Icon_" + id };
                    if (!t.LoadImage(System.IO.File.ReadAllBytes(p), false)) { Object.Destroy(t); t = null; }
                    else { t.wrapMode = TextureWrapMode.Clamp; t.filterMode = FilterMode.Bilinear; }
                }
            }
            catch { t = null; }
            return icons90[id] = t;
        }

        static Sprite Sprite90(string id, Texture2D t)
        {
            if (sprites90.TryGetValue(id, out var s) && s != null) return s;
            return sprites90[id] = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 100f);
        }

        /// The ItemData a UI element shows, if its type has one (field or property), cached per type.
        static ItemData UiItem90(MonoBehaviour mb)
        {
            var ty = mb.GetType();
            if (!itemMember90.TryGetValue(ty, out var m))
            {
                m = null;
                const BindingFlags F = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
                foreach (var f in ty.GetFields(F)) if (typeof(ItemData).IsAssignableFrom(f.FieldType)) { m = f; break; }
                if (m == null) foreach (var p in ty.GetProperties(F)) if (typeof(ItemData).IsAssignableFrom(p.PropertyType) && p.GetIndexParameters().Length == 0 && p.CanRead) { m = p; break; }
                itemMember90[ty] = m;
            }
            if (m == null) return null;
            try { return (m is FieldInfo fi ? fi.GetValue(mb) : ((PropertyInfo)m).GetValue(mb)) as ItemData; } catch { return null; }
        }

        void TickIcons90()
        {
            float now = Time.unscaledTime;
            if (now < nextIconPass90) return;
            nextIconPass90 = now + 0.5f;
            if (now >= nextCanvasScan90) { nextCanvasScan90 = now + 3f; canvases90 = Object.FindObjectsOfType<Canvas>(); }
            var cam = Player.local != null && Player.local.head != null ? Player.local.head.transform : null;
            foreach (var cv in canvases90)
            {
                if (cv == null || !cv.isActiveAndEnabled || !cv.isRootCanvas) continue;
                if (cam != null && cv.renderMode == RenderMode.WorldSpace && (cv.transform.position - cam.position).sqrMagnitude > 9f) continue;
                uiTmp90.Clear();
                cv.GetComponentsInChildren(false, uiTmp90);
                foreach (var mb in uiTmp90)
                {
                    if (mb == null) continue;
                    var d = UiItem90(mb);
                    if (d == null || !HasIcon90(d.id)) continue;
                    var tex = Icon90(d.id);
                    if (tex != null) SetIcon90(mb.transform, d.id, tex);
                }
            }
        }

        /// Puts the icon on the element's icon image: the child Image / RawImage named like "icon", else the first one that isn't a frame.
        static void SetIcon90(Transform el, string id, Texture2D tex)
        {
            Component best = null; int bestScore = -1;
            foreach (var c in el.GetComponentsInChildren<Component>(true))
            {
                if (c == null) continue;
                string tn = c.GetType().Name;
                if (tn != "RawImage" && tn != "Image") continue;
                string n = c.gameObject.name.ToLowerInvariant();
                int score = n.Contains("icon") ? 3 : n.Contains("image") || n.Contains("preview") || n.Contains("thumb") ? 2 : n.Contains("frame") || n.Contains("background") || n.Contains("border") || n.Contains("bg") ? -1 : 1;
                if (score > bestScore) { bestScore = score; best = c; }
            }
            if (best == null || bestScore < 1) return;
            var ty = best.GetType();
            try
            {
                if (ty.Name == "RawImage")
                {
                    var p = ty.GetProperty("texture");
                    if (p != null && !ReferenceEquals(p.GetValue(best), tex)) p.SetValue(best, tex);
                }
                else
                {
                    var p = ty.GetProperty("sprite"); var sp = Sprite90(id, tex);
                    if (p != null && !ReferenceEquals(p.GetValue(best), sp)) p.SetValue(best, sp);
                }
            }
            catch { }
        }
    }
}
