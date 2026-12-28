"""bindings.py: what FM can't run in a patched file is found before it reaches the game"""
import copy
import os
import struct
import sys

import pytest

sys.path.insert(0, os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), 'builder'))
import bindings as T  # noqa: E402

SHOW, SWITCH = '690be8be67e3d4a4c932f402d5a73176', 'f6f314e9db56227459137669d87c44e9'       # FM's "show by a number", "switch by a number"


def args(*kinds):
    out = bytes([len(kinds)])
    for t in kinds: body = bytes([len(t)]) + t.encode() + b'\x01\x04name'; out += struct.pack('<i', len(body)) + body
    return list(out)


def binding(guid, *kinds, kind=2):
    return {'m_kind': kind, 'm_direct': {'Path': {'m_path': ''}, 'Nullable': 0},
            'm_visualFunction': {'m_target': {'m_guid': guid}, 'm_inputs': {'m_variable': {'m_argumentBytes': args(*kinds)}}}}


def element(rid, kind, parent, kids=(), alias=None, rule=-1, **data):
    el = {'m_FullTypeName': 'SI.' + kind, 'm_Id': rid * 10, 'm_Parent': {'rid': parent}, 'm_Children': [{'rid': k} for k in kids],
          'm_SerializedData': {'rid': rid + 100}, 'm_RuleIndex': rule}
    if alias: el['m_TemplateAlias'] = alias
    return [{'rid': rid, 'type': {'class': 'VisualElementAsset'}, 'data': el},
            {'rid': rid + 100, 'type': {'class': kind + '/UxmlSerializedData'}, 'data': dict({'uxmlAssetId': rid * 10}, **data)}]


def template(*parts, usings=()):
    return {'m_Name': 'Page', 'm_VisualTree': {'rid': 1}, 'm_Usings': [{'alias': a, 'path': g} for a, g in usings],
            'references': {'RefIds': [r for p in parts for r in p]}}


FMS = template(element(1, 'Box', -2, (2, 3, 4)), element(2, 'SIVisible', 1, name='Caps', Binding=binding(SHOW, 'Double', 'Path')),
               element(3, 'BindableSwitchElement', 1, Binding=binding(SWITCH, 'Int32', 'Path')), element(4, 'Box', 1, alias='star'), usings=[('star', 'a' * 32)])
CHOICE = "SI.VisualScripting.EnumVisualArg`1[General+ComparisonOperator]"


def typed(guid, *pairs):
    """a function's binding with these (type, value bytes) as arguments"""
    out = bytes([len(pairs)])
    for t, v in pairs: body = bytes([len(t)]) + t.encode() + v; out += struct.pack('<i', len(body)) + body
    b = binding(guid); b['m_visualFunction']['m_inputs']['m_variable']['m_argumentBytes'] = list(out); return b


def compare(n): return typed('c' * 32, (CHOICE, struct.pack('<i', n)))
def picture(number): return typed('d' * 32, ('SI.VisualScripting.AssetReferenceVisualArg', b' ' + number.encode() + b'\x01\x00'))


# what the template inside has changed for this place: its element 77 is a text, 78 a box
FMS['references']['RefIds'] += [{'rid': 201, 'type': {'class': 'SIText/UxmlSerializedData'}, 'data': {'text': 'x'}}, {'rid': 202, 'type': {'class': 'Box/UxmlSerializedData'}, 'data': {'name': 'y'}}]
_by = {r['rid']: r['data'] for r in FMS['references']['RefIds']}
_by[4]['m_SerializedDataOverride'] = [{'m_ElementId': 77, 'm_ElementIdsPath': [77], 'm_SerializedData': {'rid': 201}}, {'m_ElementId': 78, 'm_ElementIdsPath': [78], 'm_SerializedData': {'rid': 202}}]
_by[101].update(Show=compare(2), Show_UxmlAttributeFlags=1, Icon=picture('e' * 32))


