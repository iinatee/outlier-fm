"""The Player Database's views: fourteen of Outlier's own in place of FM's sixteen, and the columns FM doesn't have.

Nathan, 23 Dec 2026 19:49: "just watch the position rows. Implement a range of new custom views instead of the existing FM views to
better display relevant data for each - add our own columns if ones we want aren't available"; 19:57 he chose "Build all as drawn".

What is made here:
 * TABLE_VIEWS: a new table view for each of VIEWS, and FM's list for the Player Database (PlayerSearchResultsViewCollection) holds
   them in place of its own. FM's own views stay as they are: the shortlist, Scout Priorities, recommendations and focuses use
   them too. A player's saved views are files of FM's on the PC with columns of their own; nothing here touches them;
 * TABLE_FACTORIES: a row for each column in COLUMNS. A row is data only: what FM sorts by, the values it hands the cell, the cell.
   FM can't sort by a sum of two of its figures, so those columns don't sort; nor do the eight areas, which FM shows only for a
   player whose attributes are all known (sorting would tell the hidden ones);
 * GAMEWORLD: five cells. FM finds a cell by a number in its catalog, so a new one can't be added: five of FM's that no table, page
   or tile uses are written over (CELLS). The cell with the position over the role gets both lines whole in a 30-unit row.

The plugin (OwnColumns.cs, OwnRule.cs) writes what FM has no words or no sum for: the names of the views, the headings, and the
sums, out of FM's own figures, which each cell holds unseen. FM's words nearest to a name stand until then.

Widths are in units, for Nathan's table (2,008 with the tick column's 44, at 21:9). A narrower table leaves the columns in `drop`
out, the first named first (fmtable.py).

`python playerviews.py` writes plugin/Outlier/data/views.txt, the names and headings the plugin reads; tests/test_playerviews.py
checks that it is up to date. Imported at the end of patches.py."""
import copy
import os

import finances
from engine import GAMEWORLD, GLOBAL, GP_T, TABLE_FACTORIES, TABLE_VIEWS, Tree, patch, vs
from negotiation import _bare, _kind
from navigation import _new_object, _preload
from overview import TYPES, Build, _fn, _swap_arg
from pitch import Inline
from popup import Unexpected, _cut, _data, _open, _set

COLLECTION = 'PlayerSearchResultsViewCollection'
FACTORY = 'PlayerTableFactory'
FIRST_ID = 0x4F4C525649450000        # 'OLRVIE': the views' object numbers, one after the other
UID = 1812000001

# FM's type numbers for a value handed to a cell
VALUE_RANGE, ATTRIBUTE, STAR_RANGE, CONTRACT, PAIR = 1833455689, 1096043091, 1398035015, 1668247156, 1513318467
PERSON = TYPES['person']

# ---------------------------------------------------------------- the cells: ours -> FM's unused one that is written over
CELLS = {
    'area': ('PlayerAbilityCellWithBorder', '550f84322fd82eb4e91ed42c0c7af3f0'),
    'sum': ('StandardLabelCellColouredTextNegativePositive', '217262d10587ed2448aa86d052e34656'),
    'grow': ('StandardDataDisplayCellValueRange', '518f7f0ba435600488f7903468885b9c'),
    'cost': ('WageCashCell', '6d8a39e7b2fd7924db0b38213493e349'),
    'demand': ('StandardLabelCellCashShort_reg14px-bold', '09f442a0c8c9eec4aa6a94e4c05d70ef'),
}
STARS = 'stats-star ratings'      # FM's stars, with its own question whether there are any
LABEL_CELL = '275b9570'      # FM's plain text cell (the first of its number; the rest is read from FM's own rows)

# ---------------------------------------------------------------- the columns FM doesn't have
# id: (heading, FM's nearest words (never 0: 0.19 left those columns without a heading), sorted by, best first, cell or None for FM's plain text, {name: (path, type)})
SPIDER = 'binding.SpiderChartAttributes.'
AREAS = {'defending': ('Defending', 24883, 'AttributeDefending'), 'physical': ('Physical', 24826, 'AttributePhysical'),
         'speed': ('Speed', 41378, 'AttributeSpeed'), 'vision': ('Vision', 31634, 'AttributeVision'),
         'attacking': ('Attacking', 24856, 'AttributeAttacking'), 'technical': ('Technical', 24853, 'AttributePolygonTechnical'),
         'aerial': ('Aerial', 25076, 'AttributesOutfieldAerial'), 'mental': ('Mental', 24838, 'AttributeMentals')}
