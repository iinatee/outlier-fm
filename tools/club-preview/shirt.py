"""Writes plugin/Outlier/art/shirt.raw: the shirt of Sheet.Shirt (ClubScene.cs) as 208 x 208 points of three bytes, top row
first: how much of a point is the shirt, how much of that the second colour, how much of it the dark outline. ClubArt colours
it for a kit. python3 tools/club-preview/shirt.py"""
import os
from PIL import Image, ImageDraw
N, S = 208, 8
def curve(a, b, c, d, back=False):
    o = []
    for i in (range(8, -1, -1) if back else range(9)):
        t = i / 8; u = 1 - t
        o.append(tuple(a[k]*u**3 + 3*b[k]*u*u*t + 3*c[k]*u*t*t + d[k]*t**3 for k in (0, 1)))
    return o
neck = curve((27, 4), (25, 8), (15, 8), (13, 4))
body = [(13, 4), (3, 9), (6, 18), (10, 16), (10, 37), (30, 37), (30, 16), (34, 18), (37, 9)] + neck
collar = neck + curve((29.5, 5), (27, 11), (13, 11), (10.5, 5), True)
k = N * S / 40
at = lambda p: [(x * k, y * k) for x, y in p]
def mask(draw):
    im = Image.new("L", (N * S, N * S), 0); draw(ImageDraw.Draw(im)); return im
line = max(1, round(k))
A = mask(lambda d: (d.polygon(at(body), fill=255), d.line(at(body + body[:1]), fill=255, width=line, joint="curve")))
T = mask(lambda d: (d.polygon(at(collar), fill=255), d.rectangle([10*k, 34.5*k, 30*k, 37*k], fill=255)))
L = mask(lambda d: d.line(at(body + body[:1]), fill=255, width=line, joint="curve"))
A, T, L = (m.resize((N, N), Image.BOX).tobytes() for m in (A, T, L))
out = os.path.join(os.path.dirname(__file__), "..", "..", "plugin", "Outlier", "art", "shirt.raw")
open(out, "wb").write(bytes(v for p in zip(A, T, L) for v in p))
