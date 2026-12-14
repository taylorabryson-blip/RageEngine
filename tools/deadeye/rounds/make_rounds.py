# Count Your Rounds icons: the user's revolver cylinder with its chambers loaded (brass cartridge heads) or spent (dark),
# and a matching double-barrel breech for shotguns, after the user's photo of a broken-open shotgun.
import sys, numpy as np, cv2
OUT = sys.argv[1]; S = 512
# the user's own cartridges: the end of the .45 (FEDERAL 45 AUTO) and of a shotgun shell, straightened from their photos into circles
def head_from(photo, center, axes, angle, R=128):
    src = cv2.imread(photo); out = np.zeros((2 * R, 2 * R, 4), np.uint8)
    yy, xx = np.mgrid[0:2 * R, 0:2 * R].astype(np.float32); u, v = (xx - R) / R, (yy - R) / R
    t = np.deg2rad(angle); a, b = axes[0] / 2, axes[1] / 2
    mx = center[0] + np.cos(t) * u * a - np.sin(t) * v * b; my = center[1] + np.sin(t) * u * a + np.cos(t) * v * b
    out[..., :3] = cv2.remap(src, mx.astype(np.float32), my.astype(np.float32), cv2.INTER_CUBIC)
    m = np.zeros((2 * R, 2 * R), np.uint8); cv2.circle(m, (R, R), R - 2, 255, -1, cv2.LINE_AA); out[..., 3] = m
    return out
HEAD_45 = head_from('bullets_ref.jpg', (317, 360), (72, 96), 28)
HEAD_SHELL = head_from('shells_ref.jpg', (64, 322), (100, 112), -25)
def paste(img, src, cx, cy, r):
    s_ = cv2.resize(src, (2 * r, 2 * r), interpolation=cv2.INTER_AREA).astype(np.float32); a_ = s_[..., 3:] / 255
    roi = img[cy - r:cy + r, cx - r:cx + r].astype(np.float32); roi[..., :3] = roi[..., :3] * (1 - a_) + s_[..., :3] * a_
    roi[..., 3:] = np.maximum(roi[..., 3:], s_[..., 3:]); img[cy - r:cy + r, cx - r:cx + r] = roi.astype(np.uint8)
def shell(img, cx, cy, r, head=None):
    paste(img, HEAD_45 if head is None else head, cx, cy, r)
def spent(img, cx, cy, r):
    cv2.circle(img, (cx, cy), r, (18, 18, 18, 255), -1, cv2.LINE_AA)
    cv2.circle(img, (cx, cy), int(r * 0.7), (6, 6, 6, 255), -1, cv2.LINE_AA)

# ---- revolver: the user's cylinder, transparent outside, white parts kept
ref = cv2.imread('cylinder_ref.jpg'); g = cv2.cvtColor(ref, cv2.COLOR_BGR2GRAY); h, w = g.shape
white = (g > 128).astype(np.uint8)
ff = white.copy() * 255; mask = np.zeros((h + 2, w + 2), np.uint8)
for p in [(0, 0), (w - 1, 0), (0, h - 1), (w - 1, h - 1)]: cv2.floodFill(ff, mask, p, 128)
inside_white = ((ff == 255)).astype(np.uint8)
n, lab, st, cen = cv2.connectedComponentsWithStats(inside_white)
blobs = sorted([(st[i, cv2.CC_STAT_AREA], cen[i]) for i in range(1, n)], key=lambda x: -x[0])[:7]
chambers = sorted([c for a, c in blobs[:6]], key=lambda c: (round(c[1] / 60), c[0]))
area = blobs[0][0]; rad = int(np.sqrt(area / np.pi) * 0.98)
solid = np.zeros_like(inside_white, bool)                                      # the solid white holes (chambers, centre): see-through, no white dots
for i in range(1, n):
    if st[i, cv2.CC_STAT_AREA] / (st[i, cv2.CC_STAT_WIDTH] * st[i, cv2.CC_STAT_HEIGHT]) > 0.6 and st[i, cv2.CC_STAT_AREA] > 2000: solid |= lab == i
