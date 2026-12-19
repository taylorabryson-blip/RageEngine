"""Bookmark symbols for the West's two places on the Crystal Hunt map: a feather for the Native lands, a lawman's star for the
Frontier. White on clear (the map tints them), 256 px, antialiased with cairo."""
import cairocffi as cairo, math, os
OUT = os.path.join(os.path.dirname(__file__), "textures_src")
S = 256
def save(name, draw):
    surf = cairo.ImageSurface(cairo.FORMAT_ARGB32, S, S); c = cairo.Context(surf)
    c.set_source_rgba(1, 1, 1, 1); draw(c); surf.write_to_png(os.path.join(OUT, name))
def feather(c):
    c.translate(S / 2, S / 2); c.rotate(math.radians(-35))
    c.scale(1.18, 1.18); L = 100; W = 34
    # vane: two curved halves with a few notches, quill below
    c.move_to(0, -L)
    c.curve_to(W * 1.2, -L * 0.55, W * 1.15, L * 0.25, 4, L * 0.62)
    c.line_to(-4, L * 0.62)
    c.curve_to(-W * 1.15, L * 0.25, -W * 1.2, -L * 0.55, 0, -L); c.close_path(); c.fill()
    c.set_operator(cairo.OPERATOR_CLEAR); c.set_line_width(5)
    for y, side in ((-25, 1), (12, -1), (40, 1)):
        c.move_to(side * 2, y); c.line_to(side * (W + 8), y - 22); c.stroke()
    c.set_line_width(3.5); c.move_to(0, -L + 12); c.line_to(0, L * 0.6); c.stroke()
    c.set_operator(cairo.OPERATOR_OVER); c.set_line_width(7); c.set_line_cap(cairo.LINE_CAP_ROUND)
    c.move_to(0, L * 0.6); c.line_to(0, L * 0.98); c.stroke()
def star(c):
    c.translate(S / 2, S / 2 + 4); R, r = 112, 50
    pts = []
    for i in range(12):
        a = math.radians(-90 + i * 30); rr = R if i % 2 == 0 else r
        pts.append((rr * math.cos(a), rr * math.sin(a)))
    c.move_to(*pts[0]); [c.line_to(*p) for p in pts[1:]]; c.close_path(); c.fill()
    for i in range(6):                                                        # ball tips
        a = math.radians(-90 + i * 60); c.arc(R * math.cos(a), R * math.sin(a), 13, 0, 2 * math.pi); c.fill()
    c.set_operator(cairo.OPERATOR_CLEAR); c.set_line_width(6); c.arc(0, 0, 34, 0, 2 * math.pi); c.stroke()
def hat(c):
    c.translate(S / 2, S / 2 + 18)
    # brim: a wide curved sweep, up at both ends
    c.move_to(-118, -22); c.curve_to(-96, 18, -40, 30, 0, 30); c.curve_to(40, 30, 96, 18, 118, -22)
    c.curve_to(92, 2, 50, 8, 0, 8); c.curve_to(-50, 8, -92, 2, -118, -22); c.close_path(); c.fill()
    # crown: tall, pinched at the top with a crease
    c.move_to(-52, 6); c.curve_to(-60, -40, -54, -82, -34, -96); c.curve_to(-16, -84, -8, -78, 0, -80)
    c.curve_to(8, -78, 16, -84, 34, -96); c.curve_to(54, -82, 60, -40, 52, 6); c.close_path(); c.fill()
    # hatband cut out of the crown
    c.set_operator(cairo.OPERATOR_CLEAR); c.set_line_width(9); c.move_to(-55, -12); c.curve_to(-20, -4, 20, -4, 55, -12); c.stroke()
save("DE_MapNatives.png", feather); save("DE_MapFrontier.png", hat)
print("ok")
