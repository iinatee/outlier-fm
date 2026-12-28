"""Outlier's match day (owner 13 Dec 05:44: "an updated match-day experience"; 06:04, choosing Outlier's own layouts over
the owner's saved ones: "Custom all the way - we can do better").

Imported at the end of patches.py, so these register with the same runner. Styles are in skin/outlier/styles/matchday.uss.

What FM27 gives us at 21:9 (measured on the skin thread's baselines, screens/match-baseline/, 13 Dec):
- A Large tile grid column is about 39 of the 1568 frame pixels (86 screen pixels), so a 3440-wide screen holds about 39
  columns. FM's Large layouts are 20 columns wide: the in-match and half/full-time grids fill the rest with optional
  "slices" left and right, but the pre-match screens (Team News, Team Talk) stop at 20 and sit in the middle of the screen
  with half of it empty. Outlier's layouts use the same slices (and tiles that grow sideways), so they fill 21:9 and
  still fit a 16:9 screen, where FM leaves the slices out.
- Saved in-game layouts (AppData\\LocalLow\\...\\CustomGridCompositions) win over these. The installer moves the owner's
  match-day ones aside (owner agreed 13 Dec 06:04; copies in the project's matchday/layout-backup).

Every value shown is FM's own, bound by FM: the patches only place FM's tiles (with their own bindings) and widen them.
"""
import copy

from engine import patch, Tree, TILE_LAYOUTS, GLOBAL, GAMEWORLD, TABLE_VIEWS

MATCH = 'ui-visualtreeassets_assets_matchvisualtreeassetpreload.bundle'   # in-match screens, team talk, team news



# ---------------------------------------------------------------- helpers

def _desc(ctx, name):
    """(PPtr, typetree) of a tile description in the tile layouts bundle"""
    o = ctx.objs.get(name)
    if not o: return None, None
    return {'m_FileID': 0, 'm_PathID': o.path_id}, o.read_typetree()


def _component(ctx, desc_name, x, y, w, h, cfg=None):
    """a grid component for the tile described by desc_name, placed at x, y and w x h columns/rows. cfg (w, h) picks which
    of the description's sizes (templates) to draw; the tile stretches to its place like FM's own."""
    ptr, d = _desc(ctx, desc_name)
    if not d: return None
    confs = d['<Configurations>k__BackingField']
    want = cfg or (w, h)
    c = next((c for c in confs if (c['Size']['x'], c['Size']['y']) == tuple(want)), None)
    if c is None:
        print(f'SKIP: {desc_name} has no {want[0]}x{want[1]} template'); return None
    return {'m_elementID': d['<ID>k__BackingField'], 'm_configDescriptions': [ptr], 'm_configDescriptionKeys': [],
            'm_gridElementConfigs': [copy.deepcopy(c)],
            'm_location': {'x': x, 'y': y, 'width': w, 'height': h},
            'm_minSize': {'x': w, 'y': h}, 'm_maxSize': {'x': w, 'y': h},
            'm_isLocked': 0, 'm_isDebug': 0, 'm_isDynamic': 0, 'm_features': 0, 'm_expandToContent': 0,
            'm_takesFocus': 0, 'm_isOptional': 0, 'm_horizontalAlignment': 0, 'm_verticalAlignment': 0}


def _place(g, x, y, w, h):
    g['m_location'] = {'x': x, 'y': y, 'width': w, 'height': h}
    g['m_minSize'] = {'x': w, 'y': h}; g['m_maxSize'] = {'x': w, 'y': h}


def _grid_data(t, type_suffix):
    """the serialised data record of the only grid element of that type in template t"""
    recs = [r for r in t.tt['references']['RefIds'] if r['type']['class'].startswith(type_suffix + '/')]
    if len(recs) != 1: return None
    d = recs[0]['data']
    return d.get('Bindings', d)   # FM keeps the grid's settings under Bindings


def _bind(grid, desc, mapping, path=''):
    """tell a grid element to hand its binding called mapping to the tile desc (as FM's own entries do). With a path, the
    tile's mapping gets that binding path instead of the grid's binding of the same name (FM's pre-match analysis card
    hands its team report team -> 'opposition' this way)."""
    if any(b['DescriptionAndMapping'] == {'DescriptionName': desc, 'MappingName': mapping, 'MappingReferenceID': 0}
           for b in grid['m_gridElementBindingData']): return
    grid['m_gridElementBindingData'].append({'DescriptionAndMapping': {'DescriptionName': desc, 'MappingName': mapping,
                                                                       'MappingReferenceID': 0},
                                             'BindingPath': {'m_path': path}, 'IsDynamic': 0})
    empty_fn = {'m_target': {'m_guid': ''}, 'm_inputs': {'m_variable': {'m_argumentBytes': []}},
                'm_outputs': {'m_variable': {'m_argumentBytes': []}}}
    if 'm_displayNameBindingMethods' in grid:
        grid['m_displayNameBindingMethods'].append({'m_itemA': {'DescriptionName': desc, 'MappingName': mapping, 'MappingReferenceID': 0},
                                                    'm_itemB': {'m_kind': 0, 'm_direct': {'Path': {'m_path': ''}, 'Nullable': 0},
                                                                'm_visualFunction': copy.deepcopy(empty_fn)}})
    if 'm_gridElementVisiblityFunctions' in grid and not any(v['m_itemA'] == desc for v in grid['m_gridElementVisiblityFunctions']):
        grid['m_gridElementVisiblityFunctions'].append({'m_itemA': desc, 'm_itemB': copy.deepcopy(empty_fn)})


def _name(grid, name, path):
    if not any(n['name'] == name for n in grid['m_nameBindings']):
        grid['m_nameBindings'].append({'name': name, 'path': {'m_path': path}, 'method': 0})


# ---------------------------------------------------------------- pre-match: Team News

# rows: FM's 10 left the panels vertically centred with about a fifth of the 3440x1440 screen empty above and below (seen
# 13 Dec 13:55; grid rows are about 39 of 656 frame px, header ~40). 14 rows fill it; taller content scrolls (FM's own
# scroll view), so a shorter screen loses nothing.
ROWS = 14

TEAM_NEWS_ADDED = ('MatchPreviewTileDescription', 'PreviousMeetingsTileDescription', 'LiveTableTileDescription',
                   'TeamOrOppositionReportTileDescription', 'OnThePitchOppositionInstructionsTileDescription')

# Gate 15 Dec 18:13 (showcase shots): the Opposition Team News and Staff Advice panels, 5 x 14, were half and four-fifths
# empty. Their content can't fill 1,130 px: the predicted-formation pitch is capped by FM at 300 tall, and the advice list
# is one card (~240) per piece of advice, usually one to three. So both go back to FM's own 4 x 10 panel (room for three
# pieces of advice, as FM sized it), the pitch fills its panel (matchday.uss), and under each sits one of FM's own 4 x 4
# tiles about the same thing, at its own template size (FM picks a tile's template from the slot size: S31 Reviewer):
# the opposition's team report (FM's pre-match analysis card shows it for the next opponent) under the opposition panel,
# and the opposition instructions set for this match under the staff advice (its "Do it" adds them). The team sheet takes
# the two columns back (12, growing to 14 on the owner's 38-column grid, so the screen stays mirrored: 8 | 4 | 14 | 4 | 8).
TN_PANEL_ROWS = 10


