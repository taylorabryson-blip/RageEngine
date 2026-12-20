"""Render static Deadeye props (.deg) in a small studio. python prop_preview.py out.png Props/Prop_Cigar.deg [more.deg ...]"""
import bpy, sys, os, math, numpy as np
from mathutils import Vector
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
src = open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "map_preview.py")).read()
ns = {"bpy": bpy, "os": os, "np": np, "struct": __import__("struct"), "math": math, "Vector": Vector}
ns["ROOT"] = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..")); ns["TEX"] = os.path.join(ns["ROOT"], "tools", "deadeye", "textures_src")
exec(src[src.index("def read(p):"):src.index("bpy.ops.wm.read_factory_settings")], ns)
args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else sys.argv[1:]
out = args[0]
bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene
x = 0.0; size = 0.0
for f in args[1:]:
    g = ns["read"](os.path.join(ns["ROOT"], "mod", "Deadeye", f))
    me = bpy.data.meshes.new(f); me.from_pydata(ns["U2B"](g["P"]).tolist(), [], g["T"][:, [0, 2, 1]].tolist()); me.update()
    uv = me.uv_layers.new(); lv = np.empty(len(me.loops), int); me.loops.foreach_get("vertex_index", lv); uv.data.foreach_set("uv", g["UV"][lv].ravel())
    me.polygons.foreach_set("use_smooth", np.ones(len(me.polygons), bool))
    ob = bpy.data.objects.new(f, me); sc.collection.objects.link(ob); ob.data.materials.append(ns["material"](g))
    ext = np.ptp(g["P"], 0).max(); ob.location.x = x; x += ext * 1.3; size = max(size, ext)
bpy.ops.mesh.primitive_plane_add(size=5, location=(0, 0, -size * 0.6)); fl = bpy.context.object
fm = bpy.data.materials.new("f"); fm.use_nodes = True; fm.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.16, 0.1, 0.06, 1); fl.data.materials.append(fm)
w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True; w.node_tree.nodes["Background"].inputs[0].default_value = (0.3, 0.25, 0.2, 1)
for nm, loc, e in (("k", (1, -1, 1.2), 25), ("f", (-1, -0.6, 0.4), 8), ("r", (0, 1.2, 0.8), 15)):
    L = bpy.data.lights.new(nm, "AREA"); L.energy = e * (size / 0.15) ** 2; L.size = 0.6 * size / 0.15; o = bpy.data.objects.new(nm, L)
    o.location = Vector(loc) * size / 0.15 + Vector((x / 2, 0, 0)); o.rotation_euler = (Vector((x / 2, 0, 0)) - o.location).to_track_quat("-Z", "Y").to_euler(); sc.collection.objects.link(o)
cam = bpy.data.cameras.new("c"); cam.lens = 70; co = bpy.data.objects.new("c", cam); sc.collection.objects.link(co); sc.camera = co
cx = (x - size * 1.3) / 2; cam.lens = 50
co.location = (cx, -(x + size) * 1.25, size * 0.9); co.rotation_euler = (Vector((cx, 0, 0)) - co.location).to_track_quat("-Z", "Y").to_euler()
sc.render.engine = "CYCLES"; sc.cycles.samples = 48; sc.cycles.use_denoising = True; sc.render.resolution_x, sc.render.resolution_y = 1400, 800
sc.view_settings.view_transform = "AgX"; sc.render.filepath = out; bpy.ops.render.render(write_still=True); print("ok", out)
