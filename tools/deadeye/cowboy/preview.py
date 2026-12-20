"""Render Deadeye runtime garments (.deg) on a stand-in body, placed with the same bone fit Gear.cs uses in the game.
python preview.py out.png "<deg,tint r g b>;..." [--body NativeBody,NativeHead,NativeEyes] [--views front,three,back]"""
import bpy, struct, sys, os, math, numpy as np
from mathutils import Vector, Matrix

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", ".."))
GEAR = os.path.join(ROOT, "mod", "Deadeye", "Gear"); TEX = os.path.join(ROOT, "tools", "deadeye", "textures_src")

def read_deg(p):
    b = open(p, "rb").read(); o = [4]
    def i32(): v = struct.unpack_from("<i", b, o[0])[0]; o[0] += 4; return v
    def f32(n): v = struct.unpack_from(f"<{n}f", b, o[0]); o[0] += 4 * n; return v
    def s(): n = i32(); v = b[o[0]:o[0] + n].decode(); o[0] += n; return v
    refs = {}
    for _ in range(i32()): n = s(); refs[n] = np.array(f32(3))
    bones = [s() for _ in range(i32())]
    alb, nor = s(), s(); rough, metal = f32(2); cut = i32()
    nv, nt = i32(), i32()
    P = np.frombuffer(b, "<f4", nv * 3, o[0]).reshape(-1, 3); o[0] += nv * 12
    N = np.frombuffer(b, "<f4", nv * 3, o[0]).reshape(-1, 3); o[0] += nv * 12
    UV = np.frombuffer(b, "<f4", nv * 2, o[0]).reshape(-1, 2); o[0] += nv * 8
    o[0] += nv * 20
    BI = np.zeros((nv, 4), int); BW = np.zeros((nv, 4))
    q = o[0] - nv * 20
    for i in range(nv):
        BI[i] = struct.unpack_from("<4B", b, q + i * 20); BW[i] = struct.unpack_from("<4f", b, q + i * 20 + 4)
    T = np.frombuffer(b, "<i4", nt * 3, o[0]).reshape(-1, 3); o[0] += nt * 12
    bind = None
    if o[0] + 8 <= len(b) and b[o[0]:o[0] + 4] == b"BIND":
        n = struct.unpack_from("<i", b, o[0] + 4)[0]; bind = np.frombuffer(b, "<f4", n * 16, o[0] + 8).reshape(-1, 4, 4)
    return dict(bones=bones, BI=BI, BW=BW, bind=bind, refs=refs, alb=alb, nor=nor, rough=rough, metal=metal, cut=cut, P=P, N=N, UV=UV, T=T)

def fit(src, dst):
    """Affine least squares from the garment's bone positions to the stand-in body's (as Gear.Fit)."""
    k = [n for n in src if n in dst]
    X = np.array([np.append(src[n], 1) for n in k]); Y = np.array([dst[n] for n in k])
    A, *_ = np.linalg.lstsq(X, Y, rcond=None)
    return A.T   # 3x4

def mat_for(g, tint, alb=None):
    if MANNEQUIN and g.get("mannequin"):
        m = bpy.data.materials.new("mq"); m.use_nodes = True; b = m.node_tree.nodes["Principled BSDF"]
        b.inputs["Base Color"].default_value = tuple(float(x) for x in os.environ.get("MQ", "0.13 0.125 0.12").split()) + (1,); b.inputs["Roughness"].default_value = 0.55; return m
    m = bpy.data.materials.new(g["alb"] + str(tint)); m.use_nodes = True
    nt = m.node_tree; bsdf = nt.nodes["Principled BSDF"]
    img = nt.nodes.new("ShaderNodeTexImage"); img.image = bpy.data.images.load(os.path.join(TEX, alb or g["alb"]))
    mix = nt.nodes.new("ShaderNodeMix"); mix.data_type = "RGBA"; mix.blend_type = "MULTIPLY"; mix.inputs[0].default_value = 1
    nt.links.new(img.outputs[0], mix.inputs[6]); mix.inputs[7].default_value = (*tint, 1)
    nt.links.new(mix.outputs[2], bsdf.inputs["Base Color"])
    if g["cut"]:
        mth = nt.nodes.new("ShaderNodeMath"); mth.operation = "GREATER_THAN"; mth.inputs[1].default_value = 0.5
        nt.links.new(img.outputs[1], mth.inputs[0]); nt.links.new(mth.outputs[0], bsdf.inputs["Alpha"])
    if g["nor"] and os.path.exists(os.path.join(TEX, g["nor"])):
        ni = nt.nodes.new("ShaderNodeTexImage"); ni.image = bpy.data.images.load(os.path.join(TEX, g["nor"])); ni.image.colorspace_settings.name = "Non-Color"
        nm = nt.nodes.new("ShaderNodeNormalMap"); nt.links.new(ni.outputs[0], nm.inputs[1]); nt.links.new(nm.outputs[0], bsdf.inputs["Normal"])
    bsdf.inputs["Roughness"].default_value = g["rough"]; bsdf.inputs["Metallic"].default_value = g["metal"]
    return m

BODYB = None
def body_bones():
    global BODYB
    if BODYB is None:
        sys.path.insert(0, os.path.dirname(os.path.abspath(__file__))); import pack2deg as PK
        z, j = PK.load("/tmp/natives", "Nativeone__cep1_low.002")
        BODYB = {PK.HASH.get(h): np.linalg.inv(m.T) for h, m in zip(j["hashes"], z["BP"]) if PK.HASH.get(h)}
    return BODYB
