"""The owner's ctrl27-ultrawide layout patches (patch_bundles.py), carried into Outlier.

Reused from the owner's own add-on (github.com/iinatee/ctrl27-ultrawide), with its class names moved from ctrl- to olr-. Nothing
here comes from CTRL 27. Outlier's patches.py runs these steps on the bundle it has open (load/save are pointed at it),
so this file is not run on its own. Steps written for CTRL 27's own templates (its hover card and form card) find nothing
on FM's files and say SKIP.

Original notes from patch_bundles.py follow.

Patch FM27's interface layout files for the ctrl27-ultrawide add-on.

Usage:  python builder/ultrawide_port.py <folder with the original bundles> <output folder>
Needs:  Python 3.10+ and UnityPy 1.25.4  (pip install -r builder/requirements.txt)
Reads these files from the first folder, as the game and the CTRL 27 skin left them:
        ui-tableviews_assets_all.bundle
        ui-visualtreeassets_assets_gameworldvisualtreeassetpreload.bundle
        ui-visualtreeassets_assets_globalvisualtreeassetpreload.bundle
        ui-tileslayouts_assets_all.bundle
Writes the patched versions to the output folder. Copy them into
  <FM27>\\fm_Data\\StreamingAssets\\aa\\StandaloneWindows64\\  (keep the originals as backups).
Every edit finds its target by name, not by position, so it should survive small game updates;
if something it looks for has gone, it says so (a SKIP line) and skips that edit."""
import UnityPy, copy, os, struct, sys

import engine as _engine  # noqa: F401  (UnityPy save fixes: engine.py)

SRC = OUT = None   # set by patch()
# Outlier with its Data Hub plugin (13 Dec 2026): the plugin draws the pizzas inside FM's own FMSpiderChart, so the
# skin-built stat panels (pizzas and rows) and the Key Findings fold that depended on them are switched off.
STAT_PANELS = True
KEY_FINDINGS_FOLD = True
# every bookmark in the header bar (step 3 of ui_trees); Outlier's 16:9 build keeps FM's own count and its "(+N)" menu
ALL_BOOKMARKS = True
# Squad Planner, Position view: the first XI table's columns (FM's table factory widths, shared out to the table's width).
# 21:9 (1,239 units of columns): thirteen, the name 226 (with player of the match awards too it had 214, a unit short of
# the test save's longest name: 159 after the 55 of portrait and gaps). Outlier's 16:9 build (about 665 units) takes the
# second list: the thirteen would leave the name 122 (about eight letters); these five (590 at the factory's widths)
# leave it 225.
PLANNER_XI_COLUMNS = (
    'portrait-name', 'assistant-opinion-current-ability-in-selected-ip-role',
    'assistant-opinion-current-ability-in-selected-oop-role', 'tactical-effectiveness-role-suitability',
    'tactical-effectiveness-gauge', 'form', 'last-five-matches-rating', 'average-rating', 'stats-overall-appearances',
    'goals', 'expected-goals', 'stats-overall-assists', 'expected-assists')
PLANNER_XI_COLUMNS_NARROW = (
    'portrait-name', 'assistant-opinion-current-ability-in-selected-ip-role',
    'assistant-opinion-current-ability-in-selected-oop-role', 'tactical-effectiveness-gauge', 'average-rating')
PLANNER_XI_NARROW = False

BUNDLES = ('ui-tableviews_assets_all.bundle', 'ui-tileslayouts_assets_all.bundle',
           'ui-visualtreeassets_assets_gameworldvisualtreeassetpreload.bundle',
           'ui-visualtreeassets_assets_globalvisualtreeassetpreload.bundle')

def string_list_arg(items):
    """the bytes of a SI.VisualScripting.StringListVisualArg argument (a list of strings, e.g. a table's column ids), as FM's
    TeamShapeSelectionTableBlock_6x8 passes its columns to init function 07913d3a: 01, the length of the rest, the type name,
    the count, then 01 + each string (lengths and the count as 7-bit varints, .NET BinaryWriter style)"""
    def v7(n):
        out = bytearray()
        while True:
            c = n & 0x7f; n >>= 7; out.append(c | (0x80 if n else 0))
            if not n: return bytes(out)
    name = b'SI.VisualScripting.StringListVisualArg'
    body = v7(len(name)) + name + v7(len(items)) + b''.join(b'\x01' + v7(len(i.encode())) + i.encode() for i in items)
    return b'\x01' + struct.pack('<I', len(body)) + body

def path_vf_arg(path):
    """a visual-function BindingPath argument"""
    tn = b'SI.VisualScripting.GenericVisualArg`1[SI.Bindable.BindingPath]'
    rest = bytes([len(tn)]) + tn + b'\x01' + bytes([len(path)]) + path.encode()
    return len(rest).to_bytes(4, 'little') + rest

def asset_arg(guid):
    """a visual-function asset reference argument"""
    tn = b'SI.VisualScripting.AssetReferenceVisualArg'
    rest = bytes([len(tn)]) + tn + bytes([len(guid)]) + guid.encode() + b'\x01\x00\x01\x00'
    return len(rest).to_bytes(4, 'little') + rest

IS_CLUB_ARG, SELECTED_VIEW_ARG = path_vf_arg('team.IsClub'), path_vf_arg('selectedView')
PLANNER_CLUB_VIEWS, PLANNER_NATION_VIEWS = '5ebcac017967c5848b9292843a4e90ec', '859e3709baabd5d4dbd86cdfac4b1e4e'   # SquadPlanner(International)TableViewCollection

def load(name):
    return UnityPy.load(os.path.join(SRC, name))

def save(env, name):
    open(os.path.join(OUT, name), 'wb').write(env.file.save(packer='lz4'))
    print('wrote', name)

def objects_by_name(env):
    out = {}
    for o in env.objects:
        if o.type.name != 'MonoBehaviour': continue
        try: out[o.peek_name()] = o
        except Exception: pass
    return out

def retarget(b, path):
    """visual-function arguments: change the last BindingPath argument to `path`, keeping any arguments after it"""
    tn = b'>SI.VisualScripting.GenericVisualArg`1[SI.Bindable.BindingPath]'
    i = b.rindex(tn) - 4
    end = i + 4 + int.from_bytes(b[i:i + 4], 'little')
    p = path.encode()
    return b[:i] + (len(tn) + 2 + len(p)).to_bytes(4, 'little') + tn + b'\x01' + bytes([len(p)]) + p + b[end:]

def badge_setter(src):
    """FM's own colour setter for staff attributes (in AttributeBadgeNonPlayer): the element, its text, and its function.
    It reads NonPlayerAttributeDataCollection's ColourColumn (classes coaching-rating-*-text-colour) for `minValue`."""
    env = UnityPy.load(os.path.join(src, 'ui-visualtreeassets_assets_globalvisualtreeassetpreload.bundle'))
    for o in env.objects:
        if o.type.name != 'MonoBehaviour': continue
        try:
            if o.peek_name() != 'AttributeBadgeNonPlayer': continue
        except Exception: continue
        return o
    return None

# ---------------------------------------------------------------- table views (column layouts)
def table_views():
    name = 'ui-tableviews_assets_all.bundle'
    env = load(name); objs = objects_by_name(env)
    views = {}
    for n, o in objs.items():
        try: tt = o.read_typetree()
        except Exception: continue
        if 'm_tableView' in tt: views[n] = (o, tt)
    def col(cid, w=None, mn=None, bp=None, frm=None):
        """a column definition, copied from view `frm` (or the first view that has it), with optional sizes"""
        pool = [frm] if frm else list(views)
        for v in pool:
            for c in views[v][1]['m_tableView']['m_tableConfig']:
                if c['m_columnID'] == cid:
                    c = copy.deepcopy(c); m = c['m_columnMetadata']
                    if w is not None: m['m_widthOverride'] = float(w)
                    if mn is not None: m['m_minWidthOverride'] = float(mn)
                    if bp is not None: m['m_applicableBreakpoints'] = bp
                    return c
        raise KeyError(cid)
    def setview(v, cols):
        if v not in views: print('SKIP: view not found', v); return
        o, tt = views[v]; tt['m_tableView']['m_tableConfig'] = cols; o.save_typetree(tt); print('view', v, [c['m_columnID'] for c in cols])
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
        o.save_typetree(tt); print('view', v, 'Body Language 140px, Performance 165px')
    # Save / Load game lists: the "Last saved" column was too narrow and wrapped the date and time onto two lines.
    for v in ('SaveGameLocalCardTableViewSettings', 'LoadGameLocalCardSimplifiedTableViewSettings', 'LoadGameLocalCardLimitedTableViewSettings',
              'LoadGameBrowseCardTableViewSettings', 'SaveGameBrowseCardTableViewSettings'):
        if v not in views: print('SKIP: view not found', v); continue
        o, tt = views[v]
        for c in tt['m_tableView']['m_tableConfig']:
            if c['m_columnID'] == 'lastsaved':
                c['m_columnMetadata']['m_widthOverride'] = 170.0; c['m_columnMetadata']['m_minWidthOverride'] = 170.0
        o.save_typetree(tt); print('view', v, 'Last saved 170px')
    rebuilt_views(views, col, setview)
    save(env, name)

def rebuilt_views(views, col, setview):
    """FM's built-in views on the screens used most (Tactics, Squad, Player Search), rebuilt for a 21:9 window: each keeps only
    the columns that belong to its screen, every column is wide enough for its contents at that width, and the player's name
    (and position) take whatever is left. FM's own versions crammed up to 28 columns into the Tactics table ("Slightly Hap...",
    "Min...") and cut positions, wages and hierarchy short on the Squad screen. Every column's priority is 0 (always shown): FM
    dropped columns it judged wouldn't fit even with room to spare (Personality on General Info), and these widths are chosen
    to fit a 21:9 window."""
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

# ---------------------------------------------------------------- screen layouts (UXML)
# ---- Data Hub stat bars -------------------------------------------------------------------------------------------------
# FM's data-analysis radars draw every stat as "bigger number, further out", with the league average on the halfway ring, so
# a stat where lower is better (goals conceded, xGA, fouls, opposition passes per defensive action) shrinks towards the centre
# when it's good. Each stat FM hands the radar also carries the league's lowest, average and highest values and a
# lower-is-better flag (MinStatValue, ComparisonStatValue, MaxStatValue, IsNegativeVariableType), so the radars are replaced
# by one row per stat: name (with a down arrow if lower is better), our value, a bar from the league's worst to its best with
# a mark at the league average, and the average. The bar is green when better than average and red when worse, and fills
# towards "best" either way, so a full bar always means good.
def v7(n):
    out = bytearray()
    while True:
        c = n & 0x7f; n >>= 7; out.append(c | (0x80 if n else 0))
        if not n: return bytes(out)
def vs(b): return v7(len(b)) + b
def arg(tn, payload): body = vs(tn) + payload; return struct.pack('<I', len(body)) + body
STR_T = b'SI.VisualScripting.StringVisualArg'
TL_T = b'SI.VisualScripting.StructListVisualArg`1[SI.Bindable.TranslationArg]'
BOOL_T = b'SI.VisualScripting.BooleanVisualArg'
PL_T = b'SI.VisualScripting.StructListVisualArg`1[SI.Bindable.BindingPath]'
ENUM_T = b'SI.VisualScripting.EnumVisualArg`1[SI.VisualScripting.GeneralVisualFunction+ComparisonOperator]'
KEY_T = b'SI.Bindable.BindingKeyVisualArg'
GP_T = b'SI.VisualScripting.GenericVisualArg`1[SI.Bindable.BindingPath]'
def text_args(fmt, paths=()):
    """FM's text format function (aeb3536b): a format string such as "[%fraction#1-1.1]" and the values it takes"""
    return b'\x02' + arg(STR_T, b'\x01' + vs(fmt.encode())) + arg(TL_T, b'\x01' + v7(len(paths)) + b''.join(vs(p.encode()) + b'\x01\x011\x01\x00\x00' for p in paths))
def range_bar_args(inverted, lo, hi, val):
    """BindAndMapRangesToProgressBar: inverted, then [min, max, value] paths"""
    return b'\x02' + arg(BOOL_T, b'\x01' if inverted else b'\x00') + arg(PL_T, v7(3) + b''.join(b'\x01' + vs(p.encode()) for p in (lo, hi, val)))
def compare_args(a, b, op=4):
    """BindFloatToFloatBindingVisible: visible when a <op> b (4 = greater than, as FM's comparison label uses it)"""
    return b'\x04' + arg(ENUM_T, struct.pack('<i', op)) + arg(KEY_T, b'\x00') + arg(GP_T, b'\x01' + vs(a.encode())) + arg(GP_T, b'\x01' + vs(b.encode()))

INT_T = b'SI.VisualScripting.Int32VisualArg'
def int_class_args(path, op, k, cls_a, cls_b, b1=True, b2=False):
    """BindIntComparisonToAOrBUssClass: class A when <path> <op> k, else class B (op 2 = equal)"""
    return (b'\x07' + arg(GP_T, b'\x01' + vs(path.encode())) + arg(ENUM_T, struct.pack('<i', op)) + arg(INT_T, struct.pack('<i', k))
            + arg(STR_T, b'\x01' + vs(cls_a.encode())) + arg(STR_T, b'\x01' + vs(cls_b.encode()))
            + arg(BOOL_T, b'\x01' if b1 else b'\x00') + arg(BOOL_T, b'\x01' if b2 else b'\x00'))

SR_ROW_TEMPLATE = '9a4e42e1e3a4b304f931a09696590da0'     # SpiderGraphTooltip: in FM's files but used nowhere, so it becomes the row

PZ_SPOKES = 8      # FM's data-analysis radars all have eight stats (SpiderChartVertices=8)
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import pizza_uss
PZ_GEOM = pizza_uss.geometry()   # row slot height per pizza = its height / 8 (the stylesheet is built from the same numbers)
POLY_T = 1094267980                    # FM's type id for a polygon observation (as the tiles' own mappings give it)

