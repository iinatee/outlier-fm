"""Screen reworks (thread "Rework portal, club and squad screens", 13 Dec 2026): Set Pieces, Around The World, Fixture
Schedule, Competitions, Youth Setup overview and Club Finances. Imported at the end of patches.py; styles in
skin/outlier/styles/rework.uss (classes olr-sp-*, olr-atw-*, olr-fx2-*, olr-cmp-*, olr-fin-*).

Every patch finds its targets by name, checks it is looking at the layout it was written for and prints SKIP otherwise.
"""
from engine import GAMEWORLD, GLOBAL, TABLE_VIEWS, TILE_LAYOUTS, Tree, Unused, patch, arg, vs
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
ATW_FIXTURE_WIDTH = 218.0   # FM: 164px cut "Go Ahead Ea..."; whole cards to the strip's edge (A5 F4): 9 x 218 less the last margin = 1954 of the 1958 beside the page list
# 16:9: the strip is 577.5 units shorter (1,576): 215 would leave a third of an eighth card at the edge; 7 x 226 = 1,582
# puts the eighth card past the edge and the seventh's body ends at 1,574 (its 8 px margin is the part cut)
ATW_FIXTURE_WIDTH_169 = 226.0
# 16:9 check 2 (20 Dec, S9, dump c2atw): Around The World's own header has no scroll buttons beside the strip, so its
# strip is the header's whole 1,655.5 units (News Home's is 1,576): 226 showed 7 cards and a third of an eighth.
# 7 x 237 = 1,659: the seventh card's body ends at 1,651 and the eighth starts past the edge.
ATW_SITE_FIXTURE_WIDTH_169 = 237.0


@patch(GAMEWORLD, 'Around The World: boxed columns, fixture names whole')
def around_the_world(ctx):
    """Portal > Around The World. FM shows a feature story with two tiles, More Stories, Transfer news and a Competition
    Hub of two leagues, with dividers between columns and the screen's own title repeated. Now: the repeated title goes,
    each column is a boxed card, More Stories takes the spare width and the Competition Hub keeps FM's two leagues.
    Today's Top Fixtures cards are 218 units wide (at 16:9: 226 on News Home and For You, 237 here, where the strip is
    wider) so club names show whole and the strip ends on a whole card. (13 Dec 21:00: a 2 x 2 hub of four leagues was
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

    width = ATW_FIXTURE_WIDTH_169 if ctx.aspect == '16:9' else ATW_FIXTURE_WIDTH
    t = ctx.tree('NewsAroundTheWorldSiteHeader')
    if t:
        fl = _one(t, 'TodaysFixturesList', 'Around The World header')
        if fl:
            sd = t.sd(t.refs[fl])['data']
            own = ATW_SITE_FIXTURE_WIDTH_169 if ctx.aspect == '16:9' else ATW_FIXTURE_WIDTH
            if sd.get('FixedElementSize') == 164.0: sd['FixedElementSize'] = own; n += 1
            else: print('SKIP: Top Fixtures width is not 164', sd.get('FixedElementSize'))
            t.save()
    # A1214-S16 (dump B20-s16-strip2): News Home / For You headers carry the same 164 px strip ("Go Ahead Ea...")
    for hn in ('NewsHomeSiteHeader', 'NewsForYouSiteHeader'):
        t = ctx.tree(hn)
        fl = _one(t, 'TodaysFixturesList', hn) if t else None
        if not fl: continue
        sd = t.sd(t.refs[fl])['data']
        if sd.get('FixedElementSize') == 164.0: sd['FixedElementSize'] = width; n += 1; t.save()
        else: print(f'SKIP: {hn} fixtures width is not 164', sd.get('FixedElementSize'))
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
        # A1214-S26: Objective / Status lines sit on the competition colour (KNVB's light grey made grey text unreadable):
        # each line gets a dark band (rework.uss .olr-cmp-line)
        for rid, r in t.refs.items():
            if (r.get('data') or {}).get('m_TemplateAlias') in ('CompetitionBoardExpectationsLine', 'CompetitionProgressLine'):
                n += _tag(t, rid, 'olr-cmp-line')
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


@patch(GAMEWORLD, "Competitions: the whole top of a card opens its competition")
def competitions_open(ctx):
    """Nathan, 23 Dec 12:49, on the page's tabs: "I'd always just click into the competition I want". They are gone (navigation.py),
    so the card shows where to click: its top, from the crest to the Status line, is one button with an arrow after the name. The
    button is a copy of the one FM lays over a competition's crest, which opens that competition. The nation stays a button of its
    own. The name was a link to the same page: a text with a link takes the mouse, whatever its pickingMode says (SIText turns it
    back on), so FM's own switch for links in a text is off for the name and the Status, and a click opens the page once."""
    t, stat, src = (ctx.tree(n) for n in ('CompetitionsOverviewCompetitionBlockHeader', 'CompetitionProgressLine', 'CompetitionLogo'))
    if not t or not stat or not src: print('SKIP: competitions open: the card or the crest is gone'); return None
    content, line, name, press, text = (_one(x, n, 'Competitions card') for x, n in ((t, 'Content'), (t, 'TopPart'), (t, 'CompName'), (src, 'CompButton'), (stat, 'text')))
    if None in (content, line, name, press, text): return None
    if b'851a9406c4fc6964c9db74baa71407b7' not in bytes(src.sd(src.refs[press])['data']['Events']['m_bytes']): print('SKIP: competitions open: the crest opens another page'); return None
    up = t.refs[content]['data']['m_Parent']['rid']; at = t.children(up).index(content)
    b = t.clone(src, press, up, 880230, classes=['no_margin', 'no_padding', 'olr-cmp-open'])
    t.sd(t.refs[b])['data'].update(name='OlrCompOpen'); t.refs[up]['data']['m_Children'].insert(at, {'rid': b}); _move(t, content, b)
    go, _ = t.add_ve(line, ['ui-concepts-chevron-right_small', 'flex-no-shrink-class', 'olr-cmp-go'], 'OlrGo', 880231); t.refs[line]['data']['m_Children'].append({'rid': go})
    t.sd(t.refs[go])['data'].update(pickingMode=1, pickingMode_UxmlAttributeFlags=1)
    for x, r in ((t, name), (stat, text)): x.sd(x.refs[r])['data'].update(EnableEmbeddedLinks=0, EnableEmbeddedLinks_UxmlAttributeFlags=1)
    t.save(); stat.save(); return 'one button a card'


@patch(GAMEWORLD, "Competitions: the Objective is written in by the plugin, so it can't hold up the page")
def competitions_objective(ctx):
    """Portal > Competitions stood empty for 1.2 to 1.8 seconds (Nathan, 22 Dec 01:36). FM answers a page's questions in order,
    and by elimination the slow one is each column's Objective, among the first asked. The text that asks for it gives way to an
    empty place (olr-cmp-objective); the plugin (CompPage.cs) asks ahead of time and writes the text in. Only this page has the
    line. Without the plugin the line shows its label alone."""
    t = ctx.tree('CompetitionBoardExpectationsLine')
    if not t: print('SKIP: no CompetitionBoardExpectationsLine'); return None
    if t.named('olr-cmp-objective'): return None
    row, value = _one(t, 'BoardExpectations', 'Objective line'), _one(t, 'Value', 'Objective line')
    if not row or not value: return None
    if 'TeamsBoardExpectationsInCompString' not in str(t.sd(t.refs[value])['data'].get('TextBinding')) or value not in t.children(row):
        print('SKIP: the Objective line is not as expected'); return None
    rid, _ = t.add_ve(row, [], 'olr-cmp-objective', 880210)
    kids = t.refs[row]['data']['m_Children']
    kids[t.children(row).index(value)] = {'rid': rid}
    gone = t.refs[value]['data']['m_SerializedData']['rid']
    t.R[:] = [r for r in t.R if r['rid'] not in (value, gone)]
    t.save()
    return '1 line'


# ---------------------------------------------------------------- Fixture Schedule
# 00:07: the card is 8 wide for the plugin's per-player stats strip (~270 px); 11 + 8 + 8 = 27, the measured maximum
# A5 F5/F7 (14:5x): the list cut "UEFA Champions League Leag..." while the card was ~40% empty: list 13, card 6
# (tile: x, y, width, height, max width) at 21:9: 25 columns beside the main page list (navigation.py; 27 before it, with a
# list of 13). The card needs its 6 and the right column its 8 to keep their templates, so the list gives the two columns
# up; its columns need ~663 UI px and 11 is ~886 (16:9 runs on 10).
FIXTURES_PLAN = {'CalendarFixtures': (0, 0, 11, 9, 11), 'FixtureTeamBody': (11, 0, 6, 9, 6),
                 'MatchReport': (17, 0, 8, 5, 8), 'PreviousMeetings': (17, 5, 8, 4, 8)}
FIXTURES_SIDE = (8, 4)          # the template the match report and previous meetings draw at 21:9
# 16:9 (20 columns, docs/release-16x9.md): the list keeps 10 (its columns need ~663 UI px), the match card its 6, and the
# report and previous meetings stack in a column of 4 on their 4x4 templates (FM ships 2x1, 2x2, 4x2, 4x4, 8x4). Pinned.
# FM's 4x4 match report is only FixtureInfo (the match card's header again, which Outlier hides in the 8x4), so at 16:9 the
# report's 4x4 slot draws the 8x4 template Outlier rebuilt (match stats across the tile in the clubs' colours). 16:9 check
# 2 (20 Dec, S10, dump c2fsr): FM drew MatchReportTile_4x4 although the slot's config named the 8x4 template: it takes the
# template from the tile description's configuration of the slot's size. So at 16:9 the description's 4x4 entry names the
# 8x4 template as well. FM's own layouts use this tile at 4x2 and 2x2 only (27.2.1: 11 slots), so no FM screen changes.
FIXTURES_PLAN_169 = {'CalendarFixtures': (0, 0, 10, 9), 'FixtureTeamBody': (10, 0, 6, 9),
                     'MatchReport': (16, 0, 4, 5), 'PreviousMeetings': (16, 5, 4, 4)}
FIXTURES_SIDE_169 = (4, 4)


