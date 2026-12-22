"""The next opposition's Overview (a team report's Overview tab), tidied as Nathan approved on 22 Dec 2026 ("Build it as
drawn": Fm Skin/screens/opposition/v1-overview-before-and-after.png). Imported at the end of patches.py. The rest of the
page is the plugin's (OppBoth.cs, OppTidy.cs, OppShape.cs).

FM's own page and tiles. What changes here: at 21:9 the page is 27 columns wide and FM grows its 20-column layout from
the tiles' minimum sizes, sharing the spare columns out evenly (fm-grid-growth). Upcoming Match (12 x 4) and the column of
Manager Information over Notable Players (8 x 2 each) grew to 16 | 11, while the row of tiles below is pinned at
8 | 4 | 6 with Outlier's "How they line up" in the 9 columns after it: the two rows did not line up. The right column is
capped at 9 columns, so Upcoming Match takes the rest (18): its right edge is the Fixture Schedule's, the right column is
as wide as "How they line up" under it. At 16:9 FM's grid is the layout's own 20 columns, nothing grows, and the cap
changes nothing.

0.10.15 (Nathan's 0.10.14 shot, 22 Dec 18:51): with the right column exactly over the free 9 columns of the row below,
FM grew Manager Information and Notable Players down into them (rows are shared out like columns, fm-grid-growth): each
4 rows tall, the right column the page's full height and no room for "How they line up" ("oppshape: no room right of the
lowest row"). Both are now also capped at their own 2 rows, so the right column stays as tall as Upcoming Match.

    python opposition.py <folder with ui-tileslayouts_assets_all.bundle> <output folder>
        runs only this module's patch (to add it to a tile layouts bundle that already holds the other patches)
"""
import os
import sys

from engine import TILE_LAYOUTS, Ctx, load, patch, save

LAYOUT = 'TeamReportOverviewTabGridComposition-Large'
RIGHT = ('TeamReportManagerInformation', 'NotablePlayers')
UPCOMING = 'UpcomingMatch'
RIGHT_W = 9         # columns: as wide as "How they line up" (OppShape) under it
RIGHT_H = 2         # rows: each tile's own minimum, so the two stay beside Upcoming Match (4 rows) and leave the rows below free


@patch(TILE_LAYOUTS, 'Next opposition overview: Upcoming Match 18 wide, the right column 9 by 2 + 2, both rows lined up')
def opposition_columns(ctx):
    o = ctx.objs.get(LAYOUT)
    if not o: print('SKIP: no', LAYOUT); return None
    tt = o.read_typetree()
    gs = {g['m_elementID']: g for g in tt.get('m_gridComponents', [])}
    if any(n not in gs for n in RIGHT + (UPCOMING,)):
        print(f'SKIP: {LAYOUT} lacks {[n for n in RIGHT + (UPCOMING,) if n not in gs]}'); return None
    up = gs[UPCOMING]
    if up['m_location']['x'] != 0 or up['m_maxSize']['x'] < 18 or any(gs[n]['m_location']['x'] != up['m_location']['width'] or gs[n]['m_minSize']['x'] > RIGHT_W or gs[n]['m_minSize']['y'] != RIGHT_H for n in RIGHT) \
            or sum(gs[n]['m_minSize']['y'] for n in RIGHT) != up['m_minSize']['y']:
        print(f'SKIP: {LAYOUT} is not the layout this was written for'); return None
    if all(gs[n]['m_maxSize']['x'] == RIGHT_W and gs[n]['m_maxSize']['y'] == RIGHT_H for n in RIGHT): print('SKIP: already capped'); return None
    for n in RIGHT: gs[n]['m_maxSize']['x'] = RIGHT_W; gs[n]['m_maxSize']['y'] = RIGHT_H
    o.save_typetree(tt)
    return f'{" and ".join(RIGHT)} at most {RIGHT_W} wide and {RIGHT_H} high'


def main(argv):
    if len(argv) != 2: sys.exit(__doc__)
    src, out = argv
    env = load(src, TILE_LAYOUTS)
    done = opposition_columns(Ctx(env, src))
    if not done: sys.exit('nothing changed')
    os.makedirs(out, exist_ok=True)
    save(env, os.path.join(out, TILE_LAYOUTS))
    print(f'{done}; wrote {os.path.join(out, TILE_LAYOUTS)}')


if __name__ == '__main__':
    main(sys.argv[1:])
