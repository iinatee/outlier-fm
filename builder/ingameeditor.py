"""The in-game editor (Fm Skin/screens/ingame-editor/v2; the owner on the first version, 1 Jan 2027: "Ain't great. The screens feel really
fragmented.", then "Build it as drawn").

One set of FM's templates draws the editor of a player, staff, a club, a nation and a competition: FM's data says which sections and
fields there are, and each kind of field has a template of its own. So every page changes here at once:
 * every section of a page is in view at once, as a card; no list of sections and no second row of buttons. FM has no template for that:
   four are written over ones it doesn't use (PAGE, SECTION, CARD, PART). FM's own, which shows one section, stays for a club's kits;
 * who is edited and the page's tabs stand in one strip over them, the quick actions in a card at the right;
 * what FM puts behind a third row of buttons (a club's finances and transfer clauses) stands beside each other under its name;
 * fields stand in three columns, a record with few of them in one, name at the left, what is typed or picked at the right, all in one
   kind of box. FM's own were too low for their numbers and too narrow for a date, which cut both;
 * a list has Add and Clear beside its name, and the fields of the chosen line under it. Each list keeps its own choice (FM's
   "selectedfield" is a name of the list's own);
 * the quick actions are equally wide, in groups with a name. What ends a contract is last, at the foot, on its own, with a red line;
 * attributes have the skin's colours, as everywhere else: FM's setters there follow its own colour scheme, dark red on dark blue;
 * the windows for a transfer and a loan have a line for each setting.

FM'S LISTS, seen in 0.56.0 (the owner: "This is worse and not like the drawing."): a WrappedObjectList has a class of FM's that puts its rows beside
each other and wraps them, and a row is then only as wide as what is in it. Nothing in such a row may have a width that is a share of the room
(flex-basis 0), or it has none at all: names ran down the page letter by letter. So every list here says its direction, and every row a width.

What a control is bound to and what it sends are as FM wrote them: elements are moved and dressed, nothing else. Sizes and frames are
written into the templates; ingameeditor.uss has only what FM decides while it runs (which tab is open, what a button draws itself) and
where a list in the kits differs from one on a card. Imported at the end of patches.py."""
import collections
import copy

import engine
from engine import GAMEWORLD, GLOBAL, GP_T, STR_T, Tree, Unused, arg, int_class_args, path_vf_arg, retarget, vs
from matchmenus import _list
from negotiation import _kind, _move, _parent
from pitch import PROPS, Share
from popup import Unexpected, _data, _only
from preferences import LINE, UNDER, NONE
from staffflags import _number, _over
from staffduties import dress, one, put
from tactics import EVEN, OVER, Parts, around, inset, outset
from tacticsetup import FACE, PLAIN

AS_FM = False                                            # True, and a build: the editor stays FM's own
FIELD, FILL, SEAM = (0.290, 0.353, 0.431, 1), (0.145, 0.188, 0.243, 1), (0.890, 0.910, 0.933, 0.10)      # a box's outline and ground (theme.uss --olr-border-strong, --olr-raised-2); between the page's parts
ROW, BOX, LONG, SHORT = 42.0, 30.0, 250.0, 84.0            # a field's row; the box in it: its height, its width in the windows for a move, a number's
NAME, SOFT, HEAD = ['body-md', 'global-text-primary'], ['body-sm', 'global-text-secondary'], FACE + ['olr-su-word']
ACT = 34.0                                               # a quick action's height
CONTROLS = 'BindableIntEditBox', 'BindableTextEditBox', 'SIDropdown', 'SIButton', 'SIText'
TICK = 'inputs-switch-checkbox-default-switch-false--icon-none'
starts = iter(range(1830000000, 1832000000, 40000))
PAGE, SECTION, CARD, PART = 'FavouredPeopleRow', 'CareerMilestoneYearRow', 'ClubIconNameRow', 'EditSessionClubRow'      # FM's, in use nowhere (taken.py): a page's cards; one of its sections, a card or several; a card; a part of a card
SAYS = 'aeb3536b8c3b6e64b8690d740a14587c'                # FM's function for a text with numbers in it
BY_NUMBER, MORE = '140747f179a528b4b9e2447e9eb7122f', 4      # FM's function for a class by a number; its sign for "more than"
ALL = Share(100)
FEW = 4                                                  # a record with no more fields than this is one column wide
LONG_LIST = 12                                           # one with more is a list of figures (a staff member's fourteen roles), on a page of attributes: one narrow column


Sizes = collections.namedtuple('Sizes', 'page acts field gap box column between pad line many')
BAR, GAP, EDGE = 12.0, 12.0, 1.0                         # room for FM's bar for scrolling, which is also what is between the cards and the quick actions; between two cards; a card's line
SPARE = 2.0                                              # what a line of fields or columns leaves free: one that fits to the last unit goes on in a second line in FM (0.56.0: two columns for three)


