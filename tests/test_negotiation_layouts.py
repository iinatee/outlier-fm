"""Lint for the talks' layouts in negotiation.py (no bundles needed): every tile pinned, no overlap, the page full at
3440 x 1440 (23 columns by 10 rows beside the talks panel, seen in the dumps of 21 Dec 2026)."""
import copy
import os, re, sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), 'builder'))
import negotiation as N

COLUMNS, ROWS = 21, 10   # beside the talks panel and the main page list
PLANS = {'terms': N.CONTRACT_PLAN, 'staff': N.STAFF_PLAN, 'promises': N.PROMISES_PLAN, 'transfer': N.TRANSFER_PLAN}


def test_plans_fill_the_page_without_overlap():
    for name, plan in PLANS.items():
        cells = {}
        for tile, (x, y, w, h) in plan.items():
            for i in range(x, x + w):
                for j in range(y, y + h):
                    assert (i, j) not in cells, f'{name}: {tile} overlaps {cells[(i, j)]}'
                    cells[(i, j)] = tile
        assert set(cells) == {(i, j) for i in range(COLUMNS) for j in range(ROWS)}, name


class _Obj:
    def __init__(self, tree): self.tree = tree
    def read_typetree(self): return copy.deepcopy(self.tree)
    def save_typetree(self, tree): self.tree = tree


class _Ctx:
    def __init__(self, **objs): self.objs = objs


def _layout(validator, tiles):
    return _Obj({'m_gridElementSet': 1, 'm_validator': {'m_FileID': 0, 'm_PathID': validator}, 'm_layoutPreset': {'own': validator}, 'm_placementBindings': [1],
                 'm_gridComponents': [{'m_elementID': t, 'm_isOptional': 1, 'm_minSize': {'x': 1, 'y': 1}, 'm_maxSize': {'x': 9, 'y': 9}, 'm_location': {}} for t in tiles]})


def test_every_tile_is_pinned_and_the_layout_may_show():
    """B47: two growing tiles over shared columns crash FM. The validator FM hangs on its first layout fails on a PC."""
    ctx = _Ctx(first=_layout(7, []), older=_layout(0, N.CONTRACT_PLAN)); before = ctx.objs['older'].read_typetree()
    assert N._write_layout(ctx, 'first', 'older', N.CONTRACT_PLAN)
    t = ctx.objs['first'].tree
    assert t['m_validator']['m_PathID'] == 0 and t['m_placementBindings'] == [] and t['m_layoutPreset'] == {'own': 0}
    assert {g['m_elementID'] for g in t['m_gridComponents']} == set(N.CONTRACT_PLAN)
    for g in t['m_gridComponents']:
        x, y, w, h = N.CONTRACT_PLAN[g['m_elementID']]
        assert g['m_location'] == {'x': x, 'y': y, 'width': w, 'height': h} and g['m_isOptional'] == 0
        assert g['m_minSize'] == g['m_maxSize'] == {'x': w, 'y': h}
    assert ctx.objs['older'].tree == before   # FM's own layout stays whole behind it


def test_an_unknown_layout_is_left_alone(capsys):
    ctx = _Ctx(first=_layout(7, []), older=_layout(0, list(N.CONTRACT_PLAN)[1:])); before = ctx.objs['first'].read_typetree()
    assert not N._write_layout(ctx, 'first', 'older', N.CONTRACT_PLAN)
    assert ctx.objs['first'].tree == before and 'SKIP' in capsys.readouterr().out


def _sheet():
    return open(os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), 'skin/outlier/styles/negotiation.uss')).read()


def _height(sheet, selector):
    return float(re.search(r'^' + re.escape(selector) + r' \{ (?:height: auto; min-)?height: (\d+)px;', sheet, re.M).group(1))


def test_a_row_with_a_second_line_has_room_for_it():
    """a row of the terms grows with its text, which keeps its distance to the lines above and below ("text is almost cut off",
    the owner 23 Dec 2026 04:45); beside FM's own fixed height of 38 on the transfer page too"""
    sheet = _sheet()
    assert re.search(r'^\.olr-neg-on \.olr-nf-row\.olr-nf-row \{ height: auto; min-height: \d+px;', sheet, re.M)
    assert re.search(r'^\.olr-neg-on #frames-contract-terms \{ height: auto;', sheet, re.M)
    assert re.search(r'^\.olr-neg-on #text-frame,\s+\.olr-neg-on #TextFrame \{ padding: 5px 0; \}', sheet, re.M)


def test_the_skin_keeps_whole_rows_for_the_squad_table():
    """the plugin fills the place by its height (TalksRule.Rows: a line, 36 for the title, 24 for the labels, 33 a row). A row has
    room of its own under the picture, so the last one doesn't touch the foot."""
    sheet = _sheet()
    for selector, rows in (('.olr-neg-squad-transfer', 4), ('.olr-neg-squad-contract', 5)):
        room = _height(sheet, selector) - 1 - 36 - 24
        assert int(room // 33) == rows and room - rows * 33 <= 16, selector


def test_a_loan_shows_without_scrolling():
    """14 rows, two headings with their button (32 + 7), two lines with 9 on both sides: against the page (801) without its
    bar, its two buttons and its foot. Measured in FM's own layout on 23 Dec 2026: 596 of 639."""
    sheet = _sheet()
    row = _height(sheet, '.olr-neg-on .olr-nf-row.olr-nf-row')
    bar = _height(sheet, '.olr-neg-on .frames-terms-block-top-bar.frames-terms-block-top-bar.frames-terms-block-top-bar')
    assert '#loan-options-template #clauses-frame { margin-bottom: 0; }' in sheet
    assert 14 * row + 2 * 39 + 2 * 19 <= 801 - bar - _height(sheet, '.olr-neg-on #offer-type-buttons-frame') - _height(sheet, '.olr-neg-on #ContainerActions')


def test_every_class_in_the_sheet_is_given_to_something():
    """a rule for a class that nothing carries costs FM time and does nothing"""
    root = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
    given = open(os.path.join(root, 'builder', 'negotiation.py')).read() + ''.join(f"'olr-nf-{k}'" for plan in N.TERMS.values() for k in plan) \
        + ''.join(f"'olr-np-{k}'" for k in ('first', 'mid', 'last')) + open(os.path.join(root, 'plugin/Outlier/Negotiation.cs')).read()
    used = set(re.findall(r'\.(olr-n[a-z]+-[\w-]+)', re.sub(r'/\*.*?\*/', '', _sheet(), flags=re.S)))
    assert used and not {c for c in used if f"'{c}'" not in given and f'"{c}"' not in given}
