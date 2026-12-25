"""FM's small windows with a question (Nathan, 25 Dec 2026, on 0.35: "Uses FM screen ... Same for instant result & load game."; drawings
screens/fm-windows/v1, "Build all as drawn"): a heading bar, the question, and its buttons side by side, all as wide.

GenericModalDialog is FM's one window for nearly all of its plain questions, "Load Game" among them, so all of them look like this. Its list, its
field to write in, its tick and its buttons stay FM's own, with their names: FM's code finds the buttons by them. What stands in the two buttons
FM keeps in templates of their own is dressed by the plugin (ModalLook.cs). "Instant Result" and "Team Selection" are drawn by the plugin with
clubs and players (MatchDay.cs, TeamGaps.cs); what is here shows where that is switched off, or gives a window back to FM."""
from engine import GAMEWORLD, GLOBAL, patch
from negotiation import _kind, _move, _parent
from popup import Unexpected, _only
from staffduties import Both, dress, one, put
from tactics import CORNERS, Parts, inset, outset
from tacticsetup import FACE, PLAIN, ruled

WIDE, HEAD, SIDE, GAP, HIGH = 560.0, 46.0, 26.0, 12.0, 46.0       # the window; its heading; free at its sides; between two buttons; a button
LEAST = 144.0                                                   # a button's least width: three in a row, a fourth under them
INNER = 'notifications-modal-dialog-default-default'
BUTTONS = ('primary', 'secondary', 'tertiary', 'quaternary')     # in FM's own order from the left
WORDS = ['body-md', 'global-text-primary']


def window(p):
    """the box: what the question says under a bar with its title"""
    t = p.t; box = one(p, INNER); frame = one(p, 'frame'); title, says = one(p, 'dialog-title'), one(p, 'dialog-description')
    dress(p, box, ['olr-su-panel'], width=WIDE, flex_direction='column', align_items='stretch', overflow='hidden', **ruled(8.0), **inset(0.0), **outset())
    bar = p.box(box, 'OlrAskHead', ['olr-su-bar'], height=HEAD, flex_shrink=0, flex_direction='row', align_items='center', border_bottom_width=1.0, **inset(0.0, SIDE))
    _move(t, bar, box, 0); texts = _parent(t, title); _move(t, title, bar)
    put(p, dress(p, title, FACE + ['olr-su-word'], font_size=16.0, **{**outset(), **PLAIN}), TextCase=1)
    dress(p, frame, [], flex_direction='column', align_items='stretch', justify_content='flex-start', align_self='stretch', **{**inset(22.0, SIDE), 'padding_bottom': 24.0}, **outset())
    dress(p, texts, [], align_items='stretch', align_self='stretch', flex_shrink=0, **inset(0.0), **outset(margin_bottom=22.0))
    dress(p, says, WORDS, font_size=15.0, white_space='normal', text_align='upper-left', **outset(), **inset(0.0))
    return box, frame


def across(p, rid, **style):
    """as wide as the window"""
    p.style.put(rid, **{**dict(align_self='stretch', align_items='stretch', flex_shrink=0), **style}); return rid


@patch(GLOBAL, "FM's questions: one box with a heading, the buttons as wide as each other")
def question(ctx):
    p = Both(ctx, 'GenericModalDialog', start=1796400000); t = p.t; box, frame = window(p)
    # a list to choose from, or a field to write in, where the question has one
    for name in ('si-visible-dynamic-content', 'si-visible-input-field'):
        r = across(p, one(p, name))
        while _kind(t, r) in ('SIVisible', 'VisualElement'):
            r = _only([k for k in t.children(r) if not _kind(t, k).endswith('Component')], name)
            if _kind(t, r) == 'VisualElement': dress(p, r, [], flex_direction='column', align_items='stretch', align_self='stretch', **inset(0.0), **outset())
        p.style.put(r, align_self='stretch', width=None, **outset(margin_bottom=22.0))
    # the buttons: FM's own elements in one row that breaks where they don't fit
    seen = [one(p, 'si-visible-' + n) for n in BUTTONS]; row = _parent(t, seen[0])
    if sorted(t.children(row)) != sorted(seen): raise Unexpected('other buttons')
    for i, r in enumerate(seen): _move(t, r, row, i)
    up = row
    while up != frame:
        p.style.put(up, flex_direction='row' if up == row else 'column', align_items='stretch', align_self='stretch', **inset(0.0), **outset()); up = _parent(t, up)
    p.style.put(row, width=None, flex_wrap='wrap', justify_content='flex-start', **outset(margin_right=-GAP, margin_bottom=-GAP))
    for r in seen:
        p.style.put(r, flex_grow=1, flex_shrink=0, flex_basis=LEAST, align_items='stretch', **outset(margin_right=GAP, margin_bottom=GAP))
        holder = _only(t.children(r), 'a button'); dress(p, holder, ['olr-su-bar'], align_items='stretch', align_self='stretch', min_height=HIGH, **outset(), **{f'border_{c}_radius': 4.0 for c in CORNERS})
        for b in t.children(holder):
            if _kind(t, b) == 'SIButton': p.style.put(b, flex_grow=1, min_height=HIGH, align_items='center', justify_content='center', **outset())
    # "Do not show this message again."
    tick = one(p, 'do-not-show-panel'); across(p, _parent(t, tick)); dress(p, tick, [], align_items='stretch', align_self='stretch', **inset(0.0), **outset())
    line = [r for r in t.named('dont-show-again-checkbox') if _kind(t, r) == 'VisualElement']
    p.style.put(_only(line, 'the tick'), flex_direction='row', justify_content='flex-start', align_items='center', **inset(12.0, SIDE))
    p.style.put(_only([r for r in t.named('dont-show-again-checkbox') if _kind(t, r) == 'SICheckBox'], 'its box'), **outset(margin_right=8.0))
    p.save(); return f'{WIDE:.0f} wide'


@patch(GLOBAL, 'Instant Result: the same box, where the plugin leaves it to FM')
def instant(ctx):
    p = Both(ctx, 'InstantResultPanel', start=1796420000); t = p.t; box, frame = window(p)
    plans = one(p, 'MatchPlanPresetDropdown'); p.style.put(plans, min_width=300.0); r = _parent(t, plans)
    while r != frame:
        up = _parent(t, r); (dress(p, r, []) if _kind(t, r) == 'VisualElement' else None); across(p, r, **inset(0.0), **outset(margin_bottom=22.0 if up == frame else 0.0)); r = up
    p.save(); return f'{WIDE:.0f} wide'


@patch(GAMEWORLD, 'Team Selection before a match: the same box, where the plugin leaves it to FM')
def selection(ctx):
    p = Parts(ctx, 'TeamSelectionInfoDialog', start=1796440000); window(p); p.save(); return f'{WIDE:.0f} wide'
