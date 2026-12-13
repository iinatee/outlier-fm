"""Screen reworks (thread "Rework portal, club and squad screens", 13 Dec 2026): Set Pieces, Around The World, Fixture
Schedule, Competitions, Youth Setup overview and Club Finances. Imported at the end of patches.py; styles in
skin/outlier/styles/rework.uss (classes olr-sp-*, olr-atw-*, olr-fx2-*, olr-cmp-*, olr-fin-*).

Every patch finds its targets by name, checks it is looking at the layout it was written for and prints SKIP otherwise.
"""
from engine import GAMEWORLD, GLOBAL, TABLE_VIEWS, TILE_LAYOUTS, Tree, patch
import copy, struct

# Copied from patches.py (this module is imported by patches.py, so it can't import from it without registering every
# patch twice).
STATIC_GRADIENT = '47578265f34902049a44904bda1f1db1'      # FM's StaticSIGradientColours visual function
_COLOR_ARG = b'SI.VisualScripting.ColorVisualArg'


def _rgba(hexrgb, a=1.0):
    h = hexrgb.lstrip('#'); return struct.pack('<4f', int(h[0:2], 16) / 255, int(h[2:4], 16) / 255, int(h[4:6], 16) / 255, a)


def _tag(t, rid, *classes):
    return sum(t.add_class(rid, c) for c in classes)


def _one(t, name, where):
    r = t.named(name)
    if len(r) != 1: print(f'SKIP: {where}: #{name} found {len(r)} times'); return None
    return r[0]


def _move(t, rid, parent, index=None):
    """move element rid under parent (at index, or last)"""
    old = t.refs[rid]['data']['m_Parent']['rid']
    t.refs[old]['data']['m_Children'] = [k for k in t.refs[old]['data']['m_Children'] if k['rid'] != rid]
    t.refs[rid]['data']['m_Parent'] = {'rid': parent}
    kids = t.refs[parent]['data']['m_Children']
    kids.insert(len(kids) if index is None else index, {'rid': rid})


# ---------------------------------------------------------------- Set Pieces
@patch(GAMEWORLD, 'Set Pieces: slate control strip, bigger pitch, boxed instruction groups')
def set_pieces_layout(ctx):
    """Set Pieces (Tactics > Set Pieces). FM's top strip (type, scenario, routine) is a purple gradient written into the
    layout as two fixed colours; both become Outlier slates. The strip, the pitch, the In/Out The Box panels and each
    instruction category (Aerial Threats, Creators...) are tagged so rework.uss can box them, line the labels up as one
    control strip, and give the routine pitch 760px instead of FM's 381px (seen 13 Dec: a narrow pitch beside two
    1,600px-wide lists)."""
    n = 0
    o = ctx.objs.get('OnThePitchSetPieceRoutineSelectBar')
    if not o: print('SKIP: OnThePitchSetPieceRoutineSelectBar not found'); return None
    tt = o.read_typetree(); grads = 0
    for r in tt['references']['RefIds']:
        f = (r.get('data') or {}).get('BindGradientFunc')
        if not isinstance(f, dict) or f['m_target']['m_guid'] != STATIC_GRADIENT: continue
        b = bytearray(f['m_inputs']['m_variable']['m_argumentBytes'])
        at = [i + len(_COLOR_ARG) for i in range(len(b)) if b[i:i + len(_COLOR_ARG)] == _COLOR_ARG]
        if len(at) != 2: continue
        for i, colour in zip(at, (_rgba('#1D2632'), _rgba('#161E28'))): b[i:i + 16] = colour
        f['m_inputs']['m_variable']['m_argumentBytes'] = list(b); grads += 1
    if grads != 1: print('SKIP: Set Pieces strip gradient is not the layout this was written for', grads); return None
    o.save_typetree(tt); n += 1
    t = Tree(o)
    bar = t.with_class('border-color-layout-modules-block-border-colour')
    if len(bar) == 1: n += _tag(t, bar[0], 'olr-sp-strip')
    for rid in t.with_class('heading-xsmall-14px'): n += _tag(t, rid, 'olr-sp-label')
    t.save()

    t = ctx.tree('OnThePitchSetPieceRoutineBlock')
    if not t: print('SKIP: OnThePitchSetPieceRoutineBlock not found'); return f'{n} changes'
    pitch = _one(t, 'Pitch', 'Set Pieces')
    if pitch: n += _tag(t, pitch, 'olr-sp-pitch')
    sc = [r for r in t.refs if (t.refs[r].get('data') or {}).get('m_FullTypeName', '').endswith('SIScrollView')]
    if len(sc) == 1:
        panel = t.refs[sc[0]]['data']['m_Parent']['rid']
        n += _tag(t, panel, 'olr-sp-panel')
    for name in ('intheboxcontainer', 'outheboxcontainer'):
        r = _one(t, name, 'Set Pieces')
        if r: n += _tag(t, r, 'olr-sp-group')
    for r in t.named('layout-divider-solid-vertical-1'): n += _tag(t, r, 'olr-hide')
    t.save()

    t = ctx.tree('SetPieceInstructionCategoryBlock')
    if t:
        c = _one(t, 'Content', 'Set Pieces category')
        if c: n += _tag(t, c, 'olr-sp-cat')
        h = _one(t, 'Header', 'Set Pieces category')
        if h: n += _tag(t, h, 'olr-sp-cat-head')
        t.save()
    t = ctx.tree('SetPiecesWidget')
    if t:
        b = _one(t, 'BaseStyle', 'Set Pieces pitch')
        if b: n += _tag(t, b, 'olr-sp-pitchbase')
        t.save()
    return f'{n} changes'


