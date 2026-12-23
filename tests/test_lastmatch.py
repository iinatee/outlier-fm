"""Data Hub > Last Match (lastmatch.py): the page's plan, without FM's files."""
import os, re, sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, ROOT)
import lastmatch as L                                                          # noqa: E402


def test_two_wide_graphs_over_five_fill_the_twenty_columns():
    for y in (0, 4):
        row = sorted((x, w) for x, top, w in L.PLACES.values() if top == y)
        at = 0
        for x, w in row: assert x == at; at += w
        assert at == 20
    assert [sum(y == top for _, y, _ in L.PLACES.values()) for top in (0, 4)] == [2, 5]


def test_the_pass_maps_pop_up_has_room_for_its_three_columns():
    wide = L.POP[0] * 82 - 16 - 2 * L.HOLD
    pitch = wide - L.TEXT - 2 * L.GAP - 1 - 20 - L.LIST
    high = L.POP[1] * 82 - 16 - L.HOLD - 4 - 28
    assert pitch >= 640 and 1.35 <= pitch / high <= 1.6                        # drawn 640 x 415
    assert 26 + 11 * 35 + 28 <= L.POP[1] * 82 - 16 - L.HOLD - 4               # the heading, eleven players, the two buttons


def test_the_plugin_knows_the_names_the_templates_give():
    py = open(os.path.join(ROOT, 'lastmatch.py'), encoding='utf-8').read() + open(os.path.join(ROOT, 'setpieces.py'), encoding='utf-8').read()
    cs = ''.join(open(os.path.join(ROOT, 'plugin/Outlier', n), encoding='utf-8').read() for n in ('LastMatch.cs', 'SetPiecePage.cs', 'ZoneMaps.cs'))
    given = set(re.findall(r"'(olr-(?:lm|sp)-[a-z]+)'", py)) - {'olr-lm-names', 'olr-lm-rule', 'olr-sp-rule'}
    for name in given: assert name in cs or f'"{name[7:]}"' in cs or f'Prefix + "{name[7:]}"' in cs, name
