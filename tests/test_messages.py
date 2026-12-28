"""messages.py: what can be checked without FM's files"""
import os
import re
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.join(ROOT, 'builder'))
import engine  # noqa: E402
import messages as ms  # noqa: E402
import patches  # noqa: E402,F401

read = lambda *p: open(os.path.join(ROOT, *p), encoding='utf-8').read()
CODE, LOOK, FADE = read('builder', 'messages.py'), read('plugin', 'Outlier', 'ModalLook.cs'), read('plugin', 'Outlier', 'Fade.cs')


def test_three_windows_one_box():
    mine = [p for p in engine.PATCHES if p[2].__module__ == 'messages']
    assert len(mine) == 3 and CODE.count('window(p)') == 4      # each uses the one box, which is written once


def test_three_buttons_stand_side_by_side():
    # "Yes, No, Cancel" on one line; a fourth goes under them rather than outside the window
    room = ms.WIDE - 2 - 2 * ms.SIDE + ms.GAP
    assert 3 * (ms.LEAST + ms.GAP) <= room < 4 * (ms.LEAST + ms.GAP)


def test_the_plugin_dresses_the_same_window_and_buttons():
    assert "'GenericModalDialog'" in CODE and 'Panel = "GenericModalDialog"' in LOOK and 'ModalLook.Opened(panel)' in FADE
    assert re.findall(r'"(\w+ary)"', LOOK.split('foreach')[1].split(')')[0]) == list(ms.BUTTONS)
    assert f'minHeight = {ms.HIGH:.0f}' in LOOK and '"si-visible-" + which' in LOOK and "'si-visible-' + n" in CODE


def test_fms_code_still_finds_its_buttons():
    # it looks for them by name, so no name of FM's may be written over here
    assert "'name'" not in CODE and 'name=' not in CODE.replace("name in (", '')


def test_numbers_of_its_own():
    starts = re.findall(r'start=(\d+)', CODE)
    others = ''.join(read('builder', f) for f in os.listdir(os.path.join(ROOT, 'builder')) if f.endswith('.py') and f != 'messages.py')
    assert len(set(starts)) == 3 and not any(s in others for s in starts)
