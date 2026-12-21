"""Outlier's own loading, main menu and processing screens (Nathan 13 Dec 05:31: "custom loading, main menu and continuing
(whilst continuing) screens. The continuing screen needs to show a lot of what's going on and should aim to keep the user
engaged"; 05:32: "I need to see at least the week ahead's schedule on there too").

Imported at the end of patches.py, so these register with the same runner. Styles are in skin/outlier/styles/menus.uss.

Every value on these screens is FM's own, bound by FM: the patches place FM's own tiles (with the bindings they already
have), add more of them where FM's screens have room, and add headings. Nothing here reads or writes game data.
"""
import copy

from engine import patch, Tree, GAMEWORLD, GLOBAL, INTRO, INIT, TILE_LAYOUTS, DATA_COLLECTIONS

# ---------------------------------------------------------------- helpers


def _ve(t, parent, cls, uid, name=''):
    rid, _ = t.add_ve(parent, list(cls) if isinstance(cls, (list, tuple)) else [cls], name, uid)
    t.refs[parent]['data']['m_Children'].append({'rid': rid})
    return rid


def _label(t, dash_tree, dash_rid, parent, uid, text, cls):
    """fixed text, built like FM's own dash placeholder in the profile header (format function aeb3536b, the string as its
    only argument; the same method as patches._static_label)"""
    from engine import arg, vs, STR_T, TL_T
    rid = t.clone(dash_tree, dash_rid, parent, uid, classes=list(cls) if isinstance(cls, (list, tuple)) else [cls])
    d = t.sd(t.refs[rid])['data']
    d['TextBinding']['m_visualFunction']['m_inputs']['m_variable']['m_argumentBytes'] = list(
        b'\x02' + arg(STR_T, b'\x01' + vs(text.encode())) + arg(TL_T, b'\x00'))
    d['DebugDisplay'] = text; d['name'] = ''
    t.refs[parent]['data']['m_Children'].append({'rid': rid})
    return rid


def _dash(ctx_or_objs):
    """FM's DashedString text element in the profile header (GLOBAL report-player-banner-max), the source of fixed labels"""
    g = ctx_or_objs
    if 'report-player-banner-max' not in g: return None, None
    gb = Tree(g['report-player-banner-max']); d = gb.named('DashedString')
    return (gb, d[0]) if len(d) == 1 else (None, None)


# ---------------------------------------------------------------- the processing screen
# FM27 shows a "Processing" card while the game continues (panel ProcessingCard, layer ProcessingCard): a 12 x 8 tile grid
# (ProcessingCardGridComposition) with incoming messages, a news story and FM's two-week calendar, about 680 of 1568 frame
# px wide (seen in game 13 Dec 05:49, test save). Outlier doubles it to 24 columns so the wait shows much more: the same
# three, then the club's fixture schedule (recent results and the next games) over today's top fixtures with scores as
# they come in, the league table, the next opposition and the squad's injuries. The tile set already allows the league
# table, fixtures and opposition report (players can pick them in FM); the others are added. Every tile is FM's own, bound
# by FM.
# Fixture schedule 4x6 over top fixtures 4x2 (19 Dec, 0.7.84 run on a day without top fixtures): FM's fixture schedule
# binds Team.FixtureList, a short list that starts with games already played (10 rows on 6 Oct, the first on 8 Sep) and
# never scrolls itself, so its 4x2 size (3 rows of 34) showed only the three oldest results. At 4x6 (rows of 40, 428 units
# of list) all ten show: the results so far and the games to come. Today's top fixtures had the tall slot and showed FM's
# "No top fixtures today" over 476 units on a quiet day; at 4x2 (FM's own size: rows of 34) it shows two or three games.
# (An earlier version filled ProcessingOverlay instead; that overlay isn't what FM shows on Continue, so it was dropped.)
PROCESSING_PLAN = (('Incoming Messages', 'PortalIncomingMessagesTileDescription', 0, 0, 4, 8),
                   ('News Item Main', 'NewsTileDescriptionMain', 4, 0, 8, 4),
                   ('Calendar', 'CalendarTileDescription', 4, 4, 8, 4),
                   ('OlrFixtures', 'SquadFixtureScheduleTileDescription', 12, 0, 4, 6),
                   ('OlrTopFixtures', 'TopFixturesTileDescription', 12, 6, 4, 2),
                   ('OlrLeagueTable', 'CompetitionLeagueTableStagesTileDescription', 16, 0, 4, 8),
                   ('OlrOpposition', 'TeamOrOppositionReportTileDescription', 20, 0, 4, 4),
                   ('OlrInjuries', 'SquadCurrentInjuriesTileDescription', 20, 4, 4, 4))
# 16:9 (1,680 UI units, docs/release-16x9.md): 24 columns would be 1,953 wide. The first 20 (1,625) keep the messages, news,
# calendar, fixture schedule, top fixtures and the league table; the opposition and injuries column is left out.
PROCESSING_PLAN_169 = tuple(p for p in PROCESSING_PLAN if p[2] + p[4] <= 20)


def _tile_cfg(ctx, desc_name, w, h):
    d = ctx.objs.get(desc_name)
    if not d: return None, None
    c = [c for c in d.read_typetree()['<Configurations>k__BackingField'] if c['Size'] == {'x': w, 'y': h}]
    return (d, copy.deepcopy(c[0])) if c else (d, None)


