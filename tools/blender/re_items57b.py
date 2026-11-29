# Rage Engine 0.57b - three more faction weapons (Outlaw cleaver, Wildfolk spear, Eye sickle-sword) and five more
# secret finds. blender -b -P re_items57b.py -- <outdir> <texdir55> <texdir54>
# Weapons along +Y from the grip, edge toward +Z, thickness X; cm. Small items real size, centred.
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
_src = open(os.path.join(os.path.dirname(os.path.abspath(__file__)), 're_items55.py')).read()
_head = _src.split('# ============================================================================================ 1. BLACKWAKE')[0]
_head = _head.split('argv = sys.argv')[0] + _head.split("def want(n)")[1].split('\n', 1)[1]
exec(_head)
exec(_src.split('# ============================================================================================ preview sheets')[1].split('S = dict(SCENE)')[0])
def T(f): return os.path.join(TEX, f)
def T4(f): return os.path.join(TEX54, f)

MM = {}
def mm(key):
    if key in MM: return MM[key]
    f = {
        'old': lambda: matimg('old57', T('steel_old.png'), 0.45, metal=0.9), 'black': lambda: matimg('black57', T('blackblade.png'), 0.25, metal=0.9),
        'walnut': lambda: matimg('walnut57', T('walnut.png'), 0.45), 'ash': lambda: matimg('ash57', T('ash.png'), 0.55), 'iron': lambda: matimg('iron57', T4('iron.png'), 0.5, metal=0.8),
        'gun': lambda: matimg('gun57', T('gunmetal.png'), 0.35, metal=0.9), 'wrap': lambda: matimg('wrap57', T4('leather_wrap.png'), 0.7), 'leather': lambda: matimg('leather57', T4('leather.png'), 0.7),
        'bone': lambda: matimg('bone57', T4('bone.png'), 0.5), 'feather': lambda: matimg('feather57', T('feather.png'), 0.8), 'violet': lambda: matcol('violet57', (0.55, 0.2, 0.95), 0.05, 0, 4.0),
        'gold': lambda: matimg('gold57', T('gold.png'), 0.22, metal=1.0), 'bronze': lambda: matimg('bronze57', T4('bronze.png'), 0.3, metal=1.0), 'cyan': lambda: matcol('cyan57', (0.35, 0.85, 1.0), 0.05, 0, 5.0),
        'jade': lambda: matimg('jade57', T('jade.png'), 0.1), 'red': lambda: matcol('red57', (0.6, 0.05, 0.05), 0.4), 'ruby': lambda: matcol('ruby57', (0.75, 0.03, 0.06), 0.05, 0, 0.6),
        'glass': lambda: matcol('glass57', (0.16, 0.08, 0.24), 0.03), 'dark': lambda: matcol('dark57', (0.02, 0.02, 0.03), 0.3), 'wood': lambda: matimg('wood57', T4('wood.png'), 0.6),
    }[key]
    MM[key] = f(); return MM[key]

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
    def sec(t):
        r = r0 + (r1 - r0) * t
        return [(math.cos(2 * math.pi * k / seg) * r, math.sin(2 * math.pi * k / seg) * r) for k in range(seg)]
    return sweep(name, pts, sec, up=Vector((1, 0, 0)))

def chain(name, start, n, step, r=0.55, t=0.14):
    links = []
    for i in range(n):
        o = torus(name, r, t, (0, 0, 0), 20, 6, 'Y' if i % 2 == 0 else 'Z'); apply_all(o)
        o.data.transform(Matrix.Diagonal((1.0, 1.0, 1.6, 1.0)) if i % 2 == 0 else Matrix.Diagonal((1.6, 1.0, 1.0, 1.0)))
        o.data.transform(Matrix.Translation(Vector(start) + Vector((0, -step * i, 0))))
        links.append(o)
    return links

