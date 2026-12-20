// Rage Engine 0.55 / 0.90 - the best of the faction weapons and four secret relics (0.90: the rest, the loot,
// the shop and the rare finds are gone). Item book only.
//
// LOOK: every item is a clone of a vanilla item (its JSON names the vanilla prefab), so the grips, colliders, damage,
// AI handling and physics are the game's own. The vanilla renderers are hidden and our Blender model is put on in their
// place (own hitboxes from Hitbox56, the 0.55 stretch-to-fit as the fallback).
using System;
using System.Collections.Generic;
using ThunderRoad;
using UnityEngine;
using Random = UnityEngine.Random;

namespace RageEngine
{
    public partial class RageEngineScript
    {
        enum Fit55 { Blade, Treasure, Grip }

        sealed class Part55
        {
            public string mesh, tex; public bool v54; public Color col; public float smooth, glow;
            public Part55(string mesh, string tex, Color col, float smooth = 0.5f, bool v54 = false, float glow = 0f) { this.mesh = mesh; this.tex = tex; this.col = col; this.smooth = smooth; this.v54 = v54; this.glow = glow; }
        }

        sealed class Def55
        {
            public string id, faction; public Fit55 fit; public int tier; public Part55[] parts;
            public Def55(string id, string faction, Fit55 fit, int tier, params Part55[] parts) { this.id = id; this.faction = faction; this.fit = fit; this.tier = tier; this.parts = parts; }
        }

        static readonly Color Gold55 = new Color(0.84f, 0.66f, 0.28f), Brass55 = new Color(0.62f, 0.44f, 0.22f), Steel55 = new Color(0.72f, 0.74f, 0.76f),
                              Dark55 = new Color(0.12f, 0.12f, 0.14f), Enamel55 = new Color(0.08f, 0.2f, 0.62f), Violet55 = new Color(0.55f, 0.2f, 0.95f),
                              Bone57 = new Color(0.8f, 0.72f, 0.58f), Carapace57 = new Color(0.12f, 0.07f, 0.04f);


