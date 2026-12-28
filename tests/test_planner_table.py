"""Squad Planner tables (Recruitment > Squad Planner), laid out as FM lays them out (fmtable.py). No game files needed.

The 0.7.88 run (20 Dec 2026) found the Planning view's name column at FM's 138: 169 units at 21:9 ("Juan Fernando Tr...",
"Domestic Cup Goalkee...") and about 140 at 16:9 ("Thabiso Bartl..."). Its cell needs the name plus 34 and the agreed
playing time under it plus 28: "Aleksandar Spasojevic" 193, "Hot Prospect for the Future" 192 (patches.PLANNER_NAME).

Column areas: 21:9 from dump v1-0782/v1spl1 (the table 1,551.4 wide, its cells 1,542.9 with the 44-unit selection
column). 16:9 from the same layout: the planner tile is 1,624 wide at 16:9 (dump c2spl, Full Squad View) less its
padding 34.2, the position column on its left (612.9 at 21:9, FM's fixed width) and the scroller 8.4: 968.5. The run's
"Thabiso Bartl..." fits that (FM's 138 scaled to about 140 there)."""
import copy
import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), 'builder'))
import aspect169 as A
import fmtable as T
import patches as P

AREA_219, AREA_169 = 1542.9, 968.5
FIXED = {'drag-column-icon-position', 'transfer-value'}   # FM's table factory doesn't let these grow or shrink
SP = 'RecruitmentSquadPlannerTable'


class _View:
    """a table view as patches reads it from FM's bundle: its columns (column, width override, minimum override)"""
    def __init__(self, name, cols):
        self.tt = {'m_Name': name, 'm_tableView': {'m_tableConfig': [
            {'m_columnID': c, 'm_columnMetadata': {'m_widthOverride': float(w), 'm_minWidthOverride': float(mn),
                                                    'm_growWeight': -1.0, 'm_priority': 0,
                                                    'm_applicableBreakpoints': -1, 'm_required': 0}}
            for c, w, mn in cols]}}
        self.saved = None

    def read_typetree(self):
        return copy.deepcopy(self.saved if self.saved is not None else self.tt)

    def save_typetree(self, tt):
        self.saved = copy.deepcopy(tt)


def _cols(*ids):
    return [(c, 0, 0) for c in ids]


# FM 27.2.1's views as patches.table_fixes reads them: the columns it copies from each. The planner's own columns carry
# FM's widths where table_fixes keeps them (the drag handle and position 130, the flags 75, the season's star range 91,
# the remove button 55); the two other planner views are written out whole (width 0: the factory's default).
FORM = [('drag-column-icon-position', 130, 130), ('inf-squad-planner', 100, 100), ('name-playingtime', 0, 0),
        ('scouted-best-position-and-short-role-and-widget', 100, 80), ('club-apps', 50, 44), ('club-assists', 50, 44),
        ('club-goals', 50, 44), ('average-club-rating', 60, 60), ('remove-column', 50, 50)]
REPORTS = [('drag-column-icon-position', 130, 130), ('inf-squad-planner', 100, 100), ('name-playingtime', 0, 0),
           ('assistant-opinion-player-style', 100, 100), ('assistant-opinion-best-position', 60, 60),
           ('assistant-opinion-best-role', 70, 70), ('ip-star-range-for-squad-planner-season', 100, 100),
           ('remove-column', 50, 50)]
FM_VIEWS = {
    SP: [('drag-column-icon-position', 130, 130), ('inf-squad-planner', 75, 75), ('name-playingtime', 0, 0),
         ('scouted-best-position-and-short-role-and-widget', 0, 0), ('ip-star-range-for-squad-planner-season', 91, 91),
         ('transfer-value', 0, 0), ('tactical-effectiveness-gauge-for-position-and-tactic', 0, 0),
         ('remove-column', 55, 55)],
    'RecruitmentSquadPlannerTableFormOverall': FORM,
    'RecruitmentSquadPlannerTableReports': REPORTS,
    'RecruitmentFocusPlayerPoolTableOverview': _cols(
        'inf', 'name', 'nation-small', 'nation-flag-small', 'age', 'club-icon-only-small', 'scouted-best-position-and-role',
        'tactical-effectiveness-gauge', 'club-and-division', 'transfer-value', 'recommendation-short-text',
        'recommendation-grade-only'),
    'RecruitmentFocusPlayerPoolTableGeneralInfo': _cols(
        'scout-opinion-current-ability', 'scout-opinion-potential-ability', 'wage', 'contract-expiry-date'),
    'SquadInjuryRiskLevelSeverityTable': _cols('portrait-name', 'injury-risk-reason', 'injury-risklevel'),
    'SearchResultsTableScoutTransfer': _cols(
        'inf-recruitment', 'portrait-name', 'age', 'scouting-costs', 'transfer-value', 'scouted-min-wage',
        'scouted-max-wage', 'scout-opinion-current-ability', 'scout-opinion-potential-ability',
        'recommendation-short-text', 'recommendation-grade-only', 'days-since-last-scouted'),
    'SearchResultsTableContract': _cols('club-player-search', 'club-icon-only-small'),
    'SearchResultsTableScoutPosition': _cols('tactical-effectiveness-gauge'),
    'IndividualTrainingDetailedViewTable': _cols('portrait-name-job', 'portrait-name-position', 'position',
                                                 'training-rating'),
    # columns table_fixes takes from whichever view has them first
    'SearchResultsTableGeneralInfo': _cols('potential-ability-stars', 'scouted-best-position', 'training-workload',
                                           'training-happiness', 'condition-icon', 'match-sharpness'),
}