def found(monkeypatch, ours):
    files = {'fm': FMS, 'ours': ours}
    monkeypatch.setattr(T, 'objects', lambda folder, *a: [('b.bundle', 'Page', files[folder], 5)])
    return [why for _, _, _, why in T.check('fm', 'ours', log=lambda m: None)]


def edit(fn):
    t = copy.deepcopy(FMS); fn({r['rid']: r['data'] for r in t['references']['RefIds']}, t); return t


def test_fms_own_file_has_no_fault(monkeypatch):
    assert found(monkeypatch, copy.deepcopy(FMS)) == []


def test_the_fault_that_closed_fm_in_0_10_23(monkeypatch):
    """a function made for an element that can be shown, on a switch: right in every other way"""
    why, = found(monkeypatch, edit(lambda r, t: r[103].update(Binding=binding(SHOW, 'Double', 'Path'))))
    assert 'BindableSwitchElement.Binding' in why and SHOW in why


@pytest.mark.parametrize('change, says', [
    (lambda r, t: r[103].update(Binding=binding(SWITCH, 'Double', 'Path')), 'arguments'),
    (lambda r, t: r[103]['Binding']['m_visualFunction']['m_inputs']['m_variable'].update(m_argumentBytes=args('Int32', 'Path')[:-3]), 'cut short'),
    (lambda r, t: r[103].update(Binding=binding('', kind=1)), 'filled in this way'),
    (lambda r, t: r[2].update(m_FullTypeName='SI.Box'), 'with the properties of SIVisible'),
    (lambda r, t: t['m_Usings'][0].update(path='b' * 32), 'nothing of FM'),
    (lambda r, t: r[4].update(m_TemplateAlias='moon'), 'not declared'),
    (lambda r, t: t['m_Usings'].append({'alias': 'moon', 'path': 'a' * 32}), 'out of order'),
    (lambda r, t: r[4].update(m_RuleIndex=5), 'inline rule 5 of 5'),
    (lambda r, t: r[4].update(m_Id=20), 'shares its id'),
    (lambda r, t: r[4].update(m_Parent={'rid': 2}), 'names another'),
    (lambda r, t: r[2]['m_Children'].append({'rid': 4}), 'stands in 2 places'),
    (lambda r, t: r[1]['m_Children'].append({'rid': 9}), "isn't there"),
    (lambda r, t: r[4]['m_SerializedDataOverride'][0].update(m_SerializedData={'rid': 202}), 'changes element 77 inside its template as if it were Box'),
    (lambda r, t: r[4]['m_SerializedDataOverride'][0].update(m_ElementIdsPath=[79]), 'changes element 79'),
    (lambda r, t: r[101].update(Show=compare(99)), 'choice 99'),
    (lambda r, t: r[101].update(Show_UxmlAttributeFlags=0), 'told not to read'),
    (lambda r, t: r[101].update(Icon=picture('f' * 32)), 'nothing of FM'),
    (lambda r, t: t['m_Usings'][0].update(path='e' * 32), 'no template has this number'),      # a picture's
    (lambda r, t: t['references']['RefIds'].append({'rid': 4, 'data': r[4]}), '2 records have this number'),
])
def test_each_kind_of_fault_is_found(monkeypatch, change, says):
    assert any(says in why for why in found(monkeypatch, edit(change)))


def test_what_is_left_over_and_never_read_is_no_fault(monkeypatch):
    def change(r, t):
        r[1]['m_Children'].pop(); r[102]['Binding']['m_direct']['Path']['m_path'] = 'left.over'
    assert found(monkeypatch, edit(change)) == []


@pytest.mark.parametrize('change, says', [
    (lambda r, t: r[102]['Binding'].update(m_kind=1, m_direct={'Path': {'m_path': 'person.Agent'}}), "SIVisible.Binding reads 'agent'"),
    (lambda r, t: (r[1]['m_Children'].pop(), r[3]['m_Children'].append({'rid': 4}), r[4].update(m_Parent={'rid': 3})), 'star stands in BindableSwitchElement'),
    (lambda r, t: r[102].pop('name'), "FM's element 'Caps' is gone"),
])
def test_what_fm_never_does_itself_is_listed_to_look_at(monkeypatch, change, says):
    monkeypatch.setattr(T, 'objects', lambda folder, *a: [('b.bundle', 'Page', FMS if folder == 'fm' else edit(change), 5)])
    asked = []; T.faults(*T.learn('fm'), 'ours', asked)
    assert says in [why for why, *_ in asked]


