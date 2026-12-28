"""The settings window behind the cog during a match (Nathan, 26 Dec 2026, on 0.37: "Mid match menus are still broken. They also don't let you
change all of the mid-match settings, which they should. It also brings back the background darkening?", and at 16:14: "There's just not much
offered in the current window ... go through all of the setting options").

FM's window has five boxes and a third of what Preferences has for a match. Every setting of FM's is the game's own wherever it is shown, so the
groups of Preferences stand here too, each the same template and set out as there (preferences.py), in four columns:

    Camera         Highlights     Replays        3D
    In-match       Sounds         Interface      Match processing
                                  Explanation

After 0.38 ("the menu could use some framing") each group has a frame, the columns end on one line, and Interface has a wider column: "Match Information
Display" broke within a word.

Not here, as nothing of a match in play goes by it: formats, saving, shortcuts, third party, colour-blind mode, match dates, room for old matches.
The plugin puts Outlier's own frame rate for matches in place of FM's, and FM's words about a setting at the foot of the third column (MatchPrefs.cs)."""
from engine import GAMEWORLD, GLOBAL, TILE_LAYOUTS, patch
from negotiation import _move
from popup import Unexpected, _only
from preferences import ABOUT, GAP, LABEL_IN, LABEL_WORD, NAME, SWITCH, SWITCH_WIDE, alias, beside_list, heading, new_panel, only, only_down, panel, remap, row, stack, taken
from staffduties import Both, dress, one
from tactics import EVEN, inset, outset
from tacticsetup import PAGE, PLAIN, ruled

CARD, LAYOUT = 'MatchPreferencesCard', 'MatchPreferencesCardGridComposition'
# where each of FM's blocks stands, in cells of 82: 20 across is 1,640 of the 1,680 a 16:9 screen has, nine down 738 of some 780 between the window's
# header and its foot (ten, as FM has it, were cut off)
PLACES, HIGH = {'CameraBlock': (0, 4), 'HighlightsBlock': (4, 4), 'AdaptiveLayoutBlock': (8, 6), 'MiscellaneousBlock': (14, 6)}, 9
FMS = {'CameraBlock': (0, 0, 4, 7), 'HighlightsBlock': (4, 0, 4, 7), 'AdaptiveLayoutBlock': (0, 7, 12, 3), 'MiscellaneousBlock': (8, 3, 4, 4), 'ReplaysBlock': (8, 0, 4, 3)}
FRAME = dict(padding_left=12.0, padding_right=10.0, padding_top=2.0)      # in a group's frame: a lit row reaches to 2 from its edge (preferences.py `two`)
BETWEEN, UNDER = 10.0, 6.0                               # between two frames; free under a group in one
FULL, FOOT = 714.0, 124.0                                # a column's height, of the 722 the plugin measured on 0.38; at least so much for a setting's name and what it does
SLIDE, VALUE = 100.0, 40.0                               # the camera's sliders, and the number beside one
CLEAR = 'olr-no-shade'                                   # matchday.uss
starts = iter(range(1796000000, 1796200000, 20000))


def block(template):
    start = next(starts)

    def reg(fn):
        def run(ctx): p = Both(ctx, template, start=start); fn(p); only_down(p); p.save(); return 'set out'
        run.__name__, run.__doc__, run.template = fn.__name__, fn.__doc__, template
        patch(GLOBAL, 'Match settings: ' + fn.__doc__)(run); return fn
    return reg


