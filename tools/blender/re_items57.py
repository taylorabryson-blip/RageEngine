# Rage Engine 0.57 - Kharese bone weapons (Sandworm Fang, the khopesh remade in bone and steel), status icons
# (skull / drop) that float over a poisoned man, and four secret finds.
# blender -b -P re_items57.py -- <outdir> <texdir55> <texdir54>
# Weapons: built along +Y from the grip (Unity +Z), edge toward +Z (Unity +Y), thickness along X. cm.
# Small items: real size, centred on their origin (grip-centred where they have a grip).
import bpy, bmesh, math, os, sys
from mathutils import Vector, Matrix
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import re_common
from re_common import *

argv = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
OUT = argv[0] if argv else '/tmp/out'
TEX = argv[1] if len(argv) > 1 else OUT
TEX54 = argv[2] if len(argv) > 2 else TEX
os.makedirs(OUT, exist_ok=True); re_common.OUT = OUT

# the 0.55 building blocks (blade, grip, gem, sheet ...) without building the 0.55 items
_src = open(os.path.join(os.path.dirname(os.path.abspath(__file__)), 're_items55.py')).read()
_head = _src.split('# ============================================================================================ 1. BLACKWAKE')[0]
_head = _head.split('argv = sys.argv')[0] + _head.split("def want(n)")[1].split('\n', 1)[1]
exec(_head)
_sheet = _src.split('# ============================================================================================ preview sheets')[1].split('S = dict(SCENE)')[0]
exec(_sheet)

def T(f): return os.path.join(TEX, f)
def T4(f): return os.path.join(TEX54, f)
M57 = {}
def m57(key):
    if key in M57: return M57[key]
    f = {
        'bone': lambda: matimg('bone57', T4('bone.png'), 0.5),
        'steel': lambda: matimg('steel57', T('steel_old.png'), 0.35, metal=0.95),
        'carapace': lambda: matcol('carapace', (0.10, 0.055, 0.03), 0.22, 0.0),
        'wrap': lambda: matimg('wrap57', T4('leather_wrap.png'), 0.7),
        'amber': lambda: matcol('amber57', (1.0, 0.55, 0.12), 0.05, 0, 3.0),
        'gold': lambda: matimg('gold57', T('gold.png'), 0.22, metal=1.0),
        'turq': lambda: matcol('turq57', (0.1, 0.62, 0.6), 0.15),
        'bronze': lambda: matimg('bronze57', T4('bronze.png'), 0.3, metal=1.0),
        'cyan': lambda: matcol('core57', (0.35, 0.85, 1.0), 0.05, 0, 5.0),
        'ruby': lambda: matcol('ruby57', (0.75, 0.03, 0.06), 0.05, 0, 0.6),
        'silver': lambda: matimg('silver57', T('silver.png'), 0.22, metal=1.0),
        'black': lambda: matcol('blackpearl', (0.015, 0.015, 0.02), 0.06, 0.2),
        'icon': lambda: matcol('icon57', (0.9, 0.9, 0.85), 0.35, 0, 0.0),
    }[key]
    M57[key] = f(); return M57[key]

def fin(prefix, parts, origin=Vector((0, 0, 0))):
    tris = 0
    for o, n, sm, m in parts:
        apply_all(o); o.data.transform(o.matrix_basis); o.matrix_basis = Matrix.Identity(4)
        for p in o.data.polygons: p.use_smooth = sm
        if m is not None and not o.data.materials: o.data.materials.append(m)
        if not o.data.uv_layers: box_uv(o, 0.15)
        tris += write_obj(o, prefix + n, origin=origin)
    print(prefix.upper(), 'tris', tris)
    return [p[0] for p in parts]

def horn(name, pts, r0, r1, seg=10):
    """a tapering round horn along a polyline (r0 at the start, r1 at the end)"""
    n = len(pts)
    def sec(t):
        r = r0 + (r1 - r0) * t
        return [(math.cos(2 * math.pi * k / seg) * r, math.sin(2 * math.pi * k / seg) * r) for k in range(seg)]
    return sweep(name, pts, sec, up=Vector((1, 0, 0)))

SC = {}

# ============================================================================================ SANDWORM FANG (Khar-Tib)
# A sand worm's tooth, as long as a sword, worked into a blade: the bone body, a forged steel edge set into the
# cutting side, a guard of two desert-beetle wing cases, a bone pommel with a Dust-amber set in it.
reset()
def w_fang(t):
    base = 7.0 - 3.2 * t ** 0.8                                                       # a tooth: broad root, long taper
    return base * (1.0 if t < 0.8 else max(0.0, 1 - (t - 0.8) / 0.2) ** 0.8)
