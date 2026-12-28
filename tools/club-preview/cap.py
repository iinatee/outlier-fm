"""Writes plugin/Outlier/art/cap.png: the sign for games in a manager's best eleven (ManagerDraw.Icons), a cap as internationals
are awarded, white on nothing: crown in panels, button, small peak, tassel. 60 x 48 points, about twice what it fills on
the owner's screen (19 x 15.2 units at 1.52), so its half-size step is drawn there. python3 tools/club-preview/cap.py"""
import os
from PIL import Image, ImageDraw
W, H, S = 60, 48, 16
k = W * S / 20                                       # drawn on a grid of 20 x 16


def curve(a, b, c, d, n=24):
    return [tuple(a[i]*(1-t)**3 + 3*b[i]*(1-t)**2*t + 3*c[i]*(1-t)*t*t + d[i]*t**3 for i in (0, 1)) for t in (j / n for j in range(n + 1))]


im = Image.new("L", (W * S, H * S), 0)
d = ImageDraw.Draw(im)
at = lambda p: [(x * k, y * k) for x, y in p]
area = lambda p, ink=255: d.polygon(at(p), fill=ink)
dot = lambda x, y, r, ink=255: d.ellipse(at([(x - r, y - r), (x + r, y + r)]), fill=ink)


def line(p, w, ink):
    for x, y in p:
        dot(x, y, w / 2, ink)
    d.line(at(p), fill=ink, width=round(w * k), joint="curve")


area(curve((3.2, 11), (3.2, 5.9), (5.8, 2.9), (9.8, 2.9)) + curve((9.8, 2.9), (13.8, 2.9), (16.4, 5.9), (16.4, 11)))
for seam in (curve((8.9, 3.6), (7, 5.4), (6.3, 7.5), (6.3, 11.6)), [(9.8, 4.2), (9.8, 11.6)], curve((10.7, 3.6), (12.6, 5.4), (13.3, 7.5), (13.3, 11.6))):
    line(seam, .8, 0)
dot(9.8, 2.3, 1.2)
area([(3.2, 12.1), (16.6, 12.1)] + curve((16.6, 12.1), (18.4, 12.4), (19.5, 13.5), (19.7, 15)) + curve((19.7, 15), (16, 13.9), (13, 13.8), (9.8, 13.8)) + [(4.7, 13.8)] + curve((4.7, 13.8), (3.7, 13.8), (3.2, 13.2), (3.2, 12.1)))
line(curve((9.5, 2.2), (6, .6), (2.3, 2), (1.6, 6)), 1.1, 255)
area([(.5, 6), (2.5, 6), (2.6, 10.6), (.2, 10.6)])
o = Image.new("RGBA", (W, H), (255, 255, 255, 0))
o.putalpha(im.resize((W, H), Image.BOX))
o.save(os.path.join(os.path.dirname(__file__), "..", "..", "plugin", "Outlier", "art", "cap.png"))
