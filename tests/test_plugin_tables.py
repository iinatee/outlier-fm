"""Checks on tables written in the plugin's C# source (League.cs) that the C# tests can't reach without the game.

The measures themselves are ScoreRule.Raws since 0.13: a template weighs the first ScoreRule.Shown of them, the rest are 0
(League.T) unless League.KeeperExtras gives a keeper one."""
import os
import re

PLUGIN = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), 'plugin', 'Outlier')
SRC = os.path.join(PLUGIN, 'League.cs')


def _block(src, name):
    m = re.search(r'Template\[\]\s+' + name + r'\s*=\s*\{(.*?)\n\s*\};', src, re.S)
    assert m, name
    return re.findall(r'T\("([^"]+)",\s*"([^"]+)",\s*([^,]+),\s*([\d,\s]+)\)', m.group(1))


def _shown():
    src = open(os.path.join(PLUGIN, 'ScoreRule.cs')).read()
    m = re.search(r'Raw\[\]\s+Raws\s*=\s*\{(.*?)\n\s*\};', src, re.S)
    keys = re.findall(r'\bR\("([^"]+)"', m.group(1))
    n = int(re.search(r'const int Shown = (\d+)', src).group(1))
    assert len(set(keys)) == len(keys) > n
    return keys[:n]


def test_every_template_and_role_weighs_every_measure():
    src = open(SRC).read()
    n = len(_shown())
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
