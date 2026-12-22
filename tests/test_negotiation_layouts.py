"""Lint for the talks' layouts in negotiation.py (no bundles needed): every tile pinned, no overlap, the page full at
3440 x 1440 (23 columns by 10 rows beside the talks panel, seen in the dumps of 21 Dec 2026)."""
import copy
import os, sys

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
import negotiation as N

COLUMNS, ROWS = 23, 10
PLANS = {'terms': N.CONTRACT_PLAN, 'promises': N.PROMISES_PLAN, 'transfer': N.TRANSFER_PLAN}   # a staff member's terms use the first


def test_plans_fill_the_page_without_overlap():
    for name, plan in PLANS.items():
        cells = {}
        for tile, (x, y, w, h) in plan.items():
            for i in range(x, x + w):
                for j in range(y, y + h):
                    assert (i, j) not in cells, f'{name}: {tile} overlaps {cells[(i, j)]}'
                    cells[(i, j)] = tile
        assert set(cells) == {(i, j) for i in range(COLUMNS) for j in range(ROWS)}, name


class _Obj:
    def __init__(self, tree): self.tree = tree
    def read_typetree(self): return copy.deepcopy(self.tree)
    def save_typetree(self, tree): self.tree = tree


class _Ctx:
    def __init__(self, **objs): self.objs = objs


def _layout(validator, tiles):
    return _Obj({'m_gridElementSet': 1, 'm_validator': {'m_FileID': 0, 'm_PathID': validator}, 'm_layoutPreset': {'own': validator}, 'm_placementBindings': [1],
                 'm_gridComponents': [{'m_elementID': t, 'm_isOptional': 1, 'm_minSize': {'x': 1, 'y': 1}, 'm_maxSize': {'x': 9, 'y': 9}, 'm_location': {}} for t in tiles]})


def test_every_tile_is_pinned_and_the_layout_may_show():
    """B47: two growing tiles over shared columns crash FM. The validator FM hangs on its first layout fails on a PC."""
    ctx = _Ctx(first=_layout(7, []), older=_layout(0, N.CONTRACT_PLAN)); before = ctx.objs['older'].read_typetree()
    assert N._write_layout(ctx, 'first', 'older', N.CONTRACT_PLAN)
    t = ctx.objs['first'].tree
    assert t['m_validator']['m_PathID'] == 0 and t['m_placementBindings'] == [] and t['m_layoutPreset'] == {'own': 0}
    assert {g['m_elementID'] for g in t['m_gridComponents']} == set(N.CONTRACT_PLAN)
    for g in t['m_gridComponents']:
        x, y, w, h = N.CONTRACT_PLAN[g['m_elementID']]
        assert g['m_location'] == {'x': x, 'y': y, 'width': w, 'height': h} and g['m_isOptional'] == 0
        assert g['m_minSize'] == g['m_maxSize'] == {'x': w, 'y': h}
    assert ctx.objs['older'].tree == before   # FM's own layout stays whole behind it


def test_an_unknown_layout_is_left_alone(capsys):
    ctx = _Ctx(first=_layout(7, []), older=_layout(0, list(N.CONTRACT_PLAN)[1:])); before = ctx.objs['first'].read_typetree()
    assert not N._write_layout(ctx, 'first', 'older', N.CONTRACT_PLAN)
    assert ctx.objs['first'].tree == before and 'SKIP' in capsys.readouterr().out