@patch(TILE_LAYOUTS, 'Processing card: 24 columns of what is happening')
def processing_card_layout(ctx):
    """See PROCESSING_PLAN. Same method as patches._place/_allow (copied here: menus.py is imported by patches.py)."""
    o = ctx.objs.get('ProcessingCardGridComposition'); es = ctx.objs.get('ProcessingCardGridElementSet')
    if not o or not es: print('SKIP: processing card composition missing'); return None
    tt = o.read_typetree()
    by = {g['m_elementID']: g for g in tt['m_gridComponents']}
    if any(g['m_elementID'].startswith('Olr') for g in tt['m_gridComponents']): print('SKIP: processing card already done'); return None
    if 'Calendar' not in by: print('SKIP: processing card is not the layout this was written for'); return None
    plan = PROCESSING_PLAN_169 if ctx.aspect == '16:9' else PROCESSING_PLAN
    out, used = [], []
    for eid, dname, x, y, w, h in plan:
        d, cfg = _tile_cfg(ctx, dname, w, h)
        if not d or not cfg: print('SKIP: processing card: no %s %dx%d' % (dname, w, h)); return None
        g = copy.deepcopy(by.get(eid) or by['Calendar'])
        g.update({'m_elementID': eid, 'm_configDescriptions': [{'m_FileID': 0, 'm_PathID': d.path_id}], 'm_configDescriptionKeys': [],
                  'm_gridElementConfigs': [cfg], 'm_location': {'x': x, 'y': y, 'width': w, 'height': h},
                  'm_minSize': {'x': w, 'y': h}, 'm_maxSize': {'x': 0, 'y': 0}})
        out.append(g); used.append(d)
    tt['m_gridComponents'] = out
    old = {p['m_elementID']: p for p in tt['m_placementBindings']}
    tt['m_placementBindings'] = [old.get(e) or {'m_elementID': e, 'm_optionalConditions': [], 'm_optionalConfigConditions': []}
                                 for e, *_ in plan]
    o.save_typetree(tt)
    ts = es.read_typetree(); have = {d['m_PathID'] for d in ts['m_gridElementDescriptions']}
    for d in used:
        if d.path_id not in have: ts['m_gridElementDescriptions'].append({'m_FileID': 0, 'm_PathID': d.path_id}); have.add(d.path_id)
    es.save_typetree(ts)
    if plan is PROCESSING_PLAN_169: return '20 x 8: messages, news, calendar (two weeks), fixture schedule, top fixtures, league table'
    return '24 x 8: messages, news, calendar (two weeks), fixture schedule, top fixtures, league table, opposition, injuries'


@patch(GAMEWORLD, 'Processing card: hand its tiles the league')
def processing_card_bindings(ctx):
    """The Processing card hands its tiles 'team' (human.Team). The league table tile also needs 'comp': the team's
    division, added to the same mapping."""
    t = ctx.tree('ProcessingCard')
    if not t: print('SKIP: ProcessingCard missing'); return None
    rm = [rid for rid, r in t.refs.items() if (r.get('data') or {}).get('m_FullTypeName') == 'SI.Bindable.BindingRemapper']
    if len(rm) != 1: print('SKIP: ProcessingCard mapping not found'); return None
    maps = t.sd(t.refs[rm[0]])['data']['Mappings']
    if any(m['from'] == 'comp' for m in maps): print('SKIP: ProcessingCard already hands comp'); return None
    if not any(m['from'] == 'team' and m['to']['m_path'] == 'human.Team' for m in maps): print('SKIP: ProcessingCard mapping changed'); return None
    m = copy.deepcopy(maps[0]); m['from'] = 'comp'; m['to'] = {'m_path': 'human.Team.Division'}; maps.append(m)
    t.save()
    return 'comp > human.Team.Division'


# Current Injuries (Nathan 13 Dec 21:50: "Fix the injuries on the continue screen too"): FM's return pills are its bright
# green / grey / red status badges, and "9 days - 4 weeks" wrapped out of the pill. The pill classes come from
# InjuryDurationDataCollection (Key = days to return, inclusive maximum: 1, 8, longer); they become Outlier's own
# (olr-inj-short/-mid/-long, styled in menus.uss) wherever FM shows an injury's return time. The 4x4 tile is tagged
# (olr-inj-tile) and the Processing card's root (olr-proc), so the card alone can drop the tile's legend to fit the list.
INJURY_PILLS = ['olr-inj-short', 'olr-inj-mid', 'olr-inj-long']


@patch(DATA_COLLECTIONS, 'Injury return pills in Outlier colours')
def injury_pills(ctx):
    o = ctx.objs.get('InjuryDurationDataCollection')
    if not o: print('SKIP: injury pills: collection missing'); return None
    tt = o.read_typetree(); cols = {r['data']['m_name']: r['data'] for r in tt['references']['RefIds']}
    if cols.get('Key', {}).get('m_rows') != [1, 8, 999999999] or len(cols.get('StyleClass', {}).get('m_rows', [])) != 3:
        print('SKIP: injury pills: collection changed'); return None
    cols['StyleClass']['m_rows'] = list(INJURY_PILLS)
    o.save_typetree(tt)
    return 'short / mid / long'


