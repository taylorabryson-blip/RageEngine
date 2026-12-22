# Rage Engine 0.93 - seamless organ tissue textures (band-limited noise is periodic, so they wrap on the cylindrical UVs)
import sys, os, numpy as np
from PIL import Image
OUT = sys.argv[1]; N = 512
rng = np.random.default_rng(93)
fx = np.fft.fftfreq(N)[:, None]; fy = np.fft.fftfreq(N)[None, :]; fr = np.sqrt(fx * fx + fy * fy)
def band(lo, hi, seed):
    r = np.random.default_rng(seed); w = r.standard_normal((N, N))
    F = np.fft.fft2(w) * ((fr >= lo / N) & (fr <= hi / N))
    n = np.real(np.fft.ifft2(F)); return (n - n.mean()) / (n.std() + 1e-9)
def fbm(seed, base=4, oct=5):
    return sum(band(base * 2 ** i, base * 2 ** (i + 1), seed + i) * 0.55 ** i for i in range(oct))
def veins(seed, f, width):
    n = band(f, f * 1.8, seed); r = 1 - np.clip(np.abs(n) / (width * 2.2), 0, 1); return r ** 2
def C(*c): return np.array(c, float) / 255
P = {   # base, dark, light, vein colour, vein freq, vein width, fat amount, lobule freq
 'Heart':      (C(128,26,30), C(70,10,14), C(170,60,58), C(60,20,60), 10, .10, .35, 0),
 'Lung':       (C(196,120,122), C(140,70,80), C(225,165,160), C(120,50,70), 14, .06, 0, 60),
 'Liver':      (C(96,24,20), C(55,10,10), C(135,45,35), C(50,10,12), 8, .05, 0, 90),
 'Stomach':    (C(205,140,125), C(160,90,85), C(230,180,160), C(150,50,60), 9, .07, .15, 0),
 'Spleen':     (C(110,30,50), C(60,12,28), C(150,60,80), C(70,20,50), 8, .05, 0, 70),
 'Pancreas':   (C(220,180,120), C(170,130,80), C(240,210,160), C(170,90,70), 12, .05, 0, 110),
 'Kidney':     (C(120,36,26), C(70,16,12), C(160,70,50), C(80,20,30), 9, .06, 0, 0),
 'Gallbladder':(C(70,110,40), C(35,70,25), C(120,150,70), C(40,70,50), 8, .05, 0, 0),
 'Bladder':    (C(215,170,140), C(170,120,100), C(235,200,175), C(170,70,80), 10, .07, .1, 0),
 'Intestine':  (C(215,140,130), C(170,90,90), C(235,175,160), C(150,40,60), 12, .08, .2, 0),
 'Colon':      (C(190,120,100), C(140,80,70), C(220,160,135), C(130,40,55), 10, .07, .25, 0),
 'Esophagus':  (C(185,95,90), C(130,55,55), C(215,135,125), C(110,35,45), 12, .06, 0, 0),
 'Trachea':    (C(215,190,170), C(160,130,115), C(235,220,200), C(170,90,90), 10, .05, 0, 0),
 'Aorta':      (C(200,150,140), C(150,90,90), C(225,185,170), C(150,60,70), 10, .05, .1, 0),
 'Brain':      (C(215,170,160), C(165,115,110), C(235,200,190), C(150,40,50), 9, .05, 0, 0),
 'Tongue':     (C(175,70,75), C(120,35,45), C(210,110,110), C(120,30,50), 14, .05, 0, 140),
 'Appendix':   (C(200,130,110), C(150,80,70), C(225,170,145), C(140,45,55), 10, .07, .2, 0),
 'Adrenal':    (C(210,150,60), C(160,100,30), C(235,190,100), C(150,70,40), 10, .05, 0, 90),
 'Thyroid':    (C(150,40,45), C(90,20,25), C(185,80,75), C(90,20,40), 10, .05, 0, 90),
 'Gut':        (C(215,140,130), C(170,90,90), C(235,175,160), C(150,40,60), 12, .08, .2, 0),
}
os.makedirs(OUT, exist_ok=True)
for i, (name, (base, dark, light, vc, vf, vw, fat, lob)) in enumerate(P.items()):
    s = 1000 * i
    t = fbm(s, 3, 6) * 0.5
    img = base[None, None, :] + np.clip(t, 0, None)[..., None] * (light - base) + np.clip(-t, 0, None)[..., None] * (base - dark) * -1
    if lob:
        l = band(lob, lob * 1.6, s + 50); lm = np.clip(l * 0.5, -1, 1)
        img += lm[..., None] * (light - dark) * 0.12
    v = np.maximum(veins(s + 70, vf, vw), 0.6 * veins(s + 90, vf * 2.2, vw * 0.8))
    img = img * (1 - 0.75 * v[..., None]) + vc[None, None, :] * 0.75 * v[..., None]
    if fat:
        fm = np.clip((fbm(s + 200, 2, 4) - 0.6) * 0.8, 0, 1) * fat * 1.6
        fm = fm * 0.7; img = img * (1 - fm[..., None]) + C(225, 190, 115)[None, None, :] * fm[..., None]
    wet = np.clip(band(30, 60, s + 300) - 1.6, 0, 1)                 # small wet highlights
    img += wet[..., None] * 0.18
    Image.fromarray((np.clip(img, 0, 1) * 255).astype(np.uint8)).save(os.path.join(OUT, 'RE_Organ_%s.png' % name))
print('ok', len(P))
