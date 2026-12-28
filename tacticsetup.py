"""Create New Tactic, the three steps before a club has a tactic (Nathan, 25 Dec 2026 14:13, on 0.30.0: "the tactic set up screens are
poor", "I should be able to load a tactic when none have been built, too"; drawing setup-v1, "Build all as drawn").

One strip over the page: the three steps with what is chosen in each, and every button. Under it what there is to choose from, as cards
with a picture (what FM's staff recommend first), and beside that all about the one chosen: a style's moving pitch, feedback and
instructions; a formation with the squad in it. The plugin draws the pictures of the cards and the squad (TacticSetup.cs); everything
that chooses, goes on or goes back is FM's own.

FM's page: TacticalPlannerCreateNewTactic, its step is tactic.TacticCreatorCurrentStage (0, 1, 2). New templates can't be made, so the
cards stand in four that nothing in FM refers to."""
import copy

from engine import BOOL_T, ENUM_T, arg, path_vf_arg, subtree, vs
from negotiation import _kind, _move
from pitch import Inline
from popup import Unexpected, _data, _only, _open
from tactics import (CORNERS, EDGES, EQUAL, EVEN, NO_EDGE, ROLE, Parts, around, inset, outset, reference, side_class, when, wide)

PAGE, FORMATIONS = 'TacticalPlannerCreateNewTactic', 'TacticalPlannerCreateNewTacticFormationOptions'
STYLE_ROW, FORMATION_ROW = 'TacticalStylesOption', 'FormationOption'
ABOUT_STYLE, ABOUT_FORMATION = 'TacticalStylesEditCardOptionDetailsBlock_8x7', 'CreateNewTacticFormationDetails'
# FM's templates that nothing refers to, with their numbers
CARDS = {('style', True): ('CreateNewTacticTacticalStyleCard', 'd1aa991c340ff3b4a8835799bc3aa820'),
         ('style', False): ('CreateNewTacticNavBarTile', 'bb39aab07721deb47b897c662c7ef54c'),
         ('formation', True): ('CreateNewTacticIPFormationCard', 'c9ef13bae737649469b350e1db1580d6'),
         ('formation', False): ('CreateNewTacticOOPFormationCard', '4972dd1513f4741489df5fe293e0f685')}
STYLE = ('TacticalStylesEditCardSimplifiedDetailsBlock', '57f3cc65574b8ba4695ce6368035f962')

STAGE = 'tactic.TacticCreatorCurrentStage'
CHOSEN = ('tactic.TacticCreatorTacticalStyle', 'tactic.TacticCreatorIPFormation', 'tactic.TacticCreatorOOPFormation')
STYLE_NAME, FORMATION_NAME = 'data.TacticalStylesOption.Name', 'data.FormationOption.Name'
STEPS = ('Tactical Style', 'In Possession Formation', 'Out of Possession Formation')

STRIP, GAP, BAR, SIDE = 52.0, 12.0, 38.0, 714.0         # the strip; between the boxes; a box's heading; the box at the right
BETWEEN = 12.0                                         # between two cards
CARD, CARD_HIGH = 304.0, 206.0                         # a style: four in a row
STYLE_PICTURE, STYLE_SAYS = (123.0, 184.0), 80.0       # its pitch; the room for a strength and a weakness (TacticSetup.cs)
SHAPE_CARD = 240.0                                     # a formation: five in a row
SHAPE_PICTURE = (112.0, 184.0)                         # its pitch; beside it the plugin writes in the whole height
KEY = (360.0, 36.0)                                    # what the arrows on the styles' pitches are
FM_PITCH = (296.0, 456.0)                              # FM's moving pitch at its own size
SQUAD_PITCH = (436.0, 724.0)                           # the squad in the formation (TacticSetup.cs draws in the whole box)

# the greys and the accent are classes (olr-su-panel, -bar, -word in tactics.uss), so a colour theme reaches them
SOFT, WHITE = (0.663, 0.702, 0.753, 1.0), (1.0, 1.0, 1.0, 1.0)
ROUND, ROUND_EDGE = (0.247, 0.400, 0.565, 1.0), (0.435, 0.576, 0.741, 1.0)
FACE, WORD, SMALL = ['fm-universe-small-16px-no-wrap'], ['body-md'], ['body-sm']
SIDE_COLOURS = {None: (ROUND, ROUND_EDGE), True: ((0.133, 0.384, 0.373, 1.0), (0.427, 0.702, 0.675, 1.0)), False: ((0.467, 0.325, 0.227, 1.0), (0.761, 0.604, 0.471, 1.0))}
PLAIN = dict(margin_left=0.0, margin_right=0.0, white_space='nowrap')


