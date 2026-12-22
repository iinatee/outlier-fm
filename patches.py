"""Outlier's layout patches, and the command line for running them.

Usage:
  python patches.py patch <folder with FM's bundles> <output folder> [--aspect 16:9]
      Runs every patch below on copies read from the first folder; writes the changed bundles to the second. The screen
      shape is 21:9 unless --aspect says 16:9 (docs/release-16x9.md).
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

from engine import DATA_COLLECTIONS, GAMEWORLD, GLOBAL, TABLE_VIEWS, TILE_LAYOUTS, PATCHES, patch, run, roundtrip, drop_records as _drop, subtree as _subtree  # noqa: F401  (for patches)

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
    # 16:9 check (20 Dec, S4): on the 1,680-unit page every bookmark ran past the window's edge (after "Shortlists" on the
    # Portal, "Finances" on Squad) with no way to reach the rest. At 16:9 FM's own count stays, with its "(+N)" menu for
    # the rest. The slot below is tagged at both shapes; only 21:9's stylesheet makes it take the bar's free width (at
    # 16:9 it hugs the bookmarks beside their "(+N)", as in FM's own bar: variants.py).
    whole = ctx.aspect != '16:9'
    for r in tt['references']['RefIds']:
        d = r.get('data') or {}
        if d.get('name') == 'BookmarksList' and isinstance(d.get('Binding'), dict):
            if whole:
                d['Binding']['m_kind'] = 1
                d['Binding']['m_direct']['Path']['m_path'] = 'gameworldsubtabsandbookmarks.CurrentSelectedBookmarksList'
            n += 1
    if not n: print('SKIP: BookmarksList not found in SecondaryNavigationBar'); return None
    if whole: o.save_typetree(tt)
    # The bookmarks area sits in an unnamed SIVisible (showbookmarks) that hugs its content, so the area could never take the
    # bar's free width: on a wide screen the bookmarks stopped short with dead space after the menu button, and on a busy
    # screen the last bookmark was cut. The class lets the stylesheet make that slot fill the bar (chrome.uss).
    from engine import Tree
    t = Tree(o); area = t.with_class('tile-mockups-navigation-hi-res-bookmarks-secondary-nav')
    # (at 16:9 nothing was changed when the slot can't be tagged: no change reported)
    if len(area) != 1: print('SKIP: bookmarks area not found once in SecondaryNavigationBar'); return f'{n} list' if whole else None
    slot = t.refs[area[0]]['data']['m_Parent']['rid']
    if t.sd(t.refs[slot])['data'].get('Binding', {}).get('m_direct', {}).get('Path', {}).get('m_path') != 'showbookmarks':
        print('SKIP: bookmarks slot is not the showbookmarks SIVisible'); return f'{n} list' if whole else None
    t.add_class(slot, 'olr-bookmarks-slot'); t.save()
    return f'{n} list, slot tagged' if whole else 'slot tagged (16:9: FM\'s own count of bookmarks and its "(+N)" menu)'


@patch(TILE_LAYOUTS, 'Tiles: Player Search and club site bottom bars fill the width')
def player_search_bar_grow(ctx):
    """Player Database / Player Search: the bottom bar of small tiles (Transfer Window, Scouting Range, Recommendations,
    Shortlists, Budgets, Focuses) had a fixed width, so on Nathan's 3440 screen it stopped about 170 px short of the right
    edge (measured 13 Dec). Its tiles may now grow sideways like the rest of the screen. The club site's Show Tiles row
    (Fixture Schedule ... Facts) stopped the same 170 px short (seen 13 Dec 05:35). Staff Search's bottom bar (All Staff,
    Job Board, Staff Search: 12 of the 38 columns Nathan's screen fits) and a scout report's bottom tiles (Performance Data,
    Form, Season Stats: 16 columns) are the same fixed single row, found by a scan of every Large layout (13 Dec)."""
    n = 0
    for name in ('PlayerSearchReportGridCompositionBottomBarLarge', 'PlayerSearchReportGridCompositionBottomBarLarge-FMC',
                 'ClubSiteBottomTilesComposition-Large', 'StaffSearchReportBottomBarGridComposition-Large',
                 'ScoutingReportCardAdditionalBottomTilesGridComposition-Large'):
        o = ctx.objs.get(name)
        if not o: print('SKIP: no', name); continue
        tt = o.read_typetree(); gcs = tt.get('m_gridComponents') or []
        if not gcs or any(g['m_location']['y'] != 0 for g in gcs): print('SKIP:', name, 'is not one row'); continue
        for g in gcs: g['m_maxSize']['x'] = 100
        o.save_typetree(tt); n += len(gcs)
    return f'{n} tiles' if n else None


@patch(GAMEWORLD, 'Club site: Transfer History halves tagged so each clips its own table')
def club_site_transfer_halves(ctx):
    """Club site > Transfer History: Transfers In and Out each get an inline height of 50%, but In's table runs past its
    half and the Out heading was drawn over the last In rows (seen 13 Dec). An id selector didn't take in game, so the two
    halves carry olr-th-half (screens.uss clips it)."""
    t = ctx.tree('ClubSiteBlock')
    th = t.named('TransferHistory')
    if len(th) != 1: print('SKIP: TransferHistory not found once'); return None
    n = 0
    for name in ('In', 'Out'):
        rids = t.named(name)
        if len(rids) != 1: print('SKIP: no single', name); return None
        t.add_class(rids[0], 'olr-th-half'); n += 1
    # Transfers Out rows carry a second line ("£65M profit") under the fee, which ran into the next 36px row
    out_tables = [r for r in t.named('table') if t.sd(t.refs[r])['data'].get('FixedElementSize') == 36.0
                  and 'SeasonTransfersOutPlayers' in str(t.sd(t.refs[r])['data'].get('Binding'))]
    if len(out_tables) == 1:
        t.sd(t.refs[out_tables[0]])['data']['FixedElementSize'] = 48.0; n += 1
    else: print('SKIP: Transfers Out table not found once:', len(out_tables))
    t.save(); return f'{n} changes (2 halves clipped, Out rows 48px)'


@patch(TABLE_VIEWS, 'Tables: Portal fixture times shown whole')
def portal_fixture_time(ctx):
    """Portal > Fixture Schedule: the Time column was 50px and cut evening kick-offs to "20:..." (seen 13 Dec)."""
    o = ctx.objs.get('PortalFixtureScheduleTableViewSettings')
    if not o: print('SKIP: no PortalFixtureScheduleTableViewSettings'); return None
    tt = o.read_typetree(); n = 0
    for c in tt['m_tableView']['m_tableConfig']:
        if c['m_columnID'] == 'time':
            c['m_columnMetadata']['m_widthOverride'] = 62.0; c['m_columnMetadata']['m_minWidthOverride'] = 62.0; n += 1
    if n != 1: print('SKIP: Time column not found once'); return None
    o.save_typetree(tt); return 'Time 62px'


PORTAL_LT = ['position', 'inf', 'team-short-name', 'games-played', 'games-won', 'games-drawn', 'games-won-on-pens',
             'games-lost-on-pens', 'games-lost', 'goals-for', 'goals-against', 'goal-difference', 'points']


@patch(TABLE_VIEWS, 'Portal overview: league table gains Form, figures spread over the row')
def portal_league_view(ctx):
    """Portal > Overview league table (Nathan 15 Dec 18:18, "This section ... does nothing"). The team column took all the
    spare width, so about 230 px sat empty between the names and Pld. FM's Form column (last five results, as in the
    competition's own table; same cell factory) now closes the row, and the figures are 40-44 px instead of 32-36, so the
    row reads edge to edge with roughly 90 px left after the longest name. Works full or sparse: the table always has every
    team, and Form is simply empty before a team's first match. Form is the first column FM drops if the table is ever too
    narrow (priority 9, desktop breakpoints like W/D/L). Conditions, order and breakpoints are otherwise FM's."""
    V = _Views(ctx); PV = 'PortalLeagueTableTableViewSettings'
    if PV not in V.views: print('SKIP: no', PV); return None
    have = [c['m_columnID'] for c in V.views[PV][1]['m_tableView']['m_tableConfig']]
    if have != PORTAL_LT: print('SKIP: portal league table is not the layout this was written for:', have); return None
    size = {'team-short-name': (150, 120), 'games-played': (40, 36), 'goal-difference': (44, 36), 'points': (44, 40)}
    cols = [V.col(c, *size.get(c, (40, 28) if c.startswith(('games-', 'goals-')) else (None, None)), frm=PV) for c in have]
    form = V.col('form', 68, 56, 4, frm='CompetitionLeagueTableViewSettings')
    form['m_columnMetadata']['m_priority'] = 9
    V.setview(PV, cols + [form])
    return 'Form added, figures 40-44 px'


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



# ---------------------------------------------------------------- table views (ui-tableviews_assets_all.bundle)
# Column sets and widths are Nathan's, from ctrl27-ultrawide's docs/CHANGES.md, for a 21:9 window.
import copy as _copy


class _Views:
    """FM's table views by name, with helpers to copy a column definition from any view and replace a view's columns"""
    def __init__(self, ctx):
        self.views = {}
        for n, o in ctx.objs.items():
            try: tt = o.read_typetree()
            except Exception: continue
            if 'm_tableView' in tt: self.views[n] = (o, tt)
        self.changed = []

    def col(self, cid, w=None, mn=None, bp=None, frm=None):
        """a column definition copied from view frm (or the first view that has it), with optional sizes"""
        for v in ([frm] if frm else list(self.views)):
            if v not in self.views: continue
            for c in self.views[v][1]['m_tableView']['m_tableConfig']:
                if c['m_columnID'] == cid:
                    c = _copy.deepcopy(c); m = c['m_columnMetadata']
                    if w is not None: m['m_widthOverride'] = float(w)
                    if mn is not None: m['m_minWidthOverride'] = float(mn)
                    if bp is not None: m['m_applicableBreakpoints'] = bp
                    return c
        raise KeyError(cid)

    def setview(self, v, cols):
        if v not in self.views: print('SKIP: view not found', v); return
        o, tt = self.views[v]; tt['m_tableView']['m_tableConfig'] = cols; o.save_typetree(tt); self.changed.append(v)


STAFF_WIDTHS = {'portrait-name': (225.0, 120.0), 'team': (100.0, 80.0), 'clubjob': (185.0, 100.0),
                'internationaljob': (185.0, 100.0)}
STAFF_ATTRIBUTE_WIDTH = (46.0, 40.0)


def staff_list_widths(views):
    """Club > Staff lists (Coaching, Medical, Mental, Scouting and Contract views, club and national team; 20 Dec run,
    dumps v1-0787/n1stc and n1stf). FM gives these columns no widths, so they take their defaults from FM's staff table
    factory (name 120, team 100, job 128, every attribute 100) scaled to the table. At 21:9 the Coaching view's nine
    attributes then took 78 units each for a 28-unit badge and cut the names to four or five letters (93 units of
    1,015). Widths from the texts, measured with FM's font (ABC Social): longest name in the lists 183.5 units plus 36
    for the picture and gaps; jobs up to "Head of Youth Development" 169 seen ("Under 23s Goalkeeping Coach" would be
    183); "Senior Squad" 79.4 plus 16 of margins. Name 225, team 100 and job 185 keep those whole in the Contract view
    too, whose other columns keep FM's widths; the attribute headers ("TCo",
    "Mot") about 25. FM still scales the whole set to the table's width (the growth is left unset), so spare width
    spreads over every column as before; the minimums are at or above the factory's. Returns the views changed.
    views: {name: (object, typetree)} as _Views keeps them."""
    changed = []
    for v in sorted(views):
        if not v.startswith('NonPlayerStaffListTable'): continue
        o, tt = views[v]
        for c in tt['m_tableView']['m_tableConfig']:
            m, cid = c['m_columnMetadata'], c['m_columnID']
            if cid in STAFF_WIDTHS: m['m_widthOverride'], m['m_minWidthOverride'] = STAFF_WIDTHS[cid]
            elif cid.endswith('attribute'): m['m_widthOverride'], m['m_minWidthOverride'] = STAFF_ATTRIBUTE_WIDTH
        o.save_typetree(tt); changed.append(v)
    return changed


