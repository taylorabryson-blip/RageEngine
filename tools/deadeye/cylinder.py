# Draws the loading screen's revolver cylinder (DE_Cylinder.png): a six-shot cylinder seen end-on, fluted, in worn gunmetal.
import cairocffi as cairo, math, sys
S = 512; c = S / 2
surf = cairo.ImageSurface(cairo.FORMAT_ARGB32, S, S); g = cairo.Context(surf)
R = 0.46 * S                       # cylinder radius
def outline():
    # the round cylinder with six flutes cut between the chambers
    g.new_path()
    g.arc(c, c, R, 0, 2 * math.pi)
    for i in range(6):
        a = (i + 0.5) * math.pi / 3 - math.pi / 2
        g.new_sub_path(); g.arc(c + math.cos(a) * R * 1.07, c + math.sin(a) * R * 1.07, R * 0.2, 0, 2 * math.pi)
    g.set_fill_rule(cairo.FILL_RULE_EVEN_ODD)
# body: steel, lit from the upper left
grad = cairo.RadialGradient(c - R * 0.35, c - R * 0.4, R * 0.1, c, c, R * 1.05)
grad.add_color_stop_rgb(0, 0.86, 0.85, 0.82); grad.add_color_stop_rgb(0.55, 0.56, 0.55, 0.53); grad.add_color_stop_rgb(1, 0.24, 0.23, 0.22)
g.push_group()
g.arc(c, c, R, 0, 2 * math.pi); g.set_source(grad); g.fill()
# chambers: dark bores with a brass cartridge rim in each
for i in range(6):
    a = i * math.pi / 3 - math.pi / 2; x, y = c + math.cos(a) * R * 0.6, c + math.sin(a) * R * 0.6
    g.arc(x, y, R * 0.215, 0, 2 * math.pi); g.set_source_rgb(0.08, 0.075, 0.07); g.fill()
    b = cairo.RadialGradient(x - R * 0.05, y - R * 0.06, R * 0.02, x, y, R * 0.17)
    b.add_color_stop_rgb(0, 0.98, 0.86, 0.55); b.add_color_stop_rgb(0.7, 0.72, 0.52, 0.22); b.add_color_stop_rgb(1, 0.42, 0.28, 0.1)
    g.arc(x, y, R * 0.17, 0, 2 * math.pi); g.set_source(b); g.fill()
    g.arc(x, y, R * 0.06, 0, 2 * math.pi); g.set_source_rgb(0.55, 0.5, 0.45); g.fill()       # primer
    g.arc(x, y, R * 0.215, 0, 2 * math.pi); g.set_source_rgba(0, 0, 0, 0.6); g.set_line_width(R * 0.02); g.stroke()
# centre pin and ratchet
g.arc(c, c, R * 0.15, 0, 2 * math.pi); g.set_source_rgb(0.2, 0.19, 0.18); g.fill()
g.arc(c, c, R * 0.07, 0, 2 * math.pi); g.set_source_rgb(0.7, 0.69, 0.66); g.fill()
# rim edge
g.arc(c, c, R - R * 0.012, 0, 2 * math.pi); g.set_source_rgba(0, 0, 0, 0.55); g.set_line_width(R * 0.025); g.stroke()
# flutes: cut away, each with a dark edge
for i in range(6):
    a = (i + 0.5) * math.pi / 3 - math.pi / 2
    x, y = c + math.cos(a) * R * 1.07, c + math.sin(a) * R * 1.07
    g.set_operator(cairo.OPERATOR_OVER); g.arc(x, y, R * 0.2 + R * 0.025, 0, 2 * math.pi); g.set_source_rgba(0.1, 0.1, 0.1, 0.8); g.fill()
    g.set_operator(cairo.OPERATOR_CLEAR); g.arc(x, y, R * 0.2, 0, 2 * math.pi); g.fill()
g.set_operator(cairo.OPERATOR_OVER)
g.save(); g.set_source_rgba(0, 0, 0, 1); g.set_operator(cairo.OPERATOR_DEST_IN); g.arc(c, c, R, 0, 2 * math.pi); g.fill(); g.restore()
g.pop_group_to_source(); g.paint()
surf.write_to_png(sys.argv[1])