SC = {}
reset()
# ============================================================================================ GUTTER CLEAVER (Outlaws)
# a butcher's cleaver gone to war: a broad slab of old steel with a hanging hole, a riveted walnut grip, a chain on the pommel ring
def w_cl(t): return (8.0 + 3.2 * t) * (1.0 if t < 0.9 else max(0.0, 1 - (t - 0.9) / 0.1) ** 0.6)
cl = blade('cleaver', 4.0, 36.0, w_cl, curve=0.0, single=True, th=(1.0, 0.45), ns=36, tipclip=0.9)
cl.location = (0, 0, -2.0); apply_all(cl)
boolean(cl, cyl('hole', 1.1, 4.0, (0, 31.0, -0.6), 24, 'X'))
grp = loft('grip', [(-10.0, 0, 1.0, 1.6, 1.4, 2.4), (-6.0, 0, 1.05, 1.7, 1.45, 2.4), (-1.0, 0, 1.0, 1.65, 1.4, 2.4), (3.8, 0, 0.95, 1.55, 1.35, 2.4)], 16)
rivets = [cyl('rv', 0.32, 2.3, (0, y, 0.1), 12, 'X', 0.08) for y in (-7.5, -3.0, 1.5)]
ferr = loft('ferrule', [(3.6, 0, 1.15, 1.8, 1.6, 2.6), (4.6, 0, 1.15, 1.8, 1.6, 2.6)], 16)
ring = torus('ring', 1.4, 0.32, (0, -11.5, 0), 24, 8, 'Z')
links = chain('link', (0, -13.6, 0), 4, 1.65)
steel = join('Blade', [cl]); box_uv(steel, 0.1)
iron = join('Iron', rivets + [ferr, ring] + links); box_uv(iron, 0.3)
box_uv(grp, 0.15)
SC['cleaver'] = fin('RE_GutterCleaver_', [(steel, 'Blade', False, mm('old')), (grp, 'Grip', True, mm('walnut')), (iron, 'Iron', True, mm('iron'))])

# ============================================================================================ THORNSPINE SPEAR (Wildfolk)
# an ash shaft with a leaf-shaped bone head, thorn barbs raked back at its base, a rawhide lashing and two feathers
pole = cyl('pole', 1.55, 175.0, (0, -60.0, 0), 20, 'Y', 0.1)
butt = lathe_y('butt', [(0.0, -149.5), (1.2, -149.0), (1.7, -147.5), (1.7, -144.0), (1.5, -143.0), (0.0, -143.0)], 18)
def w_hd(t): return 6.2 * math.sin(math.pi * min(1.0, 0.18 + t * 0.9)) ** 0.8 * (1.0 if t < 0.97 else max(0.0, 1 - (t - 0.97) / 0.03))
head = blade('head', 27.5, 30.0, w_hd, th=(1.7, 0.5), ns=40)
socket = lathe_y('socket', [(1.7, 24.0), (2.2, 25.5), (2.0, 28.5), (1.3, 30.0), (0.0, 30.0)], 18)
thorns = []
for k in range(4):
    y = 31.0 + k * 2.4
    for sz in (-1, 1):
        bm = bmesh.new(); bmesh.ops.create_cone(bm, cap_ends=True, segments=6, radius1=0.45, radius2=0.0, depth=2.2 - 0.2 * k)
        bmesh.ops.transform(bm, matrix=Matrix.Rotation(math.radians(35 if sz > 0 else 145), 4, 'X'), verts=bm.verts)
        bmesh.ops.translate(bm, vec=Vector((0, y, sz * (w_hd((y - 27.5) / 30.0) / 2 + 0.6))), verts=bm.verts)
        thorns.append(obj_from_bm('thorn', bm))
lash = [torus('lash', 1.95, 0.24, (0, y, 0), 20, 8, 'Y') for y in (21.0, 22.0, 23.0, 24.0)]
fthr = []
for k, (z, a) in enumerate(((1.2, 20), (-1.2, -25))):
    f = box('feather', (0.25, 11.0, 2.4), (0, 15.0, z * 2.4), 0.1, 2); apply_all(f)
    f.data.transform(Matrix.Translation((0, -15.0, -z * 2.4))); f.data.transform(Matrix.Rotation(math.radians(a), 4, 'X')); f.data.transform(Matrix.Translation((0, 15.0, z * 2.4)))
    planar_uv(f, 1, 2, (9.0, -4.0, 21.0, 4.0)); fthr.append(f)
