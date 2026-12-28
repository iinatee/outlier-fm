"""The Tactics screen's own table views laid out as FM lays them out (fmtable.py), beside the page list, with the pitch
folded away and with both pitches: no column narrower than its cells need, the name whole, nothing past the edge."""
import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), 'builder'))
import fmtable as T
import patches as P
from test_planner_table import FM_VIEWS, _View

V = 'TacticTeamSelectionTableView'
ONE, BOTH = 1515.0, 1000.0            # one pitch: measured in the owner's screenshot of 22 Dec 22:18; both: estimated
VIEWS = ('OverviewSelectionInfo', 'PossessionSelectionInfo', 'BothSelectionInfo', 'OverviewFitness')


def _built():
    class Ctx: aspect = '21:9'
    ctx = Ctx(); ctx.objs = {V + n: _View(V + n, []) for n in VIEWS}
    for n, cols in FM_VIEWS.items(): ctx.objs.setdefault(n, _View(n, cols))
    P.table_views_rebuilt(ctx)
    return {n: T.columns(ctx.objs[V + n].read_typetree()['m_tableView']['m_tableConfig'], {}) for n in VIEWS}


def test_every_view_fits_with_its_columns_whole():
    built = _built()
    for n, cols in built.items():
        for area in (BOTH,) if n == 'BothSelectionInfo' else (ONE, ONE + 300):
            for selection in (True, False):       # FM may keep 44 back for a selection column
                got = T.layout(cols, area, selection)
                for c in cols:
                    if c.id in got: assert got[c.id] >= c.width, (n, area, c.id, got[c.id])
                assert got['name'] >= 165 and sum(got.values()) <= area, (n, area)


def test_only_the_spare_columns_go():
    built = _built()
    for n, cols in built.items():
        gone = {c.id for c in cols} - set(T.layout(cols, BOTH if n == 'BothSelectionInfo' else ONE))
        assert gone <= set(P.TACTIC_SPARE.get(V + n, ())), (n, gone)
    one = built['OverviewSelectionInfo']
    assert {c.id for c in one} - set(T.layout(one, ONE)) == {'stats-last-match-rating'}
    assert not {c.id for c in one} - set(T.layout(one, ONE + 300))      # the pitch folded away: every column


def test_position_and_roles_are_one_width():
    """The owner, 25 Dec 2026: "Can these columns look more uniform" (their boxes: tacticcells.py)"""
    for n, cols in _built().items():
        for area in (BOTH,) if n == 'BothSelectionInfo' else (ONE, ONE + 300):
            got = T.layout(cols, area); wide = {got[c.id] for c in cols if c.id.endswith(('-position', '-role'))}
            assert wide == {72.0}, (n, area, wide)


# the widest headings, in FM's condensed font at 12 with the 10.5 a heading has beside its words (tools/fm-textwidth on
# the project's share; "Last Match Rating", 92.5 by it, is whole at 92 in FM)
HEADINGS = {'tactical-effectiveness-gauge': 70.3, 'tactic-ability': 67.4, 'role-ability': 67.4, 'fatigue-icon': 43.6,
            'overall-injury-risk': 63.2, 'form-with-value': 81.1, 'match-load': 63.3, 'stats-last-match-rating': 92.0}


def test_every_heading_is_whole():
    """0.45.1 in FM, 27 Dec 2026: "Effectiven..." over the gauge"""
    for n, cols in _built().items():
        for area in (BOTH,) if n == 'BothSelectionInfo' else (ONE, ONE + 300):
            got = T.layout(cols, area)
            for c, need in HEADINGS.items():
                if c in got: assert got[c] >= need, (n, area, c, got[c])
    assert 'match-load' in T.layout(_built()['OverviewSelectionInfo'], ONE)
