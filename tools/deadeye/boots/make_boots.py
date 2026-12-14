# Quest-ready cowboy boots from the user's high-detail boot: one left boot cut down to ~4,000 triangles, mirrored for the right,
# sized to a real boot (32 cm tall), exported as FBX for Unity; then a render of the boots with the user's cowboy hat.
import bpy, math, os, sys
from mathutils import Vector
H = os.path.dirname(os.path.abspath(__file__)); D = os.path.dirname(H)
bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene
if not os.path.exists(os.path.join(H, "leftboot_LWP.obj")):
    import zipfile; zipfile.ZipFile(os.path.join(H, "leftboot_source.zip")).extractall(H)   # the user's high-detail boot

def bounds(objs):
    pts = [o.matrix_world @ Vector(c) for o in objs for c in o.bound_box]
    mn = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts))); mx = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    return mn, mx
def material(name, folder, files):
    m = bpy.data.materials.new(name); m.use_nodes = True; nt = m.node_tree; b = nt.nodes["Principled BSDF"]
    for f, inp in files:
        t = nt.nodes.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(os.path.join(folder, f))
        if inp != "Base Color": t.image.colorspace_settings.name = "Non-Color"
        if inp == "Normal":
            n = nt.nodes.new("ShaderNodeNormalMap"); nt.links.new(t.outputs["Color"], n.inputs["Color"]); nt.links.new(n.outputs["Normal"], b.inputs["Normal"])
        else: nt.links.new(t.outputs["Color"], b.inputs[inp])
    return m

# ---- boots
bpy.ops.wm.obj_import(filepath=os.path.join(H, "leftboot_LWP.obj"))
boot = [o for o in bpy.context.selected_objects if o.type == 'MESH'][0]; boot.name = "CowboyBoot_L"
bpy.context.view_layer.objects.active = boot
tris = sum(len(p.vertices) - 2 for p in boot.data.polygons)
mod = boot.modifiers.new("Decimate", 'DECIMATE'); mod.ratio = min(1.0, 4000 / max(1, tris)); mod.use_collapse_triangulate = True
bpy.ops.object.modifier_apply(modifier=mod.name)
print("boot triangles:", tris, "->", sum(len(p.vertices) - 2 for p in boot.data.polygons))
mn, mx = bounds([boot]); s = 0.32 / (mx.z - mn.z)                          # 32 cm tall
boot.scale = (s, s, s); bpy.ops.object.transform_apply(scale=True)
mn, mx = bounds([boot]); boot.location -= Vector(((mn.x + mx.x) / 2, (mn.y + mx.y) / 2, mn.z)); bpy.ops.object.transform_apply(location=True)
for p in boot.data.polygons: p.use_smooth = True
bm = material("Boot", os.path.join(H, "textures"), [("Boot_Albedo.png", "Base Color"), ("Boot_Roughness.png", "Roughness"), ("Boot_Normal.png", "Normal")])
boot.data.materials.clear(); boot.data.materials.append(bm)
right = boot.copy(); right.data = boot.data.copy(); right.name = "CowboyBoot_R"; sc.collection.objects.link(right)
right.scale.x = -1; bpy.ops.object.select_all(action='DESELECT'); right.select_set(True); bpy.context.view_layer.objects.active = right
bpy.ops.object.transform_apply(scale=True)
bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.mesh.flip_normals(); bpy.ops.object.mode_set(mode='OBJECT')
out = os.path.join(H, "out"); os.makedirs(out, exist_ok=True)
for o in (boot, right):
    bpy.ops.object.select_all(action='DESELECT'); o.select_set(True)
    bpy.ops.export_scene.fbx(filepath=os.path.join(out, o.name + ".fbx"), use_selection=True, apply_scale_options='FBX_SCALE_UNITS', axis_forward='-Z', axis_up='Y', mesh_smooth_type='FACE')
boot.location = (-0.08, 0, 0); right.location = (0.08, 0, 0)

# ---- the user's hat beside them
hd = os.path.join(D, "hat")
bpy.ops.wm.obj_import(filepath=os.path.join(hd, "cowboy hat latest.obj"))
hat = [o for o in bpy.context.selected_objects if o.type == 'MESH']
hm = material("Hat", os.path.join(hd, "textures"), [("cowboy_hat_cowboy_hat_BaseColor.png", "Base Color"), ("cowboy_hat_cowboy_hat_Roughness.png", "Roughness"), ("cowboy_hat_cowboy_hat_Metallic.png", "Metallic"), ("cowboy_hat_cowboy_hat_Normal.png", "Normal")])
for o in hat:
    o.data.materials.clear(); o.data.materials.append(hm)
    for p in o.data.polygons: p.use_smooth = True
mn, mx = bounds(hat); hs = 0.42 / max(mx.x - mn.x, mx.y - mn.y)              # a 42 cm brim
for o in hat: o.scale = (hs, hs, hs)
bpy.context.view_layer.update(); mn, mx = bounds(hat)
for o in hat: o.location += Vector((0.36 - (mn.x + mx.x) / 2, 0.05 - (mn.y + mx.y) / 2, -mn.z))
print("hat triangles:", sum(len(p.vertices) - 2 for o in hat for p in o.data.polygons))

# ---- render: warm saloon light on dark wood
allo = [boot, right] + hat; mn, mx = bounds(allo); c = (mn + mx) / 2; size = (mx - mn).length
bpy.ops.mesh.primitive_plane_add(size=size * 8, location=(c.x, c.y, 0)); fl = bpy.context.object
wm = bpy.data.materials.new("Wood"); wm.use_nodes = True; wb = wm.node_tree.nodes["Principled BSDF"]; wb.inputs["Base Color"].default_value = (0.05, 0.025, 0.012, 1); wb.inputs["Roughness"].default_value = 0.55; fl.data.materials.append(wm)
w = bpy.data.worlds.new("W"); sc.world = w; w.use_nodes = True; w.node_tree.nodes["Background"].inputs["Color"].default_value = (0.07, 0.04, 0.02, 1); w.node_tree.nodes["Background"].inputs["Strength"].default_value = 0.6
def area(loc, e, col):
    l = bpy.data.lights.new("L", "AREA"); l.size = size * 0.8; l.energy = e * size * size * 9; l.color = col
    o = bpy.data.objects.new("L", l); o.location = loc; sc.collection.objects.link(o); o.rotation_euler = (c - Vector(loc)).to_track_quat('-Z', 'Y').to_euler(); o.visible_camera = False
area(c + Vector((size * 0.8, -size, size * 1.1)), 14, (1, 0.82, 0.6)); area(c + Vector((-size, size * 0.6, size * 0.6)), 5, (1, 0.68, 0.42)); area(c + Vector((-size, -size, size * 0.2)), 2.5, (0.6, 0.7, 0.9))
cam = bpy.data.objects.new("C", bpy.data.cameras.new("C")); sc.collection.objects.link(cam); sc.camera = cam
cam.location = c + Vector((size * 0.2, -size * 1.45, size * 0.6)); cam.rotation_euler = (c - cam.location).to_track_quat('-Z', 'Y').to_euler(); cam.data.lens = 50
sc.render.engine = 'CYCLES'; sc.cycles.samples = 48; sc.cycles.use_denoising = True; sc.render.resolution_x, sc.render.resolution_y = 1200, 760
sc.view_settings.view_transform = 'AgX'; sc.render.filepath = sys.argv[-1]; bpy.ops.render.render(write_still=True); print("rendered")
