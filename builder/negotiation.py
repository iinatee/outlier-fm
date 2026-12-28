"""Contract and transfer talks (thread "Rework the negotiation screens"; the design the owner picked on 22 Dec 2026: "this tidied
version of FM's own page", and that evening's for "the player info on the left presented cleaner"). Imported at the end of
patches.py; styles in skin/outlier/styles/negotiation.uss, the small notes, the squad table and the verdict drawn by the plugin's
Negotiation.cs.

FM's own page: the same cards, places, order and buttons. What changes here:
 * the left cards are a little wider or narrower, so the offer has the room (layouts);
 * the player's picture stands in a band of the club's colour, FM's hover icon beside the name; under it FM's facts two by two,
   each a small caption over its figure, with FM's ability stars on the transfer card too;
 * at 21:9 the left cards of a player's talks are one panel (olr-neg-one on the page, the owner's pick of 23 Dec 2026: "Slim boxes"):
   the skin closes the gaps between them and draws one outline, each has a heading of its own (olr-np-head) and says which part of
   the panel it is (olr-np-first, -mid, -last);
 * places FM leaves empty are kept for the plugin (olr-neg-squad, olr-neg-over, olr-neg-frees, olr-neg-spent, olr-neg-score,
   olr-np-rating, olr-np-minutes, olr-np-keys, olr-nb-after-transfer, olr-nb-after-wage). They are part of the template, with their
   height set by the skin, so nothing moves when they are filled;
 * FM's own "Adjust Budgets" button, which it only has on pages a PC never shows, on the card at the bottom left.
Every class the skin needs is written into the templates (olr-neg-on on the talks' own blocks, olr-neg-tool on the page for the
tiles other screens share), so the page has its final look from its first frame.

How FM picks a layout: each composition set lists two layouts per screen size, the "-FMC" one first. The -FMC ones carry a
validator that fails on PC, so FM falls through to the older one (seen in game, dumps of 21 Dec). Outlier's layout is
written into the -FMC object with the validator taken off: it then comes first, and FM's own layout stays whole behind it.
Every tile is pinned (min = max = slot): two growing tiles over the same columns crash FM (B47).
"""
from engine import GLOBAL, GAMEWORLD, TILE_LAYOUTS, Tree, Unused, patch
import copy
import struct

# The page beside the talks panel is 21 columns by 10 rows at 3440 x 1440 with the main page list (navigation.py) at its
# left; 23 before it (pitch 82.03 UI units, gap 16.4). A pinned layout wider than the page would not be drawn whole.
# With the list collapsed (RailFold.cs) it has two more, which the one tile that is as high as the page takes.
ROWS, SPARE = 10, 2
REPORT, INFO, WAGE, TERMS = 'PortalPlayerReport', 'Contract Negotiation Other Info Block', 'Wage Budget Impact Block', 'Contract Negotiation Contents Block'
BUDGETS, PLAYING, PROMISES = 'RecruitmentBudgets', 'Playing Time', 'Contract Negotiation Promises Block'
OFFER, OFFER_TERMS = 'Transfer Offer Status Block', 'Transfer Offer Terms Block'
# FM keeps two rows for its transfer budget card, empty except when a player from another club signs: its lines are in the wage
# budget card here (contract_cards). The player's card has room for the key figures under the facts
CONTRACT_PLAN = {REPORT: (0, 0, 5, 6), INFO: (0, 6, 5, 1), WAGE: (0, 7, 5, 3), TERMS: (5, 0, 16, 10)}
STAFF_PLAN = {REPORT: (0, 0, 5, 4), INFO: (0, 4, 5, 2), WAGE: (0, 6, 5, 4), TERMS: (5, 0, 16, 10)}
PROMISES_PLAN = {REPORT: (0, 0, 5, 4), PLAYING: (0, 4, 5, 4), BUDGETS: (0, 8, 5, 2), PROMISES: (5, 0, 16, 10)}
TRANSFER_PLAN = {OFFER: (0, 0, 7, 8), BUDGETS: (0, 8, 7, 2), OFFER_TERMS: (7, 0, 14, 10)}


def _write_layout(ctx, first, older, plan, larger=None):
    """write plan into the layout FM tries first, from the tiles of FM's own layout behind it. larger: a tile that gets
    another of its own templates, as it has more room here (element -> its description, width, height)"""
    a, b = ctx.objs.get(first), ctx.objs.get(older)
    if not a or not b: print('SKIP: no', first if not a else older); return False
    ta, tb = a.read_typetree(), b.read_typetree()
    if ta['m_gridElementSet'] != tb['m_gridElementSet'] or not ta['m_validator']['m_PathID'] or tb['m_validator']['m_PathID']:
        print(f'SKIP: {first} is not the layout this was written for'); return False
    have = {}
    for t in (tb, ta):
        for g in t['m_gridComponents']: have.setdefault(g['m_elementID'], g)
    missing = [e for e in plan if e not in have]
    if missing: print(f'SKIP: {first} has no tile {missing}'); return False
    out = []
    for element, (x, y, w, h) in plan.items():
        g = copy.deepcopy(have[element]); g['m_isOptional'] = 0
        g['m_location'] = {'x': x, 'y': y, 'width': w, 'height': h}
        g['m_minSize'] = {'x': w, 'y': h}; g['m_maxSize'] = {'x': w + (SPARE if h == ROWS else 0), 'y': h}
        if element in (larger or {}):
            name, *size = larger[element]; d = ctx.objs.get(name); d = d and d.read_typetree()
            fit = [c for c in (d or {}).get('<Configurations>k__BackingField', []) if [c['Size']['x'], c['Size']['y']] == size]
            own = [i for i, c in enumerate(g['m_gridElementConfigs']) if len(fit) == 1 and c['Description'] == fit[0]['Description']]
            if len(own) != 1: print(f'SKIP: {element} has no template of {size}'); return False
            g['m_gridElementConfigs'][own[0]] = copy.deepcopy(fit[0])
        out.append(g)
    ta['m_gridComponents'] = out
    ta['m_layoutPreset'] = copy.deepcopy(tb['m_layoutPreset'])
    ta['m_validator'] = {'m_FileID': 0, 'm_PathID': 0}
    ta['m_placementBindings'] = []
    a.save_typetree(ta)
    return True


@patch(TILE_LAYOUTS, 'Contract talks: FM\'s own cards, the offer wider')
def contract_layouts(ctx):
    if ctx.aspect != '21:9': return Unused('21:9 only so far')
    older = 'ContractNegotiationGridComposition_Large'
    done = [n for n, args in {
        'terms': ('ContractNegotiationGridComposition_Large-FMC', older, CONTRACT_PLAN),
        'promises': ('ContractNegotiationPromisesGridComposition_Large-FMC', 'ContractNegotiationPromisesGridComposition_Large', PROMISES_PLAN,
                     {PLAYING: ('PlayingTimeTileDescription', 4, 4)}),   # with what the player thinks of the playing time
        # the wage budget card's place has FM's staff card there
        'staff': ('ContractNegotiationGridComposition_Large-NonPlayer-FMC', older, STAFF_PLAN, {WAGE: ('ClubAllStaffTileDescription', 4, 4)}),
    }.items() if _write_layout(ctx, *args)]
    return ', '.join(done) if len(done) == 3 else None


