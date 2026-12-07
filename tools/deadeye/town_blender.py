# Deadeye - "Dry Gulch": a western main street opening onto a desert mission plaza. Built from scratch in Blender.
# Z up, metres. Main street runs along +Y; the mission plaza is at the north end.
# Output (Documents/NomadHumanBehaviorOverhaul/deadeye/town):
#   town.json   - every static object as plain mesh data (verts, normals, uvs, tris per material) + colliders
#   props.json  - physics props (barrels, crates, chairs, tables, bottles) as meshes + placements
#   layout.json - player start, NPC spawns, books, lights, breakable windows, play-area bounds
#   tex/        - CC0 PBR textures (ambientCG) used by the materials
#   renders     - previews
import bpy, bmesh, os, json, math, random, urllib.request, urllib.parse, zipfile, io, ssl
from mathutils import Vector, Matrix

OUT = os.path.expanduser(r"~\Documents\NomadHumanBehaviorOverhaul\deadeye\town")
TEX = os.path.join(OUT, "tex")
os.makedirs(TEX, exist_ok=True)
STAGE = os.environ.get("DE_TOWN", "all")
R = random.Random(1885)

def log(*a):
    with open(os.path.join(OUT, "log.txt"), "a") as f: f.write(" ".join(str(x) for x in a) + "\n")

# ------------------------------------------------------------------ textures (CC0, ambientCG) - downloaded once
TEXQ = {   # material -> search words, tile size in metres
    "siding": ("wood siding", 2.0), "planks": ("planks", 1.6), "shingles": ("roofing", 2.0), "dirt": ("ground dirt", 3.0),
    "adobe": ("plaster", 3.0), "rock": ("rock", 6.0), "stone": ("paving stones", 2.0), "canvas": ("fabric", 1.5),
    "rust": ("metal rust", 1.5), "bricks": ("bricks", 2.0), "darkwood": ("wood", 1.0), "sand": ("ground sand", 4.0),
}
def fetch_textures():
    ctx = ssl.create_default_context()
    have = {}
    for key, (q, tile) in TEXQ.items():
        dst = os.path.join(TEX, key)
        if os.path.isdir(dst) and any(f.endswith("_Color.jpg") for f in os.listdir(dst)):
            have[key] = dst; continue
        try:
            url = "https://ambientcg.com/api/v2/full_json?type=Material&sort=Popular&limit=6&include=downloadData&q=" + urllib.parse.quote(q)
            js = json.loads(urllib.request.urlopen(urllib.request.Request(url, headers={"User-Agent": "Mozilla/5.0"}), context=ctx, timeout=60).read())
            link = None; aid = None
            for a in js.get("foundAssets", []):
                for cat in a.get("downloadFolders", {}).get("default", {}).get("downloadFiletypeCategories", {}).values():
                    for d in cat.get("downloads", []):
                        if d.get("attribute") == "1K-JPG": link = d["downloadLink"]; aid = a["assetId"]; break
                    if link: break
                if link: break
            if not link: log("no texture for", key); continue
            data = urllib.request.urlopen(urllib.request.Request(link, headers={"User-Agent": "Mozilla/5.0"}), context=ctx, timeout=120).read()
            os.makedirs(dst, exist_ok=True)
            with zipfile.ZipFile(io.BytesIO(data)) as z:
                for n in z.namelist():
                    if n.endswith(("_Color.jpg", "_NormalGL.jpg", "_Roughness.jpg", "_AmbientOcclusion.jpg")):
                        open(os.path.join(dst, n.split("_", 1)[1] if False else n), "wb").write(z.read(n))
            open(os.path.join(dst, "source.txt"), "w").write(f"{aid} - ambientCG.com (CC0)\n")
            have[key] = dst; log("texture", key, aid)
        except Exception as e:
            log("texture fail", key, repr(e))
    return have

def tex_file(key, suffix):
    d = os.path.join(TEX, key)
    if not os.path.isdir(d): return None
    for f in os.listdir(d):
        if f.endswith(suffix): return os.path.join(d, f)
    return None

# flat colours for things that don't need a photo texture (tinted over a texture where noted)
TINT = {
    "siding": (1, 1, 1), "planks": (0.92, 0.86, 0.78), "shingles": (0.85, 0.8, 0.75), "dirt": (1, 0.93, 0.82), "adobe": (1.0, 0.9, 0.78),
    "rock": (1.0, 0.78, 0.62), "stone": (1, 0.95, 0.88), "canvas": (0.95, 0.9, 0.8), "rust": (1, 1, 1), "bricks": (1, 0.9, 0.85),
    "darkwood": (0.55, 0.42, 0.32), "sand": (1, 0.9, 0.75),
    "paint_red": (0.55, 0.16, 0.10), "paint_green": (0.30, 0.38, 0.28), "paint_cream": (0.86, 0.80, 0.64), "paint_blue": (0.30, 0.38, 0.45),
    "window": (0.05, 0.06, 0.06), "glass": (0.55, 0.65, 0.62), "sign": (0.20, 0.13, 0.08), "signtext": (0.92, 0.85, 0.65),
    "cactus": (0.25, 0.38, 0.20), "leaves": (0.30, 0.36, 0.18), "water": (0.18, 0.28, 0.28), "iron": (0.12, 0.11, 0.10), "bell": (0.45, 0.32, 0.12),
}
TEXTURED_PAINT = {"paint_red": "siding", "paint_green": "siding", "paint_cream": "siding", "paint_blue": "siding", "sign": "darkwood"}