# ---------------------------------------------------------------- what the parts are made of
def become(ctx, slot, source, start):
    """an unused template of FM's as a copy of another one, with its components and the values written into it. The copy is changed after"""
    t, s = _open(ctx, slot), _open(ctx, source); keep = {k: t.tt[k] for k in ('m_GameObject', 'm_Enabled', 'm_Script', 'm_Name', 'inlineSheet')}
    new = copy.deepcopy(s.tt); new.update(keep); t.tt.clear(); t.tt.update(new)
    t.R = t.tt['references']['RefIds']; t.refs = {r['rid']: r for r in t.R}; t.ids = {r['data'].get('m_Id') for r in t.R if r.get('data')}; t.next = max(t.refs) + 1
    mine, theirs = Inline(ctx, t), Inline(ctx, s)
    kept = {k: mine.st[k] for k in ('m_GameObject', 'm_Enabled', 'm_Script', 'm_Name') if k in mine.st}
    mine.st.clear(); mine.st.update(copy.deepcopy(theirs.st)); mine.st.update(kept); mine.save()
    return Parts(ctx, t, start=start)


def says(p, e): return bytes(((e.get('Binding') or {}).get('m_visualFunction') or {'m_inputs': {'m_variable': {'m_argumentBytes': b''}}})['m_inputs']['m_variable']['m_argumentBytes'])


def switch(p, parent, path, name='', classes=(), **style):
    """FM's switch: shows the child with the number (or yes and no) at this path"""
    new = p.add(parent, 'BindableSwitchElement', name, PAGE, p.find(PAGE, 'BindableSwitchElement', lambda d, e: e['Binding']['m_direct']['Path']['m_path'] == STAGE), classes, style)
    _data(p.t, new)['Binding']['m_direct']['Path']['m_path'] = path
    return new


def picked(p, parent, step, name='', **style):
    """a switch: the first child while nothing is chosen in this step, the second once something is (FM's own two, one counts from -1, one from 0)"""
    src, was = (ABOUT_STYLE, 'id') if step == 0 else (ABOUT_FORMATION, CHOSEN[1])
    r = p.find(src, 'BindableSwitchElement', lambda d, e: says(p, e).endswith(path_vf_arg(was)))
    if r is None: raise Unexpected(f'{src}: no switch for nothing chosen')
    new = p.add(parent, 'BindableSwitchElement', name, src, r, (), style); e = _data(p.t, new)
    e['Binding']['m_visualFunction']['m_inputs']['m_variable']['m_argumentBytes'] = list(says(p, e).replace(path_vf_arg(was), path_vf_arg(CHOSEN[step])))
    return new


def some(p, parent, path, none=False, name='OlrSome', **style):
    """what is in it shows while the list at this path has something in it (none: while it has nothing)"""
    r = p.find(ROLE[0], 'SIVisible', lambda d, e: e['name'] == 'PlayerInstructionsListVisible'); new = p.add(parent, 'SIVisible', name, ROLE[0], r, (), style)
    e = _data(p.t, new); given = says(p, e); was = path_vf_arg('data.playerrole.TacticPlayerInstructionGroup')
    if not given.endswith(was): raise Unexpected('the check for a list')
    given = given[:-len(was)] + path_vf_arg(path); at = given.index(b'BooleanVisualArg') + 16
    if given[at] != 0: raise Unexpected('the check for a list')
    e['Binding']['m_visualFunction']['m_inputs']['m_variable']['m_argumentBytes'] = list(given[:at] + bytes([none]) + given[at + 1:])
    return new


def yes(p, parent, path, no=False, name='', **style):
    """what is in it shows while the value at this path is true (no: false)"""
    r = p.find(PAGE, 'SIVisible', lambda d, e: e['name'] == 'cancel-vis'); new = p.add(parent, 'SIVisible', name, PAGE, r, (), style, {'InvertDirectBinding': int(no)})
    _data(p.t, new)['Binding']['m_direct']['Path']['m_path'] = path; return new


def about(p, parent, step, **style):
    """what is in it knows the choice of this step, as FM's `id`"""
    r = p.names(parent, ('id', CHOSEN[step]))
    if style: p.style.put(r, **style)
    return r


def named(p, parent, step, classes, **style): return p.text(about(p, parent, step, flex_shrink=1), STYLE_NAME if step == 0 else FORMATION_NAME, classes, **{**PLAIN, **style})


def ruled(corner): return {**{'border_%s_width' % e: 1.0 for e in EDGES}, **{'border_%s_radius' % c: corner for c in CORNERS}}


def panel(p, parent, name='', classes=(), rid=None, **style):
    look = {**dict(flex_direction='column', overflow='hidden'), **ruled(8.0), **inset(0.0), **outset(), **style}; classes = [*classes, 'olr-su-panel']
    if rid is None: return p.box(parent, name, classes, **look)
    p.t.refs[rid]['data']['m_Classes'] = list(classes); p.style.put(rid, **look); return rid


def bar(p, parent, inside=None):
    """a box's heading; the side of the game it is about in its colour"""
    return p.box(parent, 'OlrBar', ['olr-su-bar'], height=BAR, flex_shrink=0, flex_direction='row', align_items='center', padding_left=16.0, padding_right=16.0,
                 border_bottom_width=1.0 if inside is None else 2.0, **({} if inside is None else {'border_bottom_color': SIDE_COLOURS[inside][0]}))


