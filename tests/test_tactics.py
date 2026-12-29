"""tactics.py: what can be checked without FM's files"""
import os
import re
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.join(ROOT, 'builder'))
import engine  # noqa: E402
import patches  # noqa: E402,F401
import tactics  # noqa: E402

MINE = [p for p in engine.PATCHES if p[2].__module__ == 'tactics' or getattr(p[2], '__wrapped__', None) and p[2].__wrapped__.__module__ == 'tactics']


def test_the_patch_that_empties_fms_block_is_the_last():
    assert MINE[-1][1].startswith('Player instructions: the role and who the instructions are for')


def test_at_16_9_only_what_fits_there_is_ours():
    class Ctx: aspect = '16:9'; env = None; objs = {}
    def at_work(fn):
        try: return not isinstance(fn(Ctx()), engine.Unused)
        except Exception: return True                                          # it looks for FM's files
    assert {name.split(':')[0] for _, name, fn in MINE if at_work(fn)} == {'Tactics', 'Tactics markers', 'Roles'}
    assert tactics.ROLES_WIDE + 40 <= 1680 < tactics.PLAYER_WIDE + 40          # a card with room beside it


def test_any_one_screen_can_be_left_as_fms(monkeypatch):
    class Ctx: aspect = '21:9'
    for screen in ('Team instructions', 'Player instructions', 'Roles', 'Tactics', 'Tactics markers', 'Set Pieces', 'Penalties', 'Opposition'):
        monkeypatch.setattr(tactics, 'AS_FM', (screen,))
        its = [fn for _, name, fn in MINE if name.startswith(screen + ':')]
        assert its and all(isinstance(fn(Ctx()), engine.Unused) for fn in its)


def test_every_class_has_a_rule_and_every_rule_is_used():
    code = open(os.path.join(ROOT, 'builder', 'tactics.py'), encoding='utf-8').read() + open(os.path.join(ROOT, 'plugin', 'Outlier', 'InstructionData.cs'), encoding='utf-8').read()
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
    assert sorted(n for _, l in tactics.THEMES + tactics.WITHOUT for n in l) == list(range(17))


def test_a_player_changing_on_the_card_writes_nothing():
    """FM's list writes the choice it held last into the new player's tactic, unless it is told to keep its place"""
    code = open(os.path.join(ROOT, 'builder', 'tactics.py'), encoding='utf-8').read()
    lists = [code[m.start():m.start() + 600] for m in re.finditer(r"p\.add\([a-z]+, 'SIRadioGroup', 'OlrChoices', block", code)]
    assert len(lists) == 1 and "'KeepSelectionOnRefresh': 1" in lists[0]


def test_the_chart_finds_the_player_the_card_names():
    """0.11.0: no chart on Player Instructions. player_scope names the player on a BindingRemapper alone, and Fm.Context passes those
    by unless it is told to ask them; it is to go no higher, where a page of FM's names the manager."""
    code = open(os.path.join(ROOT, 'plugin', 'Outlier', 'InstructionData.cs'), encoding='utf-8').read()
    asks = re.findall(r'(\S*Fm\.Context\(.*\));', code)
    assert asks and all(re.fullmatch(r'Fm\.Rewrap\(Fm\.Context\(_host, "person", out _, true, Above\(_host\)\)\)', a) for a in asks)


def test_both_sides_fit_on_the_roles_card():
    side = tactics.ROLE_SIDE + 2 * tactics.ROLE_PAD + 2                   # with the padding and edge of its box
    assert 2 * side + 12 + 2 * 16 <= tactics.ROLES_WIDE <= 2061
    assert tactics.ROLES_HIGH + tactics.HEAD_HIGH < 889


def test_only_one_list_of_places_writes_the_place():
    """the roles card shows FM's block twice: the list of places is taken out of it and stands once in the card's bar"""
    code = open(os.path.join(ROOT, 'builder', 'tactics.py'), encoding='utf-8').read()
    assert code.count("'dropdown-base-regular-trailing-icon-label'), margin_left=14.0") == 1


def test_the_rows_of_a_players_instructions_are_in_line():
    """each instruction has the height of three choices; a higher one (four choices, or a list of who) may only be the last of its column"""
    high = {tactics.P_WIDTH, tactics.P_TARGET}
    for _, numbers in tactics.THEMES + tactics.WITHOUT: assert not high & set(numbers[:-1])
    room = tactics.PLAYER_HIGH - tactics.HEAD_HIGH + tactics.HEAD_UP - 20.0 - 10.0 - tactics.PHASE_HIGH - 24.0
    for _, numbers in tactics.THEMES: assert 35.0 + len(numbers) * tactics.SLOT + (len(numbers) - 1) * tactics.SLOT_GAP + (31.0 if numbers[-1] in high else 0.0) <= room


def test_each_side_of_the_game_has_its_own_colour():
    css = open(os.path.join(ROOT, 'skin/outlier/styles/tactics.uss'), encoding='utf-8').read(); seen = []
    for side in (True, False):
        rule = re.search(r'\n\.%s \{([^}]*)\}' % tactics.side_class(side), css).group(1)
        names = dict(re.findall(r'(--[\w-]+): (#\w+);', rule)); seen.append(names)
        assert names['--olr-side'] == names['--colours-tactics-base-20'] == names['--buttons-toggle-active-primary-surface']
    assert seen[0].keys() == seen[1].keys() and seen[0]['--olr-side'] != seen[1]['--olr-side']


