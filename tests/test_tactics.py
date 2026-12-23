"""tactics.py: what can be checked without FM's files"""
import os
import re
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, ROOT)
import engine  # noqa: E402
import patches  # noqa: E402,F401
import tactics  # noqa: E402

MINE = [p for p in engine.PATCHES if p[2].__module__ == 'tactics' or getattr(p[2], '__wrapped__', None) and p[2].__wrapped__.__module__ == 'tactics']


def test_the_patch_that_empties_fms_block_is_the_last():
    assert MINE[-1][1].startswith('Player instructions: the role and who the instructions are for')


def test_at_16_9_fms_screens_stay():
    class Ctx: aspect = '16:9'; env = None
    assert MINE and all(isinstance(fn(Ctx()), engine.Unused) for _, _, fn in MINE)


def test_any_one_screen_can_be_left_as_fms(monkeypatch):
    class Ctx: aspect = '21:9'
    for screen in ('Team instructions', 'Player instructions', 'Roles', 'Tactics', 'Set Pieces', 'Penalties', 'Opposition'):
        monkeypatch.setattr(tactics, 'AS_FM', (screen,))
        its = [fn for _, name, fn in MINE if name.startswith(screen + ':')]
        assert its and all(isinstance(fn(Ctx()), engine.Unused) for fn in its)


def test_every_class_has_a_rule_and_every_rule_is_used():
    code = open(os.path.join(ROOT, 'tactics.py'), encoding='utf-8').read() + open(os.path.join(ROOT, 'plugin', 'Outlier', 'InstructionData.cs'), encoding='utf-8').read()
    rules = re.sub(r'/\*.*?\*/', '', open(os.path.join(ROOT, 'skin', 'outlier', 'styles', 'tactics.uss'), encoding='utf-8').read(), flags=re.S)
    given, styled = set(re.findall(r'olr-ti-[a-z-]*[a-z]', code)), set(re.findall(r'\.(olr-ti-[a-z-]*[a-z])', rules))
    assert given == styled


def test_five_markers_in_a_row_do_not_touch():
    inside = tactics.OP_SIDE - 2 * 14 - 2
    assert inside / 5 >= tactics.OP_MARK


def test_the_columns_leave_room_for_the_names():
    fixed = 60 + 66 + 54                                             # position, rating and advice keep FM's widths (about these)
    room = 2033 - tactics.OP_SIDE - 12 - 30 - 44
    assert fixed + sum(c[0] for c in tactics.OP_COLUMNS.values()) <= room


def test_an_instruction_has_one_number_and_a_number_one_instruction():
    team = [v for k, v in vars(tactics).items() if k in ('PATIENCE SHOTS CROSSING DRIBBLING THROUGH OVERLAP UNDERLAP RECEPTION BUILD_UP GOAL_KICKS GK_SPEED GK_TARGET DIRECTNESS TEMPO '
            'WIDTH ATTACK_CHANGE FREEDOM TIME SET_PIECES ENGAGEMENT LINE PRESS TRAP PREVENT DEFEND_CHANGE BEHAVIOUR TACKLING CROSS').split()]
    assert len(team) == 28 == len(set(team))
    assert sorted(tactics.MOVEMENT + tactics.ON_THE_BALL + tactics.PASSING + tactics.WITHOUT) == list(range(17))


def test_a_player_changing_on_the_card_writes_nothing():
    """FM's list writes the choice it held last into the new player's tactic, unless it is told to keep its place"""
    code = open(os.path.join(ROOT, 'tactics.py'), encoding='utf-8').read()
    lists = [code[m.start():m.start() + 600] for m in re.finditer(r"p\.add\([a-z]+, 'SIRadioGroup', 'OlrChoices', block", code)]
    assert len(lists) == 1 and "'KeepSelectionOnRefresh': 1" in lists[0]


def test_the_chart_finds_the_player_the_card_names():
    """0.11.0: no chart on Player Instructions. player_scope names the player on a BindingRemapper alone, and Fm.Context passes those
    by unless it is told to ask them; it is to go no higher, where a page of FM's names the manager."""
    code = open(os.path.join(ROOT, 'plugin', 'Outlier', 'InstructionData.cs'), encoding='utf-8').read()
    asks = re.findall(r'(\S*Fm\.Context\(.*\));', code)
    assert asks and all(re.fullmatch(r'Fm\.Rewrap\(Fm\.Context\(_host, "person", out _, true, Above\(_host\)\)\)', a) for a in asks)


def test_both_sides_fit_on_the_roles_card():
    side = tactics.ROLE_SIDE + 2 * 16 + 2                   # with the padding and edge of its box
    assert 2 * side + 12 + 2 * 16 <= tactics.ROLES_WIDE <= 2061
    assert tactics.ROLES_HIGH + tactics.HEAD_HIGH < 889


def test_only_one_list_of_places_writes_the_place():
    """the roles card shows FM's block twice: the list of places is taken out of it and stands once in the card's bar"""
    code = open(os.path.join(ROOT, 'tactics.py'), encoding='utf-8').read()
    assert code.count("'dropdown-base-regular-trailing-icon-label'), margin_left=14.0") == 1