# ------------------------------------------------------------------ mesh building
class MB:
    """mesh builder for one object: faces in world space, one material per face, box-mapped UVs"""
    def __init__(self, name, collider="mesh"):
        self.name = name; self.collider = collider
        self.bm = bmesh.new(); self.uv = self.bm.loops.layers.uv.verify()
        self.mats = []

    def m(self, mat):
        if mat not in self.mats: self.mats.append(mat)
        return self.mats.index(mat)

    def quad(self, pts, mat):
        vs = [self.bm.verts.new(Vector(p)) for p in pts]
        f = self.bm.faces.new(vs); f.material_index = self.m(mat)
        return f

    def box(self, c, s, mat, rot=0.0, top=True, bottom=False, mats=None):
        """axis box centred at c (x,y,z centre), size s, rotated about Z; mats = per-side overrides"""
        cx, cy, cz = c; sx, sy, sz = s[0] / 2, s[1] / 2, s[2] / 2
        R_ = Matrix.Rotation(rot, 3, "Z")
        P = lambda x, y, z: tuple(Vector((cx, cy, cz)) + R_ @ Vector((x, y, z)))
        corners = {}
        sides = {
            "-y": [(-sx, -sy, -sz), (sx, -sy, -sz), (sx, -sy, sz), (-sx, -sy, sz)],
            "+y": [(sx, sy, -sz), (-sx, sy, -sz), (-sx, sy, sz), (sx, sy, sz)],
            "-x": [(-sx, sy, -sz), (-sx, -sy, -sz), (-sx, -sy, sz), (-sx, sy, sz)],
            "+x": [(sx, -sy, -sz), (sx, sy, -sz), (sx, sy, sz), (sx, -sy, sz)],
            "+z": [(-sx, -sy, sz), (sx, -sy, sz), (sx, sy, sz), (-sx, sy, sz)],
            "-z": [(-sx, sy, -sz), (sx, sy, -sz), (sx, -sy, -sz), (-sx, -sy, -sz)],
        }
        out = []
        for k, pts in sides.items():
            if k == "+z" and not top: continue
            if k == "-z" and not bottom: continue
            out.append(self.quad([P(*p) for p in pts], (mats or {}).get(k, mat)))
        return out

    def cyl(self, c, r, h, mat, segs=10, r2=None, caps=True, axis="z"):
        cx, cy, cz = c; r2 = r if r2 is None else r2
        ring0, ring1 = [], []
        for i in range(segs):
            a = 2 * math.pi * i / segs
            if axis == "z":
                ring0.append(self.bm.verts.new(Vector((cx + r * math.cos(a), cy + r * math.sin(a), cz))))
                ring1.append(self.bm.verts.new(Vector((cx + r2 * math.cos(a), cy + r2 * math.sin(a), cz + h))))
            elif axis == "x":
                ring0.append(self.bm.verts.new(Vector((cx, cy + r * math.cos(a), cz + r * math.sin(a)))))
                ring1.append(self.bm.verts.new(Vector((cx + h, cy + r2 * math.cos(a), cz + r2 * math.sin(a)))))
            else:
                ring0.append(self.bm.verts.new(Vector((cx + r * math.cos(a), cy, cz + r * math.sin(a)))))
                ring1.append(self.bm.verts.new(Vector((cx + r2 * math.cos(a), cy + h, cz + r2 * math.sin(a)))))
        mi = self.m(mat); fs = []
        for i in range(segs):
            f = self.bm.faces.new([ring0[i], ring0[(i + 1) % segs], ring1[(i + 1) % segs], ring1[i]]); f.material_index = mi; fs.append(f)
        if caps:
            f = self.bm.faces.new(list(reversed(ring0))); f.material_index = mi
            f = self.bm.faces.new(ring1); f.material_index = mi
        return fs

    def prism(self, base_pts, z0, z1, mat, cap=True):
        """vertical extrusion of a polygon (counter-clockwise seen from above)"""
        n = len(base_pts)
        lo = [self.bm.verts.new(Vector((x, y, z0))) for x, y in base_pts]
        hi = [self.bm.verts.new(Vector((x, y, z1))) for x, y in base_pts]
        mi = self.m(mat)
        for i in range(n):
            f = self.bm.faces.new([lo[i], lo[(i + 1) % n], hi[(i + 1) % n], hi[i]]); f.material_index = mi
        if cap:
            f = self.bm.faces.new(hi); f.material_index = mi
        return lo, hi

    def finish(self, coll):
        # faces are built with outward winding; no normal recalculation (it can flip open surfaces)
        # box-map UVs in world metres / tile size of each material
        for f in self.bm.faces:
            mat = self.mats[f.material_index]
            key = mat if mat in TEXQ else TEXTURED_PAINT.get(mat, mat)
            tile = TEXQ.get(key, ("", 2.0))[1]
            n = f.normal
            ax = max(range(3), key=lambda i: abs(n[i]))
            for l in f.loops:
                p = l.vert.co
                if ax == 2: u, v = p.x, p.y
                elif ax == 0: u, v = p.y * (1 if n.x > 0 else -1), p.z
                else: u, v = p.x * (-1 if n.y > 0 else 1), p.z
                l[self.uv].uv = (u / tile, v / tile)
        me = bpy.data.meshes.new(self.name); self.bm.to_mesh(me); self.bm.free()
        for mname in self.mats: me.materials.append(material(mname))
        ob = bpy.data.objects.new(self.name, me); coll.objects.link(ob)
        ob["collider"] = self.collider
        return ob

MATS = {}
def material(name):
    if name in MATS: return MATS[name]
    mat = bpy.data.materials.new("T_" + name); mat.use_nodes = True
    nt = mat.node_tree; b = nt.nodes.get("Principled BSDF")
    key = name if name in TEXQ else TEXTURED_PAINT.get(name)
    tint = TINT.get(name, (0.6, 0.6, 0.6))
    col = tex_file(key, "_Color.jpg") if key else None
    if col:
        t = nt.nodes.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(col, check_existing=True)
        mix = nt.nodes.new("ShaderNodeMix"); mix.data_type = "RGBA"; mix.blend_type = "MULTIPLY"; mix.inputs["Factor"].default_value = 1
        nt.links.new(t.outputs[0], mix.inputs[6]); mix.inputs[7].default_value = (*tint, 1)
        nt.links.new(mix.outputs[2], b.inputs["Base Color"])
        nf = tex_file(key, "_NormalGL.jpg")
        if nf:
            tn = nt.nodes.new("ShaderNodeTexImage"); tn.image = bpy.data.images.load(nf, check_existing=True); tn.image.colorspace_settings.name = "Non-Color"
            nm = nt.nodes.new("ShaderNodeNormalMap"); nt.links.new(tn.outputs[0], nm.inputs["Color"]); nt.links.new(nm.outputs[0], b.inputs["Normal"])
    else:
        b.inputs["Base Color"].default_value = (*tint, 1)
    b.inputs["Roughness"].default_value = 0.85 if name not in ("glass", "water", "bell") else 0.15
    if name in ("bell", "iron", "rust"): b.inputs["Metallic"].default_value = 0.6
    MATS[name] = mat
    return mat

# ------------------------------------------------------------------ pieces
def porch(mb, x0, x1, yfront, depth, z_floor, roof_z, facing):
    """boardwalk + posts + slanted porch roof along a facade; facing = +1 (porch towards +x) / -1"""
    xa, xb = min(x0, x1), max(x0, x1)
    # boardwalk deck (planks) with a step
    cx = (xa + xb) / 2
    yd = yfront + facing * depth / 2
    mb.box((cx, yd, z_floor / 2), (xb - xa, depth, z_floor), "planks")
    mb.box((cx, yfront + facing * (depth + 0.3), z_floor / 4), (xb - xa, 0.6, z_floor / 2), "planks")
    # posts
    n = max(2, int((xb - xa) / 3.2) + 1)
    for i in range(n):
        px = xa + 0.15 + (xb - xa - 0.3) * i / (n - 1)
        mb.box((px, yfront + facing * (depth - 0.15), (z_floor + roof_z) / 2), (0.16, 0.16, roof_z - z_floor), "darkwood")
    # roof: a thin slanted slab
    y_out = yfront + facing * depth; z_out = roof_z; z_in = roof_z + 0.5
    pts = [(xa - 0.1, yfront, z_in), (xb + 0.1, yfront, z_in), (xb + 0.1, y_out + facing * 0.2, z_out), (xa - 0.1, y_out + facing * 0.2, z_out)]
    if facing < 0: pts = [pts[1], pts[0], pts[3], pts[2]]
    mb.quad(pts, "shingles")
    under = [(p[0], p[1], p[2] - 0.06) for p in reversed(pts)]
    mb.quad(under, "darkwood")
    # rail between posts on the outer edge (except a gap in the middle for the door)
    mb.box((xa + (xb - xa) * 0.2, yfront + facing * (depth - 0.15), z_floor + 0.9), ((xb - xa) * 0.35, 0.06, 0.08), "darkwood")
    mb.box((xb - (xb - xa) * 0.2, yfront + facing * (depth - 0.15), z_floor + 0.9), ((xb - xa) * 0.35, 0.06, 0.08), "darkwood")

