# Count Your Rounds icons: the user's revolver cylinder with its chambers loaded (brass cartridge heads) or spent (dark),
# and a matching double-barrel breech for shotguns, after the user's photo of a broken-open shotgun.
import sys, numpy as np, cv2
OUT = sys.argv[1]; S = 512
def shell(img, cx, cy, r):
    """a cartridge head seen end-on: brass rim, darker inner ring, nickel primer"""
    cv2.circle(img, (cx, cy), r, (40, 120, 175, 255), -1, cv2.LINE_AA)               # brass (BGR)
    cv2.circle(img, (cx, cy), int(r * 0.86), (70, 165, 215, 255), -1, cv2.LINE_AA)
    cv2.circle(img, (cx, cy), int(r * 0.80), (60, 140, 195, 255), 2, cv2.LINE_AA)    # the rim's edge
    cv2.circle(img, (cx, cy), int(r * 0.34), (190, 195, 200, 255), -1, cv2.LINE_AA)  # primer
    cv2.circle(img, (cx, cy), int(r * 0.34), (90, 95, 100, 255), 2, cv2.LINE_AA)
    cv2.circle(img, (cx - int(r * 0.08), cy - int(r * 0.1)), int(r * 0.12), (235, 238, 240, 255), -1, cv2.LINE_AA)   # shine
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
base = np.dstack([ref, np.where(ff == 128, 0, 255).astype(np.uint8)])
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
    cv2.imwrite(f'{OUT}/DE_Rounds_Revolver_{k}.png', cv2.resize(sq, (S, S), interpolation=cv2.INTER_AREA))
# ---- shotgun: two barrels side by side in the same black-and-white style, a shell in each loaded one
for k in range(3):
    img = np.zeros((S, S, 4), np.uint8)
    cv2.ellipse(img, (S // 2, S // 2), (int(S * 0.46), int(S * 0.27)), 0, 0, 360, (12, 12, 12, 255), -1, cv2.LINE_AA)   # the breech face
    for i, x in enumerate((int(S * 0.29), int(S * 0.71))):
        cv2.circle(img, (x, S // 2), int(S * 0.2), (245, 245, 245, 255), int(S * 0.012), cv2.LINE_AA)                   # the white ring, like the cylinder's
        (shell if i < k else spent)(img, x, S // 2, int(S * 0.165))
    cv2.circle(img, (S // 2, int(S * 0.29)), int(S * 0.03), (200, 200, 200, 255), -1, cv2.LINE_AA)                     # the top lever pin
    cv2.imwrite(f'{OUT}/DE_Rounds_Shotgun_{k}.png', img)
print('chambers', len(chambers), 'radius', rad)
