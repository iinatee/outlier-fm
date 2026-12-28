"""The position and the two roles in the tables of Tactics, as one set of boxes (owner, 25 Dec 2026 18:41, on 0.33: "Can these columns look
more uniform").

FM draws the position as one box with centred text and a margin of its own, the roles as two boxes against each other with the text at the left
in another white, a line before the arrow, and corners the colour runs past. Now each is one box as wide as its column less the gap, with the
same corners and the same text at the same place; the arrow stands where a list opens under it. The colours stay FM's own, by position."""
from engine import GAMEWORLD, GLOBAL, patch, subtree
from negotiation import _kind
from pitch import Inline
from popup import Unexpected, _classes, _only, _open
from tactics import CORNERS, STAYS_LIT, inset, outset

POSITION, ROLE = ('PlayerOverviewPositionCell', 'PlayerPickedPositionCell'), 'PlayerPickedRoleCell'
HIGH, LEFT, RIGHT = 28.0, 3.0, 3.0      # the box's height, and the column's edges to it
STRIP = 2.0                             # FM's mark of who is picked, at the position's left
INSET, ARROW, ROUND = 6.0, 19.0, 4.0           # "BWM", the widest role in letters, is 37 units in the game: whole at 70, the width in views saved earlier
WHITE = (1.0, 1.0, 1.0, 1.0)


def corners(left=True, right=True): return {'border_%s_radius' % c: ROUND if (left if 'left' in c else right) else 0.0 for c in CORNERS}


def words(ink, r): ink.put(r, text_align='middle-left', color=WHITE, white_space='nowrap', margin_left=0.0, margin_right=0.0, padding_left=0.0, padding_right=0.0)


def position(ctx, name):
    t = _open(ctx, name); ink = Inline(ctx, t); box = _only(t.with_class('buttons-button-tactics-picked-position'), 'box')
    ink.put(box, height=HIGH, margin_left=LEFT - STRIP, margin_right=RIGHT, **corners())
    for n in ('StartingXI', 'Pick', 'Sub'): r = _only(t.named(n), n); words(ink, r); ink.put(r, padding_left=INSET)
    ink.save(); t.save()


def role(ctx):
    t = _open(ctx, ROLE); ink = Inline(ctx, t); under = lambda r, kind: [x for x in subtree(t, r) if _kind(t, x) == kind]
    split, both = _only(t.named('buttons-hybrid-split-button'), 'box'), _only(t.named('parent-anchor'), 'role and arrow'); left, right = t.children(both)
    ink.put(split, padding_left=LEFT, padding_right=RIGHT); ink.put(both, flex_grow=1, flex_shrink=1, flex_basis=0.0, min_width=0.0)
    ink.put(left, flex_grow=1, flex_shrink=1, flex_basis=0.0, min_width=0.0); ink.put(right, flex_grow=0, flex_shrink=0)
    button, arrow = _only(t.with_class('player-role-dropdown-left'), 'role'), _only(t.with_class('player-role-dropdown-right'), 'arrow')
    ink.put(button, width=None, height=HIGH, align_self='stretch', **{**inset(0.0), 'padding_left': INSET}, **corners(right=False)); words(ink, _only(under(_only(under(button, 'BindingVariables'), 'words'), 'SIText')[:1], 'role in letters'))
    # no line between the two, and the colour's corners are the outline's
    ink.put(arrow, width=ARROW, height=HIGH, border_left_width=0.0, padding_left=0.0, padding_right=0.0, **corners(left=False))
    ink.put(_only([r for r in subtree(t, left) if 'border-radius-leading-small' in _classes(t, r)], 'colour'), **corners(right=False))
    ink.put(_only([r for r in subtree(t, right) if 'border-radius-trailing-extra-small' in _classes(t, r)], "the arrow's colour"), **corners(left=False))
    ink.save(); t.save()


@patch(GAMEWORLD, 'Tactics table: position and roles in boxes of one kind')
def cells(ctx):
    for name in POSITION: position(ctx, name)
    role(ctx); return 'one width, one text, one outline'


# ---------------------------------------------------------------- the light under the mouse
SEE_THROUGH = ('buttons-button-tactics-picked-position-hover-element', 'buttons-hybrid-split-button-left-no-background',
               'buttons-hybrid-split-button-right-no-background', 'embedded-button-misc')


def stay_lit(ctx, *names):
    """The owner on 0.44, of All Matches and Next Match: "The highlight doesn't persist." FM fades such a button from see-through white to
    the colour it has under the mouse. That is a dark slate here, nearly the panel's own: halfway it was light, at the end it was gone.
    The same in the position and role boxes of the tables, a recruitment focus, a club in a transfer offer and the buy-in table."""
    done = 0
    for name in names:
        t = _open(ctx, name); mine = [r['data']['m_Classes'] for r in t.refs.values() if set((r.get('data') or {}).get('m_Classes') or []) & set(SEE_THROUGH)]
        if not mine: raise Unexpected(f'{name} has no button of this kind')
        for c in mine: c.append(STAYS_LIT)
        t.save(); done += len(mine)
    return f'{done} buttons in {len(names)} templates'


@patch(GAMEWORLD, 'Buttons without a ground of their own stay light under the mouse: tables')
def stay_lit_tables(ctx): return stay_lit(ctx, 'PlayerOverviewPositionCell', 'PlayerPickedPositionCell', 'PlayerPickedPositionCellInMatch', 'PlayerPickedRoleCell', 'PlayerBuyinGraphTableCell')


@patch(GLOBAL, 'Buttons without a ground of their own stay light under the mouse: recruitment and top performers')
def stay_lit_pages(ctx): return stay_lit(ctx, 'RecruitmentFocusDialogStaffCell', 'RecruitmentFocusDialogAreaCell', 'RecruitmentFocusMainDetails', 'TransferOfferTargetsClubCell', 'TopPerformers_4x2')
