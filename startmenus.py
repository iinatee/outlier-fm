"""The start menu and the new-game screens as plain lists (Nathan 22 Dec 18:58: "improving the start menu and game set up
menus"; 19:09 he chose the drawing with the Outlier background, screens/start-menus/v1). Imported at the end of patches.py;
styles in skin/outlier/styles/startmenus.uss.

FM's own tiles, buttons and lists stay, with their clicks, bindings and translations: the patches give them other places
and sizes, tag them for the styles and add a few fixed words. Nothing here reads or writes game data, and nothing runs
while FM is open.
"""
import copy

from engine import patch, Tree, GAMEWORLD, GLOBAL, INTRO, TILE_LAYOUTS, retarget
from menus import _ve, _label, _dash, _arg_bytes, _tag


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
    from patches import _drop, _subtree
    for rid in rids:
        gone = _subtree(t, rid); up = t.refs[rid]['data']['m_Parent']['rid']
        t.refs[up]['data']['m_Children'] = [k for k in t.refs[up]['data']['m_Children'] if k['rid'] != rid]
        if not _drop(t, gone): raise ValueError('element %s is still used' % rid)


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


@patch(TILE_LAYOUTS, 'Start menu: the last career, then one row for each choice')
def start_menu_layout(ctx):
    by_id = {o.path_id: o for o in ctx.objs.values()}; done = 0
    for name in MENUS:
        o = ctx.objs.get(name)
        if not o: print('SKIP: start menu: %s missing' % name); continue
        tt = o.read_typetree(); by = {g['m_elementID']: g for g in tt['m_gridComponents']}
        plan = menu_plan(list(by))
        if not plan: print('SKIP: start menu: %s has other tiles' % name); continue
        out = []
        for eid, x, y, w, h in plan:
            g = by[eid]; ds = [by_id.get(d['m_PathID']) for d in g['m_configDescriptions']]
            if len(ds) != 1 or ds[0] is None: break
            dt = ds[0].read_typetree(); cfgs = dt['<Configurations>k__BackingField']; size = {'x': w, 'y': h}
            have = [c for c in cfgs if c['Size'] == size]
            if not have:
                fw, fh = SIZE_FROM.get(eid, (4, 2)); src = [c for c in cfgs if c['Size'] == {'x': fw, 'y': fh}]
                if len(src) != 1: break
                c = copy.deepcopy(src[0]); c['Size'] = size; cfgs.append(c); ds[0].save_typetree(dt); have = [c]
            g.update({'m_gridElementConfigs': [copy.deepcopy(have[0])], 'm_location': {'x': x, 'y': y, 'width': w, 'height': h},
                      'm_minSize': dict(size), 'm_maxSize': dict(size)})      # min = max: FM adds no spare cells to it
            out.append(g)
        if len(out) != len(plan): print('SKIP: start menu: %s: a tile lacks its size' % name); continue
        tt['m_gridComponents'] = out; o.save_typetree(tt); done += 1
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
        row = first[0]; plain_row(t, row); t.add_class(row, 'olr-row'); as_written(t); t.save(); done += 1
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
    facts = up(up(date)); t.add_class(facts, 'olr-career-facts'); t.add_class(up(day), 'olr-career-day')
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
    try: who = t.clone(lg, rem[0], facts, 1765000011, classes=['olr-career-who'])
    finally: lg.refs[rem[0]]['data']['m_Children'] = kids
    props(t, who)['Mappings'] = [{'m_serialisedType': 0, 'from': 'savegamesummary', 'to': {'m_path': 'app.LastSaveSummary'}, 'type': {'id': 0}}]
    t.refs[who]['data']['m_Children'].append({'rid': t.clone(lg, man[0], who, 1765000021, classes=['olr-career-name'])})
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
