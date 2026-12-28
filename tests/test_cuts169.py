"""cuts169.py: what it changes is 16:9's alone but for the Squad Planner's two. No bundles."""
import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), 'builder'))
import cuts169 as C
import engine
import variants


class _Ctx:
    def __init__(self, aspect, objs): self.aspect, self.objs = aspect, objs


def _mine(): return [(n, f) for _, n, f in engine.PATCHES if f.__module__ == 'cuts169']


def test_only_the_squad_planner_at_21_9():
    both = [n for n, _ in _mine() if not n.startswith('16:9: ')]; assert len(_mine()) == 10 and len(both) == 2 and all(n.startswith('Squad Planner: ') for n in both)
    for name, f in _mine():
        if name in both: continue
        assert isinstance(f(_Ctx('21:9', {})), engine.Unused), name


def test_the_rule_for_the_wheels_names_is_only_in_the_16_9_sheets():
    root = os.path.dirname(os.path.dirname(os.path.abspath(__file__))); css = open(os.path.join(root, 'skin/variants/16x9/styles/cards.add.uss'), encoding='utf-8').read()
    assert '.olr-suits ' in css and 'olr-suits' not in open(os.path.join(root, 'skin/outlier/styles/cards.uss'), encoding='utf-8').read(); assert '16:9' in variants.ASPECTS
