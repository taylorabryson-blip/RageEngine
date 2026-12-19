"""Deadeye - the Native camp in Native Lands: tipis (hide cover on a cone of lodgepoles, smoke flaps, door), a fire pit (ring of
stones, charred logs) and a few drying-rack poles. Geometry from numpy; textures are real photo textures (Poly Haven, CC0) picked
in fetch_textures. Writes static meshes into mod/Deadeye/Maps/NativeLands/ (Unity: X right, Y up, Z forward, metres)."""
import os, struct, math
import numpy as np
HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "..", "..", "mod", "Deadeye", "Maps", "NativeLands")

def s_(x): b = x.encode(); return struct.pack("<i", len(b)) + b
def normals(V, T):
    N = np.zeros_like(V); f = np.cross(V[T[:, 1]] - V[T[:, 0]], V[T[:, 2]] - V[T[:, 0]])
    for k in range(3): np.add.at(N, T[:, k], f)
    return N / np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-9)
def write(name, V, UV, T, albedo, normal="", rough=0.9, cut=0, N=None):
    V = np.asarray(V, float); T = np.asarray(T, int); N = normals(V, T) if N is None else N
    with open(os.path.join(OUT, name + ".deg"), "wb") as fh:
        fh.write(b"DEG1" + struct.pack("<2i", 0, 0) + s_(albedo) + s_(normal) + struct.pack("<2fi", rough, 0.0, cut))
        fh.write(struct.pack("<2i", len(V), len(T)))
        fh.write(V.astype("<f4").tobytes()); fh.write(N.astype("<f4").tobytes()); fh.write(np.asarray(UV, "<f4").tobytes())
        fh.write((b"\0" * 4 + struct.pack("<4f", 1, 0, 0, 0)) * len(V)); fh.write(T.astype("<i4").tobytes())
    print(name, len(V), "verts", len(T), "tris")

class M:
    def __init__(s): s.V = []; s.UV = []; s.T = []
    def quad_strip(s, rings, uvs, closed=False):
        """rings: list of lists of points (same count); faces between consecutive rings, outward = Unity front."""
        base = len(s.V); n = len(rings[0])
        for r, u in zip(rings, uvs): s.V += list(r); s.UV += list(u)
        cols = n if closed else n - 1
        for i in range(len(rings) - 1):
            for j in range(cols):
                a = base + i * n + j; b = base + i * n + (j + 1) % n; c = base + (i + 1) * n + j; d = base + (i + 1) * n + (j + 1) % n
                s.T += [(a, b, c), (b, d, c)]
    def flip(s): s.T = [(a, c, b) for a, b, c in s.T]; return s

def orient(m, t0=0, radial=False):
    """Make triangles t0.. face out (Unity front = the side the math cross product points to): away from the primitive's
    middle, or away from the vertical axis (radial)."""
    V = np.asarray(m.V, float); T = m.T[t0:]
    if not T: return
    idx = np.array(T); c = V[np.unique(idx)].mean(0)
    out = []
    for a, b, cc in T:
        f = np.cross(V[b] - V[a], V[cc] - V[a]); tc = (V[a] + V[b] + V[cc]) / 3
        ref = np.array((0, tc[1], 0)) if radial else c
        out.append((a, b, cc) if np.dot(f, tc - ref) >= 0 else (a, cc, b))
    m.T[t0:] = out

def cylinder(m, p0, p1, r, seg=6, tile=1.0):
    p0 = np.array(p0, float); p1 = np.array(p1, float); ax = p1 - p0; L = np.linalg.norm(ax); ax /= L
    t = np.cross(ax, [0, 1, 0] if abs(ax[1]) < 0.9 else [1, 0, 0]); t /= np.linalg.norm(t); b = np.cross(ax, t)
    rings, uvs = [], []
    for k, p in enumerate((p0, p1)):
        rings.append([p + r * (math.cos(2 * math.pi * j / seg) * t + math.sin(2 * math.pi * j / seg) * b) for j in range(seg + 1)])
        uvs.append([(j / seg * 0.25, k * L / tile) for j in range(seg + 1)])
    t0 = len(m.T); m.quad_strip(rings, uvs); orient(m, t0)

