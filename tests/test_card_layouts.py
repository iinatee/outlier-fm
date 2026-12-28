"""Lint for Outlier's card-screen tile layouts in rework.py (no bundles needed). Facts: project memory fm-grid-growth.md
(FM grows tiles from m_minSize, spare columns shared among growable tiles, caps honoured), the B47 crash (two growable
tiles stacked in one column), and templates: a slot draws the template its config names (FM's own slot configs often
carry another size than their template's), and the plans keep that the largest template that fits the slot."""
import copy, os, sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), 'builder'))
import rework as R
from test_match_layouts import _row_widths

LARGE_W, ROWS = 20, 10          # FM's Large compositions are 20 wide; Finances has 10 rows at 3440 (no tab bar)
GRID_3440 = 27                  # card screens at 3440 (pitch 82.03 UI px)
# template sizes of every tile description a slot can show (ClubFinancesCardGridElementSet, 27.2.1 bundle, 19 Dec);
# FinancesFfp's picker also offers Wages and FinanceLeagueSpecific in the same slot
BUDGET = {(2, 1), (2, 2), (4, 2), (4, 4), (4, 6), (4, 8), (6, 4), (6, 6), (6, 8), (8, 4)}
SHIPPED = {'TransferBudget': [BUDGET], 'ScoutingBudget': [BUDGET], 'WageBudget': [BUDGET],
           'FinancesFfp': [{(8, 4), (4, 4), (4, 2), (2, 2), (2, 1)}, {(4, 4), (4, 2), (2, 2)},
                           {(2, 1), (2, 2), (4, 2), (4, 4), (8, 4)}]}
GRAPHS_MAX = 100                # FM's max width for FinancesOverviewGraphs, kept by finances_layout


def _best(sizes, w, h):
    """the template FM draws in a w x h slot: the largest that fits"""
    fit = [s for s in sizes if s[0] <= w and s[1] <= h]
    return max(fit, key=lambda s: (s[0] * s[1], s[0])) if fit else None


def _tiles():
    """(name, x, y, w, h, template, max width, slice) as test_match_layouts' rule reads them; the column is pinned"""
    gx, gy, gw, gh = R.FIN_GRAPHS
    out = [('FinancesOverviewGraphs', gx, gy, gw, gh, None, GRAPHS_MAX, None)]
    out += [(eid, x, y, w, h, cfg, w, None) for eid, (x, y, w, h, cfg) in R.FIN_PLAN.items()]
    return out


def test_finances_covers_its_grid_without_overlap():
    cells = {}
    for name, x, y, w, h, *_ in _tiles():
        for i in range(x, x + w):
            for j in range(y, y + h):
                assert (i, j) not in cells, f'{name} overlaps {cells[(i, j)]} at {i},{j}'
                cells[(i, j)] = name
    assert len(cells) == LARGE_W * ROWS, f'{len(cells)} of {LARGE_W * ROWS} cells'


def test_finances_slots_draw_the_planned_template():
    for eid, (x, y, w, h, cfg) in R.FIN_PLAN.items():
        for sizes in SHIPPED[eid]:
            assert cfg in sizes, f'{eid}: a tile it can show has no {cfg} template'
            assert _best(sizes, w, h) == cfg, f'{eid}: a {w}x{h} slot draws {_best(sizes, w, h)}, not {cfg}'


def test_finances_only_the_graphs_block_grows():
    """B47: never two growable tiles over shared columns. Here every right-column tile is pinned (min = max = slot)."""
    grow = [t for t in _tiles() if t[6] > t[3]]
    assert [t[0] for t in grow] == ['FinancesOverviewGraphs']


def test_finances_row_widths_at_16_9_and_3440():
    for row in range(ROWS):
        tiles = [t for t in _tiles() if t[2] <= row < t[2] + t[4]]
        assert _row_widths(tiles, LARGE_W)[1] == [14, 6], f'row {row} at 20 columns'
        assert _row_widths(tiles, GRID_3440)[1] == [21, 6], f'row {row} at 3440'


# ---- 16:9 plans (docs/release-16x9.md): 20 columns, every tile pinned (min = max = slot), only templates the tiles ship
# (sizes read from FM 27.2.1's tile layouts bundle, 19 Dec 2026)
import menus as M