COLUMNS = {
    'olr-time-left': ('Time left', 43899, 'binding.fullcontract.enddate', 0, None,
                      {'binding': ('binding.fullcontract.ContractTimeRemainingDecription', 0)}),
    'olr-clubs': ('Clubs interested', 25152, 'binding.ActiveInterestedClubsCount', 0, None,
                  {'binding': ('binding.ActiveInterestedClubsCount', 0)}),
    'olr-demand': ('Wage demand', 14633, 'binding.scoutedmaxwage.SortValue', 0, 'demand',
                   {'low': ('binding.scoutedminwage', PAIR), 'high': ('binding.scoutedmaxwage', PAIR)}),
    'olr-cost': ('First-year cost', 45617, '', 0, 'cost',
                 {'range': ('binding.TransferValueRange', VALUE_RANGE), 'high': ('binding.scoutedmaxwage', PAIR),
                  'wage': ('binding.ContextContractWeeklyWage', PAIR)}),
    'olr-grow': ('Room to grow', 11830, '', 0, 'grow',
                 {'now': ('binding.currentabilitystarrange', STAR_RANGE), 'later': ('binding.potentialabilitystarrange', STAR_RANGE)}),
    'olr-npxgxa': ('npxG+xA /90', 24135, '', 0, 'sum',
                   {'one': ('binding.nonpenaltyexpectedgoalsper90.propertyvalue', 0),
                    'two': ('binding.expectedassistsper90.propertyvalue', 0)}),
}
COLUMNS.update({f'olr-area-{k}': (h, fm, '', 0, 'area', {'player': ('binding', PERSON), 'area': (SPIDER + p, PAIR)})
                for k, (h, fm, p) in AREAS.items()})

# ---------------------------------------------------------------- the views
CS = 'chalkboard-stats-'
TICK, WIDE = 44, 2008                # FM's tick column; Nathan's table with it


def a(*names, w=44):
    """attributes, by FM's name for each and the drawing's short heading"""
    return [('attribute-' + SHORT[n], w, n) for n in names]


SHORT = {'Cor': 'corners', 'Cro': 'crossing', 'Dri': 'dribbling', 'Fin': 'finishing', 'Fir': 'first-touch', 'Fre': 'free-kicks',
         'Hea': 'heading', 'Lon': 'long-shots', 'LTh': 'long-throws', 'Mar': 'marking', 'Pas': 'passing', 'Pen': 'penalty-taking',
         'Tck': 'tackling', 'Tec': 'technique', 'Agg': 'aggression', 'Ant': 'anticipation', 'Bra': 'bravery', 'Cmp': 'composure',
         'Cnt': 'concentration', 'Dec': 'decisions', 'Det': 'determination', 'Fla': 'flair', 'Ldr': 'leadership', 'OtB': 'movement',
         'Pos': 'positioning', 'Tea': 'teamwork', 'Vis': 'vision', 'Wor': 'work-rate', 'Acc': 'acceleration', 'Agi': 'agility',
         'Bal': 'balance', 'Jum': 'jumping-reach', 'Nat': 'natural-fitness', 'Pac': 'pace', 'Sta': 'stamina', 'Str': 'strength',
         'Ref': 'reflexes', 'Han': 'handling', '1v1': 'one-on-ones', 'Aer': 'aerial-reach', 'Cmd': 'command-of-area',
         'Com': 'communication', 'Kic': 'kicking', 'Thr': 'throwing'}

INF, NAME = ('inf-recruitment', 48, None), ('portrait-name', 206, None)
NATION, CLUB = ('nation-small-player-search', 78, None), ('club-player-search', 172, None)
POSITION, ROLE, AGE = ('position', 134, None), ('scouted-best-role-ip', 194, 'Best role'), ('age', 44, None)
ABILITY, POTENTIAL = ('current-ability-stars', 104, 'Ability'), ('potential-ability-stars', 104, 'Potential')
VALUE, WAGE = ('transfer-value', 146, 'Value'), ('context-contract-weekly-wage', 98, 'Wage')
RATING, APPS = ('average-rating', 66, 'Rating'), ('stats-overall-appearances', 68, 'Apps')
SAYS, LEFT = ('recommendation-short-text', 178, 'Recommendation'), ('olr-time-left', 106, None)
CHARACTER, HEIGHT = ('personality', 142, None), ('height', 64, 'Height')
SUM = ('olr-npxgxa', 84, None)


def goals(w=48): return ('goals', w, 'Goals')
def assists(w=52): return ('stats-overall-assists', w, 'Assists')
def per90(stat, w, words): return (CS + stat + '-per90', w, words)
def ratio(stat, w, words): return (CS + stat, w, words)