@patch(TILE_LAYOUTS, 'Fixture Schedule: narrower list, match card, and a full match report with stats')
def fixture_schedule_layout(ctx):
    """Portal > Calendar > Fixtures. Nathan 23:21: "Improve the detail of the match report on the side of the fixture
    schedule. Make the actual fixtures narrower if you aren't going to use the space in the columns." Measured on Nathan's
    screenshot: this grid fits 27 columns (pitch ~125 screen px); FM's list grew to ~17 with Opposition and Competition
    stretched far apart. Now: list 12 (fixed), match card 6 (grows into any spare column), and a right column of 8 with
    FM's large Match Report tile (score, scorers, and match stats: shots, on target, xG, corners... as bars) over the
    head-to-head. 12 + 6 + 8 = 26."""
    from matchday import _desc
    o = ctx.objs.get('CalendarToolFixturesGridComposition-Large')
    if not o: print('SKIP: no CalendarToolFixturesGridComposition-Large'); return None
    tt = o.read_typetree(); g = {c['m_elementID']: c for c in tt['m_gridComponents']}
    if set(g) != {'FixtureTeamBody', 'PreviousMeetings', 'MatchReport', 'CalendarFixtures'}:
        print('SKIP: Fixture Schedule layout is not the one this was written for'); return None
    if ctx.aspect == '16:9':
        plan, side = {k: (x, y, w, h, w) for k, (x, y, w, h) in FIXTURES_PLAN_169.items()}, FIXTURES_SIDE_169
    else:
        plan, side = FIXTURES_PLAN, FIXTURES_SIDE
    for k, (x, y, w, h, mx) in plan.items():
        c = g[k]; c['m_location'] = {'x': x, 'y': y, 'width': w, 'height': h}
        c['m_minSize'] = {'x': w, 'y': h}; c['m_maxSize'] = {'x': mx, 'y': h}
    for k, desc in (('MatchReport', 'MatchReportTileDescription'), ('PreviousMeetings', 'PreviousMeetingsTileDescription')):
        _, d = _desc(ctx, desc)
        confs = (d or {}).get('<Configurations>k__BackingField', [])
        sized = {}
        for c in confs: sized.setdefault((c['Size']['x'], c['Size']['y']), c)   # the first of a size, as FM lists them
        if side not in sized: print(f'SKIP: no {side[0]}x{side[1]} template for', desc); return None
        cfg = copy.deepcopy(sized[side])
        if k == 'MatchReport' and side != FIXTURES_SIDE:
            if FIXTURES_SIDE not in sized: print('SKIP: no 8x4 template for', desc); return None
            cfg['AssetRef'] = copy.deepcopy(sized[FIXTURES_SIDE]['AssetRef'])
            sized[side]['AssetRef'] = copy.deepcopy(sized[FIXTURES_SIDE]['AssetRef'])    # what FM reads (see above)
            ctx.objs[desc].save_typetree(d)
        g[k]['m_gridElementConfigs'] = [cfg]
    o.save_typetree(tt)
    if ctx.aspect == '16:9':
        return ('list 10, card 6, match report 4x5 (on the 8x4 stats template, its description\'s 4x4 entry too) + previous '
                'meetings 4x4 (20 columns)')
    return 'list 11, card 6, match report 8x5 + previous meetings 8x4'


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
YOUTH_PLAN = {'SquadYouthSetupTeamOverview': (0, 0, 12, 7, 100),
              'Facilities': (0, 7, 4, 3, 6), 'YouthCandidates': (4, 7, 4, 3, 6), 'Loans': (8, 7, 4, 3, 6),
              'YouthSquad': (12, 0, 4, 4, 6), 'YouthSquad2': (16, 0, 4, 4, 6),
              'YouthFixtureSchedule': (12, 4, 4, 6, 6), 'Competitions': (16, 4, 4, 6, 6)}
# (A5 S30: the candidates table held 1 row in a 12 x 10 panel; it is 7 tall now with Facilities, Intake and Loans under
#  it, and both fixture lists run the full height on the right instead of stopping on a half row.)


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


# 21:9 (v1.0 audit, 19 Dec 0.7.79 dump v1fina): the right column was the three budgets at 6x2 over FFP at 6x4, and the FFP
# tile drew one line of text in 312 px of tile. The column is pinned 6 wide; every slot is exactly the size of the
# template it should draw (FM picks the template from the slot size): wage budget 6x4 (FM's hero tile: available and
# spending side by side over its wage spending history chart, club.FinanceWageExpenditureHistory), FFP 6x2 on its 4x2
# template (FM's own size for it in the Standard layout; the three tiles its picker offers all have a 4x2).
# Graphs 14 wide (the only growable tile in every row: 21 at 3440, 14 at 20 columns, so the column fits at 16:9 too).
FIN_PLAN = {'TransferBudget': (14, 0, 6, 2, (4, 2)), 'ScoutingBudget': (14, 2, 6, 2, (4, 2)),
            'WageBudget': (14, 4, 6, 4, (6, 4)), 'FinancesFfp': (14, 8, 6, 2, (4, 2))}
FIN_GRAPHS = (0, 0, 14, 10)        # FinancesOverviewGraphs: location; its min width is the same 14, max stays FM's 100


@patch(TILE_LAYOUTS, 'Finances: budgets pinned 6 wide, wage budget 6x4 with its chart, FFP 6x2')
def finances_layout(ctx):
    """Club Finances (Large): FM's budgets and FFP column was 4 of 20 columns and cut "Continental Club Competitions"."""
    o = ctx.objs.get('ClubFinancesCardGridComposition-Large')
    if not o: print('SKIP: no ClubFinancesCardGridComposition-Large'); return None
    tt = o.read_typetree(); gcs = {g['m_elementID']: g for g in tt['m_gridComponents']}
    want = set(FIN_PLAN) | {'FinancesOverviewGraphs'}
    if set(gcs) != want or len(tt['m_gridComponents']) != len(want):
        print('SKIP: Finances layout is not the one this was written for'); return None
    byid = {x.path_id: x for x in ctx.env.objects}
    confs = {}
    for eid, (x, y, w, h, cfg) in FIN_PLAN.items():
        g = gcs[eid]; picked = []
        if not g['m_configDescriptions']: print(f'SKIP: {eid} has no tile descriptions'); return None
        for ptr in g['m_configDescriptions']:
            d = byid.get(ptr['m_PathID'])
            c = next((c for c in d.read_typetree()['<Configurations>k__BackingField']
                      if (c['Size']['x'], c['Size']['y']) == cfg), None) if d else None
            if c is None: print(f'SKIP: {eid} has a tile without a {cfg[0]}x{cfg[1]} template'); return None
            picked.append(copy.deepcopy(c))
        confs[eid] = picked
    for eid, (x, y, w, h, cfg) in FIN_PLAN.items():
        g = gcs[eid]
        g['m_location'] = {'x': x, 'y': y, 'width': w, 'height': h}
        g['m_minSize'] = {'x': w, 'y': h}; g['m_maxSize'] = {'x': w, 'y': h}
        g['m_gridElementConfigs'] = confs[eid]
    g = gcs['FinancesOverviewGraphs']; x, y, w, h = FIN_GRAPHS
    g['m_location'] = {'x': x, 'y': y, 'width': w, 'height': h}
    g['m_minSize']['x'] = min(g['m_minSize']['x'], w)
    o.save_typetree(tt)
    return 'budgets 6x2, wage budget 6x4, FFP 6x2 (pinned); graphs 14 and growing'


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
    if jobs: n += _tag(t, jobs, 'olr-stf-grow')   # B1 audit S05: inline height 55% left the list scrolling over empty space
    t.save()
    return f'{n} tags'


@patch(GLOBAL, 'Staff role lists: role names on one line')
def staff_role_names(ctx):
    """B4 dump (workflow/dumps/B4-s05-staff-jobs.txt): the role-name cell is 388 px wide but #JobName is held at 135.8 px,
    so "Head of Youth Development" and "Coaches (Assistant, General, ...)" wrapped to 2-3 lines. Tagged for rework.uss."""
    t = ctx.tree('ClubStaffJobNameColoredCell')
    if not t: print('SKIP: ClubStaffJobNameColoredCell not found'); return None
    r = _one(t, 'JobName', 'staff role name')
    if not r: return None
    n = _tag(t, r, 'olr-stf-name'); t.save()
    return f'{n} tag'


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
    n += 1 + _tag(t, grp, 'wrap-buttons-mode', 'olr-ps-types', 'olr-lit') + _tag(t, btn[0], 'olr-ps-cat') \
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

# MEASURED 23:12 on Nathan's 3440 screenshots: this grid's column pitch is ~126.5 screen px, so only ~27 columns fit
# (not the ~37 of the match screens). FM centres a grid that is too wide, which is why 36- and 30-column layouts lost the
# table's left edge and the extra column's right edge at once. Block 22 (grows to fill) + one column of 4 = 26.
COMP_SITE_BLOCK_W = 21       # 25 columns beside the main page list; the block's largest template is 20 wide
# B1 (14 Dec) in game: the 4x4 team stats tile cut its last lines (two lists of 2 rows at a fixed 50 USS px each, plus
# headings, need ~5 rows) while fixtures (header strip already shows the round) sat half empty. Fixtures: FM's 4x2
# template (2 fixtures) in 3 rows; team stats 4x4 template given 5 rows.
COMP_SITE_COLUMN = (('FixturesTileDescription', 0, 0, 4, 3, (4, 2)),
                    ('CompetitionStatsTileDescription', 0, 3, 4, 5, (4, 4)))


@patch(TILE_LAYOUTS, 'Competition overview: a column of this round\'s fixtures and team stats beside the block')
def competition_site_more(ctx):
    """Competition > Overview (league). FM's Large layout is one block (table, top players, transfers, news) stretched
    across the screen. Nathan 21:50: "show more information"; 23:13: improve the display and use of space. A fixed
    column of 4 (this round's fixtures, team stats leaders) sits right of the block; the block keeps at least 21 columns
    and takes any spare. Fixed places (not optional slices, which FM adds after measuring and made the page jump)."""
    if ctx.aspect == '16:9':      # the block's largest template is 20x8: at 20 columns FM's own layout fills the screen
        return Unused('21:9 only (at 16:9 FM\'s own 20-column block fills the screen)')
    o = ctx.objs.get('CompetitionSiteLeagueComposition - Large')
    if not o: print('SKIP: CompetitionSiteLeagueComposition - Large not found'); return None
    tt = o.read_typetree(); gcs = tt['m_gridComponents']
    if [g['m_elementID'] for g in gcs] != ['CompetitionSiteBlock']:
        print('SKIP: competition site layout is not the one this was written for'); return None
    col = [_component(ctx, d, COMP_SITE_BLOCK_W + x, y, w, h, cfg=c) for d, x, y, w, h, c in COMP_SITE_COLUMN]
    if not all(col): return None
    gcs[0]['m_location']['width'] = COMP_SITE_BLOCK_W; gcs[0]['m_minSize']['x'] = COMP_SITE_BLOCK_W
    gcs.extend(col)
    o.save_typetree(tt)
    return f'block {COMP_SITE_BLOCK_W} (grows) + column of 4: fixtures 4x3, team stats 4x5 = {COMP_SITE_BLOCK_W + 4} columns'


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


# (22:13-22:36 a 5-row Performance Data row was tried: at the bottom of the scroll it hid that tile's header under the
#  player header. FM-port's 4 + 4 rows fill the view exactly, so the layout stays as patches.OVERVIEW_PLAN has it.)


