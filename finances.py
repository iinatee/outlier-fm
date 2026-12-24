"""Finances: the income and expenditure tables beside their pies.

Before the side list the table had 440 layout units beside its pie, and now it has about 376, 357 of them for its columns. FM squeezed all
four alike, so "£1,911,338" ran into the share beside it ("£1,911,33859.1%"), two headings and half of the names were cut (test save, 24 Dec
2026, on 0.21.0). FM's two long headings go for one word each, which the plugin writes (HEADS, by way of playerviews.data and
OwnColumns.cs), and what that leaves goes to the names. A name or a figure that is still wider than its column is drawn narrower, whole."""
from engine import GAMEWORLD, TABLE_VIEWS, patch
from popup import Unexpected, _classes, _kind, _open, _set, _swap

ROOM = 357                 # what the columns of a table have at 21:9 with the side list open, measured in the picture
# column: (width, least width, its part of what is over). "£19,113,380" is about 92 wide, "-91.6%" with its arrow 60
COLUMNS = {'item': (153, 120, 1.0), 'total': (90, 90, -1.0), 'totalpercentage': (50, 50, -1.0), 'lastmonth': (64, 64, -1.0)}
HEADS = {'totalpercentage': 'Share', 'lastmonth': 'Change'}
VIEW = 'FinancesOverviewBreakdownTableViewSettings'
# "Percetage" is FM's own spelling. "100.0%" needs about 58, "-100.0%" with its arrow 69: they stand in a month with one item
CELLS = ('FinancesOverviewBreakdownItemCell', 'FinancesOverviewReportBreakdownTotalCell',
         'FinancesOverviewReportBreakdownTotalPercetageCell', 'FinancesOverviewReportBreakdownLastMonthPercetageCell')
WHOLE = 'olr-fin-whole'    # rework.uss: one line, drawn narrower from the left


@patch(TABLE_VIEWS, 'Finances: breakdown table columns sized to fit beside the pie (nothing runs into the next column)')
def columns(ctx):
    o = ctx.objs.get(VIEW)
    if not o: print('SKIP: finance breakdown view not found'); return None
    tt = o.read_typetree(); cols = tt['m_tableView']['m_tableConfig']
    if sorted(c['m_columnID'] for c in cols) != sorted(COLUMNS):
        print('SKIP: finance breakdown view is not the column set this was written for'); return None
    for c in cols:
        w, least, grow = COLUMNS[c['m_columnID']]; m = c['m_columnMetadata']
        m['m_widthOverride'] = float(w); m['m_minWidthOverride'] = float(least); m['m_growWeight'] = float(grow)
    o.save_typetree(tt)
    return f'{len(cols)} columns, {sum(w for w, _, _ in COLUMNS.values())} px'


@patch(GAMEWORLD, 'Finances: names and figures in the breakdown tables whole')
def cells(ctx):
    done = []
    for name in CELLS:
        t = _open(ctx, name); text = [r for r in t.refs if _kind(t, r) == 'SIText']
        if len(text) != 1: raise Unexpected(f'{name}: {len(text)} texts')
        if 'content-ellipsis' in _classes(t, text[0]): _swap(t, text[0], ['content-ellipsis'])
        t.add_class(text[0], WHOLE); _set(t, text[0], SquashToFit=1); done.append(t)
    for t in done: t.save()
    return f'{len(done)} cells'
