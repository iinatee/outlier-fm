"""The main page list (navigation.py): its page plan and the width it takes, without FM's files."""
import os, re, sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, ROOT)
import navigation as N                                                         # noqa: E402

CSS = open(os.path.join(ROOT, 'skin/outlier/styles/navigation.uss'), encoding='utf-8').read()


def _pages():
    for key, _, *pages in N.MAIN:
        for p in pages:
            yield from ((key, k) for k in (p[2] if p[0] == 'menu' else [p[1:] if p[0] == 'flat' else p]))


def test_nineteen_main_pages_in_four_groups():
    assert [n for n, _ in N.SECTIONS] == ['Season', 'Team', 'Transfers', 'Club']
    keys = [m[0] for m in N.MAIN]
    assert len(keys) == len(set(keys)) == 19


def test_no_page_has_two_homes_and_none_left_out_is_used():
    pages = [p for _, p in _pages()]
    assert len(pages) == len(set(pages))
    assert not set(pages) & N.LEFT_OUT


def test_the_list_costs_two_columns_of_tiles_and_no_more():
    rail = re.search(r'\.olr-rail \{[^}]*?width: (\d+)px', CSS).group(1)
    assert f'left: {rail}px' in CSS
    columns = lambda w: int((w - 24 + 16) // 82)                                # FM's grid: 66 wide, 16 apart, 12 each side
    assert columns(2257.5) == 27 and columns(2257.5 - int(rail)) == 25


def test_pages_start_right_of_the_list_only_while_it_is_up():
    for sel in ('main-card-report-body', 'main-menu-layer-body'):
        assert re.search(r'\.olr-railed \.' + sel, CSS)


def test_the_list_holds_every_page_and_thirteen_bookmarks():
    """at 21:9 the list is 889 high; the bookmarks' rows are placed by FM's list (MARK_H), the rest by the sheet"""
    def px(sel, prop): return int(re.search(re.escape(sel) + r' \{[^}]*?\b' + prop + r': (\d+)px', CSS).group(1))
    title = re.search(r'\.olr-rail-title \{\s*height: (\d+)px;\s*margin: (\d+)px 0 (\d+)px', CSS)
    pages = 19 * px('.olr-rail #buttons-button-navigation-default', 'height') + 4 * sum(map(int, title.groups()))
    marks = px('.olr-rail-marks', 'margin-top') + 1 + px('.olr-rail-marks-head', 'height') + 13 * N.MARK_H
    assert 2 + pages + marks <= 889
    assert px('#BookmarksList .bookmarks-button.bookmarks-button.bookmarks-button', 'height') == N.MARK_H