# ---------------------------------------------------------------- Data Hub > Formation Analysis
@patch(GAMEWORLD, 'Data Hub Formation Analysis: each side is its formations table with a preview of the selected one')
def formation_analysis(ctx):
    """Tactics > Data Hub > Formation Analysis (TeamReportExpectedFormationView, also the opposition report's Expected
    Formation). FM shows, per side (in / out of possession), a pitch, the clear-cut chances figure and two sentences,
    with the list of formations underneath. Nathan 22:13 "Overhaul", 22:48 "This isn't serving a purpose": the list,
    which answers the real question (which formations we used, how often, and what they created or conceded), spilled
    out of its box under an oversized pitch. Now each side is a boxed panel with the formations table filling it on the
    left (it scrolls inside the box) and, on the right, a compact preview of the selected row: title, pitch, the
    chances figure and the two facts as small chips. Selecting a row updates the preview (FM's own binding)."""
    n = 0
    t = ctx.tree('TeamReportExpectedFormationView')
    if not t: print('SKIP: TeamReportExpectedFormationView not found'); return None
    def kind(r): return (t.refs[r].get('data') or {}).get('m_FullTypeName', '')
    for half_name, pitch_name in (('IP-ComponentElement', 'Pitch-Frame'), ('OOP-Frame', 'oop-pitch-frame')):
        half, pitch = _one(t, half_name, 'Formation Analysis'), _one(t, pitch_name, 'Formation Analysis')
        if half is None or pitch is None: return None
        kids = [k for k in t.children(half) if not kind(k).endswith('Component')]   # (component records are children too)
        table = [k for k in kids if any(kind(c).endswith('StreamedTable') for c in t.children(k))]
        if len(kids) != 3 or len(table) != 1 or table[0] == kids[0]:
            print('SKIP: Formation Analysis', half_name, 'is not the layout this was written for'); return None
        n += _tag(t, half, 'olr-fa-half') + _tag(t, kids[0], 'olr-fa-preview') + _tag(t, table[0], 'olr-fa-tablewrap')
        n += _tag(t, t.refs[pitch]['data']['m_Parent']['rid'], 'olr-fa-pitchrow') + _tag(t, pitch, 'olr-fa-pitch')
        n += _tag(t, t.children(table[0])[0], 'olr-fa-table')
        # Outlier's formation comparison chart (plugin) goes above the table: #OlrFaIpChart / #OlrFaOopChart
        slot, _ = t.add_ve(table[0], ['olr-fa-chart'], 'OlrFaIpChart' if half_name.startswith('IP') else 'OlrFaOopChart',
                           972000 if half_name.startswith('IP') else 972100)
        t.refs[table[0]]['data']['m_Children'].insert(0, {'rid': slot}); n += 1
    # the two sides share the width equally (23:12: IP was squeezed narrow; both carry inline widths, OOP's wrapper grew)
    for name in ('IP-ComponentElement', 'OOP-BindingRemapper'):
        r = _one(t, name, 'Formation Analysis')
        if r is None: return None
        n += _tag(t, r, 'olr-fa-side')
    want = {'Ip-Info-Frame': 'olr-fa-info', 'oop-Info-Frame': 'olr-fa-info',
            'ip-data-text': 'olr-fa-figure', 'oop-data-text': 'olr-fa-figure', 'ip-clearcut-text': 'olr-fa-label',
            'oop-clearcut-text': 'olr-fa-label', 'ip-chance-text': 'olr-fa-fact', 'ip-formationused-text': 'olr-fa-fact',
            'oop-chance-text': 'olr-fa-fact', 'oop-usedfor-text': 'olr-fa-fact'}
    for name, cls in want.items():
        r = _one(t, name, 'Formation Analysis')
        if r is None: return None
        n += _tag(t, r, cls)
        if cls == 'olr-fa-fact': n += _tag(t, t.refs[r]['data']['m_Parent']['rid'], 'olr-fa-chip')
    t.save()
    t = ctx.tree('TeamReportExpectedFormationBlock_16x7')
    if t:
        top = [r for r in t.refs if (t.refs[r].get('data') or {}).get('m_FullTypeName', '').endswith('ComponentElement')]
        if len(top) == 1: n += _tag(t, top[0], 'olr-fa'); t.save()
    return f'{n} changes'


# ---------------------------------------------------------------- Squad > Loans (Loan Management)
LOAN_VIEW = 'PlayerLoansCompactTable'          # the screen's default view
# (column, view to copy it from, width, min width): the whole set, in order. 22:36 in game the table had ~1,780 layout px
# and 2,170 px of columns, so FM squeezed every column to its minimum and dates, wages, divisions and happiness were cut.
# The set now fits in ~1,760 px at full width: the Loan Report button column goes (the report panel beside the list has
# the same button) and so does the parent contract column; counts and icons are narrow.
# 0.7.89: the loan's end date is drawn by FM's expiry cell (the factory gives both expiry columns the same template, with
# its clock), so it takes the squad views' width: a date like "28/12/2033" needed 112.5 of the 112 it had. The name gives
# the 4 units (246 still leaves the longest name, 214 with its picture, 32 spare), so the set's total is unchanged.
EXPIRES = 116.0                                 # patches.EXPIRES: the clock and the widest date ("30/10/2040" 114.9)
LOAN_COLS = (('inf-team', LOAN_VIEW, None, None), ('portrait-name', LOAN_VIEW, 246, 230),
             ('position', LOAN_VIEW, 140, 130), ('age', LOAN_VIEW, 44, 40), ('club', LOAN_VIEW, 170, 160),
             ('club-division', LOAN_VIEW, 210, 200), ('ability-progress', LOAN_VIEW, 70, 64),
             ('wage', 'PlayerLoansContractTable', 104, 100), ('loan-contract-expirydate', LOAN_VIEW, EXPIRES, 110),
             ('transfer-value', 'PlayerLoansContractTable', 150, 146), ('loan-happiness', LOAN_VIEW, 124, 120),
             ('loan-apps', LOAN_VIEW, 46, 44), ('loan-goals', LOAN_VIEW, 46, 44), ('loan-assists', LOAN_VIEW, 46, 44),
             ('match-sharpness', 'PlayerLoansFitnessTable', 64, 60), ('form', LOAN_VIEW, 84, 80),
             ('loan-average-rating', LOAN_VIEW, 72, 66))


@patch(TABLE_VIEWS, 'Loans: one column set that fits the width (wage, value, match sharpness; nothing cut)')
def loans_table_more(ctx):
    """Squad > Loans, Compact view (ctrl27-ultrawide's column set, see patches.table_fixes). Nathan 22:25: "Overhaul the
    loan management screen", 22:36: still cramped and cut. The view is rebuilt from LOAN_COLS: each loanee shows their
    wage, value and match sharpness (from FM's own Contract and Fitness loan views) beside the loan facts, every column
    at a width its contents fit."""
    views = {}
    for n in (LOAN_VIEW, 'PlayerLoansContractTable', 'PlayerLoansFitnessTable'):
        o = ctx.objs.get(n)
        if not o: print('SKIP: loans view not found', n); return None
        views[n] = (o, o.read_typetree())
    have = [c['m_columnID'] for c in views[LOAN_VIEW][1]['m_tableView']['m_tableConfig']]
    if 'loan-report' not in have or 'club' not in have:
        print('SKIP: loans view is not the column set this was written for'); return None
    cols = []
    for cid, frm, w, mn in LOAN_COLS:
        src = [c for c in views[frm][1]['m_tableView']['m_tableConfig'] if c['m_columnID'] == cid]
        if cid == 'portrait-name':        # FM's widest breakpoint copy only (the 230px one is for small screens)
            src = sorted(src, key=lambda c: -c['m_columnMetadata']['m_widthOverride'])[:1]
        if not src: print('SKIP: loans column not found', cid, frm); return None
        c = copy.deepcopy(src[0]); m = c['m_columnMetadata']
        if w is not None:
            m['m_widthOverride'] = float(w); m['m_minWidthOverride'] = float(mn); m['m_applicableBreakpoints'] = -1
        cols.append(c)
    views[LOAN_VIEW][1]['m_tableView']['m_tableConfig'] = cols
    views[LOAN_VIEW][0].save_typetree(views[LOAN_VIEW][1])
    return f'{len(cols)} columns, ~{sum(w or 0 for _, _, w, _ in LOAN_COLS):.0f} px'


LOAN_SUGGEST_PLAN = {'Suggestions': (0, 0, 12, 9, 100), 'PortalPlayerReport': (12, 0, 4, 3, 6),
                     'PlayerTrainingOverview': (16, 0, 4, 3, 6), 'Playing Time': (12, 3, 4, 3, 6),
                     'FItness': (16, 3, 4, 3, 6), 'PlayerContractNegotiationTile': (12, 6, 8, 3, 12)}


@patch(TILE_LAYOUTS, 'Loans > Suggestions: list beside the selected player tiles')
def loans_suggestions_layout(ctx):
    """FM puts the suggestions list (usually two or three players) across the whole screen and the selected player's
    report, training, playing time, fitness and contract tiles in a thin strip under it: a mostly empty page (22:36).
    The list takes the left 12 columns (and spare width), the five tiles a 2-column stack on the right, each 3 rows."""
    o = ctx.objs.get('SquadLoansCardSuggestionsComposition-Large')
    if not o: print('SKIP: SquadLoansCardSuggestionsComposition-Large not found'); return None
    tt = o.read_typetree(); by = {g['m_elementID']: g for g in tt['m_gridComponents']}
    if sorted(by) != sorted(LOAN_SUGGEST_PLAN):
        print('SKIP: loan suggestions layout is not the one this was written for', sorted(by)); return None
    for k, (x, y, w, h, mx) in LOAN_SUGGEST_PLAN.items():
        g = by[k]; g['m_location'] = {'x': x, 'y': y, 'width': w, 'height': h}
        g['m_minSize'] = {'x': w, 'y': h}; g['m_maxSize'] = {'x': mx, 'y': h}
    o.save_typetree(tt)
    return 'list 12 wide, five tiles stacked right'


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
    # Outlier's loans summary (plugin, 22:50 "rework it with a data focus"): a strip under the title row
    slot, _ = t.add_ve(kids[0], ['olr-loan-summary'], 'OlrLoanSummary', 973000)
    t.refs[kids[0]]['data']['m_Children'].insert(1, {'rid': slot}); n += 1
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
                elif d.get('m_FullTypeName', '').endswith('BindingRemapper'):
                    n += _tag(t, r, 'olr-hide')          # "Form - Last 5": the plugin's loan chart shows it (23:06)
                elif r != t.children(body)[0]: n += _tag(t, r, 'olr-loan-sec')
            # the selected loanee's Outlier chart (plugin) under the loanee's name
            slot, _ = t.add_ve(body, ['olr-loan-chart'], 'OlrLoanChart', 973100)
            t.refs[body]['data']['m_Children'].insert(1, {'rid': slot}); n += 1
            t.save()
    return f'{n} changes'




