# Deadeye cowboy armor: the user's cowboy hat and cowboy boots, fitted onto the game's own body (BasSDK HumanMale/HumanFemale
# _Complete_Model.fbx) and written out the way the Unity builder reads garments (DeadeyeBuilder): positions/normals/uvs/triangles in
# ARMATURE space (Y up, +Z forward, +X = the body's left), skin weights by bone name, and the rig's bone heads.
#   Hat   - sized to the head (brim a little wider than the skull, crown sitting on top), skinned 100% to Head.
#   Boots - sized to each foot (a little longer than the foot), sole on the ground, heel at the heel; skin weights taken from the
#           body under them (foot, toes, shin), so they bend with the ankle.
# Also renders each body wearing them (front and side) so the fit can be checked.
# Run (CI or by hand):  python armor_blender.py <sdk_characters_sources_dir> <out_dir>
import bpy, bmesh, os, sys, json, math
from mathutils import Vector, Matrix
from mathutils.kdtree import KDTree

HERE = os.path.dirname(os.path.abspath(__file__))
SRC, OUT = sys.argv[-2], sys.argv[-1]
os.makedirs(OUT, exist_ok=True)
LOG = open(os.path.join(OUT, "armor_log.txt"), "w")
def log(*a): print(*a); LOG.write(" ".join(str(x) for x in a) + "\n"); LOG.flush()

# ------------------------------------------------------------------ the body, in armature space
def load_body(who):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=os.path.join(SRC, f"{who}_Complete_Model.fbx"))
    arm = next(o for o in bpy.context.scene.objects if o.type == "ARMATURE")
    inv = arm.matrix_world.inverted()
    parts = {o.name: o for o in bpy.context.scene.objects if o.type == "MESH"}
    lod0 = {n: o for n, o in parts.items() if "LOD0" in n} or parts
    log(who, "meshes:", sorted(lod0)[:20])
    bones = {b.name: Vector(b.head_local) for b in arm.data.bones}
    return arm, inv, lod0, bones

def mesh_data(o, inv):
    M = inv @ o.matrix_world
    names = {g.index: g.name for g in o.vertex_groups}
    V = [M @ v.co for v in o.data.vertices]
    W = [{names[g.group]: g.weight for g in v.groups if g.weight > 0.001 and g.group in names} for v in o.data.vertices]
    return V, W

def find(lod0, *keys):
    for k in keys:
        for n, o in lod0.items():
            if k.lower() in n.lower(): return o
    return None

# ------------------------------------------------------------------ the user's models, as plain geometry
def load_model(path, kind):
    """returns verts (local, Y up), per-corner uvs, triangles - from an OBJ or FBX"""
    before = set(bpy.data.objects)
    if path.lower().endswith(".obj"): bpy.ops.wm.obj_import(filepath=path, forward_axis="NEGATIVE_Z", up_axis="Y")
    else: bpy.ops.import_scene.fbx(filepath=path)
    obs = [o for o in bpy.data.objects if o not in before and o.type == "MESH"]
    V, UV, T = [], [], []
    for o in obs:
        me = o.data; me.calc_loop_triangles(); uvl = me.uv_layers.active.data if me.uv_layers.active else None
        M = o.matrix_world
        for lt in me.loop_triangles:
            tri = []
            for li, vi in zip(lt.loops, lt.vertices):
                p = M @ me.vertices[vi].co                      # Blender world: Z up
                V.append(Vector((p.x, p.z, -p.y)))              # -> Y up, +Z forward
                UV.append(tuple(uvl[li].uv) if uvl else (0.0, 0.0)); tri.append(len(V) - 1)
            T.append(tri)
        bpy.data.objects.remove(o, do_unlink=True)
    log(kind, "triangles", len(T))
    return V, UV, T

def bbox(P):
    mn = Vector((min(p.x for p in P), min(p.y for p in P), min(p.z for p in P))); mx = Vector((max(p.x for p in P), max(p.y for p in P), max(p.z for p in P)))
    return mn, mx

