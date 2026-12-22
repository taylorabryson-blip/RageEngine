# Rage Engine 0.93 - real organs from BodyParts3D (DBCLS, CC BY 4.0; scans of a real adult male).
# Each organ's scan parts are merged, filled solid, and re-surfaced (marching cubes + Taubin smoothing)
# so it is one clean closed shell with the real anatomical shape, then written in the mod's frame:
#   x = his right, y = up, z = forward  (BodyParts3D: +X his left, -Y front, +Z up, millimetres)
# usage: python3 organs93.py <bp3d partof dir> <bp3d isa dir> <element list partof> <element list isa> <out dir>
import sys, os, math, subprocess, tempfile
import numpy as np
from scipy import ndimage
from skimage import measure

PART, ISA, ELP, ELI, OUT = sys.argv[1:6]
QDEC = sys.argv[6] if len(sys.argv) > 6 else 'qdec'
os.makedirs(OUT, exist_ok=True)

def elements(path):
    m = {}
    for l in open(path).read().splitlines()[1:]:
        c = l.split('\t')
        if len(c) >= 3: m.setdefault(c[1], []).append(c[2])
    return m
EP, EI = elements(ELP), elements(ELI)

# mod name -> (BodyParts3D names, voxels along the longest side, smoothing passes)
ORGANS = {
    'RE_Organ_Heart':       (['heart'], 96, 6, 2600),
    'RE_Organ_Lung':        (['upper lobe of right lung', 'middle lobe of lung', 'lower lobe of right lung'], 64, 8, 2000),
    'RE_Organ_LungL':       (['upper lobe of left lung', 'lower lobe of left lung'], 64, 8, 2000),
    'RE_Organ_Liver':       (['liver'], 64, 10, 2200),
    'RE_Organ_Stomach':     (['stomach'], 56, 10, 1600),
    'RE_Organ_Spleen':      (['spleen'], 44, 10, 900),
    'RE_Organ_Pancreas':    (['pancreas'], 56, 8, 1100),
    'RE_Organ_Kidney':      (['right kidney'], 44, 10, 1000),
    'RE_Organ_KidneyL':     (['left kidney'], 44, 10, 1000),
    'RE_Organ_Gallbladder': (['gallbladder'], 36, 8, 500),
    'RE_Organ_Bladder':     (['urinary bladder'], 40, 10, 800),
    'RE_Organ_Intestine':   (['small intestine'], 72, 6, 3200),
    'RE_Organ_Colon':       (['large intestine'], 72, 6, 2600),
    'RE_Organ_Esophagus':   (['esophagus'], 64, 6, 700),
    'RE_Organ_Trachea':     (['trachea'], 56, 6, 800),
    'RE_Organ_Aorta':       (['aorta'], 72, 6, 1200),
    'RE_Organ_Brain':       (['brain'], 64, 6, 3000),
    'RE_Organ_Tongue':      (['tongue'], 44, 8, 800),
    'RE_Organ_Appendix':    (['appendix'], 32, 6, 300),
    'RE_Organ_Adrenal':     (['right adrenal gland'], 28, 6, 300),
}

def load(names):
    V, F = [], []
    for n in names:
        ids = EP.get(n) or EI.get(n) or []
        for fid in ids:
            p = os.path.join(PART, fid + '.obj')
            if not os.path.exists(p): p = os.path.join(ISA, fid + '.obj')
            if not os.path.exists(p): continue
            base = sum(len(v) for v in V); vs = []; fs = []
            for l in open(p):
                if l.startswith('v '): vs.append([float(x) for x in l.split()[1:4]])
                elif l.startswith('f '):
                    idx = [int(t.split('/')[0]) - 1 for t in l.split()[1:]]
                    for k in range(1, len(idx) - 1): fs.append([idx[0], idx[k], idx[k + 1]])
            if vs and fs:
                V.append(np.array(vs)); F.append(np.array(fs) + base)
    if not V: return None, None
    return np.vstack(V), np.vstack(F)

WRAP = {'RE_Organ_Lung': 42.0, 'RE_Organ_LungL': 42.0}   # mm: the scan's lungs are only the airway tree - wrap tissue round it