# ---------------------------------------------------------------- Finances: breakdown table columns
# (column, width, min width, grow) in layout px. Nathan 23:22 ("Fix these columns", "The headers"): FM's widths (item 250,
# total 142, % 85, last month ~85 = ~560 px) don't fit the ~415 px the table has beside its pie, so FM squeezed the columns,
# cut "Total Percentage" and "Last Month" and pushed the last values under the scrollbar. Measured from Nathan's shot (1.525 x):
# header "Total Percentage" ~112 px, "Match Day Income" ~131, "£424,257" ~62, arrow + "-91.6%" ~64. Sum 412.
# 14 Dec (A1214-S03, dump s03-fin-item): item 134 cut "Non-Football Costs", "Director Emoluments" (~164 needed).
# Pie slot 340 -> 324 and box sides 4 give the table 440; total 82 ("£954,169" ~62). Sum 440.
FIN_BREAKDOWN_COLS = {'item': (174, 150, 1.0), 'total': (82, 80, -1.0), 'totalpercentage': (112, 112, -1.0),
                      'lastmonth': (72, 72, -1.0)}


@patch(TABLE_VIEWS, 'Finances: breakdown table columns sized to fit beside the pie (whole headers, nothing clipped)')
def finance_breakdown_columns(ctx):
    """Finances overview income and expenditure breakdown tables (FinancesOverviewBreakdownTableViewSettings): every
    column at a width its header and values fit (see FIN_BREAKDOWN_COLS); the item column takes any spare width."""
    o = ctx.objs.get('FinancesOverviewBreakdownTableViewSettings')
    if not o: print('SKIP: finance breakdown view not found'); return None
    tt = o.read_typetree(); cols = tt['m_tableView']['m_tableConfig']
    if sorted(c['m_columnID'] for c in cols) != sorted(FIN_BREAKDOWN_COLS):
        print('SKIP: finance breakdown view is not the column set this was written for'); return None
    for c in cols:
        w, mn, g = FIN_BREAKDOWN_COLS[c['m_columnID']]; m = c['m_columnMetadata']
        m['m_widthOverride'] = float(w); m['m_minWidthOverride'] = float(mn); m['m_growWeight'] = float(g)
    o.save_typetree(tt)
    return f'{len(cols)} columns, {sum(w for w, _, _ in FIN_BREAKDOWN_COLS.values())} px'


@patch(GAMEWORLD, 'Fixture Schedule: match report = full-width match stats (bars across the tile, numbers in fixed columns)')
def fixture_match_report(ctx):
    """MatchReportTile_8x4 (only the Fixture Schedule uses it). Nathan 00:00: bars were ~70 px stubs, home numbers sat
    wherever their content-sized frame put them, and FixtureInfo repeated the match card's header over an empty half.
    FixtureInfo and its divider go; the stats take the tile; numbers sit in 56 px columns; bars span the rest."""
    t = ctx.tree('MatchReportTile_8x4')
    if not t: print('SKIP: MatchReportTile_8x4 not found'); return None
    content = _one(t, 'Content', 'match report'); stats = _one(t, 'MatchStats', 'match report')
    if not content or not stats: return None
    kids = [k for k in t.children(content) if not t.refs[k]['data'].get('m_FullTypeName', '').endswith('Component')]
    if len(kids) != 3 or kids[2] != stats: print('SKIP: match report content not as expected'); return None
    n = _tag(t, kids[0], 'olr-hide') + _tag(t, kids[1], 'olr-hide') + _tag(t, stats, 'olr-mr-stats')
    lst = _one(t, 'Stats', 'match report')      # inline align-self: center (USS can't beat it): width 100% instead
    if not lst: return None
    n += _tag(t, lst, 'olr-mr-row')
    for rid in t.with_class('tile-states-stats_row'): n += _tag(t, rid, 'olr-mr-row')
    for rid in t.with_class('data_display-graph-stats-row'):
        n += _tag(t, rid, 'olr-mr-bar')
        for k in t.children(rid):
            nm = (t.sd(t.refs[k]) or {}).get('data', {}).get('name')
            if nm in ('Left-frame', 'Right-frame'): n += _tag(t, k, 'olr-mr-num')
            elif t.refs[k]['data'].get('m_FullTypeName', '').endswith('BindingRemapper'): n += _tag(t, k, 'olr-mr-track')
    if n != 29: print('SKIP: match report: expected 29 tags, got', n); return None
    t.save()
    return f'{n} tags'


@patch(GAMEWORLD, 'Fixture Schedule: match report bars in the clubs\' match kit colours')
def fixture_match_report_colours(ctx):
    """Nathan 00:24: "should be club colours". FM's in-match stats (MatchStats_4x8) colour each half of a split bar with an
    SIStyleSetter bound to HomeTeamKit/AwayTeamKit.TextBackgroundColour (Team.KitForMatch: FM picks a non-clashing kit).
    Those setters are copied into each bar half here; a remapper round #Stats gives them the two kits from the fixture."""
    t = ctx.tree('MatchReportTile_8x4'); g = ctx.other(GLOBAL)
    if not t or 'MatchStats_4x8' not in g or t.named('OlrKits'): print('SKIP: match report colours'); return None
    src = Tree(g['MatchStats_4x8'])
    setters = {}
    for rid, r in src.refs.items():
        if not (r.get('data') or {}).get('m_FullTypeName', '').endswith('SIStyleSetter'): continue
        d = (src.sd(r) or {}).get('data') or {}
        if d.get('BindFunction'):
            p = d['BindFunction']['m_inputs']['m_variable']['m_argumentBytes']
            side = 'home' if b'HomeTeamKit' in bytes(p) else 'away' if b'AwayTeamKit' in bytes(p) else None
            if side and side not in setters: setters[side] = rid
    stats = _one(t, 'Stats', 'match report colours'); ms = _one(t, 'MatchStats', 'match report colours')
    if len(setters) != 2 or not stats or not ms: print('SKIP: match report colours: parts', setters); return None
    # remapper between #MatchStats and #Stats
    rm0 = next(rid for rid, r in t.refs.items() if (r.get('data') or {}).get('m_FullTypeName') == 'SI.Bindable.BindingRemapper')
    el = copy.deepcopy(t.refs[rm0]); sd = copy.deepcopy(t.sd(el)); w, srid, u = t.rid(), t.rid(), t.uid(975001)
    el['rid'] = w; el['data'].update({'m_Id': u, 'm_Parent': {'rid': ms}, 'm_Children': [{'rid': stats}],
                                      'm_SerializedData': {'rid': srid}, 'm_RuleIndex': -1, 'm_Classes': ['flex-grow-class', 'olr-mr-row']})
    sd['rid'] = srid; sd['data']['uxmlAssetId'] = u; sd['data']['name'] = 'OlrKits'
    sd['data']['Mappings'] = [{'m_serialisedType': 0, 'from': f, 'to': {'m_path': p}, 'type': {'id': 0}}
                              for f, p in (('HomeTeamKit', 'fixture.HomeTeam.Club'), ('AwayTeamKit', 'fixture.AwayTeam.Club'))]
    t.R.extend([el, sd]); t.refs[w] = el; t.refs[srid] = sd
    kids = t.refs[ms]['data']['m_Children']; kids[kids.index({'rid': stats})] = {'rid': w}
    t.refs[stats]['data']['m_Parent'] = {'rid': w}
    # each bar half: FM's plain coloured child -> the kit-coloured setter (with its own child)
    n = 0
    for half, side in (('custom-slidable-bar-left', 'home'), ('custom-slidable-bar-right', 'away')):
        for h in t.named(half):
            old = t.children(h)
            if len(old) != 1: print('SKIP: match report colours: bar half', h); return None
            t.refs[h]['data']['m_Children'] = []
            c = t.clone(src, setters[side], h, 975101 + n * 10); n += 1
            t.refs[h]['data']['m_Children'].append({'rid': c})
            # 00:39 in game: KitForMatch is empty for a past fixture (bars drew unfilled): the club's own colour instead
            d = t.sd(t.refs[c])['data']; path = ('HomeTeamKit' if side == 'home' else 'AwayTeamKit') + '.PrimaryColor'
            a = bytes(d['BindFunction']['m_inputs']['m_variable']['m_argumentBytes'])
            first = struct.unpack('<I', a[1:5])[0]; tail = a[5 + first:]
            d['BindFunction']['m_inputs']['m_variable']['m_argumentBytes'] = list(
                b'\x02' + arg(b'SI.VisualScripting.GenericVisualArg`1[SI.Bindable.BindingPath]', b'\x01' + vs(path.encode())) + tail)
            d['PrimaryColorDataLink'] = {'m_path': path}
    if n != 10: print('SKIP: match report colours: halves', n); return None
    t.save()
    return f'{n} bar halves in kit colours'


# Nathan 14 Dec 08:20: "The competition colour should've been kept; it's a useful visual indicator at a glance of which
# competition the fixture you're looking at is, or the page you're on is." The patches that hid FixtureBackground
# (fixture_no_comp_tint, 00:39) and painted calendar cards slate (calendar_fixture_cards_slate, A1214-S04) are gone, so
# fixture tiles, calendar cards and match cards show FM's competition colours again; Competitions headers keep FM's tint.
# A1214-S25: plain FM competition colour (agreed with Look L15: no veil, same as the restored page headers).


# B1 audit (A1214-S03, no truncation where there is room): measured on screens/B1 (1568 frame px = 2255 USS px).
# Player profile Season Stats: the competition column (grow 1) got ~144 USS px ("Champions Le...", "Johan Cruijff S...")
# while eleven auto-width stat columns spread ~72 USS px each over a ~777 px table. Stat columns get fixed widths that
# fit header and values (516 px), so the competition name takes the remaining ~260.
# 23 Dec (Nathan: "Also needs some outlier polish"): 260 still cut "CONMEBOL World Cup Qualifiers" and "Dutch Second Division", so
# the stat columns are as wide as their longest figure and heading (470), and a goalkeeper's, never fixed before, are too.
SEASON_STATS_COLS = {'total-apps': 52, 'gls': 34, 'asts': 34, 'expected-goals': 46, 'expected-assists': 46, 'pens': 40,
                     'player-of-match': 40, 'yellow': 32, 'red': 32, 'shots-on-target-percentage': 60, 'average-rating': 54}
SEASON_KEEPER_COLS = {'total-apps': 52, 'clean-sheets': 44, 'conceded': 44, 'saves-held': 44, 'saves-tipped': 44, 'saves-parried': 44,
                      'penalties-saved': 44, 'player-of-match': 40, 'yellow': 32, 'red': 32, 'average-rating': 54}
# Fixture Schedule list: opposition and competition both grew, so "UEFA Champions League L..." was cut beside short
# club names. Opposition fixed at 200 (longest seen "Borussia Dortmund" + crest ~175), the long date at 125.
CAL_FIXTURE_COLS = {'opposition': (200, 0.0)}
# Previous Meetings 8x4 (A1214-S03, dump s03-pm-stadium): stadium 158 cut "Parkstad Limburg Stadion" (~170 needed);
# competition 238 had ~60 spare. Same 616 total.
PREV_MEET_COLS = {'stadium': 180, 'competition': 216}
# Profile Career Stats (A1214-S06, A2 shot 08): FM's default year column cut "30-33" to "30-..." with the tile a third empty; at 80 it
# and the figures left "Roda JC Kerkrade" cut (23 Dec, 0.13), and so did 56 and 44 (0.14: 146 units for crest and name). Now they have 174.
CAREER_COLS = {'year': 50, 'total-apps': 38, 'goals': 32, 'clean-sheets': 34, 'assists': 32, 'player-of-the-match': 36}