fang = blade('fang', 5.0, 66.0, w_fang, curve=0.0016, single=True, th=(2.1, 0.5), ns=60, tipclip=0.4)
# little worm teeth along the spine near the base, raked back
teeth = []
for k in range(5):
    y = 8.0 + k * 4.2; h = 1.5 - 0.18 * k
    bm = bmesh.new(); bmesh.ops.create_cone(bm, cap_ends=True, segments=7, radius1=0.55 - 0.05 * k, radius2=0.0, depth=h)
    bmesh.ops.transform(bm, matrix=Matrix.Rotation(math.radians(180 + 35), 4, 'X'), verts=bm.verts)
    zs = -0.0016 * ((y - 5.0) ** 2)
    bmesh.ops.translate(bm, vec=Vector((0, y, zs - h * 0.32)), verts=bm.verts)
    teeth.append(obj_from_bm('tooth', bm))
# the steel edge: the same blade a little wider and thin, so only its edge shows past the bone
def w_edge(t): return w_fang(t) + (0.55 if t < 0.97 else 0.55 * max(0.0, 1 - (t - 0.97) / 0.03))
edge = blade('edge', 6.0, 64.6, w_edge, curve=0.0016, single=True, th=(0.42, 0.18), ns=60, tipclip=0.4)
for v in edge.data.vertices:
    if v.co.y < 7.0: v.co.y = 7.0
grp = grip('grip', -9.5, 3.8, 1.5, 0.86)
wraps = [torus('wrap', 1.62, 0.22, (0, y, 0), 24, 8, 'Y') for y in (-9.0, -2.5, 3.2)]
pom = lathe_y('pom', [(0.0, -14.6), (1.0, -14.4), (1.9, -13.4), (2.1, -12.0), (1.6, -10.6), (1.3, -9.8), (0.0, -9.8)], 20)
amber = gem('amber', 0.95, 0.75, (0, -14.2, 0), 8, 'Y')
# guard: two beetle wing cases curling forward over the blade, one each side of the edge line
caseA = horn('caseA', [(0, 3.6, 0.4), (0, 4.2, 2.6), (0, 5.6, 4.4), (0, 7.6, 5.2), (0, 9.4, 4.8)], 1.35, 0.25, 12)
caseB = horn('caseB', [(0, 3.6, -0.4), (0, 4.2, -2.4), (0, 5.4, -3.8), (0, 7.0, -4.3), (0, 8.4, -3.7)], 1.2, 0.25, 12)
for o in (caseA, caseB):
    apply_all(o); o.data.transform(Matrix.Diagonal((1.6, 1.0, 1.0, 1.0)))    # flattened like a shell
collar = lathe_y('collar', [(1.3, 3.2), (1.8, 3.6), (1.8, 5.4), (1.4, 5.9), (0.0, 5.9)], 18)
bone = join('Bone', [fang] + teeth + [pom, collar]); box_uv(bone, 0.09)
steel = join('Steel', [edge]); box_uv(steel, 0.12)
cara = join('Carapace', [caseA, caseB]); box_uv(cara, 0.2)
grip_ = join('Grip', [grp] + wraps); box_uv(grip_, 0.2)
am = join('Amber', [amber]); box_uv(am)
SC['fang'] = fin('RE_SandwormFang_', [(bone, 'Bone', True, m57('bone')), (steel, 'Steel', False, m57('steel')), (cara, 'Carapace', True, m57('carapace')),
                                       (grip_, 'Grip', True, m57('wrap')), (am, 'Amber', False, m57('amber'))])

# ============================================================================================ KHOPESH, remade Kharese: bone neck, steel crescent
def w_nk(t): return 2.6 + 0.4 * t
neck = blade('neck', 5.8, 21.5, w_nk, th=(1.1, 0.9), ns=10)
for v in neck.data.vertices:
    if v.co.y > 27.0: v.co.y = 27.0
cpts = [(0, 27.0 + 16.0 * math.sin(math.radians(170 * i / 25)), -7.0 * (1 - math.cos(math.radians(170 * i / 25)))) for i in range(26)]
def cres(t):
    w = 3.0 + 2.2 * math.sin(math.pi * min(1.0, t * 1.05)) ** 0.7
    w *= (1.0 if t < 0.85 else max(0.05, 1 - (t - 0.85) / 0.15))
    h = 0.85 - 0.5 * t
    return [(-w * 0.62, 0.0), (-w * 0.2, h * 0.5), (w * 0.38, h * 0.45), (w * 0.38, -h * 0.45), (-w * 0.2, -h * 0.5)]
