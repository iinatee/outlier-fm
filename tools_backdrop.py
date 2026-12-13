"""Outlier backdrop for the loading screens and the start-up warning: deep slate, a faint data grid, a scatter of slate
points and one magenta point that stands apart (the outlier).

Two layers (Nathan 13 Dec 20:05: the single 1024 px picture looked blurry stretched to 3440 x 1440):
- assets/olr-backdrop.png: only the soft light on the slate (a smooth wash, so its low resolution doesn't show).
- assets/olr-art-RC.png (R 0-1, C 0-3): the grid, points and outlier at full 3440 x 1440, cut into eight 860 x 720 tiles
  so each stays inside the perf budget (images at most 1024 px). Transparent apart from the marks, so they stay small.
menus.py places the tiles (olr-art) over the wash; menus.uss sizes them to quarters and halves of the screen.

python tools_backdrop.py skin/outlier/assets"""
import os, random, sys
import numpy as np
from PIL import Image, ImageDraw

W, H, S = 3440, 1440, 2          # Nathan's screen; marks drawn at 2x and reduced for smooth edges
COLS, ROWS = 4, 2
WASH = (1024, 429)
out = sys.argv[1]
random.seed(27)

# ---- the wash: light behind the plot, plain slate on the left where text sits
h, w = WASH[1], WASH[0]
yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
u, v = xx / w, yy / h
deep, lift = np.array([11, 16, 22], np.float32), np.array([30, 40, 53], np.float32)
g = np.exp(-(((u - 0.76) / 0.30) ** 2 + ((v - 0.52) / 0.55) ** 2)) * np.clip((u - 0.30) / 0.35, 0, 1) ** 1.5
wash = deep + (lift - deep) * g[..., None] + 0.5 + np.random.default_rng(1).uniform(-0.5, 0.5, (h, w, 1))  # dither vs banding
Image.fromarray(np.clip(wash, 0, 255).astype(np.uint8), 'RGB').save(os.path.join(out, 'olr-backdrop.png'))

# ---- the marks, on transparent
img = Image.new('RGBA', (W * S, H * S), (0, 0, 0, 0))
d = ImageDraw.Draw(img, 'RGBA')
k = W / 2580                      # sizes were designed on a 2580 px canvas (the earlier backdrop)
cols, rows = 24, 10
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