T_SMALL = {(2, 1), (2, 2), (4, 2), (4, 4), (8, 4)}
T_LIST = {(2, 1), (2, 2), (4, 2), (4, 4), (4, 6), (4, 8), (6, 6), (8, 4)}
SHIPPED_169 = {'MatchReport': T_SMALL, 'PreviousMeetings': T_SMALL, 'CompetitionSiteAboutRules': T_SMALL,
               'Fixtures': T_LIST, 'Results': T_LIST,
               'PlayerStats': {(2, 1), (2, 2), (4, 2), (4, 4), (4, 6), (4, 8), (8, 4)},
               'RiskAssessment': {(2, 2), (4, 2), (4, 4), (8, 4)}, 'RecentlyReturned': {(4, 2), (4, 4), (8, 4)},
               'InjuryPlayerSummary': {(2, 2), (4, 2), (4, 4), (4, 6)}, 'SeasonSummary': {(2, 2), (4, 2), (4, 4), (8, 4)}}


def _plans_169():
    """{layout: (rows, [(tile, x, y, w, h, template or None)])}"""
    fx = [(k, x, y, w, h, R.FIXTURES_SIDE_169 if k in ('MatchReport', 'PreviousMeetings') else None)
          for k, (x, y, w, h) in R.FIXTURES_PLAN_169.items()]
    st = [(k, x, y, w, h, cfg) for k, (x, y, w, h, cfg) in R.STAGES_PLAN_169.items()]
    md = [('MedicalCentreCurrentInjuriesBlock',) + tuple(R.MEDICAL_BLOCK_169) + (None,)]
    md += [(k, x, y, w, h, (w, h)) for k, (desc, x, y, w, h) in R.MEDICAL_TILES_169.items()]
    pc = [(eid, x, y, w, h, (w, h)) for eid, desc, x, y, w, h in M.PROCESSING_PLAN_169]
    return {'Fixture Schedule': (9, fx), 'Competition Stages': (10, st), 'Medical Centre': (10, md), 'Processing card': (8, pc)}


def test_169_plans_fill_20_columns_without_overlap():
    for name, (rows, tiles) in _plans_169().items():
        cells = {}
        for t, x, y, w, h, _ in tiles:
            for i in range(x, x + w):
                for j in range(y, y + h):
                    assert 0 <= i < LARGE_W and 0 <= j < rows, f'{name}: {t} is outside 20 x {rows} at {i},{j}'
                    assert (i, j) not in cells, f'{name}: {t} overlaps {cells[(i, j)]} at {i},{j}'
                    cells[(i, j)] = t
        assert len(cells) == LARGE_W * rows, f'{name}: {len(cells)} of {LARGE_W * rows} cells'


def test_169_plans_use_templates_the_tiles_ship():
    for name, (rows, tiles) in _plans_169().items():
        for t, x, y, w, h, cfg in tiles:
            if cfg is None: continue
            assert cfg[0] <= w and cfg[1] <= h, f'{name}: {t} template {cfg} is bigger than its {w}x{h} slot'
            if t in SHIPPED_169:
                assert cfg in SHIPPED_169[t], f'{name}: {t} has no {cfg} template'
                # the size FM would pick for the slot too, so the tile draws the same whichever way FM chooses
                assert _best(SHIPPED_169[t], w, h) == cfg, f'{name}: a {w}x{h} slot fits {_best(SHIPPED_169[t], w, h)}, not {cfg}'


class _Obj:
    """a stand-in for one object in the tile layouts bundle"""
    def __init__(self, path_id, tt):
        self.path_id, self.tt, self.saved = path_id, tt, None

    def read_typetree(self):
        return copy.deepcopy(self.saved if self.saved is not None else self.tt)

    def save_typetree(self, tt):
        self.saved = copy.deepcopy(tt)


class _Ctx:
    def __init__(self, aspect, objs):
        self.aspect, self.objs = aspect, objs


def _fixture_objs():
    """the Fixture Schedule composition and the two tile descriptions it draws, as FM 27.2.1 ships their sizes"""
    def desc(pid, tag):
        return _Obj(pid, {'<Configurations>k__BackingField': [
            {'Description': {'m_FileID': 0, 'm_PathID': pid}, 'Size': {'x': w, 'y': h}, 'Type': 0,
             'AssetRef': {'m_AssetGUID': f'{tag}{w}{h}', 'm_SubObjectName': '', 'm_SubObjectType': ''}}
            for w, h in ((8, 4), (4, 4), (4, 2), (2, 2), (2, 1))]})
    comp = {'m_gridComponents': [{'m_elementID': k, 'm_gridElementConfigs': []}
                                 for k in ('CalendarFixtures', 'FixtureTeamBody', 'MatchReport', 'PreviousMeetings')]}
    return {'CalendarToolFixturesGridComposition-Large': _Obj(1, comp),
            'MatchReportTileDescription': desc(2, 'report'), 'PreviousMeetingsTileDescription': desc(3, 'meetings')}