@patch(GLOBAL, 'Set Pieces: delivery strip and instruction panels tagged')
def set_pieces_global(ctx):
    """The delivery strip (Delivery Type, Taker, Aim For) and the In/Out The Box panels live in the global bundle."""
    n = 0
    t = ctx.tree('OnthePitchSetPieceRoutineDeliveryBar')
    if not t: print('SKIP: OnthePitchSetPieceRoutineDeliveryBar not found'); return None
    for name in ('attacking-bar', 'defending-bar'):
        for r in t.named(name): n += _tag(t, r, 'olr-sp-strip', 'olr-sp-strip--delivery')
    for rid in t.with_class('heading-xsmall-14px'): n += _tag(t, rid, 'olr-sp-label')
    t.save()
    t = ctx.tree('SetPieceRoutineInstructionsWidget')
    if t:
        top = t.with_class('no-padding')
        if len(top) == 1: n += _tag(t, top[0], 'olr-sp-box')
        hd = _one(t, 'ContainerHorizontal', 'Set Pieces panel')
        if hd: n += _tag(t, hd, 'olr-sp-box-head')
        t.save()
    return f'{n} changes' if n else None


# ---------------------------------------------------------------- Around The World
ATW_FIXTURE_WIDTH = 228.0   # FM: 164px, which cut "Fortuna Sitta...", "Go Ahead Ea..." (seen 13 Dec)


