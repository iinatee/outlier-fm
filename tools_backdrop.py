"""Outlier backdrop for the loading screens and the start-up warning: deep slate, a faint data grid, a scatter of slate
points and one magenta point that stands apart (the outlier).

Two layers (Nathan 13 Dec 20:05: the single 1024 px picture looked blurry stretched to 3440 x 1440):
- assets/olr-backdrop.png: only the soft light on the slate (a smooth wash, so its low resolution doesn't show).
- assets/olr-art-RC.png (R 0-1, C 0-3): the grid, points and outlier at full 3440 x 1440, cut into eight 860 x 720 tiles
  so each stays inside the perf budget (images at most 1024 px). Transparent apart from the marks, so they stay small.
menus.py places the tiles (olr-art) over the wash; menus.uss sizes them to quarters and halves of the screen.

python tools_backdrop.py skin/outlier/assets                                 (21:9: 3440 x 1440, the default)
python tools_backdrop.py <folder> --size 2560x1440                           (16:9: the tiles in skin/variants/16x9/assets)

A screen size changes only the tiles (olr-art, olr-grid): the marks keep their pixel size on a 1440-tall screen and the
art grid's columns follow the width so its cells stay square. The washes (olr-backdrop, olr-bd-wash) scale and crop, so
the 21:9 files serve every size: only the default size draws them (a shape's folder holds its tiles alone)."""
import os, random, re, sys
import numpy as np
from PIL import Image, ImageDraw

COLS, ROWS = 4, 2
WASH = (1024, 429)
DEFAULT = (3440, 1440)


def _size(argv):
    """(W, H) from '--size WxH' (default 3440 x 1440); a size the tiles can't split evenly, or whose tiles would pass
    the perf budget's 1024 px, is refused before anything is written"""
    if '--size' not in argv: return DEFAULT
    i = argv.index('--size')
    m = re.fullmatch(r'(\d+)x(\d+)', argv[i + 1] if i + 1 < len(argv) else '')
    w, h = (int(m.group(1)), int(m.group(2))) if m else (0, 0)
    if w <= 0 or h <= 0 or w % COLS or h % ROWS or w // COLS > 1024 or h // ROWS > 1024:
        sys.exit(f'tools_backdrop: --size must be WxH with W a multiple of {COLS} and H of {ROWS}, '
                 f'each tile at most 1024 px (got {argv[i + 1] if i + 1 < len(argv) else "nothing"})')
    return w, h


W, H = _size(sys.argv)
WASHES = (W, H) == DEFAULT        # the washes are the same at any size: drawn once, with the 21:9 files
S = 2                            # marks drawn at 2x and reduced for smooth edges
out = sys.argv[1]
random.seed(27)

# ---- the wash: light behind the plot, plain slate on the left where text sits
h, w = WASH[1], WASH[0]
yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
u, v = xx / w, yy / h
deep, lift = np.array([11, 16, 22], np.float32), np.array([30, 40, 53], np.float32)
g = np.exp(-(((u - 0.76) / 0.30) ** 2 + ((v - 0.52) / 0.55) ** 2)) * np.clip((u - 0.30) / 0.35, 0, 1) ** 1.5
# After 0.30: only the light, white with g as its alpha. The sheets put it over a plain colour and tint it (theme.uss --olr-deep, --olr-glow,
# --olr-glow-load: the values above), so that a colour theme reaches both. In whole steps of
# the colour it makes, dithered against banding (more steps than can be seen only make the file bigger).
def light(g, seed, steps):
    a = np.round(g * steps + np.random.default_rng(seed).uniform(-0.5, 0.5, g.shape)) * 255 / steps
    return Image.fromarray(np.dstack([np.full(g.shape + (3,), 255, np.uint8), np.clip(a + 0.5, 0, 255).astype(np.uint8)]), 'RGBA')
if WASHES: light(g, 1, float((lift - deep).max())).save(os.path.join(out, 'olr-backdrop.png'), optimize=True)

