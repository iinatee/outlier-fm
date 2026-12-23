"""Set Piece Analysis (setpieces.py): the graphs, the words under them and FM's insights share the page's rows, without FM's files."""
import os, re, sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, ROOT)
import setpieces as S                                                          # noqa: E402

CSS = open(os.path.join(ROOT, 'skin/outlier/styles/ultrawide.uss'), encoding='utf-8').read()
CELL, GAP, ROWS = 66, 16, 9                                                    # FM's rows; the lowest page seen at 21:9 has nine


def test_the_two_parts_fit_the_lowest_page():
    assert S.HIGH + S.LOW <= ROWS


def test_the_words_have_room_under_the_graphs():
    """three headings of 12 and their texts of 14, two lines each at most (SetPieceTextTests), under a graph of one height"""
    maps = re.search(r'\.olr-fullrow \.olr-nocaption \.zonalmap_pitch-zoom-188px[^{]*\{[^}]*?height: (\d+)px;\s*margin-bottom: (\d+)px', CSS)
    charts = re.search(r'\.olr-fullrow \.olr-nocaption \.olr-scatter-chart \{[^}]*?min-height: (\d+)px;\s*max-height: (\d+)px', CSS)
    high, under = map(int, maps.groups())
    assert {int(x) for x in charts.groups()} == {high}
    tile = S.HIGH * CELL + (S.HIGH - 1) * GAP
    title, foot = 40, 8
    words = 3 * (15 + 1 + 2 * 17.5) + 2 * 9
    assert title + high + under + words + foot <= tile
