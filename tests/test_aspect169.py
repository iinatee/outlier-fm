"""16:9 release, Task 4: the table views Outlier rebuilt for 21:9 rank their columns at 16:9 so a narrower table drops
the least useful first (aspect169.py; docs/release-16x9.md, Table views). No bundles needed: the patch runs on stand-in
views. The real build is checked by the bundle check in the plan (every listed view ranked, no SKIP lines)."""
import copy
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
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
    assert names[-1] == A.NAME
