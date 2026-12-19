"""Deadeye's snake oil bottle: an 1880s patent-medicine bottle (square shoulders, long neck, lip, cork) in pale aqua glass with a
paper label - modeled in Blender (bpy), written as a static Deadeye mesh (mod/Deadeye/Props/Prop_SnakeOil.deg, metres, Y up,
+Z front) with one 1024 atlas: label art (left), glass, cork. Also renders a preview.
python snakeoil.py [preview.png]"""
import bpy, bmesh, math, os, struct, sys
import numpy as np
from mathutils import Vector
from PIL import Image, ImageDraw, ImageFont, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__)); ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
TEX = os.path.join(HERE, "textures_src", "DE_SnakeOil.png"); OUT = os.path.join(ROOT, "mod", "Deadeye", "Props", "Prop_SnakeOil.deg")
PREV = sys.argv[-1] if sys.argv[-1].endswith(".png") else "/tmp/snakeoil.png"
FONT = os.path.join(HERE, "props", "OldStandard-Bold.ttf"); FONTI = os.path.join(HERE, "props", "OldStandard-Italic.ttf"); FONTW = os.path.join(HERE, "props", "Ewert-Regular.ttf")

# ---------------------------------------------------------------- atlas: label 0..0.5 u, glass 0.5..1 top half, cork bottom half
S = 1024; rng = np.random.default_rng(7)
atlas = Image.new("RGB", (S, S))
# paper: warm, stained, darker edges
L = Image.new("RGB", (S // 2, S), (226, 206, 160)); a = np.asarray(L).astype(np.float32)
yy, xx = np.mgrid[0:S, 0:S // 2]; edge = np.minimum(np.minimum(xx, S // 2 - 1 - xx), np.minimum(yy, S - 1 - yy)) / 60.0
stain = np.asarray(Image.fromarray((rng.random((S // 16, S // 32)) * 255).astype(np.uint8)).resize((S // 2, S), Image.BICUBIC)).astype(np.float32) / 255
a *= (0.82 + 0.18 * np.clip(edge, 0, 1))[..., None] * (0.93 + 0.07 * stain[..., None])
L = Image.fromarray(np.clip(a, 0, 255).astype(np.uint8)); d = ImageDraw.Draw(L)
ink = (52, 28, 20); red = (128, 30, 22)
def ctext(y, t, f, fill=ink):
    w = d.textlength(t, font=f); d.text(((S // 2 - w) / 2, y), t, font=f, fill=fill)
d.rectangle([22, 22, S // 2 - 23, S - 23], outline=ink, width=5); d.rectangle([36, 36, S // 2 - 37, S - 37], outline=ink, width=2)
ctext(90, "DR. AMOS T. CLARK'S", ImageFont.truetype(FONTI, 34))
ctext(170, "GENUINE", ImageFont.truetype(FONT, 40), red)
ctext(230, "SNAKE", ImageFont.truetype(FONTW, 112), red)
ctext(360, "OIL", ImageFont.truetype(FONTW, 112), red)
d.line([90, 505, S // 2 - 90, 505], fill=ink, width=3)
ctext(525, "LINIMENT", ImageFont.truetype(FONT, 52))
f2 = ImageFont.truetype(FONTI, 27)
for i, t in enumerate(["For Rheumatism, Neuralgia,", "Sprains, Toothache, Lumbago", "& all Aches and Pains", "of Man and Beast"]): ctext(615 + i * 38, t, f2)
d.line([90, 790, S // 2 - 90, 790], fill=ink, width=3)
ctext(812, "PRICE 50 CENTS", ImageFont.truetype(FONT, 32)); ctext(870, "St. Louis, Missouri", ImageFont.truetype(FONTI, 26))
atlas.paste(L.filter(ImageFilter.GaussianBlur(0.6)), (0, 0))
# glass swatch (pale aqua with a little variation) and cork
g = np.zeros((S // 2, S // 2, 3), np.float32) + np.array([88, 132, 120], np.float32)
g *= (0.93 + 0.07 * rng.random((S // 2, S // 2, 1))); atlas.paste(Image.fromarray(g.astype(np.uint8)).filter(ImageFilter.GaussianBlur(3)), (S // 2, 0))
c = np.zeros((S // 2, S // 2, 3), np.float32) + np.array([118, 82, 50], np.float32)
c *= (0.7 + 0.45 * rng.random((S // 2, S // 2, 1))); atlas.paste(Image.fromarray(c.astype(np.uint8)).filter(ImageFilter.GaussianBlur(1.2)), (S // 2, S // 2))
atlas.save(TEX)

# ---------------------------------------------------------------- the bottle (Blender Z up while modeling; written Y up)
bpy.ops.wm.read_factory_settings(use_empty=True)
H = 0.155; W = 0.058; Dp = 0.036     # height, width, depth (m) - a 4 oz panel bottle
def body():
    bm = bmesh.new()
    # square-ish section with rounded corners, extruded up; shoulders taper to the neck
    def ring(z, hw, hd, r, n=8):
        pts = []
        for cx, cy, a0 in ((hw - r, hd - r, 0), (-hw + r, hd - r, 90), (-hw + r, -hd + r, 180), (hw - r, -hd + r, 270)):
            for k in range(n + 1):
                t = math.radians(a0 + 90 * k / n); pts.append((cx + r * math.cos(t), cy + r * math.sin(t), z))
        return pts
    prof = [(0.0, 1, 1, 0.006), (0.004, 1, 1, 0.006), (0.105, 1, 1, 0.006), (0.115, 0.92, 0.95, 0.008), (0.124, 0.62, 0.7, 0.012),
            (0.129, 0.33, 0.48, 0.0099), (0.132, 0.26, 0.4, 0.0074)]
    rings = []
    for z, sx, sy, r in prof: rings.append([bm.verts.new(p) for p in ring(z, W / 2 * sx, Dp / 2 * sy, r)])
    # neck (round) and lip
    for z, rad in ((0.134, 0.0075), (0.146, 0.0072), (0.147, 0.0092), (0.153, 0.0092), (0.154, 0.0072)):
        n = len(rings[0]); rings.append([bm.verts.new((rad * math.cos(2 * math.pi * k / n), rad * math.sin(2 * math.pi * k / n), z)) for k in range(n)])
    n = len(rings[0])
    for a_, b_ in zip(rings, rings[1:]):
        for k in range(n): bm.faces.new((a_[k], a_[(k + 1) % n], b_[(k + 1) % n], b_[k]))
    bm.faces.new(list(reversed(rings[0])))
    me = bpy.data.meshes.new("glass"); bm.to_mesh(me); bm.free(); return me
glass = bpy.data.objects.new("glass", body()); bpy.context.scene.collection.objects.link(glass)
bpy.ops.mesh.primitive_cylinder_add(vertices=24, radius=0.0068, depth=0.016, location=(0, 0, 0.158)); cork = bpy.context.object; cork.name = "cork"
cork.scale = (1, 1, 1); bpy.ops.object.transform_apply(scale=True)
# label: a slightly curved plane on the front (+Y in Blender = game's +Z front)
bm = bmesh.new(); cols = 12
grid = [[bm.verts.new(((i / cols - 0.5) * W * 0.92, Dp / 2 + 0.0007, 0.018 + j * 0.082)) for j in (0, 1)] for i in range(cols + 1)]
for i in range(cols): bm.faces.new((grid[i][0], grid[i + 1][0], grid[i + 1][1], grid[i][1]))
lme = bpy.data.meshes.new("label"); bm.to_mesh(lme); bm.free()
lab = bpy.data.objects.new("label", lme); bpy.context.scene.collection.objects.link(lab)
for o in (glass, cork, lab):
    bpy.context.view_layer.objects.active = o; o.select_set(True)

# ---------------------------------------------------------------- UVs into the atlas, then gather
def gather(o, region, mode):
    me = o.data; me.calc_loop_triangles()
    P, U, T = [], [], []
    for lt in me.loop_triangles:
        tri = []
        for li in lt.loops:
            v = me.vertices[me.loops[li].vertex_index].co
            if mode == "label": uv = (v.x / (W * 0.92) + 0.5, (v.z - 0.018) / 0.082)
            elif mode == "cork": uv = (0.5 + (math.atan2(v.y, v.x) / (2 * math.pi) + 0.5), (v.z - 0.15) / 0.016)
            else: uv = (0.5 + (v.x / W + 0.5), (v.z / 0.16))
            u0, v0, u1, v1 = region; uv = (u0 + (u1 - u0) * min(max((uv[0] % 1.0001) if mode != "label" else uv[0], 0), 1), v0 + (v1 - v0) * min(max(uv[1], 0), 1))
            tri.append(len(P)); P.append((v.x, v.y, v.z)); U.append(uv)
        T.append(tri)
    return P, U, T
def build(parts):
    P, U, T = [], [], []
    for p, u, t in parts:
        o = len(P); P += p; U += u; T += [[i + o for i in tr] for tr in t]
    P = np.array(P, np.float32); U = np.array(U, np.float32); T = np.array(T, np.int32)
    key = {}; P2, U2, remap = [], [], []
    for i in range(len(P)):
        k = (tuple(np.round(P[i], 5)), tuple(np.round(U[i], 4)))
        if k not in key: key[k] = len(P2); P2.append(P[i]); U2.append(U[i])
        remap.append(key[k])
    P, U, T = np.array(P2), np.array(U2), np.array(remap)[T]
    N = np.zeros_like(P); f = np.cross(P[T[:, 1]] - P[T[:, 0]], P[T[:, 2]] - P[T[:, 0]])
    for k in range(3): np.add.at(N, T[:, k], f)
    N /= np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-9)
    # Blender Z-up (front +Y) -> game Y-up (front +Z), centred on the glass's middle; left-handed: mirror x, winding outward
    Pg = np.stack([-P[:, 0], P[:, 2] - 0.077, P[:, 1]], 1); Ng = np.stack([-N[:, 0], N[:, 2], N[:, 1]], 1)
    return Pg, Ng, U, T[:, [0, 2, 1]]
def s_(x): b = x.encode(); return struct.pack("<i", len(b)) + b
def write(path, Pg, Ng, U, Tg):
    with open(path, "wb") as fh:
        fh.write(b"DEG1" + struct.pack("<i", 0) + struct.pack("<i", 0) + s_("DE_SnakeOil.png") + s_("") + struct.pack("<2fi", 0.12, 0.0, 0))
        fh.write(struct.pack("<2i", len(Pg), len(Tg)))
        fh.write(Pg.astype("<f4").tobytes()); fh.write(Ng.astype("<f4").tobytes()); fh.write(U.astype("<f4").tobytes())
        fh.write((b"\0" * 4 + struct.pack("<4f", 1, 0, 0, 0)) * len(Pg)); fh.write(Tg.astype("<i4").tobytes())
    print("wrote", path, len(Pg), "verts", len(Tg), "tris")
gl = build([gather(glass, (0.5, 0.52, 1.0, 0.98), "glass"), gather(lab, (0.0, 0.0, 0.5, 1.0), "label")])
ck = build([gather(cork, (0.5, 0.02, 1.0, 0.48), "cork")])
write(OUT, *gl); write(OUT.replace("Prop_SnakeOil.deg", "Prop_SnakeOilCork.deg"), *ck)
Pg = np.concatenate([gl[0], ck[0]]); U = np.concatenate([gl[2], ck[2]]); Tg = np.concatenate([gl[3], ck[3] + len(gl[0])])

# ---------------------------------------------------------------- preview: the written mesh, back in Blender
bpy.ops.wm.read_factory_settings(use_empty=True)
me = bpy.data.meshes.new("b"); Pb = np.stack([Pg[:, 0], Pg[:, 2], Pg[:, 1]], 1); me.from_pydata(Pb.tolist(), [], Tg.tolist()); me.update()
uvl = me.uv_layers.new(); lv = np.array([l.vertex_index for l in me.loops]); uvl.data.foreach_set("uv", U[lv].ravel())
for p in me.polygons: p.use_smooth = True
ob = bpy.data.objects.new("b", me); bpy.context.scene.collection.objects.link(ob)
m = bpy.data.materials.new("m"); m.use_nodes = True; nt = m.node_tree; b = nt.nodes["Principled BSDF"]
im = nt.nodes.new("ShaderNodeTexImage"); im.image = bpy.data.images.load(TEX); nt.links.new(im.outputs[0], b.inputs["Base Color"])
b.inputs["Roughness"].default_value = 0.12; ob.data.materials.append(m)
sc = bpy.context.scene; sc.render.engine = "CYCLES"; sc.cycles.samples = 48; sc.cycles.use_denoising = True
sc.render.resolution_x, sc.render.resolution_y = 800, 1000; sc.view_settings.view_transform = "AgX"
w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True; w.node_tree.nodes["Background"].inputs[0].default_value = (0.33, 0.27, 0.21, 1)
bpy.ops.mesh.primitive_plane_add(size=3, location=(0, 0, -0.08)); fl = bpy.context.object
fm = bpy.data.materials.new("f"); fm.use_nodes = True; fm.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.2, 0.13, 0.08, 1); fl.data.materials.append(fm)
for nm, loc, e in (("k", (0.4, 0.5, 0.5), 60), ("f", (-0.5, 0.3, 0.2), 20), ("r", (0, -0.6, 0.4), 40)):
    Ld = bpy.data.lights.new(nm, "AREA"); Ld.energy = e; Ld.size = 0.4; o = bpy.data.objects.new(nm, Ld); o.location = loc
    o.rotation_euler = (Vector((0, 0, 0)) - Vector(loc)).to_track_quat("-Z", "Y").to_euler(); sc.collection.objects.link(o)
cam = bpy.data.cameras.new("c"); cam.lens = 85; co = bpy.data.objects.new("c", cam); sc.collection.objects.link(co); sc.camera = co
co.location = (0.12, 0.42, 0.06); co.rotation_euler = (Vector((0, 0, 0.0)) - co.location).to_track_quat("-Z", "Y").to_euler()
sc.render.filepath = PREV; bpy.ops.render.render(write_still=True); print("preview", PREV)
