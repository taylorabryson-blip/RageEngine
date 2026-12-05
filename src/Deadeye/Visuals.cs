// Deadeye - the look: the tinted world with dark edges, glowing weak spots, painted X's, strike streaks and the core on your wrist.
// Everything is built at runtime (procedural meshes and textures, the game's own URP Unlit shader) - no asset bundle.
using System.Collections.Generic;
using ThunderRoad;
using UnityEngine;
using UnityEngine.Rendering;

namespace Deadeye
{
    internal static class Visuals
    {
        static bool urp;
        static Material screenMat, dotMat, xMat, lineMat, glowMat;
        static Texture2D glowTex;
        static Texture2D vignetteTex, dotTex, xTex, backTex, fullTex, emptyTex;
        static Material backMat, fullMat, emptyMat;
        static Transform screen; static Renderer screenR;
        static Transform root;
        static readonly MaterialPropertyBlock mpb = new MaterialPropertyBlock();

        // ------------------------------------------------------------------ materials & textures
        static Material Make(string name, bool multiply, int queue, Texture tex, bool additive = false)
        {
            var sh = Shader.Find("Universal Render Pipeline/Unlit");
            urp = sh != null && sh.isSupported;
            if (!urp) sh = Shader.Find("Sprites/Default") ?? Shader.Find("UI/Default");
            var m = new Material(sh) { name = "Deadeye_" + name, renderQueue = queue };
            if (urp)
            {
                m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f);
                m.SetOverrideTag("RenderType", "Transparent");
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                // multiply: out = dst * (1 - a + a*color)  (color is premultiplied by us) ; normal: alpha blend
                m.SetFloat("_SrcBlend", multiply ? (float)BlendMode.DstColor : (float)BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
                m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_ZWrite", 0f);
                m.SetFloat("_Cull", 0f);
                m.SetFloat("_ZTest", (float)CompareFunction.Always);
            }
            if (tex != null)
            {
                m.mainTexture = tex;
                if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
                if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
            }
            return m;
        }

        static void SetColor(Material m, Color c) { if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c); if (m.HasProperty("_Color")) m.SetColor("_Color", c); }
        internal static void Tint(Renderer r, Color c)
        {
            r.GetPropertyBlock(mpb); mpb.SetColor("_BaseColor", c); mpb.SetColor("_Color", c); r.SetPropertyBlock(mpb);
        }