cord = horn('cord', [(0, 21.5, 0.8), (0, 19.0, 2.0), (0, 16.5, 2.6)], 0.15, 0.1, 6)
cord2 = horn('cord', [(0, 21.5, -0.8), (0, 19.0, -2.0), (0, 16.5, -2.6)], 0.15, 0.1, 6)
pole_ = join('Pole', [pole, butt]); box_uv(pole_, 0.08)
bone = join('Bone', [head, socket] + thorns); box_uv(bone, 0.12)
lsh = join('Lashing', lash + [cord, cord2]); box_uv(lsh, 0.3)
fth = join('Feather', fthr)
SC['spear'] = fin('RE_Thornspine_', [(pole_, 'Pole', True, mm('ash')), (bone, 'Bone', True, mm('bone')), (lsh, 'Lashing', True, mm('leather')), (fth, 'Feather', False, mm('feather'))])

# ============================================================================================ VEILCUTTER (The Eye)
# a forward-curving sickle-sword of black steel, a violet glass vein along its spine, an eye in the guard
def w_vc(t): return (3.0 + 2.6 * math.sin(math.pi * min(1.0, t * 0.95)) ** 0.9) * (1.0 if t < 0.88 else max(0.0, 1 - (t - 0.88) / 0.12) ** 0.7)
vc = blade('veil', 5.5, 58.0, w_vc, curve=-0.0013, single=True, th=(0.8, 0.3), ns=56, tipclip=0.0)
vein = blade('vein', 9.0, 46.0, lambda t: 0.6 * (1 - t) + 0.15, curve=-0.0013, single=True, th=(0.95, 0.4), ns=40)
vein.location = (0, 0, 0.35); apply_all(vein)
for v in vein.data.vertices:
    yy = v.co.y; zs = 0.0013 * ((yy - 5.5) ** 2)
    v.co.z = zs + (v.co.z - 0.0013 * ((yy - 9.0) ** 2)) * 0.6 + 0.25
grp2 = grip('grip', -9.5, 3.8, 1.4, 0.88)
guard = cyl('guard', 2.6, 1.2, (0, 4.6, 0.8), 28, 'X', 0.25)
lids = [torus('lid', 1.6, 0.22, (0, 4.6, 0.8), 24, 6, 'X')]
pom = lathe_y('pom', [(0.0, -12.4), (1.1, -12.2), (1.7, -11.2), (1.4, -9.6), (0.0, -9.6)], 18)
irisL = cyl('iris', 1.05, 1.5, (0, 4.6, 0.8), 24, 'X')
iron = join('Iron', [guard] + lids + [pom]); box_uv(iron, 0.3)
glass = join('Glass', [vein, irisL])
blk = join('Blade', [vc]); box_uv(blk, 0.1); box_uv(grp2, 0.2)
SC['veil'] = fin('RE_Veilcutter_', [(blk, 'Blade', False, mm('black')), (iron, 'Iron', True, mm('gun')), (grp2, 'Grip', True, mm('wrap')), (glass, 'Glass', False, mm('violet'))])

# ============================================================================================ SECRET FINDS
# 5. Clockwork Heart (Dalgarian): a bronze heart of gears with a window onto a burning core
lobeL = sphere('lobe', 3.0, (-1.6, 0, 1.6), 32, 16); lobeR = sphere('lobe', 3.0, (1.6, 0, 1.6), 32, 16)
bm = bmesh.new(); bmesh.ops.create_cone(bm, cap_ends=True, segments=32, radius1=4.1, radius2=0.3, depth=6.5)
bmesh.ops.transform(bm, matrix=Matrix.Rotation(math.radians(180), 4, 'X'), verts=bm.verts); bmesh.ops.translate(bm, vec=Vector((0, 0, -1.6)), verts=bm.verts)
tip = obj_from_bm('tip', bm)
heart = lobeL
for o in (lobeR, tip): boolean(heart, o, 'UNION')
heart.data.transform(Matrix.Diagonal((1.0, 0.62, 1.0, 1.0)))
boolean(heart, cyl('win', 1.6, 6.0, (0, 0, 0.8), 32, 'Y'))
def cog(r, teeth, w, loc, axis):
    parts = [cyl('cog', r, w, (0, 0, 0), 32, 'Y', 0.05)]
    for k in range(teeth):
        a = 2 * math.pi * k / teeth
        b = box('tooth', (0.5, w, 0.6), (math.cos(a) * (r + 0.22), 0, math.sin(a) * (r + 0.22)), 0.0)
        b.rotation_euler = (0, -a, 0); parts.append(b)
    g = join('cog', parts); g.data.transform(Matrix.Translation((0, 0, 0)))
    if axis == 'X': g.data.transform(Matrix.Rotation(math.radians(90), 4, 'Z'))
    g.data.transform(Matrix.Translation(loc)); return g
