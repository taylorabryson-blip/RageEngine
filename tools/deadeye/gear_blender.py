# Deadeye 0.34 - the Natives' gear, fitted onto the game's own bodies (BasSDK HumanMale / HumanFemale) and written as skinned
# garments the mod puts on at runtime (no Unity build needed - see src/Deadeye/Gear.cs):
#   Shaman    - the user's deer skull worn as a headdress, three strands of beads with bone pendants, brass bangles on both wrists,
#               the user's ceremonial pipe on his belt
#   War Chief - the user's eagle feather warbonnet
#   Frontier  - the user's cowboy hat and boots (already fitted by armor_blender.py: its *_cowboy.json is picked up here)
# Every garment is in ARMATURE space (Y up, +Z forward, +X = the body's left) with skin weights by bone name, like armor_blender.
# Output: <out>/<Who>_<garment>.deg (binary, read by Gear.cs), textures, and front/side renders of each body wearing them.
# Run:  python gear_blender.py <sdk_characters_sources_dir> <gear_src_dir> <armor_out_dir> <out_dir>
import bpy, bmesh, os, sys, json, math, struct, random
from mathutils import Vector, Matrix
from mathutils.kdtree import KDTree

SRC, GSRC, ARMOR, OUT = sys.argv[-4], sys.argv[-3], sys.argv[-2], sys.argv[-1]
os.makedirs(OUT, exist_ok=True)
LOG = open(os.path.join(OUT, "gear_log.txt"), "w")
def log(*a): print(*a); LOG.write(" ".join(str(x) for x in a) + "\n"); LOG.flush()
random.seed(7)

# ------------------------------------------------------------------ the body, in armature space
def load_body(who):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=os.path.join(SRC, f"{who}_Complete_Model.fbx"))
    arm = next(o for o in bpy.context.scene.objects if o.type == "ARMATURE")
    inv = arm.matrix_world.inverted()
    parts = {o.name: o for o in bpy.context.scene.objects if o.type == "MESH"}
    lod0 = {n: o for n, o in parts.items() if "LOD0" in n} or parts
    bones = {b.name: Vector(b.head_local) for b in arm.data.bones}
    tails = {b.name: Vector(b.tail_local) for b in arm.data.bones}
    return arm, inv, lod0, bones, tails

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

def weights_from_body(P, kd, bodyW, k=6, only=None):
    out = []
    for p in P:
        acc = {}
        for co, i, d in kd.find_n(p, k):
            wgt = 1.0 / max(d, 1e-4)
            for b, w in bodyW[i].items():
                if only and b not in only: continue
                acc[b] = acc.get(b, 0) + w * wgt
        s = sum(acc.values()) or 1
        ws = sorted(((b, w / s) for b, w in acc.items() if w / s > 0.02), key=lambda x: -x[1])[:4]
        t = sum(w for _, w in ws) or 1
        out.append([(b, w / t) for b, w in ws] or [("Hips", 1.0)])
    return out

def normals(P, T):
    N = [Vector() for _ in P]
    for a, b, c in T:
        n = (P[b] - P[a]).cross(P[c] - P[a]); N[a] += n; N[b] += n; N[c] += n
    return [n.normalized() if n.length > 1e-9 else Vector((0, 1, 0)) for n in N]

def bbox(P):
    return (Vector((min(p.x for p in P), min(p.y for p in P), min(p.z for p in P))),
            Vector((max(p.x for p in P), max(p.y for p in P), max(p.z for p in P))))

# ------------------------------------------------------------------ the user's scans, read as they are (no axis guessing by an importer)
def read_obj(path, drop_mtl=()):
    V, VT, P, UV, T = [], [], [], [], []; mtl = None
    for line in open(path):
        if line.startswith("v "): V.append([float(x) for x in line.split()[1:4]])
        elif line.startswith("vt "): VT.append([float(x) for x in line.split()[1:3]])
        elif line.startswith("usemtl"): mtl = line.split()[1].strip()
        elif line.startswith("f ") and mtl not in drop_mtl:
            idx = [w.split("/") for w in line.split()[1:]]
            for k in range(1, len(idx) - 1):
                tri = []
                for w in (idx[0], idx[k], idx[k + 1]):
                    P.append(Vector(V[int(w[0]) - 1])); UV.append(tuple(VT[int(w[1]) - 1]) if len(w) > 1 and w[1] else (0.0, 0.0)); tri.append(len(P) - 1)
                T.append(tri)
    return P, UV, T