NPXG, XA = ('non-penalty-expected-goals-per90', 66, 'npxG /90'), ('expected-assists-per90', 56, 'xA /90')
TACKLES, TACKLE_WON = per90('tackles-completed', 74, 'Tackles /90'), ratio('tackle-completion-ratio', 64, 'Tackle %')
WON, INTERCEPT = per90('possession-won', 60, 'Won /90'), per90('interceptions', 58, 'Int. /90')
FORWARD, KEY = per90('progressive-passes', 86, 'Prog. pass /90'), per90('key-passes', 78, 'Key pass /90')
CROSSES, DRIBBLES, SHOTS = per90('crosses-attempted', 74, 'Crosses /90'), per90('dribbles-made', 76, 'Dribbles /90'), per90('shots', 64, 'Shots /90')
HEADERS = ratio('headers-won-ratio', 68, 'Header %')


# How a column stands (Nathan 24 Dec, on 0.20: "Column alignment tidying (where appropriate) and formatting would be nice"). One rule in
# every view: figures stand in the middle under a heading in the middle and keep their width; words, stars and money start at the left
# under a heading at the left; the value's tag is as wide as its column. Room that is left goes to the words, by weight, where long
# names, positions and roles were cut off; it used to be shared out over all columns, which made wide gaps between figures.
WORDS = {'portrait-name': 3, 'club-player-search': 2, 'position': 3, 'scouted-best-role-ip': 1, 'recommendation-short-text': 1,
         'personality': 1, 'transfer-status': 1, 'scouted-strongest-area-of-game': 1,
         'scouted-weakest-area-of-game': 1, 'knowledge': 1, 'second-nationality': 1, 'preferred-foot': 0, 'days-since-last-scouted': 0,
         'work-permit-required': 0, 'olr-time-left': 0}
MONEY = ('asking-price', 'min-fee-release-clause', 'context-contract-weekly-wage', 'olr-demand', 'olr-cost', 'scouting-costs')
DRAWN = ('inf-recruitment', 'nation-small-player-search', 'current-ability-stars', 'potential-ability-stars', 'tactical-effectiveness-gauge', 'club-form')
TAG = 'transfer-value'
GAP = ('club-player-search', 'position')      # long ones ran up to the next column's words


def stands(c):
    """mid: a figure; tag: the value; gap: words that keep clear of the next column; left: the rest. Then whether its letters, a size smaller in FM's cell, come up to the row's"""
    how = 'tag' if c == TAG else 'gap' if c in GAP else 'left' if c in WORDS or c in MONEY or c in DRAWN else 'mid'
    return how, c == 'scouted-best-role-ip' or c.endswith('per90')      # FM's cells for these (RoleValueTextCell, StandardFractionLabelCell)


# Two of FM's columns that look right for the list and are not (seen in FM 24 Dec: dashes for nearly everyone). home-grown-status is for
# the reader's own club's rules. form is LastFiveMatchesForm, which FM asks with a team, the reader's own; club-form asks without one and
# is what FM's national squads show, whose players are at other clubs.
NOT_FOR_STRANGERS = ('home-grown-status', 'form')


def view(name, fm, columns, drop, line=False):
    """name: what the menu says; fm: FM's words nearest to it; columns in order after the status and the player: (id, width, our
    heading or None for FM's); drop: what a narrower table leaves out, the first named first; line: a line above it in the menu"""
    return {'name': name, 'fm': fm, 'columns': [INF, NAME] + columns, 'drop': drop, 'line': line}


def _ids(*columns): return [c[0] for c in columns]


