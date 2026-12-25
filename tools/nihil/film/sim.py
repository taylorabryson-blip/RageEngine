# Nihil Force 1.0 demo: scripted 3D scenes. Bodies are 11-point ragdolls (the same ones the Shatterspace rig uses),
# the darkness is 3D particles. Writes <scene>.bin (one record per film frame) for draw.c, plus sounds and captions.
import math, random, struct, json, sys
import numpy as np

FPS = 24; SUB = 3; DT = 1.0 / (FPS * SUB)
UP = np.array([0., 1, 0])
def V(x, y, z): return np.array([x, y, z], float)
def nrm(a): n = np.linalg.norm(a); return a / n if n > 1e-9 else a * 0
def rotY(yaw, p):
    c, s = math.cos(math.radians(yaw)), math.sin(math.radians(yaw)); return V(p[0] * c + p[2] * s, p[1], -p[0] * s + p[2] * c)
def lerp(a, b, k): return a + (b - a) * k
def ss(k): k = min(1, max(0, k)); return k * k * (3 - 2 * k)
def clamp(x, a, b): return a if x < a else b if x > b else x

BODY = [("hips", 0, .95, -1), ("chest", 0, 1.35, 0), ("head", 0, 1.66, 1), ("lelb", -.3, 1.18, 1), ("relb", .3, 1.18, 1), ("lhand", -.34, .92, 3), ("rhand", .34, .92, 4),
        ("lknee", -.12, .5, 0), ("rknee", .12, .5, 0), ("lfoot", -.15, .06, 7), ("rfoot", .15, .06, 8)]
REST = np.array([[b[1], b[2], .16 if 'hand' in b[0] else 0] for b in BODY])
BRACE = [(0, 2), (3, 4), (7, 8), (0, 3), (0, 4), (1, 7), (1, 8)]
STICKS = [(i, BODY[i][3], 1.0) for i in range(1, 11)] + [(a, b, .4) for a, b in BRACE]
SL = [np.linalg.norm(REST[a] - REST[b]) for a, b, _ in STICKS]