def voxelize(V, F, N, wrap=0.0):
    lo, hi = V.min(0), V.max(0)
    h = (hi - lo).max() / N
    pad = 4
    org = lo - pad * h
    dims = np.ceil((hi - lo) / h).astype(int) + 2 * pad + 1
    occ = np.zeros(dims, bool)
    A, B, C = V[F[:, 0]], V[F[:, 1]], V[F[:, 2]]
    L = np.maximum(np.linalg.norm(B - A, axis=1), np.maximum(np.linalg.norm(C - A, axis=1), np.linalg.norm(C - B, axis=1)))
    steps = np.clip(np.ceil(L / (h * 0.4)).astype(int), 1, 64)
    for s in np.unique(steps):
        sel = steps == s
        a, b, c = A[sel], B[sel], C[sel]
        for i in range(s + 1):
            for j in range(s + 1 - i):
                u, v = i / s, j / s
                P = a + (b - a) * u + (c - a) * v
                q = np.floor((P - org) / h).astype(int)
                occ[q[:, 0], q[:, 1], q[:, 2]] = True
    if wrap > 0:
        r = max(1, int(round(wrap / h)))
        occ = np.pad(occ, r + 1)
        org = org - (r + 1) * h
        b = ndimage.generate_binary_structure(3, 1)
        occ = ndimage.binary_dilation(occ, b, iterations=r)
        occ = ndimage.binary_fill_holes(occ)
        occ = ndimage.binary_erosion(occ, b, iterations=int(r * 0.9))
    occ = ndimage.binary_closing(occ, iterations=2)
    occ = ndimage.binary_fill_holes(occ)
    # keep the main pieces only (stray bits of vessel are dropped)
    lab, n = ndimage.label(occ)
    if n > 1:
        sizes = ndimage.sum(occ, lab, range(1, n + 1))
        keep = [i + 1 for i, s in enumerate(sizes) if s >= 0.06 * sizes.max()]
        occ = np.isin(lab, keep)
    return occ, org, h

def taubin(V, F, it, lam=0.5, mu=-0.53):
    n = len(V)
    I = np.concatenate([F[:, 0], F[:, 1], F[:, 2], F[:, 1], F[:, 2], F[:, 0]])
    J = np.concatenate([F[:, 1], F[:, 2], F[:, 0], F[:, 0], F[:, 1], F[:, 2]])
    deg = np.bincount(I, minlength=n).astype(float); deg[deg == 0] = 1
    for _ in range(it):
        for k in (lam, mu):
            S = np.zeros_like(V)
            np.add.at(S, I, V[J])
            V = V + k * (S / deg[:, None] - V)
    return V

def signed_volume(V, F):
    a, b, c = V[F[:, 0]], V[F[:, 1]], V[F[:, 2]]
    return np.einsum('ij,ij->i', a, np.cross(b, c)).sum() / 6.0

def decimate(V, F, target):
    d = tempfile.mkdtemp()
    a, b = os.path.join(d, 'a.obj'), os.path.join(d, 'b.obj')
    with open(a, 'w') as f:
        f.write(''.join('v %.6f %.6f %.6f\n' % tuple(v) for v in V))
        f.write(''.join('f %d %d %d\n' % (x + 1, y + 1, z + 1) for x, y, z in F))
    subprocess.run([QDEC, a, b, str(target)], check=True, stderr=subprocess.DEVNULL)
    vs, fs = [], []
    for l in open(b):
        if l[0] == 'v': vs.append([float(x) for x in l.split()[1:]])
        elif l[0] == 'f': fs.append([int(x) - 1 for x in l.split()[1:]])
    return np.array(vs), np.array(fs)

summary = []
for name, (src, N, sm, tris) in ORGANS.items():
    V, F = load(src)
    if V is None: print('MISSING', name, src); continue
    occ, org, h = voxelize(V, F, N, WRAP.get(name, 0.0))
    field = ndimage.gaussian_filter(occ.astype(np.float32), 3.0 if name in WRAP else 0.8)
    mv, mf, _, _ = measure.marching_cubes(field, 0.5)
    mv = mv * h + org
    mv = taubin(mv, mf, sm)
    if signed_volume(mv, mf) < 0: mf = mf[:, ::-1]
    mv, mf = decimate(mv, mf, tris)
    c = (mv.min(0) + mv.max(0)) / 2
    p = (mv - c) / 1000.0
    U = np.stack([-p[:, 0], p[:, 2], -p[:, 1]], 1)           # his right, up, forward (a mirror: Unity is left-handed)
    d = U - U.mean(0)
    y0, y1 = U[:, 1].min(), U[:, 1].max()
    uv = np.stack([np.arctan2(d[:, 2], d[:, 0]) / (2 * math.pi) + 0.5, (U[:, 1] - y0) / max(1e-6, y1 - y0)], 1)
    lines = ['# %s - Rage Engine 0.93, real anatomy: BodyParts3D (c) DBCLS, CC BY 4.0 (%s)' % (name, ', '.join(src))]
    lines += ['v %.5f %.5f %.5f' % tuple(v) for v in U]
    lines += ['vt %.4f %.4f' % tuple(t) for t in uv]
    lines += ['f %d/%d %d/%d %d/%d' % (a + 1, a + 1, b + 1, b + 1, cc + 1, cc + 1) for a, b, cc in mf]
    open(os.path.join(OUT, name + '.obj'), 'w').write('\n'.join(lines) + '\n')
    ext = U.max(0) - U.min(0)
    summary.append((name, len(U), len(mf), ext))
    print('%-22s %6d verts %6d tris  size %.0f x %.0f x %.0f mm' % (name, len(U), len(mf), *(ext * 1000)))
