"""Turn garments pulled from a mod's asset bundle (extract.py: npz + json per skinned part) into Deadeye runtime garments (.deg).

The parts are already skinned to the game's Manikin rig; their bones are stored only as name hashes (Animator.StringToHash, a
CRC32), so the names are found by hashing the rig's bone names. A bone this game's rig may not have (face, fingers, extra spine)
is handed to the nearest bone it surely has. The rig's bone positions (from the bind poses) are written as the reference points
Gear.cs uses to place the garment on whatever body wears it. Heavy parts are thinned in Blender (collapse decimation keeps the
skin weights and UVs). A tint is baked into the texture.

Usage: python pack2deg.py spec.json   (see cowboy_spec.json)"""
import json, os, struct, sys, zlib
import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
TEXSRC = os.path.join(ROOT, "tools", "deadeye", "textures_src")
GEAR = os.path.join(ROOT, "mod", "Deadeye", "Gear")

# bones every Nomad body has (seen on the SDK's HumanMale/HumanFemale); anything else is moved to the nearest of these
SAFE = ["Hips", "Spine", "Spine1", "Neck", "Head", "LeftShoulder", "LeftArm", "LeftForeArm", "LeftForeArmTwist", "LeftHand",
        "RightShoulder", "RightArm", "RightForeArm", "RightForeArmTwist", "RightHand", "LeftUpLeg", "LeftLeg", "LeftFoot", "LeftToe",
        "LeftToeBase", "RightUpLeg", "RightLeg", "RightFoot", "RightToe", "RightToeBase"]
EXTRA = ["Spine2", "Spine3", "Chest", "UpperChest", "Jaw", "LeftEye", "RightEye", "HeadTop_End", "LeftArmTwist", "RightArmTwist",
         "LeftUpLegTwist", "RightUpLegTwist", "LeftLegTwist", "RightLegTwist"]
for s in ("Left", "Right"):
    for f in ("Thumb", "Index", "Middle", "Ring", "Pinky"):
        for i in range(5): EXTRA += [f"{s}Hand{f}{i}", f"{s}{f}{i}"]
REFS = ["Head", "Neck", "Hips", "LeftFoot", "RightFoot", "LeftToe", "RightToe", "LeftLeg", "RightLeg", "LeftHand", "RightHand",
        "LeftArm", "RightArm", "LeftForeArm", "RightForeArm", "Spine", "Spine1", "LeftUpLeg", "RightUpLeg", "LeftShoulder", "RightShoulder"]

def h(s):
    v = zlib.crc32(s.encode()) & 0xffffffff
    return v - (1 << 32) if v >= 1 << 31 else v
HASH = {h(n): n for n in SAFE + EXTRA}

def load(src, key):
    z = np.load(os.path.join(src, key + ".npz")); j = json.load(open(os.path.join(src, key + ".json")))
    return z, j

def bone_positions(BP):
    # extract.py stored each bind pose transposed (column-major read); the bone sits at the inverse's translation
    return np.array([np.linalg.inv(m.T)[:3, 3] for m in BP])

def resolve(hashes, pos):
    """Names for the part's bones: hashed names where known and safe, otherwise the nearest safe bone."""
    names = [HASH.get(x) for x in hashes]
    known = {n: i for i, n in enumerate(names) if n in SAFE}
    out = []
    for i, n in enumerate(names):
        if n in SAFE: out.append(n); continue
        if n in ("Jaw", "LeftEye", "RightEye", "HeadTop_End"): out.append("Head"); continue
        if n and n.startswith(("Left", "Right")) and "Hand" in n: out.append(n[:4] + "Hand" if n.startswith("Left") else "RightHand"); continue
        if n == "Spine2" or n in ("Spine3", "Chest", "UpperChest"): out.append("Spine1"); continue
        best, bd = "Hips", 1e9
        for kn, ki in known.items():
            d = np.linalg.norm(pos[i] - pos[ki])
            if d < bd: best, bd = kn, d
        out.append(best)
    return out, names

