# Deadeye war paint: paints Native war paint straight into the UV layout of the game's own body mesh (BasSDK HumanMale /
# HumanFemale _Complete_Model.fbx), so in game it can be laid over any brave's skin as a see-through layer - the skin colour under it
# stays his own. Each design is painted in 3D (across the eyes, down the chin, dots on the shoulders...) and baked into UV space.
# Also renders faces wearing each design on light, medium and dark skin, to check how they look.
# Run (CI):  python warpaint_blender.py <sdk_characters_sources_dir> <out_dir>
import bpy, os, sys, json, math
import numpy as np
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
SRC, OUT = sys.argv[-2], sys.argv[-1]
os.makedirs(OUT, exist_ok=True)
LOG = open(os.path.join(OUT, "warpaint_log.txt"), "w")
def log(*a): print(*a); LOG.write(" ".join(str(x) for x in a) + "\n"); LOG.flush()
TEX = 512                                                                        # 512: light on the headset's memory, plenty for paint
rng = np.random.default_rng(11)

def load_body(who):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=os.path.join(SRC, f"{who}_Complete_Model.fbx"))
    arm = next(o for o in bpy.context.scene.objects if o.type == "ARMATURE")
    parts = {o.name: o for o in bpy.context.scene.objects if o.type == "MESH"}
    lod0 = {n: o for n, o in parts.items() if "LOD0" in n} or parts
    return arm, lod0

def face_mesh(arm, lod0):
    """the LOD0 mesh that carries the face: the one with the most vertices on the Head bone"""
    best, bn = None, -1
    for n, o in lod0.items():
        gi = {g.index: g.name for g in o.vertex_groups}
        k = sum(1 for v in o.data.vertices if any(gi.get(g.group) == "Head" and g.weight > 0.5 for g in v.groups))
        log(n, "verts", len(o.data.vertices), "head verts", k)
        if k > bn: best, bn = o, k
    return best

# ------------------------------------------------------------------ the designs, in head space
# hy: 0 at the bottom of the head (chin/jaw) .. 1 at the crown.  hx: -1..1 across the face (+ = his left).  front: >0 facing forward.
def brush(shape):
    """ragged, hand-painted edges"""
    return rng.random(shape).astype(np.float32)

PAL = dict(red=(150, 18, 12), white=(235, 230, 220), black=(16, 12, 10), blue=(35, 70, 140), ochre=(190, 120, 40), yellow=(215, 170, 40), green=(40, 95, 55))
def C(n): return np.array(PAL[n], np.float32)
def band(v, a, b, soft=0.012): return np.clip((v - a) / soft, 0, 1) * np.clip((b - v) / soft, 0, 1)
def lines(v, start, step, width, count, soft=0.006):
    return np.clip(sum(band(v, start + k * step, start + k * step + width, soft) for k in range(count)), 0, 1)
def dots(x, y, freq, size):
    return ((np.cos(x * freq) > 1 - size) & (np.cos(y * freq) > 1 - size)).astype(np.float32)

