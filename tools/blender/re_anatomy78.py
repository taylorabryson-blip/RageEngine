# Rage Engine 0.78 - the rest of the body: every major organ and the skeleton, modelled from metaballs in Blender,
# written as Unity OBJs (Y up, metres) plus a preview render. Run: blender -b -P re_anatomy78.py -- <outdir>
# Shapes are authored in body terms: x = his right, y = up, z = his front, in decimetres.
import bpy, math, os, random, sys, bmesh
from mathutils import Vector, noise

OUT = sys.argv[sys.argv.index('--') + 1] if '--' in sys.argv else os.path.join(os.path.expanduser('~'), 'anatomy')
os.makedirs(OUT, exist_ok=True)
S = 0.1

for o in list(bpy.data.objects): bpy.data.objects.remove(o, do_unlink=True)

def U(x, y, z): return Vector((x, z, y))            # body terms -> Blender (Z up); write_obj swaps back

def ball(p, r, size=None, neg=False): return (U(*p), r, None if size is None else (size[0], size[2], size[1]), neg)

def tube(pts, radii, size=None, step=0.35):
    out = []
    for i in range(len(pts) - 1):
        a, b = Vector(pts[i]), Vector(pts[i + 1]); ra, rb = radii[i], radii[i + 1]
        n = max(2, int((b - a).length / (min(ra, rb) * step)) + 1)
        for k in range(n):
            t = k / n
            out.append(ball(tuple(a.lerp(b, t)), ra + (rb - ra) * t, size))
    out.append(ball(tuple(pts[-1]), radii[-1], size))
    return out

def keep_main(me, keep=1):
    bm = bmesh.new(); bm.from_mesh(me); bm.verts.ensure_lookup_table()
    seen = set(); comps = []
    for v in bm.verts:
        if v.index in seen: continue
        stack = [v]; comp = []; seen.add(v.index)
        while stack:
            x = stack.pop(); comp.append(x)
            for e in x.link_edges:
                o = e.other_vert(x)
                if o.index not in seen: seen.add(o.index); stack.append(o)
        comps.append(comp)
    comps.sort(key=len, reverse=True)
    big = len(comps[0])
    for i, comp in enumerate(comps):
        if i >= max(keep, 1) and (len(comp) < 0.15 * big or len(comp) < 60): bmesh.ops.delete(bm, geom=comp, context='VERTS')
        elif i >= 1 and len(comp) < 0.04 * big: bmesh.ops.delete(bm, geom=comp, context='VERTS')
    bm.to_mesh(me); bm.free()

def write_obj(o, name):
    me = o.data
    me.calc_loop_triangles()
    vs = [v.co.copy() for v in me.vertices]
    c = sum(vs, Vector()) / len(vs)
    ys = [v.z for v in vs]; y0, y1 = min(ys), max(ys)
    lines = ['# ' + name + ' - Rage Engine anatomy (Blender)']
    for v in vs:
        p = (v - c) * S
        lines.append('v %.5f %.5f %.5f' % (p.x, p.z, p.y))
    for v in vs:
        d = v - c
        lines.append('vt %.4f %.4f' % (math.atan2(d.y, d.x) / (2 * math.pi) + 0.5, (v.z - y0) / max(1e-6, y1 - y0)))
    for t in me.loop_triangles:
        a, b2, cc = (i + 1 for i in t.vertices)
        lines.append('f %d/%d %d/%d %d/%d' % (a, a, b2, b2, cc, cc))
    open(os.path.join(OUT, name + '.obj'), 'w').write('\n'.join(lines) + '\n')
    print(name, len(vs), 'verts', len(me.loop_triangles), 'tris')