@patch(TILE_LAYOUTS, 'Transfer talks: FM\'s own cards, the offer wider')
def transfer_layouts(ctx):
    """a bid, a player offered or loaned out, and a player who needs no work permit: three layout sets, one page"""
    if ctx.aspect != '21:9': return Unused('21:9 only so far')
    done = [n for n in ('TransferOfferToolGridComposition-Large-FMC', 'TransferOfferToolLoanOutGridComposition-Large-FMC',
                        'TransferOfferToolNoWorkPermitGridComposition-Large') if _write_layout(ctx, n, 'TransferOfferToolGridComposition-Large', TRANSFER_PLAN)]
    return f'{len(done)} of 3 layouts' if len(done) == 3 else None


# ---------------------------------------------------------------- parts copied from one of FM's templates into another
def _use(t, src, alias):
    """let tree t place instances of the template tree src knows as alias"""
    if any(u['alias'] == alias for u in t.tt['m_Usings']): return
    t.tt['m_Usings'].append(copy.deepcopy(next(u for u in src.tt['m_Usings'] if u['alias'] == alias)))
    t.tt['m_Usings'].sort(key=lambda u: u['alias'])


def _copy(t, src, rid, parent, uid, classes=None, at=None):
    """clone an element and place it under parent (last, or at a place), with the overrides of template instances and their
    templates"""
    new = t.clone(src, rid, parent, uid, classes=classes)
    kids = t.refs[parent]['data']['m_Children']
    kids.insert(len(kids) if at is None else at, {'rid': new})
    pairs = [(rid, new)]
    while pairs:
        a, b = pairs.pop()
        d = t.refs[b]['data']
        if d.get('m_TemplateAlias') and t is not src:
            _use(t, src, d['m_TemplateAlias'])
            for o in d.get('m_SerializedDataOverride') or []:
                r = copy.deepcopy(src.refs[o['m_SerializedData']['rid']]); r['rid'] = t.rid()
                t.R.append(r); t.refs[r['rid']] = r; o['m_SerializedData'] = {'rid': r['rid']}
        pairs += list(zip(src.children(a), t.children(b)))
    return new


def _bare(t, src, rid, parent, uid, classes, name=None, at=None):
    """a copy of an element without its children"""
    kids = src.refs[rid]['data']['m_Children']; src.refs[rid]['data']['m_Children'] = []
    try: new = _copy(t, src, rid, parent, uid, classes, at)
    finally: src.refs[rid]['data']['m_Children'] = kids
    if name: t.sd(t.refs[new])['data']['name'] = name
    return new


def _box(t, parent, classes, name, uid, at=None):
    rid, _ = t.add_ve(parent, classes, name, uid)
    kids = t.refs[parent]['data']['m_Children']
    kids.insert(len(kids) if at is None else at, {'rid': rid})
    return rid


def _kind(t, rid): return (t.refs[rid].get('data') or {}).get('m_FullTypeName', '').split('.')[-1]


def _texts(t):
    for rid, r in t.refs.items():
        if _kind(t, rid) == 'SIText' and t.sd(r): yield rid, t.sd(r)['data']


def _move(t, rid, parent, at=None):
    """take an element from where it is in the template and put it under parent (last, or at a place)"""
    old = t.refs[_parent(t, rid)]['data']; old['m_Children'] = [k for k in old['m_Children'] if k['rid'] != rid]
    kids = t.refs[parent]['data']['m_Children']; kids.insert(len(kids) if at is None else at, {'rid': rid})
    t.refs[rid]['data']['m_Parent'] = {'rid': parent}
    return rid


def _off(t, rid):
    """take an element, and what is in it, off the page"""
    old = t.refs[_parent(t, rid)]['data']; old['m_Children'] = [k for k in old['m_Children'] if k['rid'] != rid]


def _text_of(t, path):
    """the first text bound straight to path"""
    for rid, d in _texts(t):
        b = d.get('TextBinding') or {}
        if b.get('m_kind') == 1 and b['m_direct']['Path']['m_path'].lower() == path.lower(): return rid
    return None


def _under(t, rid, above):
    while rid in t.refs and (t.refs[rid].get('data') or {}).get('m_Parent'):
        if rid == above: return True
        rid = _parent(t, rid)
    return False


def _label_of(t, shown): return next((rid for rid, d in _texts(t) if d.get('DebugDisplay') == shown), None)
def _parent(t, rid): return t.refs[rid]['data']['m_Parent']['rid']


# inline properties by Unity's ids (tools: fmui.PROPERTY_NAMES)
WIDTH, HEIGHT, GROW, SHRINK, FLOW = 131105, 131087, 131084, 131085, 131083
PADDING, RADIUS, FILL, OPACITY, UNDER = 262151, 262147, 458752, 458767, 131090


def _free(ctx, t, plan):
    """take values off FM's elements that it wrote into the template itself: no style sheet can beat those. plan: element ->
    the ids to take. Every one has to be there, else nothing changes and the answer is False."""
    pid = t.tt['inlineSheet']['m_PathID']
    sh = next((x for x in ctx.env.objects if x.path_id == pid), None)
    if sh is None: print('SKIP: inline styles not found'); return False
    st = sh.read_typetree(); index = {r: t.refs[r]['data'].get('m_RuleIndex', -1) for r in plan}
    users = [(x.get('data') or {}).get('m_RuleIndex', -1) for x in t.refs.values()]
    for r, ids in plan.items():
        props = st['m_Rules'][index[r]]['m_Properties'] if index[r] >= 0 and users.count(index[r]) == 1 else []
        gone = set(ids) - {q['m_Id'] for q in props}
        if gone: print('SKIP: inline values not found:', t.sd(t.refs[r])['data'].get('name'), sorted(gone)); return False
        st['m_Rules'][index[r]]['m_Properties'] = [q for q in props if q['m_Id'] not in ids]
    sh.save_typetree(st)
    return True


def _tree(ctx, name):
    """a fresh copy of a template to take parts from (never saved)"""
    objs = ctx.objs
    if name not in objs: objs = ctx.other(GAMEWORLD if ctx.objs.get('ContractTermsBlock') else GLOBAL)
    return Tree(objs[name]) if name in objs else None


def _map(t, rid, name, path, kind=None):
    """set the one mapping of a BindingRemapper"""
    d = t.sd(t.refs[rid])['data']; m = copy.deepcopy(d['Mappings'][0]); m['from'] = name; m['to'] = {'m_path': path}
    if kind: m['type'] = {'id': kind}
    d['Mappings'] = [m]


