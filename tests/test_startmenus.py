"""The start menu's list (startmenus.py). That a patch fits FM's own templates shows in the patch run: anything it was not
written for is a SKIP and stays FM's."""
import os, sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), 'builder'))
import patches  # noqa: F401  (loads every patch module in its own order)
import startmenus as S

ONLINE = ['MarketingBanner', 'MainMenuOnline', 'MainMenuLoadGame', 'MainMenuStartNewCareerNationalTeam', 'MainMenuStartNewCareer',
          'MainMenuStartNewCareerShuffleDraft']
OFFLINE = ['MainMenuStore', 'MainMenuManagerProfiles', 'MainMenuStartNewCareer', 'MainMenuLoadGame']


def test_the_choices_stand_in_one_row_under_the_last_career():
    plan = S.menu_plan(ONLINE + ['LoadMostRecentSave'])
    assert [(p[0], p[2]) for p in plan] == [('LoadMostRecentSave', 0), ('MainMenuLoadGame', 7), ('MainMenuStartNewCareer', 7), ('MainMenuOnline', 7)]
    for tiles in (ONLINE, OFFLINE, ONLINE + ['LoadMostRecentSave'], OFFLINE + ['LoadMostRecentSave']):
        plan = S.menu_plan(tiles); assert not _overlaps(plan) and max(x + w for _, x, _, w, _ in plan) <= S.MENU_COLUMNS
        assert sorted({r for _, _, y, _, h in plan for r in range(y, y + h)}) == list(range(max(y + h for _, _, y, _, h in plan)))      # no empty row


def test_every_choice_but_the_ones_reached_elsewhere_stays():
    """the draft and the national team are under Start New Game, the manager profiles have a button of their own; FM's advertising banner went"""
    for tiles in (ONLINE, OFFLINE): assert {p[0] for p in S.menu_plan(tiles)} == set(tiles) - set(S.LEFT_OUT)
    assert set(S.LEFT_OUT) == {'MarketingBanner', 'MainMenuStartNewCareerShuffleDraft', 'MainMenuStartNewCareerNationalTeam', 'MainMenuManagerProfiles'}


def test_without_a_career_a_new_one_comes_first():
    assert [p[0] for p in S.menu_plan(ONLINE)][:2] == ['MainMenuStartNewCareer', 'MainMenuLoadGame']


def test_a_menu_with_a_tile_we_do_not_know_stays_fms():
    assert S.menu_plan(ONLINE + ['SomethingNew']) is None


def _overlaps(plan):
    cells = [(cx, cy) for _, x, y, w, h in plan for cx in range(x, x + w) for cy in range(y, y + h)]
    return len(cells) != len(set(cells))


def test_ways_to_start_never_run_off_the_page():
    tiles = list(S.JOURNEY_ROWS)
    for n in range(1, len(tiles) + 1):
        for aspect, wide in (('21:9', 27), ('16:9', 20)):
            plan = S.journey_plan(tiles[:n], S.JOURNEY_COLUMNS[aspect])
            assert [p[0] for p in plan] == tiles[:n] and not _overlaps(plan)
            assert max(y + h for _, _, y, _, h in plan) <= 9 and max(x + w for _, x, _, w, _ in plan) <= wide
    assert S.journey_plan(tiles + ['SomethingNew']) is None


SETUP = ['StartingClubAndDateSummary', 'DatabaseSummary', *S.SETTINGS]
ADVANCED = ['AdvancedStartLeague', 'AdvancedStartBottom', 'GameStartDate', *S.SETTINGS]


def test_setup_pages_fill_ten_rows_of_twenty_columns():
    for tiles in (SETUP, ADVANCED):
        plan = S.setup_plan(tiles)
        assert sorted(p[0] for p in plan) == sorted(tiles) and not _overlaps(plan)
        assert sum(w * h for _, _, _, w, h in plan) == 200          # every cell used: FM closes up empty ones


def test_only_one_tile_in_a_row_of_cells_may_grow():
    for tiles in (SETUP, ADVANCED):
        plan = S.setup_plan(tiles)
        for row in range(10): assert sum(t in S.WIDE for t, _, y, _, h in plan if y <= row < y + h) == 1


def test_setup_pages_with_other_tiles_stay_fms():
    assert S.setup_plan(SETUP[1:]) is None and S.setup_plan(SETUP + ['SomethingNew']) is None


