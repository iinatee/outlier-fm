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


@patch(GAMEWORLD, 'Around The World: boxed columns, fixture names whole')
def around_the_world(ctx):
    """Portal > Around The World. FM shows a feature story with two tiles, More Stories, Transfer news and a Competition
    Hub of two leagues, with dividers between columns and the screen's own title repeated. Now: the repeated title goes,
    each column is a boxed card, More Stories takes the spare width and the Competition Hub keeps FM's two leagues.
    Today's Top Fixtures cards are 228px wide so club names show whole. (13 Dec 21:00: a 2 x 2 hub of four leagues was
    tried and collapsed More Stories: FM lays out at about 1.5x, so 3,440 screen px are only ~2,290 layout px.)"""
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
    for r in [x for x in t.children(names['CompetitionHub'])
              if t.refs[x]['data'].get('m_FullTypeName', '').endswith('BindingVariables')]:
        n += _tag(t, r, 'olr-atw-comp')
    t.save()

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
        top = [r for r in t.refs if (t.refs[r].get('data') or {}).get('m_FullTypeName', '').endswith('BindingExpect')]
        if len(top) == 1: n += _tag(t, top[0], 'olr-cmp-hdr')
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
@patch(TILE_LAYOUTS, 'Fixture Schedule: match card shares the width')
def fixture_schedule_layout(ctx):
    """Portal > Fixture Schedule. FM's list may grow to any width but the match card stops at 10 columns, so at 3,440 the
    list took nearly all the spare width and its columns sat far apart (seen 13 Dec 21:00). The list is 12 columns and
    the card 8, both free to grow, so the card (team news, scorers, ratings) takes its share."""
    o = ctx.objs.get('CalendarToolFixturesGridComposition-Large')
    if not o: print('SKIP: no CalendarToolFixturesGridComposition-Large'); return None
    tt = o.read_typetree(); g = {c['m_elementID']: c for c in tt['m_gridComponents']}
    if set(g) != {'FixtureTeamBody', 'PreviousMeetings', 'MatchReport', 'CalendarFixtures'}:
        print('SKIP: Fixture Schedule layout is not the one this was written for'); return None
    plan = {'CalendarFixtures': (0, 0, 12, 9, 100), 'FixtureTeamBody': (12, 0, 8, 7, 100),
            'PreviousMeetings': (12, 7, 5, 2, 100), 'MatchReport': (17, 7, 3, 2, 6)}
    for k, (x, y, w, h, mx) in plan.items():
        c = g[k]; c['m_location'] = {'x': x, 'y': y, 'width': w, 'height': h}
        c['m_minSize'] = {'x': min(c['m_minSize']['x'], w), 'y': min(c['m_minSize']['y'], h)}
        c['m_maxSize']['x'] = mx
    o.save_typetree(tt)
    return 'list 12, card 8'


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
    _tag(t, ft, 'olr-fx2-table')
    root = t.with_class('calendar-grid')
    if len(root) == 1: _tag(t, root[0], 'olr-fx2-block')
    t.save()
    return 'list tagged'


# ---------------------------------------------------------------- Youth Setup overview
# Squad > Youth Setup > Overview: FM puts a 16 x 8 table over a row of five small tiles, with the B team and U19 tiles
# at their 4 x 4 minimum (names cut: "Omer Jongene..."). Now the table runs the full height on the left and the tiles
# stand in two columns beside it: each team's squad tile over its fixtures, then loans, facilities and youth intake.
YOUTH_PLAN = {'SquadYouthSetupTeamOverview': (0, 0, 12, 10, 100),
              'YouthSquad': (12, 0, 4, 4, 6), 'YouthFixtureSchedule': (12, 4, 4, 3, 6), 'Loans': (12, 7, 4, 3, 6),
              'YouthSquad2': (16, 0, 4, 4, 6), 'Competitions': (16, 4, 4, 2, 6), 'Facilities': (16, 6, 4, 2, 6),
              'YouthCandidates': (16, 8, 4, 2, 6)}


