"""The Tactics pitch's markers (pitch.py): values written into a template, and a second one of an element, on a small stand-in
with the shape of FM's templates (no game files in the repo). That the patches fit FM's own templates shows in the patch run."""
import os, re, sys

import pytest

sys.path.insert(0, os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), 'builder'))
import engine
import patches  # noqa: F401  (registers the patches in their order)
import pitch as P
from test_popup import FakeObject

V = 'UnityEngine.UIElements.VisualElement'


def _stand_in():
    """root (rule 0) > a (rule 1) > b (rule 1)"""
    refs = []
    for rid, parent, kids, rule in ((10, -1, [20], 0), (20, 10, [30], 1), (30, 20, [], 1)):
        refs.append({'rid': rid, 'data': {'m_Id': rid, 'm_FullTypeName': V, 'm_Classes': [], 'm_Parent': {'rid': parent}, 'm_RuleIndex': rule,
                                          'm_Children': [{'rid': k} for k in kids], 'm_SerializedData': {'rid': rid + 1}}})
        refs.append({'rid': rid + 1, 'data': {'name': 'n%d' % rid}})
    sheet = FakeObject({'m_Rules': [{'m_Properties': []}, {'m_Properties': [{'m_Id': 131105, 'm_Values': [{'m_ValueType': 3, 'valueIndex': 0}]}]}],
                        'dimensions': [{'unit': 1, 'value': 80.0}], 'floats': [], 'strings': [], 'colors': []})
    sheet.path_id = 7
    t = engine.Tree(FakeObject({'references': {'RefIds': refs}, 'inlineSheet': {'m_PathID': 7}}))
    env = type('Env', (), {'objects': [sheet]})
    return t, type('C', (), {'env': env}), sheet


def _values(st, t, rid):
    out = {}
    for p in st['m_Rules'][t.refs[rid]['data']['m_RuleIndex']]['m_Properties']:
        v = p['m_Values'][0]; out[p['m_Id']] = st[{2: 'floats', 3: 'dimensions', 4: 'colors', 7: 'strings'}[v['m_ValueType']]][v['valueIndex']]
    return out


def test_a_shared_rule_is_split_before_it_changes():
    t, ctx, sheet = _stand_in(); s = P.Inline(ctx, t)
    s.put(20, width=34.0, align_self='flex-start', flex_shrink=0, background_color=(0.0, 0.5, 1.0, 1.0)); s.save()
    assert _values(sheet.saved, t, 30) == {131105: {'unit': 1, 'value': 80.0}}
    assert _values(sheet.saved, t, 20) == {131105: {'unit': 1, 'value': 34.0}, 131074: 'flex-start', 131085: 0.0,
                                           458752: {'r': 0.0, 'g': 0.5, 'b': 1.0, 'a': 1.0}}


def test_a_colour_is_never_auto():
    """Unity can't read a word as a colour and wrote an error at every making of the match's score (72 in the 0.39.1 session)"""
    t, ctx, sheet = _stand_in(); s = P.Inline(ctx, t)
    s.put(20, color=(1.0, 1.0, 1.0, 1.0)); s.put(20, color=None, height=None); s.save()
    assert P.PROPS['color'] not in [p['m_Id'] for p in sheet.saved['m_Rules'][t.refs[20]['data']['m_RuleIndex']]['m_Properties']]


def test_the_page_of_a_tab_takes_no_size():
    """FM takes width and height off it when another tab is opened: the menus of 0.38 were their head only from then on"""
    t, ctx, _ = _stand_in(); s = P.Inline(ctx, t)
    t.refs[10]['data']['m_FullTypeName'] = 'SI.UI.SwitchElement'
    t.refs[5] = {'rid': 5, 'data': {'m_FullTypeName': 'SI.Bindable.TabGroup', 'm_Children': [{'rid': 10}]}}
    page = t.children(10)[0]; s.put(page, flex_grow=1); s.put(page, height=None)
    with pytest.raises(P.Unexpected): s.put(page, height=20.0)
    s.put(30, height=20.0)


def test_one_players_tweaks_are_given_every_name_fm_asks_for():
    """without isgoalkeeper FM answers nothing at all (0.38: a player picked, and no tweaks)"""
    code = open(os.path.join(os.path.dirname(P.__file__), 'matchmenus.py'), encoding='utf-8').read()
    man = code[code.index('def tweak_man'):code.index('def tweak_player')]
    assert "('isgoalkeeper', 'person.IsGoalkeeper')" in man and man.index("('person',") < man.index("('isgoalkeeper',")


def test_a_second_element_keeps_the_values_written_into_the_first():
    t, _, _ = _stand_in(); new = P._twin(t, 20, 10, 900)
    assert t.refs[new]['data']['m_RuleIndex'] == 1 and t.refs[t.children(new)[0]]['data']['m_RuleIndex'] == 1
    assert t.refs[new]['data']['m_Id'] != 20 and t.children(10) == [20, new]


def test_the_face_ends_where_the_shirt_did():
    # the shirt row starts 32 above the card and FM's shirt (34, 3 down) had its last units behind it; most of the face stays in front
    assert 0 < P.FACE_TOP + P.FACE - 32 <= P.FACE / 5
    assert sum(f.__module__ == 'pitch' for _, _, f in engine.PATCHES) == 3