class Body:
    def __init__(s, x, z, face=180, shirt=None, rng=None):
        rng = rng or random; s.face = face; s.base = V(x, 0, z)
        s.p = np.array([s.base + rotY(face, r) for r in REST]); s.v = np.zeros((11, 3)); s.rag = False; s.gone = False
        s.dark = 0.; s.shirt = shirt or rng.choice([1, 10, 11, 12, 13]); s.skin = rng.choice([2, 8]); s.pants = rng.choice([3, 15])
        s.pin = None; s.steer = None; s.scale = 1.; s.sink = 0.; s.flames = 0.; s.eyes = 0.; s.hp = 100; s.ph = rng.random() * 6
    def center(s): return lerp(s.p[0], s.p[2], .45)
    def stand_at(s, t):
        if s.rag: return
        br = math.sin(t * 1.7 + s.ph) * .008
        s.p = np.array([s.base + rotY(s.face, r) + V(0, br * (r[1] > 1), 0) for r in REST])
    def go_rag(s):
        s.rag = True
    def step(s, dt, holes):
        if s.gone or not s.rag: return
        old = s.p.copy()
        for i in range(11):
            inh = hole_k(holes, s.p[i][0], s.p[i][2])
            if inh > .3:
                s.v[i][1] = max(s.v[i][1] - 9.81 * dt * .25, -.9); s.v[i] *= (1 - 1.5 * dt)
                h = nearest_hole(holes, s.p[i]);
                if h: s.v[i] += (V(h[0], s.p[i][1], h[1]) - s.p[i]) * .5 * dt
            else: s.v[i][1] -= 9.81 * dt
        if s.steer:
            idx, tgt, sp = s.steer; d = tgt - s.p[idx]; dist = np.linalg.norm(d)
            want = d / max(dist, 1e-6) * min(sp, dist * 9)
            s.v[idx] += (want - s.v[idx]) * min(1, 14 * dt); s.v += (want * .7 - s.v) * min(1, 3 * dt) * (np.arange(11) != idx)[:, None]; s.v[:, 1] += 9.81 * dt * .85
        s.p += s.v * dt
        for _ in range(8):
            for (a, b, k), L in zip(STICKS, SL):
                L *= s.scale; d = s.p[b] - s.p[a]; m = np.linalg.norm(d)
                if m < 1e-5: continue
                f = d * (k * .5 * (m - L) / m); s.p[a] += f; s.p[b] -= f
            if s.pin is not None: s.p[s.pin[0]] = s.pin[1]
            for i in range(11):
                q = s.p[i]
                if q[1] < .09 and hole_k(holes, q[0], q[2]) < .3: q[1] = .09
                if q[2] > 23.8: q[2] = 23.8
                if abs(q[0]) > 9.8: q[0] = 9.8 * np.sign(q[0])
        nv = (s.p - old) / dt
        for i in range(11):
            if s.p[i][1] < .1: nv[i][0] *= .85; nv[i][2] *= .85
            sp = np.linalg.norm(nv[i])
            if sp > 40: nv[i] *= 40 / sp
        s.v = nv
    def caps(s):
        if s.gone: return []
        p = s.p; sc = s.scale; m = s.shirt; dk = s.dark; out = []
        def C(a, b, r, mat): out.append((a, b, r * sc, mat, dk))
        C(p[0], p[1], .155, m); C(p[1] + (p[2] - p[1]) * .75, p[2] + (p[2] - p[1]) * .18, .1, s.skin)
        C(p[1] + (p[3] - p[1]) * .45 + (p[1] - p[0]) * .2, p[3], .06, m); C(p[1] + (p[4] - p[1]) * .45 + (p[1] - p[0]) * .2, p[4], .06, m)
        C(p[3], p[5], .045, s.skin); C(p[4], p[6], .045, s.skin)
        C(p[0], p[7], .085, s.pants); C(p[0], p[8], .085, s.pants); C(p[7], p[9], .062, s.pants); C(p[8], p[10], .062, s.pants)
        return out

def hole_k(holes, x, z):
    b = 0
    for (hx, hz, r, k) in holes:
        d = math.hypot(x - hx, z - hz)
        if d < r: b = max(b, k)
    return b
def nearest_hole(holes, p):
    for h in holes:
        if math.hypot(p[0] - h[0], p[2] - h[1]) < h[2]: return h
    return None

# --------------------------------------------------------------------------- particles
BLACK = (.018, .017, .02); GREY = (.55, .55, .58); ASH = (.16, .155, .15)
class Puff:
    __slots__ = 'p', 'v', 'age', 'life', 's0', 's1', 'a', 'col', 'add', 'seed', 'st', 'buoy', 'drag', 'follow'
class Puffs:
    def __init__(s): s.l = []
    def emit(s, p, v=(0, 0, 0), life=1., s0=.1, s1=.2, a=.8, col=BLACK, add=0, st=(0, 0, 0), buoy=0., drag=1.):
        q = Puff(); q.p = np.array(p, float); q.v = np.array(v, float); q.age = 0; q.life = life; q.s0 = s0; q.s1 = s1; q.a = a; q.col = col; q.add = add
        q.seed = random.random() * 50; q.st = np.array(st, float); q.buoy = buoy; q.drag = drag; s.l.append(q); return q
    def update(s, dt):
        keep = []
        for q in s.l:
            q.age += dt
            if q.age >= q.life: continue
            q.v = q.v + UP * q.buoy * dt; q.v *= max(0, 1 - q.drag * dt); q.p = q.p + q.v * dt; keep.append(q)
        s.l = keep
    def out(s, o):
        for q in s.l:
            k = q.age / q.life; env = min(1, k * 7) * (1 - k) ** 1.3
            o.append((q.p, q.st * (1 - k * .5), lerp(q.s0, q.s1, k), q.a * env, q.col, q.add, q.seed))

def pk(p, size, a, col=BLACK, add=0, st=(0, 0, 0), seed=0.):
    return (np.array(p, float), np.array(st, float), size, a, col, add, seed)

