# Deadeye props modeled in Blender: Snake Oil bottle and cigar. Exact profiles lofted into clean quad meshes with proper UVs.
# Exports GLB/FBX for Unity and renders previews with Cycles.   python3 props_blender.py [shot]
import bpy, bmesh, math, os, sys
from mathutils import Vector
HERE = os.path.dirname(os.path.abspath(__file__)); OUT = os.path.join(HERE, "out")
SHOT = sys.argv[1] if len(sys.argv) > 1 else "hero"
bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
SEG = 96

def ring_pt(a, b, n, z, i):
    t = 2 * math.pi * i / SEG; c, s = math.cos(t), math.sin(t); e = 2.0 / n
    return Vector((a * math.copysign(abs(c) ** e, c), b * math.copysign(abs(s) ** e, s), z))

def loft(name, rings, cap_bottom=False, cap_top=False, vscale=1.0, u_off=0.0):
    me = bpy.data.meshes.new(name); bm = bmesh.new(); uv = bm.loops.layers.uv.new("UVMap")
    rows = [[bm.verts.new(ring_pt(*r, i)) for i in range(SEG)] for r in rings]
    acc = [0.0]
    for k in range(1, len(rings)): acc.append(acc[-1] + (rows[k][0].co - rows[k - 1][0].co).length)
    for k in range(len(rings) - 1):
        for i in range(SEG):
            j = (i + 1) % SEG
            f = bm.faces.new((rows[k][i], rows[k][j], rows[k + 1][j], rows[k + 1][i]))
            us = [i / SEG, (i + 1) / SEG, (i + 1) / SEG, i / SEG]; vs = [acc[k], acc[k], acc[k + 1], acc[k + 1]]
            for l, uu, vv in zip(f.loops, us, vs): l[uv].uv = ((uu + u_off) % 1.0 if uu < 1 else 1.0 + u_off, vv * vscale)
    def cap(row, up):
        f = bm.faces.new(row if up else list(reversed(row)))
        for l in f.loops: l[uv].uv = (0.5 + l.vert.co.x * 8, 0.5 + l.vert.co.y * 8)
    if cap_bottom: cap(rows[0], False)
    if cap_top: cap(rows[-1], True)
    bm.normal_update(); bm.to_mesh(me); bm.free()
    ob = bpy.data.objects.new(name, me); sc.collection.objects.link(ob)
    for p in me.polygons: p.use_smooth = True
    return ob

def img(name):
    p = os.path.join(HERE, name); return bpy.data.images.load(p, check_existing=True)

def mat(name, base=(0.8, 0.8, 0.8, 1), rough=0.5, tex=None, trans=0.0, ior=1.45, emit=None, emit_str=0.0, metal=0.0, coat=0.0, bump=0.0, noise_bump=0.0):
    m = bpy.data.materials.new(name); m.use_nodes = True
    nt = m.node_tree; b = nt.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = base; b.inputs["Roughness"].default_value = rough
    b.inputs["Metallic"].default_value = metal; b.inputs["IOR"].default_value = ior
    b.inputs["Transmission Weight"].default_value = trans
    if coat: b.inputs["Coat Weight"].default_value = coat
    if tex:
        t = nt.nodes.new("ShaderNodeTexImage"); t.image = img(tex); nt.links.new(t.outputs["Color"], b.inputs["Base Color"])
    if bump and tex:                                  # surface relief from the texture itself (leaf veins, paper)
        bw = nt.nodes.new("ShaderNodeRGBToBW"); bp = nt.nodes.new("ShaderNodeBump"); bp.inputs["Strength"].default_value = bump; bp.inputs["Distance"].default_value = 0.0004
        nt.links.new(t.outputs["Color"], bw.inputs["Color"]); nt.links.new(bw.outputs["Val"], bp.inputs["Height"]); nt.links.new(bp.outputs["Normal"], b.inputs["Normal"])
    if noise_bump:                                    # crumbly ash
        nz = nt.nodes.new("ShaderNodeTexNoise"); nz.inputs["Scale"].default_value = 900.0; nz.inputs["Detail"].default_value = 6.0
        bp = nt.nodes.new("ShaderNodeBump"); bp.inputs["Strength"].default_value = noise_bump; bp.inputs["Distance"].default_value = 0.0006
        nt.links.new(nz.outputs["Fac"], bp.inputs["Height"]); nt.links.new(bp.outputs["Normal"], b.inputs["Normal"])
        cr = nt.nodes.new("ShaderNodeValToRGB"); cr.color_ramp.elements[0].color = (0.16, 0.155, 0.15, 1); cr.color_ramp.elements[1].color = (0.55, 0.53, 0.5, 1)
        nt.links.new(nz.outputs["Fac"], cr.inputs["Fac"]); nt.links.new(cr.outputs["Color"], b.inputs["Base Color"])
    if emit:
        b.inputs["Emission Color"].default_value = emit; b.inputs["Emission Strength"].default_value = emit_str
    return m