# ---------------------------------------------------------------- the settings (gear) menu
# FM draws a line over six of its fifteen rows, two of them between single rows (New Career Game | Preferences | Add New
# Manager, Hall of Fame | Game Status). Four lines are left, so the rows fall into groups (Nathan 21 Dec 23:07, "New style
# with details"): save, load and quit | new career, preferences | managers, leagues, detail | records | links out.
FM_GEAR_DIVIDERS = [0, 0, 0, 0, 0, 1, 1, 1, 0, 0, 1, 1, 0, 1, 0]
GEAR_DIVIDERS = [0, 0, 0, 0, 0, 1, 0, 1, 0, 0, 1, 0, 0, 1, 0]


@patch(DATA_COLLECTIONS, 'Settings menu: rows in five groups (four lines, FM six)')
def gear_menu_groups(ctx):
    o = ctx.objs.get('FMMenuDropdownDataCollection')
    if not o: print('SKIP: settings menu: collection missing'); return None
    tt = o.read_typetree()
    col = [r['data'] for r in tt['references']['RefIds'] if r['data'].get('m_name') == 'ShowDivider']
    if len(col) != 1 or [int(x) for x in col[0]['m_rows']] != FM_GEAR_DIVIDERS:
        print('SKIP: settings menu: rows changed'); return None
    col[0]['m_rows'] = [type(x)(y) for x, y in zip(col[0]['m_rows'], GEAR_DIVIDERS)]
    o.save_typetree(tt)
    return '6 -> 4 lines'


def _tag(t, rid, *classes):
    return sum(t.add_class(rid, c) for c in classes)


FILTER_ROW = 24.0   # FM's own is 30: the squad screen's 21 tick boxes ran off the bottom of the screen


@patch(GAMEWORLD, 'Filter menus: closer rows, group headings, the whole row ticks its box')
def filter_menu(ctx):
    """The Filter pop-up of about 35 player and staff tables (Nathan's shot, 21 Dec 23:24): FilterPanel lists
    FilterRulePanel (heading, list), whose rows are FilterRuleWidget (tick box, name). Only the box itself took a click.
    The styles are chrome.uss .olr-check-*; here the row pitch, the classes, and names that let the click through."""
    group, row = ctx.tree('FilterRulePanel'), ctx.tree('FilterRuleWidget')
    if not group or not row: print('SKIP: filter menus: FilterRulePanel or FilterRuleWidget missing'); return None

    def of(t, kind): return [x for x, e in t.refs.items() if ((e.get('data') or {}).get('m_FullTypeName') or '').endswith('.' + kind)]
    parts = [of(group, 'BindingExpect'), of(group, 'SIText'), of(group, 'StreamedObjectList'), of(row, 'BindingExpect'), of(row, 'SIText')]
    if any(len(p) != 1 for p in parts): print('SKIP: filter menus: found', [len(p) for p in parts]); return None
    box, head, items, line, name = (p[0] for p in parts)
    sd = group.sd(group.refs[items])['data']; text = row.sd(row.refs[name])['data']
    if sd.get('FixedElementSize') not in (0.0, FILTER_ROW): print('SKIP: filter menus: rows now', sd.get('FixedElementSize')); return None
    n = _tag(group, box, 'olr-check-group') + _tag(group, head, 'olr-check-head') + _tag(row, line, 'olr-check-row')
    if sd['FixedElementSize'] != FILTER_ROW: sd['FixedElementSize'] = FILTER_ROW; sd['FixedElementSize_UxmlAttributeFlags'] = 1; n += 1
    if text.get('pickingMode') != 1: text['pickingMode'] = 1; text['pickingMode_UxmlAttributeFlags'] = 1; n += 1
    if not n: return None
    group.save(); row.save()
    return 'rows 30 -> 24, 3 classes, names let the click through'


@patch(GAMEWORLD, 'Processing card: injuries list fits')
def processing_injuries(ctx):
    done = []
    t = ctx.tree('SquadCurrentInjuriesTile_4x4')
    root = t and t.named('TileBindingExpect')
    if root and len(root) == 1 and t.add_class(root[0], 'olr-inj-tile'): t.save(); done.append('tile tagged')
    t = ctx.tree('ProcessingCard')
    root = t and t.named('ElementBindingRoot')
    if root and len(root) == 1 and t.add_class(root[0], 'olr-proc'): t.save(); done.append('card tagged')
    if len(done) != 2: print('SKIP: processing injuries: parts not found', done)
    return ', '.join(done) or None


# ---------------------------------------------------------------- main menu tiles
# FM's large main menu (with international management) mixes 4-, 2- and 8-wide tiles: a 4x2 next to two cramped 2x2s, and
# an 8x2 Video Guides banner bigger than its one line (Nathan 13 Dec 20:59: "Clean up the layout of the left hand side").
# Outlier: the career card across the top, then three even rows of two 4x2 tiles. The banner gets a 4x2 size (its own
# template: the Outlier heading and line fill whatever size it has; menus.uss).
MENU_PLANS = {
    'MainMenuHasSaveComposition-Large-IM': (('LoadMostRecentSave', 0, 0, 8, 4), ('MainMenuStartNewCareer', 0, 4, 4, 2),
                                            ('MainMenuLoadGame', 4, 4, 4, 2), ('MainMenuOnline', 0, 6, 4, 2),
                                            ('MainMenuStartNewCareerNationalTeam', 4, 6, 4, 2),
                                            ('MainMenuStartNewCareerShuffleDraft', 0, 8, 4, 2), ('MarketingBanner', 4, 8, 4, 2)),
    'MainMenuHasSaveComposition-Large': (('LoadMostRecentSave', 0, 0, 8, 4), ('MainMenuStartNewCareer', 0, 4, 4, 2),
                                         ('MainMenuLoadGame', 4, 4, 4, 2), ('MainMenuOnline', 0, 6, 4, 2),
                                         ('MarketingBanner', 4, 6, 4, 2)),
}