cogs = [cog(1.3, 12, 0.5, (-2.4, -1.75, 2.6), 'Y'), cog(0.9, 9, 0.5, (2.6, -1.6, 2.2), 'Y'), cog(1.1, 10, 0.5, (0.4, -1.65, -2.6), 'Y')]
rimw = torus('rim', 1.65, 0.25, (0, -1.9, 0.8), 32, 8, 'Y')
core = sphere('core', 1.4, (0, 0, 0.8), 24, 12)
bronze = join('Bronze', [heart] + cogs + [rimw]); box_uv(bronze, 0.25)
SC['heart'] = fin('RE_Secret_ClockHeart_', [(bronze, 'Bronze', True, mm('bronze')), (join('Core', [core]), 'Core', True, mm('cyan'))])

# 6. Antler Crown (Wildfolk): a woven band, two branching antlers, red beads
band = torus('band', 7.6, 0.75, (0, 0, 0), 48, 10, 'Z')
twist = []
for k in range(36):
    a = 2 * math.pi * k / 36
    twist.append(sphere('knot', 0.55, (math.cos(a) * 7.6, math.sin(a) * 7.6, 0.35 * math.sin(a * 6)), 10, 6))
ants = []
for sx in (-1, 1):
    base = Vector((sx * 6.0, 2.5, 0.6))
    main = [base + Vector((sx * 1.2 * i, -0.5 * i, 2.2 * i - 0.08 * i * i)) for i in range(8)]
    ants.append(horn('ant', [tuple(p) for p in main], 0.75, 0.15, 10))
    for j, (i0, d) in enumerate(((2, Vector((sx * -0.6, -1.4, 2.4))), (4, Vector((sx * 0.4, 1.6, 2.6))), (6, Vector((sx * 1.5, -0.6, 1.8))))):
        p0 = main[i0]; br = [tuple(p0 + d * (u / 4.0) + Vector((0, 0, 0.2 * u))) for u in range(5)]
        ants.append(horn('tine', br, 0.42, 0.1, 8))
beads = [sphere('bead', 0.55, (math.cos(a) * 8.4, math.sin(a) * 8.4, -0.6), 12, 6) for a in (math.radians(d) for d in (200, 230, 260, 290, 320, 340))]
wood = join('Wood', [band] + twist); box_uv(wood, 0.3)
antl = join('Bone', ants); box_uv(antl, 0.2)
SC['antler'] = fin('RE_Secret_AntlerCrown_', [(wood, 'Wood', True, mm('wood')), (antl, 'Bone', True, mm('bone')), (join('Beads', beads), 'Beads', True, mm('red'))])

# 7. Eye of the Watcher (The Eye): a dark glass orb with a violet iris inside, held in a gunmetal claw
orb = sphere('orb', 3.0, (0, 0, 0), 40, 20)
iris = cyl('iris', 1.3, 0.3, (0, -2.8, 0), 32, 'Y', 0.05)
pupil = cyl('pupil', 0.55, 0.36, (0, -2.95, 0), 24, 'Y')
claws = []
for k in range(4):
    a = 2 * math.pi * (k + 0.5) / 4
    cp = [(math.cos(a) * 1.2, math.sin(a) * 1.2 + 0.8, -3.8), (math.cos(a) * 3.0, math.sin(a) * 3.0, -2.2), (math.cos(a) * 3.25, math.sin(a) * 3.25, 0.2), (math.cos(a) * 2.4, math.sin(a) * 2.4, 2.0)]
    claws.append(horn('claw', cp, 0.42, 0.14, 8))
stand = lathe('stand', [(0.0, -5.6), (2.4, -5.6), (2.6, -5.2), (1.4, -4.6), (0.9, -3.6), (0.0, -3.6)], 32)
SC['watcher'] = fin('RE_Secret_Watcher_', [(join('Iron', claws + [stand]), 'Iron', True, mm('gun')), (join('Orb', [orb]), 'Orb', True, mm('glass')),
                                           (join('Iris', [iris]), 'Iris', False, mm('violet')), (join('Pupil', [pupil]), 'Pupil', True, mm('dark'))])