def compact(P, UV, T):
    """unique corners again (an OBJ corner list has every vertex three times over)"""
    key = {}; P2, UV2, T2 = [], [], []
    for t in T:
        tri = []
        for i in t:
            k = (round(P[i].x, 6), round(P[i].y, 6), round(P[i].z, 6), round(UV[i][0], 5), round(UV[i][1], 5))
            if k not in key: key[k] = len(P2); P2.append(P[i]); UV2.append(UV[i])
            tri.append(key[k])
        T2.append(tri)
    return P2, UV2, T2

def keep_tris(P, UV, T, keep):
    T = [t for t in T if keep([P[i] for i in t])]
    return compact(P, UV, T)

# ------------------------------------------------------------------ the head, measured on the body
class Head:
    def __init__(s, headV):
        s.top = max(v.y for v in headV)
        ring = [v for v in headV if abs(v.y - (s.top - 0.07)) < 0.01]
        s.cx = sum(v.x for v in ring) / len(ring); s.cz = (max(v.z for v in ring) + min(v.z for v in ring)) / 2
        s.w = max(v.x for v in ring) - min(v.x for v in ring); s.d = max(v.z for v in ring) - min(v.z for v in ring)
        s.front = max(v.z for v in ring); s.back = min(v.z for v in ring)
        brow = [v for v in headV if abs(v.y - (s.top - 0.085)) < 0.008]
        s.brow_front = max(v.z for v in brow) if brow else s.front
        log("head: top", round(s.top, 3), "skull", round(s.w, 3), "x", round(s.d, 3), "centre", round(s.cx, 3), round(s.cz, 3))

def place(P, R, s, at):
    return [R @ (p * s) + at for p in P]

def rot(axis, deg): return Matrix.Rotation(math.radians(deg), 3, axis)

# ------------------------------------------------------------------ the user's eagle feather warbonnet (a scan, on its museum stand)
def warbonnet(head):
    P, UV, T = read_obj(os.path.join(GSRC, "warbonnet.obj"), drop_mtl=("GeneratedMat1",))
    # the stand: the base plate and the rod up through the cap
    def keep(tri):
        c = sum(tri, Vector()) / 3
        if c.z < 45: return False
        if (Vector((c.x + 30, c.y, 0))).length < 26 and c.z < 650: return False
        return True
    P, UV, T = keep_tris(P, UV, T, keep)
    # raw: millimetres, Z up, the front (beaded browband) toward +Y  ->  armature: (-x, z, y)
    A = Matrix(((-1, 0, 0), (0, 0, 1), (0, 1, 0)))
    P = [A @ p * 0.001 for p in P]
    # where the head goes: measured off the scan - the beaded browband rides about 10 cm under the inside of the crown, and the
    # inside of the crown sits at (0.03, 0.80, 0.04) in these coordinates
    crown = Vector((0.03, 0.80, 0.04))
    s = min(max(head.w / 0.169, 0.92), 1.1)                    # sized for the body's own skull (the scan fits a real head)
    width = 0.0
    P = [(p - crown) * s for p in P]
    at = Vector((head.cx, head.top + 0.004, head.cz))
    P = [p + at for p in P]
    log("warbonnet: scale", round(s, 3), "band width", round(width, 3), "tris", len(T))
    return P, UV, T

# ------------------------------------------------------------------ the user's deer skull, worn as the shaman's headdress
def deer_skull(head):
    P, UV, T = read_obj(os.path.join(GSRC, "deer_skull.obj"))
    P, UV, T = compact(P, UV, T)
    # raw: millimetres, Z up, the snout toward -Y (antlers back)  ->  armature: (x, z, -y)
    A = Matrix(((1, 0, 0), (0, 0, 1), (0, -1, 0)))
    P = [A @ p * 0.001 for p in P]
    R = rot("X", 28)                                                  # snout tipped down over the brow, antlers swept up
    P = [R @ p * 1.05 for p in P]
    skull = [p for p in P if abs(p.x) < 0.05]                        # the skull itself, not the antlers
    snout = max(p.z for p in skull)
    # over the head: the part of the skull above the crown of the head, from just behind the brow back
    span = [p for p in skull if snout - 0.16 < p.z < snout - 0.05]
    low = min(p.y for p in span) if span else min(p.y for p in skull)
    at = Vector((head.cx, head.top - 0.042 - low, head.front + 0.045 - snout))   # sunk onto the crown, the cranium over the head
    P = [p + at for p in P]
    log("deer skull: tris", len(T))
    return P, UV, T