# ------------------------------------------------------------------ FACE decals (head only). hy 0 chin .. 1 crown, hx -1..1 (+ his left), f = facing forward
def face_designs(hy, hx, f):
    ax = np.abs(hx); fc = np.clip((f - 0.15) / 0.2, 0, 1)
    D = []
    D.append([("red", band(hy, 0.44, 0.57) * band(ax, -1, 0.95)), ("white", band(hy, 0.405, 0.435, 0.006) * band(ax, -1, 0.9)), ("black", band(hy, -0.02, 0.17) * (band(hx, -0.16, -0.10, 0.01) + band(hx, 0.10, 0.16, 0.01) + band(hx, -0.03, 0.03, 0.01)))])   # red mask
    D.append([("red", band(hy, -0.02, 0.36)), ("black", band(hy, 0.36, 0.395, 0.006))])                                   # red jaw
    D.append([("ochre", band(hy, 0.43, 0.57) * band(ax, -1, 1.05))])                                                      # ochre over the eyes
    D.append([("black", band(hy, 0.10, 0.70) * np.clip(hx / 0.02, 0, 1)), ("white", np.clip(-hx / 0.02, 0, 1) * lines(hy, 0.22, 0.10, 0.04, 3))])   # split face
    D.append([("blue", np.clip((ax - 0.32) / 0.03, 0, 1) * lines(hy, 0.28, 0.06, 0.03, 3)), ("black", band(hy, 0.57, 0.64))])              # shaman stripes
    D.append([("black", band(hy, 0.42, 0.58) * band(ax, -1, 1.1))])                                                       # black mask
    D.append([("white", band(hy, -0.02, 0.40))])                                                                          # white jaw
    D.append([("red", np.clip((ax - 0.25) / 0.03, 0, 1) * lines(hy, 0.20, 0.09, 0.045, 3))])                            # red claw marks on the cheeks
    D.append([("black", band(hx, -0.07, 0.07, 0.01) * band(hy, 0.05, 0.85))])                                             # black line down the middle
    D.append([("white", dots(hx * 3.0, hy * 6.0, 6.0, 0.25) * band(hy, 0.30, 0.60) * band(ax, 0.25, 1.0))])               # white dots under the eyes
    D.append([("red", band(hy, 0.62, 0.80)), ("black", band(hy, 0.42, 0.56) * band(ax, -1, 0.9))])                        # red brow, black mask
    D.append([("yellow", band(hy, 0.44, 0.56) * band(ax, -1, 0.95)), ("black", band(hy, 0.40, 0.43, 0.006))])             # yellow mask
    D.append([("black", np.clip((hy - 0.05 - (ax * 0.55)) / 0.02, 0, 1) * band(hy, 0.0, 0.45))])                          # black chevron chin
    D.append([("green", band(hy, 0.44, 0.56) * band(ax, -1, 0.95)), ("white", band(hx, -0.05, 0.05, 0.01) * band(hy, 0.2, 0.44))])    # green mask, white nose line
    D.append([("red", np.clip(hx / 0.02, 0, 1) * band(hy, 0.05, 0.75)), ("black", np.clip(-hx / 0.02, 0, 1) * lines(hy, 0.25, 0.12, 0.05, 3))])   # red half
    # ---- 16-28: from the user's references (the face paint chart and the photos)
    hatch = lambda: (np.mod(hx * 22.0, 1.0) < 0.22).astype(np.float32)                    # fine vertical lines, like the photos' cheeks
    cheeks = np.clip((ax - 0.28) / 0.04, 0, 1) * np.clip((0.95 - ax) / 0.04, 0, 1) * band(hy, 0.12, 0.40)
    D.append([("red", band(hy, 0.40, 0.66) * band(ax, -1, 0.92)), ("black", cheeks * hatch()), ("black", band(hx, -0.03, 0.03, 0.008) * band(hy, -0.02, 0.18))])     # 16 red mask, hatched cheeks
    vstripe = np.clip(1 - np.abs(ax - 0.30) / 0.09, 0, 1) * band(hy, 0.30, 0.95)
    D.append([("red", np.clip(vstripe * 2, 0, 1)), ("red", band(hy, 0.52, 0.58, 0.01) * band(ax, 0.25, 0.85)), ("black", cheeks * hatch())])                          # 17 red vertical stripes over the eyes
    D.append([("red", band(hy, -0.02, 0.86) * band(ax, -1, 1.1))])                                                                                                       # 18 messenger: all red
    D.append([("green", band(hy, -0.02, 0.86) * band(ax, -1, 1.1)), ("black", band(hy, 0.44, 0.57) * band(ax, -1, 1.0))])                                               # 19 winter camouflage
    D.append([("black", np.clip(1 - np.abs(ax - 0.33) / 0.06, 0, 1) * band(hy, 0.10, 0.50)), ("black", np.clip(1 - np.abs(ax - 0.52) / 0.05, 0, 1) * band(hy, 0.18, 0.48))])   # 20 mourning streaks
    vee = np.clip(1 - np.abs(hy - (0.70 + ax * 0.45)) / 0.05, 0, 1) * band(ax, -1, 0.45) * band(hy, 0.62, 0.95)
    D.append([("red", vee), ("red", np.clip((ax - 0.35) / 0.03, 0, 1) * lines(hy, 0.22, 0.08, 0.03, 3)), ("yellow", np.clip((ax - 0.35) / 0.03, 0, 1) * lines(hy, 0.26, 0.08, 0.025, 3))])   # 21 hunter
    wing = np.clip(1 - np.abs(hy - (0.50 + (ax - 0.25) * 0.55)) / (0.09 - ax * 0.05), 0, 1) * band(ax, 0.15, 1.0)
    D.append([("black", wing)])                                                                                                                                         # 22 stickball: black wings
    smile = np.clip(1 - np.abs(hy - (0.10 + hx * hx * 0.25)) / 0.035, 0, 1) * band(ax, -1, 0.55)
    D.append([("black", band(hy, 0.44, 0.57) * band(ax, -1, 1.0)), ("red", smile)])                                                                                     # 23 seasoned warrior
    flame = np.clip(1 - np.abs(ax - 0.33 - 0.05 * np.sin(hy * 60)) / 0.08, 0, 1) * band(hy, 0.22, 0.44)
    D.append([("red", flame), ("yellow", np.clip(1 - np.abs(ax - 0.33) / 0.035, 0, 1) * band(hy, 0.24, 0.40))])                                                         # 24 fire keeper
    D.append([("black", band(hy, -0.02, 0.28) * 0.55), ("white", band(hy, 0.46, 0.49, 0.006) * band(ax, 0.2, 0.8))])                                                    # 25 musician: grey chin
    cross = (band(hx, -0.04, 0.04, 0.01) * band(hy, 0.70, 0.90)) + (band(hy, 0.77, 0.81, 0.01) * band(ax, -1, 0.15))
    D.append([("blue", band(hy, 0.43, 0.60) * band(ax, -1, 1.0)), ("white", np.clip(cross, 0, 1)), ("blue", np.clip((ax - 0.40) / 0.03, 0, 1) * band(hy, 0.18, 0.40))])   # 26 wartime shaman
    D.append([("white", band(hy, 0.42, 0.86) * band(ax, -1, 1.05)), ("black", band(hy, -0.02, 0.22))])                                                                   # 27 chief: white over, black chin
    tri = np.clip((0.40 - hy) - np.abs(ax - 0.55) * 0.6, 0, 1) * 8 * band(hy, 0.15, 0.40)
    D.append([("red", band(hx, -0.03, 0.03, 0.008) * band(hy, 0.30, 0.92)), ("black", band(hx, -0.08, -0.03, 0.008) * band(hy, 0.30, 0.92)), ("red", np.clip(tri, 0, 1))])   # 28 coming of age
    return [[(col, a * fc) for col, a in d] for d in D]

