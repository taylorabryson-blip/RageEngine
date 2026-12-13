# Deadeye loading screen art: dusk desert backdrop, a tumbleweed, the title.  -> mod/Deadeye/Textures/DE_Load_*.png
import math, random, os, numpy as np, cairocffi as cairo, cv2
from PIL import Image, ImageDraw, ImageFont
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "mod", "Deadeye", "Textures")
rng = random.Random(5)
# ---------------- backdrop 2048x1024: sky gradient, sun, layered mesas, desert floor
W, H = 2048, 1024
y = np.linspace(0, 1, H)[:, None]
sky = np.zeros((H, W, 3), np.float32)
top, mid, hor = np.array([0.10, 0.07, 0.20]), np.array([0.55, 0.22, 0.20]), np.array([1.0, 0.62, 0.28])
t = np.clip(y / 0.62, 0, 1)
sky[:] = np.where(t < 0.55, top + (mid - top) * (t / 0.55), mid + (hor - mid) * ((t - 0.55) / 0.45))[:, None, :]
xx = np.arange(W)[None, :]
sun = np.exp(-(((xx - 1300) / 60.0) ** 2 + ((np.arange(H)[:, None] - 600) / 60.0) ** 2))
glow = np.exp(-(((xx - 1300) / 420.0) ** 2 + ((np.arange(H)[:, None] - 610) / 240.0) ** 2))
sky += sun[..., None] * np.array([1.0, 0.85, 0.55]) * 1.2 + glow[..., None] * np.array([0.45, 0.22, 0.08])
img = np.clip(sky, 0, 1)
surf = cairo.ImageSurface(cairo.FORMAT_ARGB32, W, H); cx = cairo.Context(surf)
def ridge(base, amp, col, seed, flat_tops=True):
    r = random.Random(seed); cx.move_to(0, H)
    x = 0; yv = base
    pts = []
    while x <= W:
        if flat_tops and r.random() < 0.18:                     # a mesa: steep side, flat top, steep side
            w = r.uniform(120, 300); h = r.uniform(amp * 0.6, amp)
            pts += [(x, base), (x + 30, base - h), (x + w - 30, base - h - r.uniform(-6, 6)), (x + w, base)]; x += w
        else:
            pts.append((x, base - r.uniform(0, amp * 0.25))); x += r.uniform(40, 90)
    cx.line_to(*pts[0])
    for p in pts: cx.line_to(*p)
    cx.line_to(W, H); cx.close_path(); cx.set_source_rgba(*col); cx.fill()
ridge(640, 170, (0.36, 0.16, 0.16, 1), 1)
ridge(700, 120, (0.24, 0.10, 0.10, 1), 2)
ridge(760, 60, (0.15, 0.07, 0.06, 1), 3, False)
cx.rectangle(0, 790, W, H); cx.set_source_rgba(0.20, 0.11, 0.07, 1); cx.fill()
# a few saguaros
def cactus(x, h, s):
    cx.set_source_rgba(0.08, 0.05, 0.04, 1); cx.set_line_cap(cairo.LINE_CAP_ROUND); cx.set_line_width(14 * s)
    cx.move_to(x, 800); cx.line_to(x, 800 - h); cx.stroke()
    cx.set_line_width(10 * s)
    cx.move_to(x, 800 - h * 0.45); cx.line_to(x - 28 * s, 800 - h * 0.45); cx.line_to(x - 28 * s, 800 - h * 0.75); cx.stroke()
    cx.move_to(x, 800 - h * 0.6); cx.line_to(x + 26 * s, 800 - h * 0.6); cx.line_to(x + 26 * s, 800 - h * 0.85); cx.stroke()
cactus(280, 190, 1.2); cactus(1720, 150, 1.0); cactus(980, 90, 0.6)
surf.flush()
a = np.frombuffer(surf.get_data(), np.uint8).reshape(H, W, 4).astype(np.float32) / 255
over = a[..., [2, 1, 0]]; al = a[..., 3:4]
img = img * (1 - al) + over * al
# floor: warm light falling off, a little haze over the hills
haze = np.exp(-((np.arange(H)[:, None] - 760) / 60.0) ** 2) * 0.25
img = img + haze[..., None] * np.array([1.0, 0.55, 0.25])
yy = np.arange(H)[:, None]
img = np.clip(img, 0, 1)
Image.fromarray((img * 255).astype(np.uint8)).save(os.path.join(OUT, "DE_Load_Backdrop.png"))

# ---------------- tumbleweed 512x512: a ball of tangled dry stems
S = 512
surf = cairo.ImageSurface(cairo.FORMAT_ARGB32, S, S); cx = cairo.Context(surf)
cx.translate(S / 2, S / 2); cx.set_line_cap(cairo.LINE_CAP_ROUND)
for i in range(420):
    r0 = rng.uniform(0, 200); a0 = rng.uniform(0, 2 * math.pi)
    x0, y0 = r0 * math.cos(a0), r0 * math.sin(a0)
    pts = [(x0, y0)]
    ang = rng.uniform(0, 2 * math.pi)
    for k in range(rng.randint(3, 7)):
        ang += rng.uniform(-1.2, 1.2); L = rng.uniform(18, 55)
        nx, ny = pts[-1][0] + L * math.cos(ang), pts[-1][1] + L * math.sin(ang)
        if math.hypot(nx, ny) > 220: ang += math.pi; continue
        pts.append((nx, ny))
    shade = rng.uniform(0.35, 0.7)
    cx.set_source_rgba(0.55 * shade + 0.2, 0.42 * shade + 0.14, 0.24 * shade + 0.07, rng.uniform(0.6, 1.0))
    cx.set_line_width(rng.uniform(1.5, 4.5))
    cx.move_to(*pts[0])
    for p in pts[1:]: cx.line_to(*p)
    cx.stroke()
surf.flush()
a = np.frombuffer(surf.get_data(), np.uint8).reshape(S, S, 4)
Image.fromarray(a[..., [2, 1, 0, 3]].copy(), "RGBA").save(os.path.join(OUT, "DE_Load_Tumbleweed.png"))

# ---------------- title 1024x256 (white text, tinted in game)
t = Image.new("RGBA", (1024, 256), (0, 0, 0, 0)); d = ImageDraw.Draw(t)
f = ImageFont.truetype("Rye-Regular.ttf", 120); b = d.textbbox((0, 0), "DEADEYE", font=f)
d.text(((1024 - (b[2] - b[0])) / 2 - b[0], 20 - b[1]), "DEADEYE", font=f, fill=(255, 255, 255, 255))
f2 = ImageFont.truetype("IMFeENit28P.ttf", 48); b = d.textbbox((0, 0), "riding into town...", font=f2)
d.text(((1024 - (b[2] - b[0])) / 2 - b[0], 180 - b[1]), "riding into town...", font=f2, fill=(255, 255, 255, 230))
t.save(os.path.join(OUT, "DE_Load_Title.png"))
print("loading art ok")