CLUB_TYPE, STARS_TYPE = 1145176067, 1398035015   # FM's own type ids of a club and of a star rating


def _tint(ctx, t, parent, uid, path, classes):
    """the club's colour behind the first children of parent: FM's own gradient from the head of its transfer card. The skin
    lays it under them."""
    status = _tree(ctx, 'TransferOfferStatusBlock')
    # a remapper of a single name, to say which club
    info = _tree(ctx, 'PlayerReportTile_4x4'); club = info.named('ClubBindingRemapper') if info else []
    band = status.named('Header') if status else []
    if len(club) != 1 or len(band) != 1: return None
    r = _bare(t, info, club[0], parent, uid, ['olr-neg-tint'] + classes, 'olr-neg-tint', 0)
    _map(t, r, 'club', path)
    _bare(t, status, band[0], r, uid + 5, ['olr-neg-tint-fill'], 'olr-neg-tint-fill')
    return r


def _adjust(ctx, t, parent, uid, classes):
    """FM's own Adjust Budgets button (it opens FM's budget window), from a page the PC never shows"""
    src = _tree(ctx, 'TransferBreakdownFinancialBlock')
    b = [r for r in src.named('AdjustBudgetsButton') if _kind(src, r) == 'SIButton'] if src else []
    if not b: return None
    return _copy(t, src, b[0], parent, uid, ['buttons-button-base-default', 'olr-neg-adjust'] + classes)


def _head(ctx, t, parent, uid, text, at=0):
    """a card's heading as a part of the one panel, shown there only"""
    return _name(ctx, t, parent, uid, text, ['olr-np-head'], at)


def _name(ctx, t, parent, uid, text, classes, at=None):
    """the name of a figure, fixed text"""
    from menus import _dash, _label
    dash, dash_at = _dash(ctx.objs if 'report-player-banner-max' in ctx.objs else ctx.other(GLOBAL))
    if dash is None: raise LookupError('no fixed text to copy for a name')
    r = _label(t, dash, dash_at, parent, uid, text, classes)
    return r if at is None else _move(t, r, parent, at)


def _part(ctx, t, which, card=None):
    """which part of the one panel this card is: first, mid or last. card: the element with its outline, FM's root element if none"""
    if ctx.aspect != '21:9': return   # no such panel: the cards keep their places
    for c in ('olr-np', 'olr-np-' + which): t.add_class(card or _scope(t), c)


UID, SUID, TUID, RUID = 1770000000, 1772000000, 1771000000, 1773000000


# ---------------------------------------------------------------- the page itself, and the tiles it shares with other screens
@patch(GAMEWORLD, 'Talks pages: named for the skin')
def talks_pages(ctx):
    c, o = ctx.tree('ContractNegotiationToolTemplate'), ctx.tree('TransferOfferTool')
    grids = [r for n in ('contract-promises-grid-layout', 'contract-negotiation-grid-layout', 'grid-layout') for r in (c.named(n) if c else [])]
    page = o.named('MultiGridTemplate') if o else []
    if len(grids) != 3 or len(page) != 1: print('SKIP: talks pages not found'); return None
    # Outlier's places for the cards are 21:9 only, and so is the panel made of them. A staff member's page keeps its cards.
    wide = ctx.aspect == '21:9'
    for r in grids:
        c.add_class(r, 'olr-neg-tool')
        if wide and c.sd(c.refs[r])['data'].get('name') != 'grid-layout': c.add_class(r, 'olr-neg-one')
    o.add_class(page[0], 'olr-neg-tool')
    if wide: o.add_class(page[0], 'olr-neg-one')
    c.save(); o.save()
    return '3 contract pages, 1 transfer page' + (', the left cards one panel' if wide else '')


@patch(GAMEWORLD, 'Talks pages: adjust budgets from the recruitment budgets card')
def budgets_card(ctx):
    """the figures get names for the skin, and FM's button joins them; it shows on the talks pages only"""
    t = ctx.tree('RecruitmentBudgetsTile_4x2')
    first = _label_of(t, 'Transfer') if t else None
    if first is None: print('SKIP: recruitment budgets card not found'); return None
    row = _parent(t, _parent(t, first)); lst = _parent(t, row)
    rows = [row] + [r for r in t.children(lst) if _kind(t, r) in ('VisualElement', 'SIVisible') and r != row]
    if len(t.children(lst)) != 4 or len(rows) != 3: print('SKIP: recruitment budgets card is not the layout this was written for'); return None
    t.add_class(lst, 'olr-nb-list')
    for i, r in enumerate(rows):
        for k in ['olr-neg-fact'] + ['olr-neg-odd'] * (i % 2): t.add_class(r, k)
        names = [x for x, d in _texts(t) if _under(t, x, r) and d.get('DebugDisplay') in ('Transfer', 'Wage (p/w)', 'Scouting')]
        if len(names) != 1: print('SKIP: a budget without a name'); return None
        t.add_class(names[0], 'olr-neg-cap')
    # what a card of this size does without: FM's icons, "Available" three times, the lines between
    extra = [r for r, x in t.refs.items() if any((c.startswith('game-concepts-') and c.endswith('_small')) for c in (x.get('data') or {}).get('m_Classes') or [])]
    extra += [r for r, d in _texts(t) if d.get('DebugDisplay') == 'Available']
    extra += [r for r in t.refs if (t.refs[r].get('data') or {}).get('m_TemplateAlias') == 'layout-divider-solid-horizontal']
    if len(extra) != 8: print('SKIP: recruitment budgets card has', len(extra), 'parts to hide, not 8'); return None
    for r in extra: t.add_class(r, 'olr-nb-extra')
    if _adjust(ctx, t, lst, RUID, ['olr-neg-only']) is None: print('SKIP: no adjust budgets button to copy'); return None
    _part(ctx, t, 'last'); _head(ctx, t, lst, RUID + 40, 'Recruitment Budgets')
    # under the transfer and the wage budget: what the offer leaves of it (filled by the plugin on the transfer page)
    for i, n in enumerate(('olr-nb-after-transfer', 'olr-nb-after-wage', 'olr-nb-after-rest')): _box(t, rows[i], ['olr-neg-only'], n, RUID + 60 + 5 * i)
    t.save()
    return '3 budgets, 1 button, 3 places'


