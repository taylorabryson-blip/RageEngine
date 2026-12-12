# Snake Oil label v3 - an 1880s letterpress patent-medicine label: few words, period type (IM Fell = 1600s-1800s English
# type, Ultra = a Clarendon wood type), an ornamental oval, honest aging. Our own text and layout.
import math, numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter
from make_textures_common import blotches
F = lambda n, s: ImageFont.truetype(n, s)
W, H = 640, 1280
yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
# ---- type layer (black on white), drawn first, then printed onto the paper with uneven ink
ink = Image.new("L", (W, H), 0); red = Image.new("L", (W, H), 0)
def text(layer, y, t, f, track=0, sx=1.0):
    d = ImageDraw.Draw(layer)
    ws = [d.textbbox((0, 0), ch, font=f) for ch in t]
    adv = [d.textlength(ch, font=f) + track for ch in t]
    total = sum(adv) - track
    b = d.textbbox((0, 0), t, font=f); h = b[3] - b[1]
    tmp = Image.new("L", (int(total) + 20, h + 20), 0); td = ImageDraw.Draw(tmp); x = 10
    for ch, a in zip(t, adv): td.text((x, 10 - b[1]), ch, font=f, fill=255); x += a
    if sx != 1.0: tmp = tmp.resize((int(tmp.width * sx), tmp.height), Image.LANCZOS)
    layer.paste(255, (int((W - tmp.width) / 2), int(y) - 10), tmp)
    return y + h
d = ImageDraw.Draw(ink)
# border: heavy outer rule, thin inner rule, little corner quarter-rounds
d.rectangle([22, 22, W - 23, H - 23], outline=255, width=8)
d.rectangle([38, 38, W - 39, H - 39], outline=255, width=2)
for cx, cy, a0 in [(38, 38, 0), (W - 39, 38, 90), (W - 39, H - 39, 180), (38, H - 39, 270)]:
    d.arc([cx - 16, cy - 16, cx + 16, cy + 16], a0, a0 + 90, fill=255, width=2)
def stars(y, n=3, gap=26, r=6):
    x0 = W / 2 - gap * (n - 1) / 2
    for k in range(n):
        cx = x0 + k * gap; pts = []
        for j in range(10):
            ang = -math.pi / 2 + j * math.pi / 5; rr = r if j % 2 == 0 else r * 0.42
            pts.append((cx + rr * math.cos(ang), y + rr * math.sin(ang)))
        d.polygon(pts, fill=255)
def rule(y, w=2, inset=96): d.line([inset, y, W - inset, y], fill=255, width=w)

y = 92
y = text(ink, y, "DR. HOLLOWAY'S", F("IMFeENsc28P.ttf", 46), track=6) + 20
y = text(ink, y, "Celebrated", F("IMFeENit28P.ttf", 54)) + 40
y = text(red, y, "SNAKE", F("Ultra-Regular.ttf", 118), sx=0.92) + 18
y = text(red, y, "OIL", F("Ultra-Regular.ttf", 150), sx=0.95) + 34
rule(y, 3); y += 26
y = text(ink, y, "LINIMENT", F("IMFeGPsc28P.ttf", 50), track=14) + 26
rule(y, 3); y += 52
# the oval medallion
cy = y + 140
d.ellipse([W / 2 - 230, cy - 140, W / 2 + 230, cy + 140], outline=255, width=5)
d.ellipse([W / 2 - 216, cy - 126, W / 2 + 216, cy + 126], outline=255, width=2)
stars(cy - 86)
text(ink, cy - 60, "For", F("IMFeENit28P.ttf", 46))
text(ink, cy - 6, "MAN & BEAST", F("IMFeENsc28P.ttf", 44), track=3)
stars(cy + 84)
y = cy + 140 + 70
y = text(ink, y, "Price, Fifty Cents", F("IMFeENit28P.ttf", 42)) + 30
rule(y, 2, 200); y += 30
text(ink, y, "DRY CREEK, TERR.", F("IMFeENsc28P.ttf", 30), track=8)

# ---- paper
paper = np.zeros((H, W, 3), np.float32); paper[:] = (0.87, 0.80, 0.63)
edge = np.minimum(np.minimum(xx, W - 1 - xx), np.minimum(yy, H - 1 - yy))
age = blotches(W, H, 60, 40, 220, 0.26, 1)
fox = blotches(W, H, 40, 4, 14, 0.22, 4)                         # little brown foxing spots
tide = np.clip(np.sin((xx * 0.7 + yy) / 90.0) * 0.5 + 0.5, 0, 1) ** 8 * blotches(W, H, 6, 120, 260, 1.0, 12) * 0.12   # an old water mark
dark = age + fox + tide + np.clip(1 - edge / 110, 0, 1) ** 1.5 * 0.48
paper *= 1 - dark[..., None] * np.array([0.5, 0.7, 1.0])
# ---- letterpress: ink lies unevenly (lighter where the press kissed lightly), a touch of spread
press = 0.78 + 0.22 * (1 - blotches(W, H, 30, 30, 120, 1.0, 21))
def lay(layer, col):
    m = np.asarray(layer.filter(ImageFilter.GaussianBlur(0.9))).astype(np.float32) / 255 * press
    return m[..., None], np.array(col, np.float32)
m1, c1 = lay(ink, (0.17, 0.11, 0.07)); m2, c2 = lay(red, (0.52, 0.10, 0.07))
out = paper * (1 - m1) + c1 * m1
out = out * (1 - m2) + c2 * m2
out *= 1 - blotches(W, H, 18, 30, 100, 0.10, 3)[..., None]        # grime over the print
Image.fromarray((np.clip(out, 0, 1) * 255).astype(np.uint8)).save("SnakeOil_Label.png")
print("bottom of type at", y)
