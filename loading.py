"""Every loading screen in Outlier's look, with the passing move on it (Nathan 22 Dec: "have an uber efficient little
football animation play whilst these screens are loading. fix all other loading screens so that they use the outlier
screen rather than the standard fm one"; he chose "Passing move").

menus.py did the start-up, load-a-career and match loading screens. Here: the new career's screen (FM's changing room), the
progress box, the saving box, the wait for other players in a match and the update download. FM's turning ring gives way to
an empty element named OlrLoader; the plugin draws the move in it (Loader.cs). FM's last start-up film is the plugin's too
(BootScreen.cs). Styles: menus.uss, "loading: the passing move". Imported by patches.py after menus.py.
"""
from engine import patch, GAMEWORLD, GLOBAL
from menus import _ve, _label, _dash, _art
from matchday import MATCH
from startmenus import drop, kind, move, one, props, through

SLOT = 'OlrLoader'


def slot(t, parent, uid, *classes, at=None):
    """the empty element the plugin draws the move in; at: its place among the parent's children (last without it)"""
    rid = _ve(t, parent, ['olr-loader', *classes], uid, SLOT); through(t, rid)
    if at is not None:
        kids = t.refs[parent]['data']['m_Children']; kids.insert(at, kids.pop())
    return rid


def ring(t):
    """FM's turning ring, when the template has exactly one"""
    r = [x for x in t.refs if kind(t, x) == 'Rotator']
    return r[0] if len(r) == 1 else None


def for_ring(t, uid, *classes):
    """the move in the place of FM's ring"""
    r = ring(t); up = t.refs[r]['data']['m_Parent']['rid']; at = t.children(up).index(r)
    drop(t, r)
    return slot(t, up, uid, *classes, at=at)


def mark(t, dt, dr, parent, uid, sub, panel=True, first=True):
    m = _ve(t, parent, ['olr-load-mark'] + ['olr-load-mark-panel'] * panel, uid)
    if first: kids = t.refs[parent]['data']['m_Children']; kids.insert(0, kids.pop())
    _label(t, dt, dr, m, uid + 2, 'OUTLIER', ['olr-wordmark']); _label(t, dt, dr, m, uid + 4, sub, ['olr-wordmark-sub'])
    return m


@patch(GLOBAL, 'Loading screens: the passing move')
def loading_moves(ctx):
    """on the two screens menus.py dressed: in the middle of the plain one, in place of FM's pulsing logo; at the top right
    of the box while a career loads"""
    done = []
    t = ctx.tree('LoadingScreen'); logo = t and [r for r in t.refs if kind(t, r) == 'StyleTransitionLooper']
    if t and len(t.with_class('olr-load')) == 1 and len(logo) == 1:
        drop(t, logo[0]); slot(t, t.with_class('olr-load')[0], 1767000001, 'olr-loader-large', 'olr-loader-mid'); t.save(); done.append('between screens')
    else: print('SKIP: loading move: LoadingScreen has another shape')
    t = ctx.tree('LoadGameLoadingScreen'); box = t and t.with_class('olr-loadgame-panel')
    if box and len(box) == 1: slot(t, box[0], 1767000011, 'olr-loader-small', 'olr-loader-corner'); t.save(); done.append('loading a career')
    else: print('SKIP: loading move: LoadGameLoadingScreen has another shape')
    return ', '.join(done) or None


