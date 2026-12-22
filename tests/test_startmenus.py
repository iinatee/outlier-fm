"""The start menu's list (startmenus.py). That a patch fits FM's own templates shows in the patch run: anything it was not
written for is a SKIP and stays FM's."""
import os, sys

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
import patches  # noqa: F401  (loads every patch module in its own order)
import startmenus as S

ONLINE = ['MarketingBanner', 'MainMenuOnline', 'MainMenuLoadGame', 'MainMenuStartNewCareerNationalTeam', 'MainMenuStartNewCareer',
          'MainMenuStartNewCareerShuffleDraft']
OFFLINE = ['MainMenuStore', 'MainMenuManagerProfiles', 'MainMenuStartNewCareer', 'MainMenuLoadGame']


def test_the_list_has_every_tile_once_and_no_empty_row():
    for tiles in (ONLINE, OFFLINE, ONLINE + ['LoadMostRecentSave'], OFFLINE + ['LoadMostRecentSave']):
        plan = S.menu_plan(tiles)
        assert sorted(p[0] for p in plan) == sorted(tiles)
        y = 0
        for _, x, top, w, h in plan: assert (x, top, w) == (0, y, S.MENU_COLUMNS); y += h


def test_the_last_career_comes_first_and_new_game_after_it():
    assert [p[0] for p in S.menu_plan(ONLINE + ['LoadMostRecentSave'])][:3] == ['LoadMostRecentSave', 'MainMenuStartNewCareer', 'MainMenuLoadGame']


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
    for f in glob.glob(os.path.join(root, '*.py')):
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