def group(p, parent, name, items, chosen, card):
    """FM's list of the choices, a card each, in as many rows as they need. Two of them stand on a page, both with the whole list: the cards
    themselves know which are recommended. So neither list ever changes, and FM has no reason to choose again for the manager
    (SIRadioGroup.OnItemsChanged writes the item in the same place of a new list)"""
    r = p.find(PAGE, 'SIRadioGroup')
    return p.add(parent, 'SIRadioGroup', name, PAGE, r, ['olr-ti', 'olr-su'], {**inset(0.0), **outset(), 'flex_shrink': 0},
                 {'RadioButtonStyle': 'olr-ti-unseen', 'DefaultIndex': -1, 'ButtonsLayout': 2, 'ItemsBinding': {'m_path': items}, 'SelectionBinding': {'m_path': chosen},
                  'ItemTemplate': reference(p, 'TeamInstructionExtraOptions_8x3', CARDS[card][1])})


def ignore(p, r): d = _data(p.t, r); d['pickingMode'] = 1; d['pickingMode_UxmlAttributeFlags'] = 1; return r


# ---------------------------------------------------------------- the cards
def card_box(p, parent, width, name, picture, says):
    """a card as it is on every step: its pitch at the left (the plugin draws it), at the right the words, and under them the room the plugin
    writes in. Gives the words' box; what goes over the room is put before it"""
    card = ignore(p, p.box(parent, 'OlrSetupCard', ['olr-su-card'], width=width, height=CARD_HIGH, flex_direction='row', margin_right=BETWEEN, margin_bottom=BETWEEN,
                           **inset(10.0), **{'border_%s_width' % e: 1.0 for e in EDGES}, **{'border_%s_radius' % c: 6.0 for c in CORNERS}))
    ignore(p, p.box(card, name, ['olr-turf'], width=picture[0], height=picture[1], flex_shrink=0, **{'border_%s_radius' % c: 4.0 for c in CORNERS}))
    words = ignore(p, p.box(card, 'OlrSetupWords', margin_left=10.0, justify_content='space-between', **EVEN))
    over = ignore(p, p.box(words, 'OlrSetupOver', **EVEN)); ignore(p, p.box(words, 'OlrSetupSays', height=says, flex_shrink=0, align_self='stretch'))
    return over


def style_card(ctx, recommended, start):
    p = become(ctx, CARDS['style', recommended][0], STYLE_ROW, start); t = p.t; one = lambda n, k: _only([r for r in t.named(n) if _kind(t, r) == k], n)
    root = t.children(p.root)[0]; name, said, old = one('title', 'SIText'), one('descriptions', 'StreamedObjectList'), one('container', 'VisualElement')
    there = yes(p, root, 'Tactic.TacticalStyleIsSuggested', no=not recommended, name='OlrThere'); ignore(p, there)
    words = card_box(p, there, CARD, 'OlrSetupStyle', STYLE_PICTURE, STYLE_SAYS)
    _move(t, name, words); t.refs[name]['data']['m_Classes'] = ['body-md-strong', 'global-text-primary']
    p.style.put(name, font_size=14.0, white_space='normal', margin_left=0.0, margin_right=0.0, margin_top=0.0, margin_bottom=1.0, flex_grow=0, flex_shrink=0)
    _move(t, said, words); t.refs[said]['data']['m_Classes'] = []; p.style.put(said, **inset(0.0), **outset(), **EVEN)
    p.empty(root, [old]); p.save(); return 'a picture, the name, what it is, a strength and a weakness'


@wide('Set-up: a style FM recommends')
def style_recommended(ctx): return style_card(ctx, True, 1792000000)


@wide('Set-up: another style')
def style_other(ctx): return style_card(ctx, False, 1792010000)


def formation_card(ctx, recommended, start):
    p = become(ctx, CARDS['formation', recommended][0], FORMATION_ROW, start); t = p.t
    root = t.children(p.root)[0]; asks = _only([r for r in t.refs if _kind(t, r) == 'BindingSetter'], 'is it recommended'); old = _only(t.named('container'), 'container')
    name = _only([r for r in t.named('title') if _kind(t, r) == 'SIText' and _data(t, r)['DebugDisplay'] == 'Formation Option'], 'name')
    # its own place in the card had one value of FM's each; here it only knows the answer
    _move(t, asks, root); p.empty(asks); t.refs[asks]['data']['m_RuleIndex'] = -1; t.refs[asks]['data']['m_Classes'] = []
    there = ignore(p, yes(p, asks, 'is-suggested', no=not recommended, name='OlrThere'))
    words = card_box(p, there, SHAPE_CARD, 'OlrSetupShape', SHAPE_PICTURE, SHAPE_PICTURE[1])
    # FM's name of it gives its place to the plugin, which writes it in two sizes; without the plugin it stands here
    p.style.put(words, position='absolute', left=0.0, right=0.0, top=0.0)
    _move(t, name, words); t.refs[name]['data']['m_Classes'] = ['body-md-strong', 'global-text-primary']
    p.style.put(name, white_space='normal', margin_left=0.0, margin_right=0.0, margin_top=0.0, font_size=13.0, flex_grow=0, flex_shrink=0)
    p.empty(root, [old]); p.save(); return 'a pitch with the places and the name'