@patch(GAMEWORLD, 'Around The World: four competitions, boxed columns, fixture names whole')
def around_the_world(ctx):
    """Portal > Around The World. FM shows a feature story with two tiles, More Stories, Transfer news and a Competition
    Hub of two leagues, with dividers between columns and the screen's own title repeated. Now: the repeated title goes,
    each column is a boxed card, More Stories takes the spare width, and the hub shows up to four of the competitions
    the manager follows as a 2 x 2 grid (FM's block already hides itself when there is no competition for its number).
    Today's Top Fixtures cards are 228px wide so club names show whole."""
    n = 0
    t = ctx.tree('NewsAroundTheWorldBlock_Large')
    if not t: print('SKIP: NewsAroundTheWorldBlock_Large not found'); return None
    names = {k: _one(t, k, 'Around The World') for k in ('Container', 'AroundTheWorld', 'VisualElement1', 'VisualElement2',
                                                       'TransferNews', 'CompetitionHub', 'Divider1', 'Divider2')}
    if not all(names.values()): return None
    title = [r for r in t.children(names['AroundTheWorld']) if 'thematic-md' in (t.refs[r]['data'].get('m_Classes') or [])]
    if len(title) == 1: n += _tag(t, title[0], 'olr-hide')
    n += _tag(t, names['Container'], 'olr-atw')
    n += _tag(t, names['AroundTheWorld'], 'olr-atw-main')
    n += _tag(t, names['VisualElement1'], 'olr-atw-col', 'olr-atw-feature')
    n += _tag(t, names['VisualElement2'], 'olr-atw-col', 'olr-atw-stories')
    n += _tag(t, names['TransferNews'], 'olr-atw-col', 'olr-atw-transfers')
    n += _tag(t, names['CompetitionHub'], 'olr-atw-col', 'olr-atw-hub')
    n += _tag(t, names['Divider1'], 'olr-hide') + _tag(t, names['Divider2'], 'olr-hide')
    hub = [r for r in t.children(names['CompetitionHub'])
           if t.refs[r]['data'].get('m_FullTypeName', '').endswith('BindingVariables')]
    if len(hub) != 2: print('SKIP: Around The World hub is not two competition blocks', len(hub)); t.save(); return f'{n} changes'
    for number in (2, 3):
        new = t.clone(t, hub[1], names['CompetitionHub'], 960000 + number * 100)
        sd = t.sd(t.refs[new])['data']
        vv = copy.deepcopy(sd.get('ValueVariables') or [])
        if len(vv) != 1 or vv[0]['m_name'] != 'Number': print('SKIP: hub block has no Number variable'); return None
        vv[0]['m_scopeValue']['m_serializedData'] = f'Int|{number}|'
        sd['ValueVariables'] = vv
        t.refs[names['CompetitionHub']]['data']['m_Children'].append({'rid': new})
    for r in [x for x in t.children(names['CompetitionHub'])
              if t.refs[x]['data'].get('m_FullTypeName', '').endswith('BindingVariables')]:
        n += _tag(t, r, 'olr-atw-comp')
    t.save(); n += 2

    t = ctx.tree('NewsAroundTheWorldSiteHeader')
    if t:
        fl = _one(t, 'TodaysFixturesList', 'Around The World header')
        if fl:
            sd = t.sd(t.refs[fl])['data']
            if sd.get('FixedElementSize') == 164.0: sd['FixedElementSize'] = ATW_FIXTURE_WIDTH; n += 1
            else: print('SKIP: Top Fixtures width is not 164', sd.get('FixedElementSize'))
            t.save()
    t = ctx.tree('NewsFixtureListItem')
    if t:
        top = t.with_class('greyed-out-background')
        if len(top) == 1: n += _tag(t, top[0], 'olr-atw-fx'); t.save()
    return f'{n} changes'


# ---------------------------------------------------------------- Competitions (and the hub's small headers)
@patch(GAMEWORLD, 'Competitions: slate headers with the competition colour as a tint; tables and top performers boxed')
def competitions_theme(ctx):
    """Portal > Competitions. Each block's header is filled with the competition's own colour (bright blue, maroon,
    grey...) at FM's 35% opacity. It now sits on Outlier's raised slate as a light tint, so the page reads as one theme
    and each competition is still told apart by its colour. The table and Top Performers are boxed sub-panels."""
    n = 0
    for name in ('CompetitionsOverviewCompetitionBlockHeader', 'CompetitionHubCompetitionBlockHeaderSmall'):
        t = ctx.tree(name)
        if not t: print('SKIP: no', name); continue
        for r in t.with_class('competition_header_opacity'): n += _tag(t, r, 'olr-cmp-tint')
        c = _one(t, 'Content', name)
        if c: n += _tag(t, c, 'olr-cmp-head')
        t.save()
    t = ctx.tree('CompetitionsOverviewCompetitionBlock_4x10')
    if t:
        fr = _one(t, 'Frame', 'Competitions block')
        if fr:
            n += _tag(t, fr, 'olr-cmp-block')
            for r in t.children(fr):
                cls = t.refs[r]['data'].get('m_Classes') or []
                if 'base-template-grow' in cls: n += _tag(t, r, 'olr-cmp-table')
                elif 'margin-top-global-gap-regular' in cls and 'margin-horizontal-global-gap-large' in cls: n += _tag(t, r, 'olr-hide')
        t.save()
    t = ctx.tree('CompetitionBlockPlayerStatsBlock_1column')
    if t:
        top = [r for r in t.refs if (t.refs[r].get('data') or {}).get('m_FullTypeName', '').endswith('BindingExpect')]
        if len(top) == 1: n += _tag(t, top[0], 'olr-cmp-stats'); t.save()
    return f'{n} changes' if n else None


