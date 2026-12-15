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
TEX = 1024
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

def designs(hy, hx, front, chest, shx, shy, sh_front, noise, top_chest=0.0):
    red = np.array([150, 18, 12], np.float32); white = np.array([235, 230, 220], np.float32)
    black = np.array([16, 12, 10], np.float32); blue = np.array([35, 70, 140], np.float32); ochre = np.array([190, 120, 40], np.float32)
    def band(v, a, b, soft=0.012): return np.clip((v - a) / soft, 0, 1) * np.clip((b - v) / soft, 0, 1)
    face = np.clip((front - 0.15) / 0.2, 0, 1)                                   # only the face, not the back of the head
    ragged = 0.85 + 0.3 * (noise - 0.5)
    out = []
    # 1 - the red mask across the eyes with a white line under it (like the user's archer)
    a1 = band(hy, 0.44, 0.57) * face * band(np.abs(hx), -1, 0.95)
    a1w = band(hy, 0.405, 0.435, 0.006) * face * band(np.abs(hx), -1, 0.9)
    chin = band(hy, -0.02, 0.17) * face * (band(hx, -0.16, -0.10, 0.01) + band(hx, 0.10, 0.16, 0.01) + band(hx, -0.03, 0.03, 0.01))
    out.append([(red, a1), (white, a1w), (black, np.clip(chin, 0, 1) * 0.9)])
    # 2 - the lower face red, edged in black
    a2 = band(hy, -0.02, 0.36) * face
    e2 = band(hy, 0.36, 0.395, 0.006) * face
    out.append([(red, a2), (black, e2)])
    # 3 - war chief: an ochre band across the eyes, white dots down the shoulders and chest
    a3 = band(hy, 0.43, 0.57) * face * band(np.abs(hx), -1, 1.05)
    grid = ((np.sin(shx * 20.0) > 0.74) & (np.sin(shy * 20.0) > 0.74)).astype(np.float32)
    shoulders = np.clip((np.abs(shx) - 0.9) / 0.4, 0, 1) * np.clip((shy - top_chest) / 0.3 + 1, 0, 1)        # the shoulders and upper arms
    dots = grid * chest * shoulders
    out.append([(ochre, a3), (white, dots)])
    # 4 - split face: black over his left side, white stripes on the right
    left = face * band(hy, 0.10, 0.70) * np.clip(hx / 0.02, 0, 1)
    stripes = face * np.clip(-hx / 0.02, 0, 1) * ((band(hy, 0.22, 0.26, 0.006) + band(hy, 0.32, 0.36, 0.006) + band(hy, 0.42, 0.46, 0.006)))
    out.append([(black, left), (white, np.clip(stripes, 0, 1))])
    # 5 - shaman: blue cheek stripes and a black band over the brow
    cheeks = face * np.clip((np.abs(hx) - 0.32) / 0.03, 0, 1) * (band(hy, 0.28, 0.31, 0.005) + band(hy, 0.34, 0.37, 0.005) + band(hy, 0.40, 0.43, 0.005))
    brow = face * band(hy, 0.57, 0.64)
    out.append([(blue, np.clip(cheeks, 0, 1)), (black, brow)])
    res = []
    for layers in out:
        rgb = np.zeros(hy.shape + (3,), np.float32); a = np.zeros(hy.shape, np.float32)
        for col, al in layers:
            al = np.clip(al * ragged, 0, 1)
            rgb = rgb * (1 - al[..., None]) + col * al[..., None]; a = np.maximum(a, al)
        res.append((rgb, a))
    return res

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