@patch(TILE_LAYOUTS, 'Main menu: even rows of tiles')
def main_menu_layout(ctx):
    pid = {o.path_id: n for n, o in ctx.objs.items()}
    done = []
    # the banner's 4x2 size: its 8x2 configuration (same template) at 4 x 2
    bd = ctx.objs.get('MarketingBannerTileDescription')
    if not bd: print('SKIP: main menu: banner description missing'); return None
    bt = bd.read_typetree(); cfgs = bt['<Configurations>k__BackingField']
    if not any(c['Size'] == {'x': 4, 'y': 2} for c in cfgs):
        wide = [c for c in cfgs if c['Size'] == {'x': 8, 'y': 2}]
        if len(wide) != 1: print('SKIP: main menu: banner sizes changed'); return None
        c = copy.deepcopy(wide[0]); c['Size'] = {'x': 4, 'y': 2}; cfgs.append(c); bd.save_typetree(bt)
    for name, plan in MENU_PLANS.items():
        o = ctx.objs.get(name)
        if not o: print('SKIP: main menu: %s missing' % name); continue
        tt = o.read_typetree(); by = {g['m_elementID']: g for g in tt['m_gridComponents']}
        if set(by) != {p[0] for p in plan}: print('SKIP: main menu: %s has other tiles' % name); continue
        out = []
        for eid, x, y, w, h in plan:
            g = by[eid]; dn = [pid.get(d['m_PathID']) for d in g['m_configDescriptions']]
            if len(dn) != 1: break
            d, cfg = _tile_cfg(ctx, dn[0], w, h)
            if not cfg: break
            g.update({'m_gridElementConfigs': [cfg], 'm_location': {'x': x, 'y': y, 'width': w, 'height': h},
                      'm_minSize': {'x': w, 'y': h}, 'm_maxSize': {'x': 0, 'y': 0}})
            out.append(g)
        if len(out) != len(plan): print('SKIP: main menu: %s: a tile lacks its size' % name); continue
        tt['m_gridComponents'] = out; o.save_typetree(tt); done.append(name.split('-', 1)[1])
    return ', '.join(done) or None


# ---------------------------------------------------------------- loading screens

def _art(t, parent, uid):
    """the backdrop's sharp layer (tools_backdrop.py): eight full-resolution tiles over the wash, placed first under parent
    so they draw behind everything else there. Absolutely placed by menus.uss, so nothing else moves. 9 elements."""
    box = _ve(t, parent, ['olr-art'], uid)
    t.refs[parent]['data']['m_Children'].insert(0, t.refs[parent]['data']['m_Children'].pop())
    for r in range(2):
        for c in range(4): _ve(t, box, ['olr-art-tile', f'olr-art-{r}{c}'], uid + 2 + r * 8 + c * 2)
    return box


@patch(GLOBAL, 'Loading screens: Outlier frame and wordmark')
def loading_screens(ctx):
    """FM's two loading screens: LoadingScreen (the picture and a pulsing FM logo, shown while FM starts and between
    big steps) and LoadGameLoadingScreen (the progress bar and the save's details while a career loads). Both get Outlier's
    wordmark; FM's picture is tagged so menus.uss can swap it for Outlier's backdrop."""
    done = []
    g = ctx.objs; dt, dr = _dash(g)
    if dt is None: print('SKIP: loading screens: label source missing'); return None
    t = ctx.tree('LoadingScreen')
    if t and not t.with_class('olr-load'):
        root = t.named('fullscreen-center')
        img = [rid for rid, r in t.refs.items() if (r.get('data') or {}).get('m_FullTypeName') == 'SI.Bindable.SIImage']
        if len(root) == 1 and img:
            t.add_class(root[0], 'olr-load'); t.add_class(img[0], 'olr-load-picture')
            _art(t, root[0], 1761000201)
            mark = _ve(t, root[0], ['olr-load-mark'], 1761000001)
            _label(t, dt, dr, mark, 1761000003, 'OUTLIER', ['olr-wordmark'])
            _label(t, dt, dr, mark, 1761000005, 'Football Manager 27 · data skin', ['olr-wordmark-sub'])
            t.save(); done.append('start-up screen')
        else: print('SKIP: LoadingScreen layout changed')
    t = ctx.tree('LoadGameLoadingScreen')
    if t and not t.with_class('olr-loadgame'):
        bg = t.named('Background'); panel = t.named('ProcessingPanel'); hdr = t.named('Header')
        img = [rid for rid, r in t.refs.items() if (r.get('data') or {}).get('m_FullTypeName') == 'SI.Bindable.SIImage']
        if len(bg) == 1 and len(panel) == 1 and img:
            t.add_class(bg[0], 'olr-loadgame'); t.add_class(img[0], 'olr-load-picture'); t.add_class(panel[0], 'olr-loadgame-panel')
            _art(t, bg[0], 1761000301)
            mark = _ve(t, panel[0], ['olr-load-mark', 'olr-load-mark-panel'], 1761000101)
            t.refs[panel[0]]['data']['m_Children'].insert(0, t.refs[panel[0]]['data']['m_Children'].pop())
            _label(t, dt, dr, mark, 1761000103, 'OUTLIER', ['olr-wordmark'])
            _label(t, dt, dr, mark, 1761000105, 'Loading your career', ['olr-wordmark-sub'])
            t.save(); done.append('career loading screen')
        else: print('SKIP: LoadGameLoadingScreen layout changed')
    return ', '.join(done) or None