# ------------------------------------------------------------------ BODY decals (chest, shoulders, arms). bx: across, in head-widths (+ his left); by: height in head-widths
# above the chin (shoulders about -1.3, navel about -4); f: facing forward (+) or back (-)
def body_designs(bx, by, f):
    ax = np.abs(bx); torso = np.clip((2.6 - ax) / 0.2, 0, 1); arm = np.clip((ax - 2.4) / 0.2, 0, 1); front = np.clip(f / 0.2 + 0.5, 0, 1)
    D = []
    D.append([("white", dots(bx, by, 20.0, 0.26) * np.clip((ax - 1.0) / 0.4, 0, 1) * np.clip((by + 1.9) / 0.3, 0, 1))])                  # white dots on the shoulders
    D.append([("red", band(by, -2.4, -2.0, 0.03) * torso), ("red", band(by, -3.2, -2.8, 0.03) * torso)])                                    # two red bands across the chest
    D.append([("black", arm * lines(-by + ax * 0, 1.6, 0.9, 0.25, 4, 0.03))])                                                                # black rings round the arms
    D.append([("white", torso * front * lines(bx, -1.2, 0.8, 0.18, 4, 0.03) * band(by, -4.2, -1.6, 0.05))])                                # white stripes down the chest
    D.append([("red", torso * front * np.clip(1 - (np.hypot(bx - 0.6, by + 2.5) / 0.55), 0, 1) ** 0.2)])                                  # a red handprint over the heart
    D.append([("yellow", arm * np.clip(1 - np.abs(((ax * 3.0) % 2.0) - 1.0 - (by * 0.8 % 1.0) * 0.0) * 4.0, 0, 1) * band(by, -6, -1.4, 0.05))])  # yellow lightning down the arms
    D.append([("black", torso * front * band(by, -2.0, -1.4, 0.04))])                                                                       # a black collar
    D.append([("red", arm * band(by, -6, -1.3, 0.05))])                                                                                     # red arms
    D.append([("white", torso * front * (np.clip(1 - np.abs(bx - (by + 2.8) * 0.8) / 0.12, 0, 1) + np.clip(1 - np.abs(bx + (by + 2.8) * 0.8) / 0.12, 0, 1)) * band(by, -4.0, -1.6, 0.05))])   # a white X on the chest
    D.append([("blue", torso * front * lines(by, -4.0, 0.45, 0.14, 5, 0.03) * np.clip((ax - 0.4) / 0.1, 0, 1))])                         # blue ribs
    D.append([("ochre", torso * front * band(by, -3.8, -1.5, 0.05) * np.clip((0.22 - ax) / 0.06, 0, 1))])                                           # an ochre stripe down the middle
    D.append([("white", dots(bx, by, 14.0, 0.22) * torso * front * band(by, -4.2, -1.6, 0.05)), ("red", arm * band(by, -2.2, -1.5, 0.05))])  # white spots all over the chest, red shoulders
    D.append([("black", np.clip(bx / 0.03, 0, 1) * band(by, -3.2, -1.3, 0.05) * torso * np.clip((2.2 - ax) / 0.4, 0, 1)), ("white", np.clip(-bx / 0.03, 0, 1) * torso * front * lines(by, -3.0, 0.45, 0.12, 4, 0.03) * np.clip((1.6 - ax) / 0.3, 0, 1))])                                                     # half the chest black
    D.append([("green", arm * lines(-by, 1.8, 0.7, 0.18, 5, 0.03)), ("white", torso * front * band(by, -1.9, -1.6, 0.03))])                 # green arm bands, white collar line
    D.append([("red", torso * front * np.clip(1 - np.abs(by + 2.6 + 0.6 * np.sin(bx * 3.0)) / 0.18, 0, 1))])                               # a red zigzag across the chest
    return D

