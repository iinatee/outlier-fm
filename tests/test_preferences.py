"""preferences.py: what can be checked without FM's files"""
import os
import re
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, ROOT)
import engine  # noqa: E402
import patches  # noqa: E402,F401
import preferences as pr  # noqa: E402

read = lambda *p: open(os.path.join(ROOT, *p), encoding='utf-8').read()
CODE = read('preferences.py')
MINE = [p for p in engine.PATCHES if p[1].startswith('Preferences:')]


def test_every_part_is_in_fms_shared_bundle_and_has_a_name_of_its_own():
    # Data Language is FM's only window outside it with one of the changed rows
    assert len(MINE) == 43 and [name for b, name, _ in MINE if b != engine.GLOBAL] == ['Preferences: the switch in Data Language']
    assert len({name for _, name, _ in MINE}) == len(MINE)


def test_each_template_is_set_out_once():
    # a second patch of the same template would start its new elements at other numbers, but box it twice
    given = [fn.template for _, _, fn in MINE if hasattr(fn, 'template')]
    assert len(given) == len(set(given)) == len(MINE) - 2


def test_every_class_has_a_rule_and_every_rule_is_used():
    rules = re.sub(r'/\*.*?\*/', '', read('skin', 'outlier', 'styles', 'tactics.uss'), flags=re.S)
    assert set(re.findall(r"'(olr-pref-[a-z-]*)'", CODE)) == set(re.findall(r'\.(olr-pref-[a-z-]*)', rules)) == {'olr-pref-item', 'olr-pref-word'}


def test_no_colour_is_fixed():
    # a box, a heading and the open section follow the chosen theme: the only colours written here are see-through
    assert not re.findall(r'#[0-9A-Fa-f]{6}', CODE)
    assert pr.LINE[3] < 0.1 and len(re.findall(r'_color\s*=', CODE)) == 2


def test_the_right_side_of_quick_fits_the_window():
    # three boxes in the 580 there are at 21:9: 9 rows, 7 of them with a line under the name, one of those with two (sizes: 14 and 12, FM's lines are 1.533 as high)
    name, about, over = 14 * 1.533, 12 * 1.533, 2 * 3 + 1
    rows = 3 * max(pr.ROW, name + over) + 6 * (name + about + over) + 2 * about
    assert 3 * (pr.HEAD + 1) + 2 * pr.GAP + rows <= 580


class Tree:
    """as much of a template as remap needs"""
    def __init__(self, *paths):
        self.refs = {n + 10: {'rid': n + 10, 'data': {'uxmlAssetId': p[-1]}} for n, p in enumerate(paths)}
        self.R = list(self.refs.values())
        self.refs[1] = {'rid': 1, 'data': {'m_SerializedDataOverride': [{'m_ElementId': p[-1], 'm_ElementIdsPath': list(p), 'm_SerializedData': {'rid': n + 10}} for n, p in enumerate(paths)]}}

    def given(self): return self.refs[1]['data']['m_SerializedDataOverride']


def test_a_value_moves_to_the_element_that_took_its_place():
    t = Tree((5, 7, 8), (5, 9), (7, 9))
    assert pr.remap(t, (7, 8), (7, 3)) == 1
    assert [o['m_ElementIdsPath'] for o in t.given()] == [[5, 7, 3], [5, 9], [7, 9]]
    assert t.given()[0]['m_ElementId'] == t.refs[10]['data']['uxmlAssetId'] == 3


def test_a_value_for_a_word_that_went_is_dropped():
    t = Tree((5, 9), (5, 8))
    assert pr.remap(t, (5, 9), None) == 1
    assert [o['m_ElementIdsPath'] for o in t.given()] == [[5, 8]] and 10 not in t.refs and len(t.R) == 1


def test_every_outlier_variable_a_sheet_asks_for_exists():
    folder = os.path.join(ROOT, 'skin', 'outlier', 'styles')
    css = re.sub(r'/\*.*?\*/', '', ''.join(read(folder, f) for f in sorted(os.listdir(folder)) if f.endswith('.uss')), flags=re.S)
    assert set(re.findall(r'var\((--olr-[\w-]+)', css)) <= set(re.findall(r'(--olr-[\w-]+)\s*:', css))