def stat_bars(objs, Tree):
    need = ('SpiderGraphTooltip', 'SpiderChartColourGradedLabel_14px_Short', 'NewsItemBubbleSpeechWidget', 'SpiderChartComparisonLabel_18px',
            'SquadHierarchySelectionBlock', 'TransferClausesAndOptionsListTooltip', 'HeatMapsMatch_Block')
    if any(n not in objs for n in need): print('SKIP: stat bars, missing', [n for n in need if n not in objs]); return
    src = {n: Tree(objs[n]) for n in need[1:]}
    def one(t, srcname, rid, parent, uid, classes):
        """copy a single element (no children) from another template into t under parent, appended last"""
        s = src[srcname]; el = copy.deepcopy(s.refs[rid]); sd = copy.deepcopy(s.sd(s.refs[rid]))
        erid, srid, u = t.rid(), t.rid(), t.uid(uid)
        el['rid'] = erid; el['data'].update({'m_Id': u, 'm_Parent': {'rid': parent}, 'm_Children': [], 'm_Classes': classes,
                                             'm_SerializedData': {'rid': srid}, 'm_RuleIndex': -1})
        sd['rid'] = srid; sd['data']['uxmlAssetId'] = u
        t.R.extend([el, sd]); t.refs[erid] = el; t.refs[srid] = sd
        t.refs[parent]['data']['m_Children'].append({'rid': erid})
        return erid, sd['data']
    def set_args(binding, b): binding.get('m_visualFunction', binding)['m_inputs']['m_variable']['m_argumentBytes'] = list(b)
    def ve(t, parent, uid, classes, name):
        rid, d = one(t, 'SpiderChartComparisonLabel_18px', 1002, parent, uid, classes); d['name'] = name; return rid
    def text(t, parent, uid, classes, fmt, paths=()):
        rid, d = one(t, 'SpiderChartColourGradedLabel_14px_Short', 1006, parent, uid, classes)
        set_args(d['TextBinding'], text_args(fmt, paths)); d['DebugDisplay'] = fmt; return rid
    def visible_flag(t, parent, uid, path, invert, classes=('olr-sr-layer',)):
        rid, d = one(t, 'NewsItemBubbleSpeechWidget', 1002, parent, uid, list(classes))
        d['Binding']['m_direct']['Path']['m_path'] = path; d['InvertDirectBinding'] = 1 if invert else 0; d['name'] = ''
        return rid
    def visible_greater(t, parent, uid, a, b):
        rid, d = one(t, 'SpiderChartComparisonLabel_18px', 1013, parent, uid, ['olr-sr-layer'])
        set_args(d['Binding'], compare_args(a, b)); d['name'] = ''; return rid
    def bar(t, parent, uid, inverted, value, fill):
        rid, d = one(t, 'SquadHierarchySelectionBlock', 1184, parent, uid, ['olr-sr-bar'])
        set_args(d['BindFunction'], range_bar_args(inverted, 'binding.MinStatValue', 'binding.MaxStatValue', value))
        d['ValueUSSClass'] = fill; d['TrackUSSClass'] = 'olr-sr-track'; d['name'] = ''
        d['ValueUSSClass_UxmlAttributeFlags'] = d['TrackUSSClass_UxmlAttributeFlags'] = 1; return rid
    def index_class(t, parent, uid, k):
        rid, d = one(t, 'HeatMapsMatch_Block', 1035, parent, uid, ['olr-pz-ix'])
        set_args(d['BindFunction'], int_class_args('pzidx', 2, k, 'olr-pz-%d' % k, '')); d['name'] = ''; return rid
    S, C = 'binding.SubjectStatValue', 'binding.ComparisonStatValue'
    def bars(t, box, uid):
        """the fill (green when better than the league average, red when worse) and the average mark, both running from
        the league's worst to its best, so lower-is-better stats are drawn inverted"""
        for k, neg in enumerate((False, True)):
            grp = visible_flag(t, box, uid + k * 100, 'binding.IsNegativeVariableType', not neg)
            good = visible_greater(t, grp, uid + 10 + k * 100, *((C, S) if neg else (S, C)))
            bar(t, good, uid + 20 + k * 100, neg, S, 'olr-sr-fill--good')
            bad = visible_greater(t, grp, uid + 30 + k * 100, *((S, C) if neg else (C, S)))
            bar(t, bad, uid + 40 + k * 100, neg, S, 'olr-sr-fill--bad')
            bar(t, grp, uid + 50 + k * 100, neg, C, 'olr-sr-fill--mark')
    lab = src['SpiderChartColourGradedLabel_14px_Short']; vf_tb = lab.sd(lab.refs[1006])['data']['TextBinding']

    # the row: a table row (name, value, bar, average) for the small tiles, and a pizza spoke for the large ones; the panel
    # it sits in decides which shows
    t = Tree(objs['SpiderGraphTooltip']); root = t.refs[1001]; rsd = t.sd(root)['data']
    for prm in rsd['Parameters']:
        if prm['name'] == 'data': prm['name'] = 'binding'; prm['type']['id'] = 0
    ix = copy.deepcopy(rsd['Parameters'][0]); ix['name'] = 'pzidx'; ix['isOptional'] = 1; rsd['Parameters'].append(ix)
    root['data']['m_Classes'] = ['olr-sr-row']
    name_t, val_t, avg_t = 1002, 1003, 1004
    root['data']['m_Children'] = []
    namebox = ve(t, 1001, 1710090001, ['olr-sr-namebox'], 'CtrlStatName')
    t.refs[name_t]['data']['m_Parent'] = {'rid': namebox}; t.refs[namebox]['data']['m_Children'].append({'rid': name_t})
    t.refs[name_t]['data']['m_Classes'] = ['olr-sr-name']
    t.sd(t.refs[name_t])['data']['TextBinding']['m_direct']['Path']['m_path'] = 'binding.StatNameLabel'
    arrow = visible_flag(t, namebox, 1710090011, 'binding.IsNegativeVariableType', False, ['olr-sr-dirbox'])
    text(t, arrow, 1710090021, ['olr-sr-dir'], '↓')
    for rid, path, cls in ((val_t, S, 'olr-sr-val'), (avg_t, C, 'olr-sr-avg')):
        e = t.refs[rid]; tb = copy.deepcopy(vf_tb); set_args(tb, text_args('[%fraction#1-1.1]', [path]))
        t.sd(e)['data']['TextBinding'] = tb; e['data']['m_Classes'] = [cls]
    root['data']['m_Children'].append({'rid': val_t})
    barbox = ve(t, 1001, 1710090031, ['olr-sr-barbox'], 'CtrlStatBar')
    bars(t, barbox, 1710090041)
    root['data']['m_Children'].append({'rid': avg_t})
    # pizza spoke: eight nested style setters, the one matching this row's position adds olr-pz-<n>, which the stylesheet
    # turns into the spoke's angle
    par = 1001
    for k in range(PZ_SPOKES): par = index_class(t, par, 1710092001 + k * 10, k)
    par = ve(t, par, 1710092091, ['olr-pz-ix'], 'CtrlPizzaSlot')     # a setter puts its class on the element inside it, so
    spoke = ve(t, par, 1710092101, ['olr-pz-spoke'], 'CtrlPizzaSpoke')  # the last one needs something between it and the spoke
    sbar = ve(t, spoke, 1710092111, ['olr-pz-bar'], 'CtrlPizzaBar')
    bars(t, sbar, 1710092121)
    anchor = ve(t, spoke, 1710092401, ['olr-pz-anchor'], 'CtrlPizzaAnchor')
    label = ve(t, anchor, 1710092411, ['olr-pz-label'], 'CtrlPizzaLabel')
    tb = copy.deepcopy(t.sd(t.refs[name_t])['data']['TextBinding'])
    n_rid, n_d = one(t, 'SpiderChartColourGradedLabel_14px_Short', 1006, label, 1710092421, ['olr-pz-name']); n_d['TextBinding'] = tb
    vrow = ve(t, label, 1710092431, ['olr-pz-valrow'], 'CtrlPizzaValue')
    text(t, vrow, 1710092441, ['olr-pz-val'], '[%fraction#1-1.1]', [S])
    text(t, vrow, 1710092451, ['olr-pz-avg'], 'avg [%fraction#1-1.1]', [C])
    pz_arrow = visible_flag(t, vrow, 1710092461, 'binding.IsNegativeVariableType', False, ['olr-sr-dirbox'])
    text(t, pz_arrow, 1710092471, ['olr-sr-dir'], '↓')
    t.save()

    # the panels, in place of the radar: pizzas on the square and the large tiles, rows on the two small sizes. The large
    # one also has Key Findings' team profile (the attacking and defending observations in one pizza, with both written
    # summaries beside it), shown when the tile hands it a second observation (pzB); every other user of it hands none.
    def pz_list(g, parent, uid, kind, path, grp):
        lst, d = one(g, 'TransferClausesAndOptionsListTooltip', 1019, parent, uid, ['olr-pz-list', 'olr-pz-g%d' % grp])
        d['Binding']['m_direct']['Path']['m_path'] = path
        d['RowTemplate']['m_AssetGUID'] = SR_ROW_TEMPLATE; d['RowParamName'] = 'binding'; d['name'] = 'CtrlStatList'
        d['UseRowIndex'] = 1; d['RowIndexName'] = 'pzidx'; d['DynamicElements'] = 0; d['FixedElementSize'] = float(PZ_GEOM[kind]['h'])
        d['OverprovisionPercent'] = 400.0
        for a_ in ('UseRowIndex', 'RowIndexName', 'DynamicElements', 'FixedElementSize', 'OverprovisionPercent'): d[a_ + '_UxmlAttributeFlags'] = 1
        return lst
    def pizza(g, parent, uid, kind, lists, cat=False):
        panel = ve(g, parent, uid, ['olr-pz', 'olr-pz--' + kind], 'CtrlStatPanel')
        rings = ve(g, panel, uid + 10, ['olr-pz-rings'], 'CtrlPizzaRings')
        for k in range(4): ve(g, rings, uid + 20 + k * 10, ['olr-pz-ring', 'olr-pz-ring--%d' % (k + 1)], '')
        if cat: ve(g, rings, uid + 70, ['olr-pz-ring', 'olr-pz-ring--cat'], '')
        for i, path in enumerate(lists): pz_list(g, panel, uid + 100 + i * 10, kind, path, i)
        return panel
    def opt_params(t, rid, names):
        ps = t.sd(t.refs[rid])['data']['Parameters']
        for n in names:
            if any(q['name'] == n for q in ps): continue
            q = copy.deepcopy(ps[-1]); q['name'] = n; q['type']['id'] = POLY_T; q['isOptional'] = 1
            q['defaultValue'] = {'m_kind': 0, 'Path': {'m_path': ''}, 'm_scopeValue': {'m_serializedData': ''}}; ps.append(q)
    def add_maps(t, maps):
        hit = [r for r in t.R if isinstance((r.get('data') or {}).get('Mappings'), list) and
               any(m['from'] == 'polygonobservation' for m in r['data']['Mappings'])]
        if len(hit) != 1: return False
        ms = hit[0]['data']['Mappings']
        for frm, to in maps:
            if not any(m['from'] == frm for m in ms):
                ms.append({'m_serialisedType': 0, 'from': frm, 'to': {'m_path': to}, 'type': {'id': POLY_T}})
        return True
    done = []
    for name, kind in (('SpiderGraph-hero', 'hero'), ('SpiderGraph-large', 'large'), ('SpiderGraph-medium', None), ('SpiderGraph-small', None)):
        if name not in objs: continue
        g = Tree(objs[name])
        sw = [rid for rid, r in g.refs.items() if (r.get('data') or {}).get('m_FullTypeName', '').endswith('BindableSwitchElement')]
        ch = [rid for rid, r in g.refs.items() if (r.get('data') or {}).get('m_FullTypeName', '').endswith('FMSpiderChart')]
        if len(sw) != 1 or len(ch) != 1 or {'rid': ch[0]} not in g.refs[sw[0]]['data']['m_Children']: print('SKIP: stat panels in', name); continue
        kids = g.refs[sw[0]]['data']['m_Children']; i = kids.index({'rid': ch[0]})
        if kind == 'hero':
            holder = ve(g, sw[0], 1710091001, ['olr-pz-mode'], 'CtrlStatPanels')
            single = visible_flag(g, holder, 1710091003, 'pzB', True, ['olr-pz-mode'])
            pizza(g, single, 1710091011, 'hero', ['polygonobservation.DataPointList'])
            prof = visible_flag(g, holder, 1710091005, 'pzB', False, ['olr-pz-mode'])
            pp = pizza(g, prof, 1710091311, 'profile', ['pzA.DataPointList', 'pzB.DataPointList'], cat=True)
            key = ve(g, pp, 1710091501, ['olr-pz-key'], 'CtrlPizzaKey')
            text(g, key, 1710091511, ['olr-pz-key-item', 'olr-pz-key-item--att'], 'Attacking')
            text(g, key, 1710091521, ['olr-pz-key-item', 'olr-pz-key-item--def'], 'Defending')
            text(g, pp, 1710091531, ['olr-sr-legend'], 'Spoke: league\u2019s worst (centre) to best (edge) \u00b7 green above the league average, red below \u00b7 white tick: league average \u00b7 \u2193 lower is better')
            panel = holder
        elif kind:
            panel = pizza(g, sw[0], 1710091001, 'large', ['polygonobservation.DataPointList'])
        else:
            panel = ve(g, sw[0], 1710091001, ['olr-sr', 'olr-sr--compact'], 'CtrlStatPanel')
            lst, d = one(g, 'TransferClausesAndOptionsListTooltip', 1019, panel, 1710091101, ['olr-sr-list'])
            d['Binding']['m_direct']['Path']['m_path'] = 'polygonobservation.DataPointList'
            d['RowTemplate']['m_AssetGUID'] = SR_ROW_TEMPLATE; d['RowParamName'] = 'binding'; d['name'] = 'CtrlStatList'
        kids.pop(); kids[i] = {'rid': panel}
        g.refs[ch[0]]['data']['m_Parent'] = {'rid': panel}; g.refs[panel]['data']['m_Children'].append({'rid': ch[0]})
        g.refs[ch[0]]['data']['m_Classes'] = g.refs[ch[0]]['data']['m_Classes'] + ['olr-sr-hidden']
        if kind == 'hero':
            for rid in g.named('Graph'): g.refs[rid]['data']['m_Classes'] = g.refs[rid]['data']['m_Classes'] + ['olr-pz-graph']
            # the written side: FM's summary for the observation, then (profile only) the attacking and defending ones
            exp = [rid for rid, r in g.refs.items() if (r.get('data') or {}).get('m_FullTypeName', '').endswith('BindingExpect')]
            opt_params(g, exp[0], ('pzA', 'pzB'))
            frame = [rid for rid in g.named('Frame') if g.refs[rid]['data']['m_Parent']['rid'] == g.named('tile-states-spider-graph-hero')[0]]
            fr = g.refs[frame[0]]['data']; old = [k['rid'] for k in fr['m_Children']]
            fr['m_Children'] = []
            secs = ve(g, frame[0], 1710091601, ['olr-kf-sections'], 'CtrlSummaries')
            sec_o = ve(g, secs, 1710091611, ['olr-kf-section'], 'CtrlSummaryOverall')
            vo = visible_flag(g, sec_o, 1710091621, 'pzB', False, [])
            text(g, vo, 1710091631, ['olr-kf-head'], 'Overall')
            for rid in old: g.refs[rid]['data']['m_Parent'] = {'rid': sec_o}; g.refs[sec_o]['data']['m_Children'].append({'rid': rid})
            more = visible_flag(g, secs, 1710091641, 'pzB', False, ['olr-kf-more'])
            for j, (prm, head) in enumerate((('pzA', 'Attacking'), ('pzB', 'Defending'))):
                sec = ve(g, more, 1710091651 + j * 100, ['olr-kf-section'], 'CtrlSummary' + head)
                text(g, sec, 1710091661 + j * 100, ['olr-kf-head', 'olr-kf-head--' + head[:3].lower()], head)
                for rid in old:
                    c = g.clone(g, rid, sec, 1710091671 + j * 100)
                    g.refs[sec]['data']['m_Children'].append({'rid': c})
                    stack = [c]
                    while stack:
                        x = stack.pop(); r = g.refs[x]; d = (g.sd(r) or {}).get('data') or {}
                        for m in d.get('Mappings') or []:
                            if m['to']['m_path'].startswith('polygonobservation.'): m['to']['m_path'] = prm + m['to']['m_path'][len('polygonobservation'):]
                        tb = d.get('TextBinding')
                        if isinstance(tb, dict) and tb.get('m_direct', {}).get('Path', {}).get('m_path', '').startswith('polygonobservation.'):
                            tb['m_direct']['Path']['m_path'] = prm + tb['m_direct']['Path']['m_path'][len('polygonobservation'):]
                        stack.extend(k['rid'] for k in r['data'].get('m_Children', []))
        g.save(); done.append(name + (' (pizza)' if kind else ' (rows)'))
    # the same pizza in the player's Performance Data tiles (profile overview and Performance tab) and the full-size card the
    # Data Hub tiles open
    CR = 'Player.ClubCoachReport.ReportSelectedPositionPolygonObservation.DataPointList'
    PO = 'polygonobservation.DataPointList'
    for name, kind, path in (('PlayerPerformanceDataTile_8x4', 'hero', PO), ('PlayerPerformanceDataTile_4x4', 'large', PO),
                             ('OnThePitchSpiderGraphBlock_8x8', 'card', PO), ('OnThePitchSpiderGraphBlock', 'card', PO),
                             ('CoachReportBlock_8x10', 'large', CR), ('CoachReportBlock_12x7', 'large', CR), ('CoachReportBlock_16x7', 'large', CR),
                             ('CoachReportBlock_20x9', 'large', CR), ('CoachReportMessageBlock_12x8', 'large', CR)):
        if name not in objs: continue
        g = Tree(objs[name])
        ch = [rid for rid, r in g.refs.items() if (r.get('data') or {}).get('m_FullTypeName', '').endswith('FMSpiderChart')]
        if len(ch) != 1: print('SKIP: stat panel in', name); continue
        par = g.refs[ch[0]]['data']['m_Parent']['rid']; kids = g.refs[par]['data']['m_Children']; i = kids.index({'rid': ch[0]})
        panel = pizza(g, par, 1710091001, kind, [path])
        kids.pop(); kids[i] = {'rid': panel}
        g.refs[ch[0]]['data']['m_Parent'] = {'rid': panel}; g.refs[panel]['data']['m_Children'].append({'rid': ch[0]})
        g.refs[ch[0]]['data']['m_Classes'] = g.refs[ch[0]]['data']['m_Classes'] + ['olr-sr-hidden']
        for rid in g.named('Graph'): g.refs[rid]['data']['m_Classes'] = g.refs[rid]['data']['m_Classes'] + ['olr-pz-graph']
        for rid in g.named('attributes-key'):    # the radar's colour key (player / comparison) has nothing to key now
            g.refs[rid]['data']['m_Classes'] = g.refs[rid]['data']['m_Classes'] + ['olr-sr-hidden']
        if kind == 'card':
            text(g, panel, 1710091531, ['olr-sr-legend'], 'Spoke: worst in the comparison (centre) to best (edge) \u00b7 green above average, red below \u00b7 white tick: average \u00b7 \u2193 lower is better')
        g.save(); done.append(name + ' (pizza)')
    print('data hub: stat panels in', done)
    # who hands the large panel what: Key Findings' General Performance tile becomes the team profile; the other two large
    # tiles say they have no second observation
    for name, maps in (('KeyFindingsGeneralPerformance_8x4', (('pzA', 'Team.KeyFindingsVisuals.OffensivePerformanceVisual'),
                                                              ('pzB', 'Team.KeyFindingsVisuals.DefensivePerformanceVisual'))),
                       ('KeyFindingsTeamAttacking_8x4', (('pzA', 'const.NullRef'), ('pzB', 'const.NullRef'))),
                       ('DataHubTile_8x4', (('pzA', 'const.NullRef'), ('pzB', 'const.NullRef')))):
        if name not in objs: print('SKIP: no', name); continue
        t = Tree(objs[name])
        if add_maps(t, maps): t.save()
        else: print('SKIP: mappings in', name)
    if 'RadarSpiderGraphTile_8x4' in objs:
        t = Tree(objs['RadarSpiderGraphTile_8x4'])
        exp = [rid for rid, r in t.refs.items() if (r.get('data') or {}).get('m_FullTypeName', '').endswith('BindingExpect')]
        opt_params(t, exp[0], ('pzA', 'pzB')); t.save()
    print('key findings: team profile wired')