cr = sweep('crescent', cpts, cres, up=Vector((1, 0, 0)))
# a bone spine riding the back of the crescent (bone-reinforced steel)
spts = [(0, 27.0 + 15.2 * math.sin(math.radians(150 * i / 20)), -7.0 * (1 - math.cos(math.radians(150 * i / 20))) + 1.6) for i in range(21)]
spine = sweep('spine', spts, lambda t: [(-0.8 * (1 - 0.6 * t), 0.0), (0.0, 0.75 * (1 - 0.5 * t)), (0.8 * (1 - 0.6 * t), 0.0), (0.0, -0.75 * (1 - 0.5 * t))], up=Vector((1, 0, 0)))
grp = grip('grip', -9.5, 3.5, 1.45, 0.9)
pom = lathe_y('pom', [(0.0, -12.0), (1.2, -11.8), (1.9, -11.0), (1.6, -9.6), (0.0, -9.6)], 18)
collar = lathe_y('collar', [(1.4, 3.2), (1.9, 3.5), (1.9, 5.6), (1.5, 6.0), (0.0, 6.0)], 18)
disc = cyl('disc', 2.0, 1.5, (0, 13.0, 0.0), 24, 'X', 0.25)
rays = []
for k in range(10):
    a = 2 * math.pi * k / 10
    for sx in (-1, 1):
        bm = bmesh.new(); bmesh.ops.create_cone(bm, cap_ends=True, segments=4, radius1=0.42, radius2=0.0, depth=1.4)
        bmesh.ops.transform(bm, matrix=Matrix.Rotation(math.radians(90), 4, 'X'), verts=bm.verts)
        bmesh.ops.transform(bm, matrix=Matrix.Rotation(-a, 4, 'X'), verts=bm.verts)
        bmesh.ops.translate(bm, vec=Vector((sx * 0.62, 13.0 + math.cos(a) * 2.5, math.sin(a) * 2.5)), verts=bm.verts)
        rays.append(obj_from_bm('ray', bm))
tq = [cyl('tq', 1.05, 0.25, (sx * 0.8, 13.0, 0), 20, 'X') for sx in (-1, 1)]
kbone = join('Bone', [neck, spine, collar, pom]); box_uv(kbone, 0.1)
ksteel = join('Steel', [cr]); box_uv(ksteel, 0.12)
kcara = join('Carapace', [disc]); box_uv(kcara, 0.3)
kgold = join('Gold', rays); box_uv(kgold, 0.3)
ktq = join('Turq', tq); box_uv(ktq); box_uv(grp, 0.2)
SC['khopesh'] = fin('RE_Khopesh_', [(kbone, 'Bone', True, m57('bone')), (ksteel, 'Steel', True, m57('steel')), (kcara, 'Carapace', True, m57('carapace')),
                                     (kgold, 'Gold', True, m57('gold')), (ktq, 'Turquoise', False, m57('turq')), (grp, 'Grip', True, m57('wrap'))])

# ============================================================================================ STATUS ICONS (float over a man's head)
# skull: cranium, cheekbones, deep eye sockets, an inverted-heart nose, a U-shaped jaw with two rows of teeth. ~4.5 cm.
skull = sphere('cran', 2.0, (0, 0, 0.6), 40, 20, (0.92, 1.0, 0.95))
for part in (sphere('face', 1.45, (0, -0.75, -0.5), 32, 16, (0.95, 0.85, 0.8)),
             sphere('chk', 0.5, (-1.05, -1.2, -0.45), 16, 8), sphere('chk', 0.5, (1.05, -1.2, -0.45), 16, 8)):
    boolean(skull, part, 'UNION')
for sx in (-1, 1):
    boolean(skull, sphere('eye', 0.74, (sx * 0.72, -1.62, 0.02), 24, 12, (1.0, 1.25, 1.08)))
