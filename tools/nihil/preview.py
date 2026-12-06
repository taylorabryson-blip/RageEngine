# Draws preview pictures of Nihil Force's look with the same sprite shapes and colors as src/Nihil/Fx.cs
# (CellAlpha is ported 1:1). Usage: python3 preview.py OUT_DIR
import sys, os, math, random
import numpy as np
from PIL import Image

def hash_(x, y, s):
    h = (x.astype(np.int64) * 374761393 + y.astype(np.int64) * 668265263 + s * 982451653) & 0xffffffff
    h = h.astype(np.int64)
    h = ((h ^ (h >> 13)) * 1274126177) & 0xffffffff
    return ((h ^ (h >> 16)) & 0xffff) / 65535.0

def noise(x, y, s):
    xi, yi = np.floor(x), np.floor(y); fx, fy = x - xi, y - yi
    fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy)
    xi = xi.astype(np.int64); yi = yi.astype(np.int64)
    a, b, c, d = hash_(xi, yi, s), hash_(xi + 1, yi, s), hash_(xi, yi + 1, s), hash_(xi + 1, yi + 1, s)
    return (a + (b - a) * fx) * (1 - fy) + (c + (d - c) * fx) * fy

def fbm(x, y, s): return noise(x, y, s) * 0.55 + noise(x * 2.1, y * 2.1, s + 7) * 0.3 + noise(x * 4.3, y * 4.3, s + 13) * 0.15
def sm(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)

PUFF, TONGUE, TONGUE_THIN, BLOCK, BLOCK_HALF, STREAK, SPARK, HALO, RING, DISC, ACC = 0, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15
def cell_alpha(cell, u, v):
    cx, cy = u * 2 - 1, v * 2 - 1; r = np.sqrt(cx * cx + cy * cy); ang = np.arctan2(cy, cx)
    if cell <= 5:
        k = [1, 0.8, 0.6, 0.45, 0.3, 0.15][cell]
        n = fbm(u * 5 + cell * 3.1, v * 5, 11); return k * sm(1, 0.25, r + (n - 0.5) * 0.55)
    if cell in (TONGUE, TONGUE_THIN):
        w = 0.55 if cell == TONGUE else 0.3
        half = w * np.power(np.clip(1 - v, 0, 1), 0.6) * sm(0, 0.18, v)
        n = fbm(u * 4, v * 3, 23) - 0.5; dx = np.abs(cx + n * 0.35 * v)
        return (1 if cell == TONGUE else 0.8) * sm(half, half * 0.35 + 1e-6, dx) * sm(1, 0.82, v)
    if cell in (BLOCK, BLOCK_HALF): return (1 if cell == BLOCK else 0.5) * (np.maximum(np.abs(cx), np.abs(cy)) < 0.92)
    if cell == STREAK: return sm(0.35, 0, np.abs(cx)) * sm(1, 0.6, np.abs(cy))
    if cell == SPARK: return sm(0.6, 0, r)
    if cell == HALO: return np.power(sm(1, 0, r), 1.6)
    if cell == RING: return sm(0.09, 0, np.abs(r - 0.82)) * 0.9
    if cell == DISC: return sm(0.92, 0.84, r)
    band = sm(0.42, 0.55, r) * sm(1, 0.7, r); streak = fbm(ang * 3.2 + 10, r * 9, 31)
    return band * np.clip(0.25 + streak * 1.2, 0, 1)

VOID = np.array([0.004, 0.000, 0.009]); VIOLET = np.array([0.24, 0.02, 0.60]); MAGENTA = np.array([0.26, 0.0, 0.24])
INDIGO = np.array([0.07, 0.02, 0.34]); ASH = np.array([0.055, 0.045, 0.065])

