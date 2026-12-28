"""The small cards under "Related Information" in a message (the owner, 28 Dec 2026, of the Player Report card in 0.48.2: "Name has a line through
it"). They are 311 x 147, of which the heading takes 34, and what is in them has to fit the 95 between that and the bottom's margin. Where it
didn't, FM's middle of a row pushed it up over the heading's line, or it ran out at the bottom. Imported by patches.py."""
from engine import GAMEWORLD, patch
from loans import narrower
from negotiation import _kind, _parent
from overview import WHOLE, Build
from pitch import Inline
from popup import Unexpected, _cut, _data, _instances, _only, _open, _set

FACE = 64.0                                       # the picture, 68 in FM
ROOM = dict(flex_shrink=1, min_width=0.0)        # gives way beside something that doesn't


def _path(t, path): return _only((r for r in t.refs if _kind(t, r) == 'SIText' and _data(t, r)['TextBinding']['m_direct']['Path']['m_path'] == path), path)


def _line(t, ink, rid):
    """a text on one line, drawn narrower where it has no room"""
    ink.put(rid, **ROOM); t.add_class(rid, WHOLE); _set(t, rid, SquashToFit=1); return rid


@patch(GAMEWORLD, "Messages, Player Report card: name, position and age each on a line, under the heading's line")
def player(ctx):
    """"20 years old" gave way to the club beside it and took two lines, so name, position and age were taller than the picture. It says "Age 20" now,
    which leaves the club its room, and nothing here takes a second line"""
    t = _open(ctx, 'PlayerReportTile_4x2'); b = Build(ctx, t); ink = Inline(ctx, t); one = lambda n: _only(t.named(n), n)
    says = one('ContentContainer'); ink.put(says, flex_grow=1, flex_shrink=1, flex_basis=0.0, min_width=0.0)
    # the height: the picture, a line and the ability were 17 more than there is
    top = _parent(t, says); face, = (k for k in t.children(top) if k != says); ink.put(face, width=FACE, height=FACE); ink.put(top, margin_bottom=0.0, flex_shrink=0)
    ink.put(_only(_instances(t, 'layout-divider-solid-horizontal'), 'line'), margin_top=5.0, margin_bottom=5.0)
    rows = _parent(t, one('FirstRowDesc')); empty, = (k for k in t.children(rows) if not t.children(k)); _cut(t, empty)
    for r in (one('NameContainer'), rows): ink.put(r, flex_grow=0, flex_shrink=0)
    ink.put(one('FirstRowDesc'), margin_bottom=0.0)
    name = _line(t, ink, _path(t, 'Person.Name')); ink.put(_parent(t, name), **ROOM)
    _line(t, ink, _path(t, 'Person.PositionCombinedString'))
    ink.put(one('NationBindingRemapper'), flex_shrink=0, margin_right=-4.0)      # FM's cell keeps 4 free at its end, the club's under it doesn't
    age = one('AgeEtc'); old, = t.children(age); classes = [c for c in t.refs[old]['data']['m_Classes'] if c != 'sitext-hover-cursor']; _cut(t, old)
    ink.put(b.words(age, 'Age [%number#1]', *classes, 'content-no-wrap', values=['Person.Age']), flex_shrink=0)
    ink.put(age, flex_grow=1, flex_shrink=0, margin_right=8.0); ink.put(_parent(t, age), align_items='center')
    club = one('ClubBindingRemapper'); ink.put(club, **ROOM); t.add_class(club, WHOLE)
    cell = _only(_instances(t, 'club-cell-medium'), 'club'); narrower(ctx, t, cell, 'club-cell-medium')
    up = cell
    while up != club: ink.put(up, **ROOM); up = _parent(t, up)
    ink.save(); t.save(); return 'one line each'


@patch(GAMEWORLD, 'Messages, Finances card: "Expenditure" inside the card')
def finances(ctx):
    """the same card at the foot of a message about a win bonus: balance, line and two rows were 25 higher than the card, and the last row was
    cut by its lower edge. The balance stands beside its caption now"""
    t = _open(ctx, 'ClubFinancesTile_4x2'); ink = Inline(ctx, t); one = lambda n: _only(t.named(n), n)
    ink.put(one('OveralFrame'), flex_direction='row', align_items='center', justify_content='space-between', align_self='stretch')
    ink.put(one('OveralBalanceFrame'), flex_shrink=0, margin_right=10.0); ink.put(_line(t, ink, one('OveralValue')), text_align='middle-right')
    ink.put(_only(_instances(t, 'layout-divider-solid-horizontal'), 'line'), margin_top=5.0, margin_bottom=5.0); ink.put(one('BottomFrame'), margin_bottom=0.0)
    ink.save(); t.save(); return 'the balance beside its caption'


@patch(GAMEWORLD, "Messages, My Profile card: a manager's long name on one line")
def profile(ctx):
    """a second line put the name up to the heading's line"""
    t = _open(ctx, 'MyProfileTile_4x2'); ink = Inline(ctx, t); up = _line(t, ink, _path(t, 'Person.Name'))
    for _ in range(3): up = _parent(t, up); ink.put(up, **ROOM)
    ink.save(); t.save(); return 'one line'