def window(mb, x, y, z, w, h, facing, frame="darkwood"):
    """dark window with frame and shutters on a wall plane y (facing +-1 = which side is outside)"""
    d = facing * 0.06
    mb.box((x, y + d, z), (w, 0.05, h), "window", mats={"+y" if facing > 0 else "-y": "glass"})
    mb.box((x, y + d * 1.5, z + h / 2 + 0.05), (w + 0.2, 0.08, 0.1), frame)
    mb.box((x, y + d * 1.5, z - h / 2 - 0.05), (w + 0.25, 0.12, 0.08), frame)
    mb.box((x - w / 2 - 0.05, y + d * 1.5, z), (0.08, 0.08, h), frame)
    mb.box((x + w / 2 + 0.05, y + d * 1.5, z), (0.08, 0.08, h), frame)

def sign_text(coll, text, loc, rot_z, size, name):
    """a painted sign: Blender text converted to mesh, exported like any static object"""
    cu = bpy.data.curves.new(name + "_txt", "FONT"); cu.body = text; cu.size = size; cu.extrude = 0.01
    cu.align_x = "CENTER"; cu.align_y = "CENTER"
    ob = bpy.data.objects.new(name + "_txt", cu); coll.objects.link(ob)
    dg = bpy.context.evaluated_depsgraph_get(); dg.update()
    me = bpy.data.meshes.new_from_object(ob.evaluated_get(dg))
    M = Matrix.Translation(Vector(loc)) @ Matrix.Rotation(rot_z, 4, "Z") @ Matrix.Rotation(math.radians(90), 4, "X")
    me.transform(M)
    bpy.data.objects.remove(ob)
    mo = bpy.data.objects.new(name, me); coll.objects.link(mo)
    me.materials.clear(); me.materials.append(material("signtext"))
    mo["collider"] = "none"
    return mo

def building(coll, name, x_wall, y0, y1, depth, height, side, paint, sign=None, two_story=False, front_extra=1.6, porch_depth=2.6, door_open=False):
    """a false-front frame building on the west (side=-1) or east (side=+1) of the street.
    x_wall = x of the front wall; the building extends away from the street by depth."""
    mb = MB(name)
    xb = x_wall + side * depth            # back wall
    xa = x_wall
    lo, hi = min(xa, xb), max(xa, xb)
    zf = 0.45                             # floor raised to boardwalk level
    # walls (siding, front painted)
    front = "+x" if side < 0 else "-x"
    mb.box(((lo + hi) / 2, (y0 + y1) / 2, zf + height / 2), (hi - lo, y1 - y0, height), "siding", mats={front: paint}, top=False)
    # roof: low gable running front->back hidden behind the false front
    rz = zf + height
    mb.quad([(lo, y0 - 0.2, rz), (hi, y0 - 0.2, rz), (hi, (y0 + y1) / 2, rz + 1.0), (lo, (y0 + y1) / 2, rz + 1.0)], "shingles")
    mb.quad([(hi, y1 + 0.2, rz), (lo, y1 + 0.2, rz), (lo, (y0 + y1) / 2, rz + 1.0), (hi, (y0 + y1) / 2, rz + 1.0)], "shingles")
    # false front: taller flat facade with a stepped/curved top and cornice
    ff_h = height + front_extra
    fx = x_wall - side * 0.05
    mb.box((fx, (y0 + y1) / 2, zf + ff_h / 2), (0.15, y1 - y0 + 0.3, ff_h), paint)
    mb.box((fx - side * 0.05, (y0 + y1) / 2, zf + ff_h + 0.08), (0.35, y1 - y0 + 0.6, 0.18), "darkwood")
    mb.box((fx - side * 0.12, (y0 + y1) / 2, zf + ff_h - 0.6), (0.12, y1 - y0 + 0.2, 0.08), "darkwood")
    # door + windows on the front
    ym = (y0 + y1) / 2
    door_w = 1.6 if door_open else 1.1
    if not door_open:
        mb.box((fx - side * 0.06, ym, zf + 1.1), (0.06, door_w, 2.2), "darkwood")
    for k, yy in enumerate([y0 + (ym - y0) * 0.45, ym + (y1 - ym) * 0.55]):
        if abs(yy - ym) > 1.2:
            mb.box((fx - side * 0.07, yy, zf + 1.45), (0.04, 1.4, 1.6), "window")
            mb.box((fx - side * 0.1, yy, zf + 2.3), (0.08, 1.6, 0.1), "darkwood"); mb.box((fx - side * 0.1, yy, zf + 0.6), (0.1, 1.7, 0.08), "darkwood")
    if two_story:
        for yy in [y0 + (y1 - y0) * f for f in (0.2, 0.5, 0.8)]:
            mb.box((fx - side * 0.07, yy, zf + 4.4), (0.04, 0.9, 1.4), "window")
            mb.box((fx - side * 0.1, yy, zf + 5.15), (0.08, 1.1, 0.1), "darkwood")
        # balcony on top of the porch roof
        bx = fx - side * 1.3
        mb.box((bx, ym, zf + 3.5), (2.6, y1 - y0, 0.12), "planks")
        for k in range(int((y1 - y0) / 1.2) + 1):
            mb.box((fx - side * 2.55, y0 + 0.1 + k * 1.2, zf + 4.05), (0.08, 0.08, 1.0), "darkwood")
        mb.box((fx - side * 2.55, ym, zf + 4.55), (0.08, y1 - y0, 0.08), "darkwood")
    # side windows
    for yy, sgn in ((y0, -1), (y1, 1)):
        for f in (0.35, 0.7):
            xx = x_wall + side * depth * f
            mb.box((xx, yy + sgn * 0.03, zf + 1.5), (1.0, 0.04, 1.2), "window")
    # porch along the front, facing the street (-side direction)
    porch_x = fx - side * 0.08
    pm = MB(name + "_Porch")
    porch_on_x(pm, y0 - 0.1, y1 + 0.1, porch_x, porch_depth, zf, 3.3 if not two_story else 3.45, -side)
    pm.finish(coll)
    ob = mb.finish(coll)
    if sign:
        sx = fx - side * 0.16
        sg = MB(name + "_Sign", collider="none")
        sg.box((sx, ym, zf + height + front_extra * 0.45), (0.06, min(y1 - y0 - 1.0, 8.0), 1.0), "sign")
        sg.finish(coll)
        sign_text(coll, sign, (sx - side * 0.05, ym, zf + height + front_extra * 0.45), math.radians(90) * (-side), 0.62, name + "_SignText")
    return ob

