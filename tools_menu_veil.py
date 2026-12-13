"""Outlier's main menu veil (skin/outlier/assets/olr-menu-veil.png): deep slate on the left, where the menu tiles sit, with
a faint data grid, fading out to the right so FM's 3D club room and the manager stay in view."""
import sys
import numpy as np
from PIL import Image, ImageDraw
W, H = 1024, 429   # perf budget: images at most 1024 px and 256 KB (perf_budget.py)
u = np.linspace(0, 1, W, dtype=np.float32)[None, :].repeat(H, 0)
a = np.clip((0.62 - u) / 0.30, 0, 1) ** 1.3 * 0.93 + np.clip((0.80 - u) / 0.18, 0, 1) * 0.07
rgb = np.zeros((H, W, 3), np.float32); rgb[...] = (11, 16, 22)
img = Image.fromarray(np.dstack([rgb, a[..., None] * 255]).astype(np.uint8), 'RGBA')
grid = Image.new('RGBA', (W, H), (0, 0, 0, 0)); d = ImageDraw.Draw(grid)
step = 29
for x in range(0, int(W * 0.62), step): d.line([x, 0, x, H], fill=(227, 232, 238, 9), width=1)
for y in range(0, H, step): d.line([0, y, int(W * 0.62), y], fill=(227, 232, 238, 9), width=1)
ga = np.array(grid, np.float32); ga[..., 3] *= np.clip((0.62 - u) / 0.30, 0, 1)
img = Image.alpha_composite(img, Image.fromarray(ga.astype(np.uint8), 'RGBA'))
img.save(sys.argv[1], optimize=True)