def add(name, g, A, tint, alb=None):
    if g.get("bind") is not None:
        Bb = body_bones(); P = np.zeros_like(g["P"], dtype=float)
        sc = abs(np.linalg.det(A[:, :3])) ** (1 / 3)
        vias = []
        for i, bn in enumerate(g["bones"]):
            M = Bb[bn] @ g["bind"][i]; R = M[:3, :3] / abs(np.linalg.det(M[:3, :3])) ** (1 / 3)
            for _ in range(12): R = 0.5 * (R + np.linalg.inv(R).T)
            pg = np.linalg.inv(g["bind"][i])[:3, 3]; pb = Bb[bn][:3, 3]
            V = np.eye(4); V[:3, :3] = sc * R; V[:3, 3] = pb - sc * R @ pg; vias.append(V)
        Ph = np.c_[g["P"], np.ones(len(g["P"]))]
        for k in range(4):
            for i, M in enumerate(vias):
                m = g["BI"][:, k] == i
                P[m] += g["BW"][m, k][:, None] * (Ph[m] @ M.T)[:, :3]
        A = np.c_[vias[0][:3, :3], np.zeros(3)]
    else:
        P = (A[:, :3] @ g["P"].T).T + A[:, 3]
    # into Blender's Z-up: game space is Y up
    P = np.stack([-P[:, 0], -P[:, 2], P[:, 1]], 1) if UP == "y" else P
    me = bpy.data.meshes.new(name); me.from_pydata(P.tolist(), [], g["T"].tolist()); me.update()
    if np.linalg.det(A[:, :3]) < 0: me.flip_normals()
    uv = me.uv_layers.new()
    lv = np.array([l.vertex_index for l in me.loops]); uv.data.foreach_set("uv", g["UV"][lv].ravel())
    me.shade_smooth() if hasattr(me, "shade_smooth") else None
    ob = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(ob)
    ob.data.materials.append(mat_for(g, tint, alb)); ob.location.x += OFFSET; return ob

MANNEQUIN = False; OFFSET = 0.0
args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else sys.argv[1:]
out, items = args[0], args[1]
body = "NativeBody,NativeHead,NativeEyes"; views = "three,front,back"
for a in args[2:]:
    if a.startswith("--body="): body = a[7:]
    if a.startswith("--views="): views = a[8:]
bpy.ops.wm.read_factory_settings(use_empty=True)
ref = read_deg(os.path.join(GEAR, "HumanMale_NativeBody.deg"))
UP = "y"
# which way the stand-in faces: from its feet/hands geometry
figures = items.split("|")
for fi, fig in enumerate(figures):
    OFFSET = (fi - (len(figures) - 1) / 2) * 1.75
    bodyhere = body
    for it in fig.split(";"):
        if not it: continue
        if it.startswith("body="): bodyhere = it[5:]; continue
        parts = it.split(","); f = parts[0]; tint = tuple(float(x) for x in parts[1].split()) if len(parts) > 1 and parts[1] else (1, 1, 1)
        alb = parts[2] if len(parts) > 2 else None
        g = read_deg(os.path.join(GEAR, f if f.endswith(".deg") else "HumanMale_" + f + ".deg"))
        add(f, g, fit(g["refs"], ref["refs"]), tint, alb)
    for n in [x for x in bodyhere.split(",") if x]:
        MANNEQUIN = n.startswith("~"); n = n.lstrip("~")
        g = read_deg(os.path.join(GEAR, "HumanMale_" + n + ".deg")); g["mannequin"] = MANNEQUIN; add(n, g, fit(g["refs"], ref["refs"]), (1, 1, 1))
        MANNEQUIN = False

sc = bpy.context.scene
sc.render.engine = "CYCLES"; sc.cycles.device = "CPU"; sc.cycles.samples = 24; sc.cycles.use_denoising = True
try: sc.cycles.denoiser = "OPENIMAGEDENOISE"
except Exception: pass
sc.render.resolution_x, sc.render.resolution_y = int(os.environ.get("RES_X", 380 + 560 * len(figures))), int(os.environ.get("RES_Y", 1000))
sc.view_settings.view_transform = "AgX"
w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True; w.node_tree.nodes["Background"].inputs[0].default_value = (0.42, 0.38, 0.34, 1); w.node_tree.nodes["Background"].inputs[1].default_value = 0.6
for nm, loc, e in (("key", (2.5, -3, 3.2), 900), ("fill", (-3, -2, 1.5), 300), ("rim", (0, 3.5, 2.5), 500)):
    L = bpy.data.lights.new(nm, "AREA"); L.energy = e; L.size = 2.5; o = bpy.data.objects.new(nm, L); o.location = loc
    o.rotation_euler = (Vector((0, 0, 0.95)) - Vector(loc)).to_track_quat("-Z", "Y").to_euler(); sc.collection.objects.link(o)
# face direction: the game's +Z forward becomes Blender -Y
cams = {"front": (0, -1), "three": (0.65, -0.76), "back": (0, 1), "side": (1, 0)}
cam = bpy.data.cameras.new("c"); cam.lens = 60; co = bpy.data.objects.new("c", cam); sc.collection.objects.link(co); sc.camera = co
files = []
for v in views.split(","):
    dx, dy = cams[v]; d = 4.3 + 1.6 * (len(figures) - 1)
    co.location = (dx * d, dy * d, 1.05); co.rotation_euler = (Vector((0, 0, 0.92)) - co.location).to_track_quat("-Z", "Y").to_euler()
    fp = out.replace(".png", f"_{v}.png"); sc.render.filepath = fp; bpy.ops.render.render(write_still=True); files.append(fp)
print("rendered", files)