@patch(GLOBAL, 'New career: Outlier backdrop, wordmark and the passing move')
def new_career_loading(ctx):
    """FM's screen while a new career is made: its changing room goes, its card about the club and its button stay. The move
    is bottom left over the wordmark and goes when FM says the career is ready (loadingcomplete, as FM's own button)."""
    t, b = ctx.tree('GameCreationLoadingScreen'), ctx.tree('GameCreationLoadingScreenBlock'); dt, dr = _dash(ctx.objs)
    if not t or not b or dt is None: print('SKIP: new career loading: templates missing'); return None
    root, back = one(t, 'panel_root'), one(t, 'BackgroundsSwitch')
    sw = [r for r in t.refs if kind(t, r) == 'BindableSwitchElement' and props(t, r).get('Binding', {}).get('m_direct', {}).get('Path', {}).get('m_path') == 'loadingcomplete']
    card = b.with_class('card-states-welcome-pack'); pills = b.named('loading')
    if None in (root, back) or len(sw) != 1 or len(card) != 1 or not pills:
        print('SKIP: new career loading: parts not found', root, back, len(sw), len(card), len(pills)); return None
    t.add_class(root, 'olr-menu'); through(t, _art(t, root, 1767000101))
    # one box more round FM's switches: screens.uss paints a switch directly under a #panel_root
    page = _ve(t, root, ['flex-grow-class'], 1767000121); through(t, page); move(t, top_of(t, sw[0], root), page)
    m = mark(t, dt, dr, root, 1767000131, 'Setting up your career', panel=False, first=False); through(t, m, *t.children(m))
    kids = t.refs[sw[0]]['data']['m_Children']; t.refs[sw[0]]['data']['m_Children'] = []        # the switch alone
    hold = _ve(t, root, ['olr-loader-left'], 1767000139)
    try: own = t.clone(t, sw[0], hold, 1767000141, classes=[])
    finally: t.refs[sw[0]]['data']['m_Children'] = kids
    t.refs[hold]['data']['m_Children'].append({'rid': own})
    slot(t, _ve(t, own, [], 1767000143), 1767000145); _ve(t, own, [], 1767000147)
    through(t, hold, own, *t.children(own))
    drop(t, back)       # last: new elements are copied from a plain one in it
    b.add_class(card[0], 'olr-newgame-card')
    drop(b, *[r for r in b.refs if kind(b, r) == 'Rotator' and set(pills) & set(_above(b, r))])       # the button's own ring
    # FM wrote its pink into the progress pill and the Begin Career button (edge, fill and gradient): Outlier's Continue blue
    for r in pills + b.named('continue-button'):
        b.refs[r]['data']['m_RuleIndex'] = -1; b.add_class(r, 'olr-newgame-go')
        drop(b, *[k for k in b.children(r) if kind(b, k) == 'SIGradient' or props(b, k).get('name') == 'continue-button-background'])
    t.save(); b.save()
    return 'backdrop, wordmark, move until the career is ready'


def top_of(t, rid, root):
    """the child of root that holds rid"""
    return next(r for r in [rid] + _above(t, rid) if t.refs[r]['data']['m_Parent']['rid'] == root)


def _above(t, rid):
    out = []
    while True:
        rid = (t.refs.get(rid, {}).get('data') or {}).get('m_Parent', {}).get('rid')
        if rid is None or rid not in t.refs or rid in out: return out
        out.append(rid)


@patch(GLOBAL, 'Progress box: Outlier backdrop and card, the passing move')
def progress_box(ctx):
    t = ctx.tree('ApplicationProgressPanel'); dt, dr = _dash(ctx.objs)
    bg, box = (one(t, 'Background'), one(t, 'ProcessingPanel')) if t else (None, None)
    if None in (bg, box) or dt is None: print('SKIP: progress box: parts not found'); return None
    t.add_class(bg, 'olr-loadgame'); t.add_class(box, 'olr-loadgame-panel'); _art(t, bg, 1767000201)
    mark(t, dt, dr, box, 1767000231, 'Please wait'); slot(t, box, 1767000241, 'olr-loader-small', 'olr-loader-corner')
    t.save()
    return 'backdrop, card, wordmark, move'


@patch(GAMEWORLD, 'Saving, match loading, update download: the passing move')
def small_boxes(ctx):
    done = []
    t = ctx.tree('SavingInProgressPanel'); bg, box = (one(t, 'Background'), one(t, 'ProcessingPanel')) if t else (None, None)
    if None not in (bg, box) and ring(t) is not None:
        t.add_class(bg, 'olr-loadgame'); t.add_class(box, 'olr-warn-card'); for_ring(t, 1767000301, 'olr-loader-small'); t.save(); done.append('saving')
    else: print('SKIP: saving box has another shape')
    t = ctx.tree('LoadMatchProgressPanel')
    if t and ring(t) is not None: for_ring(t, 1767000311, 'olr-loader-under'); t.save(); done.append('match loading')
    else: print('SKIP: loading move: match loading has another shape')
    t = ctx.tree('ContentDownloadingDialog'); frame = one(t, 'main-frame') if t else None
    if frame is not None and ring(t) is not None:
        drop(t, ring(t)); slot(t, frame, 1767000321, 'olr-loader-under'); t.save(); done.append('update download')
    else: print('SKIP: update download has another shape')
    return ', '.join(done) or None


@patch(MATCH, 'Waiting for other players: the passing move')
def match_sync(ctx):
    t = ctx.tree('MatchSyncingPanel')
    if not t or ring(t) is None: print('SKIP: match syncing box has another shape'); return None
    for_ring(t, 1767000401, 'olr-loader-under'); t.save()
    return 'move in place of the ring'