@patch(GAMEWORLD, 'Match loading: Outlier backdrop and card')
def match_loading(ctx):
    """'The teams are warming up' (LoadMatchProgressPanel, A1214-L20, Nathan 14 Dec 19:32): FM's neon picture showed round a
    plain box. A screen-sized Outlier backdrop (.olr-load wash + art tiles, centred on the box by .olr-mload-bg) goes behind
    it, FM's box picture is hidden (.olr-load-picture) and the box becomes the warning screen's outlined card with the wordmark."""
    t = ctx.tree('LoadMatchProgressPanel')
    if not t or t.with_class('olr-mload-bg'): print('SKIP: match loading missing or already done'); return None
    root = [rid for rid, r in t.refs.items() if (r.get('data') or {}).get('m_FullTypeName') == 'SI.Bindable.BindingRoot']
    img = [rid for rid, r in t.refs.items() if (r.get('data') or {}).get('m_FullTypeName') == 'SI.Bindable.SIImage']
    panel = t.named('ProcessingPanel')
    if len(root) != 1 or len(img) != 1 or len(panel) != 1: print('SKIP: match loading layout changed'); return None
    g = ctx.other(GLOBAL); dt, dr = _dash(g)
    if dt is None: print('SKIP: match loading: label source missing'); return None
    bg = _ve(t, root[0], ['olr-load', 'olr-mload-bg'], 1765000001)
    t.refs[root[0]]['data']['m_Children'].insert(0, t.refs[root[0]]['data']['m_Children'].pop())
    _art(t, bg, 1765000011)
    t.add_class(img[0], 'olr-load-picture'); t.add_class(panel[0], 'olr-warn-card')
    mark = _ve(t, panel[0], ['olr-load-mark', 'olr-load-mark-panel'], 1765000101)
    t.refs[panel[0]]['data']['m_Children'].insert(0, t.refs[panel[0]]['data']['m_Children'].pop())
    _label(t, dt, dr, mark, 1765000103, 'OUTLIER', ['olr-wordmark'])
    _label(t, dt, dr, mark, 1765000105, 'Match day', ['olr-wordmark-sub'])
    t.save()
    return 'backdrop, card, wordmark'


# ---------------------------------------------------------------- main menu

@patch(INTRO, 'Main menu: Outlier wordmark in the header')
def main_menu_mark(ctx):
    """The main menu's header (MainMenu, #fm-header) gets Outlier's wordmark after FM's logo and version. The menu's root
    (olr-menu) draws Outlier's backdrop, wash and sharp layer, over FM's 3D club room and manager (Nathan 13 Dec 20:59:
    "the background here should be the outlier skin"). FM's picture element (MainMenuBackground) is only tagged."""
    done = []
    g = ctx.other(GLOBAL); dt, dr = _dash(g)
    if dt is None: print('SKIP: main menu: label source missing'); return None
    t = ctx.tree('MainMenu')
    if t and not t.with_class('olr-menu-mark'):
        logos = t.named('logo_container'); root = t.named('intro-panel')
        if logos and len(root) == 1:
            t.add_class(root[0], 'olr-menu')
            _art(t, root[0], 1762000201)
            for i, lc in enumerate(logos):
                m = _ve(t, lc, ['olr-menu-mark'], 1762000001 + i * 10)
                _label(t, dt, dr, m, 1762000003 + i * 10, 'OUTLIER', ['olr-wordmark', 'olr-wordmark-menu'])
            t.save(); done.append('wordmark')
        else: print('SKIP: main menu header not found')
    t = ctx.tree('MainMenuBackground')
    if t and not t.with_class('olr-menu-picture'):
        img = [rid for rid, r in t.refs.items() if (r.get('data') or {}).get('m_FullTypeName') == 'SI.Bindable.SIImage']
        if len(img) == 1:
            t.add_class(img[0], 'olr-menu-picture'); t.save(); done.append('backdrop tag')
    return ', '.join(done) or None


@patch(INTRO, 'Main menu: video guides banner as an Outlier card')
def main_menu_banner(ctx):
    """FM's marketing banner (MarketingBannerTile_8x2: an animated lilac FM27 "Video Guides" picture) keeps its button and
    link; menus.uss fades the picture out and this adds Outlier's own heading and line over it. The labels ignore the
    mouse, so a click still reaches FM's button underneath."""
    t = ctx.tree('MarketingBannerTile_8x2')
    if not t or t.with_class('olr-banner'): print('SKIP: banner missing or already done'); return None
    box = t.named('container'); g = ctx.other(GLOBAL); dt, dr = _dash(g)
    if len(box) != 1 or dt is None: print('SKIP: banner layout changed'); return None
    t.add_class(box[0], 'olr-banner-box')
    m = _ve(t, box[0], ['olr-banner'], 1763000001)
    for rid in (_label(t, dt, dr, m, 1763000003, 'VIDEO GUIDES', ['olr-banner-title']),
                _label(t, dt, dr, m, 1763000005, "Learn FM27's systems with Sports Interactive's tutorials  ›", ['olr-banner-sub'])):
        t.sd(t.refs[rid])['data']['pickingMode'] = 1
    t.sd(t.refs[m])['data']['pickingMode'] = 1
    t.save()
    return 'heading and line over the banner'


