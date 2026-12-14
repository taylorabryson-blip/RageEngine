# A clean, straight-on shotgun shell in the colours of the user's photo (their shells are photographed at an angle, so cutting
# one out came out skewed): red hull with a folded crimp on top, brass head with a rim at the bottom, lit like the .45 rounds.
import numpy as np, cv2, sys
def shell(h=640):
    w = int(h * 0.36); img = np.zeros((h, w + 20, 4), np.float32); W = img.shape[1]
    xs = (np.arange(W) - W / 2) / (w / 2)                                      # -1..1 across the hull
    nrm = np.sqrt(np.clip(1 - xs ** 2, 0, 1))                                   # round surface
    light = 0.35 + 0.65 * np.clip(nrm * 0.8 + xs * -0.35, 0, 1)                # light from the upper left
    spec = np.exp(-((xs + 0.45) / 0.12) ** 2) * 0.9                             # a sharp highlight
    hull_red = np.array([46, 44, 175], np.float32) / 255                       # BGR, the photo's red, lit
    brass = np.array([95, 170, 222], np.float32) / 255
    head_top = int(h * 0.70); rim_top = int(h * 0.955)
    for y in range(h):
        wide = 1.07 if y >= rim_top else 1.0                                    # the rim stands out a little
        inside = np.abs(xs) <= wide
        if y < head_top:
            col = hull_red[None, :] * light[:, None] + spec[:, None] * 0.35
            t = y / (h * 0.06)
            if t < 1: inside = inside & (np.abs(xs) <= 0.55 + 0.45 * np.sqrt(t))   # rounded crimp
        else:
            col = brass[None, :] * light[:, None] + spec[:, None] * 0.85
            if y in (head_top, head_top + 1, rim_top, rim_top + 1): col = col * 0.55   # edges of the head and rim
        img[y, inside, :3] = col[inside]; img[y, inside, 3] = 1
    # the crimp's folds on top
    for k in range(-2, 3):
        x = int(W / 2 + k * w * 0.16); cv2.line(img, (x, 2), (int(W / 2 + k * w * 0.05), int(h * 0.05)), (0.08, 0.06, 0.25, 1), 2, cv2.LINE_AA)
    img = cv2.GaussianBlur(img, (3, 3), 0)
    return (np.clip(img, 0, 1) * 255).astype(np.uint8)
if __name__ == '__main__':
    cv2.imwrite(sys.argv[1], shell())