@patch(TABLE_VIEWS, 'Season stats and Fixture Schedule list: names whole (fixed stat columns, competition takes the rest)')
def names_whole_tables(ctx):
    n = 0
    for view, want in [(f'PlayerSeasonStatsTile{size}{who}TableViewSettings', cols) for size in ('Large', '')
                       for who, cols in (('Outfield', SEASON_STATS_COLS), ('Goalkeeper', SEASON_KEEPER_COLS))]:
        o = ctx.objs.get(view)
        if not o: print('SKIP: no', view); continue
        tt = o.read_typetree(); cols = tt['m_tableView']['m_tableConfig']
        if not set(want) <= {c['m_columnID'] for c in cols}:
            print('SKIP:', view, 'is not the column set this was written for'); continue
        for c in cols:
            w = want.get(c['m_columnID'])
            if w is None: continue
            m = c['m_columnMetadata']; m['m_widthOverride'] = float(w); m['m_minWidthOverride'] = float(w); m['m_growWeight'] = 0.0
            n += 1
        o.save_typetree(tt)
    o = ctx.objs.get('CalendarFixtureTableViewSettings')
    if o:
        tt = o.read_typetree(); cols = tt['m_tableView']['m_tableConfig']
        for c in cols:
            m = c['m_columnMetadata']
            if c['m_columnID'] in CAL_FIXTURE_COLS:
                w, g = CAL_FIXTURE_COLS[c['m_columnID']]
                m['m_widthOverride'] = float(w); m['m_minWidthOverride'] = float(w); m['m_growWeight'] = g; n += 1
            elif c['m_columnID'] == 'date' and m['m_widthOverride'] == 160.0:
                m['m_widthOverride'] = 125.0; m['m_minWidthOverride'] = 125.0; n += 1
        o.save_typetree(tt)
    else: print('SKIP: no CalendarFixtureTableViewSettings')
    o = ctx.objs.get('PreviousMeettingFixtureTableViewSettings_8x4')
    if o:
        tt = o.read_typetree(); cols = tt['m_tableView']['m_tableConfig']
        if sum(c['m_columnMetadata']['m_widthOverride'] for c in cols) != 616.0:
            print('SKIP: Previous Meetings 8x4 is not the 616 px view this was written for')
        else:
            for c in cols:
                w = PREV_MEET_COLS.get(c['m_columnID'])
                if w is None: continue
                m = c['m_columnMetadata']; m['m_widthOverride'] = float(w); m['m_minWidthOverride'] = float(w); n += 1
            o.save_typetree(tt)
    else: print('SKIP: no PreviousMeettingFixtureTableViewSettings_8x4')
    # A1214-S08 (dump B12-s08-cl2): CL table team cell 149 (scrollbar) < "Borussia Dortmund" 156. B13: 8xN alone at 30
    # changed nothing, so the overview block uses another of the set (the row has 11 cells: 12xN with inf/form at 0).
    # All three: stats 32 -> 28 (two-digit values and 3-letter headers fit), team ~149 -> ~181.
    for view in ('CompetitionStagesTile_6xN_TableViewSettings', 'CompetitionStagesTile_8xN_TableViewSettings',
                 'CompetitionStagesTile_12xN_TableViewSettings'):
        o = ctx.objs.get(view)
        if not o: print('SKIP: no', view); continue
        tt = o.read_typetree()
        for c in tt['m_tableView']['m_tableConfig']:
            m = c['m_columnMetadata']
            if c['m_columnID'] not in ('position', 'inf', 'team-compact', 'form') and m['m_widthOverride'] == 32.0:
                m['m_widthOverride'] = 28.0; m['m_minWidthOverride'] = 28.0; n += 1
        o.save_typetree(tt)
    for view in ('PlayerHistorySummaryOutfieldTableViewSettings', 'PlayerHistorySummaryGoalkeeperTableViewSettings'):
        o = ctx.objs.get(view)
        if not o: print('SKIP: no', view); continue
        tt = o.read_typetree()
        for c in tt['m_tableView']['m_tableConfig']:
            w = CAREER_COLS.get(c['m_columnID'])
            if w: m = c['m_columnMetadata']; m['m_widthOverride'] = float(w); m['m_minWidthOverride'] = float(w); n += 1
        o.save_typetree(tt)
    return f'{n} columns' if n else None


@patch(GAMEWORLD, 'Squad tactics tile: Set Pieces / Pens / Opposition buttons whole')
def tactics_tile_buttons(ctx):
    """TacticsTile_4x4/_8x4 header buttons (A1214-S03, dump s03-sq-tac): the three need 314 px in a 289 px row, so
    each text was cut ("Set Pie..."). Tagging the row lets rework.uss trim the button sides (7.9 -> 4) and the Pens
    cell's gaps (7.9 -> 3): 33 px back, all three whole."""
    n = 0
    for tn in ('TacticsTile_4x4', 'TacticsTile_8x4'):
        t = ctx.tree(tn)
        if not t: print('SKIP: no', tn); continue
        rid = _one(t, 'TileHeaderElements', tn)
        if rid is None or not t.named('PenaltiesCell'): continue
        n += _tag(t, rid, 'olr-tac-btns'); t.save()
    return f'{n} rows' if n else None


@patch(GAMEWORLD, 'Competitions cards: cup tie names whole on one line (score column centred)')
def cup_tie_names(ctx):
    """Portal > Competitions cup cards (CompetitionStatesLeagueTableStagesCupTieRow_ForCompetitionBlock). A1214-S08, dump
    B11-s08-tie-p: #LeftSide/#RightSide are INLINE width 50% around the score, so each name gets ~123 px of a 325 px
    row and "Roda JC Kerkrade" (text 116.8 + icon 13.8 + gaps 11.8) was cut. Attempt 1 dropped the 50% (names whole,
    B12) but the score boxes stepped row to row (ragged). Attempts 2-3 wrapped long names, which cannot work: the list
    rows are fixed height (38.5 KNVB, 43.75 single) and UI Toolkit never re-wraps a shrunk text (B16 dump). Reviewer
    fix (attempt 4): halves stay; rework.uss wins ~14 px per side (row padding 7.9 -> 2, agg/result-type gap 7.9 -> 2,
    icon gap 3.9 -> 2) and sets the names at 12 px (B17: 13 px was ~6 px short), so every name seen fits on one line."""
    t = ctx.tree('CompetitionStatesLeagueTableStagesCupTieRow_ForCompetitionBlock')
    if not t: print('SKIP: cup tie row not found'); return None
    ids = {k: _one(t, k, 'cup tie row') for k in ('LeftSide', 'RightSide', 'Row')}
    if not all(ids.values()): return None
    pad = next((r for r in t.with_class('padding-global-padding-regular') if ids['Row'] in t.children(r)), None)
    if pad is None: print('SKIP: cup tie row padding element not found'); return None
    n = _tag(t, ids['LeftSide'], 'olr-tie-side', 'olr-tie-home') + _tag(t, ids['RightSide'], 'olr-tie-side', 'olr-tie-away')
    n += _tag(t, pad, 'olr-tie-pad'); t.save()
    return f'{n} tags'


@patch(GAMEWORLD, 'Fixture rows: venue letter clear of the result')
def fixture_row_venue(ctx):
    """FixtureRow (side Fixture Schedule tiles, e.g. Training > Overview). A1214-S09, dump B12-s09-venue2: the venue text
    (inline width 16, margin left only) sat flush against the 60 px result box, whose dot starts at its left edge:
    "Napoli  A● 0 - 2". The venue keeps its 16 px (no shrink) and gets a right margin."""
    t = ctx.tree('FixtureRow')
    if not t or not t.named('BindingRoot_FixtureRow'): print('SKIP: FixtureRow (tile row) not found'); return None
    v = _one(t, 'FixtureVenueShort', 'FixtureRow')
    if not v: return None
    n = _tag(t, v, 'olr-fx-venue')
    # A1214-S12 (dump B20-s12-comp2): the competition cell (SIVisible > CompRemapper, basis 86) shrank to 49 in the
    # 289 px tile, cutting "UCL" to "U...": rework.uss: 52 px floor (UCL needs 50; 60 cut club names, B22).
    cr = _one(t, 'CompRemapper', 'FixtureRow')
    par = [r for r in t.refs if 'data' in t.refs[r] and cr in t.children(r)] if cr else []
    if len(par) == 1: n += _tag(t, par[0], 'olr-fx-comp')
    # A1214-S12 Reviewer (dump B23-s12-club): date 100, club 170 and result 60 are UXML-inline widths (not shown in the
    # dump's inline list) that shrink together in proportion, so club names lost ~90 px. Date and result widths go;
    # rework.uss sizes date and comp to content with a floor, result 44, and only the club shrinks.
    pid = t.tt['inlineSheet']['m_PathID']
    sh = next((x for x in ctx.env.objects if x.path_id == pid), None)
    st = sh.read_typetree() if sh else None
    # The club keeps its inline 170: it holds the row's measured width above the tile's (B24: with no club width the
    # tile root shrank to its content, 190 of 289, and the club got 0). The club is the only cell that shrinks.
    club = _one(t, 'BindableSwitchElement_IsClub', 'FixtureRow')
    if club: n += _tag(t, club, 'olr-fx-club')
    for name, cls in (('FixtureDate', 'olr-fx-date'), ('BindableSwitchElement_HasResult', 'olr-fx-res')):
        r = _one(t, name, 'FixtureRow')
        if not r: continue
        n += _tag(t, r, cls)
        ri = t.refs[r]['data'].get('m_RuleIndex', -1)
        if st is None or ri < 0: print(f'SKIP: FixtureRow #{name} inline rule not found'); continue
        props = st['m_Rules'][ri]['m_Properties']
        keep = [q for q in props if q.get('m_Id') != 131105]   # width
        if len(keep) == len(props) - 1: st['m_Rules'][ri]['m_Properties'] = keep; n += 1
        else: print(f'SKIP: FixtureRow #{name} inline width not found')
    if st is not None: sh.save_typetree(st)
    else: print('SKIP: FixtureRow competition cell not found')
    t.save()
    return f'{n} tags/widths'