# The B team and U19 tabs (Individual Overview): table over a row of five 4 x 2 tiles that can't grow, players list on
# the right. Now: table 16 x 7, the bottom tiles 3 rows tall (five fixtures, the whole training week) and free to grow,
# the players list down the right with the competitions under it.
YOUTH_TEAM_PLAN = {'SquadYouthSetupTeamOverview': (0, 0, 16, 7, 100), 'YouthSquad': (16, 0, 4, 7, 6),
                   'YouthFixtureSchedule': (0, 7, 4, 3, 8), 'Training': (4, 7, 4, 3, 8), 'YouthEnvironment': (8, 7, 4, 3, 8),
                   'YouthTeamStaff': (12, 7, 4, 3, 8), 'Competitions': (16, 7, 4, 3, 6)}


@patch(TILE_LAYOUTS, 'Youth Setup B team and U19 tabs: taller tiles that fill the row')
def youth_team_layout(ctx):
    o = ctx.objs.get('SquadYouthSetupReportIndividualOverviewGridComposition-Large')
    if not o: print('SKIP: no youth individual overview layout'); return None
    tt = o.read_typetree(); gcs = tt['m_gridComponents']
    if {g['m_elementID'] for g in gcs} != set(YOUTH_TEAM_PLAN): print('SKIP: youth individual overview is not the layout this was written for'); return None
    for g in gcs:
        x, y, w, h, mx = YOUTH_TEAM_PLAN[g['m_elementID']]
        g['m_location'] = {'x': x, 'y': y, 'width': w, 'height': h}
        g['m_minSize'] = {'x': min(g['m_minSize']['x'], w), 'y': min(g['m_minSize']['y'], h)}
        g['m_maxSize'] = {'x': mx, 'y': max(h, g['m_maxSize']['y'])}
    o.save_typetree(tt)
    return 'B team / U19 overview re-laid'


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


# ---------------------------------------------------------------- Club > Staff
# Coaching / Recruitment / Medical Team tabs: FM shows the staff table 4 rows tall across the top (8 people visible) and
# a row of three panels under it, with the comparison panel only 7 of 20 columns. Now the table runs the full height on
# the left (about 25 people), the comparison panel runs the full height beside it (FM's verdict at the top, the plugin's
# league chart under it: coaching needs ~550 layout px), and the role list and two small tiles stack on the right.
STAFF_TAB_PLAN = {'StaffContracts': (0, 0, 10, 10, 100), 'COMPARISON': (10, 0, 6, 10, 100), 'STAFF': (16, 0, 4, 5, 6),
                  'StaffSearch': (16, 5, 4, 2, 6), 'CoachAssignments': (16, 7, 4, 3, 6)}
STAFF_TABS = {'CoachingTeamTabGridComposition-Large': ('ClubCoachingStaffComparison', 'ClubCoachingStaff'),
              'RecruitmentTeamTabGridComposition-Large': ('ClubRecruitmentStaffComparison', 'ClubRecruitmentStaff'),
              'MedicalTeamTabGridComposition-Large': ('ClubMedicalStaffComparison', 'ClubMedicalStaff')}


@patch(TILE_LAYOUTS, 'Staff tabs: full-height staff table, comparison panel top right')
def staff_tabs_layout(ctx):
    done = 0
    for name, (comp, staff) in STAFF_TABS.items():
        o = ctx.objs.get(name)
        if not o: print('SKIP: no', name); continue
        tt = o.read_typetree(); gcs = tt['m_gridComponents']
        ids = {g['m_elementID'] for g in gcs}
        if ids != {'StaffContracts', 'StaffSearch', 'CoachAssignments', comp, staff}:
            print('SKIP:', name, 'is not the layout this was written for'); continue
        for g in gcs:
            key = {comp: 'COMPARISON', staff: 'STAFF'}.get(g['m_elementID'], g['m_elementID'])
            x, y, w, h, mx = STAFF_TAB_PLAN[key]
            g['m_location'] = {'x': x, 'y': y, 'width': w, 'height': h}
            g['m_minSize'] = {'x': min(g['m_minSize']['x'], w), 'y': min(g['m_minSize']['y'], h)}
            g['m_maxSize'] = {'x': mx, 'y': max(h, g['m_maxSize']['y'])}
        o.save_typetree(tt); done += 1
    return f'{done} tabs' if done else None


