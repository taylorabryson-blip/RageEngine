# Deadeye's mod.io thumbnail and gallery card, made from the user's own pictures and icons.
import sys
from PIL import Image, ImageDraw, ImageFont, ImageFilter, ImageEnhance
M = sys.argv[1]; FONTS = sys.argv[2]; OUT = sys.argv[3]
T = M + '/Textures/'
RYE = FONTS + '/Rye-Regular.ttf'; SANS = '/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf'
CREAM = (246, 236, 214); RED = (150, 18, 10)

def meter(size, fill=0.7):
    """the Deadeye core: the user's eye + X in a ring of 10 brushed segments"""
    seg = Image.open(T + 'DE_Core_Seg.png').convert('RGBA'); eye = Image.open(T + 'DE_Core_Eye.png').convert('RGBA')
    S = seg.size[0]; out = Image.new('RGBA', (S, S))
    for i in range(10):
        r = seg.rotate(-36 * i, resample=Image.BICUBIC)
        col = (247, 245, 237) if i < round(fill * 10) else (92, 92, 92)
        tint = Image.new('RGBA', (S, S), col + (0,)); tint.putalpha(r.getchannel('A'))
        out.alpha_composite(tint)
    tint = Image.new('RGBA', (S, S), (247, 245, 237, 0)); tint.putalpha(eye.getchannel('A'))
    out.alpha_composite(eye)
    return out.resize((size, size), Image.LANCZOS)

def text(d, xy, s, font, fill=CREAM, shadow=6):
    x, y = xy
    for k in range(shadow, 0, -1): d.text((x + k, y + k), s, font=font, fill=(20, 6, 4))
    d.text((x, y), s, font=font, fill=fill)

def background(W, H, pic, figure_x):
    bg = Image.new('RGB', (W, H), RED)
    p = Image.open(T + pic).convert('RGB'); k = H / p.height; p = p.resize((int(p.width * k), H), Image.LANCZOS)
    x0 = int(figure_x - p.width / 2)
    bg.paste(p, (x0, 0))
    # fade the picture's left edge into deep red, and darken the left for the words
    grad = Image.new('L', (W, H)); gd = ImageDraw.Draw(grad)
    for x in range(W):
        a = max(0.0, min(1.0, (x0 + 300 - x) / 300))
        gd.line([(x, 0), (x, H)], fill=int(255 * a))
    deep = Image.new('RGB', (W, H), (70, 8, 4))
    bg = Image.composite(deep, bg, grad)
    shade = Image.new('L', (W, H)); sd = ImageDraw.Draw(shade)
    for x in range(W): sd.line([(x, 0), (x, H)], fill=int(170 * max(0, 1 - x / (W * 0.62))))
    bg = Image.composite(Image.new('RGB', (W, H), (12, 3, 2)), bg, shade)
    # vignette
    v = Image.new('L', (W, H), 0); ImageDraw.Draw(v).ellipse([-W * 0.25, -H * 0.3, W * 1.25, H * 1.3], fill=255)
    v = v.filter(ImageFilter.GaussianBlur(120))
    return Image.composite(bg, Image.new('RGB', (W, H), (8, 2, 1)), v).convert('RGBA')

# ---------------------------------------------------------------- thumbnail 1280x720
W, H = 1280, 720
im = background(W, H, 'DE_Load_1.jpg', 960)
d = ImageDraw.Draw(im)
cyl = Image.open(T + 'DE_Cylinder.png').convert('RGBA')
# the cylinder, big and faint behind the title
im.alpha_composite(cyl.resize((150, 150), Image.LANCZOS), (W - 640, H - 190))
im.alpha_composite(meter(170, 0.7), (60, 62))
text(d, (250, 70), 'DEADEYE', ImageFont.truetype(RYE, 128), shadow=7)
text(d, (256, 222), 'RED DEAD STYLE  ·  BLADE & SORCERY: NOMAD', ImageFont.truetype(SANS, 25), fill=(240, 176, 96), shadow=3)
f = ImageFont.truetype(SANS, 31); y = 312
for line in ['Mark the vital spots', 'One pull, every mark', 'Real Red Dead sounds', 'Its own crystal & skill tree']:
    c = cyl.resize((34, 34), Image.LANCZOS); im.alpha_composite(c, (70, y + 2))
    text(d, (122, y), line, f, shadow=3); y += 62
d.rectangle([66, H - 86, 66 + 360, H - 82], fill=(240, 176, 96))
text(d, (66, H - 70), 'Quest 2 / Nomad  ·  by Rage Engine', ImageFont.truetype(SANS, 22), fill=(225, 214, 196), shadow=2)
im.convert('RGB').save(OUT + '/Deadeye_thumbnail.png')
# the in-game mod list wants a square: the core and the title over Marston
sq = background(512, 512, 'DE_Load_1.jpg', 330)
sd = ImageDraw.Draw(sq)
sq.alpha_composite(meter(150, 0.7), (24, 24))
text(sd, (24, 190), 'DEADEYE', ImageFont.truetype(RYE, 66), shadow=5)
text(sd, (28, 272), 'RED DEAD STYLE', ImageFont.truetype(SANS, 20), fill=(240, 176, 96), shadow=2)
sq.convert('RGB').save(OUT + '/thumbnail.png')

# ---------------------------------------------------------------- gallery card: how to use it
im = background(W, H, 'DE_Load_3.jpg', 1420)
d = ImageDraw.Draw(im)
text(d, (60, 44), 'HOW TO USE DEADEYE', ImageFont.truetype(RYE, 62), shadow=5)
steps = [('1', 'Slow-mo', 'Enter Deadeye. The world turns amber, enemies glow.'),
         ('2', 'Mark', 'Point at a spot and press the spell button.'),
         ('3', 'Shoot', 'One trigger pull fans every mark - as many rounds as your gun holds.'),
         ('4', 'Watch the core', 'The ring drains with every shot. Mastery makes it last.')]
y = 150; fb = ImageFont.truetype(SANS, 32); fs = ImageFont.truetype('/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf', 24)
for n, head, body in steps:
    d.ellipse([60, y, 120, y + 60], fill=(150, 18, 10), outline=CREAM, width=3)
    tw = d.textlength(n, font=fb); d.text((90 - tw / 2, y + 10), n, font=fb, fill=CREAM)
    text(d, (142, y - 2), head, fb, shadow=3)
    text(d, (142, y + 40), body, fs, fill=(228, 218, 200), shadow=2)
    y += 118
im.alpha_composite(meter(130, 0.4), (W - 170, 24))
text(d, (60, H - 62), 'Crystal Hunt: pick the Deadeye kit.   Settings: Mod Options > Deadeye.', ImageFont.truetype(SANS, 22), fill=(240, 176, 96), shadow=2)
im.convert('RGB').save(OUT + '/Deadeye_how_to.png')
