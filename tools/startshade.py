"""The two shades of the start menu (skin/outlier/assets/olr-start-room.png and olr-start-match.png), as in the drawings the owner
chose (25 Dec 2026): one over FM's dressing room that leaves the shirts at the right edge, one over the picture of the last
match. Smooth gradients with see-through parts, stretched over the screen, so they are small at any screen size.

python tools/startshade.py skin/outlier/assets"""
import os, sys
import numpy as np
from PIL import Image

W, H = 512, 256


def ramp(size, *stops):
    """opacity along one side: (place 0 to 1, opacity) pairs"""
    at = (np.arange(size) + 0.5) / size
    return np.interp(at, [s[0] for s in stops], [s[1] for s in stops])


def over(across, down):
    """one shade laid over the other"""
    return 1 - (1 - across[None, :]) * (1 - down[:, None])


def save(folder, name, colour, alpha):
    px = np.zeros((H, W, 4), np.uint8); px[..., :3] = colour; px[..., 3] = np.clip(alpha * 255 + 0.5, 0, 255).astype(np.uint8)
    Image.fromarray(px, 'RGBA').save(os.path.join(folder, name))


if __name__ == '__main__':
    # whole up to 0.765: there the room's own wall ends, and stood as a hard edge down the screen (the owner's picture of 0.30.0)
    save(sys.argv[1], 'olr-start-room.png', (11, 15, 20), over(ramp(W, (0, 1), (0.765, 1), (0.80, 0.88), (0.86, 0.48), (0.93, 0.15), (1, 0.08)), ramp(H, (0, 0.6), (0.2, 0), (0.58, 0), (1, 0.8))))
    save(sys.argv[1], 'olr-start-match.png', (8, 12, 16), over(ramp(W, (0, 0.93), (0.12, 0.93), (0.32, 0.72), (0.58, 0)), ramp(H, (0, 0.7), (0.16, 0), (0.70, 0), (1, 0.85))))
