"""The version that can be read in the game is the one of this build (skinversion.py): the number stands in the plugin, on FM's start-up screens and in the
plugin's picture over FM's film, and nobody would notice one that was left behind."""
import os
import re
import sys

from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.join(ROOT, 'builder'))
import installer
import skinversion as S


def _text(*p):
    with open(os.path.join(ROOT, *p), encoding='utf-8') as f: return f.read()


def test_the_plugin_has_the_same_number():
    assert re.search(r'const string Version = "([\d.]+)"', _text('plugin', 'Outlier', 'Plugin.cs')).group(1) == S.VERSION == installer.VERSION


def test_the_picture_over_the_film_was_made_for_it():
    with Image.open(os.path.join(ROOT, 'plugin', 'Outlier', 'boot', 'mark.png')) as im: assert im.info.get('version') == S.VERSION, 'run tools/bootmark.py'


def test_the_start_up_screens_take_it_from_there():
    code = _text('builder', 'menus.py')
    assert code.count(', LINE, [') == len(S.SCREENS) and 'data skin' not in code and S.LINE.endswith(' ' + S.VERSION)
    for screen in S.SCREENS: assert f"ctx.tree('{screen}')" in code