@wide('Set-up: a formation FM recommends')
def formation_recommended(ctx): return formation_card(ctx, True, 1792020000)


@wide('Set-up: another formation')
def formation_other(ctx): return formation_card(ctx, False, 1792030000)


def scroller(p, parent):
    return p.add(parent, 'SIScrollView', 'OlrSetupScroll', PAGE, p.find(PAGE, 'SIScrollView'), (), dict(padding_top=12.0, padding_left=16.0, padding_right=0.0, padding_bottom=0.0, **EVEN))


def heading(p, parent, words=None, **style):
    row = p.box(parent, 'OlrHeading', flex_direction='row', align_items='center', height=22.0, margin_bottom=10.0, flex_shrink=0, **style)
    if words: p.words(row, words, FACE + ['olr-su-word'], **PLAIN)
    return row


@wide('Set-up: the formations to choose from')
def formations(ctx):
    """FM had two tabs of rows. This block stands on the page twice, for each side of the game"""
    p = Parts(ctx, FORMATIONS, start=1792040000); t = p.t; root = t.children(p.root)[0]; p.empty(root, [r for r in t.children(root) if _kind(t, r) == 'TabGroup'])
    p.style.put(root, **outset(), **inset(0.0), **EVEN)
    top = p.box(root, 'OlrBars', height=BAR, flex_shrink=0)
    both = switch(p, top, 'inpossession', flex_grow=1)
    for inside in (False, True): p.words(bar(p, both, inside), 'IN POSSESSION FORMATIONS' if inside else 'OUT OF POSSESSION FORMATIONS', FACE + ['olr-side-word'], **PLAIN)
    page = scroller(p, root)
    row = heading(p, yes(p, page, 'has-suggestions'))
    p.words(row, 'Recommended for', FACE + ['olr-side-word'], **{**PLAIN, 'margin_right': 2.5})       # one space of this face, with the text's own edge
    which = switch(p, row, 'inpossession')
    for step in (1, 0): named(p, which, step, FACE + ['olr-side-word'])
    group(p, page, 'OlrSetupShapesFirst', 'data.FormationOptionList', 'tactic.TacticCreatorContextFormation', ('formation', True))
    row = heading(p, page, margin_top=2.0); p.words(row, 'Other formations', FACE + ['olr-side-word'], **PLAIN)
    group(p, page, 'OlrSetupShapes', 'data.FormationOptionList', 'tactic.TacticCreatorContextFormation', ('formation', False))
    p.save(); return 'the recommended ones, then the others'


# ---------------------------------------------------------------- about a style
@wide('Set-up: about a style')
def style_details(ctx):
    """its name in a bar, FM's moving pitch, what it is, what the staff say"""
    p = become(ctx, STYLE[0], ABOUT_STYLE, 1792050000); t = p.t; one = lambda n: _only(t.named(n), n)
    root = t.children(p.root)[0]; d = _data(t, root); d['Parameters'] = [x for x in d['Parameters'] if x['name'] in ('tactic', 'id')]
    p.style.put(root, **EVEN); old = one('details_container'); widget, said, title, lines = one('widget'), one('selected-tactic-desc'), one('staff-feedback-title'), one('pro-con-list')
    p.text(bar(p, root), STYLE_NAME, FACE + ['olr-su-word'], **PLAIN)
    row = p.box(root, 'OlrAbout', flex_direction='row', flex_shrink=0, height=FM_PITCH[1], margin_top=16.0, margin_left=16.0, margin_right=16.0)
    hold = p.box(row, 'OlrMoving', ['olr-turf'], width=FM_PITCH[0], height=FM_PITCH[1], flex_shrink=0, overflow='hidden', **{'border_%s_radius' % c: 6.0 for c in CORNERS})
    _move(t, widget, hold); t.refs[widget]['data']['m_Classes'] = ['row-direction-normal']; p.style.put(widget, width=FM_PITCH[0], height=FM_PITCH[1], flex_shrink=0, **inset(0.0), **outset())
    _data(t, widget)['ForcedScale'] = 1.0; _data(t, widget)['ForcedScale_UxmlAttributeFlags'] = 1
    beside = p.box(row, 'OlrBeside', margin_left=18.0, **EVEN)
    _move(t, said, beside); p.style.put(said, font_size=14.0, margin_left=0.0, margin_right=0.0, white_space='normal', flex_shrink=0)
    _move(t, title, beside); t.refs[title]['data']['m_Classes'] = [*FACE, 'olr-su-word']; p.style.put(title, flex_grow=0, flex_shrink=0, margin_top=14.0, margin_bottom=4.0, margin_left=0.0, margin_right=0.0)
    _move(t, lines, beside); p.style.put(lines, align_self='stretch', **outset(), **EVEN)
    p.empty(root, [old]); p.save(); return 'name, pitch, description, staff feedback'