def rsph(rng):
    while True:
        p = np.array([rng.uniform(-1, 1) for _ in range(3)])
        if p @ p <= 1: return p

def orb(o, pf, pos, c, lvl, t, R, U, F, rng, scale=1.):
    """the darkness winding into your palm"""
    if c <= .01: return
    big = (1.4 if lvl >= 2 else 1.) * scale; rad = (.028 + .03 * c) * big
    fr = int(t * 10)
    for i in range(9):
        rr = random.Random(i * 31 + fr); off = np.array([rr.uniform(-1, 1) for _ in range(3)]) * rad * .45
        o.append(pk(pos + off, rad * (1.1 + .3 * rr.random()), .95, seed=i * 3.1 + fr * .37))
    o.append(pk(pos, rad * 1.1, 1., seed=1))
    arms = 3 if lvl < 2 else 4
    for a in range(arms):
        for j in range(26):
            f = j / 25; r = rad * (1.1 + 3.6 * (1 - f) ** 1.3); ang = a * 2 * math.pi / arms + t * (2.2 + 2.5 * c) + (1 - f) * 2.8
            p = pos + (R * math.cos(ang) + U * math.sin(ang)) * r - F * .02 * (1 - f)
            o.append(pk(p, rad * (.3 + .5 * f), (.3 + .45 * f) * c, seed=a * 7 + j * .4))
            if j % 7 == 3: o.append(pk(p, .007, .3 * c, GREY, 1))
    for i in range(2 if lvl < 2 else 3):
        pf.emit(pos + rsph(rng) * rad * .6, v=UP * .35 + rsph(rng) * .08, life=.28, s0=rad * .55, s1=rad * .2, a=.85, st=(0, rad * 1.8, 0), buoy=1.2, drag=2.5)
    if rng.random() < .5 * c: pf.emit(pos + rsph(rng) * rad * 3, v=-rsph(rng) * .2, life=.5, s0=.008, s1=.004, a=.5, col=GREY, add=1, drag=0)

def tether(o, a, b, t, k=1.):
    d = b - a; L = np.linalg.norm(d)
    if L < .05: return
    dn = d / L; side = nrm(np.cross(dn, UP));
    if np.linalg.norm(side) < .5: side = V(1, 0, 0)
    up2 = np.cross(side, dn); n = int(10 + L * 7)
    for strand in (0, 1):
        for j in range(n + 1):
            f = j / n; ph = f * L * 5 + t * 13 + strand * math.pi; r = .07 * math.sin(math.pi * f) + .015
            p = a + d * f + (side * math.cos(ph) + up2 * math.sin(ph)) * r
            o.append(pk(p, .028 + .015 * math.sin(math.pi * f), .75 * k, seed=j + strand * 40))
            if j % 5 == 2: o.append(pk(p, .008, .4 * k, GREY, 1))

def choke(o, at, t, R, U):
    for i in range(14):
        ang = i / 14 * 2 * math.pi + t * 6; r = .13 + .02 * math.sin(t * 9 + i)
        p = at + (R * math.cos(ang) + U * math.sin(ang) * .7) * r + UP * .03 * math.sin(ang * 2 + t * 4)
        o.append(pk(p, .045, .75, seed=i * 2.3));
        if i % 3 == 0: o.append(pk(p, .008, .35, GREY, 1))

def body_flames(pf, b, rng, rate=1.):
    if b.gone: return
    for i in rng.sample(range(11), 3):
        if rng.random() < rate:
            pf.emit(b.p[i] + rsph(rng) * .06, v=UP * .7 + b.v[i] * .3, life=.5, s0=.1, s1=.04, a=.85, st=(0, .26, 0), buoy=1.2, drag=2)

def burst(pf, at, n, sp, rng, up=1., col=None, size=.2):
    for i in range(n):
        d = rsph(rng); d[1] = abs(d[1]) * up
        pf.emit(at + d * .1, v=nrm(d) * sp * rng.uniform(.3, 1), life=rng.uniform(.7, 1.5), s0=size * .7, s1=size * 2.4, a=.85, col=col or (BLACK if i % 3 else ASH), drag=2.2, buoy=.4)