def model(name, balls, res=0.035, bump=0.02, freq=3.0, col=(0.5, 0.05, 0.05), faces=1400, keep=12, thr=0.6):
    mb = bpy.data.metaballs.new(name); mb.resolution = res; mb.render_resolution = res; mb.threshold = thr
    ob = bpy.data.objects.new(name + '_mb', mb); bpy.context.collection.objects.link(ob)
    for p, r, size, neg in balls:
        e = mb.elements.new(); e.co = p; e.radius = r; e.use_negative = neg
        if size: e.type = 'ELLIPSOID'; e.size_x, e.size_y, e.size_z = size
    bpy.context.view_layer.update()
    me = bpy.data.meshes.new_from_object(ob.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    bpy.data.objects.remove(ob, do_unlink=True)
    keep_main(me, keep)
    o = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(o)
    random.seed(hash(name) & 0xffff)
    off = Vector((random.random() * 50, random.random() * 50, random.random() * 50))
    for v in me.vertices:
        v.co += v.normal * noise.fractal(v.co * freq + off, 0.6, 2.0, 4) * bump
    o.modifiers.new('dec', 'DECIMATE').ratio = min(1.0, faces / max(1, len(me.polygons)))
    sm = o.modifiers.new('sm', 'SMOOTH'); sm.factor = 0.4; sm.iterations = 2
    bpy.context.view_layer.update()
    me2 = bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    o.modifiers.clear(); o.data = me2
    for p in me2.polygons: p.use_smooth = True
    mat = bpy.data.materials.new(name + '_mat'); mat.use_nodes = True
    b = mat.node_tree.nodes.get('Principled BSDF')
    if b: b.inputs['Base Color'].default_value = (*col, 1); b.inputs['Roughness'].default_value = 0.3
    me2.materials.append(mat)
    write_obj(o, name)
    return o

BONE = (0.85, 0.8, 0.68)
made = []
def M(*a, **k): made.append(model(*a, **k))

# ------------------------------------------------------------------ organs
# brain: two hemispheres with deep folds, the cerebellum under the back, the stem
SC_BRAIN = 1.0
M('RE_Organ_Brain',
  [ball((0, 0.0, 0.0), 0.62, (0.95, 0.75, 1.25)), ball((0, -0.25, -0.35), 0.45, (0.9, 0.6, 0.8)),
   ball((0.32, 0.1, 0.05), 0.62, (0.55, 0.55, 0.9)), ball((-0.32, 0.1, 0.05), 0.62, (0.55, 0.55, 0.9)),
   ball((0.3, -0.2, 0.45), 0.4, (0.6, 0.5, 0.7)), ball((-0.3, -0.2, 0.45), 0.4, (0.6, 0.5, 0.7)),
   ball((0.22, -0.42, -0.55), 0.34, (0.7, 0.45, 0.6)), ball((-0.22, -0.42, -0.55), 0.34, (0.7, 0.45, 0.6))]
  + tube([(0, -0.3, -0.15), (0, -0.6, -0.25), (0, -0.85, -0.3)], [0.17, 0.15, 0.12])
  + [(p, r, sz, True) for (p, r, sz, n) in tube([(0, 0.8, 0.8), (0, 0.78, -0.1), (0, 0.65, -0.85)], [0.07, 0.08, 0.07])],   # parted down the middle
  bump=0.05, freq=9.0, col=(0.75, 0.55, 0.55), faces=2600, thr=0.3)
M('RE_Organ_Tongue', [ball((0, -0.04, -0.1), 0.4, (0.6, 0.4, 0.9)), ball((0, 0, 0.1), 0.42, (0.55, 0.28, 1.0)), ball((0, -0.08, -0.35), 0.4, (0.6, 0.45, 0.6))],
  bump=0.015, freq=7, col=(0.75, 0.35, 0.38), thr=0.3)
M('RE_Organ_Trachea',
  [b for k in range(14) for b in [ball((0, 0.9 - k * 0.11, 0), 0.105 if k % 2 == 0 else 0.092)]]
  + tube([(0, -0.62, 0), (0.25, -0.85, 0), (0.4, -1.05, 0)], [0.09, 0.08, 0.07])
  + tube([(0, -0.62, 0), (-0.22, -0.82, 0), (-0.38, -1.02, 0)], [0.09, 0.08, 0.07]),
  bump=0.008, col=(0.85, 0.72, 0.68))
M('RE_Organ_Esophagus', tube([(0, 1.3, 0), (0.02, 0.6, -0.03), (-0.02, -0.4, 0), (-0.15, -1.2, 0.08)], [0.075, 0.08, 0.08, 0.1]),
  bump=0.012, freq=6, col=(0.7, 0.38, 0.38))
M('RE_Organ_Thyroid', [ball((0.16, 0, 0), 0.13, (0.6, 1.0, 0.5)), ball((-0.16, 0, 0), 0.13, (0.6, 1.0, 0.5)), ball((0, -0.03, 0.03), 0.12, (1.6, 0.6, 0.6))],
  bump=0.01, col=(0.55, 0.15, 0.12), thr=0.3)
M('RE_Organ_Aorta', tube([(0.05, -0.2, 0.25), (0.08, 0.5, 0.25), (0.0, 0.9, 0.05), (-0.12, 0.75, -0.25), (-0.12, 0.2, -0.35), (-0.06, -1.6, -0.35), (-0.02, -2.6, -0.3)],
  [0.14, 0.15, 0.14, 0.13, 0.12, 0.11, 0.1]) + tube([(0.0, 0.9, 0.05), (0.08, 1.25, 0.08)], [0.07, 0.06]) + tube([(-0.05, 0.92, 0.0), (-0.12, 1.25, 0.0)], [0.06, 0.05]),
  bump=0.006, col=(0.78, 0.55, 0.5), faces=1800)
M('RE_Organ_Gallbladder', tube([(0, -0.25, 0.1), (0, 0, 0), (0.05, 0.3, -0.05), (0.1, 0.45, -0.15)], [0.15, 0.17, 0.1, 0.05]),
  bump=0.01, col=(0.2, 0.42, 0.18))
M('RE_Organ_Pancreas', tube([(0.45, -0.1, 0.05), (0.2, 0, 0), (-0.2, 0.05, -0.02), (-0.55, 0.12, -0.05), (-0.8, 0.2, -0.05)], [0.2, 0.15, 0.13, 0.11, 0.08], (1, 0.7, 0.9)),
  bump=0.025, freq=9, col=(0.82, 0.62, 0.45))
# large intestine: up his right side, across, down his left, the S into the pelvis - puckered all along
pts = [(0.55, -0.6, 0.1), (0.6, 0.0, 0.12), (0.55, 0.45, 0.15), (0.2, 0.55, 0.3), (-0.2, 0.55, 0.3), (-0.55, 0.5, 0.15), (-0.62, 0.0, 0.1), (-0.55, -0.55, 0.12), (-0.25, -0.8, 0.2), (0.0, -0.95, 0.1)]
colon = []
for i in range(len(pts) - 1):
    a, b = Vector(pts[i]), Vector(pts[i + 1])
    for k in range(7):
        t = k / 7.0
        colon.append(ball(tuple(a.lerp(b, t)), 0.2 if k % 2 == 0 else 0.16))
M('RE_Organ_Colon', colon, bump=0.02, freq=5, col=(0.7, 0.45, 0.4), faces=2200)
M('RE_Organ_Appendix', tube([(0, 0, 0), (0.05, -0.2, 0.03), (0.0, -0.4, 0.06), (-0.08, -0.55, 0.04)], [0.05, 0.045, 0.04, 0.035]),
  bump=0.008, col=(0.72, 0.42, 0.42))
M('RE_Organ_Adrenal', [ball((0, 0.05, 0), 0.14, (1.0, 0.8, 0.45)), ball((0.06, 0.15, 0), 0.08)], bump=0.012, col=(0.85, 0.65, 0.2))

# ------------------------------------------------------------------ bones
# skull: braincase, cheekbones, upper jaw and teeth, with eye sockets and the nose opening cut in
M('RE_Bone_Skull',
  [ball((0, 0.2, -0.1), 0.95, (0.74, 0.72, 0.96)), ball((0, -0.25, 0.45), 0.5, (0.6, 0.5, 0.6)), ball((0, -0.45, 0.4), 0.5, (0.7, 0.6, 0.7)),
   ball((0.42, -0.25, 0.48), 0.2, (0.6, 0.5, 0.9)), ball((-0.42, -0.25, 0.48), 0.2, (0.6, 0.5, 0.9)),
   ball((0, -0.6, 0.62), 0.28, (0.9, 0.4, 0.6))]
  + [ball((0.3, -0.05, 0.78), 0.2, None, True), ball((-0.3, -0.05, 0.78), 0.2, None, True), ball((0, -0.38, 0.86), 0.11, (0.8, 1.4, 0.8), True)]
  + [ball((0.26 * math.sin(a), -0.78, 0.55 + 0.26 * math.cos(a)), 0.055) for a in [(-1.2 + 0.2 * k) for k in range(13)]],
  bump=0.012, freq=4, col=BONE, faces=2600, thr=0.35)
M('RE_Bone_Jaw', tube([(0.45, 0.25, -0.15), (0.45, -0.2, -0.1), (0.35, -0.45, 0.25), (0.0, -0.55, 0.62), (-0.35, -0.45, 0.25), (-0.45, -0.2, -0.1), (-0.45, 0.25, -0.15)],
  [0.08, 0.1, 0.1, 0.13, 0.1, 0.1, 0.08]) + [ball((0.2 * math.sin(a), -0.36, 0.25 + 0.36 * math.cos(a)), 0.05) for a in [(-1.0 + 0.2 * k) for k in range(11)]],
  bump=0.008, col=BONE, faces=1600)
# spine: 24 vertebrae, neck to lower back, in its S, each with its spine behind and wings to the side
spine = []
for k in range(24):
    y = 3.0 - k * 0.27; z = 0.12 * math.sin((k / 23.0) * math.pi * 1.6 + 0.3)
    r = 0.09 + 0.08 * (k / 23.0)
    spine += [ball((0, y, z), r * 1.15, (1.2, 0.7, 1.0)), ball((0, y - 0.03, z - r * 1.8), r * 0.55, (0.6, 0.6, 1.5)),
              ball((r * 1.5, y, z - r * 0.8), r * 0.45), ball((-r * 1.5, y, z - r * 0.8), r * 0.45)]
M('RE_Bone_Spine', spine, bump=0.008, col=BONE, faces=3200, res=0.03, keep=30)
# rib cage: 12 pairs curving from the spine round to the breastbone (the last two float), with the cartilage
ribs = []
for i in range(12):
    yb = 2.2 - i * 0.19; w = 0.75 + 0.62 * math.sin(math.pi * (i + 1.5) / 14.0); d = 0.6 + 0.35 * math.sin(math.pi * (i + 1.5) / 14.0)
    end = math.pi * (0.92 if i < 10 else 0.55)
    for side in (1, -1):
        pts = []
        for k in range(15):
            th = end * k / 14.0
            pts.append((side * w * math.sin(th), yb - 0.55 * (th / math.pi), -d * math.cos(th)))
        ribs += tube(pts, [0.055] * len(pts), step=0.6)
ribs += [ball((0, 1.6, 0.62), 0.16, (0.9, 4.5, 0.35)), ball((0, 2.25, 0.58), 0.2, (1.3, 1.0, 0.35))]    # breastbone
M('RE_Bone_Ribcage', ribs, bump=0.006, col=BONE, faces=7000, res=0.028, keep=40)
M('RE_Bone_Sternum', [ball((0, 0, 0), 0.16, (0.9, 4.5, 0.35))] + tube([(0, 0.65, -0.02), (0, 0, 0), (0, -0.75, 0)], [0.12, 0.12, 0.06]) + [ ball((0, 0.65, -0.02), 0.2, (1.3, 1.0, 0.35)), ball((0, -0.75, 0), 0.06, (0.8, 1.5, 0.6))],
  bump=0.006, col=BONE, thr=0.35)
M('RE_Bone_Scapula', [ball((0, 0, 0), 0.5, (1.0, 1.4, 0.12)), ball((0.25, 0.45, 0.0), 0.25, (1.3, 0.6, 0.2))] + tube([(-0.35, 0.3, 0.04), (0.45, 0.52, 0.08), (0.6, 0.55, 0.25)], [0.06, 0.07, 0.08]),
  bump=0.01, col=BONE)
# pelvis: the two flaring hip blades, the sacrum behind, the ring round the front with its two holes
M('RE_Bone_Pelvis',
  [ball((0.85, 0.4, -0.05), 0.55, (0.75, 0.9, 0.3)), ball((-0.85, 0.4, -0.05), 0.55, (0.75, 0.9, 0.3)),
   ball((0, 0.2, -0.55), 0.42, (0.8, 1.2, 0.45)), ball((0.7, -0.2, 0.05), 0.24), ball((-0.7, -0.2, 0.05), 0.24)]
  + tube([(0.85, 0.4, -0.05), (0.75, -0.2, 0.05)], [0.22, 0.2]) + tube([(-0.85, 0.4, -0.05), (-0.75, -0.2, 0.05)], [0.22, 0.2])
  + tube([(0.3, 0.35, -0.5), (0.8, 0.45, -0.2)], [0.18, 0.18]) + tube([(-0.3, 0.35, -0.5), (-0.8, 0.45, -0.2)], [0.18, 0.18])
  + tube([(0.7, -0.2, 0.05), (0.55, -0.55, 0.3), (0.15, -0.55, 0.55), (-0.15, -0.55, 0.55), (-0.55, -0.55, 0.3), (-0.7, -0.2, 0.05)], [0.13, 0.11, 0.1, 0.1, 0.11, 0.13])
  + tube([(0.6, -0.25, -0.1), (0.5, -0.7, 0.0), (0.3, -0.72, 0.3)], [0.1, 0.1, 0.09]) + tube([(-0.6, -0.25, -0.1), (-0.5, -0.7, 0.0), (-0.3, -0.72, 0.3)], [0.1, 0.1, 0.09])
  + [ball((0.42, -0.5, 0.25), 0.13, None, True), ball((-0.42, -0.5, 0.25), 0.13, None, True)],
  bump=0.01, col=BONE, faces=2600, thr=0.33)
M('RE_Bone_Patella', [ball((0, 0, 0), 0.22, (1.0, 1.15, 0.5))], bump=0.01, col=BONE)
M('RE_Bone_Fibula', tube([(0, 1.8, 0), (0.01, 0.0, 0), (0, -1.8, 0)], [0.07, 0.05, 0.065]) + [ball((0, 1.85, 0), 0.1), ball((0, -1.85, 0), 0.1)], bump=0.005, col=BONE)
hand = [ball((0, 0, 0), 0.22, (1.3, 0.8, 0.6))]
for k in range(5):
    x = -0.24 + k * 0.12 if k else -0.3
    hand += tube([(x * 0.6, 0.1, 0), (x, 0.75 if k else 0.45, 0.02 if k else 0.15)], [0.045, 0.04])
M('RE_Bone_Hand', hand, bump=0.005, col=BONE, keep=6, thr=0.4)
foot = [ball((0, 0.05, -0.55), 0.2, (0.8, 0.9, 1.2)), ball((0, 0.12, -0.15), 0.22, (1.2, 0.8, 1.0))] + tube([(0, 0.05, -0.55), (0, 0.12, -0.15), (0, 0.1, 0.1)], [0.16, 0.18, 0.15])
for k in range(5):
    x = -0.25 + k * 0.13
    foot += tube([(x * 0.7, 0.1, 0.05), (x, 0.0, 0.85 - abs(k - 1) * 0.06)], [0.05, 0.045])
M('RE_Bone_Foot', foot, bump=0.005, col=BONE, keep=6, thr=0.3)

# ------------------------------------------------------------------ preview
for i, o in enumerate(made):
    o.location = ((i % 6) * 1.9 - 4.8, 0, -(i // 6) * 2.6 + 2.6)
bpy.ops.object.camera_add(location=(0, -12.5, 0.5), rotation=(math.radians(90), 0, 0))
cam = bpy.context.object; bpy.context.scene.camera = cam; cam.data.lens = 34
for loc, e in (((-4, -5, 4), 500), ((4, -4, 1), 260), ((0, 4, 3), 300)):
    bpy.ops.object.light_add(type='AREA', location=loc); L = bpy.context.object; L.data.energy = e; L.data.size = 4
    L.rotation_euler = (Vector((0, 0, 0)) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
w = bpy.context.scene.world or bpy.data.worlds.new('w'); bpy.context.scene.world = w; w.use_nodes = True
bg = w.node_tree.nodes.get('Background')
if bg: bg.inputs[0].default_value = (0.02, 0.02, 0.025, 1)
sc = bpy.context.scene
sc.render.resolution_x, sc.render.resolution_y = 1800, 1100
try: sc.view_settings.view_transform = 'Standard'
except Exception: pass
try: sc.render.engine = 'BLENDER_EEVEE_NEXT'
except Exception: sc.render.engine = 'BLENDER_EEVEE'
sc.render.filepath = os.path.join(OUT, 'anatomy_preview.png')
bpy.ops.render.render(write_still=True)
print('RAGE ANATOMY DONE ->', OUT)
