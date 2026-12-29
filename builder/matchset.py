"""What the plugin's match pages read and press for the team's instructions (Fm Skin/screens/matchday-overhaul/v7, drawings 2 and 3; the owner, 24 Dec
2026 15:52: "Build it as drawn"): every instruction beside the match, where Tactics had a tab of its own for them.

The plugin draws them (MatchGridShape.cs, MatchGridSide.cs). FM's own lists of choices stand here out of the screen, one for each, in the order of
SetRule.All (MatchGridSet.cs); MatchSet.cs reads off them what is set and presses the choice there. FM fills a list as it is first shown, so they are in
groups of four, each group on the far side of a switch the plugin turns: a few in each frame, and none at all where the plugin's page isn't wanted.
"""
from engine import GAMEWORLD
from matchday import MATCH
from matchdata import NO, NOW_AWAY, Page, _on, _read
from matchinstructions import OF_FIVE, OF_FOUR, OF_THREE, OF_TWO, places
from overview import Build
from pitch import Inline, _instance
from negotiation import _kind
from popup import _data, _only, _open
from matchbars import _gap
from tactics import (ACROSS, ATTACK_CHANGE, BEHAVIOUR, BUILD_UP, CROSS, CROSSING, DEFEND_CHANGE, DIRECTNESS, DRIBBLING, ENGAGEMENT, FREEDOM, GK_SPEED, GK_TARGET,
                     GOAL_KICKS, LINE, LISTED, OPTION, OVERLAP, PATIENCE, PRESS, PREVENT, RECEPTION, RUNS_LIST, SET_PIECES, SHOTS, TACKLING, TEMPO, THROUGH, THROUGH_LIST,
                     TIME, TRAP, UNDERLAP, WIDTH, chosen, set_here)

SET = ('PassMaps_ComparisonBlockPhone', 'f71f0bc2c88adf44a897329b18270502')      # one of FM's templates for telephones, as in matchdata.py
STEPS, RUNS, LANES, KEEPER = 5, 'runs', 'lanes', 'keeper'
# in the order of SetRule.All: the instruction, how many choices it has or how FM shows its places. The first 19 are in possession
ALL = ((DIRECTNESS, STEPS), (TEMPO, STEPS), (WIDTH, STEPS), (ATTACK_CHANGE, 3), (FREEDOM, 3), (TIME, 3), (SET_PIECES, 2),
       (BUILD_UP, 3), (GOAL_KICKS, 3), (GK_TARGET, KEEPER), (GK_SPEED, 3), (THROUGH, LANES), (OVERLAP, RUNS), (UNDERLAP, RUNS), (RECEPTION, 3),
       (PATIENCE, 3), (SHOTS, 3), (CROSSING, 4), (DRIBBLING, 3),
       (ENGAGEMENT, 3), (LINE, STEPS), (BEHAVIOUR, 3), (PRESS, STEPS), (TRAP, 3), (DEFEND_CHANGE, 3), (TACKLING, 3), (CROSS, 3), (PREVENT, 2))
WITH_BALL, GROUP = 19, 4


def _one(p, parent, number, how):
    s = set_here(p, parent, number)
    if how == RUNS:
        word, which = ('Underlap', 1) if number == UNDERLAP else ('Overlap', 0)
        places(p, s, RUNS_LIST, [('Left', which, 1.0), ('Right', which, 1.0), (word + ' Both Flanks', 0, 1.5), ('Balanced', which, 1.3)])
    elif how == LANES: places(p, s, THROUGH_LIST, [('Left', 0, 1.0), ('Middle', 0, 1.2), ('Right', 0, 1.0), ('Both Flanks', 0, 1.5), ('Balanced', 0, 1.3)])
    elif how == KEEPER:
        src = 'TacticGKDistroTypeOptionListBlock_4x7'
        places(p, s, src, [(w, 0, 1.0) for w in ('Balanced', 'Centre-Backs', 'Full-Backs', 'Playmaker', 'Flanks', 'Target Forward', 'Over Opposition Defence')])
    else:
        # steps have no words of their own: FM's word for the one that is set stands beside them
        if how == STEPS: p.text(chosen(p, s), OPTION + 'Name', ['body-md-strong'], name='OlrValue')
        p.choices(s, [*LISTED, *ACROSS], 'olr-ti-step' if how == STEPS else 'olr-ti-o', across=True, row={2: OF_TWO, 3: OF_THREE, 4: OF_FOUR, 5: OF_FIVE}[how])


@_on(GAMEWORLD, "Match > The team's instructions, for the plugin's pages: FM's own lists of choices")
def lists(ctx):
    p = Page(ctx, SET[0], True, 1794600000); t = p.t
    room = p.box(p.root, 'OlrTeamSet', position='absolute', left=0.0, top=0.0, width=1.0, height=1.0, overflow='hidden')
    away = p.box(room, 'OlrTeamSetAway', position='absolute', left=NOW_AWAY, top=0.0, width=1000.0, height=2400.0, opacity=0.0)
    names = p.under(away, 'OlrTeamSetAsk', tactic='match.Tactic'); p.put(names, **_gap())
    for n in range(0, len(ALL), GROUP):
        name = f'OlrTeamSetOr{n // GROUP}'; _, there = p.b.when(names, NO, 'width-100-percent', inner=('width-100-percent',), name=name)
        for r in t.named(name): p._called(r, name)
        for i in range(n, min(n + GROUP, len(ALL))):
            side = p.sides(there, i < WITH_BALL, height=76.0, flex_shrink=0); p._called(side, f'OlrSet{i}'); _one(p, side, *ALL[i])
    # what the match page reads off FM's own elements, a second time: that page's are made when it is first shown, on Full Match never. Made only when the plugin turns this
    _, there = p.b.when(room, NO, 'width-100-percent', inner=('width-100-percent',), name='OlrFullOr')
    for r in t.named('OlrFullOr'): p._called(r, 'OlrFullOr')
    _read(p, there); p.save(); return f'{len(ALL)} instructions, and what a full match is read from'


@_on(MATCH, "Match > The match page and Tactics: those lists beside the page")
def place(ctx):
    for i, name in enumerate(('OverviewPrototype', 'MatchTacticsRoot')):
        t = _open(ctx, name); b = Build(ctx, t); b.uid = 1794700000 + 1000 * i; ink = Inline(ctx, t); at = _only(t.children(_only((r for r in t.refs if _kind(t, r) == 'UXML'), 'template')), 'what knows the match')
        like = next(r for r in t.refs if (t.refs[r].get('data') or {}).get('m_TemplateAlias'))
        # FM's match page itself doesn't say whose tactic is meant, Tactics does: the lists beside a highlight came without anything set in them (0.23.0)
        if name == 'OverviewPrototype': at = b.names(at, name='OlrTeamSetWhose', team='match.MatchHumanTeam'); ink.put(at, position='absolute', left=0.0, top=0.0, width=1.0, height=1.0, overflow='hidden')
        new = _instance(t, at, like, *SET, 1794710001 + i, []); _data(t, new)['name'] = 'OlrTeamSetAt'
        ink.put(new, position='absolute', left=0.0, top=0.0, width=1.0, height=1.0, flex_grow=0, overflow='hidden', **_gap()); ink.save(); t.save()
    return 'both pages'
