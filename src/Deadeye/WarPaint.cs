// Deadeye - Native war paint. The paint is baked into the UV layout of the game's own body meshes (tools/deadeye/warpaint_blender.py),
// so here it's simply drawn over a brave's own face and body as a see-through layer: his skin colour, eyes and hair stay his own.
// 28 face decals and 15 body decals (chest, shoulders, arms), mixed at random: every brave gets his own combination.
using System.Collections.Generic;
using ThunderRoad;
using UnityEngine;
using UnityEngine.Rendering;

namespace Deadeye
{
    internal static class WarPaint
    {
        const string Name = "Deadeye_WarPaint";
        static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
        static bool logged;

        static Material Mat(string tex)
        {
            if (mats.TryGetValue(tex, out var m)) return m;
            var t = Visuals.LoadTexture(tex + ".png");
            if (t == null) { mats[tex] = null; return null; }
            t.wrapMode = TextureWrapMode.Clamp;
            // lit if the game has the simple lit shader (paint should sit in the scene's light), otherwise unlit and a touch darker
            var sh = Shader.Find("Universal Render Pipeline/Simple Lit"); bool lit = sh != null;
            if (sh == null) sh = Shader.Find("Universal Render Pipeline/Unlit");
            if (sh == null) { mats[tex] = null; return null; }
            m = new Material(sh) { name = Name + "_" + tex, renderQueue = 2460 };
            m.SetTexture("_BaseMap", t); m.mainTexture = t;
            var tint = lit ? Color.white : new Color(0.72f, 0.72f, 0.72f, 1f); m.SetColor("_BaseColor", tint); m.color = tint;
            m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f);
            m.SetOverrideTag("RenderType", "Transparent"); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f); m.SetFloat("_Cull", 2f); m.SetFloat("_ZTest", (float)CompareFunction.LessEqual);
            if (lit) { m.SetFloat("_Smoothness", 0.25f); m.SetFloat("_ReceiveShadows", 1f); }
            mats[tex] = m;
            return m;
        }

        /// Take off any paint a pooled body still carries from its last life.
        internal static void Clear(Creature c)
        {
            if (c == null) return;
            foreach (var t in c.GetComponentsInChildren<Transform>(true)) if (t != null && t.name == Name) Object.Destroy(t.gameObject);
        }

        internal const int FaceCount = 28, BodyCount = 15;
        internal static void Apply(Creature c, int face, int body)
        {
            if (c == null || (face < 1 && body < 1)) return;
            Clear(c);
            bool female = c.data != null && c.data.gender == CreatureData.Gender.Female;
            string g = female ? "Female" : "Male";
            var smrs = c.GetComponentsInChildren<SkinnedMeshRenderer>(false);
            if (!logged) { logged = true; var names = new List<string>(); foreach (var r in smrs) if (r != null) names.Add(r.name + "(" + (r.sharedMesh != null ? r.sharedMesh.vertexCount : 0) + ")"); DeadeyeScript.Log("war paint: body parts " + string.Join(", ", names)); }
            int n = 0;
            foreach (var src in smrs)
            {
                if (src == null || src.sharedMesh == null || src.name.StartsWith(Name)) continue;
                var nm = src.name.ToLowerInvariant();
                if (nm.Contains("hair") || nm.Contains("lash") || nm.Contains("brow") || nm.Contains("mouth") || nm.Contains("eye") || nm.Contains("teeth")) continue;
                if (nm.Contains("lod") && !nm.Contains("lod0")) continue;
                string part = nm.StartsWith("head") ? "Head" : nm.StartsWith("chest") || nm.StartsWith("torso") ? "Chest" : nm.Contains("unified") || nm.StartsWith("body") ? "Body" : null;
                if (part == null) continue;
                string tex = part == "Head" ? (face > 0 ? $"DE_WP_{g}_F{face}" : null) : (body > 0 ? $"DE_WP_{g}_B{body}_{part}" : null);
                if (tex == null) continue;
                var mat = Mat(tex); if (mat == null) continue;
                var go = new GameObject(Name); var t = go.transform; t.SetParent(src.transform.parent, false);
                t.localPosition = src.transform.localPosition; t.localRotation = src.transform.localRotation; t.localScale = src.transform.localScale;
                var r = go.AddComponent<SkinnedMeshRenderer>();
                r.sharedMesh = src.sharedMesh; r.rootBone = src.rootBone; r.bones = src.bones;
                int sub = Mathf.Max(1, src.sharedMesh.subMeshCount); var ms = new Material[sub]; for (int i = 0; i < sub; i++) ms[i] = mat; r.sharedMaterials = ms;
                r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = true; r.quality = src.quality; r.updateWhenOffscreen = false;
                n++;
            }
            if (n == 0) DeadeyeScript.Log("war paint: no face or body mesh matched on " + (c.data != null ? c.data.id : "?"));
        }
    }
}
