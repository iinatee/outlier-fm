"""A player's own Player Analytics (playergraphs.py): the names the template and the plugin know each other by are the same on both sides."""
import os, re, sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.join(ROOT, 'builder'))
import playergraphs as G                                                       # noqa: E402


def read(*p): return open(os.path.join(ROOT, *p), encoding='utf-8').read()


def test_the_plugin_finds_the_places_and_the_graphs():
    picker, rows = read('plugin', 'Outlier', 'Picker.cs'), read('plugin', 'Outlier', 'TileRows.cs')
    assert re.search(r'Slot = "(\w+)";.*LineName = "(\w+)"', picker).groups() == (G.LIST, G.LINE)
    assert G.TAGS == ('olr-dh-rows', re.search(r'Class = "([\w-]+)"', read('plugin', 'Outlier', 'ManPage.cs')).group(1), G.SHEET)
    assert 'ClassListContains("olr-dh-rows")' in rows and 'ClassListContains(ManPage.Class)' in rows


def test_its_graphs_have_the_data_hubs_look():
    sheet = read('skin', 'outlier', 'styles', 'character.uss')
    for part in ('surfaces-card-tile-border', 'layout-tile-interaction-button', 'tile-title-frame'): assert re.search(rf'^\.{G.SHEET} \.{part}\b', sheet, re.M), part
    assert f'"{G.PARTS}"' in read('plugin', 'Outlier', 'Projection.cs')


def test_they_are_drawn_heard_and_opened_like_the_data_hubs():
    for f in ('Projection.cs', 'Captions.cs', 'ZoneMaps.cs', 'Expand.cs'): assert 'ManPage.Grid(' in read('plugin', 'Outlier', f), f


def test_its_rows_are_the_data_hubs():
    assert float(re.search(r'DH_TILE = ([\d.]+)', read('builder', 'ultrawide_port.py')).group(1)) == G.TILE
