"""Players on loan in lists (the owner 28 Dec 2026, of a player of his own: "Players on loan are really unclear."; built as drawn): after
the name an arrow and the other club's badge, pointing away for a player who is out on loan there, back for one who is here on loan
from there. The player's page and pop-up, and the mark itself, are in overview.py; "In your squad" is in playerpage.py. Imported by patches.py."""
import copy

from engine import GAMEWORLD, GLOBAL, Tree, patch
from negotiation import _kind, _parent
from overview import WHOLE, Build, loan_mark
from pitch import Inline
from popup import Unexpected, _data, _instances, _only, _open
from rework import _move

NAME = ('PlayerNameButton', 'd0acdbee7b37cb54a82fde76e7e59de3')      # FM's name with its hover icon and its link


def narrower(ctx, t, rid, *path):
    """the name in this instance of a template is drawn narrower where it has no room (FM's SquashToFit), instead of cut: FM's own way to
    give an element deep in a template another value (PlayerRecommendationsSingleReportBlock does it two templates down). path: the
    template and those in it, down to the one with the text"""
    gl = ctx.other(GLOBAL); trees = [Tree(gl[n] if n in gl else ctx.other(GAMEWORLD)[n]) for n in path]; inner = trees[-1]
    ids = [o.refs[_only(_instances(o, n), n)]['data']['m_Id'] for o, n in zip(trees, path[1:])] + [inner.refs[_only((r for r in inner.refs if _kind(inner, r) == 'SIText'), 'name')]['data']['m_Id']]
    like, cell = Tree(ctx.objs['PlayingTimeBlock']), Tree(gl['text-cell-medium']); text = _only((r for r in cell.refs if _kind(cell, r) == 'SIText'), 'text')
    told = _only((o for x in _instances(like, 'text-cell-medium') for o in like.refs[x]['data']['m_SerializedDataOverride'] if o['m_ElementId'] == cell.refs[text]['data']['m_Id']), 'value for a name')
    r = copy.deepcopy(like.refs[told['m_SerializedData']['rid']]); d = r['data']      # FM's own record of the kind, which has one value in it
    d.update(IgnoreEmbeddedDataStyling=0, IgnoreEmbeddedDataStyling_UxmlAttributeFlags=0)
    if [k for k, v in d.items() if k.endswith('_UxmlAttributeFlags') and v]: raise Unexpected('another value')
    d.update(SquashToFit=1, SquashToFit_UxmlAttributeFlags=1); r['rid'] = t.rid(); t.R.append(r); t.refs[r['rid']] = r
    if t.refs[rid]['data'].get('m_SerializedDataOverride'): raise Unexpected('values of its own')
    t.refs[rid]['data']['m_SerializedDataOverride'] = [{'m_ElementId': ids[-1], 'm_ElementIdsPath': ids, 'm_SerializedData': {'rid': r['rid']}}]


@patch(GAMEWORLD, 'Player tables: where a player on loan is, or is from')
def name_cell(ctx):
    """The picture and name of every squad and player table. FM makes a side of its switch only when it is first shown, so a player who
    isn't on loan costs the switch and an empty box, no more."""
    t = _open(ctx, 'PlayerPortraitNameCell'); b = Build(ctx, t); ink = Inline(ctx, t)
    name = _only((r for r in t.refs if _kind(t, r) == 'ComponentElement'), 'name'); row = _parent(t, name)
    if len(t.children(row)) != 2: raise Unexpected('picture and name')
    plain, loan = b.when(row, 'binding.LoanContract.IsValid', 'flex-shrink-class', inner=()); _move(t, name, plain)
    t.refs[loan]['data']['m_Classes'] = ['row-direction-normal', 'align-items-center', WHOLE]
    button = b.place(b.names(loan, 'flex-shrink-class', primarytext='binding.Name'), NAME); narrower(ctx, t, button, NAME[0], 'text-cell-medium')
    loan_mark(b, ink, loan, 'binding')
    ink.save(); t.save(); return 'an arrow and the other club'