def hole_fx(o, pf, h, t, rng, bodies):
    x, z, r, k = h
    if r < .05: return
    c = V(x, 0, z)
    for i in range(int(r * 5 * k) + 1):
        a = rng.random() * 2 * math.pi; p = c + V(math.cos(a), 0, math.sin(a)) * r * rng.uniform(.9, 1.05)
        pf.emit(p + V(0, .05, 0), v=UP * .5 + V(math.cos(a), 0, math.sin(a)) * .15, life=rng.uniform(.6, 1.1), s0=.18, s1=.45, a=.65, buoy=.3, drag=1.5)
        if rng.random() < .6: pf.emit(p, v=UP * .8, life=.5, s0=.12, s1=.05, a=.8, st=(0, .45, 0), buoy=1, drag=2)
    for i in range(int(36 * r) + 12):
        a = i / (int(36 * r) + 12) * 2 * math.pi + t * .4
        o.append(pk(c + V(math.cos(a), 0.02, math.sin(a)) * r * .97, .05, .14 * k, GREY, 1, seed=i))
    # arms of darkness reaching up out of the edge
    na = int(r * 2.2) + 4
    for a_i in range(na):
        a = a_i / na * 2 * math.pi + .3 * math.sin(t * .5 + a_i); base = c + V(math.cos(a), 0, math.sin(a)) * r * .93
        reach = min(1, k) * min(1, r / 2) * (1.7 + .6 * math.sin(a_i * 2.3))
        tgt = None; bd = 3.
        for b in bodies:
            if b.gone: continue
            d = np.linalg.norm(b.center() - base)
            if d < bd: bd = d; tgt = b.center()
        inward = nrm(c - base)
        for j in range(26):
            f = j / 25; sway = math.sin(t * 2.5 + a_i * 1.7 + f * 3) * .25 * f
            p = base + UP * reach * f * 1.4 + inward * (f * f * .6) + np.cross(UP, inward) * sway
            if tgt is not None: p = lerp(p, tgt, (f ** 2) * .55)
            o.append(pk(p, .32 * (1 - f * .72), .8, seed=a_i * 9 + j * .3))
        o.append(pk(p, .02, .35, GREY, 1))

