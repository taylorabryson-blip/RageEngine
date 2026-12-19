// Deadeye - the Deadeye tree's own icon in Crystal Hunt (the infuser and the skill tree screen): the Deadeye core - ten segments
// around the eye - instead of the Body tree's symbol the catalog points at (a mod can't add a new addressable icon without Unity).
// The tree's loaded sprites are swapped at runtime for DE_TreeIcon / DE_TreeIconOff.
using System.Reflection;
using ThunderRoad;
using UnityEngine;

namespace Deadeye
{
    internal static class TreeIcon
    {
        const BindingFlags F = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        static Sprite on, off; static bool logged;
        static Sprite Make(string file)
        {
            var t = Visuals.LoadTexture(file); if (t == null) return null;
            return Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 100f);
        }
        internal static void Tick()
        {
            var tree = Catalog.GetData<SkillTreeData>("Deadeye", false); if (tree == null) return;
            if (on == null) { on = Make("DE_TreeIcon.png"); off = Make("DE_TreeIconOff.png"); if (on == null) return; }
            var sb = logged ? null : new System.Text.StringBuilder();
            for (var t = tree.GetType(); t != null && t != typeof(object); t = t.BaseType)
                foreach (var f in t.GetFields(F | BindingFlags.DeclaredOnly))
                {
                    if (f.FieldType != typeof(Sprite)) continue;
                    var n = f.Name.ToLowerInvariant();
                    var want = n.Contains("disabled") || n.Contains("off") || n.Contains("locked") ? off : on;
                    if (!ReferenceEquals(f.GetValue(tree), want)) { try { f.SetValue(tree, want); } catch { } }
                    sb?.Append(f.Name).Append(' ');
                }
            if (sb != null) { logged = true; DeadeyeScript.Log("tree icon: Deadeye core set on " + (sb.Length > 0 ? sb.ToString() : "nothing (no sprite fields)")); }
        }
    }
}