def ui_trees():
    name = 'ui-visualtreeassets_assets_gameworldvisualtreeassetpreload.bundle'
    env = load(name); objs = objects_by_name(env)
    # an FMActionButton's serialized data, to copy (any one in this file)
    fmab_type = fmab_sd = None
    for o in objs.values():
        try: t = o.read_typetree()
        except Exception: continue
        if 'references' not in t: continue
        rr = {r['rid']: r for r in t['references']['RefIds']}
        for r in t['references']['RefIds']:
            d = (r.get('data') or {})
            if d.get('m_FullTypeName', '').endswith('FMActionButton'):
                fmab_type = d['m_FullTypeName']; fmab_sd = rr[d['m_SerializedData']['rid']]; break
        if fmab_sd: break

    class Tree:
        def __init__(self, o):
            self.o = o; self.tt = o.read_typetree(); self.R = self.tt['references']['RefIds']
            self.refs = {r['rid']: r for r in self.R}
            self.ids = {r['data'].get('m_Id') for r in self.R if r.get('data')}
            self.next = max(self.refs) + 1
        def sd(self, r):
            x = self.refs.get((r.get('data') or {}).get('m_SerializedData', {}).get('rid'))
            return x if x and x.get('data') else None
        def named(self, n):
            return [rid for rid, r in self.refs.items() if self.sd(r) and self.sd(r)['data'].get('name') == n]
        def rid(self):
            self.next += 1; return self.next - 1
        def uid(self, start):
            while start in self.ids: start += 1
            self.ids.add(start); return start
        def plain_ve(self):
            return next(r for r in self.R if (r.get('data') or {}).get('m_FullTypeName') == 'UnityEngine.UIElements.VisualElement' and self.sd(r))
        def add_ve(self, parent, classes, name, uid_start, type_name=None, sd_template=None):
            src = self.plain_ve(); el = copy.deepcopy(src); sd = copy.deepcopy(sd_template or self.sd(src))
            erid, srid, uid = self.rid(), self.rid(), self.uid(uid_start)
            el['rid'] = erid; el['data'].update({'m_Id': uid, 'm_Parent': {'rid': parent}, 'm_Children': [], 'm_Classes': classes,
                                                 'm_SerializedData': {'rid': srid}, 'm_RuleIndex': -1})
            if type_name: el['data']['m_FullTypeName'] = type_name
            sd['rid'] = srid; sd['data']['uxmlAssetId'] = uid; sd['data']['name'] = name; sd['data']['name_UxmlAttributeFlags'] = 1
            self.R.extend([el, sd]); self.refs[erid] = el; self.refs[srid] = sd
            return erid, sd
        def clone(self, src, src_rid, parent, uid_start, classes=None):
            """copy element src_rid (and its children) from tree src into this tree under parent; returns the new rid"""
            el = copy.deepcopy(src.refs[src_rid]); sd = copy.deepcopy(src.sd(src.refs[src_rid]))
            erid, srid, uid = self.rid(), self.rid(), self.uid(uid_start)
            kids = el['data'].get('m_Children', [])
            el['rid'] = erid; el['data'].update({'m_Id': uid, 'm_Parent': {'rid': parent}, 'm_Children': [], 'm_SerializedData': {'rid': srid}, 'm_RuleIndex': -1})
            if classes is not None: el['data']['m_Classes'] = classes
            sd['rid'] = srid; sd['data']['uxmlAssetId'] = uid
            self.R.extend([el, sd]); self.refs[erid] = el; self.refs[srid] = sd
            for k in kids: el['data']['m_Children'].append({'rid': self.clone(src, k['rid'], erid, uid_start)})
            return erid
        def save(self): self.o.save_typetree(self.tt)

    # 1. Training > Individual: Praise / Criticise Training buttons after the positions block
    if 'IndividualTrainingPlayerHeaderContent' in objs:
        t = Tree(objs['IndividualTrainingPlayerHeaderContent'])
        pos = t.named('Position')
        if pos:
            row = t.refs[pos[0]]['data']['m_Parent']['rid']
            cont, _ = t.add_ve(row, ['olr-training-feedback-actions'], 'CtrlTrainingFeedback', 1710003001)
            kids = t.refs[row]['data']['m_Children']; i = [k['rid'] for k in kids].index(pos[0]); kids.insert(i + 1, {'rid': cont})
            for name_, action in (('CtrlPraiseTrainingButton', 1800548932), ('CtrlCriticiseTrainingButton', 544892514)):
                b, sd = t.add_ve(cont, ['olr-training-feedback-action'], name_, 1710003002, fmab_type, fmab_sd)
                sd['data'].update({'ActionId': action, 'RecordsBinding': {'m_path': 'person'}, 'ActionIdBinding': {'m_path': ''},
                    'ActionsListWidget': {'m_AssetGUID': '', 'm_SubObjectName': '', 'm_SubObjectType': ''}, 'GrowToWidth': 1,
                    'ActionsListWidget_UxmlAttributeFlags': 0, 'ActionIdBinding_UxmlAttributeFlags': 0, 'ActionId_UxmlAttributeFlags': 1,
                    'GrowToWidth_UxmlAttributeFlags': 1, 'RecordsBinding_UxmlAttributeFlags': 1})
                t.refs[cont]['data']['m_Children'].append({'rid': b})
            t.save(); print('training buttons added')
        else: print('SKIP: #Position not found in training header')
    # 2. (Removed) The tactics-pitch profile preview stays on FM's own name bar, where hovering the player's silhouette brings it up.
    #    Moving it to the whole card stopped it appearing at all.
    # 3. Header bookmarks: show every bookmark, not just the first few
    if ALL_BOOKMARKS and 'SecondaryNavigationBar' in objs:
        o = objs['SecondaryNavigationBar']; tt = o.read_typetree()
        for r in tt['references']['RefIds']:
            d = (r.get('data') or {})
            if d.get('name') == 'BookmarksList':
                d['Binding']['m_kind'] = 1
                d['Binding']['m_direct']['Path']['m_path'] = 'gameworldsubtabsandbookmarks.CurrentSelectedBookmarksList'
                print('bookmarks list: all bookmarks')
        o.save_typetree(tt)
    # 4. (Removed) Staff attributes as numbers: FM 27's December update added its own preference for this
    #    (display_non_player_attributes_as_numbers), used by profiles, tables and staff search alike. global_trees() colours
    #    the numbers the same way as player attributes.
    # Steps 5 and 6 both change the player profile block. It is opened once and saved once: reading a tree again after
    # saving it returns the original here, so a second open would throw away the first step's changes.
    prof = Tree(objs['PlayerAttributesLargeBlock']) if 'PlayerAttributesLargeBlock' in objs else None
    # 5. Player profile traits: with no traits, the panel keeps its "Traits" title and says "No player traits"
    #    (the skin leaves that state empty). Title copied from the panel's own content state, text from FM's traits tooltip.
    if prof and 'PlayerTraitsTooltipBlock' in objs:
        t = prof; tip = Tree(objs['PlayerTraitsTooltipBlock'])
        none_frame = tip.named('NoTraits-Frame'); none_txt = [k['rid'] for k in tip.refs[none_frame[0]]['data']['m_Children']] if none_frame else []
        empties = [rid for rid, r in t.refs.items() if 'olr-profile-traits-empty' in ((r.get('data') or {}).get('m_Classes') or [])]
        n = 0
        for e in empties:
            if t.refs[e]['data']['m_Children']: continue
            sw = t.refs[e]['data']['m_Parent']['rid']
            content = [k['rid'] for k in t.refs[sw]['data']['m_Children'] if 'olr-profile-traits-content' in (t.refs[k['rid']]['data'].get('m_Classes') or [])]
            title = [k['rid'] for k in t.refs[content[0]]['data']['m_Children'] if t.sd(t.refs[k['rid']])['data'].get('name') == 'TraitsTitleFrame'] if content else []
            if not title or not none_txt: continue
            t.refs[e]['data']['m_Children'].append({'rid': t.clone(t, title[0], e, 1710005001)})
            t.refs[e]['data']['m_Children'].append({'rid': t.clone(tip, none_txt[0], e, 1710005101, ['body-sm', 'global-text-secondary', 'olr-profile-traits-none'])})
            n += 1
        print('profile traits: empty state filled in', n)
    else: print('SKIP: traits templates not found')
    # 6. Player profile footedness: each foot's number (1-20) after its bar, coloured like an attribute.
    #    The colour setter and its text are copied from FM's staff attribute badge, pointed at the foot's value.
    bo = badge_setter(SRC)
    if prof and bo:
        t = prof; badge = Tree(bo)
        setter = next((rid for rid in badge.named('adjectives-container')
                       if b'ColourColumn' in bytes(badge.sd(badge.refs[rid])['data']['BindFunction']['m_inputs']['m_variable']['m_argumentBytes'])), None)
        meters = [rid for rid, r in t.refs.items() if 'olr-profile-foot-meter' in ((r.get('data') or {}).get('m_Classes') or [])]
        n = 0
        for m in meters:
            box = t.refs[m]['data']['m_Parent']['rid']
            if any('olr-profile-foot-number' in (t.refs[k['rid']]['data'].get('m_Classes') or []) for k in t.refs[box]['data']['m_Children']): continue
            if not setter: break
            st = t.clone(badge, setter, box, 1710007001, ['olr-profile-foot-number'])
            sdd = t.sd(t.refs[st])['data']; sdd['name'] = ''
            f = sdd['BindFunction']['m_inputs']['m_variable']
            f['m_argumentBytes'] = list(retarget(bytes(f['m_argumentBytes']), 'footednessValue'))
            txt = t.refs[st]['data']['m_Children'][0]['rid']
            d = t.sd(t.refs[txt])['data']; d['name'] = ''; d['TextBinding']['m_direct']['Path']['m_path'] = 'footednessValue'
            if 'DebugDisplay' in d: d['DebugDisplay'] = '15'
            t.refs[txt]['data']['m_Classes'] = ['body-md-strong', 'olr-profile-foot-number-text']
            t.refs[box]['data']['m_Children'].append({'rid': st}); n += 1
        print('profile footedness numbers added', n)
    else: print('SKIP: footedness: profile block or staff badge not found')
    if prof: prof.save()
    # 8. Player hover card (CTRL 27's PlayerReportPreviewTooltipContent): Positional Ability lists In Possession roles (FM set this
    #    list's InPossession variable to false, so it showed Out of Possession roles), and the attribute table highlights the key and
    #    preferable attributes for the player's best In Possession role. FM highlights attributes for the role held in the `rolemask`
    #    variable, which the card declares but leaves empty; on the profile the role table fills it by selecting its first (best) row.
    #    The card gets the same role table, copied from the profile's role selector, invisible (widescreen.uss), inside the attribute
    #    table's scope, reading the player's best position and In Possession roles, and selecting its first row into `rolemask`.
    tip_name = 'PlayerReportPreviewTooltipContent'
    if tip_name in objs and objs[tip_name].read_typetree()['references']['RefIds']:
        t = Tree(objs[tip_name])
        vc = [rid for rid, r in t.refs.items() if (r.get('data') or {}).get('m_FullTypeName') == 'SI.Bindable.BindingVariablesComponent'
              and [p['value'] for p in r['data'].get('m_Properties', [])] == ['{InPossession}{Bool|0|}']]
        scope = [rid for rid, r in t.refs.items() if 'olr-player-tooltip__table-scope' in ((r.get('data') or {}).get('m_Classes') or [])]
        remap = [rid for rid, r in t.refs.items() if (r.get('data') or {}).get('m_FullTypeName') == 'SI.Bindable.BindingRemapper' and t.sd(r)
                 and any(m.get('from') == 'positionmask' for m in t.sd(r)['data'].get('Mappings') or [])]
        genv = UnityPy.load(os.path.join(SRC, 'ui-visualtreeassets_assets_globalvisualtreeassetpreload.bundle'))
        rs = objects_by_name(genv).get('role_selector-large')
        st = Tree(rs) if rs else None
        table = [rid for rid, r in st.refs.items() if st.sd(r) and st.sd(r)['data'].get('name') == 'RoleTable'] if st else []
        if len(vc) == 1 and len(scope) == 1 and remap and len(table) == 1 and \
                st.sd(st.refs[table[0]])['data']['Binding']['m_direct']['Path']['m_path'] == 'Person.PositionalAbilitiesRoleTable':
            # (a) In Possession roles in the Positional Ability list
            v = t.refs[vc[0]]['data']; v['m_Properties'][0]['value'] = '{InPossession}{Bool|1|}'
            vsd = [r for r in t.R if (r.get('data') or {}).get('uxmlAssetId') == v['m_Id'] and 'ValueVariables' in (r.get('data') or {})]
            for x in vsd[0]['data']['ValueVariables']:
                if x['m_name'] == 'InPossession': x['m_scopeValue']['m_serializedData'] = 'Bool|1|'
            # (b) the best In Possession role into the attribute table's rolemask: a remapper supplying the best position and
            #     In Possession, holding a copy of the profile's role table that selects its first row into rolemask
            src_el = t.refs[remap[0]]; el = copy.deepcopy(src_el); sd = copy.deepcopy(t.sd(src_el))   # the element alone, no children
            w, srid, uid = t.rid(), t.rid(), t.uid(1710008001)
            el['rid'] = w; el['data'].update({'m_Id': uid, 'm_Parent': {'rid': scope[0]}, 'm_Children': [], 'm_SerializedData': {'rid': srid},
                                              'm_RuleIndex': -1, 'm_Classes': ['olr-player-tooltip__best-role']})
            sd['rid'] = srid; sd['data']['uxmlAssetId'] = uid
            t.R.extend([el, sd]); t.refs[w] = el; t.refs[srid] = sd
            wsd = t.sd(t.refs[w])['data']
            wsd['name'] = 'CtrlTooltipBestRole'
            # the profile role selector's own context for its role table (player, report, team), with the position it would select
            # (positionmask, and selectedPositionMask which the selector maps onto it) pointing straight at the player's best position
            rs_map = [c for c in st.sd(st.refs[[rid for rid, r in st.refs.items() if (r.get('data') or {}).get('m_FullTypeName') == 'SI.UI.ComponentElement'][0]])['data']['m_components']
                      if 'Mappings' in (st.refs[c['rid']].get('data') or {})]
            maps = [copy.deepcopy(m) for m in st.refs[rs_map[0]['rid']]['data']['Mappings'] if m['from'] != 'selectedPositionMask']
            pos = {'m_serialisedType': 0, 'to': {'m_path': 'Player.BestPositionMask'}, 'type': {'id': 0}}
            wsd['Mappings'] = maps + [dict(copy.deepcopy(pos), **{'from': 'positionmask'}), dict(copy.deepcopy(pos), **{'from': 'selectedPositionMask'})]
            # In Possession as a variable of the attribute table's scope, as the profile's selector and the card's own role list have it
            tv = [r for r in t.R if (r.get('data') or {}).get('m_FullTypeName') == 'SI.Bindable.BindingVariablesComponent'
                  and r['data']['m_Parent']['rid'] == scope[0]]
            tvd = [r for r in t.R if (r.get('data') or {}).get('uxmlAssetId') == tv[0]['data']['m_Id'] and 'ValueVariables' in r['data']]
            tv[0]['data']['m_Properties'][0]['value'] += ',{InPossession}{Bool|1|},{ctrlbestrole}{Null}'
            tvd[0]['data']['ValueVariables'] += [{'m_name': 'InPossession', 'm_scopeValue': {'m_serializedData': 'Bool|1|'}},
                                                 {'m_name': 'ctrlbestrole', 'm_scopeValue': {'m_serializedData': 'Null'}}]
            tb = t.clone(st, table[0], w, 1710008011, classes=['olr-player-tooltip__best-role-table'])
            tsd = t.sd(t.refs[tb])['data']
            tsd.update({'name': 'CtrlTooltipBestRoleTable', 'SelectionMode': 1, 'DefaultSelectFirstElement': 1, 'ClearSelectionOnListChange': 1,
                        'ClearSelectionOnListChange_UxmlAttributeFlags': 1, 'PersistSelection': 0})
            # The hover card is reused from one player to the next, and the table kept its selection when its list changed, so a card
            # could keep the previous player's role, or none: the table clears its selection whenever its list changes and then
            # selects the new first row.
            # The role goes into a variable of its own, not `rolemask`: in the Squad Planner the hovered row's scope already has a
            # `rolemask` (the slot's role), and when that role was the player's best the table took it as already selected and
            # set nothing, so the card showed no highlights there. The attribute table reads it as `rolemask` through a remapper.
            tsd['SelectedItemsBinding']['m_path'] = 'ctrlbestrole'
            t.refs[w]['data']['m_Children'].append({'rid': tb})
            t.refs[scope[0]]['data']['m_Children'].append({'rid': w})
            att = [k['rid'] for k in t.refs[scope[0]]['data']['m_Children'] if 'olr-player-tooltip__table' in (t.refs[k['rid']]['data'].get('m_Classes') or [])]
            el2 = copy.deepcopy(src_el); sd2 = copy.deepcopy(t.sd(src_el)); r2, s2, u2 = t.rid(), t.rid(), t.uid(1710008021)
            el2['rid'] = r2; el2['data'].update({'m_Id': u2, 'm_Parent': {'rid': scope[0]}, 'm_Children': [{'rid': att[0]}], 'm_SerializedData': {'rid': s2},
                                                'm_RuleIndex': -1, 'm_Classes': ['flex-grow-class', 'olr-player-tooltip__table-remap']})
            sd2['rid'] = s2; sd2['data'].update({'uxmlAssetId': u2, 'name': 'CtrlTooltipTableRole',
                'Mappings': [{'m_serialisedType': 0, 'from': 'rolemask', 'to': {'m_path': 'ctrlbestrole'}, 'type': {'id': 0}}]})
            t.R.extend([el2, sd2]); t.refs[r2] = el2; t.refs[s2] = sd2
            kids = t.refs[scope[0]]['data']['m_Children']; kids[[k['rid'] for k in kids].index(att[0])] = {'rid': r2}
            t.refs[att[0]]['data']['m_Parent'] = {'rid': r2}
            t.save(); print('player hover card: In Possession roles, best-role attributes highlighted')
        else: print('SKIP: player hover card is not the layout this was written for')
    else: print('SKIP: no', tip_name)
    # 9. Player hover card: Left Foot and Right Foot rows, always in that order, in place of Preferred Foot. The card's Preferred Foot
    #    row has a setter per preferred foot (the left foot's strength if the player prefers the left, otherwise the right foot's) for
    #    the bars, and the foot's name as text. The row becomes Left Foot (both setters read the left foot) and a copy of it Right Foot;
    #    each row's text is that foot's strength word.
    if tip_name in objs:
        t = Tree(objs[tip_name])
        def path_arg(b, old, new):
            """visual-function arguments: replace BindingPath argument `old` with `new`, fixing the argument's length"""
            tn = b'>SI.VisualScripting.GenericVisualArg`1[SI.Bindable.BindingPath]'
            o, n = tn + b'\x01' + bytes([len(old)]) + old.encode(), tn + b'\x01' + bytes([len(new)]) + new.encode()
            i = b.index(o) - 4
            assert int.from_bytes(b[i:i + 4], 'little') == len(o), 'unexpected argument layout'
            return b[:i] + len(n).to_bytes(4, 'little') + n + b[i + 4 + len(o):]
        def deep(src_rid, parent_rid):
            """copy an element and everything under it, components included; returns the new rid"""
            src = t.refs[src_rid]; el = copy.deepcopy(src); erid = t.rid(); uid = t.uid(1710009001)
            old_id = src['data']['m_Id']; el['rid'] = erid; el['data']['m_Id'] = uid; t.R.append(el); t.refs[erid] = el
            parent = t.refs[parent_rid]['data']
            if 'm_SerializedData' not in el['data']:                     # a component: data lives in the parent's m_components
                el['data']['m_ParentId'] = parent['m_Id']; el['data']['m_Parent'] = {'rid': parent_rid}; return erid
            el['data']['m_Parent'] = {'rid': parent_rid}
            sd = copy.deepcopy(t.sd(src)); srid = t.rid(); sd['rid'] = srid; sd['data']['uxmlAssetId'] = uid
            t.R.append(sd); t.refs[srid] = sd; el['data']['m_SerializedData'] = {'rid': srid}
            kids = el['data']['m_Children']; el['data']['m_Children'] = []; ids = {}
            for k in kids:
                nk = deep(k['rid'], erid); el['data']['m_Children'].append({'rid': nk}); ids[t.refs[k['rid']]['data']['m_Id']] = t.refs[nk]['data']['m_Id']
            if 'm_components' in sd['data']:
                comps = []
                for c in sd['data']['m_components']:
                    cd = copy.deepcopy(t.refs[c['rid']]); crid = t.rid(); cd['rid'] = crid; cd['data']['uxmlAssetId'] = ids[cd['data']['uxmlAssetId']]
                    t.R.append(cd); t.refs[crid] = cd; comps.append({'rid': crid})
                sd['data']['m_components'] = comps
            return erid
        info = [rid for rid, r in t.refs.items() if t.sd(r) and t.sd(r)['data'].get('name') == 'PlayerTooltipInfo']
        morale = [rid for rid, r in t.refs.items() if t.sd(r) and t.sd(r)['data'].get('name') == 'PlayerTooltipHappiness']
        setters = [rid for rid, r in t.refs.items() if (r.get('data') or {}).get('uxmlAssetId') is not None and r['data'].get('BindFunction')
                   and isinstance(r['data']['BindFunction'], list) and r['data'].get('ReferenceVariables')
                   and [v['m_name'] for v in r['data']['ReferenceVariables']] == ['footednessValue']]
        foot = None
        if len(setters) == 1:      # the Preferred Foot field: the field whose component element holds that setter
            cid = t.refs[setters[0]]['data']['uxmlAssetId']
            comp_el = [rid for rid, r in t.refs.items() if (r.get('data') or {}).get('m_Id') == cid]
            if comp_el:
                ce = t.refs[comp_el[0]]['data']['m_ParentId']
                ce_rid = [rid for rid, r in t.refs.items() if (r.get('data') or {}).get('m_Id') == ce]
                if ce_rid: foot = t.refs[ce_rid[0]]['data']['m_Parent']['rid']
        if len(info) == 1 and len(morale) == 1 and foot and 'olr-player-tooltip__field' in t.refs[foot]['data']['m_Classes']:
            group = t.refs[foot]['data']['m_Parent']['rid']
            new = deep(foot, group)
            # Height, Reputation, Personality, Left Foot, Right Foot, Morale: the stripe moves from Morale to Right Foot so every
            # other row keeps its fill
            t.refs[new]['data']['m_Classes'] = t.refs[new]['data']['m_Classes'] + ['olr-player-tooltip__stripe']
            t.refs[morale[0]]['data']['m_Classes'] = [c for c in t.refs[morale[0]]['data']['m_Classes'] if c != 'olr-player-tooltip__stripe']
            kids = t.refs[group]['data']['m_Children']; kids.insert([k['rid'] for k in kids].index(foot) + 1, {'rid': new})
            def walk(rid):
                yield rid
                for k in t.refs[rid]['data'].get('m_Children', []): yield from walk(k['rid'])
            def one_foot(row, side):
                """make a copy of the Preferred Foot row show one foot (Left or Right) whichever foot the player prefers"""
                path = f'player.Footedness.{side}Footedness'; done = set()
                for rid in walk(row):
                    d = t.refs[rid]['data']; sd = t.sd(t.refs[rid])
                    if d['m_FullTypeName'] == 'SI.Bindable.SIText' and 'body-sm-strong' in d['m_Classes'] and 'label' not in done:
                        tb = sd['data']['TextBinding']; tb['m_kind'] = 0
                        tb['m_visualFunction'] = {'m_target': {'m_guid': ''}, 'm_inputs': {'m_variable': {'m_argumentBytes': []}}, 'm_outputs': {'m_variable': {'m_argumentBytes': []}}}
                        sd['data'].update({'text': f'{side} Foot', 'text_UxmlAttributeFlags': 1, 'DebugDisplay': f'{side} Foot'}); done.add('label')
                    if sd and 'm_components' in sd['data']:
                        for c in sd['data']['m_components']:
                            cd = t.refs[c['rid']]['data']
                            if 'Mappings' in cd:                          # remapper: keep only player -> Person
                                cd['Mappings'] = [m for m in cd['Mappings'] if m['from'] == 'player']; done.add('remap')
                            if cd.get('ReferenceVariables') and cd.get('BindFunction'):
                                fns = []
                                for f in cd['BindFunction']:          # one setter per preferred foot; both now read this foot
                                    b = bytes(f['m_inputs']['m_variable']['m_argumentBytes'])
                                    if b'player.Footedness.LeftFootedness' in b: b = path_arg(b, 'player.Footedness.LeftFootedness', path)
                                    elif b'player.Footedness.RightFootedness' in b: b = path_arg(b, 'player.Footedness.RightFootedness', path)
                                    else: raise ValueError('unexpected foot setter')
                                    f['m_inputs']['m_variable']['m_argumentBytes'] = list(b); fns.append(f)
                                    g = copy.deepcopy(f); gb = path_arg(path_arg(b, 'footednessValue', 'footednessString'), path, path + 'String')
                                    g['m_inputs']['m_variable']['m_argumentBytes'] = list(gb); fns.append(g)
                                cd['BindFunction'] = fns
                                cd['ReferenceVariables'] = cd['ReferenceVariables'] + [dict(cd['ReferenceVariables'][0], m_name='footednessString')]
                                done.add('setter')
                    # the components' own (editor) property strings, kept in step with their data
                    if d['m_FullTypeName'] == 'SI.Bindable.BindingRemapperComponent':
                        d['m_Properties'] = [{'name': 'mappings', 'value': 'player:Person:person'}]
                    if d['m_FullTypeName'] == 'SI.Bindable.BindingSetterComponent':
                        v = d['m_Properties'][1]['value'].replace('player.Footedness.LeftFootedness', path).replace('player.Footedness.RightFootedness', path)
                        d['m_Properties'] = [{'name': d['m_Properties'][0]['name'], 'value': 'footednessValue:invalid:False,footednessString:invalid:False'},
                                             {'name': d['m_Properties'][1]['name'], 'value': v}]
                return done == {'label', 'remap', 'setter'}
            if one_foot(foot, 'Left') and one_foot(new, 'Right'):
                t.refs[foot]['data']['m_Classes'] = t.refs[foot]['data']['m_Classes'] + ['olr-player-tooltip__left-foot']
                t.refs[new]['data']['m_Classes'] = t.refs[new]['data']['m_Classes'] + ['olr-player-tooltip__right-foot']
                t.save(); print('player hover card: Left Foot and Right Foot rows')
            else: print('SKIP: foot row parts not found')
        else: print('SKIP: player hover card preferred foot not found')
    # 10. Player hover card: CTRL 27's two remappers that supply the card's team context also map `competition` to `comp`. The card
    #     has no `comp` and nothing on it reads `competition`, so each time the card opened FM logged a Critical "Failed to remap
    #     branch comp" with a stack trace, twice. The mapping is dropped; the remappers' other mappings are unchanged.
    if tip_name in objs:
        t = Tree(objs[tip_name]); n = 0
        for r in t.R:
            d = r.get('data') or {}
            ms = d.get('Mappings')
            if ms and any(m.get('from') == 'competition' and m.get('to', {}).get('m_path') == 'comp' for m in ms) and \
                    any(m.get('from') == 'humanteam' for m in ms):
                d['Mappings'] = [m for m in ms if not (m.get('from') == 'competition' and m.get('to', {}).get('m_path') == 'comp')]; n += 1
        if n: t.save(); print('player hover card: unused competition mapping removed', n)
        else: print('SKIP: hover card competition mapping not found')
    # 11. Performance Data (the player profile's tile): the chart shows FM's stat abbreviations in full ("Pr Passes/90", not
    #     "Pr Pa..."); the full name stays in each label's tooltip. The charts' label template (SpiderChartColourGradedLabel_14px_
    #     Short) capped a label at 55px in its inline style; the cap moves to widescreen.uss, where the profile tile's charts
    #     (class olr-perf-chart) are exempt. Every other chart using the template, the Data Hub's radars among them, keeps
    #     FM's cap: its labels are placed for it, and uncapped they ran into their values and off the tile. On the profile tile
    #     the chart is a little larger and the written summary a little narrower.
    #     (A key of full names can't be built: the chart's data points are bare values, and the names come from the chart's own
    #     set-up function, which only works on a chart; pointed at a list it stopped the game.)
    LBL14 = 'c130da957920c8a4486a0ad0beb61e0b'
    charts = ('PlayerPerformanceDataTile_8x4', 'PlayerPerformanceDataTile_4x4', 'SpiderGraph-large', 'SpiderGraph-hero')
    if 'SpiderChartColourGradedLabel_14px_Short' in objs and all(c in objs for c in charts):
        t = Tree(objs['SpiderChartColourGradedLabel_14px_Short']); n = 0
        for rid, r in t.refs.items():
            d = r.get('data') or {}; sdx = t.sd(r)
            if sdx and sdx['data'].get('name') == 'Label' and sdx['data'].get('TextBinding', {}).get('m_direct', {}).get('Path', {}).get('m_path') == 'binding.StatNameLabel':
                d['m_RuleIndex'] = -1; n += 1          # the 55px cap
        trees = {c: Tree(objs[c]) for c in charts}; m = 0
        for c, p in trees.items():
            for rid, r in p.refs.items():
                sdx = p.sd(r)
                if sdx and sdx['data'].get('LabelsTemplate', {}).get('m_AssetGUID') == LBL14:
                    if c.startswith('PlayerPerformanceDataTile'): r['data']['m_Classes'] = r['data']['m_Classes'] + ['olr-perf-chart']
                    m += 1
                    if c == 'PlayerPerformanceDataTile_8x4': sdx['data']['SpiderChartRadiusPercentage'] = 30.0
        p = trees['PlayerPerformanceDataTile_8x4']
        graph = [rid for rid, r in p.refs.items() if p.sd(r) and p.sd(r)['data'].get('name') == 'Graph']
        frame = [k['rid'] for k in p.refs[p.refs[graph[0]]['data']['m_Parent']['rid']]['data']['m_Children']
                 if p.sd(p.refs[k['rid']]) and p.sd(p.refs[k['rid']])['data'].get('name') == 'Frame'] if len(graph) == 1 else []
        if n == 1 and m == 4 and len(frame) == 1:
            p.refs[frame[0]]['data']['m_Classes'] = p.refs[frame[0]]['data']['m_Classes'] + ['olr-perf-summary']
            t.save(); [x.save() for x in trees.values()]; print('performance data: full abbreviations on the charts')
        else: print('SKIP: performance data charts are not the layout this was written for', n, m, len(frame))
    else: print('SKIP: no performance data chart')
    # 12. Data Hub. Scatter tiles (Key Findings, Team and Player Analytics, the profile's Performance tab) say what they plot:
    #     the vertical axis's stat above the chart and the horizontal one's below it (graph.YaxisData / XaxisData, as the
    #     Data Hub's full-size chart labels its axes), and the competition line shrinks to a caption to make room. Hovering a
    #     dot shows the player or team with both stats and their values (the full-size chart's tooltip rows), not just a
    #     name.
    if 'ScatterGraphTile_4x4' in objs:
        t = Tree(objs['ScatterGraphTile_4x4'])
        title = t.named('Title'); chart = t.named('scatter_chart')
        if len(title) == 1 and len(chart) == 1:
            box = t.refs[chart[0]]['data']['m_Parent']['rid']; kids = t.refs[box]['data']['m_Children']
            t.refs[title[0]]['data']['m_Classes'] = [c for c in t.refs[title[0]]['data']['m_Classes'] if c != 'heading-md'] + ['body-sm', 'global-text-secondary', 'olr-scatter-caption']
            t.refs[chart[0]]['data']['m_RuleIndex'] = -1            # its fixed 132px height and margin move to the stylesheet
            t.refs[chart[0]]['data']['m_Classes'] = t.refs[chart[0]]['data']['m_Classes'] + ['olr-scatter-chart']
            for path, cls, after in (('graph.YaxisData.StatNameLabel', 'olr-scatter-axis--y', False),
                                     ('graph.XaxisData.StatNameLabel', 'olr-scatter-axis--x', True)):
                a = t.clone(t, title[0], box, 1710016001, classes=['body-sm', 'global-text-secondary', 'olr-scatter-axis', cls])
                ad = t.sd(t.refs[a])['data']; ad['name'] = 'CtrlAxis'
                ad['TextBinding'] = {'m_kind': 1, 'm_direct': {'Path': {'m_path': path}, 'Nullable': 0},
                                     'm_visualFunction': {'m_target': {'m_guid': ''}, 'm_inputs': {'m_variable': {'m_argumentBytes': []}}, 'm_outputs': {'m_variable': {'m_argumentBytes': []}}}}
                ad['DebugDisplay'] = path
                i = [k['rid'] for k in kids].index(chart[0]); kids.insert(i + 1 if after else i, {'rid': a})
            t.save(); print('data hub: scatter tiles name their axes')
        else: print('SKIP: scatter tile layout', len(title), len(chart))
    # Flat zone maps (ZoneMapTile_4x4: Defensive Actions and the other zone maps). FM sizes the pitch area inline (176 tall,
    # no shrink, stretched, 8 below), which no stylesheet rule can change, so the values move to ultrawide.uss
    # (olr-zone-area). There, when the plugin hides the competition line (owner 15 Dec 20:08: "the graph extended to fill
    # the additional space"), the area and FM's picture take its room and plugin 0.7.70 spreads FM's zones over the picture.
    # Checked first: the area is the picture's grandparent and its inline rule is FM's four values, used by it alone.
    if 'ZoneMapTile_4x4' in objs:
        t = Tree(objs['ZoneMapTile_4x4'])
        pic = [rid for rid, r in t.refs.items() if 'zonalmap_pitch-flat-288px' in ((r.get('data') or {}).get('m_Classes') or [])]
        area = t.refs[t.refs[pic[0]]['data']['m_Parent']['rid']]['data']['m_Parent']['rid'] if len(pic) == 1 else None
        ri = t.refs[area]['data'].get('m_RuleIndex', -1) if area in t.refs else -1
        sh = next((x for x in env.objects if x.path_id == t.tt['inlineSheet']['m_PathID']), None) if ri >= 0 else None
        st = sh.read_typetree() if sh is not None else None
        props = {p['m_Id']: p['m_Values'] for p in st['m_Rules'][ri]['m_Properties']} if st else {}
        def px(pid):
            v = props.get(pid) or []
            return st['dimensions'][v[0]['valueIndex']] if len(v) == 1 and v[0]['m_ValueType'] == 3 else None
        shared = sum(1 for r in t.refs.values() if (r.get('data') or {}).get('m_RuleIndex') == ri)
        # 131087 height, 131085 flex-shrink, 131074 align-self, 131090 margin-bottom (fmui.PROPERTY_NAMES)
        if (st and set(props) == {131087, 131085, 131074, 131090} and px(131087) == {'unit': 1, 'value': 176.0}
                and px(131090) == {'unit': 1, 'value': 8.0} and shared == 1):
            d = t.refs[area]['data']
            d['m_RuleIndex'] = -1; d['m_Classes'] = (d.get('m_Classes') or []) + ['olr-zone-area']
            t.save(); print('data hub: flat zone map pitch area sized by the stylesheet')
        else: print('SKIP: flat zone map pitch area is not the layout this was written for', len(pic), ri, sorted(props))
    if 'ScatterChartPlayerTeamSimpleGeometryTooltip' in objs and 'ScatterChartPlayerTeamGeometryTooltip' in objs:
        t = Tree(objs['ScatterChartPlayerTeamSimpleGeometryTooltip']); g = Tree(objs['ScatterChartPlayerTeamGeometryTooltip'])
        comp = [rid for rid, r in t.refs.items() if (r.get('data') or {}).get('m_FullTypeName', '').endswith('ComponentElement')]
        def plots(rid):                         # a text showing a dot's value (vf['fraction', 'data.ScatterChartData.GraphPoint?'])
            x = g.sd(g.refs[rid]); tb = (x or {}).get('data', {}).get('TextBinding') or {}
            return b'GraphPoint' in bytes(tb.get('m_visualFunction', {}).get('m_inputs', {}).get('m_variable', {}).get('m_argumentBytes', []))
        rows = [rid for rid, r in g.refs.items() if (r.get('data') or {}).get('m_FullTypeName') == 'UnityEngine.UIElements.VisualElement'
                and len(r['data'].get('m_Children', [])) == 2 and all(any(plots(k2['rid']) for k2 in g.refs[k['rid']]['data'].get('m_Children', []))
                                                                    for k in r['data']['m_Children'])]
        if len(comp) == 1 and len(rows) == 1:
            new = t.clone(g, rows[0], comp[0], 1710016101, classes=['row-direction-normal', 'olr-scatter-tip'])
            t.refs[comp[0]]['data']['m_Children'].append({'rid': new})
            for col in t.refs[new]['data']['m_Children']:
                t.refs[col['rid']]['data']['m_Classes'] = ['olr-scatter-tip__stat']
                for k in t.refs[col['rid']]['data']['m_Children']:
                    kd = t.sd(t.refs[k['rid']])['data']; tb = kd['TextBinding']
                    args = bytes(tb['m_visualFunction']['m_inputs']['m_variable']['m_argumentBytes'])
                    for nm, path in ((b'xName', 'graph.XaxisData.StatNameLabel'), (b'yName', 'graph.YaxisData.StatNameLabel')):
                        if args.endswith(nm):          # the full-size chart passes the axis names in as xName / yName
                            kd['TextBinding'] = {'m_kind': 1, 'm_direct': {'Path': {'m_path': path}, 'Nullable': 0},
                                'm_visualFunction': {'m_target': {'m_guid': ''}, 'm_inputs': {'m_variable': {'m_argumentBytes': []}}, 'm_outputs': {'m_variable': {'m_argumentBytes': []}}}}
            t.save(); print('data hub: scatter dot tooltips show both stats')
        else: print('SKIP: scatter tooltip layout', len(comp), len(rows))
    # The Key Findings' large radars (General Performance, Team Attacking: SpiderGraph-hero) had a small chart beside a
    # one-line verdict, with half the tile empty: the chart is drawn larger, its labels get more room than FM's 55px
    # (widescreen.uss), and the text is FM's extended summary, which adds what stands out stat by stat.
    # The Data Hub's square radars (SpiderGraph-large) show their short stat names ("Sh/Gm", "OpPPDA") whole: 80px, not 55.
    if 'SpiderGraph-large' in objs:
        t = Tree(objs['SpiderGraph-large']); n = 0
        for rid, r in t.refs.items():
            d = r.get('data') or {}
            if d.get('m_FullTypeName', '').endswith('FMSpiderChart'): d['m_Classes'] = d['m_Classes'] + ['olr-large-chart']; n += 1
        if n == 1: t.save(); print('data hub: square radars show short names whole')
        else: print('SKIP: SpiderGraph-large layout', n)
    if 'SpiderGraph-hero' in objs:
        t = Tree(objs['SpiderGraph-hero']); n = 0
        for rid, r in t.refs.items():
            d = r.get('data') or {}; x = t.sd(r)
            if not x: continue
            if d.get('m_FullTypeName', '').endswith('FMSpiderChart'):
                d['m_Classes'] = d['m_Classes'] + ['olr-hero-chart']; x['data']['SpiderChartRadiusPercentage'] = 27.0; n += 1
            tb = x['data'].get('TextBinding') or {}
            if tb.get('m_direct', {}).get('Path', {}).get('m_path') == 'polygonobservation.PerformanceSummary':
                tb['m_direct']['Path']['m_path'] = 'polygonobservation.PerformanceSummaryExtended'; n += 1
        if n == 2: t.save(); print('data hub: key findings radars larger, extended summary')
        else: print('SKIP: SpiderGraph-hero layout', n)
    # Team and Player Analytics: FM works out how many tiles fit on a row as the width over 312, the tile alone, but each tile
    # also takes a gap of 15.75 beside it (its right margin), so at some widths the last tile of every row hangs off the right
    # edge (on a 3440 screen, 7 to a row where 6.7 fit). StretchElements does not widen the tiles (the row's list keeps the
    # tiles' own width; measured in the owner's 15 Dec 18:49 shots), so with 332 a 3440 row of 6 ended 184 screen px short of
    # the scroll bar. The page is about 2,193 wide there (3,342 px at 1.524 px per unit): 348 keeps 6 a row and 6 x (348 +
    # 15.75) = 2,182.5 fits with about 10 to spare (350 would leave 1.5 short with the last margin; Data's 15 Dec 19:04 note).
    # Beside the main page list (navigation.py) the rows are 1,994 wide (the page's 2,061 less 35 of the grid's edges, 24 of the
    # block's and 8 for the scroll bar): 348 gave five and an empty strip of 175. Five of 378 fill it, also where FM lays a tile
    # out 4 wider than asked (dump v1pz1: 352.4 for 348): 5 x (382.4 + 15.75) = 1,991.
    DH_TILE = 378.0
    # The grid is tagged olr-dh-rows: its rows are as tall as their tallest tile (content-driven, unlike the Set Piece page's
    # fixed grid), so a chart that only grows into free space gets none there. ultrawide.uss sizes hidden-caption scatter
    # charts in these rows by this tag (the owner's 21:12 log: Player Analytics charts stayed 110 with the line hidden).
    for blk in ('TeamAnalyticsBlock_20x8', 'PlayerAnalyticsBlock_20x8'):
        if blk not in objs: print('SKIP: no', blk); continue
        t = Tree(objs[blk]); n = 0
        for rid, r in t.refs.items():
            d = r.get('data') or {}
            if d.get('m_FullTypeName', '').endswith('GridSelector'):
                x = t.sd(r)['data']
                if x.get('DynamicColumnsNumber') == 1 and x.get('FixedElementSize') == 312.0:
                    x['FixedElementSize'] = DH_TILE; x['StretchElements'] = 1; x['StretchElements_UxmlAttributeFlags'] = 1; n += 1
                    if 'olr-dh-rows' not in (d.get('m_Classes') or []): d['m_Classes'] = (d.get('m_Classes') or []) + ['olr-dh-rows']
            if d.get('m_FullTypeName', '').endswith('SIScrollView'):
                x = t.sd(r)['data']             # Team's page moved 450 per wheel notch (top to bottom in one); Player's uses the default
                # room above the tiles for the visuals band's three rows (it had 54 of the 67 it needs since the page starts under its header)
                if 'olr-dh-scroll' not in (d.get('m_Classes') or []): d['m_Classes'] = (d.get('m_Classes') or []) + ['olr-dh-scroll']
                if x.get('mouseWheelScrollSize') == 450.0: x['mouseWheelScrollSize'] = 0.0; x['mouseWheelScrollSize_UxmlAttributeFlags'] = 0
        if n == 1: t.save(); print('data hub:', blk, 'rows fit the page (tiles %g), grid tagged olr-dh-rows' % DH_TILE)
        else: print('SKIP:', blk, 'grid layout', n)
    if STAT_PANELS: stat_bars(objs, Tree)
    # 7. Squad Planner: columns can be resized and moved by dragging their headers, as on the Squad screen, and spread to fill the
    #    table's width (the Squad screen's ResizeColumnWidthsToFit). FM saves a changed layout as a "Copy of ..." view, which stays in
    #    the view dropdown (Planning) for next time; the dropdown itself opens on Planning.
    if 'RecruitmentSquadPlannerTableBlock' in objs:
        t = Tree(objs['RecruitmentSquadPlannerTableBlock']); n = 0
        for nm in ('club-table', 'nation-table'):
            for rid in t.named(nm):
                d = t.sd(t.refs[rid])['data']
                for k in ('AllowColumnResizing', 'AllowColumnReordering', 'ResizeColumnWidthsToFit'): d[k] = 1; d[k + '_UxmlAttributeFlags'] = 1
                # The view: the planner's tables were set up with FM's generic table set-up, which starts on the first view every
                # time; the Squad screen's set-up (768d29bf) keeps the view you chose. It takes the club and international view
                # collections and picks by team.IsClub; the planner has the same pair.
                f = d['InitFunction']; b = bytes(f['m_inputs']['m_variable']['m_argumentBytes'])
                if f['m_target']['m_guid'] == 'f93b92def36a8474fa5798233a6a3fb8' and b.endswith(SELECTED_VIEW_ARG):
                    f['m_target']['m_guid'] = '768d29bff4c96cd41a5f78bb474ed399'
                    f['m_inputs']['m_variable']['m_argumentBytes'] = list(b'\x04' + IS_CLUB_ARG + asset_arg(PLANNER_CLUB_VIEWS)
                                                                          + asset_arg(PLANNER_NATION_VIEWS) + SELECTED_VIEW_ARG)
                n += 1
        # The view dropdown: its choices came from a function (1b87a317) that picks the club or international collection, and it
        # opened on Planning every time. The Squad screen's dropdown fills its choices with 81a2eecd from one collection and
        # comes back on the view you last chose; the planner's dropdown does the same now, with the club planner views (an
        # international squad planner would list these too).
        for rid, r in t.refs.items():
            dd = r.get('data') or {}
            if dd.get('m_TemplateAlias') == 'TableViewDropdown':
                for o in dd['m_SerializedDataOverride']:
                    od = t.refs[o['m_SerializedData']['rid']]['data']
                    bc = od.get('BindChoicesFunction')
                    if bc and bc['m_target']['m_guid'] == '1b87a3175f1d8794db42ca1543405a97':
                        bc['m_target']['m_guid'] = '81a2eecdc832bd0499ca2c24a003cf46'
                        bc['m_inputs']['m_variable']['m_argumentBytes'] = list(b'\x01' + asset_arg(PLANNER_CLUB_VIEWS))
                        print('squad planner: view dropdown keeps the chosen view')
        # Position view, under the table: a check on the current first XI, and the squad's position issues, side by side.
        # - The first XI (the active tactic's picked players, Team.Tactic.FirstTeamPlayers, as FM's Match Squad tile lists them)
        #   in a table built like that tile's: how well each plays their In and Out of Possession roles (the assistant's star
        #   rating in the selected role), their role suitability and overall effectiveness in the tactic, then their form, last five
        #   ratings, season average, appearances, goals, xG, assists and xA (PLANNER_XI_COLUMNS; five of them at 16:9). Weak roles and poor form show as low stars, short gauges and red ratings;
        #   any column sorts by clicking its header. (This replaced a row of the full squad plan's position cards, which
        #   repeated FM's own Full Squad view.)
        # - The issues are the list on FM's Squad Planner portal tile (SquadPlannerTile_8x4): its heading (the count of issues),
        #   each issue with its position and FM's explanation, and the no-issues line; all issues in a scrolling column.
        tile = Tree(objs['SquadPlannerTile_8x4']) if 'SquadPlannerTile_8x4' in objs else None
        msq = Tree(objs['MatchSquadTile_4x6']) if 'MatchSquadTile_4x6' in objs else None
        sib = t.named('Siblock'); tbl = t.named('Table')
        hdr = [rid for rid, r in tile.refs.items() if tile.sd(r) and (tile.sd(r)['data'].get('TextBinding') or {}).get('m_direct', {}).get('Path', {}).get('m_path') == 'Team.Manager.SquadPlanner.OverviewIssuesHeader'] if tile else []
        has = tile.named('SIVisible-HasPositionIssues') if tile else []; none_ = tile.named('SIVisible-NoPositionIssues') if tile else []
        src_tbl = [rid for rid, r in msq.refs.items() if (r.get('data') or {}).get('m_FullTypeName') == 'SI.Bindable.StreamedTable'] if msq else []
        if n == 2 and len(sib) == 1 and len(tbl) == 1 and len(hdr) == 1 and len(has) == 1 and len(none_) == 1 and len(src_tbl) == 1:
            # the legend and Create a Focus / Suggest row under the position table sits in one place, whatever the number of
            # players: pinned to the bottom of the table's area (widescreen.uss), instead of following the last row
            for nm, cls in (('ListHasItems', 'olr-planner-list'), ('Footer', 'olr-planner-footer')):
                for rid in t.named(nm): t.refs[rid]['data']['m_Classes'] = t.refs[rid]['data']['m_Classes'] + [cls]
            row, _ = t.add_ve(sib[0], ['olr-planner-bottom'], 'CtrlPlannerBottom', 1710010001)
            kids = t.refs[sib[0]]['data']['m_Children']; kids.insert([k['rid'] for k in kids].index(tbl[0]) + 1, {'rid': row})
            # the first XI: a title and the table
            plan, _ = t.add_ve(row, ['olr-planner-plan'], 'CtrlPlannerPlan', 1710012001)
            t.refs[row]['data']['m_Children'].append({'rid': plan})
            title = t.clone(tile, hdr[0], plan, 1710012011, classes=['heading-sm', 'olr-planner-plan__title'])
            tsd = t.sd(t.refs[title])['data']; tsd['TextBinding']['m_kind'] = 0
            tsd['TextBinding']['m_direct']['Path']['m_path'] = ''
            tsd['TextBinding']['m_visualFunction'] = {'m_target': {'m_guid': ''}, 'm_inputs': {'m_variable': {'m_argumentBytes': []}}, 'm_outputs': {'m_variable': {'m_argumentBytes': []}}}
            tsd.update({'text': 'First XI: Role Fit and Form', 'text_UxmlAttributeFlags': 1, 'DebugDisplay': 'First XI: Role Fit and Form'})
            t.refs[plan]['data']['m_Children'].append({'rid': title})
            xi = t.clone(msq, src_tbl[0], plan, 1710012021, classes=['olr-planner-plan__table'])
            xd = t.sd(t.refs[xi])['data']
            xd['Binding']['m_kind'] = 1; xd['Binding']['m_direct']['Path']['m_path'] = 'Team.Tactic.FirstTeamPlayers'
            xd['InitFunction']['m_target']['m_guid'] = '07913d3a50d1722459665dca2bf524a3'
            xd['InitFunction']['m_inputs']['m_variable']['m_argumentBytes'] = list(string_list_arg(list(
                PLANNER_XI_COLUMNS_NARROW if PLANNER_XI_NARROW else PLANNER_XI_COLUMNS)))
            # (no Picked column: FM's picked-position dropdown needs the Tactics screen's context and stayed empty here)
            xd.update({'ResizeColumnWidthsToFit': 1, 'ResizeColumnWidthsToFit_UxmlAttributeFlags': 1, 'DisableSorting': 0, 'name': 'CtrlFirstXITable',
                       'pickingMode': 0, 'SetIgnorePickingMode': 0})     # the tile's copy ignored the mouse; here headers sort and names open profiles
            t.refs[plan]['data']['m_Children'].append({'rid': xi})
            # the issues
            box, _ = t.add_ve(row, ['olr-planner-issues'], 'CtrlPlannerIssues', 1710010003)
            t.refs[row]['data']['m_Children'].append({'rid': box})
            for src, cls in ((hdr[0], ['heading-sm', 'olr-planner-issues__title']), (has[0], ['olr-planner-issues__list-frame']),
                             (none_[0], ['olr-planner-issues__none'])):
                t.refs[box]['data']['m_Children'].append({'rid': t.clone(tile, src, box, 1710010011, classes=cls)})
            lists = [rid for rid in t.refs if (t.refs[rid].get('data') or {}).get('m_FullTypeName') == 'SI.Bindable.StreamedObjectList'
                     and t.sd(t.refs[rid]) and t.sd(t.refs[rid])['data'].get('Binding', {}).get('m_direct', {}).get('Path', {}).get('m_path') == 'Team.Manager.SquadPlanner.OverviewIssuesDetails']
            for rid in lists:
                d = t.sd(t.refs[rid])['data']; d.update({'Truncate': 0, 'ScrollViewMode': 0}); d['FixedElementSize'] = 52.0
                t.refs[rid]['data']['m_Classes'] = ['olr-planner-issues__list']
            print('squad planner: first XI check and position issues under the table', len(lists))
        else: print('SKIP: squad planner bottom panel', n, len(sib), len(tbl), len(hdr), len(has), len(none_), len(src_tbl))
        if n == 2: t.save(); print('squad planner: columns resizable, movable, fill the width, remember the view')
        else: print('SKIP: squad planner tables not found')
    else: print('SKIP: no RecruitmentSquadPlannerTableBlock')
    save(env, name)

