"""The badges beside a member of staff (Bid, Int, Wnt ...): all of them in full, and "Bid" leads to the staff offers.

The owner on 0.52, 29 Dec 2026: "Clicking a staff's 'Bid' icon brings you to the player transfers screen"; of the strip beside it, "That's another icon -
could do with being expanded on all screens if possible."; then "Don't expand them for players - we've already tried that and I'm happy with where they are
now. Staff will rarely have even more than one so that's fine."

FM shows one badge and a sliver of 4 units for each further one, which come out under the mouse (ExpandingList). Players keep that on every screen: FM's
templates for it are left as they are. The places that only staff have get a list of ours instead, FM's own row of badges (it has one, for a table):
 * a member of staff's page (three sizes of the banner, and the header FM uses elsewhere);
 * the hover card (staffpopup.py, which asks for `row` here);
 * the tables of staff: Staff Search and the club's staff offers (NonPlayerTableFactory).

A badge is a button that tells FM which badge it is, and FM has a list of what each opens. "Bid" (175, a bid that has to do with your club) opens the page of
the players' transfers there, whoever it is about. In our row that one badge opens the staff offers, with the person's name beside the club's
(StaffOffers.cs shows that person's offer). Where staff stand in a template of the players', the plugin puts it right (StaffBid.cs).

Our two templates are written over FM's unused ones (taken.py). Imported before staffpopup.py."""
import copy

from engine import GAMEWORLD, GLOBAL, GP_T, TABLE_FACTORIES, Tree, patch, vs

from negotiation import _bare, _copy, _kind, _move, _parent
from overview import Build, _fn, _swap_arg
from pitch import Inline
from popup import Unexpected, _cut, _data, _instances, _only, _open, _set

UID = 1822000001
ITEM, CELL = 'NonPlayerContractExpiryCell', 'NonPlayerAttributeNameWithIconCell'      # FM's, written over
FM_ITEM, FM_BADGE, FM_ROW = 'PlayerStatusFlagListItem', 'PlayerStatusFlagBadge', 'PlayerFullStatusFlagsForTeamWidget'
ONE, FOR_TEAM = 'PlayerStatusFlagWidget', 'PlayerStatusFlagsForTeamWidget'      # FM's badge with slivers: of the person, and as seen by a team
PATHS = {ONE: 'Person.PlayerStatus', FOR_TEAM: 'Person.PlayerStatusFlagsForTeam'}
BANNERS = tuple('report-non-player-banner-' + s for s in ('min', 'mid', 'max'))
FACTORY, COLUMN = 'NonPlayerTableFactory', 'status'

BID = 175                                    # FM's number for a bid your club has to do with (PlayerStatusFlagID.SubjectToABidInvolvingHumanClub)
CARD, OFFERS = b'436c9da22fc1f4e4f888fe48f1b14455', b'5b1da81abc068404b903a010d4677b5d'      # what FM's badge opens on a telephone; the staff offers
PERSON = 'selectedplayer'                    # the name FM's players' page has for whose bid it is
STEP, HIGH, SEEN = 35.0, 20.0, 3             # a badge is 32 wide; three in full, more by the wheel
WIDE = STEP * SEEN
COLUMN_W = 112.0                             # 70 in FM


def _given(name, path):
    """one value a page is opened with: its name there, and where it is here"""
    said = lambda s: b'\x01\x01' + vs(s.encode())
    size = lambda b: len(b).to_bytes(4, 'little') + b
    return size(said(name) + size(said(path)) + b'\x00')


def offers_event(card):
    """the event of FM's button that opens the badge's card, made to open the staff offers"""
    b = bytes(card); at = b.index(b'\x01\x01\x03' + _given('player', 'person')); head = b[:at + 2].replace(CARD, OFFERS)
    if b[:5] != b'\x01' * 5 or int.from_bytes(b[5:9], 'little') != len(b) - 9 or head.count(OFFERS) != 1 or b[-2:] != b'\x00\x00': raise Unexpected('another event')
    b = head + b'\x02' + _given('club', 'human.Club') + _given(PERSON, 'person') + b'\x00\x00'
    return b[:5] + (len(b) - 9).to_bytes(4, 'little') + b[9:]


def _number(ctx, name):
    """FM's number of a template, from the bundle's own list"""
    gw = ctx.env if name in ctx.objs else None
    if gw is None:
        from engine import load
        gw = load(ctx.src, GAMEWORLD)
    pid = next(o.path_id for o in gw.objects if o.type.name == 'MonoBehaviour' and o.peek_name() == name)
    held = next(o for o in gw.objects if o.type.name == 'AssetBundle').read_typetree()['m_Container']
    return next(k for k, v in held if v['asset']['m_PathID'] == pid and len(k) == 32)


def _over(ctx, name, like):
    """FM's unused template, made a copy of another one of FM's: its elements, without what is written into them"""
    o = ctx.objs.get(name); src = ctx.objs.get(like)
    if not o or not src: raise Unexpected(f'no {name if not o else like}')
    mine = o.read_typetree(); tt = copy.deepcopy(src.read_typetree())
    for k in ('m_GameObject', 'm_Enabled', 'm_Script', 'm_Name', 'inlineSheet'): tt[k] = mine[k]
    for r in tt['references']['RefIds']:
        if (r.get('data') or {}).get('m_FullTypeName'): r['data']['m_RuleIndex'] = -1
    o.save_typetree(tt); return Tree(o)


