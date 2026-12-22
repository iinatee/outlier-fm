"""The start menu and the new-game screens as plain lists (Nathan 22 Dec 18:58: "improving the start menu and game set up
menus"; 19:09 he chose the drawing with the Outlier background, screens/start-menus/v1). Imported at the end of patches.py;
styles in skin/outlier/styles/startmenus.uss.

FM's own tiles, buttons and lists stay, with their clicks, bindings and translations: the patches give them other places
and sizes, tag them for the styles and add a few fixed words. Nothing here reads or writes game data, and nothing runs
while FM is open.
"""
import copy

from engine import patch, drop_records, subtree, Tree, GAMEWORLD, GLOBAL, INTRO, TILE_LAYOUTS, retarget
from menus import _ve, _label, _dash, _arg_bytes, _art, _tag


def kind(t, rid):
    return ((t.refs[rid].get('data') or {}).get('m_FullTypeName') or 'TemplateContainer').rsplit('.', 1)[-1]


def one(t, name, what=None):
    """the only element of that name (and kind); None when there is none or more than one"""
    hits = [r for r in t.named(name) if what is None or kind(t, r) == what]
    return hits[0] if len(hits) == 1 else None


def props(t, rid): return t.sd(t.refs[rid])['data']


def loose(t, rid, *classes):
    """drops the values FM wrote into the element itself (they beat every style sheet) and tags it instead"""
    t.refs[rid]['data']['m_RuleIndex'] = -1
    _tag(t, rid, *classes)


def move(t, rid, parent, at=None):
    """puts an element, with all it holds, under another parent"""
    old = t.refs[rid]['data']['m_Parent']['rid']
    t.refs[old]['data']['m_Children'] = [k for k in t.refs[old]['data']['m_Children'] if k['rid'] != rid]
    t.refs[rid]['data']['m_Parent'] = {'rid': parent}
    kids = t.refs[parent]['data']['m_Children']
    kids.insert(len(kids) if at is None else at, {'rid': rid})


def drop(t, *rids):
    """takes elements out, with all they hold"""
    for rid in rids:
        gone = subtree(t, rid); up = t.refs[rid]['data']['m_Parent']['rid']
        t.refs[up]['data']['m_Children'] = [k for k in t.refs[up]['data']['m_Children'] if k['rid'] != rid]
        if not drop_records(t, gone): raise ValueError('element %s is still used' % rid)


def restyle(t, rid, fms, own):
    """own class in place of one of FM's: the look comes from our sheet alone, so it needs no rule to beat FM's"""
    c = t.refs[rid]['data']['m_Classes']; t.refs[rid]['data']['m_Classes'] = [own if x == fms else x for x in c]


def through(t, *rids):
    """lets the mouse through, so a click on added words still reaches FM's button around them"""
    for r in rids: p = props(t, r); p['pickingMode'] = 1; p['pickingMode_UxmlAttributeFlags'] = 1


# ---------------------------------------------------------------- the start menu's list
# One tile a row, 12 columns wide: the last career over three rows of cells, then one row for each choice. FM's page is 8
# columns in a box of 640 (its values, in MainMenu and MainMenuGridTemplate), so the box grows with the columns and the
# cells keep their size. menus.uss draws the rows closer together than the cells are.
MENU_COLUMNS = 12
MENU_WIDTH = 968                         # 12 cells of 82 less one gap, as FM's 640 is 8 less one
CAREER = ('LoadMostRecentSave', 3)       # tile, cells high
ROWS = ('MainMenuStartNewCareer', 'MainMenuLoadGame', 'MainMenuOnline', 'MainMenuStartNewCareerShuffleDraft',
        'MainMenuStartNewCareerNationalTeam')
LAST = ('MainMenuManagerProfiles', 'MarketingBanner', 'MainMenuStore')      # after them
SIZE_FROM = {'LoadMostRecentSave': (8, 4), 'MarketingBanner': (8, 2), 'MainMenuStore': (4, 2)}      # else 4 x 2
MENUS = tuple(f'MainMenu{a}Composition-{size}{im}' for a in ('HasSave', 'NewGame') for size in ('Large', 'Standard', 'Small')
              for im in ('', '-IM')) + tuple(f'MainMenu{a}OfflineCompositionWithWallet-{size}{im}' for a in ('HasSave', 'NewGame')
              for size in ('Large', 'Standard', 'Small') for im in ('', '-IM'))


def menu_plan(tiles):
    """[(tile, x, y, w, h)] for the tiles a start menu has; None when it has one this was not written for"""
    known = (CAREER[0],) + ROWS + LAST
    if any(t not in known for t in tiles): return None
    out = [(CAREER[0], 0, 0, MENU_COLUMNS, CAREER[1])] if CAREER[0] in tiles else []; y = CAREER[1] if out else 0
    for i, t in enumerate(t for t in ROWS + LAST if t in tiles): out.append((t, 0, y + i, MENU_COLUMNS, 1))     # no empty row: FM closes them
    return out


def place(o, by_id, name, planner, size_from):
    """gives a grid's tiles the planned places; a size FM has no template for uses the template of size_from(tile)"""
    tt = o.read_typetree(); by = {g['m_elementID']: g for g in tt['m_gridComponents']}
    plan = planner(list(by))
    if not plan: print('SKIP: %s has other tiles' % name); return False
    out = []
    for eid, x, y, w, h in plan:
        g = by[eid]; ds = [by_id.get(d['m_PathID']) for d in g['m_configDescriptions']]
        if len(ds) != 1 or ds[0] is None: break
        dt = ds[0].read_typetree(); cfgs = dt['<Configurations>k__BackingField']; size = {'x': w, 'y': h}
        have = [c for c in cfgs if c['Size'] == size]
        if not have:
            fw, fh = size_from(eid); src = [c for c in cfgs if c['Size'] == {'x': fw, 'y': fh}]
            if len(src) != 1: break
            c = copy.deepcopy(src[0]); c['Size'] = size; cfgs.append(c); ds[0].save_typetree(dt); have = [c]
        g.update({'m_gridElementConfigs': [copy.deepcopy(have[0])], 'm_location': {'x': x, 'y': y, 'width': w, 'height': h},
                  'm_minSize': dict(size), 'm_maxSize': dict(size)})      # min = max: FM adds no spare cells to it
        out.append(g)
    if len(out) != len(plan): print('SKIP: %s: a tile lacks its size' % name); return False
    tt['m_gridComponents'] = out; o.save_typetree(tt)
    return True


@patch(TILE_LAYOUTS, 'Start menu: the last career, then one row for each choice')
def start_menu_layout(ctx):
    by_id = {o.path_id: o for o in ctx.objs.values()}; done = 0
    for name in MENUS:
        o = ctx.objs.get(name)
        if not o: print('SKIP: start menu: %s missing' % name); continue
        done += place(o, by_id, name, menu_plan, lambda t: SIZE_FROM.get(t, (4, 2)))
    return '%d layouts' % done if done else None


# tile template -> the tile template inside it (tile-wide-4x2's title is upper case; the rows use FM's words as written)
ROW_TILES = ('MainMenuStartNewCareerTile_4x2', 'MainMenuLoadGameTile_4x2', 'MainMenuOnlineTile_4x2',
             'MainMenuStartNewCareerShuffleDraftTile_4x2', 'MainMenuStartNewNationalTeamTile_4x2', 'MainMenuManagerProfiles_4x2',
             'MainMenuStoreTile_4x2')


def as_written(t):
    """tile titles in this template keep the case they are written in (FM's small tiles set them in capitals)"""
    n = 0
    for r in t.refs.values():
        for o in (r.get('data') or {}).get('m_SerializedDataOverride') or []:
            d = (t.refs.get(o['m_SerializedData']['rid']) or {}).get('data') or {}
            if 'TextCase' in d and 'TextBinding' in d: d['TextCase'] = 0; d['TextCase_UxmlAttributeFlags'] = 1; n += 1
    return n


