"""Outlier's match day (Nathan 13 Dec 05:44: "an updated match-day experience"; 06:04, choosing Outlier's own layouts over
his saved ones: "Custom all the way - we can do better").

Imported at the end of patches.py, so these register with the same runner. Styles are in skin/outlier/styles/matchday.uss.

What FM27 gives us at 21:9 (measured on the skin thread's baselines, screens/match-baseline/, 13 Dec):
- A Large tile grid column is about 39 of the 1568 frame pixels (86 screen pixels), so a 3440-wide screen holds about 39
  columns. FM's Large layouts are 20 columns wide: the in-match and half/full-time grids fill the rest with optional
  "slices" left and right, but the pre-match screens (Team News, Team Talk) stop at 20 and sit in the middle of the screen
  with half of it empty. Outlier's layouts use the same slices (and tiles that grow sideways), so they fill 21:9 and
  still fit a 16:9 screen, where FM leaves the slices out.
- Saved in-game layouts (AppData\\LocalLow\\...\\CustomGridCompositions) win over these. The installer moves Nathan's
  match-day ones aside (he agreed 13 Dec 06:04; copies in the project's matchday/layout-backup).

Every value shown is FM's own, bound by FM: the patches only place FM's tiles (with their own bindings) and widen them.
"""
import copy

from engine import patch, Tree, TILE_LAYOUTS, GLOBAL, GAMEWORLD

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


def _bind(grid, desc, mapping):
    """tell a grid element to hand its binding called mapping to the tile desc (as FM's own entries do)"""
    if any(b['DescriptionAndMapping'] == {'DescriptionName': desc, 'MappingName': mapping, 'MappingReferenceID': 0}
           for b in grid['m_gridElementBindingData']): return
    grid['m_gridElementBindingData'].append({'DescriptionAndMapping': {'DescriptionName': desc, 'MappingName': mapping,
                                                                       'MappingReferenceID': 0},
                                             'BindingPath': {'m_path': ''}, 'IsDynamic': 0})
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

TEAM_NEWS_ADDED = ('MatchPreviewTileDescription', 'PreviousMeetingsTileDescription', 'LiveTableTileDescription')