def test_no_patch_module_imports_patches():
    """patches.py runs as a script, so importing it from a patch module loads it again and every patch in it runs twice"""
    import glob, os, re
    root = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
    for f in glob.glob(os.path.join(root, 'builder', '*.py')):
        s = open(f, encoding='utf-8').read()
        if '@patch(' in s and not f.endswith(('patches.py', 'engine.py')):
            assert not re.search(r'^\s*(from patches import|import patches)', s, re.M), os.path.basename(f)


def test_no_rule_ends_in_a_class_every_page_has():
    """FM looks at a rule for each element that has its last class, so none may end in a text's or a plain box's"""
    import os, re
    root = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
    css = re.sub(r'/\*.*?\*/', '', open(os.path.join(root, 'skin/outlier/styles/startmenus.uss'), encoding='utf-8').read(), flags=re.S)
    for group in re.findall(r'([^{}]+)\{', css):
        for sel in group.split(','):
            last = re.split(r'\s*>\s*|\s+', sel.strip())[-1]
            assert not re.match(r'\.(sitext|body-|flex-)|SIVisible|SIText|VisualElement|TemplateContainer', last), sel.strip()


def test_shuffle_draft_saves_keep_fms_preferences_tile():
    assert S.SETUP_SIZE_FROM['PreferencesFMMenu'] == (2, 1)       # 4 x 2 is also on the FM menu inside those saves


def test_words_inside_fms_buttons_stand_left():
    """FM's button style centres every text inside it, so on 0.30 each line of a setting stood in the middle of its own box"""
    import os, re
    root = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
    css = open(os.path.join(root, 'skin/outlier/styles/startmenus.uss'), encoding='utf-8').read()
    b = 'layout-tile-interaction-button'
    for sel in (f'.olr-set .{b}.{b}.{b}', '.olr-row-lead', '.olr-row-more', '.olr-pick-name'):
        rules = re.findall(r'(?:^|[,}]\s*)' + re.escape(sel) + r' \{([^}]*)\}', css, re.M)
        assert any('-unity-text-align: middle-left' in r for r in rules), sel


class _Rows:
    """as much of a template as league_rows reads"""
    def __init__(self, *classes): self.refs = {i: {'data': {'m_Classes': list(c)}} for i, c in enumerate(classes)}; self.saved = 0
    def save(self): self.saved += 1


def test_a_row_of_leagues_is_as_high_as_its_drop_down_and_a_little():
    big, gap = 'padding-vertical-global-padding-large', 'margin-bottom-global-gap-regular'
    t = {n: _Rows([big], [big, 'align-items-center'], [gap], []) for n in S.ROW_CELLS}
    ctx = type('C', (), {'tree': staticmethod(t.get)})
    S.league_rows(ctx)
    for x in t.values():
        c = [r['data']['m_Classes'] for r in x.refs.values()]
        assert x.saved == 1 and not any(big in k or gap in k for k in c)
        assert 'justify-content-center' in c[1] and 'justify-content-center' not in c[0]


def test_a_grown_choice_covers_no_words_beside_it():
    """the choices stand side by side; at 1.14 the widest must end before the next"""
    import os, re
    root = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
    css = open(os.path.join(root, 'skin/outlier/styles/startmenus.uss'), encoding='utf-8').read()
    big = max(float(x) for x in re.findall(r'scale: ([\d.]+) [\d.]+;', css)); words = {'Load Game': (120, 53), 'Start New Game': (180, 48)}      # wide, and room to the next (his picture of 0.33)
    assert 1.1 < big < 1.2 and all(w * (big - 1) < room - 15 for w, room in words.values())


def test_only_the_continue_box_is_the_button():
    """FM's button is as large as the box drawn in it, so the club, the date and the form above it take no click (owner on 0.34)"""
    import os, re
    root = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
    css = open(os.path.join(root, 'skin/outlier/styles/startmenus.uss'), encoding='utf-8').read()
    rule = lambda sel: re.search(r'^' + re.escape(sel) + r' \{([^}]*)\}', css, re.M).group(1)
    b = rule('.olr-career-button.olr-career-button.olr-career-button')
    assert 'width: 360px' in b and 'height: 72px' in b and 'flex-grow' not in b and 'height: 100%' not in b
    assert 'overflow: visible' in b                             # FM's button cuts off what sticks out, and the box grows under the mouse
    code = open(os.path.join(root, 'builder', 'startmenus.py'), encoding='utf-8').read()
    assert "go = _ve(t, press, ['olr-primary']" in code and 'move(t, words, home' in code
