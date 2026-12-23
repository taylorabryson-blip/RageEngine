# Rage Engine 0.94 - the inside of a man: dark wet muscle with fibre, fat flecks and membrane sheen (seamless).
import sys, numpy as np
from PIL import Image
N = 512
fx = np.fft.fftfreq(N)[:, None]; fy = np.fft.fftfreq(N)[None, :]
def band(lo, hi, seed, ax=1.0, ay=1.0):
    r = np.random.default_rng(seed); w = r.standard_normal((N, N))
    f = np.sqrt((fx * ax) ** 2 + (fy * ay) ** 2)
    n = np.real(np.fft.ifft2(np.fft.fft2(w) * ((f >= lo / N) & (f <= hi / N)))); return (n - n.mean()) / (n.std() + 1e-9)
fib = band(40, 90, 1, ax=0.12, ay=1.0)                  # long fibres
fib2 = band(90, 180, 2, ax=0.15, ay=1.0)
blob = band(3, 10, 3) * 0.6 + band(10, 24, 4) * 0.4
fat = np.clip((band(4, 10, 5) - 2.0) * 1.5, 0, 1)
wet = np.clip(band(24, 50, 6) - 1.7, 0, 1)
base = np.array([0.42, 0.06, 0.06]); dark = np.array([0.18, 0.02, 0.03]); light = np.array([0.62, 0.16, 0.14])
t = blob * 0.35 + fib * 0.55 + fib2 * 0.3
img = base + np.clip(t, 0, None)[..., None] * (light - base) + np.clip(-t, 0, None)[..., None] * (dark - base)
img = img * (1 - fat[..., None] * 0.7) + np.array([0.75, 0.6, 0.35]) * fat[..., None] * 0.5
img += wet[..., None] * 0.25
Image.fromarray((np.clip(img, 0, 1) * 255).astype(np.uint8)).save(sys.argv[1])