@patch(GLOBAL, 'Coaching team tile: role names on fewer lines')
def club_staff_roles(ctx):
    """ClubStaffTileRow (Training > Overview Coaching Team tile, 4x2). A1214-S12, dump B20-s12-coach2: the role text is
    INLINE width 136 beside a 136 px icon list holding one or two 15 px icons, so "Coaches (Assistant, General,
    Goalkeeping, Fitness)" took 3 lines and the list ran past the tile ("Coaches (Assistant, ..." cut at the bottom).
    The inline width goes; rework.uss gives the text 190 px (rows 26 + 26 + 45 = 97 of the 100 px list)."""
    t = ctx.tree('ClubStaffTileRow')
    if not t: print('SKIP: ClubStaffTileRow not found'); return None
    tx = _one(t, 'text', 'staff tile row')
    if not tx: return None
    pid = t.tt['inlineSheet']['m_PathID']
    sh = next((x for x in ctx.env.objects if x.path_id == pid), None)
    ri = t.refs[tx]['data'].get('m_RuleIndex', -1)
    if sh is None or ri < 0: print('SKIP: staff role inline rule not found'); return None
    st = sh.read_typetree(); props = st['m_Rules'][ri]['m_Properties']
    keep = [p for p in props if p.get('m_Id') != 131105]   # width
    if len(keep) != len(props) - 1: print('SKIP: staff role inline width not found'); return None
    st['m_Rules'][ri]['m_Properties'] = keep; sh.save_typetree(st)
    n = _tag(t, tx, 'olr-stf-role')
    # A5 S27: rows 26.25 tall left Recruitment Overview's Recruitment Team list (99.8 px) on a cut fourth row; the row
    # padding goes from 3.9 to 3 px each side (24.4 px rows, four whole rows).
    for r in t.with_class('padding-top-global-padding-small'): n += _tag(t, r, 'olr-stf-row')
    t.save()
    return f'inline width removed, {n} tags'


@patch(GAMEWORLD, 'News footers: category and competition whole')
def news_footer(ctx):
    """NewsItemCategoryFooter (every news tile). A1214-S16, dump B20-s16-meta2: the footer row is 267 px of items in a
    263 px hero tile, so "Competition" shrank to "Competiti..." and "Keuken Kampioen Divisie" was cut. rework.uss
    narrows the divider gaps and lets the row wrap, so a long competition goes to a second line instead."""
    t = ctx.tree('NewsItemCategoryFooter')
    if not t: print('SKIP: NewsItemCategoryFooter not found'); return None
    f = _one(t, 'Footer', 'news footer')
    d = [_one(t, k, 'news footer') for k in ('Divider1', 'Divider2')]
    if not f or not all(d): return None
    n = _tag(t, f, 'olr-news-foot') + sum(_tag(t, x, 'olr-news-div') for x in d); t.save()
    # A1214-S17 (dump B23-s17-bn-title): More Stories footers (NewsItemFooter, no category) cut "Roda JC Kerkra..." by 4 px
    t = ctx.tree('NewsItemFooter')
    f = _one(t, 'Footer', 'news item footer') if t else None
    if f:
        n += _tag(t, f, 'olr-news-foot') + sum(_tag(t, x, 'olr-news-div') for x in t.named('Divider1') + t.named('Divider2'))
        t.save()
    return f'{n} tags'


@patch(GLOBAL, 'Staff biography placeholder: name whole')
def bio_staff_name(ctx):
    """BiographyPortraitMedium/Small (staff with no picture). A1214-S15, dump B20-s15-bio2: the placeholder name is
    20 px text in a 100 px box ("L. Mandela So"). rework.uss: 14 px, wraps inside the box."""
    n = 0
    for nm in ('BiographyPortraitMedium', 'BiographyPortraitSmall'):
        t = ctx.tree(nm)
        st = _one(t, 'IsStaff', nm) if t else None
        if not st: continue
        txt = []
        stack = [st]
        while stack:
            r = stack.pop(); stack += t.children(r)
            if t.refs[r]['data'].get('m_FullTypeName', '').endswith('SIText'): txt.append(r)
        if len(txt) == 1: n += _tag(t, txt[0], 'olr-bio-staff'); t.save()
        else: print(f'SKIP: {nm} staff text count {len(txt)}')
    return f'{n} tags' if n else None


@patch(GLOBAL, 'Match report formation pitches fill their tile')
def formation_pitch_wide(ctx):
    """TeamFormationAdaptiveBlock (full match report, half/full-time team reports, match experience). A1214-S10, dump
    B13-s10-pitch: the pitch switch is INLINE width 270 + max-width 270 inside a 532 px tile, so each of the 5 pitch
    columns is 54 px and names were cut ("Summervil...") or ran together. The inline widths go; rework.uss lets the
    pitch grow (min 270, the old size, so the player table beside it in other modes keeps its share)."""
    t = ctx.tree('TeamFormationAdaptiveBlock')
    if not t: print('SKIP: TeamFormationAdaptiveBlock not found'); return None
    sw = _one(t, 'tactics-pitch-match-switch', 'formation block')
    if not sw: return None
    pid = t.tt['inlineSheet']['m_PathID']
    sh = next((x for x in ctx.env.objects if x.path_id == pid), None)
    ri = t.refs[sw]['data'].get('m_RuleIndex', -1)
    if sh is None or ri < 0: print('SKIP: formation pitch inline rule not found'); return None
    st = sh.read_typetree(); props = st['m_Rules'][ri]['m_Properties']
    keep = [p for p in props if p.get('m_Id') not in (131105, 131095)]   # width, max-width
    if len(keep) != len(props) - 2: print('SKIP: formation pitch inline width/max-width not found'); return None
    st['m_Rules'][ri]['m_Properties'] = keep; sh.save_typetree(st)
    n = _tag(t, sw, 'olr-fa-pitchw'); t.save()
    return f'inline width removed, {n} tag'


@patch(GLOBAL, 'Past-match pitch markers: names whole on the wider report pitches')
def pitch_marker_names(ctx):
    """TacticsPastMatchPositionFilled (player marker on past-match pitches). A1214-S10 attempt 2 (B15: pitch wider but
    "Summervil..." still cut): the marker's SIVisible is INLINE width 72 (decoded), so the name stays 68 px whatever
    the pitch. The inline width goes; rework.uss gives 72 everywhere (as before) and 96 on the widened report pitch."""
    t = ctx.tree('TacticsPastMatchPositionFilled')
    if not t: print('SKIP: TacticsPastMatchPositionFilled not found'); return None
    top = [r for r in t.with_class('align-items-center')
           if (t.refs[r]['data'].get('m_FullTypeName') or '').endswith('SIVisible') and t.named('RatingAndPositionBlock')]
    if len(top) != 1: print('SKIP: past-match marker frame found', len(top)); return None
    pid = t.tt['inlineSheet']['m_PathID']
    sh = next((x for x in ctx.env.objects if x.path_id == pid), None)
    ri = t.refs[top[0]]['data'].get('m_RuleIndex', -1)
    if sh is None or ri < 0: print('SKIP: marker inline rule not found'); return None
    st = sh.read_typetree(); props = st['m_Rules'][ri]['m_Properties']
    keep = [p for p in props if p.get('m_Id') != 131105]
    if len(keep) != len(props) - 1: print('SKIP: marker inline width not found'); return None
    st['m_Rules'][ri]['m_Properties'] = keep; sh.save_typetree(st)
    n = _tag(t, top[0], 'olr-pm-marker'); t.save()
    return f'inline width removed, {n} tag'


@patch(GAMEWORLD, 'Tactics tiles: formation captions whole')
def tactics_tile_formations(ctx):
    """TacticsTile_4x4/_8x4 formation line (A1214-S11, dump B19-s11-tac): "3-4-3 DM Narrow" needs 122.7 px and gets
    122.1, because the in-possession half keeps a 3.9 px right gap. That gap goes to 2 px (rework.uss .olr-tac-form)."""
    n = 0
    for tn in ('TacticsTile_4x4', 'TacticsTile_8x4'):
        t = ctx.tree(tn)
        if not t: print('SKIP: no', tn); continue
        hits = [r for r in t.with_class('small-horizontal-container-center-all')
                if 'margin-right-global-gap-small' in (t.refs[r]['data'].get('m_Classes') or [])]
        if len(hits) != 1: print('SKIP:', tn, 'formation halves found', len(hits)); continue
        cl = t.refs[hits[0]]['data']['m_Classes']; cl.remove('margin-right-global-gap-small')
        n += _tag(t, hits[0], 'olr-tac-form'); t.save()
    return f'{n} tiles' if n else None


@patch(GAMEWORLD, 'Club Profile: Key People beside the kits, each section boxed')
def club_profile_boxes(ctx):
    """Club > Club Profile (ClubProfileBlock). B1 audit (A1214-S05): the kits row showed two 180 px kits then ~1,000 px
    empty, and Kits / Key People / League History were lines on one flat panel. Key People moves into the kits row
    (FM's row: kit frames are inline max-width 180) and takes the rest of it; the kits, Key People, League History and
    the left column's club facts and stadium become boxes; the dividers between them go."""
    t = ctx.tree('ClubProfileBlock')
    if not t: print('SKIP: ClubProfileBlock not found'); return None
    ids = {k: _one(t, k, 'Club Profile') for k in ('KeyPeopleFrame', 'LeagueHistoryFrame', 'ClubInfoTopFrame',
                                                  'MainStadiumVisible', 'HomeKitFrame', 'AwayKitFrame', 'ThirdKitFrame',
                                                  'HorizontalDivider1', 'HorizontalDivider2')}
    if not all(ids.values()): return None
    row = t.refs[ids['HomeKitFrame']]['data']['m_Parent']['rid']
    if t.refs[ids['AwayKitFrame']]['data']['m_Parent']['rid'] != row: print('SKIP: Club Profile kits not in one row'); return None
    _move(t, ids['KeyPeopleFrame'], row)
    n = _tag(t, ids['KeyPeopleFrame'], 'olr-cp-box', 'olr-cp-people')
    for k in ('LeagueHistoryFrame', 'ClubInfoTopFrame', 'MainStadiumVisible'): n += _tag(t, ids[k], 'olr-cp-box')
    for k in ('HomeKitFrame', 'AwayKitFrame', 'ThirdKitFrame'): n += _tag(t, ids[k], 'olr-cp-kit')
    info = _one(t, 'ClubInfoBlock', 'Club Profile')   # B4 dump: 306 px column cut "Average season ticket price"
    if info: n += _tag(t, info, 'olr-cp-info')
    # B6 dump: every fact row (#year-founded-frame ... #average-ticket-price-frame) carries INLINE width 280px, so the
    # wider column didn't reach the labels. The inline width goes; the rows already stretch (inline align-self).
    pid = t.tt['inlineSheet']['m_PathID']
    sh = next((x for x in ctx.env.objects if x.path_id == pid), None)
    if sh is None: print('SKIP: Club Profile inline sheet not found'); return None
    st = sh.read_typetree(); rows = 0
    for rid, r in t.refs.items():
        d = r.get('data') or {}
        nm = ((t.sd(r) or {}).get('data') or {}).get('name') or ''
        if not nm.endswith('-frame') or d.get('m_RuleIndex', -1) < 0: continue
        props = st['m_Rules'][d['m_RuleIndex']]['m_Properties']
        keep = [p for p in props if p.get('m_Id') != 131105]   # 131105 = width (fmui.PROPERTY_NAMES)
        if len(keep) == len(props) - 1: st['m_Rules'][d['m_RuleIndex']]['m_Properties'] = keep; rows += 1
    if rows < 10: print('SKIP: Club Profile fact rows with inline width', rows); return None
    # Reviewer (B7, S03): the label TEXT itself is inline width 127px + white-space normal, so it never grew
    lab = _one(t, 'SeasonTicketPriceFrameText', 'Club Profile')
    if not lab: return None
    ri = t.refs[lab]['data'].get('m_RuleIndex', -1)
    props = st['m_Rules'][ri]['m_Properties'] if ri >= 0 else []
    keep = [p for p in props if p.get('m_Id') not in (131105, 65552)]      # width, white-space
    if len(keep) != len(props) - 2: print('SKIP: season ticket label inline width/white-space not found'); return None
    st['m_Rules'][ri]['m_Properties'] = keep
    n += _tag(t, lab, 'olr-cp-label')
    sh.save_typetree(st); n += rows
    for k in ('HorizontalDivider1', 'HorizontalDivider2'): n += _tag(t, ids[k], 'olr-hide')
    for r in t.named("layout-divider-solid-vertical-0") + t.named("layout-divider-solid-vertical-1") + \
            t.named('layout-divider-solid-horizontal-2'): n += _tag(t, r, 'olr-hide')
    t.save()
    return f'{n} tags, Key People beside the kits'


