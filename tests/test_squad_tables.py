"""Squad screen tables (First Team views) laid out as FM lays them out (fmtable.py) at the four widths the table has:
21:9 and 16:9, with the table tile as FM's layout places it and maximised. No column may be narrower than its width
(the widths are what the texts need), and the name keeps its width at every width in between too. No game files
needed: Outlier's views come from patches.SQUAD_VIEWS and aspect169.RANKS, FM's own views are written out below as
FM 27.2.1's bundle holds them."""
import copy
import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), 'builder'))
import aspect169 as A
import fmtable as T
import patches as P

# column areas (table width less padding, border and scroller), from dumps c2sqr / c2sqc (16:9, 1,248 to 1,249) and
# the tile grid: 82.03 per grid column less a 15.75 gap; the table tile is 16 of 20 columns at 16:9 and 23 of 27 at
# 21:9, or all of them maximised; the tile's own edges take 47.4
AREAS = {'16:9': 1248.5, '16:9 maximised': 1576.9, '21:9': 1823.5, '21:9 maximised': 2151.7}
FIXED = {'transfer-value'}            # FM's table factory doesn't let this column grow or shrink


def outlier_columns(v):
    pr = A.priorities(*A.RANKS[v])
    return [T.Column(c, float(w), float(mn), -1.0, pr[c], c not in FIXED) for c, w, mn in P.SQUAD_VIEWS[v]]


def check(cols, area):
    """the layout, after checking that every column it keeps is at least its width and the name at least SQUAD_NAME"""
    got = T.layout(cols, area)
    for c in cols:
        if c.id in got:
            assert got[c.id] >= c.width, f'{c.id} squeezed to {got[c.id]} of {c.width} at {area}'
    names = [got[c] for c in got if c in ('portrait-name', 'name')]
    assert names and names[0] >= P.SQUAD_NAME, f'name {names} at {area}'
    assert sum(got.values()) + T.SELECTION <= area
    return got


# what each of Outlier's views leaves out at each width (least useful first, aspect169.RANKS)
LEFT_OUT = {
    'FirstTeamTableGeneralInfo': {
        '16:9': {'assistant-opinion-best-role', 'playing-time', 'hierarchy-overall-happiness', 'wage',
                 'contract-expiry-date', 'transfer-value'},
        '16:9 maximised': {'hierarchy-overall-happiness', 'contract-expiry-date', 'transfer-value'},
        '21:9': {'hierarchy-overall-happiness'}, '21:9 maximised': set()},
    'FirstTeamTableSelectionInfo': {
        '16:9': {'stats-player-of-the-match', 'stats-minutes', 'playing-time-happiness', 'tactical-effectiveness-gauge'},
        '16:9 maximised': set(), '21:9': set(), '21:9 maximised': set()},
    'FirstTeamTableContract': {
        '16:9': {'playing-time', 'yearly-wage-rise-clause', 'contract-offered-wage', 'contract-offered-expiry-date'},
        '16:9 maximised': {'contract-offered-wage', 'contract-offered-expiry-date'}, '21:9': set(),
        '21:9 maximised': set()},
    'FirstTeamTableDevelopment': {
        '16:9': {'training-additional-focus', 'recent-training-changes', 'training-load-small'},
        '16:9 maximised': {'assistant-opinion-best-role'}, '21:9': set(), '21:9 maximised': set()},
    'FirstTeamTablePlayingTime': {
        '16:9': {'future-playing-time', 'stats-minutes', 'promises-count', 'form', 'average-rating'},
        '16:9 maximised': {'stats-starting-appearances', 'stats-minutes', 'promises-count'}, '21:9': set(),
        '21:9 maximised': set()},
    'FirstTeamTableDynamics': {
        '16:9': {'age', 'nation-small', 'promises-count', 'media-handling', 'playing-time-happiness'},
        '16:9 maximised': {'media-handling'}, '21:9': set(), '21:9 maximised': set()},
    'FirstTeamTableTransfer': {
        '16:9': {'wage', 'contract-expiry-date', 'contract-transfer-options', 'agent'},
        '16:9 maximised': {'contract-transfer-options'}, '21:9': set(), '21:9 maximised': set()},
}


def test_every_squad_view_is_ranked_at_both_aspects():
    assert sorted(P.SQUAD_VIEWS) == sorted(LEFT_OUT) == sorted(A.BOTH_ASPECTS)
    for v, spec in P.SQUAD_VIEWS.items():
        ids = [c for c, *_ in spec]
        assert len(ids) == len(set(ids)), v
        assert set(ids) == set(A.RANKS[v][0]) | set(A.RANKS[v][1]), v
        assert all(mn <= w for _, w, mn in spec), v


def test_outlier_views_at_the_four_widths():
    for v in P.SQUAD_VIEWS:
        cols = outlier_columns(v)
        for tag, area in AREAS.items():
            got = check(cols, area)
            assert {c.id for c in cols} - set(got) == LEFT_OUT[v][tag], (v, tag)