def test_an_override_of_our_own_goes_by_what_stands_there(monkeypatch):
    """another place in a template of FM's than FM itself changes: right for the kind of element that is there"""
    def ours(kind): return edit(lambda r, t: (r[4]['m_SerializedDataOverride'][0].update(m_ElementIdsPath=[20], m_SerializedData={'rid': 203}), t['references']['RefIds'].append({'rid': 203, 'type': {'class': kind + '/UxmlSerializedData'}, 'data': {'name': 'y'}})))
    assert found(monkeypatch, ours('SIVisible')) == []
    assert found(monkeypatch, ours('SIText')) == ['changes element 20 inside its template as if it were SIText']


def test_an_object_that_cannot_be_read_or_is_gone_is_a_fault(tmp_path, monkeypatch):
    import types
    import engine
    class Obj:
        type = types.SimpleNamespace(name='MonoBehaviour')
        def __init__(self, n, tree): self.path_id, self.tree = n, tree
        def read_typetree(self):
            if self.tree is None: raise ValueError('cut short')
            return self.tree
    held = {'fm': [Obj(1, FMS), Obj(2, {'m_Name': 'a'}), Obj(3, {'m_Name': 'b'}), Obj(4, None)], 'ours': [Obj(1, FMS), Obj(2, None), Obj(4, None)]}
    for d in held: (tmp_path / d).mkdir(); (tmp_path / d / 'x.bundle').write_bytes(b'')
    monkeypatch.setattr(engine, 'load', lambda folder, f: types.SimpleNamespace(objects=held[os.path.basename(folder)], container={}))
    assert [(o, why) for _, o, _, why in T.check(str(tmp_path / 'fm'), str(tmp_path / 'ours'), log=lambda m: None)] == [('2', "can't be read"), ('3', "FM's object is gone")]


def test_a_list_of_choices_needs_a_template_with_a_root_for_bindings(monkeypatch):
    """0.34.0 closed at Staff > Responsibilities: SIRadioGroup.Build asks each item for its IBindingRoot and doesn't look whether there is one"""
    def rows(*parts, usings=()): t = template(element(1, 'Box', -2, [p[0]['rid'] for p in parts]), *parts, usings=usings); t['m_Name'] = 'Row'; return t
    page = template(element(1, 'Box', -2, (2,)), element(2, 'SIRadioGroup', 1, name='Groups', ItemTemplate={'m_AssetGUID': 'a' * 32}))
    component = {'rid': 300, 'type': {'class': 'BindingRootComponent/UxmlSerializedData'}, 'data': {'x': 1}}
    def says(row, inner=None):
        files = [('b.bundle', 'Page', page, 5), ('b.bundle', 'Row', row, 5)] + ([('b.bundle', 'Inner', inner, 5)] if inner else [])
        def objects(folder, *a):
            if len(a) > 3: a[3].update({'a' * 32: ('b.bundle', 'Row'), 'b' * 32: ('b.bundle', 'Inner')})
            return files
        monkeypatch.setattr(T, 'objects', objects); return [why for *_, why in T.check('fm', 'ours', log=lambda m: None)]
    why, = says(rows(element(2, 'BindingExpect', 1))); assert "'Groups'" in why and 'Row' in why and 'no root for bindings' in why
    assert says(rows(element(2, 'BindingRoot', 1))) == []
    with_component = rows(element(2, 'ComponentElement', 1)); with_component['references']['RefIds'].append(component); assert says(with_component) == []
    standing_on = rows(element(2, 'Box', 1, alias='inner'), usings=[('inner', 'b' * 32)])
    assert says(standing_on, rows(element(2, 'BindingRoot', 1))) == [] and len(says(standing_on, rows(element(2, 'Box', 1)))) == 1
