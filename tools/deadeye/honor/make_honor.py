# Honor HUD textures from the user's own references: the high/low honor icons, the + and - marks, and the honor bar.
import sys, numpy as np, cv2
OUT = sys.argv[1]
def disc(img, cx, cy, r, size=256):
    x0, y0 = int(cx - r), int(cy - r); crop = img[max(0, y0):y0 + 2 * r, max(0, x0):x0 + 2 * r]
    pad = np.zeros((2 * r, 2 * r, 3), np.uint8); pad[max(0, -y0):max(0, -y0) + crop.shape[0], max(0, -x0):max(0, -x0) + crop.shape[1]] = crop
    a = np.zeros((2 * r, 2 * r), np.uint8); cv2.circle(a, (r, r), r - 3, 255, -1, cv2.LINE_AA)
    out = np.dstack([pad, a]); return cv2.resize(out, (size, size), interpolation=cv2.INTER_AREA)
hi = cv2.imread('ref_high.jpg'); lo = cv2.imread('ref_low.jpg')
# the circle in the high-honor picture: find it from the faint edge of the disc against the black
g = cv2.GaussianBlur(cv2.cvtColor(hi, cv2.COLOR_BGR2GRAY), (9, 9), 2)
c = cv2.HoughCircles(g, cv2.HOUGH_GRADIENT, 1.5, 500, param1=40, param2=30, minRadius=300, maxRadius=380)
cx, cy, r = 360, 650, 358                                   # the disc in the user's picture
cv2.imwrite(OUT + '/DE_Honor_High.png', disc(hi, int(cx), int(cy), int(r)))
cv2.imwrite(OUT + '/DE_Honor_Low.png', disc(lo, 375, 375, 375))
# + and -: the sheet's marks have a fake checkerboard baked in, so they're redrawn to match - a white + and a red -, each with a hard black shadow
def sign(name, plus, col):
    S = 512; im = np.zeros((S, S, 4), np.uint8); rng = np.random.default_rng(1)
    def bars(off, c):
        rects = [(64, 228, 448, 284)] + ([(228, 64, 284, 448)] if plus else [])
        for x0, y0, x1, y1 in rects:
            pts = np.array([[x0 + off, y0 + off], [x1 + off, y0 + off + 4], [x1 + off - 3, y1 + off], [x0 + off + 2, y1 + off - 3]], np.int32)
            cv2.fillPoly(im, [pts], c, cv2.LINE_AA)
    bars(18, (0, 0, 0, 255)); bars(0, col + (255,))
    rough = (rng.random((S, S)) * 40).astype(np.uint8); im[..., :3] = np.where(im[..., 3:] > 0, np.clip(im[..., :3].astype(np.int32) - rough[..., None], 0, 255), 0).astype(np.uint8)
    cv2.imwrite(OUT + '/' + name, cv2.resize(im, (128, 128), interpolation=cv2.INTER_AREA))
sign('DE_Honor_Plus.png', True, (235, 235, 235)); sign('DE_Honor_Minus.png', False, (52, 32, 170))
# the bar: a rough black brush stroke with the honor line inside it, red (low) through grey to white (high)
W, H = 1024, 96; rng = np.random.default_rng(3)
a = np.zeros((H, W), np.float32)
for i in range(70):                                       # bristles: many rough horizontal strokes
    y = rng.uniform(14, H - 14); th = rng.uniform(3, 9); x0 = rng.uniform(0, 30); x1 = W - rng.uniform(0, 40)
    cv2.line(a, (int(x0), int(y)), (int(x1), int(y + rng.uniform(-2, 2))), float(rng.uniform(0.6, 1)), int(th), cv2.LINE_AA)
edge = np.minimum(np.arange(W) / 40.0, (W - np.arange(W)) / 60.0).clip(0, 1)
a *= edge[None, :] * (0.8 + 0.2 * rng.random((H, W))); a = cv2.GaussianBlur(a, (3, 3), 0).clip(0, 1)
col = np.zeros((H, W, 3), np.float32) + 0.04
# the line
ly0, ly1, lx0, lx1 = H // 2 - 7, H // 2 + 7, 50, W - 60
t = (np.arange(lx0, lx1) - lx0) / (lx1 - lx0)
red, grey, white = np.array([0.10, 0.10, 0.85]), np.array([0.62, 0.62, 0.62]), np.array([0.95, 0.95, 0.95])   # BGR
line = np.where(t[:, None] < 0.5, red + (grey - red) * (t[:, None] / 0.5), grey + (white - grey) * ((t[:, None] - 0.5) / 0.5))
col[ly0:ly1, lx0:lx1] = line[None, :, :]; a[ly0:ly1, lx0:lx1] = 1
cv2.imwrite(OUT + '/DE_Honor_Bar.png', np.dstack([(col * 255).astype(np.uint8), (a * 255).astype(np.uint8)]))
