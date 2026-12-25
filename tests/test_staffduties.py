"""staffduties.py: what can be checked without FM's files"""
import os
import re
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, ROOT)
import engine  # noqa: E402
import patches  # noqa: E402,F401
import staffduties as sd  # noqa: E402

read = lambda *p: open(os.path.join(ROOT, *p), encoding='utf-8').read()
CODE, SHARP = read('staffduties.py'), read('plugin', 'Outlier', 'StaffDuties.cs')
MINE = [p for p in engine.PATCHES if p[1].startswith('Responsibilities:')]


def test_at_16_9_fms_page_stays():
    class Ctx: aspect = '16:9'; env = None
    assert len(MINE) == 7 and all(isinstance(fn(Ctx()), engine.Unused) for _, _, fn in MINE)


def test_the_plugin_looks_for_names_that_are_there():
    wanted = set(re.findall(r'"(OlrDuty\w+)"', SHARP)); given = set(re.findall(r"'(OlrDuty\w+)'", CODE))
    assert len(wanted) >= 8 and wanted <= given   # its list at the left is found by FM's own name (ListName)


def test_every_class_has_a_rule_and_every_rule_is_used():
    rules = re.sub(r'/\*.*?\*/', '', read('skin', 'outlier', 'styles', 'tactics.uss'), flags=re.S)
    assert set(re.findall(r"'(olr-duty[a-z-]*)'", CODE)) == set(re.findall(r'\.(olr-duty[a-z-]*)', rules))


def test_a_row_has_room_for_its_words():
    # half of the page on Nathan's screen (2,027), less the areas, FM's scroll bar, the gap, the outline
    half = (2027 - sd.AREAS - sd.GAP - 14 - sd.GAP) / 2 - 2
    assert half - 3 * sd.SIDE - sd.ENDS >= 400
    assert 14.5 * 1.51 + 2 * 12 * 1.51 + 1 <= sd.ROW


def test_each_new_part_has_numbers_of_its_own():
    starts = sorted(int(x) for x in re.findall(r'1793\d{6}', CODE)); assert len(starts) == 7 and all(b - a >= 10000 for a, b in zip(starts, starts[1:]))


def test_the_plugin_part_can_be_switched_off():
    assert 'new("StaffDuties"' in read('plugin', 'Outlier', 'Settings.cs') and 'Settings.On("StaffDuties")' in SHARP
    for f, call in (('Fade.cs', 'StaffDuties.Turned('), ('Probe.cs', 'StaffDuties.Tick('), ('MatchLoadFade.cs', 'StaffDuties.NewSave(')): assert call in read('plugin', 'Outlier', f)