# ------------------------------------------------------------------ the user's ceremonial pipe, at the left hip
def pipe(bodyV, bodyW, bones):
    P, UV, T = read_obj(os.path.join(GSRC, "pipe.obj"))
    P, UV, T = compact(P, UV, T)
    # raw: about 2 units long along Z (bowl at +Z), bowl opening toward +Y; real ones are ~45 cm
    s = 0.22
    hip = bones.get("Hips", Vector((0, 1.0, 0)))
    hipV = [v for v, w in zip(bodyV, bodyW) if (w.get("Hips", 0) + w.get("LeftUpLeg", 0)) > 0.5 and v.x > 0.06 and abs(v.y - (hip.y - 0.02)) < 0.04]
    side = max(v.x for v in hipV) if hipV else hip.x + 0.17
    R = rot("Y", -8) @ rot("Z", 32) @ rot("X", 90)                    # bowl up and forward, stem down the thigh
    P = [R @ (p * s) for p in P]
    mn, mx = bbox(P)
    at = Vector((side + 0.025 - mn.x, hip.y - 0.02, hip.z + 0.03))
    P = [p + at - Vector(((mn.x + mx.x) / 2 - mn.x, (mn.y + mx.y) / 2, (mn.z + mx.z) / 2)) for p in P]
    log("pipe: side", round(side, 3), "tris", len(T))
    return P, UV, T

# ------------------------------------------------------------------ beads: three strands around the neck, down over the chest
PALETTE = [(0.86, 0.82, 0.70), (0.13, 0.55, 0.55), (0.62, 0.12, 0.08), (0.08, 0.07, 0.06), (0.70, 0.52, 0.22), (0.92, 0.90, 0.84), (0.35, 0.22, 0.12), (0.20, 0.32, 0.55)]
def palette_png(path):
    import numpy as np
    from PIL import Image
    a = np.zeros((64, 64, 3), np.uint8)
    for i, c in enumerate(PALETTE): a[:, i * 8:(i + 1) * 8] = [int(x * 255) for x in c]
    Image.fromarray(a).save(path)
def cell_uv(i): return ((i * 8 + 4) / 64.0, 0.5)

def sphere(c, r, col, P, UV, T, seg=6, ring=4, stretch=None):
    base = len(P); uv = cell_uv(col)
    for j in range(ring + 1):
        th = math.pi * j / ring
        for k in range(seg):
            ph = 2 * math.pi * k / seg
            d = Vector((math.sin(th) * math.cos(ph), math.cos(th), math.sin(th) * math.sin(ph)))
            if stretch is not None: d = Vector((d.x, d.y * stretch, d.z))
            P.append(c + d * r); UV.append(uv)
    for j in range(ring):
        for k in range(seg):
            a = base + j * seg + k; b = base + j * seg + (k + 1) % seg; c2 = a + seg; d2 = b + seg
            T.append([a, c2, b]); T.append([b, c2, d2])

def tooth(c, down, length, col, P, UV, T):
    """a bone/claw pendant: a thin curved cone hanging from the strand"""
    base = len(P); uv = cell_uv(col); seg = 5; rings = 4
    side = down.cross(Vector((1, 0, 0))).normalized() if abs(down.x) < 0.9 else Vector((0, 0, 1))
    for j in range(rings + 1):
        t = j / rings; r = 0.0045 * (1 - t) + 0.0005
        ctr = c + down * (length * t) + Vector((0, 0, 0.006 * t * t))
        for k in range(seg):
            a = 2 * math.pi * k / seg
            P.append(ctr + (Vector((math.cos(a), 0, math.sin(a)))) * r); UV.append(uv)
    for j in range(rings):
        for k in range(seg):
            a = base + j * seg + k; b = base + j * seg + (k + 1) % seg
            T.append([a, a + seg, b]); T.append([b, a + seg, b + seg])