def put(ob, m):
    ob.data.materials.append(m); return ob

# ================================================================== SNAKE OIL BOTTLE (metres, Z up, base at 0, label faces -Y)
A, B = 0.032, 0.019
glass_r = [(A - .004, B - .004, 6, 0), (A - .0012, B - .0012, 7, .0015), (A - .0002, B - .0002, 8, .005), (A, B, 8, .009),
           (A, B, 8, .135), (A * .975, B * .985, 7.5, .142), (A * .9, B * .94, 6, .150), (A * .78, B * .86, 4.5, .158),
           (A * .62, B * .76, 3.4, .165), (A * .47, B * .66, 2.6, .171), (.0135, .0135, 2, .177), (.0122, .0122, 2, .182),
           (.0118, .0118, 2, .204), (.0128, .0128, 2, .2055), (.0138, .0138, 2, .208), (.0141, .0141, 2, .2115),
           (.0136, .0136, 2, .2148), (.0125, .0125, 2, .2162)]
bottle = loft("SnakeOil_Glass", glass_r, cap_bottom=True)
sol = bottle.modifiers.new("wall", "SOLIDIFY"); sol.thickness = 0.0022; sol.offset = -1; sol.use_even_offset = True
w = 0.0026
liq_r = [(A - .004 - w, B - .004 - w, 6, .0035), (A - w - .0012, B - w - .0012, 7, .005), (A - w, B - w, 8, .010),
         (A - w, B - w, 8, .135), (A * .975 - w, B * .985 - w, 7.5, .141), (A * .9 - w, B * .94 - w, 6, .1485)]
liquid = loft("SnakeOil_Tonic", liq_r, cap_bottom=True, cap_top=True)
cork_r = [(.0094, .0094, 2, .192), (.0099, .0099, 2, .2162), (.0104, .0104, 2, .232), (.0106, .0106, 2, .2345),
          (.0103, .0103, 2, .2362)]
cork = loft("SnakeOil_Cork", cork_r, cap_bottom=True, cap_top=True, vscale=4.0)

# label: a curved patch on the front face, 0.5 mm proud of the glass
def label_mesh(y0=.018, y1=.128, width=.057, nx=32, ny=4, n=8.0):
    me = bpy.data.meshes.new("SnakeOil_Label"); bm = bmesh.new(); uv = bm.loops.layers.uv.new("UVMap")
    grid = []
    for j in range(ny + 1):
        row = []
        for i in range(nx + 1):
            x = -width / 2 + width * i / nx; nxv = x / A
            yv = -B * max(0.0, 1 - abs(nxv) ** n) ** (1 / n)
            nrm = Vector((x / A ** 2 * abs(nxv) ** (n - 2), yv / B ** 2 * abs(yv / B) ** (n - 2), 0)).normalized()
            row.append(bm.verts.new(Vector((x, yv, y0 + (y1 - y0) * j / ny)) + nrm * 0.0005))
        grid.append(row)
    for j in range(ny):
        for i in range(nx):
            f = bm.faces.new((grid[j][i], grid[j][i + 1], grid[j + 1][i + 1], grid[j + 1][i]))
            for l, (a, b) in zip(f.loops, [(i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1)]): l[uv].uv = (a / nx, b / ny)
    bm.normal_update(); bm.to_mesh(me); bm.free()
    ob = bpy.data.objects.new("SnakeOil_Label", me); sc.collection.objects.link(ob)
    for p in me.polygons: p.use_smooth = True
    return ob
