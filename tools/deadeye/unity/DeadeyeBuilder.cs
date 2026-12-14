// Deadeye - Unity build for the gunslinger outfits (and the western town map, see DeadeyeTown.cs).
// Runs in the official B&S 1.4 SDK (Unity 2021.3.38f1). Menu: Deadeye > Build everything (Android), or batch mode:
//   Unity.exe -batchmode -quit -projectPath <BasSDK14> -buildTarget Android -executeMethod DeadeyeBuilder.BatchBuild
//
// Outfits: Blender writes every garment as plain data (armature-space vertices, normals, uvs, triangles, bone weights by
// bone NAME, and the rig's bone heads). Here each garment is mapped onto the SDK's own HumanMale/HumanFemale rig (a
// least-squares fit of the bone heads, so axis/units differences can't creep in), skinned to those exact bones with
// bind poses taken from that rig, turned into a Manikin part + wardrobe data (slots copied from the game's own clothes)
// and given a world item (a copy of the SDK's example helmet item with our meshes).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using ThunderRoad;
using ThunderRoad.Manikin;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.AddressableAssets.Settings.GroupSchemas;
using UnityEditor.SceneManagement;
using UnityEngine;

public static partial class DeadeyeBuilder
{
    public const string Root = "Assets/Deadeye";
    public const string Folder = "Deadeye";            // ships inside the Deadeye mod folder
    // where the inputs (outfits/) and the build output (build/Deadeye) live: $DEADEYE_DOCS, else a DeadeyeDocs folder next to
    // Assets/ (GitHub Actions puts it there), else Documents/NomadHumanBehaviorOverhaul/deadeye (the laptop)
    static string Docs => Environment.GetEnvironmentVariable("DEADEYE_DOCS") is string d && d.Length > 0 ? d
                        : Directory.Exists(Path.Combine(Directory.GetCurrentDirectory(), "DeadeyeDocs")) ? Path.Combine(Directory.GetCurrentDirectory(), "DeadeyeDocs")
                        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "NomadHumanBehaviorOverhaul", "deadeye");
    static string OutfitSrc => Path.Combine(Docs, "outfits");
    static string ExportDir => Path.Combine(Docs, "build", Folder);
    static string StatusFile => Path.Combine(Docs, "unity_build.status");
    // which garment set: "Gunslinger" (<who>_garments.json) or "Cowboy" (the user's hat and boots, <who>_cowboy.json)
    static string Set = "Gunslinger";
    static string SetJson(string who) => Set == "Gunslinger" ? who + "_garments.json" : who + "_" + Set.ToLowerInvariant() + ".json";

    static void Status(string s) { Debug.Log("[Deadeye] " + s); File.AppendAllText(StatusFile, DateTime.Now.ToString("HH:mm:ss ") + s + "\n"); }

    // ------------------------------------------------------------------ entry points
    [MenuItem("Deadeye/Build everything (Android)", false, 0)]
    public static void BuildEverything()
    {
        try
        {
            File.WriteAllText(StatusFile, "");
            EnsureAndroid();
            var entries = new List<(string path, string address)>();
            if (Directory.Exists(OutfitSrc)) entries.AddRange(BuildOutfits());
            var town = DeadeyeTown.Build();
            if (town != null) entries.AddRange(town);
            BuildBundles(entries);
            Status("DONE");
        }
        catch (Exception e)
        {
            Status("FAILED " + e);
            throw;
        }
    }

    public static void BatchBuild()
    {
        try { BuildEverything(); EditorApplication.Exit(0); }
        catch { EditorApplication.Exit(1); }
    }

    /// CI (GitHub Actions): the user's cowboy hat + boots, fitted by armor_blender.py, built into Android bundles.
    [MenuItem("Deadeye/Cowboy armor only (Android)", false, 2)]
    public static void CowboyArmorBatch()
    {
        try
        {
            Directory.CreateDirectory(Docs); File.WriteAllText(StatusFile, "");
            EnsureAndroid();
            Set = "Cowboy";
            var entries = BuildOutfits();
            if (entries.Count == 0) throw new Exception("no cowboy garments built (missing " + Path.Combine(OutfitSrc, SetJson("HumanMale")) + "?)");
            if (DeadeyeProps.HasSources) entries.AddRange(DeadeyeProps.BuildAll());   // Snake Oil goes in the same bundle
            BuildBundles(entries);
            Status("DONE");
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }
        catch (Exception e) { Status("FAILED " + e); if (Application.isBatchMode) EditorApplication.Exit(1); else throw; }
    }

    [MenuItem("Deadeye/Only the outfits", false, 1)]
    public static void OutfitsOnly() { File.WriteAllText(StatusFile, ""); BuildOutfits(); Status("outfits done"); }

    static void EnsureAndroid()
    {
        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
        {
            Status("switching to Android");
            try { SDKTools.SetAndroidQualityAndPlatform(); } catch (Exception e) { Debug.LogWarning(e); }
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
        }
    }

    // ------------------------------------------------------------------ outfits
    static readonly string[] Parts = { "Torso", "Legs", "Feet", "Head" };
    // the game's own clothes we copy the wardrobe slot (channel/layer) and body hiding from
    static string VanillaWardrobe(string who, string part) => part switch
    {
        "Torso" => $"Assets/SDK/Assets/WardrobeDatas/{who}/Civilian/{who}_Civilian_Chest.asset",
        "Legs" => $"Assets/SDK/Assets/WardrobeDatas/{who}/Civilian/{who}_Civilian_Legs.asset",
        "Feet" => $"Assets/SDK/Assets/WardrobeDatas/{who}/Civilian/{who}_Civilian_Feet.asset",
        _ => $"Assets/SDK/Assets/WardrobeDatas/{who}/Hats/{who}_BaronHat.asset",
    };
    public static string WardrobeAddress(string who, string part) => $"Deadeye.Wardrobe.{who}.{Set}.{part}";
    public static string ItemAddress(string part) => $"Deadeye.Item.{Set}.{part}";

    class Built { public Mesh skinned, still; public Material[] mats; public GameObject partPrefab; public ManikinWardrobeData wardrobe; }

    static List<(string, string)> BuildOutfits()
    {
        var entries = new List<(string, string)>();
        string dir = Root + "/Outfits/" + Set;
        foreach (var d in new[] { dir, dir + "/Textures", dir + "/Meshes", dir + "/Materials", dir + "/Parts", dir + "/Wardrobes", dir + "/Items" }) Directory.CreateDirectory(d);
        // textures in
        foreach (var png in Directory.GetFiles(OutfitSrc, "*.png").Where(p => p.EndsWith("_albedo.png") || p.EndsWith("_normal.png")))
            File.Copy(png, Path.Combine(dir, "Textures", Path.GetFileName(png)), true);
        AssetDatabase.Refresh();
        foreach (var png in Directory.GetFiles(dir + "/Textures", "*.png"))
        {
            var ti = (TextureImporter)AssetImporter.GetAtPath(png.Replace('\\', '/'));
            bool nrm = png.EndsWith("_normal.png");
            ti.textureType = nrm ? TextureImporterType.NormalMap : TextureImporterType.Default;
            ti.sRGBTexture = !nrm; ti.maxTextureSize = 1024; ti.mipmapEnabled = true;
            ti.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Android", overridden = true, maxTextureSize = 1024, format = TextureImporterFormat.ASTC_6x6 });
            ti.SaveAndReimport();
        }

        var built = new Dictionary<(string who, string part), Built>();
        foreach (var who in new[] { "HumanMale", "HumanFemale" })
        {
            string jsonPath = Path.Combine(OutfitSrc, SetJson(who));
            if (!File.Exists(jsonPath)) { Status("missing " + jsonPath); continue; }
            var js = JObject.Parse(File.ReadAllText(jsonPath));
            var model = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/SDK/Examples/Characters/Sources/{who}_Complete_Model.fbx");
            if (model == null) throw new Exception("SDK body model missing for " + who);
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(model);
            inst.transform.position = Vector3.zero; inst.transform.rotation = Quaternion.identity; inst.transform.localScale = Vector3.one;
            var bones = new Dictionary<string, Transform>();
            foreach (var t in inst.GetComponentsInChildren<Transform>(true)) if (!bones.ContainsKey(t.name)) bones[t.name] = t;
            Matrix4x4 fit = FitRig((JObject)js["bones"], bones, out float err);
            Status($"{who}: rig fit error {err * 1000f:F2} mm");
            foreach (JObject g in js["garments"])
            {
                string part = (string)g["name"];
                var b = new Built();
                b.skinned = BuildMesh(g, fit, bones, out Transform[] used, out Transform rootBone, inst.transform);
                b.skinned.name = $"DE_{who}_{part}";
                SaveAsset(b.skinned, $"{dir}/Meshes/{who}_{part}.asset");
                b.mats = BuildMaterials(g, who, part, dir);
                // the Manikin part: an SMR on the SDK rig, initialised (bone name hashes), saved as a prefab
                var go = new GameObject($"{Set}_{part}");
                go.transform.SetParent(inst.transform, false);
                var smr = go.AddComponent<SkinnedMeshRenderer>();
                smr.sharedMesh = b.skinned; smr.bones = used; smr.rootBone = rootBone; smr.sharedMaterials = b.mats;
                smr.updateWhenOffscreen = false; smr.localBounds = b.skinned.bounds;
                go.AddComponent<MaterialInstance>();
                var mp = go.AddComponent<ManikinSmrPart>();
                mp.Initialize();
                string prefabPath = $"{dir}/Parts/{who}_{Set}_{part}.prefab";
                b.partPrefab = PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
                // wardrobe data: our part in the slot the game's own garment uses
                var van = AssetDatabase.LoadAssetAtPath<ManikinWardrobeData>(VanillaWardrobe(who, part));
                var wd = ScriptableObject.CreateInstance<ManikinWardrobeData>();
                if (van != null)
                {
                    wd.editorLocationLabels = van.editorLocationLabels;
                    wd.channels = (string[])van.channels.Clone(); wd.layers = (int[])van.layers.Clone();
                    wd.fullyOccludedLayers = (int[])van.fullyOccludedLayers.Clone();
                    wd.partialOccludedLayers = (int[])van.partialOccludedLayers.Clone(); wd.partialOccludedMasks = (int[])van.partialOccludedMasks.Clone();
                    if (part == "Torso") { wd.partialOccludedLayers = new int[0]; wd.partialOccludedMasks = new int[0]; }   // rolled sleeves: keep the forearms
                }
                else Status("no vanilla wardrobe for " + who + " " + part);
                wd.tags = new string[0]; wd.dependencies = new ManikinWardrobeData[0];
                wd.assetPrefab = new AssetReferenceManikinPart(AssetDatabase.AssetPathToGUID(prefabPath));
                string wdPath = $"{dir}/Wardrobes/{who}_{Set}_{part}.asset";
                SaveAsset(wd, wdPath);
                b.wardrobe = wd;
                entries.Add((prefabPath, $"Deadeye.WardrobePart.{who}.{Set}.{part}"));
                entries.Add((wdPath, WardrobeAddress(who, part)));
                // a still (unskinned) copy, centred, for the item you can hold and drop
                b.still = StillMesh(b.skinned, $"{dir}/Meshes/{who}_{part}_item.asset");
                built[(who, part)] = b;
                UnityEngine.Object.DestroyImmediate(go);
            }
            UnityEngine.Object.DestroyImmediate(inst);
        }
        // world items: one per slot, male + female models switched by the game
        foreach (var part in Parts)
        {
            if (!built.TryGetValue(("HumanMale", part), out var m) || !built.TryGetValue(("HumanFemale", part), out var f)) continue;
            string p = MakeItemPrefab(part, m, f, dir);
            entries.Add((p, ItemAddress(part)));
        }
        AssetDatabase.SaveAssets();
        Status($"outfits: {entries.Count} addressable assets");
        return entries;
    }

    static void SaveAsset(UnityEngine.Object o, string path)
    {
        if (AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(path) != null) AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(o, path);
    }

    /// Least-squares affine map from Blender armature space to the SDK rig in Unity world space (12 unknowns from ~60 bone heads).
    static Matrix4x4 FitRig(JObject src, Dictionary<string, Transform> bones, out float rms)
    {
        var P = new List<Vector3>(); var Q = new List<Vector3>();
        foreach (var kv in src)
        {
            if (!bones.TryGetValue(kv.Key, out var t)) continue;
            var a = (JArray)kv.Value; P.Add(new Vector3((float)a[0], (float)a[1], (float)a[2])); Q.Add(t.position);
        }
        if (P.Count < 8) throw new Exception("rig fit: only " + P.Count + " matching bones");
        // solve (X^T X) w = X^T y for each output axis, X rows = [px py pz 1]
        var XtX = new double[4, 4]; var XtY = new double[4, 3];
        for (int i = 0; i < P.Count; i++)
        {
            double[] x = { P[i].x, P[i].y, P[i].z, 1 };
            for (int r = 0; r < 4; r++) { for (int c = 0; c < 4; c++) XtX[r, c] += x[r] * x[c]; XtY[r, 0] += x[r] * Q[i].x; XtY[r, 1] += x[r] * Q[i].y; XtY[r, 2] += x[r] * Q[i].z; }
        }
        var W = Solve(XtX, XtY);
        var M = Matrix4x4.identity;
        for (int axis = 0; axis < 3; axis++) { M[axis, 0] = (float)W[0, axis]; M[axis, 1] = (float)W[1, axis]; M[axis, 2] = (float)W[2, axis]; M[axis, 3] = (float)W[3, axis]; }
        double s = 0; for (int i = 0; i < P.Count; i++) s += (M.MultiplyPoint3x4(P[i]) - Q[i]).sqrMagnitude;
        rms = (float)Math.Sqrt(s / P.Count);
        return M;
    }

    static double[,] Solve(double[,] A, double[,] B)
    {
        int n = 4, m = 3; var a = (double[,])A.Clone(); var b = (double[,])B.Clone();
        for (int c = 0; c < n; c++)
        {
            int piv = c; for (int r = c + 1; r < n; r++) if (Math.Abs(a[r, c]) > Math.Abs(a[piv, c])) piv = r;
            for (int k = 0; k < n; k++) { var t = a[c, k]; a[c, k] = a[piv, k]; a[piv, k] = t; }
            for (int k = 0; k < m; k++) { var t = b[c, k]; b[c, k] = b[piv, k]; b[piv, k] = t; }
            for (int r = 0; r < n; r++)
            {
                if (r == c) continue; double f = a[r, c] / a[c, c];
                for (int k = 0; k < n; k++) a[r, k] -= f * a[c, k];
                for (int k = 0; k < m; k++) b[r, k] -= f * b[c, k];
            }
        }
        for (int r = 0; r < n; r++) for (int k = 0; k < m; k++) b[r, k] /= a[r, r];
        return b;
    }

    static Mesh BuildMesh(JObject g, Matrix4x4 fit, Dictionary<string, Transform> bones, out Transform[] used, out Transform rootBone, Transform smrParent)
    {
        var verts = ((JArray)g["verts"]).Select(v => fit.MultiplyPoint3x4(new Vector3((float)v[0], (float)v[1], (float)v[2]))).ToList();
        var nfit = fit.inverse.transpose;
        var norms = ((JArray)g["normals"]).Select(v => nfit.MultiplyVector(new Vector3((float)v[0], (float)v[1], (float)v[2])).normalized).ToList();
        var uvs = ((JArray)g["uvs"]).Select(v => new Vector2((float)v[0], (float)v[1])).ToList();
        bool flip = fit.determinant < 0;
        // bones actually used
        var names = new List<string>(); var index = new Dictionary<string, int>();
        var bw = new BoneWeight[verts.Count];
        var wj = (JArray)g["weights"];
        for (int i = 0; i < verts.Count; i++)
        {
            var list = ((JArray)wj[i]).Select(e => ((string)e[0], (float)e[1])).Where(e => bones.ContainsKey(e.Item1)).OrderByDescending(e => e.Item2).Take(4).ToList();
            if (list.Count == 0) list.Add(("Hips", 1f));
            float s = list.Sum(e => e.Item2); if (s <= 0) s = 1;
            int Idx(string n) { if (!index.TryGetValue(n, out int k)) { k = names.Count; names.Add(n); index[n] = k; } return k; }
            var w = new BoneWeight();
            if (list.Count > 0) { w.boneIndex0 = Idx(list[0].Item1); w.weight0 = list[0].Item2 / s; }
            if (list.Count > 1) { w.boneIndex1 = Idx(list[1].Item1); w.weight1 = list[1].Item2 / s; }
            if (list.Count > 2) { w.boneIndex2 = Idx(list[2].Item1); w.weight2 = list[2].Item2 / s; }
            if (list.Count > 3) { w.boneIndex3 = Idx(list[3].Item1); w.weight3 = list[3].Item2 / s; }
            bw[i] = w;
        }
        if (!index.ContainsKey("Hips")) { index["Hips"] = names.Count; names.Add("Hips"); }
        used = names.Select(n => bones[n]).ToArray();
        rootBone = bones["Hips"];
        var mesh = new Mesh { indexFormat = verts.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
        // vertices are in world space = the SMR's space (it sits at the rig root, identity)
        var toLocal = smrParent.worldToLocalMatrix;
        mesh.SetVertices(verts.Select(v => toLocal.MultiplyPoint3x4(v)).ToList());
        mesh.SetNormals(norms.Select(n => toLocal.MultiplyVector(n).normalized).ToList());
        mesh.SetUVs(0, uvs);
        mesh.boneWeights = bw;
        var mats = ((JArray)g["materials"]).Count;
        var tris = (JArray)g["tris"]; var triMat = (JArray)g["triMat"];
        var sub = Enumerable.Range(0, mats).Select(_ => new List<int>()).ToArray();
        for (int i = 0; i < tris.Count; i++)
        {
            var t = (JArray)tris[i]; int mi = Mathf.Clamp((int)triMat[i], 0, mats - 1);
            if (flip) { sub[mi].Add((int)t[0]); sub[mi].Add((int)t[2]); sub[mi].Add((int)t[1]); }
            else { sub[mi].Add((int)t[0]); sub[mi].Add((int)t[1]); sub[mi].Add((int)t[2]); }
        }
        mesh.subMeshCount = mats;
        for (int i = 0; i < mats; i++) mesh.SetTriangles(sub[i], i);
        mesh.bindposes = used.Select(b => b.worldToLocalMatrix * smrParent.localToWorldMatrix).ToArray();
        mesh.RecalculateBounds(); mesh.RecalculateTangents();
        return mesh;
    }

    static Shader charShader;
    static Material[] BuildMaterials(JObject g, string who, string part, string dir)
    {
        if (charShader == null) charShader = Shader.Find("ThunderRoad/Lit-Dynamic") ?? Shader.Find("ThunderRoad/Lit") ?? Shader.Find("Universal Render Pipeline/Lit");
        var alb = AssetDatabase.LoadAssetAtPath<Texture2D>($"{dir}/Textures/{(string)g["albedo"]}");
        var nrm = AssetDatabase.LoadAssetAtPath<Texture2D>($"{dir}/Textures/{(string)g["normal"]}");
        var names = (JArray)g["materials"]; var rec = (JArray)g["recipes"];
        var mats = new Material[names.Count];
        for (int i = 0; i < names.Count; i++)
        {
            string path = $"{dir}/Materials/{who}_{part}_{(string)names[i]}.mat";
            var m = new Material(charShader) { name = Path.GetFileNameWithoutExtension(path) };
            foreach (var p in new[] { "_BaseMap", "_MainTex", "_AlbedoMap" }) if (m.HasProperty(p)) m.SetTexture(p, alb);
            foreach (var p in new[] { "_BumpMap", "_NormalMap" }) if (m.HasProperty(p)) m.SetTexture(p, nrm);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
            float rough = (float)rec[i]["rough"], metal = (float)rec[i]["metal"];
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 1f - rough);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
            m.EnableKeyword("_NORMALMAP");
            SaveAsset(m, path);
            mats[i] = AssetDatabase.LoadAssetAtPath<Material>(path);
        }
        return mats;
    }

    static Mesh StillMesh(Mesh skinned, string path)
    {
        var m = new Mesh { indexFormat = skinned.indexFormat };
        var v = skinned.vertices; var c = skinned.bounds.center;
        for (int i = 0; i < v.Length; i++) v[i] -= c;
        m.vertices = v; m.normals = skinned.normals; m.uv = skinned.uv; m.tangents = skinned.tangents;
        m.subMeshCount = skinned.subMeshCount;
        for (int i = 0; i < skinned.subMeshCount; i++) m.SetTriangles(skinned.GetTriangles(i), i);
        m.RecalculateBounds();
        SaveAsset(m, path);
        return m;
    }

    /// World item: the SDK's example helmet item, with our male/female meshes, colliders fitted, and our item id.
    static string MakeItemPrefab(string part, Built male, Built female, string dir)
    {
        const string src = "Assets/SDK/Examples/Characters/Items/ArmorItems_ProtoHelmet.prefab";
        string dst = $"{dir}/Items/Item_{Set}{part}.prefab";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(dst) != null) AssetDatabase.DeleteAsset(dst);
        if (!AssetDatabase.CopyAsset(src, dst)) throw new Exception("copy " + src);
        var root = PrefabUtility.LoadPrefabContents(dst);
        try
        {
            root.name = "Item_" + Set + part;
            var item = root.GetComponent<Item>();
            item.itemId = "Deadeye" + Set + part;
            var sw = root.GetComponents<MonoBehaviour>().FirstOrDefault(c => c != null && c.GetType().Name == "ClothingGenderSwitcher");
            var so = sw != null ? new SerializedObject(sw) : null;
            GameObject maleGo = so?.FindProperty("maleModel")?.objectReferenceValue as GameObject;
            GameObject femaleGo = so?.FindProperty("femaleModel")?.objectReferenceValue as GameObject;
            void Dress(GameObject go, Built b)
            {
                if (go == null) return;
                foreach (Transform ch in go.transform.Cast<Transform>().ToList()) UnityEngine.Object.DestroyImmediate(ch.gameObject);
                var smr = go.GetComponent<SkinnedMeshRenderer>(); if (smr != null) UnityEngine.Object.DestroyImmediate(smr);
                var mf = go.GetComponent<MeshFilter>() ?? go.AddComponent<MeshFilter>();
                var mr = go.GetComponent<MeshRenderer>() ?? go.AddComponent<MeshRenderer>();
                mf.sharedMesh = b.still; mr.sharedMaterials = b.mats;
                go.transform.localPosition = Vector3.zero; go.transform.localRotation = Quaternion.identity; go.transform.localScale = Vector3.one;
            }
            Dress(maleGo, male); Dress(femaleGo, female);
            // colliders: one box around the garment
            foreach (var bc in root.GetComponentsInChildren<BoxCollider>(true)) UnityEngine.Object.DestroyImmediate(bc.gameObject == root ? (UnityEngine.Object)bc : bc.gameObject);
            var colGo = new GameObject("Collider"); colGo.transform.SetParent(root.transform, false);
            var box = colGo.AddComponent<BoxCollider>(); var bnd = male.still.bounds;
            box.center = bnd.center; box.size = Vector3.Max(bnd.size, Vector3.one * 0.03f);
            foreach (var h in root.GetComponentsInChildren<Handle>(true)) h.transform.localPosition = bnd.center;
            PrefabUtility.SaveAsPrefabAsset(root, dst);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        return dst;
    }

    // ------------------------------------------------------------------ addressables + bundle build + export
    public static void BuildBundlesPublic(List<(string path, string address)> entries) => BuildBundles(entries);
    static void BuildBundles(List<(string path, string address)> entries)
    {
        var settings = AddressableAssetSettingsDefaultObject.Settings;
        if (settings == null) throw new Exception("Addressables settings missing");
        settings.AddLabel("Windows"); settings.AddLabel("Android");
        var group = settings.FindGroup("Deadeye") ?? settings.CreateGroup("Deadeye", false, false, true, null, typeof(BundledAssetGroupSchema), typeof(ContentUpdateGroupSchema));
        if (group.GetSchema<ThunderRoadAAGroupSchema>() == null) group.AddSchema<ThunderRoadAAGroupSchema>();
        foreach (var e in group.entries.ToList()) group.RemoveAssetEntry(e);
        foreach (var (path, address) in entries)
        {
            var guid = AssetDatabase.AssetPathToGUID(path);
            if (string.IsNullOrEmpty(guid)) { Status("not an asset: " + path); continue; }
            var en = settings.CreateOrMoveEntry(guid, group, false, false);
            en.address = address; en.SetLabel("Windows", true, true); en.SetLabel("Android", true, true);
        }
        settings.SetDirty(AddressableAssetSettings.ModificationEvent.BatchModification, null, true, true);
        string bgPath = $"{Root}/{Folder}.asset";
        var bg = AssetDatabase.LoadAssetAtPath<AssetBundleGroup>(bgPath);
        if (bg == null) { bg = ScriptableObject.CreateInstance<AssetBundleGroup>(); AssetDatabase.CreateAsset(bg, bgPath); }
        bg.folderName = Folder; bg.isDefault = false; bg.addressableAssetGroups = new List<AddressableAssetGroup> { group };
        bg.modAuthor = "Deadeye"; bg.modVersion = "1.0"; bg.modDescription = "Deadeye gunslinger outfits and the western town.";
        EditorUtility.SetDirty(bg); AssetDatabase.SaveAssets();
        AssetBundleBuilder.exportFolderName = Folder;
        Status("building bundles");
        if (!AssetBundleBuilder.Build(bg, false)) throw new Exception("AssetBundleBuilder.Build returned false");
        if (Directory.Exists(ExportDir)) Directory.Delete(ExportDir, true);
        Directory.CreateDirectory(ExportDir);
        AssetBundleBuilder.CopyDirectory(Path.Combine(Directory.GetCurrentDirectory(), AssetBundleBuilder.assetsLocalPath), ExportDir);
        Status("exported to " + ExportDir + " : " + string.Join(", ", Directory.GetFiles(ExportDir, "*", SearchOption.AllDirectories).Select(Path.GetFileName)));
    }
}
