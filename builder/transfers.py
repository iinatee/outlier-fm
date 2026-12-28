"""The two small tiles beside the transfer history (Recruitment > Transfers > Transfer History, and wherever else FM shows
them at 4 x 2), as the owner approved on 22 Dec 2026 (Fm Skin/screens/transfer-history/v3-goals-assists.png). Imported at the
end of patches.py. The page itself is the plugin's (TransferHistory.cs).

Ins and Outs cut its labels ("Foreign I...", "Incoming...", "Outgoing...") and Transfers its names ("Alejandro Ferná...")
with room to spare beside them: FM gives every column of a tile an equal share, whatever is in it.

Only FM's own style classes and one of Outlier's (olr-sp-box-head: a thin line under a row, 8 above it), so the style
sheets don't grow. Text widths measured with FM's font at Text Scaling "Larger" (Fm Skin/tools/fm-textwidth): the tile's
inside is 288 units wide at 21:9; "Done Deals" 69, "Foreign Import" 90, "Total Spent" 68; "Incoming Manager" 115 and
"Outgoing Manager" 114, each with its number (19 for two figures) 4 after it: 276 together, laid out with FM's own layout engine.

    python builder/transfers.py <folder with the table views and gameworld bundles> <output folder>
        runs only this module's patches (to add them to bundles that already hold the others)
"""
import copy
import os
import sys

from engine import GAMEWORLD, TABLE_VIEWS, Ctx, asset_arg, load, patch, save

INS_AND_OUTS = 'CompetitionSiteInsAndOutsTile_4x2'
TRANSFERS = 'CompetitionSiteInsAndOutsTransfersTile_4x2'
# Column sets: FM's function that takes a list of column ids gives each its default width (144 and 144, so half the tile
# each); the one that takes a table view uses the view's widths. This view of FM's, made for the same cells, is used by no
# template of 27.2.1.
FROM_IDS, FROM_VIEW = '07913d3a50d1722459665dca2bf524a3', '446475dd53423864183c52075b8f0e32'
VIEW, VIEW_GUID = 'CompetitionSiteInsAndOutsTransfersTableViewSettingsNoFee', 'dcd2db77eef4a0647b83061c2d211880'
VIEW_COLUMNS = 'CompetitionSiteInsAndOutsTransfersTable_CompSiteViewSettings'   # has both columns to copy
# FM shares the tile's 280 units out in proportion to these. The longest name of a list here so far takes 156 with its icon
# and margins, a badge with three letters 72.
COLUMNS = (('person-name', 196, 144), ('to-club-shortname', 84, 64))

LINE = 'olr-sp-box-head'
ONE_LINE = 'content-no-wrap'     # FM's; its heading style lets a figure break ("£4 / 70 / M")
SPREAD = ['row-direction-normal', 'justify-content-space-between', 'align-self-stretch-class', 'flex-no-shrink-class']


def _bound(t, text):
    """the text element whose binding or label names text, and the row it is in"""
    hits = [rid for rid, r in t.refs.items() if (r.get('data') or {}).get('m_FullTypeName', '').endswith('SIText')
            and (text == t.sd(r)['data'].get('DebugDisplay') or text == ((t.sd(r)['data'].get('TextBinding') or {}).get('m_direct') or {}).get('Path', {}).get('m_path'))]
    return (hits[0], t.refs[hits[0]]['data']['m_Parent']['rid']) if len(hits) == 1 else (None, None)


def _put(t, parent, kids):
    t.refs[parent]['data']['m_Children'] = [{'rid': k} for k in kids]
    for k in kids: t.refs[k]['data']['m_Parent'] = {'rid': parent}


def _forget(t, keep_root):
    """drop every element no longer under keep_root, with its properties"""
    live, todo = set(), [keep_root]
    while todo:
        rid = todo.pop(); live.add(rid); todo += t.children(rid)
    gone = set()
    for rid, r in t.refs.items():
        d = r.get('data') or {}
        if 'm_FullTypeName' in d and rid not in live:
            gone.add(rid)
            s = (d.get('m_SerializedData') or {}).get('rid')
            if s is not None: gone.add(s)
    t.R[:] = [r for r in t.R if r['rid'] not in gone]
    for g in gone: t.refs.pop(g, None)
    return len(gone) // 2