# ---------------------------------------------------------------- the window
@patch(TILE_LAYOUTS, 'Match settings: four columns')
def columns(ctx):
    """FM's five boxes on 12 by 10 cells as four columns on 20 by 9. Replays stands in the block of Interface"""
    o = ctx.objs.get(LAYOUT)
    if o is None: raise Unexpected(f'no {LAYOUT}')
    tt = o.read_typetree(); at = {g['m_elementID']: g for g in tt['m_gridComponents']}
    if {k: tuple(g['m_location'][s] for s in ('x', 'y', 'width', 'height')) for k, g in at.items()} != FMS: raise Unexpected('the boxes stand elsewhere')
    for name, (x, wide) in PLACES.items():
        g = at[name]; size = {'x': wide, 'y': HIGH}
        g['m_location'].update(x=x, y=0, width=wide, height=HIGH); g['m_minSize'] = dict(size); g['m_maxSize'] = {k: max(v, size[k]) for k, v in g['m_maxSize'].items()}
    tt['m_gridComponents'] = [at[n] for n in PLACES]; tt['m_placementBindings'] = [b for b in tt['m_placementBindings'] if b['m_elementID'] in PLACES]
    o.save_typetree(tt); return '20 x %d' % HIGH


@patch(GAMEWORLD, 'Match settings: the match stays bright behind them')
def clear(ctx):
    """FM draws a shade over everything behind each of its windows (.sicard-container-large, in --midnight-alpha-65). Behind this one it would hide what its
    settings change. The element it is on stays as it is, so a press beside the window closes it as before"""
    t = ctx.tree(CARD); root = _only(t.named('ElementBindingRoot'), 'the window')
    if not t.add_class(root, CLEAR): raise Unexpected('it has the class already')
    t.save(); return 'no shade'


# ---------------------------------------------------------------- what a column is made of
def column(p, frame, *kept):
    """an element of FM's as a column: a list that scrolls where there is less room (PrefHelp.cs knows it by its name)"""
    dress(p, frame, [], flex_grow=1, flex_shrink=1, flex_direction='column', align_items='stretch', justify_content='flex-start', **outset(), **inset(0.0))
    view = kept[0] if kept else p.add(frame, 'SIScrollView', 'OlrMatchPrefs', PAGE, p.find(PAGE, 'SIScrollView'), (), {})
    dress(p, view, [], **inset(0.0), **EVEN); return p.box(view, 'OlrMatchPrefList', align_items='stretch', flex_shrink=0, min_height=FULL)


def framed(p, parent, last=False, name='OlrMatchPrefFrame', **style):
    """a group's frame. The last of a column goes down to where the others end"""
    return p.box(parent, name, ['olr-su-card'], **{**ruled(8.0), **inset(0.0), **FRAME, **dict(flex_direction='column', align_items='stretch', flex_shrink=0, flex_grow=int(last), margin_bottom=0.0 if last else BETWEEN), **style})


def foot(p, page):
    """under the groups of the column with the most room: the setting under the mouse in any of the four, and FM's words about it (PrefHelp.cs)"""
    box = framed(p, page, True, min_height=FOOT); heading(p, box, 'Explanation'); line = p.box(box, 'OlrPrefHelp', align_items='stretch', flex_shrink=0, padding_top=8.0)
    p.words(line, 'Point at a setting to see what it does', NAME[:2], font_size=14.0, **PLAIN); p.words(line, ' ', ABOUT[:2], font_size=13.0, **{**PLAIN, 'white_space': 'normal'})


def fresh(p, parent, template, source='AllPreferencesBlock', **style):
    """one of the groups of Preferences, as FM has it there"""
    guid = _only([u['path'] for u in p.tree(source).tt['m_Usings'] if u['alias'] == template], template)
    return p.instance(parent, (template, guid), flex_shrink=0, align_self='stretch', **style)


# a group has room for the next one under it (preferences.py GAP), which is the frame's here
def whole(p, parent, template, source='AllPreferencesBlock'): return fresh(p, parent, template, source, margin_bottom=UNDER - GAP)
def ends(p, box): p.style.put(box, margin_bottom=UNDER); return box


def label(p, r): return dress(p, r, NAME, font_size=14.0, white_space='normal', **outset(margin_right=12.0), **inset(0.0), **EVEN)


