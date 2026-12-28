"""Draws the skin's six morale faces (skin/outlier/assets/olr-face-<n>-<px>.png): a white disc with dark features, which the
style sheet (styles/cards.uss) tints with the colour of the attributes' scale, so a face follows the colours chosen in the
game. FM's own are pictures in fixed colours, "Satisfied" a violet one. Run after changing a shape:  python tools/faces.py"""
import math, os
from PIL import Image, ImageDraw

OUT = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), 'skin', 'outlier', 'assets')
INK, RIM, DISC = (17, 23, 31), (255, 255, 255), (234, 234, 234)     # the disc a little under the rim: full colour at the edge
UP = 16                                                            # drawn this many times larger, then scaled down
# mouth: how far its middle hangs under its ends (of the disc's width; under 0: it bends down), how wide it is, how high its ends sit
FACES = {1: (-0.17, 0.42, 0.74), 2: (-0.09, 0.38, 0.68), 'n': (0, 0.34, 0.65), 3: (0.07, 0.38, 0.62), 4: (0.16, 0.46, 0.58), 5: (0.25, 0.52, 0.55)}


def face(kind, px):
    s = px * UP
    im = Image.new('RGBA', (s, s), RIM + (0,))
    d = ImageDraw.Draw(im)
    edge = 0.02 * s
    d.ellipse((edge, edge, s - edge, s - edge), fill=RIM + (255,))
    rim = 0.075 * s
    d.ellipse((rim, rim, s - rim, s - rim), fill=DISC + (255,))
    small = px < 48
    r = (0.082 if small else 0.072) * s
    for x in (0.34, 0.66):
        d.ellipse((x * s - r, 0.40 * s - r * 1.15, x * s + r, 0.40 * s + r * 1.15), fill=INK + (255,))
    bend, wide, top = FACES[kind]
    pen = (0.085 if small else 0.07) * s
    pts = []
    for i in range(401):
        t = i / 400 * 2 - 1
        pts.append(((0.5 + t * wide / 2) * s, (top + bend * (1 - t * t)) * s))
    if kind == 5:                                                   # an open mouth
        d.polygon(pts, fill=INK + (255,))
        d.line([pts[0], pts[-1]], fill=INK + (255,), width=round(pen))
    for x, y in pts:                                                # a round pen
        d.ellipse((x - pen / 2, y - pen / 2, x + pen / 2, y + pen / 2), fill=INK + (255,))
    if kind == 1:                                                   # brows
        for sx in (-1, 1):
            d.line([((0.5 + sx * 0.27) * s, 0.23 * s), ((0.5 + sx * 0.10) * s, 0.31 * s)], fill=INK + (255,), width=round(pen * 0.85))
    return im.resize((px, px), Image.LANCZOS)


if __name__ == '__main__':
    for k in FACES:
        for px in (32, 64):
            face(k, px).save(os.path.join(OUT, f'olr-face-{k}-{px}.png'), optimize=True)
    print('written: 12 faces')
