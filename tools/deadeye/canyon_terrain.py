"""Deadeye - Native Lands terrain, built from scratch: a Canyonlands-style red-rock canyon.

  the floor   - a wide sandy canyon floor with a dry wash winding through it, gravel and scrubby dirt on the slopes
  the walls   - layered sandstone cliffs in steps (cliff, ledge, cliff) up to a rim 40-55 m above the floor, with scree at their feet
  landmarks   - two buttes standing on the floor
  around it   - the plateau above the rim running out to the horizon, the mountains beyond

The land is split by what it is, each with its own tiling photo texture (Poly Haven, CC0) so it stays sharp up close:
  Sand (flat floor and the wash), Dirt (gentle slopes), Scree (steeper broken ground), Cliff (rock faces, textured on the walls'
  own surface so the layers run level), Rim (the plateau top). A coarse copy is written for the colliders and the navmesh.
Output: mod/Deadeye/Maps/NativeLands/*.deg + NativeLands.txt (Unity space: X right, Y up, Z forward, metres).
python canyon_terrain.py [--preview out.png]"""
import os, struct, math, sys
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "..", "..", "mod", "Deadeye", "Maps", "NativeLands")
rng = np.random.default_rng(1883)

# ------------------------------------------------------------------ noise
def value_noise(x, z, cell, seed):
    r = np.random.default_rng(seed); G = r.random((260, 260))
    gx = x / cell + 128.0; gz = z / cell + 128.0
    ix = np.floor(gx).astype(int); iz = np.floor(gz).astype(int); fx = gx - ix; fz = gz - iz
    ix %= 259; iz %= 259
    sx = fx * fx * (3 - 2 * fx); sz = fz * fz * (3 - 2 * fz)
    a = G[ix, iz]; b = G[ix + 1, iz]; c = G[ix, iz + 1]; d = G[ix + 1, iz + 1]
    return (a + (b - a) * sx) + ((c + (d - c) * sx) - (a + (b - a) * sx)) * sz
def fbm(x, z, cell, oct=5, seed=0):
    s = 0; amp = 1; tot = 0
    for o in range(oct):
        s += amp * (value_noise(x, z, cell / (2 ** o), seed + o) * 2 - 1); tot += amp; amp *= 0.5
    return s / tot
def smooth(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0), 0, 1); return t * t * (3 - 2 * t)

# ------------------------------------------------------------------ the shape
# the canyon follows a winding spine (north-south) and opens into a wide bowl in the middle where the fighting is
spine = np.array([(-30, -420), (-45, -250), (-10, -140), (25, -60), (0, 0), (-30, 70), (-15, 150), (30, 260), (10, 420)], float)
def spine_dist(x, z):
    d = np.full(x.shape, 1e9)
    for (ax, az), (bx, bz) in zip(spine[:-1], spine[1:]):
        vx, vz = bx - ax, bz - az; L2 = vx * vx + vz * vz
        t = np.clip(((x - ax) * vx + (z - az) * vz) / L2, 0, 1)
        d = np.minimum(d, np.hypot(x - (ax + t * vx), z - (az + t * vz)))
    return d
RIM = 46.0
def terrace(t):
    """0..1 across the wall -> 0..1 of its height: scree foot, a tall cliff, a ledge, a second cliff, a lip."""
    steps = [(0.00, 0.00), (0.10, 0.05), (0.17, 0.10), (0.29, 0.52), (0.42, 0.565), (0.54, 0.90), (0.72, 0.935), (0.78, 1.0), (1.0, 1.02)]
    xs, ys = zip(*steps); return np.interp(t, xs, ys)
def height(x, z):
    d = spine_dist(x, z)
    bowl = np.hypot(x * 0.85, z) - 85.0                            # the open bowl in the middle
    half = 34 + 10 * fbm(x, z, 120, 3, 11)                         # canyon half-width along the spine
    edge = np.minimum(d - half, bowl + 8 * fbm(x, z, 70, 3, 12))  # <0 inside the canyon floor
    edge = edge + 5.0 * fbm(x, z, 26, 3, 21) + 1.6 * fbm(x, z, 7, 2, 22)   # alcoves, fins and fluted gullies in the walls
    wallw = 30 + 8 * fbm(x, z, 90, 3, 13)
    t = np.clip(edge / wallw, 0, 1)
    rim = RIM + 6 * fbm(x, z, 260, 4, 14) + 3 * smooth(0.6, 1, t)
    # the floor: gentle rolls, a dry wash along the spine
    floor = 1.6 * fbm(x, z, 60, 4, 15) + 0.5 * fbm(x, z, 12, 3, 16)
    wash = 1.4 * (1 - smooth(1.5, 6.0, d + 2.5 * fbm(x, z, 30, 3, 17)))
    floor = floor - wash
    h = floor + (rim - floor) * terrace(t + 0.025 * fbm(x, z, 18, 3, 18)) + 1.2 * fbm(x, z, 5, 2, 23) * smooth(0.05, 0.2, t)
    # the rock faces wander a little in and out (but keep their level layers)
    h += np.where((t > 0.15) & (t < 0.8), 0.0, 0.0)
    # the plateau above: broken by shallow side gullies
    plateau = (t >= 0.99)
    h = h - plateau * 4 * np.clip(fbm(x, z, 140, 4, 19), 0, 1)
    # two buttes on the floor
    for bx, bz, br, bh in ((48, -38, 15, 30), (-62, 52, 11, 22)):
        r = np.hypot(x - bx, z - bz) + 2.5 * fbm(x, z, 15, 3, 20)
        tb = np.clip((br + 12 - r) / 12.0, 0, 1)
        h = np.maximum(h, floor + bh * terrace(tb))
    return h, t, d

