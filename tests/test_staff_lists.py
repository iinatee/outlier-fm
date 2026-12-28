"""Club > Staff lists (N1, 20 Dec 2026 run, dumps v1-0787/n1stc and n1stf): the staff list views get widths from their
texts (patches.table_fixes), and FM still scales the set to the table. No bundles needed: stand-in views with FM 27.2.1's
own column sets."""
import copy
import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), 'builder'))
import aspect169 as A
import fmtable
import patches as P

COACHING = ['portrait-name', 'team', 'clubjob', 'attackingcoachingattribute', 'defendingcoachingattribute',
            'goalkeepingcoachingattribute', 'fitnesscoachingattribute', 'possessioncoachingattribute',
            'setpiecescoachingattribute', 'tacticalcoachingattribute', 'technicalcoachingattribute',
            'workingwithyoungstersattribute']
MEDICAL = ['portrait-name', 'team', 'clubjob', 'physiotherapyattribute', 'sportsscienceattribute',
           'adaptabilityattribute', 'motivatingattribute']
MENTAL_INT = ['portrait-name', 'team', 'internationaljob', 'adaptabilityattribute', 'authorityattribute',
              'determinationattribute', 'motivatingattribute', 'peoplemanagementattribute', 'tacticalknowledgeattribute']
# FM's own widths in the Contract view (the rest 0: the factory's defaults)
CONTRACT = [('portrait-name', 0), ('team', 0), ('clubjob', 0), ('age', 32), ('nationality', 52), ('fpt', 0),
            ('context-contract-type', 0), ('context-contract-wage-no-border', 0), ('context-contract-expiry-date-small', 70)]
# FM's staff table factory (NonPlayerTableFactory) default widths, used where a view gives none
FACTORY = {'portrait-name': 120, 'team': 100, 'clubjob': 128, 'internationaljob': 128, 'age': 56, 'nationality': 75,
           'fpt': 69, 'context-contract-type': 100, 'context-contract-wage-no-border': 150,
           'context-contract-expiry-date-small': 200}


class _View:
    def __init__(self, cols):
        self.tt = {'m_tableView': {'m_tableConfig': [
            {'m_columnID': c, 'm_columnMetadata': {'m_widthOverride': float(w), 'm_minWidthOverride': float(w),
                                                   'm_growWeight': -1.0, 'm_priority': 0}} for c, w in cols]}}

    def read_typetree(self):
        return copy.deepcopy(self.tt)

    def save_typetree(self, tt):
        self.tt = copy.deepcopy(tt)


def _views():
    return {'NonPlayerStaffListTableCoachingAttributes': _View([(c, 0) for c in COACHING]),
            'NonPlayerStaffListTableMedicalAttributes': _View([(c, 0) for c in MEDICAL]),
            'NonPlayerStaffListTableMentalAttributes_International': _View([(c, 0) for c in MENTAL_INT]),
            'NonPlayerStaffListTableContract': _View(CONTRACT)}


def _fix(objs):
    """patches.staff_list_widths as table_fixes calls it: {name: (object, typetree)}"""
    return P.staff_list_widths({n: (o, o.read_typetree()) for n, o in objs.items()})


def _cols(view):
    return {c['m_columnID']: c['m_columnMetadata'] for c in view.tt['m_tableView']['m_tableConfig']}


def _shown(view, table):
    """each column's width as FM lays the view out at a table width: its width (or the factory's), all scaled to fill"""
    base = {c: (m['m_widthOverride'] or FACTORY.get(c, 100)) for c, m in _cols(view).items()}
    k = table / sum(base.values())
    return {c: w * k for c, w in base.items()}


def test_staff_views_get_widths_from_their_texts():
    objs = _views()
    assert _fix(objs) == sorted(objs)
    for name, v in objs.items():
        cols = _cols(v)
        assert (cols['portrait-name']['m_widthOverride'], cols['portrait-name']['m_minWidthOverride']) == (225, 120), name
        assert (cols['team']['m_widthOverride'], cols['team']['m_minWidthOverride']) == (100, 80), name
        job = 'internationaljob' if 'internationaljob' in cols else 'clubjob'
        assert (cols[job]['m_widthOverride'], cols[job]['m_minWidthOverride']) == (185, 100), name
        for c, m in cols.items():
            if c.endswith('attribute'):
                assert (m['m_widthOverride'], m['m_minWidthOverride']) == (46, 40), (name, c)
            assert m['m_growWeight'] == -1.0 and m['m_priority'] == 0, (name, c)   # FM still scales the set
    contract = _cols(objs['NonPlayerStaffListTableContract'])
    assert {c: contract[c]['m_widthOverride'] for c in ('age', 'nationality', 'fpt', 'context-contract-expiry-date-small')} \
        == {'age': 32, 'nationality': 52, 'fpt': 0, 'context-contract-expiry-date-small': 70}   # FM's own, untouched