def sizes(ctx):
    """the page's width; the quick actions; a field, and between two; a field's box; a column of attributes, and between two; a card's edge to what is
    in it; a line of cards; how many columns of attributes the first card has. Three cards of one field, or one of three, or the three cards of
    attributes (many columns, one, one) fill a line"""
    page, acts, box, many = (2034.0, 332.0, 220.0, 4) if ctx.aspect == '21:9' else (1623.0, 300.0, 176.0, 3)
    pad, between = 20.0, 24.0; line = page - acts - BAR - 4.0; edge = 2 * (pad + EDGE)
    field = (line - 2 * GAP) // 3 - edge; gap = (line - edge - 3 * field) / 2
    return Sizes(page, acts, field, gap, box, (line - 2 * GAP - 3 * edge - (many - 1) * between - 2 * SPARE) // (many + 2), between, pad, line, many)


def editor(name, *templates, over=None):
    """a patch for each of these templates, which do the same job. A different FM (Unexpected) leaves that one as it is. over: a template of FM's
    that isn't used is written over, and begins as a copy of this one"""
    def reg(fn):
        for template in templates:
            def run(ctx, template=template, start=next(starts)):
                if AS_FM: return Unused("left as FM's")
                if over: _over(ctx, template, over)
                p = Parts(ctx, template, start=start); fn(p); p.save(); return 'set out'
            run.__name__, run.template = f'{fn.__name__}_{template}', template
            engine.patch(GAMEWORLD, f'In-game editor: {name}' + (f' ({template})' if len(templates) > 1 else ''))(run)
        return fn
    return reg


# ---------------------------------------------------------------- what the parts are made of
def kids(p, r): return p.t.children(r)
def under(p, r): return [r] + [x for k in kids(p, r) for x in under(p, k)]
def of(p, r, kind): return [x for x in under(p, r) if _kind(p.t, x) == kind]
def alias(p, r): return p.t.refs[r]['data'].get('m_TemplateAlias') or ''
def drop(p, *rids): [p.empty(_parent(p.t, r), only=[r]) for r in rids]
def dividers(p, r): return [x for x in under(p, r) if alias(p, x).startswith('layout-divider')]


def heading(p, r, size=19.0, **style):
    """a group's name with a line under it, as on the skin's own pages"""
    put(p, r, TextCase=1); return dress(p, r, HEAD, **{'font_size': size, 'flex_shrink': 0, 'border_bottom_width': 1.0, 'border_bottom_color': UNDER, **PLAIN, **outset(margin_bottom=4.0), **inset(0.0), 'padding_bottom': 6.0, **style})


def titled(p, parent, words, at=None, **style):
    r = heading(p, p.words(parent, words, HEAD), **style)
    if at is not None: _move(p.t, r, parent, at)
    return r


DOWN = dict(flex_direction='column', flex_wrap='nowrap', align_items='stretch')      # a list's rows under each other: FM's own class has them beside each other


def rewrap(p, r, name, classes=(), **style):
    """FM's list that makes its rows as one scrolls, as one that makes them all: as high as what is in it, and it can go on in a second line"""
    t = p.t; d = _data(t, r); up = _parent(t, r); at = kids(p, up).index(r); path = d['Binding']['m_direct']['Path']['m_path']; row, param = d['RowTemplate']['m_AssetGUID'], d['RowParamName']
    if not (path and row and param): raise Unexpected('a list without a path')
    drop(p, r); p.uid += 7; new = _list(p.ctx, t, up, p.uid, path, (None, row), name, param); _move(t, new, up, at); return dress(p, new, list(classes), **{'flex_shrink': 0, **DOWN, **style})


def filled(p, parent, path, name, empty=False, **style):
    """what is in it shows while the list at path has something in it, or (empty) nothing: FM's own function, as on its tabs"""
    r = p.add(parent, 'SIVisible', name, 'IGERecordField', _only(p.tree('IGERecordField').named('SegmentedSectionsVisible'), 'switch'), style=style, props={'StyleClassToApplyOnVisible': ''})
    f = _data(p.t, r)['Binding']['m_visualFunction']['m_inputs']['m_variable']; b = retarget(bytes(f['m_argumentBytes']), path); mark = b'BooleanVisualArg\x00'
    if b.count(mark) != 1: raise Unexpected("FM's function for a filled list")
    f['m_argumentBytes'] = list(b.replace(mark, b'BooleanVisualArg\x01') if empty else b); return r


def panel(p, r, **style):
    """a card: ground and line are the class's, so they follow the colour theme"""
    return dress(p, r, ['siblock-border'], **{**outset(), **inset(12.0, sizes(p.ctx).pad), **{f'border_{c}_radius': 8.0 for c in ('top_left', 'top_right', 'bottom_left', 'bottom_right')}, **style})


def bare(p, r, **style): return dress(p, r, [], **{**outset(), **inset(0.0), **style})
def leave(p, r, *names):
    """takes values out of an element again, so that the sheet can say them: a value written into a template beats every rule, "auto" too"""
    rules = p.style.st['m_Rules']; at = p.t.refs[r]['data'].get('m_RuleIndex', -1); gone = {PROPS[n] for n in names}
    if at >= 0: p.style.put(r); rule = rules[p.t.refs[r]['data']['m_RuleIndex']]; rule['m_Properties'] = [x for x in rule['m_Properties'] if x['m_Id'] not in gone]
    return r


def soft(p, r, **style): return dress(p, r, SOFT, **{'white_space': 'nowrap', 'flex_shrink': 0, **outset(), **inset(0.0), **style})


def named(p, r):
    """the left of a row: FM's tick of a field that may be left out, and the field's name. Its hover words lie over the name and stay"""
    bare(p, r, flex_direction='row', align_items='center', **{**EVEN, 'min_width': 0.0})
    for tick in of(p, r, 'SICheckBox'): dress(p, tick, [TICK], flex_shrink=0, **outset(margin_right=11.0)); p.style.put(_parent(p.t, tick), flex_shrink=0) if _parent(p.t, tick) != r else None
    for k in kids(p, r):
        words = [x for x in kids(p, k) if _kind(p.t, x) == 'SIText'] if _kind(p.t, k) == 'VisualElement' else [k] if _kind(p.t, k) == 'SIText' else []
        if not words: continue
        if k not in words: bare(p, k, flex_shrink=1, min_width=0.0)
        for w in words: dress(p, w, NAME, white_space='normal', flex_shrink=1, min_width=0.0, **{**outset(), **inset(0.0)})


def boxed(p, outer, width=LONG, height=BOX, centred=False, own=None):
    """the box a value stands in: every element from outer down to the control as wide and as high as it. What FM's controls draw
    themselves comes off by olr-es-row (editsearch.uss), as in Edit Search. own: a class whose rule in the sheet says the width"""
    t = p.t
    if _kind(t, outer) in CONTROLS:                      # nothing round it yet: FM's edit box in the windows for a move
        up = _parent(t, outer); at = kids(p, up).index(outer); held = p.box(up, 'OlrEditorBox'); _move(t, held, up, at); _move(t, outer, held); outer = held
    chain = [outer]
    while len(k := kids(p, chain[-1])) == 1 and _kind(t, k[0]) not in CONTROLS: chain.append(k[0])
    for r in chain: bare(p, r, width=width, height=height, flex_shrink=0, flex_grow=0, flex_direction='column', align_items='stretch', justify_content='center')
    p.style.put(chain[0], align_self='center'); last = chain[-1]; p.t.refs[last]['data']['m_Classes'] = ['olr-es-row', 'ige-field']      # ige-field: FM's word for an edit box without the ground, line and 10 px Unity gives the part one types in: they cut a number at its top
    p.style.put(last, background_color=FILL, overflow='hidden', **around(1.0, FIELD, 4.0))
    for k in kids(p, last):
        if _kind(t, k) not in ('SIVisible',) and not alias(p, k): p.style.put(k, **outset(), width=None, min_width=0.0, align_self='stretch')
        if centred: p.style.put(k, text_align='middle-center')
        if _kind(t, k) in CONTROLS[:2]: p.style.put(k, height=height - 2.0, min_height=0.0, flex_shrink=0)
        if _kind(t, k) == 'SIDropdown' and not any(c.startswith('inputs-combobox') for c in t.refs[k]['data']['m_Classes']): t.refs[k]['data']['m_Classes'] = ['inputs-combobox-default-default-validation-default']
        if _kind(t, k) == 'SIDropdown': t.refs[k]['data']['m_Classes'] = [c for c in t.refs[k]['data']['m_Classes'] if c != 'ige-dropdown']      # it kept FM's field as narrow as its words
        if _kind(t, k) in ('SIDropdown', 'SIButton'): p.style.put(k, flex_direction='row', align_items='center', justify_content='space-between', height=height - 2.0)
    if own:
        for r in chain: leave(p, r, 'width'); t.add_class(r, own)
    return last


def lined(p, r, height=ROW, line='bottom', **style):
    """a setting's own row: a thin line under it"""
    return bare(p, r, **{**dict(flex_direction='row', align_items='center', flex_shrink=0, min_height=height), f'border_{line}_width': 1.0, f'border_{line}_color': LINE, **style})


def between(p, r):
    """how far a number may go, in few words: "0 to 20" for FM's "Between 0 and 20." The two numbers are FM's, and so is the word for an amount
    (0.56.0 asked for an amount as a number: "number#1 to number#2")"""
    f = _data(p.t, r)['TextBinding'].get('m_visualFunction') or {}; a = (f.get('m_inputs') or {}).get('m_variable'); mark = vs(b'SI.VisualScripting.StructListVisualArg`1[SI.Bindable.TranslationArg]')
    b = bytes(a['m_argumentBytes']) if a else b''
    if b.count(mark) != 1 or b.count(b'inValue') != 1 or b.count(b'axValue') != 1: return
    what = b'cash' if b.count(vs(b'cash')) == 2 else b'number'
    f['m_target']['m_guid'] = SAYS; a['m_argumentBytes'] = list(b'\x02' + arg(STR_T, b'\x01' + vs(b'[%' + what + b'#1] to [%' + what + b'#2]')) + b[b.index(mark) - 4:])


def swatch(p, enabled, held):
    """a colour fills its box. FM's 200 wide round a box of 250 cut it at the right, and its button's own 12 at each side showed the ground"""
    t = p.t; p.style.put(enabled, width=None)
    for b in of(p, held, 'SIButton'): dress(p, b, ['buttons-button-secondary-default'], **outset(), **inset(0.0), **around(0.0, NONE, 3.0), width=None, height=None, min_width=0.0, max_height=None, flex_grow=1, flex_direction='row', align_items='stretch', align_self='stretch')


def value(p, enabled, width, hint=None, centred=False, own=None, height=BOX):
    """the right of a row: how far a number may go, then its box"""
    holds = [k for k in kids(p, enabled) if _kind(p.t, k) != 'SIText']; hint = hint or next((k for k in kids(p, enabled) if _kind(p.t, k) == 'SIText'), None)
    bare(p, enabled, flex_direction='row', align_items='center', flex_grow=0, flex_shrink=0)
    if hint is not None: _move(p.t, hint, enabled, 0); soft(p, hint, margin_right=14.0); between(p, hint); p.t.add_class(hint, 'olr-ige-hint')
    return boxed(p, _only(holds, 'box'), width, height, centred, own)


def field_row(p):
    """a field's template opened up into a row: (its row, the name's box, what is at the right of it)"""
    t = p.t; wide = sizes(p.ctx).field; root = _only(kids(p, p.root), 'field')
    top = _only([k for k in kids(p, root) if not _kind(t, k).endswith('Component')], 'row'); row = top
    leave(p, lined(p, root, width=wide, max_width=ALL), 'margin-right', 'min-height'); t.add_class(root, 'olr-ige-field')
    chain = [top]
    while len(kids(p, row)) == 1: row = kids(p, row)[0]; chain.append(row)
    for r in chain: bare(p, r, flex_direction='row', align_items='center', **{**EVEN, 'min_width': 0.0})
    name, *rest = kids(p, row)
    if _kind(t, name) == 'SICheckBox': named(p, row)      # a tick is the value: it and its words are the whole row
    else: named(p, name)
    return row, name, rest


# ---------------------------------------------------------------- the page
@editor('one strip with who is edited and the tabs, cards under it, the quick actions at the right', 'IGEEditDetailsBlock')
def page(p):
    t = p.t; z = sizes(p.ctx); body = one(p, 'TabContent')
    dress(p, body, ['row-direction-normal'], **inset(0.0), **outset(), align_items='stretch', **EVEN, min_height=0.0); p.style.put(one(p, 'TabSectionsContent'), **{**EVEN, 'min_width': 0.0})
    # every page of fields is a page of cards. A kit has parts that are picked one at a time: those stay one kit at a time
    guid = _number(p.ctx, PAGE); kits = 0
    for r in [r for r in under(p, body) if alias(p, r) == 'IGEEditSectionsTabs']:
        what = [m['to']['m_path'] for m in _data(t, _parent(t, r))['Mappings'] if m['from'] == 'sections']
        if len(what) != 1: raise Unexpected("which sections a page has")
        if what[0].lower().endswith('editor.sections'): kits += 1; continue
        if all(u['alias'] != PAGE for u in t.tt['m_Usings']): t.tt['m_Usings'].append({'alias': PAGE, 'path': guid, 'asset': {'m_FileID': 0, 'm_PathID': 0}}); t.tt['m_Usings'].sort(key=lambda u: u['alias'])
        t.refs[r]['data']['m_TemplateAlias'] = PAGE; _data(t, r)['templateId'] = PAGE
    if kits != 3: raise Unexpected(f'{kits} pages of kits')
    # FM gives the actions 35% of the page once they show. The width is on what is in it: with no actions (a competition) nothing is left open
    seen, frame = one(p, 'QuickActionsFrameVisible'), one(p, 'QuickActionsFrame'); put(p, seen, StyleClassToApplyOnVisible=''); p.style.put(seen, flex_shrink=0, align_items='stretch')
    drop(p, *dividers(p, frame), one(p, 'QuickActionsTitleText')); panel(p, frame, width=z.acts, flex_grow=1, flex_direction='row')
    # as high as the page, so that what ends a contract can stand at the foot
    for n in ('Nation', 'Player', 'Person', 'Club'):
        side = _only([r for r in kids(p, one(p, 'IgeIndexToContentSwitch')) if _data(t, r).get('name') == n], n)
        for r in under(p, side): p.style.put(r, flex_grow=1)
    # the strip: face or badge and name, the tabs, and where this is at its end
    strip, seen, chip = one(p, 'TabButtonsPanel'), one(p, 'EditingChipVisible'), one(p, 'EditingChip'); panel(p, strip, flex_direction='row', align_items='center', height=56.0, flex_shrink=0, margin_bottom=GAP, padding_top=0.0, padding_bottom=0.0)
    _move(t, seen, strip, 0); dress(p, seen, [], **outset(margin_right=30.0), flex_shrink=0, padding_right=30.0, border_right_width=1.0, border_right_color=SEAM)
    dress(p, chip, ['row-direction-normal'], align_items='center', height=54.0); drop(p, one(p, 'EditingIcon'), one(p, 'EditingLabel')); dress(p, one(p, 'EditingEntityTypeIconSwitch'), [], **outset(margin_right=12.0), flex_shrink=0)
    for r in of(p, chip, 'BindingRemapper'):
        dress(p, r, [], **outset()); pic = _only(kids(p, r), 'picture')
        if alias(p, pic) == 'thumbnails-alt-person-picture': dress(p, pic, ['thumbnails-alt-person-picture-property-1-44px'], **outset())
        else: dress(p, pic, [], width=38.0, height=38.0)
    for r in kids(p, one(p, 'EditingNameSwitch')): dress(p, r, ['body-md-strong', 'global-text-primary', 'content-no-wrap'], font_size=20.0, **outset(), **inset(0.0))
    tabs = _only([r for r in kids(p, strip) if _kind(t, r) == 'ButtonGroup'], 'tabs'); dress(p, tabs, ['row-direction-normal', 'olr-ige-tabs', 'olr-ige-pages'], flex_grow=1, height=54.0, align_items='stretch', **outset(), **inset(0.0))
    soft(p, p.words(strip, 'In-Game Editor', SOFT), margin_left=None)


@editor('a page of cards, one for each of its sections', PAGE, over='IGEEditSectionsTabs')
def cards(p):
    t = p.t; z = sizes(p.ctx); root = _only([r for r in kids(p, p.root) if _kind(t, r) == 'BindingExpect'], 'page'); like = _only([r for r in of(p, root, 'SIScrollView')], 'page that scrolls'); drop(p, *kids(p, root)); t.tt['m_Usings'] = []
    src = 'IGEEditSectionsTabs'; scroll = p.add(root, 'SIScrollView', 'OlrEditorPage', src, _only([r for r in p.tree(src).refs if _kind(p.tree(src), r) == 'SIScrollView'], 'page'), ['flex-grow-class']); p.uid += 7
    p.style.put(root, flex_grow=1, min_height=0.0); p.style.put(scroll, flex_grow=1, flex_shrink=1, min_height=0.0)
    line(p, _list(p.ctx, t, scroll, p.uid, 'sections', (None, _number(p.ctx, SECTION)), 'OlrEditorCards', 'field'))


def line(p, r):
    """cards beside each other, in as many lines as they need, those of a line equally high. The last one's space at its right isn't counted"""
    return leave(p, dress(p, r, ['olr-ige-cards'], flex_direction='row', flex_wrap='wrap', align_items='stretch', flex_shrink=0, **outset()), 'margin-right')


def expects(p):
    """a template over FM's record of fields (its parameter is "field"), with nothing in it yet"""
    root = _only(kids(p, p.root), 'field')
    if _kind(p.t, root) != 'BindingExpect': raise Unexpected('a record that takes no field')
    drop(p, *kids(p, root)); p.t.tt['m_Usings'] = []; return dress(p, root, [], flex_grow=1)


@editor('a section: a card, or one for each of the sections in it', SECTION, over='IGERecordField')
def section(p):
    """FM shows a second row of buttons for the sections in a section, so there every one of them is a page of its own"""
    root = expects(p); z = sizes(p.ctx); p.instance(filled(p, root, 'field.Sections', 'OlrSectionAlone', empty=True, flex_grow=1), (CARD, _number(p.ctx, CARD)), 'OlrEditorCard', flex_grow=1)
    held = filled(p, root, 'field.Sections', 'OlrSectionOfSections', width=z.page - z.acts - BAR); p.uid += 7
    r = line(p, _list(p.ctx, p.t, held, p.uid, 'field.Sections', (None, _number(p.ctx, CARD)), 'OlrEditorCards', 'field'))
    p.t.add_class(r, 'olr-ige-small')
    if p.ctx.aspect == '21:9': p.t.add_class(r, 'olr-ige-four')      # the lists under a player's attributes: four in a line (the sheet). At 16:9 a field has no room in a quarter


@editor('a card: the name of its section, and what FM has for that kind', CARD, over='IGERecordField')
def card(p):
    t = p.t; z = sizes(p.ctx); root = expects(p); src = 'IGEEditSectionsTabs'; s = p.tree(src)
    # FM's rows of buttons within a section (IGESegmentedSections) keep their choice under this name, which every card needs for itself
    names = _only(s.named('FirstTabBindVariables'), 'names'); kept = [v for v in _data(s, names)['ValueVariables'] if v['m_name'] == 'tertiaryTabsSelectionId']
    if len(kept) != 1: raise Unexpected("the choice of a section's own buttons")
    own = p.add(root, 'BindingVariables', 'OlrCardChoice', src, names, props={'ValueVariables': kept, 'ReferenceVariables': []}); p.style.put(own, flex_grow=1, margin_right=GAP, margin_bottom=GAP)
    held = panel(p, p.box(own, 'OlrCard'), flex_grow=1, max_width=z.line)
    # its name, where the section has fields of its own. A list has it beside its buttons, a section of groups has a name on each
    heading(p, p.text(filled(p, held, 'field.Fields', 'OlrSectionNamed', flex_shrink=0), 'field.Name', HEAD))
    p.add(held, 'DynamicItem', 'OlrCardContent', src, _only(s.named('SubsectionDynamicItem'), 'content'), (), dict(flex_grow=1))


@editor('a part of a card: its name, and what FM has for that kind', PART, over='IGERecordField')
def part(p):
    z = sizes(p.ctx); root = expects(p); dress(p, root, [], width=z.field, flex_grow=0, flex_shrink=0, **outset(margin_right=z.gap - SPARE))
    heading(p, p.text(filled(p, root, 'field.Fields', 'OlrSectionNamed', flex_shrink=0), 'field.Name', HEAD), 15.5, border_bottom_width=0.0)
    p.add(root, 'DynamicItem', 'OlrPartContent', 'IGEEditSectionsTabs', _only(p.tree('IGEEditSectionsTabs').named('SubsectionDynamicItem'), 'content'), (), dict(flex_grow=1))


@editor('the kits of a club, one at a time, their names over it', 'IGEEditSectionsTabs')
def sections(p):
    t = p.t; content = one(p, 'Content'); both = _parent(t, content); tabs = _only([k for k in kids(p, both) if k != content], 'tabs')
    first, second = (_only([r for r in under(p, x) if _kind(t, r) == 'ButtonGroup'], 'buttons') for x in (tabs, one(p, 'TabGroupSecondLayer')))
    panel(p, both, flex_grow=1, min_height=0.0, margin_right=BAR); p.style.put(tabs, flex_grow=0, flex_shrink=0); p.style.put(one(p, 'TabGroupSecondLayer'), flex_grow=0, flex_shrink=0)
    for r in (first, second): dress(p, r, ['row-direction-normal', 'olr-ige-tabs'], flex_shrink=0, height=42.0, align_items='stretch', background_color=NONE, border_bottom_width=1.0, border_bottom_color=UNDER, **outset(margin_bottom=12.0), **inset(0.0))
    for r in (tabs, one(p, 'TabGroupSecondLayer')):
        for k in kids(p, r):
            if _kind(t, k) == 'SwitchElement': p.style.put(k, flex_grow=0, flex_shrink=0, height=0.0)
    dress(p, content, ['olr-ige-kits'], flex_direction='row', align_items='stretch', **EVEN, min_width=0.0, min_height=0.0)
    item = one(p, 'SubsectionDynamicItem'); holder = _parent(t, item); named_ = filled(p, holder, 'field.Fields', 'OlrSectionNamed', flex_shrink=0); _move(t, named_, holder, 0); heading(p, p.text(named_, 'field.Name', HEAD))


# ---------------------------------------------------------------- the fields
def fields(p, r):
    """a record's fields: one under the other, or beside each other in as many lines as they need (olr-ige-wide and the kits, in the sheet)"""
    return leave(p, rewrap(p, r, 'OlrEditorFields', ['olr-ige-fields']), 'flex-direction', 'flex-wrap')


def counted(p, parent, path, name):
    """FM counts the list at path, as it counts a page's sections: what is in it can go by the number, under this name"""
    src = 'IGEEditSectionsTabs'; s = p.tree(src); first = _only(s.named('FirstTabLayerSetter'), 'count')
    d = _data(s, first); count = [f for f in d['BindFunction'] if b'sectionCount' in bytes(f['m_inputs']['m_variable']['m_argumentBytes'])]; var = [v for v in d['ValueVariables'] if v['m_name'] == 'sectionCount']
    if len(count) != 1 or len(var) != 1: raise Unexpected('how FM counts')
    f = copy.deepcopy(count[0]); b = bytes(f['m_inputs']['m_variable']['m_argumentBytes']); was, old = (path_vf_arg(x) for x in ('sections', 'sectionCount'))
    if b.count(was) != 1 or b.count(old) != 1: raise Unexpected('what FM counts')
    f['m_inputs']['m_variable']['m_argumentBytes'] = list(b.replace(was, path_vf_arg(path)).replace(old, path_vf_arg(name)))
    return p.add(parent, 'BindingSetter', 'OlrCount', src, first, props={'ValueVariables': [{**copy.deepcopy(var[0]), 'm_name': name}], 'ReferenceVariables': [], 'BindFunction': [f]})


def by_count(p, parent, counted_as, most, more, fewer, name):
    """a class by that number, with FM's own function for it: more than most, or not"""
    like = 'TacticalPlannerTeamShapeTableTemplate'; l = p.tree(like); by = next(r for r in l.refs if _kind(l, r) == 'SIStyleSetter' and _data(l, r)['BindFunction']['m_target']['m_guid'] == BY_NUMBER)
    r = p.add(parent, 'SIStyleSetter', name, like, by); _data(p.t, r)['BindFunction']['m_inputs']['m_variable']['m_argumentBytes'] = list(int_class_args(counted_as, MORE, most, more, fewer)); return r


@editor('fields in three columns, a few in one', 'IGERecordField')
def record(p):
    """a class by how many fields the record has; where they stand by it is in the sheet"""
    t = p.t; old = one(p, 'FieldsStreamedObjectList'); root = _parent(t, old)
    there = filled(p, root, 'field.Fields', 'OlrFieldsThere', flex_shrink=0); _move(t, there, root, 0)      # a section of groups has none, and no width from them
    wide = by_count(p, counted(p, there, 'field.Fields', 'olrfields'), 'olrfields', FEW, 'olr-ige-wide', 'olr-ige-slim', 'OlrFieldColumns')
    _move(t, old, by_count(p, wide, 'olrfields', LONG_LIST, 'olr-ige-long', 'olr-ige-usual', 'OlrFieldsMany')); fields(p, old); rewrap(p, one(p, 'SectionsStreamedObjectList'), 'OlrEditorGroups')


@editor('a group of fields under its name, no boxes round boxes', 'IGERecordGroup')
def group(p):
    t = p.t
    for r in kids(p, _only(kids(p, _only(kids(p, p.root), 'group')), 'kinds')):
        bare(p, r, padding_bottom=10.0, background_color=NONE); drop(p, *dividers(p, r))
        for w in kids(p, r):
            if _kind(t, w) != 'SIText': continue
            if _data(t, w)['name'] == 'GroupHeading': heading(p, w)
            elif _data(t, w)['name'] == 'AttributesRangeText': drop(p, w)      # "Select and change the value in the input box to edit the attribute", on every card of them: wider than the card
            else: soft(p, w, margin_bottom=6.0, white_space='normal', flex_shrink=1, width=sizes(p.ctx).column)      # how far a reputation may go


@editor("a field's row", 'IGEStringField', 'IGEDatabaseRecordField', 'IGEDropdownField', 'IGEDateField', 'IGEIntegerField', 'IGEColourField')
def field(p):
    t = p.t; row, _, rest = field_row(p); box = sizes(p.ctx).box; whole = bool(of(p, row, 'BindableIntEditBox'))
    enabled = rest[0]; hint = next((r for r in rest[1:] if _kind(t, r) == 'SIText'), None)
    dates = [r for r in under(p, enabled) if alias(p, r) == 'DateSelectorWidget']
    if dates:                                            # with and without its year: FM shows one of the two
        both = _parent(t, _parent(t, dates[0]))
        for r in (enabled, both): bare(p, r, flex_shrink=0, width=None, align_items='stretch')
        for d in dates: boxed(p, _parent(t, d), box)
        return
    held = value(p, enabled, SHORT if whole else box, hint, own='olr-ige-number' if whole else None)
    if p.t.tt['m_Name'] == 'IGEColourField': swatch(p, enabled, held); return
    for b in of(p, held, 'SIButton'):                    # a record is looked up in a window: its button is the box
        p.style.put(b, **inset(0.0, 12.0), border_top_width=0.0, border_right_width=0.0, border_bottom_width=0.0, border_left_width=0.0)      # it has a frame of its own
        for w in kids(p, b): p.style.put(w, **{**outset(), 'flex_grow': 1})


@editor('an amount, how far it may go under its name', 'IGECashField')
def cash(p):
    """how far an amount may go is long ("Between 0 and 1,000,000,000.") and so are the names of these: it stands under the name"""
    t = p.t; row, name, (enabled,) = field_row(p); said = _only([k for k in kids(p, enabled) if _kind(t, k) == 'SIText'], 'range'); money(p, name, enabled, said, max(sizes(p.ctx).box, 196.0))


def money(p, name, enabled, said, wide=LONG):
    t = p.t; row = _parent(t, name); left = p.box(row, 'OlrEditorAmount', **EVEN, min_width=0.0, justify_content='center'); _move(t, left, row, 0)
    for r in (name, said): _move(t, r, left)
    p.style.put(name, flex_grow=0, flex_shrink=0, flex_basis=None); between(p, said); soft(p, said, font_size=11.0)
    held = kids(p, enabled); bare(p, enabled, flex_direction='row', align_items='center', flex_grow=0, flex_shrink=0); boxed(p, _only(held, 'amount'), wide)


@editor('a tick and its words', 'IGEBooleanField')
def tick(p):
    field_row(p)


@editor('a value that can only be read', 'IGELabel', 'IGEFallbackField')
def label(p):
    t = p.t; wide = sizes(p.ctx).field; root = _only(kids(p, p.root), 'field'); leave(p, lined(p, root, width=wide, max_width=ALL), 'margin-right', 'min-height'); t.add_class(root, 'olr-ige-field'); r = root
    while _kind(t, kids(p, r)[0]) != 'SIText': r = kids(p, r)[0]; bare(p, r, flex_direction='row', align_items='center', flex_grow=1)
    name, says = kids(p, r); dress(p, name, NAME, **EVEN, white_space='normal', **outset()); dress(p, says, ['body-md-strong', 'global-text-primary'], flex_shrink=0, **outset(margin_left=14.0))


@editor('a list with Add and Clear beside its name, the fields of the chosen line under it', 'IGEListField')
def picked(p):
    """relationships, injuries, bans. In the kits the same list stands at the left and the fields at its right: what differs there is in the sheet"""
    t = p.t; z = sizes(p.ctx); root = _only(kids(p, p.root), 'page'); left = one(p, 'LHS'); right = _only([k for k in kids(p, root) if _kind(t, k) == 'SIScrollView'], 'fields'); buttons = one(p, 'Buttons')
    drop(p, *[k for k in kids(p, root) if alias(p, k).startswith('layout-divider')], one(p, 'ButtonsDivider'), one(p, 'TableHeader'))
    dress(p, root, ['olr-ige-picked'], flex_grow=1)
    top = p.box(root, 'OlrListHead', ['olr-ige-named'], width=z.field, max_width=ALL, flex_direction='row', align_items='flex-end', justify_content='flex-end', flex_shrink=0); _move(t, top, root, 0); _move(t, p.box(root, 'OlrListLine', ['olr-ige-name'], height=1.0, background_color=UNDER, margin_bottom=4.0, flex_shrink=0), root, 1)
    t.add_class(heading(p, p.text(top, 'field.Name', HEAD), border_bottom_width=0.0, margin_bottom=0.0, flex_grow=1, flex_shrink=1), 'olr-ige-name'); _move(t, buttons, top); dress(p, buttons, ['row-direction-normal'], flex_shrink=0, **outset(), **inset(0.0))
    for b in of(p, buttons, 'SIButton'):                 # words, not boxes: there is one pair on every list
        p.style.put(b, height=26.0, min_height=0.0, min_width=0.0, flex_direction='row', align_items='center', background_color=NONE, **around(0.0, NONE), **outset(margin_left=10.0), **inset(0.0, 4.0))
        drop(p, *[k for k in kids(p, b) if _data(t, k).get('name') == 'trailing-icon'])
        for w in kids(p, b):
            if _kind(t, w) != 'SIText': p.style.put(w, margin_right=5.0)
    leave(p, left, 'width'); t.add_class(left, 'olr-ige-left')
    empty = one(p, 'EmptyList'); drop(p, *kids(p, empty)); p.style.put(empty, align_items='center', justify_content='center', min_height=64.0); soft(p, p.words(empty, 'None yet', SOFT))
    lines = _only([r for r in under(p, left) if _kind(t, r) == 'SIScrollView'], 'lines'); dress(p, lines, ['olr-ige-rows'], flex_shrink=1, **outset())
    leave(p, p.style.put(right, flex_shrink=1, min_width=0.0), 'width', 'margin-left'); t.add_class(right, 'olr-ige-right')
    for r in t.named('FieldDetails_NoVisible'): drop(p, *kids(p, r))      # the list says already that it has nothing in it
    dress(p, one(p, 'FieldDetails_Visible'), []); chosen = one(p, 'Temp'); dress(p, chosen, ['olr-ige-chosen'], **outset())
    heading(p, _only([r for r in of(p, chosen, 'SIText') if _data(t, r)['TextBinding']['m_direct']['Path']['m_path'] == 'selectedfield.RowName'], 'chosen'))
    fields(p, _only(of(p, right, 'StreamedObjectList'), 'its fields'))


@editor("a line of a list, a kit's part with a large picture", 'IGEListItem')
def line_of_list(p):
    t = p.t; big = 76.0; row = one(p, 'IGEListItem'); p.style.put(row, margin_left=0.0); icons = one(p, 'KitIcons'); p.style.put(icons, height=big, align_items='center')
    for n in ('ShirtFrontImage', 'SocksImage', 'ShortsImage'): p.style.put(one(p, n), width=big, height=big)
    for n, round_ in (('2DIcon', big / 2), ('TextBar', 12.0)):
        box = one(p, n); dress(p, box, ['flex-no-shrink-class', 'justify-content-center'], width=68.0, height=68.0, margin_left=4.0, margin_right=4.0, align_items='stretch', overflow='hidden', **{f'border_{c}_radius': round_ for c in ('top_left', 'top_right', 'bottom_left', 'bottom_right')})
    for n, round_ in (('Icon2DLayerInner', big / 2), ('TextBarLayerInner', 10.0)):
        inner = one(p, n); dress(p, inner, ['flex-no-shrink-class'], width=62.0, height=62.0, align_self='center', **{f'border_{c}_radius': round_ for c in ('top_left', 'top_right', 'bottom_left', 'bottom_right')})
    for n in ('2DIconText', 'TextBarText'):
        r = one(p, n); p.style.put(r, position='absolute', **OVER, font_size=32.0, text_align='middle-center', **outset(), **inset(0.0)); p.style.put(_parent(t, r), position='absolute', **OVER, width=None, height=None)


@editor("a kit's style, large, as wide as two fields", 'IGEKitStyleField')
def style_of_kit(p):
    t = p.t; z = sizes(p.ctx); root = _only(kids(p, p.root), 'style'); big = 190.0 if z.field > 450 else 170.0
    dress(p, root, ['ige-field'], flex_direction='row', align_items='center', width=2 * z.field + z.gap, height=big + 40.0, flex_shrink=0, background_color=FILL, **around(0.0, NONE, 6.0), **outset(margin_top=10.0, margin_bottom=10.0, margin_right=z.gap), **inset(0.0, 26.0))
    p.style.put(one(p, 'Shirts'), flex_grow=0, flex_shrink=0, flex_basis=None, height=big)
    for n in ('ShirtFrontImage', 'ShirtOutfieldImage', 'SocksImage', 'ShortsImage'): p.style.put(one(p, n), width=big, height=big)
    p.style.put(one(p, '2DIconText'), font_size=62.0, left=0.0, right=0.0, top=big * .3, bottom=None, text_align='middle-center')
    drop(p, *dividers(p, root)); says = _only([k for k in kids(p, root) if _kind(t, k) == 'BindingSetter'], 'says'); p.style.put(says, margin_left=30.0, justify_content='center')
    p.style.put(kids(p, says)[0], flex_grow=0); dress(p, one(p, 'StyleText'), ['body-md-strong', 'global-text-primary'], font_size=19.0, **outset(margin_bottom=4.0)); soft(p, one(p, 'StyleDescription'), margin_bottom=14.0)
    p.style.put(one(p, 'NavigationPanel'), justify_content='flex-start', align_items='center', flex_grow=0); p.style.put(one(p, 'Buttons'), margin_left=0.0, margin_right=10.0)


@editor('what FM has behind a third row of buttons, beside each other', 'IGESegmentedSections')
def segmented(p):
    """a club's finances (General, Other Income, Debt and Loans) and transfer clauses (five lists)"""
    t = p.t; z = sizes(p.ctx); root = _only(kids(p, p.root), 'section'); drop(p, one(p, 'SegmentBindVariables')); heading(p, one(p, 'SectionHeading')); t.tt['m_Usings'] = []; p.uid += 7
    dress(p, _list(p.ctx, t, root, p.uid, 'field.SegmentedSections', (None, _number(p.ctx, PART)), 'OlrEditorParts', 'field'), ['olr-ige-parts'], flex_direction='row', flex_wrap='wrap', align_items='stretch', flex_shrink=0, min_width=3 * z.field + 3 * z.gap, **outset(margin_right=-z.gap))


# ---------------------------------------------------------------- attributes, ability, reputation
@editor('attributes in columns beside each other', 'IGEAttributesRecordField')
def columns(p):
    """up to two groups (Hidden Attributes: General and Tendencies) stand under each other in one column, more beside each other"""
    t = p.t; z = sizes(p.ctx); rewrap(p, one(p, 'FieldList'), 'OlrEditorAttributes', min_width=z.column); old = one(p, 'SectionsList'); up = _parent(t, old); at = kids(p, up).index(old)
    there = filled(p, up, 'field.Sections', 'OlrGroupsThere', flex_shrink=0); _move(t, there, up, at); held = by_count(p, counted(p, there, 'field.Sections', 'olrgroups'), 'olrgroups', 2, 'olr-ige-beside', 'olr-ige-under', 'OlrGroupColumns')
    _move(t, old, held); leave(p, rewrap(p, old, 'OlrEditorColumns', ['olr-ige-columns'], max_width=z.many * (z.column + z.between) + SPARE), 'flex-direction', 'flex-wrap', 'align-items', 'margin-right')


@editor('a column of attributes', 'IGEAttributesRecordGroup')
def column(p): z = sizes(p.ctx); dress(p, kids(p, p.root)[0], ['olr-ige-column'], min_width=z.column)


@editor('attributes under the name of their group', 'IGEAttributesGroup')
def attributes(p):
    dress(p, one(p, 'GroupHeading'), FACE + ['global-text-secondary'], font_size=15.5, flex_shrink=0, **PLAIN); put(p, one(p, 'GroupHeading'), TextCase=1); p.style.put(one(p, 'GroupHeading'), **outset(margin_top=6.0, margin_bottom=2.0), **inset(0.0)); drop(p, *dividers(p, p.root))
    rewrap(p, one(p, 'FieldList'), 'OlrEditorAttributes', **outset(margin_bottom=4.0)); p.style.put(one(p, 'SubGroupsList'), **DOWN)


def colours(ctx):
    """FM's own function for the word on a staff member's badge, which is what the skin colours every attribute by (patches.attribute_colours)"""
    t = Tree(ctx.other(GLOBAL)['AttributeBadgeNonPlayer']); f = _data(t, _only(t.named('adjectives-container'), 'words'))['BindFunction']
    if b'ColourColumn' not in bytes(f['m_inputs']['m_variable']['m_argumentBytes']): raise Unexpected('the staff badge has no colours')
    return f


@editor("an attribute in the skin's colour, its number in a box", 'IGEAttributesIntegerField')
def attribute(p):
    t = p.t; f = colours(p.ctx); setters = of(p, p.root, 'SIStyleSetter')
    if len(setters) != 3: raise Unexpected(f'{len(setters)} colours')
    for r in setters:
        d = _data(t, r); was = bytes(d['BindFunction']['m_inputs']['m_variable']['m_argumentBytes'])
        if not was.endswith(b'field.PropertyValue'): raise Unexpected('a colour that goes by something else')
        new = copy.deepcopy(f); a = new['m_inputs']['m_variable']; a['m_argumentBytes'] = list(retarget(bytes(a['m_argumentBytes']), 'field.PropertyValue')); d['BindFunction'] = new
    p.style.put(kids(p, p.root)[0], max_width=None, align_items='stretch'); root = one(p, 'IGEIntegerField'); lined(p, root, 30.0); row = root
    while len(kids(p, row)) == 1: row = kids(p, row)[0]; bare(p, row, flex_direction='row', align_items='center', **EVEN, min_width=0.0)
    name, enabled = kids(p, row); named(p, name); r = enabled
    # the box is the outermost of the three; FM's class on it keeps the number whole and in the middle
    while r != setters[0]: bare(p, r, flex_shrink=0); r = _only(kids(p, r), 'number')
    dress(p, setters[0], ['ige-attributes-input-field'], width=46.0, height=24.0, flex_shrink=0, align_items='center', justify_content='center', background_color=FILL, **around(1.0, FIELD, 4.0), **outset(), **inset(0.0))
    for r in setters[1:]: bare(p, r, align_items='center', justify_content='center', background_color=NONE)
    p.style.put(_only(of(p, p.root, 'BindableIntEditBox'), 'number'), **outset(), min_height=0.0, height=22.0, align_items='center', justify_content='center', text_align='middle-center')


@editor('ability, its numbers side by side; reputation, as a column of attributes', 'IGEAbilityRecordField', 'IGEReputationRecordField')
def abilities(p):
    """the two numbers, then what FM recommends, in one line"""
    t = p.t; r, plain_ = one(p, 'SectionsList'), one(p, 'FieldList'); side = dict(flex_direction='row', flex_wrap='wrap', align_items='center'); root = _only(kids(p, p.root), 'field')
    if t.tt['m_Name'] == 'IGEReputationRecordField':
        bare(p, root, width=sizes(p.ctx).column, **DOWN); rewrap(p, r, 'OlrEditorNumbers'); rewrap(p, plain_, 'OlrEditorNumbers'); return
    z = sizes(p.ctx); bare(p, root, max_width=z.many * (z.column + z.between) - z.between, **side); _move(t, r, _parent(t, r), 0)
    rewrap(p, r, 'OlrEditorNumbers', **side); rewrap(p, plain_, 'OlrEditorNumbers', **side)


@editor('ability and reputation: name, number, how far it may go', 'IGEAbilityIntegerField', 'IGEReputationIntegerField')
def ability(p):
    t = p.t; root = _only(kids(p, p.root), 'field'); wide = p.ctx.aspect == '21:9'; row = root; small = t.tt['m_Name'] == 'IGEReputationIntegerField'
    if small: lined(p, root, 34.0, width=sizes(p.ctx).column)
    else: bare(p, root, flex_direction='row', align_items='center', height=52.0, margin_right=26.0 if wide else 8.0)
    while len(kids(p, row)) == 1: row = kids(p, row)[0]; bare(p, row, flex_direction='row', align_items='center', flex_grow=1 if small else 0)
    name, enabled = kids(p, row); named(p, name); p.style.put(name, flex_grow=1 if small else 0, flex_basis=None, flex_shrink=0, margin_right=0.0 if small else 12.0 if wide else 8.0)
    said = next((k for k in kids(p, enabled) if _kind(t, k) == 'SIText'), None); held = value(p, enabled, 62.0 if small else 76.0 if wide else 60.0, height=24.0 if small else BOX, centred=True)
    if said is not None: _move(t, said, enabled); p.style.put(said, margin_left=10.0 if wide else 6.0, margin_right=0.0)
    if small: return
    p.style.put(held, height=38.0); p.style.put(kids(p, held)[0], font_size=18.0, height=36.0)
    for r in (x for x in under(p, enabled) if x not in (enabled, held, said) and _kind(t, x) == 'SIEnabled'): p.style.put(r, height=38.0)


@editor('ability: what FM recommends in plain words', 'IGEAbilityLabel')
def recommended(p):
    t = p.t; root = _only(kids(p, p.root), 'field'); drop(p, *dividers(p, root)); bare(p, root, height=52.0, justify_content='center')
    name, badge = kids(p, kids(p, one(p, 'IGELabelField'))[0]); bare(p, one(p, 'IGELabelField'), flex_grow=0); soft(p, name, margin_right=7.0); bare(p, badge, background_color=NONE)
    dress(p, kids(p, badge)[0], ['body-sm-strong', 'global-text-primary'], **outset(), **inset(0.0))


# ---------------------------------------------------------------- quick actions
@editor("a quick action's button, as wide as its place", 'IGEActionButtonWidget', 'IGEActionButtonPopupWidget')
def action(p):
    t = p.t; z = sizes(p.ctx); wide = z.acts - 2 * (z.pad + EDGE); root = _only(kids(p, p.root), 'button'); p.style.put(root, padding_bottom=7.0)
    press = _only(of(p, p.root, 'SIButton'), 'button'); pick = _only(of(p, p.root, 'SIDropdown'), 'list')
    p.style.put(_parent(t, press), width=wide, height=ACT, max_height=ACT, flex_shrink=0, align_items='stretch', **outset(), **inset(0.0))
    p.style.put(press, height=ACT, max_height=ACT, flex_direction='row', align_items='center', justify_content='flex-start', **outset(), **inset(0.0, 12.0))
    held = _parent(t, pick); p.style.put(held, width=wide, flex_shrink=0, align_items='stretch', **outset()); t.add_class(held, 'olr-ige-list')
    for r in kids(p, press) + kids(p, pick):
        if alias(p, r): p.style.put(r, flex_grow=1, **({'align_self': 'stretch'} if alias(p, r) == 'IGEActionButtonDataPopupWidget' else {}))      # as high as the button: words() has them in its middle


@editor("a quick action's words at the left, the mark of a window at the right", 'IGEActionButtonDataPopupWidget')
def words(p):
    root = _only(kids(p, p.root), 'words'); p.style.put(root, flex_grow=1); p.style.put(kids(p, root)[0], align_items='center', flex_grow=1, flex_shrink=1, flex_basis=0.0, min_height=0.0)      # "Move to other club..." stood 4 too low
    p.style.put(_only([r for r in kids(p, kids(p, root)[0]) if _kind(p.t, r) == 'SIText'], 'words'), flex_grow=1)


def arrange(p, root, groups, last=None):
    """the actions of a page in groups with a name, in place of FM's lines between them. last: those that can't be undone, at the foot"""
    t = p.t; drop(p, *[k for k in kids(p, root) if alias(p, k).startswith('layout-divider')]); p.style.put(root, flex_grow=1, align_items='stretch')
    for n, (title, names) in enumerate(groups):
        titled(p, root, title, margin_top=7.0 if n else 0.0, margin_bottom=10.0)
        for name in names: r = one(p, name) if isinstance(name, str) else name; _move(t, r, root); plain(p, r)
    if last:
        p.box(root, 'OlrEditorFoot', flex_grow=1, min_height=14.0); titled(p, root, last[0], margin_bottom=10.0)
        for name in last[1]: r = one(p, name); _move(t, r, root); plain(p, r); t.add_class(r, 'olr-ige-ends')


def plain(p, r):
    """no band behind every other action"""
    d = p.t.refs[r]['data']; d['m_Classes'] = [c for c in d.get('m_Classes') or [] if c != 'custom-alternate__item']


@editor("a player's quick actions in groups, Terminate Contract apart", 'IGEPlayerQuickActionsBlock')
def player_actions(p):
    t = p.t; root = _only(kids(p, p.root), 'actions'); share = _parent(t, one(p, 'ExportAttributeButtonFrame')); z = sizes(p.ctx); wide = z.acts - 2 * (z.pad + EDGE)
    for n in ('Export', 'Import'):
        box, b, says = one(p, f'{n}AttributeButtonFrame'), one(p, f'{n}AttributeButton'), one(p, f'{n}Text'); plain(p, box); p.style.put(box, align_items='stretch', padding_bottom=7.0)
        p.style.put(b, width=wide, height=ACT, max_height=ACT, align_items='center', justify_content='flex-start', **outset(), **inset(0.0, 12.0)); p.style.put(says, flex_grow=1)
    arrange(p, root, [('Move', ('MoveToMyTeamButton', 'MoveToMyTeamOnLoanButton', 'MoveToOtherTeamButton', 'MoveToOtherTeamOnLoanButton', 'CancelFutureTransferButton')),
                      ('Put right', ('MaximiseTacticalUnderstandingButton', 'RemoveAllBansButton', 'RemoveAllInjuriesButton', 'RemoveAllUnhappinessButton', 'HasWorkPermitFMActionButton')),
                      ('Attributes', (share, 'FreezeAttributesFMActionButton'))], ('Contract', ('TerminateContractButton',)))


@editor("a staff member's quick actions in groups, what ends a contract apart", 'IGEPersonQuickActionsBlock')
def staff_actions(p):
    arrange(p, _only(kids(p, p.root), 'actions'), [('Move', ('MoveToMyTeamButton', 'MoveToMyTeamOnLoanButton', 'MoveToOtherTeamButton', 'MoveToMyNationButton', 'MoveToOtherNationButton')),
                                                   ('Settings', ('BecomeUnsackableButton', 'FreezeAttributesButton'))], ('Contract', ('TerminateContractButton', 'TerminateNationContractButton')))


@editor("a club's quick actions in groups", 'IGEClubQuickActionsBlock')
def club_actions(p):
    n = 'FMActionButton'
    arrange(p, _only(kids(p, p.root), 'actions'), [('First team', [n + x for x in ('TacticalUnderstanding', 'TeamCohesion', 'RemoveAllBans', 'RemoveAllInjuries', 'RemoveAllUnhappiness', 'ChangeAllMorale')]),
                                                   ('Objectives', [n + x for x in ('RemoveBoardObjective', 'RemoveSupporterObjective')]),
                                                   ('Settings', [n + x for x in ('LicenseKits', 'SquadRegistration', 'SquadNumbersAnytime', 'AllPlayerInSearch', 'AllStaffInSearch')])])


@editor("a nation's quick actions under a name", 'IGENationQuickActionsBlock')
def nation_actions(p):
    root = one(p, 'IGENationActions'); titled(p, root, 'National team', at=0, margin_bottom=10.0)
    for r in of(p, root, 'FMActionButton'): plain(p, r)


# ---------------------------------------------------------------- the windows for a move
def settings(p):
    """a line for each setting of a move: its tick and name at the left, its box at the right. FM's stand under each other, with a line and 48 free between two"""
    t = p.t; scroll = _only([r for r in of(p, p.root, 'SIScrollView')], 'settings'); wanted = dividers(p, scroll); p.style.put(scroll, padding_left=8.0, padding_right=8.0)
    # one of the loan's has a second line within it
    inner = [r for r in wanted if not _data(t, _parent(t, r)).get('name')]; drop(p, *inner)
    for part in [_parent(t, r) for r in wanted if r not in inner]:
        drop(p, *[k for k in kids(p, part) if alias(p, k).startswith('layout-divider')]); bare(p, part, flex_grow=0, flex_shrink=0)
        inner = part
        while len(kids(p, inner)) == 1 and _kind(t, inner) != 'SIEnabled': inner = kids(p, inner)[0]; bare(p, inner) if not _kind(t, inner).endswith('Component') else None
        parts = [k for k in kids(p, inner) if not _kind(t, k).endswith('Component')]
        # FM's order: what a setting is called, then what it is set to; a few hold two settings
        if all(_kind(t, k) in ('SICheckBox', 'SIText') for k in parts) and len(parts) == 2 and _kind(t, parts[0]) == 'SICheckBox': lined(p, part, 44.0); p.style.put(inner, flex_grow=1); named(p, inner); continue
        while parts:
            row = p.box(inner, 'OlrMoveSetting'); lined(p, row, 44.0); name = parts.pop(0)
            if _kind(t, name) == 'SIEnabled' and len(kids(p, name)) == 2 and _kind(t, kids(p, name)[1]) == 'SIEnabled':      # the name is off with what it is set to
                _move(t, name, row); bare(p, name, flex_direction='row', align_items='center', flex_grow=1); setting(p, name, *kids(p, name)); continue
            what = parts.pop(0); _move(t, name, row); _move(t, what, row); setting(p, row, name, what)


def setting(p, row, name, what):
    t = p.t; left = name
    if _kind(t, name) == 'SIText': left = p.box(row, 'OlrMoveName'); _move(t, left, row, 0); _move(t, name, left)
    named(p, left); said = next((k for k in kids(p, what) if _kind(t, k) == 'SIText'), None)
    if any(alias(p, r) == 'CashSelection' for r in under(p, what)): return money(p, left, what, said)
    whole = bool(of(p, what, 'BindableIntEditBox'))
    if said is not None: value(p, what, SHORT if whole else LONG, centred=whole)
    else: boxed(p, what, LONG)


@editor('the window for a transfer or a loan, a line for each setting', 'IGESetUpTransferBlock', 'IGESetUpLoanBlock')
def move(p): settings(p)
