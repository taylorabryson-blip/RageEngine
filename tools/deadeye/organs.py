# Deadeye organ art: front-view anatomical silhouettes, white on transparent (the game tints them red / orange).
# Each organ: a translucent fill, a strong rim, inner anatomy lines, and a soft outer glow. -> mod/Deadeye/Textures/DE_Organ_*.png
import math, os, numpy as np, cairocffi as cairo, cv2
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "mod", "Deadeye", "Textures")
S = 512

def render(name, shape, details, fill=0.42, rim=7.0, line=3.2):
    layers = {}
    for key in ("fill", "rim", "detail"):
        surf = cairo.ImageSurface(cairo.FORMAT_A8, S, S); cx = cairo.Context(surf)
        cx.scale(S, S); cx.set_line_join(cairo.LINE_JOIN_ROUND); cx.set_line_cap(cairo.LINE_CAP_ROUND)
        cx.set_source_rgba(0, 0, 0, 1)
        if key == "fill": shape(cx); cx.fill()
        elif key == "rim": shape(cx); cx.set_line_width(rim / S); cx.stroke()
        else:
            cx.set_line_width(line / S); details(cx)
        surf.flush()
        a = np.frombuffer(surf.get_data(), np.uint8).reshape(S, surf.get_stride())[:, :S].astype(np.float32) / 255
        layers[key] = a
    inside = layers["fill"]
    # shading: brighter toward the middle, like a lit, rounded organ
    dist = cv2.distanceTransform((inside > 0.5).astype(np.uint8), cv2.DIST_L2, 5)
    shade = np.clip(dist / max(1.0, dist.max()), 0, 1) ** 0.6
    body = inside * (fill * (0.55 + 0.45 * shade))
    glow = cv2.GaussianBlur(np.maximum(layers["rim"], inside * 0.6), (0, 0), 14) * 0.55
    detail = layers["detail"] * inside
    a = np.clip(np.maximum.reduce([body, layers["rim"], detail * 0.95, glow]), 0, 1)
    img = np.dstack([np.full((S, S), 255, np.uint8)] * 3 + [(a * 255).astype(np.uint8)])
    cv2.imwrite(os.path.join(OUT, f"DE_Organ_{name}.png"), cv2.cvtColor(img, cv2.COLOR_RGBA2BGRA))

def P(cx, pts, close=True):
    """smooth closed curve through points (Catmull-Rom -> bezier)"""
    n = len(pts); cx.move_to(*pts[0])
    rng = range(n) if close else range(n - 1)
    for i in rng:
        p0, p1, p2, p3 = pts[(i - 1) % n], pts[i], pts[(i + 1) % n], pts[(i + 2) % n]
        if not close:
            p0 = pts[max(i - 1, 0)]; p3 = pts[min(i + 2, n - 1)]
        c1 = (p1[0] + (p2[0] - p0[0]) / 6, p1[1] + (p2[1] - p0[1]) / 6); c2 = (p2[0] - (p3[0] - p1[0]) / 6, p2[1] - (p3[1] - p1[1]) / 6)
        cx.curve_to(*c1, *c2, *p2)
    if close: cx.close_path()
def L(cx, pts): P(cx, pts, False); cx.stroke()

# ---- heart: apex down to the viewer's right, great vessels on top
def heart(cx):
    P(cx, [(0.36, 0.30), (0.52, 0.26), (0.68, 0.33), (0.80, 0.50), (0.76, 0.70), (0.64, 0.86), (0.56, 0.92), (0.40, 0.78), (0.24, 0.62), (0.20, 0.46), (0.26, 0.35)])
    P(cx, [(0.40, 0.31), (0.38, 0.16), (0.46, 0.07), (0.60, 0.07), (0.66, 0.14), (0.62, 0.20), (0.55, 0.15), (0.50, 0.18), (0.50, 0.30)])   # aortic arch
    P(cx, [(0.55, 0.30), (0.60, 0.20), (0.70, 0.18), (0.72, 0.24), (0.64, 0.30)])                                                          # pulmonary trunk
    P(cx, [(0.28, 0.36), (0.24, 0.16), (0.31, 0.14), (0.34, 0.33)])                                                                        # vena cava
