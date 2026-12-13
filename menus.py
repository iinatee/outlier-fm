"""Outlier's own loading, main menu and processing screens (Nathan 13 Dec 05:31: "custom loading, main menu and continuing
(whilst continuing) screens. The continuing screen needs to show a lot of what's going on and should aim to keep the user
engaged"; 05:32: "I need to see at least the week ahead's schedule on there too").

Imported at the end of patches.py, so these register with the same runner. Styles are in skin/outlier/styles/menus.uss.

Every value on these screens is FM's own, bound by FM: the patches place FM's own tiles (with the bindings they already
have) inside Outlier frames, and add headings. Nothing here reads or writes game data.
"""
import copy

from engine import patch, Tree, GAMEWORLD, GLOBAL, INTRO

# ---------------------------------------------------------------- helpers

# Instances of FM templates: (alias, GUID). The GUIDs are FM's own (ui-visualtreeassets bundles, checked 13 Dec 2026).
WEEK = ('TrainingScheduleTile_8x4', 'bf827bf6a4a21044d95a2fdf22f8d223')          # this week and next: sessions and matches
FIXTURES = ('SquadFixtureScheduleTile_4x6', '5fb69fcf7f663724884b70c4cb39b42e')  # the club's coming fixtures and results
TODAY = ('TopFixturesTile_4x6', 'ad2a193ba6b11584c8dbe6e9828f02e3')              # today's top fixtures, scores as they come in
TABLE = ('CompetitionsLeagueTableStagesTile_4x8', 'f668d3996f545a846bc789840c7b94d2')  # the league table with movement arrows
INBOX = ('PortalIncomingMessagesTile', '78c794cad3ff8ac41aeea619a21bbb17')       # messages arriving since the last stop
NEXT = ('NextFixtureTile_4x2', 'fe7c7d6ec56006c418e54bc38499458b')               # next match


def _use(t, alias, guid):
    if not any(u['alias'] == alias for u in t.tt['m_Usings']):
        t.tt['m_Usings'].append({'alias': alias, 'path': guid, 'asset': {'m_FileID': 0, 'm_PathID': 0}})
        t.tt['m_Usings'].sort(key=lambda u: u['alias'])


def _instance_src(t):
    """any template instance in t, to copy as the shell of a new one"""
    return next((rid for rid, r in t.refs.items() if (r.get('data') or {}).get('m_TemplateAlias')), None)


def _instance(t, shell, parent, uid, tpl, cls):
    """an instance of FM template tpl under parent. The element and its properties record both name the template
    (m_TemplateAlias and templateId): with only the first set, FM drew the shell's template (seen in game 13 Dec)."""
    rid = t.clone(t, shell, parent, uid, classes=[cls])
    t.refs[rid]['data']['m_TemplateAlias'] = tpl[0]
    d = t.sd(t.refs[rid])['data']; d['templateId'] = tpl[0]; d['name'] = cls
    d.pop('m_SerializedDataOverride', None)
    _use(t, *tpl)
    t.refs[parent]['data']['m_Children'].append({'rid': rid})
    return rid


def _remap_src(tree):
    return next((rid for rid, r in tree.refs.items() if (r.get('data') or {}).get('m_FullTypeName') == 'SI.Bindable.BindingRemapper'), None)


def _remapper(t, src, src_rid, parent, uid, maps, cls):
    el = copy.deepcopy(src.refs[src_rid]); sd = copy.deepcopy(src.sd(el))
    w, srid, u = t.rid(), t.rid(), t.uid(uid)
    el['rid'] = w; el['data'].update({'m_Id': u, 'm_Parent': {'rid': parent}, 'm_Children': [], 'm_SerializedData': {'rid': srid},
                                      'm_RuleIndex': -1, 'm_Classes': [cls]})
    sd['rid'] = srid; sd['data']['uxmlAssetId'] = u; sd['data']['name'] = cls
    sd['data']['Mappings'] = [{'m_serialisedType': 0, 'from': f, 'to': {'m_path': p}, 'type': {'id': 0}} for f, p in maps.items()]
    t.R.extend([el, sd]); t.refs[w] = el; t.refs[srid] = sd
    t.refs[parent]['data']['m_Children'].append({'rid': w})
    return w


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