def bake(o, arm, F):
    me = o.data; me.calc_loop_triangles()
    uvl = me.uv_layers[0].data                                                    # the first UV set: the one the game's materials use
    log(o.name, 'uv sets', [u.name for u in me.uv_layers])
    gi = {g.index: g.name for g in o.vertex_groups}
    inv = arm.matrix_world.inverted() @ o.matrix_world
    P = np.array([tuple(inv @ v.co) for v in me.vertices], np.float32)           # armature space (Blender: Z up here)
    def wsum(v, names): return sum(g.weight for g in v.groups if gi.get(g.group) in names)
    headw = np.array([wsum(v, {"Head"}) for v in me.vertices], np.float32)
    chestw = np.array([wsum(v, {"Spine2", "Spine1", "LeftShoulder", "RightShoulder", "Neck", "LeftArm", "RightArm"}) for v in me.vertices], np.float32)
    up, fwd_i, fwd_s, side_i, c, ymin, ymax, half = F["up"], F["fwd_i"], F["fwd_s"], F["side_i"], F["c"], F["ymin"], F["ymax"], F["half"]
    log(o.name, "up axis", up, "forward axis", fwd_i, fwd_s, "head height", float(ymax - ymin))
    tris = [lt for lt in me.loop_triangles if max(headw[list(lt.vertices)]) > 0.3 or max(chestw[list(lt.vertices)]) > 0.3]
    imgs = [np.zeros((TEX, TEX, 4), np.float32) for _ in range(5)]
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
        res = designs(hy, hx, front * (headness > 0.35), chest, p[..., side_i] / max(1e-6, half), (p[..., up] - ymin) / max(1e-6, half), n[fwd_i] * fwd_s, noise, top_chest=-1.2)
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
        for n_, o_ in lod0.items(): log(who, "mesh", n_, len(o_.data.vertices))
        F = frame_of(head, arm)
        info[g] = {}
        for part, o_ in (("Head", head), ("Body", body), ("Chest", chest)):
            if o_ is None: continue
            imgs = bake(o_, arm, F)
            for k, img in enumerate(imgs): save(img, os.path.join(OUT, f"DE_WarPaint_{g}_{k + 1}_{part}.png"))
            info[g][part] = {"mesh": o_.name, "vertices": len(o_.data.vertices)}
        log(who, "baked", info[g])
        o = head
        # ---- a look: the face, painted, on light, medium and dark skin
        sc = bpy.context.scene
        keep = {head, chest} if chest is not None else {head, body}
        hairm = bpy.data.materials.new("Hair"); hairm.use_nodes = True; hairm.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.02, 0.015, 0.012, 1)
        for ob in sc.objects:
            if ob.type != "MESH": continue
            hairy = "hair" in ob.name.lower()                                     # (eyebrows and lashes are see-through cards in game: left out here)
            ob.hide_render = not (ob in keep or (hairy and "LOD0" in ob.name and ("hair_04" not in ob.name and "hair_05" not in ob.name)))
            if hairy: ob.data.materials.clear(); ob.data.materials.append(hairm)
        cam = bpy.data.objects.new("C", bpy.data.cameras.new("C")); sc.collection.objects.link(cam); sc.camera = cam
        sun = bpy.data.objects.new("S", bpy.data.lights.new("S", "SUN")); sc.collection.objects.link(sun); sun.rotation_euler = (1.0, 0.0, 0.4); sun.data.energy = 3.5
        w = bpy.data.worlds.new("W"); sc.world = w; w.use_nodes = True; w.node_tree.nodes["Background"].inputs["Strength"].default_value = 0.8
        sc.render.engine = "CYCLES"; sc.cycles.device = "CPU"; sc.cycles.samples = 24; sc.cycles.use_denoising = False
        sc.render.resolution_x, sc.render.resolution_y = 600, 700
        gi = {gg.index: gg.name for gg in o.vertex_groups}
        hp = [o.matrix_world @ v.co for v in o.data.vertices if any(gi.get(gg.group) == "Head" and gg.weight > 0.6 for gg in v.groups)]
        c = sum(hp, Vector()) / len(hp); hgt = max(p.z for p in hp) - min(p.z for p in hp)
        # front: the world direction the face points (the nose side)
        front = Vector((0, -1, 0))                                                 # the bodies face -Y once imported (as in the armor renders)
        for k in range(5):
            for tone, rgb in (("light", (0.80, 0.60, 0.46)), ("medium", (0.52, 0.34, 0.22)), ("dark", (0.24, 0.15, 0.10))):
                m = bpy.data.materials.new(f"P{k}{tone}"); m.use_nodes = True; nt = m.node_tree; bsdf = nt.nodes["Principled BSDF"]
                im = nt.nodes.new("ShaderNodeTexImage"); im.image = bpy.data.images.load(os.path.join(OUT, f"DE_WarPaint_{g}_{k + 1}_Head.png"))
                uvn = nt.nodes.new("ShaderNodeUVMap"); uvn.uv_map = head.data.uv_layers[0].name; nt.links.new(uvn.outputs["UV"], im.inputs["Vector"])
                mix = nt.nodes.new("ShaderNodeMixRGB"); mix.inputs[1].default_value = (*rgb, 1)
                nt.links.new(im.outputs["Alpha"], mix.inputs[0]); nt.links.new(im.outputs["Color"], mix.inputs[2]); nt.links.new(mix.outputs[0], bsdf.inputs["Base Color"])
                bsdf.inputs["Roughness"].default_value = 0.6
                o.data.materials.clear(); o.data.materials.append(m)
                for po, pn in ((body, "Body"), (chest, "Chest")):
                    if po is None: continue
                    mb = m.copy(); bi = [nd for nd in mb.node_tree.nodes if nd.type == "TEX_IMAGE"][0]
                    bi.image = bpy.data.images.load(os.path.join(OUT, f"DE_WarPaint_{g}_{k + 1}_{pn}.png"))
                    un = [nd for nd in mb.node_tree.nodes if nd.type == "UVMAP"][0]; un.uv_map = po.data.uv_layers[0].name
                    po.data.materials.clear(); po.data.materials.append(mb)
                cam.location = c + front * hgt * 4.2 - Vector((0, 0, hgt * 0.35)); c2 = c - Vector((0, 0, hgt * 0.4)); cam.rotation_euler = (c2 - cam.location).to_track_quat("-Z", "Y").to_euler()
                cam.data.lens = 50; cam.data.clip_start = hgt * 0.01; cam.data.clip_end = hgt * 50
                sc.render.filepath = os.path.join(OUT, f"look_{g}_{k + 1}_{tone}.png"); bpy.ops.render.render(write_still=True)
        # the same faces with no paint at all (the trailer paints it on over these)
        for tone, rgb in (("light", (0.80, 0.60, 0.46)), ("medium", (0.52, 0.34, 0.22)), ("dark", (0.24, 0.15, 0.10))):
            m = bpy.data.materials.new(f"Plain{tone}"); m.use_nodes = True; m.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (*rgb, 1)
            m.node_tree.nodes["Principled BSDF"].inputs["Roughness"].default_value = 0.6
            for po in (head, body, chest):
                if po is not None: po.data.materials.clear(); po.data.materials.append(m)
            sc.render.filepath = os.path.join(OUT, f"look_{g}_0_{tone}.png"); bpy.ops.render.render(write_still=True)
        log(who, "looks rendered")
    except Exception:
        import traceback; log(who, traceback.format_exc())
json.dump(info, open(os.path.join(OUT, "DE_WarPaint_info.json"), "w"), indent=1)
log("done", info)