VIEWS = [
    view('Overview', 15278, [NATION, CLUB, ('position', 154, None), ROLE, AGE, ABILITY, POTENTIAL, ('tactical-effectiveness-gauge', 92, 'Fits tactic'), RATING,
                             APPS, goals(), assists(), VALUE, WAGE, LEFT, SAYS],
         _ids(assists(), goals(), APPS, NATION, LEFT, ('tactical-effectiveness-gauge',), RATING, WAGE, ROLE, SAYS)),
    view('Transfers', 18425, [CLUB, POSITION, AGE, ABILITY, VALUE, ('asking-price', 94, 'Asking price'),
                              ('min-fee-release-clause', 88, 'Release clause'), WAGE[:1] + (96, 'Wage'), ('olr-demand', 116, None), ('olr-cost', 100, None), LEFT,
                              ('olr-clubs', 86, None), ('transfer-status', 135, 'Transfer status'), ('work-permit-required', 96, 'Work permit'), SAYS],
         _ids(('work-permit-required',), ('olr-clubs',), ('transfer-status',), WAGE, ('min-fee-release-clause',), SAYS)),
    view('Prospects', 25079, [NATION, CLUB, POSITION, ROLE, AGE, ABILITY, POTENTIAL, ('olr-grow', 96, None), CHARACTER,
                              ('attribute-determination', 56, 'Determ.'), ('attribute-work-rate', 62, 'Work rate'),
                              APPS, goals(), assists(), RATING, VALUE, LEFT],
         _ids(NATION, assists(), goals(), APPS, RATING, LEFT, ROLE, ('attribute-work-rate',))),
    view('Scouting', 36181, [CLUB, POSITION, AGE, ('knowledge', 150, 'Knowledge'), ('days-since-last-scouted', 114, 'Last scouted'), ABILITY,
                             POTENTIAL, ROLE, ('scouted-strongest-area-of-game', 134, 'Strongest area'),
                             ('scouted-weakest-area-of-game', 134, 'Weakest area'), CHARACTER, ('scouting-costs', 90, 'Scouting cost'), SAYS],
         _ids(ROLE, ('scouting-costs',), CHARACTER, ('scouted-weakest-area-of-game',), ('scouted-strongest-area-of-game',))),
    view('Form', 25940, [CLUB, POSITION, AGE, APPS, ('stats-minutes', 66, 'Minutes'), goals(50), assists(54), NPXG, XA, SUM,
                         ('expected-goals-overperformance', 84, 'G minus xG'), ('club-form', 86, 'Last five'), RATING,
                         ('stats-player-of-the-match', 82, 'Best player'), ('injuries-percent-missed-text', 98, 'Season missed'), VALUE, SAYS],
         _ids(SAYS, ('injuries-percent-missed-text',), ('stats-player-of-the-match',), ('expected-goals-overperformance',), XA, NPXG)),
    view('Profile', 24646, [CLUB, ('position', 186, None), ROLE, AGE] + [(f'olr-area-{k}', 72, None) for k in AREAS]
         + [HEIGHT, ('preferred-foot', 138, 'Foot'), CHARACTER, VALUE],
         _ids(CHARACTER, ROLE, ('preferred-foot',), HEIGHT, VALUE)),
    view('Goalkeepers', 24866, [CLUB, AGE, ABILITY, POTENTIAL, per90('expected-goals-prevented', 92, 'Goals prev. /90'),
                                ratio('save-ratio', 62, 'Save %'), ratio('expected-save-percentage', 78, 'Expected %'),
                                ('stats-conceded-per90', 86, 'Conceded /90'), ('stats-clean-sheets-per90', 98, 'Clean sheets /90'),
                                ratio('pass-completion-ratio', 62, 'Pass %')]
         + a('Ref', 'Han', '1v1', 'Aer', 'Cmd', 'Com', 'Kic', 'Thr', 'Pos', 'Cnt', 'Agi', w=50) + [VALUE],
         _ids(ratio('pass-completion-ratio', 0, ''), ('stats-clean-sheets-per90',), ('stats-conceded-per90',),
              ratio('expected-save-percentage', 0, ''), *a('Agi', 'Cnt', 'Thr', 'Kic')), line=True),
    view('Centre-backs', 24883, [CLUB, POSITION, AGE, ABILITY, WON, HEADERS, TACKLE_WON, INTERCEPT, per90('blocks', 68, 'Blocks /90'),
                                 per90('clearances', 64, 'Clear. /90'), FORWARD]
         + a('Mar', 'Tck', 'Hea', 'Pos', 'Ant', 'Dec', 'Pas', 'Jum', 'Str', 'Pac') + [('height', 58, 'Height'), VALUE, LEFT],
         _ids(LEFT, per90('clearances', 0, ''), per90('blocks', 0, ''), HEIGHT, WON, FORWARD, INTERCEPT, *a('Pas', 'Dec'), HEADERS)),
    view('Full-backs', 24855, [CLUB, POSITION, AGE, ABILITY, TACKLES, TACKLE_WON, INTERCEPT, FORWARD, CROSSES, XA, DRIBBLES,
                              per90('sprints', 64, 'Sprints /90')]
         + a('Cro', 'Dri', 'Mar', 'Tck', 'Pos', 'Tea', 'Wor', 'Pac', 'Acc', 'Sta') + [VALUE, LEFT],
         _ids(LEFT, per90('sprints', 0, ''), FORWARD, XA, INTERCEPT, DRIBBLES, TACKLE_WON, *a('Tea', 'Acc'), CROSSES)),
    view('Midfielders', 24862, [CLUB, POSITION, AGE, ABILITY, WON, TACKLES, FORWARD, ratio('pass-completion-ratio', 62, 'Pass %'), KEY, XA,
                                per90('pressures-attempted', 82, 'Pressures /90')]
         + a('Pas', 'Fir', 'Tec', 'Tck', 'Vis', 'Dec', 'Pos', 'Tea', 'Wor', 'Sta', 'Cmp') + [VALUE, LEFT],
         _ids(LEFT, per90('pressures-attempted', 0, ''), XA, TACKLES, ratio('pass-completion-ratio', 0, ''), KEY, *a('Cmp', 'Tea', 'Fir'), WON)),
    view('Wingers', 24891, [CLUB, POSITION, AGE, ABILITY, NPXG, XA, SUM, DRIBBLES, KEY, CROSSES, SHOTS]
         + a('Dri', 'Cro', 'Fin', 'Fir', 'Tec', 'Fla', 'OtB', 'Vis', 'Acc', 'Pac', 'Agi') + [VALUE, LEFT],
         _ids(LEFT, SHOTS, CROSSES, XA, NPXG, KEY, *a('Agi', 'Fir', 'Fla'), DRIBBLES)),
    view('Strikers', 24856, [CLUB, POSITION, AGE, ABILITY, ('stats-goals-per90', 66, 'Goals /90'), NPXG, SHOTS,
                            ratio('shots-on-target-ratio', 78, 'On target %'), ratio('converstion-rate', 66, 'Scored %'), SUM,
                            ratio('headers-won-ratio', 66, 'Header %')]
         + a('Fin', 'Fir', 'Hea', 'Tec', 'Cmp', 'OtB', 'Ant', 'Dec', 'Acc', 'Pac', 'Str') + [VALUE, LEFT],
         _ids(LEFT, HEADERS, ratio('shots-on-target-ratio', 0, ''), SHOTS, NPXG, ratio('converstion-rate', 0, ''), *a('Dec', 'Ant', 'Fir', 'Cmp', 'Tec'))),
    view('Attributes', 17113, [POSITION, AGE]
         + a('Cor', 'Cro', 'Dri', 'Fin', 'Fir', 'Fre', 'Hea', 'Lon', 'LTh', 'Mar', 'Pas', 'Pen', 'Tck', 'Tec',
             'Agg', 'Ant', 'Bra', 'Cmp', 'Cnt', 'Dec', 'Det', 'Fla', 'Ldr', 'OtB', 'Pos', 'Tea', 'Vis', 'Wor',
             'Acc', 'Agi', 'Bal', 'Jum', 'Nat', 'Pac', 'Sta', 'Str', w=37) + [VALUE],
         _ids(VALUE, *a('LTh', 'Pen', 'Cor', 'Fre', 'Ldr', 'Agg', 'Nat', 'Bra', 'Lon', 'Bal', 'Fla', 'Agi', 'Cnt')), line=True),
    view('International', 24816, [NATION, ('second-nationality', 120, 'Second nation'), CLUB, POSITION, AGE, ('international-caps', 50, 'Caps'),
                                  ('international-goals', 54, 'Goals'), ('international-caps-season', 86, 'Caps, season'),
                                  ('international-average-rating', 64, 'Rating'), ('international-youth-caps', 76, 'Youth caps'),
                                  ('international-youth-goals', 78, 'Youth goals'), ('work-permit-required', 110, 'Work permit'),
                                  ABILITY, POTENTIAL, VALUE, SAYS],
         _ids(('international-youth-goals',), ('international-caps-season',), POTENTIAL, ('work-permit-required',),
              SAYS, ('international-youth-caps',))),
]