@patch(GAMEWORLD, 'Relationship tile: opinion line whole')
def relationship_opinion(ctx):
    """OffThePitchPlayerRelationshipTile_4x2/4x4 (player chat, profile). A1214-S24, dump A4-s22-squeeze: the opinion row
    is icon 16 + 4 gap + text 269 = 289.4 in a 288.8 tile, so "Holds you in the highest regard as a manager" ended
    "manag...". rework.uss: icon gap 1 px (frees 3)."""
    n = 0
    for nm in ('OffThePitchPlayerRelationshipTile_4x2', 'OffThePitchPlayerRelationshipTile_4x4'):
        t = ctx.tree(nm)
        r = _one(t, 'game-concepts-time-passing_small', nm) if t else None
        if r: n += _tag(t, r, 'olr-rel-icon'); t.save()
    return f'{n} tags' if n else None


MEDICAL_TILES = {'RiskAssessment': ('SquadInjuryRiskAssessmentTileDescription', 17, 0, 8, 4),
                 'RecentlyReturned': ('SquadRecentlyReturnedTileDescription', 17, 4, 8, 4),
                 'InjuryPlayerSummary': ('SquadInjuryPlayerSummaryTileDescription', 17, 8, 4, 2),
                 'SeasonSummary': ('SquadInjurySeasonSummaryTileDescription', 21, 8, 4, 2)}
MEDICAL_BLOCK = (0, 0, 17, 10)      # 25 columns beside the main page list
# 16:9 (20 columns): the injuries block 12 wide (FM ships a 12x8 template for it) beside the same column of 8
MEDICAL_BLOCK_169 = (0, 0, 12, 10)
MEDICAL_TILES_169 = {k: (d, x - 5, y, w, h) for k, (d, x, y, w, h) in MEDICAL_TILES.items()}


@patch(TILE_LAYOUTS, 'Medical Centre: injuries table beside a column of medical tiles')
def medical_centre_layout(ctx):
    """Medical Centre > Current Injuries. A1214-S29 (A5 shot 13, dump A5-s29-med): the injuries block was 16x8 growing to
    the full width with four 4x2 tiles in a strip under it; a squad's 5 injuries filled ~45% and the risk / recently
    returned tiles showed 2-3 rows each. Now the block is 17 wide and the full height (10), with a right column of 8:
    risk assessment 8x4, recently returned 8x4, then injury summary and season summary 4x2. 17 + 8 = 25 columns."""
    o = ctx.objs.get('MedicalCentreCurrentInjuriesReportGridComposition-Large')
    if not o: print('SKIP: no MedicalCentreCurrentInjuriesReportGridComposition-Large'); return None
    tt = o.read_typetree(); g = {c['m_elementID']: c for c in tt['m_gridComponents']}
    if set(g) != {'MedicalCentreCurrentInjuriesBlock'} | set(MEDICAL_TILES):
        print('SKIP: Medical Centre layout is not the one this was written for'); return None
    wide = ctx.aspect != '16:9'
    bx, by_, bw, bh = MEDICAL_BLOCK if wide else MEDICAL_BLOCK_169
    b = g['MedicalCentreCurrentInjuriesBlock']
    b['m_location'] = {'x': bx, 'y': by_, 'width': bw, 'height': bh}
    b['m_minSize'] = {'x': bw, 'y': bh}; b['m_maxSize'] = {'x': bw, 'y': bh}
    for k, (desc, x, y, w, h) in (MEDICAL_TILES if wide else MEDICAL_TILES_169).items():
        c = _component(ctx, desc, x, y, w, h)
        if c is None: return None
        c['m_elementID'] = k; g[k].update(c)
    o.save_typetree(tt)
    return f'injuries {bw}x{bh} + risk 8x4, returned 8x4, summaries 4x2'


# (A5 S31 Stages rows: FixedElementSize 24 -> 30 on StagesBlock_LeagueTableGenericTemplate built but did not change the
#  live rows (B32: code sets the row height), so it was removed. Parked for v1.0.)

RETURNED_ROW = 28.5


@patch(GAMEWORLD, 'Recently Returned tile: list ends on whole rows')
def recently_returned_rows(ctx):
    """SquadRecentlyReturnedTile_8x4 (Medical Centre right column). A5 S29, dump B31-s35-ret: rows FixedElementSize 32 in a
    ~174 px list = 5.4 rows (half row at the bottom). Rows 28.5: six whole rows."""
    t = ctx.tree('SquadRecentlyReturnedTile_8x4')
    if not t: print('SKIP: SquadRecentlyReturnedTile_8x4 not found'); return None
    tbl = [r for r in t.refs if (t.refs[r].get('data') or {}).get('m_FullTypeName', '').endswith('StreamedTable')]
    if len(tbl) != 1: print('SKIP: recently returned table not found', len(tbl)); return None
    sd = t.sd(t.refs[tbl[0]])['data']
    if sd.get('FixedElementSize') != 32.0: print('SKIP: recently returned rows not 32', sd.get('FixedElementSize')); return None
    sd['FixedElementSize'] = RETURNED_ROW
    t.save()
    return f'rows 32 -> {RETURNED_ROW:g}'


FEEDBACK_ROW = 38.0
BOARD_FEEDBACK_ENTRY = '8e4b7ee352aed9e49a934fab907d01ff'   # BoardTacticsFeedbackEntry (thumb icon + one SIText)


@patch(GAMEWORLD, 'Club Vision tactics feedback: two-line bullets whole')
def feedback_tactics_rows(ctx):
    """FeedbackTacticsBlock (Club > Club Vision > Performance Feedback > Tactics: 10 board bullet lists, 5 club + 5 nation;
    the supporters list uses SupportersTacticsFeedbackEntry and stays dynamic). A5 BUG2 (dumps
    A5-s36-fb-text, B37/B38-bug2-row): the lists are DynamicElements 1 with no FixedElementSize, and every row comes out
    24 px, so a bullet that wraps to two lines (body-sm 12 px = 18.4 per line, 36.8 for two) shows only the top of line 2.
    Att 1 set FixedElementSize 40 but left FixedElementSize_UxmlAttributeFlags 0 and DynamicElements 1: Unity skips a UXML
    attribute whose flag is 0, so nothing changed. Here the lists become fixed-size the way FM's own fixed lists are
    (e.g. RecruitmentObjectives_4x2: DynamicElements 0, FixedElementSize N, both flags 1). FM then sets an inline height
    on each row. 38 holds two lines; rework.uss caps the text at 360 px so it wraps instead of shrinking unwrapped."""
    t = ctx.tree('FeedbackTacticsBlock')
    if not t: print('SKIP: FeedbackTacticsBlock not found'); return None
    lists = []
    for r, ref in t.refs.items():
        d = ref.get('data') or {}
        if not d.get('m_FullTypeName', '').endswith('StreamedObjectList'): continue
        sd = (t.sd(ref) or {}).get('data')
        if not sd or (sd.get('RowTemplate') or {}).get('m_AssetGUID') != BOARD_FEEDBACK_ENTRY: continue
        if sd.get('DynamicElements') == 1 and sd.get('FixedElementSize') == 0.0: lists.append(sd)
    if len(lists) != 10: print('SKIP: FeedbackTacticsBlock board lists not the 10 expected', len(lists)); return None
    for sd in lists:
        sd['DynamicElements'] = 0; sd['DynamicElements_UxmlAttributeFlags'] = 1
        sd['FixedElementSize'] = FEEDBACK_ROW; sd['FixedElementSize_UxmlAttributeFlags'] = 1
    t.save()
    return f'{len(lists)} lists fixed rows {FEEDBACK_ROW:g}'



CLUB_HISTORY_PLAN = {'ClubHistory': (0, 0, 8, 10), 'ClubHistoryHonours': (8, 0, 4, 2), 'ClubHistoryRecords': (8, 2, 4, 2),
                     'ClubManagerHistory': (8, 4, 4, 4), 'ClubHistoryBestXI': (8, 8, 4, 2)}


@patch(TILE_LAYOUTS, 'Club History: right column runs the full height')
def club_history_layout(ctx):
    """ClubHistoryCardGridComposition (the only Club History layout, written for 8 rows). A5 minor (dump s40-hist): at
    3440 the grid is 10 rows, so the four 4x2 tiles stopped ~200 px above the league-history block. The block takes the
    10 rows and Manager History (a list that grows with the career) takes the two spare rows."""
    o = ctx.objs.get('ClubHistoryCardGridComposition')
    if not o: print('SKIP: no ClubHistoryCardGridComposition'); return None
    tt = o.read_typetree(); gcs = tt['m_gridComponents']
    if {g['m_elementID'] for g in gcs} != set(CLUB_HISTORY_PLAN): print('SKIP: Club History layout is not the one this was written for'); return None
    for g in gcs:
        x, y, w, h = CLUB_HISTORY_PLAN[g['m_elementID']]
        g['m_location'] = {'x': x, 'y': y, 'width': w, 'height': h}
        if g['m_maxSize']['y'] and g['m_maxSize']['y'] < h: g['m_maxSize']['y'] = h
    o.save_typetree(tt)
    return 'manager history 4 tall, block 10'


# Competitions > Stages (league). Element id -> (x, y, w, h, template size). Reviewer A5-S31-page (14 Dec): square cells,
# pitch 82.75 USS px (dump A5-s31-stages: 10 rows = 803.9 + 23.6), so 26 columns fit the grid's 2,222 px (27 = 2,234 is
# over-wide and FM centres and cuts it). Table 10 (804 px: controls need ~700).
# FAIL 3 (B49, dump p3-fx): FM picks a tile's template from its SLOT size, not from m_gridElementConfigs: an 8x5 slot drew
# the 8x4 template, which splits >6 fixtures into two 292 px lists (names cut). Every slot is now exactly a template size.
# Fixtures and Results 6x6 (wide rows + league positions, the whole date: 357 px = 10 rows of 35, club cells ~150 px);
# Player Stats 4x8 (10 portrait lines ~54 px + ~70 = ~607 of 638; 4x6 cut its 8th line); About Rules 4x2 (whole at B44);
# News 8x4 (FM's Portal news tile); Ins and Outs 4x4. Season Preview dropped (18-row list scrolls at any size here);
# Team Stats dropped (4x4/8x4 = 5 team lines ~320 px in 307: cut; no 6-row slot left).
# FAIL 4 (B50): Ins and Outs 4x4 cut its three labels -> 8x4 (four stats ~150 px each), News 4x4 (whole at B49).
# 21:9: 25 columns beside the main page list. The table takes 9 (~722 UI px for ~700 of columns, on its 8-wide template as at 10)
STAGES_PLAN = {'Stages': (0, 0, 9, 10, None), 'Fixtures': (9, 0, 6, 6, (6, 6)), 'Results': (15, 0, 6, 6, (6, 6)),
               'PlayerStats': (21, 0, 4, 8, (4, 8)), 'CompetitionSiteAboutRules': (21, 8, 4, 2, (4, 2)),
               'CompetitionSiteInsAndOuts': (9, 6, 8, 4, (8, 4)), 'News': (17, 6, 4, 4, (4, 4))}
