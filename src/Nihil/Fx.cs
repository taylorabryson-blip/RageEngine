// Nihil Force - the look. Everything is drawn at runtime (procedural textures, batched quads, the game's own URP Unlit
// shader), no asset bundle. Style: dark matter. Black cores, deep violet light that never goes white, and glitching:
// blocks and slices that jump out of place for a frame like the void is breaking the picture.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Nihil
{
    internal static class Fx
    {
        // ------------------------------------------------------------------ palette: black, and grey/white only as an accent
        internal static readonly Color Void = new Color(0.004f, 0.004f, 0.005f, 1f);      // the black
        internal static readonly Color Smoke = new Color(0.05f, 0.05f, 0.055f, 1f);       // black fog, a shade off the void so layers read
        internal static readonly Color Static = new Color(0.62f, 0.62f, 0.64f, 1f);      // grey static (alpha-blended, never a glow)
        internal static readonly Color Ash = new Color(0.07f, 0.07f, 0.075f, 1f);

        // ------------------------------------------------------------------ atlas (4x4 cells)
        internal const int PuffA = 0;          // 0..5: soft noisy puffs, alpha 1 -> 0.15 (fade = walk the cells)
        internal const int Tongue = 6, TongueThin = 7, Block = 8, BlockHalf = 9, Streak = 10, Spark = 11, Halo = 12, Ring = 13, Disc = 14, Snow = 15;
        static Texture2D atlas;
        internal static Rect Cell(int i) { int x = i % 4, y = i / 4; return new Rect(x * 0.25f, 1f - (y + 1) * 0.25f, 0.25f, 0.25f); }
        internal static Rect Sub(int cell, float y0, float y1) { var r = Cell(cell); return new Rect(r.x, r.y + r.height * y0, r.width, r.height * (y1 - y0)); }

        static float Hash(int x, int y, int s) { unchecked { int h = x * 374761393 + y * 668265263 + s * 982451653; h = (h ^ (h >> 13)) * 1274126177; return ((h ^ (h >> 16)) & 0xffff) / 65535f; } }
        static float Noise(float x, float y, int s)
        {
            int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y); float fx = x - xi, fy = y - yi;
            fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
            float a = Hash(xi, yi, s), b = Hash(xi + 1, yi, s), c = Hash(xi, yi + 1, s), d = Hash(xi + 1, yi + 1, s);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }
        static float Fbm(float x, float y, int s) => Noise(x, y, s) * 0.55f + Noise(x * 2.1f, y * 2.1f, s + 7) * 0.3f + Noise(x * 4.3f, y * 4.3f, s + 13) * 0.15f;
        static float Sm(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3f - 2f * t); }

        /// The same function is used by tools/nihil/preview.py to draw the preview pictures.
        internal static float CellAlpha(int cell, float u, float v)   // u,v in 0..1 inside the cell
        {
            float cx = u * 2f - 1f, cy = v * 2f - 1f, r = Mathf.Sqrt(cx * cx + cy * cy), ang = Mathf.Atan2(cy, cx);
            if (cell <= 5)
            {
                float k = new[] { 1f, 0.8f, 0.6f, 0.45f, 0.3f, 0.15f }[cell];
                float n = Fbm(u * 5f + cell * 3.1f, v * 5f, 11);
                return k * Sm(1f, 0.25f, r + (n - 0.5f) * 0.55f);
            }
            if (cell == Tongue || cell == TongueThin)
            {
                float w = cell == Tongue ? 0.55f : 0.3f;
                float half = w * Mathf.Pow(Mathf.Clamp01(1f - v), 0.6f) * Sm(0f, 0.18f, v);          // wide at the base, a point at the top
                float n = Fbm(u * 4f, v * 3f, 23) - 0.5f;
                float dx = Mathf.Abs(cx + n * 0.35f * v);
                return (cell == Tongue ? 1f : 0.8f) * Sm(half, half * 0.35f, dx) * Sm(1f, 0.82f, v);
            }
            if (cell == Block || cell == BlockHalf)
            {
                float e = Mathf.Max(Mathf.Abs(cx), Mathf.Abs(cy));
                return (cell == Block ? 1f : 0.5f) * (e < 0.92f ? 1f : 0f);
            }
            if (cell == Streak) return Sm(0.35f, 0f, Mathf.Abs(cx)) * Sm(1f, 0.6f, Mathf.Abs(cy));
            if (cell == Spark) return Sm(0.6f, 0f, r);
            if (cell == Halo) return Mathf.Pow(Sm(1f, 0f, r), 1.6f);
            if (cell == Ring) return Sm(0.09f, 0f, Mathf.Abs(r - 0.82f)) * 0.9f;
            if (cell == Disc) return Sm(0.92f, 0.84f, r);
            // static: TV snow, chunky pixels on or off
            int gx = Mathf.FloorToInt(u * 24f), gy = Mathf.FloorToInt(v * 24f);
            return Hash(gx, gy, 77) > 0.55f ? 1f : 0f;
        }

        static Texture2D Atlas()
        {
            if (atlas != null) return atlas;
            const int N = 128;
            atlas = new Texture2D(N * 4, N * 4, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, name = "Nihil_Atlas" };
            var px = new Color32[N * 4 * N * 4];
            for (int cell = 0; cell < 16; cell++)
            {
                int ox = (cell % 4) * N, oy = (3 - cell / 4) * N;
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        float a = CellAlpha(cell, (x + 0.5f) / N, (y + 0.5f) / N);
                        if (x < 1 || y < 1 || x >= N - 1 || y >= N - 1) a = 0f;           // keep mips from bleeding
                        px[(oy + y) * N * 4 + ox + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255));
                    }
            }
            atlas.SetPixels32(px); atlas.Apply(true, true);
            return atlas;
        }

        // ------------------------------------------------------------------ materials
        internal enum Blend { Alpha, Add }
        static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
        internal static Material Mat(Blend b, bool xray)
        {
            string key = b + (xray ? "X" : "W");
            if (mats.TryGetValue(key, out var m) && m != null) return m;
            if (xray)
            {
                // Seeing through walls needs a shader that can skip the depth test. URP's Unlit can't (its depth test is fixed),
                // but the game's UI shader can: its depth test is a material setting. If it's missing, Layer.Build falls back to
                // drawing the X-ray right in front of your eyes along the same line of sight.
                var ui = Shader.Find("UI/Default");
                if (ui != null && ui.isSupported)
                {
                    var mx = new Material(ui) { name = "Nihil_" + key, renderQueue = 4010 + (int)b };
                    mx.SetFloat("unity_GUIZTestMode", (float)CompareFunction.Always);
                    mx.mainTexture = Atlas();
                    mats[key] = mx; XrayThroughWalls = true;
                    return mx;
                }
                XrayThroughWalls = false;
            }
            var sh = Shader.Find("Universal Render Pipeline/Unlit");
            bool urp = sh != null && sh.isSupported;
            if (!urp) sh = Shader.Find("Sprites/Default") ?? Shader.Find("UI/Default");
            m = new Material(sh) { name = "Nihil_" + key, renderQueue = xray ? 4010 + (int)b : 3050 + (int)b };
            if (urp)
            {
                m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f);
                m.SetOverrideTag("RenderType", "Transparent");
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", b == Blend.Add ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
                m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_ZWrite", 0f);
                m.SetFloat("_Cull", 0f);
                m.SetFloat("_ZTest", xray ? (float)CompareFunction.Always : (float)CompareFunction.LessEqual);
            }
            var t = Atlas();
            m.mainTexture = t;
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", t);
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", t);
            mats[key] = m;
            return m;
        }

        internal static bool XrayThroughWalls;
        static readonly MaterialPropertyBlock mpb = new MaterialPropertyBlock();
        internal static void Tint(Renderer r, Color c) { r.GetPropertyBlock(mpb); mpb.SetColor("_BaseColor", c); mpb.SetColor("_Color", c); r.SetPropertyBlock(mpb); }

        // ------------------------------------------------------------------ camera
        internal static Camera Cam
        {
            get
            {
                var p = ThunderRoad.Player.local;
                if (p != null && p.head != null && p.head.cam != null) return p.head.cam;
                return Camera.main;
            }
        }

        static Transform root;
        internal static Transform Root
        {
            get { if (root == null) { root = new GameObject("Nihil_Fx").transform; Object.DontDestroyOnLoad(root.gameObject); } return root; }
        }

        // ------------------------------------------------------------------ a batch of quads drawn as one mesh
        internal struct Q
        {
            public Vector3 p; public float w, h, rot; public Rect uv;
            public bool flat; public Quaternion orient;          // flat: lies in orient's XY plane instead of facing the camera
            public bool along; public Vector3 dir;               // along: long axis follows dir (streaks, tongues)
        }

        internal sealed class Layer
        {
            readonly GameObject go; readonly Mesh mesh; readonly MeshRenderer mr;
            internal readonly List<Q> quads = new List<Q>(64);
            readonly List<Vector3> v = new List<Vector3>(256); readonly List<Vector2> uv = new List<Vector2>(256); readonly List<int> tri = new List<int>(384);
            readonly List<Color32> vc = new List<Color32>(256);
            internal Color color; readonly bool xray;
            internal Layer(string name, Blend b, bool xray, Color c)
            {
                go = new GameObject("Nihil_" + name); go.transform.SetParent(Root, false);
                mesh = new Mesh { name = "Nihil_" + name }; mesh.MarkDynamic();
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = Mat(b, xray); this.xray = xray;
                mr.shadowCastingMode = ShadowCastingMode.Off; mr.receiveShadows = false;
                color = c;
            }
            internal void Add(Q q) => quads.Add(q);
            internal void Clear() => quads.Clear();
            internal void Build(Camera cam, float alpha)
            {
                v.Clear(); uv.Clear(); tri.Clear(); vc.Clear();
                if (cam == null || quads.Count == 0 || alpha <= 0.001f) { mesh.Clear(); mr.enabled = false; return; }
                mr.enabled = true;
                Vector3 cr = cam.transform.right, cu = cam.transform.up, cp = cam.transform.position;
                bool project = xray && !XrayThroughWalls;
                foreach (var q0 in quads)
                {
                    var q = q0;
                    if (project)
                    {
                        // fallback X-ray: slide each quad toward the eye along its line of sight, shrunk to match
                        var d = q.p - cp; float dist = d.magnitude;
                        if (dist > 0.5f) { float k = 0.45f / dist; q.p = cp + d * k; q.w *= k; q.h *= k; }
                    }
                    Vector3 ax, ay;
                    if (q.flat) { ax = q.orient * Vector3.right; ay = q.orient * Vector3.up; }
                    else if (q.along && q.dir.sqrMagnitude > 1e-6f)
                    {
                        ay = q.dir.normalized; ax = Vector3.Cross(ay, q.p - cp).normalized;
                        if (ax.sqrMagnitude < 0.5f) ax = cr;
                    }
                    else { float c = Mathf.Cos(q.rot), s = Mathf.Sin(q.rot); ax = cr * c + cu * s; ay = -cr * s + cu * c; }
                    ax *= q.w * 0.5f; ay *= q.h * 0.5f;
                    int i = v.Count;
                    v.Add(q.p - ax - ay); v.Add(q.p + ax - ay); v.Add(q.p + ax + ay); v.Add(q.p - ax + ay);
                    uv.Add(new Vector2(q.uv.xMin, q.uv.yMin)); uv.Add(new Vector2(q.uv.xMax, q.uv.yMin));
                    uv.Add(new Vector2(q.uv.xMax, q.uv.yMax)); uv.Add(new Vector2(q.uv.xMin, q.uv.yMax));
                    tri.Add(i); tri.Add(i + 1); tri.Add(i + 2); tri.Add(i); tri.Add(i + 2); tri.Add(i + 3);
                    for (int k = 0; k < 4; k++) vc.Add(new Color32(255, 255, 255, 255));
                }
                mesh.Clear(); mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetColors(vc); mesh.SetTriangles(tri, 0, false);
                mesh.bounds = new Bounds(cp, Vector3.one * 2000f);
                var c2 = color; c2.a *= alpha; Tint(mr, c2);
            }
            internal void Destroy() { if (go != null) Object.Destroy(go); if (mesh != null) Object.Destroy(mesh); }
        }

        // ------------------------------------------------------------------ effects
        internal abstract class Effect
        {
            internal bool dead;
            internal abstract void Late(float dt, Camera cam);
            internal abstract void Destroy();
        }
        static readonly List<Effect> effects = new List<Effect>();
        internal static T Add<T>(T e) where T : Effect { effects.Add(e); return e; }

        internal static void Late()
        {
            var cam = Cam; float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            for (int i = effects.Count - 1; i >= 0; i--)
            {
                var e = effects[i];
                if (!e.dead) { try { e.Late(dt, cam); } catch (System.Exception ex) { Debug.LogWarning("[Nihil] fx: " + ex.Message); e.dead = true; } }
                if (e.dead) { e.Destroy(); effects.RemoveAt(i); }
            }
        }
        internal static void Clear() { foreach (var e in effects) e.Destroy(); effects.Clear(); }


        static float R(float a, float b) => Random.Range(a, b);
        static Rect NoiseUv() { var r = Cell(Snow); float w = r.width * R(0.25f, 0.6f), h = r.height * R(0.05f, 0.2f); return new Rect(r.x + R(0f, r.width - w), r.y + R(0f, r.height - h), w, h); }

        // ---------------------------------------------------------- the darkness in your hand: boiling black fog, static and tears
        internal sealed class Orb : Effect
        {
            readonly Layer dark = new Layer("OrbDark", Blend.Alpha, false, Void);
            readonly Layer smoke = new Layer("OrbSmoke", Blend.Alpha, false, Smoke);
            readonly Layer stat = new Layer("OrbStatic", Blend.Alpha, false, Static);
            internal Vector3 pos; internal float charge, show, pull, scale = 1f; internal bool on;
            float spin, glitchT;
            struct Swirl { public float ang, rad, speed, size, tilt, bob; public int cell; public bool black; }
            readonly List<Swirl> swirl = new List<Swirl>();
            struct Wisp { public Vector3 p, vel; public float life, max, size; }
            readonly List<Wisp> wisps = new List<Wisp>();
            struct Tear { public float y, h, dx; public bool stat; }
            readonly List<Tear> tears = new List<Tear>();
            readonly List<Vector3> specks = new List<Vector3>();
            float emit;

            internal override void Late(float dt, Camera cam)
            {
                show = Mathf.MoveTowards(show, on ? 1f : 0f, dt * (on ? 5f : 3f));
                dark.Clear(); smoke.Clear(); stat.Clear();
                if (show <= 0.001f || cam == null) { dark.Build(cam, 0); smoke.Build(cam, 0); stat.Build(cam, 0); wisps.Clear(); return; }
                float c = Mathf.Clamp01(charge);
                float rad = Mathf.Lerp(0.04f, 0.1f, c) * (0.6f + 0.4f * show) * (1f + pull * 0.35f) * scale;
                spin += dt * (2.5f + 4f * c + pull * 8f);
                Vector3 right = cam.transform.right, up = cam.transform.up, fwd = cam.transform.forward;

                // a dense black heart that never sits still
                for (int i = 0; i < 7; i++)
                {
                    var j = (right * Mathf.Sin(spin * 3.1f + i * 2f) + up * Mathf.Cos(spin * 2.7f + i * 1.3f)) * rad * 0.18f;
                    dark.Add(new Q { p = pos + j, w = rad * 2.6f, h = rad * 2.6f, uv = Cell(PuffA), rot = spin * (i % 2 == 0 ? 1f : -1f) + i });
                }
                // the vortex: arms of darkness spiralling into the palm, like smoke drawn down a drain
                for (int arm = 0; arm < 3; arm++)
                    for (int j = 0; j < 7; j++)
                    {
                        float u = j / 7f;
                        float ang = spin * 1.6f + arm * 2.094f + u * 4.2f;
                        float rr = rad * (0.7f + u * 3.4f) * (1f - pull * 0.3f);
                        var off = (right * Mathf.Cos(ang) + up * Mathf.Sin(ang)) * rr + fwd * (u * rad * 0.6f);
                        var tangent = (right * -Mathf.Sin(ang) + up * Mathf.Cos(ang));
                        var q = new Q { p = pos + off, w = rad * (1.2f - u * 0.5f), h = rad * (2.2f + u), uv = Cell(PuffA + Mathf.Min(5, 1 + (int)(u * 4f))), along = true, dir = tangent - off.normalized * 0.6f };
                        if (j < 4) dark.Add(q); else smoke.Add(q);
                    }
                // fog swirling around it, thick and boiling
                int want = Mathf.RoundToInt(Mathf.Lerp(14f, 26f, c) * (1f + pull * 0.5f));
                while (swirl.Count < want)
                    swirl.Add(new Swirl { ang = R(0f, 6.28f), rad = R(0.7f, 2.4f), speed = R(1.2f, 3.2f) * (Random.value < 0.8f ? 1f : -1f), size = R(1.1f, 2.2f), tilt = R(-0.5f, 0.5f), bob = R(0f, 6f), cell = Random.Range(0, 3), black = Random.value < 0.75f });
                while (swirl.Count > want) swirl.RemoveAt(swirl.Count - 1);
                for (int i = 0; i < swirl.Count; i++)
                {
                    var s = swirl[i]; s.ang += s.speed * dt * (1f + pull * 2f); s.bob += dt; swirl[i] = s;
                    float r = s.rad * rad * (1f - pull * 0.35f);
                    var off = right * Mathf.Cos(s.ang) * r + up * (Mathf.Sin(s.ang) * r * (0.55f + s.tilt * 0.4f) + Mathf.Sin(s.bob * 1.7f) * rad * 0.2f) + fwd * Mathf.Sin(s.ang) * r * 0.4f;
                    var q = new Q { p = pos + off, w = rad * s.size, h = rad * s.size * 1.15f, uv = Cell(PuffA + s.cell), rot = s.ang * 0.7f };
                    if (s.black) dark.Add(q); else smoke.Add(q);
                }
                // black flames licking off it: wisps that curl up and away
                emit += dt * Mathf.Lerp(14f, 34f, c) * scale;
                while (emit >= 1f)
                {
                    emit -= 1f;
                    var dir = (Random.onUnitSphere * 0.7f + Vector3.up * 1.3f).normalized;
                    wisps.Add(new Wisp { p = pos + dir * rad * 0.6f, vel = dir * rad * R(4f, 9f), max = R(0.3f, 0.65f), size = rad * R(0.7f, 1.3f) });
                }
                for (int i = wisps.Count - 1; i >= 0; i--)
                {
                    var w = wisps[i]; w.life += dt; float k = w.life / w.max; if (k >= 1f) { wisps.RemoveAt(i); continue; }
                    w.vel += (Vector3.up * rad * 6f + Vector3.Cross(w.vel, Vector3.up) * 2f) * dt;
                    if (pull > 0f) w.vel += (pos - w.p) * pull * 30f * dt;
                    w.p += w.vel * dt; wisps[i] = w;
                    float sz = w.size * (1f - k * 0.5f);
                    // black fire licking up off it: flame tongues near the hand, turning to smoke as they rise
                    if (k < 0.55f) dark.Add(new Q { p = w.p, w = sz * 1.35f, h = sz * 2.6f, uv = Cell(k < 0.3f ? Tongue : TongueThin), along = true, dir = w.vel + Vector3.up * rad * 4f });
                    else smoke.Add(new Q { p = w.p, w = sz * 1.5f * (1f + k * 0.6f), h = sz * 2.2f, uv = Cell(PuffA + Mathf.Min(5, (int)(k * 5))), along = true, dir = w.vel });
                }
                // the broken signal: tears, static strips and specks jump every 40-140 ms
                glitchT -= dt;
                if (glitchT <= 0f)
                {
                    glitchT = R(0.04f, 0.14f) / (1f + pull);
                    tears.Clear();
                    int n = Random.Range(1, 5);
                    for (int i = 0; i < n; i++) tears.Add(new Tear { y = R(-1.3f, 1.3f), h = R(0.08f, 0.35f), dx = R(-1.6f, 1.6f), stat = Random.value < 0.45f });
                    specks.Clear();
                    int m = Random.Range(2, 9);
                    for (int i = 0; i < m; i++) specks.Add(Random.insideUnitSphere * R(1.2f, 3f));
                }
                foreach (var t in tears)
                {
                    var p = pos + up * t.y * rad + right * t.dx * rad;
                    dark.Add(new Q { p = p, w = rad * R(1.4f, 2.8f), h = rad * t.h, uv = Cell(t.stat ? BlockHalf : Block) });
                }
                foreach (var sp in specks) dark.Add(new Q { p = pos + sp * rad, w = rad * 0.13f, h = rad * 0.13f, uv = Cell(Block) });
                dark.Build(cam, show); smoke.Build(cam, show * 0.9f); stat.Build(cam, show * (0.35f + 0.25f * c));
            }
            internal override void Destroy() { dark.Destroy(); smoke.Destroy(); stat.Destroy(); }
        }

        // ---------------------------------------------------------- black flame: black tongues, black smoke, a flicker of static
        internal sealed class Flame : Effect
        {
            readonly Layer dark = new Layer("FlameDark", Blend.Alpha, false, Void);
            readonly Layer smoke = new Layer("FlameSmoke", Blend.Alpha, false, Smoke);
            readonly Layer stat = new Layer("FlameStatic", Blend.Alpha, false, Static);
            internal Transform at; internal Vector3 local; internal float size, life = -1f, fade = 1f;
            bool stopping; float age, emit, glitchT;
            struct P { public Vector3 p, vel; public float life, max, size; public int kind; }
            readonly List<P> ps = new List<P>();
            Vector3 tearAt; float tearW; bool tearOn;
            internal Flame(Transform t, Vector3 localPos, float size, float life) { at = t; local = localPos; this.size = size; this.life = life; }
            internal void Stop() => stopping = true;

            internal override void Late(float dt, Camera cam)
            {
                age += dt;
                if (life > 0f && age > life) stopping = true;
                if (at == null) stopping = true;
                Vector3 src = at != null ? at.TransformPoint(local) : Vector3.zero;
                if (!stopping)
                {
                    emit += dt * 42f;
                    while (emit >= 1f)
                    {
                        emit -= 1f;
                        int kind = Random.value < 0.78f ? 0 : 1;
                        ps.Add(new P { p = src + Random.insideUnitSphere * size * 0.35f, vel = Vector3.up * R(0.5f, 1.1f) * size * 3.2f + Random.insideUnitSphere * size, max = kind == 0 ? R(0.3f, 0.6f) : R(0.6f, 1.2f), size = size * R(0.7f, 1.3f), kind = kind });
                    }
                }
                dark.Clear(); smoke.Clear(); stat.Clear();
                for (int i = ps.Count - 1; i >= 0; i--)
                {
                    var p = ps[i]; p.life += dt; if (p.life >= p.max) { ps.RemoveAt(i); continue; }
                    float k = p.life / p.max;
                    p.vel += Vector3.up * size * 2f * dt; p.p += p.vel * dt; ps[i] = p;
                    float s = p.size * (1f - k * 0.5f);
                    s *= 0.85f + 0.3f * Mathf.PerlinNoise(p.p.x * 9f + age * 6f, p.p.y * 9f);
                    if (p.kind == 0) dark.Add(new Q { p = p.p, w = s * 1.45f, h = s * 2.3f, uv = Cell(k < 0.5f ? Tongue : TongueThin), along = true, dir = p.vel + Vector3.up * 0.2f });
                    else smoke.Add(new Q { p = p.p, w = s * 1.4f * (1f + k), h = s * 1.4f * (1f + k), uv = Cell(PuffA + Mathf.Min(5, 1 + (int)(k * 5))), rot = k * 3f });
                }
                glitchT -= dt;
                if (glitchT <= 0f) { glitchT = R(0.05f, 0.22f); tearOn = Random.value < 0.45f; tearAt = src + Vector3.up * size * R(0.3f, 2.2f) + Random.insideUnitSphere * size * 0.5f; tearW = size * R(0.8f, 1.8f); }
                if (tearOn && !stopping) dark.Add(new Q { p = tearAt, w = tearW, h = tearW * 0.12f, uv = Cell(Block) });
                if (stopping && ps.Count == 0) { dead = true; return; }
                dark.Build(cam, fade); smoke.Build(cam, fade * 0.85f); stat.Build(cam, fade * 0.4f);
            }
            internal override void Destroy() { dark.Destroy(); smoke.Destroy(); stat.Destroy(); }
        }

        // ---------------------------------------------------------- ash: a body coming apart into the dark
        internal sealed class AshBurst : Effect
        {
            readonly Layer dark = new Layer("Ash", Blend.Alpha, false, Ash);
            readonly Layer black = new Layer("AshVoid", Blend.Alpha, false, Void);
            readonly Layer stat = new Layer("AshStatic", Blend.Alpha, false, Static);
            struct P { public Vector3 p, vel; public float life, max, size; public int kind; }
            readonly List<P> ps = new List<P>();
            internal AshBurst(IList<Vector3> points, float spread, Vector3 suck = default, bool toward = false)
            {
                foreach (var pt in points)
                    for (int i = 0; i < 9; i++)
                    {
                        var vel = toward ? (suck - pt) * R(1.5f, 2.6f) : (Random.insideUnitSphere * spread * 0.9f + Vector3.up * R(0.2f, 0.9f));
                        ps.Add(new P { p = pt + Random.insideUnitSphere * 0.12f, vel = vel, max = R(0.8f, 1.9f), size = R(0.06f, 0.2f), kind = i < 6 ? 0 : i < 8 ? 1 : 2 });
                    }
            }
            internal override void Late(float dt, Camera cam)
            {
                dark.Clear(); black.Clear(); stat.Clear();
                for (int i = ps.Count - 1; i >= 0; i--)
                {
                    var p = ps[i]; p.life += dt; if (p.life >= p.max) { ps.RemoveAt(i); continue; }
                    float k = p.life / p.max;
                    p.vel *= 1f - dt * 1.6f; p.vel += Vector3.up * 0.25f * dt; p.p += p.vel * dt; ps[i] = p;
                    float s = p.size * (1f + k * 1.4f);
                    if (p.kind == 0) dark.Add(new Q { p = p.p, w = s, h = s, uv = Cell(PuffA + Mathf.Min(5, (int)(k * 6))), rot = p.life * 1.3f });
                    else if (p.kind == 1) black.Add(new Q { p = p.p, w = s * 0.35f, h = s * 0.22f, uv = Cell(k < 0.6f ? Block : BlockHalf) });
                    else if (Random.value < 0.5f) stat.Add(new Q { p = p.p, w = s * 0.5f, h = s * 0.08f, uv = NoiseUv() });
                }
                if (ps.Count == 0) { dead = true; return; }
                dark.Build(cam, 1f); black.Build(cam, 1f); stat.Build(cam, 0.45f);
            }
            internal override void Destroy() { dark.Destroy(); black.Destroy(); stat.Destroy(); }
        }

        // ---------------------------------------------------------- a tether: black fog dragged from a victim into your hand
        internal sealed class Tether : Effect
        {
            readonly Layer dark = new Layer("Tether", Blend.Alpha, false, Void);
            readonly Layer stat = new Layer("TetherStatic", Blend.Alpha, false, Static);
            internal Vector3 from, to; internal float strength; internal bool on = true, pale;
            float t;
            internal override void Late(float dt, Camera cam)
            {
                dark.Clear(); stat.Clear();
                if (!on) { dead = true; return; }
                dark.color = pale ? new Color(0.82f, 0.82f, 0.85f, 0.75f) : Void;     // a stolen spell flows pale; everything else is black
                t += dt * (1.5f + strength * 3f);
                var d = to - from; float len = d.magnitude; if (len < 0.05f) { dark.Build(cam, 0); stat.Build(cam, 0); return; }
                int n = Mathf.Clamp((int)(len * 8f), 4, 30);
                for (int i = 0; i < n; i++)
                {
                    float k = Mathf.Repeat(i / (float)n + t, 1f);
                    var sway = Vector3.Cross(d.normalized, Vector3.up) * Mathf.Sin(k * 9f + t * 4f) * 0.08f * (1f - k);
                    var axis = d / len; var n1 = Vector3.Cross(axis, Vector3.up); if (n1.sqrMagnitude < 0.01f) n1 = Vector3.Cross(axis, Vector3.right); n1.Normalize(); var n2 = Vector3.Cross(axis, n1);
                    var core = Vector3.Lerp(from, to, k * k) + sway;
                    float s = Mathf.Lerp(0.2f, 0.05f, k);
                    for (int strand = 0; strand < 2; strand++)
                    {
                        float a = k * 14f - t * 6f + strand * Mathf.PI;
                        var p = core + (n1 * Mathf.Cos(a) + n2 * Mathf.Sin(a)) * Mathf.Lerp(0.14f, 0.03f, k);
                        dark.Add(new Q { p = p, w = s * 0.8f, h = s * 2.2f, uv = Cell(PuffA + 1 + (i % 3)), along = true, dir = d });
                    }
                }
                if (Random.value < 0.35f) { var p = Vector3.Lerp(from, to, R(0.1f, 0.9f)); stat.Add(new Q { p = p, w = R(0.12f, 0.3f), h = 0.02f, uv = NoiseUv() }); }
                dark.Build(cam, Mathf.Clamp01(strength)); stat.Build(cam, Mathf.Clamp01(strength) * 0.4f);
            }
            internal override void Destroy() { dark.Destroy(); stat.Destroy(); }
        }

        // ---------------------------------------------------------- the Black Vortex grip: darkness coiled round the held limb
        internal sealed class Choke : Effect
        {
            readonly Layer dark = new Layer("Choke", Blend.Alpha, false, Void);
            readonly Layer smoke = new Layer("ChokeSmoke", Blend.Alpha, false, Smoke);
            readonly Transform at; bool stopping; float t, fade = 1f;
            internal Choke(Transform target) { at = target; }
            internal void Stop() => stopping = true;
            internal override void Late(float dt, Camera cam)
            {
                t += dt; if (stopping || at == null) fade -= dt * 3f;
                dark.Clear(); smoke.Clear();
                if (fade <= 0f || cam == null) { dark.Build(cam, 0); smoke.Build(cam, 0); dead = true; return; }
                var c = at.position;
                for (int i = 0; i < 12; i++)
                {
                    float a = t * 5f + i * 0.5236f;
                    var off = new Vector3(Mathf.Cos(a), Mathf.Sin(t * 3f + i) * 0.4f, Mathf.Sin(a)) * 0.13f;
                    dark.Add(new Q { p = c + off, w = 0.06f, h = 0.12f, uv = Cell(PuffA + 1 + i % 2), along = true, dir = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a)) });
                    if (i % 3 == 0) smoke.Add(new Q { p = c + off * 1.4f + Vector3.up * (0.05f + Mathf.Repeat(t + i, 1f) * 0.3f), w = 0.12f, h = 0.12f, uv = Cell(PuffA + 3), rot = t + i });
                }
                dark.Build(cam, fade); smoke.Build(cam, fade * 0.8f);
            }
            internal override void Destroy() { dark.Destroy(); smoke.Destroy(); }
        }

        // ---------------------------------------------------------- a single layer of quads (X-ray parts, danger rings)
        internal sealed class Sprite
        {
            readonly Layer layer;
            internal Sprite(string name, Blend b, bool xray, Color c) { layer = new Layer(name, b, xray, c); }
            internal Color color { get => layer.color; set => layer.color = value; }
            internal void Begin() => layer.Clear();
            internal void Add(Q q) => layer.Add(q);
            internal void End(Camera cam, float alpha) => layer.Build(cam, alpha);
            internal void Destroy() => layer.Destroy();
        }
    }
}