def compose(layers, shape, noise):
    ragged = 0.85 + 0.3 * (noise - 0.5)
    rgb = np.zeros(shape + (3,), np.float32); a = np.zeros(shape, np.float32)
    for col, al in layers:
        al = np.clip(al * ragged, 0, 1); rgb = rgb * (1 - al[..., None]) + C(col) * al[..., None]; a = np.maximum(a, al)
    return rgb, a

def frame_of(o, arm):
    gi = {g.index: g.name for g in o.vertex_groups}
    inv = arm.matrix_world.inverted() @ o.matrix_world
    hv = np.array([tuple(inv @ v.co) for v in o.data.vertices if any(gi.get(g.group) == "Head" and g.weight > 0.6 for g in v.groups)], np.float32)
    up = int(np.argmax(hv.max(0) - hv.min(0))); others = [i for i in range(3) if i != up]; c = hv.mean(0)
    asym = [(abs((hv[:, i] - c[i]).max()) - abs((hv[:, i] - c[i]).min()), i) for i in others]
    best = max(asym, key=lambda t: abs(t[0])); fwd_i = best[1]; fwd_s = 1.0 if best[0] > 0 else -1.0
    if up == 1: fwd_i, fwd_s = 2, 1.0                                             # the rig's own convention: Y up, +Z forward (the back of the skull outreaches the nose)
    side_i = [i for i in others if i != fwd_i][0]
    return dict(up=up, fwd_i=fwd_i, fwd_s=fwd_s, side_i=side_i, c=c, ymin=hv[:, up].min(), ymax=hv[:, up].max(), half=(hv[:, side_i].max() - hv[:, side_i].min()) / 2)