# ---------------------------------------------------------------- Fixture Schedule
@patch(TABLE_VIEWS, 'Fixture Schedule: stadium column')
def fixture_schedule_columns(ctx):
    """Portal > Fixture Schedule list: the stadium of each match joins the row (FM's own fixture column, as in Previous
    Meetings)."""
    o, src = ctx.objs.get('CalendarFixtureTableViewSettings'), ctx.objs.get('PreviousMeettingFixtureTableViewSettings_Block')
    if not o or not src: print('SKIP: fixture table views not found'); return None
    tt = o.read_typetree()
    cols = tt['m_tableView']['m_tableConfig']
    ids = [c['m_columnID'] for c in cols]
    if 'stadium' in ids: print('SKIP: Fixture Schedule already has stadium'); return None
    if 'opposition' not in ids: print('SKIP: Fixture Schedule has no opposition column'); return None
    st = [c for c in src.read_typetree()['m_tableView']['m_tableConfig'] if c['m_columnID'] == 'stadium']
    if len(st) != 1: print('SKIP: no stadium column to copy'); return None
    st = copy.deepcopy(st[0])
    m = st['m_columnMetadata']; m['m_widthOverride'] = 0.0; m['m_minWidthOverride'] = 0.0; m['m_growWeight'] = 1.0
    m['m_applicableBreakpoints'] = -1
    cols.insert(ids.index('opposition') + 1, st)
    o.save_typetree(tt)
    return 'stadium column'


@patch(GAMEWORLD, 'Fixture Schedule: month bands')
def fixture_schedule_rows(ctx):
    """Each month heading becomes a band across the list, and each row a line with a hairline under it."""
    t = ctx.tree('CalendarFixtureTableRowElement')
    if not t: print('SKIP: CalendarFixtureTableRowElement not found'); return None
    n = 0
    m = _one(t, 'Month', 'Fixture Schedule row')
    if m: n += _tag(t, m, 'olr-fx2-month')
    c = _one(t, 'Cells', 'Fixture Schedule row')
    if c: n += _tag(t, c, 'olr-fx2-row')
    t.save()
    return f'{n} changes' if n else None


@patch(GLOBAL, 'Fixture Schedule: list boxed')
def fixture_schedule_list(ctx):
    t = ctx.tree('CalendarFixturesListBlock')
    if not t: print('SKIP: CalendarFixturesListBlock not found'); return None
    ft = _one(t, 'FixturesTable', 'Fixture Schedule list')
    if not ft: return None
    _tag(t, ft, 'olr-fx2-table'); t.save()
    return 'list tagged'


# ---------------------------------------------------------------- Youth Setup overview
# Squad > Youth Setup > Overview: FM puts a 16 x 8 table over a row of five small tiles, with the B team and U19 tiles
# at their 4 x 4 minimum (names cut: "Omer Jongene..."). Now the table runs the full height on the left and the tiles
# stand in two columns beside it: each team's squad tile over its fixtures, then loans, facilities and youth intake.
YOUTH_PLAN = {'SquadYouthSetupTeamOverview': (0, 0, 12, 10, 100),
              'YouthSquad': (12, 0, 4, 4, 6), 'YouthFixtureSchedule': (12, 4, 4, 3, 6), 'Loans': (12, 7, 4, 3, 6),
              'YouthSquad2': (16, 0, 4, 4, 6), 'Competitions': (16, 4, 4, 2, 6), 'Facilities': (16, 6, 4, 2, 6),
              'YouthCandidates': (16, 8, 4, 2, 6)}