@patch(GAMEWORLD, 'Staff: department panels with boxed role lists and board feedback')
def staff_panels(ctx):
    """Staff > Overview (and each tab's role list): the department header, the role list and the board's feedback each
    get their own box, so the panel reads as sections rather than text on a flat field."""
    t = ctx.tree('ClubAllStaffBlock')
    if not t: print('SKIP: ClubAllStaffBlock not found'); return None
    n = 0
    jobs = _one(t, 'StreamedTable_JobsList', 'Staff panel')
    if jobs: n += _tag(t, jobs, 'olr-stf-jobs')
    vis = _one(t, 'SIVisible_IsClub', 'Staff panel')
    if vis:
        fb = [r for r in t.children(vis) if t.refs[r]['data'].get('m_FullTypeName')]   # template instances have none
        if len(fb) == 1: n += _tag(t, fb[0], 'olr-stf-feedback')
    for r in t.named('layout-divider-solid-horizontal-0') + t.named('layout-divider-solid-horizontal-2'): n += _tag(t, r, 'olr-hide')
    for r in t.with_class('heading-md'): n += _tag(t, r, 'olr-stf-title')
    t.save()
    return f'{n} tags'


@patch(GLOBAL, 'Staff tabs: comparison panel stretches to its tile (room for the league chart)')
def staff_comparison_stretch(ctx):
    """The plugin appends #olr-staff-chart at the end of the comparison block's .siblock-border panel and needs that
    panel to fill the tile's height, under FM's heading, result and dropdown."""
    t = ctx.tree('ClubStaffComparisonBlockTemplate')
    if not t: print('SKIP: ClubStaffComparisonBlockTemplate not found'); return None
    panel = t.with_class('siblock-border')
    if len(panel) != 1: print('SKIP: comparison panel not found once'); return None
    n = _tag(t, panel[0], 'olr-stf-cmp')
    n += _tag(t, t.refs[panel[0]]['data']['m_Parent']['rid'], 'olr-stf-cmp-chain')
    t.save()
    return f'{n} tags'


@patch(GAMEWORLD, 'Staff tabs: comparison block wrappers stretch')
def staff_comparison_wrappers(ctx):
    n = 0
    for name in ('ClubStaffCoachingTeamComparisonBlock', 'ClubStaffRecruitmentTeamComparisonBlock', 'ClubStaffMedicalTeamComparisonBlock'):
        t = ctx.tree(name)
        if not t: print('SKIP: no', name); continue
        # the chain BindingExpect > BindingVariables > remapper > remapper > template instance, one child each
        rid = 1000
        while len(t.children(rid)) == 1:
            rid = t.children(rid)[0]; n += _tag(t, rid, 'olr-stf-cmp-chain')
        t.save()
    return f'{n} tags' if n else None


@patch(GAMEWORLD, 'Finances: pie chart slots beside the breakdown tables')
def finances_pie_slots(ctx):
    """For the plugin's income and expenditure donuts: in each bottom card the table moves into a row with an empty
    #OlrFinIncomePie / #OlrFinExpPie before it (olr-fin-pie, 340 layout px)."""
    t = ctx.tree('FinanceOverviewGraphsBlock')
    if not t: print('SKIP: FinanceOverviewGraphsBlock not found'); return None
    if t.named('OlrFinIncomePie'): print('SKIP: pie slots already there'); return None
    n = 0
    for frame, table, pie, uid in (('IcomeFrame', 'IncomeTable', 'OlrFinIncomePie', 971000), ('ExpendituresFrame', 'ExpendituresTable', 'OlrFinExpPie', 971100)):
        f, tb = _one(t, frame, 'Finances pies'), _one(t, table, 'Finances pies')
        if not f or not tb or t.refs[tb]['data']['m_Parent']['rid'] != f: print('SKIP: no', table, 'in', frame); continue
        i = t.children(f).index(tb)
        row, _ = t.add_ve(f, ['olr-fin-split'], pie.replace('Pie', 'Split'), uid)
        t.refs[f]['data']['m_Children'].insert(i, {'rid': row})
        slot, _ = t.add_ve(row, ['olr-fin-pie'], pie, uid + 10)
        t.refs[row]['data']['m_Children'].append({'rid': slot})
        _move(t, tb, row); n += 1
    t.save()
    return f'{n} slots' if n else None


