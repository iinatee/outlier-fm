"""playerselect.py: what can be checked without FM's files"""
import os
import re
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.join(ROOT, 'builder'))
import engine  # noqa: E402
import patches  # noqa: E402,F401
import playerselect as ps  # noqa: E402

read = lambda *p: open(os.path.join(ROOT, *p), encoding='utf-8').read()
CODE, SHARP = read('builder', 'playerselect.py'), read('plugin', 'Outlier', 'PickPlayer.cs') + read('plugin', 'Outlier', 'PickData.cs') + read('plugin', 'Outlier', 'PickList.cs')
MINE = [p for p in engine.PATCHES if p[1].startswith('Picking a player:')]


def test_at_16_9_fms_page_stays():
    class Ctx: aspect = '16:9'; env = None
    assert len(MINE) == 7 and all(isinstance(fn(Ctx()), engine.Unused) for _, _, fn in MINE)


def test_the_plugin_looks_for_names_that_are_there():
    wanted = set(re.findall(r'"(OlrPick\w+)"', SHARP)); given = set(re.findall(r"'(OlrPick\w+)'", CODE))
    assert len(wanted) > 10 and wanted <= given


def test_the_columns_fill_the_list():
    # with FM's scroll bar beside them, and the pop-up smaller than the smallest page it opens over
    room = ps.LIST - 2 - sum(c[1] for c in ps.COLUMNS)
    assert 8 <= room <= 24 and not any(c[2] for c in ps.COLUMNS)
    assert ps.PAGE <= 1380 and ps.HIGH <= 800      # The owner 25 Dec 2026 20:13 asked for one more column; the roles' pop-up is as wide


def test_a_match_has_the_same_columns():
    ids = {c[0] for c in ps.COLUMNS}
    assert set(ps.IN_MATCH) <= ids and set(ps.VIEWS) == {'PlayerSelectionTableView', 'PlayerSelectionTableMatchView'}


def test_the_right_side_keeps_its_places():
    # name, role, figures and five lines of facts: heights of their own, whoever is selected
    assert ps.TOP + ps.ROLE + ps.GRAPH + 5 * ps.FACT + 2 + 3 * ps.SPACE <= ps.BODY
    assert CODE.count('framed(p, page') == 3 and "for one in (suits, fitness, discipline, feet, advice)" in CODE


def test_each_new_part_has_numbers_of_its_own():
    starts = sorted(int(x) for x in re.findall(r'start=(\d+)', CODE)); assert len(starts) == 5 and all(b - a >= 1000 for a, b in zip(starts, starts[1:]))


def test_the_blue_button_waits_for_the_plugin():
    # without it nobody would hear the press
    assert re.search(r"'OlrPickMain', b'', \['olr-yes'\], dict\(visibility='hidden'\)", CODE)


def test_fm_makes_no_round_buttons():
    # with no column named for selecting, FM makes its own (seen in 0.34). The name is it: in the factory, not a second time in the view
    assert ps.COLUMNS[0][0] == ps.PICK_ROW and ps.COLUMNS[1][0] == ps.NAME_ROW and "d['SelectionCellID'] = PICK_ROW" in CODE and 'in COLUMNS[1:]' in CODE and "d['SelectionMode']" not in CODE


def test_the_data_score_can_be_sorted_by():
    # FM needs a figure of its own for each player; the plugin puts the scores in its place
    assert "m_sortBinding={'m_path': 'binding.Player.Appearances'}" in CODE and "m_sortingDisabled" not in CODE and 'PostSortingDataChanged()' in SHARP
    # the list's own m_sortData is emptied once FM has sorted; what compares the players keeps its figures (0.36 read the first and never sorted)
    assert '_table.m_sortComparer?.data' in SHARP and '_table.m_sortData' not in SHARP


def test_the_plugin_part_can_be_switched_off():
    assert 'new("PickPlayer"' in read('plugin', 'Outlier', 'Settings.cs') and 'Settings.On("PickPlayer")' in SHARP
    for f, call in (('Fade.cs', 'PickPlayer.Opened('), ('Probe.cs', 'PickPlayer.Tick('), ('SaveLoad.cs', 'PickPlayer.NewSave(')): assert call in read('plugin', 'Outlier', f)