def _named_in(tree, name):
    r = tree.named(name)
    return r[0] if len(r) == 1 else None


# ---------------------------------------------------------------- the processing screen

# Paths the tiles are handed. 'human' is the manager playing (FM's PortalIncomingMessagesTile maps it the same way).
HUMAN = 'game.GameCurrentManager'
TEAM = 'game.GameCurrentManagerClubTeam'


@patch(GAMEWORLD, 'Processing: Outlier dashboard while the game continues')
def processing_dashboard(ctx):
    """FM27 dims the current screen while it processes (ProcessingOverlay: a 40% black rectangle shown while
    game.GameProcessing is true). Outlier fills that overlay with a dashboard of FM's own live tiles, so the wait shows what
    is happening:

        header:  CONTINUING · the game date as it ticks over · FM's spinner · next match
        columns: This week (FM's training/match week view, this week and next) and the club's fixtures
                 | Today's fixtures (FM's top fixtures, scores as they come in)
                 | the league table (FM's, with its movement arrows)
                 | Inbox: the messages arriving since the last stop (FM's Portal list, which already updates while
                   processing)

    FM's holiday button keeps its place. The tiles are FM's: their bindings, rows and links are unchanged."""
    t = ctx.tree('ProcessingOverlay')
    if not t: print('SKIP: ProcessingOverlay missing'); return None
    if t.with_class('olr-proc'): print('SKIP: processing dashboard already there'); return None
    rect = t.with_class('rectangle-925')
    if len(rect) != 2: print('SKIP: processing overlay is not the layout this was written for', len(rect)); return None
    # the first rectangle is the processing one (the second is the debug run-to-date overlay)
    root = [rid for rid, r in t.refs.items() if (r.get('data') or {}).get('m_FullTypeName') == 'SI.Bindable.BindingRoot']
    if len(root) != 1: print('SKIP: processing overlay root not found'); return None
    proc_vis = t.children(root[0])[0]
    proc_rect = next((k for k in t.children(proc_vis) if k in rect), None)
    if proc_rect is None: print('SKIP: processing rectangle not found'); return None
    shell = _instance_src(t)
    portal = ctx.tree('PortalIncomingMessagesTile')
    g = ctx.other(GLOBAL); dt, dr = _dash(g)
    rsrc = ctx.tree('TopFixturesTile_4x6')                # any template with a BindingRemapper, to copy
    if shell is None or portal is None or dt is None or rsrc is None or _remap_src(rsrc) is None:
        print('SKIP: processing dashboard: source parts missing'); return None
    date = _named_in(portal, 'CurrentDateLabel')
    spin = next((rid for rid, r in portal.refs.items() if ((r.get('data') or {}).get('m_FullTypeName') or '').endswith('.Rotator')), None)
    if date is None or spin is None: print('SKIP: processing dashboard: date or spinner not found in the Portal tile'); return None
    for tpl in (WEEK, FIXTURES, TODAY, TABLE, INBOX, NEXT):
        if tpl[0] not in ctx.objs: print(f'SKIP: processing dashboard: {tpl[0]} missing'); return None

    for k in (root[0], proc_vis, proc_rect): t.add_class(k, 'olr-proc-fill')
    t.add_class(proc_rect, 'olr-proc-veil')
    u = 1760000001
    dash = _ve(t, proc_rect, ['olr-proc'], u, 'OlrProcessing')

    # header band
    head = _ve(t, dash, ['olr-proc-head'], u + 10)
    _label(t, dt, dr, head, u + 12, 'CONTINUING', ['olr-proc-kicker'])
    d = t.clone(portal, date, head, u + 14, classes=['olr-proc-date']); t.refs[head]['data']['m_Children'].append({'rid': d})
    s = t.clone(portal, spin, head, u + 16, classes=['olr-proc-spin']); t.refs[head]['data']['m_Children'].append({'rid': s})
    _ve(t, head, ['olr-proc-head-gap'], u + 18)
    _label(t, dt, dr, head, u + 20, 'Next match', ['olr-proc-next-label'])
    nx = _remapper(t, rsrc, _remap_src(rsrc), head, u + 22, {'team': TEAM, 'human': HUMAN}, 'olr-proc-next')
    _instance(t, shell, nx, u + 24, NEXT, 'olr-proc-next-tile')

    body = _ve(t, dash, ['olr-proc-body'], u + 30)

    def column(n, cls, title, tpl, maps, extra=None):
        c = _ve(t, body, ['olr-proc-col', cls], u + 100 * n)
        _label(t, dt, dr, c, u + 100 * n + 2, title, ['olr-proc-title'])
        box = _remapper(t, rsrc, _remap_src(rsrc), c, u + 100 * n + 4, maps, 'olr-proc-tile')
        _instance(t, shell, box, u + 100 * n + 6, tpl, 'olr-proc-tile-' + tpl[0].lower())
        if extra:
            title2, tpl2 = extra
            _label(t, dt, dr, c, u + 100 * n + 10, title2, ['olr-proc-title'])
            box2 = _remapper(t, rsrc, _remap_src(rsrc), c, u + 100 * n + 12, maps, 'olr-proc-tile')
            t.add_class(box2, 'olr-proc-tile-second')
            _instance(t, shell, box2, u + 100 * n + 14, tpl2, 'olr-proc-tile-' + tpl2[0].lower())
        return c

    both = {'human': HUMAN, 'team': TEAM}
    column(1, 'olr-proc-col-week', 'This week', WEEK, both, ('Fixtures', FIXTURES))
    column(2, 'olr-proc-col-today', "Today's fixtures", TODAY, both)
    column(3, 'olr-proc-col-table', 'League table', TABLE, {'human': HUMAN, 'team': TEAM, 'comp': TEAM + '.Division'})
    column(4, 'olr-proc-col-inbox', 'Arriving', INBOX, both)

    t.save()
    return 'header (date, spinner, next match) + 4 columns: week schedule and fixtures, today\'s fixtures, league table, arriving messages'


