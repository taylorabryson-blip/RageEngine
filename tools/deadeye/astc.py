"""Deadeye texture packer: every picture in tools/deadeye/textures_src (and any picture still in mod/Deadeye/Textures) becomes
mod/Deadeye/Textures/<name>.astc - ASTC blocks with a full mip chain, the format the Quest's GPU reads directly.
Header: b"DEA1", width, height, block size, mip count, flags (1 = linear data such as normal maps). Then the mips, largest first,
rows bottom-up (Unity's order).  Usage: python astc.py [src_dir] [out_dir]
Block size by kind: 4x4 for anything with fine alpha edges (paint, icons, UI), 6x6 for photos (loading screens, map textures)."""
import os, sys, struct, numpy as np
from PIL import Image
import astc_encoder as A

SRC = sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(__file__), 'textures_src')
OUT = sys.argv[2] if len(sys.argv) > 2 else os.path.join(os.path.dirname(__file__), '..', '..', 'mod', 'Deadeye', 'Textures')
PHOTO = ('DE_Load_', 'Map_', 'Terrain_', 'Camp_', 'Thumb', 'DE_Gear_Native', 'DE_Gear_Duster', 'DE_Gear_Vest', 'DE_Gear_Belt', 'DE_Gear_WestBoots', 'DE_Gear_Bandolier', 'DE_Gear_Cotton')
ctxs = {}
def ctx(bs, linear):
    k = (bs, linear)
    if k not in ctxs:
        cfg = A.ASTCConfig(A.ASTCProfile.LDR if linear else A.ASTCProfile.LDR_SRGB, bs, bs, 1, A.ASTCQualityPreset.THOROUGH if bs <= 4 else A.ASTCQualityPreset.MEDIUM)
        ctxs[k] = A.ASTCContext(cfg)
    return ctxs[k]

def pack(path, out, bs=None, linear=None):
    name = os.path.basename(path)
    im = Image.open(path).convert('RGBA')
    linear = linear if linear is not None else ('_normal' in name.lower() or '_n.' in name.lower())
    bs = bs or (6 if name.startswith(PHOTO) else 4)
    w, h = im.size
    levels = []
    cur = im
    while True:
        arr = np.ascontiguousarray(np.asarray(cur)[::-1])                 # bottom row first
        img = A.ASTCImage(A.ASTCType.U8, cur.size[0], cur.size[1], 1, arr.tobytes())
        levels.append(ctx(bs, linear).compress(img, A.ASTCSwizzle.from_str('RGBA')))
        if cur.size == (1, 1): break
        nw, nh = max(1, cur.size[0] // 2), max(1, cur.size[1] // 2)
        cur = cur.resize((nw, nh), Image.LANCZOS) if not linear else cur.resize((nw, nh), Image.BOX)
    with open(out, 'wb') as f:
        f.write(b'DEA1' + struct.pack('<5i', w, h, bs, len(levels), 1 if linear else 0))
        for l in levels: f.write(l)
    return w, h, bs, len(levels), os.path.getsize(out)

if __name__ == '__main__':
    os.makedirs(OUT, exist_ok=True)
    srcs = []
    for d in (SRC, OUT):
        if os.path.isdir(d):
            for n in sorted(os.listdir(d)):
                if n.lower().endswith(('.png', '.jpg', '.jpeg')): srcs.append(os.path.join(d, n))
    tot = 0
    for p in srcs:
        o = os.path.join(OUT, os.path.splitext(os.path.basename(p))[0] + '.astc')
        if os.path.exists(o) and os.path.getmtime(o) >= os.path.getmtime(p): continue
        r = pack(p, o); tot += r[4]
        print(f'{os.path.basename(p)} -> {r}')
    print('done', len(srcs), 'pictures')