def row(ctx, t, ink, parent, path, uid, at=None, wide=WIDE, classes=()):
    """all badges at path beside each other, each in full"""
    gw = ctx.objs if FM_ROW in ctx.objs else ctx.other(GAMEWORLD)
    src = Tree(gw[FM_ROW]); like = _only((r for r in src.refs if _kind(src, r) == 'StreamedObjectList'), 'list')
    rid = _copy(t, src, like, parent, uid, list(classes), at); d = _data(t, rid); f = _fn(d['Binding'])
    f['m_argumentBytes'] = list(_swap_arg(bytes(f['m_argumentBytes']), GP_T, b'\x01' + vs(path.encode())))
    _set(t, rid, name='OlrStaffFlags', RowTemplate={**d['RowTemplate'], 'm_AssetGUID': _number(ctx, ITEM)}, RowParamName='statusflag', DynamicElements=0, FixedElementSize=STEP)
    return ink.put(rid, height=HIGH, flex_shrink=0, **({'width': wide} if wide else {}))


def _instead(ctx, name, widget, uid):
    """our row where a template has FM's badge with slivers"""
    t = _open(ctx, name); ink = Inline(ctx, t); old = _only(_instances(t, widget), 'badges'); up = _parent(t, old)
    classes = [c for c in t.refs[old]['data'].get('m_Classes') or []]
    rid = row(ctx, t, ink, up, PATHS[widget], uid, t.children(up).index(old), classes=classes)
    ink.put(rid, align_self='center' if widget == FOR_TEAM else 'flex-start', **({} if classes else {'margin_right': 16.0}))
    _cut(t, old); ink.save(); t.save()


@patch(GAMEWORLD, "Staff: a badge of theirs, whose Bid opens the staff offers")
def item(ctx):
    t = _over(ctx, ITEM, FM_ITEM); root = _only((r for r in t.refs if _kind(t, r) == 'BindingRoot'), 'row'); badge, = t.children(root)
    b = Build(ctx, t); b.uid = UID; plain = _bare(t, b.head, next(r for r in b.head.refs if _kind(b.head, r) == 'VisualElement'), root, b._id(), [])      # it has no plain box to copy
    fm, ours = b.count(root, 'StatusFlag.StatusFlag', 2, BID, 'flex-no-shrink-class', inner=('flex-no-shrink-class',)); _move(t, badge, fm)
    src = Tree(ctx.other(GAMEWORLD)[FM_BADGE]); look = _only(src.named('pc-button'), 'badge')
    new = _copy(t, src, look, ours, b._id()); press = _only((r for r in t.refs if _kind(t, r) == 'SIButton'), 'button')
    card = _data(src, _only(src.named('fmc-status-button'), "telephones' button"))['Events']['m_bytes']
    _set(t, press, name='OlrStaffBid', Events={'m_bytes': list(offers_event(card))})
    if _parent(t, new) != ours: raise Unexpected('another badge')
    _cut(t, plain); t.save(); return 'badge'


@patch(GAMEWORLD, 'Staff tables: every badge in full')
def cell(ctx):
    t = _over(ctx, CELL, ONE); ink = Inline(ctx, t); root = _only((r for r in t.refs if _kind(t, r) == 'BindingExpect'), 'cell'); old, = t.children(root)
    t.refs[root]['data']['m_Classes'] = []
    row(ctx, t, ink, root, PATHS[ONE], UID + 200, wide=None, classes=['align-self-stretch']); _cut(t, old)
    ink.put(root, align_self='center', flex_grow=1, min_width=0.0); ink.save(); t.save(); return 'cell'


@patch(TABLE_FACTORIES, 'Staff tables: every badge in full')
def column(ctx):
    o = ctx.objs.get(FACTORY)
    if not o: raise Unexpected(f'no {FACTORY}')
    tt = o.read_typetree(); r = _only((r for r in tt['m_rowData'] if r['m_id'] == COLUMN), 'column')
    if r['m_uxmlRef']['m_AssetGUID'] != _number(ctx, ONE) or r['m_defaultWidth'] != 70.0: raise Unexpected('another column')
    r['m_uxmlRef'] = dict(r['m_uxmlRef'], m_AssetGUID=_number(ctx, CELL)); r['m_defaultWidth'] = COLUMN_W; o.save_typetree(tt); return f'{COLUMN_W:.0f} wide'


@patch(GAMEWORLD, "A member of staff's page: every badge in full")
def header(ctx): _instead(ctx, 'NonPlayerReportHeader', ONE, UID + 300); return 'header'


@patch(GLOBAL, "A member of staff's page: every badge in full")
def banners(ctx):
    for i, n in enumerate(BANNERS): _instead(ctx, n, FOR_TEAM, UID + 400 + 10 * i)
    return f'{len(BANNERS)} sizes'
