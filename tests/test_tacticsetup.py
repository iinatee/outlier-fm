"""tacticsetup.py: what can be checked without FM's files"""
import itertools
import os
import re
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.join(ROOT, 'builder'))
import engine  # noqa: E402
import patches  # noqa: E402,F401
import tacticsetup as su  # noqa: E402

read = lambda *p: open(os.path.join(ROOT, *p), encoding='utf-8').read()
CODE, SHARP = read('builder', 'tacticsetup.py'), read('plugin', 'Outlier', 'TacticSetup.cs')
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
    # the box at the left on the owner's screen: 2,026 less the one at the right, its outline, its margin and FM's scroll bar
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
    for f, call in (('Fade.cs', 'TacticSetup.Turned('), ('Probe.cs', 'TacticSetup.Tick('), ('SaveLoad.cs', 'TacticSetup.NewSave(')): assert call in read('plugin', 'Outlier', f)


# ---- Load Tactic at a club without tactics closed FM (0.45.0, 27 Dec 2026)
def fms_load_window():
    return [(None, b'to -1 first')] + [(su.INTO_AS, su.into(way, ((su.SECOND, turned),))) for way, turned in (('const.One', True), ('const.Two', False))]


FACTS = ('tactic.HasTactic', 'tactic.TacticSlot2Valid')
KNOWN = {su.into(value, asked): (at, asked) for value, at in (('const.Zero', 0), ('const.One', 1), ('const.Two', 2)) for n in (1, 2)
         for asked in itertools.product([(k, turned) for k in FACTS for turned in (True, False)], repeat=n)}


def target(functions, slot, tactics, order=('slot',) + FACTS):
    """where the window ends up, with that many tactics at the club, when FM knows its values in this order: the worst case, in which a
    setter does not wait for all of them, takes what is not known yet for false and runs again only when a value of its own comes in"""
    true = {'slot': slot, 'tactic.HasTactic': tactics > 0, 'tactic.TacticSlot2Valid': tactics > 1}
    now, at = {'slot': -1, **dict.fromkeys(FACTS, False)}, -1
    for came in order:
        now[came] = true[came]
        for guid, given in functions:
            if guid is None: continue
            to, asked = KNOWN[given]
            if came in ('slot', *(k for k, _ in asked)) and now['slot'] > -1 and all(now[k] != turned for k, turned in asked): at = to
    return at


def test_a_first_tactic_is_never_loaded_over_one_that_is_not_there():
    fms = fms_load_window(); assert target(fms, 0, 0) == 1                                    # as FM has it: the second place, with the first one empty
    ours = su.first_place(fms)
    for order in itertools.permutations(('slot',) + FACTS):
        assert [target(ours, 0, n, order) for n in (0, 1, 2)] == [0, 1, 2], order             # one more: the next place that is free
        assert [target(ours, -1, n, order) for n in (0, 1, 2)] == [-1] * 3, order             # in place of the one in use: left to FM


def test_the_place_in_use_is_one_that_is_there():
    # FM starts with -1 and says -1 for a club without tactics: the load that closed FM asked for exactly that
    fms = [(su.A_OR_B, b'\x05' + b''.join(su.path_vf_arg(x) for x in ('tactic', 'tactic.CurrentTacticSlot', 'const.MinusOne', 'currentTacticSlot')) + su.arg(su.BOOL_T, b'\x00'))]
    (guid, given), = su.in_use(fms)
    assert guid == su.INTO_AS and given == su.into('tactic.CurrentTacticSlot', (('tactic.HasTactic', False),), 'currentTacticSlot', 'tactic.CurrentTacticSlot')
    assert "first['m_serializedData'] = 'Int|0|'" in CODE
    import pytest
    with pytest.raises(su.Unexpected): su.in_use([])


def test_the_plugin_knows_the_button_that_loads():
    # the set-up page is left once FM's window was closed by this button (TacticLoaded.cs), so both have to call it the same
    sharp = read('plugin', 'Outlier', 'TacticLoaded.cs')
    assert "button['name'] = 'OlrLoadThis'; button['name_UxmlAttributeFlags'] = 1" in CODE and 'Button = "OlrLoadThis"' in sharp and f'Window = "{su.LOADS}"' in sharp


def test_no_figure_of_the_clubs_tactics_is_kept_open():
    # FM works a figure out as an ask for it is opened and gives the old one while anybody has it open: 0.46.0 and 0.46.1 kept theirs open and never heard of the loaded tactic
    figures = ('TacticCount', 'CurrentTacticSlot', 'HasTactic', 'IsCreatingTactic', 'TacticCreatorCurrentStage', 'TacticSlot')
    sharp = read('plugin', 'Outlier', 'TacticLoaded.cs')
    assert all(re.search(r'\ba\.(Num|Yes|Text)\(_tactics, \$?"' + f, sharp) for f in figures) and 'new Pulse(' in sharp and 'ClubAsk ask' not in sharp
    assert not any(f'"{f}' in SHARP for f in figures)


def test_another_window_of_fms_is_not_touched():
    import pytest
    with pytest.raises(su.Unexpected): su.first_place(fms_load_window()[:2])


def test_the_button_adds_a_tactic_and_replaces_none():
    was = b'\x01\x01\x01\x01\x01' + (4 + 33 + 2).to_bytes(4, 'little') + b'head' + su.pair('slot', 'const.MinusOne') + b'\x00\x00'
    now = su.adding(was)
    assert su.pair('slot', 'const.Zero') in now and b'MinusOne' not in now and now.endswith(b'\x00\x00')
    assert int.from_bytes(now[5:9], 'little') == int.from_bytes(was[5:9], 'little') - 4 and len(now) == len(was) - 4
