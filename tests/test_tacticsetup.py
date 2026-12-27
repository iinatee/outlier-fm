"""tacticsetup.py: what can be checked without FM's files"""
import itertools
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
    assert len(MINE) == 8 and all(isinstance(fn(Ctx()), engine.Unused) for _, _, fn in MINE)


def test_the_plugin_looks_for_names_that_are_there():
    wanted = set(re.findall(r'"(OlrSetup\w+)"', SHARP)); given = set(re.findall(r"'(OlrSetup\w+)'", CODE))
    if "f'OlrSetupPicked{step}'" in CODE: given.add('OlrSetupPicked')         # one a step: the number is put behind it on both sides
    assert len(wanted) > 8 and wanted <= given


def test_every_class_has_a_rule_and_every_rule_is_used():
    rules = re.sub(r'/\*.*?\*/', '', read('skin', 'outlier', 'styles', 'tactics.uss'), flags=re.S)
    assert set(re.findall(r"'(olr-su[a-z-]*)'", CODE)) == set(re.findall(r'\.(olr-su[a-z-]*)', rules))


def test_the_cards_fill_their_rows():
    # the box at the left on Nathan's screen: 2,026 less the one at the right, its outline, its margin and FM's scroll bar
    room = 2026 - su.SIDE - su.GAP - 2 - 16
    assert 4 * (su.CARD + su.BETWEEN) <= room and 5 * (su.SHAPE_CARD + su.BETWEEN) <= room
    # a picture and the words' room fit the card's height; three rows of cards and two headings the page's
    assert su.STYLE_PICTURE[1] + 22 <= su.CARD_HIGH and su.SHAPE_PICTURE[1] + 22 <= su.CARD_HIGH
    assert su.STYLE_SAYS + 2 * 20 + 3 * 18 <= su.CARD_HIGH - 22
    assert 3 * (su.CARD_HIGH + su.BETWEEN) + 32 + 34 + 12 <= 856 - su.STRIP - su.GAP - su.BAR - 2


def test_no_button_writes_a_word_of_its_own():
    # FM's button writes its StaticText over what is in it: "Cancel" stood on "Load Tactic" in 0.32.0
    # and its translated word (BindTextFunction) comes back after an empty StaticText: still "Cancel" in 0.34.0
    part = CODE[CODE.index('def wordless('):]; part = part[:part.index('\ndef ')]
    assert "'StaticText'" in part and "'BindTextFunction'" in part and CODE.count('wordless(p, ') >= 3


def test_each_new_part_has_numbers_of_its_own():
    # the rids each patch gives out: a template never holds two patches', and none reaches into the next one's
    starts = sorted(int(x) for x in re.findall(r'1792\d{6}', CODE)); assert len(starts) == 7 and all(b - a >= 10000 for a, b in zip(starts, starts[1:]))


def test_the_plugin_part_can_be_switched_off():
    assert 'new("TacticSetup"' in read('plugin', 'Outlier', 'Settings.cs') and 'Settings.On("TacticSetup")' in SHARP
    for f, call in (('Fade.cs', 'TacticSetup.Turned('), ('Probe.cs', 'TacticSetup.Tick('), ('MatchLoadFade.cs', 'TacticSetup.NewSave(')): assert call in read('plugin', 'Outlier', f)


# ---- Load Tactic at a club without tactics closed FM (0.45.0, 27 Dec 2026)
def fms_load_window():
    """the place a tactic is loaded into, as FM's window works it out: [target if ...]"""
    return [(None, b'to -1 first')] + [(su.INTO_AS, su.into(way, su.GREATER, ((su.SECOND, turned),))) for way, turned in (('const.One', True), ('const.Two', False))]


def target(functions, slot, tactics):
    """what the window ends up asking FM for, with that many tactics at the club"""
    numbers = {'const.MinusOne': -1, 'const.Zero': 0, 'const.One': 1, 'const.Two': 2, 'slot': slot}
    facts = {'tactic.HasTactic': tactics > 0, 'tactic.TacticSlot2Valid': tactics > 1}
    at, steps = None, 0
    for guid, given in functions:
        if guid is None: at = -1; continue
        for value in numbers:
            for how, holds in ((su.GREATER, slot > -1), (su.AT_LEAST, slot >= -1)):
                for n in (1, 2):
                    for asked in itertools.product([(k, turned) for k in facts for turned in (True, False)], repeat=n):
                        if given == su.into(value, how, asked) and holds and all(facts[k] != turned for k, turned in asked): at = numbers[value]; steps += 1
    assert steps <= 1, 'two answers at once: which one stands would be chance'
    return at


def test_a_first_tactic_is_never_loaded_over_one_that_is_not_there():
    fms = fms_load_window(); assert target(fms, -1, 0) == -1 and target(fms, 0, 0) == 1       # as FM has it: over the one in use, or into the second place
    ours = su.first_place(fms)
    assert [target(ours, slot, 0) for slot in (-1, 0)] == [0, 0]                              # none yet: the first place, however the window was opened
    for tactics in (1, 2):                                                                    # with a tactic: as FM has it
        for slot in (-1, 0): assert target(ours, slot, tactics) == target(fms, slot, tactics)


def test_another_window_of_fms_is_not_touched():
    import pytest
    with pytest.raises(su.Unexpected): su.first_place(fms_load_window()[:2])


def test_the_button_adds_a_tactic_and_replaces_none():
    was = b'\x01\x01\x01\x01\x01' + (4 + 33 + 2).to_bytes(4, 'little') + b'head' + su.pair('slot', 'const.MinusOne') + b'\x00\x00'
    now = su.adding(was)
    assert su.pair('slot', 'const.Zero') in now and b'MinusOne' not in now and now.endswith(b'\x00\x00')
    assert int.from_bytes(now[5:9], 'little') == int.from_bytes(was[5:9], 'little') - 4 and len(now) == len(was) - 4
