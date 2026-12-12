# Offline preview of Deadeye's Impact(): same textures, timings and physics as Visuals.cs, projected through a camera 3.5 m away.
import numpy as np, cv2, math
rng = np.random.default_rng(3)
N = 64
def tex(f):
    y, x = np.mgrid[0:N, 0:N]; u = (x + .5) / N * 2 - 1; v = (y + .5) / N * 2 - 1
    return np.clip(f(u, -v), 0, 1).astype(np.float32)
def sm(a, b, x): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)
glow = tex(lambda u, v: np.clip(1 - np.sqrt(u*u+v*v), 0, 1) ** 2)
spark = tex(lambda u, v: (1 - sm(np.lerp(0,0,0) if False else 0.3 * (0.12 + 0.43 * (v + 1) / 2), 0.12 + 0.43 * (v + 1) / 2, abs(u))) * ((v + 1) / 2) ** 1.6 * (1 - sm(.86, 1, v)))
shock = tex(lambda u, v: np.maximum(1 - sm(0, .045, abs(np.sqrt(u*u+v*v) - .86)), .12 * sm(.35, .86, np.sqrt(u*u+v*v)) * (1 - sm(.86, .9, np.sqrt(u*u+v*v)))))
def smoke_f(u, v):
    r = np.sqrt(u*u+v*v); a = np.arctan2(v, u)
    l = r * (1 + .11*np.sin(a*5) + .07*np.sin(a*9+1.3) + .05*np.sin(a*13+2.1)); return (1 - sm(.2, .95, l)) ** 1.4 * .85
smoke = tex(smoke_f)
W, H = 900, 900; F = 1400.0; CAM = np.array([0, 1.4, -3.5])
def proj(p): d = p - CAM; return np.array([W/2 + F * d[0] / d[2], H/2 - F * (d[1]-0.0) / d[2] - 0]), d[2]
def splat(img, t, p, w, h, up2d, col, add=True):
    (cx, cy), z = proj(p); sw, shh = F * w / z, F * h / z
    if sw < 0.5 or shh < 0.5: return
    ang = math.atan2(up2d[0], up2d[1])
    M = cv2.getRotationMatrix2D((N/2, N/2), math.degrees(ang), 1.0)
    S = np.array([[sw / N, 0], [0, shh / N]])
    R = np.array([[math.cos(ang), math.sin(ang)], [-math.sin(ang), math.cos(ang)]])
    A = R @ S; off = np.array([cx, cy]) - A @ np.array([N/2, N/2])
    Mt = np.hstack([A, off[:, None]])
    a = cv2.warpAffine(t, Mt, (W, H), flags=cv2.INTER_LINEAR) * col[3]
    if add: img += a[..., None] * np.array(col[:3], np.float32)
    else: img[:] = img * (1 - a[..., None]) + a[..., None] * np.array(col[:3], np.float32)
# the scene: Deadeye's brown-black world, an enemy glowing cream, his heart red
def background():
    img = np.zeros((H, W, 3), np.float32); img[:] = (0.11, 0.07, 0.035)
    yy, xx = np.mgrid[0:H, 0:W]; vig = 1 - 0.6 * np.clip(((xx-W/2)**2 + (yy-H/2)**2) / (W*0.7)**2, 0, 1); img *= vig[..., None]
    body = np.zeros((H, W), np.float32)
    for (x, y, rx, ry) in [(450, 330, 55, 68), (450, 520, 120, 170), (450, 760, 100, 150), (330, 500, 40, 150), (570, 500, 40, 150)]:
        cv2.ellipse(body, (x, y), (rx, ry), 0, 0, 360, 1.0, -1)
    body = cv2.GaussianBlur(body, (0, 0), 6) * 0.55
    img += body[..., None] * np.array([0.98, 0.9, 0.74]) * 0.6
    heart = np.zeros((H, W), np.float32); cv2.circle(heart, (470, 470), 26, 1.0, -1); heart = cv2.GaussianBlur(heart, (0, 0), 8)
    img = img * (1 - heart[..., None] * 0.8) + heart[..., None] * np.array([1.0, 0.12, 0.08]) * 0.9
    return img