def necklaces(kd, bodyV):
    P, UV, T = [], [], []
    def surface(x, y, z_hint):
        """the front of the body at (x, y): the farthest-forward skin near there, plus a bead's clearance"""
        best = None
        for co, i, d in kd.find_range(Vector((x, y, z_hint + 0.05)), 0.22):
            if abs(co.x - x) < 0.025 and abs(co.y - y) < 0.025 and (best is None or co.z > best): best = co.z
        return (best if best is not None else z_hint) + 0.010
    neck = [v for v in bodyV]
    strands = [(0.13, 0.135, 0.006, [0, 3, 0, 1, 0, 3]), (0.22, 0.13, 0.007, [5, 2, 5, 4, 5]), (0.31, 0.125, 0.0075, [3, 0, 1, 0, 3, 6])]
    for si, (drop, half, rad, pattern) in enumerate(strands):
        y0 = NECK_Y; zb = NECK_Z
        pts = []
        n = 70 + si * 14
        for k in range(n + 1):
            t = k / n; a = math.pi * (t * 2 - 1)                      # -pi..pi, front at 0
            x = math.sin(a) * half
            front = math.cos(a)                                        # 1 at the front, -1 at the back
            y = y0 - max(0.0, front) ** 1.6 * drop
            z = zb + front * NECK_R
            if front > 0.15: z = max(z, surface(x, y, z))
            pts.append(Vector((x, y, z)))
        # beads every ~1.6 radii along the strand
        acc = 0.0; last = pts[0]; bead = 0
        for p in pts[1:]:
            acc += (p - last).length; last = p
            if acc < rad * 1.7: continue
            acc = 0.0; col = pattern[bead % len(pattern)]; bead += 1
            sphere(p, rad, col, P, UV, T, stretch=1.25 if si == 1 else None)
            if si == 2 and bead % 5 == 0 and p.z > NECK_Z + 0.02: tooth(p, Vector((0, -1, 0.15)).normalized(), 0.04, 5, P, UV, T)
    log("necklaces: tris", len(T))
    return P, UV, T

def bangles(bones, tails):
    P, UV, T = [], [], []
    for side in ("Left", "Right"):
        fa = next((n for n in bones if n.startswith(side) and "ForeArm" in n and "Twist" not in n), None)
        hand = next((n for n in bones if n == side + "Hand"), None)
        if not fa or not hand: log("bangles: no forearm/hand bone for", side); continue
        a, b = bones[fa], bones[hand]; axis = (b - a).normalized()
        u = axis.cross(Vector((0, 1, 0))).normalized(); v = axis.cross(u).normalized()
        for i in range(7):
            c = b - axis * (0.025 + i * 0.011)
            r = 0.034 + 0.004 * (i / 6.0)
            base = len(P); seg = 18; tube = 4; tr = 0.0018
            col = 4 if i % 3 else 5
            for k in range(seg):
                ang = 2 * math.pi * k / seg; rim = (u * math.cos(ang) + v * math.sin(ang))
                for j in range(tube):
                    bj = 2 * math.pi * j / tube
                    P.append(c + rim * (r + tr * math.cos(bj)) + axis * (tr * math.sin(bj))); UV.append(cell_uv(col))
            for k in range(seg):
                for j in range(tube):
                    p0 = base + k * tube + j; p1 = base + ((k + 1) % seg) * tube + j; p2 = base + k * tube + (j + 1) % tube; p3 = base + ((k + 1) % seg) * tube + (j + 1) % tube
                    T.append([p0, p1, p2]); T.append([p2, p1, p3])
    log("bangles: tris", len(T))
    return P, UV, T

# ------------------------------------------------------------------ writing a garment (binary, read by Gear.cs)
REFS = ("Head", "Neck", "Hips", "LeftFoot", "RightFoot", "LeftToe", "RightToe", "LeftToeBase", "RightToeBase", "LeftLeg", "RightLeg", "LeftHand", "RightHand", "LeftArm", "RightArm", "Spine", "Spine1", "Spine2")
def write_deg(path, P, N, UV, T, W, bones, albedo, normal, rough, metal, cutout=False):
    names = []
    for ws in W:
        for b, _ in ws:
            if b not in names: names.append(b)
    refs = [(n, bones[n]) for n in REFS if n in bones]
    def s(x): b = x.encode("utf-8"); return struct.pack("<i", len(b)) + b
    with open(path, "wb") as f:
        f.write(b"DEG1")
        f.write(struct.pack("<i", len(refs)))
        for n, p in refs: f.write(s(n) + struct.pack("<3f", p.x, p.y, p.z))
        f.write(struct.pack("<i", len(names)))
        for n in names: f.write(s(n))
        f.write(s(albedo) + s(normal or "") + struct.pack("<2fi", rough, metal, 1 if cutout else 0))
        f.write(struct.pack("<2i", len(P), len(T)))
        for p in P: f.write(struct.pack("<3f", p.x, p.y, p.z))
        for n in N: f.write(struct.pack("<3f", n.x, n.y, n.z))
        for u in UV: f.write(struct.pack("<2f", u[0], u[1]))
        for ws in W:
            ws = list(ws)[:4] + [(names[0], 0.0)] * (4 - len(ws))
            f.write(struct.pack("<4B", *[names.index(b) for b, _ in ws]) + struct.pack("<4f", *[w for _, w in ws]))
        for t in T: f.write(struct.pack("<3i", *t))
    log("wrote", os.path.basename(path), len(P), "verts", len(T), "tris", "bones", names)