def style_side(p, parent):
    """the box at the right in the first step"""
    both = picked(p, panel(p, parent, 'OlrSetupAbout', **EVEN), 0, 'OlrSetupChosen', flex_grow=1)
    # nothing chosen: the first style FM recommends. FM's list of the three, a row as high as its box, so that only the first is in view
    first = p.box(both, 'OlrSetupFirst', **EVEN); three = 'Tactic.TopThreeRecommendedTacticalStyles'
    high = BAR + 16.0 + FM_PITCH[1]
    seen = some(p, first, three, height=high, flex_shrink=0, overflow='hidden')
    rows = p.add(seen, 'StreamedObjectList', 'OlrSetupFirstStyle', ABOUT_STYLE, _only(p.tree(ABOUT_STYLE).named('in-possession-instructions'), 'a list'), (), dict(height=high, flex_shrink=0, **outset(), **inset(0.0)),
                 {'DynamicElements': 0, 'FixedElementSize': high, 'RowParamName': 'id', 'NumPreviewElements': 1, 'SetIgnorePickingMode': 1})
    d = _data(p.t, rows); d['Binding']['m_direct']['Path']['m_path'] = three; d['RowTemplate']['m_AssetGUID'] = STYLE[1]
    tag = p.box(first, 'OlrTag', position='absolute', top=0.0, right=16.0, height=BAR, justify_content='center'); p.words(some(p, tag, three), 'Recommended, not selected', SMALL, color=SOFT, **PLAIN)
    note = p.box(first, 'OlrNote', ['olr-su-bar'], flex_shrink=0, **outset(margin_top=16.0, margin_left=16.0, margin_right=16.0), **inset(12.0, 16.0), **ruled(6.0))
    p.words(note, 'Instructions', FACE + ['olr-su-word'], **{**PLAIN, 'margin_bottom': 4.0})
    p.words(note, 'Shown when a style is selected. Every instruction can be changed after the tactic is created.', WORD, color=SOFT, white_space='normal', margin_left=0.0, margin_right=0.0)
    # the one chosen
    has = p.names(both, ('id', CHOSEN[0]), ('showcurrentteaminstructions', 'const.False'), name='OlrSetupStyleChosen'); p.style.put(has, **EVEN)
    p.instance(has, STYLE, 'OlrSetupStyleShown', flex_shrink=0, height=high)
    tag = p.box(has, 'OlrTag', position='absolute', top=0.0, right=16.0, height=BAR, justify_content='center'); p.words(tag, 'Selected', SMALL, color=SOFT, **PLAIN)
    row = p.box(has, 'OlrLevels', flex_direction='row', flex_shrink=0, **outset(margin_top=14.0, margin_left=16.0, margin_right=16.0))
    for i, (words, pill) in enumerate((('Intensity', 'intensity-pill'), ('Complexity', 'complexity-pill'))):
        tile = p.box(row, 'OlrLevel', ['olr-su-bar'], flex_direction='row', align_items='center', justify_content='space-between', height=42.0, margin_left=BETWEEN if i else 0.0,
                     **inset(0.0, 14.0), **ruled(6.0), **EVEN)
        p.words(tile, words, WORD, color=SOFT, **PLAIN); p.whole(tile, ABOUT_STYLE, _only(p.tree(ABOUT_STYLE).named(pill), pill), [], **outset(), flex_shrink=0)
    row = p.box(has, 'OlrSets', flex_direction='row', **outset(margin_top=14.0, margin_left=16.0, margin_right=16.0, margin_bottom=16.0), **EVEN)
    for inside, name in ((True, 'in-possession-instructions'), (False, 'out-of-possession-instructions')):
        tile = p.box(row, 'OlrSet', [side_class(inside), 'olr-su-bar'], margin_left=0.0 if inside else BETWEEN, overflow='hidden', **ruled(6.0), **EVEN)
        top = p.box(tile, 'OlrSetHead', height=30.0, flex_shrink=0, justify_content='center', border_bottom_width=2.0, border_bottom_color=SIDE_COLOURS[inside][0], **inset(0.0, 12.0))
        p.words(top, 'In Possession' if inside else 'Out of Possession', FACE + ['olr-side-word'], **PLAIN)
        p.add(tile, 'StreamedObjectList', name, ABOUT_STYLE, _only(p.tree(ABOUT_STYLE).named(name), name), (), dict(**outset(margin_top=6.0, margin_left=6.0, margin_right=4.0, margin_bottom=4.0), **inset(0.0), **EVEN))


def formation_side(p, parent, step):
    """the box at the right in the other two: the formation's name, and under it the room the plugin draws in. FM's own pitch of the formation
    stands there until then, and stays where the plugin is switched off"""
    inside = step == 1; box = panel(p, parent, 'OlrSetupAbout', [side_class(inside)], **EVEN)
    both = picked(p, box, step, 'OlrSetupChosen', flex_grow=1)
    # nothing chosen: the plugin puts the first formation FM recommends here, with its name in the bar, in place of these words
    none = p.box(both, 'OlrSetupFirstIn' if inside else 'OlrSetupFirstOut', **EVEN); d = _data(p.t, p.words(bar(p, none, inside), 'FORMATION', FACE + ['olr-side-word'], **PLAIN)); d['name'] = 'OlrSetupNoName'; d['name_UxmlAttributeFlags'] = 1
    middle = p.box(none, 'OlrSetupNone', align_items='center', justify_content='center', **EVEN); p.words(middle, 'No formation selected', WORD, color=SOFT, **PLAIN)
    has = p.box(both, 'OlrSetupHas', **EVEN); named(p, bar(p, has, inside), step, FACE + ['olr-side-word'])
    room = p.box(has, 'OlrSetupSquadIn' if inside else 'OlrSetupSquadOut', **outset(margin_top=14.0, margin_left=16.0, margin_right=16.0, margin_bottom=14.0), **EVEN)
    name = 'TacticInstructionsIP' if inside else 'TacticInstructionsOOP'
    fm = p.add(room, 'FMTacticInstructionsWidget', 'OlrSetupPitch', ABOUT_FORMATION, _only(p.tree(ABOUT_FORMATION).named(name), name), ['tactics-visualiser-pitch', 'tactics-pitch-widget-constraints-pc'], dict(margin_top=0.0))
    ignore(p, fm)


