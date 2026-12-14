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
# the bar: Red Dead's own brush stroke (honor_bg, from the Honor Icons pack), inked black, with the honor line inside it:
# red (low) through grey to white (high)
bg = cv2.imread('honor_bg.png', cv2.IMREAD_UNCHANGED).astype(np.float32) / 255
H, W = bg.shape[:2]
out = np.zeros((H, W, 4), np.float32); out[..., 3] = bg[..., 3] * 0.85; out[..., :3] = 0.03
lx0, lx1 = int(W * 0.05), int(W * 0.94); ly = H // 2; th = max(6, H // 9)
t = np.linspace(0, 1, lx1 - lx0)[None, :, None]
red, grey, white = np.array([0.12, 0.12, 0.86]), np.array([0.62, 0.62, 0.62]), np.array([0.96, 0.96, 0.96])   # BGR
col = np.where(t < 0.5, red + (grey - red) * (t / 0.5), grey + (white - grey) * ((t - 0.5) / 0.5))
out[ly - th // 2:ly + th // 2, lx0:lx1, :3] = col; out[ly - th // 2:ly + th // 2, lx0:lx1, 3] = 1
cv2.imwrite(OUT + '/DE_Honor_Bar.png', (out * 255).astype(np.uint8))

# deer & wolf (the Honor Icons pack): the figure on a black disc - the deer white for high honor, the wolf red for low
def animal(src, dst, col):
    fig = cv2.imread(src, cv2.IMREAD_UNCHANGED).astype(np.float32) / 255; s = 256
    fig = cv2.resize(fig, (int(s * 0.78), int(s * 0.78)), interpolation=cv2.INTER_CUBIC)
    disc = np.zeros((s, s, 4), np.float32); cv2.circle(disc, (s // 2, s // 2), s // 2 - 3, (0.05, 0.05, 0.05, 1), -1, cv2.LINE_AA)
    o = (s - fig.shape[0]) // 2; a = fig[..., 3:]; roi = disc[o:o + fig.shape[0], o:o + fig.shape[1]]
    tint = fig[..., :3] * (np.array(col, np.float32) / 255.0)[None, None, :]       # keep the pack's shading, in this color
    roi[..., :3] = roi[..., :3] * (1 - a) + tint * a
    cv2.imwrite(OUT + '/' + dst, (disc * 255).astype(np.uint8))
animal('honor_good.png', 'DE_Honor_Deer.png', (255, 255, 255))
animal('honor_bad.png', 'DE_Honor_Wolf.png', (60, 40, 190))                         # BGR: the low-honor red