@patch(GAMEWORLD, 'Talks pages: the playing time card as a part of the panel')
def playing_card(ctx):
    """FM keeps what it expects of the player at the foot of the card, far from what was agreed, and lines between the rest. In the
    panel all three playing times stand together, FM's row of dots (every playing time from the least to the most, with a ring at
    what was agreed) is the line under them, and the player's view follows."""
    t = ctx.tree('PlayerReportPlayingTimeTile_4x4'); rows = [r for r in t.with_class('flex-grow-class') if _kind(t, r) == 'ComponentElement'] if t else []
    kids = t.children(rows[0]) if rows else []; seen = [r for r in kids if t.refs[r]['type']['class'] != 'UxmlObjectAsset']
    if len(rows) != 1 or len(seen) != 3: print('SKIP: playing time card is not the layout this was written for'); return None
    lines = [r for r in t.refs if (t.refs[r].get('data') or {}).get('m_TemplateAlias') == 'layout-divider-solid-horizontal']
    now, rest = (t.children(seen[0]) + [None, None])[:2]
    inner = [r for r in lines if r != seen[1]]
    if len(lines) != 2 or len(inner) != 1 or _kind(t, seen[2]) != 'SIText' or rest is None or not _under(t, inner[0], rest) or len(t.children(rest)) != 3: print('SKIP: playing time card parts not found'); return None
    if ctx.aspect == '21:9':
        # what he has, what was agreed and what he expects, a line each like the facts over them: FM's sentences ("Agreed: ...")
        # as a name and a figure
        top, agreed = (t.children(now) + [None, None])[:2]; what = _text_of(t, 'contract.ActualPlayingTime.DisplayValue')
        if agreed is None or what is None or not _under(t, what, top): print('SKIP: playing time card has no line for what he has now'); return None
        if not _free(ctx, t, {top: (UNDER,)}): return None
        t.add_class(top, 'olr-neg-fact'); _name(ctx, t, top, RUID + 3010, 'Now', ['olr-np-only', 'olr-neg-cap'], 0)
        src = _tree(ctx, 'PlayerReportPlayingTimeTile_4x4')
        for i, (name, path) in enumerate((('Agreed', 'contract.AgreedPlayingTime.DisplayValue'), ('Expected', 'contract.ExpectedPlayingTimeNextFiveMatches.DisplayValue'))):
            r = _box(t, now, ['olr-neg-fact', 'olr-np-only'] + ([] if i else ['olr-neg-odd']), 'olr-np-' + name.lower(), RUID + 3020 + 10 * i)
            _name(ctx, t, r, RUID + 3021 + 10 * i, name, ['olr-neg-cap'])
            d = t.sd(t.refs[_copy(t, src, what, r, RUID + 3022 + 10 * i, ['sitext-hover-cursor'])])['data']; d['TextBinding']['m_direct']['Path']['m_path'] = path
        dots, view = [r for r in t.children(rest) if r != inner[0]]
        for r, ks in ((rest, ['olr-np-rest']), (dots, ['olr-neg-fact', 'olr-neg-odd']), (view, ['olr-np-view'])):
            for k in ks: t.add_class(r, k)
        for r in lines + [seen[2], agreed]: t.add_class(r, 'olr-nb-extra')
    _part(ctx, t, 'mid')
    _head(ctx, t, rows[0], RUID + 3000, 'Playing Time', at=kids.index(seen[0]))
    t.save()
    return 'heading, 3 playing times together'


@patch(GAMEWORLD, 'Talks pages: the player report with a band of the club\'s colour')
def report_card(ctx):
    """names for the skin on FM's player and staff reports, with the club's colour and FM's hover icon, on the talks pages only"""
    names = _tree(ctx, 'PlayerNameCell16pxBold'); done = []
    hover = [r for r in names.refs if _kind(names, r) == 'SIVisible'] if names else []
    for tile, path, uid in (('PlayerReportTile_4x4', 'Person.Club', RUID + 1000), ('NonPlayerReportTile_4x4', 'Person.Club', RUID + 2000)):
        t = ctx.tree(tile); player = tile.startswith('Player')
        pic = [r for r in t.refs if 'thumbn' in ((t.refs[r].get('data') or {}).get('m_TemplateAlias') or '')] if t else []
        name = _text_of(t, 'Person.Name') if t else None
        if len(pic) != 1 or name is None: print('SKIP: report card not as expected:', tile); return None
        side = _parent(t, pic[0]) if player else pic[0]
        band = _parent(t, side); body = _parent(t, band)
        t.add_class(band, 'olr-nr-band'); t.add_class(side, 'olr-nr-pic'); t.add_class(name, 'olr-nr-name'); t.add_class(body, 'olr-nr-body')
        who = next(r for r in t.children(band) if r != side); t.add_class(who, 'olr-nr-who')
        if player:   # its two lines: positions and country, age and club
            lines, marks = [r for n in ('FirstRowDesc', 'nationality_club_frame') for r in t.named(n)], [r for n in ('NationBindingRemapper', 'ClubBindingRemapper') for r in t.named(n)]
            if len(lines) != 2 or len(marks) != 2 or len(t.children(who)) != 2: print('SKIP: report card lines not found'); return None
            for r in lines: t.add_class(r, 'olr-nr-line')
            for r in marks: t.add_class(r, 'olr-nr-mark')
            age = t.named('AgeEtc')
            # the skin gives other screens these back (negotiation.uss, "as FM has them")
            if len(age) != 1 or not _free(ctx, t, {side: (WIDTH, HEIGHT, FILL, RADIUS), age[0]: (GROW,)}): return None
        lst = [r for r in t.children(body) if _kind(t, r) == 'VisualElement' and r != band][-1]
        rows = [r for r in t.children(lst) if _kind(t, r) == 'VisualElement']
        if len(rows) not in (3, 5): print('SKIP: report card has', len(rows), 'rows'); return None
        t.add_class(lst, 'olr-nr-list')
        if player:   # its facts one a line, with a place for the data score (Outlier's) under them
            caps = [next((r for r, d in _texts(t) if _under(t, r, x)), None) for x in rows]; image = t.named('ContractImage')
            if None in caps or len(image) != 1: print('SKIP: report card rows not as expected'); return None
            if not _free(ctx, t, {lst: (FLOW,), **{r: (HEIGHT, PADDING, RADIUS, FILL) for r in rows}}): return None
            t.add_class(lst, 'olr-neg-facts')
            # in a box, which is what goes: FM shows this picture by an inline style, and it lay over the wage (0.10.22)
            home = _parent(t, image[0]); at = t.children(home).index(image[0])
            _move(t, image[0], _box(t, home, ['olr-nb-extra'], 'olr-neg-contract', uid + 205, at=at))
            for i, (r, c) in enumerate(zip(rows, caps)):
                for k in ['olr-nr-row', 'olr-neg-fact'] + (['olr-nr-odd', 'olr-neg-odd'] if i % 2 else []): t.add_class(r, k)
                t.add_class(c, 'olr-neg-cap')
            _box(t, lst, ['olr-neg-fact', 'olr-neg-odd', 'olr-neg-only'], 'olr-neg-score', uid + 200)
            # in the one panel: two facts more, and under them the key figures on the page of terms
            _box(t, lst, ['olr-neg-fact', 'olr-np-only'], 'olr-np-rating', uid + 210)
            _box(t, lst, ['olr-neg-fact', 'olr-neg-odd', 'olr-np-only'], 'olr-np-minutes', uid + 215)
            _box(t, body, ['olr-np-only', 'olr-np-keys'], 'olr-np-keys', uid + 220); _part(ctx, t, 'first')
        if _tint(ctx, t, band, uid, path, ['olr-neg-only']) is None: print('SKIP: no club colour to copy'); return None
        if player:
            if len(hover) != 1: print('SKIP: no hover icon to copy'); return None
            # in a box of its own: FM shows and hides its element by an inline style, which no class can undo
            _copy(t, names, hover[0], _box(t, _parent(t, name), ['olr-neg-only', 'olr-nr-hover'], 'olr-nr-hover', uid + 100), uid + 110)
        t.save(); done.append(f'{tile} {len(rows)} rows')
    return ', '.join(done)