def priorities(v):
    """{column: FM's m_priority}: 0 is always there, the highest goes first"""
    n = len(v['drop'])
    return {c: n - v['drop'].index(c) if c in v['drop'] else 0 for c, *_ in v['columns']}


# ---------------------------------------------------------------- the views, in FM's list
def _column_like(ctx):
    """{column: FM's own entry for it}, a search result view's before another's; and one plain entry"""
    out = {}
    for n in sorted(ctx.objs, key=lambda n: (not n.startswith('SearchResultsTable') or 'Phone' in n or 'FMC' in n, n)):
        try: tt = ctx.objs[n].read_typetree()
        except Exception: continue
        for c in (tt.get('m_tableView') or {}).get('m_tableConfig') or []: out.setdefault(c['m_columnID'], c)
    return out


@patch(TABLE_VIEWS, 'Player Database: fourteen views of our own in place of FM\'s sixteen')
def views(ctx):
    if COLLECTION not in ctx.objs or 'SearchResultsTableOverview' not in ctx.objs: print(f'SKIP: {COLLECTION} not found'); return None
    # the columns of our own have to be there too: both halves or neither
    if FACTORY not in ctx.other(TABLE_FACTORIES): print('SKIP: Player Database views: no table factory for their columns'); return None
    like = ctx.objs['SearchResultsTableOverview']; base = like.read_typetree(); fm = _column_like(ctx)
    plain = next(c for c in base['m_tableView']['m_tableConfig'] if c['m_columnID'] == 'age')
    rows = {r['m_id'] for r in ctx.other(TABLE_FACTORIES)[FACTORY].read_typetree()['m_rowData']}
    missing = {c for v in VIEWS for c, *_ in v['columns']} - rows - set(COLUMNS)
    if missing: print('SKIP: Player Database views: FM has no column', sorted(missing)); return None
    shelf = ctx.objs[COLLECTION]; list_ = shelf.read_typetree(); old = list_['m_tableViewSettings']
    if len(old) < 2 or any(set(e) != set(old[0]) for e in old): print('SKIP: Player Database views: the list has other fields now'); return None
    added, entries = [], []
    for i, v in enumerate(VIEWS):
        tt = copy.deepcopy(base); tt['m_Name'] = 'OlrPlayers' + v['name'].replace('-', ''); tv = tt['m_tableView']
        tv['m_viewName'] = {'GameID': v['fm']}; tv['m_tableConfig'] = []; pr = priorities(v)
        for cid, w, _ in v['columns']:
            c = copy.deepcopy(fm.get(cid, plain)); c['m_columnID'] = cid; m = c['m_columnMetadata']
            m.update({'m_widthOverride': float(w), 'm_minWidthOverride': float(w), 'm_growWeight': float(WORDS.get(cid, 0)), 'm_priority': pr[cid], 'm_required': 0,
                      'm_applicableBreakpoints': -1, 'm_alternateGroup': '', 'm_titleTranslationIdOverride': {'GameID': 0}, 'm_takesInitialFocus': 0,
                      'm_sortingDisabled': int(cid in COLUMNS and not COLUMNS[cid][2])})
            # FM's condition on "config.UseFMCBaseLayer" (the console game) is not for this list
            m['m_optionalConditions'] = [o for o in m['m_optionalConditions'] if o['m_path']['m_path'] != 'config.UseFMCBaseLayer']
            tv['m_tableConfig'].append(c)
        o = _new_object(ctx.env, like, FIRST_ID + i); o.save_typetree(tt); added.append({'m_FileID': 0, 'm_PathID': o.path_id})
        e = copy.deepcopy(old[0])
        e.update({'debug_name': '', 'name': v['name'], 'ChildList': [], 'Disable': 0, 'AddSpacerBefore': int(v['line']), 'DisplayValue': {'GameID': v['fm']},
                  'PropertyValue': dict(added[-1]), 'Requirement': {'m_FileID': 0, 'm_PathID': 0}})
        entries.append(e)
    # what FM's folders held goes with them; the columns' menu keeps its own
    gone = {k['rid'] for e in old for k in e['ChildList']}
    list_['m_tableViewSettings'] = entries
    list_['references'] = dict(list_['references'], RefIds=[r for r in list_['references']['RefIds'] if r['rid'] not in gone])
    shelf.save_typetree(list_)
    bundle = next(o for o in ctx.env.objects if o.type.name == 'AssetBundle'); ab = bundle.read_typetree()
    _preload(ab, shelf.path_id, added); bundle.save_typetree(ab)
    return f'{len(VIEWS)} views, {sum(len(v["columns"]) for v in VIEWS)} columns'