def global_trees():
    """Staff search ranges line, and attribute colours (players and staff) taken from the skin."""
    name = 'ui-visualtreeassets_assets_globalvisualtreeassetpreload.bundle'
    if not os.path.exists(os.path.join(SRC, name)): print('SKIP: no', name); return
    env = load(name); objs = objects_by_name(env)
    staff_search_ranges(objs)
    attribute_colours(objs)
    form_dates(objs)
    full_squad_cards(objs)
    save(env, name)

def full_squad_cards(objs):
    """Squad Planner, Full Squad View: the pitch gets a class so widescreen.uss can widen its position cards (FM caps them at
    about 200px, so names are cut short on a pitch that has room to spare)."""
    if 'RecruitmentSquadPlannerFullSquadBlock' not in objs: print('SKIP: no RecruitmentSquadPlannerFullSquadBlock'); return
    o = objs['RecruitmentSquadPlannerFullSquadBlock']; tt = o.read_typetree(); n = 0
    for r in tt['references']['RefIds']:
        d = r.get('data') or {}
        if d.get('m_FullTypeName') == 'FM.UI.FMTacticsPanel' and 'olr-fullsquad-pitch' not in d['m_Classes']:
            d['m_Classes'] = d['m_Classes'] + ['olr-fullsquad-pitch']; n += 1
    if n == 1: o.save_typetree(tt); print('full squad view: pitch tagged for wider cards')
    else: print('SKIP: full squad view pitch', n)
    # each player row on a card (RecruitmentSquadPlannerPlayerIndicatorRow) gave the name a fixed 100px in its inline style; the
    # cap goes and the name takes the row's free width (widescreen.uss), so a wider card shows more of it
    if 'RecruitmentSquadPlannerPlayerIndicatorRow' not in objs: print('SKIP: no RecruitmentSquadPlannerPlayerIndicatorRow'); return
    o = objs['RecruitmentSquadPlannerPlayerIndicatorRow']; tt = o.read_typetree(); refs = {r['rid']: r for r in tt['references']['RefIds']}; m = 0
    for r in tt['references']['RefIds']:
        d = r.get('data') or {}
        sd = refs.get((d.get('m_SerializedData') or {}).get('rid'))
        if d.get('m_FullTypeName') == 'SI.Bindable.SIText' and sd and sd['data'].get('TextBinding', {}).get('m_direct', {}).get('Path', {}).get('m_path') == 'Player.Name':
            d['m_RuleIndex'] = -1; d['m_Classes'] = d['m_Classes'] + ['olr-sp-row-name']
            box = refs[d['m_Parent']['rid']]['data']; box['m_Classes'] = box['m_Classes'] + ['olr-sp-row-namebox']; m += 1
    for r in tt['references']['RefIds']:                       # the row itself fills the card's list (widescreen.uss)
        d = r.get('data') or {}
        if d.get('m_FullTypeName') == 'SI.UI.ComponentElement' and m == 1: d['m_Classes'] = d['m_Classes'] + ['olr-sp-row']; m += 1
    if m == 2: o.save_typetree(tt); print('squad planner cards: player names use the free width')
    else: print('SKIP: squad planner card name', m)
    # the card (PlayerIndicatorBase): its column of 1/2/3 numbers had flex-grow 1 in its inline style and the player list a width
    # of 100%, so the two split the card and the players sat centred in what was left, leaving a gap after the numbers and the
    # names cut short. The numbers column keeps its natural width and the list takes the rest (widescreen.uss)
    if 'PlayerIndicatorBase' not in objs: print('SKIP: no PlayerIndicatorBase'); return
    o = objs['PlayerIndicatorBase']; tt = o.read_typetree(); refs = {r['rid']: r for r in tt['references']['RefIds']}; k = 0
    for r in tt['references']['RefIds']:
        d = r.get('data') or {}
        if d.get('m_FullTypeName') == 'SI.Bindable.StreamedObjectList':
            sd = refs.get((d.get('m_SerializedData') or {}).get('rid'))
            if not sd or sd['data'].get('Binding', {}).get('m_direct', {}).get('Path', {}).get('m_path') != 'position.Players': continue
            nums = refs[[c['rid'] for c in refs[d['m_Parent']['rid']]['data']['m_Children']][0]]['data']
            if nums is d or len(nums.get('m_Children', [])) != 3: continue     # the column of three numbers beside the list
            d['m_RuleIndex'] = -1; d['m_Classes'] = d['m_Classes'] + ['olr-sp-indicator-list']; nums['m_RuleIndex'] = -1; k += 1
            # each row gets a class, so the stylesheet needn't use `.olr-sp-indicator-list > *` (a universal selector is
            # matched against every element on every restyle; performance thread, 13 Dec)
            if not sd['data'].get('ItemUssClassName'): sd['data']['ItemUssClassName'] = 'olr-sp-item'
    if k == 1: o.save_typetree(tt); print('squad planner cards: player list takes the card width')
    else: print('SKIP: squad planner card list', k)