# ------------------------------------------------------------------ meshing
def grid(cx, cz, half, step):
    n = int(round(2 * half / step)) + 1
    xs = np.linspace(cx - half, cx + half, n)
    X, Z = np.meshgrid(xs, xs, indexing="ij")
    return X, Z, n
def tris_of(n, keep=None):
    i = np.arange(n - 1)[:, None] * n + np.arange(n - 1)[None, :]
    a = i.ravel(); b = a + n; c = a + 1; d = a + n + 1
    # (a, c, b): from above, origin -> forward -> right = clockwise = Unity front face up
    T = np.concatenate([np.stack([a, c, b], 1), np.stack([c, d, b], 1)])
    if keep is not None: T = T[keep[T].all(1)]
    return T
def normals(V, T):
    N = np.zeros_like(V); f = np.cross(V[T[:, 1]] - V[T[:, 0]], V[T[:, 2]] - V[T[:, 0]])
    for k in range(3): np.add.at(N, T[:, k], f)
    return N / np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-9)

def s_(x): b = x.encode(); return struct.pack("<i", len(b)) + b
def write(name, V, N, UV, T, albedo, normal="", rough=0.9):
    os.makedirs(OUT, exist_ok=True)
    with open(os.path.join(OUT, name + ".deg"), "wb") as fh:
        fh.write(b"DEG1" + struct.pack("<2i", 0, 0) + s_(albedo) + s_(normal) + struct.pack("<2fi", rough, 0.0, 0))
        fh.write(struct.pack("<2i", len(V), len(T)))
        fh.write(V.astype("<f4").tobytes()); fh.write(N.astype("<f4").tobytes()); fh.write(UV.astype("<f4").tobytes())
        fh.write((b"\0" * 4 + struct.pack("<4f", 1, 0, 0, 0)) * len(V)); fh.write(T.astype("<i4").tobytes())
    up = (N[T].mean(1)[:, 1] > 0).mean() if len(T) else 0
    print(f"{name}: {len(V)} verts {len(T)} tris, faces up {up:.2f}")

def split(V, T, cls, ncls):
    """One mesh per class: each class gets its own copy of the vertices its triangles use."""
    out = []
    for c in range(ncls):
        t = T[cls == c]
        if len(t) == 0: out.append((np.zeros((0, 3)), np.zeros((0, 3), int))); continue
        u, inv = np.unique(t.ravel(), return_inverse=True)
        out.append((u, inv.reshape(-1, 3)))
    return out

TEX = {  # set by the chosen Poly Haven textures (see pick in main)
    "Sand": ("Terrain_Sand.png", "Terrain_Sand_normal.png", 5.0),
    "Dirt": ("Terrain_Dirt.png", "Terrain_Dirt_normal.png", 4.0),
    "Scree": ("Terrain_Scree.png", "Terrain_Scree_normal.png", 3.5),
    "Cliff": ("Terrain_Cliff.png", "Terrain_Cliff_normal.png", 14.0),
    "Rim": ("Terrain_Rim.png", "Terrain_Rim_normal.png", 6.0),
}
CLS = ["Sand", "Dirt", "Scree", "Cliff", "Rim"]