base = np.dstack([ref, np.where((ff == 128) | solid, 0, 255).astype(np.uint8)])
# order the chambers clockwise from the top, the way a cylinder turns
cx0, cy0 = np.mean([c[0] for c in chambers]), np.mean([c[1] for c in chambers])
chambers = sorted(chambers, key=lambda c: (np.arctan2(c[0] - cx0, -(c[1] - cy0)) + 0.2 + 2 * np.pi) % (2 * np.pi))
for k in range(7):
    img = base.copy()
    for i, (x, y) in enumerate(chambers):
        (shell if i < k else spent)(img, int(x), int(y), rad)
    ys, xs = np.where(img[..., 3] > 0); y0, y1, x0, x1 = ys.min(), ys.max(), xs.min(), xs.max(); s = max(y1 - y0, x1 - x0) + 10
    sq = np.zeros((s, s, 4), np.uint8); cy, cx = (y0 + y1) // 2, (x0 + x1) // 2
    sub = img[max(0, cy - s // 2):cy - s // 2 + s, max(0, cx - s // 2):cx - s // 2 + s]; sq[:sub.shape[0], :sub.shape[1]] = sub
    pass   # (cylinder picture: not used - the user chose a row of rounds)
# ---- shotgun: two barrels side by side in the same black-and-white style, a shell in each loaded one
for k in range(3):
    img = np.zeros((S, S, 4), np.uint8)
    cv2.ellipse(img, (S // 2, S // 2), (int(S * 0.46), int(S * 0.27)), 0, 0, 360, (12, 12, 12, 255), -1, cv2.LINE_AA)   # the breech face
    for i, x in enumerate((int(S * 0.29), int(S * 0.71))):
        cv2.circle(img, (x, S // 2), int(S * 0.2), (245, 245, 245, 255), int(S * 0.012), cv2.LINE_AA)                   # the white ring, like the cylinder's
        (lambda im, a_, b_, c_: shell(im, a_, b_, c_, HEAD_SHELL)) (img, x, S // 2, int(S * 0.165)) if i < k else spent(img, x, S // 2, int(S * 0.165))
    cv2.circle(img, (S // 2, int(S * 0.29)), int(S * 0.03), (200, 200, 200, 255), -1, cv2.LINE_AA)                     # the top lever pin
    pass   # (breech picture: not used - the user chose their red shells)
print('chambers', len(chambers), 'radius', rad)

# other guns: a row of the user's .45 rounds, side on (white background taken out), one per round left
ph = cv2.imread('bullets_ref.jpg'); g = cv2.cvtColor(ph, cv2.COLOR_BGR2GRAY)
a = np.clip((248 - g.astype(np.float32)) * 12, 0, 255).astype(np.uint8)
n_, lab, st, cen = cv2.connectedComponentsWithStats((a > 40).astype(np.uint8))
# the upper round: the big piece whose centre is highest (if both rounds touch, cut at the gap between them)
top = min(range(1, n_), key=lambda i: cen[i][1] if st[i, cv2.CC_STAT_AREA] > 3000 else 1e9)
poly = np.zeros_like(a); cv2.fillPoly(poly, [np.array([(108, 36), (182, 34), (332, 100), (392, 148), (392, 200), (352, 218), (292, 206), (204, 182), (150, 162), (108, 140), (102, 90)], np.int32)], 255)
m = np.where(poly > 0, a, 0).astype(np.uint8)                                   # the upper round, traced by hand (the two touch)
cnt = max(cv2.findContours((m > 40).astype(np.uint8), cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_NONE)[0], key=cv2.contourArea)
# solid, not see-through: the round's whole outline filled in (bright highlights used to come out translucent),
# pulled in a little to drop the photo's pale edge, with a soft 1-pixel edge only
m = np.zeros_like(m); cv2.drawContours(m, [cnt], -1, 255, cv2.FILLED)
m = cv2.erode(m, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (7, 7)))
(cx_, cy_), (rw, rh), ang = cv2.minAreaRect(cnt)
if rw > rh: ang += 90                                                            # stand it up: long axis vertical
R = cv2.getRotationMatrix2D((cx_, cy_), ang, 1.0)
rgba_ = cv2.warpAffine(np.dstack([ph, m]), R, (ph.shape[1], ph.shape[0]), flags=cv2.INTER_CUBIC, borderValue=(255, 255, 255, 0))
rgba_[..., 3] = np.where(rgba_[..., 3] > 127, 255, 0).astype(np.uint8)        # fully solid inside
# the pale, washed-out strip along the round's edge (white backdrop showing through): any pale, colourless pixel
# joined to the outside is cut away, so only the metal is left
hsv = cv2.cvtColor(rgba_[..., :3], cv2.COLOR_BGR2HSV)
pale = ((hsv[..., 1] < 70) & (hsv[..., 2] > 150)) | (rgba_[..., 3] == 0)
n2, lab2 = cv2.connectedComponents(pale.astype(np.uint8))
outside = set(np.unique(np.concatenate([lab2[0], lab2[-1], lab2[:, 0], lab2[:, -1]]))) - {0}
cut = np.isin(lab2, list(outside))
rgba_[..., 3][cut] = 0
rgba_[..., 3] = cv2.morphologyEx(rgba_[..., 3], cv2.MORPH_OPEN, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (5, 5)))
rgba_[..., 3] = cv2.erode(rgba_[..., 3], np.ones((3, 3), np.uint8))
rgba_[..., 3] = cv2.GaussianBlur(rgba_[..., 3], (3, 3), 0)                       # 1-pixel soft edge
ys, xs = np.where(rgba_[..., 3] > 40); one = rgba_[ys.min():ys.max() + 1, xs.min():xs.max() + 1]
# nose up: the copper bullet end is redder than the brass case
q = one.shape[0] // 5
red = lambda part: float((part[..., 2].astype(int) - part[..., 1].astype(int))[part[..., 3] > 100].mean())
if red(one[-q:]) > red(one[:q]): one = cv2.rotate(one, cv2.ROTATE_180)
bh = 160; one = cv2.resize(one, (int(one.shape[1] * bh / one.shape[0]), bh), interpolation=cv2.INTER_AREA)
for k in range(13):
    W_ = max(1, k) * (one.shape[1] + 10); strip = np.zeros((bh, W_, 4), np.uint8)
    for i in range(k): strip[:, i * (one.shape[1] + 10):i * (one.shape[1] + 10) + one.shape[1]] = one
    cv2.imwrite(f'{OUT}/DE_Rounds_Bullets_{k}.png', strip)
print('rows ok')

# shotguns: a row of red shells (shell_render.py: straight-on, in the colours of the user's shell photo)
import shell_render
sh = shell_render.shell()
sh = cv2.resize(sh, (int(sh.shape[1] * bh / sh.shape[0]), bh), interpolation=cv2.INTER_AREA)
for k in range(1, 9):
    W_ = k * (sh.shape[1] + 10); strip = np.zeros((bh, W_, 4), np.uint8)
    for i in range(k): strip[:, i * (sh.shape[1] + 10):i * (sh.shape[1] + 10) + sh.shape[1]] = sh
    cv2.imwrite(f'{OUT}/DE_Rounds_Shells_{k}.png', strip)
print('shells ok')