def plain_row(t, row):
    """the draft's and the national team's own pictures, and the "Quick Start" words under their descriptions, go; so do the
    classes that bring a picture or a width (the row is the button)"""
    back = one(t, 'Background')
    if back is not None:
        tile = [r for r in t.refs if (t.refs[r].get('data') or {}).get('m_TemplateAlias') and back in _above(t, r)] if back in t.children(row) else []
        if len(tile) == 1: move(t, tile[0], row, 0); drop(t, back)
    drop(t, *t.with_class('shuffle-draft-logo'), *(t.refs[r]['data']['m_Parent']['rid'] for r in t.with_class('buttons-button-tertiary-default')))
    for r in t.refs.values():
        c = (r.get('data') or {}).get('m_Classes')
        if c: r['data']['m_Classes'] = [x for x in c if x not in ('startnewcareer_custom_bg_tile', 'shuffle-draft-player-tile-background', 'start-screen-shuffle-draft-content')]


@patch(INTRO, 'Start menu: tiles as rows of a list')
def start_menu_rows(ctx):
    done = 0
    for name in ROW_TILES:
        t = ctx.tree(name)
        if not t: print('SKIP: start menu rows: %s missing' % name); continue
        root = [r for r in t.refs if kind(t, r) == 'UXML']
        first = [k for k in t.children(root[0]) if kind(t, k) == 'BindingExpect'] if len(root) == 1 else []
        if len(first) != 1: print('SKIP: start menu rows: %s has another shape' % name); continue
        row = first[0]; plain_row(t, row); t.add_class(row, 'olr-row'); as_written(t)
        for r in [r for r in t.refs if kind(t, r) == 'SIText']: t.refs[r]['data']['m_Classes'] = ['olr-row-line']      # what the row does
        t.save(); done += 1
    t = ctx.tree('MarketingBannerTile_8x2'); g = ctx.other(GLOBAL); dt, dr = _dash(g)
    box = t and one(t, 'container')
    if box and dt:
        t.add_class(box, 'olr-row-small'); drop(t, *t.named('banner'), *t.named('SimpleBanner'))        # FM's film strip goes; its link stays
        t.refs[one(t, 'ClickableBannerButton')]['data']['m_Classes'] = ['olr-row-link']; t.add_class(t.children(box)[0], 'olr-row-fill')
        lab = _label(t, dt, dr, box, 1763000003, 'Video Guides', ['olr-row-name']); through(t, lab)       # over the button
        t.save(); done += 1
    else: print('SKIP: start menu rows: video guides banner has another shape')
    return '%d rows' % done if done else None


@patch(INTRO, 'Start menu: the last career as one band')
def start_menu_career(ctx):
    """Crest, club, then game date, manager and last save on one line, and a Continue button (FM's whole tile is the
    button; this one is its picture). The manager comes from the save summary FM shows while a career loads."""
    t = ctx.tree('MainMenuLoadMostRecentTile_8x4')
    if not t or t.with_class('olr-career'): print('SKIP: career band: tile missing or already done'); return None
    g = ctx.other(GLOBAL); dt, dr = _dash(g)
    if dt is None or 'LoadGameLoadingScreen' not in g: print('SKIP: career band: sources missing'); return None
    lg = Tree(g['LoadGameLoadingScreen'])
    man = [r for r in lg.refs if kind(lg, r) == 'SIText' and b'savegamesummary.GameSummaryLastMatchManager' in _arg_bytes(lg.sd(lg.refs[r]))]
    rem = [r for r in lg.refs if kind(lg, r) == 'BindingRemapper']
    root = one(t, 'BindingExpect_MainMenuLoadMostRecentTile_8x4')
    club, save, date, day = one(t, 'club_container'), one(t, 'save_container'), one(t, 'game_date_label'), one(t, 'last_saved_data')
    if len(man) != 1 or len(rem) != 1 or None in (root, club, save, date, day):
        print('SKIP: career band: parts not found', len(man), len(rem), root, club, save, date, day); return None
    up = lambda r: t.refs[r]['data']['m_Parent']['rid']
    t.add_class(root, 'olr-career')
    facts = up(up(date)); t.add_class(facts, 'olr-career-facts')
    # classes of their own: a rule that ends in FM's text class is looked at by every text in the game
    for r in (up(one(t, 'game_date_data')), up(day)): t.refs[r]['data']['m_Classes'] = ['olr-career-gap']
    t.refs[one(t, 'game_date_data')]['data']['m_Classes'] = ['olr-career-fact']
    for r in (one(t, 'last_saved_label'), day): t.refs[r]['data']['m_Classes'] = ['olr-career-fact', 'olr-career-soft']
    # one box in place of the tile's: its fill, frame, title, file name and the words "Game date" go
    drop(t, *(r for r in t.with_class('startscreen-load-most-recent-opacity') if kind(t, r) == 'SIImage'), *t.named('Border_TIle'),
         *t.with_class('tile-title-frame'), date, *(k for k in t.children(save) if kind(t, k) == 'SIVisible'))
    restyle(t, one(t, 'layout-tile-interaction-button'), 'layout-tile-interaction-button', 'olr-career-button')
    restyle(t, one(t, 'layout-tile-base-container'), 'layout-tile-base-container', 'olr-career-box')
    restyle(t, one(t, 'states-templates-tile-content'), 'states-templates-tile-content', 'olr-career-content')
    for n in ('Club', 'Nation'): restyle(t, one(t, n), 'game-concepts-size-hero', 'olr-career-crest')
    restyle(t, one(t, 'unemplyedImage'), 'game-concepts-manager_large', 'olr-career-crest')
    for r in (root, one(t, 'tile-wide-8x4')): t.refs[r]['data']['m_Classes'].remove('overflow-hidden')
    # beside the crest: the name, the facts, the button
    text = _ve(t, club, ['olr-career-text'], 1765000001); through(t, text)
    move(t, one(t, 'club_name_data'), text); move(t, save, text)
    kids = lg.refs[rem[0]]['data']['m_Children']; lg.refs[rem[0]]['data']['m_Children'] = []        # the remapper alone
    try: who = t.clone(lg, rem[0], facts, 1765000011, classes=['olr-career-gap'])
    finally: lg.refs[rem[0]]['data']['m_Children'] = kids
    props(t, who)['Mappings'] = [{'m_serialisedType': 0, 'from': 'savegamesummary', 'to': {'m_path': 'app.LastSaveSummary'}, 'type': {'id': 0}}]
    t.refs[who]['data']['m_Children'].append({'rid': t.clone(lg, man[0], who, 1765000021, classes=['olr-career-fact', 'olr-career-soft'])})
    t.refs[facts]['data']['m_Children'].insert(1, {'rid': who})
    go = _ve(t, text, ['olr-primary'], 1765000031)
    lab = _label(t, dt, dr, go, 1765000033, 'Continue', ['olr-primary-text']); arrow = _ve(t, go, ['ui-concepts-chevron-right_small'], 1765000035)
    through(t, who, go, lab, arrow)
    t.save()
    return 'crest, one line of facts, Continue'