# ------------------------------------------------------------------ fitting
def fit_hat(hatV, headV):
    top = max(v.y for v in headV)
    ring = [v for v in headV if abs(v.y - (top - 0.07)) < 0.01]               # the skull, a hand's width under the top
    cx = sum(v.x for v in ring) / len(ring); cz = sum(v.z for v in ring) / len(ring)
    skull_w = max(v.x for v in ring) - min(v.x for v in ring); skull_d = max(v.z for v in ring) - min(v.z for v in ring)
    mn, mx = bbox(hatV)
    # the brim's long axis goes front-to-back, like the head
    if (mx.x - mn.x) > (mx.z - mn.z) * 1.03: hatV = [Vector((-v.z, v.y, v.x)) for v in hatV]; mn, mx = bbox(hatV)
    # size: a cowboy brim spans about 2.3 skulls side to side; the brim sits about 10 cm under the top of the head
    s = skull_w * 2.3 / max(1e-4, mx.x - mn.x)
    out = []
    hc = Vector(((mn.x + mx.x) / 2, 0, (mn.z + mx.z) / 2))
    for v in hatV:
        p = (v - hc) * s
        out.append(Vector((cx + p.x, (top - 0.10) + (v.y - mn.y) * s, cz + p.z - 0.008)))
    log("hat scale", round(s, 3), "skull", round(skull_w, 3), round(skull_d, 3))
    return out

def fit_boot(bootV, footV, side, ankle=None, knee=None):
    """the boot follows the foot: turned the way the toes point (the game's feet splay out), its shaft leaning with the shin"""
    mn, mx = bbox(bootV)
    if (mx.x - mn.x) > (mx.z - mn.z): bootV = [Vector((-v.z, v.y, v.x)) for v in bootV]; mn, mx = bbox(bootV)
    shaft = [v for v in bootV if v.y > mn.y + 0.6 * (mx.y - mn.y)]
    sz = sum(v.z for v in shaft) / max(1, len(shaft))
    if sz > (mn.z + mx.z) / 2: bootV = [Vector((-v.x, v.y, -v.z)) for v in bootV]; mn, mx = bbox(bootV)
    # the foot's own direction: the long axis of its footprint, pointing forward (+Z)
    low = footV
    cx = sum(v.x for v in low) / len(low); cz = sum(v.z for v in low) / len(low)
    sxx = sum((v.x - cx) ** 2 for v in low); szz = sum((v.z - cz) ** 2 for v in low); sxz = sum((v.x - cx) * (v.z - cz) for v in low)
    ang = 0.5 * math.atan2(2 * sxz, szz - sxx)                                   # angle of the long axis, from +Z toward +X
    f = Vector((math.sin(ang), 0, math.cos(ang)))
    if f.z < 0: f = -f
    r = Vector((f.z, 0, -f.x))                                                   # the foot's own sideways
    proj = [(v - Vector((cx, 0, cz))).dot(f) for v in footV]
    foot_len = max(proj) - min(proj)
    s = foot_len * 1.12 / max(1e-4, mx.z - mn.z)
    # wide enough for the game's foot (its bare foot is hidden under the boot in game, but the boot must still cover it)
    side_ = [(v - Vector((cx, 0, cz))).dot(r) for v in footV]
    foot_w = max(side_) - min(side_); boot_w = (mx.x - mn.x) * s
    sw = max(1.0, foot_w * 1.08 / max(1e-4, boot_w)); mid = (max(side_) + min(side_)) / 2
    sole = min(v.y for v in footV) - 0.006
    heel = Vector((cx, 0, cz)) + f * (min(proj) - 0.014)
    # the shin's lean (the game's bind pose stands the legs apart): sheared in above the ankle
    lean = Vector((0, 0, 0)); ah = 0.09
    if ankle is not None and knee is not None and knee.y - ankle.y > 0.1:
        d = knee - ankle; lean = Vector((d.x / d.y, 0, d.z / d.y)); ah = ankle.y - sole
    out = []
    bc = (mn.x + mx.x) / 2
    for v in bootV:
        h = (v.y - mn.y) * s
        p = heel + r * ((v.x - bc) * s * sw + mid) + f * ((v.z - mn.z) * s)
        p.y = sole + h
        if h > ah: p += lean * (h - ah)
        out.append(p)
    log("boot", side, "scale", round(s, 3), "widen", round(sw, 2), "foot length", round(foot_len, 3), "turned", round(math.degrees(ang), 1), "lean", [round(c, 3) for c in lean])
    return out

def weights_from_body(P, bodyV, bodyW, k=6, only=None):
    kd = KDTree(len(bodyV))
    for i, p in enumerate(bodyV): kd.insert(p, i)
    kd.balance(); out = []
    for p in P:
        acc = {}
        for co, i, d in kd.find_n(p, k):
            wgt = 1.0 / max(d, 1e-4)
            for b, w in bodyW[i].items():
                if only and b not in only: continue
                acc[b] = acc.get(b, 0) + w * wgt
        s = sum(acc.values()) or 1
        ws = sorted(((b, w / s) for b, w in acc.items() if w / s > 0.01), key=lambda x: -x[1])[:4]
        t = sum(w for _, w in ws) or 1
        out.append([[b, round(w / t, 4)] for b, w in ws] or [["Hips", 1.0]])
    return out

