"""Outlier's performance budget (perf_budget.py) holds for the skin in this repo, and its checks catch what they should."""
import os, sys

sys.path.insert(0, os.path.join(os.path.dirname(__file__), '..', 'builder'))
import perf_budget as pb

SKIN = os.path.join(os.path.dirname(__file__), '..', 'skin', 'outlier')


def test_skin_is_within_budget():
    summary, fails = pb.check_skin(SKIN)
    assert not fails, summary + '\n' + '\n'.join(fails)


def test_selector_shapes():
    assert pb.is_universal_rightmost('.olr-list > *')
    assert not pb.is_universal_rightmost('.olr-list > .olr-item')
    assert pb.is_type_rightmost('#player TemplateContainer')
    assert pb.is_type_rightmost('.a > Button:hover')
    assert not pb.is_type_rightmost('Button .olr-x')
    assert not pb.is_type_rightmost('#Card-frame')
    assert pb.compounds('.a .b > .c:hover') == ['.a', '.b', '.c:hover']


def test_catches_heavy_sheet(tmp_path):
    (tmp_path / 'styles').mkdir()
    (tmp_path / 'styles' / 'bad.uss').write_text(
        ':root { --x: 1; }\n'
        '.a > * { color: red; }\n'
        '.a .b .c .d .e .f { color: red; }\n'
        '.g { transition-duration: 0.3s; }\n'
        '.h { transition-duration: 0s; }\n')
    _, fails = pb.check_skin(str(tmp_path))
    text = '\n'.join(fails)
    assert '.a > *' in text
    assert '.a .b .c .d .e .f' in text
    assert '0.3s' in text
    assert '.h' not in text
    assert len(fails) == 3


def test_comments_and_root_ignored(tmp_path):
    (tmp_path / 'ok.uss').write_text('/* .a > * { } */\n:root { --olr-deep: #0B1016; }\n.olr-x { color: red; }\n')
    summary, fails = pb.check_skin(str(tmp_path))
    assert not fails and '1 selectors' in summary


def test_root_only_classes_counted_apart():
    for s in ('.olr-a14-c03', '.olr-b2-c11'): assert pb.ROOT_ONLY.fullmatch(s)
    # anything an ordinary element can match is an ordinary selector
    for s in ('.olr-a14-c03 .title', '.olr-a14-c03:hover', '.olr-menu-row', '#x.olr-b2-c11'): assert not pb.ROOT_ONLY.fullmatch(s)
    m = pb.measure_skin(SKIN)
    assert m['root_only'] >= 288 and m['selectors'] > 1000


def test_large_image_caught(tmp_path):
    png = b'\x89PNG\r\n\x1a\n' + b'\x00\x00\x00\x0dIHDR' + (2048).to_bytes(4, 'big') + (16).to_bytes(4, 'big')
    (tmp_path / 'big.png').write_bytes(png)
    _, fails = pb.check_skin(str(tmp_path))
    assert any('2048x16' in f for f in fails)


def test_of_a_switchs_two_sides_the_larger_counts():
    def el(rid, kind, *kids): return {'rid': rid, 'data': {'m_FullTypeName': kind, 'm_Children': [{'rid': k} for k in kids]}}
    side = [el(3, 'V'), el(4, 'V', 5, 6), el(5, 'V'), el(6, 'V'), {'rid': 7, 'data': {'name': 'a record, no element'}}]
    assert pb.made([el(1, 'V', 2), el(2, 'SI.Bindable.BindableSwitchElement', 3, 4)] + side) == 5
    assert pb.made([el(1, 'V', 2), el(2, 'V', 3, 4)] + side) == 6


def test_a_switch_keeps_the_children_fm_asks_for():
    def el(i, kind, n): return {'rid': i, 'data': {'m_FullTypeName': kind, 'm_Id': i, 'm_Children': [{'rid': 90 + k} for k in range(n)]}}
    fms = pb.switches([el(1, 'SI.Bindable.BindableSwitchElement', 2), el(2, 'V', 2), {'rid': 3, 'data': {'name': 'no element'}}])
    assert fms == {1: 2}
    assert pb.short({1: 1}, fms) == [1]
    assert not pb.short({1: 2, 8: 1}, fms)                          # as many as FM's; one of our own
