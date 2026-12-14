// Deadeye - extra things that light up in Deadeye:
//   Eagle Eyes (tier 3): things you can throw nearby, and treasure chests (through walls).
//   Golems: the dungeon golem isn't an NPC, but Deadeye works on him too: his crystals (weak points) glow red and can be marked,
//   and everything you throw or shoot at a mark on him locks on.
using System;
using System.Collections.Generic;
using ThunderRoad;
using UnityEngine;

namespace Deadeye
{
    internal static class Extras
    {
        // ------------------------------------------------------------------ outlines: the item's own shape, traced
        // Pass 1 draws the item's meshes invisibly, stamping the stencil. Pass 2 draws them again a little bigger, only where pass 1
        // didn't stamp - so all that shows is a clean rim around the real silhouette. Both ignore depth, so they show through walls.
        static Material maskMat, rimMat;
        static readonly MaterialPropertyBlock mpb = new MaterialPropertyBlock();
        const int StencilBit = 128;
        static bool MakeMats()
        {
            if (rimMat != null) return true;
            var sh = Shader.Find("UI/Default"); if (sh == null) return false;
            maskMat = new Material(sh) { name = "Deadeye_OutlineMask", renderQueue = 4025 };
            maskMat.SetFloat("unity_GUIZTestMode", (float)UnityEngine.Rendering.CompareFunction.Always);
            maskMat.SetFloat("_ColorMask", 0f);
            maskMat.SetFloat("_Stencil", StencilBit); maskMat.SetFloat("_StencilWriteMask", StencilBit); maskMat.SetFloat("_StencilReadMask", StencilBit);
            maskMat.SetFloat("_StencilComp", (float)UnityEngine.Rendering.CompareFunction.Always);
            maskMat.SetFloat("_StencilOp", (float)UnityEngine.Rendering.StencilOp.Replace);
            rimMat = new Material(sh) { name = "Deadeye_OutlineRim", renderQueue = 4026 };
            rimMat.SetFloat("unity_GUIZTestMode", (float)UnityEngine.Rendering.CompareFunction.Always);
            rimMat.SetFloat("_ColorMask", 15f);
            rimMat.SetFloat("_Stencil", StencilBit); rimMat.SetFloat("_StencilWriteMask", 0f); rimMat.SetFloat("_StencilReadMask", StencilBit);
            rimMat.SetFloat("_StencilComp", (float)UnityEngine.Rendering.CompareFunction.NotEqual);
            rimMat.SetFloat("_StencilOp", (float)UnityEngine.Rendering.StencilOp.Keep);
            return true;
        }

        static readonly Dictionary<Component, List<Renderer>> rendCache = new Dictionary<Component, List<Renderer>>();
        static readonly List<Type> chestTypes = new List<Type>(); static bool chestTypesFound;
        static readonly Dictionary<Item, Color> colCache = new Dictionary<Item, Color>();
        internal static void OnLevelChange() { rendCache.Clear(); colCache.Clear(); chestTypes.Clear(); chestTypesFound = false; }
        /// Outline everything under root. thickness: metres of rim on every side (each mesh grows by that much along each of its
        /// own axes, so a long thin blade gets as fat a rim as a round bottle).
        static void Outline(Component root, Color c, float thickness)
        {
            if (!rendCache.TryGetValue(root, out var list))
            {
                list = new List<Renderer>(); root.GetComponentsInChildren(false, list);
                if (rendCache.Count > 160) rendCache.Clear();
                rendCache[root] = list;
            }
            if (list.Count == 0) return;
            var rs = list;
            mpb.SetColor("_Color", c); mpb.SetColor("_BaseColor", c);
            foreach (var r in rs)
            {
                if (!(r is MeshRenderer) || !r.enabled) continue;
                var mf = r.GetComponent<MeshFilter>(); var mesh = mf != null ? mf.sharedMesh : null;
                if (mesh == null) continue;
                var m = r.localToWorldMatrix; var lb = mesh.bounds; var ls = r.transform.lossyScale;
                Vector3 grow = new Vector3(
                    1f + Mathf.Min(2.5f, thickness / Mathf.Max(0.004f, lb.extents.x * Mathf.Abs(ls.x))),
                    1f + Mathf.Min(2.5f, thickness / Mathf.Max(0.004f, lb.extents.y * Mathf.Abs(ls.y))),
                    1f + Mathf.Min(2.5f, thickness / Mathf.Max(0.004f, lb.extents.z * Mathf.Abs(ls.z))));
                var big = m * Matrix4x4.Translate(lb.center) * Matrix4x4.Scale(grow) * Matrix4x4.Translate(-lb.center);
                for (int sub = 0; sub < mesh.subMeshCount; sub++)
                {
                    Graphics.DrawMesh(mesh, m, maskMat, 0, null, sub);
                    Graphics.DrawMesh(mesh, big, rimMat, 0, null, sub, mpb);
                }
            }
        }
        /// A rim that looks the same width near or far.
        static float Rim(Vector3 at, Vector3 cam, float baseRim) => baseRim + 0.0045f * Vector3.Distance(at, cam);