# ---- Squad screen (First Team table), both aspects. FM shares a table's width out as fmtable.py says (read from FM
# 27.2.1's own code, checked to the unit against the 16:9 dumps c2sqr and c2sqc). The table's column area is about 1,823
# units at 21:9 (the table tile is 23 of the 27 grid columns) and 1,248 at 16:9 (16 of 20); with the tile maximised, about
# 2,152 and 1,577. Every width below is what the column's longest text needs on Nathan's Larger text scaling (FM's fonts
# measured: cell text ABC Social 14 x 1.16 plus 8.7, headers ABC Social Condensed 12 plus 10.5), from the 16:9 checks of
# 20 Dec: "Domestic Cup Goalkeeper" 193, "Surplus to Requirements" 182, "Very Unhappy" with its icon 129, "Exceptional"
# with its icon 112, "( Secondary Social Group )" cut at 200, the risk pill "Increased" cut at 100, a position like
# "WB/M (L), AM (LC)" 137, and the longest names in the test save ("Aleksandar Spasojević" 214 with the picture). The
# columns grow with the table in proportion (grow weight -1), so spare width spreads over every column instead of
# opening a gap after the name. Each view ranks its columns (aspect169.RANKS, at both aspects): where a table is
# narrower than the view, the least useful columns are left out instead of every column being squeezed.
# The 0.7.88 run (20 Dec, both aspects) found the rest: FM's expiry cell (ExpiryDateCell) puts a 16-unit clock and a
# 4-unit gap before the date and 4 after it inside its 8 of padding, so a date needs its text plus 32: "30/6/2034" 108,
# the widest ("30/10/2030") 115; 95 showed "30/6/20...". The Contract view's headers "Wage Of Offered Contract" and
# "Expiry Date Of Offered Contract" (ABC Social Condensed 12 plus 10.5) need 127 and 152. Media Handling up to
# "Outspoken, Volatile, Confrontational" 263. Mins/Gm showed FM's raw number ("76.55555..."): Mins, a whole number,
# takes its place. Injuries (FM's view): the injury's icon and "A moderate ankle ligament sprain" 268.
SQUAD_NAME = 216.0
EXPIRES = 116.0
PLANNER_NAME = 200.0
_SQUAD_HEAD = [('position-dropdown', 110, 100), ('inf-team', 50, 47), ('portrait-name', SQUAD_NAME, 200)]
SQUAD_VIEWS = {   # view: [(column, width, minimum)]
    # General Info is the one to leave selected: who they are, whether they're ready, how they're doing, whether
    # they're settled and what they cost. The other views go deeper on one subject. Where the table is narrower than
    # the view, Happiness goes first (the Dynamics view keeps it): at 21:9 it is the one column left out, as the rest
    # need 1,774 of the 1,776.5 units (whole expiry dates took 21 of the 23 spare). Expires is the next to go, so the
    # 21:9 width (from the tile grid, not a dump) is to be measured in game; test_squad_tables keeps 2 units either side.
    'FirstTeamTableGeneralInfo': _SQUAD_HEAD + [('position', 140, 120), ('assistant-opinion-best-role', 62, 56),
        ('age', 45, 40), ('scout-opinion-current-ability', 80, 76), ('scout-opinion-potential-ability', 80, 76),
        ('condition-icon', 40, 36), ('match-sharpness', 40, 36), ('morale-icon-only', 46, 40), ('average-rating', 60, 56),
        ('stats-overall-appearances', 55, 50), ('goals', 42, 40), ('expected-goals', 50, 46),
        ('stats-overall-assists', 46, 42), ('expected-assists', 50, 46), ('playing-time', 196, 180),
        ('hierarchy-overall-happiness', 130, 116), ('wage', 100, 95), ('contract-expiry-date', EXPIRES, 110),
        ('transfer-value', 150, 140)],
    'FirstTeamTableSelectionInfo': _SQUAD_HEAD + [('position', 140, 120), ('condition-icon', 44, 40),
        ('match-sharpness', 44, 40), ('morale-icon-only', 44, 36), ('overall-injury-risk', 108, 100), ('form', 80, 64),
        ('last-five-matches-rating', 80, 70), ('average-rating', 60, 56), ('stats-overall-appearances', 55, 50),
        ('goals', 46, 42), ('stats-overall-assists', 46, 42), ('stats-player-of-the-match', 50, 44),
        ('stats-minutes', 60, 54), ('playing-time-happiness', 140, 130), ('tactical-effectiveness-gauge', 80, 70),
        ('yellow-cards', 44, 40)],
    'FirstTeamTableContract': _SQUAD_HEAD + [('age', 45, 40), ('position', 140, 120), ('playing-time', 196, 180),
        ('contract-status', 120, 110), ('wage', 100, 95), ('contract-expiry-date', EXPIRES, 110),
        ('transfer-value', 150, 140), ('min-fee-release-clause', 145, 130), ('yearly-wage-rise-clause', 100, 90),
        ('contract-offered-wage', 127, 116), ('contract-offered-expiry-date', 152, 116)],
    'FirstTeamTableDevelopment': _SQUAD_HEAD + [('age', 45, 40), ('position', 140, 120), ('personality', 150, 140),
        ('ability-progress-small', 150, 120), ('scout-opinion-current-ability', 80, 76),
        ('scout-opinion-potential-ability', 80, 76), ('training-rating', 90, 80), ('training-additional-focus', 166, 150),
        ('recent-training-changes', 150, 110), ('training-load-small', 100, 90), ('assistant-opinion-best-role', 62, 56)],
    'FirstTeamTablePlayingTime': _SQUAD_HEAD + [('age', 45, 40), ('position', 140, 120), ('playing-time', 196, 180),
        ('actual-playing-time', 196, 180), ('future-playing-time', 196, 180), ('playing-time-happiness', 140, 130),
        ('stats-overall-appearances', 55, 50), ('stats-starting-appearances', 50, 44), ('stats-minutes', 60, 54),
        ('promises-count', 60, 54), ('form', 80, 64), ('average-rating', 60, 56)],
    'FirstTeamTableDynamics': _SQUAD_HEAD + [('age', 45, 40), ('nation-small', 70, 64), ('personality', 150, 140),
        ('morale', 116, 104), ('hierarchy', 200, 180), ('social-group', 212, 190), ('hierarchy-overall-happiness', 130, 116),
        ('promises-count', 60, 54), ('media-handling', 270, 190), ('playing-time-happiness', 140, 130)],
    'FirstTeamTableTransfer': _SQUAD_HEAD + [('age', 45, 40), ('position', 140, 120), ('transfer-status', 160, 130),
        ('loan-status', 160, 130), ('asking-price', 90, 80), ('transfer-value', 150, 140), ('wage', 100, 95),
        ('contract-expiry-date', EXPIRES, 110), ('contract-transfer-options', 180, 150), ('agent', 170, 150)],
}
# FM's own squad views keep their columns and FM's ranks; their widths change. Every one: the position picker 110
# (FM's 150 holds "WB (R)" and its arrow in 105) and the name SQUAD_NAME (FM's 200 cut the longest names at both
# aspects). Reports, Injuries and Risk Assessment: each column as wide as its texts ("Below Average" 114 where FM gave
# 80, "Jumping Reach" 119 in FM's 120 before it was squeezed to 110, the risk pill "Increased", a recurring injury
# "Recurring tight groin" 154). Mental attributes 58 instead of 64, so the fourteen of them leave the name its width
# at 16:9. FM's views keep growth -1 (every column grows in proportion).
FM_SQUAD_COMMON = {'position-dropdown': (110, 100), 'portrait-name': (SQUAD_NAME, 200)}
FM_SQUAD_WIDTHS = {   # view: {column: (width, minimum)}
    'FirstTeamTableReports': {'assistant-opinion-player-style': (92, 84), 'assistant-opinion-best-position': (70, 60),
        'assistant-opinion-best-role': (62, 56), 'age': (45, 40), 'scout-opinion-current-ability': (80, 76),
        'scout-opinion-potential-ability': (80, 76), 'tactical-effectiveness-gauge': (84, 76),
        'scouted-strongest-area-of-game': (122, 116), 'scouted-weakest-area-of-game': (122, 116),
        'condition-icon': (40, 36), 'fatigue-icon': (48, 44), 'injury-susceptibility-small': (118, 110)},
    'FirstTeamTableInjuries': {'position': (140, 120), 'injury': (270, 250), 'injury-date-small': (95, 90),
        'injury-time-missed': (84, 80), 'condition-icon': (40, 36), 'match-sharpness': (40, 36),
        'injury-susceptibility-small': (118, 110), 'fatigue-icon': (48, 44), 'match-load-small': (92, 84),
        'training-load-small': (92, 84), 'injury-risklevel': (108, 100), 'recurring-injury': (160, 150)},
    'FirstTeamTableRiskAssessment': {'position': (140, 120), 'match-load-small': (92, 84),
        'training-load-small': (92, 84), 'injury-susceptibility-small': (118, 110), 'condition-icon': (40, 36),
        'match-sharpness': (40, 36), 'overall-injury-risk': (108, 100), 'fatigue-icon': (48, 44),
        'recurring-injury': (160, 150)},
}
FM_SQUAD_ATTRIBUTES = {'FirstTeamTableAttributesMental': (58, 32)}


def fm_squad_view(v):
    """True for FM's own First Team views on the squad screen (not the ones Outlier rebuilds, the phone layouts, the
    short home-grown list or the hidden-attributes view)."""
    return (v.startswith('FirstTeamTable') and v not in SQUAD_VIEWS and not v.endswith(('-PhoneLandscape', '-Short'))
            and v != 'FirstTeamTableHidden')


def squad_fm_widths(views):
    """Widths for FM's own squad views (FM_SQUAD_COMMON, FM_SQUAD_WIDTHS, FM_SQUAD_ATTRIBUTES); columns, order, growth
    and ranks stay FM's. Returns the views changed. views: {name: (object, typetree)} as _Views keeps them."""
    changed = []
    for v in sorted(views):
        if not fm_squad_view(v): continue
        o, tt = views[v]
        want = dict(FM_SQUAD_COMMON, **FM_SQUAD_WIDTHS.get(v, {}))
        n = 0
        for c in tt['m_tableView']['m_tableConfig']:
            m, cid = c['m_columnMetadata'], c['m_columnID']
            w = want.get(cid) or (FM_SQUAD_ATTRIBUTES.get(v) if cid.startswith('attribute-') else None)
            if w:
                m['m_widthOverride'], m['m_minWidthOverride'] = float(w[0]), float(w[1]); n += 1
        missing = set(FM_SQUAD_WIDTHS.get(v, {})) - {c['m_columnID'] for c in tt['m_tableView']['m_tableConfig']}
        if missing: print(f'SKIP: {v} has no column {sorted(missing)}')
        if n:
            o.save_typetree(tt); changed.append(v)
    return changed


PLANNER_OTHER_VIEWS = ('RecruitmentSquadPlannerTableFormOverall', 'RecruitmentSquadPlannerTableReports')


def planner_name_widths(views):
    """The Squad Planner's other two views (Form and Reports in its view list) keep FM's columns; their name column gets
    PLANNER_NAME, as the Planning view's does (FM's 138 scaled to about 180 at 16:9 would still cut the longest names).
    Returns the views changed. views: {name: (object, typetree)} as _Views keeps them."""
    changed = []
    for v in PLANNER_OTHER_VIEWS:
        if v not in views: print('SKIP: view not found', v); continue
        o, tt = views[v]
        named = [c for c in tt['m_tableView']['m_tableConfig'] if c['m_columnID'] == 'name-playingtime']
        if len(named) != 1: print(f'SKIP: {v} has {len(named)} name-playingtime columns'); continue
        m = named[0]['m_columnMetadata']; m['m_widthOverride'], m['m_minWidthOverride'] = PLANNER_NAME, 190.0
        o.save_typetree(tt); changed.append(v)
    return changed


@patch(TABLE_VIEWS, 'Tables: column sets for Squad Planner, scout reports, training, loans, in-match tactics, save lists, staff lists, FM squad views')
def table_fixes(ctx):
    """Columns that were cut short or missing on smaller tables (see docs/CHANGES.md). From ctrl27-ultrawide."""
    V = _Views(ctx); views, col, setview = V.views, V.col, V.setview
    copy = _copy
    SP = 'RecruitmentSquadPlannerTable'
    # The name column held FM's 138 (169 at 21:9, 140 at 16:9: "Juan Fernando Tr...", "Domestic Cup Goalkee...",
    # "Thabiso Bartl..." in the 0.7.88 run). Its cell needs the name (14 px) plus 34 (padding and the report icon) and,
    # under it, the agreed playing time (12 px) plus 28: "Aleksandar Spasojevic" 193, "Hot Prospect for the Future" 192.
    setview(SP, [col('drag-column-icon-position', frm=SP), col('inf-squad-planner', frm=SP),
        col('name-playingtime', PLANNER_NAME, 190, frm=SP),
        col('age', 60, 60, -1), col('scouted-best-position-and-short-role-and-widget', 180, 160, frm=SP),
        col('ip-star-range-for-squad-planner-season', frm=SP), col('potential-ability-stars', 100, 100, -1),
        col('contract-expiry-date', EXPIRES, 110, -1), col('wage', 95, 90, -1), col('transfer-value', 170, 160, frm=SP),
        col('tactical-effectiveness-gauge-for-position-and-tactic', 85, 80, frm=SP), col('remove-column', frm=SP)])
    # (Position, Expires, Wage and Effectiveness are as narrow as their contents allow, so the player's name has room in the
    #  half-width Position view: about 70px more than before.)
    V.changed += planner_name_widths(views)
    # Recruitment Focus > Overview (A5 E3/S28): the columns were stretched ~1.6x over 1,745px, leaving a ~190px gap after
    # Club. Ability, potential, wage and expiry (from the focus General Info view) fill it at natural widths instead.
    RF, RG = 'RecruitmentFocusPlayerPoolTableOverview', 'RecruitmentFocusPlayerPoolTableGeneralInfo'
    setview(RF, [col('inf', frm=RF), col('name', 190, 160, frm=RF), col('nation-small', 80, 70, frm=RF), col('nation-flag-small', frm=RF),
        col('age', 50, 50, frm=RF), col('club-icon-only-small', frm=RF), col('scouted-best-position-and-role', 180, 160, frm=RF),
        col('scout-opinion-current-ability', 110, 100, frm=RG), col('scout-opinion-potential-ability', 110, 100, frm=RG),
        col('tactical-effectiveness-gauge', 100, 90, frm=RF), col('club-and-division', 170, 150, frm=RF),
        col('wage', 110, 100, frm=RG), col('contract-expiry-date', EXPIRES, 110, frm=RG), col('transfer-value', 160, 150, frm=RF),
        col('recommendation-short-text', 140, 140, frm=RF), col('recommendation-grade-only', frm=RF)])
    # Medical Centre > Risk Assessment 8x4 (A5 S29, dump B31-s35-risk): the zero-width columns shared 608 px as 196/313/98 and
    # cut "Aleksandar Spasoj..." with ~90 px spare under Main Risk Factor (longest reason ~210 px, 266 with its gauge and
    # margins). The level's bubble is 76 wide in 24 of margins (bubbles.py).
    RS = 'SquadInjuryRiskLevelSeverityTable'
    setview(RS, [col('portrait-name', 236, 226, frm=RS), col('injury-risk-reason', 270, 266, frm=RS), col('injury-risklevel', 100, 100, frm=RS)])
    # (B42 home/away columns on CompetitionLeagueTableViewSettings removed: FM keeps the view a player has opened, so they
    #  never showed; the Stages table is now sized by its layout, rework.stages_layout.)
    ST = 'SearchResultsTableScoutTransfer'
    setview(ST, [col('inf-recruitment', frm=ST), col('portrait-name', frm=ST), col('age', frm=ST),
        col('scouted-best-position', 90, 80, -1), col('club-player-search', frm='SearchResultsTableContract'),
        col('club-icon-only-small', frm='SearchResultsTableContract'), col('contract-expiry-date', EXPIRES, 110, -1),
        col('scouting-costs', frm=ST), col('transfer-value', frm=ST), col('scouted-min-wage', frm=ST), col('scouted-max-wage', frm=ST),
        col('scout-opinion-current-ability', frm=ST), col('scout-opinion-potential-ability', frm=ST),
        col('tactical-effectiveness-gauge', frm='SearchResultsTableScoutPosition'),
        col('recommendation-short-text', frm=ST), col('recommendation-grade-only', frm=ST), col('days-since-last-scouted', frm=ST)])
    TR = 'IndividualTrainingDetailedViewTable'
    setview(TR, [col('portrait-name-job', frm=TR), col('portrait-name-position', frm=TR), col('age', 50, 50, -1), col('position', frm=TR),
        col('training-workload', 90, 80, -1), col('training-happiness', 150, 120, -1), col('condition-icon', 60, 50, -1),
        col('match-sharpness', 70, 60, -1), col('training-rating', frm=TR)])
    # Squad > Loans (Compact view): the table stopped halfway across. Position, age, division and a Loan Report button are
    # added, and the rest are given room.
    LC = 'PlayerLoansCompactTable'
    if LC in views:
        pn = [c for c in views[LC][1]['m_tableView']['m_tableConfig'] if c['m_columnID'] == 'portrait-name']
        setview(LC, [col('inf-team', frm=LC)] + [copy.deepcopy(c) for c in pn] + [
            col('position', 130, 110, -1, frm='PlayerLoansFitnessTable'), col('age', 50, 50, -1, frm='PlayerLoansMoreDetailsTable'),
            col('club', 220, 180, frm=LC), col('club-division', 180, 140, -1, frm='PlayerLoansMoreDetailsTable'),
            col('ability-progress', 90, 64, frm=LC), col('loan-contract-expirydate', 110, 90, frm=LC), col('loan-happiness', 120, 100, frm=LC),
            col('loan-apps', 60, 50, frm=LC), col('loan-goals', 60, 50, frm=LC), col('loan-assists', 60, 50, frm=LC),
            col('form', 90, 50, frm=LC), col('loan-average-rating', 80, 60, frm=LC), col('loan-report', 130, 120, -1, frm='PlayerLoansMessageTable')])
    # In-match Tactics (Selection Info views): Body Language read "Motiva..." while the Player column took the spare room.
    # Body Language 140px and Performance 165px ("Nothing to note" at Larger text); views without Performance ("Playing well" etc.) get it.
    for v in ('TacticTeamSelectionTableViewOverviewSelectionInfoInMatch', 'TacticTeamSelectionTableViewOverviewSelectionInfoCollapsedInMatch',
              'TacticTeamSelectionTableViewPossessionSelectionInfoInMatch', 'TacticTeamSelectionTableViewPossessionSelectionInfoCollapsedInMatch',
              'TacticTeamSelectionTableViewBothSelectionInfoInMatch'):
        if v not in views: print('SKIP: view not found', v); continue
        o, tt = views[v]; cols = tt['m_tableView']['m_tableConfig']
        for c in cols:
            if c['m_columnID'] == 'body-language':
                c['m_columnMetadata']['m_widthOverride'] = 140.0; c['m_columnMetadata']['m_minWidthOverride'] = 130.0
            if c['m_columnID'] == 'performance':
                c['m_columnMetadata']['m_widthOverride'] = 165.0; c['m_columnMetadata']['m_minWidthOverride'] = 155.0
            # form with its rating: FM's 94 cut the end off the bubble, which needs 100 (bubbles.py); the name gives the 6
            if c['m_columnID'] == 'form-with-value':
                c['m_columnMetadata']['m_widthOverride'] = 100.0; c['m_columnMetadata']['m_minWidthOverride'] = 100.0
            if c['m_columnID'] == 'name' and c['m_columnMetadata']['m_widthOverride'] == 180.0:
                c['m_columnMetadata']['m_widthOverride'] = 174.0
        if not any(c['m_columnID'] == 'performance' for c in cols):
            i = [c['m_columnID'] for c in cols].index('body-language') + 1
            cols.insert(i, col('performance', 165, 155, -1))
        o.save_typetree(tt); V.changed.append(v)
    # Save / Load game lists: the "Last saved" column was too narrow and wrapped the date and time onto two lines.
    for v in ('SaveGameLocalCardTableViewSettings', 'LoadGameLocalCardSimplifiedTableViewSettings', 'LoadGameLocalCardLimitedTableViewSettings',
              'LoadGameBrowseCardTableViewSettings', 'SaveGameBrowseCardTableViewSettings'):
        if v not in views: print('SKIP: view not found', v); continue
        o, tt = views[v]
        for c in tt['m_tableView']['m_tableConfig']:
            if c['m_columnID'] == 'lastsaved':
                # A1214-L12b (dump B19-l12-load): 170 left the name 258 of a 470 list; date text ~111 + padding fits 130
                c['m_columnMetadata']['m_widthOverride'] = 130.0; c['m_columnMetadata']['m_minWidthOverride'] = 130.0
        o.save_typetree(tt); V.changed.append(v)
    V.changed += staff_list_widths(views)
    V.changed += squad_fm_widths(views)
    return f'{len(set(V.changed))} views' if V.changed else None


