"""tools_backdrop.py draws the backdrop pictures for a screen size: today's 21:9 files at 3440 x 1440 (the default), the
16:9 release's tiles at 2560 x 1440 (skin/variants/16x9). Pixels are compared, not file bytes (zlib versions differ)."""
import os, subprocess, sys

import pytest

pytest.importorskip('numpy')            # the tool's own need; the release workflow's tests run without it
from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
TOOL = os.path.join(ROOT, 'tools_backdrop.py')
TILES = [f'olr-{k}-{r}{c}.png' for k in ('art', 'grid') for r in range(2) for c in range(4)]


def _draw(out, *args):
    return subprocess.run([sys.executable, TOOL, str(out), *args], capture_output=True, text=True)


def _same(a, b):
    with Image.open(a) as x, Image.open(b) as y:
        return x.size == y.size and x.mode == y.mode and x.tobytes() == y.tobytes()


def test_default_size_draws_the_21x9_pictures(tmp_path):
    assert _draw(tmp_path).returncode == 0
    for name in TILES + ['olr-backdrop.png', 'olr-bd-wash.png']:
        assert _same(tmp_path / name, os.path.join(ROOT, 'skin', 'outlier', 'assets', name)), name


def test_16x9_size_draws_the_16x9_tiles(tmp_path):
    r = _draw(tmp_path, '--size', '2560x1440')
    assert r.returncode == 0, r.stderr
    for name in TILES:
        assert _same(tmp_path / name, os.path.join(ROOT, 'skin', 'variants', '16x9', 'assets', name)), name
    # the washes don't depend on the screen: the 21:9 files serve 16:9, so drawing straight into the 16:9 folder adds
    # nothing there but its tiles
    assert sorted(os.listdir(tmp_path)) == sorted(TILES)
    assert sorted(os.listdir(os.path.join(ROOT, 'skin', 'variants', '16x9', 'assets'))) == sorted(TILES)


def test_16x9_marks_keep_their_size_and_cells_stay_square(tmp_path):
    """the points and the outlier are drawn at the same pixel size on a 1440-tall screen whatever its width, and the art
    grid's columns follow the width so its cells stay square (24 at 3440, 18 at 2560)"""
    import importlib.util
    spec = importlib.util.spec_from_file_location('tb', TOOL)
    tb = importlib.util.module_from_spec(spec)
    sys_argv = sys.argv
    try:
        sys.argv = [TOOL, str(tmp_path), '--size', '2560x1440']
        spec.loader.exec_module(tb)
    finally:
        sys.argv = sys_argv
    assert (tb.W, tb.H) == (2560, 1440)
    assert tb.k == 1440 / 1080
    assert tb.cols == 18 and abs(tb.W / tb.cols - tb.H / tb.rows) < 3


@pytest.mark.parametrize('size', ['2560', '2560x', 'x1440', '2561x1440', '2560x1441', '0x0', 'axb'])
def test_a_size_the_tiles_cant_split_is_refused(tmp_path, size):
    r = _draw(tmp_path, '--size', size)
    assert r.returncode != 0
    assert not any(tmp_path.iterdir())


def test_the_data_hub_has_one_plain_ground():
    """Nathan 25 Dec 2026 on 0.35: "Can the data hub have a fixed background throughout so that all graphs are cleanly visible". The backdrop's last
    tile covers the rest of it there, after the rules that move, picture or hide it, so no setting shows through."""
    read = lambda f: open(os.path.join(ROOT, f), encoding='utf-8').read()
    css = read('skin/outlier/styles/chrome.uss')
    rule = css.index('.data-hub-padding .olr-grid-13 {')
    body = css[rule:css.index('}', rule)]
    for part in ('display: flex', 'left: 0', 'top: 0', 'width: 100%', 'height: 100%', 'background-image: none', 'background-color: var(--olr-deep)'):
        assert part in body
    assert rule > css.index('.olr-ground-bare .olr-bd-tile {') and rule > css.index('\n.olr-grid-13 {')
    ground = lambda f: read('plugin/Outlier/' + f)
    assert 'Color Ground => Hex(Olr.Deep)' in ground('KeyFindings.cs')
    assert 's.backgroundColor = Ground;' in ground('KeyFindings.cs') and 's.backgroundColor = KeyFindings.Ground;' in ground('Expand.cs')
    assert 'ThemeUi.Page(_over)' not in ground('CompStats.cs')