def tipi(seed):
    r = np.random.default_rng(seed)
    R = 2.6 + r.random() * 0.5; H = 5.2 + r.random() * 0.6; apexH = H * 0.86
    cover = M(); SEG = 28; RINGS = 7
    door = r.random() * 2 * math.pi
    rings, uvs = [], []
    for i in range(RINGS + 1):
        h = apexH * i / RINGS * 0.97; rr = R * (1 - h / apexH) + 0.04
        ring = []; uv = []
        for j in range(SEG + 1):
            a = 2 * math.pi * j / SEG + door
            sag = 0.05 * math.sin(a * 12) * (1 - i / RINGS)            # the hide hangs a little between the poles
            ring.append((math.cos(a) * (rr + sag), h + (0.08 if i == 0 else 0), math.sin(a) * (rr + sag)))
            arc = 2 * math.pi * R * j / SEG
            uv.append((arc / 3.0, h / 3.0))
        rings.append(ring); uvs.append(uv)
    cover.quad_strip(rings, uvs)
    # door: leave out the bottom faces nearest the door angle (an opening ~1.1 m tall)
    keep = []
    n = SEG + 1
    for (a_, b_, c_) in cover.T:
        i0 = a_ // n; j0 = a_ % n
        if i0 == 0 and (j0 in (0, SEG - 1, SEG)) : continue
        keep.append((a_, b_, c_))
    cover.T = keep; orient(cover, 0, True)
    # inside of the hide (so you see it from inside too)
    inner = M(); inner.V = [(x * 0.985, y, z * 0.985) for x, y, z in cover.V]; inner.UV = list(cover.UV); inner.T = [(a, c, b) for a, b, c in cover.T]
    # smoke flaps: two panels up by the apex
    flaps = M()
    for side in (-1, 1):
        a0 = door + side * 0.55; a1 = door + side * 0.15
        h0, h1 = apexH * 0.68, apexH * 1.02
        def P(a, h, out=0.0): rr = R * (1 - min(h, apexH) / apexH) + 0.08 + out; return (math.cos(a) * rr, h, math.sin(a) * rr)
        rings = [[P(a0, h0), P(a1, h0)], [P(a0 - side * 0.05, h1, 0.25), P(a1, h1, 0.15)]]
        t0 = len(flaps.T); flaps.quad_strip(rings, [[(0, 0), (0.6, 0)], [(0, 0.7), (0.6, 0.7)]])
    orient(flaps, 0, True)
    fb = M(); fb.V = list(flaps.V); fb.UV = list(flaps.UV); fb.T = [(a, c, b) for a, b, c in flaps.T]; flaps = merge(flaps, fb)
    # lodgepoles: through the cover, crossing at the apex and sticking out above it
    poles = M(); NP = 13
    for k in range(NP):
        a = 2 * math.pi * (k + 0.5) / NP + door
        foot = np.array((math.cos(a) * (R + 0.05), 0.0, math.sin(a) * (R + 0.05)))
        top = np.array((-math.cos(a) * 0.35, H + 0.9 + r.random() * 0.6, -math.sin(a) * 0.35))
        cylinder(poles, foot, top, 0.035, 5, 2.0)
    return cover, inner, flaps, poles

def merge(*ms):
    out = M()
    for m in ms:
        o = len(out.V); out.V += list(m.V); out.UV += list(m.UV); out.T += [(a + o, b + o, c + o) for a, b, c in m.T]
    return out

def firepit():
    stones = M(); r = np.random.default_rng(5)
    for k in range(11):
        a = 2 * math.pi * k / 11; cx, cz = math.cos(a) * 0.75, math.sin(a) * 0.75
        s = 0.14 + r.random() * 0.06
        # a lumpy stone: a squashed, noisy sphere
        lat, lon = 5, 8; rings = []; uvs = []
        for i in range(lat + 1):
            th = math.pi * i / lat; ring = []; uv = []
            for j in range(lon + 1):
                ph = 2 * math.pi * j / lon; n = 1 + 0.18 * math.sin(3 * ph + k) * math.sin(2 * th + k)
                ring.append((cx + s * n * math.sin(th) * math.cos(ph) * 1.2, s * 0.75 * n * math.cos(th) + s * 0.4, cz + s * n * math.sin(th) * math.sin(ph)))
                uv.append((j / lon * 0.5 + k * 0.07, i / lat * 0.5))
            rings.append(ring); uvs.append(uv)
        t0 = len(stones.T); stones.quad_strip(rings, uvs); orient(stones, t0)
    logs = M()
    for k in range(5):
        a = 2 * math.pi * k / 5 + 0.3
        cylinder(logs, (math.cos(a) * 0.55, 0.06, math.sin(a) * 0.55), (-math.cos(a) * 0.15, 0.32, -math.sin(a) * 0.15), 0.06, 6, 1.0)
    return stones, logs

def rack():
    m = M()
    for x in (-1.3, 1.3):
        cylinder(m, (x - 0.25, 0, -0.2), (x + 0.1, 1.9, 0.05), 0.04, 5, 2.0); cylinder(m, (x + 0.25, 0, 0.2), (x - 0.1, 1.9, -0.05), 0.04, 5, 2.0)
    cylinder(m, (-1.45, 1.75, 0), (1.45, 1.75, 0), 0.035, 5, 2.0); cylinder(m, (-1.4, 1.2, 0), (1.4, 1.2, 0), 0.03, 5, 2.0)
    return m

if __name__ == "__main__":
    HIDE = ("Camp_Hide.png", "Camp_Hide_normal.png"); WOOD = ("Camp_Wood.png", "Camp_Wood_normal.png"); STONE = ("Terrain_Scree.png", "Terrain_Scree_normal.png")
    for i in range(3):
        cover, inner, flaps, poles = tipi(10 + i)
        c = merge(cover, inner, flaps)
        write(f"Tipi{i}_Cover", c.V, c.UV, c.T, *HIDE, 0.85)
        write(f"Tipi{i}_Poles", poles.V, poles.UV, poles.T, *WOOD, 0.8)
        # collider: just the outer cover
        write(f"Tipi{i}_col", cover.V, cover.UV, cover.T, "", "", 1)
    st, lg = firepit()
    write("Fire_Stones", st.V, st.UV, st.T, *STONE, 0.9); write("Fire_Logs", lg.V, lg.UV, lg.T, "Camp_Char.png", "", 0.95)
    rk = rack(); write("Rack", rk.V, rk.UV, rk.T, *WOOD, 0.8)