def test_names_and_jobs_fit_at_21x9():
    """The Coaching tab's list at 21:9 leaves 971 units for the columns (1,015 less the 44 of the tick column). In the
    20 Dec lists the longest name is 183.5 units (plus 36 for the picture and gaps), the longest job "Head of Youth
    Development" 168.8 ("Under 23s Goalkeeping Coach", not in this save, 183), "Senior Squad" 79.4 (plus 16)."""
    objs = _views()
    _fix(objs)
    for name in ('NonPlayerStaffListTableCoachingAttributes', 'NonPlayerStaffListTableMedicalAttributes',
                 'NonPlayerStaffListTableContract'):
        w = _shown(objs[name], 971.2)
        assert w['portrait-name'] >= 183.5 + 36.1, (name, w['portrait-name'])
        assert w['clubjob'] >= (168.8 + 4 if 'Contract' in name else 183), (name, w['clubjob'])
        assert w['team'] >= 79.4 + 15.8, (name, w['team'])
        assert all(v >= 44 for c, v in w.items() if c.endswith('attribute')), name   # a 28-unit badge and its header


def test_coaching_list_fits_at_16x9_once_the_team_goes():
    """At 16:9 the list leaves about 725 units: the team goes first (aspect169.RANKS) and the rest is scaled down."""
    objs = _views()
    _fix(objs)
    core, drop = A.RANKS['NonPlayerStaffListTableCoachingAttributes']
    assert drop == ('team',) and sorted(core + drop) == sorted(COACHING)
    v = objs['NonPlayerStaffListTableCoachingAttributes']
    full = sum(m['m_widthOverride'] for m in _cols(v).values())
    assert full > 725                                                   # all of it does not fit: FM drops by rank
    kept = full - _cols(v)['team']['m_widthOverride']
    k = min(1.0, 725 / kept)
    assert 225 * k >= 133.2 + 36.1                                      # the longest coaching name (133.2) still fits
    assert 46 * k >= 28.2 + 8                                           # the badge with room either side


# FM's staff table factory (NonPlayerTableFactory, ui-tablefactories): (default width, minimum); every column resizes
FACTORY_MIN = {'portrait-name': (120, 100), 'team': (100, 80), 'clubjob': (128, 0), 'internationaljob': (128, 0),
               'age': (56, 0), 'nationality': (75, 75), 'fpt': (69, 69), 'context-contract-type': (100, 80),
               'context-contract-wage-no-border': (150, 150), 'context-contract-expiry-date-small': (200, 200)}
ROW_21x9, ROW_16x9 = 1015.2, 769.1   # the list's row width (dumps n1stc and c2stfl)


def _laid_out(view, area, ranked=None):
    """the view's column widths as FM lays them out (fmtable), with aspect169's ranks if given"""
    cfg = copy.deepcopy(view.tt['m_tableView']['m_tableConfig'])
    pr = A.priorities(*A.RANKS[ranked]) if ranked else {}
    for c in cfg:
        c['m_columnMetadata'].setdefault('m_applicableBreakpoints', 31)
        c['m_columnMetadata']['m_priority'] = pr.get(c['m_columnID'], 0)
    factory = {c: (float(d), float(m), True) for c, (d, m) in FACTORY_MIN.items()}
    for c in cfg:
        factory.setdefault(c['m_columnID'], (100.0, 0.0, True))   # the attributes
    return fmtable.layout(fmtable.columns(cfg, factory), area)


def test_the_model_gives_fms_own_staff_lists():
    """FM's own Coaching view laid out as the dumps show it: 21:9 n1stc 93.2 76.8 99.1 78.1..., 16:9 c2stfl 69.1 57.7 74.4"""
    v = _views()['NonPlayerStaffListTableCoachingAttributes']
    assert list(_laid_out(v, ROW_21x9).values())[:4] == [93, 77, 99, 78]
    assert list(_laid_out(v, ROW_16x9).values())[:4] == [69, 58, 74, 58]


def test_club_staff_lists_by_fms_rules():
    """With the new widths, by FM's own rules: at 21:9 every club list keeps the longest name (183.5 + 36.1) and job
    whole; at 16:9 the Coaching list drops the team and keeps its longest name (133.2 + 36.1), the others keep every name."""
    objs = _views()
    _fix(objs)
    for name in ('NonPlayerStaffListTableCoachingAttributes', 'NonPlayerStaffListTableMedicalAttributes',
                 'NonPlayerStaffListTableContract'):
        w = _laid_out(objs[name], ROW_21x9)
        assert set(w) == set(_cols(objs[name])), name                     # nothing left out at 21:9
        assert w['portrait-name'] >= 183.5 + 36.1 and w['clubjob'] >= 168.8 + 4 and w['team'] >= 79.4 + 15.8, (name, w)
        w = _laid_out(objs[name], ROW_16x9, ranked=name)
        assert w['portrait-name'] >= (133.2 if 'Coaching' in name else 183.5) + 36.1, (name, w)
        assert w['clubjob'] >= 150, (name, w)
        assert all(v >= 40 for c, v in w.items() if c.endswith('attribute')), (name, w)
    assert 'team' not in _laid_out(objs['NonPlayerStaffListTableCoachingAttributes'], ROW_16x9,
                                   ranked='NonPlayerStaffListTableCoachingAttributes')