bm = bmesh.new(); bmesh.ops.create_cone(bm, cap_ends=True, segments=3, radius1=0.44, radius2=0.0, depth=1.6)
bmesh.ops.transform(bm, matrix=Matrix.Rotation(math.radians(90), 4, 'X'), verts=bm.verts)
bmesh.ops.transform(bm, matrix=Matrix.Rotation(math.radians(180), 4, 'Y'), verts=bm.verts)
bmesh.ops.translate(bm, vec=Vector((0, -1.75, -0.78)), verts=bm.verts)
boolean(skull, obj_from_bm('nose', bm))
jaw = sphere('jaw', 1.3, (0, -0.65, -1.7), 32, 16, (1.0, 0.9, 0.5))
boolean(jaw, sphere('jawcut', 1.05, (0, -0.35, -1.45), 24, 12, (0.95, 0.95, 0.75)))
boolean(jaw, box('jawtop', (4, 4, 2), (0, 0, -0.55)))
teeth = [box('tooth', (0.27, 0.3, 0.44), (x * 0.3, -1.62 + abs(x) * 0.09, -1.42), 0.05, 2) for x in (-2, -1, 0, 1, 2)]
jteeth = [box('jt', (0.25, 0.28, 0.36), (x * 0.3, -1.56 + abs(x) * 0.09, -1.8), 0.05, 2) for x in (-2, -1, 0, 1, 2)]
skull = join('Skull', [skull, jaw] + teeth + jteeth)
skull.data.transform(Matrix.Rotation(math.radians(-6), 4, 'X'))
box_uv(skull, 0.3)
SC['icons'] = fin('RE_Icon_', [(skull, 'Skull', True, m57('icon'))])
# drop: a fat teardrop, point up. About 3.5 cm tall.
prof = [(0.0, -1.5)] + [(1.35 * math.sin(math.radians(a)), -1.5 + 1.35 * (1 - math.cos(math.radians(a)))) for a in range(12, 181, 12)]
prof = [(r, z) for r, z in prof if z < 0.1] + [(1.1, 0.55), (0.8, 1.05), (0.45, 1.5), (0.15, 1.85), (0.0, 2.0)]
drop = lathe('Drop', prof, 32); box_uv(drop, 0.3)
SC['icons'] += fin('RE_Icon_', [(drop, 'Drop', True, m57('icon'))])

# ============================================================================================ SECRET FINDS (real size, centred)
# 1. Starheart of Dalgaria: three bronze rings round a burning blue core, two little moons on the rings
rings = [torus('r1', 6.0, 0.32, (0, 0, 0), 64, 10, 'Y'), torus('r2', 5.4, 0.3, (0, 0, 0), 64, 10, 'Z'), torus('r3', 4.8, 0.28, (0, 0, 0), 64, 10, 'X')]
rings[1].rotation_euler = (math.radians(30), 0, 0); rings[2].rotation_euler = (0, math.radians(35), math.radians(20))
axle = cyl('axle', 0.22, 13.2, (0, 0, 0), 12, 'Z', 0.05)
caps = [sphere('cap', 0.55, (0, 0, z), 16, 8) for z in (-6.6, 6.6)]
moons = [sphere('moon', 0.6, (6.0, 0, 0), 16, 8), sphere('moon', 0.5, (0, 0, 5.4), 16, 8)]
moons[1].rotation_euler = (math.radians(30), 0, 0)
core = sphere('core', 2.3, (0, 0, 0), 32, 16)
facets = gem('facet', 2.6, 2.6, (0, 0, 0), 8, 'Z')
cbr = join('Bronze', rings + [axle] + caps + moons); box_uv(cbr, 0.25)
SC['starheart'] = fin('RE_Secret_Starheart_', [(cbr, 'Bronze', True, m57('bronze')), (join('Core', [core]), 'Core', True, m57('cyan'))])
bpy.data.objects.remove(facets, do_unlink=True)

# 2. Crown of the First King: a gold band, eight points, a ruby under each
band = lathe('band', [(7.4, -2.0), (7.75, -2.0), (7.75, 1.6), (7.4, 1.6), (7.4, -2.0)], 64)
pts_ = []
for k in range(8):
    a = 2 * math.pi * k / 8
    bm = bmesh.new()
    prof = [(-1.5, 1.4), (-0.9, 3.4), (-0.35, 4.6), (0.0, 5.6 if k % 2 == 0 else 4.4), (0.35, 4.6), (0.9, 3.4), (1.5, 1.4)]
    vs = [bm.verts.new((x, 0.0, z)) for x, z in prof]; f = bm.faces.new(vs)
    ext = bmesh.ops.extrude_face_region(bm, geom=[f]); bmesh.ops.translate(bm, vec=Vector((0, 0.35, 0)), verts=[v for v in ext['geom'] if isinstance(v, bmesh.types.BMVert)])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bmesh.ops.translate(bm, vec=Vector((0, 7.4, 0)), verts=bm.verts)
    bmesh.ops.rotate(bm, cent=Vector((0, 0, 0)), matrix=Matrix.Rotation(a, 3, 'Z'), verts=bm.verts)
    o = obj_from_bm('pt', bm); m = o.modifiers.new('bev', 'BEVEL'); m.width = 0.12; m.segments = 2; pts_.append(o)
    pts_.append(sphere('ball', 0.45, (-math.sin(a) * 7.58, math.cos(a) * 7.58, (5.9 if k % 2 == 0 else 4.7)), 12, 6))