@patch(INIT, 'Photosensitivity warning: Outlier card on the backdrop')
def photosensitivity_warning(ctx):
    """The start-up warning (PhotosensitivityWarning_SplashScreen): FM's picture (navy-to-purple wash, glowing floor lines)
    behind a bare text block. Tagged for menus.uss: picture tinted out, Outlier's backdrop behind, the text in an outlined
    slate card, plus the wordmark."""
    t = ctx.tree('PhotosensitivityWarning_SplashScreen')
    if not t or t.with_class('olr-warn'): print('SKIP: warning screen missing or already done'); return None
    parts = {n: t.named(n) for n in ('Background', 'Container', 'WarningMessage', 'WarningIcon')}
    if any(len(v) != 1 for v in parts.values()): print('SKIP: warning screen layout changed'); return None
    g = ctx.other(GLOBAL); dt, dr = _dash(g)
    if dt is None: print('SKIP: warning screen: label source missing'); return None
    for n, cls in (('Background', 'olr-warn'), ('Container', 'olr-warn-stage'), ('WarningMessage', 'olr-warn-card'),
                   ('WarningIcon', 'olr-warn-icon')):
        t.add_class(parts[n][0], cls)
    mark = _ve(t, parts['Container'][0], ['olr-load-mark'], 1764000001)
    _label(t, dt, dr, mark, 1764000003, 'OUTLIER', ['olr-wordmark'])
    _label(t, dt, dr, mark, 1764000005, 'Football Manager 27 · data skin', ['olr-wordmark-sub'])
    t.save()
    return 'tagged, wordmark added'


# Load Most Recent: the career card's lower half was empty once the crest watermark went (13 Dec 16:20). It gets two facts
# about the save, from the same save summary FM shows on its Loading Game panel: manager and FM's one-line
# dedication remark (time played is left out: FM binds it under a second name the remapper can't also map). The elements are FM's own (copied from LoadGameLoadingScreen) and read app.LastSaveSummary.
RECENT_FACTS = (('Manager', 'savegamesummary.GameSummaryLastMatchManager'),
                ('', 'savegamesummary.GameDedicationFactor'))


def _arg_bytes(x):
    """every visual-function argument byte list inside a record, joined (binding paths sit in those bytes)"""
    if isinstance(x, dict): return b''.join(_arg_bytes(v) for v in x.values())
    if isinstance(x, list):
        if x and all(isinstance(v, int) and 0 <= v < 256 for v in x): return bytes(x)
        return b''.join(_arg_bytes(v) for v in x)
    return x if isinstance(x, (bytes, bytearray)) else b''


@patch(INTRO, 'Main menu: career card shows manager and dedication')
def main_menu_recent_facts(ctx):
    t = ctx.tree('MainMenuLoadMostRecentTile_8x4')
    if not t or t.with_class('olr-recent-facts'): print('SKIP: career card missing or already done'); return None
    g = ctx.other(GLOBAL); dt, dr = _dash(g)
    if dt is None or 'LoadGameLoadingScreen' not in g: print('SKIP: career card: sources missing'); return None
    lg = Tree(g['LoadGameLoadingScreen'])
    def by_path(path):
        out = []
        for rid, r in lg.refs.items():
            d = (lg.sd(r) or {}).get('data', {})
            if (r.get('data') or {}).get('m_FullTypeName') != 'SI.Bindable.SIText': continue
            if path.encode() in _arg_bytes(lg.sd(r)): out.append(rid)
        return out
    src = {p: by_path(p) for _, p in RECENT_FACTS}
    rm = [rid for rid, r in lg.refs.items() if (r.get('data') or {}).get('m_FullTypeName') == 'SI.Bindable.BindingRemapper']
    box = t.named('save_container')
    if any(len(v) != 1 for v in src.values()) or len(rm) != 1 or len(box) != 1:
        print('SKIP: career card: parts not found', {k: len(v) for k, v in src.items()}, len(rm), len(box)); return None
    kids = lg.refs[rm[0]]['data']['m_Children']; lg.refs[rm[0]]['data']['m_Children'] = []   # the remapper alone, not FM's panel
    try: w = t.clone(lg, rm[0], box[0], 1765000001, classes=['olr-recent-facts'])
    finally: lg.refs[rm[0]]['data']['m_Children'] = kids
    t.sd(t.refs[w])['data']['Mappings'] = [{'m_serialisedType': 0, 'from': 'savegamesummary', 'to': {'m_path': 'app.LastSaveSummary'}, 'type': {'id': 0}}]
    t.refs[box[0]]['data']['m_Children'].append({'rid': w})
    for i, (lab, path) in enumerate(RECENT_FACTS):
        u = 1765000101 + i * 20
        cell = _ve(t, w, ['olr-recent-fact'], u)
        if lab: _label(t, dt, dr, cell, u + 2, lab, ['olr-recent-label'])
        v = t.clone(lg, src[path][0], cell, u + 4, classes=['olr-recent-value'] + (['olr-recent-remark'] if not lab else []))
        t.refs[cell]['data']['m_Children'].append({'rid': v})
    t.save()
    return 'manager, remark'


# Competition headers keep FM's competition colours (Nathan 14 Dec 08:20: a glance tells which competition a page or
# fixture is). The L07 slate patch was removed; don't slate or veil comp.* gradients.


