// Deadeye props, built in the editor from exact profiles (no hand-placed primitives):
//   Snake Oil - a clear rectangular apothecary bottle (rounded corners, sloped shoulders, round neck and lip), blue tonic inside,
//               a cork, and the tall paper label on the front face. Glass uses the SDK ProtoPotion's own glass material,
//               so it renders the way the game's potions do.
// The item rig (handles, holder point, physics) comes from the SDK's ProtoPotion; only the look and colliders are ours.
// Run:  Unity.exe -batchmode -quit -projectPath <BasSDK14> -buildTarget Android -executeMethod DeadeyeProps.BatchBuild
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using ThunderRoad;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

public static class DeadeyeProps
{
    const string Dir = DeadeyeBuilder.Root + "/Props";
    static string Docs => Environment.GetEnvironmentVariable("DEADEYE_DOCS") is string d && d.Length > 0 ? d
                        : Directory.Exists(Path.Combine(Directory.GetCurrentDirectory(), "DeadeyeDocs")) ? Path.Combine(Directory.GetCurrentDirectory(), "DeadeyeDocs")
                        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "NomadHumanBehaviorOverhaul", "deadeye");
    public static bool HasSources => Directory.Exists(TexSrc) && Directory.GetFiles(TexSrc, "*.png").Length > 0;
    static string TexSrc => Path.Combine(Docs, "props");
    static string Shots => Path.Combine(Docs, "shots");
    static string StatusFile => Path.Combine(Docs, "props.status");
    static void Status(string s) { Debug.Log("[DeadeyeProps] " + s); File.AppendAllText(StatusFile, DateTime.Now.ToString("HH:mm:ss ") + s + "\n"); }

    public static void BatchBuild()
    {
        File.WriteAllText(StatusFile, "");
        try
        {
            var entries = BuildAll();
            Shoot();
            DeadeyeBuilder.BuildBundlesPublic(entries);
            Status("done");
            EditorApplication.Exit(0);
        }
        catch (Exception e) { Status("FAILED " + e); EditorApplication.Exit(1); }
    }

    public static List<(string, string)> BuildAll()
    {
        Directory.CreateDirectory(Dir); Directory.CreateDirectory(Dir + "/Tex");
        foreach (var f in Directory.GetFiles(TexSrc, "*.png")) File.Copy(f, Path.Combine(Dir, "Tex", Path.GetFileName(f)), true);
        AssetDatabase.Refresh();
        var entries = new List<(string, string)>();
        entries.Add((SnakeOil(), "Deadeye.Item.SnakeOil"));
        return entries;
    }

    // ------------------------------------------------------------------ geometry helpers
    // a ring: a rounded rectangle (half width a, half depth b, squareness n: 2 = ellipse, 8+ = nearly square) at height y
    struct Ring { public float a, b, n, y; public Ring(float a, float b, float n, float y) { this.a = a; this.b = b; this.n = n; this.y = y; } }
    const int Seg = 72;
    static Vector3 RingPt(Ring r, int i)
    {
        float t = 2f * Mathf.PI * i / Seg, c = Mathf.Cos(t), s = Mathf.Sin(t), e = 2f / r.n;
        return new Vector3(r.a * Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), e), r.y, r.b * Mathf.Sign(s) * Mathf.Pow(Mathf.Abs(s), e));
    }
    static Mesh Loft(string name, List<Ring> rings, bool capBottom, bool capTop, float vScale = 1f)
    {
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
        float len = 0f; var acc = new List<float> { 0f };
        for (int k = 1; k < rings.Count; k++) { len += Vector3.Distance(RingPt(rings[k], 0), RingPt(rings[k - 1], 0)); acc.Add(len); }
        for (int k = 0; k < rings.Count; k++)
            for (int i = 0; i <= Seg; i++) { v.Add(RingPt(rings[k], i % Seg)); uv.Add(new Vector2((float)i / Seg, acc[k] * vScale)); }
        int row = Seg + 1;
        for (int k = 0; k < rings.Count - 1; k++)
            for (int i = 0; i < Seg; i++)
            {
                int a = k * row + i, b = a + 1, c = a + row, d = c + 1;
                tri.AddRange(new[] { a, c, b, b, c, d });
            }
        void Cap(Ring r, bool up)
        {
            int ctr = v.Count; v.Add(new Vector3(0, r.y, 0)); uv.Add(new Vector2(0.5f, 0.5f));
            int st = v.Count;
            for (int i = 0; i < Seg; i++) { var p = RingPt(r, i); v.Add(p); uv.Add(new Vector2(0.5f + p.x * 4f, 0.5f + p.z * 4f)); }
            for (int i = 0; i < Seg; i++) { int a = st + i, b = st + (i + 1) % Seg; if (up) tri.AddRange(new[] { ctr, b, a }); else tri.AddRange(new[] { ctr, a, b }); }
        }
        if (capBottom) Cap(rings[0], false);
        if (capTop) Cap(rings[rings.Count - 1], true);
        var m = new Mesh { name = name }; m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(tri, 0);
        m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds();
        return m;
    }
    static T Save<T>(T o, string path) where T : UnityEngine.Object
    {
        var old = AssetDatabase.LoadAssetAtPath<T>(path); if (old != null) AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(o, path); return AssetDatabase.LoadAssetAtPath<T>(path);
    }
    static Shader Lit => Shader.Find("ThunderRoad/Lit") ?? Shader.Find("Universal Render Pipeline/Lit");
    static Material Mat(string name, string tex, Color col, float smooth, Color emit = default)
    {
        var m = new Material(Lit) { name = name };
        var t = tex != null ? AssetDatabase.LoadAssetAtPath<Texture2D>($"{Dir}/Tex/{tex}") : null;
        foreach (var p in new[] { "_BaseMap", "_MainTex" }) if (t != null && m.HasProperty(p)) m.SetTexture(p, t);
        foreach (var p in new[] { "_BaseColor", "_Color" }) if (m.HasProperty(p)) m.SetColor(p, col);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
        if (emit.maxColorComponent > 0f && m.HasProperty("_EmissionColor")) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", emit); }
        return Save(m, $"{Dir}/{name}.mat");
    }
    static GameObject Part(Transform parent, string name, Mesh mesh, Material mat)
    {
        var g = new GameObject(name); g.transform.SetParent(parent, false);
        g.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.On;
        return g;
    }

    // ------------------------------------------------------------------ Snake Oil
    static string SnakeOil()
    {
        // the bottle, in metres; y = 0 at the base. Body 64 x 38 mm, 135 mm tall, sloped shoulders, 23 mm neck, a rolled lip.
        float A = 0.032f, B = 0.019f;
        var glass = new List<Ring>
        {
            new Ring(A - 0.004f, B - 0.004f, 6f, 0f), new Ring(A - 0.001f, B - 0.001f, 7f, 0.002f), new Ring(A, B, 8f, 0.006f),
            new Ring(A, B, 8f, 0.135f), new Ring(A * 0.93f, B * 0.95f, 6f, 0.148f), new Ring(A * 0.72f, B * 0.82f, 4f, 0.160f),
            new Ring(A * 0.45f, B * 0.6f, 2.6f, 0.170f), new Ring(0.0125f, 0.0125f, 2f, 0.178f), new Ring(0.0115f, 0.0115f, 2f, 0.205f),
            new Ring(0.0135f, 0.0135f, 2f, 0.207f), new Ring(0.0140f, 0.0140f, 2f, 0.212f), new Ring(0.0132f, 0.0132f, 2f, 0.216f),
            new Ring(0.0098f, 0.0098f, 2f, 0.2165f),
        };
        // the tonic: the same shape a wall-thickness inside, filled to the shoulder
        float w = 0.0022f;
        var liquid = new List<Ring>
        {
            new Ring(A - 0.004f - w, B - 0.004f - w, 6f, 0.003f), new Ring(A - w, B - w, 8f, 0.008f),
            new Ring(A - w, B - w, 8f, 0.135f), new Ring(A * 0.93f - w, B * 0.95f - w, 6f, 0.146f),
        };
        var cork = new List<Ring>
        {
            new Ring(0.0092f, 0.0092f, 2f, 0.196f), new Ring(0.0101f, 0.0101f, 2f, 0.2165f), new Ring(0.0108f, 0.0108f, 2f, 0.236f),
            new Ring(0.0104f, 0.0104f, 2f, 0.238f),
        };
        var mGlass = Save(Loft("SnakeOil_Glass", glass, true, false), $"{Dir}/SnakeOil_Glass.asset");
        var mLiquid = Save(Loft("SnakeOil_Tonic", liquid, true, true), $"{Dir}/SnakeOil_Tonic.asset");
        var mCork = Save(Loft("SnakeOil_Cork", cork, false, true, 6f), $"{Dir}/SnakeOil_Cork.asset");
        var mLabel = Save(LabelMesh(A, B, 0.016f, 0.127f, 0.058f), $"{Dir}/SnakeOil_Label.asset");

        var potion = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/SDK/Examples/Items/ProtoPotion.prefab");
        Material glassMat = null;
        foreach (var r in potion.GetComponentsInChildren<Renderer>(true))
            foreach (var m in r.sharedMaterials)
            {
                if (m == null) continue;
                Status($"potion material: {r.name} -> {m.name} ({m.shader.name})");
                if (glassMat == null || m.name.IndexOf("glass", StringComparison.OrdinalIgnoreCase) >= 0) glassMat = m;
            }
        var tonic = Mat("SnakeOil_TonicMat", null, new Color(0.05f, 0.2f, 0.95f), 0.92f, new Color(0.0f, 0.03f, 0.18f));
        var label = Mat("SnakeOil_LabelMat", "SnakeOil_Label.png", Color.white, 0.18f);
        var corkM = Mat("SnakeOil_CorkMat", "Cork.png", Color.white, 0.08f);

        string dst = $"{Dir}/Item_SnakeOil.prefab";
        AssetDatabase.DeleteAsset(dst);
        AssetDatabase.CopyAsset("Assets/SDK/Examples/Items/ProtoPotion.prefab", dst);
        var root = PrefabUtility.LoadPrefabContents(dst);
        try
        {
            var item = root.GetComponent<Item>(); item.itemId = "DeadeyeSnakeOil";
            // the potion's own look goes; its bottom and height tell us where the hand and holder expect the bottle
            var old = root.GetComponentsInChildren<Renderer>(true).Where(r => !(r is ParticleSystemRenderer)).ToList();
            var bounds = old.Count > 0 ? old[0].bounds : new Bounds(Vector3.up * 0.08f, Vector3.one * 0.16f);
            foreach (var r in old) bounds.Encapsulate(r.bounds);
            foreach (var r in old) { var mf = r.GetComponent<MeshFilter>(); UnityEngine.Object.DestroyImmediate(r); if (mf) UnityEngine.Object.DestroyImmediate(mf); }
            var vis = new GameObject("SnakeOilVisual").transform; vis.SetParent(root.transform, false);
            vis.position = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            Part(vis, "Glass", mGlass, glassMat ?? Mat("SnakeOil_GlassFallback", null, new Color(0.85f, 0.95f, 1f, 0.25f), 0.95f));
            Part(vis, "Tonic", mLiquid, tonic);
            Part(vis, "Label", mLabel, label);
            Part(vis, "Cork", mCork, corkM);
            Status($"old potion bounds {bounds}");
            // colliders: a box for the body, a capsule for the neck, in the potion's ColliderGroup
            var cg = root.GetComponentInChildren<ColliderGroup>(true);
            if (cg != null)
            {
                foreach (var c in cg.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c.gameObject == cg.gameObject ? (UnityEngine.Object)c : c.gameObject);
                var body = new GameObject("Body"); body.transform.SetParent(cg.transform, false); body.transform.position = vis.TransformPoint(0, 0.08f, 0);
                var bc = body.AddComponent<BoxCollider>(); bc.size = new Vector3(A * 2f, 0.16f, B * 2f);
                var neck = new GameObject("Neck"); neck.transform.SetParent(cg.transform, false); neck.transform.position = vis.TransformPoint(0, 0.205f, 0);
                var cc = neck.AddComponent<CapsuleCollider>(); cc.radius = 0.013f; cc.height = 0.07f; cc.direction = 1;
                var f = typeof(ColliderGroup).GetField("colliders", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (f != null) f.SetValue(cg, new List<Collider> { bc, cc });
            }
            PrefabUtility.SaveAsPrefabAsset(root, dst);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        Status("snake oil prefab ok");
        return dst;
    }

    // the label: a patch lying on the bottle's front face (-Z), following its curve, 0.6 mm proud of the glass
    static Mesh LabelMesh(float A, float B, float y0, float y1, float width)
    {
        const int NX = 24, NY = 2;
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
        var ring = new Ring(A, B, 8f, 0f);
        // sample the front of the ring by x
        for (int j = 0; j <= NY; j++)
            for (int i = 0; i <= NX; i++)
            {
                float x = Mathf.Lerp(-width / 2f, width / 2f, (float)i / NX);
                float nx = x / A, z = -B * Mathf.Pow(Mathf.Max(0f, 1f - Mathf.Pow(Mathf.Abs(nx), ring.n)), 1f / ring.n);
                var p = new Vector3(x, Mathf.Lerp(y0, y1, (float)j / NY), z);
                var n = new Vector3(p.x / (A * A) * Mathf.Pow(Mathf.Abs(nx), ring.n - 2f), 0f, p.z / (B * B) * Mathf.Pow(Mathf.Abs(z / B), ring.n - 2f)).normalized;
                v.Add(p + n * 0.0006f); uv.Add(new Vector2(1f - (float)i / NX, (float)j / NY));
            }
        for (int j = 0; j < NY; j++)
            for (int i = 0; i < NX; i++)
            {
                int a = j * (NX + 1) + i, b = a + 1, c = a + NX + 1, d = c + 1;
                tri.AddRange(new[] { a, b, c, b, d, c });
            }
        var m = new Mesh { name = "SnakeOil_Label" }; m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(tri, 0);
        m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds(); return m;
    }

    // ------------------------------------------------------------------ pictures, rendered by Unity
    public static void Shoot()
    {
        Directory.CreateDirectory(Shots);
        var scene = UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene, UnityEditor.SceneManagement.NewSceneMode.Single);
        RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = new Color(0.42f, 0.36f, 0.3f);
        var sun = new GameObject("Sun").AddComponent<Light>(); sun.type = LightType.Directional; sun.intensity = 1.6f;
        sun.color = new Color(1f, 0.86f, 0.66f); sun.transform.rotation = Quaternion.Euler(35f, 140f, 0f); sun.shadows = LightShadows.Soft;
        var fill = new GameObject("Fill").AddComponent<Light>(); fill.type = LightType.Directional; fill.intensity = 0.45f;
        fill.color = new Color(0.6f, 0.7f, 1f); fill.transform.rotation = Quaternion.Euler(20f, -60f, 0f);
        // a weathered wooden counter to stand on
        var table = GameObject.CreatePrimitive(PrimitiveType.Cube); table.transform.localScale = new Vector3(0.8f, 0.02f, 0.5f); table.transform.position = new Vector3(0, -0.01f, 0);
        table.GetComponent<Renderer>().sharedMaterial = new Material(Lit) { color = new Color(0.3f, 0.19f, 0.1f) };
        var cam = new GameObject("Cam").AddComponent<Camera>(); cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.16f, 0.11f, 0.07f);
        cam.fieldOfView = 30f; cam.nearClipPlane = 0.01f;
        var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{Dir}/Item_SnakeOil.prefab"));
        var vis = go.transform.Find("SnakeOilVisual"); go.transform.position -= vis.position;   // base on the counter at the origin
        foreach (var rb in go.GetComponentsInChildren<Rigidbody>()) rb.isKinematic = true;
        void Snap(string name, Vector3 from, Vector3 at)
        {
            cam.transform.position = from; cam.transform.LookAt(at);
            var rt = new RenderTexture(1200, 1600, 24) { antiAliasing = 8 }; cam.targetTexture = rt; cam.Render();
            RenderTexture.active = rt; var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); tex.Apply();
            File.WriteAllBytes(Path.Combine(Shots, name), tex.EncodeToPNG());
            RenderTexture.active = null; cam.targetTexture = null; UnityEngine.Object.DestroyImmediate(rt);
            Status("shot " + name);
        }
        Snap("SnakeOil_front.png", new Vector3(0.05f, 0.16f, -0.55f), new Vector3(0, 0.11f, 0));
        Snap("SnakeOil_three_quarter.png", new Vector3(-0.32f, 0.22f, -0.42f), new Vector3(0, 0.11f, 0));
    }
}
