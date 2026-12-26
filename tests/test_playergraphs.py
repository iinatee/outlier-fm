"""A player's own Player Analytics (playergraphs.py): the names the template and the plugin know each other by are the same on both sides."""
import os, re, sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, ROOT)
import playergraphs as G                                                       # noqa: E402


def read(*p): return open(os.path.join(ROOT, *p), encoding='utf-8').read()


def test_the_plugin_finds_the_places_and_the_graphs():
    picker, rows = read('plugin', 'Outlier', 'Picker.cs'), read('plugin', 'Outlier', 'TileRows.cs')
    assert re.search(r'Slot = "(\w+)", LineName = "(\w+)"', picker).groups() == (G.LIST, G.LINE)
    for tag in G.TAGS: assert f'ClassListContains("{tag}")' in rows


def test_its_rows_are_the_data_hubs():
    assert float(re.search(r'DH_TILE = ([\d.]+)', read('ultrawide_port.py')).group(1)) == G.TILE
