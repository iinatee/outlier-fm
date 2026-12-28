"""fmtable.py, FM 27.2.1's table column layout, against what the game drew (16:9 checks of 20 Dec 2026).

The views are written out here as the bundles hold them (column, width override, minimum override, grow weight,
priority, breakpoint mask) with the table factory's (default, minimum, auto-resize) for the columns they use, so the
tests need no game files."""
import os
import sys

import pytest

sys.path.insert(0, os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), 'builder'))
import fmtable as T

FACTORY = {
    'position-dropdown': (150.0, 150.0, True), 'inf-team': (47.0, 47.0, True), 'portrait-name': (200.0, 200.0, True),
    'portrait-shortname': (105.0, 105.0, True), 'assistant-opinion-player-style': (100.0, 100.0, True),
    'assistant-opinion-best-position': (100.0, 100.0, True), 'assistant-opinion-best-role': (100.0, 100.0, True),
    'age': (70.0, 50.0, True), 'scout-opinion-current-ability': (90.0, 90.0, True),
    'scout-opinion-potential-ability': (90.0, 90.0, True), 'tactical-effectiveness-gauge': (50.0, 50.0, True),
    'scouted-strongest-area-of-game': (100.0, 100.0, True), 'scouted-weakest-area-of-game': (100.0, 100.0, True),
    'condition-icon': (50.0, 50.0, True), 'fatigue-icon': (50.0, 50.0, True),
    'injury-susceptibility-small': (105.0, 105.0, True), 'transfer-value': (140.0, 140.0, False),
}


def view(rows):
    """m_tableConfig entries from (column, width, minimum, grow, priority, breakpoints)"""
    return [{'m_columnID': c, 'm_columnMetadata': {'m_widthOverride': float(w), 'm_minWidthOverride': float(mn),
                                                    'm_growWeight': float(g), 'm_priority': p,
                                                    'm_applicableBreakpoints': bp, 'm_required': 0}}
            for c, w, mn, g, p, bp in rows]


# FM's own Reports view (unchanged by Outlier in the build that was dumped)
REPORTS = view([
    ('position-dropdown', 0, 0, -1, 0, 15), ('inf-team', 0, 0, -1, 0, -1), ('portrait-name', 0, 0, -1, 0, 30),
    ('portrait-shortname', 0, 0, -1, 0, 1), ('assistant-opinion-player-style', 0, 0, -1, 0, -1),
    ('assistant-opinion-best-position', 0, 0, -1, 0, -1), ('assistant-opinion-best-role', 0, 0, -1, 0, -1),
    ('age', 0, 0, -1, 0, -1), ('scout-opinion-current-ability', 0, 0, -1, 0, -1),
    ('scout-opinion-potential-ability', 100, 100, -1, 0, -1), ('tactical-effectiveness-gauge', 120, 120, -1, 0, 4),
    ('scouted-strongest-area-of-game', 120, 120, -1, 0, -1), ('scouted-weakest-area-of-game', 120, 120, -1, 0, -1),
    ('condition-icon', 40, 40, -1, 1, -1), ('fatigue-icon', 40, 40, -1, 2, -1),
    ('injury-susceptibility-small', 80, 80, -1, 3, -1)])

# Outlier's Contract view as the 16:9 checks ran it (build B169b: 21:9 widths, 16:9 ranks)
CONTRACT_B169B = view([
    ('position-dropdown', 110, 100, 0, 0, -1), ('inf-team', 50, 47, 0, 0, -1), ('portrait-name', 200, 180, 2, 0, -1),
    ('age', 50, 45, 0, 0, -1), ('position', 140, 120, 1, 0, -1), ('playing-time', 170, 150, 0, 4, -1),
    ('contract-status', 130, 110, 0, 0, -1), ('wage', 110, 100, 0, 0, -1), ('contract-expiry-date', 120, 110, 0, 0, -1),
    ('transfer-value', 150, 140, 0, 1, -1), ('min-fee-release-clause', 160, 110, 0, 2, -1),
    ('yearly-wage-rise-clause', 130, 100, 0, 3, -1), ('contract-offered-wage', 150, 120, 0, 5, -1),
    ('contract-offered-expiry-date', 150, 120, 0, 6, -1)])


