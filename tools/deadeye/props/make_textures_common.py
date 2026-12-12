# Deadeye props: the Snake Oil label, cigar wrapper and band, cork - painted here, smooth aging (no grain).
import math, random
from PIL import Image, ImageDraw, ImageFont, ImageFilter, ImageChops
import numpy as np
random.seed(7); np.random.seed(7)
F = lambda n, s: ImageFont.truetype(n, s)

def blotches(w, h, n, rmin, rmax, strength, seed):
    rs = np.random.RandomState(seed); m = np.zeros((h, w), np.float32)
    yy, xx = np.mgrid[0:h, 0:w]
    for _ in range(n):
        cx, cy, r = rs.uniform(0, w), rs.uniform(0, h), rs.uniform(rmin, rmax)
        m += np.exp(-((xx - cx) ** 2 + (yy - cy) ** 2) / (2 * r * r)) * rs.uniform(0.3, 1.0)
    m = m / max(1e-6, m.max()); return m * strength