def decimate(V, UV, T, W, target):
    import bpy, bmesh
    bpy.ops.wm.read_factory_settings(use_empty=True)
    me = bpy.data.meshes.new("g"); me.from_pydata(V.tolist(), [], T.tolist()); me.update()
    uvl = me.uv_layers.new(name="uv")
    for poly in me.polygons:
        for li in poly.loop_indices: uvl.data[li].uv = UV[me.loops[li].vertex_index]
    ob = bpy.data.objects.new("g", me); bpy.context.scene.collection.objects.link(ob)
    groups = {}
    for vi, ws in enumerate(W):
        for b, w in ws:
            if w <= 0: continue
            g = groups.get(b) or ob.vertex_groups.new(name=b); groups[b] = g
            g.add([vi], w, "ADD")
    import bmesh as _bm
    bm = _bm.new(); bm.from_mesh(me); _bm.ops.remove_doubles(bm, verts=bm.verts, dist=0.0006); bm.to_mesh(me); bm.free(); me.update()
    m = ob.modifiers.new("d", "DECIMATE"); m.ratio = max(0.02, min(1.0, target / max(1, len(T)))); m.use_collapse_triangulate = True
    bpy.context.view_layer.objects.active = ob
    bpy.ops.object.modifier_apply(modifier="d")
    me = ob.data; me.calc_loop_triangles()
    # split by UV seams: one vertex per (position, uv)
    names = [g.name for g in ob.vertex_groups]
    P, U, Wo, Tri = [], [], [], []; key = {}
    uvd = me.uv_layers.active.data
    for lt in me.loop_triangles:
        tri = []
        for li in lt.loops:
            vi = me.loops[li].vertex_index; uv = tuple(np.round(uvd[li].uv, 5))
            k = (vi, uv)
            if k not in key:
                key[k] = len(P); v = me.vertices[vi]; P.append(tuple(v.co)); U.append(uv)
                Wo.append([(names[g.group], g.weight) for g in v.groups])
            tri.append(key[k])
        Tri.append(tri)
    return np.array(P, np.float32), np.array(U, np.float32), np.array(Tri, np.int32), Wo

def normals(V, T):
    """Smooth normals, shared across UV seams (vertices at the same spot get the same normal) so a push-out never splits a seam."""
    key = np.round(V / 0.0005).astype(np.int64); _, inv = np.unique(key, axis=0, return_inverse=True); inv = inv.ravel()
    f = np.cross(V[T[:, 1]] - V[T[:, 0]], V[T[:, 2]] - V[T[:, 0]])
    acc = np.zeros((inv.max() + 1, 3))
    for k in range(3): np.add.at(acc, inv[T[:, k]], f)
    n = acc[inv]; l = np.linalg.norm(n, axis=1, keepdims=True); l[l == 0] = 1
    return (n / l).astype(np.float32)
def _unused(V, T):
    n = np.zeros_like(V)
    f = np.cross(V[T[:, 1]] - V[T[:, 0]], V[T[:, 2]] - V[T[:, 0]])
    for k in range(3): np.add.at(n, T[:, k], f)
    l = np.linalg.norm(n, axis=1, keepdims=True); l[l == 0] = 1
    return n / l

def bake_tex(src, name, color, out, size=1024, keep_alpha=False):
    p = os.path.join(src, "tex_" + name + ".png")
    im = Image.open(p).convert("RGBA")
    if max(im.size) > size: im = im.resize((size, size) if im.size[0] == im.size[1] else (size, int(size * im.size[1] / im.size[0])), Image.LANCZOS)
    a = np.asarray(im).astype(np.float32)
    a[..., :3] *= np.array(color[:3], np.float32)
    if not keep_alpha: a[..., 3] = 255
    Image.fromarray(np.clip(a, 0, 255).astype(np.uint8)).save(os.path.join(TEXSRC, out + ".png"))
    return out + ".png"

def write_deg(path, P, N, UV, T, W, refs, albedo, normal, rough, metal, cutout, bind=None):
    names = []
    for ws in W:
        for b, _ in ws:
            if b not in names: names.append(b)
    if not names: names = ["Hips"]
    def s(x): b = x.encode("utf-8"); return struct.pack("<i", len(b)) + b
    with open(path, "wb") as f:
        f.write(b"DEG1"); f.write(struct.pack("<i", len(refs)))
        for n, p in refs: f.write(s(n) + struct.pack("<3f", *p))
        f.write(struct.pack("<i", len(names)))
        for n in names: f.write(s(n))
        f.write(s(albedo) + s(normal or "") + struct.pack("<2fi", rough, metal, 1 if cutout else 0))
        f.write(struct.pack("<2i", len(P), len(T)))
        f.write(np.asarray(P, "<f4").tobytes()); f.write(np.asarray(N, "<f4").tobytes()); f.write(np.asarray(UV, "<f4").tobytes())
        for ws in W:
            ws = sorted(ws, key=lambda x: -x[1])[:4]; tot = sum(w for _, w in ws) or 1.0
            ws = [(b, w / tot) for b, w in ws] + [(names[0], 0.0)] * (4 - len(ws))
            f.write(struct.pack("<4B", *[names.index(b) for b, _ in ws]) + struct.pack("<4f", *[w for _, w in ws]))
        f.write(np.asarray(T, "<i4").tobytes())
        if bind is not None:
            f.write(b"BIND" + struct.pack("<i", len(names)))
            for n in names: f.write(np.asarray(bind[n], "<f4").reshape(16).tobytes())
    print("wrote", os.path.basename(path), len(P), "verts", len(T), "tris, bones", names)