def built(views=FM_VIEWS):
    """the views after patches.table_fixes, as {name: [(column, width, minimum)]} (only the views it changed)"""
    class Ctx:
        pass
    ctx = Ctx()
    ctx.objs = {n: _View(n, cols) for n, cols in views.items()}
    P.table_fixes(ctx)
    return {n: [(c['m_columnID'], c['m_columnMetadata']['m_widthOverride'], c['m_columnMetadata']['m_minWidthOverride'])
                for c in o.saved['m_tableView']['m_tableConfig']]
            for n, o in ctx.objs.items() if o.saved is not None}


BUILT = built()
PLANNING = BUILT[SP]


def cols(spec, ranked):
    pr = A.priorities(*A.RANKS[SP]) if ranked else {}
    return [T.Column(c, float(w), float(mn), -1.0, pr.get(c, 0), c not in FIXED) for c, w, mn in spec]


def check(spec, ranked, area):
    got = T.layout(cols(spec, ranked), area)
    for c, w, _ in spec:
        if c in got:
            assert got[c] >= w, f'{c} squeezed to {got[c]} of {w} at {area}'
    assert got['name-playingtime'] >= P.PLANNER_NAME
    return got


def test_planner_name_holds_the_longest_names_and_playing_times():
    assert P.PLANNER_NAME >= 193.4      # "Aleksandar Spasojevic" 159.2 + 34.2; "Hot Prospect for the Future" 191.7


def test_planning_view_keeps_every_column_at_21x9():
    got = check(PLANNING, False, AREA_219)       # 21:9 doesn't rank this view (aspect169.BOTH_ASPECTS: squad only)
    assert set(got) == {c for c, *_ in PLANNING}


def test_planning_view_is_built_with_room_for_names_and_dates():
    widths = {c: w for c, w, _ in PLANNING}
    assert widths['name-playingtime'] == P.PLANNER_NAME and widths['contract-expiry-date'] == P.EXPIRES
    assert all(w > 0 for w in widths.values())            # every width is set: none falls back to the factory's


def test_planning_view_at_16x9_leaves_out_money_and_the_gauge_not_the_names():
    got = check(PLANNING, True, AREA_169)
    assert {c for c, *_ in PLANNING} - set(got) == {'wage', 'transfer-value', 'contract-expiry-date',
                                                     'tactical-effectiveness-gauge-for-position-and-tactic'}
    for area in range(950, 1600, 3):              # a little narrower or wider: still nothing squeezed
        check(PLANNING, True, float(area))


def test_the_other_planner_views_keep_the_name_whole_at_both_aspects():
    for v in P.PLANNER_OTHER_VIEWS:
        spec = BUILT[v]
        assert [c for c, *_ in spec] == [c for c, *_ in FM_VIEWS[v]]          # FM's columns, in FM's order
        assert [(w, mn) for c, w, mn in spec if c == 'name-playingtime'] == [(P.PLANNER_NAME, 190.0)]
        factory = [(c, w, mn) for c, w, mn in spec]
        for area in (AREA_169, AREA_219):
            check(factory, False, area)


def test_planner_name_widths_reports_what_it_cannot_find(capsys):
    two = _View('RecruitmentSquadPlannerTableFormOverall', [('name-playingtime', 0, 0), ('name-playingtime', 0, 0)])
    assert P.planner_name_widths({two.tt['m_Name']: (two, two.read_typetree())}) == []
    out = capsys.readouterr().out
    assert 'SKIP: RecruitmentSquadPlannerTableFormOverall has 2 name-playingtime columns' in out
    assert 'SKIP: view not found RecruitmentSquadPlannerTableReports' in out
    assert two.saved is None