# ---- the marks, on transparent
img = Image.new('RGBA', (W * S, H * S), (0, 0, 0, 0))
d = ImageDraw.Draw(img, 'RGBA')
k = H / 1080                      # sizes were designed on a 2580 x 1080 canvas (the earlier backdrop): 4/3 at 1440 tall
rows = 10
cols = round(W * rows / H)        # square cells: 24 at 3440, 18 at 2560
for i in range(cols + 1):
    x = round(W * S * i / cols); a = 10 + int(14 * max(0.0, 1 - abs(i / cols - 0.75) / 0.45))
    d.rectangle([x - S // 2, 0, x + S // 2 - 1, H * S], fill=(227, 232, 238, a))
for i in range(rows + 1):
    y = round(H * S * i / rows); d.rectangle([0, y - S // 2, W * S, y + S // 2 - 1], fill=(227, 232, 238, 12))
x0, x1, y0, y1 = int(W * S * 0.52), int(W * S * 0.97), int(H * S * 0.12), int(H * S * 0.88)
mx, my = x0 + (x1 - x0) * 0.46, y0 + (y1 - y0) * 0.55
step, dash = int(28 * S * k), int(14 * S * k)
for o in range(0, y1 - y0, step): d.rectangle([mx - S // 2, y0 + o, mx + S // 2, y0 + o + dash], fill=(157, 185, 218, 55))
for o in range(0, x1 - x0, step): d.rectangle([x0 + o, my - S // 2, x0 + o + dash, my + S // 2], fill=(157, 185, 218, 55))
for _ in range(260):
    a = random.gauss(0, 1); b = 0.65 * a + 0.55 * random.gauss(0, 1)
    pu, pv = 0.46 + a * 0.13, 0.55 - b * 0.15
    if 0.02 < pu < 0.98 and 0.03 < pv < 0.97:
        x, y, r = x0 + (x1 - x0) * pu, y0 + (y1 - y0) * pv, 5 * S * k
        d.ellipse([x - r, y - r, x + r, y + r], fill=(122, 140, 163, 70))
ox, oy = x0 + (x1 - x0) * 0.9, y0 + (y1 - y0) * 0.14
for rr, a in ((46, 26), (30, 60)):
    r = rr * S * k; d.ellipse([ox - r, oy - r, ox + r, oy + r], outline=(255, 95, 174, a), width=round(2 * S * k))
r = 11 * S * k; d.ellipse([ox - r, oy - r, ox + r, oy + r], fill=(255, 95, 174, 235))
img = img.resize((W, H), Image.LANCZOS)
tw, th = W // COLS, H // ROWS
for rr in range(ROWS):
    for cc in range(COLS):
        img.crop((cc * tw, rr * th, (cc + 1) * tw, (rr + 1) * th)).save(os.path.join(out, f'olr-art-{rr}{cc}.png'), optimize=True)

# ---- the in-game backdrop (Nathan 13 Dec 21:08: plain slate looks lifeless, the club's yellow pattern is too much;
# 21:09: keep the club colour as an accent, not overwhelming). Drawn by every screen frame (#Card-frame) over FM's own
# club picture: a slate wash whose alpha rises from 0.30 at the top to opaque by 60% height, so the club's colours glow
# faintly along the top and fade out (opaque since 21:50, see below), and a fine data grid (every 4th line stronger) that fades towards the bottom.
gh, gw = 215, 512
yy, xx = np.mgrid[0:gh, 0:gw].astype(np.float32); u, v = xx / gw, yy / gh
lift = np.array([27, 36, 48], np.float32)
g = np.exp(-(((u - 0.5) / 0.55) ** 2 + ((v + 0.05) / 0.75) ** 2))
# 21:50 Nathan: "Why are some screens completely dark and some screens yellow - pick one or the other": the club picture
# behind differs per screen (club pattern on club screens, dark on competition screens), so the see-through top made
# screens inconsistent. The wash is opaque everywhere (its plain colour is); the club colour stays in the header stripe and crests.
# In full steps: Club fade tints it in a much brighter colour, and 26 steps of it were spots (Nathan 26 Dec 2026, on 0.36: "More fade, less pixels")
if WASHES: light(g, 2, 255.0).save(os.path.join(out, 'olr-bd-wash.png'), optimize=True)
grid = Image.new('RGBA', (W, H), (0, 0, 0, 0)); d = ImageDraw.Draw(grid)
cell = 48
for x in range(0, W, cell): d.line([(x, 0), (x, H)], fill=(200, 215, 232, 22 if (x // cell) % 4 == 0 else 9))
for y in range(0, H, cell): d.line([(0, y), (W, y)], fill=(200, 215, 232, 22 if (y // cell) % 4 == 0 else 9))
fade = np.clip(1.15 - np.linspace(0, 1, H, dtype=np.float32) * 0.9, 0.25, 1)[:, None]
ga = np.array(grid); ga[..., 3] = (ga[..., 3] * fade).astype(np.uint8); grid = Image.fromarray(ga, 'RGBA')
for rr in range(ROWS):
    for cc in range(COLS):
        grid.crop((cc * tw, rr * th, (cc + 1) * tw, (rr + 1) * th)).save(os.path.join(out, f'olr-grid-{rr}{cc}.png'), optimize=True)
if not WASHES: print(f'{W} x {H}: tiles only (olr-backdrop.png and olr-bd-wash.png are the 21:9 files at every size)')