# the Tactics table's columns that show only where there is room at 21:9, first in first (at 16:9 aspect169 ranks them all)
TACTIC_SPARE = {
    'TacticTeamSelectionTableViewOverviewSelectionInfo': ('match-load', 'stats-last-match-rating'),
    'TacticTeamSelectionTableViewPossessionSelectionInfo': ('match-load', 'stats-last-match-rating'),
    'TacticTeamSelectionTableViewBothSelectionInfo': ('morale-icon-only', 'stats-overall-appearances', 'match-load',
                                                      'stats-last-match-rating'),
}


@patch(TABLE_VIEWS, 'Tables: Tactics, Squad and Player Search views rebuilt for 21:9')
def table_views_rebuilt(ctx):
    """FM's built-in views on the most-used screens, rebuilt: each keeps the columns that belong to its screen, every
    column wide enough for its contents. Tactics and Player Search: the player's name (and position) take the spare width
    and every column is shown at 21:9 (ranked at 16:9 only, aspect169). Squad: every column grows with the table in
    proportion and the columns are ranked at both aspects (SQUAD_VIEWS, aspect169). Your own custom views are stored in
    your save and are unchanged. From ctrl27-ultrawide."""
    V = _Views(ctx); views, setview = V.views, V.setview
    col = V.col
    def mk(cid, w, mn=None, gw=0.0, frm=None):
        mn = w if mn is None else mn
        family = [v for v in views if frm and v != frm and v[:14] == frm[:14]]
        c = None
        for pool in ([frm] if frm else []), family, [v for v in views if v not in family and v != frm]:
            for v in pool:
                try: c = col(cid, w, mn, -1, v)
                except KeyError: continue
                if v != frm: c['m_columnMetadata']['m_titleTranslationIdOverride'] = {'GameID': 0}   # the column's own title
                break
            if c: break
        if c is None:
                c = {'m_columnID': cid, 'm_columnMetadata': {'m_required': 0, 'm_sortingDisabled': 0, 'm_takesInitialFocus': 0,
                     'm_widthOverride': float(w), 'm_minWidthOverride': float(mn), 'm_titleTranslationIdOverride': {'GameID': 0},
                     'm_applicableBreakpoints': -1, 'm_alternateGroup': '', 'm_optionalConfigConditions': [], 'm_optionalConditions': [],
                     'm_priority': 0, 'm_growWeight': -1.0}}
        m = c['m_columnMetadata']; m['m_growWeight'] = float(gw); m['m_priority'] = 0; m['m_alternateGroup'] = ''
        return c
    def build(v, spec):
        if v not in views: print('SKIP: view not found', v); return
        setview(v, [mk(*x, frm=v) for x in spec])
    # ---- Tactics (team selection): what you pick a side on. Fitness, form, risk and this season's output stay; playing-time
    #      happiness, cards, player of the match, minutes, win ratio, training load and time missed (squad matters) go.
    # Beside the page list (0.10.20) the table's columns have about 1,515 units with one pitch (Nathan's screenshot of
    # 22 Dec, 22:18) and an estimated 1,000 with both; the widths before added up to 1,654 and 1,191, so FM squeezed every
    # column. The widths now are what the cells need, measured in that screenshot: role 69, position 62, five stars 71,
    # the effectiveness gauge 61, "WB/M (L), AM (LC)" 108. The name (165 with its icon and arrow) takes what is spare.
    # Ranked columns (TACTIC_SPARE) come in when there is room, such as with the pitch folded away: the last match's
    # rating is in Form's bars already. Risk stays 100: at 92 "Increased" was cut (B10/06). tests/test_tactic_tables.py
    sel_tail = [('player-instructions', 32, 32), ('name', 170, 165, 1.0), ('positions', 114, 100), ('inf-team', 50, 40),
        ('tactical-effectiveness-gauge', 66, 64), ('condition', 44, 40), ('sharpness', 44, 40), ('fatigue-icon', 44, 44),
        ('morale-icon-only', 44, 40), ('overall-injury-risk', 100, 96), ('form-with-value', 102, 100), ('average-rating', 58, 56),
        ('stats-overall-appearances', 55, 50), ('overall-goals', 44, 40), ('expected-goals', 50, 46), ('overall-assists', 44, 40), ('expected-assists', 50, 46),
        ('match-load', 64, 60), ('stats-last-match-rating', 92, 80)]
    build('TacticTeamSelectionTableViewOverviewSelectionInfo', [('overview-position', 64, 60), ('ip-role', 70, 68), ('oop-role', 70, 68),
        ('tactic-ability', 84, 80)] + sel_tail)
    build('TacticTeamSelectionTableViewPossessionSelectionInfo', [('picked-position', 64, 60), ('picked-role', 70, 68),
        ('role-ability', 84, 80)] + sel_tail)
    # Both (two pitches, In and Out of Possession side by side) has its own set: both picked positions, ability and fit,
    # readiness (condition, sharpness, fatigue, morale, risk, match load), form and appearances. Goals, xG, natural
    # positions and player instructions are on the single-pitch views.
    build('TacticTeamSelectionTableViewBothSelectionInfo', [('ip-position', 64, 60), ('oop-position', 64, 60),
        ('tactic-ability', 84, 80), ('name', 165, 160, 1.0), ('inf-team', 46, 44), ('tactical-effectiveness-gauge', 66, 64),
        ('condition', 44, 40), ('sharpness', 44, 40), ('fatigue-icon', 44, 40), ('morale-icon-only', 40, 36),
        ('overall-injury-risk', 100, 96), ('form-with-value', 102, 100), ('average-rating', 58, 56),
        ('stats-overall-appearances', 55, 50), ('match-load', 64, 60),
        ('stats-last-match-rating', 92, 80)])
    build('TacticTeamSelectionTableViewOverviewFitness', [('overview-position', 64, 60), ('ip-role', 70, 68), ('oop-role', 70, 68),
        ('name', 175, 165, 2.0), ('positions', 120, 100, 1.0), ('inf-team', 50, 40), ('condition', 44, 40), ('sharpness', 44, 40),
        ('fatigue-icon', 44, 40), ('overall-injury-risk', 100, 96), ('match-load', 72, 70), ('training-load-small', 100, 100),
        ('injury-susceptibility-small', 100, 100), ('injury-time-missed', 96, 90),
        ('stats-games-misssed-in-a-row', 56, 50), ('recurring-injury', 180, 120, 1.0)])
    for v, spare in TACTIC_SPARE.items():
        if v not in views: continue
        o, tt = views[v]
        for c in tt['m_tableView']['m_tableConfig']:
            if c['m_columnID'] in spare: c['m_columnMetadata']['m_priority'] = spare.index(c['m_columnID']) + 1
        o.save_typetree(tt)
    # ---- Squad screen (First Team table): each view sticks to its subject (SQUAD_VIEWS: widths from the texts, every
    #      column grows in proportion, aspect169 ranks the columns at both aspects).
    for v, spec in SQUAD_VIEWS.items():
        build(v, [(cid, w, mn, -1.0) for cid, w, mn in spec])
    # ---- Player Search / Player Database results: the full-width alternates (club and nation names, position and role,
    #      recommendation in words) rather than FM's icon-only ones, and the columns each view's title promises.
    sh = [('inf-recruitment', 50, 47), ('portrait-name', 220, 180, 2.0)]
    # A1214-S13 (dump B19-s13-club): club text alone is 166 ("Boca Juniors de Cali F.C.") + icon/gaps ~28, while nation
    # showed "COL" in 107 and Ability/Potential "Unknown" (66) in 100. B20: personality 130 cut "Fairly Determined": back to 150.
    build('SearchResultsTableOverview', [('inf-recruitment', 50, 47), ('portrait-name', 250, 240, 2.0)] + [('nation-small-player-search', 72, 64), ('club-player-search', 220, 210, 1.0),
        ('scouted-best-position-and-role', 160, 140), ('age', 50, 45), ('current-ability-stars', 84, 80), ('potential-ability-stars', 84, 80),
        ('personality', 150, 140), ('tactical-effectiveness-gauge', 100, 80), ('average-rating', 70, 60),
        ('stats-overall-appearances', 55, 50), ('goals', 45, 40), ('stats-overall-assists', 45, 40), ('transfer-value', 130, 120),
        ('context-contract-weekly-wage', 130, 120), ('contract-expiry-date', 120, 110), ('recommendation-short-text', 160, 120),
        ('knowledge', 160, 140)])
    build('SearchResultsTableGeneralInfo', [('recommendation-grade-only', 50, 50)] + sh + [('age', 50, 45),
        ('scouted-best-position', 110, 100), ('club-player-search', 200, 120, 1.0), ('nation-small-player-search', 110, 100),
        ('current-ability-stars', 100, 100), ('potential-ability-stars', 100, 100), ('personality', 160, 140),
        ('preferred-foot', 115, 100), ('height', 70, 60), ('world-reputation', 110, 100),
        ('transfer-value', 170, 150), ('context-contract-weekly-wage', 130, 120), ('contract-expiry-date', 120, 110)])
    build('SearchResultsTableScoutPosition', sh + [('age', 50, 45), ('position', 170, 140, 1.0), ('scouted-best-position', 110, 100),
        ('scouted-best-role-ip', 170, 140), ('scouted-best-role-oop', 170, 140), ('scouted-strongest-area-of-game', 150, 110),
        ('scouted-weakest-area-of-game', 150, 110), ('current-ability-stars', 100, 100), ('potential-ability-stars', 100, 100),
        ('tactical-effectiveness-gauge', 100, 80), ('recommendation-short-text', 180, 120)])
    build('SearchResultsTableContract', sh + [('age', 50, 45), ('club-player-search', 200, 120, 1.0), ('playing-time', 190, 150),
        ('contract-status', 170, 150), ('context-contract-weekly-wage', 130, 120), ('contract-expiry-date', 120, 110),
        ('transfer-value', 170, 150), ('min-fee-release-clause', 150, 110), ('recommendation-short-text', 180, 120)])
    build('SearchResultsTableTransfer', sh + [('age', 50, 45), ('scouted-best-position', 110, 100), ('club-player-search', 200, 120, 1.0),
        ('transfer-status', 180, 150), ('asking-price', 130, 100), ('transfer-value', 170, 150), ('context-contract-weekly-wage', 130, 120),
        ('contract-expiry-date', 120, 110), ('agent', 180, 150), ('recommendation-short-text', 180, 120)])
    build('SearchResultsTableSelectionInfo', sh + [('age', 50, 45), ('position', 170, 140, 1.0), ('club-player-search', 200, 120),
        ('morale', 140, 120), ('condition-icon', 50, 44), ('match-sharpness', 50, 44), ('last-five-matches-rating', 100, 90),
        ('stats-overall-appearances', 60, 50), ('goals', 50, 44), ('stats-overall-assists', 50, 44), ('average-rating', 80, 70),
        ('recommendation-short-text', 180, 120)])
    return f'{len(V.changed)} views' if V.changed else None


# Outlier's attribute scale (docs/identity.md): 1-4, 5-7, 8-9, 10-11, 12-13, 14-15, 16-19, 20, by inclusive maximum.
OLR_ATTR_BANDS = ((4, 'olr-attr-1'), (7, 'olr-attr-5'), (9, 'olr-attr-8'), (11, 'olr-attr-10'), (13, 'olr-attr-12'),
                  (15, 'olr-attr-14'), (19, 'olr-attr-16'), (999, 'olr-attr-20'))


@patch(DATA_COLLECTIONS, 'Attributes: colour bands match Outlier\'s scale exactly')
def attribute_bands(ctx):
    """FM's attribute badges look up a value's colour class in NonPlayerAttributeDataCollection, whose eight rows are FM's
    staff bands (1-3, 4-6, 7-9, 10-11, 12-14, 15-17, 18-19, 20). Outlier's scale breaks at other values, so the table gets a
    row at every break of either scale. Each row keeps FM's band for the staff words, styles and tooltips (same words as
    before for every value) and gets Outlier's band in ColourColumn, as a class olr-attr-N coloured in screens.uss."""
    o = ctx.objs.get('NonPlayerAttributeDataCollection')
    if not o: print('SKIP: NonPlayerAttributeDataCollection not found'); return None
    tt = o.read_typetree()
    cols = {r['data']['m_name']: r['data'] for r in tt['references']['RefIds']}
    key, colour = cols.get('Key'), cols.get('ColourColumn')
    if not key or not colour or key['m_rows'] != [0, 3, 6, 9, 11, 14, 17, 19, 999]:
        print('SKIP: NonPlayerAttributeDataCollection is not the table this was written for'); return None
    fm_keys = key['m_rows']
    def fm_row(v): return next(i for i, k in enumerate(fm_keys) if v <= k)
    def olr(v): return next(c for k, c in OLR_ATTR_BANDS if v <= k)
    keys = sorted({0} | set(fm_keys) | {k for k, _ in OLR_ATTR_BANDS})
    src = [fm_row(k) for k in keys]
    for d in cols.values():
        d['m_rows'] = [_copy.deepcopy(d['m_rows'][i]) for i in src]
    key['m_rows'] = keys
    colour['m_rows'] = ['coaching-rating-none-text-colour' if k == 0 else olr(k) for k in keys]
    o.save_typetree(tt)
    return f'{len(keys)} rows'


VERDICT_LEVELS = ['none', 'worse2', 'worse1', 'even', 'better1', 'better2']   # FM's keys -1..4: none, red .. green


