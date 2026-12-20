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
        [ModOptionCategory(CatExtras, 1), ModOptionOrder(13)]
        [ModOption("Western loading screen", "A Red Dead slideshow while levels load.", defaultValueIndex = 1)]
        public static bool westernLoading = true;
    }

    internal static class LoadScreen
    {
        // ------------------------------------------------------------------ first choice: put our pictures into the game's own
        // loading screen (its big picture), leaving its tips and text alone. Found by name: any UI image under something called "load".
        static System.Type imgT, rawT; static bool typesLooked;
        static Component gameImg; static object origSprite; static Texture origTex; static float searchUntil;
        static readonly Dictionary<Texture2D, Sprite> sprites = new Dictionary<Texture2D, Sprite>();
        static bool logged;
        static System.Type FindType(string n) { foreach (var a in System.AppDomain.CurrentDomain.GetAssemblies()) { try { var t = a.GetType(n, false); if (t != null) return t; } catch { } } return null; }
        static string PathOf(Transform t) { var p = t.name; for (var x = t.parent; x != null; x = x.parent) p = x.name + "/" + p; return p; }
        static Component FindGameImage()
        {
            if (!typesLooked) { typesLooked = true; imgT = FindType("UnityEngine.UI.Image"); rawT = FindType("UnityEngine.UI.RawImage"); }
            Component best = null; float bestArea = 0f; var seen = logged ? null : new System.Text.StringBuilder();
            foreach (var ty in new[] { imgT, rawT })
            {
                if (ty == null) continue;
                foreach (var o in Object.FindObjectsOfType(ty))
                {
                    var c = o as Component; if (c == null || !c.gameObject.activeInHierarchy) continue;
                    var path = PathOf(c.transform);
                    if (path.IndexOf("load", System.StringComparison.OrdinalIgnoreCase) < 0) continue;
                    var rt = c.transform as RectTransform; float area = rt != null ? Mathf.Abs(rt.rect.width * rt.rect.height * rt.lossyScale.x * rt.lossyScale.y) : 0f;
                    seen?.Append(path).Append(" (").Append(area.ToString("0.###")).Append(")  ");
                    if (area > bestArea) { bestArea = area; best = c; }
                }
            }
            if (seen != null && seen.Length > 0) { logged = true; DeadeyeScript.Log("loading screen images: " + seen); }
            return best;
        }
        static void SetGameImage(Texture2D t)
        {
            if (gameImg == null) return;
            var ty = gameImg.GetType();
            if (rawT != null && rawT.IsAssignableFrom(ty)) ty.GetProperty("texture")?.SetValue(gameImg, t);
            else
            {
                if (!sprites.TryGetValue(t, out var sp)) sprites[t] = sp = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 100f);
                ty.GetProperty("sprite")?.SetValue(gameImg, sp);
                ty.GetProperty("preserveAspect")?.SetValue(gameImg, true);
            }
            ty.GetProperty("color")?.SetValue(gameImg, Color.white);
        }
        static void RestoreGameImage()
        {
            if (gameImg == null) return;
            var ty = gameImg.GetType();
            if (rawT != null && rawT.IsAssignableFrom(ty)) ty.GetProperty("texture")?.SetValue(gameImg, origTex);
            else ty.GetProperty("sprite")?.SetValue(gameImg, origSprite);
            gameImg = null;
        }

        // a gently curved screen 100 degrees wide in front of you, as tall as a 16:10 picture needs: the whole picture shows, nothing cut off
        const float Slide = 7f, Fade = 1.2f, Radius = 4f, Arc = 100f, ScreenH = Arc * Mathf.Deg2Rad * Radius / 1.6f;
        static float yaw; static Mesh curved;
        static Mesh Curved()
        {
            if (curved != null) return curved;
            const int N = 48; var v = new Vector3[(N + 1) * 2]; var uv = new Vector2[v.Length]; var tri = new int[N * 6];
            for (int i = 0; i <= N; i++)
            {
                float f = (float)i / N, a = (f - 0.5f) * Arc * Mathf.Deg2Rad;
                var x = new Vector3(Mathf.Sin(a) * Radius, 0f, Mathf.Cos(a) * Radius);
                v[i * 2] = x + Vector3.down * (ScreenH * 0.5f); v[i * 2 + 1] = x + Vector3.up * (ScreenH * 0.5f);
                uv[i * 2] = new Vector2(f, 0f); uv[i * 2 + 1] = new Vector2(f, 1f);
                if (i < N) { int b = i * 2, k = i * 6; tri[k] = b; tri[k + 1] = b + 1; tri[k + 2] = b + 2; tri[k + 3] = b + 2; tri[k + 4] = b + 1; tri[k + 5] = b + 3; }
            }
            curved = new Mesh { name = "Deadeye_LoadingScreen", vertices = v, uv = uv, triangles = tri };
            curved.RecalculateBounds(); curved.bounds = new Bounds(Vector3.zero, Vector3.one * 1000f);
            return curved;
        }
        static GameObject root; static Transform qa, qb, dome, cyl; static Material ma, mb, domeMat, cylMat;
        static readonly List<Texture2D> pics = new List<Texture2D>();
        static float shownAt, hideAt = -1f, alpha, playerSeenAt = -1f; static int first;
        static Camera placedFor; static bool loaded;
        static string shownLevel; static float menuSeenAt = -1f;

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
            go.GetComponent<MeshFilter>().sharedMesh = Curved();
            go.transform.SetParent(root.transform, false); return go.transform;
        }

        internal static void Show()
        {
            if (!DeadeyeScript.westernLoading) return;
            LoadPics(); if (pics.Count == 0) return;
            if (root != null && root.activeSelf && hideAt < 0f) return;              // already up for this load (Show is called twice per load)
            shownLevel = Level.current != null && Level.current.data != null ? Level.current.data.id : null; menuSeenAt = -1f;
            if (root == null)
            {
                ma = Mat(4900); mb = Mat(4901); if (ma == null || mb == null) return;
                root = new GameObject("Deadeye_Loading"); Object.DontDestroyOnLoad(root);
                qa = Quad("SlideA", ma); qb = Quad("SlideB", mb); qb.localScale = Vector3.one * 0.995f;
                // a revolver cylinder in the lower right corner, spinning while it loads
                var ct = Visuals.LoadTexture("DE_Cylinder.png");
                if (ct != null)
                {
                    cylMat = Mat(4902); cylMat.mainTexture = ct;
                    var cg = GameObject.CreatePrimitive(PrimitiveType.Quad); cg.name = "Deadeye_LoadingCylinder";
                    Object.Destroy(cg.GetComponent<Collider>());
                    var cr = cg.GetComponent<Renderer>(); cr.sharedMaterial = cylMat; cr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    cg.transform.SetParent(root.transform, false); cyl = cg.transform;
                    float a = 30f * Mathf.Deg2Rad; var pos = new Vector3(Mathf.Sin(a) * (Radius - 0.1f), -2.1f, Mathf.Cos(a) * (Radius - 0.1f));
                    cyl.localPosition = pos; cyl.localScale = Vector3.one * 0.7f;
                }
                // a black dome all around you, drawn over everything except the slides: the game's own loading screen is hidden
                domeMat = Mat(4899);
                var d = GameObject.CreatePrimitive(PrimitiveType.Sphere); d.name = "Deadeye_LoadingDome";
                Object.Destroy(d.GetComponent<Collider>());
                var dr = d.GetComponent<Renderer>(); dr.sharedMaterial = domeMat; dr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                d.transform.localScale = Vector3.one * 14f; Object.DontDestroyOnLoad(d); d.transform.SetParent(root.transform, true); dome = d.transform;
            }
            if (root.activeSelf && hideAt < 0f) return;                              // already showing (unload, then load start)
            root.SetActive(true); shownAt = Time.unscaledTime; hideAt = -1f; placedFor = null; playerSeenAt = -1f;
            first = Random.Range(0, pics.Count);                                      // a different picture first each time
            gameImg = null; searchUntil = Time.unscaledTime;                       // our own screen straight away (swapping the game's
                                                                                      // picture caught its spinning loading icon instead)
        }

        // ------------------------------------------------------------------ the main menu: the western pictures stand behind the menu as
        // its backdrop - drawn over the sky but behind everything solid and behind the menu itself, so the menu stays usable
        static GameObject menuRoot; static Transform menuA, menuB; static Material menuMatA, menuMatB; static float menuShownAt; static float menuYaw;
        static Material BackMat(int queue)
        {
            var sh = Shader.Find("UI/Default"); if (sh == null) return null;
            var m = new Material(sh) { name = "Deadeye_MenuBackdrop", renderQueue = queue };       // after the sky (2500), before see-through UI (3000)
            m.SetFloat("unity_GUIZTestMode", (float)UnityEngine.Rendering.CompareFunction.LessEqual);
            return m;
        }
        internal static void MenuTick()
        {
            bool loadingUp = root != null && root.activeSelf;
            bool want = DeadeyeScript.westernLoading && !loadingUp && Music.InMenu();
            if (!want) { if (menuRoot != null && menuRoot.activeSelf) menuRoot.SetActive(false); return; }
            LoadPics(); if (pics.Count == 0) return;
            if (menuRoot == null)
            {
                menuMatA = BackMat(2600); menuMatB = BackMat(2601); if (menuMatA == null || menuMatB == null) return;
                menuRoot = new GameObject("Deadeye_MenuBackdrop"); Object.DontDestroyOnLoad(menuRoot);
                Transform Make(string n, Material m)
                {
                    var go = GameObject.CreatePrimitive(PrimitiveType.Quad); go.name = n; Object.Destroy(go.GetComponent<Collider>());
                    var r = go.GetComponent<Renderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
                    go.GetComponent<MeshFilter>().sharedMesh = Curved(); go.transform.SetParent(menuRoot.transform, false); return go.transform;
                }
                menuA = Make("MenuA", menuMatA); menuB = Make("MenuB", menuMatB);
                menuRoot.SetActive(false);
            }
            var cam = Camera.main; if (cam == null) { foreach (var c in Camera.allCameras) if (c.enabled) { cam = c; break; } }
            if (cam == null) return;
            var ct = cam.transform; float now = Time.unscaledTime;
            if (!menuRoot.activeSelf)
            {
                menuRoot.SetActive(true); menuShownAt = now;
                Vector3 f = Vector3.ProjectOnPlane(ct.forward, Vector3.up); if (f.sqrMagnitude < 0.01f) f = Vector3.forward;
                menuYaw = Quaternion.LookRotation(f, Vector3.up).eulerAngles.y;            // behind the menu, where you face when it opens
            }
            // a bigger, farther screen than the loading one: twice as far, so the menu floats in front of it
            menuRoot.transform.SetPositionAndRotation(ct.position, Quaternion.Euler(0f, menuYaw, 0f));
            menuRoot.transform.localScale = Vector3.one * 2.2f;
            const float MenuSlide = 12f;
            float t = now - menuShownAt; int k = (int)(t / MenuSlide); float u = (t - k * MenuSlide) / MenuSlide;
            var cur = pics[(first + k) % pics.Count]; var next = pics[(first + k + 1) % pics.Count];
            Fit(menuA, menuMatA, cur, 1f + 0.03f * u); Fit(menuB, menuMatB, next, 1f);
            float fadeIn = pics.Count > 1 ? Mathf.Clamp01((t - k * MenuSlide - (MenuSlide - Fade)) / Fade) : 0f;
            float a = Mathf.Clamp01(t / 1.5f);
            menuMatA.color = new Color(1f, 1f, 1f, a); menuMatB.color = new Color(1f, 1f, 1f, a * Mathf.SmoothStep(0f, 1f, fadeIn));
            menuB.gameObject.SetActive(fadeIn > 0f);
        }

        internal static void Hide() { if (root != null && hideAt < 0f) hideAt = Time.unscaledTime + 0.6f; }

        // ------------------------------------------------------------------ 0.34: up from the very first screen
        /// Deadeye loads while the game is still starting up: our screen goes up right then, not after the game's own.
        internal static void Boot()
        {
            if (Player.local == null || Player.local.creature == null) { Show(); Music.LoadingStarted(); DeadeyeScript.Log("loading screen: up from the start"); }
        }
        /// The game's own "a level is loading" flags, read every frame (found once by name), so our screen goes up the moment the
        /// game starts a load - before the old level even unloads.
        static System.Collections.Generic.List<System.Reflection.MemberInfo> loadFlags; static bool flagsLooked; static bool wasLoading;
        internal static void Probe()
        {
            if (!flagsLooked)
            {
                flagsLooked = true; loadFlags = new System.Collections.Generic.List<System.Reflection.MemberInfo>();
                var names = new System.Text.StringBuilder();
                foreach (var tn in new[] { "ThunderRoad.LevelManager", "ThunderRoad.GameManager" })
                {
                    System.Type ty = null; foreach (var a in System.AppDomain.CurrentDomain.GetAssemblies()) { try { ty = a.GetType(tn, false); } catch { } if (ty != null) break; }
                    if (ty == null) continue;
                    const System.Reflection.BindingFlags S = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
                    foreach (var f in ty.GetFields(S)) if (f.FieldType == typeof(bool) && f.Name.ToLowerInvariant().Contains("loading")) { loadFlags.Add(f); names.Append(tn).Append('.').Append(f.Name).Append(' '); }
                    foreach (var p in ty.GetProperties(S)) if (p.PropertyType == typeof(bool) && p.CanRead && p.Name.ToLowerInvariant().Contains("loading")) { loadFlags.Add(p); names.Append(tn).Append('.').Append(p.Name).Append(' '); }
                }
                DeadeyeScript.Log("loading screen: watching " + (names.Length > 0 ? names.ToString() : "nothing (game events only)"));
            }
            if (loadFlags.Count == 0) return;
            bool loading = false;
            foreach (var m in loadFlags)
            {
                try { var v = m is System.Reflection.FieldInfo fi ? fi.GetValue(null) : ((System.Reflection.PropertyInfo)m).GetValue(null); if (v is bool b && b) { loading = true; break; } } catch { }
            }
            if (loading && !wasLoading) { Show(); Music.LoadingStarted(); }
            wasLoading = loading;
        }
        static float nextSearch;

        static void Fit(Transform q, Material m, Texture2D t, float zoom)
        {
            if (m.mainTexture != t) m.mainTexture = t;
            float aspect = t.height > 0 ? (float)t.width / t.height : 1.6f;
            float screen = Arc * Mathf.Deg2Rad * Radius / ScreenH;                // the screen's own width / height
            // the WHOLE picture shows: the screen shrinks to the picture's shape (black around it), never cropping it;
            // the slow zoom only drifts a few percent into the picture
            float k = q == qb || q == menuB ? 0.995f : 1f;
            q.localScale = aspect > screen ? new Vector3(k, k * screen / aspect, 1f) : new Vector3(k * aspect / screen, k, 1f);
            Vector2 sc = Vector2.one / zoom;
            m.mainTextureScale = sc; m.mainTextureOffset = (Vector2.one - sc) * 0.5f;
        }

        internal static void Tick()
        {
            if (root == null || !root.activeSelf) return;
            float now = Time.unscaledTime;
            if (now - shownAt > (Player.local == null || Player.local.creature == null ? (Music.InMenu() ? 12f : 60f) : 60f)) { Hide(); Music.LoadingEnded(); }   // never stuck on
            // the level is up and you're standing in it: the loading screen and its music go, even if the game never says so
            var pc = Player.local != null ? Player.local.creature : null;
            if (pc != null && !pc.isKilled && hideAt < 0f && Time.timeScale > 0.01f)
            {
                if (playerSeenAt < 0f) playerSeenAt = now;
                else if (now - playerSeenAt > 1.0f) { Hide(); Music.LoadingEnded(); }
            }
            else if (pc == null) playerSeenAt = -1f;
            // arrived at the main menu (no player there): the menu has to be usable, so the screen goes once the menu level is up
            string lid = Level.current != null && Level.current.data != null ? Level.current.data.id : null;
            // 0.35.2: at the menu and the game says nothing is loading -> it goes (the boot screen could sit over the menu for half a minute)
            bool menuReady = Music.InMenu() && (loadFlags != null && loadFlags.Count > 0 ? !wasLoading : lid != shownLevel);
            if (hideAt < 0f && pc == null && menuReady)
            {
                if (menuSeenAt < 0f) menuSeenAt = now;
                else if (now - menuSeenAt > 1.0f) { Hide(); Music.LoadingEnded(); }
            }
            else menuSeenAt = -1f;
            float target = hideAt > 0f && now > hideAt ? 0f : 1f;
            alpha = Mathf.MoveTowards(alpha, target, Time.unscaledDeltaTime * 1.5f);
            if (alpha <= 0f && target == 0f) { DeadeyeScript.Guard("loadscreen.restore", RestoreGameImage); root.SetActive(false); return; }
            float tt = now - shownAt; int kk = (int)(tt / Slide);
            // look for the game's own loading picture; while we have it, our panel stays hidden and the tips stay visible
            if (false && gameImg == null && now < searchUntil && now >= nextSearch)
            {
                nextSearch = now + 0.25f;
                DeadeyeScript.Guard("loadscreen.find", () =>
                {
                    var g = FindGameImage();
                    if (g != null)
                    {
                        var ty = g.GetType();
                        origSprite = ty.GetProperty("sprite")?.GetValue(g); origTex = ty.GetProperty("texture")?.GetValue(g) as Texture;
                        gameImg = g; DeadeyeScript.Log("loading screen: using the game's picture " + PathOf(g.transform));
                    }
                });
            }
            if (gameImg != null)
            {
                DeadeyeScript.Guard("loadscreen.swap", () => SetGameImage(pics[(first + kk) % pics.Count]));
                qa.gameObject.SetActive(false); qb.gameObject.SetActive(false); if (dome != null) dome.gameObject.SetActive(false);
                return;
            }
            bool fallback = now >= searchUntil;                                      // no game picture found: our own panel
            qa.gameObject.SetActive(fallback); if (!fallback) { qb.gameObject.SetActive(false); return; }
            // stand it a few metres in front of whatever camera is drawing
            var cam = Camera.main; if (cam == null) { foreach (var c in Camera.allCameras) if (c.enabled) { cam = c; break; } }
            if (cam == null) return;
            var ct = cam.transform;
            Vector3 fwd = Vector3.ProjectOnPlane(ct.forward, Vector3.up); if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
            float look = Quaternion.LookRotation(fwd, Vector3.up).eulerAngles.y;
            if (placedFor == null) yaw = look;                                       // faces where you look when loading starts
            else if (placedFor != cam && Mathf.Abs(Mathf.DeltaAngle(yaw, look)) > 70f) yaw = look;   // new camera facing elsewhere
            placedFor = cam;
            root.transform.SetPositionAndRotation(ct.position, Quaternion.Euler(0f, yaw, 0f));
            // the slideshow: this picture slowly zooms in; near the end the next one fades in over it
            float t = now - shownAt; int k = (int)(t / Slide); float u = (t - k * Slide) / Slide;
            var cur = pics[(first + k) % pics.Count]; var next = pics[(first + k + 1) % pics.Count];
            Fit(qa, ma, cur, 1f + 0.03f * u);
            float fadeIn = pics.Count > 1 ? Mathf.Clamp01((t - k * Slide - (Slide - Fade)) / Fade) : 0f;
            Fit(qb, mb, next, 1f);
            dome.localPosition = Vector3.zero; dome.gameObject.SetActive(true); domeMat.color = new Color(0f, 0f, 0f, alpha);
            ma.color = new Color(1f, 1f, 1f, alpha);
            mb.color = new Color(1f, 1f, 1f, alpha * Mathf.SmoothStep(0f, 1f, fadeIn));
            qb.gameObject.SetActive(fadeIn > 0f);
            if (cyl != null)
            {
                // just turning: a steady spin, one full turn every 2.4 seconds
                float ang = (now - shownAt) * 150f;
                var face = Quaternion.LookRotation(new Vector3(cyl.localPosition.x, 0f, cyl.localPosition.z).normalized, Vector3.up);
                cyl.localRotation = face * Quaternion.Euler(0f, 0f, -ang);
                cylMat.color = new Color(1f, 1f, 1f, alpha);
            }
        }
    }
}
