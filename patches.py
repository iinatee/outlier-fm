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

from engine import DATA_COLLECTIONS, GAMEWORLD, GLOBAL, TABLE_VIEWS, TILE_LAYOUTS, PATCHES, patch, run, roundtrip  # noqa: F401  (for patches)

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


@patch(TABLE_VIEWS, 'Tables: column sets for Squad Planner, scout reports, training, loans, in-match tactics, save lists')
def table_fixes(ctx):
    """Columns that were cut short or missing on smaller tables (see docs/CHANGES.md). From ctrl27-ultrawide."""
    V = _Views(ctx); views, col, setview = V.views, V.col, V.setview
    copy = _copy
    SP = 'RecruitmentSquadPlannerTable'
    setview(SP, [col('drag-column-icon-position', frm=SP), col('inf-squad-planner', frm=SP), col('name-playingtime', frm=SP),
        col('age', 60, 60, -1), col('scouted-best-position-and-short-role-and-widget', 180, 160, frm=SP),
        col('ip-star-range-for-squad-planner-season', frm=SP), col('potential-ability-stars', 100, 100, -1),
        col('contract-expiry-date', 100, 100, -1), col('wage', 95, 90, -1), col('transfer-value', 170, 160, frm=SP),
        col('tactical-effectiveness-gauge-for-position-and-tactic', 85, 80, frm=SP), col('remove-column', frm=SP)])
    # (Position, Expires, Wage and Effectiveness are as narrow as their contents allow, so the player's name has room in the
    #  half-width Position view: about 70px more than before.)
    ST = 'SearchResultsTableScoutTransfer'
    setview(ST, [col('inf-recruitment', frm=ST), col('portrait-name', frm=ST), col('age', frm=ST),
        col('scouted-best-position', 90, 80, -1), col('club-player-search', frm='SearchResultsTableContract'),
        col('club-icon-only-small', frm='SearchResultsTableContract'), col('contract-expiry-date', 110, 100, -1),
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
                c['m_columnMetadata']['m_widthOverride'] = 170.0; c['m_columnMetadata']['m_minWidthOverride'] = 170.0
        o.save_typetree(tt); V.changed.append(v)
    return f'{len(set(V.changed))} views' if V.changed else None


@patch(TABLE_VIEWS, 'Tables: Tactics, Squad and Player Search views rebuilt for 21:9')
def table_views_rebuilt(ctx):
    """FM's built-in views on the most-used screens, rebuilt for a 21:9 window: each keeps the columns that belong to its
    screen, every column wide enough for its contents, the player's name (and position) take the spare width, and every
    column is always shown (priority 0). Your own custom views are stored in your save and are unchanged. From ctrl27-ultrawide."""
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
    sel_tail = [('player-instructions', 36, 32), ('name', 170, 140, 1.0), ('positions', 120, 100), ('inf-team', 50, 40),
        ('tactical-effectiveness-gauge', 80, 70), ('condition', 44, 40), ('sharpness', 44, 40), ('fatigue-icon', 50, 44),
        ('morale-icon-only', 46, 40), ('overall-injury-risk', 100, 96), ('form-with-value', 110, 110), ('average-rating', 64, 56),
        ('stats-overall-appearances', 55, 50), ('overall-goals', 44, 40), ('expected-goals', 50, 46), ('overall-assists', 44, 40), ('expected-assists', 50, 46),
        ('match-load', 70, 64), ('stats-last-match-rating', 92, 80)]
    build('TacticTeamSelectionTableViewOverviewSelectionInfo', [('overview-position', 80, 60), ('ip-role', 92, 80), ('oop-role', 92, 80),
        ('tactic-ability', 90, 80)] + sel_tail)
    build('TacticTeamSelectionTableViewPossessionSelectionInfo', [('picked-position', 80, 60), ('picked-role', 92, 80),
        ('role-ability', 90, 80)] + sel_tail)
    # Both (two pitches, In and Out of Possession side by side) leaves the table about 1,200 wide, not the ~1,560 the shared
    # columns need, so names were cut to an initial and every heading shortened. Its own set: both picked positions, ability
    # and fit, readiness (condition, sharpness, fatigue, morale, risk, match load), form and appearances. Goals, xG, natural positions
    # and player instructions are on the single-pitch views.
    build('TacticTeamSelectionTableViewBothSelectionInfo', [('ip-position', 80, 76), ('oop-position', 80, 76),
        ('tactic-ability', 90, 80), ('name', 160, 150, 1.0), ('inf-team', 46, 44), ('tactical-effectiveness-gauge', 80, 70),
        ('condition', 44, 40), ('sharpness', 44, 40), ('fatigue-icon', 44, 40), ('morale-icon-only', 40, 36),
        ('overall-injury-risk', 92, 88), ('form-with-value', 110, 110), ('average-rating', 64, 56),
        ('stats-overall-appearances', 55, 50), ('match-load', 70, 64),
        ('stats-last-match-rating', 92, 80)])
    build('TacticTeamSelectionTableViewOverviewFitness', [('overview-position', 80, 60), ('ip-role', 92, 80), ('oop-role', 92, 80),
        ('name', 200, 150, 2.0), ('positions', 140, 100, 1.0), ('inf-team', 50, 40), ('condition', 44, 40), ('sharpness', 44, 40),
        ('fatigue-icon', 44, 40), ('overall-injury-risk', 96, 80), ('match-load', 84, 70), ('training-load-small', 105, 100),
        ('injury-susceptibility-small', 105, 100), ('injury-time-missed', 110, 90),
        ('stats-games-misssed-in-a-row', 60, 50), ('recurring-injury', 200, 120, 1.0)])
    # ---- Squad screen (First Team table): each view sticks to its subject; name and position grow into the spare width.
    #      Every column is kept (no priorities): the widths add up to less than the table's width in a 21:9 window.
    head = [('position-dropdown', 110, 100), ('inf-team', 50, 47), ('portrait-name', 200, 180, 2.0)]
    # General Info is the one to leave selected: who they are (position, best role, age, ability, potential), whether they're
    # ready (condition, sharpness, morale), how they're doing (rating, apps, goals, xG, assists, xA), whether they're settled (playing time,
    # happiness) and what they cost (wage, expiry, value). The other views go deeper on one subject.
    build('FirstTeamTableGeneralInfo', head + [('position', 120, 110, 1.0), ('assistant-opinion-best-role', 80, 70),
        ('age', 45, 40), ('scout-opinion-current-ability', 85, 85), ('scout-opinion-potential-ability', 85, 85),
        ('condition-icon', 40, 36), ('match-sharpness', 40, 36), ('morale-icon-only', 40, 36), ('average-rating', 70, 60),
        ('stats-overall-appearances', 55, 50), ('goals', 42, 40), ('expected-goals', 50, 46), ('stats-overall-assists', 42, 40),
        ('expected-assists', 50, 46), ('playing-time', 150, 140), ('hierarchy-overall-happiness', 95, 90),
        ('wage', 100, 95), ('contract-expiry-date', 110, 105), ('transfer-value', 140, 135)])
    build('FirstTeamTableSelectionInfo', head + [('position', 150, 130, 1.0), ('condition-icon', 50, 44), ('match-sharpness', 50, 44),
        ('morale-icon-only', 46, 36), ('overall-injury-risk', 100, 90), ('form', 90, 64), ('last-five-matches-rating', 100, 90),
        ('average-rating', 80, 70), ('stats-overall-appearances', 60, 50), ('goals', 50, 44), ('stats-overall-assists', 50, 44),
        ('stats-player-of-the-match', 60, 50), ('stats-minutes', 70, 60), ('playing-time-happiness', 150, 130),
        ('tactical-effectiveness-gauge', 80, 70), ('yellow-cards', 50, 44)])
    build('FirstTeamTableContract', head + [('age', 50, 45), ('position', 140, 120, 1.0), ('playing-time', 170, 150),
        ('contract-status', 130, 110), ('wage', 110, 100), ('contract-expiry-date', 120, 110), ('transfer-value', 150, 140),
        ('min-fee-release-clause', 160, 110), ('yearly-wage-rise-clause', 130, 100), ('contract-offered-wage', 150, 120),
        ('contract-offered-expiry-date', 150, 120)])
    build('FirstTeamTableDevelopment', head + [('age', 50, 45), ('position', 150, 130, 1.0), ('personality', 160, 140),
        ('ability-progress-small', 150, 120), ('scout-opinion-current-ability', 90, 90), ('scout-opinion-potential-ability', 90, 90),
        ('training-rating', 110, 100), ('training-additional-focus', 160, 140), ('recent-training-changes', 110, 90),
        ('training-load-small', 110, 105), ('assistant-opinion-best-role', 110, 100)])
    build('FirstTeamTablePlayingTime', head + [('age', 50, 45), ('position', 150, 130, 1.0), ('playing-time', 170, 150),
        ('actual-playing-time', 170, 150), ('future-playing-time', 170, 150), ('playing-time-happiness', 150, 130),
        ('stats-overall-appearances', 60, 50), ('stats-starting-appearances', 60, 50), ('stats-minutes-per-game', 80, 70),
        ('promises-count', 80, 70), ('form', 90, 64), ('average-rating', 80, 70)])
    build('FirstTeamTableDynamics', head + [('age', 50, 45), ('nation-small', 80, 70), ('personality', 160, 140),
        ('morale', 100, 90), ('hierarchy', 200, 170), ('social-group', 200, 170), ('hierarchy-overall-happiness', 110, 90),
        ('promises-count', 70, 60), ('media-handling', 180, 120, 1.0), ('playing-time-happiness', 150, 130)])
    build('FirstTeamTableTransfer', head + [('age', 50, 45), ('position', 150, 130, 1.0), ('transfer-status', 130, 110),
        ('loan-status', 130, 110), ('asking-price', 110, 100), ('transfer-value', 150, 140), ('wage', 110, 100),
        ('contract-expiry-date', 120, 110), ('contract-transfer-options', 180, 150), ('agent', 180, 150)])
    # ---- Player Search / Player Database results: the full-width alternates (club and nation names, position and role,
    #      recommendation in words) rather than FM's icon-only ones, and the columns each view's title promises.
    sh = [('inf-recruitment', 50, 47), ('portrait-name', 220, 180, 2.0)]
    build('SearchResultsTableOverview', sh + [('nation-small-player-search', 110, 100), ('club-player-search', 170, 120, 1.0),
        ('scouted-best-position-and-role', 160, 140), ('age', 50, 45), ('current-ability-stars', 100, 100), ('potential-ability-stars', 100, 100),
        ('personality', 150, 140), ('tactical-effectiveness-gauge', 100, 80), ('average-rating', 70, 60),
        ('stats-overall-appearances', 55, 50), ('goals', 45, 40), ('stats-overall-assists', 45, 40), ('transfer-value', 150, 140),
        ('context-contract-weekly-wage', 130, 120), ('contract-expiry-date', 120, 110), ('recommendation-short-text', 180, 120),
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
# ultrawide_port.py is his patch_bundles.py with ctrl- classes renamed olr-. Each step there opens its bundle with load()
# and writes it with save(); here both are pointed at the bundle Outlier already has open. Steps Outlier does itself
# (tables, bookmarks, tile rows, attribute colours) run again there and change nothing the second time.
def _ultrawide(ctx, step):
    import io, contextlib
    import ultrawide_port as uw
    uw.SRC, uw.OUT = ctx.src, None
    uw.STAT_PANELS = uw.KEY_FINDINGS_FOLD = False      # the Data Hub plugin draws the pizzas in FM's own charts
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
                 ('PlayerForm', 'PlayerFormTileDescription', 0, 10, 4, 2),
                 ('Happiness', 'PlayerHappinessTileDescription', 4, 10, 4, 2),
                 ('FItness', 'PlayerFitnessTileDescription', 8, 10, 4, 2),
                 ('TacticalEffectiveness', 'PlayerReportTacticalEffectivenessTileDescription', 12, 10, 4, 2),
                 ('PlayerTrainingOverview', 'PlayerTrainingOverviewTileDescription', 16, 10, 4, 2))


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


HEADER_FACTS = [('Personality', 'person.Personality'), ('Best Role', 'person.BestRole'),
                ('Morale', 'person.MoraleString'), ('Influence', 'person.HierarchyInfluenceCategoryString')]


@patch(GLOBAL, 'Player profile header: key facts in the empty middle')
def profile_header_facts(ctx):
    """The wide profile header (report-player-banner-max) leaves a gap between the name block and the Actions button.
    It gets the player's character, as Nathan's old profile header had it: FM's one-line verdict ("Star player who could
    still improve", the coach report's grade line FM's own coach report blocks show, Player.ClubCoachReport.ScoutedGradeInfo.GradeString),
    his media description, and a row of facts (personality, best role, morale,
    dressing-room influence),
    each a small label over its value, taking the free width. Values are FM's own text properties of the player; labels
    use the format function FM's own dash placeholder in this header uses."""
    from engine import arg, vs, STR_T, TL_T
    def text_args(fmt): return b'\x02' + arg(STR_T, b'\x01' + vs(fmt.encode())) + arg(TL_T, b'\x00')   # as FM's own dash
    t = ctx.tree('report-player-banner-max')
    if not t: print('SKIP: report-player-banner-max not found'); return None
    root, name_col, actions, dash = t.named('report-player-banner-max'), t.named('Frame'), t.named('FrameActions'), t.named('DashedString')
    names = [rid for rid, r in t.refs.items() if t.sd(r) and (t.sd(r)['data'].get('TextBinding') or {}).get('m_direct', {}).get('Path', {}).get('m_path') == 'person.Name']
    if len(root) != 1 or len(dash) != 1 or len(names) != 1 or not actions or t.with_class('olr-hdr-facts'):
        print('SKIP: profile header is not the layout this was written for'); return None
    kids = t.children(root[0])
    if len(kids) < 3: print('SKIP: profile header has', len(kids), 'parts'); return None
    def label(parent, uid, text, cls):
        rid = t.clone(t, dash[0], parent, uid, classes=[cls]); d = t.sd(t.refs[rid])['data']
        d['TextBinding']['m_visualFunction']['m_inputs']['m_variable']['m_argumentBytes'] = list(text_args(text))
        d['DebugDisplay'] = text; d['name'] = ''; t.refs[parent]['data']['m_Children'].append({'rid': rid}); return rid
    def value(parent, uid, path, cls):
        rid = t.clone(t, names[0], parent, uid, classes=[cls]); d = t.sd(t.refs[rid])['data']
        d['TextBinding']['m_direct']['Path']['m_path'] = path; d['DebugDisplay'] = path.split('.')[-1]; d['name'] = ''
        t.refs[parent]['data']['m_Children'].append({'rid': rid}); return rid
    box, _ = t.add_ve(root[0], ['olr-hdr-facts'], 'OlrHeaderFacts', 1730000001)
    top, _ = t.add_ve(box, ['olr-hdr-top'], 'OlrHeaderVerdict', 1730000003); t.refs[box]['data']['m_Children'].append({'rid': top})
    value(top, 1730000005, 'person.ClubCoachReport.ScoutedGradeInfo.GradeString', 'olr-hdr-verdict')
    value(top, 1730000011, 'person.MediaDescription', 'olr-hdr-desc')
    row, _ = t.add_ve(box, ['olr-hdr-row'], 'OlrHeaderFactRow', 1730000021); t.refs[box]['data']['m_Children'].append({'rid': row})
    for i, (lab, path) in enumerate(HEADER_FACTS):
        cell, _ = t.add_ve(row, ['olr-hdr-cell'], '', 1730000101 + i * 10); t.refs[row]['data']['m_Children'].append({'rid': cell})
        label(cell, 1730000102 + i * 10, lab, 'olr-hdr-label')
        value(cell, 1730000103 + i * 10, path, 'olr-hdr-value')
    t.refs[root[0]]['data']['m_Children'].insert(1, {'rid': box})     # after the name block, before Actions
    t.save()
    return 'verdict, description + %d facts' % len(HEADER_FACTS)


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
