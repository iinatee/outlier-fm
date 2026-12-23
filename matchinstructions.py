"""The Instructions pop-up of a match, as drawn (Fm Skin/screens/matchday-overhaul/v1, drawing 9; Nathan, 23 Dec 2026 19:10: "Build all
as drawn"): every team instruction of both sides of the game with its choices in view, one press each. FM's pop-up had two tabs of
tiles; to change one took a tab, a tile, a second pop-up and a choice, and the words on the tiles were cut off ("Counter-At...").

HOW. FM's card stays (what opens and closes it, its shade, the screen behind that closes it). In it are the parts of the Tactics page
(tactics.py), which work off that page as long as they are told `tactic`, here the match's own. FM's own card stays where it is opened
outside a match (tactic.IsDuringMatch), and at 16:9.

It is laid out at the size of FM's menus, for which the parts and their rules were made, and drawn larger as a whole
(.olr-match-grown): a match has a third more units on the same screen.

"Confirm Changes" keeps what was chosen, as the screen behind does: FM puts it in at the next break in play, and says so in the bar.
"Cancel" puts everything back; it is shown and done by the plugin (CardCancel.cs), as on the roles and the player instructions. The
plugin (MatchChanges.cs) also writes what was changed at the foot and beside each instruction.
"""
import copy

from engine import Tree
from popup import _data, _only
from tactics import (ACROSS, ATTACK_CHANGE, BEHAVIOUR, BIG, BUILD_UP, CARD_NO_GRID, CLOSE, CROSS, CROSSING, DEFEND_CHANGE, DIRECTNESS, DRIBBLING,
                     ENGAGEMENT, EVEN, FREEDOM, GK_SPEED, GK_TARGET, GOAL_KICKS, LINE, LISTED, NAME, OPTION, OVERLAP, PATIENCE, PRESS, PREVENT,
                     RECEPTION, RUNS_LIST, SET_PIECES, SHOTS, SIDES, TACKLING, TEMPO, THROUGH, THROUGH_LIST, TIME, TRAP, UNDERLAP, WIDTH, Parts, _kind,
                     chosen, inset, opens, outset, row_of, set_here, set_picture, title, wide)

GROWN = 1.434                                     # FM's units in the menus to those in a match, on his screen (.olr-match-grown)
PAGE_WIDE, HEAD, ROW, LAST, FOOT = 1660.0, 46.0, 76.0, 104.0, 62.0
SIDE, BETWEEN, COLUMN = 22.0, 24.0, 514.0         # beside the page; between two columns; a column
PICTURE = (66.0, 48.0)
ROOM = COLUMN - PICTURE[0] - 12.0                 # what is beside an instruction's picture
PAGE_HIGH = HEAD + 8 * ROW + LAST + FOOT
RULE = (0.165, 0.204, 0.259, 1.0)
UP = 28.0                                         # FM's title bar, empty here, gives this much of its height

# FM's templates for telephones that hold a choice of each width, with the number FM's catalogue knows them by (as in tactics.py). A choice
# has 3 beside it, an edge of 1 and 5 to the next (tactics.uss); FM puts each in a holder of its own, so the width is in the template
OF_TWO = ('CompetitionTeamStatsPhoneBlock', 'c06846eba6c5c3a43a4d029190954f4f')
OF_THREE = ('BestXIPositionPhone', 'c07a9ebf9fe3302488953e99d8a8b651')
OF_FOUR = ('CompetitionPlayerStatsPhoneBlock', '5bb3fb497b0d6914997546fc5f50561d')
OF_FIVE = ('StartDatePhoneLayoutRow', '040b36b3df737674aafa5a4a3f01e2b4')


def _row(template, start, many):
    @wide(f'Instructions in a match: one of {many} choices next to each other')
    def row(ctx):
        step = many == 5; each = (ROOM + 5.0) / many - (7.0 if step else 13.0)
        p, root, name = row_of(ctx, template, start, 'TeamInstructionExtraOption', None if step else OPTION + 'Name')
        p.style.put(root, width=each, **(dict(height=16.0) if step else {}))
        if name: name(root, text_align='middle-center', font_style='normal')
        p.save(); return f'{each:.0f} wide'
    return row


of_two, of_three, of_four, of_five = (_row(t, 1792000000 + 1000 * n, n) for t, n in ((OF_TWO, 2), (OF_THREE, 3), (OF_FOUR, 4), (OF_FIVE, 5)))


def part(p, column, number, high=ROW, last=False):
    """an instruction in its row: its picture, and beside it a box for the rest"""
    s = set_here(p, column, number)
    row = p.box(s, 'OlrRow', ['row-direction-normal'], align_items='center', height=high, flex_shrink=0, **({} if last else dict(border_bottom_width=1.0, border_bottom_color=RULE)))
    set_picture(p, row, PICTURE, width=PICTURE[0], margin_right=12.0)
    return p.box(row, 'OlrBeside', width=ROOM, flex_shrink=0, justify_content='center')