def porch_on_x(mb, y0, y1, x_front, depth, zf, roof_z, facing):
    """boardwalk along a facade that faces +x (facing=1) or -x (facing=-1)"""
    xm = x_front + facing * depth / 2
    mb.box((xm, (y0 + y1) / 2, zf / 2), (depth, y1 - y0, zf), "planks")
    mb.box((x_front + facing * (depth + 0.3), (y0 + y1) / 2, zf / 4), (0.6, y1 - y0, zf / 2), "planks")
    n = max(2, int((y1 - y0) / 3.0) + 1)
    px = x_front + facing * (depth - 0.15)
    for i in range(n):
        py = y0 + 0.15 + (y1 - y0 - 0.3) * i / (n - 1)
        mb.box((px, py, (zf + roof_z) / 2), (0.16, 0.16, roof_z - zf), "darkwood")
        if i < n - 1 and i != n // 2 - 0 and (n < 3 or i != (n - 1) // 2):
            mb.box((px, py + (y1 - y0 - 0.3) / (n - 1) / 2, zf + 0.9), (0.06, (y1 - y0 - 0.3) / (n - 1) - 0.16, 0.08), "darkwood")
    x_out = x_front + facing * (depth + 0.2)
    pts = [(x_front, y1 + 0.1, roof_z + 0.5), (x_front, y0 - 0.1, roof_z + 0.5), (x_out, y0 - 0.1, roof_z), (x_out, y1 + 0.1, roof_z)]
    if facing < 0: pts = list(reversed(pts))
    mb.quad(pts, "shingles")
    mb.quad([(p[0], p[1], p[2] - 0.06) for p in reversed(pts)], "darkwood")

def barn(coll, name, x0, y0, w, d, h, side):
    mb = MB(name)
    x1 = x0 + side * d
    lo, hi = min(x0, x1), max(x0, x1)
    mb.box(((lo + hi) / 2, y0 + w / 2, h / 2), (hi - lo, w, h), "paint_red", top=False)
    # big gambrel-ish roof
    ym = y0 + w / 2
    for (ya, yb_, za, zb) in [(y0 - 0.3, y0 + w * 0.22, h, h + 2.2), (y0 + w * 0.22, ym, h + 2.2, h + 3.2), (ym, y0 + w * 0.78, h + 3.2, h + 2.2), (y0 + w * 0.78, y0 + w + 0.3, h + 2.2, h)]:
        mb.quad([(lo - 0.3, ya, za), (hi + 0.3, ya, za), (hi + 0.3, yb_, zb), (lo - 0.3, yb_, zb)], "shingles")
    # gable ends
    for xe, flip in ((lo, -1), (hi, 1)):
        pts = [(xe, y0, h), (xe, y0 + w * 0.22, h + 2.2), (xe, ym, h + 3.2), (xe, y0 + w * 0.78, h + 2.2), (xe, y0 + w, h)]
        if flip > 0: pts = list(reversed(pts))
        f = mb.bm.faces.new([mb.bm.verts.new(Vector(p)) for p in pts]); f.material_index = mb.m("paint_red")
    # big doors with white X braces facing the street
    fx = x0 - side * 0.06
    mb.box((fx, ym, 1.7), (0.08, 3.6, 3.4), "darkwood")
    for k in (-1, 1):
        mb.box((fx - side * 0.04, ym, 1.7), (0.05, 0.14, 4.6), "paint_cream", rot=0)
    mb.box((fx - side * 0.04, ym, 3.5), (0.05, 3.9, 0.16), "paint_cream")
    sign_text(coll, "LIVERY", (fx - side * 0.1, ym, h + 0.8), math.radians(90) * (-side), 0.9, name + "_SignText")
    return mb.finish(coll)

def adobe_house(coll, name, cx, cy, w, d, h, rot=0.0):
    mb = MB(name)
    mb.box((cx, cy, h / 2), (w, d, h), "adobe", rot=rot)
    # parapet + protruding vigas (roof beams)
    R_ = Matrix.Rotation(rot, 3, "Z")
    for k in range(int(w / 0.9)):
        off = R_ @ Vector((-w / 2 + 0.45 + k * 0.9, d / 2 + 0.25, 0))
        mb.cyl((cx + off.x, cy + off.y, h - 0.5), 0.09, 0.0, "darkwood", segs=6) if False else None
        mb.box((cx + off.x, cy + off.y, h - 0.45), (0.16, 0.6, 0.16), "darkwood", rot=rot)
    door = R_ @ Vector((0, -d / 2 - 0.02, 0))
    mb.box((cx + door.x, cy + door.y, 1.0), (1.0, 0.06, 2.0), "darkwood", rot=rot)
    for sx in (-1, 1):
        wv = R_ @ Vector((sx * w * 0.28, -d / 2 - 0.02, 0))
        mb.box((cx + wv.x, cy + wv.y, 1.5), (0.8, 0.05, 0.9), "window", rot=rot)
    return mb.finish(coll)

def church(coll, cx, cy):
    """the mission: adobe nave, curved parapet front, arched door, bell tower with a dome, cross"""
    mb = MB("Mission")
    W, L, H = 11.0, 22.0, 8.0
    y_front = cy - L / 2
    mb.box((cx, cy, H / 2), (W, L, H), "adobe")
    mb.quad([(cx - W / 2, cy - L / 2, H), (cx + W / 2, cy - L / 2, H), (cx + W / 2, cy + L / 2, H), (cx - W / 2, cy + L / 2, H)], "adobe")
    # front facade: curved parapet (profile built as a polygon in the x-z plane, extruded 0.8 m)
    prof = []
    for i in range(25):
        t = i / 24; x = -W / 2 - 0.4 + (W + 0.8) * t
        bump = 3.2 * math.exp(-((t - 0.5) / 0.22) ** 2) + 0.8 * math.exp(-((t - 0.2) / 0.08) ** 2) + 0.8 * math.exp(-((t - 0.8) / 0.08) ** 2)
        prof.append((x, H + bump))
    poly = [(-W / 2 - 0.4, 0)] + prof + [(W / 2 + 0.4, 0)]
    front_f = []
    for yy in (y_front - 0.8, y_front):
        vs = [mb.bm.verts.new(Vector((cx + x, yy, z))) for x, z in poly]
        front_f.append(vs)
    n = len(poly); mi = mb.m("adobe")
    f = mb.bm.faces.new(list(reversed(front_f[0]))); f.material_index = mi
    f = mb.bm.faces.new(front_f[1]); f.material_index = mi
    for i in range(n):
        f = mb.bm.faces.new([front_f[0][i], front_f[0][(i + 1) % n], front_f[1][(i + 1) % n], front_f[1][i]]); f.material_index = mi
    # arched doorway (dark recess) + door
    mb.box((cx, y_front - 0.85, 1.8), (2.2, 0.1, 3.6), "darkwood")
    mb.cyl((cx, y_front - 0.83, 3.6), 1.1, 0.0, "darkwood", segs=12, caps=True, axis="y") if False else None
    arch = [mb.bm.verts.new(Vector((cx + 1.1 * math.cos(a), y_front - 0.86, 3.6 + 1.1 * math.sin(a)))) for a in [math.pi * i / 12 for i in range(13)]]
    f = mb.bm.faces.new(arch); f.material_index = mb.m("darkwood")
    # round window
    rw = [mb.bm.verts.new(Vector((cx + 0.7 * math.cos(a), y_front - 0.86, 7.0 + 0.7 * math.sin(a)))) for a in [2 * math.pi * i / 16 for i in range(16)]]
    f = mb.bm.faces.new(rw); f.material_index = mb.m("window")
    # bell tower on the left front corner
    tx, ty = cx - W / 2 - 1.6, y_front + 1.6
    mb.box((tx, ty, 6.5), (3.4, 3.4, 13.0), "adobe")
    mb.box((tx, ty, 13.4), (3.8, 3.8, 0.4), "adobe")
    for sx, sy in ((0, -1.71), (0, 1.71), (-1.71, 0), (1.71, 0)):        # bell openings (dark arches)
        mb.box((tx + sx, ty + sy, 11.4), (1.2 if sx == 0 else 0.05, 0.05 if sx == 0 else 1.2, 2.0), "window")
    mb.box((tx, ty, 14.6), (2.6, 2.6, 2.0), "adobe")
    # dome
    rings = []
    for k in range(7):
        t = k / 6; z = 15.6 + 1.6 * math.sin(t * math.pi / 2); r = 1.4 * math.cos(t * math.pi / 2) + 0.01
        rings.append([mb.bm.verts.new(Vector((tx + r * math.cos(a), ty + r * math.sin(a), z))) for a in [2 * math.pi * i / 16 for i in range(16)]])
    md = mb.m("adobe")
    for k in range(6):
        for i in range(16):
            f = mb.bm.faces.new([rings[k][i], rings[k][(i + 1) % 16], rings[k + 1][(i + 1) % 16], rings[k + 1][i]]); f.material_index = md
    # crosses
    for (x, y, z, s) in ((tx, ty, 17.2, 1.0), (cx, y_front - 0.4, H + 3.2, 0.8)):
        mb.box((x, y, z + 0.6 * s), (0.12, 0.12, 1.4 * s), "iron")
        mb.box((x, y, z + 0.85 * s), (0.7 * s, 0.12, 0.12), "iron")
    # bell
    mb.cyl((tx, ty, 11.0), 0.45, 0.8, "bell", segs=12, r2=0.25)
    # side buttresses
    for yy in (cy - 4, cy + 4):
        for sx in (-1, 1):
            mb.box((cx + sx * (W / 2 + 0.5), yy, 2.5), (1.0, 1.4, 5.0), "adobe")
    return mb.finish(coll)