@patch(TILE_LAYOUTS, 'Match day > Team News: the whole width, with the match preview, head-to-head and live table')
def team_news_layout(ctx):
    """FM's Team News is three panels in the middle 16 columns (opposition changes, the team sheet, staff advice), so on a
    21:9 screen most of it is empty. Outlier gives it the in-match screens' mechanism (see below): a 20-column core that
    fits 16:9 and 8-column side slices FM adds at 21:9, holding three of FM's own tiles that belong before kick-off, all
    bound to this match, and puts two more of FM's tiles under the opposition and staff advice panels (see TN_PANEL_ROWS):

        [match preview 8 (prediction, form, referee)] opposition 4x10       | team sheet 12  | staff advice 4x10        [live table 8]
        [previous meetings 8 (head-to-head)         ] opposition report 4x4 | (grows to 14) | opposition instr. 4x4
    """
    o = ctx.objs.get('TeamNewsPanelGridComposition-Large'); es = ctx.objs.get('TeamNewsPanelGridElementSet')
    if not o or not es: print('SKIP: Team News layout or its element set not found'); return None
    tt = o.read_typetree(); by = {g['m_elementID']: g for g in tt['m_gridComponents']}
    if sorted(by) != sorted(['OppositionTeamChanges', 'DisplayMatchSquad', 'StaffAdvice']):
        print('SKIP: Team News layout is not the one this was written for', sorted(by)); return None
    sl = tt['m_optionalSlices']
    if any(isinstance(v, list) and v for k, v in sl.items() if k != 'm_instantiationOrder'):
        print('SKIP: Team News already has optional slices'); return None
    _place(by['OppositionTeamChanges'], 0, 0, 4, TN_PANEL_ROWS)
    _place(by['DisplayMatchSquad'], 4, 0, 12, ROWS); by['DisplayMatchSquad']['m_maxSize']['x'] = 14
    _place(by['StaffAdvice'], 16, 0, 4, TN_PANEL_ROWS)
    under = [_component(ctx, 'TeamOrOppositionReportTileDescription', 0, TN_PANEL_ROWS, 4, ROWS - TN_PANEL_ROWS),
             _component(ctx, 'OnThePitchOppositionInstructionsTileDescription', 16, TN_PANEL_ROWS, 4, ROWS - TN_PANEL_ROWS)]
    if not all(under): return None
    left = [_component(ctx, 'MatchPreviewTileDescription', 0, 0, 8, ROWS // 2, cfg=(8, 4)),
            _component(ctx, 'PreviousMeetingsTileDescription', 0, ROWS // 2, 8, ROWS // 2, cfg=(8, 4))]
    right = [_component(ctx, 'LiveTableTileDescription', 0, 0, 8, ROWS, cfg=(4, 8))]
    if not all(left + right): return None
    for c in left + right: c['m_isOptional'] = 1
    # the same settings FM's in-match and report layouts use: tiles may grow sideways, slices fill spare width
    tt['m_layoutMode'] = 4; tt['m_axisGrowModeHorizontal'] = 1; sl['m_contentModeX'] = 1
    sl['m_left'] = left; sl['m_right'] = right
    tt['m_gridComponents'].extend(under)
    ett = es.read_typetree()
    for n in TEAM_NEWS_ADDED:
        p, _ = _desc(ctx, n)
        if p not in ett['m_gridElementDescriptions']: ett['m_gridElementDescriptions'].append(p)
    o.save_typetree(tt); es.save_typetree(ett)
    return ('20-column core (opposition 4x10 over its team report 4x4, team sheet 12 growing to 14, staff advice 4x10 over '
            'opposition instructions 4x4) + slices: preview/head-to-head 8, live table 8')


@patch(MATCH, 'Match day > Team News: the added tiles get this match')
def team_news_bindings(ctx):
    """The Team News grid hands each tile its data by name. The match preview and previous meetings tiles expect the
    fixture (FM's half- and full-time grids pass the match as "fixture" the same way); the live table expects the match.
    The team report gets the opponent as its team (the path this panel's own opposition parts use, match.TeamOpponent,
    as FM's pre-match analysis card hands it the opposition) and the match's competition; the opposition instructions
    tile gets the grid's team, your team, as the staff advice panel does."""
    t = ctx.tree('TeamNewsPanel')
    grid = _grid_data(t, 'ScalableBindableGridLayoutElement') if t else None
    if not grid: print('SKIP: Team News grid not found'); return None
    _name(grid, 'fixture', 'match')
    _bind(grid, 'MatchPreview', 'fixture'); _bind(grid, 'PreviousMeetings', 'fixture'); _bind(grid, 'LiveTable', 'match')
    _bind(grid, 'ClubTeamReport', 'team', 'match.TeamOpponent'); _bind(grid, 'ClubTeamReport', 'Competition', 'match.Competition')
    _bind(grid, 'OppositionInstructions', 'team')
    t.save()
    return ('fixture and match handed to the match preview, previous meetings and live table; the opponent to the team report, '
            'your team to the opposition instructions')


@patch(MATCH, 'Match day > Team News: the grid gets the whole width')
def team_news_stretch(ctx):
    """FM centres the Team News content (#Content .align-self-centre), so the grid is only as wide as its core and FM never
    sees room for the side slices (seen 13 Dec 13:30: 20 columns in the middle, no slices). Stretched, the grid gets the
    screen's width and FM adds the slices where they fit."""
    t = ctx.tree('TeamNewsPanel')
    c = [r for r in (t.named('Content') if t else []) if 'align-self-centre' in (t.refs[r]['data'].get('m_Classes') or [])]
    if len(c) != 1: print('SKIP: Team News #Content (centred) not found'); return None
    cl = t.refs[c[0]]['data']['m_Classes']
    cl[cl.index('align-self-centre')] = 'align-self-stretch'
    t.save()
    return '#Content stretched instead of centred'


# The owner 23:56 "Make the squad lists on this larger to fit the tile" (Team News team sheet, TeamNewsPanel_DisplayingMatchSquad).
# Measured in the owner's shot (screens/2356-3-teamnews.png, 1.063 screen px per px): the sheet's body is 1,046 px tall,
# its header, gaps, "Substitutes" and referee lines take ~208, and the lists (11 rows of 22, 12 of 20) took 482, so ~355
# stayed empty below. Rows become 38 (starters) and 32 (substitutes): 418 + 384 leaves ~37 px with 12 substitutes a side
# (13 still fit). Names and numbers go from 16 to 20 px (starters, .olr-tn-xi in matchday.uss) and from 14 to 16 px
# (substitutes: FM's own 16 px classes), their number boxes grow to match, and each list is 340 wide (was 300) so a
# 25-letter name at 20 px still fits; both lists with the colour bars take ~720 of the ~800 a 10-column sheet has at 16:9.
TN_ROWS = {'HomeStarters': (22.0, 38.0), 'AwayStarters': (22.0, 38.0), 'HomeSubs': (20.0, 32.0), 'AwaySubs': (20.0, 32.0)}
TN_LIST_WIDTH = (300.0, 340.0)
TN_HEIGHT_ID = 131087        # inline property id of height (fmui.PROPERTY_NAMES)
# row template -> [(element, {property id: (FM's value, new value)})]; element '#person_number' is the number's box
TN_ROW_BOXES = {
    'HomePlayersListRow': [('#person_number', {131105: (20.0, 30.0), TN_HEIGHT_ID: (24.0, 32.0)})],
    'AwayPlayersListRow': [('#person_number', {131105: (24.0, 30.0), TN_HEIGHT_ID: (24.0, 32.0)})],
    'HomeSubPlayersListRow': [('#person_number', {131105: (20.0, 26.0), TN_HEIGHT_ID: (24.0, 26.0)})],
    'AwaySubPlayersListRow': [('#person_number', {131105: (24.0, 26.0), TN_HEIGHT_ID: (18.0, 26.0)}),
                              ('root', {TN_HEIGHT_ID: (18.0, 26.0)})],
}
TN_SUB_CLASSES = {'body-md': 'body-large-16px-regular', 'body-md-strong': 'body-large-16px-bold'}


def _inline_dims(ctx, t, edits):
    """Set inline px values on a template's elements. edits = [(rid, {property id: (expected, new)})]. Every value is
    checked first (one dimension, px, as expected) and nothing changes unless all are; each new value gets a dimension of
    its own (FM shares one dimension between properties of the same value). Returns the number of values set."""
    pid = t.tt['inlineSheet']['m_PathID']
    sh = next((x for x in ctx.env.objects if x.path_id == pid), None)
    if sh is None: return 0
    st = sh.read_typetree(); plan = []
    for rid, props in edits:
        ri = t.refs[rid]['data'].get('m_RuleIndex', -1)
        if ri < 0: return 0
        for prop_id, (was, new) in props.items():
            hit = [p for p in st['m_Rules'][ri]['m_Properties'] if p.get('m_Id') == prop_id]
            if len(hit) != 1 or len(hit[0]['m_Values']) != 1 or hit[0]['m_Values'][0]['m_ValueType'] != 3: return 0
            if st['dimensions'][hit[0]['m_Values'][0]['valueIndex']] != {'unit': 1, 'value': was}: return 0
            plan.append((hit[0]['m_Values'][0], new))
    for val, new in plan:
        st['dimensions'].append({'unit': 1, 'value': new}); val['valueIndex'] = len(st['dimensions']) - 1
    sh.save_typetree(st)
    return len(plan)


@patch(MATCH, 'Match day > Team News: line-ups and substitutes sized to fill the team sheet')
def team_news_squad_size(ctx):
    t = ctx.tree('TeamNewsPanel_DisplayingMatchSquad')
    if not t: print('SKIP: TeamNewsPanel_DisplayingMatchSquad not found'); return None
    lists = {n: t.named(n) for n in TN_ROWS}
    if any(len(r) != 1 for r in lists.values()): print('SKIP: Team News squad lists not found once'); return None
    for n, (was, new) in TN_ROWS.items():
        d = t.sd(t.refs[lists[n][0]])['data']
        if d.get('FixedElementSize') != was or d.get('FixedElementSize_UxmlAttributeFlags') != 1 or d.get('DynamicElements'):
            print(f'SKIP: Team News {n} rows are not fixed at {was:g}'); return None
    if _inline_dims(ctx, t, [(r[0], {131105: TN_LIST_WIDTH}) for r in lists.values()]) != 4:
        print('SKIP: Team News list widths are not 300'); return None
    for n, (was, new) in TN_ROWS.items(): t.sd(t.refs[lists[n][0]])['data']['FixedElementSize'] = new
    t.save()
    done = ['lists 340 wide, rows 38/32']
    for name, boxes in TN_ROW_BOXES.items():
        r = ctx.tree(name)
        if not r: print(f'SKIP: {name} not found'); continue
        num, txt = r.named('person_number'), r.named('person_name')
        root = [k for k, v in r.refs.items() if (v.get('data') or {}).get('m_FullTypeName', '').endswith('BindingExpect')]
        if len(num) != 1 or len(txt) != 1 or len(root) != 1: print(f'SKIP: {name}: number, name or row not found'); continue
        box = r.refs[num[0]]['data']['m_Parent']['rid']
        edits = [(box if el == '#person_number' else root[0], props) for el, props in boxes]
        if _inline_dims(ctx, r, edits) != sum(len(p) for _, p in boxes):
            print(f'SKIP: {name}: number box sizes not as expected'); continue
        if 'Sub' in name:
            for rid in (num[0], txt[0]):
                cl = r.refs[rid]['data']['m_Classes']; cl[:] = [TN_SUB_CLASSES.get(c, c) for c in cl]
        else:
            r.add_class(num[0], 'olr-tn-xi'); r.add_class(txt[0], 'olr-tn-xi')
        r.save(); done.append(name)
    return ', '.join(done)


# ---------------------------------------------------------------- pre-match: Team Talk

@patch(TILE_LAYOUTS, 'Match day > Team Talk: the player table across the screen')
def team_talk_width(ctx):
    """The team talk card is the speak-to list (outside the grid) and the player table. ctrl27-ultrawide made the table 12
    columns. FM sizes the card to its content and centres it, so a growing table does not grow (seen 13 Dec 13:30) and
    Body Language was cut short. The table takes 16 columns: with the speak-to list (about 11 columns' width) that still
    fits a 16:9 screen (about 29 columns)."""
    o = ctx.objs.get('TeamTalkCardGridComposition')
    if not o: print('SKIP: TeamTalkCardGridComposition not found'); return None
    tt = o.read_typetree(); g = [g for g in tt['m_gridComponents'] if g['m_elementID'] == 'TeamTalk']
    if len(g) != 1: print('SKIP: no single TeamTalk tile'); return None
    g[0]['m_location']['width'] = 16; g[0]['m_maxSize']['x'] = 100
    o.save_typetree(tt)
    return 'table 16 columns'



# ---------------------------------------------------------------- half/full time: the score header

@patch(GLOBAL, 'Match day > Half/full time: score header layers tagged')
def match_result_layers(ctx):
    """The score header (MatchResult) draws the competition's picture (FixtureBackground) and a gradient behind the score.
    Both layers get class olr-mr-layer so matchday.uss can hide them and draw a slate band instead."""
    t = ctx.tree('MatchResult')
    bg = t.named('Background') if t else []
    if len(bg) != 1: print('SKIP: MatchResult #Background not found once'); return None
    kids = t.children(bg[0])
    if len(kids) != 2: print('SKIP: MatchResult #Background does not hold the two layers this was written for'); return None
    n = sum(t.add_class(k, 'olr-mr-layer') for k in kids)
    if n: t.save()
    return f'{n} layers tagged' if n else None


# ---------------------------------------------------------------- in-match, half-time, full-time: Outlier's 21:9 layouts
# the owner 13 Dec 06:04 chose Outlier's own match layouts over the owner's saved ones ("Custom all the way - we can do better").
#
# How FM fills a wide screen (the owner's saved layouts at 3440, screens/match-baseline/9 and 10, measured): a 20-column core that
# fits any 16:9 screen, plus optional 8-column "slices" left and right that FM adds only when the screen has room for them
# (36 columns; 3440 holds about 38). A formation tile allowed to grow (max width 12) spreads over its slice's columns
# above the slice's tiles, so at 21:9 the whole width is used and at 16:9 the core alone still fits. A fixed 38-column grid
# (first version of this patch) would not fit a 16:9 screen, so Outlier's layouts use the same mechanism with its own tiles:
#
#   in match (12 rows: 6 + 6)              [left slice 8]            [core 20]                                 [right slice 8]
#     home formation + key stats 12 (4 + 8 over the slice) | match stats 4 | match events 4 | dugout / momentum 4 | away formation 12
#     home shots 4 | home passes 4 ][ live table 8 | match viewer 12 ][ away passes 4 | away shots 4
#   (latest scores and the xG story are a click away in the stats drop-down, top right)
#   half time / full time / past match (15 rows: 2 + 7 + 6)
#     score header (grows across the screen)
#     home formation + key stats 12 | team stats (match viewer) 12 | away formation + key stats 12
#     home shots 4 | home passes 4 ][ live table 8 | momentum 4 | events 4 | xG story 4 ][ away passes | away shots
#
# At 16:9 the slices drop out: the formation tiles and the score header take the spare columns, the rest stays.
# (Average positions were left out until the owner 19:38 asked for them per team; see IN_MATCH below.)
# Formation tiles are FM's adaptive block: at 12 columns it shows the pitch and the Key Statistics table (the owner's baseline).

L, R = 'm_left', 'm_right'
# Rows: FM does not stretch these grids vertically. Each row is about 37 of 656 frame px at 3440x1440 (seen 13 Dec 15:30);
# with 8 rows the in-match grid sat in the middle with ~100 px empty above and below, formation tables clipped after six
# players and the live table after nine (owner: "All squished", "LESS information"). The in-match area holds ~13 rows
# (header to commentary bar), the reports ~15 (measured 13 Dec 16:15: 13 rows left ~50 px empty above and below): in
# match uses 12 (6 + 6), reports 15 (header 2 + 7 + 6).
# Spare columns: 13 Dec 16:45, with no tile able to take them, the rows' edges sat a column apart; one growable tile in
# every row fixed that. (The 13 Dec reading of 37 columns was wrong: 38, see "How FM shares spare columns" below.)
# The owner 14 Dec 19:38 / 19:42: symmetrical, and room for ALL of it on both screens: each team's shot map, pass map,
# average positions and heat map (Data fills the heat map tile with a team heat map), plus live table, momentum,
# events, dugout; match stats once (the viewer's two team panels; the stand-alone Match Stats tile is gone).
# Every slot is a template size FM ships (FM picks a tile's template from its slot). The viewer does not grow (tiles
# under it don't; B47's stacked growable tiles crashed FM): the formations take the spare columns.
#   in match (12 rows): home formation 13 | match viewer 12 over momentum 4x2, events 4x2, dugout 4x2 | away formation 13
#     home shots | home passes ][ home avg pos | home heat | live table 6 | away heat | away avg pos ][ away passes | away shots
#   reports (15 rows): score header 2 / home formation 7 | viewer 12x5 over momentum, events, xG story 4x2 | away formation /
#     the same mirrored map row, live table in the middle (past matches: action zones)
# How FM shares spare columns (measured, 14 Dec 21:1x, in screens/batch24-1700, batch26-1735, match-batch23-1645 and
#   the owner's 19:56 / 20:59 shots; 38 columns at 3440 every time, pitch 39.75 px in the 1568 shots, 87.2 at 3440):
#   per ROW, left slice + core + right slice read left to right as one row, the spare columns (38 minus the row's minimum
#   widths) are split evenly among the tiles that may grow, the remainder one each from the left, caps honoured; what no
#   tile can take stays empty at the row's right end. 13 Dec 17:10 (2986cb1): the live table (8, max 9) DID grow to 9 and
#   the second spare column stayed empty (read then as "a core tile can't reach it"). 17:35 (5f07151): shot maps max 5,
#   live table 9, viewer 13 -> 5,4 | 9,12 | 4,4 (the first two growable tiles from the left took one each). B57 (20:59):
#   5,4 | 4,4,5,4,4 | 4,4 the same way. So the shot maps no longer grow and the live table (the only growable tile in the
#   map row) takes both spare columns: 4,4 | 4,4,6,4,4 | 4,4, mirrored about the centre, the table centred under the
#   viewer (Screens B59, the owner 20:59 "still not quite mirrored"). tests/test_match_layouts.py simulates the rule.
# - Reports keep 15 rows (13 Dec 16:45 PASS: 14 left a gap under the grid): formations 4x7, viewer 12x5 (template 12x4).
# - Growth is safe: no growable tile shares a column range with another growable tile (B47 crashed on that); the viewer
#   block (12x4 + three 4x2) is fixed, as FM's own in-match block above its viewer is.
# - Under the viewer, match events (the score, home left, away right) sit in the middle on both screens, momentum left.
# - The away formation tile reads table then pitch (matchday.uss, .olr-fa-row below): the pitches sit at the outer edges.
# (tile, x, y, w, h, template size, max width, slice); x, y are inside the core or inside the slice
IN_MATCH = [
    ('HomeTeamFormationAdaptive', 0, 0, 4, 6, (4, 6), 13, None),
    ('MatchViewer', 4, 0, 12, 4, (12, 4), 12, None),
    ('MatchMomentum', 4, 4, 4, 2, (4, 2), 4, None), ('MatchEvents', 8, 4, 4, 2, (4, 2), 4, None),
    ('Dugout', 12, 4, 4, 2, (4, 2), 4, None),
    ('AwayTeamFormationAdaptive', 16, 0, 4, 6, (4, 6), 13, None),
    ('AveragePositionsHome', 0, 6, 4, 6, (4, 6), 4, None), ('HeatMapHome', 4, 6, 4, 6, (4, 6), 4, None),
    ('LiveLeagueTable', 8, 6, 4, 6, (4, 2), 6, None),
    ('HeatMapAway', 12, 6, 4, 6, (4, 6), 4, None), ('AveragePositionsAway', 16, 6, 4, 6, (4, 6), 4, None),
    ('HomeTeamShotMapTileDescription', 0, 6, 4, 6, (4, 6), 4, L), ('HomeTeamPassMap', 4, 6, 4, 6, (4, 6), 4, L),
    ('AwayTeamPassMap', 0, 6, 4, 6, (4, 6), 4, R), ('AwayTeamShotMapTileDescription', 4, 6, 4, 6, (4, 6), 4, R),
]
REPORT = [
    ('MatchResult', 0, 0, 20, 2, (20, 2), 40, None),
    ('HomeTeamFormationAdaptive', 0, 2, 4, 7, (4, 6), 13, None),
    ('MatchViewer', 4, 2, 12, 5, (12, 4), 12, None),
    ('MatchMomentum', 4, 7, 4, 2, (4, 2), 4, None), ('MatchEvents', 8, 7, 4, 2, (4, 2), 4, None),
    ('xGStory', 12, 7, 4, 2, (4, 2), 4, None),
    ('AwayTeamFormationAdaptive', 16, 2, 4, 7, (4, 6), 13, None),
    ('AveragePositionsHome', 0, 9, 4, 6, (4, 6), 4, None), ('HeatMapHome', 4, 9, 4, 6, (4, 6), 4, None),
    ('LiveTable', 8, 9, 4, 6, (4, 6), 6, None),
    ('HeatMapAway', 12, 9, 4, 6, (4, 6), 4, None), ('AveragePositionsAway', 16, 9, 4, 6, (4, 6), 4, None),
    ('HomeTeamShotMapTileDescription', 0, 9, 4, 6, (4, 6), 4, L), ('HomeTeamPassMap', 4, 9, 4, 6, (4, 6), 4, L),
    ('AwayTeamPassMap', 0, 9, 4, 6, (4, 6), 4, R), ('AwayTeamShotMapTileDescription', 4, 9, 4, 6, (4, 6), 4, R),
]
# A past match (from fixtures or results) has no live table: the action zones map takes its place.
PAST = [t if t[0] != 'LiveTable' else ('MatchActionZonesMap',) + t[1:] for t in REPORT]
# A cup tie (the NoLeague layout) has no league table to show live: latest scores take its place, as wide.
IN_MATCH_CUP = [(('LatestScores',) + t[1:5] + ((4, 4),) + t[6:]) if t[0] == 'LiveLeagueTable' else t for t in IN_MATCH]

MATCH_LAYOUTS = {
    'MatchExperienceHumanGridComposition-Large': IN_MATCH,
    'MatchExperienceHumanGridComposition-Large-NoLeague': IN_MATCH_CUP,
    'HalfTimeTeamReportHumanGridComposition-Large': REPORT,
    'FullTimeTeamReportHumanGridComposition-Large': REPORT,
    'PastMatchTeamReportGridComposition-Large': PAST,
    'PastMatchTeamReportHumanGridComposition-Large': PAST,
}


def _set_descs(ctx, tt):
    """{tile ID: description name} for the tiles a layout's element set offers"""
    es = next((o for o in ctx.objs.values() if o.path_id == tt['m_gridElementSet']['m_PathID']), None)
    if not es: return {}
    ids = {o.path_id: n for n, o in ctx.objs.items()}
    out = {}
    for d in es.read_typetree()['m_gridElementDescriptions']:
        n = ids.get(d['m_PathID']) if d['m_FileID'] == 0 else None
        if n: out[ctx.objs[n].read_typetree()['<ID>k__BackingField']] = n
    return out


@patch(TILE_LAYOUTS, 'Match day: Outlier 21:9 layouts for the match, half time, full time and past matches')
def match_layouts(ctx):
    done = []
    for name, spec in MATCH_LAYOUTS.items():
        o = ctx.objs.get(name)
        if not o: print(f'SKIP: {name} not found'); continue
        tt = o.read_typetree(); descs = _set_descs(ctx, tt)
        if descs.get('MatchViewer') is None: print(f'SKIP: {name}: element set not as expected'); continue
        sl = tt['m_optionalSlices']
        # the mechanism this relies on (FM's own for these screens): tiles grow sideways, slices fill spare width
        if (tt['m_layoutMode'], tt['m_axisGrowModeHorizontal'], sl['m_contentModeX']) != (4, 1, 1):
            print(f'SKIP: {name}: not a growing layout with optional slices'); continue
        core, slices, missing = [], {L: [], R: []}, []
        for tid, x, y, w, h, cfg, maxw, side in spec:
            c = _component(ctx, descs[tid], x, y, w, h, cfg=cfg) if tid in descs else None
            if c is None: missing.append(tid); continue
            c['m_maxSize']['x'] = maxw
            if side: c['m_isOptional'] = 1; slices[side].append(c)
            else: core.append(c)
        if missing: print(f'SKIP: {name}: no tile for {missing}'); continue
        tt['m_gridComponents'] = core
        for k, v in sl.items():
            if isinstance(v, list) and k != 'm_instantiationOrder': sl[k] = slices.get(k, [])
        tt['m_placementBindings'] = [{'m_elementID': c['m_elementID'], 'm_optionalConditions': [], 'm_optionalConfigConditions': []}
                                     for c in core + slices[L] + slices[R]]
        o.save_typetree(tt); done.append(name.replace('GridComposition-Large', ''))
    return f'{len(done)} layouts, 20-column core + 8-column slices: ' + ', '.join(done) if done else None


# ---------------------------------------------------------------- pre-match: the match preview tile, a plain Outlier tile

@patch(GAMEWORLD, 'Match day > Match preview tile: tagged so the skin can drop the competition picture')
def match_preview_plain(ctx):
    """FM draws the 8x4 match preview on its fixture-card template (tile-wide-8x4 = tile-figma-fixture-background-template:
    the competition's picture, #fixture-background, under a gradient). On Team News it stood out as the one grey tile (seen
    13 Dec 13:55). Swapping in FM's plain tile lost the tile's title (FM fills the title only on the fixture card; seen
    14:10 and 14:50), so the card stays and the tile is tagged .olr-mp-plain: matchday.uss hides its picture."""
    t = ctx.tree('MatchPreviewTile_8x4')
    if not t: print('SKIP: MatchPreviewTile_8x4 not found'); return None
    fx = t.named('Fixture')
    if len(fx) != 1 or t.refs[fx[0]]['data'].get('m_TemplateAlias') != 'tile-wide-8x4':
        print('SKIP: match preview fixture state not as expected'); return None
    n = t.add_class(fx[0], 'olr-mp-plain')
    # the two halves of the card (match + prediction | form + referee) size to their content, so with club names in full
    # the left half spilled past the tile's edge (seen 13 Dec 16:00): tagged so matchday.uss can share the width out
    content = [r for r in t.named('Content') if t.refs[r]['data'].get('m_Parent', {}).get('rid') in
               t.children(fx[0]) + [fx[0]]]
    cols = [k for k in t.children(content[0])] if len(content) == 1 else []
    if len(cols) != 3: print('SKIP: match preview halves not as expected'); return None
    n += t.add_class(cols[0], 'olr-mp-left') + t.add_class(cols[2], 'olr-mp-right')
    if n: t.save()
    return 'fixture state tagged olr-mp-plain, halves olr-mp-left / olr-mp-right' if n else None


# ---------------------------------------------------------------- in match: the Match Stats drop-down

STATS_DROP = 'MatchStatsMomentumxGLatestScoreLiveTableCarousel_4x4'
STATS_SWAPS = {   # page template -> bigger version of the same tile (alias, GUID)
    'MatchStats_4x4': ('MatchStats_4x8', 'e5e6b9fd210f7324b9e294cd75c7569d'),
}


@patch(GLOBAL, 'Match day > Match Stats drop-down: 14 stats, placed by the skin')
def stats_dropdown(ctx):
    """The drop-down under the stats button (top right, in match) is FM's five-page carousel: match stats, momentum, xG
    story, latest scores, live table. Its stats page showed five stats squeezed into a small 4x4 tile (owner 13 Dec 15:10:
    "Improve this drop down too"). The stats page becomes FM's 4x8 version (14 stats: possession, shots, on target, xG,
    OPPDA, clear-cut chances, corners, passes, crosses, fouls, yellow and red cards, distance, average rating). (The live
    table's 4x8 page was tried: its legend covered the last rows, 13 Dec 16:00.) The carousel's frame is tagged
    .olr-stats-drop: matchday.uss moves it below FM's replay controls."""
    t = ctx.tree(STATS_DROP)
    if not t: print(f'SKIP: {STATS_DROP} not found'); return None
    root = t.named('layout-tile-large_4x4-default')
    if len(root) != 1: print('SKIP: stats drop-down frame not found'); return None
    swapped = []
    for rid, r in t.refs.items():
        a = (r.get('data') or {}).get('m_TemplateAlias')
        if a in STATS_SWAPS:
            alias, guid = STATS_SWAPS[a]
            if not any(u['alias'] == alias for u in t.tt['m_Usings']):
                t.tt['m_Usings'].append({'alias': alias, 'path': guid, 'asset': {'m_FileID': 0, 'm_PathID': 0}})
                t.tt['m_Usings'].sort(key=lambda u: u['alias'])
            r['data']['m_TemplateAlias'] = alias; t.sd(r)['data']['templateId'] = alias   # both (menus.py lesson)
            swapped.append(alias)
    if len(swapped) != len(STATS_SWAPS): print('SKIP: stats drop-down pages not as expected', swapped); return None
    t.add_class(root[0], 'olr-stats-drop')
    # The owner 15 Dec 23:25 "Match stats need shifting into the correct position and tidying" (the owner's shot: the panel ~150 px
    # left of the buttons, figures over the row outlines). The visible panel is the carousel inside the frame, and FM fixes
    # it INLINE at 312 wide: the frame is 460 (matchday.uss) and right-aligned, the carousel sat at its left edge, 312 wide.
    # The inline width goes (its rule is the carousel's alone), so the carousel fills the frame: under the buttons, 460 wide.
    car = [c for c in t.children(root[0]) if t.refs[c]['data'].get('m_FullTypeName', '').endswith('BindableCarouselTileRoot')]
    ri = t.refs[car[0]]['data'].get('m_RuleIndex', -1) if len(car) == 1 else -1
    pid = t.tt['inlineSheet']['m_PathID']
    sh = next((x for x in ctx.env.objects if x.path_id == pid), None) if ri >= 0 else None
    st = sh.read_typetree() if sh is not None else None
    props = st['m_Rules'][ri]['m_Properties'] if st else []
    wid = [p for p in props if p.get('m_Id') == 131105]   # width
    shared = sum(1 for r in t.refs.values() if (r.get('data') or {}).get('m_RuleIndex') == ri)
    if (len(wid) == 1 and len(wid[0]['m_Values']) == 1 and wid[0]['m_Values'][0]['m_ValueType'] == 3 and shared == 1
            and st['dimensions'][wid[0]['m_Values'][0]['valueIndex']] == {'unit': 1, 'value': 312.0}):
        st['m_Rules'][ri]['m_Properties'] = [p for p in props if p.get('m_Id') != 131105]; sh.save_typetree(st)
        note = '; carousel fills the frame (inline width 312 removed)'
    else:
        print('SKIP: stats drop-down carousel width is not the layout this was written for', len(car), ri, shared); note = ''
    t.save()
    return 'pages ' + ', '.join(swapped) + '; frame tagged olr-stats-drop' + note


@patch(GAMEWORLD, 'Match day > Match preview: prediction rows keep the club names whole')
def match_preview_names(ctx):
    """The prediction rows ("9th FC Groni... 22%") cut the club names while the tile had room (seen 13 Dec 15:45; the owner:
    no cut-off names where there is space). The two name texts are tagged .olr-mp-team; matchday.uss gives them a minimum
    width so the column widens to fit them."""
    t = ctx.tree('MatchPreviewTileMatchPrediction')
    if not t: print('SKIP: MatchPreviewTileMatchPrediction not found'); return None
    want = {'Fixture.HomeTeam.Name', 'Fixture.AwayTeam.Name'}
    hits = [rid for rid, r in t.refs.items() if t.sd(r) and
            ((t.sd(r)['data'].get('TextBinding') or {}).get('m_direct') or {}).get('Path', {}).get('m_path') in want]
    if len(hits) != 2: print('SKIP: prediction name texts not as expected', len(hits)); return None
    # The owner 18:18 "cluttered": the Draw label (75 px) is sized like the names so all three bars line up
    dr = t.named('DrawOdds')
    if len(dr) == 1:
        txt = [c['rid'] for c in t.refs[dr[0]]['data'].get('m_Children', [])
               if t.refs[c['rid']]['data'].get('m_FullTypeName', '').endswith('SIText')]
        if txt: hits.append(txt[0])
    n = sum(t.add_class(rid, 'olr-mp-team') for rid in hits)
    rows = [r for k in ('HomeTeam', 'DrawOdds', 'AwayTeam') for r in t.named(k)]
    m = sum(t.add_class(rid, 'olr-mp-row') for rid in rows)
    if n or m: t.save()
    return f'{n} name texts tagged olr-mp-team, {m} rows olr-mp-row' if n else None


# ---------------------------------------------------------------- shot and pass maps: no fixture line on match screens

VIS_FIXTURE_LINES = ('DataVisualisationFixtureTeamsAndDateTemplate', 'PassMapsFixtureTeamsAndDateTemplate')
VIS_TILES = [f'{k}_{s}' for k in ('TeamShotMapTile', 'TeamPassMap') for s in ('4x2', '4x4', '4x6', '4x8')]


def _tag_vis_fixture(ctx):
    """tag the "FC Groningen v Roda JC Kerkrade - Eredivisie - 9/10/2033" line of the team shot and pass map tiles
    .olr-vis-fixture (in whichever of the two bundles holds each tile)"""
    n = 0; seen = []
    for name in VIS_TILES:
        t = ctx.tree(name) if name in ctx.objs else None
        if not t: continue
        hit = [rid for rid, r in t.refs.items() if (r.get('data') or {}).get('m_TemplateAlias') in VIS_FIXTURE_LINES]
        k = sum(t.add_class(rid, 'olr-vis-fixture') for rid in hit)
        if k: t.save(); n += k; seen.append(name)
    return f'{n} fixture lines tagged in ' + ', '.join(seen) if n else None


@patch(GLOBAL, 'Match day > Shot and pass maps: fixture line tagged (global tiles)')
def vis_fixture_global(ctx):
    """On the match screens every shot and pass map repeated the match's own title on a line of its own, costing a row
    (seen 13 Dec 15:45). Tagged here; matchday.uss hides it on the in-match, half-time and full-time grids only, so the
    tiles keep it where they show some other match."""
    return _tag_vis_fixture(ctx)


@patch(GAMEWORLD, 'Match day > Shot and pass maps: fixture line tagged (game world tiles)')
def vis_fixture_gameworld(ctx):
    return _tag_vis_fixture(ctx)



@patch(GLOBAL, 'Match day > Live league table rows: the club column takes the row')
def live_table_rows(ctx):
    """FM's in-match league table row (MatchLeagueTableRow) sizes the club column to its content, so on the 8-column
    in-match tile the names were still cut ("Roda JC Ke...") with ~40% of the tile empty right of the points (seen 13 Dec
    16:00). The club column is tagged .olr-lt-team; matchday.uss lets it grow into the row."""
    t = ctx.tree('MatchLeagueTableRow')
    if not t: print('SKIP: MatchLeagueTableRow not found'); return None
    team = [r for r in t.named('hasTeam')]
    col = [t.refs[r]['data'].get('m_Parent', {}).get('rid') for r in team]
    if len(col) != 1 or col[0] is None: print('SKIP: league table row club column not found'); return None
    if not t.add_class(col[0], 'olr-lt-team'): return None
    # The row itself (the ComponentElement root holding position, club and figures) is position: absolute inline over a
    # 28 px spacer, with no left/right, so it is only as wide as its content however wide the list is (owner 13 Dec
    # 19:03 "Maligned": rows stopped ~60% across under a full-width header; the plugin's ltdiag confirmed no stretch).
    # Tagged so matchday.uss can pin it to both sides of the list item.
    row = t.refs[col[0]]['data'].get('m_Parent', {}).get('rid')
    rd = t.refs.get(row, {}).get('data', {})
    if not (rd.get('m_FullTypeName', '').endswith('ComponentElement') and 'row-direction-normal' in (rd.get('m_Classes') or [])):
        print('SKIP: league table row root not as expected'); return None
    t.add_class(row, 'olr-lt-mrow')
    t.save()
    return 'club column tagged olr-lt-team, row root olr-lt-mrow'


# Two-digit positions ran into the movement arrow ("10" touching it in the owner's half-time shot, 14 Dec 19:56): the position
# text sits in a fixed inline box narrower than "10" (half/full time LiveTableRow #NumberText 18 px, in match the
# MatchLeagueTableRow position text 20 px). Each box becomes 26 px, centred as before. The width and height share one inline
# dimension, so the width gets a dimension of its own. Inline, so no stylesheet selector (the skin is at its 800 budget).
LT_POS_BOX = 26.0
WIDTH_ID = 131105            # inline property id of width (fmui.PROPERTY_NAMES)


def _position_text(t, name):
    if name == 'LiveTableRow':
        return t.named('NumberText')
    return [rid for rid, r in t.refs.items() if t.sd(r) and
            ((t.sd(r)['data'].get('TextBinding') or {}).get('m_direct') or {}).get('Path', {}).get('m_path') == 'row.TablePosition']


@patch(GLOBAL, 'Match day > Live league tables: two-digit positions clear of the arrow')
def live_table_positions(ctx):
    done = []
    for name, was in (('LiveTableRow', 18.0), ('MatchLeagueTableRow', 20.0)):
        t = ctx.tree(name)
        if not t: print(f'SKIP: {name} not found'); continue
        pos = _position_text(t, name)
        if len(pos) != 1: print(f'SKIP: {name}: position text not found', len(pos)); continue
        pid = t.tt['inlineSheet']['m_PathID']
        sh = next((x for x in ctx.env.objects if x.path_id == pid), None)
        ri = t.refs[pos[0]]['data'].get('m_RuleIndex', -1)
        if sh is None or ri < 0: print(f'SKIP: {name}: position inline rule not found'); continue
        st = sh.read_typetree()
        w = [p for p in st['m_Rules'][ri]['m_Properties'] if p.get('m_Id') == WIDTH_ID]
        if len(w) != 1 or len(w[0]['m_Values']) != 1 or w[0]['m_Values'][0]['m_ValueType'] != 3:
            print(f'SKIP: {name}: position width not as expected'); continue
        dim = st['dimensions'][w[0]['m_Values'][0]['valueIndex']]
        if dim != {'unit': 1, 'value': was}: print(f'SKIP: {name}: position width is {dim}, not {was:g} px'); continue
        st['dimensions'].append({'unit': 1, 'value': LT_POS_BOX})
        w[0]['m_Values'][0]['valueIndex'] = len(st['dimensions']) - 1
        sh.save_typetree(st)
        done.append(f'{name} {was:g} -> {LT_POS_BOX:g}')
    return ', '.join(done) if done else None


# ---------------------------------------------------------------- live league tables: the columns a football table has

# The owner 14 Dec 19:38 "the live table doesn't need to be so big": the match and half/full-time tables were 5 columns
# (Reviewer B54 plan, item 4), 6 since B59 (the map row's only growing tile), and showed played, goal difference and
# points. The owner 22:28 "Add w/d/l to the league table in game": every live table now shows P W D L GD Pts, with the
# figure cells 30 px (were 34, matchday.uss). Measured in the owner's 22:28 match shot (1.063 screen px per px there): the
# 6-column row is 470 px, the name starts 95 px in, the six cells take 202, so names get ~173 px; 'Roda JC Kerkrade',
# the longest, is 135. Half/full time (20:59 shot, 98 px to the name) leaves ~170. On a 37-column grid these tables
# would be 5 wide (87 px less) and long names would be cut; the owner's grid is 38 (fm-grid-growth).
LT_COLS = {   # row template -> [(binding path, label)], inserted before the points cell
    'LiveTableRow': [('row.LeagueGamesPlayed', 'P'), ('row.LeagueGamesWon', 'W'), ('row.LeagueGamesDrawn', 'D'),
                     ('row.LeagueGamesLost', 'L'), ('row.LeagueGoalDifference', 'GD')],
    'MatchLeagueTableRow': [('row.LeagueGamesWon', 'W'), ('row.LeagueGamesDrawn', 'D'), ('row.LeagueGamesLost', 'L'),
                            ('row.LeagueGoalDifference', 'GD')],   # played is FM's own cell (LT_PLAIN)
}
# FM's own figure cells that carry a word in every row ("8 Pld", "20 Pts"): bound straight to the number instead, so the
# header row names them once. (format bytes, path, class)
LT_PLAIN = [(b'[%number#1] Pts', 'row.LeaguePoints', 'olr-lt-pts'), (b'[%number#1] Pld', 'row.LeagueGamesPlayed', 'olr-lt-num')]


def _fn_bytes(t, r):
    s = t.sd(r)
    return bytes((((s['data'].get('TextBinding') or {}).get('m_visualFunction') or {}).get('m_inputs') or {})
                 .get('m_variable', {}).get('m_argumentBytes', [])) if s else b''


def _bind_direct(d, path, label):
    d['TextBinding']['m_kind'] = 1      # 1 = bound straight to a path (as FM's row.TablePosition); 0 bound nothing: blank cells, 13 Dec 16:45
    d['TextBinding']['m_direct'] = {'Path': {'m_path': path}, 'Nullable': 0}
    d['TextBinding']['m_visualFunction']['m_target']['m_guid'] = ''
    d['TextBinding']['m_visualFunction']['m_inputs']['m_variable']['m_argumentBytes'] = []
    d['DebugDisplay'] = label


@patch(GLOBAL, 'Match day > Live league tables: played, won, drawn, lost and goal difference columns')
def live_table_columns(ctx):
    """The owner 13 Dec 16:15: "Live table needs columns adding if it is going to be that big". FM's live tables (half/full
    time: LiveTableRow; in match: MatchLeagueTableRow) show only the club and points (and games played in match). Each row
    gets cells for played (where missing), won, drawn, lost and goal difference (LT_COLS): copies of the row's points
    cell, bound straight to FM's own row values (the paths FM's full league tables use), tagged .olr-lt-num.
    The owner 18:43 ("column names and alignment ... and the league table"): the points and played cells lose their per-row
    word ("20 Pts", "8 Pld") and every figure cell gets a fixed width with its figure right-aligned (.olr-lt-num /
    .olr-lt-pts, text .olr-lt-fig), under the header row added by live_table_headers."""
    done = []
    for name, cols in LT_COLS.items():
        t = ctx.tree(name)
        if not t: print(f'SKIP: {name} not found'); continue
        if t.with_class('olr-lt-num'): continue
        pts = [rid for rid, r in t.refs.items() if b'[%number#1] Pts' in _fn_bytes(t, r)]
        if len(pts) != 1: print(f'SKIP: {name}: points cell not found'); continue
        cell = t.refs[pts[0]]['data']['m_Parent']['rid']; row = t.refs[cell]['data']['m_Parent']['rid']
        kids = t.refs[row]['data']['m_Children']; at = next(i for i, k in enumerate(kids) if k['rid'] == cell)
        for i, (path, label) in enumerate(cols):
            classes = list(t.refs[cell]['data'].get('m_Classes') or []) + ['olr-lt-num']
            new = t.clone(t, cell, row, 1730000000 + 10 * i, classes=classes)
            txt = t.children(new)[0]
            _bind_direct(t.sd(t.refs[txt])['data'], path, label); t.add_class(txt, 'olr-lt-fig')
            tc = t.refs[txt]['data']['m_Classes']   # only points stay bold (the copies came from the bold points text)
            tc[:] = ['body-sm' if c == 'body-sm-strong' else c for c in tc]
            kids.insert(at + i, {'rid': new})
        plain = 0
        for fmt, path, cls in LT_PLAIN:
            hit = [rid for rid, r in t.refs.items() if fmt in _fn_bytes(t, r)]
            if len(hit) != 1: continue
            _bind_direct(t.sd(t.refs[hit[0]])['data'], path, path.split('.')[-1])
            t.add_class(hit[0], 'olr-lt-fig'); t.add_class(t.refs[hit[0]]['data']['m_Parent']['rid'], cls); plain += 1
        t.save(); done.append(f'{name} +{len(cols)}, {plain} plain')
    return ', '.join(done) if done else None


LT_HEADS = {   # list tile -> (name of the list's parent, header labels)
    'LiveTable_4x6': ('ContentBlock', ['P', 'W', 'D', 'L', 'GD']),   # half/full time, 6 wide
    'LiveTable_4x8': ('ContentBlock', ['P', 'W', 'D', 'L', 'GD']),   # Team News, 8 wide (seen without a header 13 Dec 19:03)
    'MatchLiveLeagueTableTile_4x2': ('frame', ['P', 'W', 'D', 'L', 'GD']),   # in match, 6 wide
}


@patch(GLOBAL, 'Match day > Live league tables: a header row naming the columns')
def live_table_headers(ctx):
    """The owner 18:43: the live table's figures had no column names. A header row goes above the list in the half/full-time
    tile (LiveTable_4x6, also the drop-down's table page, where matchday.uss hides it with the extra columns) and the in-match
    tile: a spacer over the position and club, then P W D L GD Pts as static labels (copies of a plain Label from
    xGStoryTile_4x4) sized like the cells (.olr-lt-num / .olr-lt-pts) and right-aligned like their figures."""
    src = ctx.tree('xGStoryTile_4x4')
    lab = src.named('Delimiter') if src else []
    if len(lab) != 1: print('SKIP: no Label to copy (xGStoryTile_4x4 #Delimiter)'); return None
    done = []
    for name, (parent_name, heads) in LT_HEADS.items():
        t = ctx.tree(name)
        if not t: print(f'SKIP: {name} not found'); continue
        if t.with_class('olr-lt-head'): continue
        lists = [rid for rid, r in t.refs.items() if t.sd(r) and t.sd(r)['type']['class'].startswith('StreamedObjectList')]
        lists = [rid for rid in lists if t.sd(t.refs[t.refs[rid]['data']['m_Parent']['rid']])
                 and t.sd(t.refs[t.refs[rid]['data']['m_Parent']['rid']])['data'].get('name') == parent_name]
        if len(lists) != 1: print(f'SKIP: {name}: table list not found', len(lists)); continue
        parent = t.refs[lists[0]]['data']['m_Parent']['rid']
        head, _ = t.add_ve(parent, ['row-direction-normal', 'flex-no-shrink-class', 'olr-lt-head'], 'OlrTableHeader', 1731000000)
        hk = t.refs[head]['data']['m_Children']
        spacer, _ = t.add_ve(head, ['flex-grow-class'], '', 1731000010); hk.append({'rid': spacer})
        for i, h in enumerate(heads + ['Pts']):
            cls = ['olr-lt-hlabel', 'olr-lt-pts' if h == 'Pts' else 'olr-lt-num']
            el = t.clone(src, lab[0], head, 1731000020 + 10 * i, classes=cls)
            d = t.sd(t.refs[el])['data']; d['text'] = h; d['name'] = ''
            hk.append({'rid': el})
        kids = t.refs[parent]['data']['m_Children']
        at = next(i for i, k in enumerate(kids) if k['rid'] == lists[0]); kids.insert(at, {'rid': head})
        # In match the list's scroll view can lay its rows out content-wide (Unity's vertical-horizontal mode: content
        # container align-self flex-start), so rows stopped short of the header (owner 19:03 "Maligned"). Tagged for
        # matchday.uss, which holds the content container to the list's full width.
        t.add_class(lists[0], 'olr-lt-list')
        t.save(); done.append(f'{name}: ' + ' '.join(heads + ['Pts']))
    return '; '.join(done) if done else None


# ---------------------------------------------------------------- formation tiles: the Key Statistics table

KEY_STATS_TABLE = 'PlayerAdaptiveFormationStatsKeyStatisticsTable'
KEY_STATS_WIDTHS = {'player-shortname': (160.0, 140.0), 'pass%': (108.0, 100.0),
                    'sprints': (46.0, 30.0), 'keyPasses': (46.0, 30.0), 'OPKP': (46.0, 30.0),
                    'goals': (40.0, 30.0), 'assists': (40.0, 30.0)}


@patch(TABLE_VIEWS, 'Match day > Formation tiles: Key Statistics names and pass figures whole')
def key_stats_widths(ctx):
    """The table beside each formation pitch (in match, half and full time) cut names ("E. van der La...") and the pass
    figure ("1/2 (5...") while the one-digit columns (sprints, key passes, OP-KP, goals, assists) sat 60 px wide (seen 13 Dec
    17:10; the owner: no cut-off names where there is room). Names 160, passes 108 ("25/25 (100%)", 18:20), sprints 46, goals/assists 40; key passes and OP-KP 46 (at 66 FM dropped OP-KP: no room, 13 Dec 19:03)."""
    o = ctx.objs.get(KEY_STATS_TABLE)
    if not o: print(f'SKIP: {KEY_STATS_TABLE} not found'); return None
    tt = o.read_typetree(); n = 0
    for c in tt['m_tableView']['m_tableConfig']:
        w = KEY_STATS_WIDTHS.get(c['m_columnID'])
        if w:
            c['m_columnMetadata']['m_widthOverride'], c['m_columnMetadata']['m_minWidthOverride'] = w; n += 1
    if n != len(KEY_STATS_WIDTHS): print('SKIP: Key Statistics columns not as expected', n); return None
    o.save_typetree(tt)
    return 'names 160, pass 108, key passes/OP-KP/sprints 46, goals/assists 40'


@patch(GLOBAL, 'Match day > Formation tiles: the pitch and Key Statistics row tagged (the away tile mirrors it)')
def formation_row_mirror(ctx):
    """TeamFormationAdaptiveBlock (in match, half/full time, past matches): the ExpandableContentElement that sets the
    pitch (#tactics-pitch-match-switch) beside the Key Statistics table (#PlayerTableAdaptive) is tagged .olr-fa-row, so
    matchday.uss can reverse it in the away team's tile (#AwayTeamFormationAdaptive, the tile's grid element): table, then
    pitch, the pitches at the screen's outer edges (owner 14 Dec 20:59: "Still not quite mirrored")."""
    t = ctx.tree('TeamFormationAdaptiveBlock')
    if not t: print('SKIP: TeamFormationAdaptiveBlock not found'); return None
    pitch, table = t.named('tactics-pitch-match-switch'), t.named('PlayerTableAdaptive')
    if len(pitch) != 1 or len(table) != 1: print('SKIP: formation block: pitch/table found', len(pitch), len(table)); return None
    row = t.refs[pitch[0]]['data']['m_Parent']['rid']
    rd = t.refs[row]['data']
    kids = [k['rid'] for k in rd.get('m_Children') or []]
    if (t.refs[table[0]]['data']['m_Parent']['rid'] != row or kids != [pitch[0], table[0]]
            or 'row-direction-normal' not in (rd.get('m_Classes') or [])
            or not ((t.sd(t.refs[row]) or {}).get('type') or {}).get('class', '').startswith('ExpandableContentElement')):
        print('SKIP: formation block: pitch and table are not one row as expected'); return None
    t.add_class(row, 'olr-fa-row'); t.save()
    return 'pitch + table row tagged olr-fa-row'


@patch(GAMEWORLD, 'Match day > Match preview Form: rows fit their half')
def match_preview_form_fit(ctx):
    """MatchPreviewTileForm (right half of the Team News match preview). A1214-S17, dump B23-s17-tn-form: the Form block
    is content-sized at 301 px (position 30 + 16 gap, crest 32, name, 16 gap, form cell inline 60) inside a 230 px half
    that centres it, so the league position ("10") sat left of the column over the divider. matchday.uss caps the block
    at the half's width, trims both 16 px gaps to 6 and the form cell to 36 (its 5 bars are 28); the name gives way last."""
    t = ctx.tree('MatchPreviewTileForm')
    if not t: print('SKIP: MatchPreviewTileForm not found'); return None
    f = t.named('Form')
    if len(f) != 1: print('SKIP: match preview Form block not found'); return None
    n = t.add_class(f[0], 'olr-pf-form')
    for r in t.children(f[0]):   # the remapper holding Home/Away: centred (content-sized) too, so capped as well
        if t.refs[r]['data'].get('m_FullTypeName', '').endswith('BindingRemapper'): n += t.add_class(r, 'olr-pf-form')
    for side in ('Home', 'Away'):
        rows = t.named(side)
        if len(rows) == 1: n += t.add_class(rows[0], 'olr-pf-form')
        kids = t.children(rows[0]) if len(rows) == 1 else []
        if len(kids) != 4: print(f'SKIP: match preview Form {side} row not as expected'); continue
        n += t.add_class(kids[0], 'olr-pf-num') + t.add_class(kids[3], 'olr-pf-chart')
    if n: t.save()
    return f'{n} tags' if n else None


@patch(GLOBAL, 'Match day > Match Momentum: shorter chart, room for the analysis')
def momentum_chart_short(ctx):
    """MatchMomentumTile_4x6_4x8 (match / half-time / full-time bottom row). A1214-S17, dump B23-s17-mom: the chart is
    INLINE height 223 of a 427 px tile, so the analysis text got 117 px and ended "...enjo...". The inline height goes;
    matchday.uss gives the chart 160 and all match-analysis summaries (#text_summaryextended) 12 px text."""
    t = ctx.tree('MatchMomentumTile_4x6_4x8')
    if not t: print('SKIP: MatchMomentumTile_4x6_4x8 not found'); return None
    g = [r for r in t.named('Graph') if any(t.refs[c]['data'].get('m_FullTypeName', '').endswith('FMMatchMomentumChart')
                                           for c in t.children(r))]
    if len(g) != 1: print('SKIP: momentum chart frame not found'); return None
    pid = t.tt['inlineSheet']['m_PathID']
    sh = next((x for x in ctx.env.objects if x.path_id == pid), None)
    ri = t.refs[g[0]]['data'].get('m_RuleIndex', -1)
    if sh is None or ri < 0: print('SKIP: momentum chart inline rule not found'); return None
    st = sh.read_typetree(); props = st['m_Rules'][ri]['m_Properties']
    keep = [p for p in props if p.get("m_Id") != 131087]   # height
    if len(keep) != len(props) - 1: print('SKIP: momentum chart inline height not found', [p.get('m_Id') for p in props]); return None
    st['m_Rules'][ri]['m_Properties'] = keep; sh.save_typetree(st)
    t.add_class(g[0], 'olr-mm-graph'); t.save()
    return 'inline height removed, chart tagged'


# A1214-S17 item 5 (Reviewer, dump B23-s17-bn-table): the Breaking News table is 18 rows of FM's fixed 20 px. Panel 769.8;
# title 33.5 + header 20.3 + pad 7.9 + colour key 18.4 = 80.1, so rows get 689.7: 34 fits a 20-club league (760), 18 = 692.
BN_TABLE_ROW = 34.0


@patch(GAMEWORLD, 'Match day > Breaking News: league table rows fill the panel')
def breaking_news_table_rows(ctx):
    """PostMatchNewsBlock_League #LeagueTable (post-match Breaking News, "How the table looks"). The StreamedTable is
    content-sized by code: height = rows x FixedElementSize (20) + header, and that height runs up every ancestor (all
    grow 0, basis = content) to the 770 px panel, so it used 407. Taller rows are the only lever: growing the chain would
    only add empty space under 20 px rows (fixed-height virtualised items). Rows 34 (touch/pad 24 -> 34 too)."""
    t = ctx.tree('PostMatchNewsBlock_League')
    if not t: print('SKIP: PostMatchNewsBlock_League not found'); return None
    lt = t.named('LeagueTable')
    tbl = [r for r in t.refs if (t.refs[r].get('data') or {}).get('m_FullTypeName', '').endswith('StreamedTable')]
    if len(lt) != 1 or len(tbl) != 1: print('SKIP: Breaking News league table not found', len(lt), len(tbl)); return None
    sd = t.sd(t.refs[tbl[0]])['data']
    if sd.get('FixedElementSize') != 20.0 or sd.get('FixedElementSizeControllerOrTouch') != 24.0:
        print('SKIP: Breaking News table rows not 20/24', sd.get('FixedElementSize'), sd.get('FixedElementSizeControllerOrTouch'))
        return None
    sd['FixedElementSize'] = sd['FixedElementSizeControllerOrTouch'] = BN_TABLE_ROW
    t.save()
    return f'rows 20 -> {BN_TABLE_ROW:g}'


# ---------------------------------------------------------------- match screens share one tag
MATCH_HOSTS = (('OverviewPrototype', 'MatchExperienceGridHuman'), ('PenaltyShootoutPanel', 'MatchExperienceGridHuman'),
               ('HalfTimeTeamReport', 'HalfTimeReport'), ('FullTimeTeamReport', 'FullTimeReport'))


@patch(MATCH, 'Match day > in-match, half-time and full-time screens tagged olr-matchscr')
def match_screen_tag(ctx):
    """matchday.uss scoped its match-screen rules three times over (#MatchExperienceGridHuman, #HalfTimeReport,
    #FullTimeReport: one selector each, eight in all). The hosts carry one class instead (olr-matchscr; the two reports
    also olr-matchrep for the report-card rules), so each rule is one selector (budget 800). The ids stay."""
    n = 0
    for tn, name in MATCH_HOSTS:
        t = ctx.tree(tn)
        hit = t.named(name) if t else []
        if len(hit) != 1: print(f'SKIP: match screen host {tn} #{name} not found'); return None
        k = t.add_class(hit[0], 'olr-matchscr')
        if name != 'MatchExperienceGridHuman': k += t.add_class(hit[0], 'olr-matchrep')   # half/full-time reports only
        if k: t.save(); n += 1
    return f'{n} hosts tagged (reports also olr-matchrep)'