@patch(DATA_COLLECTIONS, 'Data Hub: verdict chips and scatter plots in Outlier\'s blue/orange/slate')
def datahub_verdicts(ctx):
    """The Data Hub's verdicts ("Well below average" .. "Well above average") take their chip, text and scatter-plot
    colours from DataAnalysisPerformanceDataCollection, as FM classes running red, orange, yellow, lime, green. Each
    becomes an Outlier class per level (olr-verdict-bg-*, olr-verdict-text-*, olr-plot-*), coloured in datahub-look.uss:
    orange below average, slate at average, blue above it, the same pair the pizzas use."""
    o = ctx.objs.get('DataAnalysisPerformanceDataCollection')
    if not o: print('SKIP: DataAnalysisPerformanceDataCollection not found'); return None
    tt = o.read_typetree()
    cols = {r['data']['m_name']: r['data'] for r in tt['references']['RefIds']}
    if cols.get('Key', {}).get('m_rows') != [-1, 0, 1, 2, 3, 4] or not all(c in cols for c in ('BackgroundStyle', 'TextColour', 'GradientColour')):
        print('SKIP: DataAnalysisPerformanceDataCollection is not the table this was written for'); return None
    for col, pre in (('BackgroundStyle', 'olr-verdict-bg-'), ('TextColour', 'olr-verdict-text-'), ('GradientColour', 'olr-plot-')):
        cols[col]['m_rows'] = [pre + v for v in VERDICT_LEVELS]
    o.save_typetree(tt)
    return '6 verdict levels'


@patch(GAMEWORLD, 'Data Hub: scatter plot dots in slate grey')
def datahub_scatter_dots(ctx):
    """On the Data Hub's scatter plots every other team is a dot whose colours, a light grey fill with a grey ring, are
    written into the template's own inline style, which beats any stylesheet. Those two colours become Outlier's dot grey
    (#6B7787) and a ring in the tile's slate (#1D2632), so the dots sit apart where they overlap. Your team's dot keeps
    its class and is coloured magenta in datahub-look.uss."""
    o = ctx.objs.get('ScatterChartPlayerTeamSimpleGeometry')
    if not o: print('SKIP: ScatterChartPlayerTeamSimpleGeometry not found'); return None
    pid = o.read_typetree()['inlineSheet']['m_PathID']
    sh = next((x for x in ctx.env.objects if x.path_id == pid), None)
    if sh is None: print('SKIP: scatter dot inline style not found'); return None
    st = sh.read_typetree()
    want = [(198, 199, 209), (181, 183, 188)]
    have = [tuple(round(c[k] * 255) for k in 'rgb') for c in st['colors']]
    if have != want: print('SKIP: scatter dot inline style is not the one this was written for', have); return None
    for c, h in zip(st['colors'], ('#1D2632', '#6B7787')):     # ring (border), fill (background)
        c['r'], c['g'], c['b'] = (int(h[i:i + 2], 16) / 255 for i in (1, 3, 5))
    sh.save_typetree(st)
    return 'dot fill and ring'


STATIC_GRADIENT = '47578265f34902049a44904bda1f1db1'      # FM's StaticSIGradientColours visual function
_COLOR_ARG = b'SI.VisualScripting.ColorVisualArg'


def _rgba(hexrgb, a=1.0):
    import struct
    h = hexrgb.lstrip('#'); return struct.pack('<4f', int(h[0:2], 16) / 255, int(h[2:4], 16) / 255, int(h[4:6], 16) / 255, a)


@patch(GAMEWORLD, 'Tactics: header bar slate instead of teal')
def tactics_header_slate(ctx):
    """The Tactics header bar (tactic, style, mentality, Team Shape / Team Instructions) is a gradient whose two colours,
    teal (32,102,90) to (3,97,80), are written into the layout as fixed arguments, so no stylesheet can change them. Both
    become Outlier's raised slates (#25303E to #1D2632)."""
    t = ctx.objs.get('TacticalPlannerHeader')
    if not t: print('SKIP: TacticalPlannerHeader not found'); return None
    tt = t.read_typetree(); n = 0
    for r in tt['references']['RefIds']:
        d = r.get('data') or {}
        f = d.get('BindGradientFunc')
        if not isinstance(f, dict) or f['m_target']['m_guid'] != STATIC_GRADIENT: continue
        b = bytearray(f['m_inputs']['m_variable']['m_argumentBytes'])
        at = [i + len(_COLOR_ARG) for i in range(len(b)) if b[i:i + len(_COLOR_ARG)] == _COLOR_ARG]
        if len(at) != 2: continue
        for i, colour in zip(at, (_rgba('#25303E'), _rgba('#1D2632'))): b[i:i + 16] = colour
        f['m_inputs']['m_variable']['m_argumentBytes'] = list(b); n += 1
    if n != 1: print('SKIP: Tactics header gradient is not the layout this was written for', n); return None
    t.save_typetree(tt)
    return 'header gradient'


# ---------------------------------------------------------------- ctrl27-ultrawide (Nathan's add-on), carried in whole
# ultrawide_port.py is Nathan's patch_bundles.py with ctrl- classes renamed olr-. Each step there opens its bundle with load()
# and writes it with save(); here both are pointed at the bundle Outlier already has open. Steps Outlier does itself
# (tables, bookmarks, tile rows, attribute colours) run again there and change nothing the second time.
def _ultrawide(ctx, step):
    import io, contextlib
    import ultrawide_port as uw
    uw.SRC, uw.OUT = ctx.src, None
    uw.STAT_PANELS = uw.KEY_FINDINGS_FOLD = False      # the Data Hub plugin draws the pizzas in FM's own charts
    uw.ALL_BOOKMARKS = ctx.aspect != '16:9'            # 16:9 check (S4): FM's own count of bookmarks at 16:9 (all_bookmarks)
    uw.PLANNER_XI_NARROW = ctx.aspect == '16:9'        # 0.7.88 run: the planner's first XI table at 16:9 keeps five columns
    uw.load = lambda name: ctx.env
    uw.save = lambda env, name: None
    out = io.StringIO()
    with contextlib.redirect_stdout(out): step()
    lines = [l for l in out.getvalue().splitlines() if l.strip()]
    for l in lines:
        if l.startswith('SKIP'): print(l)
    done = [l for l in lines if not l.startswith('SKIP') and not l.startswith('view ') and 'bookmarks list' not in l]
    return '; '.join(done) or None


@patch(GAMEWORLD, 'ultrawide: Praise/Criticise Training, Performance Data labels, Data Hub, Squad Planner table')
def ultrawide_screens(ctx):
    """Training > Individual: Praise and Criticise Training buttons. Player Performance Data: full stat abbreviations.
    Data Hub: scatter tiles name their axes and their dots' tooltips show both stats, radars show short names whole, Key
    Findings radars larger with FM's extended summary, Team and Player Analytics rows fit the page. (The skin-built stat
    panels are off: the Data Hub plugin draws the pizzas inside FM's radars.) Squad Planner: columns resizable and movable, the view
    dropdown remembers the view, the first XI check and position issues under the table."""
    import ultrawide_port as uw
    return _ultrawide(ctx, uw.ui_trees)


@patch(GLOBAL, 'ultrawide: staff search ranges, Squad Planner Full Squad cards')
def ultrawide_shared(ctx):
    """Staff search: the number range of each word under the attribute filter. Squad Planner, Full Squad View: wider
    position cards whose player names use the card's width."""
    import ultrawide_port as uw
    def step():
        objs = uw.objects_by_name(ctx.env)
        uw.staff_search_ranges(objs); uw.full_squad_cards(objs)
    return _ultrawide(ctx, step)


@patch(TILE_LAYOUTS, 'ultrawide: tile hover card, profile Performance Data, Key Findings, Team News, Team Talk')
def ultrawide_tiles(ctx):
    """FM's tile hover card: Coach Report and Positional Ability half each, Happiness removed. Player Overview: FM's
    Performance Data tile under the attributes. Data Hub Key Findings: the team profile full width. Match day: Team News
    panels 5/10/5 columns, Team Talk table 12 columns."""
    import ultrawide_port as uw
    return _ultrawide(ctx, uw.tile_layouts)


# ---------------------------------------------------------------- player hover card and Overview, to Nathan's old layouts
def _tile(ctx, desc_name, w, h):
    """(description object, its w x h configuration) from the tile layouts bundle, or (None, None)"""
    import copy
    d = ctx.objs.get(desc_name)
    if not d: return None, None
    c = [c for c in d.read_typetree()['<Configurations>k__BackingField'] if c['Size'] == {'x': w, 'y': h}]
    return (d, copy.deepcopy(c[0])) if c else (d, None)


def _place(tt, template, plan, ctx):
    """lay out a composition: plan = [(element id, description name, x, y, w, h)]. Existing elements move; missing ones are
    added (copied from template, an existing entry). Anything not in the plan is removed. Returns the descriptions used."""
    import copy
    by = {g['m_elementID']: g for g in tt['m_gridComponents']}
    out, used = [], []
    for eid, dname, x, y, w, h in plan:
        d, cfg = _tile(ctx, dname, w, h)
        if not d or not cfg: print('SKIP: no %s %dx%d' % (dname, w, h)); return None
        g = copy.deepcopy(by.get(eid) or template)
        g.update({'m_elementID': eid, 'm_configDescriptions': [{'m_FileID': 0, 'm_PathID': d.path_id}], 'm_configDescriptionKeys': [],
                  'm_gridElementConfigs': [cfg], 'm_location': {'x': x, 'y': y, 'width': w, 'height': h},
                  'm_minSize': {'x': w, 'y': h}, 'm_maxSize': {'x': 100, 'y': h}})
        out.append(g); used.append(d)
    tt['m_gridComponents'] = out
    old = {p['m_elementID']: p for p in tt['m_placementBindings']}
    tt['m_placementBindings'] = [old.get(e) or {'m_elementID': e, 'm_optionalConditions': [], 'm_optionalConfigConditions': []}
                                 for e, *_ in plan]
    return used


def _allow(ctx, set_name, descs):
    """add tile descriptions to a composition's tile set, so FM accepts them in the layout"""
    s = ctx.objs.get(set_name)
    if not s: return
    ts = s.read_typetree(); have = {d['m_PathID'] for d in ts['m_gridElementDescriptions']}; n = 0
    for d in descs:
        if d.path_id not in have: ts['m_gridElementDescriptions'].append({'m_FileID': 0, 'm_PathID': d.path_id}); n += 1
    if n: s.save_typetree(ts)


# Nathan's old hover card (CTRL 27 + ctrl27-ultrawide): banner and the recommendation with CA/PA across the top; the
# attribute table (best role's key attributes highlighted) with positional ability and contract beside it; Form, Season
# Stats and Career Stats along the bottom with happiness and fitness. Rebuilt from FM's own tiles, 14 columns.
TIP_PLAN = (('PlayerReportHeaderTooltip', 'PlayerReportHeaderTooltipDescription', 0, 0, 10, 2),
            ('CoachScoutReportBlock', 'CoachScoutReportTooltipBlockDescription', 10, 0, 4, 2),
            ('PlayerAttributesBlock', 'PlayerAttributesBlockTileDescription', 0, 2, 10, 4),
            ('PlayerPositionalTooltip', 'PlayerPositionalAbilityTooltipBlockDescription', 10, 2, 4, 2),
            ('PlayerContract', 'PlayerContractTileDescription', 10, 4, 4, 2),
            ('PlayerForm', 'PlayerFormTileDescription', 0, 6, 4, 2),
            ('PlayerSeasonStats', 'PlayerSeasonStatsTileDescription', 4, 6, 4, 2),
            ('CareerStats', 'CareerStatsTileDescription', 8, 6, 2, 2),
            ('PlayerHappiness', 'PlayerHappinessTooltipBlockDescription', 10, 6, 2, 2),
            ('PlayerFitness', 'PlayerFitnessTileDescription', 12, 6, 2, 2))
# what each new hover-card tile is handed from the card (the names its template expects)
TIP_BINDINGS = {'PlayerContract': ('player', 'isonmainscreen'), 'PlayerForm': ('player', 'team', 'isonmainscreen'),
                'PlayerSeasonStats': ('player',), 'CareerStats': ('player', 'human', 'isonmainscreen'),
                'PlayerFitness': ('player', 'human', 'isonmainscreen')}

# Nathan's old Overview: everything about the player's state under the attributes rather than below the fold:
# form, happiness, fitness/sharpness, tactical effectiveness and training in one row, then Performance Data, Season Stats
# and Career Stats.
OVERVIEW_PLAN = (('PlayerAttributesBlock', 'PlayerAttributesBlockTileDescription', 0, 0, 20, 6),
                 # Nathan's old profile: performance data, season and career stats straight under the attributes
                 ('PlayerPerformanceData', 'PlayerPerformanceDataTileDescription', 0, 6, 8, 4),
                 ('PlayerSeasonStats', 'PlayerSeasonStatsTileDescription', 8, 6, 8, 4),
                 ('CareerStats', 'CareerStatsTileDescription', 16, 6, 4, 4),
                 # morale, happiness, fitness, sharpness and tactical effectiveness are in the main panel now (profile_body);
                 # below the stats: recent form, training, and happiness in full (its positives and negatives)
                 ('PlayerForm', 'PlayerFormTileDescription', 0, 10, 8, 4),
                 ('PlayerTrainingOverview', 'PlayerTrainingOverviewTileDescription', 8, 10, 8, 4),
                 ('Happiness', 'PlayerHappinessTileDescription', 16, 10, 4, 4))


@patch(TILE_LAYOUTS, 'Player hover card and Overview: Nathan\'s old layouts')
def player_card_layouts(ctx):
    """Hover card: 14 columns (see TIP_PLAN). Overview (21:9 layout): the player's state tiles in a row under the attributes
    (see OVERVIEW_PLAN)."""
    done = []
    o = ctx.objs.get('PlayerReportTooltipGridComposition')
    if o:
        tt = o.read_typetree(); tmpl = next(g for g in tt['m_gridComponents'] if g['m_elementID'] == 'CoachScoutReportBlock')
        used = _place(tt, tmpl, TIP_PLAN, ctx)
        if used:
            o.save_typetree(tt); _allow(ctx, 'PlayerReportTooltipGridElementSet', used); done.append('hover card 14x8')
    else: print('SKIP: no PlayerReportTooltipGridComposition')
    o = ctx.objs.get('PlayerReportOverviewComposition-Large')
    if o:
        tt = o.read_typetree(); tmpl = next(g for g in tt['m_gridComponents'] if g['m_elementID'] == 'CareerStats')
        used = _place(tt, tmpl, OVERVIEW_PLAN, ctx)
        if used:
            o.save_typetree(tt); _allow(ctx, 'PlayerReportOverviewTileSet', used); done.append('overview state row')
    else: print('SKIP: no PlayerReportOverviewComposition-Large')
    return ', '.join(done) or None