# ---------------------------------------------------------------- the talks' own blocks
def _scope(t):
    """the block's outermost element that isn't the template itself"""
    return next(r for r in t.refs if _kind(t, r) in ('BindingExpect', 'ComponentElement'))


_N = 'negotiation.ContractNegotiation'
# FM's name for it: the budget left before the deal, and with it; the yearly rise; what players with that playing time earn
CONTRACT_FIGURES = (('olr-fig-before', _N + 'RemainingWageBudget'), ('olr-fig-after', _N + 'RemainingWageBudgetWithContract'), ('olr-fig-rise', _N + 'YearlyWageRise'),
                    ('olr-fig-average', _N + 'AverageWageForPlayingTime'),
                    # what the new contract takes of the wage budget and what the present one does; for a player from another club the
                    # transfer budget, what the deal takes of it now, what is left then, and what it costs later
                    ('olr-fig-takes', _N + 'WageBudgetContribution'), ('olr-fig-present', _N + 'ExistingWageContribution'), ('olr-fig-funds', _N + 'CurrentTransferBudget'),
                    ('olr-fig-fees', _N + 'TransferCostCurrentSeason'), ('olr-fig-left', _N + 'RemainingTransferBudget'), ('olr-fig-later', _N + 'TransferCostFuture'))


def _figures(ctx, t, parent, names, uid):
    """texts for the plugin to read: FM writes the amounts, in the player's own currency and pay period, into elements nobody
    sees. names: element name -> path of the text."""
    box = _box(t, parent, ['olr-neg-figures'], 'olr-neg-figures', uid)
    _lines(ctx, t, box, names, uid + 5)
    return box


def _lines(ctx, t, parent, names, uid):
    src = _tree(ctx, 'ContractNegotiationWageBudgetImpactBlock_4x2'); text = _text_of(src, _N + 'WageBudgetContribution')
    for i, (name, path) in enumerate(names):
        r = _copy(t, src, text, parent, uid + 5 * i, ['olr-neg-figure'])
        d = t.sd(t.refs[r])['data']; d['name'] = name; d['TextBinding']['m_direct']['Path']['m_path'] = path


PERSON_TYPE = 1145176065   # FM's own type id of a person
PERSON_FIGURES = (('olr-fig-name', 'player.name'), ('olr-fig-now', 'Person.FullContract.Wage.DisplayValue'), ('olr-fig-end', 'Person.FullContract.EndDateShortText'),
                  ('olr-fig-club', 'club.name'))


def _who(ctx, t, box, uid):
    """who the talks are about, for the plugin, in a box of figures: the name, the present wage, the day the present contract
    ends and the club. The element round them, olr-neg-scope, is where the plugin asks FM for the rest."""
    info = _tree(ctx, 'PlayerReportTile_4x4'); club = info.named('ClubBindingRemapper') if info else []
    if len(club) != 1: return None
    r = _bare(t, info, club[0], box, uid, ['olr-neg-figure'], 'olr-neg-scope')
    _map(t, r, 'person', 'player', PERSON_TYPE)
    d = t.sd(t.refs[r])['data']; m = copy.deepcopy(d['Mappings'][0]); m['from'] = 'club'; m['to'] = {'m_path': 'player.club'}; m['type'] = {'id': CLUB_TYPE}
    d['Mappings'].append(m)
    _lines(ctx, t, r, PERSON_FIGURES, uid + 5)
    return r


@patch(GLOBAL, 'Contract talks: the offer, with a place for the squad table')
def contract_offer(ctx):
    done = []
    for name, club, foot_at in (('ContractTermsBlock', 'player.ContractClub', UID), ('ContractPromisesBlock', 'player.ContractClub', UID + 1000)):
        t = ctx.tree(name)
        bars = t.with_class('frames-terms-block-top-bar') if t else []
        body = t.with_class('frames-contract-negotiations-contract-terms') if t else []
        if len(body) == 1 and len(t.children(body[0])) == 1: body = t.children(body[0])   # the terms have one more frame round them
        if len(bars) != 1 or len(body) != 1 or len(t.children(body[0])) != 2: print('SKIP:', name, 'is not the layout this was written for'); return None
        t.add_class(_scope(t), 'olr-neg-on')
        t.add_class(t.children(body[0])[0], 'olr-neg-body'); t.add_class(t.children(body[0])[1], 'olr-neg-foot')
        _box(t, body[0], ['olr-neg-squad', 'olr-neg-squad-contract'], 'olr-neg-squad', foot_at, at=1)
        if _tint(ctx, t, bars[0], foot_at + 100, club, []) is None: print('SKIP: no club colour to copy'); return None
        box = _figures(ctx, t, _parent(t, bars[0]), CONTRACT_FIGURES if name == 'ContractTermsBlock' else (), foot_at + 200)
        if _who(ctx, t, box, foot_at + 300) is None: print('SKIP: no scope to copy'); return None
        t.save(); done.append(name)
    return ', '.join(done)


def _title(t, shown):
    """a card's own title in capitals, as FM's tiles have theirs (USS can't change case)"""
    rid = _label_of(t, shown)
    if rid is None: return None
    d = t.sd(t.refs[rid])['data']; d['TextCase'] = 1; d['TextCase_UxmlAttributeFlags'] = 1
    t.add_class(rid, 'olr-neg-title')
    frame = t.named('title-area-frame')
    if len(frame) == 1: t.add_class(frame[0], 'olr-neg-title-bar')
    return rid