def _drawn(objs, tile):
    g = {c['m_elementID']: c for c in objs['CalendarToolFixturesGridComposition-Large'].saved['m_gridComponents']}
    (cfg,) = g[tile]['m_gridElementConfigs']
    return (cfg['Size']['x'], cfg['Size']['y']), cfg['AssetRef']['m_AssetGUID']


def test_fixture_schedule_match_report_draws_the_stats_template_at_both_shapes():
    """FM's 4x4 match report is only FixtureInfo (the match card's header again); Outlier's stats are in the 8x4 template.
    At 16:9 the report's slot keeps the 4x4 size and draws the 8x4 template; previous meetings keep FM's 4x4. 16:9 check 2
    (S10): FM takes the template from the description's entry for the slot's size, so at 16:9 that entry names the 8x4
    template too; every other entry, and both descriptions at 21:9, stay FM's"""
    want = {'21:9': {'MatchReport': ((8, 4), 'report84'), 'PreviousMeetings': ((8, 4), 'meetings84')},
            '16:9': {'MatchReport': ((4, 4), 'report84'), 'PreviousMeetings': ((4, 4), 'meetings44')}}
    for aspect, tiles in want.items():
        objs = _fixture_objs()
        assert R.fixture_schedule_layout(_Ctx(aspect, objs)), aspect
        for tile, drawn in tiles.items(): assert _drawn(objs, tile) == drawn, (aspect, tile)
        assert objs['PreviousMeetingsTileDescription'].saved is None
        report = objs['MatchReportTileDescription']
        if aspect == '21:9':
            assert report.saved is None                                  # FM's own templates and sizes stay as they are
            continue
        got = {(c['Size']['x'], c['Size']['y']): c['AssetRef']['m_AssetGUID'] for c in report.saved['<Configurations>k__BackingField']}
        assert got == {(8, 4): 'report84', (4, 4): 'report84', (4, 2): 'report42', (2, 2): 'report22', (2, 1): 'report21'}


def test_169_processing_card_is_the_21x9_card_cut_to_20_columns():
    assert M.PROCESSING_PLAN_169 == tuple(p for p in M.PROCESSING_PLAN if p[2] + p[4] <= LARGE_W)
    assert {p[0] for p in M.PROCESSING_PLAN_169} >= {'Incoming Messages', 'News Item Main', 'Calendar', 'OlrLeagueTable'}


# ---- the Continue (processing) card at 21:9: 24 x 8, sizes from FM 27.2.1's tile layouts bundle (19 Dec 2026)
PROC_SHIPPED = {'PortalIncomingMessagesTileDescription': {(4, 6), (4, 8)}, 'NewsTileDescriptionMain': {(4, 4), (8, 4)},
                'CalendarTileDescription': {(8, 4), (4, 4), (8, 6)},
                'SquadFixtureScheduleTileDescription': {(2, 1), (2, 2), (4, 2), (4, 4), (4, 6), (6, 4), (8, 4)},
                'TopFixturesTileDescription': {(6, 6), (4, 6), (4, 4), (4, 2)},
                'CompetitionLeagueTableStagesTileDescription': {(4, 2), (4, 4), (4, 6), (4, 7), (4, 8), (6, 6), (6, 7), (6, 8), (8, 4)},
                'TeamOrOppositionReportTileDescription': {(2, 1), (2, 2), (4, 2), (4, 4), (8, 4)},
                'SquadCurrentInjuriesTileDescription': {(8, 4), (4, 4), (4, 2), (2, 2)}}


def test_processing_card_fills_24_by_8_with_sizes_the_tiles_ship():
    cells = {}
    for eid, desc, x, y, w, h in M.PROCESSING_PLAN:
        assert (w, h) in PROC_SHIPPED[desc], f'{eid}: {desc} has no {w}x{h} configuration'
        for i in range(x, x + w):
            for j in range(y, y + h):
                assert 0 <= i < 24 and 0 <= j < 8, f'{eid} is outside 24 x 8 at {i},{j}'
                assert (i, j) not in cells, f'{eid} overlaps {cells[(i, j)]} at {i},{j}'
                cells[(i, j)] = eid
    assert len(cells) == 24 * 8


