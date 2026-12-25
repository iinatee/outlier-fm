"""tacticsetup.py: what can be checked without FM's files"""
import os
import re
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, ROOT)
import engine  # noqa: E402
import patches  # noqa: E402,F401
import tacticsetup as su  # noqa: E402

read = lambda *p: open(os.path.join(ROOT, *p), encoding='utf-8').read()
CODE, SHARP = read('tacticsetup.py'), read('plugin', 'Outlier', 'TacticSetup.cs')
MINE = [p for p in engine.PATCHES if p[1].startswith('Set-up:')]


def test_at_16_9_fms_page_stays():
    class Ctx: aspect = '16:9'; env = None
    assert len(MINE) == 7 and all(isinstance(fn(Ctx()), engine.Unused) for _, _, fn in MINE)


def test_the_plugin_looks_for_names_that_are_there():
    wanted = set(re.findall(r'"(OlrSetup\w+)"', SHARP)); given = set(re.findall(r"'(OlrSetup\w+)'", CODE))
    assert len(wanted) > 8 and wanted <= given


def test_every_class_has_a_rule_and_every_rule_is_used():
    rules = re.sub(r'/\*.*?\*/', '', read('skin', 'outlier', 'styles', 'tactics.uss'), flags=re.S)
    assert set(re.findall(r"'(olr-su[a-z-]*)'", CODE)) == set(re.findall(r'\.(olr-su[a-z-]*)', rules))


def test_the_cards_fill_their_rows():
    # the box at the left on Nathan's screen: 2,026 less the one at the right, its outline, its margin and FM's scroll bar
    room = 2026 - su.SIDE - su.GAP - 2 - 16
    assert 3 * (su.WIDE_CARD + su.BETWEEN) <= room and 4 * (su.CARD + su.BETWEEN) <= room and 9 * (su.SHAPE_CARD + su.SHAPE_BETWEEN) <= room
    # recommended and other styles end at the same line
    assert abs(3 * (su.WIDE_CARD + su.BETWEEN) - 4 * (su.CARD + su.BETWEEN)) <= 1
    assert su.STYLE_PICTURE[1] + 22 <= su.CARD_HIGH and su.SHAPE_PICTURE[1] + 10 + 2 * 13 * 1.45 <= su.SHAPE_HIGH


def test_each_new_part_has_numbers_of_its_own():
    # the rids each patch gives out: a template never holds two patches', and none reaches into the next one's
    starts = sorted(int(x) for x in re.findall(r'1792\d{6}', CODE)); assert len(starts) == 7 and all(b - a >= 10000 for a, b in zip(starts, starts[1:]))


def test_the_plugin_part_can_be_switched_off():
    assert 'new("TacticSetup"' in read('plugin', 'Outlier', 'Settings.cs') and 'Settings.On("TacticSetup")' in SHARP
    for f, call in (('Fade.cs', 'TacticSetup.Turned('), ('Probe.cs', 'TacticSetup.Tick('), ('MatchLoadFade.cs', 'TacticSetup.NewSave(')): assert call in read('plugin', 'Outlier', f)