# ---------------------------------------------------------------- loading screens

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
            mark = _ve(t, panel[0], ['olr-load-mark', 'olr-load-mark-panel'], 1761000101)
            t.refs[panel[0]]['data']['m_Children'].insert(0, t.refs[panel[0]]['data']['m_Children'].pop())
            _label(t, dt, dr, mark, 1761000103, 'OUTLIER', ['olr-wordmark'])
            _label(t, dt, dr, mark, 1761000105, 'Loading your career', ['olr-wordmark-sub'])
            t.save(); done.append('career loading screen')
        else: print('SKIP: LoadGameLoadingScreen layout changed')
    return ', '.join(done) or None


# ---------------------------------------------------------------- main menu

@patch(INTRO, 'Main menu: Outlier wordmark in the header')
def main_menu_mark(ctx):
    """The main menu's header (MainMenu, #fm-header) gets Outlier's wordmark after FM's logo and version, and the menu's root
    is tagged (olr-menu) for the slate veil menus.uss lays over the left of FM's 3D club room, where the tiles sit. FM's
    picture element (MainMenuBackground) is only tagged: the room and the manager on the right stay as FM draws them."""
    done = []
    g = ctx.other(GLOBAL); dt, dr = _dash(g)
    if dt is None: print('SKIP: main menu: label source missing'); return None
    t = ctx.tree('MainMenu')
    if t and not t.with_class('olr-menu-mark'):
        logos = t.named('logo_container'); root = t.named('intro-panel')
        if logos and len(root) == 1:
            t.add_class(root[0], 'olr-menu')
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