label = label_mesh()

put(bottle, mat("Glass", (0.93, 0.97, 0.98, 1), 0.02, trans=1.0, ior=1.5))
put(liquid, mat("BlueTonic", (0.08, 0.32, 1.0, 1), 0.05, trans=1.0, ior=1.34))
put(cork, mat("Cork", rough=0.85, tex="Cork.png"))
put(label, mat("Label", rough=0.75, tex="SnakeOil_Label.png", bump=0.15))
snake = [bottle, liquid, cork, label]

# ================================================================== CIGAR (along +X, mouth end at x=0, 148 mm long, 19 mm across)
L, R = 0.148, 0.0095
def cig_rings():
    rs = []
    for k in range(9):                                     # the rounded head (cap)
        a = (k / 8) * (math.pi / 2); rs.append((R * math.sin(a) if k else 0.0004, 0.0, R * (1 - math.cos(a))))
    for x in (0.012, 0.03, 0.06, 0.09, 0.11, 0.128, 0.1361): rs.append((R, 0.0, x))
    return rs
crs = cig_rings()
cigar = loft("Cigar", [(r, r, 2, x) for r, _, x in crs], cap_bottom=False, vscale=1.0 / 0.1361 * 0.92)
ash_r = [(R * 0.97, R * 0.97, 2, .1361), (R * 0.95, R * 0.95, 2, .142), (R * 0.9, R * 0.9, 2, .147), (R * 0.75, R * 0.75, 2, .1488)]
ash = loft("Cigar_Ash", ash_r, cap_top=True, vscale=30)
ember = loft("Cigar_Ember", [(R * 1.002, R * 1.002, 2, .1352), (R * 0.99, R * 0.99, 2, .1372)])
band = loft("Cigar_Band", [(R + .0004, R + .0004, 2, .016), (R + .0006, R + .0006, 2, .0165), (R + .0006, R + .0006, 2, .0335), (R + .0004, R + .0004, 2, .034)],
            vscale=1 / 0.018)
for o in (cigar, ash, ember, band):                         # lie it along X
    o.rotation_euler = (0, math.radians(90), 0)
put(cigar, mat("CigarLeaf", rough=0.78, tex="Cigar_Leaf.png", bump=0.6))
am = mat("Ash", (0.4, 0.39, 0.37, 1), 0.97, noise_bump=0.8)
put(ash, am)
put(ember, mat("Ember", (0.2, 0.03, 0.0, 1), 0.9, emit=(1.0, 0.28, 0.04, 1), emit_str=2.2))
put(band, mat("Band", rough=0.35, tex="Cigar_Band.png", coat=0.3))
cig = [cigar, ash, ember, band]

# ================================================================== exports (each prop on its own, origin at the base / mouth end)
def export(objs, name):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs: o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.export_scene.gltf(filepath=os.path.join(OUT, name + ".glb"), use_selection=True, export_apply=True)
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, name + ".fbx"), use_selection=True, apply_unit_scale=True, use_mesh_modifiers=True,
                             axis_forward="-Z", axis_up="Y", path_mode="COPY", embed_textures=False)
if SHOT == "export":
    export(snake, "SnakeOil"); export(cig, "Cigar"); print("exported"); sys.exit(0)