# --------------------------------------------------------------------------- the player
class Me:
    def __init__(s):
        s.feet = V(0, 0, 0); s.yaw = 0.; s.pitch = 6.; s.crouch = 0.
        s.hand = [V(-.26, -.32, .48), V(.26, -.32, .48)]; s.fire = [0, 0]; s.charge = [0., 0.]; s.over = [0., 0.]; s.fist = [0, 0]; s.souls = 0; s.items = 0
    def head(s): return s.feet + V(0, 1.7 - .75 * s.crouch, 0)
    def hw(s, i): return s.head() + rotY(s.yaw, s.hand[i])
    def lvl(s, i): return 2 if s.over[i] >= 1 else 1
    def tick(s, dt):
        for i in range(2):
            s.charge[i] = min(1, s.charge[i] + dt * 1.4) if s.fire[i] else 0
            s.over[i] = s.over[i] + dt if s.charge[i] >= .98 else 0
    def arm_caps(s, body=False):
        out = []; q = s.yaw; H = s.head()
        for i in range(2):
            sg = -1 if i == 0 else 1; hl = s.hand[i]
            h = H + rotY(q, hl + V(0, -.035, -.05)); el = H + rotY(q, V(sg * .36, -.62, hl[2] - .32))
            if body: el = H + rotY(q, V(sg * .34, -.5 , min(hl[2] * .5, .15)))
            d = nrm(h - el); side = nrm(np.cross(UP, d)); up = np.cross(d, side)
            out.append((el, h - d * .07, .047, 7, 0)); out.append((h - d * .02 - side * .02, h - d * .02 + side * .02, .034, 8, 0))
            if body: out.append((H + rotY(q, V(sg * .2, -.32, 0)), el, .055, 7, 0))
            for f in range(4):
                b = h + d * .02 + side * ((f - 1.5) * .021)
                if s.fist[i]:
                    m = b + nrm(d * .4 - up * .8) * .03; out.append((b, m, .0115, 8, 0)); out.append((m, m - d * .025, .0105, 8, 0))
                else:
                    m = b + nrm(d * .8 + up * .35 + side * ((f - 1.5) * .12)) * .045; out.append((b, m, .0105, 8, 0)); out.append((m, m + nrm(d * .95 - up * .1) * .038, .009, 8, 0))
            tb = h - d * .02 - side * sg * .035; out.append((tb, tb + nrm(d * .6 - side * sg * .7 + up * .3) * .055, .012, 8, 0))
        return out
    def body_caps(s):
        # for shots from outside: a dark-coated figure
        f = s.feet; q = s.yaw; c = s.crouch; out = []
        hips = f + V(0, .95 - .4 * c, 0) + rotY(q, V(0, 0, -.1 * c)); chest = hips + rotY(q, V(0, .4, .12 * c)); head = chest + rotY(q, V(0, .3, .05 * c))
        out.append((hips, chest, .16, 7, 0)); out.append((chest + (head - chest) * .6, head + V(0, .04, 0), .1, 8, 0))
        for sg in (-1, 1):
            knee = f + rotY(q, V(sg * .13, .5 - .2 * c, .35 * c)); foot = f + rotY(q, V(sg * .15, .07, .05 * c))
            out.append((hips + rotY(q, V(sg * .09, 0, 0)), knee, .085, 3, 0)); out.append((knee, foot, .065, 3, 0))
        out += s.arm_caps(True)
        return out

# --------------------------------------------------------------------------- writing frames
class Film:
    def __init__(s, name):
        s.f = open(f'/home/claude/n3d/out/{name}.bin', 'wb'); s.n = 0
    def frame(s, t, cam, holes, caps, parts, fade=1.):
        pos, R, U, F, fov = cam; w = s.f
        w.write(struct.pack('<i', 0x4e494849)); w.write(struct.pack('<f', t))
        for vv in (pos, R, U, F): w.write(struct.pack('<3f', *vv))
        w.write(struct.pack('<f', fov)); w.write(struct.pack('<3f', -.4, .62, -.55)); w.write(struct.pack('<f', fade))
        w.write(struct.pack('<i', len(holes)))
        for h in holes: w.write(struct.pack('<4f', *h))
        w.write(struct.pack('<i', len(caps)))
        for (a, b, r, m, dk) in caps: w.write(struct.pack('<3f3ffif', *a, *b, r, m, dk))
        w.write(struct.pack('<i', len(parts)))
        for (p, st, size, a, col, add, seed) in parts: w.write(struct.pack('<3f3f5fif', *p, *st, size, a, *col, add, seed))
        s.n += 1
    def close(s): s.f.close()

def fp_cam(me, shake=0., t=0.):
    yaw = me.yaw + shake * math.sin(t * 61) ; pitch = me.pitch + shake * math.sin(t * 53)
    cy, sy = math.cos(math.radians(yaw)), math.sin(math.radians(yaw)); cp, sp = math.cos(math.radians(pitch)), math.sin(math.radians(pitch))
    F = V(sy * cp, -sp, cy * cp); R = V(cy, 0, -sy); U = np.cross(F, R)
    return (me.head(), R, U, F, 78.)
def look_cam(pos, tgt, fov=60.):
    F = nrm(tgt - pos); R = nrm(np.cross(UP, F)); U = np.cross(F, R); return (pos, R, U, F, fov)

def sword(at, d, out):
    d = nrm(d); out.append((at - d * .15, at + d * .62, .022, 14, 0)); out.append((at - d * .15 - nrm(np.cross(d, UP)) * .09, at - d * .15 + nrm(np.cross(d, UP)) * .09, .018, 15, 0)); out.append((at - d * .16, at - d * .34, .02, 15, 0))
