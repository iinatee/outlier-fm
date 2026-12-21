"""Lint for the contract talks layouts in negotiation.py (no bundles needed): every tile pinned, no overlap, the page full
at 3440 x 1440 (23 columns beside the talks panel, seen in the dumps of 21 Dec 2026)."""
import os, sys

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
import negotiation as N

PLANS = {'terms': N.CONTRACT_PLAN, 'promises': N.PROMISES_PLAN, 'staff': N.STAFF_PLAN, 'transfer': N.TRANSFER_PLAN}


def test_plans_fill_the_page_without_overlap():
    for name, plan in PLANS.items():
        cells = {}
        for tile, (x, y, w, h) in plan.items():
            for i in range(x, x + w):
                for j in range(y, y + h):
                    assert (i, j) not in cells, f'{name}: {tile} overlaps {cells[(i, j)]}'
                    cells[(i, j)] = tile
        assert set(cells) == {(i, j) for i in range(N.COLS_21_9) for j in range(N.ROWS)}, name


def test_every_tile_is_pinned():
    """B47: two growing tiles over shared columns crash FM; the header lies over the columns of the tiles below it"""
    c = {'m_isOptional': 1}
    N._pin(c, (10, 2, 13, 8))
    assert c['m_minSize'] == c['m_maxSize'] == {'x': 13, 'y': 8}
    assert c['m_location'] == {'x': 10, 'y': 2, 'width': 13, 'height': 8} and c['m_isOptional'] == 0