def heart_d(cx):
    L(cx, [(0.56, 0.32), (0.52, 0.48), (0.53, 0.66), (0.58, 0.86)])              # interventricular groove
    L(cx, [(0.30, 0.44), (0.44, 0.50), (0.58, 0.47), (0.74, 0.52)])              # coronary groove
    L(cx, [(0.62, 0.52), (0.68, 0.64), (0.66, 0.76)]); L(cx, [(0.42, 0.56), (0.40, 0.68), (0.46, 0.78)])
render("Heart", heart, heart_d, fill=0.5)

# ---- lung (the patient's left, seen from the front: appears on the viewer's right); mirrored in game for the other side
def lung(cx):
    P(cx, [(0.40, 0.08), (0.52, 0.12), (0.64, 0.28), (0.74, 0.50), (0.80, 0.74), (0.78, 0.90), (0.60, 0.93), (0.42, 0.92), (0.30, 0.86),
           (0.34, 0.74), (0.26, 0.64), (0.30, 0.50), (0.34, 0.32), (0.35, 0.16)])
def lung_d(cx):
    L(cx, [(0.36, 0.36), (0.50, 0.52), (0.64, 0.68), (0.78, 0.82)])             # oblique fissure
    for b in ([(0.33, 0.56), (0.42, 0.58), (0.50, 0.64)], [(0.42, 0.58), (0.46, 0.50), (0.52, 0.44)], [(0.46, 0.64), (0.50, 0.74), (0.56, 0.82)],
              [(0.36, 0.56), (0.44, 0.70), (0.42, 0.84)], [(0.50, 0.64), (0.62, 0.62), (0.70, 0.60)]):
        L(cx, b)                                                                  # bronchial tree
render("Lung", lung, lung_d)

# ---- liver: big right lobe on the viewer's left, tapering left lobe
def liver(cx):
    P(cx, [(0.06, 0.40), (0.16, 0.24), (0.36, 0.18), (0.60, 0.22), (0.82, 0.30), (0.95, 0.36), (0.88, 0.44), (0.66, 0.54), (0.46, 0.66), (0.28, 0.76), (0.14, 0.74), (0.06, 0.60)])
def liver_d(cx):
    L(cx, [(0.54, 0.22), (0.52, 0.40), (0.50, 0.58)])                           # falciform ligament
    P(cx, [(0.36, 0.60), (0.40, 0.54), (0.46, 0.58), (0.42, 0.66)]); cx.stroke()  # gallbladder
    for b in ([(0.30, 0.40), (0.22, 0.46), (0.16, 0.56)], [(0.30, 0.40), (0.36, 0.30)], [(0.62, 0.38), (0.74, 0.38), (0.84, 0.38)]): L(cx, b)
render("Liver", liver, liver_d)

# ---- stomach: J shape
def stomach(cx):
    P(cx, [(0.30, 0.10), (0.42, 0.08), (0.52, 0.16), (0.66, 0.20), (0.82, 0.34), (0.86, 0.56), (0.76, 0.74), (0.56, 0.84), (0.34, 0.84),
           (0.18, 0.78), (0.14, 0.70), (0.30, 0.68), (0.48, 0.64), (0.56, 0.50), (0.48, 0.34), (0.36, 0.26)])
def stomach_d(cx):
    for k in range(4): L(cx, [(0.62 + k * 0.03, 0.30 + k * 0.04), (0.66 + k * 0.02, 0.52), (0.56 - k * 0.02, 0.72 - k * 0.01)])   # rugae
render("Stomach", stomach, stomach_d)

# ---- spleen
def spleen(cx):
    P(cx, [(0.30, 0.16), (0.52, 0.10), (0.72, 0.22), (0.80, 0.48), (0.72, 0.78), (0.50, 0.90), (0.34, 0.84), (0.42, 0.62), (0.36, 0.46), (0.40, 0.30)])
def spleen_d(cx): L(cx, [(0.46, 0.30), (0.52, 0.50), (0.48, 0.72)])
render("Spleen", spleen, spleen_d)

# ---- kidney with hilum and ureter
def kidney(cx):
    P(cx, [(0.50, 0.08), (0.70, 0.14), (0.80, 0.36), (0.80, 0.62), (0.68, 0.86), (0.50, 0.92), (0.38, 0.84), (0.36, 0.66), (0.44, 0.56), (0.44, 0.46), (0.36, 0.38), (0.36, 0.20)])
    P(cx, [(0.40, 0.52), (0.30, 0.56), (0.22, 0.74), (0.20, 0.97), (0.24, 0.97), (0.28, 0.76), (0.34, 0.62), (0.44, 0.56)])                # ureter
