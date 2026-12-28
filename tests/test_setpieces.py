"""Set Piece Analysis (setpieces.py): the graphs, the words under them and FM's insights share the page's rows, without FM's files."""
import os, re, sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.join(ROOT, 'builder'))
import setpieces as S                                                          # noqa: E402

CSS = open(os.path.join(ROOT, 'skin/outlier/styles/ultrawide.uss'), encoding='utf-8').read()
CELL, GAP, ROWS = 66, 16, 9                                                    # FM's rows; the lowest page seen at 21:9 has nine


def test_the_two_parts_fit_the_lowest_page():
    assert S.KINDS + S.HIGH <= ROWS


def test_the_words_have_room_under_the_graphs():
    """what it shows (13) and what it says (14), two lines and three at most (SetPieceTextTests), under a graph of one height"""
    maps = re.search(r'\.olr-fullrow \.olr-nocaption \.zonalmap_pitch-zoom-188px[^{]*\{[^}]*?height: (\d+)px;\s*margin-bottom: (\d+)px', CSS)
    charts = re.search(r'\.olr-fullrow \.olr-nocaption \.olr-scatter-chart \{[^}]*?min-height: (\d+)px;\s*max-height: (\d+)px', CSS)
    high, under = map(int, maps.groups())
    assert {int(x) for x in charts.groups()} == {high}
    tile = S.HIGH * CELL + (S.HIGH - 1) * GAP - S.TOGETHER
    title, foot = 40, 8
    words = 2 * 16.5 + 5 + 3 * 17.5
    assert title + high + under + words + foot <= tile


def test_the_halves_have_room_for_the_box_and_two_lines():
    """SetPiecePage.Half: 52 over the box, 48 for the sentence, the box itself at least 200 with its three figures"""
    assert S.KINDS * CELL + (S.KINDS - 1) * GAP - 4 - 52 - 48 >= 200