def test_processing_card_fixture_schedule_shows_its_whole_list():
    """FM's fixture schedule binds Team.FixtureList (10 games on 6 Oct, the first played on 8 Sep) and never scrolls itself:
    at 4x2 (3 rows of 34) the card showed only the three oldest results. The 4x6 template's rows are 40 units and its list
    has 6 x 81.92 - 15.5 (gap) - 40 (title) - 7.9 (padding) = 428 units, so all ten rows show."""
    fx = [p for p in M.PROCESSING_PLAN if p[0] == 'OlrFixtures']
    assert len(fx) == 1 and fx[0][4:] == (4, 6)
    assert 10 * 40 <= 6 * 81.92 - 15.5 - 40 - 7.9


# ---- Today's Top Fixtures strip (News Home, For You and Around The World headers): whole cards to the strip's edge
STRIP_FULL = 2153.8                 # the strip over the whole width of 3440 x 1440 (dump B20-s16-strip2: world x 51.8)
STRIP_219 = STRIP_FULL - 196        # beside the main page list (navigation.py)
STRIP_169 = STRIP_FULL - (2257.5 - 1649)   # the page keeps its margins and is 1,649 wide beside the strip of icons at 16:9
CARD_GAP = 8                        # each card's .margin-right-8, inside its FixedElementSize slot


def _strip(width, strip):
    """(cards whose body ends inside the strip, whether the next card starts inside it: a sliver at the edge)"""
    whole = int((strip + CARD_GAP) // width)
    return whole, whole * width < strip


def test_top_fixtures_cards_at_16x9_end_at_the_strip_edge():
    assert R.ATW_FIXTURE_WIDTH >= 215.0                       # names had room at 215 (A5 F4)
    assert _strip(R.ATW_FIXTURE_WIDTH, STRIP_219) == (9, False)
    assert _strip(R.ATW_FIXTURE_WIDTH, STRIP_169) == (7, True)          # 21:9's width would cut an eighth card
    whole, sliver = _strip(R.ATW_FIXTURE_WIDTH_169, STRIP_169)
    assert whole == 7 and not sliver
    assert R.ATW_FIXTURE_WIDTH_169 >= R.ATW_FIXTURE_WIDTH     # names had room at 215: no less at 16:9


STRIP_ATW_169 = 1655.5 - 31         # beside the strip of icons; Around The World's own header at 16:9 (dump c2atw: no scroll buttons, x 12.3)


def test_around_the_world_strip_at_16x9_ends_on_a_whole_card():
    """16:9 check 2 (20 Dec, S9): Around The World's strip is wider than News Home's, so News Home's width left 7 cards and
    a third of an eighth there. Its own width ends the strip on a whole card"""
    assert _strip(R.ATW_FIXTURE_WIDTH_169, STRIP_ATW_169) == (7, True)      # News Home's would leave a sliver
    assert _strip(R.ATW_SITE_FIXTURE_WIDTH_169, STRIP_ATW_169) == (7, False)
    assert 7 * R.ATW_SITE_FIXTURE_WIDTH_169 - CARD_GAP <= STRIP_ATW_169      # the seventh card's body inside the strip
    assert R.ATW_SITE_FIXTURE_WIDTH_169 >= R.ATW_FIXTURE_WIDTH


def test_a_page_whose_row_grows_isnt_pushed_to_the_left_afterwards():
    """28 Dec 2026, Staff > Overview at 16:9 beside the whole side list: FM's own code for that stopped halfway, the boxes lay over each other"""
    import types, patches as P
    tile = lambda x, y, w, h, most: {'m_location': dict(x=x, y=y, width=w, height=h), 'm_maxSize': dict(x=most, y=0)}
    class Layout:
        def __init__(self, mode, row): self.tt = {'m_gridBreakpoint': 3, 'm_layoutMode': mode, 'm_gridComponents': [tile(0, 0, 20, 7, 100)] + [tile(x, 7, 4, 2, 4) for x in range(0, row, 4)]}; self.saved = False
        def read_typetree(self): return copy.deepcopy(self.tt)
        def save_typetree(self, tt): self.tt, self.saved = tt, True
    whole, top, short = Layout(2, 20), Layout(0, 20), Layout(2, 12)
    P.tile_rows_grow(types.SimpleNamespace(objs={'AComposition': whole, 'BComposition': top, 'CComposition': short}))
    assert whole.tt['m_layoutMode'] == P.AS_PLACED == 4 and all(g['m_maxSize']['x'] == 100 for g in whole.tt['m_gridComponents'])
    assert top.tt['m_layoutMode'] == 0 and top.saved                    # what FM closes up to the top stays so
    assert short.tt['m_layoutMode'] == 2 and not short.saved            # a row with gaps is FM's