# ---------------------------------------------------------------- club headers toned (Look, A1214-L09)
# Nathan 13 Dec 21:09 likes club-colour accents, just not overwhelming. The hover card banner, the player portal header
# and contract talks' club header are full club-colour gradients (SIGradient on TitlebarBackgroundColour): they keep it,
# toned down by a slate veil (.olr-hdr-tone, chrome.uss) put in as the gradient's FIRST child, absolutely placed, so the
# header's own content draws above it.
_TONED_HEADERS = ('report-player-banner-tooltip', 'PortalPlayerHeader', 'ContractNegotiationClubHeaderBlock')


_TONE_PATHS = (b'TitlebarBackgroundColour',)  # club and nation only; competition colours stay full
# the inbox's match/news story header (A1214-L13): club and nation gradients toned, competition left full
_TONED_HEADERS_GW = ('NewsStoryHeaderDynamicBackground',)


def _tone_headers(ctx, names, uid, paths=_TONE_PATHS):
    done = []
    for name in names:
        t = ctx.tree(name)
        if not t: print(f'SKIP: toned headers: {name} not found'); continue
        if t.with_class('olr-hdr-tone'): continue
        grads = [rid for rid, r in t.refs.items() if isinstance((t.sd(r) or {}).get('data', {}).get('BindGradientFunc'), dict)
                 and any(c in bytes(t.sd(r)['data']['BindGradientFunc']['m_inputs']['m_variable']['m_argumentBytes'] or []) for c in paths)]
        if not grads: print(f'SKIP: toned headers: no colour gradient in {name}'); continue
        donor = None
        try: t.plain_ve()
        except StopIteration:   # e.g. ClubSiteHeader holds no plain VisualElement to copy: borrow one from a sibling header
            for other in names:
                d = ctx.tree(other) if other != name else None
                try: donor = d and (d.plain_ve(), d); break
                except StopIteration: continue
            if not donor: print(f'SKIP: toned headers: no element to copy for {name}'); continue
            src, d = donor; t.plain_ve = lambda: src
        for k, g in enumerate(grads):
            veil, _ = t.add_ve(g, ['olr-hdr-tone'], 'OlrHeaderTone', uid + 10 * k, sd_template=donor and donor[1].sd(donor[0]))
            t.refs[g]['data'].setdefault('m_Children', []).insert(0, {'rid': veil})
        t.save(); done.append(f'{name} {len(grads)}')
    return ', '.join(done) or None


@patch(GLOBAL, 'Club headers: club-colour gradient kept, toned down by a slate veil')
def club_headers_toned(ctx):
    return _tone_headers(ctx, _TONED_HEADERS, 1760000001)


@patch(GAMEWORLD, 'Inbox story headers: club / nation colour kept, toned down by a slate veil (competition colour full)')
def story_headers_toned(ctx):
    return _tone_headers(ctx, _TONED_HEADERS_GW, 1760000101)


# Report and site headers (A1215-L29). 13 Dec 21:50 they became a fixed slate gradient (patches.report_headers_slate) so
# Roda's yellow band went. Nathan 15 Dec 22:40: "I didn't want ALL club colours gone; particularly on the club page. All
# club-specific highlighting should stay, just be muted. Like they are when the player is hovered." So FM's club / nation
# gradient stays and gets the hover banner's veil. Competition headers are not in the list (full colour, 14 Dec 08:20).
REPORT_HEADERS = ('PlayerReportHeader', 'NonPlayerReportHeader', 'NonPlayerReportHeaderBlock_8x1', 'PlayerReportOverviewSummaryBlock_8x1',
                  'TeamReportHeader', 'ClubSiteHeader', 'NationSiteHeader', 'NationalTeamSiteHeader', 'ScoutingReportPlayerInfoBlock_Nx1',
                  'ClubInfoReportBlock', 'NationInfoReportBlock', 'SeasonPreview_ClubHeaderBlock',
                  'NewsHomeSiteHeader', 'NewsClubSiteHeader', 'NewsForYouSiteHeader', 'NewsAroundTheWorldSiteHeader',
                  'NewsNationSiteHeader', 'NewsTransfersHubSiteHeader')


@patch(GAMEWORLD, 'Report and site headers: club / nation colour kept, muted by the hover banner veil')
def report_headers_toned(ctx):
    # A1215-L31: the team report header (the Data Hub's top) tints with the club's SECOND colour (Roda: black, so nothing
    # showed, Nathan 22:59); it takes the title-bar colour like every other header and the hover banner
    o = ctx.objs.get('TeamReportHeader')
    if o:
        tt = o.read_typetree(); n = 0
        old, new = b'\x01!Team.Teamcontainer.SecondaryColor', b'\x01+Team.Teamcontainer.TitlebarBackgroundColour'
        for r in tt['references']['RefIds']:
            f = (r.get('data') or {}).get('BindGradientFunc')
            b = bytes(f['m_inputs']['m_variable']['m_argumentBytes'] or []) if isinstance(f, dict) else b''
            if b.count(old) == 1 and b[0] == 2:    # 2 args; arg 1 = int32 record size, then type name, then the path
                import struct
                nb = bytearray(b.replace(old, new)); size = struct.unpack_from('<i', nb, 1)[0]
                struct.pack_into('<i', nb, 1, size + len(new) - len(old))
                f['m_inputs']['m_variable']['m_argumentBytes'] = list(nb); n += 1
        if n == 1: o.save_typetree(tt)
        else: print('SKIP: team report header colour binding not found once', n)
    return _tone_headers(ctx, REPORT_HEADERS, 1760000201, (b'TitlebarBackgroundColour', b'SecondaryColor'))