# ---------------------------------------------------------------- Competition > Stats > Player Stats
PS_ROW_HEIGHT = 30.0          # table rows (FM 36)


@patch(GLOBAL, 'Player Stats: every stat one click away (categories always open, stats as a compact grid of chips)')
def player_stats_categories(ctx):
    """Competition > Stats > Player Stats. FM lists the categories (General, Attacking, ...) as expanders; each stat in
    an open category is a tall radio card with the current leader under it, so only ~8 stats fit and most need an
    Expand click and a scroll. Now every category is always open (its stat group sits outside FM's expand switch), the
    Expand/Collapse button is just the category title, and each stat is a one-line chip in a wrapping grid, so the
    whole catalogue is visible and any stat is one click away. The leader line goes (the table shows the leaders)."""
    n = 0
    t = ctx.tree('CompetitionPlayerStatsCategoryExpandableRow')
    if not t: print('SKIP: CompetitionPlayerStatsCategoryExpandableRow not found'); return None
    content, vis, grp = (_one(t, k, 'Player Stats category') for k in ('Content', 'SIVisible_ContentExpanded',
                                                                         'SIRadioGroup_PlayerStatsType'))
    if not (content and vis and grp): return None
    btn = [r for r in t.children(content) if r != vis]
    if len(btn) != 1: print('SKIP: Player Stats category: expand button not found'); return None
    _move(t, grp, content)
    n += 1 + _tag(t, grp, 'wrap-buttons-mode', 'olr-ps-types') + _tag(t, btn[0], 'olr-ps-cat') \
        + _tag(t, content, 'olr-ps-catbox') + _tag(t, vis, 'olr-hide')
    t.save()

    t = ctx.tree('PlayerStatsRadioButton')
    if not t: print('SKIP: PlayerStatsRadioButton not found'); return f'{n} changes'
    sw, txt = _one(t, 'HasTextSwitch', 'stat chip'), _one(t, 'text', 'stat chip')
    if sw and txt:
        n += _tag(t, sw, 'olr-hide') + _tag(t, txt, 'olr-ps-chip-text')
        for r in t.refs:
            d = t.refs[r].get('data') or {}
            if 'layout-layout-divider-solid-vertical' in (d.get('m_Classes') or []): n += _tag(t, r, 'olr-hide')
        t.save()
    return f'{n} changes'


@patch(GAMEWORLD, 'Player Stats: wide stat picker, boxed table with more rows')
def player_stats_block(ctx):
    """The picker column gets a fixed 560 layout px (three chips across), the vertical divider goes, the table is a
    boxed panel and its rows are 30px so more players show (FM 36)."""
    n = 0
    t = ctx.tree('CompetitionPlayerStatsBlock')
    if not t: print('SKIP: CompetitionPlayerStatsBlock not found'); return None
    left, right, frame = (_one(t, k, 'Player Stats') for k in ('LeftFrame', 'Right', 'frame-states-stats_player'))
    if not (left and right and frame): return None
    n += _tag(t, left, 'olr-ps-left') + _tag(t, right, 'olr-ps-right') + _tag(t, frame, 'olr-ps')
    for r in t.children(frame):
        if r not in (left, right): n += _tag(t, r, 'olr-hide')      # the vertical divider
    tbl = [r for r in t.refs if (t.refs[r].get('data') or {}).get('m_FullTypeName', '').endswith('StreamedTable')]
    if len(tbl) == 1:
        sd = t.sd(t.refs[tbl[0]])['data']
        if sd.get('FixedElementSize') == 36.0: sd['FixedElementSize'] = PS_ROW_HEIGHT; n += 1
        else: print('SKIP: Player Stats row height is not 36', sd.get('FixedElementSize'))
    t.save()
    return f'{n} changes'