@patch(GAMEWORLD, 'Ins and Outs tile: every label whole')
def ins_and_outs(ctx):
    """Three figures side by side as wide as their words, a thin line, then the two manager counts on one line, each number
    after its label. The five icons go: they took the room the words need.

    The rows and cells are FM's own boxes used again, so the sizes FM wrote into them go too (m_RuleIndex): "33% wide" on the
    columns, 34 high with 12 under it on the cells. No class beats those; 0.10.14 kept them and had every figure in a third
    of the tile."""
    t = ctx.tree(INS_AND_OUTS)
    if not t: print('SKIP: no', INS_AND_OUTS); return None
    main = t.named('main-container')
    if len(main) != 1: print(f'SKIP: {INS_AND_OUTS}: main-container found {len(main)} times'); return None
    main = main[0]; cols = t.children(main)
    cells = [t.children(c) for c in cols]
    if [len(c) for c in cells] != [2, 2, 1]: print(f'SKIP: {INS_AND_OUTS} is not the tile this was written for'); return None
    label_row = {}
    for what in ('Done Deals', 'Foreign import', 'Total spent', 'Incoming Manager', 'Outgoing Manager'):
        rid, row = _bound(t, what)
        if rid is None: print(f'SKIP: {INS_AND_OUTS}: no label "{what}"'); return None
        label_row[what] = row

    def rows(cell, what):
        """the cell's number row and label row"""
        holder = t.refs[label_row[what]]['data']['m_Parent']['rid']; both = t.children(holder)
        if t.refs[holder]['data']['m_Parent']['rid'] != cell or len(both) != 2 or both[1] != label_row[what]: raise ValueError(f'{what}: not as expected')
        return both
    top, bottom, third = cols
    figures = [(cells[0][0], 'Done Deals'), (cells[1][0], 'Foreign import'), (cells[2][0], 'Total spent')]
    managers = [(cells[0][1], 'Incoming Manager'), (cells[1][1], 'Outgoing Manager')]
    for rid in cols + [cell for cell, _ in figures + managers]: t.refs[rid]['data']['m_RuleIndex'] = -1
    order = [(cell, rows(cell, what)) for cell, what in figures] + [(cell, rows(cell, what)[::-1]) for cell, what in managers]
    for i, (cell, both) in enumerate(order):
        _put(t, cell, both)
        t.refs[cell]['data']['m_Classes'] = [] if i < 3 else ['row-direction-normal', 'align-items-center']
        for r in both: t.refs[r]['data']['m_Classes'] = ['row-direction-normal']
        if i >= 3: t.add_class(both[0], 'margin-right-global-gap-small')
        for k in t.children(both[i >= 3]): t.add_class(k, ONE_LINE)
    _put(t, top, [c for c, _ in figures]); _put(t, bottom, [c for c, _ in managers])
    t.refs[top]['data']['m_Classes'] = SPREAD + [LINE]
    t.refs[bottom]['data']['m_Classes'] = SPREAD + ['margin-top-12']
    _put(t, main, [top, bottom])
    t.refs[main]['data']['m_Classes'] = [c for c in t.refs[main]['data']['m_Classes'] if c != 'row-direction-normal']
    root = next(rid for rid, r in t.refs.items() if (r.get('data') or {}).get('m_FullTypeName') == 'UnityEngine.UIElements.UXML')
    n = _forget(t, root)
    t.save()
    return f'three figures over two manager counts, {n} elements fewer'


@patch(GAMEWORLD, 'Transfers tile: whole names, the club column as wide as it needs')
def transfers_columns(ctx):
    t = ctx.tree(TRANSFERS)
    if not t: print('SKIP: no', TRANSFERS); return None
    tables = t.named('table')
    f = t.sd(t.refs[tables[0]])['data'].get('InitFunction') if len(tables) == 1 else None
    if not f or f['m_target']['m_guid'] != FROM_IDS: print(f'SKIP: {TRANSFERS}: its table is not the one this was written for'); return None
    f['m_target']['m_guid'] = FROM_VIEW
    f['m_inputs']['m_variable']['m_argumentBytes'] = list(b'\x01' + asset_arg(VIEW_GUID))
    t.save()
    return f'columns from {VIEW}'


@patch(TABLE_VIEWS, 'Transfers tile: name and club columns')
def transfers_view(ctx):
    o, frm = ctx.objs.get(VIEW), ctx.objs.get(VIEW_COLUMNS)
    if not o or not frm: print('SKIP: no', VIEW if not o else VIEW_COLUMNS); return None
    have = {c['m_columnID']: c for c in frm.read_typetree()['m_tableView']['m_tableConfig']}
    if any(c not in have for c, _, _ in COLUMNS): print(f'SKIP: {VIEW_COLUMNS} lacks a column'); return None
    tt = o.read_typetree(); cols = []
    for cid, width, least in COLUMNS:
        c = copy.deepcopy(have[cid])
        c['m_columnMetadata'].update(m_widthOverride=float(width), m_minWidthOverride=float(least))
        cols.append(c)
    tt['m_tableView']['m_tableConfig'] = cols
    o.save_typetree(tt)
    return ', '.join(f'{c} {w}' for c, w, _ in COLUMNS)


def main(argv):
    if len(argv) != 2: sys.exit(__doc__)
    src, out = argv
    os.makedirs(out, exist_ok=True)
    for bundle, fns in ((GAMEWORLD, (ins_and_outs, transfers_columns)), (TABLE_VIEWS, (transfers_view,))):
        env = load(src, bundle); ctx = Ctx(env, src)
        done = [fn(ctx) for fn in fns]
        if not all(done): sys.exit(f'{bundle}: not every patch applied')
        save(env, os.path.join(out, bundle))
        for d in done: print(d)
        print('wrote', os.path.join(out, bundle))


if __name__ == '__main__':
    main(sys.argv[1:])