@patch(GAMEWORLD, 'Player hover card: hand the new tiles the player, and highlight the best role\'s attributes')
def player_card_bindings(ctx):
    """The card's tile grid hands each tile the names it expects (by element id); the new ones get theirs. The card's
    attribute table already declares `rolemask` (which highlights key and preferable attributes) but nothing fills it: a
    hidden copy of the profile's role table, reading the player's best position and In Possession roles, selects its first
    (best) row into it."""
    import copy
    done = []
    t = ctx.tree('PlayerReportPreviewTooltipContent')
    grids = [r for r in (t.R if t else []) if isinstance((r.get('data') or {}).get('Bindings'), dict)
             and 'm_gridElementBindingData' in r['data']['Bindings'] and not r['data'].get('name')]
    if len(grids) == 1:
        B = grids[0]['data']['Bindings']; have = {(x['DescriptionAndMapping']['DescriptionName'], x['DescriptionAndMapping']['MappingName'])
                                                  for x in B['m_gridElementBindingData']}
        names = {x['name'] for x in B['m_nameBindings']}; tmpl = B['m_gridElementBindingData'][0]; n = 0
        for eid, maps in TIP_BINDINGS.items():
            for m in maps:
                if (eid, m) in have or m not in names: continue
                x = copy.deepcopy(tmpl); x['DescriptionAndMapping'].update({'DescriptionName': eid, 'MappingName': m}); x['BindingPath']['m_path'] = ''
                B['m_gridElementBindingData'].append(x); n += 1
        t.save(); done.append('card tiles bound (%d)' % n)
    else: print('SKIP: hover card grid not found', len(grids))

    a = ctx.tree('PlayerAttributesTooltipBlock')
    rs = ctx.other(GLOBAL).get('role_selector-large')
    remap_src = ctx.tree('PlayerSeasonStatsTile_4x2')
    if not a or not rs or not remap_src: print('SKIP: best-role highlight parts missing'); return ', '.join(done) or None
    from engine import Tree
    st = Tree(rs); table = st.named('RoleTable')
    content = a.named('Content')
    varel = [r for r in a.R if (r.get('data') or {}).get('m_FullTypeName') == 'SI.Bindable.BindingVariablesComponent']
    vars_ = [r for r in a.R if 'ValueVariables' in (r.get('data') or {}) and varel and r['data'].get('uxmlAssetId') == varel[0]['data']['m_Id']]
    remap = [rid for rid, r in remap_src.refs.items() if (r.get('data') or {}).get('m_FullTypeName') == 'SI.Bindable.BindingRemapper']
    if len(table) != 1 or len(content) != 1 or len(vars_) != 1 or len(varel) != 1 or not remap \
            or not any(v['m_name'] == 'rolemask' for v in vars_[0]['data']['ValueVariables']) or a.with_class('olr-tip-best-role'):
        print('SKIP: hover card attribute table is not the layout this was written for'); return ', '.join(done) or None
    # In Possession roles
    if not any(v['m_name'] == 'InPossession' for v in vars_[0]['data']['ValueVariables']):
        vars_[0]['data']['ValueVariables'].append({'m_name': 'InPossession', 'm_scopeValue': {'m_serializedData': 'Bool|1|'}})
        varel[0]['data']['m_Properties'][0]['value'] += ',{InPossession}{Bool|1|}'
    # the hidden role table, inside a remapper that points it at the player's best position
    el = copy.deepcopy(remap_src.refs[remap[0]]); sd = copy.deepcopy(remap_src.sd(el))
    w, srid, uid = a.rid(), a.rid(), a.uid(1720008001)
    el['rid'] = w; el['data'].update({'m_Id': uid, 'm_Parent': {'rid': content[0]}, 'm_Children': [], 'm_SerializedData': {'rid': srid},
                                      'm_RuleIndex': -1, 'm_Classes': ['olr-tip-best-role']})
    sd['rid'] = srid; sd['data']['uxmlAssetId'] = uid; sd['data']['name'] = 'OlrTipBestRole'
    def m(frm, to): return {'m_serialisedType': 0, 'from': frm, 'to': {'m_path': to}, 'type': {'id': 0}}
    sd['data']['Mappings'] = [m('human', 'game.GameCurrentManager'), m('report', 'Person.PlayerReportForContextTeam'),
                              m('team', 'game.GameCurrentManager.team'), m('positionmask', 'Person.BestPositionMask'),
                              m('selectedPositionMask', 'Person.BestPositionMask')]
    a.R.extend([el, sd]); a.refs[w] = el; a.refs[srid] = sd
    tb = a.clone(st, table[0], w, 1720008011, classes=['olr-tip-best-role-table'])
    tsd = a.sd(a.refs[tb])['data']
    tsd.update({'name': 'OlrTipBestRoleTable', 'SelectionMode': 1, 'DefaultSelectFirstElement': 1, 'ClearSelectionOnListChange': 1,
                'ClearSelectionOnListChange_UxmlAttributeFlags': 1, 'PersistSelection': 0})
    tsd['SelectedItemsBinding']['m_path'] = 'rolemask'
    el['data']['m_Children'].append({'rid': tb})
    a.refs[content[0]]['data']['m_Children'].insert(0, {'rid': w})
    a.save(); done.append('best-role highlights')
    return ', '.join(done)


def _remapper(t, src, parent, uid, maps, cls, name):
    """a BindingRemapper (copied from src, a tree that has one) under parent, mapping {from: to path}; returns its rid"""
    import copy
    rm = next(rid for rid, r in src.refs.items() if (r.get('data') or {}).get('m_FullTypeName') == 'SI.Bindable.BindingRemapper')
    el = copy.deepcopy(src.refs[rm]); sd = copy.deepcopy(src.sd(el))
    w, srid, u = t.rid(), t.rid(), t.uid(uid)
    el['rid'] = w; el['data'].update({'m_Id': u, 'm_Parent': {'rid': parent}, 'm_Children': [], 'm_SerializedData': {'rid': srid},
                                      'm_RuleIndex': -1, 'm_Classes': [cls]})
    sd['rid'] = srid; sd['data']['uxmlAssetId'] = u; sd['data']['name'] = name
    sd['data']['Mappings'] = [{'m_serialisedType': 0, 'from': f, 'to': {'m_path': p}, 'type': {'id': 0}} for f, p in maps.items()]
    t.R.extend([el, sd]); t.refs[w] = el; t.refs[srid] = sd
    t.refs[parent]['data']['m_Children'].append({'rid': w})
    return w


def _static_label(t, dash_tree, dash_rid, parent, uid, text, cls):
    """a text element showing fixed text, built like FM's own dash placeholder in the profile header (format function
    aeb3536b, the string as its only argument)"""
    from engine import arg, vs, STR_T, TL_T
    rid = t.clone(dash_tree, dash_rid, parent, uid, classes=[cls]); d = t.sd(t.refs[rid])['data']
    d['TextBinding']['m_visualFunction']['m_inputs']['m_variable']['m_argumentBytes'] = list(
        b'\x02' + arg(STR_T, b'\x01' + vs(text.encode())) + arg(TL_T, b'\x00'))
    d['DebugDisplay'] = text; d['name'] = ''
    t.refs[parent]['data']['m_Children'].append({'rid': rid})
    return rid


# The profile's main panel as Nathan's old profile had it: positions | attributes | the player's state (average rating,
# morale, happiness, fitness, sharpness) over the attribute radar | tactical effectiveness, traits and bans.
PROFILE_STATE = [('Morale', 'olr-pf-morale'), ('Overall Happiness', 'olr-pf-happiness'),
                 ('Fitness', 'olr-pf-fitness'), ('Sharpness', 'olr-pf-sharpness')]
# FM's scouting-report block: its own "Tactical Effectiveness" title, the tactic dropdown and the player's best positions
# (In / Out of Possession role, effectiveness bar), which is what Nathan's old profile showed. The team 4x4 tile used first
# (13 Dec) showed the team's tactic breakdown and overflowed the column.
TE_TEMPLATE = ('ScoutedTacticalEffectiveness', '476255563abca4e4abcaa1c3ea9e4c4d')


@patch(GAMEWORLD, 'Player profile: main panel laid out like Nathan\'s old profile')
def profile_body(ctx):
    """FM's wide attributes block (PlayerAttributesLargeBlock, the Overview's 20x6 tile) holds six parts side by side: role
    selector, divider, attribute table, divider, an Info column (height, reputation, personality, traits, bans) and the
    attribute radar. Its container (ExpandableContentElement) sizes those six slots from its own settings, so the slots stay
    six: the Info column's slot becomes the player's state column (average rating; morale, overall happiness, fitness and
    sharpness as four small cards; the radar under them) and the radar's slot becomes a side column (FM's Tactical
    Effectiveness tile, then the traits and bans the Info column held). Height moves into the attribute table (see
    profile_height_row); personality and reputation are in the header. Every value is FM's own: the cards copy the icon and
    text elements of FM's morale, happiness, fitness and sharpness cells, pointed at the player."""
    t = ctx.tree('PlayerAttributesLargeBlock')
    if not t or t.with_class('olr-pf-state'): print('SKIP: profile block missing or already done'); return None
    g = ctx.other(GLOBAL); from engine import Tree
    need = ['PlayerMoraleCell', 'PlayerFitnessCell', 'PlayerSharpnessCell', 'PlayerHappinessTile_2x2_Content', 'PlayerFitnessTile_2x2',
            'PlayerSeasonStatsTile_4x2']
    if any(n not in ctx.objs for n in need) or 'data_display-average_rating-default-default' not in g or 'report-player-banner-max' not in g:
        print('SKIP: profile body: source templates missing'); return None
    box = [rid for rid, r in t.refs.items() if (r.get('data') or {}).get('m_FullTypeName') == 'SI.Bindable.ExpandableContentElement']
    if len(box) != 1: print('SKIP: profile body: container not found'); return None
    box = box[0]; kids = t.children(box)
    def alias(r): return t.refs[r]['data'].get('m_TemplateAlias')
    def nm(r): return (t.sd(t.refs[r]) or {}).get('data', {}).get('name')
    sett = t.sd(t.refs[box])['data']['Settings']['m_settings']
    if len(kids) != 6 or alias(kids[0]) != 'role_selector-large' or nm(kids[4]) != 'InfoBlockFrame' or nm(kids[5]) != 'AttributeSpiderChartExpanded' \
            or len(sett) != 6:
        print('SKIP: profile body is not the layout this was written for'); return None
    info, spider_slot = kids[4], kids[5]
    traits = [k for k in t.children(info) if alias(k) == 'PlayerTraitsFrameList']
    bans = [k for k in t.children(info) if alias(k) == 'PlayerReportBansBlock']
    hdiv = [k for k in t.children(info) if alias(k) == 'layout-divider-solid-horizontal']
    radar = [k for k in t.children(spider_slot) if alias(k) == 'PlayerAttributesSpiderChart']
    if len(traits) != 1 or len(bans) != 1 or not hdiv or len(radar) != 1: print('SKIP: profile body: info parts not found'); return None
    gb = Tree(g['report-player-banner-max']); dash = gb.named('DashedString')
    if len(dash) != 1: print('SKIP: profile body: label source not found'); return None
    src = {n: ctx.tree(n) for n in need}; avg = Tree(g['data_display-average_rating-default-default'])
    remap_src = src['PlayerSeasonStatsTile_4x2']
    def first(tr, typ, pick=lambda d: True):
        return [rid for rid, r in tr.refs.items() if (r.get('data') or {}).get('m_FullTypeName') == typ and tr.sd(r) and pick(tr.sd(r)['data'])]
    morale_icon = first(src['PlayerMoraleCell'], 'SI.Bindable.SIImage'); morale_txt = first(src['PlayerMoraleCell'], 'SI.Bindable.SIText')
    hap_icon = first(src['PlayerHappinessTile_2x2_Content'], 'SI.Bindable.SIImage')
    hap_txt = first(src['PlayerHappinessTile_2x2_Content'], 'SI.Bindable.SIText',
                    lambda d: d['TextBinding']['m_visualFunction']['m_target']['m_guid'] == 'e281793f1cc6505468b78ca3cc9222da')
    fit_icon = first(src['PlayerFitnessCell'], 'SI.Bindable.SIImage')
    fit_txt = first(src['PlayerFitnessTile_2x2'], 'SI.Bindable.SIText', lambda d: d['TextBinding']['m_direct']['Path']['m_path'] == 'Player.ConditionString')
    shp_icon = first(src['PlayerSharpnessCell'], 'SI.Bindable.SIImage'); shp_txt = first(src['PlayerFitnessCell'], 'SI.Bindable.SIText')
    avg_root = [rid for rid, r in avg.refs.items() if (avg.sd(r) or {}).get('data', {}).get('name') == 'Expect']
    parts = [morale_icon, morale_txt, hap_icon, hap_txt, fit_icon, fit_txt, shp_icon, shp_txt, avg_root]
    if any(len(p) != 1 for p in parts): print('SKIP: profile body: state cells not as expected', [len(p) for p in parts]); return None

    if len(hdiv) < 2: print('SKIP: profile body: dividers not found'); return None

    # the state column
    col, _ = t.add_ve(box, ['olr-pf-state'], 'OlrProfileState', 1740000001)
    row, _ = t.add_ve(col, ['olr-pf-avg'], 'OlrAvgRating', 1740000003); t.refs[col]['data']['m_Children'].append({'rid': row})
    _static_label(t, gb, dash[0], row, 1740000005, 'Avg Rating', 'olr-pf-label')
    rm = _remapper(t, remap_src, row, 1740000007, {'binding': 'Person.AverageRating'}, 'olr-pf-avg-value', 'OlrAvgRatingValue')
    t.refs[rm]['data']['m_Children'].append({'rid': t.clone(avg, avg_root[0], rm, 1740000011)})
    grid, _ = t.add_ve(col, ['olr-pf-grid'], 'OlrStateCards', 1740000101); t.refs[col]['data']['m_Children'].append({'rid': grid})
    cards = {'olr-pf-morale': (src['PlayerMoraleCell'], morale_icon[0], src['PlayerMoraleCell'], morale_txt[0], {'binding': 'Person'}),
             'olr-pf-happiness': (src['PlayerHappinessTile_2x2_Content'], hap_icon[0], src['PlayerHappinessTile_2x2_Content'], hap_txt[0], {'player': 'Person'}),
             'olr-pf-fitness': (src['PlayerFitnessCell'], fit_icon[0], src['PlayerFitnessTile_2x2'], fit_txt[0], {'binding': 'Person', 'player': 'Person'}),
             'olr-pf-sharpness': (src['PlayerSharpnessCell'], shp_icon[0], src['PlayerFitnessCell'], shp_txt[0], {'binding': 'Person'})}
    for i, (lab, cls) in enumerate(PROFILE_STATE):
        u = 1740000201 + i * 100
        card, _ = t.add_ve(grid, ['olr-pf-card', cls], '', u); t.refs[grid]['data']['m_Children'].append({'rid': card})
        _static_label(t, gb, dash[0], card, u + 2, lab, 'olr-pf-label')
        it, ir, tt_, tr_, maps = cards[cls]
        rm = _remapper(t, remap_src, card, u + 4, maps, 'olr-pf-card-value', '')
        t.refs[rm]['data']['m_Children'].append({'rid': t.clone(it, ir, rm, u + 6, classes=['olr-pf-icon'])})
        t.refs[rm]['data']['m_Children'].append({'rid': t.clone(tt_, tr_, rm, u + 8, classes=['olr-pf-value'])})
    # the radar moves under the cards
    t.refs[spider_slot]['data']['m_Children'] = [k for k in t.refs[spider_slot]['data']['m_Children'] if k['rid'] != radar[0]]
    t.refs[radar[0]]['data']['m_Parent'] = {'rid': col}; t.refs[radar[0]]['data']['m_Classes'] = ['flex-grow-class', 'olr-pf-radar']
    t.refs[col]['data']['m_Children'].append({'rid': radar[0]})

    # the side column: Tactical Effectiveness (FM's scouted block, with its own title), traits, bans
    side, _ = t.add_ve(box, ['olr-pf-side'], 'OlrProfileSide', 1740001001)
    te = t.clone(t, bans[0], side, 1740001005, classes=['olr-pf-te'])
    t.refs[te]['data']['m_TemplateAlias'] = TE_TEMPLATE[0]; t.sd(t.refs[te])['data']['name'] = 'OlrTacticalEffectiveness'
    # The instance's properties record names its template too (templateId). Left as the bans block's id, the game drew Bans
    # in this slot (seen in game 13 Dec), so both must be set.
    t.sd(t.refs[te])['data']['templateId'] = TE_TEMPLATE[0]
    if not any(u['alias'] == TE_TEMPLATE[0] for u in t.tt['m_Usings']):
        t.tt['m_Usings'].append({'alias': TE_TEMPLATE[0], 'path': TE_TEMPLATE[1], 'asset': {'m_FileID': 0, 'm_PathID': 0}})
        t.tt['m_Usings'].sort(key=lambda u: u['alias'])
    t.refs[side]['data']['m_Children'].append({'rid': te})
    for k, cls in ((hdiv[-2], 'olr-pf-divider'), (traits[0], 'olr-pf-traits'), (hdiv[-1], 'olr-pf-divider'), (bans[0], 'olr-pf-bans')):
        t.refs[info]['data']['m_Children'] = [c for c in t.refs[info]['data']['m_Children'] if c['rid'] != k]
        t.refs[k]['data']['m_Parent'] = {'rid': side}; t.add_class(k, cls)
        t.refs[side]['data']['m_Children'].append({'rid': k})

    # slots 4 and 5 become the two new columns; the old Info column and radar holder (now empty of what moved) go
    t.refs[box]['data']['m_Children'][4] = {'rid': col}; t.refs[box]['data']['m_Children'][5] = {'rid': side}
    sett[4].update({'PredefinedSize': 360.0, 'Margin': 0.0, 'Priority': 1, 'UsePredefinedOnly': 1})
    sett[5].update({'PredefinedSize': 420.0, 'Margin': 24.0, 'Priority': 0, 'UsePredefinedOnly': 1})
    dropped = _drop(t, _subtree(t, info) + _subtree(t, spider_slot))
    t.save()
    return 'state column (avg rating + %d cards + radar), side column (tactical effectiveness, traits, bans)%s' % (
        len(PROFILE_STATE), '' if dropped else ', old Info column left detached')


