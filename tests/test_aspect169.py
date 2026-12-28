"""16:9 release, Task 4: the table views Outlier rebuilt for 21:9 rank their columns at 16:9 so a narrower table drops
the least useful first (aspect169.py; docs/release-16x9.md, Table views). No bundles needed: the patch runs on stand-in
views. The real build is checked by the bundle check in the plan (every listed view ranked, no SKIP lines)."""
import copy
import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), 'builder'))
import aspect169 as A
import engine
import rework as R

# the column each view's rows are named by (identity is always shown)
NAMES = {'portrait-name', 'name', 'name-playingtime', 'portrait-name-job'}

VIEWS = (['FirstTeamTable' + v for v in ('GeneralInfo', 'SelectionInfo', 'Contract', 'Development', 'PlayingTime',
                                         'Dynamics', 'Transfer')]
         + ['SearchResultsTable' + v for v in ('Overview', 'GeneralInfo', 'ScoutPosition', 'Contract', 'Transfer',
                                               'SelectionInfo', 'ScoutTransfer')]
         + ['TacticTeamSelectionTableView' + v for v in ('OverviewSelectionInfo', 'PossessionSelectionInfo',
                                                         'BothSelectionInfo', 'OverviewFitness')]
         + ['RecruitmentFocusPlayerPoolTableOverview', 'RecruitmentSquadPlannerTable', 'PlayerLoansCompactTable',
            'IndividualTrainingDetailedViewTable']
         + ['NonPlayerStaffListTable' + v for v in ('CoachingAttributes', 'MedicalAttributes', 'MentalAttributes',
                                                    'ScoutingAttributes', 'Contract')])


class _View:
    """a stand-in for one table view object in the bundle"""
    def __init__(self, name, cols):
        self.tt = {'m_Name': name, 'm_tableView': {'m_tableConfig': [
            {'m_columnID': c, 'm_columnMetadata': {'m_priority': 0, 'm_widthOverride': 50.0}} for c in cols]}}
        self.saved = None

    def read_typetree(self):
        return copy.deepcopy(self.saved if self.saved is not None else self.tt)

    def save_typetree(self, tt):
        self.saved = copy.deepcopy(tt)


class _Ctx:
    def __init__(self, aspect, objs):
        self.aspect, self.objs = aspect, objs


def _prios(view):
    return {c['m_columnID']: c['m_columnMetadata']['m_priority'] for c in view.saved['m_tableView']['m_tableConfig']}


def test_every_view_has_a_core_and_a_drop_order():
    assert sorted(A.RANKS) == sorted(VIEWS)
    for v, (core, drop) in A.RANKS.items():
        assert core and drop, v
        assert NAMES & set(core), f'{v}: the name column must be in the core'
        assert not set(core) & set(drop), f'{v}: a column in both'
        assert len(set(core)) == len(core) and len(set(drop)) == len(drop), f'{v}: a column twice'


def test_priorities():
    assert A.priorities(('a', 'b'), ('x', 'y', 'z')) == {'a': 0, 'b': 0, 'x': 3, 'y': 2, 'z': 1}


def test_loans_ranks_cover_the_loans_column_set():
    core, drop = A.RANKS[R.LOAN_VIEW]
    assert sorted(core + drop) == sorted(c for c, *_ in R.LOAN_COLS)


def test_only_the_squad_views_are_ranked_at_21x9():
    """the squad table is narrower than General Info's columns at 21:9 too (tests/test_squad_tables.py); the other
    views keep FM's order there and are not read"""
    assert A.BOTH_ASPECTS == tuple(v for v in VIEWS if v.startswith('FirstTeamTable'))

    class OnlySquad(dict):
        def get(self, k, *a):
            assert k.startswith('FirstTeamTable'), f'the 21:9 build read {k}'
            return dict.get(self, k, *a)
    objs = OnlySquad({v: _View(v, list(A.RANKS[v][0]) + list(A.RANKS[v][1])) for v in A.BOTH_ASPECTS})
    assert A.rank_columns(_Ctx('21:9', objs)) == f'{len(A.BOTH_ASPECTS)} views'
    gi = _prios(objs['FirstTeamTableGeneralInfo'])
    assert gi['portrait-name'] == 0 and gi['hierarchy-overall-happiness'] == max(gi.values())