def test_outlier_views_at_every_width_in_between():
    """the widths above come from measurements and the grid; a table a little narrower or wider still squeezes
    nothing and keeps the name whole"""
    for v in P.SQUAD_VIEWS:
        cols = outlier_columns(v)
        for area in range(1240, 2300, 3):
            check(cols, float(area))


def test_21x9_views_keep_their_columns_two_units_either_side():
    """the 21:9 width comes from the tile grid (82.03 a grid column: 0.7 off the Squad Planner's 27-column tile in dump
    v1spl1) and the tile's edges measured at 16:9, not from a 21:9 dump of this table. Each view keeps the same columns 2
    units either side of it: General Info has 2.5 to spare once Happiness is out, and Expires would go next."""
    for v in P.SQUAD_VIEWS:
        cols = outlier_columns(v)
        for area in (AREAS['21:9'] - 2.0, AREAS['21:9'] + 2.0):
            got = check(cols, area)
            assert {c.id for c in cols} - set(got) == LEFT_OUT[v]['21:9'], (v, area)


def test_spare_width_spreads_over_every_column():
    """no gap opens after the name: the 21:9 General Info name stays within a few units of its width"""
    got = T.layout(outlier_columns('FirstTeamTableGeneralInfo'), AREAS['21:9'])
    assert P.SQUAD_NAME <= got['portrait-name'] <= P.SQUAD_NAME + 10


# ---- FM's own views: (column, FM width override, priority, breakpoints) and the factory's (default, minimum)
FM_VIEWS = {
    'FirstTeamTableReports': [
        ('position-dropdown', 0, 0, 15), ('inf-team', 0, 0, -1), ('portrait-name', 0, 0, 30),
        ('portrait-shortname', 0, 0, 1), ('assistant-opinion-player-style', 0, 0, -1),
        ('assistant-opinion-best-position', 0, 0, -1), ('assistant-opinion-best-role', 0, 0, -1), ('age', 0, 0, -1),
        ('scout-opinion-current-ability', 0, 0, -1), ('scout-opinion-potential-ability', 100, 0, -1),
        ('tactical-effectiveness-gauge', 120, 0, 4), ('scouted-strongest-area-of-game', 120, 0, -1),
        ('scouted-weakest-area-of-game', 120, 0, -1), ('condition-icon', 40, 1, -1), ('fatigue-icon', 40, 2, -1),
        ('injury-susceptibility-small', 80, 3, -1)],
    'FirstTeamTableInjuries': [
        ('position-dropdown', 0, 0, 15), ('inf-team', 0, 0, -1), ('portrait-name', 0, 0, 30),
        ('portrait-shortname', 0, 0, 1), ('position', 0, 0, -1), ('injury', 0, 0, -1), ('injury-date-small', 0, 0, -1),
        ('injury-time-missed', 0, 0, -1), ('condition-icon', 0, 0, -1), ('match-sharpness', 0, 0, -1),
        ('injury-susceptibility-small', 80, 0, -1), ('fatigue-icon', 40, 1, -1), ('match-load-small', 60, 2, -1),
        ('training-load-small', 60, 3, -1), ('injury-risklevel', 60, 4, -1), ('recurring-injury', 80, 5, -1)],
    'FirstTeamTableRiskAssessment': [
        ('position-dropdown', 0, 0, 15), ('inf-team', 0, 0, -1), ('portrait-name', 0, 0, 30),
        ('portrait-shortname', 0, 0, 1), ('position', 0, 0, -1), ('match-load-small', 0, 0, -1),
        ('training-load-small', 0, 0, -1), ('injury-susceptibility-small', 0, 0, -1), ('condition-icon', 0, 0, -1),
        ('match-sharpness', 0, 0, -1), ('overall-injury-risk', 0, 0, -1), ('fatigue-icon', 40, 1, -1),
        ('recurring-injury', 120, 2, -1)],
    'FirstTeamTableAttributesMental': [
        ('position-dropdown', 0, 0, 15), ('inf-team', 0, 0, -1), ('portrait-name', 0, 0, 30),
        ('portrait-shortname', 0, 0, 1)] + [(f'attribute-{a}', 0, 0, -1) for a in (
            'aggression', 'anticipation', 'bravery', 'composure', 'concentration', 'decisions', 'determination', 'flair',
            'leadership', 'movement', 'positioning', 'teamwork', 'vision', 'work-rate')],
}
FM_FACTORY = {
    'position-dropdown': (150, 150), 'inf-team': (47, 47), 'portrait-name': (200, 200), 'portrait-shortname': (105, 105),
    'assistant-opinion-player-style': (100, 100), 'assistant-opinion-best-position': (100, 100),
    'assistant-opinion-best-role': (100, 100), 'age': (70, 50), 'scout-opinion-current-ability': (90, 90),
    'scout-opinion-potential-ability': (90, 90), 'tactical-effectiveness-gauge': (50, 50),
    'scouted-strongest-area-of-game': (100, 100), 'scouted-weakest-area-of-game': (100, 100),
    'condition-icon': (50, 50), 'fatigue-icon': (50, 50), 'injury-susceptibility-small': (105, 105),
    'position': (200, 165), 'injury': (220, 220), 'injury-date-small': (150, 150), 'injury-time-missed': (120, 120),
    'match-sharpness': (50, 50), 'match-load-small': (105, 105), 'training-load-small': (105, 105),
    'injury-risklevel': (100, 100), 'recurring-injury': (100, 100), 'overall-injury-risk': (100, 100)}