def rigid(P, bone): return [[(bone, 1.0)] for _ in P]

# ------------------------------------------------------------------ per body
palette_png(os.path.join(OUT, "DE_Gear_Beads.png"))
for who in ("HumanMale", "HumanFemale"):
    try:
        arm, inv, lod0, bones, tails = load_body(who)
        uni = find(lod0, "UnifiedMesh", "Body") or next(iter(lod0.values()))
        BV, BW = mesh_data(uni, inv)
        kd = KDTree(len(BV))
        for i, p in enumerate(BV): kd.insert(p, i)
        kd.balance()
        head = Head([v for v, w in zip(BV, BW) if w.get("Head", 0) > 0.6])
        neckV = [v for v, w in zip(BV, BW) if w.get("Neck", 0) > 0.5]
        global NECK_Y, NECK_Z, NECK_R
        nmn, nmx = bbox(neckV)
        NECK_Y = nmn.y + 0.01; NECK_Z = (nmn.z + nmx.z) / 2; NECK_R = (nmx.z - nmn.z) / 2 + 0.008
        log(who, "neck base", round(NECK_Y, 3), "z", round(NECK_Z, 3), "r", round(NECK_R, 3), "bones", sorted(bones)[:60])
        made = {}
        # war chief: the warbonnet, on the head
        P, UV, T = warbonnet(head); made["Warbonnet"] = (P, UV, T, rigid(P, "Head"), "DE_Gear_Warbonnet.png", "", 0.85, 0.0)
        # shaman: skull headdress (head), beads (neck and chest), bangles (forearms), pipe (hip)
        P, UV, T = deer_skull(head); made["DeerSkull"] = (P, UV, T, rigid(P, "Head"), "DE_Gear_DeerSkull.png", "", 0.75, 0.0)
        P, UV, T = necklaces(kd, BV); made["Beads"] = (P, UV, T, weights_from_body(P, kd, BW, only=("Neck", "Spine2", "Spine1", "Spine", "Chest", "UpperChest", "LeftShoulder", "RightShoulder")), "DE_Gear_Beads.png", "", 0.45, 0.0)
        P, UV, T = bangles(bones, tails); made["Bangles"] = (P, UV, T, weights_from_body(P, kd, BW), "DE_Gear_Beads.png", "", 0.3, 0.85)
        P, UV, T = pipe(BV, BW, bones); made["Pipe"] = (P, UV, T, weights_from_body(P, kd, BW, only=("Hips", "LeftUpLeg", "Spine")), "DE_Gear_Pipe.png", "DE_Gear_Pipe_normal.png", 0.7, 0.0)
        # the Frontier: the user's cowboy hat and boots, from armor_blender
        cj = os.path.join(ARMOR, f"{who}_cowboy.json")
        if os.path.exists(cj):
            d = json.load(open(cj))
            for g in d["garments"]:
                gp = [Vector(v) for v in g["verts"]]; guv = [tuple(u) for u in g["uvs"]]; gw = [[(b, w) for b, w in ws] for ws in g["weights"]]
                nm = "CowboyHat" if g["name"] == "Head" else "CowboyBoots"
                made[nm] = (gp, guv, g["tris"], gw, "DE_Gear_" + nm + ".png", "DE_Gear_" + nm + "_normal.png", g["recipes"][0]["rough"], g["recipes"][0]["metal"])
        for nm, (P, UV, T, W, alb, nor, r, m) in made.items():
            write_deg(os.path.join(OUT, f"{who}_{nm}.deg"), P, normals(P, T), UV, T, W, bones, alb, nor, r, m)
        # ---- a look at it all on the body
        tex = {"Warbonnet": os.path.join(GSRC, "warbonnet.jpg"), "DeerSkull": os.path.join(GSRC, "deer_skull.jpg"), "Pipe": os.path.join(GSRC, "pipe.jpg"),
               "Beads": os.path.join(OUT, "DE_Gear_Beads.png"), "Bangles": os.path.join(OUT, "DE_Gear_Beads.png")}
        skin = bpy.data.materials.new("Skin"); skin.use_nodes = True; skin.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.42, 0.26, 0.17, 1)
        for o in list(bpy.context.scene.objects):
            if o.type == "MESH": o.data.materials.clear(); o.data.materials.append(skin); o.hide_render = "LOD0" not in o.name or "Hair" in o.name or "Beard" in o.name
        def add(name, P, UV, T, texp):
            me = bpy.data.meshes.new(name); me.from_pydata([arm.matrix_world @ p for p in P], [], T); me.update()
            lay = me.uv_layers.new(name="UV")
            for poly in me.polygons:
                for li in poly.loop_indices: lay.data[li].uv = UV[me.loops[li].vertex_index]
            o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o)
            m = bpy.data.materials.new(name); m.use_nodes = True; nt = m.node_tree
            if texp and os.path.exists(texp):
                im = nt.nodes.new("ShaderNodeTexImage"); im.image = bpy.data.images.load(texp); nt.links.new(im.outputs["Color"], nt.nodes["Principled BSDF"].inputs["Base Color"])
            me.materials.append(m); return o
        sc = bpy.context.scene
        cam = bpy.data.objects.new("C", bpy.data.cameras.new("C")); sc.collection.objects.link(cam); sc.camera = cam
        sun = bpy.data.objects.new("S", bpy.data.lights.new("S", "SUN")); sc.collection.objects.link(sun); sun.rotation_euler = (0.9, 0.2, 0.6); sun.data.energy = 4
        w = bpy.data.worlds.new("W"); sc.world = w; w.use_nodes = True; w.node_tree.nodes["Background"].inputs["Strength"].default_value = 0.7
        sc.render.engine = "CYCLES"; sc.cycles.device = "CPU"; sc.cycles.samples = 20; sc.cycles.use_denoising = False
        sc.render.resolution_x, sc.render.resolution_y = 800, 1000
        def shoot(tag, names, focus, d, span):
            objs = [add(n + tag, *made[n][:3], tex.get(n)) for n in names]
            c = arm.matrix_world @ focus
            ws = arm.matrix_world.to_scale().x                                        # the body may come in centimetres
            cam.location = c + d.normalized() * span * 2.2 * ws; cam.rotation_euler = (c - cam.location).to_track_quat("-Z", "Y").to_euler(); cam.data.lens = 50
            cam.data.clip_start = 0.01 * ws; cam.data.clip_end = 100 * ws
            sc.render.filepath = os.path.join(OUT, f"{who}_{tag}.png"); bpy.ops.render.render(write_still=True)
            for o in objs: bpy.data.objects.remove(o, do_unlink=True)
        H = Vector((head.cx, head.top - 0.1, head.cz))
        fw = arm.matrix_world.to_3x3() @ Vector((0, 0, 1)); sd = arm.matrix_world.to_3x3() @ Vector((1, 0, 0)); up = arm.matrix_world.to_3x3() @ Vector((0, 1, 0))
        shoot("shaman_front", ["DeerSkull", "Beads", "Bangles", "Pipe"], Vector((0, 1.35, 0)), fw * 1 + up * 0.1, 0.55)
        shoot("shaman_side", ["DeerSkull", "Beads", "Bangles", "Pipe"], Vector((0, 1.35, 0)), sd * 1 + fw * 0.4 + up * 0.1, 0.55)
        shoot("shaman_head", ["DeerSkull", "Beads"], H + Vector((0, 0.08, 0)), fw * 1 + sd * 0.7 + up * 0.2, 0.3)
        shoot("chief_front", ["Warbonnet"], H, fw * 1 + sd * 0.3 + up * 0.1, 0.45)
        shoot("chief_side", ["Warbonnet"], H - Vector((0, 0.2, 0)), sd * 1 - fw * 0.3 + up * 0.1, 0.5)
        if "CowboyHat" in made: shoot("frontier", ["CowboyHat", "CowboyBoots"], Vector((0, 1.05, 0)), fw * 1 + sd * 0.4, 1.25)
        log(who, "rendered")
    except Exception:
        import traceback; log(who, traceback.format_exc())