gems = []
for k in range(8):
    a = 2 * math.pi * (k + 0.5) / 8
    g = gem('ruby', 0.75, 0.5, (0, 0, 0), 8, 'Y'); g.data.transform(Matrix.Translation((0, 7.85, -0.2))); g.data.transform(Matrix.Rotation(a, 4, 'Z')); gems.append(g)
gold = join('Gold', [band] + pts_); box_uv(gold, 0.25)
SC['crown'] = fin('RE_Secret_Crown_', [(gold, 'Gold', True, m57('gold')), (join('Gems', gems), 'Gems', False, m57('ruby'))])

# 3. Worm King's Tooth: a fang longer than a hand, a gold cap on the root
tpts = [(0, 0, 0)] + [(0, 18.0 * (i / 20), -4.5 * (i / 20) ** 2) for i in range(1, 21)]
fangt = sweep('fangt', tpts, lambda t: [(math.cos(2 * math.pi * k / 14) * (2.4 * (1 - t) ** 0.8 + 0.04) * (1.15 if math.cos(2 * math.pi * k / 14) > 0 else 1.0),
                                        math.sin(2 * math.pi * k / 14) * (2.0 * (1 - t) ** 0.8 + 0.04)) for k in range(14)], up=Vector((1, 0, 0)))
root_ = lathe_y('root', [(0.0, -3.6), (1.6, -3.4), (2.4, -2.2), (2.5, 0.2), (0.0, 0.2)], 24)
capg = lathe_y('cap', [(2.55, -1.4), (2.85, -1.2), (2.85, 0.6), (2.5, 0.9), (2.45, -1.4)], 32)
ridge = torus('ridge', 2.8, 0.18, (0, -0.3, 0), 32, 8, 'Y')
tooth_b = join('Bone', [fangt, root_]); box_uv(tooth_b, 0.12)
tooth_b.data.transform(Matrix.Translation((0, -7.0, 2.0)))
tooth_g = join('Gold', [capg, ridge]); box_uv(tooth_g, 0.3); tooth_g.data.transform(Matrix.Translation((0, -7.0, 2.0)))
SC['tooth'] = fin('RE_Secret_WormTooth_', [(tooth_b, 'Bone', True, m57('bone')), (tooth_g, 'Gold', True, m57('gold'))])

# 4. Abyssal Black Pearl: a black pearl held in a silver claw, a ring at the top for a chain
pearl = sphere('pearl', 2.1, (0, 0, 0), 40, 20)
claws = []
for k in range(5):
    a = 2 * math.pi * k / 5
    cp = [(math.cos(a) * 1.0, math.sin(a) * 1.0, -2.9), (math.cos(a) * 2.1, math.sin(a) * 2.1, -1.7), (math.cos(a) * 2.3, math.sin(a) * 2.3, 0.1), (math.cos(a) * 1.7, math.sin(a) * 1.7, 1.3)]
    claws.append(horn('claw', cp, 0.32, 0.12, 8))
cup = lathe('cup', [(0.0, -3.3), (1.2, -3.2), (1.5, -2.7), (1.1, -2.3), (0.0, -2.35)], 24)
loop = torus('loop', 0.7, 0.16, (0, 0, -3.9), 24, 8, 'Y')
sil = join('Silver', claws + [cup, loop]); box_uv(sil, 0.3)
SC['pearl'] = fin('RE_Secret_BlackPearl_', [(sil, 'Silver', True, m57('silver')), (join('Pearl', [pearl]), 'Pearl', True, m57('black'))])

# ============================================================================================ previews
sheet(os.path.join(OUT, 'kharese_preview.png'), [(SC['fang'], (0, 0, -90), (-36, 0, 8), 1.0), (SC['khopesh'], (0, 0, -90), (-22, 0, -14), 1.0)], 110)
sheet(os.path.join(OUT, 'secrets_preview.png'), [(SC['starheart'], (20, 0, 25), 0, 1), (SC['crown'], (15, 0, 0), 0, 1), (SC['tooth'], (0, 0, 70), 0, 1), (SC['pearl'], (0, 0, 20), 0, 1)], cols=2)
sheet(os.path.join(OUT, 'icons_preview.png'), [(SC['icons'][:1], (0, 0, 0), 0, 1), (SC['icons'][1:], (0, 0, 0), 0, 1)], cols=2)
print('ITEMS57 DONE')