def normals(P, T):
    N = [Vector() for _ in P]
    for a, b, c in T:
        n = (P[b] - P[a]).cross(P[c] - P[a]); N[a] += n; N[b] += n; N[c] += n
    return [n.normalized() if n.length > 1e-9 else Vector((0, 1, 0)) for n in N]

def garment(name, mat, albedo, normal, P, UV, T, W, rough, metal):
    N = normals(P, T)
    return {"name": name, "materials": [mat], "recipes": [{"rough": rough, "metal": metal}], "albedo": albedo, "normal": normal,
            "verts": [[round(c, 5) for c in p] for p in P], "normals": [[round(c, 4) for c in n] for n in N],
            "uvs": [[round(u, 5), round(v, 5)] for u, v in UV], "weights": W, "tris": T, "triMat": [0] * len(T)}

# ------------------------------------------------------------------ per body
hatV0, hatUV, hatT = load_model(os.path.join(HERE, "hat", "cowboy hat latest.obj"), "hat")
bootL0, bootLUV, bootLT = load_model(os.path.join(HERE, "boots", "out", "CowboyBoot_L.fbx"), "boot L")
bootR0, bootRUV, bootRT = load_model(os.path.join(HERE, "boots", "out", "CowboyBoot_R.fbx"), "boot R")
for who in ("HumanMale", "HumanFemale"):
    try:
        arm, inv, lod0, bones = load_body(who)
        uni = find(lod0, "UnifiedMesh", "Body") or next(iter(lod0.values()))
        BV, BW = mesh_data(uni, inv)
        headV = [v for v, w in zip(BV, BW) if w.get("Head", 0) > 0.6]
        def foot(side):                                                          # every foot and toe bone of that side, whatever the rig calls them
            names = [n for n in bones if n.startswith(side) and ("Foot" in n or "Toe" in n)]
            return [v for v, w in zip(BV, BW) if sum(w.get(n, 0) for n in names) > 0.6]
        log(who, "foot bones", [n for n in bones if "Foot" in n or "Toe" in n])
        hat = fit_hat(hatV0, headV)
        # left boot on the left foot (+X), right on the right
        for bn in ("Head", "LeftLeg", "LeftFoot", "LeftToe", "RightFoot", "RightToe"):
            if bn in bones: log(who, "bone", bn, [round(c, 3) for c in bones[bn]])
        fl = foot("Left"); mn_, mx_ = bbox(fl); log(who, "left foot verts", len(fl), [round(c, 3) for c in mn_], [round(c, 3) for c in mx_])
        bL = fit_boot(bootL0, foot("Left"), "Left", bones.get("LeftFoot"), bones.get("LeftLeg"))
        bR = fit_boot(bootR0, foot("Right"), "Right", bones.get("RightFoot"), bones.get("RightLeg"))
        mn_, mx_ = bbox(bL); log(who, "left boot placed", [round(c, 3) for c in mn_], [round(c, 3) for c in mx_])
        legs = tuple(n for n in bones if ("Foot" in n or "Toe" in n or n in ("LeftLeg", "RightLeg")))
        P = bL + bR; UV = bootLUV + bootRUV; T = bootLT + [[i + len(bL) for i in t] for t in bootRT]
        W = weights_from_body(P, BV, BW, only=legs)
        data = {"who": who, "bones": {n: list(v) for n, v in bones.items()}, "garments": [
            garment("Head", "hat", "CowboyHat_albedo.png", "CowboyHat_normal.png", hat, hatUV, hatT, [[["Head", 1.0]]] * len(hat), 0.7, 0.0),
            garment("Feet", "boots", "CowboyBoots_albedo.png", "CowboyBoots_normal.png", P, UV, T, W, 0.6, 0.0)]}
        open(os.path.join(OUT, f"{who}_cowboy.json"), "w").write(json.dumps(data))
        log(who, "written")
        # ---- a look at the fit: the body wearing them, front and side
        def add(name, P, T):                                                    # armature space -> world, for the look
            me = bpy.data.meshes.new(name); me.from_pydata([arm.matrix_world @ p for p in P], [], T); me.update()
            o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o)
            m = bpy.data.materials.new(name); m.use_nodes = True; m.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.32, 0.18, 0.08, 1); me.materials.append(m)
            return o
        ho = add("DE_Hat", hat, hatT); bo = add("DE_Boots", P, T)
        # the look the game gives: the armor's own textures, plain skin on the body, and the bare feet hidden under the boots
        # (the game hides them the same way: the boots copy the vanilla boots' occlusion)
        def textured(o, uv, tex):
            me = o.data; lay = me.uv_layers.new(name="UV")
            for poly in me.polygons:
                for li in poly.loop_indices: lay.data[li].uv = uv[me.loops[li].vertex_index]
            m = o.data.materials[0]; nt = m.node_tree; im = nt.nodes.new("ShaderNodeTexImage")
            try: im.image = bpy.data.images.load(os.path.join(HERE, tex)); nt.links.new(im.outputs["Color"], nt.nodes["Principled BSDF"].inputs["Base Color"])
            except Exception as e: log("texture", tex, e)
        try: textured(ho, hatUV, "hat/textures/cowboy_hat_cowboy_hat_BaseColor.png"); textured(bo, UV, "boots/textures/Boot_Albedo.png")
        except Exception as e: log("preview textures", e)
        skin = bpy.data.materials.new("Skin"); skin.use_nodes = True; skin.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.55, 0.38, 0.28, 1)
        import bmesh
        for o in list(bpy.context.scene.objects):
            if o.type != "MESH" or "LOD0" not in o.name: continue
            o.data.materials.clear(); o.data.materials.append(skin)
            gi = {g.index: g.name for g in o.vertex_groups}
            feetg = {i for i, n in gi.items() if ("Foot" in n or "Toe" in n)}
            bm = bmesh.new(); bm.from_mesh(o.data); dl = bm.verts.layers.deform.active
            if dl is None: bm.free(); continue
            gone = [v for v in bm.verts if sum(w for g, w in v[dl].items() if g in feetg) > 0.5]
            bmesh.ops.delete(bm, geom=gone, context="VERTS"); bm.to_mesh(o.data); bm.free()
        sc = bpy.context.scene
        cam = bpy.data.objects.new("C", bpy.data.cameras.new("C")); sc.collection.objects.link(cam); sc.camera = cam
        sun = bpy.data.objects.new("S", bpy.data.lights.new("S", "SUN")); sc.collection.objects.link(sun); sun.rotation_euler = (0.9, 0.2, 0.6); sun.data.energy = 4
        w = bpy.data.worlds.new("W"); sc.world = w; w.use_nodes = True; w.node_tree.nodes["Background"].inputs["Strength"].default_value = 0.6
        for o in sc.objects:                                                     # only the closest body (LOD0) and the armor show
            if o.type == "MESH": o.hide_render = not ("LOD0" in o.name or o.name.startswith("DE_"))
        pts = [o.matrix_world @ v.co for o in sc.objects if o.type == "MESH" and not o.hide_render for v in list(o.data.vertices)[::20]]
        mn = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts))); mx = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
        c = (mn + mx) / 2; hgt = mx.z - mn.z
        sc.render.engine = "CYCLES"; sc.cycles.device = "CPU"; sc.cycles.samples = 16; sc.cycles.use_denoising = False   # no GPU/EGL on the runner
        sc.render.resolution_x, sc.render.resolution_y = 700, 1000
        for tag, d in (("front", Vector((0, -1, 0))), ("side", Vector((1, 0, 0))), ("feet", Vector((0.7, -0.7, 0.25)))):
            if tag == "feet":                                                    # a close look at the boots
                fp = [o.matrix_world @ v.co for o in sc.objects if o.name == "DE_Boots" for v in o.data.vertices]
                c = sum(fp, Vector()) / len(fp); hgt = max(p.z for p in fp) - min(p.z for p in fp) + 0.2 * (mx.z - mn.z)
            cam.location = c + d * hgt * 1.6; cam.rotation_euler = (c - cam.location).to_track_quat("-Z", "Y").to_euler(); cam.data.lens = 50
            cam.data.clip_start = hgt * 0.01; cam.data.clip_end = hgt * 20                   # the body may come in centimetres
            sun.data.energy = 4
            sc.render.filepath = os.path.join(OUT, f"{who}_cowboy_{tag}.png"); bpy.ops.render.render(write_still=True)
        log(who, "rendered")
    except Exception:
        import traceback; log(who, traceback.format_exc())