@patch(TILE_LAYOUTS, 'Match day > Team News: the whole width, with the match preview, head-to-head and live table')
def team_news_layout(ctx):
    """FM's Team News is three panels in the middle 16 columns (opposition changes, the team sheet, staff advice), so on a
    21:9 screen most of it is empty. Outlier gives it the in-match screens' mechanism (see below): a 20-column core that
    fits 16:9 and 8-column side slices FM adds at 21:9, holding three of FM's own tiles that belong before kick-off, all
    bound to this match:

        [match preview 8 (prediction, form, referee)  ] opposition 5 | team sheet 10 (grows to 12) | staff advice 5 [live table 8]
        [previous meetings 8 (head-to-head)            ]
    """
    o = ctx.objs.get('TeamNewsPanelGridComposition-Large'); es = ctx.objs.get('TeamNewsPanelGridElementSet')
    if not o or not es: print('SKIP: Team News layout or its element set not found'); return None
    tt = o.read_typetree(); by = {g['m_elementID']: g for g in tt['m_gridComponents']}
    if sorted(by) != sorted(['OppositionTeamChanges', 'DisplayMatchSquad', 'StaffAdvice']):
        print('SKIP: Team News layout is not the one this was written for', sorted(by)); return None
    sl = tt['m_optionalSlices']
    if any(isinstance(v, list) and v for k, v in sl.items() if k != 'm_instantiationOrder'):
        print('SKIP: Team News already has optional slices'); return None
    _place(by['OppositionTeamChanges'], 0, 0, 5, ROWS)
    _place(by['DisplayMatchSquad'], 5, 0, 10, ROWS); by['DisplayMatchSquad']['m_maxSize']['x'] = 12
    _place(by['StaffAdvice'], 15, 0, 5, ROWS)
    left = [_component(ctx, 'MatchPreviewTileDescription', 0, 0, 8, ROWS // 2, cfg=(8, 4)),
            _component(ctx, 'PreviousMeetingsTileDescription', 0, ROWS // 2, 8, ROWS // 2, cfg=(8, 4))]
    right = [_component(ctx, 'LiveTableTileDescription', 0, 0, 8, ROWS, cfg=(4, 8))]
    if not all(left + right): return None
    for c in left + right: c['m_isOptional'] = 1
    # the same settings FM's in-match and report layouts use: tiles may grow sideways, slices fill spare width
    tt['m_layoutMode'] = 4; tt['m_axisGrowModeHorizontal'] = 1; sl['m_contentModeX'] = 1
    sl['m_left'] = left; sl['m_right'] = right
    ett = es.read_typetree()
    for n in TEAM_NEWS_ADDED:
        p, _ = _desc(ctx, n)
        if p not in ett['m_gridElementDescriptions']: ett['m_gridElementDescriptions'].append(p)
    o.save_typetree(tt); es.save_typetree(ett)
    return '20-column core (opposition 5, team sheet 10, staff advice 5) + slices: preview/head-to-head 8, live table 8'


@patch(MATCH, 'Match day > Team News: the added tiles get this match')
def team_news_bindings(ctx):
    """The Team News grid hands each tile its data by name. The match preview and previous meetings tiles expect the
    fixture (FM's half- and full-time grids pass the match as "fixture" the same way); the live table expects the match."""
    t = ctx.tree('TeamNewsPanel')
    grid = _grid_data(t, 'ScalableBindableGridLayoutElement') if t else None
    if not grid: print('SKIP: Team News grid not found'); return None
    _name(grid, 'fixture', 'match')
    _bind(grid, 'MatchPreview', 'fixture'); _bind(grid, 'PreviousMeetings', 'fixture'); _bind(grid, 'LiveTable', 'match')
    t.save()
    return 'fixture and match handed to the match preview, previous meetings and live table'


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
# Nathan 13 Dec 06:04 chose Outlier's own match layouts over his saved ones ("Custom all the way - we can do better").
#
# How FM fills a wide screen (his saved layouts at 3440, screens/match-baseline/9 and 10, measured): a 20-column core that
# fits any 16:9 screen, plus optional 8-column "slices" left and right that FM adds only when the screen has room for them
# (36 columns; 3440 holds about 38). A formation tile allowed to grow (max width 12) spreads over its slice's columns
# above the slice's tiles, so at 21:9 the whole width is used and at 16:9 the core alone still fits. A fixed 38-column grid
# (first version of this patch) would not fit a 16:9 screen, so Outlier's layouts use the same mechanism with its own tiles:
#
#   in match (8 rows)                      [left slice 8]            [core 20]                                 [right slice 8]
#     home formation + key stats 12 (4 + 8 over the slice) | dugout 4 | match stats 4 | match events 4 | away formation 12
#     live table 4 | home shots 4 ][ home passes 4 | match viewer 12 | away passes 4 ][ away shots 4 | momentum 4
#   half time / full time / past match (10 rows)
#     score header (grows across the screen)
#     home formation + key stats 12 | team stats (match viewer) 12 | away formation + key stats 12
#     home shots 4 | home passes 4 ][ live table 4 | momentum 4 | events 4 | xG story 4 | latest scores 4 ][ away passes | away shots
#
# At 16:9 the slices drop out: the formation tiles and the score header take the spare columns, the rest stays.
# Average positions are left out: the pass maps already place every player at his average position, with the links.
# Formation tiles are FM's adaptive block: at 12 columns it shows the pitch and the Key Statistics table (his baseline).

L, R = 'm_left', 'm_right'
# (tile, x, y, w, h, template size, max width, slice); x, y are inside the core or inside the slice
IN_MATCH = [
    ('HomeTeamFormationAdaptive', 0, 0, 4, 4, (4, 6), 12, None), ('Dugout', 4, 0, 4, 4, (4, 4), 4, None),
    ('MatchStatsStandAlone', 8, 0, 4, 4, (4, 4), 4, None), ('MatchEvents', 12, 0, 4, 4, (4, 4), 4, None),
    ('AwayTeamFormationAdaptive', 16, 0, 4, 4, (4, 6), 12, None),
    ('HomeTeamPassMap', 0, 4, 4, 4, (4, 4), 4, None), ('MatchViewer', 4, 4, 12, 4, (12, 4), 12, None),
    ('AwayTeamPassMap', 16, 4, 4, 4, (4, 4), 4, None),
    ('LiveLeagueTable', 0, 4, 4, 4, (4, 2), 4, L), ('HomeTeamShotMapTileDescription', 4, 4, 4, 4, (4, 4), 4, L),
    ('AwayTeamShotMapTileDescription', 0, 4, 4, 4, (4, 4), 4, R), ('MatchMomentum', 4, 4, 4, 4, (4, 4), 4, R),
]
REPORT = [
    ('MatchResult', 0, 0, 20, 2, (20, 2), 36, None),
    ('HomeTeamFormationAdaptive', 0, 2, 4, 4, (4, 6), 12, None), ('MatchViewer', 4, 2, 12, 4, (12, 4), 12, None),
    ('AwayTeamFormationAdaptive', 16, 2, 4, 4, (4, 6), 12, None),
    ('LiveTable', 0, 6, 4, 4, (4, 4), 4, None), ('MatchMomentum', 4, 6, 4, 4, (4, 4), 4, None),
    ('MatchEvents', 8, 6, 4, 4, (4, 4), 4, None), ('xGStory', 12, 6, 4, 4, (4, 4), 4, None),
    ('LatestScores', 16, 6, 4, 4, (4, 4), 4, None),
    ('HomeTeamShotMapTileDescription', 0, 6, 4, 4, (4, 4), 4, L), ('HomeTeamPassMap', 4, 6, 4, 4, (4, 4), 4, L),
    ('AwayTeamPassMap', 0, 6, 4, 4, (4, 4), 4, R), ('AwayTeamShotMapTileDescription', 4, 6, 4, 4, (4, 4), 4, R),
]
# A past match (from fixtures or results) has no live table or latest scores: action zones and match stats stand in.
_PAST_SWAP = {'LiveTable': 'MatchActionZonesMap', 'LatestScores': 'MatchStatsStandAlone'}
PAST = [(_PAST_SWAP.get(t[0], t[0]),) + t[1:] for t in REPORT]
# A cup tie (the NoLeague layout) has no league table to show live: latest scores take its place.
IN_MATCH_CUP = [(('LatestScores',) + t[1:]) if t[0] == 'LiveLeagueTable' else t for t in IN_MATCH]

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

@patch(GAMEWORLD, 'Match day > Match preview tile: a plain tile instead of the competition-themed fixture card')
def match_preview_plain(ctx):
    """FM draws the 8x4 match preview on its fixture-card template (tile-wide-8x4 = tile-figma-fixture-background-template:
    the competition's picture under a light gradient). On Team News it stood out as the one grey-gradient tile (seen 13 Dec
    13:55). The same template already holds FM's plain tile (its "no fixture" state uses tile-figma-base-template), so the
    fixture state is drawn on that one too. Both the alias and the instance's templateId are set (menus.py lesson)."""
    t = ctx.tree('MatchPreviewTile_8x4')
    if not t: print('SKIP: MatchPreviewTile_8x4 not found'); return None
    fx = t.named('Fixture'); nf = t.named('NoFixture')
    if len(fx) != 1 or len(nf) != 1: print('SKIP: match preview states not as expected'); return None
    plain = t.refs[nf[0]]['data'].get('m_TemplateAlias'); el = t.refs[fx[0]]['data']
    if plain != 'tile-figma-base-template' or el.get('m_TemplateAlias') != 'tile-wide-8x4':
        print('SKIP: match preview templates not as expected', plain, el.get('m_TemplateAlias')); return None
    el['m_TemplateAlias'] = plain; t.sd(t.refs[fx[0]])['data']['templateId'] = plain
    # FM's .hide-tile-title hides .tile-title-color, which the fixture card's title doesn't carry but the plain tile's does:
    # kept, the title went missing (seen 13 Dec 14:10)
    cl = el.get('m_Classes') or []
    if 'hide-tile-title' in cl: cl.remove('hide-tile-title')
    t.save()
    return 'fixture state on tile-figma-base-template, title shown'