def test_the_plugin_puts_back_the_face_as_it_was_made():
    """Preferences > Outlier > Player pictures: back from Rectangle to Circle (owner, 1 Jan 2027). The same numbers stand in the template's patches"""
    at = os.path.dirname(os.path.dirname(P.__file__)); read = lambda *p: open(os.path.join(at, *p), encoding='utf-8').read()
    cs = read('plugin', 'Outlier', 'PitchFrameRule.cs') + read('plugin', 'Outlier', 'Olr.cs'); n = lambda k: float(re.search(r'\b%s = (-?[\d.]+)f?[,;]' % k, cs)[1]); rgb = lambda k: [int(re.search(r'\b%s = 0x(\w{6})' % k, cs)[1][i:i + 2], 16) for i in (0, 2, 4)]
    assert n('Face') == P.FACE and n('RingInk') == P.RING[3] and rgb('FaceGround') == [round(c * 255) for c in P.GROUND[:3]] and rgb('FaceRing') == [round(c * 255) for c in P.RING[:3]]
    made = read('builder', 'tactics.py'); assert 'right=%s if full' % n('Pencil') in made and 'bottom=%s if full' % n('PencilUp') in made
    assert "'border_%s_width' % e: 1.5" in read('builder', 'pitch.py') and n('Edge') == 1.5
    # the box under it starts at 32 and covers the upright frame's foot
    assert 1 <= P.FACE_TOP + n('High') - 32 <= 4


def test_a_length_can_be_auto():
    t, ctx, sheet = _stand_in(); s = P.Inline(ctx, t)
    s.put(20, flex_basis=None, flex_grow=1); s.save()
    props = {p['m_Id']: p['m_Values'] for p in sheet.saved['m_Rules'][t.refs[20]['data']['m_RuleIndex']]['m_Properties']}
    assert props[131082] == [{'m_ValueType': 1, 'valueIndex': 2}]                    # Unity's keyword list: inherit, initial, auto


def test_five_boxes_in_a_row_do_not_touch():
    # Tactics' pitches are 452 wide (FM's .tactics-collapsable-pitch-expanded), five places across
    assert P.WIDE + 2 <= 452 / 5
    # FM's rows stand 77 apart: the next picture starts below the box
    assert P.HIGH + 32 - P.FACE_TOP <= 77


def test_the_box_is_one_dark_with_no_gap_between_its_rows():
    """0.49.0, 28 Dec 2026: a dot of the pitch's halfway line between the roles and the stars, and the stars and the name on two darks"""
    name = lambda c: engine.arg(engine.STR_T, b'\x01' + engine.vs(c)); kids = {1: [2, 5], 2: [3, 4], 3: [], 4: [], 5: []}
    kinds = {1: 'ComponentElement', 2: 'FMPitchPosition', 3: 'VisualElement', 4: 'SIStyleSetter', 5: 'VisualElement'}
    classes = {1: ['tactics-position-details-layout'], 4: ['tactics-visualiser-player-bottom']}
    refs = []
    for r, k in kids.items():
        refs.append({'rid': r, 'data': {'m_Id': r, 'm_FullTypeName': 'X.' + kinds[r], 'm_Classes': classes.get(r, []), 'm_RuleIndex': -1, 'm_Children': [{'rid': x} for x in k],
                                        'm_Parent': {'rid': next((q for q in kids if r in kids[q]), -1)}, 'm_SerializedData': {'rid': r + 10}}})
        refs.append({'rid': r + 10, 'data': {'name': '', 'BindFunction': {'m_inputs': {'m_variable': {'m_argumentBytes': list(name(b'other') + name(P.FM_DARK))}}}}})
    t = engine.Tree(FakeObject({'references': {'RefIds': refs}}))
    P._ground(t)
    assert bytes(t.refs[14]['data']['BindFunction']['m_inputs']['m_variable']['m_argumentBytes']) == name(b'other') + name(P.DARK)     # the stars' own class
    assert t.refs[2]['data']['m_Classes'] == ['background-black']                              # what the rows stand in: seen where two come out a dot apart


def test_the_name_has_the_room_the_plugin_counts_with():
    src = open(os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), 'plugin', 'Outlier', 'PitchFit.cs')).read()
    room = float(re.search(r'const float Room = ([0-9.]+)f', src)[1])
    # the box in the In and Out of Possession template comes out 0.7 narrower
    assert P.NAME_ROOM - 1.5 <= room <= P.NAME_ROOM - 0.7
    # "Capobianco" is 61.3 wide in FM's condensed face at 14 (its own glyph widths)
    assert room >= 61.3


def test_the_feet_fit_their_row_and_stay_off_the_stars():
    assert P.FOOT[1] <= P.STARS
    assert P.WIDE / 2 + 22 < P.WIDE - P.FEET_END - 2 * P.FOOT[0] - P.FOOT_GAP          # five stars are 43 wide, in the middle


def test_a_property_can_have_several_values():
    t, ctx, sheet = _stand_in(); s = P.Inline(ctx, t)
    s.put(20, background_size=[12.0, 12.0], background_position_x=['left', 1.0]); s.save()
    st = sheet.saved; props = {p['m_Id']: p['m_Values'] for p in st['m_Rules'][t.refs[20]['data']['m_RuleIndex']]['m_Properties']}
    assert [st['dimensions'][v['valueIndex']] for v in props[458757]] == [{'unit': 1, 'value': 12.0}] * 2
    assert [v['m_ValueType'] for v in props[458754]] == [7, 3] and st['strings'][props[458754][0]['valueIndex']] == 'left'


def test_the_hover_icon_has_room_for_rounding():
    # its element can lose one dot of the screen a side: a unit where the page is drawn at its own size, less on larger screens
    assert P.ROUND >= 1 and P.ICON + 2 * P.ROUND <= min(P.SPOT, P.BAR)