        static readonly Def55[] Defs55 =
        {
            // ---- weapons and relics
            new Def55("RE_Briarhook_Wildfolk", "Wildfolk", Fit55.Blade, 2,
                new Part55("RE_Briarhook_Wood", "ash.png", new Color(0.58f, 0.5f, 0.4f), 0.3f), new Part55("RE_Briarhook_Head", "iron.png", Steel55, 0.5f, true), new Part55("RE_Briarhook_Wrap", "leather.png", new Color(0.4f, 0.26f, 0.16f), 0.3f, true)),
            new Def55("RE_Khopesh_KharTib", "Khar-Tib", Fit55.Blade, 3,                               // 0.57: remade Kharese - bone and steel
                new Part55("RE_Khopesh_Bone", "bone.png", Bone57, 0.45f, true), new Part55("RE_Khopesh_Steel", "steel_old.png", Steel55, 0.6f), new Part55("RE_Khopesh_Carapace", null, Carapace57, 0.85f),
                new Part55("RE_Khopesh_Gold", "gold.png", Gold55, 0.8f), new Part55("RE_Khopesh_Turquoise", null, new Color(0.1f, 0.62f, 0.6f), 0.85f), new Part55("RE_Khopesh_Grip", "leather_wrap.png", Dark55, 0.3f, true)),
            new Def55("RE_SandwormFang_KharTib", "Khar-Tib", Fit55.Blade, 3,                          // 0.57
                new Part55("RE_SandwormFang_Bone", "bone.png", Bone57, 0.45f, true), new Part55("RE_SandwormFang_Steel", "steel_old.png", Steel55, 0.6f), new Part55("RE_SandwormFang_Carapace", null, Carapace57, 0.85f),
                new Part55("RE_SandwormFang_Grip", "leather_wrap.png", Dark55, 0.3f, true), new Part55("RE_SandwormFang_Amber", null, new Color(1f, 0.55f, 0.12f), 0.95f, false, 2.4f)),
            new Def55("RE_GutterCleaver_Outlaw", "Outlaws", Fit55.Blade, 2,                            // 0.57b
                new Part55("RE_GutterCleaver_Blade", "steel_old.png", Steel55, 0.5f), new Part55("RE_GutterCleaver_Grip", "walnut.png", new Color(0.35f, 0.2f, 0.12f), 0.45f), new Part55("RE_GutterCleaver_Iron", "iron.png", Steel55, 0.55f, true)),
            new Def55("RE_Veilcutter_Eye", "The Eye", Fit55.Blade, 3,
                new Part55("RE_Veilcutter_Blade", "blackblade.png", Dark55, 0.75f), new Part55("RE_Veilcutter_Iron", "gunmetal.png", Dark55, 0.7f), new Part55("RE_Veilcutter_Grip", "leather_wrap.png", Dark55, 0.3f, true),
                new Part55("RE_Veilcutter_Glass", null, Violet55, 0.95f, false, 2.2f)),
            new Def55("RE_Secret_Crown", "Eraden", Fit55.Treasure, 4, new Part55("RE_Secret_Crown_Gold", "gold.png", Gold55, 0.85f), new Part55("RE_Secret_Crown_Gems", null, new Color(0.75f, 0.03f, 0.06f), 0.95f, false, 0.6f)),
            new Def55("RE_Secret_ClockHeart", "Dalgarian", Fit55.Treasure, 4, new Part55("RE_Secret_ClockHeart_Bronze", "bronze.png", Brass55, 0.75f, true), new Part55("RE_Secret_ClockHeart_Core", null, new Color(0.35f, 0.85f, 1f), 0.95f, false, 3f)),
            new Def55("RE_Secret_Watcher", "The Eye", Fit55.Treasure, 4, new Part55("RE_Secret_Watcher_Iron", "gunmetal.png", Dark55, 0.7f), new Part55("RE_Secret_Watcher_Orb", null, new Color(0.16f, 0.08f, 0.24f), 0.97f),
                new Part55("RE_Secret_Watcher_Iris", null, Violet55, 0.95f, false, 2.5f), new Part55("RE_Secret_Watcher_Pupil", null, new Color(0.02f, 0.02f, 0.03f), 0.6f)),
            new Def55("RE_Secret_SkullGoblet", "Outlaws", Fit55.Treasure, 4, new Part55("RE_Secret_SkullGoblet_Bone", "bone.png", Bone57, 0.5f, true), new Part55("RE_Secret_SkullGoblet_Gold", "gold.png", Gold55, 0.85f),
                new Part55("RE_Secret_SkullGoblet_Gems", null, new Color(0.75f, 0.03f, 0.06f), 0.95f, false, 0.6f))
        };

        static readonly Dictionary<string, Def55> byId55 = new Dictionary<string, Def55>();
        static Def55 Def55Of(string id)
        {
            if (byId55.Count == 0) foreach (var d in Defs55) byId55[d.id] = d;
            return id != null && byId55.TryGetValue(id, out var r) ? r : null;
        }
        internal static bool IsWeapon55(string id) { var d = Def55Of(id); return d != null && d.fit == Fit55.Blade; }

        sealed class Arm55
        {
            public Item item; public Def55 def; public Transform root, spin, needle, core; public float seed, s = 1f;
            public float needleAng, needleVel, nextTarget, nextTick, targetDist = -1f, targetAng; public Vector3 targetPos; public bool hasTarget;
            public float heat, nextHit, nextNoise, nextBuzz; public bool overheated; public Material glowMat; public Swap56 swap; public LineRenderer beam; public Light coreLight, hitLight; public AudioSource hum;
        }
        static readonly Dictionary<Item, Arm55> arms55 = new Dictionary<Item, Arm55>();
        static readonly Dictionary<string, Material> mats55 = new Dictionary<string, Material>();
        static float nextArmScan55;
        static readonly bool[] armUse55 = new bool[2];