# 8. Dragon Seal (Rakta): a jade seal block with a coiled gold dragon on top
seal = box('seal', (6.0, 6.0, 4.6), (0, 0, -2.3), 0.35, 3)
coil = [(math.cos(2 * math.pi * u / 28 * 1.6) * (2.2 - 0.03 * u), math.sin(2 * math.pi * u / 28 * 1.6) * (2.2 - 0.03 * u), 0.7 + 0.11 * u) for u in range(29)]
body = sweep('body', coil, lambda t: [(math.cos(2 * math.pi * k / 10) * (0.85 - 0.45 * t), math.sin(2 * math.pi * k / 10) * (0.85 - 0.45 * t)) for k in range(10)], up=Vector((0, 0, 1)))
dhead = sphere('dhead', 0.95, (2.2, 0.0, 0.9), 16, 8, (1.4, 0.9, 0.8))
horns = [horn('dh', [(2.0, sy * 0.4, 1.4), (1.4, sy * 0.7, 2.2), (0.9, sy * 0.8, 2.6)], 0.18, 0.06, 6) for sy in (-1, 1)]
spikes = []
for u in range(2, 26, 3):
    x, y, z = coil[u]
    bm = bmesh.new(); bmesh.ops.create_cone(bm, cap_ends=True, segments=5, radius1=0.25, radius2=0.0, depth=0.7)
    bmesh.ops.translate(bm, vec=Vector((x, y, z + 0.7)), verts=bm.verts); spikes.append(obj_from_bm('sp', bm))
SC['seal'] = fin('RE_Secret_DragonSeal_', [(join('Jade', [seal]), 'Jade', True, mm('jade')), (join('Gold', [body, dhead] + horns + spikes), 'Gold', True, mm('gold'))])

# 9. Gilded Skull Goblet (Outlaws): a skull made into a cup - gold rim, gold stem and foot, rubies for eyes
cran = sphere('cran', 4.2, (0, 0, 0), 40, 20, (0.9, 1.0, 0.92))
for part in (sphere('face', 3.0, (0, -1.7, -1.6), 32, 16, (0.95, 0.85, 0.8)),): boolean(cran, part, 'UNION')
for sx in (-1, 1): boolean(cran, sphere('eye', 1.2, (sx * 1.45, -3.35, -0.9), 20, 10, (1.0, 1.2, 1.05)))
boolean(cran, box('cut', (12, 12, 8), (0, 0, 5.0)))
boolean(cran, sphere('hollow', 3.6, (0, 0.2, 0.6), 32, 16, (0.85, 0.95, 0.85)))
rim = torus('rim', 3.75, 0.3, (0, 0.1, 1.0), 40, 8, 'Z')
stem = lathe('stem', [(1.0, -4.6), (0.7, -5.6), (0.8, -6.6), (2.8, -7.4), (3.0, -7.9), (0.0, -7.9)], 32)
eyes = [gem('ruby', 0.9, 0.6, (sx * 1.45, -3.2, -0.9), 8, 'Y') for sx in (-1, 1)]
SC['goblet'] = fin('RE_Secret_SkullGoblet_', [(join('Bone', [cran]), 'Bone', True, mm('bone')), (join('Gold', [rim, stem]), 'Gold', True, mm('gold')), (join('Gems', eyes), 'Gems', False, mm('ruby'))])

# ============================================================================================ previews
sheet(os.path.join(OUT, 'weapons57b_preview.png'), [(SC['cleaver'], (0, 0, -90), (-40, 0, 26), 1.0), (SC['veil'], (0, 0, -90), (-36, 0, 6), 1.0), (SC['spear'], (0, 0, -90), (-20, 0, -18), 0.55)], 140)
sheet(os.path.join(OUT, 'secrets57b_preview.png'), [(SC['heart'], (0, 0, 15), 0, 1), (SC['antler'], (25, 0, 0), 0, 1), (SC['watcher'], (0, 0, 20), 0, 1),
                                                    (SC['seal'], (20, 0, 30), 0, 1), (SC['goblet'], (5, 0, 20), 0, 1)], cols=3)
print('ITEMS57B DONE')