def test_ranks_each_view_at_16x9_and_keeps_its_order(monkeypatch):
    monkeypatch.setattr(A, 'RANKS', {'V': (('n', 'p'), ('x', 'y'))})
    v = _View('V', ['p', 'x', 'n', 'y'])
    assert A.rank_columns(_Ctx('16:9', {'V': v})) == '1 views'
    assert _prios(v) == {'n': 0, 'p': 0, 'x': 2, 'y': 1}
    assert [c['m_columnID'] for c in v.saved['m_tableView']['m_tableConfig']] == ['p', 'x', 'n', 'y']
    assert all(c['m_columnMetadata']['m_widthOverride'] == 50.0 for c in v.saved['m_tableView']['m_tableConfig'])


def test_a_view_with_other_columns_is_left_as_it_is(monkeypatch, capsys):
    monkeypatch.setattr(A, 'RANKS', {'V': (('n',), ('x',)), 'W': (('n',), ('x',)), 'X': (('n',), ('x',)),
                                     'Y': (('n',), ('x',))})
    extra, missing, twice, ok = _View('V', ['n', 'x', 'e']), _View('W', ['n']), _View('X', ['n', 'x', 'x']), _View('Y', ['x', 'n'])
    assert A.rank_columns(_Ctx('16:9', {'V': extra, 'W': missing, 'X': twice, 'Y': ok})) == '1 views'
    assert extra.saved is None and missing.saved is None and twice.saved is None
    assert _prios(ok) == {'n': 0, 'x': 1}
    out = capsys.readouterr().out
    assert out.count('SKIP') == 3 and "'V'" in out and "'W'" in out and "'X'" in out


def test_a_missing_view_is_reported(monkeypatch, capsys):
    monkeypatch.setattr(A, 'RANKS', {'V': (('n',), ('x',))})
    assert A.rank_columns(_Ctx('16:9', {})) is None
    assert 'SKIP' in capsys.readouterr().out


def test_registered_after_every_table_view_patch():
    import engine
    import patches  # noqa: F401  (registers every patch, aspect169 last)
    names = [n for b, n, _ in engine.PATCHES if b == engine.TABLE_VIEWS]
    assert names[-2:] == [A.NAME, A.WIDTHS_NAME]


# ---- 16:9 widths (WIDTHS_169): the Portal's league table and fixture list at 16:9 (check 2 dumps c2plt, c2pfx)

# The two views as built (views.py on the 16:9 bundle, 20 Dec): (id, width, min, grow, priority, breakpoints)
PORTAL_LT_169 = [('position', 0, 0, 0, 0, -1), ('inf', 44, 44, 0, 4, 4), ('team-short-name', 150, 120, 1, 0, -1),
                 ('games-played', 40, 36, 0, 0, -1), ('games-won', 40, 28, 0, 1, 4), ('games-drawn', 40, 28, 0, 3, 4),
                 ('games-won-on-pens', 40, 28, 0, 5, 4), ('games-lost-on-pens', 40, 28, 0, 6, 4),
                 ('games-lost', 40, 28, 0, 2, 4), ('goals-for', 40, 28, 0, 7, -1), ('goals-against', 40, 28, 0, 8, -1),
                 ('goal-difference', 44, 36, 0, 0, -1), ('points', 44, 40, 0, 0, -1), ('form', 68, 56, 0, 9, 4)]
PORTAL_FX_169 = [('tv', 0, 0, 0, 1, 4), ('date', 0, 0, 0, 0, -1), ('time', 62, 62, 0, 2, -1), ('club', 0, 0, 1, 0, -1),
                 ('venue', 0, 0, 0, 0, -1), ('result', 0, 0, 0, 0, -1), ('comp', 75, 0, 0, 0, -1)]
# FM's factories (ui-tablefactories): CompetitionLeagueTableFactory, FixtureListElementTableFactory {id: (default, min, auto)}
LEAGUE_FACTORY = {'position': (55.0, 50.0, True), 'team-short-name': (45.0, 45.0, True), 'games-played': (32.0, 32.0, True),
                  'games-won': (32.0, 32.0, True), 'goal-difference': (32.0, 32.0, True), 'points': (32.0, 32.0, True),
                  'form': (80.0, 80.0, True), 'inf': (60.0, 50.0, True)}