# ---------------------------------------------------------------- Competition overview (league site)
from matchday import _component, _desc   # noqa: E402  (a plain module: importing it doesn't register its patches twice)

COMP_SITE_BLOCK_W = 28
COMP_SITE_SLICE = (('FixturesTileDescription', 0, 0, 4, 8, (4, 8)),
                   ('CompetitionStatsTileDescription', 4, 0, 4, 4, (4, 4)),
                   ('CompetitionsAboutPastWinnersTileDescription', 4, 4, 4, 4, (4, 4)))


@patch(TILE_LAYOUTS, 'Competition overview: an extra column of fixtures, team stats and past winners')
def competition_site_more(ctx):
    """Competition > Overview (league). FM's Large layout is one block (table, team of the week and top players,
    transfers, news) stretched across the screen. Nathan 21:50: "show more information". The block takes 28 columns
    (and any spare) and a fixed right column of 8 holds three of the competition site's own tiles: this round's
    fixtures and results, team stats leaders and past winners. 22:13 he found the page's loading clunky: the column was
    an optional slice, which FM adds after measuring, so the block drew full width and then jumped narrower. Fixed
    places draw once. (3,440 holds about 37 columns.)"""
    o = ctx.objs.get('CompetitionSiteLeagueComposition - Large')
    if not o: print('SKIP: CompetitionSiteLeagueComposition - Large not found'); return None
    tt = o.read_typetree(); gcs = tt['m_gridComponents']
    if [g['m_elementID'] for g in gcs] != ['CompetitionSiteBlock']:
        print('SKIP: competition site layout is not the one this was written for'); return None
    right = [_component(ctx, d, COMP_SITE_BLOCK_W + x, y, w, h, cfg=c) for d, x, y, w, h, c in COMP_SITE_SLICE]
    if not all(right): return None
    gcs[0]['m_location']['width'] = COMP_SITE_BLOCK_W; gcs[0]['m_minSize']['x'] = COMP_SITE_BLOCK_W
    gcs.extend(right)
    _allow_descs(ctx, tt, [d for d, *_ in COMP_SITE_SLICE])
    o.save_typetree(tt)
    return f'block {COMP_SITE_BLOCK_W} + fixed column: fixtures 4x8, team stats 4x4, past winners 4x4'


def _allow_descs(ctx, tt, names):
    """make sure the layout's element set lists these tile descriptions"""
    byid = {ob.path_id: ob for ob in ctx.objs.values()}
    es = byid.get(tt['m_gridElementSet']['m_PathID'])
    if not es: return
    ett = es.read_typetree()
    for n in names:
        p, _ = _desc(ctx, n)
        if p and p not in ett['m_gridElementDescriptions']: ett['m_gridElementDescriptions'].append(p)
    es.save_typetree(ett)


@patch(GAMEWORLD, 'Player profile: page scrolls a little further at the bottom')
def player_report_scroll_room(ctx):
    """Nathan 21:58: on the player Overview, scrolled to the bottom, the bottom edge of the tiles above still shows as a
    line across the top. The profile grid is tagged so its scroll content gets 16 layout px of room at the bottom
    (rework.uss .olr-pr-grid), enough to scroll that edge out of view."""
    t = ctx.tree('PlayerReport')
    g = [r for r in (t.refs if t else {}) if (t.refs[r].get('data') or {}).get('m_FullTypeName', '').endswith('ScalableBindableGridLayoutElement')]
    if len(g) != 1: print('SKIP: player profile grid not found'); return None
    n = _tag(t, g[0], 'olr-pr-grid'); t.save()
    return f'{n} changes'


# ---------------------------------------------------------------- Player profile Overview: taller first row
PROFILE_ROW1_H = 5     # Performance Data, Season Stats, Career Stats (FM-port 4)


