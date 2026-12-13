# Turn the renders into Deadeye organ textures: a soft glow around each organ, saved over mod/Deadeye/Textures/DE_Organ_*.png
import json, os, numpy as np, cv2
from PIL import Image
H = os.path.dirname(os.path.abspath(__file__)); OUT = os.path.join(H, "..", "..", "..", "mod", "Deadeye", "Textures")
sizes = json.load(open(os.path.join(H, "sizes.json"))); PAD = 0.1
final = {}
for name, (w, h) in sizes.items():
    im = np.array(Image.open(os.path.join(H, "renders", name + ".png")).convert("RGBA")).astype(np.float32) / 255
    ph, pw = int(im.shape[0] * PAD), int(im.shape[1] * PAD)
    big = np.zeros((im.shape[0] + 2 * ph, im.shape[1] + 2 * pw, 4), np.float32); big[ph:ph + im.shape[0], pw:pw + im.shape[1]] = im
    a = big[..., 3]; rgb = big[..., :3]
    glow = cv2.GaussianBlur(a, (0, 0), max(4, big.shape[1] / 40)) * 0.5
    out_a = np.maximum(a, glow)
    out_rgb = np.where(a[..., None] > 0.01, rgb / np.maximum(a[..., None], 1e-3), 1.0)            # glow is white, the organ keeps its shading
    out_rgb = np.clip(out_rgb * 1.15, 0, 1)
    img = (np.dstack([out_rgb, out_a]) * 255).astype(np.uint8)
    Image.fromarray(img, "RGBA").save(os.path.join(OUT, f"DE_Organ_{name}.png"))
    final[name] = [round(w * (1 + 2 * PAD), 3), round(h * (1 + 2 * PAD), 3)]
print(json.dumps(final))