# ---------------------------------------------------------------- the strip
def step_chip(p, parent, step, stage):
    """a step in the strip while the page is at `stage`: its number (a tick once it is behind), its name, what is chosen in it"""
    now, done = step == stage, step < stage; fill, edge = SIDE_COLOURS[(None, True, False)[step]]
    chip = p.box(parent, 'OlrStep', ['olr-su-bar' if now else 'olr-su-panel'], flex_direction='row', align_items='center', min_width=280.0, height=STRIP - 2.0, border_right_width=1.0, **inset(0.0, 18.0),
                 **(dict(border_bottom_width=3.0, border_bottom_color=edge) if now else {}))
    ring = p.box(chip, 'OlrNumber', width=26.0, height=26.0, flex_shrink=0, align_items='center', justify_content='center', margin_right=12.0, **(dict(background_color=fill) if now else {}),
                 **around(1.0, edge if now else (0.337, 0.412, 0.498, 1.0), 13.0))
    if done: p.box(ring, 'OlrTick', ['ui-concepts-tick_small'], flex_shrink=0)
    else: p.words(ring, str(step + 1), WORD, color=WHITE if now else SOFT, **PLAIN)
    words = p.box(chip, 'OlrStepWords'); p.words(words, STEPS[step], ['body-md-strong' if now else 'body-md'], color=WHITE if now or done else SOFT, **PLAIN)
    both = picked(p, words, step); p.words(both, 'Not selected', SMALL, color=SOFT, **PLAIN); chosen = _data(p.t, named(p, both, step, SMALL + ['olr-su-word'])); chosen['name'] = f'OlrSetupPicked{step}'; chosen['name_UxmlAttributeFlags'] = 1        # the plugin reads it


def wordless(p, button):
    """a button's own word, which it writes over ours ("Cancel" on Load Tactic, seen in 0.32.0 and 0.34.0): FM gives it twice, as plain text and as a
    text in the player's language, and the second wins"""
    d = _data(p.t, button); d['StaticText'] = ''; d['StaticText_UxmlAttributeFlags'] = 1; f = d['BindTextFunction']
    f['m_target']['m_guid'] = ''; f['m_inputs']['m_variable']['m_argumentBytes'] = []; f['m_outputs']['m_variable']['m_argumentBytes'] = []; d['BindTextFunction_UxmlAttributeFlags'] = 0


def reword(p, holder, words):
    """FM's button with our words in it: what it does and when it can be pressed stay FM's"""
    t = p.t; button = _only([r for r in subtree(t, holder) if _kind(t, r) == 'SIButton'], 'button'); p.empty(button, [r for r in t.children(button) if _kind(t, r) in ('SIText', 'VisualElement')])
    wordless(p, button)
    p.words(button, words, ['label-md', 'global-text-primary', 'sitext-hover-cursor'], **PLAIN); return button


# Where FM's window of saved tactics puts the one it loads. "slot" is what the window is opened with (-1: in place of the tactic in use, 0:
# as one more), "targetslot" what it asks FM for: -1, or place 1 or 2 when one more is wanted. For a club without tactics none of these is
# right: at -1 FM looks up the tactic in use, which there is not, and closes (0.45.0, 27 Dec 2026), and place 1 leaves place 0 empty.
LOADS, INTO_AS, A_OR_B = 'AddOnLoadBrowser', '29008c9566a141d44aca016da7cfbe86', '079b54afdf49eb242aba84c36407187b'
HAS, SECOND = 'tactic.HasTactic', 'tactic.TacticSlot2Valid'
IN_USE, USED = 'tactic.CurrentTacticSlot', 'currentTacticSlot'
GREATER = 4                                            # FM's ComparisonOperator
FACTS_T, LOGIC_T = b'SI.VisualScripting.StructListVisualArg`1[SI.Bindable.BooleanArg]', b'SI.VisualScripting.EnumVisualArg`1[SI.VisualScripting.VisibleFunctions+LogicOperator]'


def into(value, facts, name='targetslot', number='slot'):
    """what FM's setter is given: name becomes value while number is more than -1 and all the facts, (path, turned round), hold"""
    return (b'\x08' + path_vf_arg(value) + path_vf_arg(name) + arg(BOOL_T, b'\x00') + arg(ENUM_T, GREATER.to_bytes(4, 'little')) + path_vf_arg(number) + path_vf_arg('const.MinusOne')
            + arg(FACTS_T, bytes([len(facts)]) + b''.join(b'\x01' + vs(path.encode()) + bytes([turned]) for path, turned in facts)) + arg(LOGIC_T, bytes(4)))


