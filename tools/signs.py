"""Draws the skin's signs for condition (skin/outlier/assets/olr-heart-<1 to 5>-<px>.png: a heart, fuller the fitter) and match
sharpness (olr-sharp-<sign>-<px>.png: a square with a tick, or arrows for gaining and losing it). White, tinted by styles/scale.uss with the
colour of the attributes' scale, so that they follow the colours chosen in the game. Run after changing a shape:  python tools/signs.py"""
import math, os
from PIL import Image, ImageChops, ImageDraw

OUT = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), 'skin', 'outlier', 'assets')
INK, WHITE, UP = (17, 23, 31), (255, 255, 255), 16                # drawn 16 times larger, then scaled down
FULL = {1: 0.2, 2: 0.4, 3: 0.6, 4: 0.8, 5: 1.0}


def outline(s, grow):
    """The heart's edge, grow times its size about its middle"""
    pts = []
    for i in range(720):
        t = i / 720 * 2 * math.pi
        x = 16 * math.sin(t) ** 3; y = 13 * math.cos(t) - 5 * math.cos(2 * t) - 2 * math.cos(3 * t) - math.cos(4 * t)
        pts.append(((0.5 + x / 36 * grow) * s, (0.5 - (y + 2.5) / 36 * grow) * s))
    return pts


def heart(level, px):
    s = px * UP
    edge, inner, fill = (Image.new('L', (s, s), 0) for _ in range(3))
    ImageDraw.Draw(edge).polygon(outline(s, 1), fill=255)
    ImageDraw.Draw(inner).polygon(outline(s, 0.80 if px < 48 else 0.84), fill=255)
    top, foot = 0.13 * s, 0.90 * s
    ImageDraw.Draw(fill).rectangle((0, foot - (foot - top) * FULL[level], s, s), fill=255)
    empty = inner.point(lambda v: v * 60 // 255)                    # what is spent stays as a faint ground
    a = ImageChops.lighter(ImageChops.subtract(edge, inner), ImageChops.lighter(ImageChops.multiply(inner, fill), empty))
    im = Image.new('RGBA', (s, s), WHITE + (0,)); im.putalpha(a)
    return im.resize((px, px), Image.LANCZOS)


def sharp(sign, px):
    s = px * UP
    im = Image.new('RGBA', (s, s), WHITE + (0,)); d = ImageDraw.Draw(im)
    d.rounded_rectangle((0.06 * s, 0.06 * s, 0.94 * s, 0.94 * s), radius=0.2 * s, fill=WHITE + (255,))
    w = (0.13 if px < 48 else 0.11) * s

    def line(pts):
        pts = [(x * s, y * s) for x, y in pts]
        d.line(pts, fill=INK + (255,), width=round(w))
        for x, y in pts: d.ellipse((x - w / 2, y - w / 2, x + w / 2, y + w / 2), fill=INK + (255,))
    if sign == 'tick': line([(0.27, 0.52), (0.43, 0.67), (0.73, 0.34)])
    else:
        two = sign.endswith('2'); up = 1 if sign.startswith('up') else -1
        for at in ((-0.13, 0.13) if two else (0,)):
            m = 0.5 + at
            line([(0.28, m + up * 0.09), (0.5, m - up * 0.09), (0.72, m + up * 0.09)])
    return im.resize((px, px), Image.LANCZOS)


if __name__ == '__main__':
    for px in (32, 64):
        for level in FULL: heart(level, px).save(os.path.join(OUT, f'olr-heart-{level}-{px}.png'), optimize=True)
        for sign in ('down2', 'down', 'up', 'up2', 'tick'): sharp(sign, px).save(os.path.join(OUT, f'olr-sharp-{sign}-{px}.png'), optimize=True)
    print('written: 20 signs')
