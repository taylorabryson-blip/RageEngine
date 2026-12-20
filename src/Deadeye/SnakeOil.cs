// Deadeye - the snake oil bottle looks like one. The item still uses the game's health potion for its physics and handles; what
// you see is Deadeye's own patent-medicine bottle (tools/deadeye/snakeoil.py: aqua glass, cork, Dr. Clark's paper label), put in
// place of the potion's drawing and sized to it.
using System.Collections.Generic;
using System.Reflection;
using ThunderRoad;
using UnityEngine;

namespace Deadeye
{
    /// The liquid in a snake oil bottle (the game's potion liquid container, read by reflection).
    internal static class SnakeOilDrink
    {
        const BindingFlags F = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        internal static readonly HashSet<Item> used = new HashSet<Item>();
        static readonly Dictionary<Item, float> last = new Dictionary<Item, float>(), drunk = new Dictionary<Item, float>();
        static readonly Dictionary<System.Type, FieldInfo> field = new Dictionary<System.Type, FieldInfo>();
        static bool logged;
        /// Liquid left in the bottle, or -1 if it can't be read.
        internal static float Level(Item it)
        {
            foreach (var c in it.GetComponentsInChildren<Component>(true))
            {
                if (c == null) continue; var ty = c.GetType();
                if (!(ty.Name.Contains("Liquid") || ty.Name.Contains("Potion"))) continue;
                if (!field.TryGetValue(ty, out var f))
                {
                    f = null;
                    foreach (var x in ty.GetFields(F))
                    {
                        var n = x.Name.ToLowerInvariant();
                        if (x.FieldType == typeof(float) && n.Contains("level") && !n.Contains("max")) { f = x; break; }
                    }
                    field[ty] = f;
                    if (!logged) { logged = true; DeadeyeScript.Log($"snake oil: liquid read from {ty.Name}.{f?.Name ?? "(nothing)"}"); }
                }
                if (f != null) return (float)f.GetValue(c);
            }
            return -1f;
        }
        /// Called while the bottle is at your mouth: how much you've drunk from it so far.
        internal static float Drank(Item it, float lvl)
        {
            if (last.TryGetValue(it, out var was) && lvl < was) drunk[it] = (drunk.TryGetValue(it, out var d) ? d : 0f) + (was - lvl);
            last[it] = lvl;
            return drunk.TryGetValue(it, out var t) ? t : 0f;
        }
        /// Away from your mouth, what pours out is lost, not drunk.
        internal static void Watch()
        {
            if (last.Count == 0) return;
            var keys = new List<Item>(last.Keys);
            foreach (var it in keys)
            {
                if (it == null) { last.Remove(it); drunk.Remove(it); used.Remove(it); continue; }
                bool atMouth = false;
                var head = Player.local != null ? Player.local.head : null;
                if (head != null) atMouth = Vector3.Distance(it.transform.position, head.transform.position - head.transform.up * 0.08f) < 0.2f;
                if (!atMouth) { float l = Level(it); if (l >= 0f) last[it] = l; }
            }
        }
    }

    internal static class SnakeOilLook
    {
        static readonly HashSet<Item> done = new HashSet<Item>();
        static float next;
        internal static void Tick()
        {
            if (Time.unscaledTime < next) return; next = Time.unscaledTime + 0.5f;
            var all = Item.allActive; if (all == null) return;
            done.RemoveWhere(i => i == null);
            foreach (var it in all)
            {
                if (it == null || it.data == null || done.Contains(it)) continue;
                if (it.data.id == DeadeyeScript.SnakeOilId) { done.Add(it); DeadeyeScript.Guard("snakeoil.look", () => Dress(it)); }
                else if (it.data.id == DeadeyeScript.CigarId) { done.Add(it); DeadeyeScript.Guard("cigar.look", () => DressCigar(it)); }
            }
        }
        /// The cigar: the apple it is built on is hidden and our cigar drawn where it was, lying along its longest side.
        static void DressCigar(Item it)
        {
            if (!Gear.Prop("Prop_Cigar", out var mesh, out var mat)) { DeadeyeScript.Log("cigar: no model"); return; }
            Bounds b = default; bool any = false;
            foreach (var r in it.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null || r.name.StartsWith("Deadeye") || r is ParticleSystemRenderer) continue;
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
                r.enabled = false;
            }
            var go = new GameObject("Deadeye_Cigar"); var t = go.transform; t.SetParent(it.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh; var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat;
            if (any) t.localPosition = it.transform.InverseTransformPoint(b.center);
        }
        static bool IsCork(Transform t, Transform root)
        {
            for (; t != null && t != root; t = t.parent) { var n = t.name.ToLowerInvariant(); if (n.Contains("cork") || n.Contains("lid") || n.Contains("cap") || n.Contains("stopper")) return true; }
            return false;
        }
        static bool listed;
        static void Dress(Item it)
        {
            int corks = 0;
            if (!listed) { listed = true; var sb = new System.Text.StringBuilder(); foreach (var r in it.GetComponentsInChildren<Renderer>(true)) sb.Append(r.name).Append(' '); DeadeyeScript.Log("snake oil: potion parts " + sb); }
            if (!Gear.Prop("Prop_SnakeOil", out var mesh, out var mat)) return;
            if (!Gear.Prop("Prop_SnakeOilCork", out var corkMesh, out _)) corkMesh = null;
            // the potion's own drawing: hide it, and take its size and centre
            Bounds b = default; bool any = false;
            foreach (var r in it.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null || r.name.StartsWith("Deadeye") || r is ParticleSystemRenderer) continue;
                if (IsCork(r.transform, it.transform)) { corks++; continue; }                     // the game's cork stays: it still pops
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
                r.enabled = false;
            }
            var go = new GameObject("Deadeye_SnakeOil"); var t = go.transform;
            t.SetParent(it.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (corks == 0 && corkMesh != null)                                                // the potion had no cork of its own to keep
            {
                var cg = new GameObject("Deadeye_SnakeOilCork"); cg.transform.SetParent(t, false);
                cg.AddComponent<MeshFilter>().sharedMesh = corkMesh; cg.AddComponent<MeshRenderer>().sharedMaterial = mat;
            }
            // stand it the way the potion stands (its long side), centred where the potion was drawn
            if (any)
            {
                var lc = it.transform.InverseTransformPoint(b.center);
                var ls = it.transform.InverseTransformVector(b.size); ls = new Vector3(Mathf.Abs(ls.x), Mathf.Abs(ls.y), Mathf.Abs(ls.z));
                float tall = Mathf.Max(ls.x, Mathf.Max(ls.y, ls.z));
                Vector3 up = ls.y >= ls.x && ls.y >= ls.z ? Vector3.up : ls.z >= ls.x ? Vector3.forward : Vector3.right;
                t.localRotation = Quaternion.FromToRotation(Vector3.up, up);
                float k = tall / (corks > 0 ? 0.154f : 0.164f);                                  // our bottle: 15.4 cm, 16.4 with its cork
                t.localScale = Vector3.one * Mathf.Clamp(k, 0.5f, 2.5f);
                t.localPosition = lc;
            }
        }
    }
}