def build():
    # inner land: 320 m square at 1.25 m; outer land: 2.4 km at 12 m with the middle left out
    X, Z, n = grid(0, 0, 160, 1.25)
    H, Tw, D = height(X, Z)
    V = np.stack([X, H, Z], -1).reshape(-1, 3); T = tris_of(n)
    N = normals(V, T)
    # classify by smoothed per-vertex slope so material edges follow the land, not the triangles
    vs = np.degrees(np.arccos(np.clip(N[:, 1], -1, 1))).reshape(n, n)
    K = 9; k = np.ones((K, K)) / (K * K)
    pad = np.pad(vs, K // 2, mode="edge"); sm = sum(pad[i:i + n, j:j + n] * k[i, j] for i in range(K) for j in range(K)).reshape(-1)
    slope = sm[T].mean(1); tc = V[T].mean(1)
    tw = Tw.reshape(-1)[T].mean(1); dsp = D.reshape(-1)[T].mean(1)
    wn = fbm(tc[:, 0], tc[:, 2], 20, 2, 31)
    cls = np.zeros(len(T), int)                                                   # sand: the canyon floor
    cls[(dsp < 4.2 + 1.5 * wn) & (tw < 0.05)] = 1                                 # the dry wash: stony ground
    cls[slope >= 22] = 2                                                          # scree and broken slopes
    cls[slope >= 34] = 3                                                          # rock faces
    cls[(tw > 0.97) & (slope < 42)] = 4                                           # the plateau top
    meshes = split(V, T, cls, 5)
    for c, (u, t) in enumerate(meshes):
        if len(t) == 0: continue
        v = V[u]; nn = N[u]; name = CLS[c]; alb, nor, tile = TEX[name]
        if name == "Cliff":
            # textured on the wall: around it (along its run) and up it, so the rock layers stay level
            ax = np.abs(nn[:, 0]) > np.abs(nn[:, 2])
            uu = np.where(ax, v[:, 2], v[:, 0]) + 4.0 * fbm(v[:, 0], v[:, 2], 45, 2, 40)
            vv = v[:, 1] + 1.5 * fbm(v[:, 0], v[:, 2], 30, 2, 41)
            uv = np.stack([uu / tile, vv / (tile * 0.8)], 1)
        else:
            wx = v[:, 0] + 3.0 * fbm(v[:, 0], v[:, 2], 37, 2, 42); wz = v[:, 2] + 3.0 * fbm(v[:, 0], v[:, 2], 37, 2, 43)
            uv = np.stack([wx / tile, wz / tile], 1)
        write("Land_" + name, v, nn, uv, t, alb, nor, 0.95 if name != "Cliff" else 0.85)
    # colliders + navmesh: the same land at 2.5 m
    Xc, Zc, nc = grid(0, 0, 160, 2.5); Hc, _, _ = height(Xc, Zc)
    Vc = np.stack([Xc, Hc, Zc], -1).reshape(-1, 3); Tc = tris_of(nc); Nc = normals(Vc, Tc)
    write("Land_col", Vc, Nc, np.zeros((len(Vc), 2)), Tc, "", "", 1)
    # far land to the horizon (no collider): the plateau and canyon running on
    Xo, Zo, no = grid(0, 0, 1200, 16.0); Ho, _, _ = height(Xo, Zo)
    inside = (np.abs(Xo) < 154) & (np.abs(Zo) < 154)
    Ho = np.where(inside, Ho - 3, Ho)
    Vo = np.stack([Xo, Ho, Zo], -1).reshape(-1, 3)
    keep = ~((np.abs(Xo) < 144) & (np.abs(Zo) < 144)).reshape(-1)
    To = tris_of(no, keep); No = normals(Vo, To)
    alb, nor, tile = TEX["Rim"]
    write("Land_Far", Vo, No, np.stack([Vo[:, 0], Vo[:, 2]], 1) / 24.0, To, alb, nor, 0.95)
    return V, T, cls, H

def place_txt(H):
    # start: the middle of the bowl, on the floor
    lines = ["# Native Lands - Deadeye runtime map (made by tools/deadeye/canyon_terrain.py)"]
    hx, hy = height(np.array([[-20.0]]), np.array([[10.0]]))[0][0, 0], 0
    lines.append(f"START -20.00 {hx + 0.3:.2f} 10.00 60.0")
    for nm in ("Sand", "Dirt", "Scree", "Cliff", "Rim"):
        lines.append(f"MESH Land_{nm} 0 0 0 0 1 " + ("Land_col" if nm == "Sand" else "-"))
    lines.append("MESH Land_Far 0 0 0 0 1 -")
    for x, z, yaw in ((494, 856, 120), (595, -789, 233), (-581, -799, 306), (-509, 847, 419)):
        lines.append(f"MESH Mountains {x} -10 {z} {yaw} 1.25 -")
    # the camp: tipis round a fire pit in the bowl, a drying rack
    def gy(x, z): return float(height(np.array([[x]]), np.array([[z]]))[0][0, 0])
    cx, cz = 22.0, 30.0
    lines.append(f"MESH Fire_Stones {cx} {gy(cx, cz):.2f} {cz} 0 1 -"); lines.append(f"MESH Fire_Logs {cx} {gy(cx, cz):.2f} {cz} 0 1 -")
    for k, (a, rr) in enumerate(((20, 8.5), (95, 9.0), (165, 8.0), (240, 9.5), (310, 8.8))):
        x = cx + rr * math.cos(math.radians(a)); z = cz + rr * math.sin(math.radians(a)); i = k % 3
        yaw = (-a + 90) % 360                                       # doors face the fire
        y = min(gy(x + dx, z + dz) for dx in (-2, 0, 2) for dz in (-2, 0, 2)) - 0.05
        lines.append(f"MESH Tipi{i}_Cover {x:.2f} {y:.2f} {z:.2f} {yaw:.0f} 1 Tipi{i}_col")
        lines.append(f"MESH Tipi{i}_Poles {x:.2f} {y:.2f} {z:.2f} {yaw:.0f} 1 -")
    lines.append(f"MESH Rack {cx - 3:.2f} {gy(cx - 3, cz - 12):.2f} {cz - 12:.2f} 30 1 -")
    lines.append("KILL -40")
    lines.append("AREA 0 0 140")
    lines.append("RING 150")
    return lines

if __name__ == "__main__":
    V, T, cls, H = build()
    with open(os.path.join(OUT, "NativeLands.txt"), "w") as f: f.write("\n".join(place_txt(H)) + "\n")
    print("ok")