@patch(GLOBAL, 'Player profile: height under the physical attributes')
def profile_height_row(ctx):
    """Nathan's old profile listed the player's height under the physical attributes, before the feet. The outfield table
    (AttributesTableTemplate) gets a Height row built from its own Goalkeeper Rating row, labelled with FM's own "Height"
    text and showing FM's own height format (both copied from the Info column the profile no longer shows)."""
    t = ctx.tree('AttributesTableTemplate'); gw = ctx.other(GAMEWORLD)
    if not t or 'PlayerAttributesLargeBlock' not in gw or t.with_class('olr-pf-height'): print('SKIP: height row'); return None
    from engine import Tree
    lb = Tree(gw['PlayerAttributesLargeBlock'])
    h_lab, h_val = lb.named('PersonHeightTitleText'), lb.named('PersonHeightText')
    outf = t.named('Outfielder')
    gkr = [rid for rid, r in t.refs.items() if t.sd(r) and (r['data'].get('m_FullTypeName') == 'SI.Bindable.SIVisible')
           and (t.sd(r)['data'].get('Binding') or {}).get('m_direct', {}).get('Path', {}).get('m_path') == 'Person.GoalkeepingRating']
    if len(h_lab) != 1 or len(h_val) != 1 or len(outf) != 1 or len(gkr) != 1: print('SKIP: height row: parts not found'); return None
    phys_col = t.refs[gkr[0]]['data']['m_Parent']['rid']
    rows = [rid for rid in _subtree(t, gkr[0]) if t.sd(t.refs[rid]) and t.sd(t.refs[rid])['data'].get('name') == 'AttributeRow-Unpacked']
    if len(rows) != 1: print('SKIP: height row: goalkeeper rating row not found'); return None
    row = t.clone(t, rows[0], phys_col, 1740002001, classes=['align-self-stretch', 'height-28', 'olr-pf-height'])
    texts = [rid for rid in _subtree(t, row) if t.refs[rid]['data'].get('m_FullTypeName') == 'SI.Bindable.SIText']
    if len(texts) != 2: print('SKIP: height row: texts', len(texts)); return None
    for rid, srcrid in zip(texts, (h_lab[0], h_val[0])):
        d = t.sd(t.refs[rid])['data']; s = lb.sd(lb.refs[srcrid])['data']['TextBinding']
        d['TextBinding']['m_visualFunction']['m_target']['m_guid'] = s['m_visualFunction']['m_target']['m_guid']
        d['TextBinding']['m_visualFunction']['m_inputs']['m_variable']['m_argumentBytes'] = list(s['m_visualFunction']['m_inputs']['m_variable']['m_argumentBytes'])
        d['DebugDisplay'] = lb.sd(lb.refs[srcrid])['data'].get('DebugDisplay', ''); d['name'] = ''
    kids = t.refs[phys_col]['data']['m_Children']
    kids.insert(kids.index({'rid': gkr[0]}), {'rid': row})   # under the physical list, before Goalkeeping and the feet
    t.save()
    return 'Height row'


@patch(GLOBAL, 'Player profile: attribute columns boxed')
def profile_attr_columns(ctx):
    """Nathan 15 Dec 22:59: "box off the attributes properly - and on the player overview". The profile's attribute table
    (AttributesTableTemplate: #Outfielder and #Goalkeeper, three columns each: Technical with Set Pieces, Mental, Physical
    with height, goalkeeping and feet) had its columns loose in one panel. Each column gets Look's olr-attr-col (cards.uss:
    inset panel, 1 px line, 5 px corners, 2/6 padding, as the hover card's) and is stretched so the three boxes share one
    height. FM's gap between the columns stays between the boxes."""
    t = ctx.tree('AttributesTableTemplate')
    if not t or t.with_class('olr-attr-col'): print('SKIP: profile attribute columns: template not found'); return None
    sides = t.named('Outfielder') + t.named('Goalkeeper')
    sides = [s for s in sides if t.refs[s]['data'].get('m_FullTypeName') == 'UnityEngine.UIElements.VisualElement'
             and any(c.startswith('frames-player-attributes') for c in t.refs[s]['data'].get('m_Classes') or [])]
    cols = [c for s in sides for c in t.children(s)]
    if len(sides) != 2 or len(cols) != 6 or any('flex-basis-0' not in (t.refs[c]['data'].get('m_Classes') or []) for c in cols):
        print('SKIP: profile attribute columns: not the layout this was written for', len(sides), len(cols)); return None
    for c in cols:
        t.add_class(c, 'align-self-stretch'); t.add_class(c, 'olr-attr-col')
    t.save()
    return '6 columns boxed'


@patch(GAMEWORLD, 'Line-up slots: "None Selected" stands out')
def none_selected_slots(ctx):
    """Nathan 15 Dec 23:25: "It should be clearer when a position is 'None selected'". A line-up slot with no player
    (PlayerCell, and PlayerCellInMatch in match) shows FM's "None Selected" text (the invalid side of #playerValidSwitch)
    in the same plain grey as a name. The text is tagged olr-none-sel; screens.uss marks it as a warning chip."""
    n = 0; seen = []
    for name in ('PlayerCell', 'PlayerCellInMatch'):
        t = ctx.tree(name)
        if not t: continue
        sw = t.named('playerValidSwitch')
        txt = [k for k in (t.children(sw[0]) if len(sw) == 1 else [])
               if t.refs[k]['data'].get('m_FullTypeName') == 'SI.Bindable.SIText'
               and (t.sd(t.refs[k]) or {}).get('data', {}).get('DebugDisplay') == 'None Selected']
        if len(txt) != 1: print(f'SKIP: {name} "None Selected" text not found'); continue
        n += t.add_class(txt[0], 'olr-none-sel'); t.save(); seen.append(name)
    return f'{n} texts tagged in ' + ', '.join(seen) if n else None


# The profile header as Nathan's old profile had it: three cards. The player (name, positions, nationality, caps, value,
# contract, Actions); the player's club with reputation, personality, media description and agreed playing time; and the coach's
# verdict with current and potential ability.
HEADER_FACTS = [('Reputation', None), ('Personality', 'person.Personality'),
                ('Media Description', 'person.MediaDescription'), ('Playing Time', 'person.FullContract.AgreedPlayingTime.DisplayValue')]


@patch(GLOBAL, 'Player profile header: three cards, as Nathan\'s old profile')
def profile_header_facts(ctx):
    """FM's wide profile header (report-player-banner-max) is one row: name block, status flags and Actions, then club,
    nation, value and contract, and the scout's ability stars, split by dividers. It is regrouped into three cards
    (styles/profile.uss): the player (name block, nation and caps, value and contract, Actions), the club card (FM's club
    section with four facts under it, label and value per line) and the report card (the coach's one-line verdict,
    Player.ClubCoachReport.ScoutedGradeInfo.GradeString, over FM's ability stars). The dividers go. Values are FM's own
    text properties; reputation uses the text function FM's own profile Info column uses."""
    t = ctx.tree('report-player-banner-max'); gw = ctx.other(GAMEWORLD)
    if not t or 'PlayerAttributesLargeBlock' not in gw: print('SKIP: report-player-banner-max not found'); return None
    from engine import Tree
    lb = Tree(gw['PlayerAttributesLargeBlock']); rep = lb.named('PlayerReputationText')
    root, dash = t.named('report-player-banner-max'), t.named('DashedString')
    names = [rid for rid, r in t.refs.items() if t.sd(r) and (t.sd(r)['data'].get('TextBinding') or {}).get('m_direct', {}).get('Path', {}).get('m_path') == 'person.Name']
    if len(root) != 1 or len(dash) != 1 or len(names) != 1 or len(rep) != 1 or t.with_class('olr-hdr-card'):
        print('SKIP: profile header is not the layout this was written for'); return None
    kids = t.children(root[0])
    if len(kids) != 3: print('SKIP: profile header has', len(kids), 'parts'); return None
    name_blk, actions_blk, right = kids
    rk = t.children(right)
    def alias(r): return t.refs[r]['data'].get('m_TemplateAlias')
    def has_alias(r, a): return any(alias(x) == a for x in _subtree(t, r))
    club = [r for r in rk if has_alias(r, 'PlayerReportHeaderMaxTeamSection')]
    nation = [r for r in rk if has_alias(r, 'nation-cell-medium-bold')]
    money = [r for r in rk if any((t.sd(t.refs[x]) or {}).get('data', {}).get('TextBinding', {}).get('m_direct', {}).get('Path', {}).get('m_path', '')
                                  .lower() == 'person.transfervaluerange.transfervaluerangestring' for x in _subtree(t, r))]
    scout = [r for r in rk if has_alias(r, 'PlayerReportHeaderScoutSection')]
    divs = [r for r in rk if alias(r) == 'layout-divider-solid-vertical']
    if not (len(club) == len(nation) == len(money) == len(scout) == 1) or len(divs) + 4 != len(rk) or not t.named('FrameActions'):
        print('SKIP: profile header right side not as expected'); return None
    def move(r, parent, cls=None):
        old = t.refs[r]['data']['m_Parent']['rid']
        t.refs[old]['data']['m_Children'] = [c for c in t.refs[old]['data']['m_Children'] if c['rid'] != r]
        t.refs[r]['data']['m_Parent'] = {'rid': parent}; t.refs[parent]['data']['m_Children'].append({'rid': r})
        if cls: t.add_class(r, cls)
    def value(parent, uid, path, cls):
        rid = t.clone(t, names[0], parent, uid, classes=[cls]); d = t.sd(t.refs[rid])['data']
        d['TextBinding']['m_direct']['Path']['m_path'] = path; d['DebugDisplay'] = path.split('.')[-1]; d['name'] = ''
        t.refs[parent]['data']['m_Children'].append({'rid': rid}); return rid
    def card(uid, cls, name):
        c, _ = t.add_ve(root[0], ['olr-hdr-card', cls], name, uid); return c
    c1 = card(1730000001, 'olr-hdr-card-player', 'OlrHeaderPlayer')
    c2 = card(1730000003, 'olr-hdr-card-club', 'OlrHeaderClub')
    c3 = card(1730000005, 'olr-hdr-card-report', 'OlrHeaderReport')
    t.refs[root[0]]['data']['m_Children'] = []
    for c in (c1, c2, c3): t.refs[root[0]]['data']['m_Children'].append({'rid': c})
    t.add_class(root[0], 'olr-hdr-root')     # FM fixes the banner at 92px with 16px top padding: profile.uss gives the cards room
    # card 1: name block | nation and caps / value and contract | status flags and Actions
    move(name_blk, c1, 'olr-hdr-name')
    mid, _ = t.add_ve(c1, ['olr-hdr-player-facts'], '', 1730000011); t.refs[c1]['data']['m_Children'].append({'rid': mid})
    move(nation[0], mid, 'olr-hdr-nation'); move(money[0], mid, 'olr-hdr-money')
    t.refs[actions_blk]['data']['m_Parent'] = {'rid': c1}; t.refs[c1]['data']['m_Children'].append({'rid': actions_blk}); t.add_class(actions_blk, 'olr-hdr-actions')
    # card 2: club, then the facts
    move(club[0], c2, 'olr-hdr-club')
    facts, _ = t.add_ve(c2, ['olr-hdr-facts'], 'OlrHeaderFacts', 1730000021); t.refs[c2]['data']['m_Children'].append({'rid': facts})
    for i, (lab, path) in enumerate(HEADER_FACTS):
        u = 1730000101 + i * 10
        line, _ = t.add_ve(facts, ['olr-hdr-line'], '', u); t.refs[facts]['data']['m_Children'].append({'rid': line})
        _static_label(t, t, dash[0], line, u + 1, lab, 'olr-hdr-label')
        if path: value(line, u + 2, path, 'olr-hdr-value')
        else:
            r = t.clone(lb, rep[0], line, u + 2, classes=['olr-hdr-value']); t.sd(t.refs[r])['data']['name'] = ''
            t.refs[line]['data']['m_Children'].append({'rid': r})
    # card 3: the verdict over the ability stars
    value(c3, 1730000201, 'person.ClubCoachReport.ScoutedGradeInfo.GradeString', 'olr-hdr-verdict')
    move(scout[0], c3, 'olr-hdr-scout')
    dropped = _drop(t, [x for d in divs for x in _subtree(t, d)] + [right])
    t.save()
    return 'player, club (%d facts) and report cards%s' % (len(HEADER_FACTS), '' if dropped else ', dividers left detached')


# ---------------------------------------------------------------- command line


@patch(GLOBAL, 'Attributes: numbers coloured by the skin, not FM\'s colour scheme')
def attribute_colours(ctx):
    """Attribute numbers take the skin's eight bands (coaching-rating-*-text-colour in screens.uss) instead of FM's colour
    scheme, and 20s lose their outline. FM's colour setters on the player badge (AttributeBadge) and on the staff badge's
    number mode (AttributeBadgeNonPlayer) get the function FM itself uses for the staff badge's word mode.
    From ctrl27-ultrawide."""
    if 'AttributeBadgeNonPlayer' not in ctx.objs: print('SKIP: no AttributeBadgeNonPlayer'); return None
    staff_fn = None
    for r in ctx.objs['AttributeBadgeNonPlayer'].read_typetree()['references']['RefIds']:
        d = r.get('data') or {}
        if d.get('name') == 'adjectives-container' and isinstance(d.get('BindFunction'), dict):
            b = bytes(d['BindFunction']['m_inputs']['m_variable']['m_argumentBytes'])
            if b'ColourColumn' in b and b'\x01\x08minValue' in b: staff_fn = d['BindFunction']
    if not staff_fn: print('SKIP: staff colour function not found'); return None
    done = []
    for name in ('AttributeBadge', 'AttributeBadgeNonPlayer'):
        o = ctx.objs.get(name)
        if not o: print('SKIP: no', name); continue
        tt = o.read_typetree(); n = 0
        for r in tt['references']['RefIds']:
            bf = (r.get('data') or {}).get('BindFunction')
            if isinstance(bf, dict) and bf['m_target']['m_guid'] != staff_fn['m_target']['m_guid'] \
                    and bytes(bf['m_inputs']['m_variable']['m_argumentBytes']).endswith(b'\x01\x08minValue'):
                fn = _copy.deepcopy(staff_fn)
                # Note: the lookup compares FM's unrounded value (minValue) with whole-number keys, so a value a fraction above a
                # band's top (9.2, shown as 9) takes the next band's colour. Pointing it at propertyValue instead (13 Dec) left
                # every player number uncoloured: in the player badge propertyValue is not a number. Rounding needs code.
                r['data']['BindFunction'] = fn; n += 1
        if n: o.save_typetree(tt); done.append(f'{name} {n}')
    return ', '.join(done) or None