def form_dates(objs):
    """Player hover card, Form: each match card shows the match date above the result, as FM's short date (the one on the
    Club Site fixture list). The text element is copied from the Club Site (FixtureDateText) and reads the card's own fixture.
    The cards belong to CTRL 27's form chart item (PlayerFormBarChartItem) and only show in the hover card."""
    vta = 'PlayerFormBarChartItem'
    if vta not in objs: print('SKIP: no', vta); return
    o = objs[vta]; tt = o.read_typetree(); R = tt['references']['RefIds']; refs = {r['rid']: r for r in R}
    def sd(rs, r):
        x = rs.get((r.get('data') or {}).get('m_SerializedData', {}).get('rid')); return x if x and 'data' in x else None
    ctx = [rid for rid, r in refs.items() if 'olr-form-tile__context' in ((r.get('data') or {}).get('m_Classes') or [])
           and r['data'].get('m_FullTypeName', '').endswith('BindingRemapper')]
    if len(ctx) != 1 or any((sd(refs, r) or {}).get('data', {}).get('name') == 'CtrlFormTileDate' for r in R):
        print('SKIP: form card is not the layout this was written for'); return
    gw = UnityPy.load(os.path.join(SRC, 'ui-visualtreeassets_assets_gameworldvisualtreeassetpreload.bundle'))
    src = objects_by_name(gw).get('ClubSite')
    if not src: print('SKIP: no ClubSite'); return
    st = src.read_typetree(); srefs = {r['rid']: r for r in st['references']['RefIds']}
    old = b'\x13fixture.FixtureDate'
    el = next((r for r in st['references']['RefIds'] if (sd(srefs, r) or {}).get('data', {}).get('name') == 'FixtureDateText'
               and bytes(sd(srefs, r)['data']['TextBinding']['m_visualFunction']['m_inputs']['m_variable']['m_argumentBytes']).count(old) == 1), None)
    if not el: print('SKIP: Club Site fixture date not found'); return
    el = copy.deepcopy(el); s = copy.deepcopy(sd(srefs, el))
    ids = {r['data'].get('m_Id') for r in R if 'data' in r}; uid = 1710007001
    while uid in ids: uid += 1
    erid, srid = max(refs) + 1, max(refs) + 2
    el['rid'] = erid; el['data'].update({'m_Id': uid, 'm_Parent': {'rid': ctx[0]}, 'm_Children': [], 'm_RuleIndex': -1,
                                         'm_Classes': ['body-sm', 'olr-form-tile__date'], 'm_SerializedData': {'rid': srid}})
    a = s['data']['TextBinding']['m_visualFunction']['m_inputs']['m_variable']
    a['m_argumentBytes'] = list(bytes(a['m_argumentBytes']).replace(old, b'\x13Fixture.FixtureDate'))   # the card's own fixture
    s['rid'] = srid; s['data'].update({'uxmlAssetId': uid, 'name': 'CtrlFormTileDate'})
    R.extend([el, s]); refs[ctx[0]]['data']['m_Children'].insert(0, {'rid': erid})
    o.save_typetree(tt); print('form cards: match date added')