        // ------------------------------------------------------------------ what gets outlined
        static readonly List<Item> items = new List<Item>();
        static readonly List<Color> itemCol = new List<Color>();
        static readonly List<Component> chests = new List<Component>(), golemParts = new List<Component>();
        internal static readonly List<Transform> golemSpots = new List<Transform>();
        internal static List<Transform> GolemSpots => golemSpots;
        static float nextScan, nextHeavy;
        static Type golemType, crystalType; static bool typesLooked;
        static readonly Color Red = new Color(1f, 0.16f, 0.1f), RoseGold = new Color(1f, 0.7f, 0.56f), Blue = new Color(0.25f, 0.6f, 1f);
        static Type breakableType; static readonly List<Component> breakables = new List<Component>();

        internal static void Late(bool active, float fade)
        {
            var pl = Player.local;
            if (!active || fade < 0.05f || pl == null || pl.head == null || pl.head.cam == null || DeadeyeScript.Level < 1 || !MakeMats()) return;
            var cam = pl.head.cam.transform; float now = Time.unscaledTime;
            if (now >= nextScan) { nextScan = now + 0.4f; Scan(pl, cam, now); }
            float a = Mathf.Clamp01(fade * 1.5f);                                     // steady: no pulsing, no dimming
            DeadeyeScript.Guard("outline.golem", () =>
            {
                var c = DeadeyeScript.LethalColor(); c.a = a;
                foreach (var g in golemParts) if (g != null) Outline(g, c, Rim(g.transform.position, cam.position, 0.012f));
            });
            if (!DeadeyeScript.EagleEyes) return;
            DeadeyeScript.Guard("outline.items", () =>
            {
                for (int i = 0; i < items.Count; i++)
                {
                    var it = items[i]; if (it == null || it.mainHandler != null || it.holder != null) continue;
                    var c = itemCol[i]; c.a = a; Outline(it, c, Rim(it.transform.position, cam.position, 0.007f));
                }
                var cc = RoseGold; cc.a = a;
                foreach (var ch in chests) if (ch != null) Outline(ch, cc, Rim(ch.transform.position, cam.position, 0.012f));
                var bc = Blue; bc.a = a;
                foreach (var br in breakables) if (br != null) Outline(br, bc, Rim(br.transform.position, cam.position, 0.01f));
            });
        }

        /// Red: something you can throw or fight with. Rose gold: healing, food, valuables.
        static Color ColorFor(Item it)
        {
            var d = it.data; if (d == null) return Red;
            string id = d.id ?? "";
            if (breakableType != null && it.GetComponentInChildren(breakableType) != null) return Blue;     // you can smash it
            if (d.type == ItemData.Type.Potion || d.type == ItemData.Type.Food || d.type == ItemData.Type.Valuable || d.type == ItemData.Type.Crystal
                || id == DeadeyeScript.SnakeOilId || id == DeadeyeScript.CigarId) return RoseGold;
            return Red;
        }

        static bool OnACreature(Transform t)
        {
            for (var p = t; p != null; p = p.parent) if (p.GetComponent<Creature>() != null) return true;
            return false;
        }