def head(p, beside, value=False):
    """its name; at the right the choice that is set, where the choices have no words. The plugin puts "Was ..." after that"""
    row = p.box(beside, 'OlrPartHead', ['row-direction-normal'], align_items='center', height=20.0, flex_shrink=0, margin_bottom=5.0)
    title(p, row); p.box(row, 'OlrSpace', flex_grow=1)
    if value: p.text(chosen(p, row, flex_shrink=0), OPTION + 'Name', ['body-md-strong', 'olr-side-word'], name='OlrValue', margin_left=8.0, margin_right=0.0, white_space='nowrap')


def words(p, column, number, many, **more):
    b = part(p, column, number, **more); head(p, b); p.choices(b, [*LISTED, *ACROSS], 'olr-ti-o', across=True, row={2: OF_TWO, 3: OF_THREE, 4: OF_FOUR}[many])


def steps(p, column, number, **more):
    b = part(p, column, number, **more); head(p, b, True); p.choices(b, [*LISTED, *ACROSS], 'olr-ti-step', across=True, row=OF_FIVE)


def both_flanks(p):
    """FM's words "Both Flanks" alone: on its buttons for runs they are "Overlap Both Flanks", which is said beside them here"""
    s = p.tree(THROUGH_LIST); return copy.deepcopy(next(_data(s, r) for r in s.refs if _kind(s, r) == 'SIText' and _data(s, r).get('DebugDisplay') == 'Both Flanks')['TextBinding'])


def places(p, parent, src, all_, **style):
    """FM's buttons for places on the pitch, next to each other: (FM's words on it, which of the buttons with them, how wide against the others)"""
    row = p.box(parent, 'OlrPlaces', ['row-direction-normal'], height=27.0, flex_shrink=0, **style)
    for n, (words_, which, share) in enumerate(all_):
        _, text = p.choice(row, src, words_, which, flex_grow=int(share * 10), flex_shrink=1, flex_basis=0.0, margin_right=0.0 if n == len(all_) - 1 else 5.0)
        p.style.put(text, white_space='nowrap')
        if words_.endswith('lap Both Flanks'): _data(p.t, text).update(TextBinding=both_flanks(p), DebugDisplay='Both Flanks')


def runs(p, column):
    """FM has two instructions of the same name for the full-backs' runs: outside the winger and inside him"""
    for number, word, both in ((OVERLAP, 'Overlaps', 'Overlap Both Flanks'), (UNDERLAP, 'Underlaps', 'Underlap Both Flanks')):
        which = int(number == UNDERLAP); s = set_here(p, column, number)
        row = p.box(s, 'OlrRow', ['row-direction-normal'], align_items='center', height=LAST / 2, flex_shrink=0)
        set_picture(p, row, (60.0, 43.0), width=PICTURE[0], margin_right=12.0)
        b = p.button(row, 'OlrOpen', opens(p), ['no-styling'], width=84.0, flex_shrink=0, align_items='flex-start')
        p.words(b, word, NAME + ['sitext-hover-cursor'], margin_left=0.0, margin_right=0.0, white_space='nowrap')
        places(p, row, RUNS_LIST, [('Left', which, 1.0), ('Right', which, 1.0), (both, 0, 1.5), ('Balanced', which, 1.3)], width=ROOM - 84.0)


def through(p, column):
    b = part(p, column, THROUGH); head(p, b)
    places(p, b, THROUGH_LIST, [('Left', 0, 1.0), ('Middle', 0, 1.2), ('Right', 0, 1.0), ('Both Flanks', 0, 1.5), ('Balanced', 0, 1.3)])


def keeper(p, column):
    b = part(p, column, GK_TARGET, LAST, True); head(p, b); src = 'TacticGKDistroTypeOptionListBlock_4x7'
    places(p, b, src, [('Balanced', 0, 1.0), ('Centre-Backs', 0, 1.2), ('Full-Backs', 0, 1.0), ('Playmaker', 0, 1.0)], margin_bottom=4.0)
    places(p, b, src, [('Flanks', 0, 1.0), ('Target Forward', 0, 1.4), ('Over Opposition Defence', 0, 2.1)])


def _column(p, body, inside, heading, last=False):
    """a column in its side's colour, its heading at the top"""
    side = p.sides(body, inside, width=COLUMN, flex_shrink=0, margin_right=0.0 if last else BETWEEN)
    p.t.refs[side]['data']['m_Classes'] = ['olr-in' if inside else 'olr-out']
    top = p.box(side, 'OlrColumnHead', ['row-direction-normal'], align_items='center', height=HEAD, flex_shrink=0, border_bottom_width=1.0, border_bottom_color=RULE)
    if heading:
        words_, sign, _, line = SIDES[inside]
        p.box(top, 'OlrBar', width=5.0, height=22.0, flex_shrink=0, margin_right=10.0, background_color=line)
        p.words(top, words_, [*BIG, 'olr-side-word'], margin_left=0.0, margin_right=0.0, white_space='nowrap')
    return side


