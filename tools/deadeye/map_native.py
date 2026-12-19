"""Deadeye - Native Lands, a map built from the user's own terrain scans and loaded by the mod at runtime (WestMap.cs), no Unity.
  the land   - the user's Canyonlands scan (real rock fins, slickrock, brush and a trail), about 220 m across
  around it  - the user's "free west landscape" (a desert of mesas cut by canyons), 400 x 400 m, to the horizon
  far away   - the user's mountain scan, four times around
Inputs: tools/deadeye/maps/*.npz (decimated in Blender by dec_export.py from the user's files; Blender world, Z up).
Outputs: mod/Deadeye/Maps/NativeLands/*.deg (Unity space: X right, Y up, Z forward, metres) and NativeLands.txt (where things go)."""
import os, struct, math, numpy as np
HERE = os.path.dirname(os.path.abspath(__file__)); SRC = os.path.join(HERE, 'maps'); OUT = os.path.join(HERE, '..', '..', 'mod', 'Deadeye', 'Maps', 'NativeLands')
os.makedirs(OUT, exist_ok=True)

def load(name, scale, centre=True):
    d = np.load(os.path.join(SRC, name + '.npz')); V = d['V'].astype(np.float64); P = d['P']; UV = d['UV']
    U = np.c_[V[:, 0], V[:, 2], -V[:, 1]] * scale                       # Blender Z-up -> Unity Y-up (a proper rotation: faces stay outward)
    return U, P, UV

def write(name, V, P, UV, albedo, rough=0.9):
    # corners -> unique (position, uv) vertices
    key = {}; vv = []; uu = []; idx = np.empty(len(P), np.int32)
    for i, (p, t) in enumerate(zip(P, map(tuple, np.round(UV, 5)))):
        k = (p, t)
        j = key.get(k)
        if j is None: j = key[k] = len(vv); vv.append(p); uu.append(t)
        idx[i] = j
    v = V[vv]; tri = idx.reshape(-1, 3)
    n = np.zeros_like(v); f = np.cross(v[tri[:, 1]] - v[tri[:, 0]], v[tri[:, 2]] - v[tri[:, 0]])
    for i in range(3): np.add.at(n, tri[:, i], f)
    n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9)
    def s(x): b = x.encode(); return struct.pack('<i', len(b)) + b
    with open(os.path.join(OUT, name + '.deg'), 'wb') as fh:
        fh.write(b'DEG1' + struct.pack('<2i', 0, 0) + s(albedo) + s('') + struct.pack('<2fi', rough, 0.0, 0))
        fh.write(struct.pack('<2i', len(v), len(tri)))
        fh.write(v.astype('<f4').tobytes()); fh.write(n.astype('<f4').tobytes()); fh.write(np.array(uu, '<f4').tobytes())
        fh.write((b'\0' * 4 + struct.pack('<4f', 1, 0, 0, 0)) * len(v)); fh.write(tri.astype('<i4').tobytes())
    up = (n[:, 1] > 0).mean()
    print(f'{name}: {len(v)} verts {len(tri)} tris, normals up {up:.2f}, bounds {v.min(0).round(1)} {v.max(0).round(1)}')
    return v, tri

# the land itself: the user's Canyonlands scan (real rock fins, slickrock, brush, a trail), ~220 m across
CS = 6.0
av, ap, auv = load('arches', CS); write('Canyon', av, ap, auv, 'Map_NativeArches.png', 0.9)
bv, bp, buv = load('arches_col', CS); cv_, ct_ = write('Canyon_col', bv, bp, buv, '', 1)
# around it, to the horizon: the user's desert landscape (mesas and canyons), its basin floor just under the scan's rim
LS = 40.0
tv, tp, tuv = load('terrain', LS); gvis, _ = write('Ground', tv, tp, tuv, 'Map_NativeGround.png', 0.95)
cv, cp, cuv = load('terrain_col', LS); gv, gt = write('Ground_col', cv, cp, cuv, '', 1)
r = np.hypot(gv[:, 0], gv[:, 2]); floor = np.percentile(gv[r < 300, 1], 20)
rim = np.percentile(cv_[np.hypot(cv_[:, 0], cv_[:, 2]) > 95, 1], 5)
ly = rim - 14.0 - np.percentile(gv[r < 170, 1], 99)          # the canyon stands like a mesa over the land around it
mv, mp, muv = load('mont', 160.0); write('Mountains', mv, mp, muv, 'Map_NativeMountains.png', 1.0)

# ---- where to stand: the flattest open ground in the canyon, near the middle
tri = ct_; cen = cv_[tri].mean(1); nrm = np.cross(cv_[tri[:, 1]] - cv_[tri[:, 0]], cv_[tri[:, 2]] - cv_[tri[:, 0]]); nrm /= np.linalg.norm(nrm, axis=1, keepdims=True)
def flat_score(x, z, rr=10):
    m = (np.abs(cen[:, 0] - x) < rr) & (np.abs(cen[:, 2] - z) < rr)
    if m.sum() < 20: return -9, 0
    return nrm[m, 1].mean() - 0.03 * np.std(cen[m, 1]), np.median(cen[m, 1])
best = None
for x in np.arange(-60, 61, 5):
    for z in np.arange(-60, 61, 5):
        sc, h = flat_score(x, z)
        sc -= 0.001 * math.hypot(x, z)
        if best is None or sc > best[0]: best = (sc, x, z, h)
_, sx, sz, sh = best
lines = ['# Native Lands - Deadeye runtime map (made by tools/deadeye/map_native.py)',
         f'START {sx:.2f} {sh + 0.3:.2f} {sz:.2f} {math.degrees(math.atan2(-sx, -sz)):.1f}',
         'MESH Canyon 0 0 0 0 1 Canyon_col',
         f'MESH Ground 0 {ly:.2f} 0 0 1 Ground_col']
for k in range(4):
    a = 30 + 90 * k + (k * 23 % 40)
    lines.append(f'MESH Mountains {math.sin(math.radians(a)) * 760:.1f} {floor + ly - 8:.1f} {math.cos(math.radians(a)) * 760:.1f} {a + 90:.1f} 1 -')
lines.append(f'KILL {min(gv[:, 1].min() + ly, cv_[:, 1].min()) - 30:.1f}')
lines.append('AREA 0 0 110')
lines.append('RING 96')
open(os.path.join(OUT, 'NativeLands.txt'), 'w').write('\n'.join(lines) + '\n')
print('\n'.join(lines))