def test_the_ways_out_of_our_cards():
    """Done sends FM's own message; Cancel stays unseen until the plugin is there to do it, and the plugin looks for what is in the templates"""
    code = open(os.path.join(ROOT, 'builder', 'tactics.py'), encoding='utf-8').read()
    assert code.count('ways_out(p, head)') == 3 and len(tactics.CLOSE) == 14 and "visibility='hidden') if not message" in code
    cancel = open(os.path.join(ROOT, 'plugin', 'Outlier', 'CardCancel.cs'), encoding='utf-8').read()
    code += open(os.path.join(ROOT, 'builder', 'matchinstructions.py'), encoding='utf-8').read()              # a match's Instructions, the third such card
    code += open(os.path.join(ROOT, 'builder', 'playerselect.py'), encoding='utf-8').read()                   # picking a player: PickPlayer.cs hides its crosses the same way
    for name in set(re.findall(r'"(Olr\w+)"', cancel)): assert f"'{name}'" in code, name


def test_the_role_animation_finds_its_place():
    code = open(os.path.join(ROOT, 'builder', 'tactics.py'), encoding='utf-8').read(); draws = open(os.path.join(ROOT, 'plugin', 'Outlier', 'RoleMap.cs'), encoding='utf-8').read()
    for name in ('OlrRoleMap', 'OlrRoleList', 'OlrPlayerHead'): assert f"'{name}'" in code and f'"{name}"' in draws
    assert abs(tactics.MAP_WIDE / tactics.MAP_HIGH - 296 / 456) < 0.001       # FM's proportions: the places are shares of its pitch


def test_the_pencil_is_not_inside_a_button():
    """0.14.0: a button of FM's cuts off what it holds at its edge, and the face's edge is round: half a pencil was left"""
    code = open(os.path.join(ROOT, 'builder', 'tactics.py'), encoding='utf-8').read()
    assert "p.box(holder, 'OlrPencil'" in code and "p.box(r, 'OlrPencil'" not in code


def _colours():
    """the skin's own colours, by theme: {theme: {name: (r, g, b, a)}}; '' is the standard one"""
    sheet = lambda f: re.sub(r'/\*.*?\*/', '', open(os.path.join(ROOT, 'skin/outlier/styles', f), encoding='utf-8').read(), flags=re.S)

    def read(body):
        out = {}
        for name, v in re.findall(r'(--olr-[\w-]+):\s*([^;]+)', body):
            if v[0] == '#': out[name] = tuple(int(v[i:i + 2], 16) for i in (1, 3, 5)) + (1.0,)
            elif v.startswith('rgb'): n = [float(x) for x in re.findall(r'[\d.]+', v)]; out[name] = (*n[:3], n[3] if len(n) > 3 else 1.0)
        return out
    base = read(re.search(r':root \{(.*?)\n\}', sheet('theme.uss'), re.S).group(1)); out = {'': base}
    for name, body in re.findall(r'\.olr-theme-([\w-]+)\s*\{([^}]*)\}', sheet('themes.uss')): out[name] = {**base, **read(body)}
    return out


def test_a_button_without_a_ground_stays_light_under_the_mouse():
    """0.44.0: the colour under the mouse was the panel's own, and only the fade to it was seen. In every theme it must end clearly
    lighter than the panel, and never be lighter on the way there than at the end"""
    css = open(os.path.join(ROOT, 'skin/outlier/styles/tactics.uss'), encoding='utf-8').read()
    light = dict(re.findall(r'(--[\w-]+): var\((--olr-[\w-]+)\)', re.search(r'\.%s \{([^}]*)\}' % tactics.STAYS_LIT, css).group(1)))
    assert light['--buttons-toggle-active-base-hover'] == light['--theme-core-base-surface-base-hover']
    themes = _colours(); assert len(themes) > 30
    for theme, c in themes.items():
        on = lambda v: sum((v[i] * v[3] + c['--olr-raised'][i] * (1 - v[3])) for i in range(3)) / 3
        end = c[light['--buttons-toggle-active-base-hover']]; steps = [tuple(a + (b - a) * k / 10 for a, b in zip((255, 255, 255, 0), end)) for k in range(11)]
        seen = [on(s) for s in steps]
        assert seen[-1] - seen[0] > 12 and max(seen) <= seen[-1] + 1, theme
        assert max(abs(a - b) for a, b in zip(c[light['--colours-tactics-base-00']][:3], c['--olr-action-hover'][:3])) > 12, theme


def test_the_plugin_finds_what_makes_a_tactic_more_intense():
    """the four instructions and the place of their count go by names the plugin looks for (IntensityRule.cs, IntensityMarks.cs)"""
    rule = open(os.path.join(ROOT, 'plugin', 'Outlier', 'IntensityRule.cs'), encoding='utf-8').read()
    marks = open(os.path.join(ROOT, 'plugin', 'Outlier', 'IntensityMarks.cs'), encoding='utf-8').read()
    page = open(os.path.join(ROOT, 'builder', 'tactics.py'), encoding='utf-8').read()
    assert set(re.findall(r'\("(Olr\w+)", "', rule)) == set(tactics.LOADS.values()) and len(tactics.LOADS) == 4
    for name in ('OlrIntensity', 'OlrSides', 'OlrTeamInstructions', 'OlrInPossession', 'OlrOutOfPossession', 'OlrChoices', 'OlrChoice', 'OlrStepsHead', 'OlrSet'):
        assert f'"{name}"' in marks and f"'{name}'" in page, name
