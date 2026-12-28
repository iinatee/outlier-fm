"""cuts169.py: what it changes is 16:9's alone but for the Squad Planner's two, and the Fixture Schedule keeps one column for the competition there. Stand-in views, no bundles."""
import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), 'builder'))
import cuts169 as C
import engine
import variants


class _Obj:
    def __init__(self, tt): self.tt = tt; self.saves = 0
    def read_typetree(self): return self.tt
    def save_typetree(self, tt): self.tt = tt; self.saves += 1


class _Ctx:
    def __init__(self, aspect, objs): self.aspect, self.objs = aspect, objs


def _view():
    def col(i, *asks): return {'m_columnID': i, 'm_columnMetadata': {'m_optionalConditions': [{'m_path': {'m_path': p}, 'm_inverseCheck': n} for p, n in asks]}}
    return _Obj({'m_tableView': {'m_tableConfig': [col('result'), col('competition', ('usesmallview', 1)), col('competition-short', ('usesmallview', 0))]}})


def _mine(): return [(n, f) for _, n, f in engine.PATCHES if f.__module__ == 'cuts169']


def test_only_the_squad_planner_at_21_9():
    both = [n for n, _ in _mine() if not n.startswith('16:9: ')]; assert len(_mine()) == 7 and len(both) == 2 and all(n.startswith('Squad Planner: ') for n in both)
    for name, f in _mine():
        if name in both: continue
        assert isinstance(f(_Ctx('21:9', {})), engine.Unused), name


def test_the_whole_name_of_the_competition_whatever_the_page_asks():
    o = _view(); f = dict(_mine())['16:9: the Fixture Schedule names its competitions']; assert f(_Ctx('16:9', {'CalendarFixtureTableViewSettings': o}))
    cols = o.tt['m_tableView']['m_tableConfig']; assert [c['m_columnID'] for c in cols] == ['result', 'competition'] and cols[1]['m_columnMetadata']['m_optionalConditions'] == []


def test_the_rule_for_the_wheels_names_is_only_in_the_16_9_sheets():
    root = os.path.dirname(os.path.dirname(os.path.abspath(__file__))); css = open(os.path.join(root, 'skin/variants/16x9/styles/cards.add.uss'), encoding='utf-8').read()
    assert '.olr-suits ' in css and 'olr-suits' not in open(os.path.join(root, 'skin/outlier/styles/cards.uss'), encoding='utf-8').read(); assert '16:9' in variants.ASPECTS
