"""The next opposition's overview (opposition.py), v2 (0.10.18): FM's growth rule (test_match_layouts' model of it,
fm-grid-growth) gives Upcoming Match 12 | the right column 9 on top and News 6 | Fixture Schedule 6 | General Performance 9
below at 21:9, both rows ending at column 21 with the last 6 free for OppShape's line-up; and at 16:9 both rows fill FM's
20 columns. FM picks each tile's template as the closest configuration that fits its slot (GetApproximateConfig): every
tile keeps the one it has in 0.10.16."""
import os, sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), 'builder'))
import opposition as O
from test_match_layouts import _row_widths

GRID_3440, GRID_169 = 25, 20
FREE = 5        # the column OppShape draws in (OppPlan.FreeColumn)

# the templates each tile's description offers (FM 27.2.1's ui-tileslayouts), and the one each tile has in 0.10.16
CONFIGS = {'UpcomingMatch': [(12, 4), (8, 4), (6, 4)], 'TeamReportManagerInformation': [(12, 2), (8, 2), (6, 2)],
           'NotablePlayers': [(8, 2), (6, 2), (12, 2)], O.NEWS: [(4, 4), (8, 4)],
           O.FIXTURES: [(2, 1), (2, 2), (4, 2), (4, 4), (4, 6), (6, 4), (8, 4)], O.GENERAL: [(8, 4), (4, 4), (4, 2)]}
NOW = {'UpcomingMatch': (12, 4), 'TeamReportManagerInformation': (8, 2), 'NotablePlayers': (8, 2), O.NEWS: (4, 4),
       O.FIXTURES: (6, 4), O.GENERAL: (8, 4)}


def config(name, w, h):
    """FM's VariableSizedGridElementDescription.GetApproximateConfig: of those that fit, the least (w - cw) + (h - ch)"""
    fits = [c for c in CONFIGS[name] if c[0] <= w and c[1] <= h]
    return min(fits, key=lambda c: (w - c[0]) + (h - c[1])) if fits else None


def _top():
    # (name, x, y, w, h, template, max width, slice): the right column stands for both its tiles
    return [('UpcomingMatch', 0, 0, O.UPCOMING_W, 4, (12, 4), O.UPCOMING_W, None), ('Right', 12, 0, 8, 2, (8, 2), O.RIGHT_W, None)]


def _bottom():
    return [(n, x, 0, lo, 4, None, hi, None) for n, (x, lo, hi) in O.BOTTOM.items() if n != O.FINDINGS]


def test_top_row_ends_where_the_free_column_starts():
    names, w = _row_widths(_top(), GRID_3440)
    assert w == [12, 8] and GRID_3440 - sum(w) == FREE


def test_bottom_row_lines_up_with_the_top_row():
    names, w = _row_widths(_bottom(), GRID_3440)
    assert names == [O.NEWS, O.FIXTURES, O.GENERAL] and w == [6, 6, 8]
    assert w[0] + w[1] == 12 and w[2] == 8 and GRID_3440 - sum(w) == FREE


def test_key_findings_fits_nowhere():
    """FM leaves it out when it does not fit (0.10.16: 9 free columns); here 6 are left"""
    assert O.BOTTOM[O.FINDINGS][1] > GRID_3440 - sum(_row_widths(_bottom(), GRID_3440)[1])
    assert O.BOTTOM[O.FINDINGS][0] >= max(x + lo for n, (x, lo, hi) in O.BOTTOM.items() if n != O.FINDINGS)


def test_both_rows_fill_16_9():
    assert _row_widths(_top(), GRID_169)[1] == [12, 8]
    assert _row_widths(_bottom(), GRID_169)[1] == [6, 6, 8]


