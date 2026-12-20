"""Render a Deadeye runtime map (mod/Deadeye/Maps/<name>/<name>.txt + .deg files) in Blender, the way the game places it.
python map_preview.py NativeLands out.png [cam x y z look x y z lens] ... (several cameras: repeat the 7 numbers)"""
import bpy, os, sys, struct, math, numpy as np
from mathutils import Vector
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
TEX = os.path.join(ROOT, "tools", "deadeye", "textures_src")
name, out = sys.argv[-2 - 0] if False else None, None
args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else sys.argv[1:]
name, out = args[0], args[1]; cams = [float(x) for x in args[2:]]
MAP = os.path.join(ROOT, "mod", "Deadeye", "Maps", name)

def read(p):
    b = open(p, "rb").read(); o = [4]
    def i32(): v = struct.unpack_from("<i", b, o[0])[0]; o[0] += 4; return v
    def s(): n = i32(); v = b[o[0]:o[0] + n].decode(); o[0] += n; return v
    for _ in range(i32()): s(); o[0] += 12
    for _ in range(i32()): s()
    alb, nor = s(), s(); rough, metal = struct.unpack_from("<2f", b, o[0]); o[0] += 8; cut = i32()
    nv, nt = i32(), i32()
    P = np.frombuffer(b, "<f4", nv * 3, o[0]).reshape(-1, 3); o[0] += nv * 12
    N = np.frombuffer(b, "<f4", nv * 3, o[0]).reshape(-1, 3); o[0] += nv * 12
    UV = np.frombuffer(b, "<f4", nv * 2, o[0]).reshape(-1, 2); o[0] += nv * 8 + nv * 20
    T = np.frombuffer(b, "<i4", nt * 3, o[0]).reshape(-1, 3)
    return dict(P=P, N=N, UV=UV, T=T, alb=alb, nor=nor, rough=rough, metal=metal, cut=cut)

def U2B(P): return np.stack([P[:, 0], P[:, 2], P[:, 1]], 1)          # Unity (x, y up, z fwd) -> Blender (x, y fwd, z up): a mirror
mats = {}
def material(g):
    k = g["alb"] + "|" + g["nor"]
    if k in mats: return mats[k]
    m = bpy.data.materials.new(k); m.use_nodes = True; nt = m.node_tree; b = nt.nodes["Principled BSDF"]
    if g["alb"] and os.path.exists(os.path.join(TEX, g["alb"])):
        im = nt.nodes.new("ShaderNodeTexImage"); im.image = bpy.data.images.load(os.path.join(TEX, g["alb"])); nt.links.new(im.outputs[0], b.inputs["Base Color"])
        if g["cut"]: nt.links.new(im.outputs[1], b.inputs["Alpha"])
    else: b.inputs["Base Color"].default_value = (0.5, 0.35, 0.25, 1)
    if g["nor"] and os.path.exists(os.path.join(TEX, g["nor"])):
        ni = nt.nodes.new("ShaderNodeTexImage"); ni.image = bpy.data.images.load(os.path.join(TEX, g["nor"])); ni.image.colorspace_settings.name = "Non-Color"
        nm = nt.nodes.new("ShaderNodeNormalMap"); nt.links.new(ni.outputs[0], nm.inputs[1]); nt.links.new(nm.outputs[0], b.inputs["Normal"])
    b.inputs["Roughness"].default_value = g["rough"]; b.inputs["Metallic"].default_value = g["metal"]
    mats[k] = m; return m

bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
for line in open(os.path.join(MAP, name + ".txt")):
    p = line.split()
    if not p or p[0] != "MESH": continue
    g = read(os.path.join(MAP, p[1] + ".deg"))
    if len(g["T"]) == 0: continue
    me = bpy.data.meshes.new(p[1]); me.from_pydata(U2B(g["P"]).tolist(), [], g["T"][:, [0, 2, 1]].tolist()); me.update()
    uv = me.uv_layers.new(); lv = np.empty(len(me.loops), int); me.loops.foreach_get("vertex_index", lv); uv.data.foreach_set("uv", g["UV"][lv].ravel())
    me.polygons.foreach_set("use_smooth", np.ones(len(me.polygons), bool))
    ob = bpy.data.objects.new(p[1], me); sc.collection.objects.link(ob); ob.data.materials.append(material(g))
    x, y, z, yaw, s = map(float, p[2:7])
    ob.location = (x, z, y); ob.rotation_euler = (0, 0, -math.radians(yaw)); ob.scale = (s, s, s)
# sun + sky
sun = bpy.data.lights.new("sun", "SUN"); sun.energy = 3.2; sun.angle = math.radians(1.2)
SUN_EL = float(os.environ.get("SUN_EL", "38")); SUN_AZ = float(os.environ.get("SUN_AZ", "-38"))
so = bpy.data.objects.new("sun", sun); so.rotation_euler = (math.radians(90 - SUN_EL), 0, math.radians(SUN_AZ)); sc.collection.objects.link(so)
w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True
sky = w.node_tree.nodes.new("ShaderNodeTexSky")
try: sky.sky_type = "NISHITA"
except Exception: pass
try: sky.sun_elevation = math.radians(SUN_EL); sky.sun_rotation = math.radians(SUN_AZ + 180)
except Exception: pass
w.node_tree.links.new(sky.outputs[0], w.node_tree.nodes["Background"].inputs[0]); w.node_tree.nodes["Background"].inputs[1].default_value = 0.35
sc.render.engine = "CYCLES"; sc.cycles.samples = int(os.environ.get("SAMPLES", "20")); sc.cycles.use_denoising = True
sc.render.resolution_x, sc.render.resolution_y = int(os.environ.get("RES_X", "1600")), int(os.environ.get("RES_Y", "900")); sc.view_settings.view_transform = "AgX"; sc.view_settings.exposure = -0.6
cam = bpy.data.cameras.new("c"); co = bpy.data.objects.new("c", cam); sc.collection.objects.link(co); sc.camera = co; cam.clip_end = 5000
k = 0
while k + 7 <= len(cams):
    cx, cy, cz, lx, ly, lz, lens = cams[k:k + 7]; k += 7
    co.location = (cx, cz, cy); cam.lens = lens
    co.rotation_euler = (Vector((lx, lz, ly)) - co.location).to_track_quat("-Z", "Y").to_euler()
    sc.render.filepath = out.replace(".png", f"_{k // 7}.png"); bpy.ops.render.render(write_still=True)
print("done")