@patch(TILE_LAYOUTS, 'Player profile Overview: Performance Data row one grid row taller')
def player_overview_taller(ctx):
    """Nathan 22:13: "Performance data also looks squished" (8x4: table rows cramped, pizza small). The row under the
    attributes (Performance Data, Season Stats, Career Stats) gets 5 grid rows and the row below moves down one; the
    page already scrolls, so nothing is lost."""
    o = ctx.objs.get('PlayerReportOverviewComposition-Large')
    if not o: print('SKIP: no PlayerReportOverviewComposition-Large'); return None
    tt = o.read_typetree(); by = {g['m_elementID']: g for g in tt['m_gridComponents']}
    row1 = [by.get(k) for k in ('PlayerPerformanceData', 'PlayerSeasonStats', 'CareerStats')]
    if not all(row1) or any(g['m_location']['y'] != 6 or g['m_location']['height'] != 4 for g in row1):
        print('SKIP: player overview row under the attributes is not the 4-high row this was written for'); return None
    for g in row1:
        g['m_location']['height'] = PROFILE_ROW1_H; g['m_minSize']['y'] = PROFILE_ROW1_H; g['m_maxSize']['y'] = PROFILE_ROW1_H
    for g in tt['m_gridComponents']:
        if g['m_location']['y'] >= 10: g['m_location']['y'] += PROFILE_ROW1_H - 4
    o.save_typetree(tt)
    return f'row under the attributes {PROFILE_ROW1_H} high'


# ---------------------------------------------------------------- Data Hub > Formation Analysis
@patch(GAMEWORLD, 'Data Hub Formation Analysis: boxed halves, big pitches, larger figures')
def formation_analysis(ctx):
    """Tactics > Data Hub > Formation Analysis (TeamReportExpectedFormationView, also the opposition report's Expected
    Formation). FM draws each formation on a ~165 px pitch (inline width/height) with the figures beside it and leaves
    two thirds of the screen empty (Nathan 22:13: "Overhaul the formation analysis"). Each half (in / out of
    possession) is now a boxed panel; the pitch gets a minimum of 340 x 450 layout px (min-* beat FM's inline size), the
    clear-cut figure and its two facts are larger, and the formations table is a boxed sub-panel."""
    n = 0
    t = ctx.tree('TeamReportExpectedFormationView')
    if not t: print('SKIP: TeamReportExpectedFormationView not found'); return None
    want = {'IP-ComponentElement': 'olr-fa-half', 'OOP-Frame': 'olr-fa-half', 'Pitch-Frame': 'olr-fa-pitch',
            'oop-pitch-frame': 'olr-fa-pitch', 'Ip-Info-Frame': 'olr-fa-info', 'oop-Info-Frame': 'olr-fa-info',
            'ip-data-text': 'olr-fa-figure', 'oop-data-text': 'olr-fa-figure', 'ip-clearcut-text': 'olr-fa-label',
            'oop-clearcut-text': 'olr-fa-label', 'ip-chance-text': 'olr-fa-fact', 'ip-formationused-text': 'olr-fa-fact',
            'oop-chance-text': 'olr-fa-fact', 'oop-usedfor-text': 'olr-fa-fact'}
    for name, cls in want.items():
        r = _one(t, name, 'Formation Analysis')
        if r is None: return None
        n += _tag(t, r, cls)
    for r in t.refs:
        if (t.refs[r].get('data') or {}).get('m_FullTypeName', '').endswith('StreamedTable'): n += _tag(t, r, 'olr-fa-table')
    t.save()
    t = ctx.tree('TeamReportExpectedFormationBlock_16x7')
    if t:
        top = [r for r in t.refs if (t.refs[r].get('data') or {}).get('m_FullTypeName', '').endswith('ComponentElement')]
        if len(top) == 1: n += _tag(t, top[0], 'olr-fa'); t.save()
    return f'{n} changes'


# ---------------------------------------------------------------- Squad > Loans (Loan Management)
LOAN_VIEW = 'PlayerLoansCompactTable'          # the screen's default view
LOAN_EXTRA = (('wage', 'PlayerLoansContractTable', 100, 90, 'loan-contract-expirydate'),
              ('contract-expiry-date', 'PlayerLoansContractTable', 110, 100, 'loan-happiness'),
              ('transfer-value', 'PlayerLoansContractTable', 150, 140, 'loan-happiness'),
              ('match-sharpness', 'PlayerLoansFitnessTable', 90, 70, 'form'))