def staff_search_ranges(objs):
    """Staff search: a line under the attribute filter giving each word's number range (staff searches only)."""
    vta = 'PersonSearchAttributeFiltersMainBlock'
    if vta not in objs: print('SKIP: no', vta); return
    o = objs[vta]; tt = o.read_typetree(); R = tt['references']['RefIds']; refs = {r['rid']: r for r in R}
    def sd(r):
        x = refs.get((r.get('data') or {}).get('m_SerializedData', {}).get('rid')); return x if x and 'data' in x else None
    def named(n): return [rid for rid, r in refs.items() if sd(r) and sd(r)['data'].get('name') == n]
    cv = named('conditions-visible'); andt = named('and-text'); andv = named('and-text-visisble')
    staff = any(m.get('from') == 'isstaffsearch' for r in R for m in ((r.get('data') or {}).get('Mappings') or []))
    if not cv or not andt or not andv or not staff: print('SKIP: staff filter parts not found'); return
    bv = refs[cv[0]]['data']['m_Children'][0]['rid']          # BindingVariables holding the row
    ids = {r['data'].get('m_Id') for r in R if 'data' in r}; nxt = [max(refs) + 1]
    def newrid():
        nxt[0] += 1; return nxt[0] - 1
    def newuid(u):
        while u in ids: u += 1
        ids.add(u); return u
    def copy_el(src, parent, uid0, classes, sd_update):
        el = copy.deepcopy(refs[src]); s = copy.deepcopy(sd(refs[src])); erid, srid, uid = newrid(), newrid(), newuid(uid0)
        el['rid'] = erid; el['data'].update({'m_Id': uid, 'm_Parent': {'rid': parent}, 'm_Children': [], 'm_Classes': classes, 'm_SerializedData': {'rid': srid}, 'm_RuleIndex': -1})
        s['rid'] = srid; s['data']['uxmlAssetId'] = uid; s['data'].update(sd_update)
        R.extend([el, s]); refs[erid] = el; refs[srid] = s; return erid
    # visibility: a copy of the "and" text's SIVisible, bound to isstaffsearch (set by this block's remapper)
    vb = copy.deepcopy(sd(refs[andv[0]])['data']['Binding']); vb['m_kind'] = 1; vb['m_direct']['Path']['m_path'] = 'isstaffsearch'
    vis = copy_el(andv[0], bv, 1710006001, [], {'name': 'olr-staff-filter-ranges-visible', 'Binding': vb, 'InvertDirectBinding': 0})
    text = ('Ranges:  Unsuited 1-3  ·  Reasonable 4-6  ·  Competent 7-9  ·  Average 10-11  ·  Good 12-14  ·  '
            'Very Good 15-17  ·  Outstanding 18-19  ·  Elite 20')
    tb = copy.deepcopy(sd(refs[andt[0]])['data']['TextBinding']); tb['m_kind'] = 0
    tb['m_visualFunction'] = {'m_target': {'m_guid': ''}, 'm_inputs': {'m_variable': {'m_argumentBytes': []}}, 'm_outputs': {'m_variable': {'m_argumentBytes': []}}}
    lab = copy_el(andt[0], vis, 1710006011, ['body-sm', 'olr-staff-filter-ranges'],
                  {'name': 'olr-staff-filter-ranges', 'text': text, 'text_UxmlAttributeFlags': 1, 'DebugDisplay': text, 'TextBinding': tb})
    refs[vis]['data']['m_Children'] = [{'rid': lab}]
    refs[bv]['data']['m_Children'].append({'rid': vis})
    o.save_typetree(tt); print('staff search: attribute ranges line added')