def first_place(given):
    """the window's setters, (function, what it is given), with place 0 for a club without tactics, when one more is asked for. "In place of the
    tactic in use" stays FM's. Each answer rules out the others and both of FM's ask for a tactic too, so the right one comes last
    whichever value FM knows first"""
    was = [(INTO_AS, into(v, ((SECOND, turned),))) for v, turned in (('const.One', True), ('const.Two', False))]
    now = [(INTO_AS, into(v, ((SECOND, turned), (HAS, False)))) for v, turned in (('const.One', True), ('const.Two', False))]
    if any(given.count(w) != 1 for w in was): raise Unexpected('the place a tactic is loaded into')
    out = [now[was.index(g)] if g in was else g for g in given]
    out.insert(out.index(now[0]), (INTO_AS, into('const.Zero', ((HAS, True),)))); return out


def in_use(given):
    """the window's setters, with the place of the tactic in use only ever a place that is there. FM gives it out as -1 for a club without
    tactics, and the window begins with -1 before FM has said anything: with "targetslot" at -1 too, that is the load that closes FM. Now it
    begins with 0 (loads) and is FM's number only while there is one"""
    fms = (A_OR_B, b'\x05' + b''.join(path_vf_arg(x) for x in ('tactic', IN_USE, 'const.MinusOne', USED)) + arg(BOOL_T, b'\x00'))
    if given.count(fms) != 1: raise Unexpected('the place of the tactic in use')
    return [(INTO_AS, into(IN_USE, ((HAS, False),), USED, IN_USE)) if g == fms else g for g in given]


@wide('Set-up: a first tactic is loaded into the first place')
def loads(ctx):
    t = _open(ctx, LOADS); d = _only([r['data'] for r in t.R if r.get('type', {}).get('class', '').startswith('BindingSetterComponent')], 'the setters')
    was = d['BindFunction']; args = lambda f: f['m_inputs']['m_variable']; key = lambda f: (f['m_target']['m_guid'], bytes(args(f)['m_argumentBytes']))
    model = next((f for f in was if f['m_target']['m_guid'] == INTO_AS), None); new = []
    for guid, given in in_use(first_place([key(f) for f in was])):
        f = copy.deepcopy(next((f for f in was if key(f) == (guid, given)), model)); args(f)['m_argumentBytes'] = list(given); new.append(f)
    d['BindFunction'] = new
    first = _only([v['m_scopeValue'] for r in t.R for v in (r.get('data') or {}).get('ValueProperties') or [] if v['m_name'] == USED], 'what it begins with')
    if first['m_serializedData'] != 'Int|-1|': raise Unexpected('what it begins with')
    first['m_serializedData'] = 'Int|0|'
    # the button that loads, by name: the plugin leaves the set-up page once this window was closed by it (TacticLoaded.cs)
    does = lambda r: bytes((r['data'].get('Events') or {}).get('m_bytes') or []); loads = [r for r in t.R if (r.get('data') or {}).get('Events') and b'SelectedSavePlusContext' in does(r)]
    button = _only(loads, 'the button that loads')['data']; button['name'] = 'OlrLoadThis'; button['name_UxmlAttributeFlags'] = 1
    t.save(); return 'place 0 while the club has none, and never a place that is not there'


def pair(name, path):
    """a name FM's button gives the window it opens, and where its value is"""
    a, b = (b'\x01\x01' + vs(x.encode()) for x in (name, path)); size = lambda x: len(x).to_bytes(4, 'little')
    body = a + size(b) + b + b'\x00'; return size(body) + body


def adding(opens):
    """what the button sends, to add what is loaded instead of putting it in place of the tactic in use"""
    was, now = pair('slot', 'const.MinusOne'), pair('slot', 'const.Zero')
    if opens.count(was) != 1 or int.from_bytes(opens[5:9], 'little') != len(opens) - 9: raise Unexpected('what the load button sends')
    out = opens.replace(was, now); return out[:5] + (len(out) - 9).to_bytes(4, 'little') + out[9:]