@patch(GLOBAL, 'Contract talks: other information and the wage budget')
def contract_cards(ctx):
    info, wage = ctx.tree('ContractNegotiationOtherInfoBlock_4x2'), ctx.tree('ContractNegotiationWageBudgetImpactBlock_4x2')
    cost = _tree(ctx, 'ContractNegotiationTransferBudgetImpactBlock_4x2'); cond = _tree(ctx, 'RecruitmentBudgetsTile_4x2')
    if not info or not wage or not cost or not cond: print('SKIP: contract cards not found'); return None
    if not _title(info, 'Other Information') or not _title(wage, 'Wage Budget Impact'): print('SKIP: contract cards have no title'); return None
    frame = info.children(info.named('contents')[0]) if len(info.named('contents')) == 1 else []
    if len(frame) != 1 or len(info.children(frame[0])) != 8: print('SKIP: other information is not the layout this was written for'); return None
    info.add_class(frame[0], 'olr-neg-info')
    for r in info.children(frame[0]): info.add_class(r, 'olr-neg-kv')
    if not _free(ctx, info, {info.named('contents')[0]: (PADDING, OPACITY), info.named('title-area-frame')[0]: (PADDING, OPACITY), frame[0]: (FLOW,)}): return None
    top = [_parent(t, t.named('title-area-frame')[0]) for t in (info, wage)]
    info.add_class(_scope(info), 'olr-neg-on'); _part(ctx, info, 'mid'); _head(ctx, info, top[0], UID + 3200, 'Other Information'); info.save()

    wage.add_class(_scope(wage), 'olr-neg-on'); _part(ctx, wage, 'last'); _head(ctx, wage, top[1], UID + 3210, 'Wage Budget Impact')
    def lines(t, paths):
        """the rows of a budget card: the element that holds a label and its amount, whatever FM wraps it in"""
        out = []
        for p in paths:
            x = _text_of(t, _N + p)
            if x is None: return None
            out.append(_parent(t, x))
        return out
    mine = lines(wage, ('WageBudgetContribution', 'ExistingWageContribution', 'AverageWageForPlayingTime', 'RemainingWageBudget'))
    theirs = lines(cost, ('TransferCostCurrentSeason', 'CurrentTransferBudget', 'RemainingTransferBudget', 'TransferCostFuture'))
    title = _label_of(cost, 'Transfer Budget Impact'); hide = [r for r in cond.refs if _kind(cond, r) == 'SIVisible']
    box = wage.named('contents')
    if not mine or not theirs or title is None or len(hide) != 1 or len(box) != 1: print('SKIP: budget cards are not the layout this was written for'); return None
    # (free to shrink: with a transfer's lines under them the rows close up a little)
    if not _free(ctx, wage, {box[0]: (PADDING, OPACITY, SHRINK), wage.named('title-area-frame')[0]: (PADDING, OPACITY)}): return None
    # one list of rows. The plugin puts those away that say the same as what it draws over them (by these names)
    def named(t, r, name): t.sd(t.refs[r])['data']['name'] = name
    lst = _box(wage, box[0], ['olr-neg-list'], 'olr-neg-list', UID + 3000, at=0)
    for r, n in zip(mine, ('olr-nb-cost', 'olr-nb-present', 'olr-nb-average', 'olr-nb-remaining')): named(wage, r, n)
    for i, r in enumerate(mine):
        old = wage.refs[_parent(wage, r)]['data']; old['m_Children'] = [k for k in old['m_Children'] if k['rid'] != r]
        d = wage.refs[r]['data']; d['m_Parent'] = {'rid': lst}; d['m_Classes'] = ['olr-neg-kv'] + (['olr-neg-odd'] if i % 2 else [])
        wage.refs[lst]['data']['m_Children'].append({'rid': r})
    _box(wage, box[0], ['olr-neg-frees'], 'olr-neg-frees', UID + 3010, at=0)
    # a player from another club: what his signing takes from the transfer budget
    # (in a box of its own, which the skin takes off the staff page: FM has no such card there)
    far = _box(wage, box[0], ['olr-neg-far', 'flex-grow-class', 'margin-bottom-global-gap-regular'], 'olr-neg-far', UID + 3015, at=2)
    away = _bare(wage, cond, hide[0], far, UID + 3020, ['olr-neg-away', 'flex-grow-class'], 'olr-neg-away')
    wage.sd(wage.refs[away])['data']['Binding']['m_direct']['Path']['m_path'] = 'player.IsAtTeam'
    _copy(wage, cost, title, away, UID + 3030, ['olr-neg-sub'])
    _box(wage, away, ['olr-neg-spent'], 'olr-neg-spent', UID + 3035)
    for i, (r, n) in enumerate(zip(theirs, ('olr-nb-fees', 'olr-nb-funds', 'olr-nb-left', 'olr-nb-later'))):
        named(wage, _copy(wage, cost, r, away, UID + 3040 + 10 * i, ['olr-neg-kv'] + (['olr-neg-odd'] if i == 1 else [])), n)   # (the last stands beside the button)
    if _adjust(ctx, wage, box[0], UID + 3100, []) is None: print('SKIP: no adjust budgets button to copy'); return None
    # what is left of FM's own frames is empty
    keep = {lst, far} | {r for r in wage.children(box[0]) if 'olr-neg-frees' in (wage.refs[r]['data'].get('m_Classes') or []) or _kind(wage, r) == 'SIButton'}
    wage.refs[box[0]]['data']['m_Children'] = [k for k in wage.refs[box[0]]['data']['m_Children'] if k['rid'] in keep]
    wage.save()
    return 'other information; 4 wage rows, 4 transfer rows for a new player, 1 button'


def _beside(aspect, lines):
    """the facts of the transfer card as they stand on its lines: two on one where the card is 557 wide, one where it is 312 (16:9)"""
    return [(r,) for pair in lines for r in pair] if aspect == '16:9' else list(lines)