# Club screens (A1215-L31, Nathan 22:59: "Club colours should be back when on club pages"). Club > Overview and the other
# ClubScreen pages have no header: FM's club colour was the club picture behind them, which Outlier's backdrop covers.
# A band of FM's club-colour gradient (ClubSiteHeader's, bound to club.TitlebarBackgroundColour, left to right as on the
# hover banner) goes over the backdrop, under the content, fading out downwards (child .olr-bd = the backdrop's wash).
@patch(GAMEWORLD, 'Club screens: muted club-colour band at the top, over the backdrop')
def club_screen_band(ctx):
    t, src = ctx.tree('ClubScreen'), ctx.tree('ClubSiteHeader')
    if not t or not src or t.with_class('olr-club-band'): print('SKIP: club band: templates not found'); return None
    g = [r for r in src.refs.values() if b'club.TitlebarBackgroundColour' in bytes(((src.sd(r) or {}).get('data', {}).get('BindGradientFunc') or {}).get('m_inputs', {}).get('m_variable', {}).get('m_argumentBytes') or [])]
    frame = t.named('Card-frame')
    if len(g) != 1 or len(frame) != 1: print('SKIP: club band: gradient or frame not found once'); return None
    kids = t.refs[frame[0]]['data']['m_Children']
    at = [i for i, k in enumerate(kids) if 'olr-bd' in (t.refs[k['rid']]['data'].get('m_Classes') or [])]
    if len(at) != 1: print('SKIP: club band: backdrop not found'); return None
    sd = copy.deepcopy(src.sd(g[0])); d = sd['data']
    d['GradientDirection'] = 10; d['pickingMode'] = 1; d['pickingMode_UxmlAttributeFlags'] = 1
    band, _ = t.add_ve(frame[0], ['olr-club-band'], 'OlrClubBand', 1760000301, type_name=g[0]['data']['m_FullTypeName'], sd_template=sd)
    fade, _ = t.add_ve(band, ['olr-bd'], 'OlrClubBandFade', 1760000311)
    t.refs[band]['data']['m_Children'].append({'rid': fade})
    kids.insert(at[0] + 1, {'rid': band})
    t.save(); return 'band under the club screen content'


# ---------------------------------------------------------------- hover card block titles in capitals (Look, A1215-L28)
# Nathan 15 Dec 22:40: "Make all of the headings upper-case? ie Happiness." The tile titles (FORM, CONTRACT) are FM's
# SIText with TextCase 1 (upper); the three block titles (Coach Report / Scout Report, Positional Ability, Happiness) are
# TextCase 0. USS can't change case, so the property is set here. cards.uss gives them the tile titles' 14 px.
_UPPER_TITLES = {'CoachScoutReportTooltipBlock': ('CoachTitle', 'ScoutTitle'),
                 'PlayerHappinessTooltipBlock': ('title-text',), 'PlayerPositionalAbilityTooltipBlock': ('title-text',)}


@patch(GAMEWORLD, 'Hover card: block titles in capitals like the tile titles')
def hover_titles_upper(ctx):
    done = []
    for name, ids in _UPPER_TITLES.items():
        t = ctx.tree(name)
        if not t: print(f'SKIP: hover titles: {name} not found'); continue
        n = 0
        for el in ids:
            hits = [r for r in t.named(el) if 'SIText' in (t.refs[r]['data'].get('m_FullTypeName') or '')]
            if len(hits) != 1: print(f'SKIP: hover titles: {name} #{el} found {len(hits)}'); continue
            sd = t.sd(t.refs[hits[0]])['data']
            if 'TextCase' not in sd: print(f'SKIP: hover titles: {name} #{el} has no TextCase'); continue
            sd['TextCase'] = 1; sd['TextCase_UxmlAttributeFlags'] = 1; n += 1
        if n: t.save(); done.append(f'{name} {n}')
    return ', '.join(done) or None


# ---------------------------------------------------------------- hover card attribute columns boxed (Look, A1215-L32)
# Nathan 15 Dec 22:59: "box off the attributes properly". FM's hover attribute block (PlayerAttributesTooltipBlock) is one
# panel: Technical + Set Pieces | Mental | Physical (+ Goalkeeping) columns (outfielder and goalkeeper versions) and the
# Info column (#RightBlock). Each column gets olr-attr-col; cards.uss boxes it as an inset panel.
@patch(GAMEWORLD, 'Hover card: attribute columns and the Info column boxed')
def hover_attr_columns(ctx):
    t = ctx.tree('PlayerAttributesTooltipBlock')
    if not t or t.with_class('olr-attr-col'): print('SKIP: hover attribute columns: template not found'); return None
    cols = [k for side in ('Outfielder', 'Goalkeeper') for r in t.named(side)
            if (t.refs[r]['data'].get('m_FullTypeName') or '').endswith('.VisualElement') and 'row-direction-normal' in (t.refs[r]['data'].get('m_Classes') or [])
            for k in t.children(r)]
    info = t.named('RightBlock')
    if len(cols) != 6 or len(info) != 1: print('SKIP: hover attribute columns: not the layout this was written for', len(cols), len(info)); return None
    for k in cols + info: t.add_class(k, 'olr-attr-col')
    t.save(); return '%d columns + Info' % len(cols)
