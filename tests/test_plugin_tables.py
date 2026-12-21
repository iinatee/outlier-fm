"""Checks on tables written in the plugin's C# source (League.cs) that the C# tests can't reach without the game."""
import os
import re

SRC = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), 'plugin', 'Outlier', 'League.cs')


def _block(src, name):
    m = re.search(r'Template\[\]\s+' + name + r'\s*=\s*\{(.*?)\n\s*\};', src, re.S)
    assert m, name
    return re.findall(r'T\("([^"]+)",\s*"([^"]+)",\s*([^,]+),\s*([\d,\s]+)\)', m.group(1))


def _measures(src):
    m = re.search(r'Measure\[\]\s+Measures\s*=\s*\{(.*?)\n\s*\};', src, re.S)
    return re.findall(r'M\("([^"]+)"', m.group(1))


def test_every_template_and_role_weighs_every_measure():
    src = open(SRC).read()
    n = len(_measures(src))
    assert n == 18
    for name in ('Templates', 'Roles'):
        rows = _block(src, name)
        assert rows, name
        for full, short, mask, w in rows:
            ws = [int(x) for x in w.replace(' ', '').split(',') if x]
            assert len(ws) == n, (name, full, len(ws))
            assert all(0 <= x <= 3 for x in ws), full
            assert sum(ws) > 0, full


def test_roles_are_lenses_only_with_short_names():
    src = open(SRC).read()
    roles = _block(src, 'Roles')
    assert len(roles) == 11
    shorts = [r[1] for r in roles]
    assert len(set(shorts)) == len(shorts)
    positions = {r[1] for r in _block(src, 'Templates')}
    for full, short, mask, _ in roles:
        assert mask.strip() == '0', full      # never a player's peers
        assert len(short) <= 3, short         # "AM · as BWM" fits the 170 TEMPLATE column
        assert short not in positions, short