        static void Scan(Player pl, Transform cam, float now)
        {
            if (!typesLooked) { typesLooked = true; golemType = Find("ThunderRoad.Golem"); crystalType = Find("ThunderRoad.GolemCrystal"); breakableType = Find("ThunderRoad.Breakable"); }
            Vector3 cp = cam.position, fwd = cam.forward;
            if (now >= nextHeavy)
            {
                nextHeavy = now + 4f; rendCache.Clear();
                golemSpots.Clear(); golemParts.Clear(); chests.Clear(); breakables.Clear();
                if (DeadeyeScript.EagleEyes && breakableType != null)
                    DeadeyeScript.Guard("breakables.find", () =>
                    {
                        // smashable things out in the level (crates, barrels, pots...) - items are handled below
                        foreach (var o in UnityEngine.Object.FindObjectsOfType(breakableType))
                        {
                            if (!(o is Component b) || !b.gameObject.activeInHierarchy || b.GetComponentInParent<Item>() != null) continue;
                            if ((b.transform.position - cp).sqrMagnitude > 15f * 15f) continue;
                            breakables.Add(b); if (breakables.Count >= 10) break;
                        }
                    });
                DeadeyeScript.Guard("golem.find", () =>
                {
                    if (crystalType != null)
                        foreach (var o in UnityEngine.Object.FindObjectsOfType(crystalType))
                            if (o is Component c && c.gameObject.activeInHierarchy) { golemSpots.Add(c.transform); golemParts.Add(c); }
                    if (golemSpots.Count == 0 && golemType != null)
                        foreach (var o in UnityEngine.Object.FindObjectsOfType(golemType))
                            if (o is Component g)
                                foreach (var r in g.GetComponentsInChildren<Renderer>(false))
                                    if (r.name.IndexOf("crystal", StringComparison.OrdinalIgnoreCase) >= 0) { golemSpots.Add(r.transform); golemParts.Add(r.transform); }
                });
                if (DeadeyeScript.EagleEyes)
                    DeadeyeScript.Guard("chests.find", () =>
                    {
                        // treasure chests only: a component whose type is a chest (not armour, not anything on a body), out in the level
                        // the whole-scene sweep runs once per level to learn the chest types; after that only those types are looked up
                        if (!chestTypesFound)
                        {
                            chestTypesFound = true;
                            var seen = new HashSet<Type>();
                            foreach (var mb0 in UnityEngine.Object.FindObjectsOfType<MonoBehaviour>())
                            {
                                if (mb0 == null) continue; var ty = mb0.GetType(); if (!seen.Add(ty)) continue;
                                var n0 = ty.Name;
                                if ((n0.EndsWith("Chest", StringComparison.Ordinal) || n0 == "LootChest" || n0 == "TreasureChest")
                                    && n0.IndexOf("Armor", StringComparison.OrdinalIgnoreCase) < 0 && n0.IndexOf("Plate", StringComparison.OrdinalIgnoreCase) < 0) chestTypes.Add(ty);
                            }
                        }
                        foreach (var cty in chestTypes)
                        foreach (var o0 in UnityEngine.Object.FindObjectsOfType(cty))
                        {
                            var mb = o0 as MonoBehaviour;
                            if (mb == null || !mb.isActiveAndEnabled) continue;
                            var n = mb.GetType().Name;
                            if (!n.EndsWith("Chest", StringComparison.Ordinal) && n != "LootChest" && n != "TreasureChest") continue;
                            if (n.IndexOf("Armor", StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("Plate", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                            if (Vector3.Distance(mb.transform.position, cp) < 1.2f || OnACreature(mb.transform)) continue;
                            if (!chests.Contains(mb)) chests.Add(mb);
                            if (chests.Count >= 8) break;
                        }
                    });
            }
            items.Clear(); itemCol.Clear();
            if (!DeadeyeScript.EagleEyes) return;
            var all = Item.allActive; if (all == null) return;
            foreach (var it in all)
            {
                if (it == null || it.mainHandler != null || it.holder != null || it.physicBody == null || it.isFlying || it.data == null) continue;
                if (it.data.type == ItemData.Type.Wardrobe || it.data.type == ItemData.Type.Spell || it.data.type == ItemData.Type.Body) continue;
                if (it.physicBody.mass > 12f || OnACreature(it.transform)) continue;
                Vector3 d = it.transform.position - cp; float dist = d.magnitude;
                if (dist < 0.6f || dist > 15f || Vector3.Dot(fwd, d / dist) < 0.3f) continue;     // never on your own face
                if (!colCache.TryGetValue(it, out var ic)) { if (colCache.Count > 256) colCache.Clear(); colCache[it] = ic = ColorFor(it); }
                items.Add(it); itemCol.Add(ic);
                if (items.Count >= 12) break;
            }
        }

        static Type Find(string full)
        {
            foreach (var a in AppDomain.CurrentDomain.GetAssemblies())
            {
                try { var t = a.GetType(full, false); if (t != null) return t; } catch { }
            }
            return null;
        }
    }
}
