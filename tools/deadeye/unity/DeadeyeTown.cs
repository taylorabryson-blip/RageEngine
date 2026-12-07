// Deadeye - "Dry Gulch", the western town level, built from the Blender export (town.json / props.json / layout.json).
// Blender is Z-up right-handed; Unity is Y-up left-handed: (x, y, z) -> (x, z, y) and every triangle's winding is reversed.
// Its own level in the map list (not an arena): Level + PlayerSpawner, the game's WaveSpawner with a wave book set to the
// "DeadeyeWestern" selector (the gunslinger waves), item book, breakable saloon windows, physics furniture, NavMesh,
// golden-hour lighting and invisible walls round the playable area.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using ThunderRoad;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class DeadeyeTown
{
    const string Dir = DeadeyeBuilder.Root + "/Town";
    public const string SceneAddress = "Deadeye.Level.DryGulch";
    public const string PreviewAddress = "Deadeye.Image.Preview.DryGulch";
    static string Src => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "NomadHumanBehaviorOverhaul", "deadeye", "town");

    static Vector3 V(JToken a) => new Vector3((float)a[0], (float)a[2], (float)a[1]);       // Blender -> Unity

    public static List<(string path, string address)> Build()
    {
        if (!File.Exists(Path.Combine(Src, "town.json"))) return null;
        foreach (var d in new[] { Dir, Dir + "/Meshes", Dir + "/Materials", Dir + "/Textures", Dir + "/Props" }) Directory.CreateDirectory(d);
        var layout = JObject.Parse(File.ReadAllText(Path.Combine(Src, "layout.json")));
        var town = JObject.Parse(File.ReadAllText(Path.Combine(Src, "town.json")));
        var props = JObject.Parse(File.ReadAllText(Path.Combine(Src, "props.json")));
        var mats = Materials((JObject)layout["materials"]);

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var world = new GameObject("World");
        int tris = 0;
        foreach (JObject o in town["objects"])
        {
            string name = (string)o["name"];
            var mesh = MakeMesh(o, $"{Dir}/Meshes/{name}.asset");
            tris += mesh.triangles.Length / 3;
            var go = new GameObject(name); go.transform.SetParent(world.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = ((JArray)o["materials"]).Select(m => mats.TryGetValue((string)m, out var mm) ? mm : mats.Values.First()).ToArray();
            string col = (string)o["collider"];
            bool backdrop = col == "none";
            var flags = StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ReflectionProbeStatic;
            if (col == "mesh") { go.AddComponent<MeshCollider>().sharedMesh = mesh; flags |= StaticEditorFlags.NavigationStatic; }
            else if (col == "box") { var bc = go.AddComponent<BoxCollider>(); bc.center = mesh.bounds.center; bc.size = mesh.bounds.size; }
            if (backdrop) { mr.shadowCastingMode = ShadowCastingMode.Off; flags &= ~StaticEditorFlags.OccluderStatic; }
            GameObjectUtility.SetStaticEditorFlags(go, flags);
        }
        DeadeyeBuilderLog($"town: {town["objects"].Count()} objects, {tris} triangles");

        // ---- level + player
        var levelGo = new GameObject("LevelDefinition");
        var level = levelGo.AddComponent<Level>();
        level.spawnPlayer = true; level.playerSpawnerId = "default";
        var p = (JArray)layout["player"];
        var start = new GameObject("PlayerStart"); start.transform.SetParent(levelGo.transform);
        start.transform.position = V(p); start.transform.rotation = Quaternion.Euler(0f, (float)p[3], 0f);
        start.AddComponent<PlayerSpawner>().id = "default";

        // ---- waves: the game's own wave system
        var wsGo = new GameObject("WaveSpawner");
        var ws = wsGo.AddComponent<WaveSpawner>();
        ws.spawns = new List<Transform>();
        int k = 0;
        foreach (var s in layout["spawns"])
        {
            var t = new GameObject($"Spawn ({k++})").transform; t.SetParent(wsGo.transform);
            t.position = V(s);
            var toCentre = new Vector3(0f, 0f, 20f) - t.position; toCentre.y = 0;
            t.rotation = Quaternion.LookRotation(toCentre.sqrMagnitude > 0.01f ? toCentre : Vector3.forward, Vector3.up);
            ws.spawns.Add(t);
        }
        var books = (JObject)layout["books"];
        var wb = Place("Assets/SDK/Examples/Prefabs/WaveBook.prefab", V(books["wave"]), (float)books["wave"][3]);
        if (wb != null)
        {
            foreach (var ui in wb.GetComponentsInChildren<MonoBehaviour>(true).Where(c => c != null && c.GetType().Name == "UIWaveSpawner"))
            {
                var so = new SerializedObject(ui);
                so.FindProperty("id").stringValue = "DeadeyeWestern";
                var r = so.FindProperty("waveSpawner"); if (r != null) r.objectReferenceValue = ws;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }
        Place("Assets/SDK/Examples/Prefabs/ItemBook.prefab", V(books["item"]), (float)books["item"][3]);

        // ---- breakable saloon windows
        var shatter = AssetDatabase.FindAssets("GlassShatter t:AudioClip").Select(AssetDatabase.GUIDToAssetPath).Select(AssetDatabase.LoadAssetAtPath<AudioClip>).FirstOrDefault();
        var glassMat = mats.TryGetValue("glass", out var gm) ? gm : mats.Values.First();
        int gi = 0;
        foreach (var g in layout["glass"]) Glass(world.transform, $"SaloonWindow_{++gi}", V(g["min"]), V(g["max"]), glassMat, shatter, 30f);

        // ---- physics props
        var propRoot = new GameObject("Props");
        var propMesh = new Dictionary<string, (Mesh mesh, Material[] mats, JObject def)>();
        foreach (var kv in props)
        {
            var def = (JObject)kv.Value;
            propMesh[kv.Key] = (MakeMesh(def, $"{Dir}/Props/{kv.Key}.asset"), ((JArray)def["materials"]).Select(m => mats.TryGetValue((string)m, out var mm) ? mm : mats.Values.First()).ToArray(), def);
        }
        foreach (JObject pl in layout["props"])
        {
            string type = (string)pl["type"];
            if (!propMesh.TryGetValue(type, out var pm)) continue;
            var go = new GameObject(type); go.transform.SetParent(propRoot.transform);
            go.transform.position = V(pl["pos"]) + Vector3.up * 0.01f;
            go.transform.rotation = Quaternion.Euler(0f, pl["rot"] != null ? -(float)pl["rot"] : UnityEngine.Random.Range(0f, 360f), 0f);
            go.AddComponent<MeshFilter>().sharedMesh = pm.mesh; go.AddComponent<MeshRenderer>().sharedMaterials = pm.mats;
            var c = (JObject)pm.def["collider"];
            if ((string)c["type"] == "box") { var b = go.AddComponent<BoxCollider>(); b.size = V(c["size"]); b.center = V(c["center"]); }
            else { var cc = go.AddComponent<CapsuleCollider>(); cc.radius = (float)c["radius"]; cc.height = (float)c["height"]; cc.center = new Vector3(0, (float)c["height"] / 2, 0); }
            var rb = go.AddComponent<Rigidbody>(); rb.mass = (float)pm.def["mass"]; rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = type == "bottle" ? CollisionDetectionMode.ContinuousDynamic : CollisionDetectionMode.Discrete;
            if (type == "bottle")      // bottles break
            {
                var br = go.AddComponent<SimpleBreakable>(); br.maxHealth = 2f; br.minHitVelocity = 3f;
                if (br.onBreak == null) br.onBreak = new UnityEngine.Events.UnityEvent();
                if (br.onRestore == null) br.onRestore = new UnityEngine.Events.UnityEvent();
                if (br.onDamage == null) br.onDamage = new UnityEngine.Events.UnityEvent<float>();
                var src = go.AddComponent<AudioSource>(); src.clip = shatter; src.playOnAwake = false; src.spatialBlend = 1f; src.volume = 0.6f;
                UnityEventTools.AddBoolPersistentListener(br.onBreak, go.GetComponent<MeshRenderer>().set_enabled_proxy(), false);
                if (shatter != null) UnityEventTools.AddPersistentListener(br.onBreak, src.Play);
            }
        }

        // ---- invisible walls round the playable area
        var bmin = V(layout["bounds"]["min"]); var bmax = V(layout["bounds"]["max"]);
        var walls = new GameObject("Bounds");
        void Wall(Vector3 c, Vector3 s) { var w = new GameObject("Wall"); w.transform.SetParent(walls.transform); w.transform.position = c; var b = w.AddComponent<BoxCollider>(); b.size = s; }
        float h = 30f;
        Wall(new Vector3((bmin.x + bmax.x) / 2, h / 2, bmin.z - 0.5f), new Vector3(bmax.x - bmin.x + 2, h, 1));
        Wall(new Vector3((bmin.x + bmax.x) / 2, h / 2, bmax.z + 0.5f), new Vector3(bmax.x - bmin.x + 2, h, 1));
        Wall(new Vector3(bmin.x - 0.5f, h / 2, (bmin.z + bmax.z) / 2), new Vector3(1, h, bmax.z - bmin.z + 2));
        Wall(new Vector3(bmax.x + 0.5f, h / 2, (bmin.z + bmax.z) / 2), new Vector3(1, h, bmax.z - bmin.z + 2));

        // ---- golden hour
        var sun = new GameObject("Sun").AddComponent<Light>();
        sun.type = LightType.Directional; sun.intensity = 1.35f; sun.color = new Color(1f, 0.80f, 0.58f); sun.shadows = LightShadows.Soft; sun.shadowStrength = 0.85f;
        sun.transform.rotation = Quaternion.Euler(22f, -55f, 0f);
        RenderSettings.sun = sun;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.62f, 0.58f, 0.56f); RenderSettings.ambientEquatorColor = new Color(0.62f, 0.48f, 0.36f); RenderSettings.ambientGroundColor = new Color(0.30f, 0.22f, 0.16f);
        RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear; RenderSettings.fogColor = new Color(0.86f, 0.66f, 0.48f); RenderSettings.fogStartDistance = 60f; RenderSettings.fogEndDistance = 420f;
        var sky = Shader.Find("ThunderRoad/SkyboxProceduralCustom") ?? Shader.Find("Skybox/Procedural");
        if (sky != null)
        {
            var skyMat = new Material(sky);
            if (skyMat.HasProperty("_SunSize")) skyMat.SetFloat("_SunSize", 0.05f);
            if (skyMat.HasProperty("_AtmosphereThickness")) skyMat.SetFloat("_AtmosphereThickness", 1.6f);
            if (skyMat.HasProperty("_SkyTint")) skyMat.SetColor("_SkyTint", new Color(0.62f, 0.55f, 0.52f));
            if (skyMat.HasProperty("_GroundColor")) skyMat.SetColor("_GroundColor", new Color(0.55f, 0.42f, 0.32f));
            if (skyMat.HasProperty("_Exposure")) skyMat.SetFloat("_Exposure", 1.15f);
            Save(skyMat, $"{Dir}/Materials/Sky.mat"); RenderSettings.skybox = AssetDatabase.LoadAssetAtPath<Material>($"{Dir}/Materials/Sky.mat");
        }
        var lights = new GameObject("Lights");
        foreach (JObject l in layout["lights"])
        {
            var li = new GameObject((bool?)l["lamp"] == true ? "Lamp" : "Light").AddComponent<Light>();
            li.transform.SetParent(lights.transform); li.transform.position = V(l["pos"]);
            li.type = LightType.Point; li.range = (float)l["range"]; li.intensity = (float)l["intensity"];
            li.color = new Color((float)l["color"][0], (float)l["color"][1], (float)l["color"][2]); li.shadows = LightShadows.None;
        }
        var probe = new GameObject("ReflectionProbe").AddComponent<ReflectionProbe>();
        probe.transform.position = new Vector3(0, 4, 20); probe.size = new Vector3(80, 30, 200); probe.mode = ReflectionProbeMode.Baked;
        Lightmapping.lightingSettings = new LightingSettings { bakedGI = false, realtimeGI = false };

        string scenePath = $"{Dir}/DryGulch.unity";
        EditorSceneManager.SaveScene(scene, scenePath);
        UnityEditor.AI.NavMeshBuilder.BuildNavMesh();
        try { Lightmapping.BakeReflectionProbe(probe, $"{Dir}/ReflectionProbe.exr"); } catch (Exception e) { Debug.LogWarning(e); }
        EditorSceneManager.SaveScene(scene, scenePath);

        // ---- preview image for the map list
        var entries = new List<(string, string)> { (scenePath, SceneAddress) };
        string prev = Path.Combine(Src, "town_street.png");
        if (File.Exists(prev))
        {
            string pp = $"{Dir}/Preview.png"; File.Copy(prev, pp, true); AssetDatabase.ImportAsset(pp);
            var ti = (TextureImporter)AssetImporter.GetAtPath(pp); ti.textureType = TextureImporterType.Sprite; ti.maxTextureSize = 1024; ti.SaveAndReimport();
            entries.Add((pp, PreviewAddress));
        }
        DeadeyeBuilderLog("town scene saved");
        return entries;
    }

    static void DeadeyeBuilderLog(string s) => typeof(DeadeyeBuilder).GetMethod("Status", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).Invoke(null, new object[] { s });

    static void Save(UnityEngine.Object o, string path)
    {
        if (AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(path) != null) AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(o, path);
    }

    static Mesh MakeMesh(JObject o, string path)
    {
        var verts = ((JArray)o["verts"]).Select(V).ToList();
        var norms = ((JArray)o["normals"]).Select(n => V(n).normalized).ToList();
        var uvs = ((JArray)o["uvs"]).Select(u => new Vector2((float)u[0], (float)u[1])).ToList();
        int mc = Math.Max(1, ((JArray)o["materials"]).Count);
        var sub = Enumerable.Range(0, mc).Select(_ => new List<int>()).ToArray();
        var tris = (JArray)o["tris"]; var tm = (JArray)o["triMat"];
        for (int i = 0; i < tris.Count; i++)
        {
            var t = (JArray)tris[i]; int m = Mathf.Clamp((int)tm[i], 0, mc - 1);
            sub[m].Add((int)t[0]); sub[m].Add((int)t[2]); sub[m].Add((int)t[1]);       // handedness flip
        }
        var mesh = new Mesh { name = Path.GetFileNameWithoutExtension(path), indexFormat = verts.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
        mesh.SetVertices(verts); mesh.SetNormals(norms); mesh.SetUVs(0, uvs);
        mesh.subMeshCount = mc;
        for (int i = 0; i < mc; i++) mesh.SetTriangles(sub[i], i);
        mesh.RecalculateBounds(); mesh.RecalculateTangents();
        Save(mesh, path);
        return AssetDatabase.LoadAssetAtPath<Mesh>(path);
    }

    static Dictionary<string, Material> Materials(JObject defs)
    {
        var shader = Shader.Find("ThunderRoad/Lit-Env") ?? Shader.Find("ThunderRoad/Environment/Lit_Moss") ?? Shader.Find("Universal Render Pipeline/Lit");
        var outp = new Dictionary<string, Material>();
        Texture2D Tex(string rel, bool normal)
        {
            if (string.IsNullOrEmpty(rel)) return null;
            string srcf = Path.Combine(Src, rel);
            if (!File.Exists(srcf)) return null;
            string dst = $"{Dir}/Textures/{Path.GetFileName(srcf)}";
            if (!File.Exists(dst)) { File.Copy(srcf, dst, true); AssetDatabase.ImportAsset(dst); }
            var ti = (TextureImporter)AssetImporter.GetAtPath(dst);
            ti.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default; ti.sRGBTexture = !normal; ti.maxTextureSize = 1024;
            ti.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Android", overridden = true, maxTextureSize = 512, format = TextureImporterFormat.ASTC_6x6 });
            ti.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(dst);
        }
        foreach (var kv in defs)
        {
            var d = (JObject)kv.Value;
            var m = new Material(shader) { name = "Town_" + kv.Key };
            var tint = (JArray)d["tint"];
            var col = new Color((float)tint[0], (float)tint[1], (float)tint[2], 1f);
            var alb = Tex((string)d["albedo"], false); var nrm = Tex((string)d["normal"], true);
            foreach (var p in new[] { "_BaseMap", "_MainTex", "_AlbedoMap" }) if (alb != null && m.HasProperty(p)) m.SetTexture(p, alb);
            foreach (var p in new[] { "_BumpMap", "_NormalMap" }) if (nrm != null && m.HasProperty(p)) m.SetTexture(p, nrm);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
            if (m.HasProperty("_Tint")) m.SetColor("_Tint", col);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", (float)d["smooth"]);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", (float)d["metal"]);
            if (nrm != null) m.EnableKeyword("_NORMALMAP");
            if (kv.Key == "water" || kv.Key == "glass") { if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.92f); }
            string path = $"{Dir}/Materials/{kv.Key}.mat"; Save(m, path);
            outp[kv.Key] = AssetDatabase.LoadAssetAtPath<Material>(path);
        }
        return outp;
    }

    static GameObject Place(string prefabPath, Vector3 pos, float yaw)
    {
        var pf = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        if (pf == null) { Debug.LogWarning("[Deadeye] missing prefab " + prefabPath); return null; }
        var go = (GameObject)PrefabUtility.InstantiatePrefab(pf);
        go.transform.position = pos; go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        return go;
    }

    static GameObject Box(Transform parent, string name, Vector3 centre, Vector3 size, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name; go.transform.SetParent(parent, false);
        go.transform.localPosition = centre; go.transform.localScale = size;
        go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        return go;
    }

    /// Breakable pane (same as the Red Room Diner): health, then the pane goes and the shards drop.
    static void Glass(Transform parent, string name, Vector3 mn, Vector3 mx, Material mat, AudioClip clip, float health)
    {
        var holder = new GameObject(name); holder.transform.SetParent(parent);
        holder.transform.position = (mn + mx) * 0.5f;
        Vector3 size = mx - mn; size = new Vector3(Mathf.Max(Mathf.Abs(size.x), 0.02f), Mathf.Abs(size.y), Mathf.Max(Mathf.Abs(size.z), 0.02f));
        var pane = Box(holder.transform, "Pane", Vector3.zero, size, mat);
        var br = pane.AddComponent<SimpleBreakable>();
        br.maxHealth = health; br.minHitVelocity = 2.5f; br.collisionDelay = 0.05f; br.minHitMass = 0f;
        if (br.onBreak == null) br.onBreak = new UnityEngine.Events.UnityEvent();
        if (br.onRestore == null) br.onRestore = new UnityEngine.Events.UnityEvent();
        if (br.onDamage == null) br.onDamage = new UnityEngine.Events.UnityEvent<float>();
        var shards = new GameObject("Shards"); shards.transform.SetParent(holder.transform, false);
        bool alongZ = size.z > size.x;
        float w = alongZ ? size.z : size.x;
        int nx = Mathf.Max(2, Mathf.RoundToInt(w / 0.45f)), ny = Mathf.Max(2, Mathf.RoundToInt(size.y / 0.45f));
        var rnd = new System.Random(name.GetHashCode());
        for (int i = 0; i < nx; i++)
            for (int j = 0; j < ny; j++)
            {
                float a = w / nx, b = size.y / ny;
                float u = -w / 2 + a * (i + 0.5f), v = -size.y / 2 + b * (j + 0.5f);
                var c = alongZ ? new Vector3(0, v, u) : new Vector3(u, v, 0);
                var s = Box(shards.transform, "Shard", c, alongZ ? new Vector3(0.008f, b * 0.8f, a * 0.8f) : new Vector3(a * 0.8f, b * 0.8f, 0.008f), mat);
                s.transform.localRotation = Quaternion.Euler(alongZ ? (float)rnd.NextDouble() * 40 - 20 : 0, 0, alongZ ? 0 : (float)rnd.NextDouble() * 40 - 20);
                var rb = s.AddComponent<Rigidbody>(); rb.mass = 0.4f; rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            }
        shards.SetActive(false);
        var src = holder.AddComponent<AudioSource>(); src.clip = clip; src.playOnAwake = false; src.spatialBlend = 1f; src.maxDistance = 30f;
        UnityEventTools.AddBoolPersistentListener(br.onBreak, pane.SetActive, false);
        UnityEventTools.AddBoolPersistentListener(br.onBreak, shards.SetActive, true);
        if (clip != null) UnityEventTools.AddPersistentListener(br.onBreak, src.Play);
    }
}