@wide('Instructions in a match: every choice of both sides on one card')
def card(ctx):
    two_ = [Tree(o) for o in ctx.env.objects if o.type.name == 'MonoBehaviour' and o.peek_name() == 'TeamInstructions']       # FM has two of the name
    p = Parts(ctx, _only([t for t in two_ if t.named('NonPhoneTemplate')], 'card'), start=1792010000); t = p.t
    switch = _only([r for r in t.refs if _kind(t, r) == 'BindableSwitchElement'], 'switch'); fms = t.children(switch)[0]
    # in a match ours, else FM's: a switch of FM's again, on the tactic's own word for it. The first child is what shows when it is false
    s = 'TacticalPlannerPitchHeaderSimplified'; two = p.add(switch, 'BindableSwitchElement', 'OlrDuringMatch', s, _only(p.tree(s).named('PossessionText'), 'switch'), ['base-template-grow'])
    d = _data(t, two)['Binding']; d['m_kind'] = 1; d['m_direct']['Path']['m_path'] = 'tactic.IsDuringMatch'
    kids = t.refs[switch]['data']['m_Children']; kids[:] = [k for k in kids if k['rid'] not in (two, fms)]; kids.insert(0, {'rid': two})
    t.refs[two]['data']['m_Children'] = [{'rid': fms}]; t.refs[fms]['data']['m_Parent'] = {'rid': two}
    # the size is on what is in the card: FM's card is as large as the screen, with its shade, and its frame shrinks to what it holds
    new = p.instance(two, CARD_NO_GRID, 'OlrMatchCard', ['base-template-grow'])
    room = p.box(new, 'OlrMatchRoom', width=PAGE_WIDE * GROWN, height=PAGE_HIGH * GROWN, margin_top=-UP, flex_grow=0, flex_shrink=0)
    page = p.box(room, 'OlrInstructions', ['olr-match-grown'], position='absolute', left=0.0, top=0.0, width=PAGE_WIDE, height=PAGE_HIGH)
    _data(t, room)['pickingMode'] = 1; _data(t, room)['pickingMode_UxmlAttributeFlags'] = 1
    body = p.box(page, 'OlrBody', ['row-direction-normal'], padding_left=SIDE, padding_right=SIDE, **EVEN)
    c = _column(p, body, True, True)
    for n in (DIRECTNESS, TEMPO, WIDTH): steps(p, c, n)
    for n in (ATTACK_CHANGE, FREEDOM, TIME, PATIENCE, SHOTS): words(p, c, n, 3)
    runs(p, c)
    c = _column(p, body, True, False)
    words(p, c, SET_PIECES, 2); words(p, c, CROSSING, 4); words(p, c, DRIBBLING, 3); through(p, c)
    for n in (RECEPTION, BUILD_UP, GOAL_KICKS, GK_SPEED): words(p, c, n, 3)
    keeper(p, c)
    p.box(body, 'OlrBetween', width=1.0, flex_shrink=0, margin_top=12.0, margin_bottom=12.0, margin_right=BETWEEN, background_color=(0.204, 0.251, 0.314, 1.0))
    c = _column(p, body, False, True, True)
    words(p, c, ENGAGEMENT, 3); steps(p, c, LINE); words(p, c, BEHAVIOUR, 3); steps(p, c, PRESS)
    for n in (TRAP, DEFEND_CHANGE, TACKLING, CROSS): words(p, c, n, 3)
    words(p, c, PREVENT, 2, high=LAST, last=True)
    foot = p.box(page, 'OlrFoot', ['row-direction-normal'], align_items='center', height=FOOT, flex_shrink=0, border_top_width=1.0, border_top_color=(0.204, 0.251, 0.314, 1.0),
                 background_color=(0.110, 0.141, 0.188, 1.0), padding_left=SIDE, padding_right=SIDE,
                 border_bottom_left_radius=5.0, border_bottom_right_radius=5.0)
    said = p.words(foot, 'Changes go in at the next break in play.', ['body-md', 'global-text-secondary'], margin_left=0.0, margin_right=0.0, white_space='nowrap')
    _data(t, said)['name'] = 'OlrChanges'; _data(t, said)['name_UxmlAttributeFlags'] = 1
    p.box(foot, 'OlrSpace', flex_grow=1)
    for name, words_, message, look, w in (('OlrCancel', 'Cancel', b'', [], 100.0), ('OlrDone', 'Confirm Changes', CLOSE, ['olr-yes'], 168.0)):
        b = p.button(foot, name, message, ['buttons-controls-pc-default--active-true', *look], width=w, height=34.0, flex_shrink=0, align_items='center', justify_content='center',
                     **outset(margin_left=12.0), **inset(0.0), **(dict(visibility='hidden') if not message else {}))
        p.words(b, words_, ['body-md-strong', 'global-text-primary', 'sitext-hover-cursor'], margin_left=0.0, margin_right=0.0, white_space='nowrap')
    p.save(); return f'27 instructions, {PAGE_WIDE * GROWN:.0f} x {PAGE_HIGH * GROWN:.0f}'