# ---------------------------------------------------------------- the columns
@block('CameraBlock')
def camera(p):
    """Camera and In-match"""
    t = p.t; frame = only(p, only(p, p.root), 'VisualElement'); view = only(p, frame); inner = only(p, view); head, _, choice = t.children(inner)
    page = column(p, frame, view); _move(t, inner, framed(p, page)); panel(p, inner, head); ends(p, inner); modes, more = t.children(choice)
    dress(p, choice, [], align_items='stretch', flex_shrink=0); p.style.put(modes, margin_top=8.0, margin_bottom=8.0); dress(p, more, [], align_items='stretch', **outset())
    high, near, turned = t.children(more)
    for r in (high, near):
        box = only(p, r); line, slide = t.children(box); name, value = t.children(line); dress(p, box, [], margin_bottom=0.0); row(p, line); _move(t, slide, line, 1); label(p, name)
        dress(p, slide, [], width=SLIDE, flex_shrink=0, align_self='center'); dress(p, value, ['body-md-strong', 'global-text-primary'], width=VALUE, flex_shrink=0, text_align='middle-right', **outset(), **inset(0.0))
    line = only(p, only(p, turned)); name, switch = t.children(line); dress(p, only(p, turned), []); row(p, line); label(p, name)
    alias(p, switch, SWITCH); dress(p, switch, [], width=SWITCH_WIDE, flex_shrink=0); beside_list(p, switch)
    if remap(t, LABEL_IN, (SWITCH[2],), [switch]) != 1: raise Unexpected('the switch for Reverse Camera')
    remap(t, (LABEL_WORD,), None, [switch])
    whole(p, framed(p, page, True), 'In-machPreferencesBlock')


@block('HighlightsBlockMatch')
def highlights(p):
    """Highlights and Sounds"""
    t = p.t; root = only(p, p.root); live = only(p, root, 'SIEnabled'); page = column(p, p.box(root, 'OlrMatchPrefColumn'))
    _move(t, live, framed(p, page)); dress(p, live, [], flex_shrink=0, align_items='stretch'); dress(p, only(p, live), [], flex_shrink=0, margin_bottom=UNDER - GAP)
    box = framed(p, page, True); ends(p, new_panel(p, box, 'Sounds', [fresh(p, box, 'SoundsPreferencesBlock')]))


@block('AdaptiveLayoutBlock')
def interface(p):
    """Replays and Interface"""
    t = p.t; frame = one(p, 'block-frame'); box = one(p, 'interface-frame'); head, rows = t.children(box); mode, letters, info = t.children(rows)
    page = column(p, frame); whole(p, framed(p, page), 'ReplaysBlock', 'HighlightsPreferencesBlock')
    p.empty(mode); fresh(p, mode, 'WindowModeResolutionPreferencesBlock'); dress(p, mode, [])
    for r in (letters, info): dress(p, r, []); stack(p, r)
    dress(p, only(p, info), []); names = taken(p, rows, 'DisplayPlayerInfoPreferencesBlock', 'UsePlayersShirtPreferencesBlock'); dress(p, names, [])
    _move(t, box, framed(p, page)); inside = panel(p, box, head); ends(p, box); foot(p, page)
    for r in (mode, letters, info, names): _move(t, r, inside)
    p.empty(inside, [rows])


@block('MiscellaneousBlock')
def graphics(p):
    """3D and Match processing"""
    t = p.t; frame = only(p, one(p, 'miscellaneous')); solid = one(p, 'GraphicsOptionsVisible'); old = t.children(frame); page = column(p, frame)
    _move(t, solid, page); p.empty(solid); dress(p, solid, [], flex_shrink=0, align_items='stretch'); whole(p, framed(p, solid), '3DPreferencesBlock'); p.empty(frame, old)
    speed = taken(p, frame, 'MatchDayPreferencesBlock', 'processing_mode'); dress(p, speed, []); ends(p, new_panel(p, framed(p, page, True), 'Match processing', [speed]))