# ---------------------------------------------------------------- the columns
@patch(TABLE_FACTORIES, 'Player tables: columns FM has the figures for and no column')
def columns(ctx):
    o = ctx.objs.get(FACTORY)
    if not o: print(f'SKIP: {FACTORY} not found'); return None
    tt = o.read_typetree(); rows = tt['m_rowData']; by = {r['m_id']: r for r in rows}
    if set(COLUMNS) & set(by) or 'personality' not in by: print('SKIP: the columns are there already, or FM\'s have changed'); return None
    base = by['personality']
    if not base['m_uxmlRef']['m_AssetGUID'].startswith(LABEL_CELL): print('SKIP: FM\'s plain text cell is another one now'); return None
    for cid, (_, fm, sort, up, cell, values) in COLUMNS.items():
        r = copy.deepcopy(base); like = r['m_valueBindings'][0]
        r.update({'m_id': cid, 'm_translationID': {'GameID': fm}, 'm_hintID': {'GameID': -1}, 'm_sortBinding': {'m_path': sort}, 'm_sortBindingPlugin': 0,
                  'm_sortAscending': up, 'm_defaultWidth': 80.0, 'm_minimumWidth': 44.0, 'm_allowWidthAutoResizing': 1, 'm_valueBindings': [], 'm_footerValueBindings': []})
        for name, (path, kind) in values.items():
            b = copy.deepcopy(like); b.update({'from': name, 'to': {'m_path': path}, 'type': {'id': kind}}); r['m_valueBindings'].append(b)
        if cell: r['m_uxmlRef'] = dict(r['m_uxmlRef'], m_AssetGUID=CELLS[cell][1])
        rows.append(r)
    o.save_typetree(tt)
    return f'{len(COLUMNS)} columns'


