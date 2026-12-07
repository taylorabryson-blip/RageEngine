# Deadeye cowboy / cowgirl outfits - built in Blender from the game's own body (BasSDK 1.4 HumanMale/HumanFemale_Complete_Model.fbx).
# Every garment is made in ARMATURE space (Y up, +Z forward, +X = the body's left) from the body pieces, so it fits and
# carries the game's own skin weights. Output per garment: <name>.json (positions, normals, uvs, triangles, bone weights by
# bone name, + the rig's bone heads so Unity can map it onto the SDK rig exactly) and renders for checking.
import bpy, bmesh, os, json, math, mathutils
from mathutils import Vector, Matrix
from mathutils.kdtree import KDTree

OUT = os.path.expanduser(r"~\Documents\NomadHumanBehaviorOverhaul\deadeye\outfits")
os.makedirs(OUT, exist_ok=True)
STAGE = os.environ.get("DE_STAGE", "shapes")

def log(*a):
    with open(os.path.join(OUT, "log.txt"), "a") as f: f.write(" ".join(str(x) for x in a) + "\n")

# ------------------------------------------------------------------ reading the body in armature space
class Body:
    def __init__(self, who):
        self.who = who
        self.sc = bpy.data.scenes["DE_" + who]
        self.arm = [o for o in self.sc.objects if o.type == "ARMATURE"][0]
        self.inv = self.arm.matrix_world.inverted()
        self.parts = {}
        for o in self.sc.objects:
            if o.type == "MESH" and "LOD0" in o.name:
                key = o.name.split("_LOD0")[0]
                self.parts[key] = o
        self.bones = {b.name: Vector(b.head_local) for b in self.arm.data.bones}

    def find(self, *keys):
        for k in keys:
            for n, o in self.parts.items():
                if n.lower() == k.lower(): return o
        for k in keys:
            for n, o in self.parts.items():
                if k.lower() in n.lower(): return o
        raise KeyError(keys)

    def mesh(self, *keys):
        """verts (arm space), normals, faces, uvs (per loop), weights (list of {bone: w})"""
        o = self.find(*keys)
        M = self.inv @ o.matrix_world
        N = M.to_3x3().inverted().transposed()
        flip = M.to_3x3().determinant() < 0
        me = o.data
        names = {g.index: g.name for g in o.vertex_groups}
        V = [M @ v.co for v in me.vertices]
        NN = [(N @ v.normal).normalized() for v in me.vertices]
        W = [{names[g.group]: g.weight for g in v.groups if g.weight > 0.001 and g.group in names} for v in me.vertices]
        uvl = me.uv_layers.active.data if me.uv_layers.active else None
        F, UV = [], []
        for p in me.polygons:
            idx = list(p.vertices); uv = [tuple(uvl[li].uv) for li in p.loop_indices] if uvl else [(0, 0)] * len(idx)
            if flip: idx.reverse(); uv.reverse()
            F.append(idx); UV.append(uv)
        return V, NN, F, UV, W

