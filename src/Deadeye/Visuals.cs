// Deadeye - the look: the tinted world with dark edges, glowing weak spots, painted X's, strike streaks and the core on your wrist.
// Everything is built at runtime (procedural meshes and textures, the game's own URP Unlit shader) - no asset bundle.
using System.Collections.Generic;
using System.Linq;
using ThunderRoad;
using UnityEngine;
using UnityEngine.Rendering;

namespace Deadeye
{
    internal static class Visuals
    {
        static bool urp;
        static Material screenMat, dotMat, xMat, lineMat, glowMat, edgeMat;
        static Transform edgeT; static Renderer edgeR;
        static Texture2D glowTex, segTex, centreTex;
        static Material sparkMat, shockMat, hotMat, smokeMat;
        static readonly Dictionary<string, Material> organMats = new Dictionary<string, Material>();
        internal static Material OrganMat(string name) { EnsureAssets(); return organMats.TryGetValue(name, out var m) ? m : organMat; }
        static Material segMat, centreMat, organMat;
        static Texture2D vignetteTex, dotTex, xTex, backTex, fullTex, emptyTex;
        static Material backMat, fullMat, emptyMat;
        static Transform screen; static Renderer screenR;
        static Transform root;
        static readonly MaterialPropertyBlock mpb = new MaterialPropertyBlock();

        // ------------------------------------------------------------------ materials & textures
        /// Marks, glows and the wrist core must never be hidden inside a body: use the UI shader with depth testing off
        /// (the same shader the game's world-space menus use). Falls back to URP Unlit.
        static Material MakeOnTop(string name, int queue, Texture tex)
        {
            var sh = Shader.Find("UI/Default");
            if (sh == null || !sh.isSupported) return Make(name, false, queue, tex);
            var m = new Material(sh) { name = "Deadeye_" + name, renderQueue = queue };
            m.SetFloat("unity_GUIZTestMode", (float)CompareFunction.Always);
            if (tex != null) { m.mainTexture = tex; if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex); }
            return m;
        }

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