def fountain(coll, cx, cy):
    mb = MB("Fountain")
    mb.cyl((cx, cy, 0), 3.2, 0.7, "stone", segs=24)
    mb.cyl((cx, cy, 0.55), 2.9, 0.08, "water", segs=24, caps=True)
    mb.cyl((cx, cy, 0.7), 0.5, 1.6, "stone", segs=12)
    mb.cyl((cx, cy, 2.3), 1.2, 0.25, "stone", segs=16)
    mb.cyl((cx, cy, 2.55), 0.25, 0.9, "stone", segs=10, r2=0.12)
    return mb.finish(coll)

def windmill(coll, x, y):
    mb = MB("Windmill")
    for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
        a = Vector((x + sx * 1.6, y + sy * 1.6, 0)); b = Vector((x + sx * 0.35, y + sy * 0.35, 11))
        mid = (a + b) / 2; d = b - a
        ob_len = d.length
        rot = Vector((0, 0, 1)).rotation_difference(d.normalized()).to_matrix()
        r = mb.box((0, 0, 0), (0.12, 0.12, ob_len), "rust")
        for f in r:
            for v in f.verts:
                if not v.tag:
                    v.co = mid + rot @ v.co; v.tag = True
    for z in (3, 6, 9):
        s = 1.6 - (1.25 * z / 11)
        mb.box((x, y - s, z), (2 * s, 0.06, 0.06), "rust"); mb.box((x, y + s, z), (2 * s, 0.06, 0.06), "rust")
        mb.box((x - s, y, z), (0.06, 2 * s, 0.06), "rust"); mb.box((x + s, y, z), (0.06, 2 * s, 0.06), "rust")
    mb.box((x, y, 11.3), (0.9, 0.9, 0.6), "rust")
    for k in range(14):                                   # the fan
        a = 2 * math.pi * k / 14
        mb.box((x - 0.7 + 1.3 * math.cos(a) * 0.5, y + 1.3 * math.sin(a), 11.6 + 1.3 * math.cos(a)), (0.03, 0.35, 1.3), "rust", rot=0)
    mb.box((x + 1.6, y, 11.6), (2.4, 0.04, 0.9), "rust")   # tail vane
    for f in mb.bm.faces:
        for v in f.verts: v.tag = False
    ob = mb.finish(coll); ob["collider"] = "box"
    return ob

def water_tower(coll, x, y):
    mb = MB("WaterTower")
    for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
        mb.box((x + sx * 1.3, y + sy * 1.3, 3.0), (0.25, 0.25, 6.0), "darkwood")
    mb.box((x, y, 6.1), (3.2, 3.2, 0.2), "planks")
    mb.cyl((x, y, 6.2), 1.9, 3.2, "planks", segs=16)
    mb.cyl((x, y, 9.4), 2.0, 1.0, "shingles", segs=16, r2=0.1)
    for z in (6.8, 8.6): mb.cyl((x, y, z), 1.93, 0.12, "iron", segs=16, caps=False)
    return mb.finish(coll)

def cactus(mb, x, y, h, rng):
    mb.cyl((x, y, 0), 0.22, h, "cactus", segs=8, r2=0.18)
    for k in range(rng.randint(1, 2)):
        s = 1 if k == 0 else -1; z = h * rng.uniform(0.35, 0.6); L = rng.uniform(0.4, 0.7)
        mb.cyl((x, y, z), 0.14, L, "cactus", segs=6, axis="x" if s > 0 else "x") if False else None
        mb.box((x + s * (0.22 + L / 2), y, z), (L, 0.26, 0.26), "cactus")
        mb.cyl((x + s * (0.22 + L), y, z), 0.14, h * 0.35, "cactus", segs=6, r2=0.11)

def tree(mb, x, y, h, rng):
    mb.cyl((x, y, 0), 0.22, h * 0.55, "darkwood", segs=7, r2=0.15)
    for k in range(5):
        cx = x + rng.uniform(-1.2, 1.2); cy = y + rng.uniform(-1.2, 1.2); cz = h * rng.uniform(0.6, 0.9)
        r = bmesh.ops.create_icosphere(mb.bm, subdivisions=1, radius=rng.uniform(1.0, 1.6))
        mi = mb.m("leaves")
        for v in r["verts"]: v.co = Vector((cx, cy, cz)) + Vector((v.co.x, v.co.y, v.co.z * 0.75))
        for f in {f for v in r["verts"] for f in v.link_faces}: f.material_index = mi

def mesa(mb, cx, cy, rw, rd, h, rng, segs=20):
    """a flat-topped rock formation: noisy footprint, near-vertical sides, layered bands"""
    rad = [1 + rng.uniform(-0.18, 0.18) for _ in range(segs)]
    rad = [(rad[i - 1] + rad[i] + rad[(i + 1) % segs]) / 3 for i in range(segs)]
    layers = [(0, 1.25), (h * 0.25, 1.08), (h * 0.55, 1.0), (h * 0.9, 0.97), (h, 0.92)]
    rings = []
    for z, s in layers:
        rings.append([mb.bm.verts.new(Vector((cx + rw * rad[i] * s * math.cos(2 * math.pi * i / segs) + rng.uniform(-1, 1), cy + rd * rad[i] * s * math.sin(2 * math.pi * i / segs) + rng.uniform(-1, 1), z + rng.uniform(-0.6, 0.6) * (z > 0)))) for i in range(segs)])
    mi = mb.m("rock")
    for k in range(len(rings) - 1):
        for i in range(segs):
            f = mb.bm.faces.new([rings[k][i], rings[k][(i + 1) % segs], rings[k + 1][(i + 1) % segs], rings[k + 1][i]]); f.material_index = mi
    f = mb.bm.faces.new(rings[-1]); f.material_index = mi

