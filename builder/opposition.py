"""The next opposition's Overview (a team report's Overview tab), laid out as the owner approved on 22 Dec 2026 ("Build it as
drawn", 20:42: Fm Skin/screens/opposition/v2-overview-before-and-after.png), with one change to the bottom row (below).
Imported at the end of patches.py. The rest of the page is the plugin's (OppPage.cs, OppShape.cs).

FM's own page and tiles. At 21:9 the page is 27 columns wide and FM grows its 20-column layout from the tiles' minimum
sizes, sharing the spare columns out evenly; what no tile can take stays empty at the row's right end (fm-grid-growth).

v2 (0.10.18, the owner's 0.10.16 note: "I don't like the unused block in the middle of the screen. Redraw the screen and give
me an idea of how they might line up"): Upcoming Match is held at its template's 12 columns (it grew to 18, with FM's
contents ending at about 12 and an empty block after them), Manager Information over Notable Players stays 9 x 2 + 2
beside it, and the bottom row is News 6 | Fixture Schedule 6 | General Performance 9 under them. Both rows end at column
21, so the last 6 columns are free from top to bottom for Outlier's "How they might line up" (OppShape).

Beside the main page list (navigation.py) the page has 25 columns: the right column and General Performance take 8, their
templates' own width, and "How they might line up" has the last 5 (OppPlan.Col.Figures). The figures above are 27's.

Why the bottom row is not the drawing's General Performance 8 | News 4 | Fixture Schedule 9: FM draws a tile with the
configuration closest to its slot that fits (VariableSizedGridElementDescription.GetApproximateConfig, read from FM 27.2.1's
code), and the Fixture Schedule's are 6 x 4 (the list the owner has) and 8 x 4 (another template, a carousel of taller rows):
at 8 columns or more FM would swap the list for it. With the list at its own 6 columns, News (4 x 4, drawn 6 wide) and
Fixture Schedule under Upcoming Match and General Performance (8 x 4, drawn 9 wide) under the right column keep every edge
in line and every tile on the template it has now. The coordinator chose this order at 20:52 (the owner's card withdrawn).
FM orders a slice's tiles by their m_location (GridSliceZoneComparer), so the order is changed there.

At 16:9 FM's grid is the layout's own 20 columns: Upcoming Match 12 | the right column 8 as before, and the bottom row
News 6 | Fixture Schedule 6 | General Performance 8 (FM's 8 | 4 | 6 left 2 columns empty). OppShape finds no free column
and shows nothing.

    python builder/opposition.py <folder with ui-tileslayouts_assets_all.bundle> <output folder>
        runs only this module's patch (to add it to a tile layouts bundle that already holds the other patches)
"""
import os
import sys

from engine import TILE_LAYOUTS, Ctx, load, patch, save

LAYOUT = 'TeamReportOverviewTabGridComposition-Large'
RIGHT = ('TeamReportManagerInformation', 'NotablePlayers')
UPCOMING = 'UpcomingMatch'
UPCOMING_W = 12     # columns: its template's own width; FM's contents end there
RIGHT_W = 8         # columns: the right column, over General Performance (its tiles' own templates; 9 before the main page list)
RIGHT_H = 2         # rows: each tile's own minimum, so the two stay beside Upcoming Match (4 rows)

NEWS, FIXTURES, GENERAL, FINDINGS = 'Club or National Team News ', 'FixtureSchedule', 'GeneralPerformance', 'KeyFindingsDynamicDataBlock'
# the bottom slice as FM ships it: x, min = max width (all 4 high); Key Findings (12) fits on no grid and FM leaves it out
FM_BOTTOM = {GENERAL: (0, 8), NEWS: (8, 4), FIXTURES: (12, 6), FINDINGS: (18, 12)}
# and as it is here: x, min width, max width. Under Upcoming Match: News + Fixture Schedule = UPCOMING_W; under the right
# column: General Performance, 8 (its template) growing to RIGHT_W where there is room. Key Findings stays last, out of
# the way (x after the others, as in FM's).
BOTTOM = {NEWS: (0, 6, 6), FIXTURES: (6, 6, 6), GENERAL: (12, 8, RIGHT_W), FINDINGS: (20, 12, 12)}
HIGH = 4
assert BOTTOM[NEWS][1] + BOTTOM[FIXTURES][1] == UPCOMING_W


def _slot(g):
    return g['m_location']['x'], g['m_minSize']['x'], g['m_maxSize']['x']


@patch(TILE_LAYOUTS, 'Next opposition overview: Upcoming Match 12 | right column 8, bottom row News 6 | Fixtures 6 | General Performance 8, a free column at the right')
def opposition_columns(ctx):
    o = ctx.objs.get(LAYOUT)
    if not o: print('SKIP: no', LAYOUT); return None
    tt = o.read_typetree()
    gs = {g['m_elementID']: g for g in tt.get('m_gridComponents', [])}
    bottom = {g['m_elementID']: g for g in (tt.get('m_optionalSlices') or {}).get('m_bottom') or [] if isinstance(g, dict)}
    missing = [n for n in RIGHT + (UPCOMING,) if n not in gs] + [n for n in BOTTOM if n not in bottom]
    if missing: print(f'SKIP: {LAYOUT} lacks {missing}'); return None
    up = gs[UPCOMING]
    if up['m_location']['x'] != 0 or up['m_minSize']['x'] != UPCOMING_W or up['m_minSize']['y'] != HIGH \
            or any(gs[n]['m_location']['x'] != UPCOMING_W or gs[n]['m_minSize']['x'] > RIGHT_W or gs[n]['m_minSize']['y'] != RIGHT_H for n in RIGHT) \
            or sum(gs[n]['m_minSize']['y'] for n in RIGHT) != HIGH \
            or any(g['m_minSize']['y'] != HIGH or g['m_maxSize']['y'] != HIGH for g in bottom.values()):
        print(f'SKIP: {LAYOUT} is not the layout this was written for'); return None
    now = {n: _slot(bottom[n]) for n in BOTTOM}
    fm = {n: (x, w, w) for n, (x, w) in FM_BOTTOM.items()}
    done = up['m_maxSize']['x'] == UPCOMING_W and all(gs[n]['m_maxSize']['x'] == RIGHT_W and gs[n]['m_maxSize']['y'] == RIGHT_H for n in RIGHT)
    if done and now == BOTTOM: print('SKIP: already laid out'); return None
    if now != fm and now != BOTTOM:
        print(f'SKIP: {LAYOUT} bottom row is neither FM\'s nor ours: {now}'); return None
    up['m_maxSize']['x'] = UPCOMING_W
    for n in RIGHT: gs[n]['m_maxSize']['x'] = RIGHT_W; gs[n]['m_maxSize']['y'] = RIGHT_H
    for n, (x, lo, hi) in BOTTOM.items():
        g = bottom[n]
        g['m_location']['x'] = x; g['m_location']['width'] = lo
        g['m_minSize']['x'] = lo; g['m_maxSize']['x'] = hi
    o.save_typetree(tt)
    return (f'{UPCOMING} at most {UPCOMING_W} wide; {" and ".join(RIGHT)} at most {RIGHT_W} x {RIGHT_H}; '
            f'bottom row News {BOTTOM[NEWS][1]} | Fixture Schedule {BOTTOM[FIXTURES][1]} | General Performance {BOTTOM[GENERAL][1]}-{BOTTOM[GENERAL][2]}')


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