@patch(GLOBAL, 'Transfer talks: the player\'s card')
def transfer_card(ctx):
    """FM's card: the picture without its circle, larger, on the club's colour, with the club and the country in the band; under it
    FM's own facts, a name and a figure, two to a line, and FM's ability stars from its player report; then the director's
    notes, which have the room to stand in full."""
    from menus import _dash, _label
    t, tile = ctx.tree('TransferOfferStatusBlock'), _tree(ctx, 'PlayerReportTile_4x4')
    dash, dash_at = _dash(ctx.objs)
    if not t or not tile or dash is None: print('SKIP: transfer card not found'); return None
    one = {n: t.named(n) for n in ('Header', 'PlayerNameFrame', 'PlayerPortrait', 'ContentFrame', 'TransferStatusFrame', 'TransferStatusHeading', 'TransferStatusRow', 'Frame_InterestedClubs',
                                   'DividerHorizontal1', 'PlayerInfoHeading', 'PlayerInfoContent', 'ClubRow', 'NationalityRow', 'PositionsRow', 'WageRow', 'ContractExpiryRow', 'TransferValueRow')}
    pic = [r for r in tile.refs if 'thumbn' in ((tile.refs[r].get('data') or {}).get('m_TemplateAlias') or '')]
    if any(len(r) != 1 for r in one.values()) or len(pic) != 1: print('SKIP: transfer card is not the layout this was written for'); return None
    one = {n: r[0] for n, r in one.items()}
    pairs = {n: t.children(one[n]) for n in ('ClubRow', 'NationalityRow', 'PositionsRow', 'WageRow', 'ContractExpiryRow', 'TransferValueRow')}   # label, figure
    # FM's star ratings: the label, the rating's template, what it shows
    ratings, club = [r for r in tile.refs if (tile.refs[r].get('data') or {}).get('m_TemplateAlias') == 'stats-star-ratings'], tile.named('ClubBindingRemapper')
    stars = list(zip((_label_of(tile, 'Current Ability'), _label_of(tile, 'Potential Ability')), ratings, ('Person.CurrentAbilityStarRange', 'Person.PotentialAbilityStarRange')))
    if any(len(k) != 2 or _kind(t, k[0]) != 'SIText' for k in pairs.values()) or len(ratings) != 2 or None in stars[0] + stars[1] or len(club) != 1: print('SKIP: transfer card rows not found'); return None
    # (the frame under the picture keeps FM's own "fill the card": without it FM's engine gives the rows no height at all)
    if not _free(ctx, t, {**{one[n]: (HEIGHT,) for n in list(pairs) + ['TransferStatusRow']}, one['Header']: (HEIGHT,)}): return None
    t.add_class(_scope(t), 'olr-neg-on'); t.add_class(one['Header'], 'olr-neg-band')
    card = _parent(t, one['Header']); t.add_class(card, 'olr-neg-on'); _part(ctx, t, 'first', card)
    _off(t, one['PlayerPortrait'])
    _copy(t, tile, pic[0], one['Header'], TUID, ['olr-neg-pic'], 0)
    home = _box(t, one['PlayerNameFrame'], ['olr-neg-from'], 'olr-neg-from', TUID + 60)
    for n in ('ClubRow', 'NationalityRow'): _move(t, pairs[n][1], home)
    # the facts
    facts = one['PlayerInfoContent']; t.refs[facts]['data']['m_Classes'] = ['olr-neg-facts']
    clubs = _box(t, facts, [], 'olr-neg-interest', TUID + 70)
    _label(t, dash, dash_at, clubs, TUID + 80, 'Interest', ['olr-neg-cap']); _move(t, one['Frame_InterestedClubs'], clubs)
    _move(t, one['TransferStatusHeading'], one['TransferStatusRow'], 0)
    able = []
    for i, (label, rating, path) in enumerate(stars):
        r = _box(t, facts, [], 'olr-neg-able', TUID + 90 + 30 * i); able.append(r)
        _copy(t, tile, label, r, TUID + 95 + 30 * i)
        m = _bare(t, tile, club[0], r, TUID + 100 + 30 * i, [], 'olr-neg-stars'); _map(t, m, 'starrating', path, STARS_TYPE)
        _copy(t, tile, rating, m, TUID + 105 + 30 * i)
    # two by two on one line, as in the player's header; what can be long has a line of its own. FM's card at 16:9 is 312 wide, not
    # 557: one to a line, as on the contract pages (run of 0.48.2 at 16:9, 28 Dec 2026: the stars lay over the next fact's name)
    ours = [_box(t, facts, [], n, TUID + 170 + i) for i, n in enumerate(('olr-neg-score', 'olr-np-rating'))]   # Outlier's: data score and average rating
    lines = ((one['TransferValueRow'], one['WageRow']), (one['ContractExpiryRow'], clubs), able, ours, (one['PositionsRow'],), (one['TransferStatusRow'],))
    for i, pair in enumerate(_beside(ctx.aspect, lines)):   # (ten at most: the numbers up to TUID + 169)
        line = _box(t, facts, ['olr-neg-fact', 'olr-neg-pair'] + ['olr-neg-odd'] * (i % 2), 'olr-neg-pair', TUID + 160 + i)
        for k, r in enumerate(pair): _move(t, r, line); t.refs[r]['data']['m_Classes'] = ['olr-ov-cell'] + ['olr-ov-next'] * k
    caps = [pairs[n][0] for n in ('TransferValueRow', 'WageRow', 'ContractExpiryRow', 'PositionsRow')] + [one['TransferStatusHeading']]
    caps += [next(r for r, _ in _texts(t) if _under(t, r, a)) for a in able]
    for r in caps: t.refs[r]['data']['m_Classes'] = ['olr-neg-cap']
    for n in ('ClubRow', 'NationalityRow', 'TransferStatusFrame', 'DividerHorizontal1', 'PlayerInfoHeading'): _off(t, one[n])
    # the notes under them
    notes = ctx.tree('TransferOfferInformationBlock')
    inner, over = notes.named('TransferOfferOtherInformation_Horizontal'), notes.named('title-area-frame')
    titles = notes.named('offer-information-title') + notes.named('offer-information-title-2')
    if len(inner) != 1 or len(over) != 1 or len(titles) != 2: print('SKIP: transfer notes are not the layout this was written for'); return None
    if not _free(ctx, notes, {inner[0]: (PADDING,), over[0]: (OPACITY,)}): return None
    for r in titles: notes.add_class(r, 'olr-neg-notes')
    notes.save(); t.save()
    return f'picture, club and country on the band, {len(caps) + 1} facts and 2 of ours, notes'


@patch(GLOBAL, 'Transfer talks: a term\'s fields in one box')
def transfer_row(ctx):
    """a term can have a choice and an amount, or a date: together they are as wide as every other field on the page"""
    t = ctx.tree('TransferOfferClauseItem'); row = t.named('frames-contract-terms') if t else []
    names = ('left-right-list-visible', 'value-list-visible', 'secondary-value-list-visible', 'cash-list-visible')
    fields = [r for n in names for r in t.named(n)] if t else []
    # a date is one element deeper, in a box that stands there without one too
    dates = [r for n in ('start-date-selector-visible', 'end-date-selector-visible') for r in t.named(n)] if t else []
    if len(row) != 1 or len(fields) != 4 or len(dates) != 2 or any(_parent(t, r) != row[0] for r in fields + [_parent(t, d) for d in dates]): print('SKIP: a transfer term is not the layout this was written for'); return None
    box = _box(t, row[0], ['olr-neg-fields'], 'olr-neg-fields', TUID + 400, at=t.children(row[0]).index(fields[0]))
    for r in dates + fields: _move(t, r, box)
    t.save()
    return '4 fields, 2 dates'


