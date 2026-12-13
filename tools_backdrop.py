"""Outlier backdrop for the loading screens and main menu: deep slate, a faint data grid, a scatter of slate points and
one magenta point that stands apart (the outlier). Drawn at 2x and downsampled for smooth edges."""
import random, math, sys
from PIL import Image, ImageDraw, ImageFilter
W, H, S = 2580, 1080, 2
OUT = (1024, 429)   # perf budget: images at most 1024 px and 256 KB (perf_budget.py)
random.seed(27)
import numpy as np
yy, xx = np.mgrid[0:H*S, 0:W*S].astype(np.float32)
u, v = xx/(W*S), yy/(H*S)
deep, lift = np.array([11, 16, 22], np.float32), np.array([30, 40, 53], np.float32)
g = np.exp(-(((u-0.76)/0.30)**2 + ((v-0.52)/0.55)**2))          # soft light behind the plot
g *= np.clip((u-0.30)/0.35, 0, 1)**1.5                           # plain slate on the left, where text sits
arr = deep + (lift-deep)*g[..., None]
arr += np.random.default_rng(1).uniform(-0.35, 0.35, arr.shape[:2])[..., None]   # light dither against banding
img = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8), 'RGB')
d = ImageDraw.Draw(img, 'RGBA')
# grid: across the whole screen (13 Dec: a framed plot read as a box behind the loading panel), brightest round the plot
gx0, gx1 = 0, W*S
cols, rows = 24, 10
for i in range(cols + 1):
    x = gx0 + (gx1-gx0)*i/cols; a = 10 + int(14 * max(0.0, 1 - abs(x/(W*S) - 0.75)/0.45))
    d.line([x, 0, x, H*S], fill=(227, 232, 238, a), width=S)
for i in range(rows + 1):
    y = H*S*i/rows; d.line([0, y, W*S, y], fill=(227, 232, 238, 12), width=S)
x0, x1, y0, y1 = int(W*S*0.52), int(W*S*0.97), int(H*S*0.12), int(H*S*0.88)
# medians (dashed)
mx, my = x0 + (x1-x0)*0.46, y0 + (y1-y0)*0.55
for k in range(0, y1-y0, 28*S): d.line([mx, y0+k, mx, y0+k+14*S], fill=(157, 185, 218, 55), width=S)
for k in range(0, x1-x0, 28*S): d.line([x0+k, my, x0+k+14*S, my], fill=(157, 185, 218, 55), width=S)
# the cloud: correlated points
pts = []
for _ in range(260):
    a = random.gauss(0, 1); b = 0.65*a + 0.55*random.gauss(0, 1)
    u = 0.46 + a*0.13; v = 0.55 - b*0.15
    if 0.02 < u < 0.98 and 0.03 < v < 0.97: pts.append((u, v))
for u, v in pts:
    x, y = x0 + (x1-x0)*u, y0 + (y1-y0)*v; r = 5*S
    d.ellipse([x-r, y-r, x+r, y+r], fill=(122, 140, 163, 70))
# the outlier
ox, oy = x0 + (x1-x0)*0.9, y0 + (y1-y0)*0.14
for rr, a in ((46, 26), (30, 60)):
    d.ellipse([ox-rr*S, oy-rr*S, ox+rr*S, oy+rr*S], outline=(255, 95, 174, a), width=2*S)
d.ellipse([ox-11*S, oy-11*S, ox+11*S, oy+11*S], fill=(255, 95, 174, 235))
img = img.resize(OUT, Image.LANCZOS)
img.save(sys.argv[1], optimize=True)
