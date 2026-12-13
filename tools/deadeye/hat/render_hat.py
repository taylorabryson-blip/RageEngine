import bpy, math, os
from mathutils import Vector
H = os.path.dirname(os.path.abspath(__file__))
bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene
bpy.ops.wm.obj_import(filepath=os.path.join(H, "cowboy hat latest.obj"))
hat = [o for o in bpy.context.selected_objects if o.type == 'MESH']
m = bpy.data.materials.new("Hat"); m.use_nodes = True; nt = m.node_tree; b = nt.nodes["Principled BSDF"]
def tex(f, inp, non_color=True, normal=False):
    t = nt.nodes.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(os.path.join(H, "textures", f))
    if non_color: t.image.colorspace_settings.name = "Non-Color"
    if normal:
        n = nt.nodes.new("ShaderNodeNormalMap"); nt.links.new(t.outputs["Color"], n.inputs["Color"]); nt.links.new(n.outputs["Normal"], b.inputs["Normal"])
    else: nt.links.new(t.outputs["Color"], b.inputs[inp])
tex("cowboy_hat_cowboy_hat_BaseColor.png", "Base Color", False)
tex("cowboy_hat_cowboy_hat_Roughness.png", "Roughness")
tex("cowboy_hat_cowboy_hat_Metallic.png", "Metallic")
tex("cowboy_hat_cowboy_hat_Normal.png", None, normal=True)
for o in hat:
    o.data.materials.clear(); o.data.materials.append(m)
    for p in o.data.polygons: p.use_smooth = True
pts = [o.matrix_world @ Vector(c) for o in hat for c in o.bound_box]
mn = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts))); mx = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
c = (mn + mx) / 2; size = (mx - mn).length
print("hat size (Blender units):", tuple(round(v, 3) for v in (mx - mn)))
bpy.ops.mesh.primitive_plane_add(size=size * 6, location=(c.x, c.y, mn.z)); fl = bpy.context.object
wm = bpy.data.materials.new("Wood"); wm.use_nodes = True; wm.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.14, 0.07, 0.03, 1)
wm.node_tree.nodes["Principled BSDF"].inputs["Roughness"].default_value = 0.5; fl.data.materials.append(wm)
w = bpy.data.worlds.new("W"); sc.world = w; w.use_nodes = True; w.node_tree.nodes["Background"].inputs["Color"].default_value = (0.08, 0.045, 0.025, 1); w.node_tree.nodes["Background"].inputs["Strength"].default_value = 0.5
def area(loc, e, col):
    l = bpy.data.lights.new("L", "AREA"); l.size = size; l.energy = e * size * size * 40; l.color = col
    o = bpy.data.objects.new("L", l); o.location = loc; sc.collection.objects.link(o); o.rotation_euler = (c - Vector(loc)).to_track_quat('-Z', 'Y').to_euler(); o.visible_camera = False
area(c + Vector((size, -size, size * 1.2)), 12, (1, 0.82, 0.6)); area(c + Vector((-size, size * 0.8, size * 0.6)), 5, (1, 0.7, 0.45)); area(c + Vector((-size, -size, size * 0.3)), 2, (0.6, 0.7, 0.9))
cam = bpy.data.objects.new("C", bpy.data.cameras.new("C")); sc.collection.objects.link(cam); sc.camera = cam
cam.location = c + Vector((size * 0.9, -size * 1.5, size * 0.75)); cam.rotation_euler = (c - cam.location).to_track_quat('-Z', 'Y').to_euler(); cam.data.lens = 50
sc.render.engine = 'CYCLES'; sc.cycles.samples = 64; sc.cycles.use_denoising = True; sc.render.resolution_x, sc.render.resolution_y = 1200, 800
sc.view_settings.view_transform = 'AgX'; sc.render.filepath = "/tmp/hat_render.png"; bpy.ops.render.render(write_still=True); print("rendered")
