"""The next opposition's overview (opposition.py): with the right column capped, FM's growth rule (test_match_layouts'
model of it, fm-grid-growth) gives Upcoming Match 18 and the right column 9 at 21:9, the edges of the row of pinned tiles
under them (General Performance 8, News 4, Fixture Schedule 6, then Outlier's "How they line up" in the last 9)."""
import os, sys

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
import opposition as O
from test_match_layouts import _row_widths

GRID_3440, GRID_169 = 27, 20
BOTTOM = (8, 4, 6)          # FM's pinned bottom slice in TeamReportOverviewTabGridComposition-Large


def _top(cap):
    # (name, x, y, w, h, template, max width, slice): both rows of the column (Manager Information, Notable Players)
    return [('UpcomingMatch', 0, 0, 12, 4, (12, 4), 100, None), ('Right', 12, 0, 8, 2, (8, 2), cap, None)]


def test_fm_alone_grows_the_top_row_to_16_and_11():
    """what Nathan's 0.10.12 shot shows (Upcoming Match 1,297 units, the right column 886.6)"""
    assert _row_widths(_top(100), GRID_3440)[1] == [16, 11]


def test_capped_column_lines_up_with_the_row_below():
    names, w = _row_widths(_top(O.RIGHT_W), GRID_3440)
    assert w == [18, 9]
    assert w[0] == sum(BOTTOM) and w[1] == GRID_3440 - sum(BOTTOM)


def test_nothing_changes_at_16_9():
    assert _row_widths(_top(O.RIGHT_W), GRID_169)[1] == _row_widths(_top(100), GRID_169)[1] == [12, 8]


def test_the_right_column_keeps_its_template():
    """FM draws the largest template that fits: both tiles have only 8 x 2, which a 9-wide slot still holds"""
    assert O.RIGHT_W >= 8