def test_every_expiry_date_table_fixes_sizes_has_room_for_the_clock():
    """FM's expiry cell (the clock) on the Squad Planner, Recruitment focus and scouting views (test_squad_tables has
    the squad views and Loans)"""
    dates = [(v, w) for v, spec in BUILT.items() for c, w, _ in spec if c == 'contract-expiry-date']
    assert sorted(v for v, _ in dates) == ['RecruitmentFocusPlayerPoolTableOverview', SP,
                                           'SearchResultsTableScoutTransfer']
    assert all(w >= P.EXPIRES for _, w in dates), dates


def test_planning_view_is_ranked_as_built():
    assert {c for c, *_ in PLANNING} == set(A.RANKS['RecruitmentSquadPlannerTable'][0]) | set(
        A.RANKS['RecruitmentSquadPlannerTable'][1])


# ---- Position view, the first XI table (ultrawide_port: InitFunction column list, FM's factory widths shared out in
# proportion). 21:9 1,239 units (dump v1spl1, fourteen columns then: the name 213.9); 16:9 the planner table's 976.9 less
# the issues column (280 and a 24 gap) and the scroller 7.7: 665.
XI_FACTORY = {'portrait-name': 200, 'assistant-opinion-current-ability-in-selected-ip-role': 125,
              'assistant-opinion-current-ability-in-selected-oop-role': 125, 'tactical-effectiveness-role-suitability': 50,
              'tactical-effectiveness-gauge': 50, 'form': 64, 'last-five-matches-rating': 90, 'average-rating': 90,
              'stats-overall-appearances': 60, 'goals': 60, 'expected-goals': 60, 'stats-overall-assists': 60,
              'expected-assists': 60}
XI_219, XI_169 = 1239.2, 665.0
XI_NAME = 55 + 159.2 + 1         # portrait and gaps, "Aleksandar Spasojevic" at 14 px


def xi_name(columns, area):
    return XI_FACTORY['portrait-name'] * area / sum(XI_FACTORY[c] for c in columns)


def test_first_xi_names_whole_at_both_aspects():
    import ultrawide_port as uw
    assert set(uw.PLANNER_XI_COLUMNS) == set(XI_FACTORY)
    # the dump's fourteen columns left the name 213.9 (its cells: 1,239.2), this model 214.8: a unit short
    assert round(XI_FACTORY['portrait-name'] * XI_219 / (sum(XI_FACTORY.values()) + 60), 1) == 214.8
    assert xi_name(uw.PLANNER_XI_COLUMNS, XI_219) >= XI_NAME
    assert xi_name(uw.PLANNER_XI_COLUMNS, XI_169) < 125                   # the 0.7.88 run: about eight letters
    assert set(uw.PLANNER_XI_COLUMNS_NARROW) < set(uw.PLANNER_XI_COLUMNS)
    assert xi_name(uw.PLANNER_XI_COLUMNS_NARROW, XI_169) >= XI_NAME


def test_the_16x9_build_takes_the_narrow_first_xi(monkeypatch):
    import ultrawide_port as uw
    for name in ('SRC', 'OUT', 'STAT_PANELS', 'KEY_FINDINGS_FOLD', 'ALL_BOOKMARKS', 'PLANNER_XI_NARROW', 'load', 'save'):
        monkeypatch.setattr(uw, name, getattr(uw, name))       # _ultrawide sets these; put them back afterwards
    seen = {}

    class Ctx:
        src, env = None, None

    for aspect in ('16:9', '21:9'):
        ctx = Ctx(); ctx.aspect = aspect
        P._ultrawide(ctx, lambda: seen.__setitem__(aspect, uw.PLANNER_XI_NARROW))
    assert seen == {'16:9': True, '21:9': False}


# ---- the position each of the first eleven is picked in (planner.py), first in that table: its width doesn't follow the table's
def xi_name_beside_position(aspect, area):
    import planner as N
    wide = dict(XI_FACTORY)
    if aspect == '16:9': wide.update({'tactical-effectiveness-gauge': 78, N.IP: N.STARS_169, N.OOP: N.STARS_169})    # the gauge: cuts169.py
    cols = N.columns(aspect); assert cols[0] == N.COLUMN and cols.count(N.COLUMN) == 1
    return wide['portrait-name'] * (area - N.WIDE) / sum(wide[c] for c in cols[1:])


def test_first_xi_names_stay_whole_beside_the_position():
    assert xi_name_beside_position('21:9', XI_219) >= XI_NAME
    assert xi_name_beside_position('16:9', XI_169 + 32) >= XI_NAME - 0.5      # cuts169.eleven gives the table 32 more


def test_the_longest_position_fits_its_box():
    import planner as N
    assert N.WIDE - N.GAP - 2 * 1.3 - N.INSET >= 46.0                         # "WB (R)" in the game (test_tacticcells.py)