FIXTURE_FACTORY = {'date': (75.0, 75.0, True), 'club': (120.0, 85.0, True), 'venue': (50.0, 50.0, False),
                   'result': (75.0, 75.0, True), 'comp': (85.0, 75.0, True), 'tv': (30.0, 30.0, False),
                   'time': (45.0, 45.0, True)}
LEAGUE_ROW_169, FIXTURE_ROW_169 = 329.0, 364.9   # the rows' widths in the dumps (no selection column in either)


def _view_cfg(spec):
    return [{'m_columnID': i, 'm_columnMetadata': {'m_widthOverride': float(w), 'm_minWidthOverride': float(mn),
                                                   'm_growWeight': float(g), 'm_priority': p,
                                                   'm_applicableBreakpoints': bp}} for i, w, mn, g, p, bp in spec]


def _laid_out(cfg, factory, area):
    import fmtable
    cols = fmtable.columns(cfg, factory)
    return fmtable.share(fmtable.kept(cols, area, selection=False), area, selection=False)


class _CfgView(_View):
    def __init__(self, name, spec):
        self.tt = {'m_Name': name, 'm_tableView': {'m_tableConfig': _view_cfg(spec)}}
        self.saved = None


def test_portal_widths_at_16x9_only():
    objs = {'PortalLeagueTableTableViewSettings': _CfgView('lt', PORTAL_LT_169),
            'PortalFixtureScheduleTableViewSettings': _CfgView('fx', PORTAL_FX_169)}
    r = A.widths_169(_Ctx('21:9', objs))
    assert isinstance(r, engine.Unused)
    assert all(o.saved is None for o in objs.values())
    assert A.widths_169(_Ctx('16:9', objs)) == '2 views'          # the injuries view isn't given here (SKIP)
    for v in objs:
        widths = A.WIDTHS_169[v]
        got = {c['m_columnID']: c['m_columnMetadata'] for c in objs[v].saved['m_tableView']['m_tableConfig']}
        for cid, (w, mn) in widths.items():
            assert (got[cid]['m_widthOverride'], got[cid]['m_minWidthOverride']) == (w, mn)
        # the other columns as built
        before = {c['m_columnID']: c['m_columnMetadata'] for c in objs[v].tt['m_tableView']['m_tableConfig']}
        assert all(got[c] == before[c] for c in got if c not in widths)


def test_portal_widths_model_the_dumps_before_the_change():
    # FM's share before the change: the dumps' cells to the unit (c2plt team 147.9; c2pfx date 68.3, club 109.4)
    lt = _laid_out(_view_cfg(PORTAL_LT_169), LEAGUE_FACTORY, LEAGUE_ROW_169)
    assert (lt['position'], lt['team-short-name']) == (54.0, 148.0)
    fx = _laid_out(_view_cfg(PORTAL_FX_169), FIXTURE_FACTORY, FIXTURE_ROW_169)
    assert (fx['date'], fx['club']) == (68.0, 109.0)
    assert set(fx) == {'date', 'club', 'venue', 'result', 'comp'}   # tv and time left out at 16:9


def _changed(spec, widths):
    out = []
    for i, w, mn, g, p, bp in spec:
        if i in widths: w, mn = widths[i]
        out.append((i, w, mn, g, p, bp))
    return out


def test_portal_names_whole_at_16x9():
    lt = _laid_out(_view_cfg(_changed(PORTAL_LT_169, A.WIDTHS_169['PortalLeagueTableTableViewSettings'])),
                   LEAGUE_FACTORY, LEAGUE_ROW_169)
    assert lt['team-short-name'] - 20.1 >= 128.6 + 1   # "Roda JC Kerkrade" (c2plt) beside its badge
    assert min(lt['games-played'], lt['goal-difference'], lt['points']) >= 36   # one to three characters, "Pld" "GD" "Pts"
    assert sum(lt.values()) <= LEAGUE_ROW_169
    fx = _laid_out(_view_cfg(_changed(PORTAL_FX_169, A.WIDTHS_169['PortalFixtureScheduleTableViewSettings'])),
                   FIXTURE_FACTORY, FIXTURE_ROW_169)
    assert set(fx) == {'date', 'club', 'venue', 'result', 'comp'}
    assert fx['club'] - 19.3 >= 106.0 + 1   # "PSV Eindhoven" at 14 px (cut to "PSV Eindh..." in the check)
    assert (fx['date'], fx['result'], fx['comp']) == (72.0, 54.0, 70.0)   # their contents: 71.6, 49, 58 (69 with "KNVB")
    assert fx['venue'] >= 26.0                                                # "H" between 8-unit margins
    assert sum(fx.values()) <= FIXTURE_ROW_169