        /// A picture from mod/Deadeye/Textures. Every picture ships ready for the Quest's graphics chip (ASTC, made by
        /// tools/deadeye/astc.py), so it loads straight to the GPU: no decoding on the headset and a quarter of the memory or less.
        /// A plain .png/.jpg (dropped in by hand) still works, and is not kept a second time in normal memory.
        internal static Texture2D LoadTexture(string file) => LoadTexture(file, TextureWrapMode.Clamp);
        internal static Texture2D LoadTexture(string file, TextureWrapMode wrap)
        {
            var t = LoadAstc(file, wrap) ?? LoadPng(file, wrap);
            return t;
        }
        static readonly Dictionary<string, Texture2D> loadedTex = new Dictionary<string, Texture2D>();
        static bool astcWarned, astcLogged;
        static Texture2D LoadAstc(string file, TextureWrapMode wrap)
        {
            try
            {
                if (string.IsNullOrEmpty(DeadeyeScript.modFolder)) return null;
                string p = System.IO.Path.Combine(DeadeyeScript.modFolder, "Textures", System.IO.Path.ChangeExtension(file, ".astc"));
                if (!System.IO.File.Exists(p)) return null;
                if (loadedTex.TryGetValue(p, out var had) && had != null) return had;
                var b = System.IO.File.ReadAllBytes(p);
                // header (24 bytes): "DEA1", width, height, block size (4/5/6/8), mip count, flags (1 = linear data)
                if (b.Length < 24 || b[0] != 'D' || b[1] != 'E' || b[2] != 'A' || b[3] != '1') return null;
                int w = System.BitConverter.ToInt32(b, 4), h = System.BitConverter.ToInt32(b, 8), bs = System.BitConverter.ToInt32(b, 12), mips = System.BitConverter.ToInt32(b, 16), flags = System.BitConverter.ToInt32(b, 20);
                TextureFormat f = bs == 4 ? TextureFormat.ASTC_4x4 : bs == 5 ? TextureFormat.ASTC_5x5 : bs == 6 ? TextureFormat.ASTC_6x6 : TextureFormat.ASTC_8x8;
                if (!SystemInfo.SupportsTextureFormat(f)) { if (!astcWarned) { astcWarned = true; DeadeyeScript.Log("textures: this device can't take " + f + " - using the plain pictures"); } return null; }
                var t = new Texture2D(w, h, f, mips > 1, (flags & 1) != 0) { wrapMode = wrap, filterMode = mips > 1 ? FilterMode.Trilinear : FilterMode.Bilinear, anisoLevel = 2, name = "Deadeye_" + file };
                var raw = new byte[b.Length - 24]; System.Buffer.BlockCopy(b, 24, raw, 0, raw.Length);
                t.LoadRawTextureData(raw);
                t.Apply(false, true);                                                             // to the GPU, and let go of the copy
                loadedTex[p] = t;
                if (!astcLogged) { astcLogged = true; DeadeyeScript.Log($"textures: ASTC working ({file} {w}x{h} {f}, {mips} mips)"); }
                return t;
            }
            catch (System.Exception e) { DeadeyeScript.Log("texture " + file + " (astc): " + e.Message + " - using the plain picture"); return null; }
        }
        static Texture2D LoadPng(string file, TextureWrapMode wrap)
        {
            try
            {
                if (string.IsNullOrEmpty(DeadeyeScript.modFolder)) return null;
                string p = System.IO.Path.Combine(DeadeyeScript.modFolder, "Textures", file);
                if (!System.IO.File.Exists(p))
                {
                    // 0.35: the plain picture kept next to the GPU-ready one, in case the headset won't take the ASTC file
                    string fb = System.IO.Path.Combine(DeadeyeScript.modFolder, "Textures", "Fallback", System.IO.Path.GetFileNameWithoutExtension(file));
                    p = System.IO.File.Exists(fb + ".png") ? fb + ".png" : System.IO.File.Exists(fb + ".jpg") ? fb + ".jpg" : null;
                    if (p == null) return null;
                }
                if (loadedTex.TryGetValue(p, out var had) && had != null) return had;
                var t = new Texture2D(2, 2, TextureFormat.RGBA32, true) { wrapMode = wrap, filterMode = FilterMode.Trilinear, name = "Deadeye_" + file };
                if (!ImageConversion.LoadImage(t, System.IO.File.ReadAllBytes(p), true)) return null;   // true: no second copy kept in memory
                loadedTex[p] = t;
                return t;
            }
            catch (System.Exception e) { DeadeyeScript.Log("texture " + file + ": " + e.Message); return null; }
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
                float v = Mathf.Clamp01(k * Smooth(22f, 70f, ang));
                for (int x = 0; x < 4; x++) px[y * 4 + x] = new Color(0f, 0f, 0f, v);
            }
            vignetteTex.SetPixels(px); vignetteTex.Apply(false);
        }

        static Texture2D DrawOutlined(string name, System.Func<float, float, float> inner, System.Func<float, float, float> outer)
        {
            const int N = 128;
            var t = new Texture2D(N, N, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, name = "Deadeye_" + name };
            var px = new Color[N * N];
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
            {
                float u = (x + 0.5f) / N * 2f - 1f, v = (y + 0.5f) / N * 2f - 1f;
                float a = Mathf.Clamp01(inner(u, v)), o = Mathf.Clamp01(outer(u, v));
                float g = a;                                    // white inside (takes the mark color), black outline around it
                px[y * N + x] = new Color(g, g, g, Mathf.Max(a, o * 0.92f));
            }
            t.SetPixels(px); t.Apply(true);
            return t;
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
            System.Func<float, float, float, float> xShape = (u, v, grow) =>
            {
                float a = Mathf.Abs(u - v) * 0.7071f, b = Mathf.Abs(u + v) * 0.7071f;
                float lim = 1f - Smooth(0.72f + grow, 0.8f + grow, Mathf.Max(Mathf.Abs(u), Mathf.Abs(v)));
                float w1 = 0.10f + 0.025f * Mathf.Sin(u * 9f) + grow, w2 = 0.10f + 0.025f * Mathf.Sin(v * 11f) + grow;
                float bar = Mathf.Max(1f - Smooth(w1, w1 + 0.03f, a), 1f - Smooth(w2, w2 + 0.03f, b));
                return bar * lim;
            };
            xTex = DrawOutlined("X", (u, v) => xShape(u, v, 0f), (u, v) => xShape(u, v, 0.07f));      // a bold X with a crisp dark outline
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
            emptyMat = MakeOnTop("ChamberEmpty", 4019, emptyTex);
            // weak spot highlight: a soft glowing patch laid over the body part (additive, like Red Dead's lit-up crit zones)
            glowTex = Draw("Glow", (u, v) =>
            {
                float r = Mathf.Sqrt(u * u + v * v);
                float soft = Mathf.Pow(Mathf.Clamp01(1f - r), 1.4f);
                float core = 1f - Smooth(0.15f, 0.65f, r);
                return Mathf.Clamp01(0.7f * soft + 0.45f * core);
            });
            glowMat = MakeOnTop("Glow", 4012, glowTex);
            // a core segment: one 30-degree piece of a thick ring (with a gap), brushed edges; 12 of them rotated make the core
            segTex = Draw("Segment", (u, v) =>
            {
                float r = Mathf.Sqrt(u * u + v * v), ang = Mathf.Atan2(u, v) * Mathf.Rad2Deg;      // 0 = straight up
                float band = (1f - Smooth(0.92f, 0.95f, r)) * Smooth(0.66f, 0.69f, r);
                float arc = 1f - Smooth(10.2f, 11.2f, Mathf.Abs(ang));
                return band * arc;
            });
            centreTex = Draw("CoreCentre", (u, v) =>
            {
                float r = Mathf.Sqrt(u * u + v * v);
                return 1f - Smooth(0.48f, 0.56f, r);
            });
            var eye = LoadTexture("DE_CoreEye.png");
            centreMat = MakeOnTop("CoreCentre", 4021, eye != null ? eye : centreTex);
            organMat = MakeOnTop("Organ", 4014, glowTex);
            // real organ art (mod/Deadeye/Textures/DE_Organ_*.png), layered back to front: the heart sits over the lungs
            string[] organOrder = { "Guts", "Kidney", "Spleen", "Liver", "Stomach", "Lung", "Heart", "Brain", "Throat", "Eye" };
            for (int i = 0; i < organOrder.Length; i++)
            {
                var t = LoadTexture("DE_Organ_" + organOrder[i] + ".png");
                organMats[organOrder[i]] = t != null ? MakeOnTop("Organ_" + organOrder[i], 4006 + i, t) : organMat;
            }
            // the core meter looks like the Deadeye icon: an eye with an X, ringed by 10 brushed segments
            var iconEye = LoadTexture("DE_Core_Eye.png"); var iconSeg = LoadTexture("DE_Core_Seg.png");
            if (iconEye != null) centreMat.mainTexture = iconEye;
            segMat = MakeOnTop("Segment", 4021, iconSeg != null ? iconSeg : segTex);
            screenMat = MakeOnTop("Screen", 4000, null);              // the World look: a plain overlay (works on every renderer)
            edgeMat = MakeOnTop("Edges", 4001, vignetteTex);           // dark edges: black, alpha from the vignette
            dotMat = MakeOnTop("Spot", 4018, dotTex);
            xMat = MakeOnTop("Paint", 4020, xTex);
            lineMat = Make("Streak", false, 4016, null);
            // impact effects: additive sparks, shock ring and hot core; an alpha-blended smoke puff
            var sparkTex = Draw("Spark", (u, v) =>
            {
                float t = (v + 1f) * 0.5f;                                          // 0 tail .. 1 head
                float width = Mathf.Lerp(0.12f, 0.55f, t);
                return (1f - Smooth(width * 0.3f, width, Mathf.Abs(u))) * Mathf.Pow(t, 1.6f) * (1f - Smooth(0.86f, 1f, v));
            });
            var shockTex = Draw("Shock", (u, v) =>
            {
                float r = Mathf.Sqrt(u * u + v * v);
                float band = 1f - Smooth(0.0f, 0.045f, Mathf.Abs(r - 0.86f));
                float inner = 0.12f * Smooth(0.35f, 0.86f, r) * (1f - Smooth(0.86f, 0.9f, r));
                return Mathf.Max(band, inner);
            });
            var smokeTex = Draw("Smoke", (u, v) =>
            {
                float r = Mathf.Sqrt(u * u + v * v), a = Mathf.Atan2(v, u);
                float lump = r * (1f + 0.11f * Mathf.Sin(a * 5f) + 0.07f * Mathf.Sin(a * 9f + 1.3f) + 0.05f * Mathf.Sin(a * 13f + 2.1f));
                return Mathf.Pow(1f - Smooth(0.2f, 0.95f, lump), 1.4f) * 0.85f;
            });
            sparkMat = Make("Spark", false, 4023, sparkTex, true);
            shockMat = Make("Shock", false, 4022, shockTex, true);
            hotMat = Make("Hot", false, 4024, glowTex, true);
            smokeMat = MakeOnTop("Smoke", 4017, smokeTex);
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
            if (k <= 0.002f)
            {
                if (screenR != null) screenR.enabled = false;
                if (edgeR != null) edgeR.enabled = false;
                if (flashR != null) { flashAmt = Mathf.MoveTowards(flashAmt, 0f, Time.unscaledDeltaTime * 2.2f); flashR.enabled = flashAmt > 0.01f; if (flashR.enabled) SetColor(flashMat, new Color(1f, 0.97f, 0.9f, flashAmt)); }
                return;
            }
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
            DeadeyeScript.WorldLook(out var tint, out float strength);
            float a = Mathf.SmoothStep(0f, 1f, k);
            // the heartbeat: the world dips a little darker on every beat
            float beat = Mathf.Pow(Mathf.Abs(Mathf.Sin(Time.unscaledTime * 3.7f)), 10f);
            tint *= 1f - 0.16f * beat;
            screenR.enabled = strength > 0.01f;
            SetColor(screenMat, new Color(tint.r, tint.g, tint.b, Mathf.Clamp01(strength + 0.06f * beat) * a));
            if (edgeT == null || edgeT.parent != cam) { if (edgeT != null) Object.Destroy(edgeT.gameObject); edgeR = Shell("Deadeye_Edges", edgeMat, cam, 0.21f, ref edgeT); }
            edgeR.enabled = DeadeyeScript.Vignette > 0.01f;
            SetColor(edgeMat, new Color(0f, 0f, 0f, a));
            Fx(cam, a);
        }

        // ------------------------------------------------------------------ the extra: a flash going in and out
        static Transform flashT; static Renderer flashR; static Material flashMat;
        static float flashAmt;
        internal static void Flash(float amount) { flashAmt = Mathf.Max(flashAmt, amount); }

        static Renderer Shell(string name, Material m, Transform cam, float scale, ref Transform t)
        {
            var go = new GameObject(name);
            go.AddComponent<MeshFilter>().sharedMesh = SphereMesh();
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            t = go.transform; t.SetParent(cam, false); t.localPosition = Vector3.zero; t.localRotation = Quaternion.identity; t.localScale = Vector3.one * scale;
            return r;
        }

        static void Fx(Transform cam, float a)
        {
            if (flashMat == null) flashMat = Make("Flash", false, 4002, null);
            if (flashT == null || flashT.parent != cam) { if (flashT != null) Object.Destroy(flashT.gameObject); flashR = Shell("Deadeye_Flash", flashMat, cam, 0.2f, ref flashT); }
            flashAmt = Mathf.MoveTowards(flashAmt, 0f, Time.unscaledDeltaTime * 2.2f);
            flashR.enabled = flashAmt > 0.01f;
            if (flashR.enabled) SetColor(flashMat, new Color(1f, 0.97f, 0.9f, flashAmt));
        }

        // ------------------------------------------------------------------ quads (spots, X's, bursts, the wrist core)
        internal sealed class Quad { public Transform t; public Renderer r; public int k; }
        static readonly Stack<Quad>[] free = Enumerable.Range(0, 11).Select(_ => new Stack<Quad>()).ToArray();   // 0 dot, 1 X, 2 glow, 3 ring, 4 core segment, 5 core centre, 6 organ, 7 spark, 8 shock ring, 9 smoke, 10 hot glow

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
            r.sharedMaterial = k == 7 ? sparkMat : k == 8 ? shockMat : k == 9 ? smokeMat : k == 10 ? hotMat : k == 1 ? xMat : k == 2 ? glowMat : k == 3 ? emptyMat : k == 4 ? segMat : k == 5 ? centreMat : k == 6 ? organMat : dotMat; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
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
                lr.startWidth = 0.009f; lr.endWidth = 0.004f;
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

        // ------------------------------------------------------------------ impacts: what you see when a Deadeye shot lands
        // A white-hot flash, a shock ring, sparks that streak along their path and fall, a puff of smoke, a few embers.
        // Everything runs on game time (with a floor), so in Deadeye it plays out in slow motion.
        const bool Off = true;
        sealed class Bit { public Quad q; public int kind; public Vector3 pos, vel; public float age, life, a, b, grav, spin; public Color c, cool; }
        static readonly List<Bit> bits = new List<Bit>();
        internal static void Impact(Vector3 pos, Color col, float size, float power, Vector3 toward)
        {
            if (Off) return;                          // no hit effects: the game's own blood and gore say it all
            if (bits.Count > 180) return;
            size = Mathf.Max(0.04f, size); power = Mathf.Clamp01(power);
            if (toward.sqrMagnitude < 1e-4f) toward = Vector3.up;
            toward.Normalize();
            Color hot = Color.Lerp(Color.white, col, 0.25f);
            void Add(int kind, Vector3 v, float life, float a, float b, float grav, Color c, float spin = 0f)
                => bits.Add(new Bit { q = Get(kind), kind = kind, pos = pos, vel = v, life = life, a = a, b = b, grav = grav, c = c, cool = col, spin = spin });
            Add(10, Vector3.zero, 0.16f, size * 2.4f, size * 4.6f, 0f, hot);                         // flash
            Add(8, Vector3.zero, 0.28f, size * 0.6f, size * (2.6f + 1.2f * power), 0f, new Color(col.r, col.g, col.b, 0.3f));   // a faint heat ripple, not a circle
            int sparks = 8 + Mathf.RoundToInt(12f * power);
            for (int i = 0; i < sparks; i++)
            {
                Vector3 d = (Random.onUnitSphere + toward * 0.8f).normalized;
                float sp = Random.Range(1.4f, 4.6f) * (0.6f + power * 0.6f);
                Add(7, d * sp, Random.Range(0.22f, 0.5f), size * 0.15f, 0.035f + sp * 0.022f, 7f, hot);
            }
            for (int i = 0; i < 2 + Mathf.RoundToInt(power * 2f); i++)                               // smoke: a dark, tinted puff
            {
                var sc = new Color(col.r * 0.25f + 0.06f, col.g * 0.2f + 0.05f, col.b * 0.2f + 0.05f, 0.55f);
                Add(9, (toward * 0.12f + Random.insideUnitSphere * 0.1f + Vector3.up * 0.12f), Random.Range(0.6f, 0.95f),
                    size * 0.7f, size * Random.Range(2.2f, 3.2f), -0.08f, sc, Random.Range(-90f, 90f));
            }
            for (int i = 0; i < 3 + Mathf.RoundToInt(power * 4f); i++)                               // embers that hang and fall
                Add(10, (Random.onUnitSphere + toward).normalized * Random.Range(0.3f, 1.1f), Random.Range(0.6f, 1.1f),
                    size * 0.16f, size * 0.08f, 1.6f, Color.Lerp(new Color(1f, 0.75f, 0.35f), col, 0.4f));
        }

        static void TickBits(Transform cam)
        {
            float dt = Mathf.Max(Time.deltaTime, Time.unscaledDeltaTime * 0.25f);
            for (int i = bits.Count - 1; i >= 0; i--)
            {
                var p = bits[i]; p.age += dt; float u = p.age / p.life;
                if (u >= 1f || p.q.t == null) { Put(p.q); bits.RemoveAt(i); continue; }
                p.vel += Vector3.down * p.grav * dt; p.vel *= 1f - Mathf.Min(0.9f, dt * (p.kind == 9 ? 2.5f : 1.2f));
                p.pos += p.vel * dt;
                var c = p.c;
                switch (p.kind)
                {
                    case 7:   // spark: a streak along its velocity, cooling from white to the hit's color
                    {
                        var col = Color.Lerp(c, p.cool, Mathf.Min(1f, u * 1.6f)); col.a = (1f - u * u);
                        Vector3 v = p.vel.sqrMagnitude > 1e-4f ? p.vel : cam.up;
                        float len = p.b * Mathf.Clamp(p.vel.magnitude / 2.5f, 0.35f, 1.6f);
                        PlacePatch(p.q, p.pos - v.normalized * len * 0.4f, p.a, len, v, col, cam);
                        break;
                    }
                    case 8:   // shock ring: fast out, fades
                    {
                        float e = 1f - Mathf.Pow(1f - u, 3f); c.a *= Mathf.Pow(1f - u, 1.6f);
                        Place(p.q, p.pos, Mathf.Lerp(p.a, p.b, e), c, cam, 0f);
                        break;
                    }
                    case 9:   // smoke: swells, drifts, thins out
                    {
                        float e = 1f - Mathf.Pow(1f - u, 2f); c.a *= Mathf.Sin(Mathf.Min(1f, u * 3f) * Mathf.PI * 0.5f) * (1f - u);
                        Place(p.q, p.pos, Mathf.Lerp(p.a, p.b, e), c, cam, p.spin * u);
                        break;
                    }
                    default:  // flash / ember
                    {
                        float flick = p.life < 0.2f ? 1f : 0.75f + 0.25f * Mathf.Sin(p.age * 40f + i);
                        c.a *= (1f - u) * (1f - u) * flick;
                        Place(p.q, p.pos, Mathf.Lerp(p.a, p.b, u), c, cam, 0f);
                        break;
                    }
                }
            }
        }

        // streaks: a thin line from your hand to the spot a strike lands on
        sealed class Streak { public LineRenderer lr; public float t0; public Color c; }
        static readonly List<Streak> streaks = new List<Streak>();
        static readonly Stack<LineRenderer> freeLines = new Stack<LineRenderer>();
        internal static Material LineMat { get { EnsureAssets(); return lineMat; } }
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

        internal static bool Animating => bursts.Count > 0 || streaks.Count > 0 || bits.Count > 0;

        internal static void TickEffects(Transform cam)
        {
            float now = Time.unscaledTime;
            TickBits(cam);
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

        // ------------------------------------------------------------------ the Deadeye core: turn your hand over and it's on the back of it
        // A ring of 12 segments around a small centre; segments go dark as Deadeye drains (the last one fades).
        const int Segs = 15, Ring = 10;   // Ring: segments drawn round the eye
        static readonly Quad[] seg = new Quad[Segs];
        static Quad centre;
        static bool coreShown;
        static float coreFade;

        static RagdollHand BackOfHandUp(Player pl, Transform cam)
        {
            RagdollHand best = null; float bestAng = 50f;
            foreach (var h in new[] { pl.creature.handLeft, pl.creature.handRight })
            {
                if (h == null) continue;
                Vector3 to = cam.position - h.transform.position; float d = to.magnitude;
                if (d > 0.75f || d < 0.12f) continue;
                float ang = Vector3.Angle(-h.PalmDir, to);               // the back of the hand faces your eyes
                if (ang < bestAng) { bestAng = ang; best = h; }
            }
            return best;
        }

        internal static void Wrist(float value, bool owned)
        {
            var pl = Player.local;
            RagdollHand hand = null; Transform cam = null;
            if (owned && pl != null && pl.creature != null && pl.head != null && pl.head.cam != null) { cam = pl.head.cam.transform; hand = BackOfHandUp(pl, cam); }
            coreFade = Mathf.MoveTowards(coreFade, hand != null ? 1f : 0f, Time.unscaledDeltaTime * 6f);
            if (coreFade <= 0.01f || hand == null && cam == null)
            {
                if (coreShown) { foreach (var q in seg) if (q != null && q.t != null) q.t.gameObject.SetActive(false); if (centre != null && centre.t != null) centre.t.gameObject.SetActive(false); coreShown = false; }
                return;
            }
            if (hand == null) hand = pl.creature.handLeft;
            Vector3 pos = hand.transform.position - hand.PalmDir * 0.035f;
            Vector3 dir = (pos - cam.position).normalized;
            Vector3 up = Vector3.ProjectOnPlane(cam.up, dir).normalized, right = Vector3.Cross(up, dir);
            Color lit = new Color(0.97f, 0.96f, 0.93f), dark = new Color(0.36f, 0.36f, 0.36f), yellow = new Color(1f, 0.82f, 0.15f);
            int n = Ring;                                                              // always 10: the ring shows how full your core is
            for (int i = 0; i < Segs; i++)
            {
                if (seg[i] == null || seg[i].t == null) seg[i] = Get(4);
                if (i >= n) { seg[i].t.gameObject.SetActive(false); continue; }
                seg[i].t.gameObject.SetActive(true);
                float fill = Mathf.Clamp01(value * n - i), over = Mathf.Clamp01(Core.Over * n - i);
                var c = over > 0f ? Color.Lerp(lit, yellow, over) : Color.Lerp(dark, lit, fill);   // the yellow bar from Snake Oil
                if (Core.Boosted && over <= 0f && fill > 0f) c = Color.Lerp(c, new Color(1f, 0.6f, 0.35f), 0.35f);   // a cigar warms it
                c.a = (0.7f + 0.3f * Mathf.Max(fill, over)) * coreFade;
                seg[i].t.position = pos;
                seg[i].t.rotation = Quaternion.LookRotation(dir, up) * Quaternion.Euler(0f, 0f, -36f * (i + 0.5f));   // clockwise from the top, 36 degrees each
                seg[i].t.localScale = Vector3.one * 0.08f;
                Tint(seg[i].r, c);
            }
            if (centre == null || centre.t == null) centre = Get(5);
            centre.t.gameObject.SetActive(true);
            var cc = Color.Lerp(dark, lit, 0.35f + 0.65f * value); cc.a = coreFade;
            Place(centre, pos, 0.08f, cc, cam, 0f);          // the eye texture shares the ring's frame
            coreShown = true;
        }

        // ------------------------------------------------------------------ the same meter, in view: low in your sight while Deadeye
        // is on (and for a moment after it changes), so you can watch it drain without turning your hand over.
        static readonly Quad[] hudSeg = new Quad[Segs]; static Quad hudCentre; static float hudFade; static bool hudShown;
        static Vector3 hudFwd = Vector3.forward;
        internal static void HudMeter(float value, bool show)
        {
            var pl = Player.local; Transform cam = pl != null && pl.head != null && pl.head.cam != null ? pl.head.cam.transform : null;
            hudFade = Mathf.MoveTowards(hudFade, show && cam != null && DeadeyeScript.meterInView ? 1f : 0f, Time.unscaledDeltaTime * 5f);
            if (hudFade <= 0.01f || cam == null)
            {
                if (hudShown) { foreach (var q in hudSeg) if (q != null && q.t != null) q.t.gameObject.SetActive(false); if (hudCentre != null && hudCentre.t != null) hudCentre.t.gameObject.SetActive(false); hudShown = false; }
                return;
            }
            // follows your view gently (no hard head-lock): low and a little left of centre
            hudFwd = Vector3.Slerp(hudFwd, cam.forward, Time.unscaledDeltaTime * 6f);
            Vector3 f = hudFwd.normalized, r = Vector3.Cross(Vector3.up, f).normalized; if (r.sqrMagnitude < 0.01f) r = cam.right;
            Vector3 u = Vector3.Cross(f, r);
            Vector3 pos = cam.position + f * 0.9f - u * 0.28f - r * 0.16f;
            Vector3 dir = (pos - cam.position).normalized, up = Vector3.ProjectOnPlane(u, dir).normalized;
            Color lit = new Color(0.97f, 0.96f, 0.93f), dark = new Color(0.36f, 0.36f, 0.36f), yellow = new Color(1f, 0.82f, 0.15f);
            int n = Ring;                                                              // always 10: the ring shows how full your core is
            for (int i = 0; i < Segs; i++)
            {
                if (hudSeg[i] == null || hudSeg[i].t == null) hudSeg[i] = Get(4);
                if (i >= n) { hudSeg[i].t.gameObject.SetActive(false); continue; }
                hudSeg[i].t.gameObject.SetActive(true);
                float fill = Mathf.Clamp01(value * n - i), over = Mathf.Clamp01(Core.Over * n - i);
                var c = over > 0f ? Color.Lerp(lit, yellow, over) : Color.Lerp(dark, lit, fill);
                if (Core.Boosted && over <= 0f && fill > 0f) c = Color.Lerp(c, new Color(1f, 0.6f, 0.35f), 0.35f);
                c.a = (0.55f + 0.35f * Mathf.Max(fill, over)) * hudFade;
                hudSeg[i].t.position = pos;
                hudSeg[i].t.rotation = Quaternion.LookRotation(dir, up) * Quaternion.Euler(0f, 0f, -36f * (i + 0.5f));
                hudSeg[i].t.localScale = Vector3.one * 0.075f;
                Tint(hudSeg[i].r, c);
            }
            if (hudCentre == null || hudCentre.t == null) hudCentre = Get(5);
            hudCentre.t.gameObject.SetActive(true);
            var cc = Color.Lerp(dark, lit, 0.35f + 0.65f * value); cc.a = hudFade * 0.9f;
            Place(hudCentre, pos, 0.075f, cc, cam, 0f);
            hudShown = true;
        }

        internal static void Teardown()
        {
            if (screen != null) Object.Destroy(screen.gameObject);
            screen = null; screenR = null;
            if (edgeT != null) Object.Destroy(edgeT.gameObject); edgeT = null; edgeR = null;
            if (flashT != null) Object.Destroy(flashT.gameObject);
            flashT = null; flashR = null;
            AimLine(0, false, default, default, default); AimLine(1, false, default, default, default);
            foreach (var b in bursts) Put(b.q); bursts.Clear();
            foreach (var p in bits) Put(p.q); bits.Clear();
            foreach (var s in streaks) if (s.lr != null) { s.lr.gameObject.SetActive(false); freeLines.Push(s.lr); }
            streaks.Clear();
        }
    }
}