        static Material Mat55(Part55 p)
        {
            if (mats55.TryGetValue(p.mesh, out var have) && have != null) return have;
            Material m = null;
            Texture2D t = p.tex != null ? GoreTex.MeshTex((p.v54 ? "Items54/" : "Items55/") + p.tex) : null;
            m = t != null ? Mats.MakeTextured(t, null, Color.white, p.smooth, false) : Mats.Make(p.col, p.smooth);
            if (p.glow > 0f)
            {
                m = new Material(m) { name = "RageEngine_Glow55" };
                try { m.EnableKeyword("_EMISSION"); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; m.SetColor("_EmissionColor", p.col * p.glow); } catch { }
            }
            return mats55[p.mesh] = m;
        }

        // ================================================================== the frame
        void TickArsenal55()
        {
            float now = Time.time;
            if (now < nextArmScan55 || Item.allActive == null) return;
            nextArmScan55 = now + 1f;
            foreach (var it in Item.allActive)
            {
                if (it == null || it.data == null || it.data.id == null || !it.data.id.StartsWith("RE_") || arms55.ContainsKey(it)) continue;
                var d = Def55Of(it.data.id);
                if (d != null) { var item = it; { if (On("arsenal.dress")) try { Dress55(item, d); } catch (System.Exception __ge) { Fail42("arsenal.dress", __ge); } } }
            }
            List<Item> gone = null;
            foreach (var kv in arms55)
            {
                if (kv.Key == null || kv.Value.root == null) { (gone ??= new List<Item>()).Add(kv.Key); continue; }
                if (kv.Key.data != null && kv.Key.data.id != kv.Value.def.id) { var a0 = kv.Value; { if (On("arsenal.undress")) try { Undress55(a0); } catch (System.Exception __ge) { Fail42("arsenal.undress", __ge); } } (gone ??= new List<Item>()).Add(kv.Key); }
                else if (kv.Value.swap != null) KeepOff56(kv.Value.swap);
            }
            if (gone != null) foreach (var g in gone) arms55.Remove(g);
        }

        static Transform Part54(Transform root, string mesh, Material mat)
        {
            var mm = BoneModels.Get(mesh); if (mm == null) return null;
            var g = new GameObject(mesh); g.transform.SetParent(root, false);
            g.AddComponent<MeshFilter>().sharedMesh = mm;
            var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return g.transform;
        }

        static Transform NewRoot54(Item it, string name)
        {
            foreach (var r in it.GetComponentsInChildren<MeshRenderer>(true)) r.enabled = false;
            var root = new GameObject(name).transform; root.SetParent(it.transform, false);
            root.localPosition = Vector3.zero; root.localRotation = Quaternion.identity;
            return root;
        }

        // ================================================================== dressing
        void Dress55(Item it, Def55 d)
        {
            var a = new Arm55 { item = it, def = d, seed = Random.value * 10f };
            arms55[it] = a;
            var root = NewRoot54(it, "RageEngine_" + d.id);
            a.root = root;
            bool any = false;
            foreach (var p in d.parts)
            {
                var t = Part54(root, p.mesh, Mat55(p));
                if (t == null) continue;
                any = true;
                if (p.mesh == "RE_Observer_Crystal") { a.spin = t; t.localPosition = new Vector3(0f, 0f, 0.143f); }
            }
            if (!any)
            {
                // models missing: give the vanilla look back rather than an invisible item
                foreach (var r in it.GetComponentsInChildren<MeshRenderer>(true)) r.enabled = true;
                UnityEngine.Object.Destroy(root.gameObject); a.root = null;
                Log($"{d.id}: models not found - showing the base item");
                return;
            }
            // 0.56: our own hitboxes at real size; the 0.55 stretch-to-fit only if that fails
            bool own = false;
            if (d.fit == Fit55.Blade) { if (On("hitbox56")) try { own = RebuildBlade56(it, a); } catch (System.Exception __ge) { Fail42("hitbox56", __ge); } }
            else { if (On("hitbox56")) try { own = RebuildSmall56(it, a); } catch (System.Exception __ge) { Fail42("hitbox56", __ge); } }
            if (!own)
            {
                if (a.swap != null) { Restore56(a.swap); a.swap = null; }
                if (d.fit == Fit55.Blade) FitBlade55(it, a);
                else if (d.fit == Fit55.Treasure) FitTreasure55(it, a);
            }
            if (a.spin != null)
            {
                // the root is stretched along the blade; the crystal hangs from its own unstretched pivot so it turns true
                var piv = new GameObject("eye").transform; piv.SetParent(it.transform, false);
                piv.position = root.TransformPoint(0f, 0f, 0.143f); piv.rotation = root.rotation;
                var ls = it.transform.lossyScale; piv.localScale = new Vector3(1f / Mathf.Max(0.01f, ls.x), 1f / Mathf.Max(0.01f, ls.y), 1f / Mathf.Max(0.01f, ls.z));
                a.spin.SetParent(piv, false); a.spin.localPosition = Vector3.zero;
            }
        }