        static float Smooth(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3f - 2f * t); }

        /// Rows = angle from the view centre (0..180 deg). White in the middle, darker toward the edges.
        static void BuildVignette()
        {
            float k = 0.6f; float.TryParse(DeadeyeScript.vignette, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out k);
            if (vignetteTex == null) vignetteTex = new Texture2D(4, 128, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "Deadeye_Vignette" };
            var px = new Color[4 * 128];
            for (int y = 0; y < 128; y++)
            {
                float ang = y / 127f * 180f;
                float v = 1f - k * Smooth(24f, 72f, ang);
                for (int x = 0; x < 4; x++) px[y * 4 + x] = new Color(v, v, v, 1f);
            }
            vignetteTex.SetPixels(px); vignetteTex.Apply(false);
        }

        static Texture2D Draw(string name, System.Func<float, float, float> alpha)
        {
            const int N = 64;
            var t = new Texture2D(N, N, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, name = "Deadeye_" + name };
            var px = new Color[N * N];
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
            {
                float u = (x + 0.5f) / N * 2f - 1f, v = (y + 0.5f) / N * 2f - 1f;
                px[y * N + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(alpha(u, v)));
            }
            t.SetPixels(px); t.Apply(true);
            return t;
        }

        static void EnsureAssets()
        {
            if (screenMat != null) return;
            BuildVignette();
            // weak spot: a crisp diamond with a thin ring and a soft glow
            dotTex = Draw("Spot", (u, v) =>
            {
                float r = Mathf.Sqrt(u * u + v * v), d = Mathf.Abs(u) + Mathf.Abs(v);
                float core = 1f - Smooth(0.2f, 0.27f, d);
                float ring = 1f - Smooth(0.025f, 0.06f, Mathf.Abs(r - 0.62f));
                float glow = 0.35f * Mathf.Pow(Mathf.Clamp01(1f - r), 2f);
                return Mathf.Max(core, Mathf.Max(ring * 0.9f, glow));
            });
            // painted target: a bold brushed X
            xTex = Draw("X", (u, v) =>
            {
                float a = Mathf.Abs(u - v) * 0.7071f, b = Mathf.Abs(u + v) * 0.7071f;
                float lim = 1f - Smooth(0.78f, 0.9f, Mathf.Max(Mathf.Abs(u), Mathf.Abs(v)));
                float w1 = 0.11f + 0.03f * Mathf.Sin(u * 9f), w2 = 0.11f + 0.03f * Mathf.Sin(v * 11f);
                float bar = Mathf.Max(1f - Smooth(w1, w1 + 0.05f, a), 1f - Smooth(w2, w2 + 0.05f, b));
                return bar * lim;
            });
            // the Deadeye core: a revolver cylinder - a dark cylinder face and six chambers that empty as Deadeye drains
            backTex = Draw("CoreBack", (u, v) =>
            {
                float r = Mathf.Sqrt(u * u + v * v), a = Mathf.Atan2(v, u);
                float flute = 0.04f * Mathf.Cos(a * 6f + Mathf.PI / 6f);              // the cylinder's fluted edge
                float edge = 1f - Smooth(0.86f + flute, 0.9f + flute, r);
                float pin = Smooth(0.07f, 0.1f, r);
                return edge * (0.55f + 0.45f * pin);
            });
            fullTex = Draw("ChamberFull", (u, v) =>
            {
                float r = Mathf.Sqrt(u * u + v * v), a = Mathf.Atan2(v, u);
                float rough = 0.04f * Mathf.Sin(a * 7f) + 0.025f * Mathf.Sin(a * 13f + 1f);   // hand-brushed edge
                return 1f - Smooth(0.72f + rough, 0.8f + rough, r);
            });
            emptyTex = Draw("ChamberEmpty", (u, v) =>
            {
                float r = Mathf.Sqrt(u * u + v * v);
                return (1f - Smooth(0.06f, 0.11f, Mathf.Abs(r - 0.66f))) * 0.9f;
            });
            backMat = Make("CoreBack", false, 3996, backTex);
            fullMat = Make("ChamberFull", false, 3998, fullTex);
            emptyMat = Make("ChamberEmpty", false, 3997, emptyTex);
            // weak spot highlight: a soft glowing patch laid over the body part (additive, like Red Dead's lit-up crit zones)
            glowTex = Draw("Glow", (u, v) =>
            {
                float r = Mathf.Sqrt(u * u + v * v);
                float soft = Mathf.Pow(Mathf.Clamp01(1f - r), 1.7f);
                float body = 1f - Smooth(0.45f, 0.8f, r);
                return Mathf.Clamp01(0.55f * soft + 0.5f * body * body);
            });
            glowMat = Make("Glow", false, 3985, glowTex, true);
            screenMat = Make("Screen", true, 4000, vignetteTex);
            dotMat = Make("Spot", false, 3990, dotTex);
            xMat = Make("Paint", false, 3995, xTex);
            lineMat = Make("Streak", false, 3992, null);
        }

        internal static void SettingsChanged() { if (vignetteTex != null) BuildVignette(); }

        static Transform Root()
        {
            if (root == null) { var go = new GameObject("Deadeye_FX"); Object.DontDestroyOnLoad(go); root = go.transform; }
            return root;
        }

        // ------------------------------------------------------------------ the world tint (a sphere around your head)
        static Mesh sphereMesh;
        static Mesh SphereMesh()
        {
            if (sphereMesh != null) return sphereMesh;
            const int R = 18, S = 28;
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            for (int i = 0; i <= R; i++)
            {
                float th = Mathf.PI * i / R;
                for (int j = 0; j <= S; j++)
                {
                    float ph = 2f * Mathf.PI * j / S;
                    v.Add(new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Sin(th) * Mathf.Sin(ph), Mathf.Cos(th)));   // pole = view direction (+Z)
                    uv.Add(new Vector2((float)j / S, (float)i / R));            // v = angle from the view centre (texture row 0 = centre)
                }
            }
            for (int i = 0; i < R; i++) for (int j = 0; j < S; j++)
            {
                int a = i * (S + 1) + j, b = a + S + 1;
                tri.Add(a); tri.Add(b); tri.Add(a + 1); tri.Add(a + 1); tri.Add(b); tri.Add(b + 1);
            }
            sphereMesh = new Mesh { name = "Deadeye_Sphere" };
            sphereMesh.SetVertices(v); sphereMesh.SetUVs(0, uv); sphereMesh.SetTriangles(tri, 0);
            sphereMesh.bounds = new Bounds(Vector3.zero, Vector3.one * 1000f);       // never culled
            return sphereMesh;
        }

        internal static void Late(float k)
        {
            if (k <= 0.002f) { if (screenR != null) screenR.enabled = false; return; }
            var pl = Player.local; if (pl == null || pl.head == null || pl.head.cam == null) return;
            EnsureAssets();
            var cam = pl.head.cam.transform;
            if (screen == null || screen.parent != cam)
            {
                if (screen != null) Object.Destroy(screen.gameObject);
                var go = new GameObject("Deadeye_Screen");
                go.AddComponent<MeshFilter>().sharedMesh = SphereMesh();
                screenR = go.AddComponent<MeshRenderer>();
                screenR.sharedMaterial = screenMat; screenR.shadowCastingMode = ShadowCastingMode.Off; screenR.receiveShadows = false;
                screen = go.transform; screen.SetParent(cam, false);
                screen.localPosition = Vector3.zero; screen.localRotation = Quaternion.identity; screen.localScale = Vector3.one * 0.22f;
            }
            screenR.enabled = true;
            float s = 0.8f; float.TryParse(DeadeyeScript.colorStrength, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out s);
            var tint = Color.Lerp(Color.white, DeadeyeScript.WorldTint(), s);
            float a = Mathf.SmoothStep(0f, 1f, k);
            if (urp) SetColor(screenMat, new Color(tint.r * a, tint.g * a, tint.b * a, a));
            else SetColor(screenMat, new Color(tint.r * 0.45f, tint.g * 0.35f, tint.b * 0.25f, 0.28f * s * a));
        }

        // ------------------------------------------------------------------ quads (spots, X's, bursts, the wrist core)
        internal sealed class Quad { public Transform t; public Renderer r; public int k; }
        static readonly Stack<Quad>[] free = { new Stack<Quad>(), new Stack<Quad>(), new Stack<Quad>(), new Stack<Quad>() };   // 0 dot, 1 X, 2 glow, 3 ring

        internal static Quad Get(bool x) => Get(x ? 1 : 0);
        internal static Quad Get(int k)
        {
            EnsureAssets();
            var st = free[k];
            while (st.Count > 0) { var q = st.Pop(); if (q.t != null) { q.t.gameObject.SetActive(true); return q; } }
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = k == 1 ? "Deadeye_X" : k == 2 ? "Deadeye_Glow" : k == 3 ? "Deadeye_Reticle" : "Deadeye_Spot";
            Object.Destroy(go.GetComponent<Collider>());
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = k == 1 ? xMat : k == 2 ? glowMat : k == 3 ? emptyMat : dotMat; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            go.transform.SetParent(Root(), false);
            return new Quad { t = go.transform, r = r, k = k };
        }
        internal static void Put(Quad q)
        {
            if (q == null || q.t == null) return;
            q.t.gameObject.SetActive(false);
            free[q.k].Push(q);
        }

        /// A highlight patch facing you, stretched w x h and lined up with the body (up = the body part's "up").
        internal static void PlacePatch(Quad q, Vector3 pos, float w, float h, Vector3 up, Color c, Transform cam)
        {
            Vector3 fwd = pos - cam.position;
            Vector3 u = Vector3.ProjectOnPlane(up, fwd); if (u.sqrMagnitude < 1e-5f) u = cam.up;
            q.t.position = pos;
            q.t.rotation = Quaternion.LookRotation(fwd, u);
            q.t.localScale = new Vector3(w, h, 1f);
            Tint(q.r, c);
        }

        // ------------------------------------------------------------------ aim lines (level III): a faint line from what you paint with
        static readonly LineRenderer[] aim = new LineRenderer[2];
        internal static void AimLine(int i, bool show, Vector3 a, Vector3 b, Color c)
        {
            if (!show) { if (aim[i] != null) aim[i].enabled = false; return; }
            EnsureAssets();
            if (aim[i] == null)
            {
                var go = new GameObject("Deadeye_Aim" + i); go.transform.SetParent(Root(), false);
                var lr = go.AddComponent<LineRenderer>();
                lr.sharedMaterial = lineMat; lr.positionCount = 2; lr.useWorldSpace = true; lr.numCapVertices = 2;
                lr.shadowCastingMode = ShadowCastingMode.Off; lr.receiveShadows = false;
                lr.startWidth = 0.004f; lr.endWidth = 0.0015f;
                aim[i] = lr;
            }
            aim[i].enabled = true;
            aim[i].SetPosition(0, a); aim[i].SetPosition(1, b);
            Tint(aim[i], c);
        }

        internal static void Place(Quad q, Vector3 pos, float size, Color c, Transform cam, float spin = 0f)
        {
            q.t.position = pos;
            q.t.rotation = Quaternion.LookRotation(pos - cam.position, cam.up) * Quaternion.Euler(0f, 0f, spin);
            q.t.localScale = Vector3.one * size;
            Tint(q.r, c);
        }

        internal static float SizeAt(float dist) => Mathf.Clamp(0.03f + dist * 0.011f, 0.035f, 0.32f);

        // bursts: a spot that blows up and fades (a hit lands, a paint resolves)
        sealed class BurstFx { public Quad q; public Vector3 pos; public Color c; public float t0, dur, size; }
        static readonly List<BurstFx> bursts = new List<BurstFx>();
        internal static void Burst(Vector3 pos, Color c, float size, bool x)
        {
            if (bursts.Count > 24) return;
            bursts.Add(new BurstFx { q = Get(x), pos = pos, c = c, t0 = Time.unscaledTime, dur = 0.32f, size = size });
        }

        // streaks: a thin line from your hand to the spot a strike lands on
        sealed class Streak { public LineRenderer lr; public float t0; public Color c; }
        static readonly List<Streak> streaks = new List<Streak>();
        static readonly Stack<LineRenderer> freeLines = new Stack<LineRenderer>();
        internal static void StreakLine(Vector3 a, Vector3 b, Color c)
        {
            EnsureAssets();
            LineRenderer lr = null;
            while (freeLines.Count > 0 && lr == null) lr = freeLines.Pop();
            if (lr == null)
            {
                var go = new GameObject("Deadeye_Streak"); go.transform.SetParent(Root(), false);
                lr = go.AddComponent<LineRenderer>();
                lr.sharedMaterial = lineMat; lr.positionCount = 2; lr.useWorldSpace = true; lr.numCapVertices = 2;
                lr.shadowCastingMode = ShadowCastingMode.Off; lr.receiveShadows = false;
            }
            lr.gameObject.SetActive(true);
            lr.SetPosition(0, a); lr.SetPosition(1, b);
            streaks.Add(new Streak { lr = lr, t0 = Time.unscaledTime, c = c });
        }

        internal static bool Animating => bursts.Count > 0 || streaks.Count > 0;

        internal static void TickEffects(Transform cam)
        {
            float now = Time.unscaledTime;
            for (int i = bursts.Count - 1; i >= 0; i--)
            {
                var b = bursts[i]; float u = (now - b.t0) / b.dur;
                if (u >= 1f || b.q.t == null) { Put(b.q); bursts.RemoveAt(i); continue; }
                var c = b.c; c.a = (1f - u) * (1f - u);
                Place(b.q, b.pos, b.size * (1f + 1.6f * u), c, cam, u * 40f);
            }
            for (int i = streaks.Count - 1; i >= 0; i--)
            {
                var s = streaks[i]; float u = (now - s.t0) / 0.2f;
                if (u >= 1f || s.lr == null) { if (s.lr != null) { s.lr.gameObject.SetActive(false); freeLines.Push(s.lr); } streaks.RemoveAt(i); continue; }
                s.lr.startWidth = 0.014f * (1f - u); s.lr.endWidth = 0.004f * (1f - u);
                var c = s.c; c.a = 1f - u; Tint(s.lr, c);
            }
        }

        // ------------------------------------------------------------------ the Deadeye core on the back of your left hand: a revolver cylinder
        const int Chambers = 6;
        static Transform coreRoot; static Renderer backR; static readonly Renderer[] fullR = new Renderer[Chambers], emptyR = new Renderer[Chambers];
        static Transform[] chamberT = new Transform[Chambers];
        static float coreSpin, shownSpin, lastValue = -1f;

        static Renderer CoreQuad(string name, Material m, Transform parent)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad); go.name = name;
            Object.Destroy(go.GetComponent<Collider>());
            var r = go.GetComponent<Renderer>(); r.sharedMaterial = m; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            go.transform.SetParent(parent, false);
            return r;
        }

        static void BuildCore()
        {
            EnsureAssets();
            var go = new GameObject("Deadeye_Core"); go.transform.SetParent(Root(), false); coreRoot = go.transform;
            backR = CoreQuad("Back", backMat, coreRoot); backR.transform.localScale = Vector3.one * 0.07f;
            for (int i = 0; i < Chambers; i++)
            {
                var holder = new GameObject("Chamber" + i).transform; holder.SetParent(coreRoot, false);
                float ang = (90f - 360f * i / Chambers) * Mathf.Deg2Rad;
                holder.localPosition = new Vector3(Mathf.Cos(ang), Mathf.Sin(ang), -0.001f) * 0.021f;
                chamberT[i] = holder;
                emptyR[i] = CoreQuad("Empty", emptyMat, holder); emptyR[i].transform.localScale = Vector3.one * 0.016f;
                fullR[i] = CoreQuad("Full", fullMat, holder); fullR[i].transform.localScale = Vector3.one * 0.016f; fullR[i].transform.localPosition = new Vector3(0f, 0f, -0.0005f);
            }
        }

        internal static void Meter(float value, bool show)
        {
            var pl = Player.local;
            show &= DeadeyeScript.modEnabled && DeadeyeScript.wristCore && pl != null && pl.creature != null && pl.creature.handLeft != null && pl.head != null && pl.head.cam != null;
            if (!show) { if (coreRoot != null && coreRoot.gameObject.activeSelf) coreRoot.gameObject.SetActive(false); lastValue = -1f; return; }
            if (coreRoot == null) BuildCore();
            coreRoot.gameObject.SetActive(true);
            var cam = pl.head.cam.transform; var hand = pl.creature.handLeft;
            Vector3 pos = hand.transform.position - hand.PalmDir * 0.05f;
            // the cylinder turns a click each time a chamber empties or fills, like a revolver
            int full = Mathf.Clamp(Mathf.CeilToInt(value * Chambers - 0.001f), 0, Chambers);
            if (lastValue >= 0f && full != Mathf.Clamp(Mathf.CeilToInt(lastValue * Chambers - 0.001f), 0, Chambers)) coreSpin += 60f;
            lastValue = value;
            shownSpin = Mathf.MoveTowards(shownSpin, coreSpin, Time.unscaledDeltaTime * 700f);
            coreRoot.position = pos;
            coreRoot.rotation = Quaternion.LookRotation(pos - cam.position, cam.up) * Quaternion.Euler(0f, 0f, shownSpin);
            var mc = DeadeyeScript.MarkColor();
            Tint(backR, new Color(0.07f, 0.06f, 0.06f, 0.85f));
            for (int i = 0; i < Chambers; i++)
            {
                float fill = Mathf.Clamp01(value * Chambers - i);              // the last chamber dims as it drains
                fullR[i].enabled = fill > 0.01f;
                if (fill > 0.01f) Tint(fullR[i], new Color(mc.r, mc.g, mc.b, 0.25f + 0.75f * fill));
                fullR[i].transform.localScale = Vector3.one * 0.016f * (0.7f + 0.3f * fill);
                Tint(emptyR[i], new Color(mc.r * 0.55f, mc.g * 0.55f, mc.b * 0.55f, 0.6f));
            }
        }

        internal static void Teardown()
        {
            if (screen != null) Object.Destroy(screen.gameObject);
            screen = null; screenR = null;
            AimLine(0, false, default, default, default); AimLine(1, false, default, default, default);
            foreach (var b in bursts) Put(b.q); bursts.Clear();
            foreach (var s in streaks) if (s.lr != null) { s.lr.gameObject.SetActive(false); freeLines.Push(s.lr); }
            streaks.Clear();
        }
    }
}
