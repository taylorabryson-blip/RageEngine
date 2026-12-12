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

PUFF, TONGUE, TONGUE_THIN, BLOCK, BLOCK_HALF, STREAK, SPARK, HALO, RING, DISC, SNOW = 0, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15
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
    gx, gy = np.floor(u * 24), np.floor(v * 24)
    return (hash_(gx, gy, 77) > 0.55).astype(np.float64)

VOID = np.array([0.004, 0.004, 0.005]); SMOKE = np.array([0.05, 0.05, 0.055]); STATIC = np.array([0.62, 0.62, 0.64]); ASH = np.array([0.07, 0.07, 0.075])

class Canvas:
    def __init__(s, w, h, bg): s.img = bg.copy(); s.h, s.w = h, w
    def sprite(s, cell, cx, cy, w, h, rot=0.0, col=VOID, add=False, a=1.0, v0=0.0, v1=1.0, u0=0.0, u1=1.0):
        R = int(max(w, h) * 0.75) + 2
        x0, x1, y0, y1 = max(0, int(cx - R)), min(s.w, int(cx + R)), max(0, int(cy - R)), min(s.h, int(cy + R))
        if x0 >= x1 or y0 >= y1: return
        ys, xs = np.mgrid[y0:y1, x0:x1].astype(np.float64)
        dx, dy = xs - cx, -(ys - cy); c, sn = math.cos(rot), math.sin(rot)
        lx, ly = (dx * c + dy * sn) / w + 0.5, (-dx * sn + dy * c) / h + 0.5
        inside = (lx >= 0) & (lx <= 1) & (ly >= 0) & (ly <= 1)
        al = np.where(inside, cell_alpha(cell, u0 + np.clip(lx, 0, 1) * (u1 - u0), v0 + np.clip(ly, 0, 1) * (v1 - v0)), 0) * a
        al = al[..., None]; reg = s.img[y0:y1, x0:x1]
        s.img[y0:y1, x0:x1] = reg + col * al if add else reg * (1 - al) + col * al
    def save(s, p):
        out = np.clip(s.img, 0, 1) ** (1 / 2.2)
        Image.fromarray((out * 255).astype(np.uint8)).save(p)