@patch(TILE_LAYOUTS, 'Youth Setup overview: full-height table, tiles in two columns beside it')
def youth_overview_layout(ctx):
    done = 0
    for name in ('SquadYouthSetupReportOverviewGridComposition-Large',):
        o = ctx.objs.get(name)
        if not o: print('SKIP: no', name); continue
        tt = o.read_typetree(); gcs = tt['m_gridComponents']
        if {g['m_elementID'] for g in gcs} != set(YOUTH_PLAN): print('SKIP:', name, 'is not the layout this was written for'); continue
        for g in gcs:
            x, y, w, h, mx = YOUTH_PLAN[g['m_elementID']]
            g['m_location'] = {'x': x, 'y': y, 'width': w, 'height': h}
            g['m_minSize'] = {'x': min(g['m_minSize']['x'], w), 'y': min(g['m_minSize']['y'], h)}
            g['m_maxSize'] = {'x': mx, 'y': max(h, g['m_maxSize']['y'])}
        o.save_typetree(tt); done += 1
    return f'{done} layouts' if done else None


@patch(GAMEWORLD, 'Youth Setup overview: table panel tagged')
def youth_overview_table(ctx):
    t = ctx.tree('SquadYouthSetupTeamOverviewTableBlock')
    if not t: print('SKIP: SquadYouthSetupTeamOverviewTableBlock not found'); return None
    n = 0
    b = _one(t, 'Block', 'Youth table')
    if b: n += _tag(t, b, 'olr-yth-block')
    for r in t.named('tab-buttons'): n += _tag(t, r, 'olr-yth-tabs')
    for r in t.named('Frame'): n += _tag(t, r, 'olr-yth-head')
    t.save()
    t = ctx.tree('YouthSquadTile_4x4')
    if t:
        for r in t.with_class('heading-md'): n += _tag(t, r, 'olr-yth-h')
        t.save()
    return f'{n} changes'


