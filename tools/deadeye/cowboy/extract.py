"""Pull the cowboy kit out of the Wild West Armor Pack's asset bundle (UnityPy): every skinned garment with its skin weights,
bone names, bind poses and material (texture + tint), saved as npz + png for cowboy_build.py."""
import UnityPy, numpy as np, os, sys, json, re
from UnityPy.helpers.MeshHelper import MeshHandler
B, OUT = sys.argv[1], sys.argv[2]
os.makedirs(OUT, exist_ok=True)
UnityPy.config.FALLBACK_UNITY_VERSION = "2021.3.38f1"
env = UnityPy.load(B)
def safe(s): return re.sub(r'[^A-Za-z0-9_.-]+', '_', s)
texdone = {}
def tex(pp):
    if not pp.path_id: return None
    try: t = pp.read()
    except Exception: return None
    n = safe(t.m_Name)
    if n not in texdone:
        try: t.image.convert("RGBA").save(os.path.join(OUT, "tex_" + n + ".png")); texdone[n] = 1
        except Exception as e: print("tex fail", n, e); return None
    return n
def mat(mp):
    m = mp.read(); d = {"name": m.m_Name, "tex": {}, "color": [1, 1, 1, 1], "floats": {}}
    for k, v in m.m_SavedProperties.m_TexEnvs:
        if k in ("_BaseMap", "_MainTex", "_BumpMap", "_MetallicGlossMap"):
            n = tex(v.m_Texture)
            if n: d["tex"][k] = n; d.setdefault("st", {})[k] = [v.m_Scale.x, v.m_Scale.y, v.m_Offset.x, v.m_Offset.y]
    for k, v in m.m_SavedProperties.m_Colors:
        if k in ("_BaseColor", "_Color"): d["color"] = [v.r, v.g, v.b, v.a]
    for k, v in m.m_SavedProperties.m_Floats:
        if k in ("_Smoothness", "_Glossiness", "_Metallic", "_Cutoff", "_AlphaClip"): d["floats"][k] = v
    return d
def tname(pp):
    try: return pp.read().m_GameObject.read().m_Name
    except Exception: return "?"
seen = {}
for o in env.objects:
    if o.type.name != "SkinnedMeshRenderer": continue
    r = o.read(); go = r.m_GameObject.read()
    t = go.m_Transform.read(); root = t
    while root.m_Father and root.m_Father.path_id: root = root.m_Father.read()
    item = root.m_GameObject.read().m_Name
    if not r.m_Mesh.path_id: continue
    m = r.m_Mesh.read()
    key = safe(item + "__" + go.m_Name)
    h = MeshHandler(m); h.process()
    V = np.array(h.m_Vertices, np.float32).reshape(-1, 3)
    N = np.array(h.m_Normals or [], np.float32).reshape(-1, 3)
    UV = np.array(h.m_UV0 or [], np.float32).reshape(-1, 2)
    BI = np.array(h.m_BoneIndices or [], np.int32).reshape(-1, 4)
    BW = np.array(h.m_BoneWeights or [], np.float32).reshape(-1, 4)
    tris = h.get_triangles()
    bp = np.array([[getattr(x, f"e{i}{j}") for j in range(4) for i in range(4)] for x in m.m_BindPose], np.float32).reshape(-1, 4, 4)
    bp = np.transpose(bp, (0, 1, 2))
    bones = [tname(b) for b in r.m_Bones]
    hashes = []
    for c in go.m_Component:
        co = c.component
        if co.type.name != "MonoBehaviour": continue
        try:
            tt = co.read_typetree()
            if "boneNameHashes" in tt: hashes = list(tt["boneNameHashes"]); root_hash = tt.get("rootBoneHash")
        except Exception: pass
    mats = [mat(mp) for mp in r.m_Materials if mp.path_id]
    subs = {f"tri{i}": np.array(s, np.int32).reshape(-1, 3) for i, s in enumerate(tris)}
    np.savez_compressed(os.path.join(OUT, key + ".npz"), V=V, N=N, UV=UV, BI=BI, BW=BW, BP=bp, **subs)
    json.dump({"item": item, "part": go.m_Name, "mesh": m.m_Name, "bones": bones, "hashes": hashes, "mats": mats, "subs": len(tris)}, open(os.path.join(OUT, key + ".json"), "w"), indent=1)
    print(key, len(V), [len(s) for s in tris], "bones", len(bones))
