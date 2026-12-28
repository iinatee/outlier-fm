"""The two tiles beside the transfer history (transfers.py): the words fit the room FM's tile has, and the tree edit keeps
every text and drops only the icons and boxes. The template here is a small stand-in with the shape of FM's (no game files
in the repo)."""
import os, sys

import pytest

sys.path.insert(0, os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), 'builder'))
import engine
import transfers as T

INSIDE = 288            # units inside a 4 x 2 tile at 21:9
LABELS = {'Done Deals': 69, 'Foreign Import': 90, 'Total Spent': 68, 'Incoming Manager': 115, 'Outgoing Manager': 114}


def test_labels_fit_beside_each_other():
    three = LABELS['Done Deals'] + LABELS['Foreign Import'] + LABELS['Total Spent']
    assert INSIDE - three >= 2 * 24                         # gaps of 24 at least
    two = LABELS['Incoming Manager'] + LABELS['Outgoing Manager'] + 2 * (8 + 13)
    assert INSIDE - two >= 16


def test_long_name_fits_its_column():
    total = sum(w for _, w, _ in T.COLUMNS)
    assert total == 280                                     # the tile's own width, so FM scales nothing
    assert T.COLUMNS[0][1] >= 156 and T.COLUMNS[1][1] >= 72


class FakeObject:
    def __init__(self, tt): self.tt, self.saved = tt, None
    def read_typetree(self): return self.tt
    def save_typetree(self, tt): self.saved = tt


def _template():
    refs, n = [], [0]

    def el(kind, name, classes, kids=(), **data):
        n[0] += 2; rid, sid = n[0], n[0] + 1
        # FM writes sizes into this template beside the classes: a rule number is a set of them. No class or sheet beats one.
        rule = data.pop('rule', -1)
        refs.append({'rid': rid, 'data': {'m_Id': rid, 'm_FullTypeName': kind, 'm_Classes': list(classes), 'm_RuleIndex': rule, 'm_Parent': {'rid': -1},
                                          'm_Children': [{'rid': k} for k in kids], 'm_SerializedData': {'rid': sid}}})
        refs.append({'rid': sid, 'data': {'name': name, **data}})
        for r in refs:
            if r['rid'] in kids: r['data']['m_Parent'] = {'rid': rid}
        return rid
    V, X = 'UnityEngine.UIElements.VisualElement', 'SI.Bindable.SIText'

    def cell(what):
        value, label = el(X, 'text', ['heading-md'], DebugDisplay='4'), el(X, 'text', ['body-sm', 'content-ellipsis'], DebugDisplay=what)
        rows = [el(V, '', ['row-direction-normal', 'width-100-percent'], [k]) for k in (value, label)]
        return el(V, 'Frame', ['frame-size-small'], [el(V, 'Icon', ['icon']), el(V, '', [], rows)], rule=1)   # 34 high, 12 under it
    cols = [el(V, 'Frame', ['flex-grow-class'], [cell(w) for w in ws], rule=0) for ws in   # a third of the tile wide
            (('Done Deals', 'Incoming Manager'), ('Foreign import', 'Outgoing Manager'), ('Total spent',))]
    el('UnityEngine.UIElements.UXML', '', [], [el(V, 'main-container', ['row-direction-normal', 'flex-grow-class'], cols)])
    return {'references': {'RefIds': refs}}


class Ctx:
    def __init__(self, objs): self.objs = objs
    def tree(self, name): return engine.Tree(self.objs[name]) if name in self.objs else None


def _texts(tt, rid=None):
    """the tree as nested lists of texts"""
    refs = {r['rid']: r['data'] for r in tt['references']['RefIds']}
    root = next(k for k, d in refs.items() if d.get('m_FullTypeName', '').endswith('UXML')) if rid is None else rid
    d = refs[root]
    if d['m_FullTypeName'].endswith('SIText'): return refs[d['m_SerializedData']['rid']]['DebugDisplay']
    kids = [_texts(tt, k['rid']) for k in d['m_Children']]
    return kids[0] if len(kids) == 1 else kids


def test_ins_and_outs_rows():
    o = FakeObject(_template()); before = len(o.tt['references']['RefIds'])
    assert T.ins_and_outs(Ctx({T.INS_AND_OUTS: o}))
    assert _texts(o.saved) == [[['4', 'Done Deals'], ['4', 'Foreign import'], ['4', 'Total spent']],
                               [['Incoming Manager', '4'], ['Outgoing Manager', '4']]]
    refs = {r['rid']: r['data'] for r in o.saved['references']['RefIds']}
    assert before - len(refs) == 2 * 11                     # five icons, five boxes, the third column
    for d in refs.values():                                 # nothing points at what went, and parents agree with children
        for k in d.get('m_Children', []): assert refs[k['rid']]['m_Parent']['rid'] in refs and k['rid'] in refs
        if d.get('m_FullTypeName'): assert d['m_SerializedData']['rid'] in refs


def test_ins_and_outs_keeps_none_of_fms_sizes():
    """0.10.14 in the game: the two rows are FM's old columns, which FM had written "33% wide" into, so everything was
    squeezed into a third of the tile"""
    o = FakeObject(_template())
    assert T.ins_and_outs(Ctx({T.INS_AND_OUTS: o}))
    boxes = [r['data'] for r in o.saved['references']['RefIds'] if r['data'].get('m_FullTypeName', '').endswith('.VisualElement')]
    assert len(boxes) == 1 + 2 + 5 + 10 and all(d['m_RuleIndex'] == -1 for d in boxes)


def test_ins_and_outs_figures_stay_on_one_line():
    o = FakeObject(_template()); T.ins_and_outs(Ctx({T.INS_AND_OUTS: o}))
    refs = {r['rid']: r['data'] for r in o.saved['references']['RefIds']}
    figures = [d for d in refs.values() if d.get('m_FullTypeName', '').endswith('SIText') and refs[d['m_SerializedData']['rid']]['DebugDisplay'] == '4']
    assert len(figures) == 5 and all(T.ONE_LINE in d['m_Classes'] for d in figures)


@pytest.mark.parametrize('key, was, now', [('name', 'main-container', 'body'), ('DebugDisplay', 'Done Deals', 'Deals')])
def test_another_template_is_left_alone(key, was, now):
    tt = _template(); o = FakeObject(tt)
    for r in tt['references']['RefIds']:
        if r['data'].get(key) == was: r['data'][key] = now
    assert not T.ins_and_outs(Ctx({T.INS_AND_OUTS: o})) and o.saved is None


def test_transfers_tile_uses_the_view():
    rid = {'rid': 1, 'data': {'m_Id': 1, 'm_FullTypeName': 'SI.Bindable.StreamedTable', 'm_Children': [], 'm_SerializedData': {'rid': 2}}}
    f = {'m_target': {'m_guid': T.FROM_IDS}, 'm_inputs': {'m_variable': {'m_argumentBytes': [1]}}}
    o = FakeObject({'references': {'RefIds': [rid, {'rid': 2, 'data': {'name': 'table', 'InitFunction': f}}]}})
    assert T.transfers_columns(Ctx({T.TRANSFERS: o}))
    assert f['m_target']['m_guid'] == T.FROM_VIEW and T.VIEW_GUID.encode() in bytes(f['m_inputs']['m_variable']['m_argumentBytes'])
    assert not T.transfers_columns(Ctx({T.TRANSFERS: o}))   # once only


def test_the_tiles_need_no_style_of_their_own():
    css = ''.join(open(os.path.join(os.path.dirname(__file__), '..', 'skin', 'outlier', 'styles', f)).read() for f in ('rework.uss',))
    assert '.' + T.LINE in css
