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
        // ------------------------------------------------------------------ palette (no white anywhere)
        internal static readonly Color Void = new Color(0.004f, 0.000f, 0.009f, 1f);      // the black: a hair of violet
        internal static readonly Color Violet = new Color(0.24f, 0.02f, 0.60f, 1f);      // additive light
        internal static readonly Color Magenta = new Color(0.26f, 0.0f, 0.24f, 1f);      // glitch split
        internal static readonly Color Indigo = new Color(0.07f, 0.02f, 0.34f, 1f);
        internal static readonly Color Ash = new Color(0.055f, 0.045f, 0.065f, 1f);

        // ------------------------------------------------------------------ atlas (4x4 cells)
        internal const int PuffA = 0;          // 0..5: soft noisy puffs, alpha 1 -> 0.15 (fade = walk the cells)
        internal const int Tongue = 6, TongueThin = 7, Block = 8, BlockHalf = 9, Streak = 10, Spark = 11, Halo = 12, Ring = 13, Disc = 14, Accretion = 15;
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
            // accretion: an annulus streaked around its circle, thick and dark inside, thin outside
            float band = Sm(0.42f, 0.55f, r) * Sm(1f, 0.7f, r);
            float streak = Fbm(ang * 3.2f + 10f, r * 9f, 31);
            return band * Mathf.Clamp01(0.25f + streak * 1.2f);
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
            internal Color color;
            internal Layer(string name, Blend b, bool xray, Color c)
            {
                go = new GameObject("Nihil_" + name); go.transform.SetParent(Root, false);
                mesh = new Mesh { name = "Nihil_" + name }; mesh.MarkDynamic();
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = Mat(b, xray);
                mr.shadowCastingMode = ShadowCastingMode.Off; mr.receiveShadows = false;
                color = c;
            }
            internal void Add(Q q) => quads.Add(q);
            internal void Clear() => quads.Clear();
            internal void Build(Camera cam, float alpha)
            {
                v.Clear(); uv.Clear(); tri.Clear();
                if (cam == null || quads.Count == 0 || alpha <= 0.001f) { mesh.Clear(); mr.enabled = false; return; }
                mr.enabled = true;
                Vector3 cr = cam.transform.right, cu = cam.transform.up, cp = cam.transform.position;
                foreach (var q in quads)
                {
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
                }
                mesh.Clear(); mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(tri, 0, false);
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

        // ---------------------------------------------------------- the orb in your hand: a small black hole, glitching
        internal sealed class Orb : Effect
        {
            readonly Layer dark = new Layer("OrbDark", Blend.Alpha, false, Void);
            readonly Layer glow = new Layer("OrbGlow", Blend.Add, false, Violet);
            readonly Layer split = new Layer("OrbSplit", Blend.Add, false, Magenta);
            internal Vector3 pos; internal float charge, show, pull; internal bool on;
            float spin, glitchT; float lastShow;
            struct Mote { public Vector3 off; public float life, max, size; public int kind; }
            readonly List<Mote> motes = new List<Mote>();
            struct Slice { public float y0, y1, dx; }
            readonly Slice[] slices = new Slice[5];
            readonly Vector3[] blocks = new Vector3[7]; readonly float[] blockSize = new float[7]; readonly bool[] blockMag = new bool[7];
            readonly Quaternion tiltA = Quaternion.Euler(76f, 0f, 14f);

            internal override void Late(float dt, Camera cam)
            {
                show = Mathf.MoveTowards(show, on ? 1f : 0f, dt * (on ? 5f : 3f));
                dark.Clear(); glow.Clear(); split.Clear();
                if (show <= 0.001f) { dark.Build(cam, 0); glow.Build(cam, 0); split.Build(cam, 0); motes.Clear(); return; }
                float c = Mathf.Clamp01(charge);
                float rad = Mathf.Lerp(0.035f, 0.085f, c) * (0.6f + 0.4f * show) * (1f + pull * 0.25f);
                spin += dt * (5f + 9f * c + pull * 10f);

                // glitch: every 40-140 ms the slices and blocks jump
                glitchT -= dt;
                if (glitchT <= 0f)
                {
                    glitchT = R(0.04f, 0.14f) / (1f + pull);
                    for (int i = 0; i < slices.Length; i++)
                    {
                        float y0 = R(0f, 0.85f); slices[i] = new Slice { y0 = y0, y1 = Mathf.Min(1f, y0 + R(0.05f, 0.18f)), dx = Random.value < 0.55f ? R(-0.7f, 0.7f) : 0f };
                    }
                    for (int i = 0; i < blocks.Length; i++)
                    {
                        blocks[i] = Random.value < 0.6f ? Random.insideUnitSphere * rad * R(1.4f, 3.2f) : new Vector3(999, 0, 0);
                        blockSize[i] = rad * R(0.12f, 0.45f); blockMag[i] = Random.value < 0.4f;
                    }
                }

                // lensing shadow: a big dark halo that eats the light around the hole
                dark.Add(new Q { p = pos, w = rad * 7f, h = rad * 7f, uv = Cell(Halo), rot = 0f });
                // accretion disk: one thin ring of violet matter seen almost edge-on, spinning; the far half is hidden by the hole
                var face = Quaternion.LookRotation(cam != null ? (cam.transform.position - pos) : Vector3.forward);
                var qa = face * tiltA * Quaternion.Euler(0, 0, spin * 40f);
                glow.Add(new Q { p = pos, w = rad * 6.2f, h = rad * 6.2f, uv = Cell(Accretion), flat = true, orient = qa });
                dark.Add(new Q { p = pos, w = rad * 5.0f, h = rad * 5.0f, uv = Cell(Accretion), flat = true, orient = qa * Quaternion.Euler(0, 0, 33f) });
                // photon ring: a thin violet line hugging the horizon, its glitch double a hair to the side
                glow.Add(new Q { p = pos, w = rad * 2.5f, h = rad * 2.5f, uv = Cell(Ring), rot = spin });
                split.Add(new Q { p = pos + (cam != null ? cam.transform.right : Vector3.right) * rad * 0.07f, w = rad * 2.55f, h = rad * 2.55f, uv = Cell(Ring), rot = -spin });
                // the event horizon, cut into slices that tear sideways
                Vector3 right = cam != null ? cam.transform.right : Vector3.right, up = cam != null ? cam.transform.up : Vector3.up;
                float d = rad * 2.1f; int cut = 0;
                float y = 0f;
                var ordered = new List<Slice>(slices); ordered.Sort((a, b) => a.y0.CompareTo(b.y0));
                foreach (var s in ordered)
                {
                    if (s.y0 < y) continue;
                    if (s.y0 > y) AddDiscStrip(y, s.y0, 0f, d, right, up);
                    AddDiscStrip(s.y0, s.y1, s.dx, d, right, up);
                    if (Mathf.Abs(s.dx) > 0.01f && cut++ < 2) split.Add(new Q { p = pos + right * (s.dx * 0.6f * d) + up * ((s.y0 + s.y1) * 0.5f - 0.5f) * d, w = d, h = (s.y1 - s.y0) * d, uv = Sub(Disc, s.y0, s.y1), rot = 0f });
                    y = s.y1;
                }
                if (y < 1f) AddDiscStrip(y, 1f, 0f, d, right, up);
                // dead pixels: blocks of void and magenta that pop around the orb
                for (int i = 0; i < blocks.Length; i++)
                {
                    if (blocks[i].x > 900f) continue;
                    var q = new Q { p = pos + blocks[i], w = blockSize[i] * 1.8f, h = blockSize[i], uv = Cell(Block), rot = 0f };
                    if (blockMag[i]) split.Add(q); else dark.Add(q);
                }
                // matter falling in: dark wisps and violet sparks spiralling to the centre
                int want = Mathf.RoundToInt(Mathf.Lerp(6f, 22f, c) * (1f + pull));
                while (motes.Count < want)
                    motes.Add(new Mote { off = Random.onUnitSphere * rad * R(3f, 6.5f), max = R(0.35f, 0.8f), size = rad * R(0.5f, 1.3f), kind = Random.value < 0.65f ? 0 : 1 });
                for (int i = motes.Count - 1; i >= 0; i--)
                {
                    var m = motes[i]; m.life += dt;
                    float k = m.life / m.max;
                    if (k >= 1f || m.off.magnitude < rad * 0.9f) { motes.RemoveAt(i); continue; }
                    var tang = Vector3.Cross(m.off, Vector3.up).normalized;
                    m.off += (-m.off.normalized * (rad * 6f) * (0.6f + k) + tang * rad * 4f) * dt;
                    motes[i] = m;
                    var p = pos + m.off;
                    if (m.kind == 0) dark.Add(new Q { p = p, w = m.size, h = m.size * 2.4f, uv = Cell(PuffA + Mathf.Min(5, 1 + (int)(k * 4))), along = true, dir = -m.off });
                    else glow.Add(new Q { p = p, w = m.size * 0.25f, h = m.size * 1.6f, uv = Cell(Streak), along = true, dir = -m.off });
                }
                dark.Build(cam, show); glow.Build(cam, show * (0.6f + 0.25f * c)); split.Build(cam, show * 0.55f);
            }

            void AddDiscStrip(float y0, float y1, float dx, float d, Vector3 right, Vector3 up)
            {
                if (y1 - y0 < 0.001f) return;
                dark.Add(new Q { p = pos + right * (dx * d) + up * ((y0 + y1) * 0.5f - 0.5f) * d, w = d, h = (y1 - y0) * d, uv = Sub(Disc, y0, y1), rot = 0f });
            }

            internal override void Destroy() { dark.Destroy(); glow.Destroy(); split.Destroy(); }
        }

        // ---------------------------------------------------------- black flame: tongues of void with violet edges
        internal sealed class Flame : Effect
        {
            readonly Layer dark = new Layer("FlameDark", Blend.Alpha, false, Void);
            readonly Layer glow = new Layer("FlameGlow", Blend.Add, false, Violet);
            readonly Layer split = new Layer("FlameSplit", Blend.Add, false, Magenta);
            internal Transform at; internal Vector3 local; internal float size, life = -1f, fade = 1f;
            bool stopping; float age, emit, glitchT;
            struct P { public Vector3 p, vel; public float life, max, size; public int kind; }
            readonly List<P> ps = new List<P>();
            Vector3 blockAt; float blockSize; bool blockMag;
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
                    emit += dt * 26f;
                    while (emit >= 1f)
                    {
                        emit -= 1f;
                        int kind = Random.value < 0.62f ? 0 : Random.value < 0.75f ? 1 : 2;
                        ps.Add(new P { p = src + Random.insideUnitSphere * size * 0.35f, vel = Vector3.up * R(0.5f, 1.1f) * size * 3.2f + Random.insideUnitSphere * size, max = R(0.35f, 0.75f), size = size * R(0.7f, 1.3f), kind = kind });
                    }
                }
                dark.Clear(); glow.Clear(); split.Clear();
                for (int i = ps.Count - 1; i >= 0; i--)
                {
                    var p = ps[i]; p.life += dt; if (p.life >= p.max) { ps.RemoveAt(i); continue; }
                    float k = p.life / p.max;
                    p.vel += Vector3.up * size * 2f * dt; p.p += p.vel * dt; ps[i] = p;
                    float s = p.size * (1f - k * 0.55f);
                    if (p.kind == 0) dark.Add(new Q { p = p.p, w = s, h = s * 1.9f, uv = Cell(k < 0.45f ? Tongue : TongueThin), along = true, dir = p.vel + Vector3.up * 0.2f });
                    else if (p.kind == 1) glow.Add(new Q { p = p.p, w = s * 0.75f, h = s * 1.6f, uv = Cell(TongueThin), along = true, dir = p.vel });
                    else dark.Add(new Q { p = p.p, w = s * 1.2f, h = s * 1.2f, uv = Cell(PuffA + Mathf.Min(5, 2 + (int)(k * 4))), rot = k * 3f });
                }
                glitchT -= dt;
                if (glitchT <= 0f) { glitchT = R(0.05f, 0.2f); blockAt = Random.value < 0.5f ? src + Random.insideUnitSphere * size * 1.2f + Vector3.up * size * R(0f, 1.5f) : new Vector3(1e6f, 0, 0); blockSize = size * R(0.15f, 0.4f); blockMag = Random.value < 0.5f; }
                if (blockAt.x < 1e5f && !stopping) { var q = new Q { p = blockAt, w = blockSize * 1.7f, h = blockSize, uv = Cell(Block) }; if (blockMag) split.Add(q); else dark.Add(q); }
                if (stopping && ps.Count == 0) { dead = true; return; }
                dark.Build(cam, fade); glow.Build(cam, fade * 0.9f); split.Build(cam, fade * 0.7f);
            }
            internal override void Destroy() { dark.Destroy(); glow.Destroy(); split.Destroy(); }
        }

        // ---------------------------------------------------------- ash: a body coming apart into the void
        internal sealed class AshBurst : Effect
        {
            readonly Layer dark = new Layer("Ash", Blend.Alpha, false, Ash);
            readonly Layer black = new Layer("AshVoid", Blend.Alpha, false, Void);
            readonly Layer glow = new Layer("AshGlow", Blend.Add, false, Violet);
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
                dark.Clear(); black.Clear(); glow.Clear();
                for (int i = ps.Count - 1; i >= 0; i--)
                {
                    var p = ps[i]; p.life += dt; if (p.life >= p.max) { ps.RemoveAt(i); continue; }
                    float k = p.life / p.max;
                    p.vel *= 1f - dt * 1.6f; p.vel += Vector3.up * 0.25f * dt; p.p += p.vel * dt; ps[i] = p;
                    float s = p.size * (1f + k * 1.4f);
                    var q = new Q { p = p.p, w = s, h = s, uv = Cell(PuffA + Mathf.Min(5, (int)(k * 6))), rot = p.life * 1.3f };
                    if (p.kind == 0) dark.Add(q);
                    else if (p.kind == 1) black.Add(new Q { p = p.p, w = s * 0.35f, h = s * 0.22f, uv = Cell(k < 0.6f ? Block : BlockHalf) });
                    else glow.Add(new Q { p = p.p, w = s * 0.15f, h = s * 0.15f, uv = Cell(Spark) });
                }
                if (ps.Count == 0) { dead = true; return; }
                dark.Build(cam, 1f); black.Build(cam, 1f); glow.Build(cam, 0.8f);
            }
            internal override void Destroy() { dark.Destroy(); black.Destroy(); glow.Destroy(); }
        }

        // ---------------------------------------------------------- a tether: matter dragged from a victim into the orb
        internal sealed class Tether : Effect
        {
            readonly Layer dark = new Layer("Tether", Blend.Alpha, false, Void);
            readonly Layer glow = new Layer("TetherGlow", Blend.Add, false, Indigo);
            internal Vector3 from, to; internal float strength; internal bool on = true;
            float t;
            internal override void Late(float dt, Camera cam)
            {
                dark.Clear(); glow.Clear();
                if (!on) { dead = true; return; }
                t += dt * (1.5f + strength * 3f);
                var d = to - from; float len = d.magnitude; if (len < 0.05f) { dark.Build(cam, 0); glow.Build(cam, 0); return; }
                int n = Mathf.Clamp((int)(len * 7f), 4, 26);
                for (int i = 0; i < n; i++)
                {
                    float k = Mathf.Repeat(i / (float)n + t, 1f);
                    var sway = Vector3.Cross(d.normalized, Vector3.up) * Mathf.Sin(k * 9f + t * 4f) * 0.08f * (1f - k);
                    var p = Vector3.Lerp(from, to, k * k) + sway;
                    float s = Mathf.Lerp(0.16f, 0.04f, k);
                    if (i % 3 == 2) glow.Add(new Q { p = p, w = s * 0.25f, h = s * 1.8f, uv = Cell(Streak), along = true, dir = d });
                    else dark.Add(new Q { p = p, w = s, h = s * 2.2f, uv = Cell(PuffA + 2 + (i % 3)), along = true, dir = d });
                }
                dark.Build(cam, Mathf.Clamp01(strength)); glow.Build(cam, Mathf.Clamp01(strength));
            }
            internal override void Destroy() { dark.Destroy(); glow.Destroy(); }
        }

        // ---------------------------------------------------------- a single glowing quad (X-ray parts, danger rings)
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
