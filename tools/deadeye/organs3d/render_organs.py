# Deadeye organ art from real anatomy: BodyParts3D meshes (DBCLS, CC BY-SA 2.1 JP) via niuxito/human-body (CC BY-SA 4.0).
# Each organ is rendered from the front, white (the game tints it red or orange), with a bright rim, on a clear background.
# Output: renders/<Organ>.png + sizes.json (real width/height in metres).
import bpy, json, math, os, sys
from mathutils import Vector
HERE = os.path.dirname(os.path.abspath(__file__)); OUT = os.path.join(HERE, "renders"); os.makedirs(OUT, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
for k in ['car', 'dig', 'res', 'ner', 'uri']:
    bpy.ops.import_scene.gltf(filepath=f'/tmp/anat/{k}_plain.glb')

def meshes_of(name):
    o = bpy.data.objects.get(name)
    if o is None: return []
    return [c for c in [o] + list(o.children_recursive) if c.type == 'MESH']
def bounds(objs):
    pts = [o.matrix_world @ Vector(b) for o in objs for b in o.bound_box]
    mn = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts))); mx = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    return mn, mx

# the brain: every nervous-system part in the skull except the eyes and the nerves leaving it
brain = []
eye = set(meshes_of('FMA12513'))
for o in bpy.data.objects:
    if o.type != 'MESH' or o in eye: continue
    mn, mx = bounds([o]); c = (mn + mx) / 2; size = (mx - mn).length
    if c.z > 1.46 and abs(c.x) < 0.09 and -0.14 < c.y < 0.06 and size < 0.25 and abs(c.x) < 0.055 and (mx.x - mn.x) < 0.17 and o.name not in [m.name for m in meshes_of('FMA7394')]:
        brain.append(o)

ORGANS = {
    "Heart":   sum([meshes_of(n) for n in ['FMA7274', 'FMA3736', 'FMA3768', 'FMA4720']], []),
    "Lung":    meshes_of('FMA7370') + meshes_of('FMA7371'),
    "Liver":   meshes_of('FMA7197') + meshes_of('FMA7202'),
    "Stomach": meshes_of('FMA7148'),
    "Kidney":  meshes_of('FMA7205'),
    "Guts":    sum([meshes_of(n) for n in ['FMA14543nsn', 'FMA7207', 'FMA7208', 'FMA7206', 'FMA14542']], []),
    "Brain":   brain,
    "Eye":     list(eye),
    "Throat":  meshes_of('FMA7394'),
}
only = sys.argv[1:] or list(ORGANS)

# the look: a pale waxy surface with a bright rim, lit from the front and above
mat = bpy.data.materials.new("Organ"); mat.use_nodes = True; nt = mat.node_tree
b = nt.nodes["Principled BSDF"]; b.inputs["Base Color"].default_value = (0.92, 0.92, 0.92, 1); b.inputs["Roughness"].default_value = 0.38
b.inputs["Subsurface Weight"].default_value = 0.25; b.inputs["Coat Weight"].default_value = 0.4
lw = nt.nodes.new("ShaderNodeLayerWeight"); lw.inputs["Blend"].default_value = 0.35
ramp = nt.nodes.new("ShaderNodeValToRGB"); ramp.color_ramp.elements[0].position = 0.7; ramp.color_ramp.elements[1].position = 1.0
nt.links.new(lw.outputs["Facing"], ramp.inputs["Fac"]); nt.links.new(ramp.outputs["Color"], b.inputs["Emission Color"])
b.inputs["Emission Strength"].default_value = 0.55
for o in bpy.data.objects:
    if o.type == 'MESH':
        o.data.materials.clear(); o.data.materials.append(mat)
        for p in o.data.polygons: p.use_smooth = True
world = bpy.data.worlds.new("W"); sc.world = world; world.use_nodes = True
world.node_tree.nodes["Background"].inputs["Strength"].default_value = 0.12
def light(name, loc, energy, size):
    l = bpy.data.lights.new(name, "AREA"); l.energy = energy; l.size = size
    o = bpy.data.objects.new(name, l); o.location = loc; sc.collection.objects.link(o)
    d = Vector((0, 0, 1.3)) - Vector(loc); o.rotation_euler = d.to_track_quat('-Z', 'Y').to_euler(); return o
light("Key", (-0.6, -1.6, 2.2), 28, 1.2); light("Fill", (0.9, -1.4, 1.2), 9, 1.5); light("Rim", (0.0, 1.2, 1.8), 22, 1.0)
cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam")); sc.collection.objects.link(cam); sc.camera = cam
cam.data.type = 'ORTHO'; cam.rotation_euler = (math.radians(90), 0, 0)
sc.render.engine = 'CYCLES'; sc.cycles.device = 'CPU'; sc.cycles.samples = 48; sc.cycles.use_denoising = True
sc.render.film_transparent = True; sc.render.image_settings.color_mode = 'RGBA'
sc.view_settings.view_transform = 'AgX'; sc.view_settings.look = 'AgX - Medium High Contrast'
sizes = {}
for name in only:
    objs = ORGANS[name]
    if not objs: print("no meshes for", name); continue
    for o in bpy.data.objects:
        if o.type == 'MESH': o.hide_render = o not in objs
    mn, mx = bounds(objs); c = (mn + mx) / 2; w, h = mx.x - mn.x, mx.z - mn.z
    if name == "Eye":                                     # both eyeballs come as one part: frame the left one (image right)
        c.x = mn.x + w * 0.75; w = w * 0.5
    pad = 1.18
    cam.location = (c.x, mn.y - 1.0, c.z); cam.data.ortho_scale = max(w, h) * pad
    res = 512; sc.render.resolution_x = int(res * (w / max(w, h)) + 0.5) if w < h else res; sc.render.resolution_y = int(res * (h / max(w, h)) + 0.5) if h < w else res
    sc.render.resolution_x = max(64, sc.render.resolution_x); sc.render.resolution_y = max(64, sc.render.resolution_y)
    sc.render.filepath = os.path.join(OUT, name + ".png"); bpy.ops.render.render(write_still=True)
    sizes[name] = [round(w * pad, 4), round(h * pad, 4)]
    print("rendered", name, sizes[name], len(objs), "meshes")
old = json.load(open(os.path.join(HERE, "sizes.json"))) if os.path.exists(os.path.join(HERE, "sizes.json")) else {}
old.update(sizes); json.dump(old, open(os.path.join(HERE, "sizes.json"), "w"), indent=1)