class Canvas:
    def __init__(s, w, h, bg): s.img = bg.copy(); s.h, s.w = h, w
    def sprite(s, cell, cx, cy, w, h, rot=0.0, col=VOID, add=False, a=1.0, v0=0.0, v1=1.0):
        R = int(max(w, h) * 0.75) + 2
        x0, x1, y0, y1 = max(0, int(cx - R)), min(s.w, int(cx + R)), max(0, int(cy - R)), min(s.h, int(cy + R))
        if x0 >= x1 or y0 >= y1: return
        ys, xs = np.mgrid[y0:y1, x0:x1].astype(np.float64)
        dx, dy = xs - cx, -(ys - cy); c, sn = math.cos(rot), math.sin(rot)
        lx, ly = (dx * c + dy * sn) / w + 0.5, (-dx * sn + dy * c) / h + 0.5
        inside = (lx >= 0) & (lx <= 1) & (ly >= 0) & (ly <= 1)
        al = np.where(inside, cell_alpha(cell, np.clip(lx, 0, 1), v0 + np.clip(ly, 0, 1) * (v1 - v0)), 0) * a
        al = al[..., None]; reg = s.img[y0:y1, x0:x1]
        s.img[y0:y1, x0:x1] = reg + col * al if add else reg * (1 - al) + col * al
    def save(s, p):
        out = np.clip(s.img, 0, 1) ** (1 / 2.2)
        Image.fromarray((out * 255).astype(np.uint8)).save(p)

