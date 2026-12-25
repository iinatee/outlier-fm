"""playerselect.py: what can be checked without FM's files"""
import os
import re
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, ROOT)
import engine  # noqa: E402
import patches  # noqa: E402,F401
import playerselect as ps  # noqa: E402

read = lambda *p: open(os.path.join(ROOT, *p), encoding='utf-8').read()
CODE, SHARP = read('playerselect.py'), read('plugin', 'Outlier', 'PickPlayer.cs') + read('plugin', 'Outlier', 'PickData.cs')
MINE = [p for p in engine.PATCHES if p[1].startswith('Picking a player:')]


def test_at_16_9_fms_page_stays():
    class Ctx: aspect = '16:9'; env = None
    assert len(MINE) == 6 and all(isinstance(fn(Ctx()), engine.Unused) for _, _, fn in MINE)


def test_the_plugin_looks_for_names_that_are_there():
    wanted = set(re.findall(r'"(OlrPick\w+)"', SHARP)); given = set(re.findall(r"'(OlrPick\w+)'", CODE))
    assert len(wanted) > 10 and wanted <= given


def test_the_columns_fill_the_list():
    # with FM's scroll bar beside them, and the pop-up smaller than the smallest page it opens over
    room = ps.LIST - 2 - sum(c[1] for c in ps.COLUMNS)
    assert 8 <= room <= 24 and [c[0] for c in ps.COLUMNS if c[2]] == [ps.NAME_ROW]
    assert ps.PAGE <= 1300 and ps.HIGH <= 800


def test_a_match_has_the_same_columns():
    ids = {c[0] for c in ps.COLUMNS}
    assert set(ps.IN_MATCH) <= ids and set(ps.VIEWS) == {'PlayerSelectionTableView', 'PlayerSelectionTableMatchView'}


def test_the_player_fits_beside_the_list():
    # the name, the role with its fit, the figures and four facts, one of them with a second line
    assert ps.TOP + 8 + 24 + 32 + ps.GRAPH + 4 * ps.FACT <= ps.BODY


def test_each_new_part_has_numbers_of_its_own():
    starts = sorted(int(x) for x in re.findall(r'start=(\d+)', CODE)); assert len(starts) == 4 and all(b - a >= 1000 for a, b in zip(starts, starts[1:]))


def test_the_blue_button_waits_for_the_plugin():
    # without it nobody would hear the press
    assert re.search(r"'OlrPickMain', b'', \['olr-yes'\], dict\(visibility='hidden'\)", CODE)


def test_the_plugin_part_can_be_switched_off():
    assert 'new("PickPlayer"' in read('plugin', 'Outlier', 'Settings.cs') and 'Settings.On("PickPlayer")' in SHARP
    for f, call in (('Fade.cs', 'PickPlayer.Opened('), ('Probe.cs', 'PickPlayer.Tick('), ('MatchLoadFade.cs', 'PickPlayer.NewSave(')): assert call in read('plugin', 'Outlier', f)