# 16:9 (20 columns): the table keeps its 10, fixtures 6x6 over results (6 wide, on the 4x4 template: FM ships no 6x4),
# player stats 4x8 over the rules 4x2. Ins and outs and the news tile are left out.
STAGES_PLAN_169 = {'Stages': (0, 0, 10, 10, None), 'Fixtures': (10, 0, 6, 6, (6, 6)), 'Results': (10, 6, 6, 4, (4, 4)),
                   'PlayerStats': (16, 0, 4, 8, (4, 8)), 'CompetitionSiteAboutRules': (16, 8, 4, 2, (4, 2))}


@patch(TILE_LAYOUTS, 'Competition Stages: league table sized to its columns, round and stats tiles across 25 columns')
def stages_layout(ctx):
    """CompetitionStagesCardStagesGridComposition-Large (Competitions > Stages, league). Nathan 18:02 "Look at the empty
    space", 18:18 "a long way off". FM's 16-wide table grew to 1,870 px for ~700 px of columns. B44 (table 8 of 20, 4-wide
    tiles) squeezed the controls, cut fixture names and left ~6 of the grid's 26 columns empty. Now 25 columns: table 9,
    fixtures and results 6x6 side by side over news 8x4 and ins and outs 4x4, player stats 4x8 over about rules 4x2."""
    o = ctx.objs.get('CompetitionStagesCardStagesGridComposition-Large')
    if not o: print('SKIP: no CompetitionStagesCardStagesGridComposition-Large'); return None
    tt = o.read_typetree(); gcs = tt['m_gridComponents']
    if {g['m_elementID'] for g in gcs} != {'Stages', 'Fixtures', 'Results', 'SeasonPreview'}:
        print('SKIP: Stages layout is not the one this was written for'); return None
    es = next((x for x in ctx.env.objects if x.path_id == tt['m_gridElementSet']['m_PathID']), None)
    descs = {}
    for ptr in (es.read_typetree()['m_gridElementDescriptions'] if es else []):
        d = next(x for x in ctx.env.objects if x.path_id == ptr['m_PathID']).read_typetree()
        descs[d['<ID>k__BackingField']] = (ptr, d)
    plan = STAGES_PLAN_169 if ctx.aspect == '16:9' else STAGES_PLAN
    if set(plan) - set(descs): print('SKIP: Stages tile set lacks', set(plan) - set(descs)); return None
    by = {g['m_elementID']: g for g in gcs}; out = []
    for eid, (x, y, w, h, cfg) in plan.items():
        ptr, d = descs[eid]
        g = copy.deepcopy(by.get(eid) or by['Fixtures'])
        g['m_location'] = {'x': x, 'y': y, 'width': w, 'height': h}
        g['m_minSize'] = {'x': w, 'y': h}; g['m_maxSize'] = {'x': w, 'y': h}
        if cfg:
            c = next((c for c in d['<Configurations>k__BackingField'] if (c['Size']['x'], c['Size']['y']) == cfg), None)
            if c is None: print(f'SKIP: {eid} has no {cfg[0]}x{cfg[1]} template'); return None
            g.update({'m_elementID': eid, 'm_configDescriptions': [ptr], 'm_configDescriptionKeys': [],
                      'm_gridElementConfigs': [copy.deepcopy(c)]})
        out.append(g)
    tt['m_gridComponents'] = out
    old = {p['m_elementID']: p for p in tt['m_placementBindings']}
    tt['m_placementBindings'] = [old.get(e) or {'m_elementID': e, 'm_optionalConditions': [], 'm_optionalConfigConditions': []}
                                 for e in plan] if tt['m_placementBindings'] else []
    o.save_typetree(tt)
    if ctx.aspect == '16:9': return 'table 10, fixtures 6x6 over results 6x4, player stats 4x8 over rules 4x2 = 20 columns'
    return 'table 9, fixtures + results 6x6, ins and outs 8x4, news 4x4, player stats 4x8, rules 4x2 = 25 columns'


# (A5 E9 option B, B47: Dynamics stacked row cards CRASHED FM on opening Squad > Dynamics (18:53); removed. FM's
#  4/8/8 stays. Re-try only with a Reviewer: suspect two growable tiles in one column, or DR max.x 10.)

def _under(t, rid, anc):
    """True if element rid sits (at any depth) under one of the rids in anc"""
    seen = 0
    while rid is not None and seen < 64:
        if rid in anc: return True
        p = ((t.refs.get(rid) or {}).get('data') or {}).get('m_Parent') or {}
        rid = p.get('rid'); seen += 1
    return False


# Selector budget (800): two old id lists become one class each (same elements, same scope), freeing 8 selectors for
# the league table qualification colours (Nathan 19:56).
TAG_LISTS = (('NotGoalkeeper', ('TechnicalFrame', 'SetPiecesFrame', 'MentalsFrame', 'PhysicalFrame', 'GK_Rating'), 'olr-ng-frame',
              ('PlayerAttributesTile', 'IGEPlayerAttributesTile_8x4', 'AttributesTableTemplateIndividualTraining')),
             (None, ('formation', 'build-up-play', 'entertainment', 'attacking', 'defending'), 'olr-fb-col', ('FeedbackTacticsBlock',)))


def _budget_tags(ctx):
    out = []
    for anc_name, names, cls, tpls in TAG_LISTS:
        for tn in tpls:
            t = ctx.tree(tn) if tn in ctx.objs else None
            if not t: continue
            anc = set(t.named(anc_name)) if anc_name else None
            hits = [r for n in names for r in t.named(n) if anc is None or _under(t, r, anc)]
            n = sum(_tag(t, r, cls) for r in hits)
            if n: t.save(); out.append(f'{tn} {n}')
    return ', '.join(out) or None


@patch(GAMEWORLD, 'Selector budget: attribute frames and feedback columns tagged (one class each)')
def budget_tags(ctx):
    return _budget_tags(ctx)


@patch(GLOBAL, 'Selector budget: Training attribute frames tagged (one class)')
def budget_tags_global(ctx):
    return _budget_tags(ctx)


STAGES_GROW = ('nation', 'no-nation', 'combined', 'other', 'last-x-games', 'StagesBlock_LeagueTableGenericTemplate')


@patch(GAMEWORLD, 'Competition Stages: league table wrappers tagged to grow (one selector)')
def stages_grow_tags(ctx):
    """A5 S31 Reviewer fix: the league table's wrappers (content-sized, 457 of 713 px) grow. That was a 7-selector USS
    list (.stages-card #everything-else #nation, ...); the same elements now carry olr-st-grow (rework.uss), freeing
    6 selectors for the E9 Dynamics restyle."""
    t = ctx.tree('StagesBlock'); g = ctx.tree('StagesBlock_LeagueTableGenericTemplate')
    if not t or not g: print('SKIP: StagesBlock templates not found'); return None
    rids = [r for n in STAGES_GROW for r in t.named(n)]
    be = g.named('StagesBlock_BindingExpect')
    if len(rids) != 15 or len(be) != 1: print('SKIP: Stages wrappers not as expected', len(rids), len(be)); return None
    n = sum(_tag(t, r, 'olr-st-grow') for r in rids); t.save()
    n += _tag(g, be[0], 'olr-st-grow'); g.save()
    return f'{n} wrappers tagged olr-st-grow'


FIX_ROW_WIDE = '0ef22fe232e649743a3ed962f7b45f00'   # CompetitionSiteFixtures_8x4_Row (league positions either side)
FIX_ROW = 'dddb90c20ede6f7489f1b97d217dca38'        # CompetitionSiteFixturesTile_Row (the fixture row alone)


@patch(GAMEWORLD, 'Competition Stages fixtures/results 6x6: rows without league positions (names whole)')
def stages_fixture_rows(ctx):
    """CompetitionSiteFixturesTile_6x6 (only placed by stages_layout). B50: in the 449 px row, the two ~32 px position
    cells left "Roda JC Kerkrade" ~10 px short as the away name. FM's plain row gives each club cell ~32 px more; the
    league table beside the tiles already shows positions."""
    t = ctx.tree('CompetitionSiteFixturesTile_6x6')
    if not t: print('SKIP: no CompetitionSiteFixturesTile_6x6'); return None
    n = 0
    for r, ref in t.refs.items():
        if not (ref.get('data') or {}).get('m_FullTypeName', '').endswith('StreamedObjectList'): continue
        rt = ((t.sd(ref) or {}).get('data') or {}).get('RowTemplate') or {}
        if rt.get('m_AssetGUID') == FIX_ROW_WIDE: rt['m_AssetGUID'] = FIX_ROW; n += 1
    if n != 1: print('SKIP: 6x6 fixtures list not as expected', n); return None
    t.save()
    return 'row template CompetitionSiteFixturesTile_Row'


def _fixed_rows(t, want, size, old=None):
    """set FixedElementSize (with its UXML flag, or Unity ignores it) on the StreamedTables in t; returns the count"""
    n = 0
    for r, ref in t.refs.items():
        d = ref.get('data') or {}
        if not d.get('m_FullTypeName', '').endswith('StreamedTable'): continue
        sd = (t.sd(ref) or {}).get('data')
        if not sd or sd.get('DynamicElements') != 0 or (old is not None and sd.get('FixedElementSize') != old): continue
        sd['FixedElementSize'] = size; sd['FixedElementSize_UxmlAttributeFlags'] = 1; n += 1
    return n if n == want else -n


@patch(GAMEWORLD, 'Previous Meetings table ends on whole rows')
def half_row_tables(ctx):
    """A5 S27 family (dump s41-prev). PreviousMeetingsTile_8x4 (Fixture Schedule): rows 52 in a 240 px list =
    4.6 rows; rows 48 = five whole rows. (The profile's Form is playerpage.form's.)"""
    done = []
    for name, want, size, old in (('PreviousMeetingsTile_8x4', 1, 48.0, 52.0),):
        t = ctx.tree(name)
        if not t: print('SKIP: no', name); continue
        n = _fixed_rows(t, want, size, old)
        if n != want: print('SKIP:', name, 'tables not as expected', n); continue
        t.save(); done.append(f'{name} {size:g}')
    return ', '.join(done) or None