# ---------------------------------------------------------------- the cells
TEXT = ('body-md', 'content-no-wrap', 'content-ellipsis', 'global-text-primary')
CELL_ROOT = ['data_display-table-cell-default-default-type-1---text-basic-space-regular-accent-false-orientation-default-selected-false', 'height-auto']
HOST, SHOWN, THERE = 'olr-own', 'olr-own-text', 'olr-own-there'      # the names the plugin looks for (OwnColumns.cs)


class Cell:
    """one of FM's unused cells, emptied down to the element that says which values it takes"""

    def __init__(self, ctx, build, name, *values):
        self.b, self.t = build, _open(ctx, name); t = self.t; build.t = t; n = _open(ctx, 'StandardFractionLabelCell')
        self.number = n, next(r for r in n.refs if _kind(n, r) == 'BindableSwitchElement')
        roots = [r for r in t.refs if (t.refs[r].get('data') or {}).get('m_FullTypeName', '').endswith('.BindingExpect') and t.sd(t.refs[r])]
        if len(roots) != 1: raise Unexpected(f'{name}: {len(roots)} elements that name its values')
        self.root = roots[0]; d = _data(t, self.root); like = d['Parameters'][0]; self.ink = Inline(ctx, t)
        for k in list(t.children(self.root)): _cut(t, k)
        d['Parameters'] = [dict(copy.deepcopy(like), name=v, type={'id': 0}, isOptional=1) for v in values]
        t.refs[self.root]['data'].update({'m_Classes': list(CELL_ROOT), 'm_RuleIndex': -1})
        self.host = _bare(t, build.head, build.head.plain_ve()['rid'], self.root, build._id(), ['row-direction-normal-full-width-no-grow'])
        _set(t, self.host, name=HOST, pickingMode=1)
        t.refs[self.host]['data']['m_RuleIndex'] = -1

    def shown(self):
        """the text the plugin writes: empty until then"""
        r = self.b.words(self.host, ' ', *TEXT); _set(self.t, r, name=SHOWN, pickingMode=1); return r

    def unseen(self, parent, name, rid):
        """one of FM's figures the plugin reads: it takes no room and is not drawn"""
        _set(self.t, rid, name=name, pickingMode=1); self.ink.put(rid, position='absolute', visibility='hidden'); return rid

    def if_there(self, path):
        """what is in it is made once path holds something; it is named, as FM makes a switch's sides in the order it needs them"""
        none, there = self.b.when(self.host, path, 'olr-ov-none', inner=())
        return self._named(none, there, path)

    def if_number(self, path):
        """the same for a plain figure, where 0 is one too: as FM's cell for figures with decimals asks it, which has the figure first"""
        rid = _bare(self.t, *self.number, self.host, self.b._id(), []); f = _fn(_data(self.t, rid)['Binding'])
        f['m_argumentBytes'] = list(_swap_arg(bytes(f['m_argumentBytes']), GP_T, b'\x01' + vs(path.encode())))
        there, none = self.b._either(rid, ()); return self._named(none, there, path)

    def if_stars(self, ctx, path):
        """the same for a range of stars, asked as FM's own star cell asks it (its first side draws the stars): the plain switch never saw
        one, so Room to grow was a dash for players whose stars stood beside it (Nathan's test save, 24 Dec)"""
        t = Tree(ctx.other(GLOBAL)[STARS]); at = [r for r in t.refs if _kind(t, r) == 'BindableSwitchElement']
        if len(at) != 1: raise Unexpected(f'{STARS}: {len(at)} switches')
        rid = _bare(self.t, t, at[0], self.host, self.b._id(), []); f = _fn(_data(self.t, rid)['Binding']); a = bytes(f['m_argumentBytes'])
        for i, p in enumerate((path, path + '.MaxValue')): a = _swap_arg(a, GP_T, b'\x01' + vs(p.encode()), i)
        f['m_argumentBytes'] = list(a); there, none = self.b._either(rid, ()); return self._named(none, there, path)

    def _named(self, none, there, path):
        self.t.refs[self.t.refs[there]['data']['m_Parent']['rid']]['data']['m_Classes'] = []
        for r in (none, there): self.t.refs[r]['data']['m_Classes'] = []
        _set(self.t, there, name=THERE + '-' + path.split('.')[-1])
        return none, there

    def save(self): self.ink.save(); self.t.save()


