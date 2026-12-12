"""Outlier's layout patches, and the command line for running them.

Usage:
  python patches.py patch <folder with FM's bundles> <output folder>
      Runs every patch below on copies read from the first folder; writes the changed bundles to the second.
  python patches.py check <folder with FM's bundles>
      Reads, re-saves and re-reads FM's four interface bundles (in a temporary folder) to show the engine can write them.
  python patches.py list
      Lists the patches.

Never point either folder at the game itself: copy the bundles out first, with FM closed. The installer does all of this.

Each patch is a function registered with @patch(bundle, name). It finds what it changes by name, prints SKIP for anything
missing, and returns a short description of what it changed. Patches run in the order they appear in this file.

Example of the shape of a template patch (not registered):

    @patch(GAMEWORLD, 'Player profile: mark the attributes panel')
    def profile_marker(ctx):
        t = ctx.tree('PlayerAttributesLargeBlock')
        if not t: print('SKIP: PlayerAttributesLargeBlock not found'); return None
        n = sum(t.add_class(rid, 'olr-profile-attributes') for rid in t.named('AttributesFrame'))
        if n: t.save()
        return f'{n} elements' if n else None
"""
import sys

from engine import GAMEWORLD, GLOBAL, TABLE_VIEWS, TILE_LAYOUTS, PATCHES, patch, run, roundtrip  # noqa: F401  (for patches)

# ---------------------------------------------------------------- patches
import collections


def _compositions(ctx, breakpoints=(2, 3)):
    """(name, object, typetree) for each tile grid composition with tiles; breakpoint 2 is Standard, 3 Large (21:9)"""
    for n, o in ctx.objs.items():
        if 'Composition' not in n: continue
        tt = o.read_typetree()
        if tt.get('m_gridComponents') and (breakpoints is None or tt.get('m_gridBreakpoint') in breakpoints):
            yield n, o, tt


@patch(TILE_LAYOUTS, 'Tiles: rows beside a full-width block fill the width')
def tile_rows_grow(ctx):
    """Where a layout has a block that already stretches to the full width and a row of fixed-size tiles that is as wide as
    the layout, those tiles may grow sideways too, so the row fills a wide screen instead of stopping about three-quarters
    of the way across (Club overview, Recruitment, Staff, Youth Setup, Medical Centre and others)."""
    layouts = tiles = 0
    for n, o, tt in _compositions(ctx):
        gcs = tt['m_gridComponents']
        if not any(g['m_maxSize']['x'] >= 100 for g in gcs): continue
        rows = collections.defaultdict(list)
        for g in gcs:
            if g['m_maxSize']['x'] < 100 and g['m_location']['height'] <= 3: rows[g['m_location']['y']].append(g)
        full = max(g['m_location']['x'] + g['m_location']['width'] for g in gcs)
        hit = [gs for gs in rows.values() if len(gs) >= 2 and sum(g['m_location']['width'] for g in gs) >= full]
        if not hit: continue
        for gs in hit:
            for g in gs: g['m_maxSize']['x'] = 100; tiles += 1
        o.save_typetree(tt); layouts += 1
    return f'{layouts} layouts, {tiles} tiles' if layouts else None


@patch(GAMEWORLD, 'Header: every bookmark in the bar')
def all_bookmarks(ctx):
    """The bookmarks bar lists every bookmark instead of FM's limited number with a "(+N)" for the rest. Its list is bound
    to the full list rather than to FM's function that cuts it to CurrentMaxBookmarks. From ctrl27-ultrawide."""
    o = ctx.objs.get('SecondaryNavigationBar')
    if not o: print('SKIP: SecondaryNavigationBar not found'); return None
    tt = o.read_typetree(); n = 0
    for r in tt['references']['RefIds']:
        d = r.get('data') or {}
        if d.get('name') == 'BookmarksList' and isinstance(d.get('Binding'), dict):
            d['Binding']['m_kind'] = 1
            d['Binding']['m_direct']['Path']['m_path'] = 'gameworldsubtabsandbookmarks.CurrentSelectedBookmarksList'
            n += 1
    if not n: print('SKIP: BookmarksList not found in SecondaryNavigationBar'); return None
    o.save_typetree(tt)
    return f'{n} list'


BOTTOM_BARS = ('StaffSearchReportBottomBarGridComposition', 'UnemployedStaffSearchReportBottomBarGridComposition')


@patch(TILE_LAYOUTS, 'Tiles: bottom rows that stop part-way spread across')
def tile_bottom_rows_spread(ctx):
    """A layout's bottom row of small tiles that stops at least 4 columns short (Club Vision, Staff search, squad and
    scouting reports, agent and contract cards...) is spread over the whole row, each tile keeping its share, and may grow."""
    done = 0
    for n, o, tt in _compositions(ctx, None):
        bar = n in BOTTOM_BARS
        if not bar and tt.get('m_gridBreakpoint') not in (2, 3): continue
        gcs = tt['m_gridComponents']
        full = 20 if bar else max(g['m_location']['x'] + g['m_location']['width'] for g in gcs)
        ybot = max(g['m_location']['y'] for g in gcs)
        gs = sorted([g for g in gcs if g['m_location']['y'] == ybot], key=lambda g: g['m_location']['x'])
        if len(gs) < 2 or any(g['m_location']['height'] > 3 or g['m_maxSize']['x'] >= 100 for g in gs): continue
        if any(g not in gs and g['m_location']['y'] + g['m_location']['height'] > ybot for g in gcs): continue
        if gs[0]['m_location']['x'] != 0: continue
        if any(a['m_location']['x'] + a['m_location']['width'] != b['m_location']['x'] for a, b in zip(gs, gs[1:])): continue
        total = sum(g['m_location']['width'] for g in gs)
        if full - total < 4: continue
        x = 0
        for i, g in enumerate(gs):
            w = full - x if i == len(gs) - 1 else round(g['m_location']['width'] * full / total)
            g['m_location']['x'], g['m_location']['width'] = x, w
            g['m_maxSize']['x'] = 100; x += w
        o.save_typetree(tt); done += 1
    return f'{done} layouts' if done else None


# ---------------------------------------------------------------- command line
def main(argv):
    if len(argv) == 3 and argv[0] == 'patch':
        written = run(argv[1], argv[2])
        print(f'{len(written)} bundle(s) written')
    elif len(argv) == 2 and argv[0] == 'check':
        res = roundtrip(argv[1])
        if not all(ok for ok, _ in res.values()): sys.exit(1)
    elif argv == ['list']:
        for b, name, _ in PATCHES: print(f'{b}: {name}')
        if not PATCHES: print('no patches')
    else:
        sys.exit(__doc__)


if __name__ == '__main__':
    main(sys.argv[1:])
