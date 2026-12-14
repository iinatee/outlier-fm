"""Lint for Outlier's match-day tile layouts (matchday.py), no bundles needed. Guards the facts behind B47's crash and the
13 Dec 17:10 edge gap (see workflow/reviews/B54-matchday.md and project memory fm-grid-growth.md)."""
import os, sys

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
import matchday as M

CORE_W, SLICE_W = 20, 8
SHIPPED = {(4, 2), (4, 4), (4, 6), (4, 8), (12, 4), (20, 2)}   # template sizes these layouts draw (FM ships them)


def _cells(spec, side):
    out = {}
    for t in spec:
        tid, x, y, w, h, cfg, maxw, sl = t
        if sl != side: continue
        for i in range(x, x + w):
            for j in range(y, y + h):
                assert (i, j) not in out, f'{tid} overlaps {out[(i, j)]} at {i},{j}'
                out[(i, j)] = tid
    return out


def _rows(spec):
    return max(t[2] + t[4] for t in spec)


def test_layouts_cover_their_grid_without_overlap():
    for name, spec in M.MATCH_LAYOUTS.items():
        rows = _rows(spec)
        core = _cells(spec, None)
        assert len(core) == CORE_W * rows, f'{name}: core not filled ({len(core)} of {CORE_W * rows} cells)'
        for side in (M.L, M.R):
            cells = _cells(spec, side)
            assert all(i < SLICE_W for i, _ in cells), f'{name}: {side} wider than {SLICE_W}'


def test_templates_are_shipped_and_as_wide_as_their_slot():
    for name, spec in M.MATCH_LAYOUTS.items():
        for tid, x, y, w, h, cfg, maxw, sl in spec:
            assert tuple(cfg) in SHIPPED, f'{name}: {tid} template {cfg}'
            assert cfg[0] == w and cfg[1] <= h, f'{name}: {tid} slot {w}x{h} vs template {cfg}'
            assert maxw >= w


def test_no_two_growable_tiles_share_columns():
    """B47 crashed FM with two growable tiles stacked in one column; keep growable tiles in separate column ranges. A tile
    spanning the whole core (the score header) is FM's own pattern over growing formations and passed in game (13 Dec)."""
    for name, spec in M.MATCH_LAYOUTS.items():
        for side in (None, M.L, M.R):
            grow = [t for t in spec if t[7] == side and t[6] > t[3] and t[3] < CORE_W]
            for a in grow:
                for b in grow:
                    if a is b: continue
                    assert a[1] + a[3] <= b[1] or b[1] + b[3] <= a[1], f'{name}: {a[0]} and {b[0]} both grow over shared columns'


def test_every_row_can_take_the_spare_column():
    """At 3440 the grid is 37 columns: core 20 + slices 8 + 8 + 1. Where both slices are full, only a slice tile reaches
    the 37th column; where they are empty, a core tile must grow."""
    for name, spec in M.MATCH_LAYOUTS.items():
        for row in range(_rows(spec)):
            here = [t for t in spec if t[2] <= row < t[2] + t[4]]
            sliced = [t for t in here if t[7]]
            if sliced:
                assert any(t[6] > t[3] for t in sliced), f'{name}: row {row} has full slices but no slice tile may grow'
            else:
                assert any(t[6] > t[3] for t in here), f'{name}: row {row} has no growable tile'