def background(w, h, seed=3):
    ys, xs = np.mgrid[0:h, 0:w].astype(np.float64)
    n = fbm(xs / 60, ys / 60, seed)
    base = 0.02 + 0.035 * n + 0.05 * np.exp(-((xs - w * 0.5) ** 2 + (ys - h * 0.35) ** 2) / (2 * (w * 0.45) ** 2))
    stone = np.stack([base * 1.0, base * 0.93, base * 0.86], -1)
    # mortar lines, a stone wall
    row = (ys // 46).astype(int); off = (row % 2) * 40
    mortar = ((ys % 46) < 2) | (((xs + off) % 80) < 2)
    stone[mortar] *= 0.55
    return stone

def orb(cv, cx, cy, rad, seed=1, t=0.4, pull=0.0):
    rnd = random.Random(seed)
    cv.sprite(HALO, cx, cy, rad * 7, rad * 7, 0, VOID, a=1.0)
    spin = t * 9
    cv.sprite(ACC, cx, cy, rad * 6.2, rad * 6.2 * 0.24, 0.24, VIOLET, add=True, a=0.6)
    cv.sprite(ACC, cx, cy, rad * 5.0, rad * 5.0 * 0.24, 0.24, VOID, a=0.9)
    cv.sprite(RING, cx, cy, rad * 2.5, rad * 2.5, spin, VIOLET, add=True, a=0.6)
    cv.sprite(RING, cx + rad * 0.07, cy, rad * 2.55, rad * 2.55, -spin, MAGENTA, add=True, a=0.55)
    d = rad * 2.1; y = 0.0
    slices = sorted([(rnd.uniform(0, 0.85), rnd.uniform(0.05, 0.18), rnd.uniform(-0.7, 0.7) if rnd.random() < 0.55 else 0) for _ in range(5)])
    def strip(y0, y1, dx):
        if y1 - y0 < 0.001: return
        cv.sprite(DISC, cx + dx * d, cy - ((y0 + y1) / 2 - 0.5) * d, d, (y1 - y0) * d, 0, VOID, v0=y0, v1=y1)
    for y0, hgt, dx in slices:
        y1 = min(1, y0 + hgt)
        if y0 < y: continue
        strip(y, y0, 0); strip(y0, y1, dx)
        if abs(dx) > 0.01: cv.sprite(DISC, cx + dx * 0.6 * d, cy - ((y0 + y1) / 2 - 0.5) * d, d, (y1 - y0) * d, 0, MAGENTA, add=True, a=0.8, v0=y0, v1=y1)
        y = y1
    strip(y, 1, 0)
    for _ in range(7):
        if rnd.random() < 0.4: continue
        ang = rnd.uniform(0, 6.28); r = rad * rnd.uniform(1.4, 3.2); bs = rad * rnd.uniform(0.12, 0.45)
        mag = rnd.random() < 0.4
        cv.sprite(BLOCK, cx + math.cos(ang) * r, cy + math.sin(ang) * r, bs * 1.8, bs, 0, MAGENTA if mag else VOID, add=mag, a=0.55 if mag else 1)
    for _ in range(int(14 * (1 + pull))):
        ang = rnd.uniform(0, 6.28); r = rad * rnd.uniform(1.3, 6.0); k = rnd.random()
        px, py = cx + math.cos(ang) * r, cy + math.sin(ang) * r
        rot = math.atan2(-(cy - py), cx - px) - math.pi / 2 + 0.5
        if rnd.random() < 0.65: cv.sprite(PUFF + min(5, 1 + int(k * 4)), px, py, rad * 0.9, rad * 2.2, rot, VOID)
        else: cv.sprite(STREAK, px, py, rad * 0.25, rad * 1.6, rot, VIOLET, add=True, a=0.6)

def flame(cv, cx, cy, size, seed=2, n=34):
    rnd = random.Random(seed)
    for i in range(n):
        k = rnd.random(); px = cx + rnd.uniform(-0.35, 0.35) * size + math.sin(k * 6 + i) * size * 0.15
        py = cy - k * size * 3.0; s = size * rnd.uniform(0.7, 1.3) * (1 - k * 0.55)
        kind = 0 if rnd.random() < 0.62 else (1 if rnd.random() < 0.75 else 2)
        tilt = rnd.uniform(-0.25, 0.25)
        if kind == 0: cv.sprite(TONGUE if k < 0.45 else TONGUE_THIN, px, py, s, s * 1.9, tilt, VOID)
        elif kind == 1: cv.sprite(TONGUE_THIN, px, py, s * 0.75, s * 1.6, tilt, VIOLET, add=True, a=0.8)
        else: cv.sprite(PUFF + min(5, 2 + int(k * 4)), px, py - s * 0.6, s * 1.2, s * 1.2, k * 3, VOID)
    bs = size * 0.3; cv.sprite(BLOCK, cx + size * 0.8, cy - size * 1.6, bs * 1.7, bs, 0, MAGENTA, add=True, a=0.7)

def figure(cv, cx, base, scale, col=np.array([0.11, 0.10, 0.12])):
    # a plain stand-in body (head, torso, limbs) to show where flames sit
    cv.sprite(DISC, cx, base - 1.62 * scale, 0.22 * scale, 0.26 * scale, 0, col)
    cv.sprite(BLOCK, cx, base - 1.18 * scale, 0.36 * scale, 0.62 * scale, 0, col)
    for sx in (-1, 1):
        cv.sprite(BLOCK, cx + sx * 0.25 * scale, base - 1.12 * scale, 0.1 * scale, 0.6 * scale, sx * 0.25, col)
        cv.sprite(BLOCK, cx + sx * 0.1 * scale, base - 0.42 * scale, 0.13 * scale, 0.84 * scale, sx * 0.05, col)

def ash(cv, pts, seed=5, t=0.6):
    rnd = random.Random(seed)
    for (px, py) in pts:
        for i in range(9):
            k = t * rnd.uniform(0.6, 1.0); ang = rnd.uniform(0, 6.28); r = k * rnd.uniform(20, 90)
            x, y = px + math.cos(ang) * r, py + math.sin(ang) * r - k * 40; s = rnd.uniform(10, 26) * (1 + k * 1.4)
            if i < 6: cv.sprite(PUFF + min(5, int(k * 6)), x, y, s, s, k, ASH)
            elif i < 8: cv.sprite(BLOCK, x, y, s * 0.35, s * 0.22, 0, VOID)
            else: cv.sprite(SPARK, x, y, s * 0.2, s * 0.2, 0, VIOLET, add=True)

if __name__ == '__main__':
    out = sys.argv[1] if len(sys.argv) > 1 else '.'
    os.makedirs(out, exist_ok=True)
    # 1. the orb, close up (three glitch frames side by side)
    W, H = 1500, 560; cv = Canvas(W, H, background(W, H))
    for i, x in enumerate((260, 750, 1240)): orb(cv, x, 280, 62, seed=10 + i, t=0.3 * i)
    cv.save(os.path.join(out, 'nihil_orb.png'))
    # 2. black flame on a body + a body turning to dust
    W, H = 1200, 700; cv = Canvas(W, H, background(W, H, 9))
    figure(cv, 330, 650, 300)
    for (fx, fy, sz) in [(330, 160, 34), (330, 330, 48), (255, 330, 30), (405, 340, 30), (300, 530, 34), (360, 540, 34)]: flame(cv, fx, fy, sz, seed=int(fx + fy))
    figure(cv, 880, 650, 300, col=np.array([0.035, 0.02, 0.05]))
    ash(cv, [(880, 170), (880, 330), (800, 330), (960, 330), (850, 530), (910, 540)], t=0.7)
    cv.save(os.path.join(out, 'nihil_flame_dust.png'))
    # 3. thumbnail
    W, H = 512, 512; cv = Canvas(W, H, background(W, H, 4) * 0.6); orb(cv, 256, 256, 58, seed=4, t=0.2, pull=0.6)
    cv.save(os.path.join(out, 'thumbnail.png'))
    print('previews written to', out)