@patch(INTRO, 'Start menu: quiet links, wider list')
def start_menu_frame(ctx):
    """MainMenu: the wordmark over FM's version number at the left, FM's buttons as plain links at the right, the manager
    button at the end of the list. FM's fixed 640 (see MENU_COLUMNS) goes from the boxes round the list."""
    t, g = ctx.tree('MainMenu'), ctx.tree('MainMenuGridTemplate')
    if not t or not g: print('SKIP: start menu frame: templates missing'); return None
    dt, dr = _dash(ctx.other(GLOBAL)); done = []
    head, links, who = one(t, 'fm-header'), None, one(t, 'manager-button-container')
    logo = [r for r in t.named('FM27LogoVisible') if head in _above(t, r)]
    links = [r for r in t.named('button_container') if head in _above(t, r)]
    boxes = t.named('last-save-switch'); content = one(g, 'Content')
    if dt is None or None in (head, who, content) or len(logo) != 1 or len(links) != 1 or len(boxes) != 2:
        print('SKIP: start menu frame: parts not found'); return None
    t.add_class(head, 'olr-top'); t.add_class(links[0], 'olr-links'); restyle(t, who, 'edit-manager-button-position', 'olr-menu-who'); t.add_class(who, 'olr-row-small')
    drop(t, *(r for r in t.named('FM27Logo') if logo[0] in _above(t, r)))
    for r in t.named('Version'):
        if logo[0] in _above(t, r): t.refs[r]['data']['m_Classes'] = ['olr-top-game']
    game = _label(t, dt, dr, logo[0], 1762000101, 'Football Manager 27  ·', ['olr-top-game'])
    t.refs[logo[0]]['data']['m_Children'].insert(0, t.refs[logo[0]]['data']['m_Children'].pop())
    for i, b in enumerate(boxes): loose(t, b, 'olr-list-box'); done.append(start_menu_states(ctx, t, b, dt, dr, 1762000201 + 40 * i))
    if not all(done): return None
    loose(g, content, 'olr-list'); t.save(); g.save()
    return 'links, version line, list %d wide' % MENU_WIDTH


def start_menu_states(ctx, t, box, dt, dr, uid):
    """FM shows one of the box's two children: the list with a last career, or the list without one. Each goes in a holder
    of its own: with the club's colour behind it from the left edge of the screen, or with a heading where the career would be."""
    kids = t.children(box); gw = ctx.other(GAMEWORLD)
    if len(kids) != 2 or 'ClubSiteHeader' not in gw: print('SKIP: start menu frame: two lists expected'); return False
    head = Tree(gw['ClubSiteHeader'])
    wash = [r for r in head.refs if head.sd(head.refs[r]) and b'club.TitlebarBackgroundColour' in _arg_bytes(props(head, r).get('BindGradientFunc'))]
    if len(wash) != 1: print('SKIP: start menu frame: gradient not found'); return False
    sd = copy.deepcopy(head.sd(head.refs[wash[0]])); f = sd['data']['BindGradientFunc']['m_inputs']['m_variable']
    f['m_argumentBytes'] = list(retarget(bytes(f['m_argumentBytes']), 'app.LastSaveSummary.TitlebarBackgroundColour'))
    sd['data'].update({'GradientDirection': 10, 'GradientDirection_UxmlAttributeFlags': 1})
    for i, k in enumerate(kids):
        hold = _ve(t, box, ['olr-list-hold'] + (['olr-list-new'] if i else []), uid + 8 * i); through(t, hold)
        if i: through(t, _label(t, dt, dr, hold, uid + 10, 'Start a career', ['olr-page-title']))
        else:
            w, _ = t.add_ve(hold, ['olr-career-wash'], 'OlrCareerWash', uid + 2, type_name=head.refs[wash[0]]['data']['m_FullTypeName'], sd_template=sd)
            t.refs[hold]['data']['m_Children'].append({'rid': w}); through(t, w)
        move(t, k, hold)
    first = _above(t, box)[0]; rest = [k for k in t.children(first) if k != box]       # and the list on FM's very first start
    if len(rest) != 1: print('SKIP: start menu frame: first start has another shape'); return False
    hold = _ve(t, first, ['olr-list-hold', 'olr-list-new'], uid + 16); through(t, hold, _label(t, dt, dr, hold, uid + 18, 'Start a career', ['olr-page-title']))
    move(t, rest[0], hold)
    return True


def _above(t, rid):
    out = []
    while rid in t.refs and 'm_Parent' in (t.refs[rid].get('data') or {}): rid = t.refs[rid]['data']['m_Parent']['rid']; out.append(rid)
    return out


# ---------------------------------------------------------------- Start your journey
# The same list with taller rows, two cells each and never more than four of them in a column: FM's page is nine cells high,
# and it can offer five. FM shows one of two grids: with your own manager's tile or without.
JOURNEY_ROWS = ('CreateManager', 'QuickStart', 'AdvancedStart', 'MainMenuStartNewCareerShuffleDraft', 'MainMenuStartNewCareerFIFAWorldCup')
JOURNEYS = tuple(f'GameCreationStartJourneyScreenGridComposition-{m}{w}{size}' for m in ('', 'NoManager-') for w in ('', 'NoWorldCup-', 'NoWorldCup-NoFantasyDraft-')
                 for size in ('Large', 'Standard', 'Small'))
JOURNEY_TILES = ((GLOBAL, 'QuickStartTile_4x4'), (GLOBAL, 'AdvanceSetupTile_4x4'), (GLOBAL, 'CreateManagerTile_4x4'),
                 (INTRO, 'MainMenuStartNewCareerShuffleDraftTile_4x4'), (INTRO, 'MainMenuStartNewCareerFIFAWorldCupTile_4x4'))


JOURNEY_COLUMNS = {'21:9': MENU_COLUMNS, '16:9': 10}          # two columns of these have to fit the page


