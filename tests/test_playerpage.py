"""The player's Overview page under its header (playerpage.py): that its tiles fill the page, its lists show whole rows and its
patches come after those they build on. That each fits FM's own templates shows in the patch run (a SKIP stays FM's)."""
import inspect, os, re, sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.join(ROOT, 'builder'))
import engine
import patches
import playerpage as P
import popup
import rework


def test_no_two_tiles_of_the_page_overlap_and_the_right_column_has_no_gap():
    cells = [(cx, cy) for _, _, x, y, w, h in patches.OVERVIEW_PLAN for cx in range(x, x + w) for cy in range(y, y + h)]
    assert len(cells) == len(set(cells)) and max(x for x, _ in cells) == 19
    career, happy = (next(p for p in patches.OVERVIEW_PLAN if p[0] == n) for n in ('CareerStats', 'Happiness'))
    assert career[3] + career[5] == happy[3] and career[2] == happy[2]
    for tile, _, size in patches.OVERVIEW_SIZES: assert size in [p[4:6] for p in patches.OVERVIEW_PLAN if p[1] == tile]      # what FM lacks is what the page asks


def test_forms_columns_and_five_rows_fit_the_tile():
    """a tile of 8 of the page's 20 columns and 4 rows (312 high): 24 of padding, 48 of title and foot"""
    fixed = sum(w or 0 for _, w in P.FORM_COLS)
    assert 640 - 24 - fixed >= 150                              # 16:9: crest, a long club name, (H)
    assert 5 * P.FORM_ROW + 30 + 22 <= 312 - 48
    assert set(P.KEEPER) < {n for n, _ in P.FORM_COLS}


def test_the_names_keep_the_room_in_season_and_career_stats():
    for cols in (rework.SEASON_STATS_COLS, rework.SEASON_KEEPER_COLS): assert 806 - 24 - sum(cols.values()) >= 260         # "CONMEBOL World Cup Qualifiers"
    for kind in ('goals', 'clean-sheets'):
        assert 395 - 24 - sum(w for c, w in rework.CAREER_COLS.items() if c not in {'goals', 'clean-sheets'} - {kind}) >= 170     # crest, "Roda JC Kerkrade", cut at 146 in the game


def test_the_pop_ups_season_stats_holds_four_competitions_and_every_column():
    """the small tile, 312 by 148, as measured in the game (dump of 14 Dec): the contents start 34.1 down with 8 under them and 289 across"""
    shown = ('total-apps', 'gls', 'asts', 'player-of-match', 'average-rating')
    assert 65 + sum(rework.SEASON_STATS_COLS[c] for c in shown) <= 288.8      # FM gives the competition 65 at least, or leaves the last column out
    row = round(popup.SEASON_ROW * 1.5234375) / 1.5234375                # FM puts a row on whole dots
    left = 148.3 - 34.1 - 7.9 + popup.SEASON_UP - 20.3 - (row + 1.4)      # the headings, the total and its line
    assert 4 * row <= left < 4 * row + 2                                 # four whole rows, and nothing to be seen of a fifth


def test_the_attributes_panels_columns_fit_and_the_last_shows_at_21_9_only():
    """2,039 and 1,658 across, 24 of them the panel's padding; the positions take 380, each of the two lines 25"""
    left = 380 + 2 * 25; ask = lambda *w: sum(x - 30 for x in w)
    assert left + P.TABLE + P.STATE['21:9'] + P.SIDE <= 2039 - 24 and left + P.TABLE + P.STATE['16:9'] <= 1658 - 24
    assert left + ask(P.TABLE, P.STATE['16:9'], P.SIDE) > 1658 - 24                # FM leaves the last out there


def test_every_pro_and_con_is_in_view_at_once():
    """The owner 23 Dec 16:02: "I don't want them to scroll. Pros on left cons on right". Two halves, each with rows of discs"""
    assert P.PRO_COLS * P.PRO_W <= P.HALF_W and P.DISC + 4 <= P.PRO_W
    over = 474 - 16 - 21 - 10 - 6 - 24 - 3 * 40                                    # the headings and the person's three facts
    assert 5 * P.PRO_W <= over                                                      # 25 of a kind, without the squad list
    assert (over - 3 * P.PRO_W - 10 - 24) // P.SQUAD_H >= 4                          # twelve, as Borowicz had: four of the squad under them