        static void Undress55(Arm55 a)
        {
            if (a.swap != null) { Restore56(a.swap); a.swap = null; }
            if (a.hitLight != null) UnityEngine.Object.Destroy(a.hitLight.gameObject);
            if (a.hum != null) UnityEngine.Object.Destroy(a.hum);
            if (a.spin != null && a.spin.parent != null && a.spin.parent != a.root) UnityEngine.Object.Destroy(a.spin.parent.gameObject);
            if (a.root != null) UnityEngine.Object.Destroy(a.root.gameObject);
            if (a.glowMat != null) UnityEngine.Object.Destroy(a.glowMat);
            if (a.item != null) foreach (var r in a.item.GetComponentsInChildren<MeshRenderer>(true)) if (!r.name.StartsWith("RE_") && !r.name.StartsWith("RageEngine")) r.enabled = true;
        }

        /// The base weapon's colliders, as world-space box corners.
        static void Corners55(Collider col, List<Vector3> into)
        {
            Bounds b;
            if (col is BoxCollider bx) b = new Bounds(bx.center, bx.size);
            else if (col is SphereCollider sp) b = new Bounds(sp.center, Vector3.one * sp.radius * 2f);
            else if (col is CapsuleCollider cp) { var sz = Vector3.one * cp.radius * 2f; sz[Mathf.Clamp(cp.direction, 0, 2)] = Mathf.Max(cp.height, cp.radius * 2f); b = new Bounds(cp.center, sz); }
            else if (col is MeshCollider mc && mc.sharedMesh != null) b = mc.sharedMesh.bounds;
            else return;
            var t = col.transform; Vector3 c = b.center, e = b.extents;
            for (int i = 0; i < 8; i++) into.Add(t.TransformPoint(c + new Vector3((i & 1) != 0 ? e.x : -e.x, (i & 2) != 0 ? e.y : -e.y, (i & 4) != 0 ? e.z : -e.z)));
        }

        static List<Vector3> ItemCorners55(Item it)
        {
            var l = new List<Vector3>();
            foreach (var col in it.GetComponentsInChildren<Collider>(true)) if (col != null && !col.isTrigger) Corners55(col, l);
            return l;
        }

        /// Our model's extent in the root's own space (before any fitting).
        static Bounds ModelBounds55(Transform root)
        {
            bool first = true; var b = new Bounds();
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                var mb = mf.sharedMesh.bounds;
                mb.center += mf.transform.localPosition;
                if (first) { b = mb; first = false; } else b.Encapsulate(mb);
            }
            return b;
        }

        static Transform Deep55(Transform t, string name)
        {
            if (t.name == name) return t;
            for (int i = 0; i < t.childCount; i++) { var r = Deep55(t.GetChild(i), name); if (r != null) return r; }
            return null;
        }