def test_breakpoints_are_flags():
    assert T.applies(-1) and T.applies(4) and T.applies(30) and T.applies(15)    # Large is flag 4
    assert not T.applies(1) and not T.applies(16) and not T.applies(0)
    assert T.applies(16, breakpoint=16) and not T.applies(15, breakpoint=16)


def test_columns_take_the_factory_default_when_a_view_sets_no_width():
    cols = {c.id: c for c in T.columns(REPORTS, FACTORY)}
    assert 'portrait-shortname' not in cols                       # its mask leaves out the Large breakpoint
    assert cols['position-dropdown'].width == 150 and cols['age'].width == 70 and cols['age'].min == 50
    assert cols['scout-opinion-potential-ability'].width == 100   # the view's own width
    assert cols['condition-icon'].priority == 1


def test_reports_at_16x9_as_dumped():
    """Dump c2sqr: every cell of the Reports view, to the unit (FM rounds each width down, in float32)"""
    cols = T.columns(REPORTS, FACTORY)
    got = T.layout(cols, 1248.5)
    assert list(got.values()) == [137, 44, 182, 91, 91, 91, 64, 82, 91, 110, 110, 111]
    assert 'condition-icon' not in got and 'fatigue-icon' not in got and 'injury-susceptibility-small' not in got
    # those widths need a column area from 1,248 up to 1,249
    assert list(T.layout(cols, 1247.99).values())[-1] == 110
    assert list(T.layout(cols, 1249.01).values())[-3:] == [110, 111, 111]
    assert list(T.layout(cols, 1247.8).values())[0] == 136      # not the viewport's 1,247.8: FM's area is a little wider


def test_contract_at_16x9_as_dumped():
    """Dump c2sqc: the name 209 wide; the value and yearly rise kept, the rest of the ranked columns left out"""
    got = T.layout(T.columns(CONTRACT_B169B, FACTORY), 1248.5)
    assert got['portrait-name'] == 209
    assert 'transfer-value' in got and 'yearly-wage-rise-clause' in got
    assert not {'playing-time', 'min-fee-release-clause', 'contract-offered-wage', 'contract-offered-expiry-date'} & set(got)


def test_contract_with_the_tile_maximised_as_seen():
    """16:9 check 1 (screenshot 04, the table across the whole page): every column but the two offered ones"""
    for area in (1567.0, 1576.9, 1595.0):
        got = T.layout(T.columns(CONTRACT_B169B, FACTORY), area)
        assert set(c['m_columnID'] for c in CONTRACT_B169B) - set(got) == {'contract-offered-wage',
                                                                        'contract-offered-expiry-date'}


def test_the_filter_is_greedy():
    """a wide column that doesn't fit is left out, and a narrower one ranked after it can still be kept"""
    cols = [T.Column('a', 100), T.Column('wide', 80, priority=1), T.Column('narrow', 30, priority=2)]
    assert list(T.layout(cols, 100 + 44 + 3 + 50)) == ['a', 'narrow']


def test_two_columns_on_one_rank_are_refused():
    with pytest.raises(ValueError):
        T.kept([T.Column('a', 10, priority=1), T.Column('b', 10, priority=1)], 1000)


def test_spare_width_by_weight():
    """grow 2 and 1 share the spare 2:1; grow 0 gets none; each extra is rounded down in order and what a column
    leaves goes to the next"""
    cols = [T.Column('n', 200, grow=2), T.Column('p', 100, grow=1), T.Column('z', 100, grow=0)]
    assert T.layout(cols, 44 + 400 + 31) == {'n': 220, 'p': 111, 'z': 100}


def test_proportional_with_every_column_at_minus_one():
    cols = [T.Column('a', 100), T.Column('b', 300)]
    assert T.layout(cols, 44 + 800) == {'a': 200, 'b': 600}       # grows in proportion
    assert T.layout(cols, 44 + 200) == {'a': 50, 'b': 150}        # and shrinks the same way


def test_a_minimum_is_held_and_the_rest_share_what_is_left():
    cols = [T.Column('a', 50, min=44), T.Column('b', 950, min=44)]
    assert T.layout(cols, 44 + 500) == {'a': 44, 'b': 456}


def test_fixed_columns_keep_their_width():
    cols = [T.Column('a', 100), T.Column('tv', 150, resizable=False)]
    assert T.layout(cols, 44 + 150 + 300) == {'a': 300, 'tv': 150}
