// Deadeye - a western loading screen: while the game changes levels, the Red Dead pictures in mod/Deadeye/Textures/DE_Load_*.jpg
// play as a slideshow a few metres in front of you - each slowly zooming in, crossfading to the next - and fade away when the
// new level is ready. Drop more DE_Load_N.jpg / .png files in that folder and they join the slideshow.
using System.Collections.Generic;
using ThunderRoad;
using UnityEngine;

namespace Deadeye
{
    public sealed partial class DeadeyeScript
    {
        [ModOptionCategory(Cat, 0), ModOptionOrder(13)]
        [ModOption("Western loading screen", "A Red Dead slideshow while levels load.", defaultValueIndex = 1)]
        public static bool westernLoading = true;
    }

    internal static class LoadScreen
    {
        const float Slide = 7f, Fade = 1.2f, Height = 3.0f, Distance = 3.6f;
        static GameObject root; static Transform qa, qb, dome; static Material ma, mb, domeMat;
        static readonly List<Texture2D> pics = new List<Texture2D>();
        static float shownAt, hideAt = -1f, alpha; static int first;
        static Camera placedFor; static bool loaded;

        static void LoadPics()
        {
            if (loaded) return; loaded = true;
            for (int i = 1; i <= 20; i++)
            {
                var t = Visuals.LoadTexture("DE_Load_" + i + ".jpg") ?? Visuals.LoadTexture("DE_Load_" + i + ".png");
                if (t != null) { t.wrapMode = TextureWrapMode.Clamp; pics.Add(t); }
            }
            DeadeyeScript.Log($"loading screen: {pics.Count} pictures");
        }
        static Material Mat(int queue)
        {
            var sh = Shader.Find("UI/Default"); if (sh == null) return null;
            var m = new Material(sh) { name = "Deadeye_Loading", renderQueue = queue };
            m.SetFloat("unity_GUIZTestMode", (float)UnityEngine.Rendering.CompareFunction.Always);
            return m;
        }
        static Transform Quad(string name, Material m)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad); go.name = name;
            Object.Destroy(go.GetComponent<Collider>());
            var r = go.GetComponent<Renderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            go.transform.SetParent(root.transform, false); return go.transform;
        }

        internal static void Show()
        {
            if (!DeadeyeScript.westernLoading) return;
            LoadPics(); if (pics.Count == 0) return;
            if (root == null)
            {
                ma = Mat(4900); mb = Mat(4901); if (ma == null || mb == null) return;
                root = new GameObject("Deadeye_Loading"); Object.DontDestroyOnLoad(root);
                qa = Quad("SlideA", ma); qb = Quad("SlideB", mb); qb.localPosition = new Vector3(0f, 0f, -0.01f);
                // a black dome all around you, drawn over everything except the slides: the game's own loading screen is hidden
                domeMat = Mat(4899);
                var d = GameObject.CreatePrimitive(PrimitiveType.Sphere); d.name = "Deadeye_LoadingDome";
                Object.Destroy(d.GetComponent<Collider>());
                var dr = d.GetComponent<Renderer>(); dr.sharedMaterial = domeMat; dr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                d.transform.localScale = Vector3.one * 12f; Object.DontDestroyOnLoad(d); d.transform.SetParent(root.transform, true); dome = d.transform;
            }
            if (root.activeSelf && hideAt < 0f) return;                              // already showing (unload, then load start)
            root.SetActive(true); shownAt = Time.unscaledTime; hideAt = -1f; placedFor = null;
            first = Random.Range(0, pics.Count);                                      // a different picture first each time
        }

        internal static void Hide() { if (root != null && hideAt < 0f) hideAt = Time.unscaledTime + 0.6f; }

        static void Fit(Transform q, Material m, Texture2D t, float zoom)
        {
            if (m.mainTexture != t) m.mainTexture = t;
            float aspect = t.height > 0 ? (float)t.width / t.height : 1.6f;
            q.localScale = new Vector3(Height * aspect * zoom, Height * zoom, 1f);
        }

        internal static void Tick()
        {
            if (root == null || !root.activeSelf) return;
            float now = Time.unscaledTime;
            if (now - shownAt > 90f) Hide();                                         // never stuck on
            float target = hideAt > 0f && now > hideAt ? 0f : 1f;
            alpha = Mathf.MoveTowards(alpha, target, Time.unscaledDeltaTime * 1.5f);
            if (alpha <= 0f && target == 0f) { root.SetActive(false); return; }
            // stand it a few metres in front of whatever camera is drawing
            var cam = Camera.main; if (cam == null) { foreach (var c in Camera.allCameras) if (c.enabled) { cam = c; break; } }
            if (cam == null) return;
            var ct = cam.transform;
            if (placedFor != cam || Vector3.Distance(root.transform.position, ct.position) > 6f)
            {
                Vector3 fwd = Vector3.ProjectOnPlane(ct.forward, Vector3.up); if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward; fwd.Normalize();
                root.transform.position = ct.position + fwd * Distance;
                root.transform.rotation = Quaternion.LookRotation(fwd, Vector3.up);
                placedFor = cam;
            }
            // the slideshow: this picture slowly zooms in; near the end the next one fades in over it
            float t = now - shownAt; int k = (int)(t / Slide); float u = (t - k * Slide) / Slide;
            var cur = pics[(first + k) % pics.Count]; var next = pics[(first + k + 1) % pics.Count];
            Fit(qa, ma, cur, 1f + 0.06f * u);
            float fadeIn = pics.Count > 1 ? Mathf.Clamp01((t - k * Slide - (Slide - Fade)) / Fade) : 0f;
            Fit(qb, mb, next, 1f);
            dome.position = ct.position;
            domeMat.color = new Color(0f, 0f, 0f, alpha);
            ma.color = new Color(1f, 1f, 1f, alpha);
            mb.color = new Color(1f, 1f, 1f, alpha * Mathf.SmoothStep(0f, 1f, fadeIn));
            qb.gameObject.SetActive(fadeIn > 0f);
        }
    }
}