pos = np.array([0.03, 1.4 + (450-470)/F*3.5*-1, 0.0]); pos = np.array([0.05, 1.4 + 0.05, 0.0])
col = np.array([1.0, 0.15, 0.1]); size, power = 0.1, 1.0; toward = (CAM - pos) / np.linalg.norm(CAM - pos)
hot = np.array([1, 1, 1]) * .75 + col * .25
bits = []
def add(kind, v, life, a, b, grav, c, alpha=1.0, spin=0.0): bits.append(dict(kind=kind, p=pos.copy(), v=np.array(v, float), life=life, a=a, b=b, grav=grav, c=np.array(c), al=alpha, cool=col))
add(10, [0,0,0], .16, size*2.4, size*4.6, 0, hot)
add(8, [0,0,0], .28, size*.6, size*(2.6+1.2*power), 0, col, .3)
for i in range(20):
    d = rng.normal(size=3); d /= np.linalg.norm(d); d = d + toward * .8; d /= np.linalg.norm(d)
    sp = rng.uniform(1.4, 4.6) * (0.6 + power * .6); add(7, d*sp, rng.uniform(.22, .5), size*.15, .035 + sp*.022, 7, hot)
for i in range(4):
    sc = col * np.array([.25, .2, .2]) + np.array([.06, .05, .05])
    add(9, toward*.12 + rng.normal(size=3)*.06 + np.array([0, .12, 0]), rng.uniform(.6, .95), size*.7, size*rng.uniform(2.2, 3.2), -.08, sc, .55)
for i in range(7):
    d = rng.normal(size=3); d /= np.linalg.norm(d); d = d + toward; d /= np.linalg.norm(d)
    add(10, d*rng.uniform(.3, 1.1), rng.uniform(.6, 1.1), size*.16, size*.08, 1.6, np.array([1, .75, .35])*.6 + col*.4)
times = [0.03, 0.08, 0.15, 0.25, 0.4, 0.65]; frames = []; t = 0.0; dt = 1/90
bg = background()
for T in times:
    while t < T - 1e-6:
        for b in bits:
            b.setdefault('age', 0.0); b['age'] += dt
            b['v'] = b['v'] + np.array([0, -1, 0]) * b['grav'] * dt; b['v'] *= 1 - min(.9, dt * (2.5 if b['kind'] == 9 else 1.2)); b['p'] = b['p'] + b['v'] * dt
        t += dt
    img = bg.copy()
    for k in (9, 8, 10, 7):
        for b in bits:
            if b['kind'] != k: continue
            u = b.get('age', 0) / b['life']
            if u >= 1: continue
            if k == 7:
                c = b['c'] + (b['cool'] - b['c']) * min(1, u * 1.6); a = 1 - u*u
                v = b['v']; vs = v[:2] / (np.linalg.norm(v[:2]) + 1e-6)
                ln = b['b'] * np.clip(np.linalg.norm(v) / 2.5, .35, 1.6)
                splat(img, spark, b['p'] - v / (np.linalg.norm(v)+1e-6) * ln * .4, b['a'], ln, (vs[0], vs[1]), (*c, a))
            elif k == 8:
                e = 1 - (1 - u) ** 3; s = b['a'] + (b['b'] - b['a']) * e
                splat(img, shock, b['p'], s, s, (0, 1), (*b['c'], b['al'] * (1 - u) ** 1.6))
            elif k == 9:
                e = 1 - (1 - u) ** 2; s = b['a'] + (b['b'] - b['a']) * e
                splat(img, smoke, b['p'], s, s, (0, 1), (*b['c'], b['al'] * math.sin(min(1, u*3) * math.pi/2) * (1 - u)), add=False)
            else:
                s = b['a'] + (b['b'] - b['a']) * u
                splat(img, glow, b['p'], s, s, (0, 1), (*b['c'], (1 - u) ** 2))
    out = (np.clip(img, 0, 1) * 255).astype(np.uint8)[..., ::-1].copy()
    crop = out[220:720, 200:700]
    cv2.putText(crop, f"{int(T*1000)} ms", (16, 34), cv2.FONT_HERSHEY_SIMPLEX, 0.8, (200, 220, 235), 2, cv2.LINE_AA)
    frames.append(crop)
sheet = np.vstack([np.hstack(frames[:3]), np.hstack(frames[3:])])
cv2.imwrite("/tmp/fx/impact_sheet.png", sheet); print("ok")