def kidney_d(cx):
    for y in (0.24, 0.40, 0.60, 0.76): L(cx, [(0.70, y), (0.58, y + 0.04), (0.48, 0.5)])                                                     # pyramids
render("Kidney", kidney, kidney_d)

# ---- guts: the colon frame round a pile of small-intestine coils
def guts(cx):
    P(cx, [(0.12, 0.22), (0.50, 0.14), (0.88, 0.22), (0.93, 0.56), (0.84, 0.86), (0.58, 0.93), (0.42, 0.93), (0.16, 0.86), (0.07, 0.56)])
def guts_d(cx):
    cx.set_line_width(4 / S)
    # colon: a fat tube with haustra (the pouch bulges) - drawn as its two walls with notches
    for off in (-0.035, 0.035):
        L(cx, [(0.20 + off, 0.86), (0.16 + off, 0.52), (0.22 + off * -1 if False else 0.22 + off, 0.30 + off), (0.50, 0.24 + off), (0.78 - off, 0.30 + off), (0.84 - off, 0.52), (0.80 - off, 0.86)])
    for y in (0.40, 0.52, 0.64, 0.76): L(cx, [(0.13, y), (0.20, y + 0.015)]); L(cx, [(0.80, y + 0.015), (0.87, y)])
    for x in (0.32, 0.42, 0.52, 0.62, 0.70): L(cx, [(x, 0.20), (x + 0.01, 0.27)])
    # small intestine: one long tube folded back and forth, drawn as a doubled line so it reads as a tube
    import random; r = random.Random(11)
    pts = []
    for row in range(5):
        y = 0.38 + row * 0.1
        xs = [0.30 + i * 0.05 for i in range(9)]
        if row % 2: xs = xs[::-1]
        for i, x in enumerate(xs): pts.append((x, y + (0.035 if i % 2 else -0.035) * (0.8 + 0.4 * r.random())))
    cx.set_line_width(13 / S); L(cx, pts)
    cx.set_operator(cairo.OPERATOR_CLEAR); cx.set_line_width(6 / S); L(cx, pts); cx.set_operator(cairo.OPERATOR_OVER)
render("Guts", guts, guts_d, fill=0.38)

# ---- brain, front view: two hemispheres with folds
def brain(cx):
    P(cx, [(0.50, 0.14), (0.68, 0.10), (0.86, 0.22), (0.94, 0.44), (0.90, 0.66), (0.76, 0.80), (0.60, 0.84), (0.50, 0.80), (0.40, 0.84),
           (0.24, 0.80), (0.10, 0.66), (0.06, 0.44), (0.14, 0.22), (0.32, 0.10)])
def brain_d(cx):
    cx.set_line_width(4 / S); L(cx, [(0.50, 0.14), (0.50, 0.50), (0.50, 0.80)])                                                            # the midline
    cx.set_line_width(2.6 / S)
    for sx in (-1, 1):
        for k in range(6):
            y = 0.22 + k * 0.1; x0 = 0.5 + sx * 0.06
            L(cx, [(x0, y), (0.5 + sx * 0.16, y - 0.04), (0.5 + sx * 0.26, y + 0.03), (0.5 + sx * 0.36, y - 0.02)])                            # gyri
render("Brain", brain, brain_d, fill=0.45)

# ---- eye: eyeball with iris and pupil
def eye(cx): cx.arc(0.5, 0.5, 0.42, 0, 2 * math.pi)
def eye_d(cx):
    cx.set_line_width(6 / S); cx.arc(0.5, 0.5, 0.2, 0, 2 * math.pi); cx.stroke()
    cx.arc(0.5, 0.5, 0.08, 0, 2 * math.pi); cx.fill()
render("Eye", eye, eye_d, fill=0.35)

# ---- throat: larynx and trachea rings
def throat(cx):
    P(cx, [(0.30, 0.04), (0.70, 0.04), (0.74, 0.24), (0.62, 0.36), (0.62, 0.96), (0.38, 0.96), (0.38, 0.36), (0.26, 0.24)])
def throat_d(cx):
    L(cx, [(0.38, 0.12), (0.50, 0.26), (0.62, 0.12)])                                                                                      # Adam's apple
    for k in range(7):
        y = 0.42 + k * 0.075; L(cx, [(0.40, y), (0.50, y + 0.02), (0.60, y)])
render("Throat", throat, throat_d)
print("organs drawn")
