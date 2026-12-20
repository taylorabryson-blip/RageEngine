"""Deadeye's cigar: a hand-rolled cigar (14 cm, 17 mm) - rounded head, red-and-gold paper band, cut foot with grey ash and an
ember. Brown wrapper from a real leather photo texture (Poly Haven, CC0), darkened and warmed to tobacco leaf. Static Deadeye mesh
(Unity: Y up; the cigar lies along Z) + atlas DE_Cigar.png."""
import os, struct, math, numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageEnhance
HERE = os.path.dirname(os.path.abspath(__file__)); ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
S = 1024
leaf = Image.open(os.path.join(HERE, "textures_src", "Camp_Hide.png")).convert("RGB") if False else Image.open("/tmp/ph2/tex/brown_leather_diff_2k.jpg").convert("RGB")
leaf = leaf.resize((S // 2, S)); a = np.asarray(leaf).astype(np.float32) * np.array([0.62, 0.45, 0.30]) / 0.5
a = np.clip(a * 0.55, 0, 255)
# faint spiral wrapper seams
yy, xx = np.mgrid[0:S, 0:S // 2]; seam = ((yy * 0.35 + xx * 1.0) % 96) < 3; a[seam] *= 0.72
atlas = Image.new("RGB", (S, S)); atlas.paste(Image.fromarray(a.astype(np.uint8)), (0, 0))
band = Image.new("RGB", (S // 2, S // 2), (150, 22, 20)); d = ImageDraw.Draw(band)
d.rectangle([0, 0, S // 2, 40], fill=(196, 160, 70)); d.rectangle([0, S // 2 - 40, S // 2, S // 2], fill=(196, 160, 70))
f = ImageFont.truetype(os.path.join(HERE, "props", "OldStandard-Bold.ttf"), 64)
for k, t in enumerate(("LA FLOR", "DE ORO")):
    w = d.textlength(t, font=f); d.text(((S // 2 - w) / 2, 120 + k * 90), t, font=f, fill=(230, 196, 92))
atlas.paste(band, (S // 2, 0))
rng = np.random.default_rng(3); ash = (np.full((S // 2, S // 2, 3), 118.0) * (0.75 + 0.4 * rng.random((S // 2, S // 2, 1)))).astype(np.uint8)
ash[:, :, :][np.arange(S // 2) > S // 2 - 70] = np.array([190, 70, 30], np.uint8)   # the ember along one edge of the ash swatch
atlas.paste(Image.fromarray(ash), (S // 2, S // 2))
atlas.save(os.path.join(HERE, "textures_src", "DE_Cigar.png"))

L, R = 0.14, 0.0085; SEG = 20
P, U, T = [], [], []
def ring(z, r, u_v):
    base = len(P)
    for j in range(SEG + 1):
        t = 2 * math.pi * j / SEG; P.append((math.cos(t) * r, math.sin(t) * r, z)); U.append(u_v(j / SEG))
    return base
def strip(b0, b1):
    for j in range(SEG):
        T.append((b0 + j, b1 + j, b0 + j + 1)); T.append((b0 + j + 1, b1 + j, b1 + j + 1))
# body (wrapper) from the foot (z=0) to the head (z=L), the band near the head, a rounded cap
prof = [(0.006, 1.0), (0.03, 1.0), (0.095, 1.0), (0.104, 1.0), (0.118, 1.0), (0.128, 0.97), (0.134, 0.85), (0.138, 0.6), (0.14, 0.0)]
prev = ring(0.006, R, lambda s: (s * 0.5, 0.0))
for z, k in prof[1:]:
    inband = 0.104 <= z <= 0.118
    cur = ring(z, R * k + (0.0004 if inband else 0), (lambda zz: (lambda s: (0.5 + s * 0.5, 1.0 - (zz - 0.104) / 0.014 * 0.5)))(z) if inband else (lambda zz: (lambda s: (s * 0.5, zz / L)))(z))
    strip(prev, cur); prev = cur
# ash at the foot: a short grey cylinder + an ember cap
a0 = ring(0.006, R * 0.98, lambda s: (0.5 + s * 0.5, 0.45)); a1 = ring(-0.008, R * 0.93, lambda s: (0.5 + s * 0.5, 0.03)); strip(a1, a0)
c = len(P); P.append((0, 0, -0.009)); U.append((0.98, 0.02))
for j in range(SEG): T.append((c, a1 + j, a1 + j + 1))
P = np.array(P, np.float32); U = np.array(U, np.float32); T = np.array(T, np.int32)
# outward winding (Unity front = cross product side)
cen = np.zeros(3)
for i, t in enumerate(T):
    f_ = np.cross(P[t[1]] - P[t[0]], P[t[2]] - P[t[0]]); tc = P[t].mean(0); out = tc - np.array([0, 0, tc[2]])
    if np.linalg.norm(out) < 1e-6: out = tc - np.array([0, 0, 0.07])
    if np.dot(f_, out) < 0: T[i] = t[[0, 2, 1]]
N = np.zeros_like(P); fn = np.cross(P[T[:, 1]] - P[T[:, 0]], P[T[:, 2]] - P[T[:, 0]])
for k in range(3): np.add.at(N, T[:, k], fn)
N /= np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-9)
P[:, 2] -= 0.065                                                               # centred on the middle
def s_(x): b = x.encode(); return struct.pack("<i", len(b)) + b
with open(os.path.join(ROOT, "mod", "Deadeye", "Props", "Prop_Cigar.deg"), "wb") as fh:
    fh.write(b"DEG1" + struct.pack("<2i", 0, 0) + s_("DE_Cigar.png") + s_("") + struct.pack("<2fi", 0.8, 0.0, 0))
    fh.write(struct.pack("<2i", len(P), len(T))); fh.write(P.tobytes()); fh.write(N.astype("<f4").tobytes()); fh.write(U.tobytes())
    fh.write((b"\0" * 4 + struct.pack("<4f", 1, 0, 0, 0)) * len(P)); fh.write(T.astype("<i4").tobytes())
print("cigar", len(P), len(T))