# ---------------------------------------------------------------- Club Finances
@patch(GAMEWORLD, 'Finances: four headline cards (balance, projection, income, expenditure) with their graphs')
def finances_overview(ctx):
    """Club > Finances > Overview. FM stacks four graphs down one panel with the headline figures in a line of small text
    above each, and caps the two breakdown tables at 195px. Now the panel is a 2 x 2 of cards: Overall Balance and the
    season's Projection side by side on top, Income and Expenditure (graph and full breakdown) below. Each card leads
    with its figure, large, under a small label. The horizontal dividers go; cards are boxed instead."""
    t = ctx.tree('FinanceOverviewGraphsBlock')
    if not t: print('SKIP: FinanceOverviewGraphsBlock not found'); return None
    ids = {k: _one(t, k, 'Finances') for k in ('frames-transfer-budget-graphs', 'OveralFrame', 'OveralChart', 'ProjectionChart',
                                               'BottomGraphsFrame', 'IcomeFrame', 'ExpendituresFrame', 'IncomeTextFrame',
                                               'OveralValue')}
    if not all(ids.values()): return None
    root = ids['frames-transfer-budget-graphs']
    proj_head = [r for r in t.named('ExpendituresTextFrame') if t.refs[r]['data']['m_Parent']['rid'] == root]
    exp_head = [r for r in t.named('ExpendituresTextFrame') if t.refs[r]['data']['m_Parent']['rid'] == ids['ExpendituresFrame']]
    if len(proj_head) != 1 or len(exp_head) != 1: print('SKIP: Finances headers not where expected'); return None
    proj_head, exp_head = proj_head[0], exp_head[0]
    if any(t.refs[r]['data']['m_Parent']['rid'] != root for r in (ids['OveralFrame'], ids['OveralChart'], ids['ProjectionChart'])):
        print('SKIP: Finances graphs not where expected'); return None
    n = 0
    row, _ = t.add_ve(root, ['olr-fin-row', 'olr-fin-row--top'], 'OlrFinTop', 970001)
    bal, _ = t.add_ve(row, ['olr-fin-card'], 'OlrFinBalance', 970002)
    prj, _ = t.add_ve(row, ['olr-fin-card'], 'OlrFinProjection', 970003)
    t.refs[row]['data']['m_Children'] = [{'rid': bal}, {'rid': prj}]
    t.refs[root]['data']['m_Children'].insert(0, {'rid': row})
    _move(t, ids['OveralFrame'], bal); _move(t, ids['OveralChart'], bal)
    _move(t, proj_head, prj); _move(t, ids['ProjectionChart'], prj)
    for r in t.children(root):
        if 'tifo-dm' in (t.refs[r]['data'].get('m_Classes') or []):
            n += _tag(t, r, 'olr-hide')
    n += _tag(t, root, 'olr-fin')
    n += _tag(t, ids['BottomGraphsFrame'], 'olr-fin-row', 'olr-fin-row--bottom')
    n += _tag(t, ids['IcomeFrame'], 'olr-fin-card') + _tag(t, ids['ExpendituresFrame'], 'olr-fin-card')
    for r in t.children(ids['BottomGraphsFrame']):
        if r not in (ids['IcomeFrame'], ids['ExpendituresFrame']):
            n += _tag(t, r, 'olr-hide')
    for h in (ids['OveralFrame'], proj_head, ids['IncomeTextFrame'], exp_head): n += _tag(t, h, 'olr-fin-head')
    for r in t.named('OveralChart') + t.named('ProjectionChart') + t.named('FMLineChart_TotalIncome') + t.named('FMLineChart_Expenditures'):
        n += _tag(t, r, 'olr-fin-chart')
    for r in t.named('IncomeTable') + t.named('ExpendituresTable'): n += _tag(t, r, 'olr-fin-table')
    for name in ('OveralBalanceText', 'ProjectionsText', 'ThisSeasonText', 'IncomeText', 'ThisMonthText', 'ExpenditureText', 'ExpThisMonthText'):
        for r in t.named(name): n += _tag(t, r, 'olr-fin-label')
    for name in ('OveralValue', 'ProjectionsValue', 'IncomeValue', 'ExpenditureValue'):
        for r in t.named(name): n += _tag(t, r, 'olr-fin-value')
    t.save()
    return f'2 x 2 cards, {n} tags'


@patch(GAMEWORLD, 'Finances: budget tiles show their spend on one line')
def finances_budget_tiles(ctx):
    """The Transfer, Scouting and Wage budget tiles stacked "Spent This Season" over its figure and the figure ran into
    the label (seen 13 Dec at 3440). The spend now sits on one line, label left and figure right."""
    n = 0
    for name in ('TransferBudgetTile_2x4', 'ScoutingBudget_Tile_4x2', 'WageBudgetTile_4x2'):
        t = ctx.tree(name)
        if not t: print('SKIP: no', name); continue
        for r in t.named('SpendingFrame'): n += _tag(t, r, 'olr-fin-spend')
        t.save()
    return f'{n} tiles' if n else None


@patch(TILE_LAYOUTS, 'Finances: budget column 5 wide')
def finances_layout(ctx):
    """Club Finances: the budgets and FFP column was 4 of 20 columns and cut "Continental Club Competitions"; it is 5."""
    o = ctx.objs.get('ClubFinancesCardGridComposition-Large')
    if not o: print('SKIP: no ClubFinancesCardGridComposition-Large'); return None
    tt = o.read_typetree(); gcs = {g['m_elementID']: g for g in tt['m_gridComponents']}
    want = {'TransferBudget', 'ScoutingBudget', 'WageBudget', 'FinancesFfp', 'FinancesOverviewGraphs'}
    if set(gcs) != want: print('SKIP: Finances layout is not the one this was written for'); return None
    for k in want - {'FinancesOverviewGraphs'}:
        gcs[k]['m_location']['x'] = 15; gcs[k]['m_location']['width'] = 5; gcs[k]['m_maxSize']['x'] = 6
    g = gcs['FinancesOverviewGraphs']; g['m_location']['width'] = 15; g['m_minSize']['x'] = min(g['m_minSize']['x'], 15)
    o.save_typetree(tt)
    return 'budgets 5 wide'
