# Deadeye thumbnail in Red Dead 2's look: red and black, worn white lettering. Uses the user's pictures and icons.
import sys, numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter
M, FONTS, OUT = sys.argv[1:4]; T = M + '/Textures/'
SERIF = FONTS + '/PlayfairDisplaySC-Black.ttf'; COND = FONTS + '/BebasNeue-Regular.ttf'
rng = np.random.default_rng(7)

def worn(size, amount=0.22):
    """a worn-print mask: specks and scrapes, like Red Dead's lettering"""
    w, h = size; m = np.ones((h, w), np.float32)
    for sc, k in ((3, 0.5), (9, 0.35), (27, 0.25)):
        n = rng.random((h // sc + 2, w // sc + 2)).astype(np.float32)
        n = np.asarray(Image.fromarray((n * 255).astype(np.uint8)).resize((w, h), Image.BICUBIC), np.float32) / 255
        m -= k * np.clip(n - (1 - amount), 0, 1) / amount
    return Image.fromarray((np.clip(m, 0, 1) * 255).astype(np.uint8))

def lettering(im, xy, s, font, fill, track=0, worn_amt=0.22, shadow=(0, 0, 0, 170)):
    W, H = im.size; layer = Image.new('L', (W, H)); d = ImageDraw.Draw(layer); x, y = xy
    for ch in s:
        d.text((x, y), ch, font=font, fill=255); x += d.textlength(ch, font=font) + track
    a = Image.fromarray((np.asarray(layer, np.float32) * np.asarray(worn((W, H), worn_amt), np.float32) / 255).astype(np.uint8))
    sh = Image.new('RGBA', (W, H), shadow[:3] + (0,)); sh.putalpha(a.filter(ImageFilter.GaussianBlur(6)).point(lambda v: v * shadow[3] / 255))
    im.alpha_composite(sh, (4, 6))
    col = Image.new('RGBA', (W, H), fill + (0,)); col.putalpha(a); im.alpha_composite(col)
    return x

def meter(size, fill=0.7):
    seg = Image.open(T + 'DE_Core_Seg.png').convert('RGBA'); eye = Image.open(T + 'DE_Core_Eye.png').convert('RGBA')
    S = seg.size[0]; out = Image.new('RGBA', (S, S))
    for i in range(10):
        r = seg.rotate(-36 * i, resample=Image.BICUBIC)
        t = Image.new('RGBA', (S, S), ((250, 248, 242) if i < round(fill * 10) else (40, 6, 4)) + (0,)); t.putalpha(r.getchannel('A')); out.alpha_composite(t)
    out.alpha_composite(eye)
    return out.resize((size, size), Image.LANCZOS)

def scene(W, H, fig_x):
    p = Image.open(T + 'DE_Load_1.jpg').convert('RGB'); k = H / p.height; p = p.resize((int(p.width * k), H), Image.LANCZOS)
    bg = Image.new('RGB', (W, H), (178, 8, 6)); x0 = int(fig_x - p.width / 2); bg.paste(p, (x0, 0))
    # the picture's left edge melts into the same red
    a = np.clip((x0 + 260 - np.arange(W)) / 260, 0, 1)[None, :].repeat(H, 0)
    red = np.zeros((H, W, 3), np.float32) + np.array([178, 8, 6], np.float32)
    out = np.asarray(bg, np.float32) * (1 - a[..., None]) + red * a[..., None]
    # black ground at the bottom, like the posters
    g = np.clip((np.arange(H) - H * 0.78) / (H * 0.22), 0, 1)[:, None, None]
    out = out * (1 - 0.85 * g)
    return Image.fromarray(out.astype(np.uint8)).convert('RGBA')

W, H = 1280, 720
im = scene(W, H, 980)
im.alpha_composite(meter(118, 0.7), (76, 70))
lettering(im, (66, 170), 'DEADEYE', ImageFont.truetype(SERIF, 168), (250, 247, 240), track=4)
ImageDraw.Draw(im).rectangle([74, 392, 690, 398], fill=(12, 2, 2))
lettering(im, (74, 410), 'A RED DEAD RECREATION MOD', ImageFont.truetype(COND, 58), (16, 3, 2), track=5, worn_amt=0.15, shadow=(0, 0, 0, 0))
lettering(im, (76, 610), 'CUSTOM CRYSTAL HUNT  -  REAL DEADEYE PROGRESSION', ImageFont.truetype(COND, 36), (236, 226, 210), track=3, worn_amt=0.12)
im.convert('RGB').save(OUT + '/Deadeye_thumbnail.png')

sq = scene(512, 512, 405)
sq.alpha_composite(meter(96, 0.7), (30, 34))
lettering(sq, (22, 150), 'DEADEYE', ImageFont.truetype(SERIF, 64), (250, 247, 240), track=2)
lettering(sq, (30, 246), 'RED DEAD RECREATION', ImageFont.truetype(COND, 34), (16, 3, 2), track=3, worn_amt=0.15, shadow=(0, 0, 0, 0))
sq.convert('RGB').save(OUT + '/thumbnail.png')
