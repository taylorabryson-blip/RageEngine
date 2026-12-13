// Deadeye - a western loading screen: while the game changes levels, a dusk desert hangs in front of you, a tumbleweed rolls
// across it and the title reads "riding into town...". It's set a few metres ahead (not stuck to your face) and fades away when
// the new level is ready. Art: mod/Deadeye/Textures/DE_Load_*.png.
using ThunderRoad;
using UnityEngine;

namespace Deadeye
{
    public sealed partial class DeadeyeScript
    {
        [ModOptionCategory(Cat, 0), ModOptionOrder(13)]
        [ModOption("Western loading screen", "A tumbleweed rolling across a dusk desert while levels load.", defaultValueIndex = 1)]
        public static bool westernLoading = true;
    }

    internal static class LoadScreen
    {
        static GameObject root; static Transform back, weed, title;
        static Material backMat, weedMat, titleMat;
        static float shownAt, hideAt = -1f, alpha;
        static Camera placedFor;

        static Material Mat(string file, int queue)
        {
            var sh = Shader.Find("UI/Default"); if (sh == null) return null;
            var m = new Material(sh) { name = "Deadeye_" + file, renderQueue = queue };
            m.SetFloat("unity_GUIZTestMode", (float)UnityEngine.Rendering.CompareFunction.Always);
            var t = Visuals.LoadTexture(file); if (t == null) return null;
            m.mainTexture = t; return m;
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
            if (root == null)
            {
                backMat = backMat ?? Mat("DE_Load_Backdrop.png", 4900); weedMat = weedMat ?? Mat("DE_Load_Tumbleweed.png", 4901); titleMat = titleMat ?? Mat("DE_Load_Title.png", 4902);
                if (backMat == null || weedMat == null || titleMat == null) return;
                root = new GameObject("Deadeye_Loading"); Object.DontDestroyOnLoad(root);
                back = Quad("Backdrop", backMat); back.localScale = new Vector3(6.4f, 3.2f, 1f);
                weed = Quad("Tumbleweed", weedMat); weed.localScale = Vector3.one * 0.55f;
                title = Quad("Title", titleMat); title.localScale = new Vector3(2.4f, 0.6f, 1f); title.localPosition = new Vector3(0f, 1.05f, -0.02f);
            }
            root.SetActive(true); shownAt = Time.unscaledTime; hideAt = -1f; placedFor = null;
        }

        internal static void Hide() { if (root != null && hideAt < 0f) hideAt = Time.unscaledTime + 0.6f; }

        internal static void Tick()
        {
            if (root == null || !root.activeSelf) return;
            float now = Time.unscaledTime;
            if (now - shownAt > 90f) Hide();                                         // never stuck on
            // fade in, fade out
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
                root.transform.position = ct.position + fwd * 3.4f;
                root.transform.rotation = Quaternion.LookRotation(fwd, Vector3.up);
                placedFor = cam;
            }
            // the tumbleweed rolls across the desert, hopping
            float cycle = 7f, u = ((now - shownAt) % cycle) / cycle;
            float x = Mathf.Lerp(-3.4f, 3.4f, u);
            float hop = Mathf.Abs(Mathf.Sin(u * Mathf.PI * 7f)) * 0.22f * (1f - 0.4f * Mathf.Abs(Mathf.Sin(u * 3.1f)));
            weed.localPosition = new Vector3(x, -0.95f + hop, -0.03f);
            weed.localRotation = Quaternion.Euler(0f, 0f, -x / 0.275f * Mathf.Rad2Deg);
            var col = new Color(1f, 1f, 1f, alpha);
            backMat.color = col; weedMat.color = col; titleMat.color = new Color(1f, 0.89f, 0.67f, alpha * (0.8f + 0.2f * Mathf.Sin(now * 2f)));
        }
    }
}