def strip(p, parent):
    t = p.t; one = lambda n: _only(t.named(n), n)
    row = panel(p, parent, 'OlrSetupStrip', flex_direction='row', align_items='center', height=STRIP, flex_shrink=0, margin_bottom=GAP); _move(t, row, parent, 0)
    head = p.box(row, 'OlrSetupTitle', ['olr-su-panel'], height=STRIP - 2.0, justify_content='center', flex_shrink=0, border_right_width=1.0, **inset(0.0, 18.0))
    p.words(head, 'Create New Tactic', ['fm-universe-20px'], color=WHITE, **PLAIN)
    turns = switch(p, row, STAGE, 'OlrSetupSteps', flex_shrink=0)
    for stage in range(3):
        chips = p.box(turns, 'OlrChips', flex_direction='row')
        for step in range(3): step_chip(p, chips, step, stage)
    p.box(row, 'OlrRest', flex_grow=1)
    ends = p.box(row, 'OlrSetupButtons', flex_direction='row', align_items='center', flex_shrink=0, padding_right=10.0)
    # FM's own window of saved tactics, as its button for saved styles opens it (TacticsManageTacticalStyle), for the other kind. What is loaded is added,
    # as FM's own Load in a tactic's menu does while one is being made: that button asks for it in place of the tactic in use
    first = when(p, ends, STAGE, EQUAL, 'OlrSetupLoad'); kind = p.setter(first, 'OlrSetupKind')
    _data(t, kind)['ValueVariables'] = [{'m_name': 'addontype', 'm_scopeValue': {'m_serializedData': 'String|TACTICS_TYPE_HANDLER|'}}]
    manage = p.tree('TacticsManageTacticalStyle')
    opens = _only([r['data']['Events']['m_bytes'] for r in manage.R if b'9257d99702212e74d94996d98d379173' in bytes(((r.get('data') or {}).get('Events') or {}).get('m_bytes') or [])], 'the load button')
    load = p.add(kind, 'SIButton', 'OlrSetupLoadButton', PAGE, p.find(PAGE, 'SIButton', lambda d, e: 'button-size-medium' in (d.get('m_Classes') or [])),
                 ['global-text-primary', 'buttons-button-base-default', 'button-size-medium'], None, {'Events': {'m_bytes': list(adding(bytes(opens)))}, 'StaticText': ''})
    wordless(p, load)
    p.box(load, 'OlrFolder', ['ui-concepts-folder_small'], margin_right=6.0, flex_shrink=0); p.words(load, 'Load Tactic', ['label-md', 'global-text-primary', 'sitext-hover-cursor'], **PLAIN)
    for name, words in (('cancel-vis', 'Cancel'), ('back-vis', 'Back'), ('ip-vis', 'Next: In Possession'), ('oop-vis', 'Next: Out of Possession'), ('confirm-vis', 'Create Tactic')):
        r = one(name); _move(t, r, ends); p.style.put(r, **outset(margin_left=10.0)); reword(p, r, words)


@wide('Set-up: the page')
def page(ctx):
    p = Parts(ctx, PAGE, start=1792060000); t = p.t; one = lambda n: _only(t.named(n), n)
    root = t.children(p.root)[0]; body, header, options, left, right = one('body'), one('header'), one('Options'), one('containment-options'), one('details')
    p.style.put(root, **outset(), padding_top=0.0, padding_bottom=0.0, padding_left=0.0, padding_right=0.0, **NO_EDGE)
    strip(p, root); p.empty(root, [header])
    p.style.put(body, margin_top=0.0, **EVEN)
    # the choices
    panel(p, None, rid=left, **EVEN); p.empty(left, [r for r in t.children(left) if r != options]); t.refs[options]['data']['m_Classes'] = []; p.style.put(options, **inset(0.0), **EVEN)
    turns = _only([r for r in t.children(options) if _kind(t, r) == 'BindableSwitchElement'], 'the three lists'); d = _data(t, turns); d['name'] = 'OlrSetupStages'; d['name_UxmlAttributeFlags'] = 1
    t.refs[turns]['data']['m_Classes'] = ['flex-grow-class']; p.style.put(turns, **EVEN)
    styles, ip, oop = t.children(turns); p.empty(turns, [styles])
    first = p.box(turns, 'OlrSetupStyles', **EVEN); _move(t, first, turns, 0)
    top = bar(p, first); p.words(top, 'TACTICAL STYLES', FACE + ['olr-su-word'], **PLAIN); p.style.put(top, justify_content='space-between'); ignore(p, p.box(top, 'OlrSetupKey', width=KEY[0], height=KEY[1], flex_shrink=0)); view = scroller(p, first)
    heading(p, some(p, view, 'Tactic.TopThreeRecommendedTacticalStyles'), 'Recommended for your squad')
    group(p, view, 'OlrSetupStylesFirst', 'data.TacticalStylesOptionList', CHOSEN[0], ('style', True))
    heading(p, view, 'Other styles', margin_top=2.0); group(p, view, 'OlrSetupStylesRest', 'data.TacticalStylesOptionList', CHOSEN[0], ('style', False))
    for r, inside in ((ip, True), (oop, False)):
        t.refs[r]['data']['m_Classes'] = [side_class(inside)]; p.style.put(r, **EVEN); p.style.put(_only(t.children(r), 'the formations'), **EVEN)
    # about the one chosen
    t.refs[right]['data']['m_Classes'] = []; p.empty(right, [r for r in t.children(right) if _kind(t, r) in ('BindableSwitchElement', 'VisualElement')])
    p.style.put(right, width=SIDE, min_width=SIDE, max_width=SIDE, flex_grow=0, flex_shrink=0, **outset(margin_left=GAP))
    shown = switch(p, right, STAGE, 'OlrSetupDetails', **EVEN); style_side(p, shown)
    for step in (1, 2): formation_side(p, shown, step)
    p.save(); return 'a strip with the steps, cards, and all about the one chosen'