# ---- 16:9 widths: Medical Centre > Current Injuries (check 2 dump c2med: 934.5 units with FM's selection column)
# FM's view as shipped (unchanged by the 21:9 build): one column id twice for other Information Display sizes
INJURIES = [('portrait-name-playingtime', 384, 384, -1, 0, 6), ('portrait-name-playingtime', 140, 140, -1, 0, 25),
            ('injury-detailed', 280, 280, -1, 0, 6), ('injury-detailed-no-image', 170, 170, -1, 0, 25),
            ('injury-severity', 140, 140, -1, 0, 6), ('injury-severity-small', 94, 94, -1, 0, 1),
            ('Injury-treatment', 120, 120, -1, 0, 6), ('Injury-treatment-small', 100, 100, -1, 0, 25),
            ('injury-target-return-fixture', 180, 180, -1, 0, 6), ('injury-duration', 150, 150, -1, 0, 30),
            ('injury-duration', 96, 96, -1, 0, 1)]
INJURIES_ROW_169 = 934.5


def _injuries(cfg):
    import fmtable
    cols = fmtable.columns(cfg, {})
    return fmtable.share(fmtable.kept(cols, INJURIES_ROW_169), INJURIES_ROW_169)


def test_injury_widths_change_only_what_fm_builds_at_large():
    objs = {'SquadCurrentInjuriesLargeTable': _CfgView('inj', INJURIES)}
    assert A.widths_169(_Ctx('16:9', objs)) == '1 views'
    want = A.WIDTHS_169['SquadCurrentInjuriesLargeTable']
    for before, after in zip(objs['SquadCurrentInjuriesLargeTable'].tt['m_tableView']['m_tableConfig'],
                             objs['SquadCurrentInjuriesLargeTable'].saved['m_tableView']['m_tableConfig']):
        m = after['m_columnMetadata']
        if before['m_columnMetadata']['m_applicableBreakpoints'] & 4:        # built at Large
            assert (m['m_widthOverride'], m['m_minWidthOverride']) == want[after['m_columnID']]
        else:                                                                 # Standard / Small entries as FM ships them
            assert m == before['m_columnMetadata']


def test_injuries_at_16x9_show_when_each_player_is_back():
    # FM's share before the change: the dump's columns to the unit (c2med: 272, 199, 99, 85, 128, 107)
    old = _injuries(_view_cfg(INJURIES))
    assert list(old.values()) == [272.0, 199.0, 99.0, 85.0, 128.0, 107.0]
    new = _injuries(_view_cfg(_changed(INJURIES, A.WIDTHS_169['SquadCurrentInjuriesLargeTable'])))
    assert new['injury-duration'] >= 120                       # "11 days - 4 weeks" in its pill (102.6 at 12 px)
    assert new['portrait-name-playingtime'] - 78.7 >= 159.2 + 4   # the save's longest name at 14 px, after the portrait
    assert new['injury-target-return-fixture'] > old['injury-target-return-fixture']
    for c in ('injury-detailed', 'injury-severity', 'Injury-treatment'):
        assert new[c] == old[c]
    assert sum(new.values()) <= INJURIES_ROW_169 - 44


def test_the_tactics_table_leaves_a_little_of_its_room_over():
    """0.47.2: as wide as its view to the unit, the table had a scroll bar. It is about 1,105 wide; no column takes what is left"""
    import aspect169
    for view in aspect169.FIXED_169:
        assert aspect169.WIDTHS_169[view]['name'][0] >= 208            # "Bruno Guimarães" beside shirt, icon and menu
        assert all(w == least for w, least in aspect169.WIDTHS_169[view].values())
