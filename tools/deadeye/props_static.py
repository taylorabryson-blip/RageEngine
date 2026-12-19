"""Static props for Deadeye's lands (no skinning): written in the same .deg format as the gear, with no rig bones, in Unity space
(X right, Y up, Z forward, metres, origin on the ground). Read by Dress.cs.
  Prop_SkullStake - the user's deer skull on a wooden stake (the Natives mark their land with them)"""
import os, math, struct, numpy as np
HERE = os.path.dirname(os.path.abspath(__file__)); SRC = os.path.join(HERE, 'gear', 'src'); OUT = os.path.join(HERE, '..', '..', 'mod', 'Deadeye', 'Props')
os.makedirs(OUT, exist_ok=True)

def read(path):
    V, VT, P, UV = [], [], [], []
    for l in open(path):
        if l.startswith('v '): V.append([float(x) for x in l.split()[1:4]])
        elif l.startswith('vt '): VT.append([float(x) for x in l.split()[1:3]])
        elif l.startswith('f '):
            ids = [w.split('/') for w in l.split()[1:]]
            for k in range(1, len(ids) - 1):
                for w in (ids[0], ids[k], ids[k + 1]): P.append(V[int(w[0]) - 1]); UV.append(VT[int(w[1]) - 1])
    return np.array(P, float), np.array(UV, float)

def write(name, P, UV, albedo, normal='', rough=0.8):
    # unique corners
    key = {}; v = []; uv = []; tri = []
    for p, t in zip(P, UV):
        k = (round(p[0], 5), round(p[1], 5), round(p[2], 5), round(t[0], 5), round(t[1], 5))
        if k not in key: key[k] = len(v); v.append(p); uv.append(t)
        tri.append(key[k])
    v = np.array(v); tri = np.array(tri).reshape(-1, 3)
    n = np.zeros_like(v); f = np.cross(v[tri[:, 1]] - v[tri[:, 0]], v[tri[:, 2]] - v[tri[:, 0]])
    for i in range(3): np.add.at(n, tri[:, i], f)
    n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9)
    def s(x): b = x.encode(); return struct.pack('<i', len(b)) + b
    with open(os.path.join(OUT, name + '.deg'), 'wb') as fh:
        fh.write(b'DEG1' + struct.pack('<i', 0) + struct.pack('<i', 0) + s(albedo) + s(normal) + struct.pack('<2fi', rough, 0.0, 0))
        fh.write(struct.pack('<2i', len(v), len(tri)))
        fh.write(v.astype('<f4').tobytes()); fh.write(n.astype('<f4').tobytes()); fh.write(np.array(uv).astype('<f4').tobytes())
        fh.write((b'\0' * 4 + struct.pack('<4f', 1, 0, 0, 0)) * len(v))
        fh.write(tri.astype('<i4').tobytes())
    print(name, len(v), 'verts', len(tri), 'tris')

# ---- deer skull on a stake
P, UV = read(os.path.join(SRC, 'deer_skull.obj'))
# raw: mm, Z up, snout -Y  ->  Unity: X right (= -raw x seen from the front... the skull is symmetric), Y up, Z forward = -raw y
P = np.c_[P[:, 0], P[:, 2], -P[:, 1]] * 0.001 * 1.1
P = P - [0, P[:, 1].min(), 0]
stake_h = 1.55
# the stake takes its look from a patch of the antler in the skull's own texture: weathered bone-brown, like old wood
_, _UV0 = read(os.path.join(SRC, 'deer_skull.obj')); _P0, _ = read(os.path.join(SRC, 'deer_skull.obj'))
ANT = _UV0[np.argmax(np.abs(_P0[:, 0]) * (_P0[:, 2] < 0))]
P = P + [0, stake_h - 0.03, -0.02]
# the stake: a tapered, slightly crooked pole with its texture from the pipe's wood
S, SUV = [], []
seg, rings = 7, 10
pts = []
for j in range(rings + 1):
    t = j / rings; y = -0.25 + (stake_h + 0.25) * t
    off = np.array([0.012 * math.sin(t * 5.1), 0, 0.01 * math.cos(t * 3.7)])
    r = 0.035 * (1 - 0.35 * t)
    pts.append([(np.array([math.cos(2 * math.pi * k / seg) * r, y, math.sin(2 * math.pi * k / seg) * r]) + off, (ANT[0] + (k / seg - 0.5) * 0.006, ANT[1] + (t - 0.5) * 0.02)) for k in range(seg + 1)])
for j in range(rings):
    for k in range(seg):
        a, b, c, d = pts[j][k], pts[j][k + 1], pts[j + 1][k], pts[j + 1][k + 1]
        for q in (a, c, b, b, c, d): S.append(q[0]); SUV.append(q[1])
write('Prop_SkullStake', np.vstack([P, np.array(S)]), np.vstack([UV * [1, 1], np.array(SUV)]), 'DE_Gear_DeerSkull.png')