# ------------------------------------------------------------------ the town
def build_town():
    sc = bpy.data.scenes.get("DE_Town") or bpy.data.scenes.new("DE_Town")
    bpy.context.window.scene = sc
    for o in list(sc.objects): bpy.data.objects.remove(o, do_unlink=True)
    coll = sc.collection
    layout = {"spawns": [], "lights": [], "glass": [], "books": {}, "props": []}

    # ---- ground: big terrain with gentle dunes outside the town, flat where people walk
    g = MB("Ground")
    N = 64; S = 420.0; ox, oy = 0, 40
    vs = []
    def height(x, y):
        # flat town core (street + plaza), dunes outside
        dx = max(0, abs(x) - 22); dy = max(0, y - 112) + max(0, -62 - y)
        d = math.hypot(dx, dy)
        n = math.sin(x * 0.045) * math.cos(y * 0.038) * 2.2 + math.sin(x * 0.11 + 1.3) * 0.6 + math.cos(y * 0.09 + 0.4) * 0.7
        return max(0.0, min(1.0, d / 30.0)) * n * 1.6 + (d > 60) * (d - 60) * 0.04
    grid = []
    for j in range(N + 1):
        row = []
        for i in range(N + 1):
            x = ox - S / 2 + S * i / N; y = oy - S / 2 + S * j / N
            row.append(g.bm.verts.new(Vector((x, y, height(x, y)))))
        grid.append(row)
    for j in range(N):
        for i in range(N):
            f = g.bm.faces.new([grid[j][i], grid[j][i + 1], grid[j + 1][i + 1], grid[j + 1][i]]); f.material_index = g.m("sand")
    g.finish(coll)
    # street + plaza dirt surface (slightly above the sand) with wheel ruts
    st = MB("Street")
    st.quad([(-8, -62, 0.02), (8, -62, 0.02), (8, 52, 0.02), (-8, 52, 0.02)], "dirt")
    st.quad([(-22, 52, 0.02), (22, 52, 0.02), (22, 96, 0.02), (-22, 96, 0.02)], "dirt")
    st.finish(coll)

    # ---- Main Street: west side (x<0) and east side (x>0); fronts at x = -8 / +8
    W = [("Livery", None), ("GeneralStore", "GENERAL STORE", "paint_green", 9, False), ("Saloon", "SALOON", "paint_red", 13, True),
         ("Bank", "BANK", "paint_cream", 9, False), ("Assay", "ASSAY OFFICE", "paint_blue", 8, False)]
    E = [("Sheriff", "SHERIFF", "paint_cream", 8, False), ("Hotel", "HOTEL", "paint_blue", 14, True), ("Barber", "BARBER", "paint_red", 7, False),
         ("Undertaker", "UNDERTAKER", "paint_green", 8, False), ("Telegraph", "TELEGRAPH", "paint_cream", 7, False)]
    y = -54
    saloon = None
    for spec in W:
        if spec[0] == "Livery":
            barn(coll, "Livery", -9.5, y, 12, 14, 6.0, -1); y += 12 + 3.5; continue
        name, sign, paint, w, two = spec
        door_open = name == "Saloon"
        ob = building(coll, name, -10.8, y, y + w, 11 if not two else 14, 3.6 if not two else 6.4, -1, paint, sign=sign, two_story=two, door_open=door_open)
        if name == "Saloon": saloon = (y, y + w)
        y += w + 3.0
    y = -50
    for name, sign, paint, w, two in E:
        building(coll, name, 10.8, y, y + w, 11 if not two else 14, 3.6 if not two else 6.4, 1, paint, sign=sign, two_story=two)
        y += w + 3.2

    # ---- the saloon inside: bar, back shelves, stairs, open swinging-door gap (the building has no front door)
    sy0, sy1 = saloon
    sm = MB("SaloonInside")
    zf = 0.45
    sm.box((-17.0, (sy0 + sy1) / 2, zf + 0.02), (11.8, sy1 - sy0 - 0.2, 0.04), "planks")        # floor
    sm.box((-21.5, sy0 + 4.5, zf + 0.55), (1.0, 6.5, 1.1), "darkwood")                          # bar counter
    sm.box((-21.5, sy0 + 4.5, zf + 1.12), (1.2, 6.7, 0.06), "darkwood")
    sm.box((-24.0, sy0 + 4.5, zf + 1.6), (0.4, 7.0, 3.2), "darkwood")                           # back shelves
    for z in (1.2, 1.8, 2.4): sm.box((-23.7, sy0 + 4.5, zf + z), (0.4, 7.0, 0.05), "planks")
    for k in range(8):                                                                          # stairs to the balcony level
        sm.box((-14.0 - k * 0.0, sy1 - 1.5 - k * 0.3, zf + 0.2 + k * 0.38), (1.6, 0.32, 0.38), "planks")
    sm.box((-17.0, (sy0 + sy1) / 2, zf + 3.2), (11.8, sy1 - sy0 - 0.2, 0.12), "planks")            # ceiling
    sm.finish(coll)
    # front window glass of the saloon (breakable)
    for yy in (sy0 + 2.6, sy1 - 2.6):
        layout["glass"].append({"min": [-10.92, yy - 0.7, zf + 0.65], "max": [-10.88, yy + 0.7, zf + 2.25]})
    layout["books"] = {"wave": [-9.0, sy0 + 1.2, zf, 90], "item": [-9.0, sy1 - 1.2, zf, 90]}
    # saloon furniture (physics)
    for k, (tx, ty) in enumerate([(-15.5, sy0 + 3.0), (-15.5, sy0 + 7.5), (-18.5, sy0 + 10.0), (-13.0, sy0 + 10.5)]):
        layout["props"].append({"type": "table", "pos": [tx, ty, zf]})
        for a in range(4):
            ang = a * math.pi / 2 + 0.3
            layout["props"].append({"type": "chair", "pos": [tx + 0.85 * math.cos(ang), ty + 0.85 * math.sin(ang), zf], "rot": math.degrees(ang) + 90})
    for k in range(6): layout["props"].append({"type": "bottle", "pos": [-21.5 + R.uniform(-0.2, 0.2), sy0 + 2 + k * 0.9, zf + 1.16]})
    layout["lights"].append({"pos": [-17.0, (sy0 + sy1) / 2, zf + 2.8], "color": [1.0, 0.72, 0.42], "range": 10, "intensity": 2.2})

    # ---- street props: barrels, crates, troughs, hitching posts, wagon
    pr = MB("StreetProps")
    for yy in range(-48, 46, 9):
        for side in (-1, 1):
            if R.random() < 0.55:
                layout["props"].append({"type": "barrel", "pos": [side * (7.6 + R.uniform(0, 0.4)), yy + R.uniform(-1, 1), 0.0]})
            if R.random() < 0.4:
                layout["props"].append({"type": "crate", "pos": [side * (7.4 + R.uniform(0, 0.5)), yy + 3 + R.uniform(-1, 1), 0.0], "rot": R.uniform(0, 90)})
            if R.random() < 0.35:   # hitching post
                pr.box((side * 6.6, yy + 4.5, 0.55), (0.12, 2.4, 0.1), "darkwood")
                for d in (-1.1, 1.1): pr.box((side * 6.6, yy + 4.5 + d, 0.55), (0.14, 0.14, 1.1), "darkwood")
            if R.random() < 0.25:   # water trough
                pr.box((side * 6.8, yy + 1.5, 0.35), (0.7, 2.0, 0.7), "planks")
                pr.box((side * 6.8, yy + 1.5, 0.62), (0.55, 1.85, 0.04), "water")
    # wagon (static) near the plaza entrance
    wx, wy = 4.5, 44
    pr.box((wx, wy, 1.2), (1.8, 4.0, 0.12), "planks")
    for sx in (-0.9, 0.9): pr.box((wx + sx, wy, 1.55), (0.08, 4.0, 0.6), "planks")
    for ey in (-2, 2): pr.box((wx, wy + ey, 1.55), (1.8, 0.08, 0.6), "planks")
    for sx in (-1.0, 1.0):
        for sy in (-1.4, 1.4):
            pr.cyl((wx + sx - 0.05, wy + sy, 0.62), 0.62, 0.1, "darkwood", segs=14, axis="x")
    # covered-wagon canvas hoops
    for k in range(5):
        yy = wy - 1.8 + k * 0.9
        arc = [pr.bm.verts.new(Vector((wx + 1.0 * math.cos(a), yy, 1.85 + 1.2 * math.sin(a)))) for a in [math.pi * i / 10 for i in range(11)]]
        arc2 = [pr.bm.verts.new(Vector((v.co.x, v.co.y + 0.9, v.co.z))) for v in arc]
        if k < 4:
            for i in range(10):
                f = pr.bm.faces.new([arc[i], arc2[i], arc2[i + 1], arc[i + 1]]); f.material_index = pr.m("canvas")
    pr.finish(coll)
    water_tower(coll, -22, -40)

    # ---- the mission plaza (north end): church, fountain, adobe houses, market stalls, trees, low walls
    church(coll, 0, 106)
    fountain(coll, 0, 74)
    houses = [(-17, 60, 8, 7, 4.0), (-17, 72, 7, 8, 3.6), (-16, 86, 9, 6, 4.2), (17, 62, 8, 8, 3.8), (17, 76, 7, 7, 4.4), (16, 88, 8, 6, 3.6)]
    for k, (x, y, w, d, h) in enumerate(houses):
        adobe_house(coll, f"Adobe{k}", x, y, w, d, h, rot=math.radians(90 if x < 0 else -90))
    mk = MB("Market")
    for k, (x, y) in enumerate([(-8, 66), (-8, 82), (8, 68), (8, 84)]):
        for sx in (-1.2, 1.2):
            for sy in (-1.0, 1.0): mk.box((x + sx, y + sy, 1.2), (0.1, 0.1, 2.4), "darkwood")
        mk.quad([(x - 1.5, y - 1.3, 2.3), (x + 1.5, y - 1.3, 2.3), (x + 1.5, y + 1.3, 2.7), (x - 1.5, y + 1.3, 2.7)], "canvas")
        mk.quad([(x - 1.5, y + 1.3, 2.68), (x + 1.5, y + 1.3, 2.68), (x + 1.5, y - 1.3, 2.28), (x - 1.5, y - 1.3, 2.28)], "canvas")
        mk.box((x, y, 0.45), (2.2, 1.0, 0.9), "planks")
        for b in range(3): layout["props"].append({"type": "crate", "pos": [x + R.uniform(-1.4, 1.4), y + 1.6, 0.0], "rot": R.uniform(0, 90)})
    # low adobe walls round the plaza with openings
    for (x0, y0, x1, y1) in [(-22, 52, -11, 52), (11, 52, 22, 52), (-22, 52, -22, 96), (22, 52, 22, 96), (-22, 96, -6, 96), (6, 96, 22, 96)]:
        cx, cy = (x0 + x1) / 2, (y0 + y1) / 2
        mk.box((cx, cy, 0.6), (abs(x1 - x0) + 0.5, abs(y1 - y0) + 0.5, 1.2), "adobe")
    mk.finish(coll)
    veg = MB("Vegetation", collider="none")
    for (x, y) in [(-12, 58), (12, 58), (-12, 92), (12, 92), (-5, 100), (5, 100)]: tree(veg, x, y, R.uniform(5, 7), R)
    for k in range(70):
        a = R.uniform(0, 2 * math.pi); r = R.uniform(30, 120)
        x, y = 0 + r * math.cos(a) * 0.8, 30 + r * math.sin(a) * 1.2
        if abs(x) < 24 and -62 < y < 112: continue
        cactus(veg, x, y, R.uniform(1.8, 3.6), R)
    veg.finish(coll)
    windmill(coll, 30, 64)

    # ---- mesas and distant ridges (backdrop, no collision)
    ms = MB("Mesas", collider="none")
    for k in range(14):
        a = 2 * math.pi * k / 14 + R.uniform(-0.15, 0.15); r = R.uniform(150, 200)
        mesa(ms, r * math.cos(a), 40 + r * math.sin(a) * 1.1, R.uniform(18, 40), R.uniform(14, 30), R.uniform(22, 55), R)
    ms.finish(coll)

    # ---- invisible walls round the playable area
    layout["bounds"] = {"min": [-34, -66, 0], "max": [34, 116, 30]}
    # ---- player start: middle of Main Street looking north to the mission
    layout["player"] = [0.0, -20.0, 0.05, 0.0]
    for (x, y) in [(-4, -58), (4, -58), (0, -60), (-3, 30), (3, 30), (-14, 70), (14, 70), (-14, 84), (14, 84), (0, 92), (-6, 60), (6, 60), (-5, 10), (5, -5)]:
        layout["spawns"].append([x, y, 0.05])
    for k, (x, y) in enumerate([(-5, -30), (5, -10), (-5, 10), (5, 30)]):
        layout["lights"].append({"pos": [x * 1.3, y, 3.6], "color": [1.0, 0.78, 0.5], "range": 7, "intensity": 0.9, "lamp": True})
    return sc, layout