@patch(TABLE_VIEWS, 'Loans: wage, parent contract, value and match sharpness in the default view')
def loans_table_more(ctx):
    """Squad > Loans, Compact view (ctrl27-ultrawide's column set, see patches.table_fixes). Nathan 22:25: "Overhaul the
    loan management screen". Each loanee also shows his wage, his contract with us, his value and his match sharpness
    (copied from FM's own Contract and Fitness loan views). The name column gives up 140px for them (260 still fits
    full names at the profile's text size)."""
    views = {}
    for n in (LOAN_VIEW, 'PlayerLoansContractTable', 'PlayerLoansFitnessTable'):
        o = ctx.objs.get(n)
        if not o: print('SKIP: loans view not found', n); return None
        views[n] = (o, o.read_typetree())
    cols = views[LOAN_VIEW][1]['m_tableView']['m_tableConfig']
    have = [c['m_columnID'] for c in cols]
    if 'loan-report' not in have or 'club' not in have:
        print('SKIP: loans view is not the column set this was written for'); return None
    n = 0
    for cid, frm, w, mn, before in LOAN_EXTRA:
        if cid in [c['m_columnID'] for c in cols]: continue
        src = [c for c in views[frm][1]['m_tableView']['m_tableConfig'] if c['m_columnID'] == cid]
        if not src: print('SKIP: loans column not found', cid, frm); continue
        c = copy.deepcopy(src[0]); m = c['m_columnMetadata']
        m['m_widthOverride'] = float(w); m['m_minWidthOverride'] = float(mn); m['m_applicableBreakpoints'] = -1
        at = next((i for i, x in enumerate(cols) if x['m_columnID'] == before), len(cols))
        cols.insert(at, c); n += 1
    for c in cols:
        m = c['m_columnMetadata']
        if c['m_columnID'] == 'portrait-name' and m['m_widthOverride'] >= 400:
            m['m_widthOverride'] = 260.0; m['m_minWidthOverride'] = 240.0; n += 1
        if c['m_columnID'] == 'club': m['m_widthOverride'] = 200.0; n += 1
    views[LOAN_VIEW][0].save_typetree(views[LOAN_VIEW][1])
    return f'{n} changes'


@patch(GAMEWORLD, 'Loans: boxed table and a boxed loan report panel beside it')
def loans_panels(ctx):
    """The list and the selected loanee's report (contract, happiness, playing time) were divided by a hairline and the
    report hugged its content. The list is a boxed panel, the report a fixed 420 layout px boxed card with its sections
    as sub-panels, dividers gone."""
    n = 0
    t = ctx.tree('LoansPlayersBlock')
    if not t: print('SKIP: LoansPlayersBlock not found'); return None
    content = _one(t, 'LoanPlayerContent', 'Loans')
    if content is None: return None
    kids = t.children(content)
    if len(kids) != 2: print('SKIP: Loans: list and report panel not found'); return None
    n += _tag(t, kids[0], 'olr-loan-list') + _tag(t, kids[1], 'olr-loan-side')
    for r in t.refs:
        d = t.refs[r].get('data') or {}
        if 'margin-horizontal-global-gap-large' in (d.get('m_Classes') or []) and not d.get('m_FullTypeName'):
            n += _tag(t, r, 'olr-hide')       # the vertical divider (a template instance)
    t.save()
    t = ctx.tree('LoanPlayerReportBlock')
    if t:
        body = _one(t, 'Frame-Body', 'Loan report')
        if body is not None:
            n += _tag(t, body, 'olr-loan-report')
            for r in t.children(body):
                d = t.refs[r]['data']
                kids = t.children(r)
                if not d.get('m_FullTypeName') or (kids and all(not t.refs[k]['data'].get('m_FullTypeName') for k in kids)):
                    n += _tag(t, r, 'olr-hide')          # horizontal dividers (and a wrapper holding only one)
                elif r != t.children(body)[0]: n += _tag(t, r, 'olr-loan-sec')
            t.save()
    return f'{n} changes'
