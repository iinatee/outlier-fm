"""Lint for Outlier's card-screen tile layouts in rework.py (no bundles needed). Facts: project memory fm-grid-growth.md
(FM grows tiles from m_minSize, spare columns shared among growable tiles, caps honoured; FM picks a tile's template
from its slot size) and the B47 crash (two growable tiles stacked in one column)."""
import os, sys

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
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