def journey_plan(tiles, columns=MENU_COLUMNS):
    """[(tile, x, y, w, h)]: one row each; a fifth and later choice starts a second column. None for a tile not known here"""
    if any(t not in JOURNEY_ROWS for t in tiles): return None
    order = [t for t in JOURNEY_ROWS if t in tiles]
    return [(t, columns * (i // 4), 2 * (i % 4), columns, 2) for i, t in enumerate(order)]


@patch(TILE_LAYOUTS, 'Start your journey: one row for each way to start')
def journey_layout(ctx):
    by_id = {o.path_id: o for o in ctx.objs.values()}; done = 0
    for name in JOURNEYS:
        if name in ctx.objs: done += place(ctx.objs[name], by_id, name, lambda tiles: journey_plan(tiles, JOURNEY_COLUMNS[ctx.aspect]), lambda t: (4, 4))
    return '%d layouts' % done if done else None


def _journey_rows(ctx, bundle):
    done = 0
    for b, name in JOURNEY_TILES:
        if b != bundle: continue
        t = ctx.tree(name); root = t and t.children([r for r in t.refs if kind(t, r) == 'UXML'][0])
        tile = root and [r for r in t.refs if (t.refs[r].get('data') or {}).get('m_TemplateAlias') in ('tile-square-4x4', 'tile-wide-4x2')]
        if not tile or len(tile) != 1: print('SKIP: start your journey: %s has another shape' % name); continue
        box = tile[0]
        while kind(t, t.refs[box]['data']['m_Parent']['rid']) == 'VisualElement': box = t.refs[box]['data']['m_Parent']['rid']
        if box != tile[0]:                      # FM's picture and footer behind the tile
            home = t.refs[box]['data']['m_Parent']['rid']; move(t, tile[0], home, 0); drop(t, box)
        for k in root[1:]: drop(t, k)
        drop(t, *(r for r in list(t.refs) if (t.refs[r].get('data') or {}).get('m_TemplateAlias') == 'new-badge'), *t.with_class('shuffle-draft-logo'),
             *t.with_class('start-screen-shuffle-draft-gradient'))
        for r in t.refs.values():
            c = (r.get('data') or {}).get('m_Classes')
            if c: r['data']['m_Classes'] = [x for x in c if x not in ('startnewcareer_custom_bg_tile', 'shuffle-draft-player-tile-background', 'padding-bottom-global-padding-huge')]
        drop(t, *t.named('Description'))        # it says the title again
        lines = [r for r in t.refs if kind(t, r) == 'SIText']
        for i, r in enumerate(lines): t.refs[r]['data']['m_Classes'] = ['olr-row-lead' if i == 0 else 'olr-row-more']
        t.add_class(root[0], 'olr-row'); t.add_class(root[0], 'olr-row-tall'); as_written(t); t.save(); done += 1
    return '%d rows' % done if done else None


@patch(INTRO, 'Start your journey: draft and World Cup as rows')
def journey_rows_intro(ctx): return _journey_rows(ctx, INTRO)


@patch(GLOBAL, 'Start your journey: ways to start as rows')
def journey_rows_global(ctx): return _journey_rows(ctx, GLOBAL)


@patch(GLOBAL, 'Start your journey: backdrop, wordmark, heading')
def journey_frame(ctx):
    t = ctx.tree('GameCreationStartJourneyScreen'); dt, dr = _dash(ctx.objs)
    if not t or dt is None: print('SKIP: start your journey: templates missing'); return None
    root = [r for r in t.refs if kind(t, r) == 'BindingRoot']; head, top, foot = one(t, 'Header'), one(t, 'Top'), one(t, 'Bottom')
    title = [r for r in t.refs if kind(t, r) == 'SIText' and head in _above(t, r)]; grids = t.named('NoCreateManagerTile') + t.named('HasCreateManagerTile')
    if len(root) != 1 or None in (head, top, foot) or len(title) != 1 or len(grids) != 2: print('SKIP: start your journey: parts not found'); return None
    t.add_class(root[0], 'olr-menu'); through(t, _art(t, root[0], 1766000001))
    t.refs[title[0]]['data']['m_Classes'] = ['olr-page-title']; t.add_class(top, 'olr-journey-top'); t.add_class(foot, 'olr-journey-foot')
    mark = _label(t, dt, dr, head, 1766000101, 'OUTLIER', ['olr-wordmark', 'olr-wordmark-menu'])
    sub = _label(t, dt, dr, head, 1766000103, 'Football Manager 27', ['olr-top-game']); through(t, mark, sub)
    for g, c in zip(grids, ('olr-journey', 'olr-journey')): t.refs[g]['data']['m_Classes'] = [c]
    t.save()
    return 'backdrop, wordmark, heading'


# ---------------------------------------------------------------- Choose your team
def _path_of(t, rid, key='TextBinding'):
    b = props(t, rid).get(key) or {}
    return ((b.get('m_direct') or {}).get('Path') or {}).get('m_path', '')


def _path(t, rid, path, key='TextBinding'):
    """binds straight to a value of the game's"""
    p = props(t, rid); p[key]['m_kind'] = p[key].get('m_kind', 0); p[key]['m_direct']['Path']['m_path'] = path; p[key + '_UxmlAttributeFlags'] = 1


# what FM knows about a club before a game is made: FM's own words, asked for as its Advanced Setup page asks
CLUB_FACTS = (('Founded', 'club.YearFounded'), ('Based', 'club.MainTeam.Stadium.City.Name'), ('Stadium', 'club.MainTeam.Stadium.name'),
              ('Status', 'club.ProfessionalStatus'), ('Reputation', 'Club.ReputationScope.DisplayString'), ('Finances', 'club.FinancialStatus.DisplayValue'),
              ('Training Facilities', 'club.TrainingFacilityRating.Description'), ('Youth Facilities', 'club.YouthFacilityRating.Description'))
CLUB_AIMS = (('Board Culture:', 'Club.BoardCulture'), ('Supporter Culture:', 'Club.SupporterCulture'))


def club_facts(ctx, t, parent, uid):
    """a panel with the chosen club: crest, name and prediction on its colour, then one line a fact"""
    from negotiation import _map, CLUB_TYPE
    src = [ctx.tree(n) for n in ('GameCreationAdvancedSetupTeamInfoBlock', 'TeamInfoDetailsBlock')]
    if not all(src): raise ValueError('club facts missing')
    words, paths = {}, {}
    for st in src:
        for r in st.refs:
            if kind(st, r) == 'SIText': words.setdefault((props(st, r).get('DebugDisplay') or '').strip(), (st, r)); paths.setdefault(_path_of(st, r), (st, r))
    cc = ctx.tree('ClubContent'); seen = one(cc, 'IsSelectedClub'); kids = cc.refs[seen]['data']['m_Children']; cc.refs[seen]['data']['m_Children'] = []
    show = t.clone(cc, seen, parent, uid, classes=['olr-club-facts', 'olr-panel']); t.refs[parent]['data']['m_Children'].append({'rid': show})
    remap = [r for r in t.refs if kind(t, r) == 'BindingRemapper'][0]; kids = t.refs[remap]['data']['m_Children']; t.refs[remap]['data']['m_Children'] = []
    try: club = t.clone(t, remap, show, uid + 2, classes=['olr-club-facts-in'])
    finally: t.refs[remap]['data']['m_Children'] = kids
    t.refs[show]['data']['m_Children'].append({'rid': club})
    _map(t, club, 'club', 'setupgame.SelectedClub', CLUB_TYPE)

    def put(src_, home, cls, u):
        r = t.clone(src_[0], src_[1], home, u, classes=[cls]); t.refs[home]['data']['m_Children'].append({'rid': r}); return r
    head = _ve(t, club, ['olr-panel-head', 'olr-club-head'], uid + 10)
    wash = one(src[0], 'Header'); kids = src[0].refs[wash]['data']['m_Children']; src[0].refs[wash]['data']['m_Children'] = []
    put((src[0], wash), head, 'olr-wash', uid + 12); src[0].refs[wash]['data']['m_Children'] = kids
    sel = ctx.tree('ClubSelectionButton'); crest = put((sel, one(sel, 'ClubImage')), head, 'olr-club-crest', uid + 14); loose(t, crest)
    names = _ve(t, head, ['olr-club-names'], uid + 16)
    put(paths['club.Name'], names, 'olr-panel-title', uid + 18); put(paths['club.MediaPredictionText'], names, 'olr-soft-line', uid + 20)
    for i, (word, path) in enumerate(CLUB_FACTS):
        row = _ve(t, club, ['olr-fact'], uid + 30 + 6 * i)
        put(words[word], row, 'olr-fact-name', uid + 32 + 6 * i); put(paths[path], row, 'olr-fact-value', uid + 34 + 6 * i)
    for i, (word, path) in enumerate(CLUB_AIMS):
        put(words[word], club, 'olr-aim-name', uid + 90 + 4 * i); put(paths[path], club, 'olr-aim', uid + 92 + 4 * i)


def _pick_cell(t, image, name, finish):
    """a club (or nation) as a line: picture, name, where it is expected to finish. FM's button round it stays"""
    root = [r for r in t.refs if kind(t, r) == 'BindingRoot']; size = [r for r in t.refs if kind(t, r) == 'SIStyleSetter']
    nav = [r for r in t.refs if kind(t, r) == 'NavigatableVisualElement']; button = [r for r in t.refs if kind(t, r) == 'SIButton']
    if [len(x) for x in (root, size, nav, button)] != [1, 1, 1, 1]: raise ValueError('cell has another shape')
    drop(t, *(r for r in list(t.refs) if kind(t, r) == 'SIGradient'), one(t, 'toggle-container'), one(t, 'PredictedFinishTitle'))
    move(t, nav[0], root[0], 0); drop(t, size[0])         # it only gives FM's own cell its margins
    for r, c in ((root[0], 'olr-pick'), (nav[0], 'olr-pick-in'), (button[0], 'olr-pick-button')):
        t.refs[r]['data']['m_Classes'] = [c]; t.refs[r]['data']['m_RuleIndex'] = -1
    for n, c in ((image, 'olr-pick-image'), (name, 'olr-pick-name')):
        r = one(t, n); t.refs[r]['data']['m_Classes'] = [c]; t.refs[r]['data']['m_RuleIndex'] = -1
    for r in t.named(finish) + t.named('EmptyPosition'): t.refs[r]['data']['m_Classes'] = ['olr-pick-finish']


PICK_COLUMNS = {'21:9': {'ClubContent': 3, 'NationContent': 4}, '16:9': {'ClubContent': 2, 'NationContent': 3}}


@patch(GLOBAL, 'Choose your team: one panel of clubs, one of facts')
def choose_team_content(ctx):
    done = []
    for name in ('ClubContent', 'NationContent'):
        t = ctx.tree(name); page, top = one(t, name), one(t, 'TopBlock'); grid = one(t, 'GridSelector')
        body = [k for k in t.children(page) if kind(t, k) == 'BindingRemapper']; pick = [r for r in t.refs if kind(t, r) == 'GridSelector' and grid in _above(t, r)]
        if None in (page, top, grid) or len(body) != 1 or len(pick) != 1: raise ValueError('%s has another shape' % name)
        t.add_class(page, 'olr-team-page')
        panel = _ve(t, page, ['olr-panel', 'olr-team-panel'], 1767000001); head = _ve(t, panel, ['olr-panel-head'], 1767000003)
        kids = t.children(top)
        move(t, top, head); t.refs[top]['data']['m_Classes'] = ['olr-wash']; t.refs[top]['data']['m_RuleIndex'] = -1
        for k in kids: move(t, k, head)
        if name == 'ClubContent':
            drop(t, one(t, 'Nation'), one(t, 'LeagueReputation'))
            count = [r for r in t.named('ClubNumber') if kind(t, r) == 'VisualElement'][0]; up = t.refs[count]['data']['m_Parent']['rid']
            drop(t, *(k for k in t.children(up) if k != count))
            title = [k for k in t.children(one(t, 'Description')) if kind(t, k) == 'SIText'][0]; t.refs[title]['data']['m_Classes'] = ['olr-panel-title']
        move(t, body[0], panel)
        drop(t, *(k for k in t.children(grid) if kind(t, k) != 'SIScrollView'))
        p = props(t, pick[0]); n = PICK_COLUMNS[ctx.aspect][name]; p['Columns'] = n; p['Columns_UxmlAttributeFlags'] = 1; t.refs[pick[0]]['data']['m_RuleIndex'] = -1
        t.refs[pick[0]]['data']['m_Classes'] = [c for c in t.refs[pick[0]]['data']['m_Classes'] if c not in ('quick_start-club-selected-tile-Border', 'align-self-center-class', 'justify-content-space-evenly')] + ['olr-picks']
        cell = ctx.tree('ClubSelectionButton' if name == 'ClubContent' else 'NationSelectionButton'); word = one(cell, 'PredictedFinishTitle')
        top = _ve(t, panel, ['olr-pick-tops'], 1767000201); t.refs[panel]['data']['m_Children'].insert(1, t.refs[panel]['data']['m_Children'].pop())
        for i in range(n):
            r = t.clone(cell, word, top, 1767000203 + 2 * i, classes=['olr-pick-top']); t.refs[top]['data']['m_Children'].append({'rid': r}); through(t, r); loose(t, r)
        if name == 'ClubContent': club_facts(ctx, t, page, 1767000101)
        t.save(); done.append(name)
    return ', '.join(done)


@patch(GLOBAL, 'Choose your team: clubs and nations as lines')
def pick_cells(ctx):
    done = 0
    for name, args in (('ClubSelectionButton', ('ClubImage', 'ClubName', 'PredictedFinishPosition')), ('NationSelectionButton', ('NationImage', 'NationName', 'PredictedFinishPosition'))):
        t = ctx.tree(name)
        if not t: print('SKIP: choose your team: %s missing' % name); continue
        _pick_cell(t, *args); t.save(); done += 1
    return '%d cells' % done


@patch(GLOBAL, 'Choose your team: league rows')
def choose_team_leagues(ctx):
    """the league's standing in FM's own word in place of its ring, so the page needs no key"""
    t, src, side = ctx.tree('LeagueSelectionButtonTemplateWithRep'), ctx.tree('LeagueReputationCell'), ctx.tree('ClubSectionLHS')
    rep, word = one(t, 'Reputation'), one(src, 'RepString')
    if rep is None or word is None: raise ValueError('league row has another shape')
    drop(t, *t.children(rep)); r = t.clone(src, word, rep, 1767100001, classes=['olr-soft-line']); t.refs[rep]['data']['m_Children'].append({'rid': r})
    _path(t, r, 'item.ReputationScope.DisplayString'); through(t, r)
    t.refs[rep]['data']['m_RuleIndex'] = -1
    root = [r for r in t.refs if kind(t, r) == 'BindingRoot'][0]; t.add_class(root, 'olr-league')
    drop(t, *(k for k in t.children(root) if (t.refs[k].get('data') or {}).get('m_TemplateAlias')))
    key = [r for r in side.refs if (side.refs[r].get('data') or {}).get('m_TemplateAlias') == 'LeagueKey']
    drop(side, *(side.refs[k]['data']['m_Parent']['rid'] for k in key))
    for r in side.refs.values():
        c = (r.get('data') or {}).get('m_Classes')
        if c and 'base-template-grow' in c and 'justify-content-space-between' in c: c.remove('justify-content-space-between')      # it held the key at the foot
    name = [r for r in t.refs if kind(t, r) == 'SIText' and _path_of(t, r) == 'item.Name'][0]; t.refs[name]['data']['m_Classes'] = ['olr-league-name']
    side.add_class(side.named('dropdown-base-regular-trailing-icon-label-0--unpacked')[0], 'olr-nation')
    land = ctx.tree('ContinentSelectionButtonTemplate'); root = [r for r in land.refs if kind(land, r) == 'BindingRoot'][0]; land.add_class(root, 'olr-league')
    drop(land, *(k for k in land.children(root) if (land.refs[k].get('data') or {}).get('m_TemplateAlias')))
    t.save(); side.save(); land.save()
    return 'standing in words'


@patch(GLOBAL, 'Choose your team: heading, tabs and boxes in one line')
def choose_team_frame(ctx):
    """FM's tab group holds the title, the tabs and the two columns: the tabs go to the right of the title and the columns
    take the page under them. FM finds a group's buttons and pages at any depth (its own templates have both up to three down)."""
    t, page, block = ctx.tree('QuickStartMainInteractionPanel'), ctx.tree('GameCreationQuickStart'), ctx.tree('GameCreationQuickStartBlock')
    main, side, title, menu, content = (one(t, n) for n in ('MainInteractionPanel', 'QuickStartLefthandSide', 'Title', 'MenuSelection', 'ContentScreen'))
    group = [r for r in t.refs if kind(t, r) == 'TabGroup']; tabs, box, pages = one(t, 'Parent'), one(t, 'UnemployedCheckbox'), one(t, 'TabsContent')
    if None in (main, side, title, menu, content, tabs, box, pages) or len(group) != 1: raise ValueError('page has another shape')
    group = group[0]; old = t.children(main); boxes = t.refs[box]['data']['m_Parent']['rid']; line = [k for k in t.children(group) if (t.refs[k].get('data') or {}).get('m_TemplateAlias')]
    move(t, group, main); t.refs[group]['data']['m_Classes'] = ['olr-team']
    head = _ve(t, group, ['olr-page-head'], 1767200001); body = _ve(t, group, ['olr-team-body'], 1767200003)
    for k in (title, boxes, tabs): move(t, k, head)
    text = [r for r in t.refs if kind(t, r) == 'SIText' and title in _above(t, r)]
    if len(text) != 1: raise ValueError('title has another shape')
    drop(t, text[0]); dt, dr = _dash(ctx.objs); _label(t, dt, dr, title, 1767200011, 'Choose your team', ['olr-setup-title']); t.refs[title]['data']['m_Classes'] = ['olr-page-head-title']
    t.refs[boxes]['data']['m_Classes'] = ['olr-team-jobless']; t.refs[tabs]['data']['m_Classes'] = ['row-direction-normal']
    t.refs[[r for r in t.refs if kind(t, r) == 'ButtonGroup'][0]]['data']['m_Classes'] = ['row-direction-normal']
    move(t, side, body); move(t, content, body); move(t, pages, side); drop(t, *old, *line, menu)
    t.refs[side]['data']['m_Classes'] = ['olr-team-side']; t.refs[content]['data']['m_Classes'] = ['olr-team-content']
    t.refs[content]['data']['m_RuleIndex'] = -1; t.refs[side]['data']['m_RuleIndex'] = -1
    for r in t.named('TabContentVisible') + [k for k in t.children(content)] + [k for k in t.children(pages) if kind(t, k) == 'SIVisible']: t.add_class(r, 'flex-grow-class')
    for r in t.refs:
        if (t.refs[r].get('data') or {}).get('m_TemplateAlias') in ('ClubContent', 'NationContent'): t.add_class(r, 'flex-grow-class')
    top = [r for r in t.refs if kind(t, r) == 'BindingExpect'][0]; t.refs[top]['data']['m_Classes'] = ['flex-grow-class']
    root = [r for r in page.refs if kind(page, r) == 'BindingRoot']; page.add_class(root[0], 'olr-setup')
    drop(page, one(page, 'BackgroundSelector'), *(k for k in page.named('LeagueBackground') if kind(page, k) == 'SIVisible'))      # a colour or picture over the whole page
    foot = [r for r in page.named('Footer') if one(page, 'NonPhone') in _above(page, r)][0]; page.refs[foot]['data']['m_Classes'] = ['olr-setup-foot', 'row-direction-normal']; page.refs[foot]['data']['m_RuleIndex'] = -1
    hold = one(block, 'NonPhone'); block.refs[hold]['data']['m_Classes'] = ['flex-grow-class', 'olr-setup-page']
    t.save(); page.save(); block.save()
    return 'one line of controls, plain page'


# ---------------------------------------------------------------- Game Setup and Advanced Setup
# Both pages: a wide panel with the leagues on the left, one row for each setting on the right. The page's grid is as wide as
# the page less its margins (26 columns at 21:9, FM's 20 at 16:9). One tile in a row of cells may grow, so FM gives it all
# the spare columns; the settings keep their eight.
SETTINGS = ('TransferModeSummary', 'ContinueFlow', 'AdvancedSettingsSummary', 'PreferencesFMMenu')
SETUPS = ('GameCreationSummaryComposition-Large', 'GameCreationAdvancedSetupScreenGridComposition-Large')
WIDE = {'StartingClubAndDateSummary', 'DatabaseSummary', 'AdvancedStartLeague', 'AdvancedStartBottom'}      # may grow
# else 4 x 2. The Preferences tile's 4 x 2 is also on the FM menu inside a Shuffle Draft save; its 2 x 1 is on set-up pages only.
SETUP_SIZE_FROM = {'GameStartDate': (8, 1), 'AdvancedStartLeague': (12, 7), 'PreferencesFMMenu': (2, 1)}


def setup_plan(tiles):
    """[(tile, x, y, w, h)] in FM's 20 columns; None for a page with other tiles"""
    if set(tiles) == {'StartingClubAndDateSummary', 'DatabaseSummary', *SETTINGS}:
        return [('StartingClubAndDateSummary', 0, 0, 20, 2), ('DatabaseSummary', 0, 2, 12, 8)] + [(s, 12, 2 + 2 * i, 8, 2) for i, s in enumerate(SETTINGS)]
    if set(tiles) == {'AdvancedStartLeague', 'AdvancedStartBottom', 'GameStartDate', *SETTINGS}:
        return [('AdvancedStartLeague', 0, 0, 12, 9), ('GameStartDate', 12, 0, 8, 1)] + [(s, 12, 1 + 2 * i, 8, 2) for i, s in enumerate(SETTINGS)] + \
            [('AdvancedStartBottom', 0, 9, 20, 1)]
    return None


@patch(TILE_LAYOUTS, 'Game Setup, Advanced Setup: leagues left, settings right')
def setup_layout(ctx):
    by_id = {o.path_id: o for o in ctx.objs.values()}; done = 0
    if not all(n in ctx.objs for n in SETUPS): print('SKIP: set-up pages: layouts missing'); return None
    main, adv = (ctx.objs[n] for n in SETUPS); tt = main.read_typetree(); have = {g['m_elementID'] for g in tt['m_gridComponents']}
    more = [copy.deepcopy(g) for g in adv.read_typetree()['m_gridComponents'] if g['m_elementID'] in SETTINGS and g['m_elementID'] not in have]
    tt['m_gridComponents'] += more; main.save_typetree(tt)            # FM shows these two on Advanced Setup only
    pool = by_id[tt['m_gridElementSet']['m_PathID']]; ps = pool.read_typetree(); known = {d['m_PathID'] for d in ps['m_gridElementDescriptions']}
    for g in more: ps['m_gridElementDescriptions'] += [d for d in g['m_configDescriptions'] if d['m_PathID'] not in known]
    pool.save_typetree(ps)
    for name in SETUPS:
        if not place(ctx.objs[name], by_id, name, setup_plan, lambda t: SETUP_SIZE_FROM.get(t, (4, 2))): continue
        o = ctx.objs[name]; tt = o.read_typetree()
        for g in tt['m_gridComponents']:
            if g['m_elementID'] in WIDE: g['m_maxSize']['x'] = 100
        o.save_typetree(tt); done += 1
    return '%d layouts' % done if done else None


@patch(GLOBAL, 'Game Setup, Advanced Setup: settings as rows')
def setup_rows(ctx):
    dt, dr = _dash(ctx.objs); done = 0
    for name, word in (('TransferModeSummaryTile_4x2', 'Change'), ('ContinueFlowTile_4x2', 'Change'), ('AdvancedSettingsSummaryTile_4x2', 'Open'),
                       ('PreferencesFMMenuTile_2x1', 'Open')):
        t = ctx.tree(name); top = t and t.children([r for r in t.refs if kind(t, r) == 'UXML'][0])
        if not top or dt is None: print('SKIP: set-up rows: %s missing' % name); continue
        art = [r for r in t.refs if any(c.startswith(('menu-tile-background', 'continue-flow-icon')) for c in (t.refs[r].get('data') or {}).get('m_Classes') or [])]
        art += [r for r in t.refs if (t.refs[r].get('data') or {}).get('m_TemplateAlias') == 'new-badge']
        art += [r for r in t.named('Custom') + t.named('Description') if kind(t, r) == 'VisualElement']
        for r in art:
            if r in t.refs: drop(t, r)
        for r in [r for r in t.refs if kind(t, r) == 'SIText']:
            c = t.refs[r]['data']['m_Classes']; t.refs[r]['data'].update(m_Classes=['olr-set-value' if any(x.startswith('heading') for x in c) else 'olr-set-more'], m_RuleIndex=-1)
        root = [r for r in t.refs if kind(t, r) == 'BindingExpect'][0]; t.add_class(root, 'olr-set')
        through(t, _label(t, dt, dr, root, 1768000001, word, ['olr-set-go'])); as_written(t); t.save(); done += 1
    return '%d rows' % done if done else None


def setup_facts(ctx, t, parent, uid):
    """how fast the game will be, how many players it holds, how many nations are on: FM's own values with its own words"""
    src = ctx.tree('DatabaseSummaryTile'); dt, dr = _dash(ctx.objs); by = {}
    for r in src.refs:
        if kind(src, r) == 'SIText': by.setdefault(props(src, r).get('DebugDisplay'), r)
    strip = _ve(t, parent, ['olr-stats'], uid)
    for i, (word, value) in enumerate((('Estimated Game Speed', 'Great'), ('Approx. Player Count', '25,760'), (None, '25,760'))):
        box = _ve(t, strip, ['olr-stat'], uid + 10 * i + 2)
        if word: r = t.clone(src, by[word], box, uid + 10 * i + 4, classes=['olr-soft-line']); t.refs[box]['data']['m_Children'].append({'rid': r})
        else: _label(t, dt, dr, box, uid + 10 * i + 4, 'Nations', ['olr-soft-line'])
        r = t.clone(src, by[value], box, uid + 10 * i + 6, classes=['olr-panel-title']); t.refs[box]['data']['m_Children'].append({'rid': r})
        if not word: _path(t, r, 'setupgame.NumberSelectedRuleGroups')
    return strip


@patch(GLOBAL, 'Game Setup: the leagues panel')
def setup_leagues(ctx):
    from engine import arg, vs, GP_T
    t, row = ctx.tree('DatabaseSummaryTile'), ctx.tree('ActiveLeagueRowShortSummary'); dt, dr = _dash(ctx.objs)
    word = [r for r in t.named('StringValue')][0]; root = [r for r in t.refs if kind(t, r) == 'BindingExpect'][0]
    lst = [r for r in t.refs if kind(t, r) == 'StreamedObjectList']; table = one(t, 'short-summary-table'); page = [r for r in t.refs if (t.refs[r].get('data') or {}).get('m_TemplateAlias') == 'tile-wide-8x6']
    if len(lst) != 1 or table is None or len(page) != 1: raise ValueError('leagues panel has another shape')
    # the setting in words, so the page needs no key: FM's words from the key, asked with the row's own setting
    for box in ('league-setting-men', 'league-setting-women'):
        icon = [r for r in row.refs if kind(row, r) == 'SIStyleSetter' and one(row, box) in _above(row, r)][0]; home = row.refs[icon]['data']['m_Parent']['rid']
        r = row.clone(t, word, home, 1768100001 + (box[-5:] == 'women') * 10, classes=['olr-soft-line']); row.refs[home]['data']['m_Children'].append({'rid': r}); drop(row, icon)
        a = props(row, r)['TextBinding']['m_visualFunction']['m_inputs']['m_variable']; old = arg(GP_T, b'\x01' + vs(b'mode'))
        b = bytes(a['m_argumentBytes'])
        if not b.endswith(old): raise ValueError('setting word has another shape')
        a['m_argumentBytes'] = list(b[:-len(old)] + arg(GP_T, b'\x01' + vs(b'RuleGroupMode.PropertyValue')))
    for n, c in (('league-row', 'olr-league-line'), ('league-nation', 'olr-league-nation'), ('league-men', 'olr-league-name-cell'), ('league-women', 'olr-league-name-cell'),
                 ('league-setting-men', 'olr-league-set'), ('league-setting-women', 'olr-league-set')):
        r = one(row, n); row.refs[r]['data']['m_Classes'] = [c]; row.refs[r]['data']['m_RuleIndex'] = -1
    for r in [r for r in row.refs if kind(row, r) == 'BindingVariables']: row.refs[r]['data'].update(m_Classes=['olr-league-line-in'], m_RuleIndex=-1)
    for r in row.named('text'): row.refs[r]['data']['m_Classes'] = ['olr-league-name']
    heads = t.children(t.children(table)[0])
    if len(heads) != 5: raise ValueError('leagues panel has other columns')
    bar = _ve(t, page[0], ['olr-league-heads'], 1768100101); box = t.children(page[0])[0]
    for h, c in zip(heads, ('olr-league-nation', 'olr-league-set', 'olr-league-name-cell', 'olr-league-set', 'olr-league-name-cell')):
        x = [r for r in t.children(h) if kind(t, r) == 'SIText'][0]; move(t, x, bar); t.refs[x]['data'].update(m_Classes=['olr-soft-line', c], m_RuleIndex=-1)
    hold = _ve(t, page[0], ['olr-leagues'], 1768100103); stats = setup_facts(ctx, t, hold, 1768100201)
    through(t, _label(t, dt, dr, stats, 1768100301, 'Change leagues', ['olr-set-go'])); move(t, bar, hold); move(t, lst[0], hold); drop(t, box)
    t.add_class(root, 'olr-set'); t.add_class(root, 'olr-set-panel'); t.save(); row.save()
    return 'one table, settings in words'


def _band(t, grad, uid):
    """FM's band in the club's own colour becomes a panel with that colour, muted, behind the words"""
    home = t.refs[grad]['data']['m_Parent']['rid']; at = t.children(home).index(grad); kids = t.children(grad)
    box = _ve(t, home, ['olr-panel', 'olr-band'], uid); move(t, box, home, at); move(t, grad, box)
    for k in kids: move(t, k, box)
    t.refs[grad]['data'].update(m_Classes=['olr-wash'], m_RuleIndex=-1)


@patch(GLOBAL, 'Game Setup: heading, club band, plain page')
def setup_frame(ctx):
    t, page, block, club = (ctx.tree(n) for n in ('StartingClubAndDateSummaryTile', 'GameCreationGameSummaryScreen', 'GameCreationGameSummaryBlock', 'ClubInfo_GameStartSummaryClubTile'))
    if not all((t, page, block, club)): raise ValueError('templates missing')
    title, head, phone = one(t, 'Title'), one(t, 'Header'), one(t, 'PhoneVertical')
    t.refs[title]['data']['m_Classes'] = ['olr-setup-title']; t.refs[head]['data']['m_Classes'] = ['olr-page-head', 'olr-page-head-low']
    bands = [r for r in t.refs if kind(t, r) == 'SIGradient' and phone not in _above(t, r)]
    for i, r in enumerate(bands): _band(t, r, 1768200001 + 4 * i)
    for x in (t, club):
        for n, c in (('ClubName', 'olr-panel-title'), ('NationName', 'olr-panel-title'), ('PredictedFinish', 'olr-soft-line'), ('WorldRanking', 'olr-soft-line'), ('GenderText', 'olr-soft-line')):
            for r in x.named(n):
                if phone not in _above(x, r) if x is t else True: x.refs[r]['data']['m_Classes'] = [c, 'margin-left-4'] if n == 'GenderText' else [c]
    root = one(page, 'BindingRoot'); page.refs[root]['data']['m_RuleIndex'] = -1; page.add_class(root, 'olr-setup')
    foot = one(page, 'NavButtons'); page.refs[foot]['data']['m_Classes'] = ['olr-setup-foot', 'row-direction-normal']; page.refs[page.children(foot)[0]]['data']['m_Classes'] = ['row-direction-normal', 'align-items-center', 'flex-grow-class']
    drop(page, *(r for r in page.children(page.children(foot)[0]) if (page.refs[r].get('data') or {}).get('m_TemplateAlias') == 'GamePreferencesButton'))      # Preferences is a row now
    drop(block, one(block, 'BackgroundSwitch')); block.refs[one(block, 'Body')]['data']['m_Classes'] = ['flex-grow-class', 'olr-setup-grid']
    t.save(); page.save(); block.save(); club.save()
    return '%d bands' % len(bands)


@patch(GLOBAL, 'Advanced Setup: heading, leagues panel, one line at the foot')
def advanced_frame(ctx):
    t, block, foot, date = (ctx.tree(n) for n in ('GameCreationAdvancedSetupScreen', 'AdvanceStartSettingBlock', 'AdvanceStartBottomTile', 'GameStartDateTile'))
    if not all((t, block, foot, date)): raise ValueError('templates missing')
    grid = [r for r in t.refs if kind(t, r) == 'ScalableBindableGridLayoutElement']; title = [r for r in t.refs if kind(t, r) == 'SIText' and one(t, 'Header') in _above(t, r)]
    if len(grid) != 1 or len(title) != 1: raise ValueError('page has another shape')
    t.refs[one(t, 'MainInteractionPanel')]['data']['m_Classes'] = ['base-template-grow', 'align-self-stretch-class', 'olr-setup']
    t.refs[one(t, 'Top')]['data']['m_Classes'] = ['olr-page-head', 'olr-setup-top']; t.refs[title[0]]['data']['m_Classes'] = ['olr-setup-title']
    p = props(t, grid[0]); p['IgnoreOuterPadding'] = 1; p['IgnoreOuterPadding_UxmlAttributeFlags'] = 1; t.refs[grid[0]]['data']['m_Classes'] = ['base-template-grow', 'olr-setup-grid', 'olr-setup-grid-low']
    # leagues
    root = [r for r in block.refs if kind(block, r) == 'BindingExpect'][0]; drop(block, *(r for r in block.children(root) if (block.refs[r].get('data') or {}).get('m_TemplateAlias')))
    block.refs[root]['data'].update(m_Classes=['olr-panel', 'olr-leagues'], m_RuleIndex=-1)
    setup_facts(ctx, block, root, 1768300001); kids = block.refs[root]['data']['m_Children']; kids.insert(0, kids.pop())
    hold = [r for r in block.refs if kind(block, r) == 'ComponentElement'][0]; block.add_class(hold, 'olr-leagues-in')
    # the foot: FM's line of choices and buttons, without its rule (the page has one)
    root = [r for r in foot.refs if kind(foot, r) == 'BindingExpect'][0]; info = one(foot, 'Info'); foot.refs[info]['data'].update(m_Classes=['row-direction-normal', 'justify-content-space-between', 'align-items-center', 'olr-setup-line'], m_RuleIndex=-1)
    drop(foot, *(r for r in foot.children(root) if (foot.refs[r].get('data') or {}).get('m_TemplateAlias')))
    speed = [r for r in foot.refs if kind(foot, r) == 'SIRadialGauge'][0]; drop(foot, *[k for k in _above(foot, speed) if one(foot, 'Info') in _above(foot, k) and foot.children(k)[0:1] and (foot.refs[foot.children(k)[0]].get('data') or {}).get('m_TemplateAlias') == 'info-widget-small'][:1])
    # the start date
    root = [r for r in date.refs if kind(date, r) == 'BindingExpect'][0]; date.add_class(root, 'olr-date'); date.refs[one(date, 'StartDateLabel')]['data']['m_Classes'] = ['olr-soft-line']
    t.save(); block.save(); foot.save(); date.save()
    return 'one panel, one foot'


# ---------------------------------------------------------------- Create your manager
# FM's eight steps already have the drawing's two parts, the questions left and your manager right. They share a title and a
# line of steps, so those are done once; every step's questions go in a panel of their own.
STEP_PANELS = (('CoachBadgeStep', 'content', 3), ('FootballCareerStep', 'body', 3), ('ManagerReputationStep', 'container', 3),
               ('ManagementStyleCoachingStep', 'step1-frame', 4), ('ManagementStyleMentalStep', 'step2-frame', 4),
               ('ManagerPersonaNationStep', 'NationStep', 0), ('ManagerPersonaFavouriteClubStep', 'FavouriteClubStep', 0))
BADGES = ('pro', 'continental', 'national', 'none')


def is_rule(t, r): return (t.refs[r].get('data') or {}).get('m_TemplateAlias') == 'layout-divider-solid-horizontal'


@patch(GLOBAL, 'Create your manager: title and line of steps')
def maker_head(ctx):
    title, steps, look = (ctx.tree(n) for n in ('ManagerCreationTitle', 'ManagerCreationTopStepper', 'ManagerCreationScreen'))
    if not all((title, steps, look)): raise ValueError('templates missing')
    word = one(title, 'Text'); up = title.refs[word]['data']['m_Parent']['rid']; drop(title, word)
    dt, dr = _dash(ctx.objs); _label(title, dt, dr, up, 1769000001, 'Create your manager', ['olr-setup-title'])
    drop(steps, *steps.named('ui-concepts-chevron-right_small')); marks = [r for r in steps.refs if kind(steps, r) == 'SIStyleSetter']
    if len(marks) != 8: raise ValueError('%d steps' % len(marks))
    for r in marks:
        steps.refs[r]['data'].update(m_Classes=['olr-step'], m_RuleIndex=-1)
        for k in steps.children(r): steps.refs[k]['data']['m_Classes'] = ['olr-step-name']
    look.refs[one(look, 'Header')]['data']['m_Classes'] = ['olr-maker-head']; look.refs[one(look, 'save-reset-buttons')]['data']['m_Classes'] = ['row-direction-normal', 'justify-content-space-between', 'olr-setup-foot']
    title.save(); steps.save(); look.save()
    return '%d steps' % len(marks)


@patch(GLOBAL, 'Create your manager: each step in a panel')
def maker_steps(ctx):
    done = 0
    for name, box, skip in STEP_PANELS:
        t = ctx.tree(name); home = t and next((r for r in t.named(box) if kind(t, r) == 'VisualElement'), None)
        if home is None: print('SKIP: create your manager: %s has another shape' % name); continue
        kids = t.children(home)
        if skip:
            rules = [k for k in kids if is_rule(t, k)]
            if len(rules) != 1 or kids.index(rules[0]) != skip - 1: print('SKIP: create your manager: %s has another order' % name); continue
            drop(t, rules[0]); rest = kids[skip:]
        else: rest = [k for k in kids if kind(t, k) != 'BindingRemapper']
        start = [c for c in t.refs[home]['data']['m_Classes'] if c == 'align-items-start']; panel = _ve(t, home, ['olr-panel', 'olr-maker-panel'] + start, 1769100001); move(t, panel, home, t.children(home).index(rest[0]))
        for k in rest: move(t, k, panel)
        t.add_class(home, 'flex-grow-class')
        if name == 'CoachBadgeStep':
            for b in BADGES:
                r = one(t, b); drop(t, *(k for k in t.children(r) if is_rule(t, k))); t.add_class(r, 'olr-badge')
                head = t.children(r)[0]; t.refs[head]['data']['m_Classes'] = ['olr-badge-head']
                words = [k for k in t.refs if kind(t, k) == 'SIText' and head in _above(t, k)]
                t.refs[words[0]]['data']['m_Classes'], t.refs[words[1]]['data']['m_Classes'] = (['olr-soft-line'], ['olr-panel-title']) if len(_above(t, words[0])) < len(_above(t, words[1])) else (['olr-panel-title'], ['olr-soft-line'])
        t.save(); done += 1
    t = ctx.tree('ManagerPersonaNameStep'); r = one(t, 'Content'); t.refs[r]['data']['m_Classes'] += ['olr-panel', 'olr-maker-panel']; t.save()
    t = ctx.tree('ManagerPersonaDetailsScreen'); r = one(t, 'Header'); lhs = t.refs[r]['data']['m_Parent']['rid']; drop(t, *(k for k in t.children(lhs) if is_rule(t, k)))
    drop(t, one(t, 'step-stepper')); t.save()          # it counts the steps a second time, over the buttons
    return '%d panels' % (done + 1)