@patch(GAMEWORLD, 'Player tables: the cells of our own columns')
def cells(ctx):
    try: b = Build(ctx, None)
    except Unexpected as e: print('SKIP: own table cells:', e); return None
    b.uid = UID; done = []
    # an area of the wheel: FM's own condition for the wheel, else a dash as in an attribute nobody knows
    c = Cell(ctx, b, CELLS['area'][0], 'player', 'area')
    none, there = c.if_there('player.HasFullKnowledgeOfPlayerAttributes')
    b.words(none, '-', 'body-md', 'global-text-secondary')
    _set(c.t, b.words(there, ' ', 'body-md-strong', 'content-no-wrap'), name=SHOWN, pickingMode=1)
    # FM's DisplayValuePair (its code, 23 Dec): asked for as a plain fraction it showed "fraction#1" (0.19). Which of the two holds the
    # figure, whole or not, its code doesn't say: the plugin takes the one that is 1 to 20
    for k, p in (('number', 'PropertyValue'), ('said', 'DisplayValue')): c.unseen(there, 'olr-in-' + k, b.text(there, 'area.' + p))
    done.append(c)
    # two figures and their sum
    c = Cell(ctx, b, CELLS['sum'][0], 'one', 'two'); c.shown()
    for k in ('one', 'two'):
        there = c.if_number(k)[1]; c.unseen(there, 'olr-in-' + k, b.words(there, '[%fraction#1-1.2]', values=(k,)))
    done.append(c)
    # potential less ability, in FM's half stars
    c = Cell(ctx, b, CELLS['grow'][0], 'now', 'later'); c.shown()
    for k in ('now', 'later'):
        there = c.if_stars(ctx, k)[1]; c.unseen(there, 'olr-in-' + k, b.words(there, '[%number#1]|[%number#2]', values=(k + '.MinValue', k + '.MaxValue')))
    done.append(c)
    # the asking price (else the top of the range) and a year of the most he would want (else of what he has now)
    c = Cell(ctx, b, CELLS['cost'][0], 'range', 'high', 'wage'); c.shown(); there = c.if_there('range')[1]
    c.unseen(there, 'olr-in-range', b.words(there, '[%cash#1]|[%cash#2]', values=(('range.AskingPrice', 'cash'), ('range.TransferValueRangeMaxValue', 'cash'))))
    for k in ('high', 'wage'): there = c.if_there(k)[1]; c.unseen(there, 'olr-in-' + k, b.text(there, k + '.DisplayValue'))
    done.append(c)
    # from the least to the most he would want
    c = Cell(ctx, b, CELLS['demand'][0], 'low', 'high'); c.shown()
    for k in ('low', 'high'): there = c.if_there(k)[1]; c.unseen(there, 'olr-in-' + k, b.text(there, k + '.DisplayValue'))
    done.append(c)
    for c in done: c.save()
    return f'{len(done)} cells'


LINES = 'PlayerScoutedBestPositionAndRoleCell'
# (margin above, below) of the position and of the role. FM's: 0 and -2, -2 and 0
LINE_GAPS = ((-2, -2.1), (-2.1, 0))


@patch(GAMEWORLD, 'Player tables: the position and the role under it clear of the row\'s edges')
def position_and_role(ctx):
    """two lines in FM's 30-unit row (Nathan's picture of 23 Dec): 3.7 units of room over the position, none under the role, whose
    g and y stood on the next row. The two lines come a unit closer and go up, so that there is about the same room over and under
    them. The letters keep their size."""
    t = _open(ctx, LINES); frame = t.named('frame')
    if len(frame) != 1 or len(t.children(frame[0])) != 2: print('SKIP: position and role: not two lines'); return None
    ink = Inline(ctx, t)
    for r, (over, under) in zip(t.children(frame[0]), LINE_GAPS): ink.put(r, margin_top=over, margin_bottom=under, flex_shrink=0)
    ink.save(); t.save()
    return '2 lines'


# ---------------------------------------------------------------- what the plugin reads
DATA = os.path.join('plugin', 'Outlier', 'data', 'views.txt')


def data():
    """view|FM's words|name, head|view or * for every table|column|heading, stand|column|how|its size brought up"""
    out = ['# Made by playerviews.py: python playerviews.py']
    out += [f'view|{v["fm"]}|{v["name"]}' for v in VIEWS]
    out += [f'head|*|{c}|{x[0]}' for c, x in COLUMNS.items()]
    out += [f'head|*|{c}|{h}' for c, h in finances.HEADS.items()]
    out += [f'head|{v["fm"]}|{c}|{h}' for v in VIEWS for c, _, h in v['columns'] if h]
    for c in sorted({c for v in VIEWS for c, *_ in v['columns']}):
        how, up = stands(c)
        if how != 'left' or up: out.append(f'stand|{c}|{how}|{int(up)}')
    return '\n'.join(out) + '\n'


if __name__ == '__main__':
    with open(os.path.join(os.path.dirname(os.path.abspath(__file__)), DATA), 'w', encoding='utf-8', newline='\n') as f: f.write(data())
    print('wrote', DATA)