def background(w, h, seed=3):
    ys, xs = np.mgrid[0:h, 0:w].astype(np.float64)
    n = fbm(xs / 60, ys / 60, seed)
    base = 0.10 + 0.08 * n + 0.10 * np.exp(-((xs - w * 0.5) ** 2 + (ys - h * 0.35) ** 2) / (2 * (w * 0.45) ** 2))
    stone = np.stack([base * 1.0, base * 0.93, base * 0.86], -1)
    # mortar lines, a stone wall
    row = (ys // 46).astype(int); off = (row % 2) * 40
    mortar = ((ys % 46) < 2) | (((xs + off) % 80) < 2)
    stone[mortar] *= 0.55
    return stone

def snow(cv, rnd, x, y, w, h, a):
    uw, vh = rnd.uniform(0.25, 0.6), rnd.uniform(0.05, 0.2); u0, v0 = rnd.uniform(0, 1 - uw), rnd.uniform(0, 1 - vh)
    cv.sprite(SNOW, x, y, w, h, 0, STATIC, a=a, u0=u0, u1=u0 + uw, v0=v0, v1=v0 + vh)

def orb(cv, cx, cy, rad, seed=1, t=0.4, pull=0.0):
    rnd = random.Random(seed); spin = t * 6
    for i in range(7):
        jx, jy = math.sin(spin * 3.1 + i * 2) * rad * 0.18, math.cos(spin * 2.7 + i * 1.3) * rad * 0.18
        cv.sprite(PUFF, cx + jx, cy + jy, rad * 2.6, rad * 2.6, spin + i, VOID)
    for i in range(int(22 * (1 + pull * 0.5))):
        ang = rnd.uniform(0, 6.28); r = rnd.uniform(0.7, 2.4) * rad * (1 - pull * 0.35); sz = rnd.uniform(1.1, 2.2); tilt = rnd.uniform(-0.5, 0.5)
        x, y = cx + math.cos(ang) * r, cy - math.sin(ang) * r * (0.55 + tilt * 0.4)
        cv.sprite(PUFF + rnd.randint(0, 2), x, y, rad * sz, rad * sz * 1.15, ang * 0.7, VOID if rnd.random() < 0.75 else SMOKE)
    for i in range(30):
        d = np.array([rnd.uniform(-0.8, 0.8), rnd.uniform(0.2, 1.4)]); d /= np.linalg.norm(d) + 1e-6
        k = rnd.random(); dist = rad * (0.6 + k * 2.8)
        x, y = cx + d[0] * dist + math.sin(k * 5) * rad * 0.4, cy - d[1] * dist - k * rad * 1.5
        sz = rad * rnd.uniform(0.7, 1.3) * (1 - k * 0.5)
        if k < 0.55: cv.sprite(TONGUE if k < 0.3 else TONGUE_THIN, x, y, sz * 1.35, sz * 2.6, math.atan2(d[0], d[1]) * 0.8 + math.pi, VOID)
        else: cv.sprite(PUFF + min(5, int(k * 5)), x, y, sz * 1.5 * (1 + k * 0.6), sz * 2.2, math.atan2(d[0], d[1]) * 0.8, SMOKE)
    for i in range(rnd.randint(2, 4)):
        ty, th, dx = rnd.uniform(-1.3, 1.3), rnd.uniform(0.08, 0.35), rnd.uniform(-1.6, 1.6)
        cv.sprite(BLOCK if rnd.random() < 0.5 else BLOCK_HALF, cx + dx * rad, cy - ty * rad, rad * rnd.uniform(1.4, 2.8), rad * th, 0, VOID)
    for i in range(rnd.randint(3, 8)):
        ang = rnd.uniform(0, 6.28); r = rad * rnd.uniform(1.2, 3)
        cv.sprite(BLOCK, cx + math.cos(ang) * r, cy + math.sin(ang) * r, rad * 0.13, rad * 0.13, 0, VOID)

def flame(cv, cx, cy, size, seed=2, n=40):
    rnd = random.Random(seed)
    for i in range(n):
        k = rnd.random(); px = cx + rnd.uniform(-0.35, 0.35) * size + math.sin(k * 6 + i) * size * 0.15
        py = cy - k * size * 3.0; s = size * rnd.uniform(0.7, 1.3) * (1 - k * 0.5); tilt = rnd.uniform(-0.25, 0.25)
        if rnd.random() < 0.7: cv.sprite(TONGUE if k < 0.45 else TONGUE_THIN, px, py, s * 1.25, s * 2.0, tilt + math.pi, VOID)
        else: cv.sprite(PUFF + min(5, 1 + int(k * 5)), px, py - s, s * 1.4 * (1 + k), s * 1.4 * (1 + k), k * 3, SMOKE, a=0.85)
    if rnd.random() < 0.6: cv.sprite(BLOCK, cx + size * 0.3, cy - size * 1.8, size * 1.4, size * 0.17, 0, VOID)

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
            else: snow(cv, rnd, x, y, s * 0.5, s * 0.08, 0.45)

if __name__ == '__main__':
    out = sys.argv[1] if len(sys.argv) > 1 else '.'
    os.makedirs(out, exist_ok=True)
    # 1. the orb, close up (three glitch frames side by side)
    W, H = 1500, 560; cv = Canvas(W, H, background(W, H))
    for i, x in enumerate((260, 750, 1240)): orb(cv, x, 280, 62, seed=10 + i, t=0.3 * i)
    cv.save(os.path.join(out, 'nihil_orb.png'))
    # 2. black flame on a body + a body turning to dust
    W, H = 1200, 700; cv = Canvas(W, H, background(W, H, 9))
    figure(cv, 330, 650, 300, col=np.array([0.2, 0.18, 0.17]))
    for (fx, fy, sz) in [(330, 160, 34), (330, 330, 48), (255, 330, 30), (405, 340, 30), (300, 530, 34), (360, 540, 34)]: flame(cv, fx, fy, sz, seed=int(fx + fy))
    figure(cv, 880, 650, 300, col=np.array([0.02, 0.02, 0.022]))
    ash(cv, [(880, 170), (880, 330), (800, 330), (960, 330), (850, 530), (910, 540)], t=0.7)
    cv.save(os.path.join(out, 'nihil_flame_dust.png'))
    # 3. Domain: a dark sea opening around you, swells, a band of faint grey glints running toward you, fog on the rim
    W, H = 1200, 640; cv = Canvas(W, H, background(W, H, 6) * 0.5)
    cv.sprite(DISC, 600, 470, 1500, 360, 0, np.array([0.003, 0.003, 0.004]), a=0.97)
    rnd = random.Random(8)
    for i in range(26):
        x, y = rnd.uniform(-650, 650) + 600, rnd.uniform(-150, 150) + 470
        cv.sprite(PUFF + 1, x, y, rnd.uniform(200, 380), rnd.uniform(14, 26), rnd.uniform(-0.15, 0.15), np.array([0.035, 0.035, 0.04]), a=0.9)
    for i in range(90):
        k = rnd.random(); y = 330 + k * 300; x = 600 + rnd.gauss(0, 18 + k * 55)
        if rnd.random() < 0.4: continue
        cv.sprite(STREAK, x, y, 4 + k * 8, 26 + k * 60, math.pi / 2, np.array([0.55, 0.56, 0.58]), a=0.5)
    figure(cv, 860, 500, 150, col=np.array([0.2, 0.18, 0.17]))
    cv.sprite(BLOCK, 860, 498, 140, 60, 0, np.array([0.003, 0.003, 0.004]))
    flame(cv, 860, 440, 22, seed=4)
    for i in range(40):
        a = rnd.uniform(0, 6.28); r = rnd.uniform(0.8, 1.02)
        x, y = 600 + math.cos(a) * r * 740, 470 + math.sin(a) * r * 175 - rnd.uniform(5, 30)
        sz = rnd.uniform(80, 200); cv.sprite(PUFF + rnd.randint(1, 3), x, y, sz, sz * 0.5, rnd.uniform(0, 6), SMOKE, a=0.9)
    cv.save(os.path.join(out, 'nihil_domain.png'))
    # 3b. the Deity: a towering figure of black smoke with two pale eyes
    W, H = 900, 1100; cv = Canvas(W, H, background(W, H, 5) * 0.7)
    shape = [(0.3,0,3.2),(1.4,0,2.8),(2.6,0,2.5),(3.8,0,2.4),(5.0,0,2.4),(6.2,0,2.5),(7.2,0,2.6),(7.8,1.5,1.9),(7.0,2.3,1.4),(5.8,2.7,1.2),(4.6,2.8,1.1),(3.6,2.7,1.3),(8.6,0,1.5),(9.7,0,2.1),(10.4,0.4,1.3)]
    sc = 92; bx, by = 450, 1080; rnd = random.Random(2)
    for i in range(14):
        k = i / 14; cv.sprite(PUFF + min(5, 2 + int(k * 4)), bx + math.sin(i * 2.3) * 2.5 * sc * (1 + k) * 0.5, by - (2 + k * 10) * sc, (2.5 + k * 3) * sc, (2.5 + k * 3) * sc, i, SMOKE, a=0.9)
    for (hgt, off, size) in shape:
        for side in ((-1,) if off == 0 else (-1, 1)):
            x, y = bx + off * side * sc, by - hgt * sc
            for k in range(3):
                jx, jy = rnd.uniform(-0.2, 0.2) * size * sc, rnd.uniform(-0.2, 0.2) * size * sc
                cv.sprite(PUFF + k % 2, x + jx, y + jy, size * 1.5 * sc, size * 1.6 * sc, rnd.uniform(0, 6), VOID)
            cv.sprite(PUFF + 2 + int(hgt) % 3, x, y - size * 0.6 * sc, size * 1.9 * sc, size * 2.2 * sc, rnd.uniform(0, 6), SMOKE, a=0.85)
    for side in (-1, 1): cv.sprite(SPARK, bx + side * 0.45 * sc, by - 9.75 * sc, 0.55 * sc, 0.16 * sc, side * 0.15, np.array([0.75, 0.75, 0.78]), add=True)
    figure(cv, 450, 1090, 120, col=np.array([0.2, 0.18, 0.17]))
    cv.save(os.path.join(out, 'nihil_deity.png'))
    # 3c. a risen: black flames in its wounds, strands of darkness rising from its head and hands like puppet strings
    W, H = 900, 900; cv = Canvas(W, H, background(W, H, 11) * 0.8)
    figure(cv, 450, 860, 380, col=np.array([0.15, 0.15, 0.16]))
    rnd = random.Random(5)
    for (ax, ay) in [(450, 245), (355, 600), (545, 600)]:
        for i in range(9):
            k = i / 9; x = ax + math.sin(k * 4 + ax) * 22 * k; y = ay - 20 - k * 240
            cv.sprite(PUFF + min(5, 1 + int(k * 5)), x, y, 14 + k * 14, 60, 0, VOID)
    for (fx, fy, sz) in [(470, 420, 26), (400, 520, 20), (480, 700, 22)]: flame(cv, fx, fy, sz, seed=int(fx * fy) % 97)
    for side in (-1, 1): cv.sprite(SPARK, 450 + side * 16, 240, 14, 6, 0, np.array([0.8, 0.8, 0.82]), add=True, a=0.6)
    cv.save(os.path.join(out, 'nihil_risen.png'))
    # 3d. souls on the Army wrist: one pale light per absorbed person, circling the wrist on a band of black
    W, H = 800, 520; cv = Canvas(W, H, background(W, H, 13) * 0.6)
    cv.sprite(BLOCK, 330, 300, 620, 120, -0.12, np.array([0.33, 0.26, 0.22]))           # forearm (stand-in)
    cv.sprite(DISC, 660, 250, 170, 190, 0, np.array([0.35, 0.28, 0.24]))                 # hand
    rnd = random.Random(1); n = 9
    for i in range(n):
        a = i / n * 6.283 + 0.4; x, y = 560 + math.cos(a) * 26, 262 + math.sin(a) * 78
        cv.sprite(PUFF + 2, x, y, 36, 36, 0, VOID, a=0.7)
        import colorsys; col = np.array(colorsys.hsv_to_rgb(rnd.random(), 0.35, 1.0))
        cv.sprite(SPARK, x, y, 30, 30, 0, col, add=True, a=0.95)
    cv.save(os.path.join(out, 'nihil_wrist_souls.png'))
    # 4. Eclipse: a black sun with a boiling black corona over a dimmed world
    W, H = 1200, 640; cv = Canvas(W, H, background(W, H, 7) * 0.55)
    sky = np.clip(1 - np.linspace(0, 1, H)[:, None] * 1.6, 0, 1)[..., None]
    cv.img = cv.img * (1 - sky) + np.array([0.16, 0.16, 0.17]) * sky
    cx, cy, size = 600, 200, 230; rnd = random.Random(3)
    cv.sprite(RING, cx, cy, size * 1.12, size * 1.12, 0, np.array([0.5, 0.5, 0.52]), add=True, a=0.35)
    for i in range(20):
        a = i / 20 * 6.283; r = size * (0.5 + 0.08 * math.sin(i))
        cv.sprite(PUFF + 1 + i % 3, cx + math.cos(a) * r, cy + math.sin(a) * r, size * 0.55, size * 0.55, i, SMOKE)
    cv.sprite(DISC, cx, cy, size, size, 0, VOID)
    cv.save(os.path.join(out, 'nihil_eclipse.png'))
    # 5. thumbnail
    W, H = 512, 512; cv = Canvas(W, H, background(W, H, 4) * 0.6); orb(cv, 256, 256, 58, seed=4, t=0.2, pull=0.6)
    cv.save(os.path.join(out, 'thumbnail.png'))
    print('previews written to', out)