# ------------------------------------------------------------------ physics props (meshes built once, placed many times)
def build_props():
    props = {}
    def to_data(mb, mass, collider):
        for f in mb.bm.faces:
            n = f.normal; ax = max(range(3), key=lambda i: abs(n[i]))
            for l in f.loops:
                p = l.vert.co
                u, v = (p.x, p.y) if ax == 2 else ((p.y, p.z) if ax == 0 else (p.x, p.z))
                l[mb.uv].uv = (u / 1.0, v / 1.0)
        d = mesh_data_bm(mb.bm, mb.mats)
        d.update({"mass": mass, "collider": collider})
        mb.bm.free()
        return d
    b = MB("barrel"); b.cyl((0, 0, 0), 0.30, 0.9, "darkwood", segs=12, r2=0.30)
    for z in (0.12, 0.45, 0.78): b.cyl((0, 0, z), 0.315, 0.05, "iron", segs=12, caps=False)
    props["barrel"] = to_data(b, 25, {"type": "capsule", "radius": 0.3, "height": 0.9})
    c = MB("crate"); c.box((0, 0, 0.35), (0.7, 0.7, 0.7), "planks", bottom=True)
    for z in (0.08, 0.62): c.box((0, 0, z), (0.72, 0.72, 0.08), "darkwood", top=False)
    props["crate"] = to_data(c, 12, {"type": "box", "size": [0.7, 0.7, 0.7], "center": [0, 0, 0.35]})
    t = MB("table"); t.cyl((0, 0, 0.72), 0.55, 0.05, "darkwood", segs=14); t.cyl((0, 0, 0), 0.07, 0.72, "darkwood", segs=8); t.cyl((0, 0, 0), 0.3, 0.04, "darkwood", segs=10)
    props["table"] = to_data(t, 18, {"type": "box", "size": [1.1, 1.1, 0.77], "center": [0, 0, 0.385]})
    ch = MB("chair"); ch.box((0, 0, 0.45), (0.42, 0.42, 0.05), "darkwood", bottom=True); ch.box((0, 0.19, 0.75), (0.42, 0.04, 0.55), "darkwood", bottom=True)
    for sx in (-0.18, 0.18):
        for sy in (-0.18, 0.18): ch.box((sx, sy, 0.22), (0.04, 0.04, 0.44), "darkwood", top=False)
    props["chair"] = to_data(ch, 5, {"type": "box", "size": [0.42, 0.42, 1.0], "center": [0, 0, 0.5]})
    bo = MB("bottle"); bo.cyl((0, 0, 0), 0.04, 0.2, "glass", segs=8); bo.cyl((0, 0, 0.2), 0.04, 0.08, "glass", segs=8, r2=0.015)
    props["bottle"] = to_data(bo, 0.4, {"type": "capsule", "radius": 0.04, "height": 0.28})
    return props