# ---------------------------------------------------------------- form cards (Outlier's own, CTRL-like data display)
FORM_ITEM_LARGE = '6b52fcf9f1296374da163f5158070969'      # PlayerFormBarChartItemLarge (GLOBAL)
FORM_CARD_TILES = ('PlayerFormTile_4x2', 'PlayerFormTile_4x4', 'PlayerFormTile_8x4')
FORM_CARD_WIDTH = {'8x4': 116.0}   # wide tile: cards side by side (date, crests and score, rating)
FORM_ROW_HEIGHT = 20.0            # 4x2 (the player pop-up) and 4x4: a row for each match
FORM_FIXED_HEIGHT_CLASS = 'data_display-graphs-tile_elements-x_y_axis-trend-neutral-tile-2x4-size-small'
TEAM_ICON = ('TeamIcon20px', '768046c88dcfde74f85a0b2c23df54d0')
RATING_CELL = ('SmallPlayerRatingCell', 'ea1fd3f918a96a048b7b079b5550bdaa')


def _use(t, alias, guid):
    if not any(u['alias'] == alias for u in t.tt['m_Usings']):
        t.tt['m_Usings'].append({'alias': alias, 'path': guid, 'asset': {'m_FileID': 0, 'm_PathID': 0}})
        t.tt['m_Usings'].sort(key=lambda u: u['alias'])


def _date_format(t, rid, old, new, new_id=None):
    """swap a date text's format string (FM's own variants, e.g. [%date#1-short_no_year]) in its text function's
    arguments, keeping the argument and string length prefixes right. FM looks the text up by the TranslationID's NUMBER
    (the 4 bytes before the string; the string is only its source text): new_id must be the id FM itself uses for `new`
    (B1, 14 Dec: the string alone changed nothing, the card kept "21/8/2033")."""
    import struct
    from engine import vs
    d = t.sd(t.refs[rid])['data']; v = d['TextBinding']['m_visualFunction']['m_inputs']['m_variable']
    b = bytes(v['m_argumentBytes']); o, n = vs(old.encode()), vs(new.encode())
    if b.count(o) != 1: raise ValueError('date format not found once')
    i, at, out = 1, b.index(o), bytearray(b[:1])
    while i < len(b):
        ln = struct.unpack_from('<I', b, i)[0]; body = b[i + 4:i + 4 + ln]
        if i + 4 <= at < i + 4 + ln:
            j = body.index(o)
            if new_id is not None:
                if body[j - 1] != 1: raise ValueError('translation id not where expected')
                body = body[:j - 5] + struct.pack('<I', new_id) + body[j - 1:]
            body = body.replace(o, n)
        out += struct.pack('<I', len(body)) + body; i += 4 + ln
    v['m_argumentBytes'] = list(out); d['DebugDisplay'] = '00/00'


@patch(GLOBAL, 'Form cards: a match card in FM\'s large form item')
def form_card(ctx):
    """Each of the last five matches as a card (Nathan asked for data shown like CTRL's hover card form tiles, as
    Outlier's own): the match date, both teams' crests either side of the score, and the player's rating chip coloured
    by FM's rating scale. The card is added to FM's large form item (PlayerFormBarChartItemLarge) beside its bar and only
    shows inside the form tiles that the GAMEWORLD patch points at this item (classes olr-fc-list and olr-fr-list, cards.uss).
    Everywhere else (Form block, loan reports) the item keeps its bar. The parts are FM's own: date, score and rating come from
    the form tooltip, the crests are FM's TeamIcon20px for the fixture's home and away teams.
    The player pop-up lists the matches as rows (Nathan 22 Dec 01:46: "The form badges are particularly bad"; the drawing he
    approved at 01:53): date | home, crest, score, crest, away | rating. The row is what FM's own layout classes on these
    parts make; the wide tile's rules (.olr-fc-list) turn the same parts into a card, without the teams' short names."""
    from engine import Tree, retarget
    t = ctx.tree('PlayerFormBarChartItemLarge'); gw = ctx.other(GAMEWORLD)
    if not t or 'TeamIcon20px' not in ctx.objs or 'PlayerFormTooltip' not in gw or t.with_class('olr-fc'):
        print('SKIP: form card parts not found'); return None
    tip = Tree(gw['PlayerFormTooltip']); icon = Tree(ctx.objs['TeamIcon20px'])
    def one(tree, n):
        r = tree.named(n); return r[0] if len(r) == 1 else None
    date, score, basic = one(tip, 'Date'), one(tip, 'ResultText'), True
    root = [rid for rid, r in t.refs.items() if (r.get('data') or {}).get('m_FullTypeName', '').endswith('BindingExpect')]
    tips = [rid for rid, r in t.refs.items() if (r.get('data') or {}).get('m_TemplateAlias') == 'PlayerFormTooltip']
    if None in (date, score, basic) or len(root) != 1 or len(tips) != 1 or len(t.children(root[0])) != 2:
        print('SKIP: form item is not the layout this was written for'); return None
    root = root[0]
    for k in t.children(root): t.add_class(k, 'olr-fc-bar')
    card, _ = t.add_ve(root, ['olr-fc', 'row-direction-normal', 'align-items-center', 'min-height-20'], 'OlrFormCard', 1750000001)
    t.refs[root]['data']['m_Children'].insert(0, {'rid': card})
    def add(rid): t.refs[card]['data']['m_Children'].append({'rid': rid}); return rid
    dr = add(t.clone(tip, date, card, 1750000011, classes=['body-sm', 'olr-fc-date', 'width-42px']))
    # Nathan 14 Dec 00:39: "21/8/2033" crammed the card. FM has no standalone short_no_year text; shortest_no_year (FM's
    # DateCell_ShortestNoYear, translation 43440) gives "21/8"
    _date_format(t, dr, '[%date#1]', '[%date#1-shortest_no_year]', 43440)
    teams, _ = t.add_ve(card, ['olr-fc-teams', 'row-direction-normal', 'align-items-center', 'flex-1-0-0'], '', 1750000021); add(teams)
    def short_name(side, uid, classes):
        # FM's own way of showing a team's short name (ActionZonesMapBlock) is the function its score text uses
        rid = t.clone(tip, score, teams, uid, classes=['body-sm', 'olr-fc-name', 'flex-1-0-0', 'content-no-wrap'] + classes)
        d = t.sd(t.refs[rid])['data']; v = d['TextBinding']['m_visualFunction']['m_inputs']['m_variable']
        v['m_argumentBytes'] = list(retarget(bytes(v['m_argumentBytes']), f'playerform.fixture.{side}.AbbreviatedName'))
        d['DebugDisplay'] = side[:3].upper(); d['name'] = ''
        t.refs[teams]['data']['m_Children'].append({'rid': rid})
    def crest(side, uid):
        rm = _remapper(t, icon, teams, uid, {'team': f'playerform.fixture.{side}'}, 'olr-fc-crest', '')
        inst = t.clone(t, tips[0], rm, uid + 4, classes=[])
        t.refs[inst]['data']['m_TemplateAlias'] = TEAM_ICON[0]
        d = t.sd(t.refs[inst])['data']; d['templateId'] = TEAM_ICON[0]; d['name'] = ''
        t.refs[rm]['data']['m_Children'].append({'rid': inst})
    short_name('hometeam', 1750000091, ['content-right-align', 'margin-right-4'])
    crest('hometeam', 1750000031)
    sc = t.clone(tip, score, teams, 1750000041, classes=['olr-fc-score', 'min-width-48', 'content-center-align']); t.refs[teams]['data']['m_Children'].append({'rid': sc})
    crest('awayteam', 1750000051)
    short_name('awayteam', 1750000095, ['margin-left-4'])
    # the rating chip: FM's SmallPlayerRatingCell under a remapper (the tooltip's own ComponentElement carries component
    # records that a plain copy doesn't bring along)
    rm = _remapper(t, icon, card, 1750000061, {'binding': 'playerform.MatchRating'}, 'olr-fc-rating', '')
    t.refs[card]['data']['m_Children'] = [k for k in t.refs[card]['data']['m_Children'] if k['rid'] != rm]
    add(rm)
    chip = t.clone(t, tips[0], rm, 1750000065, classes=[])
    t.refs[chip]['data']['m_TemplateAlias'] = RATING_CELL[0]
    d = t.sd(t.refs[chip])['data']; d['templateId'] = RATING_CELL[0]; d['name'] = ''
    t.refs[rm]['data']['m_Children'].append({'rid': chip})
    add(t.clone(t, tips[0], card, 1750000081, classes=[]))            # the match tooltip, on the card as on the bar
    _use(t, TEAM_ICON[0], TEAM_ICON[1]); _use(t, RATING_CELL[0], RATING_CELL[1])
    t.save()
    return 'card added (date, names, crests and score, rating, tooltip)'


@patch(GAMEWORLD, 'Form cards: form tiles list match cards')
def form_tiles_cards(ctx):
    """The 4x2, 4x4 and 8x4 Form tiles (player pop-up, profile Overview and elsewhere) list FM's large form item, which carries
    the Outlier match card, instead of the small bar item. The wide tile has the cards side by side, each in a fixed slot. The
    other two list the matches as rows, five of 20 units, with FM's faint stripe on every other one. The 2x2 tile is too small
    for either and keeps its bars, and so do the Last 5 Matches table cells (the small item is left alone).
    The 4x2 tile has no height for FM's goals, assists and average rating as well: they go (olr-fc-stats, cards.uss), as every
    row has its rating. "No games played", FM's words in their place for a player without a match, stay."""
    done = []
    for n in FORM_CARD_TILES:
        t = ctx.tree(n)
        if not t: print('SKIP: no', n); continue
        lists = [rid for rid, r in t.refs.items() if (r.get('data') or {}).get('m_FullTypeName', '').endswith('StreamedObjectList')
                 and (t.sd(r) or {}).get('data', {}).get('RowParamName') == 'playerform']
        if len(lists) != 1: print('SKIP: form list not found once in', n); continue
        d = t.sd(t.refs[lists[0]])['data']
        if not isinstance(d.get('RowTemplate'), dict) or 'm_AssetGUID' not in d['RowTemplate']:
            print('SKIP: form list row template not as expected in', n); continue
        size = n.split('_')[-1]; wide = size in FORM_CARD_WIDTH
        parent = t.refs[lists[0]]['data']['m_Parent']['rid']; framed = FORM_FIXED_HEIGHT_CLASS in (t.refs[parent]['data'].get('m_Classes') or [])
        d['RowTemplate']['m_AssetGUID'] = FORM_ITEM_LARGE; d['FixedElementSize'] = FORM_CARD_WIDTH.get(size, FORM_ROW_HEIGHT)
        if wide:
            t.add_class(lists[0], 'olr-fc-list')
            # FM's fixed 56px graph frame around the list would let the taller cards spill over what follows
            if framed: t.add_class(parent, 'olr-fc-frame')
        else:
            # a plain upright list, set as FM's attribute lists are
            d.update({'Direction': 0, 'ScrollViewMode': 0, 'ItemUssClassName': '', 'AlternateRows': 1})
            t.refs[lists[0]]['data']['m_Classes'] = ['virtualised-list--stretched', 'align-self-stretch', 'olr-fr-list']
            if framed:                  # 4x4: every frame up to the tile's content takes the tile's width
                t.refs[parent]['data']['m_Classes'] = ['align-self-stretch', 'margin-bottom-global-gap-regular']
                for r in (parent, lists[0]): t.refs[r]['data']['m_RuleIndex'] = -1       # their height, written into the template
                up = t.refs[parent]['data']['m_Parent']['rid']
                while (t.refs[up]['data'].get('m_Classes') or []) == ['align-items-center']:
                    t.add_class(up, 'align-self-stretch'); up = t.refs[up]['data']['m_Parent']['rid']
            if size == '4x2':
                sw = t.named('HasMatches')
                if len(sw) != 1 or len(t.children(sw[0])) != 2: print('SKIP: form figures not found in', n); continue
                full = t.children(sw[0])[1]          # FM's switch shows and hides its own children: the class goes one level down
                box, _ = t.add_ve(sw[0], [], 'OlrFormStats', 1750000101); t.refs[sw[0]]['data']['m_Children'][1] = {'rid': box}
                t.refs[box]['data']['m_Children'] = [{'rid': full}]; t.refs[full]['data']['m_Parent'] = {'rid': box}; t.add_class(full, 'olr-fc-stats')
        t.save(); done.append(size + (' cards' if wide else ' rows'))
    return ', '.join(done) or None


@patch(GAMEWORLD, 'Hover card: tagged for the one-surface look')
def hover_card_tag(ctx):
    """The player hover card's Tooltip gets class olr-tip so cards.uss can draw its tiles on one surface (no boxes inside
    the card, section titles in the accent colour), as on Nathan's old hover card."""
    t = ctx.tree('PlayerReportPreviewTooltipContent')
    tips = [rid for rid, r in (t.refs.items() if t else []) if (r.get('data') or {}).get('m_FullTypeName', '').endswith('.Tooltip')]
    if len(tips) != 1: print('SKIP: hover card tooltip not found once'); return None
    if not t.add_class(tips[0], 'olr-tip'): return None
    t.save(); return 'tooltip tagged'


@patch(GAMEWORLD, 'Portal overview: league table and player stats boxed, stats on one line')
def portal_league_and_stats(ctx):
    """Portal > Overview, right of the news: the league table and the Player Stats list (Highest Average Rating, Most
    Goals, ...) sat loose inside the larger tile, and each stat took two lines (label over the player) with the value far
    right, so only five of the ten fitted and the middle of every row was empty (Nathan, 13 Dec 15:00). The table's body
    gets olr-portal-box and the stats frame olr-portal-box + olr-portal-stats; screens.uss boxes both (Nathan's 14:55
    rule) and lays each stat out as label | player | value on one line."""
    t = ctx.tree('PortalAdaptiveContentBlock')
    if t is None: print('SKIP: PortalAdaptiveContentBlock not found'); return None
    lt = t.named('LeagueTable')
    if len(lt) != 1: print('SKIP: LeagueTable not found once'); return None
    body = [g for c in t.children(lt[0]) for g in t.children(c)
            if 'padding-left-global-padding-large' in (t.refs[g]['data'].get('m_Classes') or [])]
    btl = t.named('BindingTypesLeft')
    frames = [t.refs[b]['data']['m_Parent']['rid'] for b in btl]
    if len(body) != 1 or len(frames) != 1 or t.sd(t.refs[frames[0]])['data'].get('name') != 'Frame':
        print('SKIP: league table body or player stats frame not found once', len(body), len(frames)); return None
    t.add_class(body[0], 'olr-portal-box')
    t.add_class(frames[0], 'olr-portal-box'); t.add_class(frames[0], 'olr-portal-stats')
    t.save(); return 'league table and player stats tagged'


@patch(GAMEWORLD, 'Portal overview: league table boxed inside its tile, header on one line')
def portal_league_table_box(ctx):
    """Portal > Overview league table (Nathan 15 Dec 20:08, "the table just needs a little tidying/boxing"). The header and
    rows sat loose in the tile's box between the competition drop-down and the legend, and the header was ragged: FM's
    .table-header-height-20px leaves the figure header cells (Pld ... Form) 24 px tall, so their labels sat 2 px below Pos
    and Team and their underline was clipped, leaving a line under Pos and Team only (dumps B23-s17-bn-table, p3-fx). The
    league stage's table wrapper (its only child is the StreamedTable) gets olr-portal-table; screens.uss boxes it in the
    place of FM's bottom padding (the section keeps its height) and gives its header cells the header's 20 px."""
    t = ctx.tree('PortalAdaptiveContentBlock')
    if t is None: print('SKIP: PortalAdaptiveContentBlock not found'); return None
    def cls(r): return (t.refs[r].get('data') or {}).get('m_Classes') or []
    def is_table(r): return (t.refs[r].get('data') or {}).get('m_FullTypeName', '').endswith('.StreamedTable')
    lg = t.named('2_League')
    wrap = [g for l in lg for c in t.children(l) for g in t.children(c)
            if 'padding-bottom-global-padding-regular' in cls(g) and [k for k in t.children(g) if is_table(k)]]
    if len(lg) != 1 or len(wrap) != 1 or len(t.children(wrap[0])) != 1:
        print('SKIP: portal league table wrapper not found once', len(lg), len(wrap)); return None
    t.add_class(wrap[0], 'olr-portal-table')
    t.save(); return 'league table wrapper tagged'


