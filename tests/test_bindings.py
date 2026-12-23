"""tools_bindings.py: what FM can't run in a patched file is found before it reaches the game"""
import copy
import os
import struct
import sys

import pytest

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
import tools_bindings as T  # noqa: E402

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


def found(monkeypatch, ours):
    files = {'fm': FMS, 'ours': ours}
    monkeypatch.setattr(T, 'objects', lambda folder: [('b.bundle', 'Page', files[folder], 5)])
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
    monkeypatch.setattr(T, 'objects', lambda folder: [('b.bundle', 'Page', FMS if folder == 'fm' else edit(change), 5)])
    asked = []; T.faults(*T.learn('fm'), 'ours', asked)
    assert says in [why for why, *_ in asked]