def mesh_data_bm(bm, mats):
    bm.verts.index_update()
    uvl = bm.loops.layers.uv.active
    verts, norms, uvs, tris, tmat = [], [], [], [], []
    key = {}
    bmesh.ops.triangulate(bm, faces=bm.faces)
    for f in bm.faces:
        n = f.normal
        tri = []
        for l in f.loops:
            uv = tuple(round(x, 4) for x in l[uvl].uv) if uvl else (0, 0)
            k = (l.vert.index, uv, tuple(round(x, 3) for x in n))
            if k not in key:
                key[k] = len(verts); verts.append([round(x, 4) for x in l.vert.co]); norms.append([round(x, 3) for x in n]); uvs.append(list(uv))
            tri.append(key[k])
        tris.append(tri); tmat.append(f.material_index)
    return {"materials": list(mats), "verts": verts, "normals": norms, "uvs": uvs, "tris": tris, "triMat": tmat}

def export_town(sc, layout, props):
    objs = []
    for ob in sc.objects:
        if ob.type != "MESH": continue
        bm = bmesh.new(); bm.from_mesh(ob.data); bm.transform(ob.matrix_world)
        if not bm.loops.layers.uv.active: bm.loops.layers.uv.new()
        d = mesh_data_bm(bm, [m.name[2:] for m in ob.data.materials]); bm.free()
        d["name"] = ob.name; d["collider"] = ob.get("collider", "mesh")
        objs.append(d)
    json.dump({"objects": objs}, open(os.path.join(OUT, "town.json"), "w"))
    json.dump(props, open(os.path.join(OUT, "props.json"), "w"))
    mats = {}
    for name in set(n for o in objs for n in o["materials"]) | set(n for p in props.values() for n in p["materials"]):
        key = name if name in TEXQ else TEXTURED_PAINT.get(name)
        mats[name] = {"tint": TINT.get(name, (0.6, 0.6, 0.6)), "albedo": os.path.relpath(tex_file(key, "_Color.jpg"), OUT) if key and tex_file(key, "_Color.jpg") else None,
                      "normal": os.path.relpath(tex_file(key, "_NormalGL.jpg"), OUT) if key and tex_file(key, "_NormalGL.jpg") else None,
                      "smooth": 0.85 if name in ("glass", "water", "bell") else 0.15, "metal": 0.6 if name in ("bell", "iron", "rust") else 0.0,
                      "emissive": name == "signtext" and False}
    layout["materials"] = mats
    json.dump(layout, open(os.path.join(OUT, "layout.json"), "w"), indent=1)
    tris = sum(len(o["tris"]) for o in objs)
    log("exported", len(objs), "objects", tris, "triangles")

# ------------------------------------------------------------------ renders (golden hour)
def render_town(sc):
    eng = [e.identifier for e in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items]
    sc.render.engine = "BLENDER_EEVEE_NEXT" if "BLENDER_EEVEE_NEXT" in eng else "BLENDER_EEVEE"
    sc.render.resolution_x = 1600; sc.render.resolution_y = 900
    try: sc.view_settings.view_transform = "AgX"
    except Exception: pass
    if not sc.world: sc.world = bpy.data.worlds.new("DE_TownSky")
    sc.world.use_nodes = True; nt = sc.world.node_tree
    bg = nt.nodes.get("Background")
    sky = nt.nodes.get("Sky Texture") or nt.nodes.new("ShaderNodeTexSky")
    try:
        sky.sky_type = "NISHITA"; sky.sun_elevation = math.radians(9); sky.sun_rotation = math.radians(235)
    except Exception: pass
    nt.links.new(sky.outputs[0], bg.inputs[0]); bg.inputs[1].default_value = 0.6
    sun = sc.objects.get("Sun") or bpy.data.objects.new("Sun", bpy.data.lights.new("Sun", "SUN"))
    if sun.name not in sc.collection.objects: sc.collection.objects.link(sun)
    sun.data.energy = 4.0; sun.data.color = (1.0, 0.78, 0.55); sun.rotation_euler = (math.radians(81), 0, math.radians(235 - 90))
    cam = sc.objects.get("TownCam") or bpy.data.objects.new("TownCam", bpy.data.cameras.new("TownCam"))
    if cam.name not in sc.collection.objects: sc.collection.objects.link(cam)
    sc.camera = cam; cam.data.lens = 24; cam.data.clip_end = 1000
    shots = [("street", (0, -45, 1.7), (0, 40, 2.5)), ("plaza", (12, 58, 2.0), (-4, 100, 6)), ("saloon", (6, -6, 1.7), (-12, -18, 2.5)),
             ("aerial", (40, -70, 45), (0, 30, 0)), ("mission", (-10, 66, 1.7), (-2, 106, 8))]
    files = []
    for nm, loc, tgt in shots:
        cam.location = loc
        d = Vector(tgt) - Vector(loc); cam.rotation_euler = d.to_track_quat("-Z", "Y").to_euler()
        f = os.path.join(OUT, f"town_{nm}.png"); sc.render.filepath = f
        bpy.ops.render.render(write_still=True); files.append(f)
    return files

open(os.path.join(OUT, "log.txt"), "w").write("")
try:
    fetch_textures()
    sc, layout = build_town()
    props = build_props()
    export_town(sc, layout, props)
    if STAGE in ("all", "render"): render_town(sc)
    log("ok")
except Exception:
    import traceback; log(traceback.format_exc())