# The parts of a term's row that one rule each is for, by a class of our own: ids would cost the skin a selector each, and FM's
# name for the row is 64 letters long. end: its margin goes, so every field ends on one line. wide: it takes the room the box of
# fields has. next: it comes after another field. bin: it stands behind the fields. box: the row's fields, as wide as every other.
ROW = 'frames-contract-terms-fill-no-boxes-2-icon-yes-lock-yes-bin-no'
ENDS = ('button-1-frame', 'button-2-frame', 'EndDateSelector', 'end-date-selector', 'left-right-list-frame', 'value-list-frame', 'cash-list-frame')
BIN, BIN_HERE = 'buttons-controls-pc-default-97--unpacked', 'remove-button-visible'
TERMS = {
    'ContractNegotiationItem': {'bin': (BIN,)},
    'ContractNegotiationCashItem': {'bin': (BIN,)},
    'ContractNegotiationAddOnItem': {'bin': (BIN,), 'box': ('RightFrame',), 'next': ('button-2-visible',),
                                     'wide': ('end-date-selector-visible', 'button-1-visible', 'inputs-combobox-default-default-65')},
    'ContractNegotiationPromisesItem': {},
    'ContractNegotiationPromisesAddOnItem': {'bin': (BIN,)},
    'ContractNegotiationPromisesAddOnItem_FMC': {'bin': (BIN_HERE,)},
    'ContractNegotiationFuturePlayingTimeItem': {'bin': (BIN, 'remove-target-visible')},
    'TransferOfferClauseItem': {'bin': (BIN_HERE,), 'next': ('secondary-value-list-visible', 'cash-list-visible'),
                                'wide': ('start-date-selector-visible', 'end-date-selector-visible', 'left-right-list-visible', 'value-list-visible',
                                         'secondary-value-list-visible', *(f'inputs-combobox-default-default-base-{n}' for n in (64, 65, 66)))},
    'TransferOfferClauseItemSimple': {'bin': (BIN_HERE,), 'box': ('RightFrame',)},
    'TransferOfferClauseItemSecondaryProperty': {'bin': (BIN_HERE,)},
    'TransferOfferClauseItemValueProperty': {'bin': (BIN_HERE,)},
    'TradeOfferAsset': {},
}


def _terms(ctx, plans):
    """name the parts of these rows for the skin"""
    done = []
    for name, plan in plans.items():
        t = ctx.tree(name); rows = t.with_class(ROW) if t else []
        parts = {k: [t.named(n) for n in names] for k, names in plan.items()} if t else {}
        if len(rows) != 1 or any(len(f) != 1 for fs in parts.values() for f in fs): print('SKIP:', name, 'is not the row this was written for'); continue
        t.add_class(rows[0], 'olr-nf-row')
        for n in ENDS:
            for r in t.named(n): t.add_class(r, 'olr-nf-end')
        for k, fs in parts.items():
            for f in fs: t.add_class(f[0], 'olr-neg-fields' if k == 'box' else 'olr-nf-' + k)
        t.save(); done.append(name)
    return f'{len(done)} kinds of row' if done else None


@patch(GLOBAL, 'Talks: the parts of a term\'s row')
def term_rows(ctx): return _terms(ctx, TERMS)


@patch(GAMEWORLD, 'Talks: the parts of an exchange player\'s row')
def exchange_row(ctx): return _terms(ctx, {'TransferOfferExchangePlayerRow-FMC': {'bin': (BIN_HERE,)}})


@patch(GLOBAL, 'Transfer talks: the offer, with a place for the squad table')
def transfer_offer(ctx):
    """the place is part of the transfer page: a loan has twice the rows, and shows them without it"""
    from rework import STATIC_GRADIENT
    t, info = ctx.tree('TransferOfferTermsBlock'), _tree(ctx, 'PlayerReportTile_4x4'); money = _tree(ctx, 'RecruitmentBudgetsTile_4x2')
    body, foot = (t.named('binding-variables'), t.named('ContainerActions')) if t else ([], [])
    bars = [r for r in t.with_class('frames-terms-block-top-bar')] if t else []
    cost = t.named('Text_TransferCostValue') if t else []
    club = info.named('ClubBindingRemapper') if info else []; budget = _label_of(money, '\u00a3118.3M') if money else None
    sales = _tree(ctx, 'TransferBudgetTile_4x4'); kept = sales.named('RevenueValue') if sales else []
    if not (len(body) == len(foot) == len(bars) == len(cost) == len(club) == len(kept) == 1) or budget is None:
        print('SKIP: transfer offer is not the layout this was written for'); return None
    t.add_class(_scope(t), 'olr-neg-on')
    page = t.named('transfer-offer-contents')
    if len(page) != 1 or [t.sd(t.refs[r])['data'].get('name') for r in t.children(page[0])] != ['transfer-offer-scroll']: print('SKIP: the transfer page is not the layout this was written for'); return None
    tabs = [_parent(t, r) for n in ('transfer-offer-button', 'loan-offer-button') for r in t.named(n)]
    kinds = t.named('offer-type-buttons-frame')
    if len(tabs) != 2 or len(kinds) != 1: print('SKIP: transfer and loan buttons not found'); return None
    if not _free(ctx, t, {bars[0]: (FILL,), kinds[0]: (HEIGHT,), foot[0]: (GROW,)}): return None
    for r in tabs: t.add_class(r, 'olr-neg-tab')
    _box(t, page[0], ['olr-neg-squad', 'olr-neg-squad-transfer'], 'olr-neg-squad', TUID + 200)
    if _tint(ctx, t, bars[0], TUID + 210, 'transferoffer.OfferTeam.club', []) is None: print('SKIP: no club colour to copy'); return None
    # beside what the offer costs: what it is over the budget by (filled by the plugin)
    row = _parent(t, cost[0]); _box(t, row, ['olr-neg-over'], 'olr-neg-over', TUID + 220)
    ends = [r for n in ('Text_TransferCostValue', 'Text_LoanCostValue', 'Text_TotalCostValue') for r in t.named(n)]
    if len(ends) != 3: print('SKIP: the costs under the offer not found'); return None
    for r in ends: t.add_class(r, 'olr-neg-end')
    # our transfer budget, for the plugin (the buying club's too, should the first not answer), and the part of a sale it gets
    box = _box(t, body[0], ['olr-neg-figures'], 'olr-neg-figures', TUID + 230)
    for i, (name, path) in enumerate((('olr-fig-budget', 'human.Club'), ('olr-fig-budget-buyer', 'transferoffer.BuyingTeam.Club'))):
        r = _bare(t, info, club[0], box, TUID + 240 + 20 * i, ['olr-neg-figure'], name); _map(t, r, 'club', path)
        _copy(t, money, budget, r, TUID + 245 + 20 * i, ['olr-neg-figure'])
        if i == 0: t.sd(t.refs[_copy(t, sales, kept[0], r, TUID + 250, ['olr-neg-figure'])])['data']['name'] = 'olr-fig-keeps'
    if _who(ctx, t, box, TUID + 300) is None: print('SKIP: no scope to copy'); return None
    # the purple band behind Undo and Revert: two colours written into the layout
    n = 0
    for r in t.R:
        f = (r.get('data') or {}).get('BindGradientFunc')
        if not isinstance(f, dict) or f['m_target']['m_guid'] != STATIC_GRADIENT: continue
        b = bytearray(f['m_inputs']['m_variable']['m_argumentBytes']); k = b'SI.VisualScripting.ColorVisualArg'
        for at in [i + len(k) for i in range(len(b)) if b[i:i + len(k)] == k]: b[at:at + 16] = struct.pack('<4f', 0x14 / 255, 0x1D / 255, 0x27 / 255, 1.0); n += 1
        f['m_inputs']['m_variable']['m_argumentBytes'] = list(b)
    t.save()
    return f'table, budget, foot {n} colours' if n == 2 else None