def test_the_squad_lists_rows_are_as_high_as_the_plugin_takes_them_for():
    rule = open(os.path.join(ROOT, 'plugin', 'Outlier', 'ProConRule.cs'), encoding='utf-8').read()
    assert float(re.search(r'RowH = ([\d.]+)f', rule).group(1)) == P.SQUAD_H
    names = open(os.path.join(ROOT, 'plugin', 'Outlier', 'ProCon.cs'), encoding='utf-8').read(); src = inspect.getsource(P)
    for n in ('OlrProsCons', 'OlrSquad', 'OlrSquadPlace', 'OlrSquadRoom', 'OlrSquadList', 'OlrSquadRow', 'OlrProCon', 'OlrProShort', 'OlrProLong'): assert f'"{n}"' in names and f"'{n}'" in src, n
    # Unity reads a name only with its flag, which _set writes and Build.names doesn't (0.17's first build: the hint and the list would never have started)
    for n in ('OlrProsCons', 'OlrSquad', 'OlrSquadPlace', 'OlrSquadRoom', 'OlrSquadList'): assert re.search(rf"_set\(t, \w+, name='{n}'", src), n


def test_the_places_of_the_hidden_attributes():
    """The switch is the plugin's (HiddenView.cs), which finds its places by name; FM's page stays as it was while they are empty"""
    view = open(os.path.join(ROOT, 'plugin', 'Outlier', 'HiddenView.cs'), encoding='utf-8').read(); src = inspect.getsource(P.state)
    for n in ('OlrHiddenBar', 'OlrHidden', 'OlrProsCons', 'OlrProfileHead', 'OlrProfileLine'): assert f'"{n}"' in view and f"'{n}'" in src, n
    assert "_set(t, r, name=name); ink.put(r, display='none'" in src and "if not wide: ink.put(says, display='none'" in src
    # What isn't shown is never walked through (Census.cs), and the switch isn't until there are numbers: it is found by what stands beside it and is shown. 0.49.0 waited for the switch itself
    wants = re.search(r'bool Wants\(string nm\) => (.*);', view).group(1); assert 'Icons' in wants and 'Head' in wants and 'BarName' not in wants
    walk = open(os.path.join(ROOT, 'plugin', 'Outlier', 'Census.cs'), encoding='utf-8').read(); line = next(l for l in walk.splitlines() if 'HiddenView.Wants' in l); assert line.strip().startswith('if (')      # the pros and cons want the icons too
    # 21:9: the switch, eight rows, the person's three facts and three of the squad
    rule = open(os.path.join(ROOT, 'plugin', 'Outlier', 'HiddenRule.cs'), encoding='utf-8').read(); high = float(re.search(r'RowH = ([\d.]+)f', rule).group(1))
    assert 474 - 16 - 34 - 8 * high - (6 + 24 + 3 * 40) - (10 + 24) >= 3 * P.SQUAD_H
    # 16:9: in the chart's room, which has at least 180 (below) and its margins; four rows of icons there
    assert 8 * high <= 180 and 4 * P.PRO_W + 33 <= 180 + 24 and 4 * 38 <= P.HALF_169


def test_the_squad_list_is_asked_for_with_all_fm_needs():
    """0.17: FM never sent the ask for the list, as nothing said "in possession or out", and the box stayed empty at every player"""
    src = inspect.getsource(P.state); at = src.index("name='OlrSquad'")
    for k in ("team='human.team'", "report='person.PlayerReportForContextTeam'", "inpossession='const.True'"): assert k in src[at:at + 200], k


def test_what_is_set_on_fms_lists_counts():
    """Unity skips a value without its flag: popup._set gives it. In 0.15 the pros' list was told to lie flat without one, and scrolled"""
    src = inspect.getsource(P)
    for name in ('Direction', 'ScrollViewMode', 'FixedElementSize', 'Columns'): assert not re.search(rf"update\([^\n]*'?{name}\b", src), name


def test_the_profile_chart_keeps_its_height_under_the_ratings():
    for shape, traits in (('21:9', 0), ('16:9', 98)): assert 474 - 16 - 29 - 35 - 16 - P.BARS[shape] - traits >= 180


def test_its_patches_come_after_those_of_the_same_templates():
    order = [(f.__module__, f.__name__) for _, _, f in engine.PATCHES]
    mine = [i for i, (m, _) in enumerate(order) if m == 'playerpage']
    assert len(mine) == 13 and all(order.count(order[i]) == 1 for i in mine)
    for before in (('patches', 'form_card'), ('patches', 'form_tiles_cards'), ('overview', 'tooltip')): assert order.index(before) < min(mine)