def test_every_tile_keeps_its_template():
    for cols in (GRID_3440, GRID_169):
        top = dict(zip(*_row_widths(_top(), cols)))
        bot = dict(zip(*_row_widths(_bottom(), cols)))
        sizes = {'UpcomingMatch': (top['UpcomingMatch'], 4), 'TeamReportManagerInformation': (top['Right'], 2),
                 'NotablePlayers': (top['Right'], 2), **{n: (w, 4) for n, w in bot.items()}}
        for n, (w, h) in sizes.items(): assert config(n, w, h) == NOW[n], (cols, n, w)


def test_fixture_schedule_would_change_template_if_wider():
    """why the drawing's 9-wide Fixture Schedule was not built: FM swaps to its 8 x 4 template from 8 columns"""
    assert config(O.FIXTURES, 7, 4) == (6, 4) and config(O.FIXTURES, 8, 4) == config(O.FIXTURES, 9, 4) == (8, 4)


class _Obj:
    def __init__(self, tt): self.tt = tt; self.saved = None
    def read_typetree(self): return self.tt
    def save_typetree(self, tt): self.saved = tt


def _layout(maxx=100, maxy=100, upmax=100, bottom=None):
    g = lambda n, x, w, h, mx, my, minw=None: {'m_elementID': n, 'm_location': {'x': x, 'y': 0, 'width': w, 'height': h},
                                               'm_minSize': {'x': minw or w, 'y': h}, 'm_maxSize': {'x': mx, 'y': my}}
    bottom = bottom or {n: (x, w, w) for n, (x, w) in O.FM_BOTTOM.items()}
    order = (O.GENERAL, O.FINDINGS, O.FIXTURES, O.NEWS)      # FM's list order (its places come from m_location)
    return {'m_gridComponents': [g('TeamReportManagerInformation', 12, 8, 2, maxx, maxy), g('NotablePlayers', 12, 8, 2, maxx, maxy),
                                 g('UpcomingMatch', 0, 12, 4, upmax, 100)],
            'm_optionalSlices': {'m_instantiationOrder': [3, 4, 1, 6, 0, 2, 5, 7], 'm_bottom':
                                 [g(n, bottom[n][0], bottom[n][1], 4, bottom[n][2], 4) for n in order]}}


class _Ctx:
    def __init__(self, o): self.objs = {O.LAYOUT: o}


def _check(saved):
    gs = {g['m_elementID']: g for g in saved['m_gridComponents']}
    assert gs['UpcomingMatch']['m_maxSize'] == {'x': 12, 'y': 100}
    for n in O.RIGHT: assert gs[n]['m_maxSize'] == {'x': O.RIGHT_W, 'y': 2}
    bot = {g['m_elementID']: g for g in saved['m_optionalSlices']['m_bottom']}
    for n, (x, lo, hi) in O.BOTTOM.items():
        assert (bot[n]['m_location']['x'], bot[n]['m_location']['width'], bot[n]['m_minSize']['x'], bot[n]['m_maxSize']['x']) == (x, lo, lo, hi)
        assert bot[n]['m_minSize']['y'] == bot[n]['m_maxSize']['y'] == 4
    assert [g['m_elementID'] for g in saved['m_optionalSlices']['m_bottom']] == [O.GENERAL, O.FINDINGS, O.FIXTURES, O.NEWS]


def test_patch_on_fms_own_layout_and_twice():
    o = _Obj(_layout())
    assert O.opposition_columns(_Ctx(o))
    _check(o.saved)
    assert O.opposition_columns(_Ctx(_Obj(o.saved))) is None   # already laid out


def test_patch_on_0_10_16s_layout():
    """0.10.15 and 0.10.16 shipped the right column capped at 9 x 2 and FM's bottom row"""
    o = _Obj(_layout(9, 2))
    assert O.opposition_columns(_Ctx(o))
    _check(o.saved)


def test_patch_leaves_a_bottom_row_it_does_not_know():
    odd = {n: (x, w, w) for n, (x, w) in O.FM_BOTTOM.items()}; odd[O.NEWS] = (8, 5, 5)
    o = _Obj(_layout(bottom=odd))
    assert O.opposition_columns(_Ctx(o)) is None and o.saved is None
