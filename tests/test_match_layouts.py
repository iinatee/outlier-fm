"""Lint for Outlier's match-day tile layouts (matchday.py), no bundles needed. Guards the facts behind B47's crash and the
13 Dec 17:10 edge gap (see workflow/reviews/B54-matchday.md and project memory fm-grid-growth.md)."""
import os, sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), 'builder'))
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


GRID_3440 = 38   # measured in the owner's own shots, 14 Dec 19:56 and 20:59 (in match and half time): pitch 87.2 px


# How FM shares spare columns along a row (measured 14 Dec 21:1x, see matchday.py "How FM shares spare columns"): the row is
# read left to right (left slice, core, right slice); the columns beyond the tiles' minimum widths are split evenly among
# the tiles that may grow, the remainder one each from the left, caps honoured; what no tile can take stays empty.
def _row_widths(tiles, cols):
    side = {M.L: 0, None: 1, M.R: 2}
    tiles = sorted(tiles, key=lambda t: (side[t[7]], t[1]))
    w = [t[3] for t in tiles]
    spare = cols - sum(w)
    while spare > 0:
        grow = [i for i, t in enumerate(tiles) if w[i] < t[6]]
        if not grow: break
        share, rest = divmod(spare, len(grow))
        given = 0
        for k, i in enumerate(grow):
            add = min(share + (k < rest), tiles[i][6] - w[i])
            w[i] += add; given += add
        if not given: break
        spare -= given
    return [t[0] for t in tiles], w


def _row(spec, row):
    return [t for t in spec if t[2] <= row < t[2] + t[4]]


def test_growth_rule_matches_the_measured_screens():
    """The rule reproduces every match row measured in game at 38 columns (tile, x, y, w, h, template, max, slice)."""
    def t(name, x, w, mx, sl=None): return (name, x, 0, w, 1, (w, 1), mx, sl)
    shots = lambda mx: [t('hs', 0, 4, mx, M.L), t('hp', 4, 4, 4, M.L), t('ap', 0, 4, 4, M.R), t('as', 4, 4, mx, M.R)]
    # 13 Dec 17:10, 2986cb1 (screens/batch24-1700): live table 8 max 9 grew to 9, one column left empty at the right
    assert _row_widths(shots(4) + [t('lt', 0, 8, 9), t('mv', 8, 12, 12)], GRID_3440)[1] == [4, 4, 9, 12, 4, 4]
    # 13 Dec 17:35, 5f07151 (batch26-1735) and B51 (owner 19:56): the first two growable tiles from the left took one each
    assert _row_widths(shots(5) + [t('lt', 0, 8, 9), t('mv', 8, 12, 13)], GRID_3440)[1] == [5, 4, 9, 12, 4, 4]
    # B57 (owner 20:59): map row 5,4 | 4,4,5,4,4 | 4,4, formation rows 13 | 12 | 13
    core = [t('ha', 0, 4, 4), t('hh', 4, 4, 4), t('lt', 8, 4, 5), t('ah', 12, 4, 4), t('aa', 16, 4, 4)]
    assert _row_widths(shots(5) + core, GRID_3440)[1] == [5, 4, 4, 4, 5, 4, 4, 4, 4]
    assert _row_widths([t('h', 0, 4, 13), t('mv', 4, 12, 12), t('a', 16, 4, 13)], GRID_3440)[1] == [13, 12, 13]


def test_every_row_fills_38_columns_mirrored_about_the_centre():
    """The owner 20:59 "still not quite mirrored" (B57's map row was 5,4 | 4,4,5,4,4 | 4,4): at the owner's 38 columns every row must
    fill the grid, its widths must read the same from both ends, and each home tile must face its away tile."""
    for name, spec in M.MATCH_LAYOUTS.items():
        for row in range(_rows(spec)):
            names, w = _row_widths(_row(spec, row), GRID_3440)
            assert sum(w) == GRID_3440, f'{name}: row {row} fills {sum(w)} of {GRID_3440} columns ({list(zip(names, w))})'
            assert w == w[::-1], f'{name}: row {row} not mirrored: {list(zip(names, w))}'
            for i, n in enumerate(names):
                if 'Home' in n:
                    assert names[len(names) - 1 - i] == n.replace('Home', 'Away'), f'{name}: row {row}: {n} faces {names[-1 - i]}'


def test_every_row_still_fills_a_37_column_grid():
    """A grid a column narrower (13 Dec's reading) must not leave gaps either; there the formations split 13/12."""
    for name, spec in M.MATCH_LAYOUTS.items():
        for row in range(_rows(spec)):
            names, w = _row_widths(_row(spec, row), 37)
            assert sum(w) == 37, f'{name}: row {row} fills {sum(w)} of 37 columns ({list(zip(names, w))})'


def test_a_match_that_is_over_is_asked_for_what_it_has():
    """a fixture has no MatchMomentum and no XgValue (0.52, 0.53: neither graph ever came); FM's own tiles take both from its AnalysisData"""
    import inspect, matchdata, re
    asked = set(re.findall(r"fixture\.([A-Za-z.]+)", inspect.getsource(matchdata.past))) | {'AnalysisData.MatchMomentumVisual'}
    assert asked == {'AnalysisData.XgStoryVisual', 'AnalysisData.MatchMomentumVisual', 'HomeTeam'}
    assert "f'{of}.AnalysisData.MatchMomentumVisual'" in inspect.getsource(matchdata._read)