# ================================================================== the stage: a worn saloon counter, warm window light
bpy.ops.mesh.primitive_plane_add(size=2.0, location=(0, 0, 0)); counter = bpy.context.object
wood = bpy.data.materials.new("Counter"); wood.use_nodes = True; nt = wood.node_tree; bs = nt.nodes["Principled BSDF"]
tc = nt.nodes.new("ShaderNodeTexCoord"); mp = nt.nodes.new("ShaderNodeMapping"); mp.inputs["Scale"].default_value = (0.6, 9.0, 1.0)
wv = nt.nodes.new("ShaderNodeTexWave"); wv.inputs["Scale"].default_value = 3.0; wv.inputs["Distortion"].default_value = 1.6; wv.inputs["Detail"].default_value = 3.0
ramp = nt.nodes.new("ShaderNodeValToRGB"); ramp.color_ramp.elements[0].color = (0.10, 0.05, 0.022, 1); ramp.color_ramp.elements[1].color = (0.24, 0.13, 0.06, 1)
nt.links.new(tc.outputs["Object"], mp.inputs["Vector"]); nt.links.new(mp.outputs["Vector"], wv.inputs["Vector"])
nt.links.new(wv.outputs["Fac"], ramp.inputs["Fac"]); nt.links.new(ramp.outputs["Color"], bs.inputs["Base Color"])
bs.inputs["Roughness"].default_value = 0.42; bs.inputs["Coat Weight"].default_value = 0.25
counter.data.materials.append(wood)
world = bpy.data.worlds.new("W"); sc.world = world; world.use_nodes = True
world.node_tree.nodes["Background"].inputs["Color"].default_value = (0.09, 0.055, 0.03, 1)
world.node_tree.nodes["Background"].inputs["Strength"].default_value = 0.18
def area(name, loc, rot, size, power, col):
    l = bpy.data.lights.new(name, "AREA"); l.size = size; l.energy = power; l.color = col
    o = bpy.data.objects.new(name, l); o.location = loc; o.rotation_euler = [math.radians(a) for a in rot]; sc.collection.objects.link(o)
    o.visible_camera = False; return o
area("Key", (0.55, -0.45, 0.55), (55, 0, 50), 0.5, 22, (1.0, 0.8, 0.55))          # low golden window light
area("Rim", (-0.4, 0.45, 0.35), (-60, 0, 220), 0.3, 14, (1.0, 0.7, 0.45))
back = area("Back", (0.0, 0.32, 0.2), (-100, 0, 0), 0.18, 6, (1.0, 0.85, 0.65))       # behind the glass, so the tonic glows
area("Fill", (-0.5, -0.5, 0.3), (60, 0, -45), 0.8, 3, (0.6, 0.65, 0.8))
# a dark plank wall behind
bpy.ops.mesh.primitive_plane_add(size=2.0, location=(0, 0.6, 0.5), rotation=(math.radians(90), 0, 0))
wall = bpy.context.object; wm = mat("Wall", (0.05, 0.03, 0.018, 1), 0.8); wall.data.materials.append(wm)

# place props
if SHOT == "cigar": back.hide_render = True
if SHOT == "bottle":
    for o in cig: o.hide_render = True
    cam_loc, look, lens = (0.06, -0.62, 0.15), (0, 0, 0.108), 70
elif SHOT == "cigar":
    for o in snake: o.hide_render = True
    for o in cig: o.location = (-0.074, 0, R)
    cam_loc, look, lens = (0.1, -0.33, 0.12), (0, 0, 0.01), 75
else:
    for o in cig: o.location = (0.035, -0.07, R); o.rotation_euler = (0, math.radians(90), math.radians(-28))
    for o in snake: o.rotation_euler = (0, 0, math.radians(-14))
    cam_loc, look, lens = (0.34, -0.6, 0.24), (0.05, -0.03, 0.08), 58
cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam")); sc.collection.objects.link(cam); sc.camera = cam
cam.location = cam_loc; cam.data.lens = lens; cam.data.dof.use_dof = True
cam.data.dof.focus_distance = (Vector(cam_loc) - Vector(look)).length; cam.data.dof.aperture_fstop = 5.6
d = Vector(look) - Vector(cam_loc); cam.rotation_euler = d.to_track_quat("-Z", "Y").to_euler()

sc.render.engine = "CYCLES"; sc.cycles.device = "CPU"; sc.cycles.samples = int(os.environ.get("SAMPLES", "96"))
sc.cycles.use_denoising = True; sc.cycles.max_bounces = 12; sc.cycles.transmission_bounces = 12; sc.cycles.caustics_reflective = False; sc.cycles.caustics_refractive = False
sc.render.resolution_x, sc.render.resolution_y = (900, 1200) if SHOT == "bottle" else (1400, 900)
sc.view_settings.view_transform = "AgX"; sc.view_settings.look = "AgX - Punchy"
sc.render.filepath = os.path.join(OUT, "render_%s.png" % SHOT)
bpy.ops.render.render(write_still=True)
print("rendered", sc.render.filepath)
