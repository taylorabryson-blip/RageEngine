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

        static readonly List<Renderer> rs = new List<Renderer>();
        static void Outline(Component root, Color c, float thickness)
        {
            rs.Clear(); root.GetComponentsInChildren(false, rs);
            if (rs.Count == 0) return;
            Bounds b = default; bool any = false;
            foreach (var r in rs) { if (!(r is MeshRenderer) || !r.enabled) continue; if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds); }
            if (!any) return;
            float rad = Mathf.Max(0.03f, b.extents.magnitude);
            float k = 1f + thickness / rad;
            Matrix4x4 grow = Matrix4x4.Translate(b.center) * Matrix4x4.Scale(Vector3.one * k) * Matrix4x4.Translate(-b.center);
            mpb.SetColor("_Color", c); mpb.SetColor("_BaseColor", c);
            foreach (var r in rs)
            {
                if (!(r is MeshRenderer) || !r.enabled) continue;
                var mf = r.GetComponent<MeshFilter>(); var mesh = mf != null ? mf.sharedMesh : null;
                if (mesh == null) continue;
                var m = r.localToWorldMatrix;
                for (int sub = 0; sub < mesh.subMeshCount; sub++)
                {
                    Graphics.DrawMesh(mesh, m, maskMat, 0, null, sub);
                    Graphics.DrawMesh(mesh, grow * m, rimMat, 0, null, sub, mpb);
                }
            }
        }

        // ------------------------------------------------------------------ what gets outlined
        static readonly List<Item> items = new List<Item>();
        static readonly List<Color> itemCol = new List<Color>();
        static readonly List<Component> chests = new List<Component>(), golemParts = new List<Component>();
        internal static readonly List<Transform> golemSpots = new List<Transform>();
        internal static List<Transform> GolemSpots => golemSpots;
        static float nextScan, nextHeavy;
        static Type golemType, crystalType; static bool typesLooked;
        static readonly Color Red = new Color(1f, 0.16f, 0.1f), RoseGold = new Color(1f, 0.7f, 0.56f);

        internal static void Late(bool active, float fade)
        {
            var pl = Player.local;
            if (!active || fade < 0.05f || pl == null || pl.head == null || pl.head.cam == null || DeadeyeScript.Level < 1 || !MakeMats()) return;
            var cam = pl.head.cam.transform; float now = Time.unscaledTime;
            if (now >= nextScan) { nextScan = now + 0.4f; Scan(pl, cam, now); }
            float a = fade * (0.85f + 0.15f * Mathf.Sin(now * 4f));
            DeadeyeScript.Guard("outline.golem", () =>
            {
                var c = DeadeyeScript.LethalColor(); c.a = a;
                foreach (var g in golemParts) if (g != null) Outline(g, c, 0.02f);
            });
            if (!DeadeyeScript.EagleEyes) return;
            DeadeyeScript.Guard("outline.items", () =>
            {
                for (int i = 0; i < items.Count; i++)
                {
                    var it = items[i]; if (it == null || it.mainHandler != null || it.holder != null) continue;
                    var c = itemCol[i]; c.a = a; Outline(it, c, 0.012f);
                }
                var cc = RoseGold; cc.a = a;
                foreach (var ch in chests) if (ch != null) Outline(ch, cc, 0.03f);
            });
        }

        /// Red: something you can throw or fight with. Rose gold: healing, food, valuables.
        static Color ColorFor(Item it)
        {
            var d = it.data; if (d == null) return Red;
            string id = d.id ?? "";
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
            if (!typesLooked) { typesLooked = true; golemType = Find("ThunderRoad.Golem"); crystalType = Find("ThunderRoad.GolemCrystal"); }
            Vector3 cp = cam.position, fwd = cam.forward;
            if (now >= nextHeavy)
            {
                nextHeavy = now + 2f;
                golemSpots.Clear(); golemParts.Clear(); chests.Clear();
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
                        foreach (var mb in UnityEngine.Object.FindObjectsOfType<MonoBehaviour>())
                        {
                            if (mb == null || !mb.isActiveAndEnabled) continue;
                            var n = mb.GetType().Name;
                            if (!n.EndsWith("Chest", StringComparison.Ordinal) && n != "LootChest" && n != "TreasureChest") continue;
                            if (n.IndexOf("Armor", StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("Plate", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                            if (Vector3.Distance(mb.transform.position, cp) < 1.2f || OnACreature(mb.transform)) continue;
                            if (!chests.Contains(mb)) chests.Add(mb);
                            if (chests.Count >= 16) break;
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
                items.Add(it); itemCol.Add(ColorFor(it));
                if (items.Count >= 30) break;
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