def attribute_colours(objs):
    """Attribute numbers are coloured by the skin's eight bands (coaching-rating-*-text-colour in widescreen.uss) rather than by
    FM's colour scheme, and 20s lose their outline: FM's colour setters on the player badge (AttributeBadge) and on the staff
    badge's number mode (AttributeBadgeNonPlayer) all get the function FM itself uses for the staff badge's word mode."""
    if 'AttributeBadgeNonPlayer' not in objs: print('SKIP: no AttributeBadgeNonPlayer'); return
    tt = objs['AttributeBadgeNonPlayer'].read_typetree(); refs = {r['rid']: r for r in tt['references']['RefIds']}
    staff_fn = None
    for r in tt['references']['RefIds']:
        d = (r.get('data') or {})
        if d.get('name') == 'adjectives-container' and isinstance(d.get('BindFunction'), dict):
            b = bytes(d['BindFunction']['m_inputs']['m_variable']['m_argumentBytes'])
            if b'ColourColumn' in b and b'\x01\x08minValue' in b: staff_fn = d['BindFunction']
    if not staff_fn: print('SKIP: staff colour function not found'); return
    for vta in ('AttributeBadge', 'AttributeBadgeNonPlayer'):
        if vta not in objs: print('SKIP: no', vta); continue
        o = objs[vta]; tt = o.read_typetree(); n = 0
        for r in tt['references']['RefIds']:
            bf = (r.get('data') or {}).get('BindFunction')
            if isinstance(bf, dict) and bf['m_target']['m_guid'] != staff_fn['m_target']['m_guid'] \
                    and bytes(bf['m_inputs']['m_variable']['m_argumentBytes']).endswith(b'\x01\x08minValue'):
                r['data']['BindFunction'] = copy.deepcopy(staff_fn); n += 1
        o.save_typetree(tt); print('attribute colours from the skin in', vta, n)