@patch(GAMEWORLD, 'Fixtures & Results: each fixture boxed')
def fixtures_boxed(ctx):
    """Competition > Fixtures & Results: each day's fixtures were loose rows on one big panel with FM's alternate-row
    shading (Nathan, 13 Dec 18:04: "Box off the fixtures"). Each fixture row's #Content gets olr-fx-row (screens.uss draws
    a bordered box with a gap between boxes) and the list stops alternating row shades, which would show around the boxes."""
    rc, rw = ctx.tree('CompetitionFixturesToolBlock_Row_Child'), ctx.tree('CompetitionFixturesToolBlock_Row')
    if not rc or not rw: print('SKIP: fixtures row templates not found'); return None
    content = [r for r in rc.named('Content') if 'row-direction-always-normal' in (rc.refs[r]['data'].get('m_Classes') or [])]
    lists = rw.named('FixturesList')
    if len(content) != 1 or len(lists) != 1: print('SKIP: fixture #Content or FixturesList not found once', len(content), len(lists)); return None
    rc.add_class(content[0], 'olr-fx-row')
    # Nathan 18:25 "Box off the teams on the fixtures": each side's team line (position, name, crest) is boxed too
    sides = [(rc.named('BindingRemapper_HomeTeam'), 'olr-fx-team--home'), (rc.named('BindingRemapper_AwayTeam'), 'olr-fx-team--away')]
    if any(len(r) != 1 for r, _ in sides): print('SKIP: fixture team lines not found once'); return None
    for r, cls in sides: rc.add_class(r[0], 'olr-fx-team'); rc.add_class(r[0], cls)
    # Nathan 20:59 "Find a way of standardising the team boxes": the boxes hugged each name, so every fixture had its own
    # widths. screens.uss now gives every team box one width; inside it the league position sits in a fixed column at the
    # outer edge, the name cell grows, and name + crest are pushed to the inner edge (next to the "v"), so position and
    # crest line up down the list. Tagged here: the position wrapper + label, and the club / nation name cells.
    for (r, _), side, pos_wrap, pos_label in ((sides[0], 'home', 'HomeTeamShowNationAndRank', 'HomeTeamLeaguePosition'),
                                              (sides[1], 'away', 'AwayTeamShowNationAndRank', 'AwayHasLeaguePosition')):
        kids = rc.children(r[0])
        name_of = lambda rid: rc.sd(rc.refs[rid])['data'].get('name', '')
        wraps = [k for k in kids if name_of(k) == pos_wrap]
        cells = [k for k in kids if name_of(k) in ('ClubVisible', 'NationVisible')]
        labels = [l for l in rc.named(pos_label)]
        if len(wraps) != 1 or len(cells) != 2 or len(labels) != 1:
            print('SKIP: fixture team line pieces not found', side, len(wraps), len(cells), len(labels)); return None
        rc.add_class(wraps[0], 'olr-fx-pos'); rc.add_class(labels[0], 'olr-fx-pos-text')
        for c in cells:
            inner = rc.children(c)
            if len(inner) != 1: print('SKIP: fixture team cell not single', side); return None
            rc.add_class(c, 'olr-fx-name'); rc.add_class(inner[0], 'olr-fx-cell'); rc.add_class(inner[0], f'olr-fx-cell--{side}')
    rc.save()
    rw.sd(rw.refs[lists[0]])['data']['AlternateRows'] = 0
    rw.add_class(lists[0], 'olr-fx-list'); rw.save()
    return "fixture rows and team lines tagged (fixed-width team boxes), alternate shading off"


# ---------------------------------------------------------------- club-coloured screen backgrounds

# Club, Recruitment, Nation and national-pool screens and every "site" screen (club / competition / nation sites) draw
# their backdrop through a visual function that RECOLOURS FM's background picture with the club's colour
# (game.BackgroundImage.RecolourBackgroundImage tinted by human.BackgroundColour): on Roda the whole screen sat on a
# yellow diagonal pattern (Nathan 13 Dec 20:36: "Fix the staff screens so that they fit the theme", Responsibilities and
# Club Overview shots). The tint is applied in code, so chrome.uss cannot clear it. Each such #Card-frame is pointed at the
# plain picture every other tool screen uses (game.BackgroundImage.BackgroundImage), which chrome.uss already hides
# behind Outlier's deep slate.
RECOLOURED = {GAMEWORLD: ('ClubScreen', 'RecruitmentScreen', 'NationScreen', 'NationalPoolScreen'),
              GLOBAL: ('FigmaBaseSiteTemplate', 'FigmaBaseSiteMultiGridTemplate')}


def _plain_backdrop(ctx, names):
    done = []
    for name in names:
        t = ctx.tree(name)
        if not t: print(f'SKIP: {name} not found'); continue
        frames = [rid for rid in t.named('Card-frame')
                  if b'RecolourBackgroundImage' in bytes(t.sd(t.refs[rid])['data'].get('Binding', {}).get('m_visualFunction', {})
                                                          .get('m_inputs', {}).get('m_variable', {}).get('m_argumentBytes') or [])]
        if len(frames) != 1: print(f'SKIP: {name}: recoloured #Card-frame not found', len(frames)); continue
        b = t.sd(t.refs[frames[0]])['data']['Binding']
        b['m_kind'] = 1
        b['m_direct'] = {'Path': {'m_path': 'game.BackgroundImage.BackgroundImage'}, 'Nullable': 0}
        b['m_visualFunction'] = {'m_target': {'m_guid': ''}, 'm_inputs': {'m_variable': {'m_argumentBytes': []}},
                                 'm_outputs': {'m_variable': {'m_argumentBytes': []}}}
        t.save(); done.append(name)
    return ', '.join(done) if done else None


# ---------------------------------------------------------------- navigation as tiles

# Nathan 13 Dec 21:57: "Rework the navigation tiles at the top of the screen into this style [the plugin's All tiles /
# Previous / Next buttons: slate fill, thin outline, rounded, padded]. Let the more important items retain their emphasis."
# Main sections (Portal, Squad, ...) get raised tiles with the stronger outline (olr-nav-main on each tab's #MainFrame, the
# row that holds icon, label and arrow); sub-section tabs and their drop-downs get quieter tiles (olr-nav-sub). FM's
# active-tab underline stays inside the tile. Styled in chrome.uss.
@patch(GLOBAL, 'Navigation: main and sub-section tabs as outlined tiles')
def nav_tiles(ctx):
    done = []
    for name in ('navigation-tab-portal-default', 'navigation-tab-portal-clubcolour'):
        t = ctx.tree(name)
        if not t: print(f'SKIP: nav tiles: {name} not found'); continue
        btn = t.with_class('navigation-tab-portal-default-active-false')
        frames = [r for r in t.named('MainFrame')]
        if len(btn) != 1 or len(frames) != 1: print(f'SKIP: nav tiles: {name} layout changed'); continue
        t.add_class(frames[0], 'olr-nav-main'); t.save(); done.append(name)
    t = ctx.tree('SecondaryTabButton')
    if t:
        subs = t.with_class('secondary-navigation-padding-box')
        if len(subs) == 3:
            for r in subs: t.add_class(r, 'olr-nav-sub')
            t.save(); done.append('SecondaryTabButton 3')
        else: print('SKIP: nav tiles: secondary tab buttons not found', len(subs))
    else: print('SKIP: nav tiles: SecondaryTabButton not found')
    return ', '.join(done) or None


# ---------------------------------------------------------------- report headers: club colour kept, muted
# The report and site headers (player, staff, team, club, nation, news) are toned like the hover card banner, not slated:
# menus.report_headers_toned (Nathan 15 Dec 22:40, A1215-L29).


# ---------------------------------------------------------------- in-game backdrop (club colour as an accent)

# Nathan 13 Dec 21:08: "some sort of background is needed or else it's lifeless ... a better solution than the yellow that
# fits the professional theme"; 21:09: club colours not removed ENTIRELY, just not overwhelming. Every screen frame
# (#Card-frame, an SIImage that draws FM's club picture) gets Outlier's backdrop as its FIRST child, absolutely placed
# behind the screen's content: an opaque slate wash (assets/olr-bd-wash.png; 21:50 one look on every screen), plus a fine data grid at full resolution in eight tiles (olr-grid-RC.png,
# tools_backdrop.py). screens.uss sizes it. 9 elements per screen frame.
BACKDROP_FRAMES = {GAMEWORLD: ('ClubScreen', 'RecruitmentScreen', 'NationScreen', 'NationalPoolScreen', 'ContractNegotiationToolTemplate'),
                   GLOBAL: ('FigmaBaseToolTemplate', 'FigmaBaseToolTabbedTemplate', 'FigmaBaseToolMultiGridTemplate',
                            'FigmaBaseToolHeaderTemplate', 'FigmaBaseToolTabbedHeaderTemplate', 'FigmaBaseToolMultiGridHeaderTemplate',
                            'FigmaBaseReportTabbedTemplate', 'FigmaBaseSiteTemplate', 'FigmaBaseSiteMultiGridTemplate',
                            'FigmaFullscreenBlockTemplate')}


def _frame_backdrop(ctx, names):
    done = []
    for name in names:
        t = ctx.tree(name)
        if not t: print(f'SKIP: backdrop: {name} not found'); continue
        if t.with_class('olr-bd'): continue
        frames = [rid for rid in t.named('Card-frame') if t.refs[rid]['data'].get('m_FullTypeName', '').endswith('SIImage')]
        if len(frames) != 1: print(f'SKIP: backdrop: {name}: #Card-frame not found once', len(frames)); continue
        f = frames[0]
        box, _ = t.add_ve(f, ['olr-bd'], '', 1763000001)
        t.refs[f]['data']['m_Children'].insert(0, {'rid': box})
        for r in range(2):
            for c in range(4):
                tile, _ = t.add_ve(box, ['olr-bd-tile', f'olr-grid-{r}{c}'], '', 1763000003 + r * 8 + c * 2)
                t.refs[box]['data']['m_Children'].append({'rid': tile})
        t.save(); done.append(name)
    return ', '.join(done) if done else None


@patch(GAMEWORLD, 'In-game backdrop: slate wash and data grid, club colour as a faint glow (game-world screens)')
def frame_backdrop_gameworld(ctx):
    return _frame_backdrop(ctx, BACKDROP_FRAMES[GAMEWORLD])


@patch(GLOBAL, 'In-game backdrop: slate wash and data grid, club colour as a faint glow (tool, report and site screens)')
def frame_backdrop_global(ctx):
    return _frame_backdrop(ctx, BACKDROP_FRAMES[GLOBAL])


@patch(GAMEWORLD, 'Club, Recruitment and Nation screens: no club-coloured backdrop')
def plain_backdrop_gameworld(ctx):
    return _plain_backdrop(ctx, RECOLOURED[GAMEWORLD])


@patch(GLOBAL, 'Site screens (club, competition, nation): no club-coloured backdrop')
def plain_backdrop_global(ctx):
    return _plain_backdrop(ctx, RECOLOURED[GLOBAL])


# ---------------------------------------------------------------- Club > Overview

@patch(GAMEWORLD, 'Club Overview: board vision, finances and club staff as separate cards')
def club_overview_cards(ctx):
    """Nathan 13 Dec 20:36: "The club overview screen can also take on an updated UI". FM's centre block is one bordered
    box holding Board Vision and Finances (left) and Club Staff (right) on plain backgrounds with a thin rule between.
    Outlier lifts the box away and makes each section its own headed card, like the tiles above and below it
    (.olr-co-card, screens.uss). The board feedback summaries (here and on every feedback screen) are restyled in
    screens.uss by their FM names."""
    t = ctx.tree('ClubScreenOverviewBlock')
    if not t: print('SKIP: ClubScreenOverviewBlock not found'); return None
    block = t.with_class('adaptive-content-block-block-recruitment')
    if len(block) != 1: print('SKIP: club overview block not found'); return None
    kids = t.children(block[0])
    if len(kids) != 3: print('SKIP: club overview block children', len(kids)); return None
    switch, divider, staff = kids
    variants = [k for k in t.children(switch) if t.sd(t.refs[k])['data'].get('name') in ('Small', 'Large')]
    if len(variants) != 2: print('SKIP: Small/Large variants not found'); return None
    cards = [staff]
    for v in variants:
        cards += [k for k in t.children(v) if t.sd(t.refs[k])]
    if len(cards) != 5: print('SKIP: club overview sections', len(cards)); return None
    t.add_class(block[0], 'olr-co-block'); t.add_class(divider, 'olr-co-divider')
    for c in cards: t.add_class(c, 'olr-co-card')
    t.save()
    return f'{len(cards)} sections carded'


import menus  # noqa: E402,F401  (loading, main menu and processing screens register their patches)
import matchday  # noqa: E402,F401  (match day screens register their patches)
import rework  # noqa: E402,F401  (Set Pieces, Around The World, Fixture Schedule, Competitions, Youth Setup, Finances)
import negotiation  # noqa: E402,F401  (contract and transfer talks)
import opposition  # noqa: E402,F401  (the next opposition's overview: its two rows of tiles lined up)
import startmenus  # noqa: E402,F401  (the start menu and the new-game screens)
import navigation  # noqa: E402,F401  (FM's pages regrouped; the main pages listed down the left)
import loading  # noqa: E402,F401  (the other loading screens and the passing move; after menus.py)
import transfers  # noqa: E402,F401  (the two tiles beside the transfer history: labels and names whole)
import popup  # noqa: E402,F401  (the player pop-up)
import bubbles  # noqa: E402,F401  (rating and injury risk bubbles in one size: after every patch that copies one)
import hands  # noqa: E402,F401  (no hand cursor over headings that can't be clicked; after the pop-up's own patches)
import pitch  # noqa: E402,F401  (the players on the Tactics pitch)
import feet  # noqa: E402,F401  (each foot as a number out of 20; after the pitch's shoe prints and the pop-up's own patches)
import aspect169  # noqa: E402  (the rebuilt tables rank their columns: squad at both aspects, the rest at 16:9)
patch(TABLE_VIEWS, aspect169.NAME)(aspect169.rank_columns)   # registered here, last: after every table view patch
patch(TABLE_VIEWS, aspect169.WIDTHS_NAME)(aspect169.widths_169)   # and the 16:9 widths after it


def main(argv):
    aspect, argv = _aspect(argv)
    if len(argv) == 3 and argv[0] == 'patch':
        written = run(argv[1], argv[2], aspect=aspect)
        print(f'{len(written)} bundle(s) written')
    elif len(argv) == 2 and argv[0] == 'check':
        res = roundtrip(argv[1])
        if not all(ok for ok, _ in res.values()): sys.exit(1)
    elif argv == ['list']:
        for b, name, _ in PATCHES: print(f'{b}: {name}')
        if not PATCHES: print('no patches')
    else:
        sys.exit(__doc__)


def _aspect(argv):
    """(screen shape, the other arguments): --aspect 16:9 (or --aspect=16:9) may stand anywhere; 21:9 without it"""
    aspect, rest, i = '21:9', [], 0
    while i < len(argv):
        a = argv[i]
        if a == '--aspect':
            if i + 1 == len(argv): sys.exit('--aspect needs a screen shape (21:9 or 16:9)')
            aspect, i = argv[i + 1], i + 2
        elif a.startswith('--aspect='):
            aspect, i = a.split('=', 1)[1], i + 1
        else:
            rest.append(a); i += 1
    return aspect, rest


if __name__ == '__main__':
    main(sys.argv[1:])
