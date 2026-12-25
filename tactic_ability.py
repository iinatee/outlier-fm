"""A player's ability in the tactic: names for the places that show it (Nathan, 25 Dec 2026: "The "unknown" ability bug is back. I've
been switching between saves but that's it.").

After some loads FM has no figure for it (tactic.PlayerContextTacticAbility) and writes "Unknown" on every marker and in every cell,
until a role or a position changes. The plugin (TacticStars.cs) then works the stars out from the abilities in the player's two roles and
puts them where the word stands. Here it is told where that is; nothing else about these templates changes:
 * ROOT on the element that asks for the figure: the Combined pitch's marker, the other pitches' marker, and the Tactic Ability column's
   cell, outside a match and in one;
 * SWITCH on the turn between stars and the word in FM's template for stars, which all but the first of those use.

Imported at the end of patches.py."""
from engine import GAMEWORLD, GLOBAL, patch
from negotiation import _kind
from popup import Unexpected, _data, _only, _open, _set

ROOT, SWITCH, NONE = 'OlrTacticAbility', 'OlrStarsOr', 'RangeInvalidVisible'
FIGURE = 'tactic.playercontexttacticability'
CELLS = ('PlayerTacticAbilityCell', 'PlayerTacticAbilityCellInMatch')
STARS = 'stats-star ratings'


def _says(x):
    """every text in a record, those in a function's packed arguments too"""
    if isinstance(x, str): yield x
    elif isinstance(x, dict):
        for v in x.values(): yield from _says(v)
    elif isinstance(x, list):
        if x and all(isinstance(v, int) and 0 <= v < 256 for v in x): yield bytes(x).decode('latin1')
        else:
            for v in x: yield from _says(v)


def _asks(t):
    """the element that finds the figure and hands it on as starrating: one of its components names it"""
    def its(rid): return (t.refs[c['rid']].get('data') for c in _data(t, rid).get('m_components') or [])
    return _only((r for r in list(t.refs) if _kind(t, r) == 'ComponentElement' and any(FIGURE in w.lower() for c in its(r) for w in _says(c))),
                 'element that asks for the ability')


@patch(GAMEWORLD, 'Tactics pitch and table: where the ability in the tactic stands')
def places(ctx):
    done = []
    for name in ('TacticsPositionCombined', 'PositionIndicatorDetails') + CELLS:
        t = _open(ctx, name); _set(t, _asks(t), name=ROOT); t.save(); done.append(name)
    return '%d places' % len(done)


@patch(GLOBAL, 'Stars: the turn to the word for none, by name')
def stars(ctx):
    t = _open(ctx, STARS); turn = _only((r for r in t.refs if _kind(t, r) == 'BindableSwitchElement'), 'turn')
    kids = [_kind(t, c) for c in t.children(turn)]
    if kids != ['FMStarRatingTemp', 'SIText']: raise Unexpected('stars and word in another order: %s' % kids)
    _set(t, turn, name=SWITCH); t.save()
    return 'named'