def bake(o, arm, F, kind):
    me = o.data; me.calc_loop_triangles()
    uvl = me.uv_layers[0].data                                                    # the first UV set: the one the game's materials use
    log(o.name, 'uv sets', [u.name for u in me.uv_layers])
    gi = {g.index: g.name for g in o.vertex_groups}
    inv = arm.matrix_world.inverted() @ o.matrix_world
    P = np.array([tuple(inv @ v.co) for v in me.vertices], np.float32)           # armature space (Blender: Z up here)
    def wsum(v, names): return sum(g.weight for g in v.groups if gi.get(g.group) in names)
    headw = np.array([wsum(v, {"Head"}) for v in me.vertices], np.float32)
    chestw = np.array([wsum(v, {"Spine2", "Spine1", "Spine", "LeftShoulder", "RightShoulder", "Neck", "LeftArm", "RightArm", "LeftForeArm", "RightForeArm"}) for v in me.vertices], np.float32)
    up, fwd_i, fwd_s, side_i, c, ymin, ymax, half = F["up"], F["fwd_i"], F["fwd_s"], F["side_i"], F["c"], F["ymin"], F["ymax"], F["half"]
    log(o.name, "up axis", up, "forward axis", fwd_i, fwd_s, "head height", float(ymax - ymin))
    if kind == "face": tris = [lt for lt in me.loop_triangles if max(headw[list(lt.vertices)]) > 0.3]
    else: tris = [lt for lt in me.loop_triangles if max(chestw[list(lt.vertices)]) > 0.2]
    nD = 28 if kind == "face" else 15
    imgs = [np.zeros((TEX, TEX, 4), np.float32) for _ in range(nD)]
    for lt in tris:
        vi = list(lt.vertices); uv = np.array([tuple(uvl[li].uv) for li in lt.loops], np.float32)
        px = uv * TEX
        x0, y0 = np.floor(px.min(0)).astype(int); x1, y1 = np.ceil(px.max(0)).astype(int)
        x0, y0 = max(0, x0), max(0, y0); x1, y1 = min(TEX - 1, x1), min(TEX - 1, y1)
        if x1 < x0 or y1 < y0: continue
        gx, gy = np.meshgrid(np.arange(x0, x1 + 1) + 0.5, np.arange(y0, y1 + 1) + 0.5)
        (ax, ay), (bx, by), (cx_, cy_) = px
        den = (by - cy_) * (ax - cx_) + (cx_ - bx) * (ay - cy_)
        if abs(den) < 1e-9: continue
        l1 = ((by - cy_) * (gx - cx_) + (cx_ - bx) * (gy - cy_)) / den
        l2 = ((cy_ - ay) * (gx - cx_) + (ax - cx_) * (gy - cy_)) / den
        l3 = 1 - l1 - l2
        inside = (l1 >= -0.02) & (l2 >= -0.02) & (l3 >= -0.02)
        if not inside.any(): continue
        Pt = P[vi]; p = l1[..., None] * Pt[0] + l2[..., None] * Pt[1] + l3[..., None] * Pt[2]
        n = np.cross(Pt[1] - Pt[0], Pt[2] - Pt[0]); n = n / (np.linalg.norm(n) + 1e-9)
        hy = (p[..., up] - ymin) / max(1e-6, ymax - ymin)
        hx = (p[..., side_i] - c[side_i]) / max(1e-6, half)
        front = ((p[..., fwd_i] - c[fwd_i]) * fwd_s) / max(1e-6, half) + 0.6 * n[fwd_i] * fwd_s
        chest = np.clip((l1 * chestw[vi[0]] + l2 * chestw[vi[1]] + l3 * chestw[vi[2]]) - (l1 * headw[vi[0]] + l2 * headw[vi[1]] + l3 * headw[vi[2]]), 0, 1)
        headness = l1 * headw[vi[0]] + l2 * headw[vi[1]] + l3 * headw[vi[2]]
        noise = rng.random(hy.shape).astype(np.float32)
        if kind == "face": D = face_designs(hy, hx, front * (headness > 0.35))
        else:
            bx = (p[..., side_i] - c[side_i]) / max(1e-6, half); by = (p[..., up] - ymin) / max(1e-6, half)
            D = [[(col, al * chest) for col, al in d] for d in body_designs(bx, by, np.full(hy.shape, n[fwd_i] * fwd_s, np.float32))]
        res = [compose(d, hy.shape, noise) for d in D]
        ys, xs = np.nonzero(inside)
        for k, (rgb, a) in enumerate(res):
            I = imgs[k]; yy = ys + y0; xx = xs + x0
            aa = a[ys, xs]
            m = aa > I[yy, xx, 3]
            I[yy[m], xx[m], :3] = rgb[ys, xs][m]; I[yy[m], xx[m], 3] = aa[m]
    return imgs

