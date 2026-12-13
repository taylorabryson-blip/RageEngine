# Rage Engine 0.82 - more head gore: skull plates (curved, jagged, with the inner table showing), brain matter
# (folded globs, smears and strings) and scalp flaps (skin with the meat underneath). Unity OBJs, metres.
import bpy, bmesh, math, os, random, sys
from mathutils import Vector, noise
OUT = sys.argv[sys.argv.index('--') + 1] if '--' in sys.argv else '/tmp/head82'
os.makedirs(OUT, exist_ok=True)
for o in list(bpy.data.objects): bpy.data.objects.remove(o, do_unlink=True)

def write_obj(me, name):
    me.calc_loop_triangles()
    vs = [v.co.copy() for v in me.vertices]
    c = sum(vs, Vector()) / len(vs)
    uvl = me.uv_layers.active.data if me.uv_layers.active else None
    L = ['# ' + name + ' - Rage Engine head gore (Blender)']
    for v in vs: p = v - c; L.append('v %.5f %.5f %.5f' % (p.x, p.z, p.y))
    if uvl:
        for t in me.loop_triangles:
            for li in t.loops: u = uvl[li].uv; L.append('vt %.4f %.4f' % (u.x, u.y))
        k = 1
        for t in me.loop_triangles:
            a, b, cc = (i + 1 for i in t.vertices); L.append('f %d/%d %d/%d %d/%d' % (a, k, b, k + 1, cc, k + 2)); k += 3
    else:
        for v in vs: L.append('vt %.4f %.4f' % (0.5 + (v - c).x * 8, 0.5 + (v - c).y * 8))
        for t in me.loop_triangles:
            a, b, cc = (i + 1 for i in t.vertices); L.append('f %d/%d %d/%d %d/%d' % (a, a, b, b, cc, cc))
    open(os.path.join(OUT, name + '.obj'), 'w').write('\n'.join(L) + '\n')
    print(name, len(vs), 'verts', len(me.loop_triangles), 'tris')

def plate(name, seed, size, thick):
    random.seed(seed)
    bm = bmesh.new(); bmesh.ops.create_icosphere(bm, subdivisions=4, radius=0.09)
    centre = Vector((random.uniform(-1, 1), random.uniform(-1, 1), random.uniform(0.2, 1))).normalized() * 0.09
    off = Vector((random.random() * 40, random.random() * 40, random.random() * 40))
    kill = []
    for f in bm.faces:
        m = f.calc_center_median(); d = (m - centre).length
        lim = size * (0.65 + 0.7 * noise.noise(m * 60 + off) * 0.5 + 0.35)
        if d > lim: kill.append(f)
    bmesh.ops.delete(bm, geom=kill, context='FACES')
    loose = [v for v in bm.verts if not v.link_faces]; bmesh.ops.delete(bm, geom=loose, context='VERTS')
    # keep the biggest island
    bm.faces.ensure_lookup_table()
    seen = set(); best = []
    for f in bm.faces:
        if f.index in seen: continue
        stack = [f]; comp = []; seen.add(f.index)
        while stack:
            x = stack.pop(); comp.append(x)
            for e in x.edges:
                for g in e.link_faces:
                    if g.index not in seen: seen.add(g.index); stack.append(g)
        if len(comp) > len(best): best = comp
    bs = set(best); bmesh.ops.delete(bm, geom=[f for f in bm.faces if f not in bs], context='FACES')
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(o)
    sol = o.modifiers.new('s', 'SOLIDIFY'); sol.thickness = thick; sol.offset = -1
    bpy.context.view_layer.update()
    me2 = bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    for v in me2.vertices: v.co += v.normal * noise.noise(v.co * 300 + off) * 0.0012
    write_obj(me2, name)

def blob(name, seed, n, r, freq, bump, stretch=1.0):
    random.seed(seed)
    mb = bpy.data.metaballs.new(name); mb.resolution = r * 0.18; mb.threshold = 0.6
    ob = bpy.data.objects.new(name + '_mb', mb); bpy.context.collection.objects.link(ob)
    p = Vector((0, 0, 0))
    for i in range(n):
        e = mb.elements.new(); e.co = p; e.radius = r * random.uniform(0.6, 1.1)
        p = p + Vector((random.uniform(-1, 1) * stretch, random.uniform(-1, 1), random.uniform(-0.4, 0.4))) * r * 0.75
    bpy.context.view_layer.update()
    me = bpy.data.meshes.new_from_object(ob.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    bpy.data.objects.remove(ob, do_unlink=True)
    off = Vector((random.random() * 40, random.random() * 40, random.random() * 40))
    for v in me.vertices:
        g = noise.ridged_multi_fractal(v.co * freq + off, 0.8, 2.0, 3, 0.9, 2.0)
        v.co += v.normal * (g * bump - bump * 0.6)
    o = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(o)
    d = o.modifiers.new('d', 'DECIMATE'); d.ratio = min(1.0, 700 / max(1, len(me.polygons)))
    bpy.context.view_layer.update()
    me2 = bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    write_obj(me2, name)

def flap(name, seed, size):
    random.seed(seed)
    bm = bmesh.new(); bmesh.ops.create_grid(bm, x_segments=10, y_segments=10, size=size)
    off = Vector((random.random() * 40, random.random() * 40, 0))
    kill = [f for f in bm.faces if f.calc_center_median().length > size * (0.6 + 0.5 * (noise.noise(f.calc_center_median() * 40 + off) * 0.5 + 0.5))]
    bmesh.ops.delete(bm, geom=kill, context='FACES')
    for v in bm.verts: v.co.z = -(v.co.x ** 2 + v.co.y ** 2) * 6 + noise.noise(v.co * 30 + off) * 0.004
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(o)
    sol = o.modifiers.new('s', 'SOLIDIFY'); sol.thickness = 0.005
    bpy.context.view_layer.update()
    me2 = bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    write_obj(me2, name)

for i in range(14): plate('RE_Skull_Frag_%d' % (7 + i), 100 + i, random.Random(i).uniform(0.012, 0.03), random.Random(i + 9).uniform(0.004, 0.007))
for i in range(12): blob('RE_Brain_%d' % (4 + i), 300 + i, random.Random(i).randint(2, 6), random.Random(i + 3).uniform(0.008, 0.016), 220, 0.0025, 1.0 + (i % 3) * 0.6)
for i in range(6): flap('RE_ScalpFlap_%d' % (1 + i), 500 + i, random.Random(i).uniform(0.018, 0.035))
print('RAGE HEAD82 DONE')
