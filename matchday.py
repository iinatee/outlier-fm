"""Outlier's match day (Nathan 13 Dec 05:44: "an updated match-day experience"; 06:04, choosing Outlier's own layouts over
his saved ones: "Custom all the way - we can do better").

Imported at the end of patches.py, so these register with the same runner. Styles are in skin/outlier/styles/matchday.uss.

What FM27 gives us at 21:9 (measured on the skin thread's baselines, screens/match-baseline/, 13 Dec):
- A Large tile grid column is about 39 of the 1568 frame pixels (86 screen pixels), so a 3440-wide screen holds about 39
  columns. FM's Large layouts are 20 columns wide: the in-match and half/full-time grids fill the rest with optional
  "slices" left and right, but the pre-match screens (Team News, Team Talk) stop at 20 and sit in the middle of the screen
  with half of it empty.
- Saved in-game layouts (AppData\\LocalLow\\...\\CustomGridCompositions) win over these. The installer moves Nathan's
  match-day ones aside (he agreed 13 Dec 06:04; copies in the project's matchday/layout-backup).

Every value shown is FM's own, bound by FM: the patches only place FM's tiles (with their own bindings) and widen them.
"""
import copy

from engine import patch, Tree, TILE_LAYOUTS, GLOBAL

MATCH = 'ui-visualtreeassets_assets_matchvisualtreeassetpreload.bundle'   # in-match screens, team talk, team news

COLS = 38   # columns used across a 21:9 screen (about 39 fit; one spare for the outer padding)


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

TEAM_NEWS_ADDED = ('MatchPreviewTileDescription', 'PreviousMeetingsTileDescription', 'LiveTableTileDescription')


@patch(TILE_LAYOUTS, 'Match day > Team News: the whole width, with the match preview, head-to-head and live table')
def team_news_layout(ctx):
    """FM's Team News is three panels in the middle 20 columns (opposition changes, the team sheet, staff advice), so on a
    21:9 screen half of it is empty. Outlier spreads it over 38 columns and adds three of FM's own tiles that belong before
    kick-off, all bound to this match:

        Opposition (predicted formation) 8 | team sheet 10 | match preview 8 (prediction, form, referee)
                                                           | previous meetings 8 (head-to-head)  | live table 6 | staff advice 6
    """
    o = ctx.objs.get('TeamNewsPanelGridComposition-Large'); es = ctx.objs.get('TeamNewsPanelGridElementSet')
    if not o or not es: print('SKIP: Team News layout or its element set not found'); return None
    tt = o.read_typetree(); by = {g['m_elementID']: g for g in tt['m_gridComponents']}
    if sorted(by) != sorted(['OppositionTeamChanges', 'DisplayMatchSquad', 'StaffAdvice']):
        print('SKIP: Team News layout is not the one this was written for', sorted(by)); return None
    _place(by['OppositionTeamChanges'], 0, 0, 8, 10)
    _place(by['DisplayMatchSquad'], 8, 0, 10, 10)
    _place(by['StaffAdvice'], 32, 0, 6, 10)
    new = [_component(ctx, 'MatchPreviewTileDescription', 18, 0, 8, 5, cfg=(8, 4)),
           _component(ctx, 'PreviousMeetingsTileDescription', 18, 5, 8, 5, cfg=(8, 4)),
           _component(ctx, 'LiveTableTileDescription', 26, 0, 6, 10, cfg=(4, 8))]
    if not all(new): return None
    tt['m_gridComponents'].extend(new)
    ett = es.read_typetree()
    for n in TEAM_NEWS_ADDED:
        p, _ = _desc(ctx, n)
        if p not in ett['m_gridElementDescriptions']: ett['m_gridElementDescriptions'].append(p)
    o.save_typetree(tt); es.save_typetree(ett)
    return '38 columns: opposition 8, team sheet 10, match preview + previous meetings 8, live table 6, staff advice 6'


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


# ---------------------------------------------------------------- pre-match: Team Talk

@patch(TILE_LAYOUTS, 'Match day > Team Talk: the player table across the screen')
def team_talk_width(ctx):
    """The team talk card is the speak-to list (8 columns, outside the grid) and the player table. ctrl27-ultrawide made the
    table 12 columns; at 21:9 that still left the card in the middle 20 columns. The table takes 30, so the card spans the
    screen and Body Language reads in full."""
    o = ctx.objs.get('TeamTalkCardGridComposition')
    if not o: print('SKIP: TeamTalkCardGridComposition not found'); return None
    tt = o.read_typetree(); g = [g for g in tt['m_gridComponents'] if g['m_elementID'] == 'TeamTalk']
    if len(g) != 1: print('SKIP: no single TeamTalk tile'); return None
    g[0]['m_location']['width'] = COLS - 8; g[0]['m_maxSize']['x'] = 100
    o.save_typetree(tt)
    return f'table {COLS - 8} columns'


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