def fix_normals(src, ref):
    V, NN, F, UV, W = src
    RV, RN = ref[0], ref[1]
    kd = KDTree(len(RV))
    for i, p in enumerate(RV): kd.insert(p, i)
    kd.balance()
    score = 0.0
    step = max(1, len(V) // 300)
    for i in range(0, len(V), step):
        co, j, d = kd.find(V[i]); score += NN[i].dot(RN[j])
    if score < 0:
        NN = [-n for n in NN]
        log("flipped normals of a body piece")
    return V, NN, F, UV, W

class Surface:
    """the body as a surface to stay outside of"""
    def __init__(self, *srcs):
        self.P, self.N = [], []
        for s in srcs: self.P += s[0]; self.N += s[1]
        self.kd = KDTree(len(self.P))
        for i, p in enumerate(self.P): self.kd.insert(p, i)
        self.kd.balance()
    def push_out(self, co, gap):
        near = self.kd.find_n(co, 8)
        n = Vector()
        for c, i, d in near: n += self.N[i] / max(d, 1e-3)
        if n.length < 1e-6: return co
        n.normalize()
        c0, i0, d0 = near[0]
        h = (co - self.P[i0]).dot(n)
        if h < gap: co = co + n * (gap - h)
        return co

def wsum(w, *bones):
    return sum(w.get(b, 0.0) for b in bones)

# ------------------------------------------------------------------ a garment = a bmesh in armature space with weights
class Garment:
    def __init__(self, name, body):
        self.name = name; self.body = body
        self.bm = bmesh.new()
        self.dl = self.bm.verts.layers.deform.verify()
        self.uv = self.bm.loops.layers.uv.verify()
        self.mats = []                                 # material names, index = face.material_index
        self.groups = {}                               # bone name -> group index

    def g(self, bone):
        if bone not in self.groups: self.groups[bone] = len(self.groups)
        return self.groups[bone]

    def mat(self, m):
        if m not in self.mats: self.mats.append(m)
        return self.mats.index(m)

    def add_region(self, src, keep_face, offset, mat, push=None):
        """copy the faces of a body piece that pass keep_face(face_vertex_indices), pushed out along normals"""
        V, NN, F, UV, W = src
        remap = {}
        mi = self.mat(mat)
        out = []
        for fi, f in enumerate(F):
            if not keep_face(f, V, W): continue
            vs = []
            for i in f:
                if i not in remap:
                    d = offset(V[i], W[i]) if callable(offset) else offset
                    p = V[i] + NN[i] * d
                    if push: p = push(p, V[i], NN[i], W[i])
                    bv = self.bm.verts.new(p)
                    for b, w in W[i].items(): bv[self.dl][self.g(b)] = w
                    remap[i] = bv
                vs.append(remap[i])
            if len(set(vs)) < 3: continue
            try:
                face = self.bm.faces.new(vs)
            except ValueError:
                continue
            face.material_index = mi
            for loop, uv in zip(face.loops, UV[fi]): loop[self.uv].uv = uv
            out.append(face)
        return out, remap

    def cut(self, co, no):
        """slice the garment with a plane and remove everything on the +no side (a clean, straight edge)"""
        co = Vector(co); no = Vector(no).normalized()
        geom = list(self.bm.verts) + list(self.bm.edges) + list(self.bm.faces)
        bmesh.ops.bisect_plane(self.bm, geom=geom, dist=1e-6, plane_co=co, plane_no=no, clear_outer=False, clear_inner=False)
        kill = [f for f in self.bm.faces if (f.calc_center_median() - co).dot(no) > 1e-6]
        bmesh.ops.delete(self.bm, geom=kill, context="FACES")
        loose = [v for v in self.bm.verts if not v.link_faces]
        bmesh.ops.delete(self.bm, geom=loose, context="VERTS")

    def cut_where(self, co, no, pred):
        """like cut, but only removes faces that also pass pred(centre) - for cuts that stop somewhere"""
        co = Vector(co); no = Vector(no).normalized()
        geom = list(self.bm.verts) + list(self.bm.edges) + list(self.bm.faces)
        bmesh.ops.bisect_plane(self.bm, geom=geom, dist=1e-6, plane_co=co, plane_no=no)
        kill = [f for f in self.bm.faces if (f.calc_center_median() - co).dot(no) > 1e-6 and pred(f.calc_center_median())]
        bmesh.ops.delete(self.bm, geom=kill, context="FACES")
        loose = [v for v in self.bm.verts if not v.link_faces]
        bmesh.ops.delete(self.bm, geom=loose, context="VERTS")

    def relax(self, surf, gap, iters=6, factor=0.5, verts=None):
        """smooth away the anatomy under the cloth, then keep it just outside the body"""
        vs = [v for v in (verts or self.bm.verts) if v.is_valid and not v.is_boundary]
        allv = [v for v in (verts or self.bm.verts) if v.is_valid]
        rounds = 3
        for r in range(rounds):
            for _ in range(max(1, iters // rounds)):
                bmesh.ops.smooth_vert(self.bm, verts=vs, factor=factor, use_axis_x=True, use_axis_y=True, use_axis_z=True)
            for v in allv: v.co = surf.push_out(v.co, gap)

    def boundary_loops(self, faces=None):
        edges = [e for e in self.bm.edges if e.is_boundary and (faces is None or any(f in faces for f in e.link_faces))]
        loops, seen = [], set()
        adj = {}
        for e in edges:
            for v in e.verts: adj.setdefault(v, []).append(e)
        for e in edges:
            if e in seen: continue
            loop = []; stack = [e]
            while stack:
                x = stack.pop()
                if x in seen: continue
                seen.add(x); loop.append(x)
                for v in x.verts:
                    for y in adj[v]:
                        if y not in seen: stack.append(y)
            loops.append(loop)
        return loops

    def finish(self, smooth=True):
        bmesh.ops.remove_doubles(self.bm, verts=self.bm.verts, dist=0.0004)
        if self.bm.verts:
            xs = [v.co for v in self.bm.verts]
            log(self.body.who, self.name, "verts", len(xs), "faces", len(self.bm.faces), "min", [round(min(c[i] for c in xs), 3) for i in range(3)], "max", [round(max(c[i] for c in xs), 3) for i in range(3)])
        else:
            log(self.body.who, self.name, "EMPTY")
        bmesh.ops.recalc_face_normals(self.bm, faces=self.bm.faces)
        me = bpy.data.meshes.new("DE_" + self.name)
        self.bm.to_mesh(me); self.bm.free()
        for p in me.polygons: p.use_smooth = smooth
        ob = bpy.data.objects.new("DE_" + self.name, me)
        self.body.sc.collection.objects.link(ob)
        ob.parent = self.body.arm; ob.matrix_parent_inverse = Matrix.Identity(4); ob.matrix_basis = Matrix.Identity(4)
        for b, gi in sorted(self.groups.items(), key=lambda kv: kv[1]): ob.vertex_groups.new(name=b)
        mod = ob.modifiers.new("Armature", "ARMATURE"); mod.object = self.body.arm
        for m in self.mats:
            mat = bpy.data.materials.get("DE_" + m) or make_mat(m)
            me.materials.append(mat)
        return ob

COLORS = {
    "shirt": (0.78, 0.70, 0.56), "blouse": (0.82, 0.75, 0.62), "vest": (0.16, 0.09, 0.05), "corset": (0.18, 0.10, 0.06),
    "bandana": (0.45, 0.08, 0.06), "pants": (0.20, 0.13, 0.08), "chaps": (0.24, 0.14, 0.08), "belt": (0.22, 0.12, 0.06),
    "brass": (0.62, 0.45, 0.20), "holster": (0.30, 0.17, 0.08), "boots": (0.20, 0.11, 0.06), "hat": (0.26, 0.17, 0.10),
    "hatband": (0.12, 0.07, 0.04), "sole": (0.07, 0.04, 0.025), "button": (0.55, 0.42, 0.22), "lace": (0.35, 0.22, 0.10),
}

def make_mat(m):
    mat = bpy.data.materials.new("DE_" + m); mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    c = COLORS.get(m, (0.5, 0.5, 0.5))
    bsdf.inputs["Base Color"].default_value = (*c, 1)
    bsdf.inputs["Roughness"].default_value = 0.35 if m == "brass" else 0.75
    if m == "brass": bsdf.inputs["Metallic"].default_value = 0.9
    return mat

# ------------------------------------------------------------------ geometry helpers
def ring_section(V, y, band=0.012, xsel=lambda x: True):
    pts = [v for v in V if abs(v.y - y) < band and xsel(v.x)]
    if not pts: return None
    cx = sum(p.x for p in pts) / len(pts); cz = sum(p.z for p in pts) / len(pts)
    rx = max(abs(p.x - cx) for p in pts); rz = max(abs(p.z - cz) for p in pts)
    return cx, cz, rx, rz

def surface_kd(V, pred=lambda v: True):
    pts = [v for v in V if pred(v)]
    kd = KDTree(len(pts))
    for i, p in enumerate(pts): kd.insert(p, i)
    kd.balance()
    return kd, pts

def transfer_weights(gm, verts, body_src, k=4):
    """skin weights for new geometry: blend the k nearest body vertices"""
    V, NN, F, UV, W = body_src
    kd = KDTree(len(V))
    for i, p in enumerate(V): kd.insert(p, i)
    kd.balance()
    for bv in verts:
        acc = {}
        tot = 0.0
        for co, i, d in kd.find_n(bv.co, k):
            wgt = 1.0 / max(d, 1e-4)
            tot += wgt
            for b, w in W[i].items(): acc[b] = acc.get(b, 0) + w * wgt
        s = sum(acc.values()) or 1
        for b, w in acc.items():
            if w / s > 0.01: bv[gm.dl][gm.g(b)] = w / s

def rigid(gm, verts, bone):
    for bv in verts:
        for k in list(bv[gm.dl].keys()): del bv[gm.dl][k]
        bv[gm.dl][gm.g(bone)] = 1.0

def add_box(gm, centre, size, mat, rot=Matrix.Identity(3)):
    r = bmesh.ops.create_cube(gm.bm, size=1.0)
    vs = r["verts"]
    for v in vs: v.co = centre + rot @ Vector((v.co.x * size[0], v.co.y * size[1], v.co.z * size[2]))
    mi = gm.mat(mat)
    for f in {f for v in vs for f in v.link_faces}: f.material_index = mi
    return vs

def add_cyl(gm, centre, radius, depth, axis, mat, segs=12):
    r = bmesh.ops.create_cone(gm.bm, cap_ends=True, segments=segs, radius1=radius, radius2=radius, depth=depth)
    vs = r["verts"]
    rot = Vector((0, 0, 1)).rotation_difference(axis).to_matrix()
    for v in vs: v.co = centre + rot @ v.co
    mi = gm.mat(mat)
    for f in {f for v in vs for f in v.link_faces}: f.material_index = mi
    return vs

def extrude_loop(gm, edges, move):
    r = bmesh.ops.extrude_edge_only(gm.bm, edges=edges)
    nv = [e for e in r["geom"] if isinstance(e, bmesh.types.BMVert)]
    ne = [e for e in r["geom"] if isinstance(e, bmesh.types.BMEdge) and e.is_boundary]
    for v in nv: v.co = move(v.co)
    return nv, ne

def solidify(gm, faces, t):
    r = bmesh.ops.solidify(gm.bm, geom=faces, thickness=t)
    return r

# ------------------------------------------------------------------ the garments
def around(surf_pts, centre, y, band, a, spread=math.radians(7), side=None):
    """outermost radius of the body at angle a (from +Z towards +X) in a horizontal band"""
    best = 0.0
    for p in surf_pts:
        if abs(p.y - y) > band: continue
        if side is not None and (p.x > 0) != (side > 0): continue
        dx, dz = p.x - centre[0], p.z - centre[1]
        r = math.hypot(dx, dz)
        if r < 1e-4: continue
        ang = math.atan2(dx, dz)
        dd = abs((ang - a + math.pi) % (2 * math.pi) - math.pi)
        if dd < spread and r > best: best = r
    return best

def hug_ring(gm, pts, centre, y0, y1, gap, mat, segs=40, side=None, rows=2, thick=0.0):
    """a band hugging the body between heights y0..y1 (belts, straps, hat bands, neckerchiefs)"""
    R = []
    for k in range(rows):
        y = y0 + (y1 - y0) * k / (rows - 1)
        row = []
        for i in range(segs):
            a = 2 * math.pi * i / segs
            r = around(pts, centre, y, 0.02, a, side=side) or 0.05
            row.append((a, r))
        R.append((y, row))
    # make each row a little smoother (neighbour average) so the band doesn't follow every bump
    out = []
    mi = gm.mat(mat)
    layers = [(0.0,)] if thick <= 0 else [(0.0,), (thick,)]
    grid = []
    for (y, row) in R:
        rs = [r for _, r in row]
        sm = [(rs[i - 1] + 2 * rs[i] + rs[(i + 1) % segs]) / 4 for i in range(segs)]
        grid.append([gm.bm.verts.new(Vector((centre[0] + (sm[i] + gap) * math.sin(row[i][0]), y, centre[1] + (sm[i] + gap) * math.cos(row[i][0])))) for i in range(segs)])
    faces = []
    for k in range(rows - 1):
        for i in range(segs):
            f = gm.bm.faces.new([grid[k][i], grid[k][(i + 1) % segs], grid[k + 1][(i + 1) % segs], grid[k + 1][i]]); f.material_index = mi; faces.append(f)
    if thick > 0: bmesh.ops.solidify(gm.bm, geom=faces, thickness=thick)
    return [v for row in grid for v in row], faces

def build(who):
    B = Body(who)
    fem = who == "HumanFemale"
    uni = B.mesh("UnifiedMesh")
    chest = fix_normals(B.mesh("Chest"), uni); legs = fix_normals(B.mesh("Legs"), uni); feet = fix_normals(B.mesh("Feet"), uni)
    head = fix_normals(B.mesh("Head"), uni)
    body = Surface(uni)
    hand = B.bones["LeftHand"].x; fore = B.bones["LeftForeArm"].x; sh = B.bones["LeftArm"].x
    made = []
    HANDS = ("LeftHand", "RightHand")
    UP, FWD, LEFT = Vector((0, 1, 0)), Vector((0, 0, 1)), Vector((1, 0, 0))

    # ---- shirt / blouse: loose cloth, sleeves rolled to the forearm, stand collar
    sleeve_x = fore + (hand - fore) * (0.30 if not fem else 0.45)
    S = Garment("Shirt", B)
    S.add_region(chest, lambda f, V, W: all(abs(V[i].x) < sleeve_x + 0.05 and wsum(W[i], *HANDS) < 0.5 for i in f), 0.008, "blouse" if fem else "shirt")
    S.cut((sleeve_x, 0, 0), LEFT); S.cut((-sleeve_x, 0, 0), -LEFT)
    S.relax(body, 0.007 if not fem else 0.009, iters=5)
    if fem:   # puffed upper sleeves
        for v in S.bm.verts:
            ax = abs(v.co.x)
            if sh < ax < fore:
                t = math.sin(math.pi * (ax - sh) / (fore - sh))
                c = Vector((v.co.x, B.bones["LeftArm"].y, B.bones["LeftArm"].z))
                r = v.co - c; r.x = 0
                if r.length > 1e-4: v.co += r.normalized() * 0.012 * t
    for loop in S.boundary_loops():
        vs = {v for e in loop for v in e.verts}
        mx = sum(v.co.x for v in vs) / len(vs); my = sum(v.co.y for v in vs) / len(vs); mz = sum(v.co.z for v in vs) / len(vs)
        if abs(mx) > sleeve_x * 0.8:
            side = 1 if mx > 0 else -1
            def out(co, d): r = Vector((0, co.y - my, co.z - mz)); return co + (r.normalized() * d if r.length > 1e-5 else Vector())
            nv, ne = extrude_loop(S, loop, lambda co: out(co, 0.010 if not fem else 0.014))
            nv2, ne2 = extrude_loop(S, ne, lambda co: co - Vector((side * (0.045 if not fem else 0.03), 0, 0)))
            nv3, ne3 = extrude_loop(S, ne2, lambda co: out(co, -0.008 if not fem else -0.010))
            transfer_weights(S, nv + nv2 + nv3, chest)
        elif my > 1.58 and abs(mx) < 0.15:
            nv, ne = extrude_loop(S, loop, lambda co: co + Vector((0, 0.018, 0)) + Vector((co.x, 0, co.z - mz)).normalized() * 0.003)
            transfer_weights(S, nv, uni)
    made.append(S.finish())

    # ---- vest (him) / corset vest (her): clean V front, armholes, buttons
    Vt = Garment("Vest", B)
    top = 1.69 if not fem else 1.62
    bot = 1.13 if not fem else 1.19
    Vt.add_region(chest, lambda f, V, W: all(bot - 0.04 < V[i].y < top + 0.04 and abs(V[i].x) < sh + 0.02 for i in f), 0.016, "corset" if fem else "vest")
    Vt.relax(body, 0.017 if not fem else 0.014, iters=4)
    Vt.cut((0, top, 0), UP); Vt.cut((0, bot, 0), -UP)
    arm_x = sh - (0.035 if not fem else 0.05)
    Vt.cut((arm_x, 0, 0), LEFT); Vt.cut((-arm_x, 0, 0), -LEFT)
    # the front opening: a straight gap, opening into a V higher up
    gap0, vy, slope = (0.014, 1.36, 0.20) if not fem else (0.010, 1.50, 0.26)
    for side in (1, -1):
        pred = lambda c, side=side: c.z > 0.0 and c.x * side >= -1e-4
        Vt.cut_where((side * gap0, 0, 0), (-side, 0, 0), lambda c, side=side: c.z > 0.0 and c.y < vy + 0.002 and c.x * side >= -1e-4)
        n = Vector((-side, slope, 0)).normalized()
        Vt.cut_where((side * gap0, vy, 0), n, lambda c, side=side: c.z > 0.0 and c.y >= vy - 0.002 and c.x * side >= -1e-4)
    faces = list(Vt.bm.faces)
    solidify(Vt, faces, 0.004)
    edge_pts = [v for v in Vt.bm.verts if v.co.z > 0.03 and v.co.x > 0 and v.is_boundary]
    for y in ([1.19, 1.25, 1.31] if not fem else [1.25, 1.31, 1.37, 1.43]):
        if not edge_pts: break
        cand = min(edge_pts, key=lambda v: abs(v.co.y - y))
        vs = add_cyl(Vt, cand.co + Vector((0.012, 0, 0.004)), 0.0065, 0.004, FWD, "button", 10)
        transfer_weights(Vt, vs, chest)
    if fem:   # lacing down the back
        for k in range(6):
            y = bot + 0.04 + k * 0.06
            vs = add_box(Vt, Vector((0, y, -0.12)), (0.06, 0.006, 0.006), "lace")
            for v in vs: v.co = body.push_out(v.co, 0.02)
            transfer_weights(Vt, vs, chest)
    made.append(Vt.finish())

    # ---- bandana: knotted round the neck, a triangle lying on the chest
    Bd = Garment("Bandana", B)
    neck = B.bones["Neck"]
    y0 = neck.y - (0.065 if not fem else 0.06)
    ctr = (0.0, neck.z + 0.01)
    neck_pts = [p for p in uni[0] if abs(p.x) < 0.11 and abs(p.z - ctr[1]) < 0.13]
    ring, _ = hug_ring(Bd, neck_pts, ctr, y0, y0 + 0.032, 0.013, "bandana", segs=32, rows=3)
    front_pts = [p for p in uni[0] if p.z > 0.0 and abs(p.x) < 0.2 and p.y > y0 - 0.25 and p.y < y0 + 0.05]
    kd2 = KDTree(len(front_pts))
    for i, p in enumerate(front_pts): kd2.insert(Vector((p.x, p.y, 0)), i)
    kd2.balance()
    tip_y = y0 - (0.16 if not fem else 0.13)
    half = 0.085
    grid = []
    for r in range(8):
        t = r / 7.0
        row = []
        for c in range(9):
            sx = (c / 8.0 * 2 - 1) * half * (1 - t) ** 1.1
            y = y0 + 0.005 + (tip_y - y0) * t
            co, i, d = kd2.find(Vector((sx, y, 0)))
            z = front_pts[i].z + 0.016 + 0.004 * (1 - abs(c / 4.0 - 1))
            row.append(Bd.bm.verts.new(Vector((sx, y, z))))
        grid.append(row)
    mi = Bd.mat("bandana")
    flap = []
    for r in range(7):
        for c in range(8):
            f = Bd.bm.faces.new([grid[r][c], grid[r][c + 1], grid[r + 1][c + 1], grid[r + 1][c]]); f.material_index = mi; flap.append(f)
    solidify(Bd, flap, 0.0025)
    knot = add_box(Bd, Vector((0, y0 + 0.015, ctr[1] - 0.1)), (0.035, 0.03, 0.03), "bandana")
    for v in knot: v.co = body.push_out(v.co, 0.012)
    transfer_weights(Bd, list(Bd.bm.verts), uni)
    made.append(Bd.finish())

    # ---- pants: loose, boot-cut over the boots for him; for her tucked into tall boots
    P = Garment("Pants", B)
    cut_y = 0.11 if not fem else 0.34
    P.add_region(legs, lambda f, V, W: all(V[i].y > cut_y - 0.03 for i in f), 0.012, "pants")
    P.cut((0, cut_y, 0), -UP)
    P.relax(body, 0.012 if not fem else 0.009, iters=8)
    if not fem:
        for v in P.bm.verts:
            if v.co.y < 0.45:
                side = 1 if v.co.x > 0 else -1
                c = Vector((B.bones["LeftLeg"].x * side, v.co.y, B.bones["LeftLeg"].z))
                r = v.co - c; r.y = 0
                if r.length > 1e-4: v.co += r.normalized() * (0.45 - v.co.y) * 0.06
    made.append(P.finish())

    # ---- gun belt with a star buckle, holster on the right hip
    Bt = Garment("Belt", B)
    yb = 1.03 if not fem else 1.06
    hips = [p for i, p in enumerate(uni[0]) if 0.85 < p.y < 1.2 and abs(p.x) < 0.3 and wsum(uni[4][i], "LeftHand", "RightHand", "LeftForeArm", "RightForeArm") < 0.1]
    cx = 0.0; cz = sum(p.z for p in hips) / len(hips)
    bv, bf = hug_ring(Bt, hips, (cx, cz), yb - 0.024, yb + 0.024, 0.024, "belt", segs=40, rows=3, thick=0.007)
    front_r = around(hips, (cx, cz), yb, 0.02, 0.0)
    front = Vector((cx, yb, cz + front_r + 0.034))
    bv += add_box(Bt, front, (0.078, 0.060, 0.008), "brass")
    star = []
    for k in range(10):
        a = math.pi / 2 + k * math.pi / 5
        rr = 0.022 if k % 2 == 0 else 0.009
        star.append(Bt.bm.verts.new(front + Vector((rr * math.cos(a), rr * math.sin(a), 0.005))))
    sf = Bt.bm.faces.new(star); sf.material_index = Bt.mat("brass")
    bmesh.ops.solidify(Bt.bm, geom=[sf], thickness=0.003)
    side_r = around(hips, (cx, cz), yb - 0.05, 0.03, -math.pi / 2)
    hx = cx - side_r - 0.035
    htop, hbot = yb - 0.005, yb - 0.27
    hv = []
    prof = [(0.042, 0.024), (0.036, 0.020), (0.026, 0.015)]
    rings = []
    for k, (hw, hd) in enumerate(prof):
        t = k / (len(prof) - 1)
        y = htop + (hbot - htop) * t
        zc = cz + 0.025 + 0.025 * t
        rings.append([Bt.bm.verts.new(Vector((hx + 0.008 * t + hd * math.cos(a), y, zc + hw * math.sin(a)))) for a in [2 * math.pi * i / 12 for i in range(12)]])
    mh = Bt.mat("holster")
    for k in range(len(rings) - 1):
        for i in range(12):
            f = Bt.bm.faces.new([rings[k][i], rings[k][(i + 1) % 12], rings[k + 1][(i + 1) % 12], rings[k + 1][i]]); f.material_index = mh
    cap = Bt.bm.faces.new(list(reversed(rings[-1]))); cap.material_index = mh
    hv = [v for r_ in rings for v in r_]
    loopv = add_box(Bt, Vector((hx + 0.016, htop + 0.012, cz + 0.025)), (0.010, 0.07, 0.034), "holster")
    hv += loopv
    transfer_weights(Bt, [v for v in Bt.bm.verts if v not in hv], uni)
    for v in hv:
        t = min(1, max(0, (htop - v.co.y) / (htop - hbot)))
        for k in list(v[Bt.dl].keys()): del v[Bt.dl][k]
        v[Bt.dl][Bt.g("LowerBack")] = 1 - t * 0.6
        v[Bt.dl][Bt.g("RightUpLeg")] = t * 0.6
    made.append(Bt.finish())

    # ---- boots: a lofted boot over each foot (pointed toe, heel, welt) and a leather shaft up the shin
    Bo = Garment("Boots", B)
    shaft = 0.32 if not fem else 0.48
    mb = Bo.mat("boots")
    for side in (1, -1):
        FP = [p for p in feet[0] + [q for q in legs[0] if q.y < 0.16] if (p.x > 0) == (side > 0) and p.y < 0.16]
        zmin = min(p.z for p in FP); zmax = max(p.z for p in FP)
        n = 16
        secs = []
        for k in range(n + 1):
            t = k / n
            z = zmin - 0.012 + (zmax - zmin + 0.045) * t
            band = [p for p in FP if abs(p.z - z) < (zmax - zmin) / n * 0.9]
            if band:
                x0 = min(p.x for p in band); x1 = max(p.x for p in band); top = max(p.y for p in band)
            else:
                x0 = x1 = sum(p.x for p in FP) / len(FP); top = 0.02
            cxx = (x0 + x1) / 2; hw = (x1 - x0) / 2 + 0.011; ht = top + 0.012
            if t > 0.86:                                 # cowboy toe: taper to a rounded point, low and slim
                u = (t - 0.86) / 0.14
                hw *= 1 - 0.6 * u ** 2; ht = ht * (1 - 0.45 * u ** 2) + 0.012 * u
            if t < 0.06: hw *= 0.85
            secs.append((z, cxx, hw, ht))
        rings = []
        for (z, cxx, hw, ht) in secs:
            ring = []
            for i in range(18):
                a = 2 * math.pi * i / 18
                x = cxx + hw * math.copysign(abs(math.sin(a)) ** 0.7, math.sin(a))
                yy = (ht / 2) + (ht / 2 + 0.002) * math.copysign(abs(math.cos(a)) ** 0.8, math.cos(a))
                ring.append(Bo.bm.verts.new(Vector((x, max(0.0, yy - 0.002), z))))
            rings.append(ring)
        for k in range(len(rings) - 1):
            for i in range(18):
                f = Bo.bm.faces.new([rings[k][i], rings[k][(i + 1) % 18], rings[k + 1][(i + 1) % 18], rings[k + 1][i]]); f.material_index = mb
        f = Bo.bm.faces.new(list(reversed(rings[0]))); f.material_index = mb
        f = Bo.bm.faces.new(rings[-1]); f.material_index = mb
        foot_v = [v for r_ in rings for v in r_]
        # heel block and welt (sole edge)
        z0, c0, hw0, _ = secs[1]
        foot_v += add_box(Bo, Vector((c0, 0.012, z0 + 0.025)), (hw0 * 1.7, 0.026, 0.06), "sole")
        transfer_weights(Bo, foot_v, feet)
        # the shaft: rings following the shin, from the ankle to the top of the boot
        LP = [p for p in legs[0] if (p.x > 0) == (side > 0)]
        shaft_rows = []
        ys = [0.09 + (shaft - 0.09) * k / 6 for k in range(7)]
        for y in ys:
            band = [p for p in LP if abs(p.y - y) < 0.02] or [p for p in FP if abs(p.y - min(y, 0.13)) < 0.02]
            cxx = sum(p.x for p in band) / len(band); czz = sum(p.z for p in band) / len(band)
            row = []
            for i in range(20):
                a = 2 * math.pi * i / 20
                r = around(band, (cxx, czz), y, 0.03, a) or 0.05
                gap = (0.015 if not fem else 0.023) + (0.006 if y > shaft - 0.06 else 0.0)
                row.append(Bo.bm.verts.new(Vector((cxx + (r + gap) * math.sin(a), y, czz + (r + gap) * math.cos(a)))))
            shaft_rows.append(row)
        sf = []
        for k in range(len(shaft_rows) - 1):
            for i in range(20):
                f = Bo.bm.faces.new([shaft_rows[k][i], shaft_rows[k][(i + 1) % 20], shaft_rows[k + 1][(i + 1) % 20], shaft_rows[k + 1][i]]); f.material_index = mb; sf.append(f)
        bmesh.ops.solidify(Bo.bm, geom=sf, thickness=0.003)
        sv = [v for r_ in shaft_rows for v in r_]
        transfer_weights(Bo, [v for v in Bo.bm.verts if v not in foot_v and len(v[Bo.dl].keys()) == 0], legs)
        if fem:
            for y in (0.22, 0.38):
                band = [p for p in LP if abs(p.y - y) < 0.02]
                cxx = sum(p.x for p in band) / len(band); czz = sum(p.z for p in band) / len(band)
                vs, _ = hug_ring(Bo, band, (cxx, czz), y - 0.010, y + 0.010, 0.026, "belt", segs=20, rows=2, thick=0.004)
                transfer_weights(Bo, vs, legs)
    made.append(Bo.finish())

    # ---- hat (kept from v1: cattleman crown, curled brim, band)
    made.append(hat(B, head))
    return B, made

def hat(B, head):
    H = Garment("Hat", B)
    HV = head[0]
    top_y = max(v.y for v in HV)
    yb = top_y - 0.088
    sec = ring_section(HV, yb, 0.008)
    cx, cz, rx, rz = sec
    rx += 0.014; rz += 0.014
    A, Bz = 0.225, 0.255
    segs = 48
    brim = []
    for k in range(7):
        t = k / 6.0
        row = []
        for i in range(segs):
            a = 2 * math.pi * i / segs
            ex = rx + (A - rx) * t; ez = rz + (Bz - rz) * t
            curl = 0.050 * (math.sin(a) ** 2) * t * t - 0.014 * (math.cos(a) ** 2) * t * t
            row.append(H.bm.verts.new(Vector((cx + ex * math.sin(a), yb + curl, cz + ez * math.cos(a)))))
        brim.append(row)
    mh = H.mat("hat")
    for k in range(6):
        for i in range(segs):
            f = H.bm.faces.new([brim[k][i], brim[k][(i + 1) % segs], brim[k + 1][(i + 1) % segs], brim[k + 1][i]]); f.material_index = mh
    bf = list(H.bm.faces)
    crown = [brim[0]]
    height = 0.13
    for k in range(1, 9):
        t = k / 8.0
        y = yb + height * t
        row = []
        for i in range(segs):
            a = 2 * math.pi * i / segs
            sx = rx * (1 - 0.08 * t); sz = rz * (1 - 0.04 * t)
            if t > 0.55 and math.cos(a) > 0: sx *= 1 - 0.30 * ((t - 0.55) / 0.45) * math.cos(a) ** 2
            row.append(H.bm.verts.new(Vector((cx + sx * math.sin(a), y, cz + sz * math.cos(a)))))
        crown.append(row)
    for k in range(8):
        for i in range(segs):
            f = H.bm.faces.new([crown[k][i], crown[k][(i + 1) % segs], crown[k + 1][(i + 1) % segs], crown[k + 1][i]]); f.material_index = mh
    last = crown[-1]; rows_ = [last]
    for k in range(1, 5):
        t = k / 5.0
        row = []
        for v in last:
            p = Vector((cx + (v.co.x - cx) * (1 - t), 0, cz + (v.co.z - cz) * (1 - t)))
            crease = 0.028 * math.exp(-((p.x - cx) / 0.03) ** 2) * (1 - 0.5 * t)
            p.y = yb + height - crease + 0.006 * math.sin(t * math.pi)
            row.append(H.bm.verts.new(p))
        rows_.append(row)
    for k in range(4):
        for i in range(segs):
            f = H.bm.faces.new([rows_[k][i], rows_[k][(i + 1) % segs], rows_[k + 1][(i + 1) % segs], rows_[k + 1][i]]); f.material_index = mh
    c = H.bm.faces.new(rows_[-1]); c.material_index = mh
    bmesh.ops.solidify(H.bm, geom=bf, thickness=0.006)
    band = [H.bm.verts.new(Vector((cx + (rx * (1 - 0.08 * t) + 0.003) * math.sin(a), yb + 0.006 + 0.032 * t, cz + (rz * (1 - 0.04 * t) + 0.003) * math.cos(a)))) for t in (0, 1) for a in [2 * math.pi * i / segs for i in range(segs)]]
    mb = H.mat("hatband")
    for i in range(segs):
        f = H.bm.faces.new([band[i], band[(i + 1) % segs], band[segs + (i + 1) % segs], band[segs + i]]); f.material_index = mb
    rigid(H, list(H.bm.verts), "Head")
    return H.finish(smooth=True)

# ------------------------------------------------------------------ preview renders
def render(B, made, tag):
    sc = B.sc
    bpy.context.window.scene = sc
    for o in sc.objects:
        if o.type == "MESH":
            o.hide_render = not (o in made or any(k in o.name for k in ["UnifiedMesh_LOD0"]) or o.name.startswith("Head_LOD0") or o.name.startswith("Hair_LOD0"))
            if o.name.startswith("Hair"): o.hide_render = True
    arm = B.arm
    W = arm.matrix_world
    ctr = W @ Vector((0, 1.0, 0)); size = (W.to_3x3() @ Vector((0, 2.2, 0))).length
    cam = sc.objects.get("DE_cam")
    if cam is None:
        cam = bpy.data.objects.new("DE_cam", bpy.data.cameras.new("DE_cam")); sc.collection.objects.link(cam)
    cam.data.type = "ORTHO"; cam.data.ortho_scale = size * 1.05; cam.data.clip_start = size * 0.001; cam.data.clip_end = size * 100
    sc.camera = cam
    if not sc.world: sc.world = bpy.data.worlds.new("DE_world")
    sc.world.use_nodes = True
    bg = sc.world.node_tree.nodes.get("Background"); bg.inputs[0].default_value = (0.32, 0.33, 0.36, 1); bg.inputs[1].default_value = 1.0
    for nm, rot, e in [("DE_key", (0.9, 0.0, 0.5), 2.2), ("DE_fill", (1.2, 0.0, -2.4), 0.6)]:
        L = sc.objects.get(nm)
        if L is None: L = bpy.data.objects.new(nm, bpy.data.lights.new(nm, "SUN")); sc.collection.objects.link(L)
        L.rotation_euler = rot; L.data.energy = e
    eng = [e.identifier for e in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items]
    sc.render.engine = "BLENDER_EEVEE_NEXT" if "BLENDER_EEVEE_NEXT" in eng else "BLENDER_EEVEE"
    sc.render.resolution_x = 700; sc.render.resolution_y = 1000; sc.render.film_transparent = False
    try: sc.view_settings.view_transform = "AgX"
    except Exception: sc.view_settings.view_transform = "Filmic"
    fwd = (W.to_3x3() @ Vector((0, 0, 1))).normalized(); left = (W.to_3x3() @ Vector((1, 0, 0))).normalized(); up = (W.to_3x3() @ Vector((0, 1, 0))).normalized()
    shots = []
    shirt = [o for o in made if o.name.endswith("Shirt")]
    for o in shirt: o.hide_render = True
    cam.location = ctr + fwd * size * 3
    q = (ctr - cam.location).normalized()
    cam.rotation_euler = Matrix((q.cross(up).normalized(), up, -q)).transposed().to_euler()
    sc.render.filepath = os.path.join(OUT, f"{tag}_{B.who}_noshirt.png"); bpy.ops.render.render(write_still=True)
    for o in shirt: o.hide_render = False
    for nm, d in [("front", fwd), ("side", -left), ("back", -fwd), ("threequarter", (fwd - left * 0.8).normalized())]:
        cam.location = ctr + d * size * 3
        cam.rotation_euler = (ctr - cam.location).to_track_quat("-Z", "Y").to_euler()
        q = (ctr - cam.location).normalized()
        cam.rotation_euler = Matrix((q.cross(up).normalized(), up, -q)).transposed().to_euler()
        f = os.path.join(OUT, f"{tag}_{B.who}_{nm}.png"); sc.render.filepath = f
        bpy.ops.render.render(write_still=True); shots.append(f)
    return shots

# ------------------------------------------------------------------ export for Unity
def export(B, made):
    data = {"who": B.who, "bones": {n: list(v) for n, v in B.bones.items()}, "garments": []}
    dg = bpy.context.evaluated_depsgraph_get()
    for ob in made:
        me = ob.data
        me.calc_loop_triangles()
        uvl = me.uv_layers.active.data if me.uv_layers.active else None
        names = {g.index: g.name for g in ob.vertex_groups}
        # split by loop so uvs stay per-corner
        verts, norms, uvs, weights, tris, mats = [], [], [], [], [], []
        key = {}
        for lt in me.loop_triangles:
            tri = []
            for li, vi in zip(lt.loops, lt.vertices):
                uv = tuple(round(x, 5) for x in uvl[li].uv) if uvl else (0, 0)
                try: ln = me.corner_normals[li].vector
                except Exception: ln = me.loops[li].normal
                n = tuple(round(x, 4) for x in ln)
                k = (vi, uv, n)
                if k not in key:
                    key[k] = len(verts)
                    verts.append([round(x, 5) for x in me.vertices[vi].co]); norms.append(list(n)); uvs.append(list(uv))
                    ws = sorted(((names[g.group], g.weight) for g in me.vertices[vi].groups if g.weight > 0.001), key=lambda x: -x[1])[:4]
                    s = sum(w for _, w in ws) or 1
                    weights.append([[b, round(w / s, 4)] for b, w in ws])
                tri.append(key[k])
            tris.append(tri); mats.append(lt.material_index)
        gname = ob.name.split("_", 1)[1]
        mk = [mat_key(m.name) for m in me.materials]
        data["garments"].append({"name": gname, "materials": mk, "recipes": [{"rough": RECIPES.get(k, ((0, 0, 0), 0.7, 0, ""))[1], "metal": RECIPES.get(k, ((0, 0, 0), 0.7, 0, ""))[2]} for k in mk],
                                 "albedo": f"{B.who}_{gname}_albedo.png", "normal": f"{B.who}_{gname}_normal.png", "verts": verts, "normals": norms,
                                 "uvs": uvs, "weights": weights, "tris": tris, "triMat": mats})
        log(B.who, ob.name, "verts", len(verts), "tris", len(tris))
    open(os.path.join(OUT, f"{B.who}_garments.json"), "w").write(json.dumps(data))

open(os.path.join(OUT, "log.txt"), "w").write("")
for who in ["HumanMale", "HumanFemale"]:
    sc = bpy.data.scenes["DE_" + who]
    for o in list(sc.objects):
        if (o.name.startswith("DE_") or o.name.startswith("DEP_")) and o.type == "MESH": bpy.data.objects.remove(o, do_unlink=True)
    try:
        B, made = build(who)
        if STAGE in ("shapes", "all"): render(B, made, "shape")
        if STAGE in ("export", "all"): export(B, made)
    except Exception:
        import traceback; log(who, traceback.format_exc())

# ================================================================== stage 2: parts, UVs, materials, bake
def mat_key(n):
    n = n.split(".")[0]
    for pre in ("DEP_",):
        if n.startswith(pre):
            n = n[len(pre):]
            return n.split("_")[-1]
    return n[3:] if n.startswith("DE_") else n
PARTS = {"Torso": ["Shirt", "Vest", "Bandana"], "Legs": ["Pants", "Belt"], "Feet": ["Boots"], "Head": ["Hat"]}
RECIPES = {   # base colour (linear), roughness, metallic, kind
    "shirt": ((0.62, 0.53, 0.38), 0.85, 0, "cloth"), "blouse": ((0.70, 0.62, 0.47), 0.85, 0, "cloth"),
    "vest": ((0.085, 0.045, 0.024), 0.8, 0, "suede"), "corset": ((0.10, 0.052, 0.028), 0.7, 0, "leather"),
    "bandana": ((0.33, 0.035, 0.022), 0.85, 0, "cloth"), "pants": ((0.11, 0.068, 0.04), 0.85, 0, "canvas"),
    "belt": ((0.16, 0.075, 0.03), 0.55, 0, "leather"), "holster": ((0.20, 0.095, 0.038), 0.5, 0, "leather"),
    "brass": ((0.50, 0.34, 0.11), 0.3, 1, "metal"), "boots": ((0.095, 0.05, 0.024), 0.5, 0, "leather"),
    "sole": ((0.03, 0.018, 0.01), 0.7, 0, "leather"), "hat": ((0.15, 0.095, 0.055), 0.9, 0, "felt"),
    "hatband": ((0.05, 0.03, 0.018), 0.6, 0, "leather"), "button": ((0.35, 0.24, 0.10), 0.4, 1, "metal"),
    "lace": ((0.18, 0.10, 0.045), 0.7, 0, "leather"),
}

def node(nt, kind, loc=(0, 0), **kw):
    n = nt.nodes.new(kind); n.location = loc
    for k, v in kw.items():
        try: setattr(n, k, v)
        except Exception: n.inputs[k].default_value = v
    return n

def pbr_material(name, img_col=None, img_nrm=None, unique=""):
    """procedural garment material: weave/grain, grime in the creases (AO), dust towards the ground"""
    col, rough, metal, kind = RECIPES.get(name, ((0.3, 0.3, 0.3), 0.7, 0, "cloth"))
    metal = 0      # baked as plain albedo; metal/smoothness are set per material in Unity
    mname = "DEP_" + unique + name
    mat = bpy.data.materials.get(mname) or bpy.data.materials.new(mname)
    mat.use_nodes = True
    nt = mat.node_tree; nt.nodes.clear()
    out = node(nt, "ShaderNodeOutputMaterial", (900, 0))
    bsdf = node(nt, "ShaderNodeBsdfPrincipled", (600, 0))
    nt.links.new(bsdf.outputs[0], out.inputs[0])
    tc = node(nt, "ShaderNodeTexCoord", (-1400, 0))
    obj = tc.outputs["Object"]
    sep = node(nt, "ShaderNodeSeparateXYZ", (-1200, -400)); nt.links.new(obj, sep.inputs[0])
    # large-scale mottling
    n1 = node(nt, "ShaderNodeTexNoise", (-1000, 200)); n1.inputs["Scale"].default_value = 3.0 if kind != "felt" else 2.0; n1.inputs["Detail"].default_value = 6
    nt.links.new(obj, n1.inputs["Vector"])
    # fine structure per material kind
    if kind in ("cloth", "canvas"):
        w1 = node(nt, "ShaderNodeTexWave", (-1000, -50)); w1.inputs["Scale"].default_value = 260 if kind == "cloth" else 200; w1.wave_type = "BANDS"; w1.bands_direction = "X"
        w2 = node(nt, "ShaderNodeTexWave", (-1000, -250)); w2.inputs["Scale"].default_value = 260 if kind == "cloth" else 200; w2.wave_type = "BANDS"; w2.bands_direction = "Y"
        nt.links.new(obj, w1.inputs["Vector"]); nt.links.new(obj, w2.inputs["Vector"])
        fine = node(nt, "ShaderNodeMath", (-800, -150), operation="MULTIPLY"); nt.links.new(w1.outputs["Fac"], fine.inputs[0]); nt.links.new(w2.outputs["Fac"], fine.inputs[1])
        bump_strength = 0.25
    elif kind in ("leather", "suede"):
        v = node(nt, "ShaderNodeTexVoronoi", (-1000, -100)); v.inputs["Scale"].default_value = 90 if kind == "leather" else 160; v.feature = "DISTANCE_TO_EDGE"
        nt.links.new(obj, v.inputs["Vector"])
        fine = node(nt, "ShaderNodeMath", (-800, -150), operation="POWER"); nt.links.new(v.outputs["Distance"], fine.inputs[0]); fine.inputs[1].default_value = 0.35
        bump_strength = 0.35 if kind == "leather" else 0.15
    elif kind == "felt":
        nf = node(nt, "ShaderNodeTexNoise", (-1000, -100)); nf.inputs["Scale"].default_value = 300; nf.inputs["Detail"].default_value = 2
        nt.links.new(obj, nf.inputs["Vector"]); fine = nf
        bump_strength = 0.1
    else:
        nf = node(nt, "ShaderNodeTexNoise", (-1000, -100)); nf.inputs["Scale"].default_value = 40; nt.links.new(obj, nf.inputs["Vector"]); fine = nf
        bump_strength = 0.05
    base = node(nt, "ShaderNodeRGB", (-800, 300)); base.outputs[0].default_value = (*col, 1)
    # colour = base * (0.75 .. 1.15 by mottling) * (fine weave shade)
    mott = node(nt, "ShaderNodeMapRange", (-800, 150)); nt.links.new(n1.outputs["Fac"], mott.inputs["Value"]); mott.inputs["To Min"].default_value = 0.72; mott.inputs["To Max"].default_value = 1.18
    finer = node(nt, "ShaderNodeMapRange", (-600, -150)); nt.links.new(fine.outputs[0], finer.inputs["Value"]); finer.inputs["To Min"].default_value = 0.85; finer.inputs["To Max"].default_value = 1.05
    m1 = node(nt, "ShaderNodeMix", (-400, 250)); m1.data_type = "RGBA"; m1.blend_type = "MULTIPLY"; m1.inputs["Factor"].default_value = 1.0
    nt.links.new(base.outputs[0], m1.inputs[6]); nt.links.new(mott.outputs[0], m1.inputs[7])
    m2 = node(nt, "ShaderNodeMix", (-200, 250)); m2.data_type = "RGBA"; m2.blend_type = "MULTIPLY"; m2.inputs["Factor"].default_value = 1.0
    nt.links.new(m1.outputs[2], m2.inputs[6]); nt.links.new(finer.outputs[0], m2.inputs[7])
    # grime in the creases
    ao = node(nt, "ShaderNodeAmbientOcclusion", (-400, -350)); ao.inputs["Distance"].default_value = 0.04
    grime = node(nt, "ShaderNodeMapRange", (-200, -350)); nt.links.new(ao.outputs["AO"], grime.inputs["Value"]); grime.inputs["To Min"].default_value = 0.45; grime.inputs["To Max"].default_value = 1.0
    m3 = node(nt, "ShaderNodeMix", (0, 250)); m3.data_type = "RGBA"; m3.blend_type = "MULTIPLY"; m3.inputs["Factor"].default_value = 1.0
    nt.links.new(m2.outputs[2], m3.inputs[6]); nt.links.new(grime.outputs[0], m3.inputs[7])
    # dust towards the ground (armature space Y up = object Z?) -> use the Y of object coords as height
    dust_h = node(nt, "ShaderNodeMapRange", (-200, -600)); nt.links.new(sep.outputs[1], dust_h.inputs["Value"])
    dust_h.inputs["From Min"].default_value = 0.0; dust_h.inputs["From Max"].default_value = 0.55; dust_h.inputs["To Min"].default_value = 0.55; dust_h.inputs["To Max"].default_value = 0.0
    dn = node(nt, "ShaderNodeMath", (0, -600), operation="MULTIPLY"); nt.links.new(dust_h.outputs[0], dn.inputs[0]); nt.links.new(n1.outputs["Fac"], dn.inputs[1])
    dcol = node(nt, "ShaderNodeRGB", (0, -800)); dcol.outputs[0].default_value = (0.36, 0.28, 0.18, 1)
    m4 = node(nt, "ShaderNodeMix", (200, 250)); m4.data_type = "RGBA"; m4.blend_type = "MIX"
    nt.links.new(dn.outputs[0], m4.inputs["Factor"]); nt.links.new(m3.outputs[2], m4.inputs[6]); nt.links.new(dcol.outputs[0], m4.inputs[7])
    nt.links.new(m4.outputs[2], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = rough; bsdf.inputs["Metallic"].default_value = metal
    bump = node(nt, "ShaderNodeBump", (400, -300)); bump.inputs["Strength"].default_value = bump_strength; bump.inputs["Distance"].default_value = 0.002
    nt.links.new(fine.outputs[0], bump.inputs["Height"]); nt.links.new(bump.outputs[0], bsdf.inputs["Normal"])
    for img in (img_col, img_nrm):
        if img is not None:
            t = node(nt, "ShaderNodeTexImage", (600, 400)); t.image = img
    return mat

def view3d_ctx(sc, ob):
    win = bpy.context.window_manager.windows[0]
    win.scene = sc
    screen = win.screen
    area = next((a for a in screen.areas if a.type == "VIEW_3D"), None)
    old = None
    if area is None:
        area = max(screen.areas, key=lambda a: a.width * a.height); old = area.type; area.type = "VIEW_3D"
    region = next(r for r in area.regions if r.type == "WINDOW")
    vl = sc.view_layers[0]
    for o in vl.objects: o.select_set(False)
    ob.select_set(True); vl.objects.active = ob
    return dict(window=win, screen=screen, area=area, region=region, scene=sc, view_layer=vl, active_object=ob, object=ob,
                selected_objects=[ob], selected_editable_objects=[ob]), area, old

def make_parts(B, made):
    """join the garments into one mesh per wardrobe slot, unwrap, give the real materials"""
    parts = []
    by = {o.name[3:]: o for o in made}
    for part, names in PARTS.items():
        obs = [by[n] for n in names if n in by]
        if not obs: continue
        for o in obs: o.data = o.data.copy()
        target = obs[0]
        if len(obs) > 1:
            ctx, area, old = view3d_ctx(B.sc, target)
            for o in obs: o.select_set(True)
            ctx["selected_editable_objects"] = obs; ctx["selected_objects"] = obs
            with bpy.context.temp_override(**ctx):
                bpy.ops.object.join()
            if old: area.type = old
        target.name = "DEP_" + part; target.data.name = "DEP_" + part
        ctx, area, old = view3d_ctx(B.sc, target)
        try:
            with bpy.context.temp_override(**ctx):
                bpy.ops.object.mode_set(mode="EDIT")
            with bpy.context.temp_override(**ctx, edit_object=target):
                bpy.ops.mesh.select_all(action="SELECT")
                bpy.ops.uv.smart_project(angle_limit=math.radians(60), island_margin=0.004, scale_to_bounds=True)
                bpy.ops.object.mode_set(mode="OBJECT")
        finally:
            if old: area.type = old
        parts.append(target)
    return parts

def bake_part(B, ob, size=1024):
    sc = B.sc
    sc.render.engine = "CYCLES"
    try:
        sc.cycles.device = "GPU"
    except Exception: pass
    sc.cycles.samples = 24
    tag = f"{B.who}_{ob.name[4:]}"
    col = bpy.data.images.get("DET_" + tag) or bpy.data.images.new("DET_" + tag, size, size, alpha=False)
    nrm = bpy.data.images.get("DEN_" + tag) or bpy.data.images.new("DEN_" + tag, size, size, alpha=False, float_buffer=False)
    nrm.colorspace_settings.name = "Non-Color"
    names = [mat_key(m.name) for m in ob.data.materials]
    for i, n in enumerate(names):
        ob.data.materials[i] = pbr_material(n, col, nrm, unique=tag + "_")
    def set_active(img):
        for m in ob.data.materials:
            for nd in m.node_tree.nodes:
                if nd.bl_idname == "ShaderNodeTexImage":
                    nd.select = nd.image == img
                    if nd.image == img: m.node_tree.nodes.active = nd
    for o in sc.objects: o.select_set(False)
    ob.hide_render = False
    ctx, area, old = view3d_ctx(sc, ob)
    with bpy.context.temp_override(**ctx):
        set_active(col)
        sc.render.bake.margin = 6
        bpy.ops.object.bake(type="DIFFUSE", pass_filter={"COLOR"}, margin=6, use_clear=True)
        set_active(nrm)
        bpy.ops.object.bake(type="NORMAL", normal_space="TANGENT", margin=6, use_clear=True)
    if old: area.type = old
    for img, suf in ((col, "albedo"), (nrm, "normal")):
        img.filepath_raw = os.path.join(OUT, f"{tag}_{suf}.png"); img.file_format = "PNG"; img.save()
    # show the baked result (for preview renders): image -> base colour / normal
    for m in ob.data.materials:
        nt = m.node_tree; bsdf = nt.nodes.get("Principled BSDF")
        tex = [nd for nd in nt.nodes if nd.bl_idname == "ShaderNodeTexImage"]
        tc = next(nd for nd in tex if nd.image == col); tn = next(nd for nd in tex if nd.image == nrm)
        nt.links.new(tc.outputs[0], bsdf.inputs["Base Color"])
        nm = nt.nodes.new("ShaderNodeNormalMap"); nt.links.new(tn.outputs[0], nm.inputs["Color"]); nt.links.new(nm.outputs[0], bsdf.inputs["Normal"])
    log("baked", tag)
    return f"{tag}_albedo.png", f"{tag}_normal.png"

if STAGE in ("bake", "all"):
    for who in ["HumanMale", "HumanFemale"]:
        try:
            B = Body(who)
            made = [o for o in B.sc.objects if o.name.startswith("DE_") and o.type == "MESH" and not o.name.startswith("DE_cam")]
            parts = make_parts(B, made)
            for ob in parts: bake_part(B, ob)
            render(B, parts, "baked")
            export(B, parts)
        except Exception:
            import traceback; log(who, traceback.format_exc())
