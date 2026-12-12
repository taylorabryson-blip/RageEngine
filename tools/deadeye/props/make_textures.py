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

def centered(d, y, text, font, fill, W):
    b = d.textbbox((0, 0), text, font=font); d.text(((W - (b[2] - b[0])) / 2 - b[0], y), text, font=font, fill=fill)

# ---------------------------------------------------------------- Snake Oil label (wraps the front ~200 degrees)
W, H = 1024, 512
paper = np.zeros((H, W, 3), np.float32); paper[:] = (0.86, 0.79, 0.62)
age = blotches(W, H, 40, 30, 140, 0.16, 1)
edge = np.minimum.reduce([np.arange(W)[None, :].repeat(H, 0), (W - 1 - np.arange(W))[None, :].repeat(H, 0),
                          np.arange(H)[:, None].repeat(W, 1), (H - 1 - np.arange(H))[:, None].repeat(W, 1)]).astype(np.float32)
edge = np.clip(1 - edge / 60, 0, 1) ** 2 * 0.28
dark = age + edge
paper = paper * (1 - dark[..., None] * np.array([0.6, 0.75, 1.0]))
img = Image.fromarray((np.clip(paper, 0, 1) * 255).astype(np.uint8))
d = ImageDraw.Draw(img)
ink, red = (38, 24, 16), (128, 26, 18)
d.rectangle([22, 22, W - 23, H - 23], outline=ink, width=6)
d.rectangle([36, 36, W - 37, H - 37], outline=ink, width=2)
for cx, cy in [(36, 36), (W - 37, 36), (36, H - 37), (W - 37, H - 37)]: d.ellipse([cx - 9, cy - 9, cx + 9, cy + 9], fill=ink)
centered(d, 56, "DR. HARLAN'S  ORIGINAL", F("OldStandard-Bold.ttf", 38), ink, W)
d.line([180, 112, W - 180, 112], fill=ink, width=3)
centered(d, 120, "SNAKE OIL", F("Rye-Regular.ttf", 132), red, W)
d.line([180, 288, W - 180, 288], fill=ink, width=3)
centered(d, 296, "~ Deadeye Tonic & Liniment ~", F("OldStandard-Italic.ttf", 44), ink, W)
centered(d, 352, "STEADIES THE HAND  *  CLEARS THE EYE", F("OldStandard-Bold.ttf", 30), ink, W)
centered(d, 392, "Restores the Nerve of the Marksman", F("OldStandard-Italic.ttf", 30), ink, W)
centered(d, 438, "EST. 1879  -  DRY CREEK, TERR.", F("OldStandard-Bold.ttf", 24), ink, W)
# ink sits in the paper: soften very slightly, then age over it again
img = img.filter(ImageFilter.GaussianBlur(0.6))
a = np.asarray(img).astype(np.float32) / 255
a = a * (1 - blotches(W, H, 14, 20, 70, 0.08, 3)[..., None])
Image.fromarray((np.clip(a, 0, 1) * 255).astype(np.uint8)).save("SnakeOil_Label.png")

# ---------------------------------------------------------------- cork (top of the bottle)
N = 256
c = np.zeros((N, N, 3), np.float32); c[:] = (0.72, 0.55, 0.36)
pores = blotches(N, N, 260, 1.2, 3.5, 1.0, 5); c *= (1 - 0.35 * pores[..., None])
c *= (1 - blotches(N, N, 12, 30, 80, 0.12, 6)[..., None])
Image.fromarray((np.clip(c, 0, 1) * 255).astype(np.uint8)).save("Cork.png")

# ---------------------------------------------------------------- cigar wrapper: U around, V along (0 = mouth end, 1 = lit end)
W2, H2 = 512, 1024
yy, xx = np.mgrid[0:H2, 0:W2].astype(np.float32)
base = np.zeros((H2, W2, 3), np.float32); base[:] = (0.36, 0.22, 0.12)
spiral = (xx / W2 + yy / H2 * 1.6) % 1.0                                   # the wrapper leaf winds round
seam = np.exp(-((spiral - 0.5) ** 2) / (2 * 0.004)) * 0.35
veins = 0.5 + 0.5 * np.sin((xx / W2 * 2 * math.pi * 7) - (yy / H2) * 2 * math.pi * 11)
veins = (veins ** 18) * 0.12
tone = blotches(W2, H2, 30, 40, 160, 0.25, 9)
leaf = base * (1 - seam[..., None] - veins[..., None]) * (0.9 + tone[..., None] * np.array([1.0, 0.8, 0.6]))
# lit end: 8% ash (pale grey, cracked rings), then a scorched ember line
v = yy / H2
ash = (v > 0.92)[..., None]
ashcol = np.zeros_like(leaf); ashcol[:] = (0.62, 0.6, 0.57)
rings = (0.5 + 0.5 * np.sin(v * 2 * math.pi * 60)) * 0.12
ashcol = ashcol * (1 - rings[..., None]) * (0.92 + blotches(W2, H2, 30, 4, 12, 0.18, 11)[..., None] * -1 + 0.09)
burn = np.exp(-((v - 0.92) ** 2) / (2 * 0.0035 ** 2))[..., None]
leaf = np.where(ash, ashcol, leaf)
leaf = leaf * (1 - burn * 0.85) + burn * np.array([0.9, 0.25, 0.05]) * 0.6
Image.fromarray((np.clip(leaf, 0, 1) * 255).astype(np.uint8)).transpose(Image.FLIP_TOP_BOTTOM).save("Cigar_Leaf.png")   # v=0 (image bottom) = mouth end

# ---------------------------------------------------------------- cigar band: wraps all the way round
W3, H3 = 1024, 128
b = Image.new("RGB", (W3, H3), (122, 18, 20)); d = ImageDraw.Draw(b)
gold = (214, 172, 82)
for y in (8, 16, H3 - 17, H3 - 9): d.line([0, y, W3, y], fill=gold, width=3)
for x0 in (0, W3 // 2):
    d.ellipse([x0 + 40, 26, x0 + 116, 102], outline=gold, width=4)
    centered_x = x0 + 78
    t = "D"; f = F("Rye-Regular.ttf", 52); bb = d.textbbox((0, 0), t, font=f); d.text((centered_x - (bb[2] - bb[0]) / 2 - bb[0], 34), t, font=f, fill=gold)
    t = "DEADEYE  CIGARS"; f = F("OldStandard-Bold.ttf", 40); bb = d.textbbox((0, 0), t, font=f)
    d.text((x0 + 140, 64 - (bb[3] - bb[1]) / 2 - bb[1]), t, font=f, fill=gold)
b = b.filter(ImageFilter.GaussianBlur(0.5)); b.save("Cigar_Band.png")
print("textures ok")