def save(img, path):
    from PIL import Image, ImageFilter
    a = img[..., 3]
    # pad the paint out a few pixels so the UV seams don't show a hairline
    rgba = np.dstack([img[..., :3], a * 255]).clip(0, 255).astype(np.uint8)
    im = Image.fromarray(rgba[::-1].copy(), "RGBA")                              # UV v=0 is the bottom row
    rgb = im.convert("RGB").filter(ImageFilter.MaxFilter(5)); al = im.getchannel("A")
    im = Image.merge("RGBA", (*Image.composite(im.convert("RGB"), rgb, al.point(lambda v: 255 if v > 0 else 0)).split(), al.filter(ImageFilter.MaxFilter(3))))
    im.save(path)

info = {}
for who in ("HumanMale", "HumanFemale"):
    try:
        arm, lod0 = load_body(who)
        g = "Male" if who == "HumanMale" else "Female"
        head = next((o for n, o in lod0.items() if n.lower().startswith("head")), None) or face_mesh(arm, lod0)
        body = next((o for n, o in lod0.items() if "unified" in n.lower() or n.lower().startswith("body")), None)
        chest = next((o for n, o in lod0.items() if n.lower().startswith("chest")), None)
        F = frame_of(head, arm)
        info[g] = {}
        for k, img in enumerate(bake(head, arm, F, "face")): save(img, os.path.join(OUT, f"DE_WP_{g}_F{k + 1}.png"))
        for part, o_ in (("Chest", chest), ("Body", body)):
            if o_ is None: continue
            for k, img in enumerate(bake(o_, arm, F, "body")): save(img, os.path.join(OUT, f"DE_WP_{g}_B{k + 1}_{part}.png"))
            info[g][part] = {"mesh": o_.name, "vertices": len(o_.data.vertices)}
        log(who, "baked", info[g])
        if g == "Female": continue                                                 # the looks: the braves are men
        # ---- the looks: random face + body paint on light, medium and dark skin
        sc = bpy.context.scene
        hairm = bpy.data.materials.new("Hair"); hairm.use_nodes = True; hairm.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.02, 0.015, 0.012, 1)
        for ob in sc.objects:
            if ob.type != "MESH": continue
            hairy = ob.name.startswith("Hair_LOD0")
            ob.hide_render = not (ob in (head, chest) or hairy or ob.name.startswith(("HandLeft_LOD0", "HandRight_LOD0", "Legs_LOD0")))
            if hairy: ob.data.materials.clear(); ob.data.materials.append(hairm)
        cam = bpy.data.objects.new("C", bpy.data.cameras.new("C")); sc.collection.objects.link(cam); sc.camera = cam
        sun = bpy.data.objects.new("S", bpy.data.lights.new("S", "SUN")); sc.collection.objects.link(sun); sun.rotation_euler = (1.0, 0.0, 0.4); sun.data.energy = 3.5
        w = bpy.data.worlds.new("W"); sc.world = w; w.use_nodes = True; w.node_tree.nodes["Background"].inputs["Strength"].default_value = 0.8
        sc.render.engine = "CYCLES"; sc.cycles.device = "CPU"; sc.cycles.samples = 20; sc.cycles.use_denoising = False
        sc.render.resolution_x, sc.render.resolution_y = 600, 800
        gi = {gg.index: gg.name for gg in head.vertex_groups}
        hp = [head.matrix_world @ v.co for v in head.data.vertices if any(gi.get(gg.group) == "Head" and gg.weight > 0.6 for gg in v.groups)]
        c = sum(hp, Vector()) / len(hp); hgt = max(p.z for p in hp) - min(p.z for p in hp)
        front = Vector((0, -1, 0))
        def skinmat(name, rgb, tex):
            m = bpy.data.materials.new(name); m.use_nodes = True; nt = m.node_tree; bsdf = nt.nodes["Principled BSDF"]; bsdf.inputs["Roughness"].default_value = 0.6
            if tex is None: bsdf.inputs["Base Color"].default_value = (*rgb, 1); return m
            im = nt.nodes.new("ShaderNodeTexImage"); im.image = bpy.data.images.load(tex)
            mix = nt.nodes.new("ShaderNodeMixRGB"); mix.inputs[1].default_value = (*rgb, 1)
            nt.links.new(im.outputs["Alpha"], mix.inputs[0]); nt.links.new(im.outputs["Color"], mix.inputs[2]); nt.links.new(mix.outputs[0], bsdf.inputs["Base Color"])
            return m
        tones = [(0.80, 0.60, 0.46), (0.62, 0.43, 0.30), (0.52, 0.34, 0.22), (0.38, 0.24, 0.16), (0.24, 0.15, 0.10)]
        combos = [(k + 1, ((k * 7) % 15) + 1, tones[k % 5]) for k in range(28)] + [(0, 0, tones[2])]
        for i, (fk, bk, rgb) in enumerate(combos):
            ft = os.path.join(OUT, f"DE_WP_{g}_F{fk}.png") if fk else None; bt = os.path.join(OUT, f"DE_WP_{g}_B{bk}_Chest.png") if bk else None
            head.data.materials.clear(); head.data.materials.append(skinmat(f"h{i}", rgb, ft))
            if chest is not None: chest.data.materials.clear(); chest.data.materials.append(skinmat(f"c{i}", rgb, bt))
            plain = skinmat(f"p{i}", rgb, None)
            for ob in sc.objects:
                if ob.type == "MESH" and ob.name.startswith(("HandLeft_LOD0", "HandRight_LOD0", "Legs_LOD0")): ob.data.materials.clear(); ob.data.materials.append(plain)
            # head and upper body, a little off to the side so the shoulders show
            tgt = c - Vector((0, 0, hgt * 1.3)); d = (front + Vector((0.35, 0, 0))).normalized()
            cam.location = tgt + d * hgt * 9.0; cam.rotation_euler = (tgt - cam.location).to_track_quat("-Z", "Y").to_euler()
            cam.data.lens = 50; cam.data.clip_start = hgt * 0.01; cam.data.clip_end = hgt * 80
            sc.render.filepath = os.path.join(OUT, f"look_{i:02d}_F{fk}_B{bk}.png"); bpy.ops.render.render(write_still=True)
        log(who, "looks rendered")
    except Exception:
        import traceback; log(who, traceback.format_exc())
json.dump(info, open(os.path.join(OUT, "DE_WarPaint_info.json"), "w"), indent=1)
log("done", info)