def run(spec):
    for g in spec["garments"]:
        src = g.get("src") or spec["src"]
        z, j = load(src, g["key"])
        sub = g.get("sub", 0)
        T = z[f"tri{sub}"]; V = z["V"]; UV = z["UV"]; BI = z["BI"]; BW = z["BW"]
        pos = bone_positions(z["BP"])
        names, raw = resolve(j["hashes"], pos)
        # weights by name (merging bones that collapsed onto the same safe bone)
        W = []
        for vi in range(len(V)):
            d = {}
            for k in range(4):
                w = float(BW[vi, k])
                if w > 0: n = names[BI[vi, k]]; d[n] = d.get(n, 0) + w
            W.append(list(d.items()))
        mat = j["mats"][min(sub, len(j["mats"]) - 1)]
        st = (mat.get("st") or {}).get("_BaseMap") or (mat.get("st") or {}).get("_MainTex")
        if st and g.get("tiling", True): UV = UV * np.array(st[:2], np.float32) + np.array(st[2:], np.float32)
        used = np.unique(T)                                   # only this submesh's vertices
        remap = -np.ones(len(V), np.int64); remap[used] = np.arange(len(used))
        V, UV, W, T = V[used], UV[used], [W[i] for i in used], remap[T]
        if g.get("target") and len(T) > g["target"]:
            V, UV, T, W = decimate(V, UV, T, W, g["target"])
        UV = UV.copy()
        N = normals(V, T)
        if g.get("lift"):
            up = pos[raw.index("Head")] - pos[raw.index("Hips")]; unit = np.linalg.norm(up) / 0.72
            V = V + (up / np.linalg.norm(up)) * g["lift"] * unit
        if g.get("push"):
            # push-out is given in metres; this part's own units come from its rig (hips to head is ~0.72 m on a Nomad body)
            unit = np.linalg.norm(pos[raw.index("Head")] - pos[raw.index("Hips")]) / 0.72
            V = V + N * g["push"] * unit; N = normals(V, T)
        # the garment's bind pose per (safe) bone name, for the bone-by-bone fit
        bind = {}
        Ms = [m.T for m in z["BP"]]
        for i, rn in enumerate(raw):
            if rn in SAFE and rn not in bind: bind[rn] = Ms[i]
        for i, nn in enumerate(names):
            if nn not in bind: bind[nn] = Ms[i]
        refs = []
        for r in REFS:
            if r in raw: refs.append((r, tuple(float(x) for x in pos[raw.index(r)])))
        mat = j["mats"][min(sub, len(j["mats"]) - 1)]
        alb = g["albedo_from"] if "albedo_from" in g else (mat["tex"].get("_BaseMap") or mat["tex"].get("_MainTex"))
        color = g.get("color") or mat["color"]
        if alb: albedo = bake_tex(src, alb, color, g["tex"], g.get("size", 1024), g.get("cutout", False))
        else:
            Image.new("RGBA", (8, 8), tuple(int(255 * c) for c in color[:3]) + (255,)).save(os.path.join(TEXSRC, g["tex"] + ".png")); albedo = g["tex"] + ".png"
        normal = None
        nm = mat["tex"].get("_BumpMap")
        if nm and g.get("normal", True):
            normal = g.get("normal_name") or ("DE_Gear_" + nm[:40].replace("-", "_") + "_normal")
            if not os.path.exists(os.path.join(TEXSRC, normal + ".png")):
                im = Image.open(os.path.join(src, "tex_" + nm + ".png")).convert("RGB")
                if max(im.size) > 1024: im = im.resize((1024, 1024), Image.LANCZOS)
                im.save(os.path.join(TEXSRC, normal + ".png"))
            normal += ".png"
        rough = g.get("rough", 0.75); metal = g.get("metal", 0.0)
        for who in g.get("bodies", ["HumanMale", "HumanFemale"]):
            write_deg(os.path.join(GEAR, f"{who}_{g['name']}.deg"), V, N, UV, T, W, refs, albedo, normal, rough, metal, g.get("cutout", False), bind if g.get("bind", True) else None)

if __name__ == "__main__":
    run(json.load(open(sys.argv[1])))