FM_LEFT_OUT = {
    'FirstTeamTableReports': {'16:9': {'fatigue-icon', 'injury-susceptibility-small'}},
    'FirstTeamTableInjuries': {'16:9': {'fatigue-icon', 'match-load-small', 'training-load-small', 'injury-risklevel',
                                        'recurring-injury'},
                               '16:9 maximised': {'recurring-injury'}},
    'FirstTeamTableRiskAssessment': {'16:9': {'recurring-injury'}},
    'FirstTeamTableAttributesMental': {},
}


class _View:
    def __init__(self, name, rows):
        self.tt = {'m_Name': name, 'm_tableView': {'m_tableConfig': [
            {'m_columnID': c, 'm_columnMetadata': {'m_widthOverride': float(w), 'm_minWidthOverride': float(w),
                                                    'm_growWeight': -1.0, 'm_priority': p,
                                                    'm_applicableBreakpoints': bp, 'm_required': 0}}
            for c, w, p, bp in rows]}}
        self.saved = None

    def read_typetree(self):
        return copy.deepcopy(self.saved if self.saved is not None else self.tt)

    def save_typetree(self, tt):
        self.saved = copy.deepcopy(tt)


def _patched(name):
    """FM's view after squad_fm_widths, as fmtable columns"""
    v = _View(name, FM_VIEWS[name])
    assert P.squad_fm_widths({name: (v, v.read_typetree())}) == [name]
    factory = {c: (d, mn, True) for c, (d, mn) in FM_FACTORY.items()}
    factory.update({c: (64.0, 32.0, True) for c, *_ in FM_VIEWS[name] if c.startswith('attribute-')})
    return T.columns(v.saved['m_tableView']['m_tableConfig'], factory)


def test_fm_views_at_the_four_widths():
    for name in FM_VIEWS:
        cols = _patched(name)
        for tag, area in AREAS.items():
            got = check(cols, area)
            assert {c.id for c in cols} - set(got) == FM_LEFT_OUT[name].get(tag, set()), (name, tag)
        for area in range(1240, 2300, 3):
            check(cols, float(area))


def test_fm_views_keep_their_columns_order_and_ranks():
    for name, rows in FM_VIEWS.items():
        v = _View(name, rows)
        P.squad_fm_widths({name: (v, v.read_typetree())})
        cols = v.saved['m_tableView']['m_tableConfig']
        assert [(c['m_columnID'], c['m_columnMetadata']['m_priority'], c['m_columnMetadata']['m_growWeight'])
                for c in cols] == [(c, p, -1.0) for c, _, p, _ in rows]


def test_only_fm_squad_views_are_changed(capsys):
    rows = [('position-dropdown', 0, 0, 15), ('portrait-name', 0, 0, 30)]
    views = {n: _View(n, rows) for n in ('FirstTeamTableGeneralInfo', 'FirstTeamTableReports-PhoneLandscape',
                                         'FirstTeamTableHomeGrownStatus-Short', 'FirstTeamTableHidden',
                                         'InternationalFirstTeamTableGeneralInfo', 'FirstTeamTableStatsxG')}
    changed = P.squad_fm_widths({n: (v, v.read_typetree()) for n, v in views.items()})
    assert changed == ['FirstTeamTableStatsxG']
    assert [c['m_columnMetadata']['m_widthOverride'] for c in views['FirstTeamTableStatsxG'].saved['m_tableView']
            ['m_tableConfig']] == [110.0, P.SQUAD_NAME]


def test_a_missing_column_is_reported(capsys):
    v = _View('FirstTeamTableReports', [('position-dropdown', 0, 0, 15), ('portrait-name', 0, 0, 30)])
    P.squad_fm_widths({'FirstTeamTableReports': (v, v.read_typetree())})
    assert 'SKIP: FirstTeamTableReports has no column' in capsys.readouterr().out


def test_expiry_dates_have_room_for_the_clock():
    """FM's ExpiryDateCell: 8 of padding, a 16-unit clock, a 4-unit gap, the date and a 4-unit margin (0.7.88 run:
    "30/6/20..." at 95). The widest date ("30/10/2030", 82.9 at 14 px on Larger text) needs 114.9."""
    assert P.EXPIRES >= 114.9
    for v, spec in P.SQUAD_VIEWS.items():
        for c, w, _ in spec:
            if c in ('contract-expiry-date', 'contract-offered-expiry-date'):
                assert w >= P.EXPIRES, (v, c, w)
    # Loans: FM's factory draws the loan's end date with the same cell (and its clock)
    import rework as R
    assert R.EXPIRES == P.EXPIRES
    assert [w for c, _, w, _ in R.LOAN_COLS if c == 'loan-contract-expirydate'] == [P.EXPIRES]