def profile_performance_chart(objs):
    """Player profile (Overview, large layout): FM's Performance Data tile (8x4: the percentile spider chart and the written
    performance summary) on the left under the attributes. Season Stats keeps its row; Career Stats runs down both rows; the
    four small tiles sit under Season Stats. The tile needs only the player, as Season Stats does, so it works here as it
    does on the Performance tab; it is also added to the Overview's tile list so the layout editor accepts it."""
    comp, tset = objs.get('PlayerReportOverviewComposition-Large'), objs.get('PlayerReportOverviewTileSet')
    descs = {n: objs.get(n) for n in ('PlayerPerformanceDataTileDescription', 'CareerStatsTileDescription')}
    if not comp or not tset or not all(descs.values()): print('SKIP: profile overview parts not found'); return
    def cfg(desc, w, h):
        c = [c for c in desc.read_typetree()['<Configurations>k__BackingField'] if c['Size'] == {'x': w, 'y': h}]
        return copy.deepcopy(c[0]) if c else None
    perf_d = descs['PlayerPerformanceDataTileDescription']; perf_cfg = cfg(perf_d, 8, 4); career_cfg = cfg(descs['CareerStatsTileDescription'], 4, 4)
    tt = comp.read_typetree(); gcs = tt['m_gridComponents']; by = {g['m_elementID']: g for g in gcs}
    need = ('PlayerAttributesBlock', 'Happiness', 'FItness', 'PlayerForm', 'PlayerTrainingOverview', 'PlayerSeasonStats', 'CareerStats')
    if not perf_cfg or not career_cfg or sorted(by) != sorted(need) or 'PlayerPerformanceData' in by \
            or by['PlayerAttributesBlock']['m_location'] != {'x': 0, 'y': 0, 'width': 20, 'height': 6}:
        print('SKIP: profile overview is not the layout this was written for'); return
    def place(g, x, y, w, h):
        g['m_location'] = {'x': x, 'y': y, 'width': w, 'height': h}
        g['m_minSize']['x'] = min(g['m_minSize']['x'], w); g['m_minSize']['y'] = min(g['m_minSize']['y'], h)
        if g['m_maxSize']['x']: g['m_maxSize']['x'] = max(g['m_maxSize']['x'], w)
        if g['m_maxSize']['y']: g['m_maxSize']['y'] = max(g['m_maxSize']['y'], h)
    perf = copy.deepcopy(by['PlayerSeasonStats'])
    perf.update({'m_elementID': 'PlayerPerformanceData', 'm_configDescriptions': [{'m_FileID': 0, 'm_PathID': perf_d.path_id}],
                 'm_configDescriptionKeys': [], 'm_gridElementConfigs': [perf_cfg], 'm_minSize': {'x': 8, 'y': 4}, 'm_maxSize': {'x': 100, 'y': 4}})
    place(perf, 0, 6, 8, 4)
    place(by['PlayerSeasonStats'], 8, 6, 8, 2)
    by['CareerStats']['m_gridElementConfigs'] = [career_cfg]; place(by['CareerStats'], 16, 6, 4, 4)
    for i, e in enumerate(('Happiness', 'FItness', 'PlayerForm', 'PlayerTrainingOverview')): place(by[e], 8 + 2 * i, 8, 2, 2)
    gcs.append(perf)
    tt['m_placementBindings'].append({'m_elementID': 'PlayerPerformanceData', 'm_optionalConditions': [], 'm_optionalConfigConditions': []})
    comp.save_typetree(tt)
    ts = tset.read_typetree()
    if not any(d['m_PathID'] == perf_d.path_id for d in ts['m_gridElementDescriptions']):
        ts['m_gridElementDescriptions'].append({'m_FileID': 0, 'm_PathID': perf_d.path_id}); tset.save_typetree(ts)
    print('player profile: Performance Data chart added to the overview')

# ---------------------------------------------------------------- tile layouts
def tile_layouts():
    name = 'ui-tileslayouts_assets_all.bundle'
    env = load(name); objs = objects_by_name(env)
    o = objs.get('PlayerReportTooltipGridComposition')
    if not o: print('SKIP: no PlayerReportTooltipGridComposition'); return
    tt = o.read_typetree(); by = {g['m_elementID']: g for g in tt['m_gridComponents']}
    for el, x in (('CoachScoutReportBlock', 0), ('PlayerPositionalTooltip', 5)):
        g = by[el]; g['m_location'].update({'x': x, 'y': 6, 'width': 5, 'height': 2}); g['m_minSize'] = {'x': 5, 'y': 2}
        g['m_gridElementConfigs'][0]['Size'] = {'x': 5, 'y': 2}
    tt['m_gridComponents'] = [g for g in tt['m_gridComponents'] if g['m_elementID'] != 'PlayerHappiness']
    tt['m_placementBindings'] = [p for p in tt['m_placementBindings'] if p['m_elementID'] != 'PlayerHappiness']
    o.save_typetree(tt); print('player hover card: Coach Report and Positional Ability half each, Happiness removed')
    profile_performance_chart(objs)
    # Standard and large layouts (large is the one used at 21:9): where a screen or card has one block that already stretches to the full width and a row of
    # fixed-size tiles beside or below it, those tiles may now grow sideways too, so the row fills the screen instead of
    # stopping short (Club overview, Recruitment, player overview, Staff, Youth Setup, Medical Centre and others).
    import collections as _c
    comps = 0; tiles = 0
    for n, o in objs.items():
        if 'Composition' not in n: continue
        tt = o.read_typetree()
        if tt.get('m_gridBreakpoint') not in (2, 3) or not tt.get('m_gridComponents'): continue
        gcs = tt['m_gridComponents']
        if not any(g['m_maxSize']['x'] >= 100 for g in gcs): continue
        rows = _c.defaultdict(list)
        for g in gcs:
            if g['m_maxSize']['x'] < 100 and g['m_location']['height'] <= 3: rows[g['m_location']['y']].append(g)
        full = max(g['m_location']['x'] + g['m_location']['width'] for g in gcs)    # the layout's own width in columns
        hit = [gs for gs in rows.values() if len(gs) >= 2 and sum(g['m_location']['width'] for g in gs) >= full]
        if not hit: continue
        for gs in hit:
            for g in gs: g['m_maxSize']['x'] = 100; tiles += 1
        o.save_typetree(tt); comps += 1
    print('wide-screen tile rows may widen:', comps, 'layouts,', tiles, 'tiles')
    # Bottom rows that stop part-way across (Club Vision, Staff search, squad and scouting reports, agent and contract cards...):
    # the tiles are spread over the whole row, in proportion to their own widths, and may grow from there.
    def spread(gs, full):
        gs = sorted(gs, key=lambda g: g['m_location']['x']); tot = sum(g['m_location']['width'] for g in gs); x = 0
        for i, g in enumerate(gs):
            w = full - x if i == len(gs) - 1 else round(g['m_location']['width'] * full / tot)
            g['m_location']['x'] = x; g['m_location']['width'] = w; g['m_maxSize']['x'] = 100; x += w
    rows_done = 0
    for n, o in objs.items():
        if 'Composition' not in n: continue
        tt = o.read_typetree(); gcs = tt.get('m_gridComponents') or []
        if not gcs: continue
        bar = n in ('StaffSearchReportBottomBarGridComposition', 'UnemployedStaffSearchReportBottomBarGridComposition')
        if not bar and tt.get('m_gridBreakpoint') not in (2, 3): continue
        full = 20 if bar else max(g['m_location']['x'] + g['m_location']['width'] for g in gcs)
        ybot = max(g['m_location']['y'] for g in gcs)
        gs = sorted([g for g in gcs if g['m_location']['y'] == ybot], key=lambda g: g['m_location']['x'])
        if len(gs) < 2 or any(g['m_location']['height'] > 3 or g['m_maxSize']['x'] >= 100 for g in gs): continue
        if any(g not in gs and g['m_location']['y'] + g['m_location']['height'] > ybot for g in gcs): continue
        if gs[0]['m_location']['x'] != 0 or any(a['m_location']['x'] + a['m_location']['width'] != b['m_location']['x'] for a, b in zip(gs, gs[1:])): continue
        if full - sum(g['m_location']['width'] for g in gs) < 4: continue
        spread(gs, full); o.save_typetree(tt); rows_done += 1
    print('part-width bottom rows spread across:', rows_done)
    # Data Hub > Key Findings (large layout): General Performance becomes the team profile (attacking and defending stats in
    # one pizza, all three written summaries beside it) across the full width and six rows high; the separate Team
    # Attacking and Team Defending tiles, whose stats and summaries it now carries, go.
    o = objs.get('DataHubKeyFindingsGridComposition-Large') if KEY_FINDINGS_FOLD else None
    if o:
        tt = o.read_typetree(); by = {g['m_elementID']: g for g in tt['m_gridComponents']}
        if sorted(by) == sorted(['KeyFindingsSummary', 'GeneralPerformance', 'TeamAttacking ', 'TeamDefending', 'KeyFindingsDynamicData']):
            gp = by['GeneralPerformance']; gp['m_location'] = {'x': 0, 'y': 1, 'width': 20, 'height': 6}; gp['m_maxSize']['y'] = 6; gp['m_minSize']['y'] = 6
            for c in gp['m_gridElementConfigs']: c['Size'] = {'x': 20, 'y': 6}
            by['KeyFindingsDynamicData']['m_location']['y'] = 7
            gone = ('TeamAttacking ', 'TeamDefending')
            tt['m_gridComponents'] = [g for g in tt['m_gridComponents'] if g['m_elementID'] not in gone]
            tt['m_placementBindings'] = [b for b in tt['m_placementBindings'] if b['m_elementID'] not in gone]
            o.save_typetree(tt); print('key findings: team profile 20x6, attacking/defending tiles folded into it')
        else: print('SKIP: key findings layout not the one this was written for', sorted(by))
    elif KEY_FINDINGS_FOLD: print('SKIP: no DataHubKeyFindingsGridComposition-Large')
    # Match day > Team News: the three panels (opposition changes, team sheet, staff advice) span the screen instead of
    # sitting in the middle 16 of 20 columns; the opposition panel is wide enough for players' full positions.
    o = objs.get('TeamNewsPanelGridComposition-Large')
    if o:
        tt = o.read_typetree(); lay = {'OppositionTeamChanges': (0, 5), 'DisplayMatchSquad': (5, 10), 'StaffAdvice': (15, 5)}
        for g in tt['m_gridComponents']:
            if g['m_elementID'] in lay:
                g['m_location']['x'], g['m_location']['width'] = lay[g['m_elementID']]; g['m_maxSize']['x'] = 100
        o.save_typetree(tt); print('team news panels: 5 / 10 / 5 columns')
    else: print('SKIP: no TeamNewsPanelGridComposition-Large')
    # Match day > Team Talk: the player table is 12 columns wide instead of 8, so Body Language and Form are not cut off.
    o = objs.get('TeamTalkCardGridComposition')
    if o:
        tt = o.read_typetree()
        for g in tt['m_gridComponents']:
            if g['m_elementID'] == 'TeamTalk': g['m_location']['width'] = 12; g['m_maxSize']['x'] = 100
        o.save_typetree(tt); print('team talk: 12 columns')
    else: print('SKIP: no TeamTalkCardGridComposition')
    save(env, name)

def patch(src, out):
    """read the original bundles from src, write the patched ones to out"""
    global SRC, OUT
    SRC, OUT = src, out
    os.makedirs(OUT, exist_ok=True)
    table_views(); ui_trees(); global_trees(); tile_layouts()

if __name__ == '__main__':
    if len(sys.argv) != 3: sys.exit(__doc__)
    patch(sys.argv[1], sys.argv[2])
