# The Deadeye core meter in the style of the user's reference icon: the eye-with-an-X centre (taken from the icon itself,
# cleaned up and enlarged) and one brushed ring segment (rotated in game, 10 round the eye).
import math, numpy as np, cv2, os
from PIL import Image
HERE = os.path.dirname(os.path.abspath(__file__)); OUT = os.path.join(HERE, "..", "..", "mod", "Deadeye", "Textures")
src = np.asarray(Image.open(os.path.join(HERE, "deadeye_icon_ref.jpg")).convert("L")).astype(np.float32) / 255
S = 512
big = cv2.resize(src, (S, S), interpolation=cv2.INTER_CUBIC)
yy, xx = np.mgrid[0:S, 0:S]; r = np.hypot(xx - S / 2, yy - S / 2) / (S / 2)
# --- centre: the eye. Inside the eye = everything enclosed by its white outline (the black X included)
white = ((big > 0.5) & (r < 0.66)).astype(np.uint8)
white = cv2.morphologyEx(white, cv2.MORPH_CLOSE, np.ones((5, 5), np.uint8))
outside = np.zeros((S + 2, S + 2), np.uint8); filled = white.copy() * 255
cv2.floodFill(filled, outside, (0, 0), 128)
inside = (filled != 128).astype(np.float32)
inside = cv2.GaussianBlur(inside, (0, 0), 1.2)
lum = np.clip((big - 0.15) / 0.7, 0, 1)
lum = cv2.GaussianBlur(lum, (0, 0), 0.8)
eye = np.dstack([lum, lum, lum, inside])
Image.fromarray((np.clip(eye, 0, 1) * 255).astype(np.uint8), "RGBA").save(os.path.join(OUT, "DE_Core_Eye.png"))
# --- one ring segment, centred at the top: 36 degrees a slot, a brushed (rough, uneven) edge like the icon
rng = np.random.RandomState(3)
ang = np.degrees(np.arctan2(xx - S / 2, -(yy - S / 2)))            # 0 = straight up, clockwise
half = 18 - 3.2                                                     # leaves a gap between segments
noise = cv2.GaussianBlur(rng.rand(S, S).astype(np.float32), (0, 0), 3) - 0.5
rough = noise * 0.06
inner, outer = 0.755 + rough, 0.95 + rough * 0.8
side = half + noise * 5
m = ((r > inner) & (r < outer) & (np.abs(ang) < side)).astype(np.float32)
m = cv2.GaussianBlur(m, (0, 0), 0.9)
streak = 0.82 + 0.18 * cv2.GaussianBlur(rng.rand(S, S).astype(np.float32), (0, 0), 1.5)   # dry-brush texture inside
seg = np.dstack([streak, streak, streak, m])
Image.fromarray((np.clip(seg, 0, 1) * 255).astype(np.uint8), "RGBA").save(os.path.join(OUT, "DE_Core_Seg.png"))
# preview: full meter, 7 of 10 lit
prev = np.zeros((S, S, 3), np.float32)
for k in range(10):
    M = cv2.getRotationMatrix2D((S / 2, S / 2), -36 * k - 18, 1.0)
    sk = cv2.warpAffine(seg, M, (S, S))
    v = 0.95 if k < 7 else (0.55 if k == 7 else 0.42)
    prev = prev * (1 - sk[..., 3:]) + sk[..., :3] * v * sk[..., 3:]
prev = prev * (1 - eye[..., 3:]) + eye[..., :3] * eye[..., 3:]
cv2.imwrite("/tmp/core_preview.png", (np.clip(prev, 0, 1) * 255).astype(np.uint8))
print("core icon textures ok")