        /// Weapons: our model's length onto the base's colliders along its handle, blade plane and edge side matched.
        static void FitBlade55(Item it, Arm55 a)
        {
            var root = a.root;
            Handle h = it.mainHandleRight != null ? it.mainHandleRight : (it.handles != null && it.handles.Count > 0 ? it.handles[0] : null);
            Transform g = h != null ? h.transform : it.transform;
            Vector3 gp = g.position, ax = g.up;
            var corners = ItemCorners55(it);
            if (corners.Count == 0) return;
            float lo = float.MaxValue, hi = float.MinValue;
            foreach (var c in corners) { float t = Vector3.Dot(c - gp, ax); if (t < lo) lo = t; if (t > hi) hi = t; }
            var tip = Deep55(it.transform, "Pierce");
            bool flip = tip != null ? Vector3.Dot(tip.position - gp, ax) < 0f : -lo > hi;
            if (flip) { ax = -ax; float t0 = lo; lo = -hi; hi = -t0; }
            // the blade plane: the widest direction across the far part of the weapon; the edge: the side it bulges to
            Vector3 u = Vector3.Cross(ax, Mathf.Abs(Vector3.Dot(ax, Vector3.up)) < 0.9f ? Vector3.up : Vector3.forward).normalized, v = Vector3.Cross(ax, u);
            double sxx = 0, syy = 0, sxy = 0, mx = 0, my = 0; int n = 0;
            foreach (var c in corners)
            {
                float t = Vector3.Dot(c - gp, ax); if (t < lo + (hi - lo) * 0.45f) continue;
                var d = c - gp - ax * t; double x = Vector3.Dot(d, u), y = Vector3.Dot(d, v);
                mx += x; my += y; sxx += x * x; syy += y * y; sxy += x * y; n++;
            }
            Vector3 width = Vector3.ProjectOnPlane(g.forward, ax).normalized;
            if (n > 2)
            {
                mx /= n; my /= n; double cxx = sxx / n - mx * mx, cyy = syy / n - my * my, cxy = sxy / n - mx * my;
                double ang = 0.5 * Math.Atan2(2 * cxy, cxx - cyy);
                width = (u * (float)Math.Cos(ang) + v * (float)Math.Sin(ang)).normalized;
                if (mx * Math.Cos(ang) + my * Math.Sin(ang) < 0) width = -width;
            }
            if (width.sqrMagnitude < 0.5f) width = Vector3.ProjectOnPlane(Vector3.up, ax).normalized;
            var mb = ModelBounds55(root);
            float s = Mathf.Clamp((hi - lo) / Mathf.Max(0.05f, mb.max.z - mb.min.z), 0.6f, 1.6f);
            root.rotation = Quaternion.LookRotation(ax, width);
            root.position = gp + ax * (lo - mb.min.z * s);
            var ls = it.transform.lossyScale;
            root.localScale = new Vector3(1f / Mathf.Max(0.01f, ls.x), 1f / Mathf.Max(0.01f, ls.y), s / Mathf.Max(0.01f, ls.z));
            a.s = s;
            Log($"{a.def.id}: fitted - {(hi - lo) * 100f:0} cm (x{s:0.00})");
        }

        /// Treasures: longest-to-longest, shortest-to-shortest onto the base treasure's colliders, centred.
        static void FitTreasure55(Item it, Arm55 a)
        {
            var root = a.root;
            var corners = ItemCorners55(it);
            if (corners.Count == 0) return;
            var ib = new Bounds(it.transform.InverseTransformPoint(corners[0]), Vector3.zero);
            foreach (var c in corners) ib.Encapsulate(it.transform.InverseTransformPoint(c));
            var mb = ModelBounds55(root);
            int[] ia = Order55(ib.size), ma = Order55(mb.size);
            var axes = new Vector3[3];
            for (int k = 0; k < 3; k++) { var e = Vector3.zero; e[ia[k]] = 1f; axes[ma[k]] = e; }
            if (Vector3.Dot(Vector3.Cross(axes[0], axes[1]), axes[2]) < 0f) axes[ma[2]] = -axes[ma[2]];       // keep it right-handed (no mirror image)
            var q = Quaternion.LookRotation(axes[2], axes[1]);
            float s = Mathf.Clamp(ib.size[ia[0]] / Mathf.Max(0.005f, mb.size[ma[0]]), 0.5f, 2f);
            root.localRotation = q; root.localScale = Vector3.one * s;
            root.localPosition = ib.center - q * (mb.center * s);
            a.s = s;
        }

        static int[] Order55(Vector3 v)
        {
            var o = new[] { 0, 1, 2 };
            Array.Sort(o, (p, q) => v[q].CompareTo(v[p]));
            return o;
        }

        // ================================================================== Hollow Eye Crystal
    }
}
