# The rooms of a team meeting and a press conference (plugin/Outlier/art/room-*.bin, seat.png, used by plugin/Outlier/MatchRooms.cs).
#   1. pip install bpy, then for each whiteness 0 0, 0.8 0 and 0 0.8 of the first and the second colour (the two large ones take 6 minutes each on 4 cores):
#        python scene.py dress 0 0 2560 1004 72 out/dress-0,0.exr        and the same for press
#        KIND=0 python scene.py niche 0 0 320 240 128 out/niche0-0,0.exr    and the same with KIND=1, niche1
#        KIND=0 python scene.py seat 0 0 480 330 96 out/seat-0,0.exr      (once: a chair has no club's colour)
#   2. python export.py out
# The format is the tunnel's (tools/tunnel/export.py).
import importlib.util, os, sys
import numpy as np
from PIL import Image
here = os.path.dirname(os.path.abspath(__file__)); art = os.path.join(here, '..', '..', 'plugin', 'Outlier', 'art')
of = importlib.util.spec_from_file_location('tunnel_export', os.path.join(here, '..', 'tunnel', 'export.py')); tunnel = importlib.util.module_from_spec(of); of.loader.exec_module(tunnel)

def seat(src, bright=1.2):
    x = np.load(os.path.join(src, 'seat-0,0.npy')).astype(np.float32); a = np.clip(x[..., 3:], 0, 1); x = x[..., :3] * bright / np.maximum(a, 1e-3)
    y = np.clip(x * (2.51 * x + .03) / (x * (2.43 * x + .59) + .14), 0, 1); y = np.where(y < .0031308, y * 12.92, 1.055 * y ** (1 / 2.4) - .055)
    Image.fromarray((np.dstack([y, a]) * 255 + .5).astype(np.uint8)).save(os.path.join(art, 'seat.png'), optimize=True)

if __name__ == '__main__':
    src = sys.argv[1]; want = sys.argv[2:] or ['niche0', 'niche1', 'dress', 'press', 'seat']
    for m, to, bright in (('niche0', 'locker0', .95), ('niche1', 'locker1', .95), ('dress', 'dress', 1.), ('press', 'press', 1.)):
        if m in want: tunnel.export(src, m, bright, os.path.join(art, f'room-{to}.bin'))
    if 'seat' in want: seat(src)
