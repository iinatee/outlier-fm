# The tunnel behind the interview (plugin/Outlier/art/tunnel-*.bin, read by plugin/Outlier/MatchTunnelArt.cs).
#   1. pip install bpy, then for each of day and night, and for each of 0,0  0.8,0  0,0.8 (how white the walls of the first and the second colour are; 7 minutes each on 4 cores):
#        python scene.py day 0,0 2560 1001 64 out/day-0,0.exr
#   2. python export.py out day:.84 night:.8      (what follows the colon is how bright it is)
# Kept are the tunnel with black walls and how much light walls of either colour add: a club's own is the sum of them.
import os, struct, sys, zlib
import numpy as np
MOST, GAMMA = 6., 2.6

def smooth(a, s):
    r = int(3 * s); t = np.arange(-r, r + 1); k = np.exp(-t * t / (2 * s * s)); k /= k.sum()
    def rows(a):
        n = a.shape[1]; l = (n + 2 * r) * 2; f = np.fft.irfft(np.fft.rfft(np.pad(a, ((0, 0), (r, r)), 'edge'), l) * np.fft.rfft(k, l), l); return f[:, 2 * r:2 * r + n]
    return rows(rows(a).T).T.astype(np.float32)
def glow(x, s): return np.stack([smooth(x[:, :, i], s) for i in range(3)], -1)
# bright things glow a little, and it gets darker towards the corners
def lens(x, bright, much=.16):
    x = x * bright; h, w = x.shape[:2]; c = np.minimum(x, 6); x = x * (1 - much) + much * (.6 * glow(c, w * .006) + .4 * glow(c, w * .03)); y, u = np.mgrid[0:h, 0:w]
    return np.maximum(x * (1 - .5 * np.clip(((u / w - .5) * 2) ** 2 * .9 + ((y / h - .42) * 1.6) ** 2 * .6, 0, 1))[..., None], 0)
# each dot as the difference from what the three before it lead one to expect
def told(p):
    p = p.astype(np.int16); a = np.pad(p, ((0, 0), (1, 0)))[:, :-1]; b = np.pad(p, ((1, 0), (0, 0)))[:-1]; c = np.pad(p, ((1, 0), (1, 0)))[:-1, :-1]
    return ((p - np.maximum(np.minimum(a, b), np.minimum(np.maximum(a, b), a + b - c))) & 255).astype(np.uint8)

def export(src, mode, bright, to):
    load = lambda k: np.load(os.path.join(src, f'{mode}-{k}.npy'))[..., :3].astype(np.float32); base = load('0,0'); out = b''
    for x in (base, np.maximum(load('0.8,0') - base, 0) / .8, np.maximum(load('0,0.8') - base, 0) / .8):
        e = (np.clip(lens(x, bright) / MOST, 0, 1) ** (1 / GAMMA) * 255 + .5).astype(np.int16); e = e[:e.shape[0] & ~1]; r, g, b = e[..., 0], e[..., 1], e[..., 2]; h, w = g.shape
        half = lambda c: np.clip(np.rint(c.reshape(h // 2, 2, w // 2, 2).mean((1, 3))) + 128, 0, 255).astype(np.uint8)
        for p in (g.astype(np.uint8), half(r - g), half(b - g)): z = zlib.compress(told(p).tobytes(), 9); out += struct.pack('<i', len(z)) + z
    with open(to, 'wb') as f: f.write(struct.pack('<4siiff', b'OLT1', w, h, MOST, GAMMA) + out)
    print(mode, w, h, len(out))

if __name__ == '__main__':
    for a in sys.argv[2:]:
        m, e = a.split(':'); export(sys.argv[1], m, float(e), os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'plugin', 'Outlier', 'art', f'tunnel-{m}.bin'))
