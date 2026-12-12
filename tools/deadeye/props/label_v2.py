# Snake Oil label v2 - tall portrait label in the style of 1880s patent-medicine labels (our own text and layout).
import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter
from make_textures_common import blotches
F = lambda n, s: ImageFont.truetype(n, s)
W, H = 640, 1280
paper = np.zeros((H, W, 3), np.float32); paper[:] = (0.89, 0.84, 0.70)
yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
edge = np.minimum(np.minimum(xx, W - 1 - xx), np.minimum(yy, H - 1 - yy))
dark = blotches(W, H, 60, 40, 200, 0.24, 1) + blotches(W, H, 25, 6, 18, 0.10, 4) + np.clip(1 - edge / 90, 0, 1) ** 1.6 * 0.42
paper *= 1 - dark[..., None] * np.array([0.55, 0.72, 1.0])
img = Image.fromarray((np.clip(paper, 0, 1) * 255).astype(np.uint8)); d = ImageDraw.Draw(img)
ink, red = (44, 30, 20), (120, 30, 20)
def C(y, t, f, col=ink, sx=1.0):
    b = d.textbbox((0, 0), t, font=f); w = b[2] - b[0]
    if sx != 1.0:                                   # horizontally condensed/stretched lettering, like wood type
        tmp = Image.new("L", (w + 8, b[3] - b[1] + 8), 0); ImageDraw.Draw(tmp).text((4 - b[0], 4 - b[1]), t, font=f, fill=255)
        tmp = tmp.resize((int(tmp.width * sx), tmp.height), Image.LANCZOS)
        img.paste(Image.new("RGB", tmp.size, col), (int((W - tmp.width) / 2), int(y)), tmp)
        return y + tmp.height
    d.text(((W - w) / 2 - b[0], y - b[1]), t, font=f, fill=col); return y + b[3] - b[1]
def rule(y, w=3, inset=60): d.line([inset, y, W - inset, y], fill=ink, width=w)
# double border with corner dots
d.rectangle([18, 18, W - 19, H - 19], outline=ink, width=7); d.rectangle([34, 34, W - 35, H - 35], outline=ink, width=2)
y = 70
y = C(y, "DR. HARLAN", F("Rye-Regular.ttf", 92), sx=0.86) + 4
y = C(y, "HOLLOWAY'S", F("Rye-Regular.ttf", 100), sx=0.8) + 26
y = C(y, "GUNSLINGER'S TONIC", F("OldStandard-Bold.ttf", 40)) + 14
y = C(y, "DRY CREEK, TERRITORY", F("OldStandard-Italic.ttf", 26)) + 22
# a black banner with reversed lettering
d.rectangle([62, y, W - 63, y + 64], fill=ink)
C(y + 9, "PURE FRONTIER REMEDY", F("OldStandard-Bold.ttf", 34), col=(232, 222, 196)); y += 64 + 34
y = C(y, "SNAKE OIL", F("Rye-Regular.ttf", 112), col=red, sx=0.78) + 10
y = C(y, "50¢", F("Rye-Regular.ttf", 60), col=red) + 22
y = C(y, "A potent draught for the", F("OldStandard-Italic.ttf", 32)) + 6
y = C(y, "steadying of the hand", F("OldStandard-Italic.ttf", 32)) + 20
rule(y); y += 20
for t in ("SHAKY HANDS, DIM EYES,", "SLOW DRAW, COLD NERVES"):
    y = C(y, t, F("OldStandard-Bold.ttf", 34)) + 10
y += 6; rule(y); y += 22
for t in ("FATIGUE, FRIGHT, POOR AIM,", "BUCKSHOT AGUE & THE", "BITES OF SERPENTS"):
    y = C(y, t, F("OldStandard-Bold.ttf", 38), sx=0.9) + 10
y += 8; rule(y, 2); y += 22
y = C(y, "QUICKENS THE TRIGGER FINGER", F("OldStandard-Bold.ttf", 30)) + 14
rule(y, 2); y += 22
y = C(y, "IMMEDIATE RELIEF", F("Rye-Regular.ttf", 54), sx=0.85) + 30
C(y, "EST. 1879  -  SOLD BY ALL DRUGGISTS", F("OldStandard-Italic.ttf", 24))
img = img.filter(ImageFilter.GaussianBlur(0.55))
a = np.asarray(img).astype(np.float32) / 255 * (1 - blotches(W, H, 16, 25, 90, 0.12, 3)[..., None])
Image.fromarray((np.clip(a, 0, 1) * 255).astype(np.uint8)).save("SnakeOil_Label.png")
print("label", H, "px tall; last line at", y)
