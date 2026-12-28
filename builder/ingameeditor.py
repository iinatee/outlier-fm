"""The in-game editor (Fm Skin/screens/ingame-editor/v1; the owner, 28 Dec 2026: "Overhaul the in game editor menus to make them more
intuitive to use. Colours are also off and there's some text cutting", then "Build it as drawn").

One set of FM's templates draws the editor of a player, staff, a club, a nation and a competition: FM's data says which sections and
fields there are, and each kind of field has a template of its own. So every page changes here at once:
 * a page's sections stand in a list at its left, in place of a grey strip of buttons over it (IGEEditSectionsTabs);
 * its fields stand in two columns, name at the left, what is typed or picked at the right, all in one kind of box. FM's own boxes were
   too low for their numbers and too narrow for a date, which cut both;
 * the quick actions are equally wide, in groups with a name. What ends a contract is last, at the foot, on its own, with a red line;
 * attributes have the skin's colours, as everywhere else: FM's setters there follow its own colour scheme, dark red on dark blue;
 * the windows for a transfer and a loan have a line for each setting.

What a control is bound to and what it sends are as FM wrote them: elements are moved and dressed, nothing else. Sizes and frames are
written into the templates; ingameeditor.uss has only what FM decides while it runs (which section is open, what a button draws itself).
Imported at the end of patches.py."""
import copy

import engine
from engine import GAMEWORLD, GLOBAL, Tree, Unused, retarget
from matchmenus import _list
from negotiation import _kind, _move, _parent
from popup import Unexpected, _data, _only
from preferences import LINE, UNDER, NONE
from staffduties import dress, one, put
from tactics import EVEN, Parts, around, inset, outset
from tacticsetup import FACE, PLAIN

AS_FM = False                                            # True, and a build: the editor stays FM's own
FIELD, FILL, SEAM = (0.290, 0.353, 0.431, 1), (0.145, 0.188, 0.243, 1), (0.890, 0.910, 0.933, 0.10)      # a box's outline and ground (theme.uss --olr-border-strong, --olr-raised-2); between the page's parts
ROW, BOX, LONG, SHORT = 46.0, 32.0, 250.0, 96.0            # a field's row; the box in it: its height, its width, a number's
NAME, SOFT, HEAD = ['body-md', 'global-text-primary'], ['body-sm', 'global-text-secondary'], FACE + ['olr-su-word']
ACT = 34.0                                               # a quick action's height
CONTROLS = 'BindableIntEditBox', 'BindableTextEditBox', 'SIDropdown', 'SIButton', 'SIText'
TICK = 'inputs-switch-checkbox-default-switch-false--icon-none'
starts = iter(range(1830000000, 1832000000, 40000))


def sizes(ctx):
    """(the list of sections, the quick actions, a field, between two fields, a column of attributes). The panel is 2,034 units wide at 21:9 and some
    1,623 at 16:9; two fields and what is between and after them have to fit in what the other two leave, a bar for scrolling too"""
    return (226.0, 372.0, 628.0, 52.0, 455.0) if ctx.aspect == '21:9' else (206.0, 330.0, 490.0, 30.0, 346.0)


def editor(name, *templates):
    """a patch for each of these templates, which do the same job. A different FM (Unexpected) leaves that one as it is"""
    def reg(fn):
        for template in templates:
            def run(ctx, template=template, start=next(starts)):
                if AS_FM: return Unused("left as FM's")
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


def heading(p, r, size=17.0, **style):
    """a group's name with a line under it, as on the skin's own pages"""
    put(p, r, TextCase=1); return dress(p, r, HEAD, font_size=size, flex_shrink=0, border_bottom_width=2.0, border_bottom_color=UNDER, **{**PLAIN, **outset(margin_bottom=4.0), **inset(0.0), 'padding_bottom': 7.0, **style})


def titled(p, parent, words, at=None, **style):
    r = heading(p, p.words(parent, words, HEAD), 15.0, **style)
    if at is not None: _move(p.t, r, parent, at)
    return r


def bare(p, r, **style): return dress(p, r, [], **{**outset(), **inset(0.0), **style})
def soft(p, r, **style): return dress(p, r, SOFT, white_space='nowrap', flex_shrink=0, **{**outset(), **inset(0.0), **style})


def named(p, r):
    """the left of a row: FM's tick of a field that may be left out, and the field's name. Its hover words lie over the name and stay"""
    bare(p, r, flex_direction='row', align_items='center', **{**EVEN, 'min_width': 0.0})
    for tick in of(p, r, 'SICheckBox'): dress(p, tick, [TICK], flex_shrink=0, **outset(margin_right=11.0)); p.style.put(_parent(p.t, tick), flex_shrink=0) if _parent(p.t, tick) != r else None
    for k in kids(p, r):
        words = [x for x in kids(p, k) if _kind(p.t, x) == 'SIText'] if _kind(p.t, k) == 'VisualElement' else [k] if _kind(p.t, k) == 'SIText' else []
        if not words: continue
        if k not in words: bare(p, k, flex_shrink=1, min_width=0.0)
        for w in words: dress(p, w, NAME, white_space='normal', flex_shrink=1, min_width=0.0, **{**outset(), **inset(0.0)})


def boxed(p, outer, width=LONG, height=BOX, centred=False):
    """the box a value stands in: every element from outer down to the control as wide and as high as it. What FM's controls draw
    themselves comes off by olr-es-row (editsearch.uss), as in Edit Search"""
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
    return last


def lined(p, r, height=ROW, line='bottom', **style):
    """a setting's own row: a thin line under it"""
    return bare(p, r, **{**dict(flex_direction='row', align_items='center', flex_shrink=0, min_height=height), f'border_{line}_width': 1.0, f'border_{line}_color': LINE, **style})


def value(p, enabled, width, hint=None, centred=False):
    """the right of a row: how far a number may go, then its box"""
    holds = [k for k in kids(p, enabled) if _kind(p.t, k) != 'SIText']; hint = hint or next((k for k in kids(p, enabled) if _kind(p.t, k) == 'SIText'), None)
    bare(p, enabled, flex_direction='row', align_items='center', flex_grow=0, flex_shrink=0)
    if hint is not None: _move(p.t, hint, enabled, 0); soft(p, hint, margin_right=14.0)
    return boxed(p, _only(holds, 'box'), width, centred=centred)


def field_row(p):
    """a field's template opened up into a row: (its row, the name's box, what is at the right of it)"""
    t = p.t; wide, gap = sizes(p.ctx)[2:4]; root = _only(kids(p, p.root), 'field')
    top = _only([k for k in kids(p, root) if not _kind(t, k).endswith('Component')], 'row'); row = top
    lined(p, root, width=wide, margin_right=gap)
    chain = [top]
    while len(kids(p, row)) == 1: row = kids(p, row)[0]; chain.append(row)
    for r in chain: bare(p, r, flex_direction='row', align_items='center', **{**EVEN, 'min_width': 0.0})
    name, *rest = kids(p, row)
    if _kind(t, name) == 'SICheckBox': named(p, row)      # a tick is the value: it and its words are the whole row
    else: named(p, name)
    return row, name, rest


# ---------------------------------------------------------------- the page
@editor('the page in three parts, whose page it is in plain words', 'IGEEditDetailsBlock')
def page(p):
    t = p.t; _, acts, *_ = sizes(p.ctx); body = one(p, 'TabContent')
    dress(p, body, ['siblock-border', 'row-direction-normal'], **inset(0.0), align_items='stretch', **EVEN, min_height=0.0); p.style.put(one(p, 'TabSectionsContent'), **{**EVEN, 'min_width': 0.0})
    # FM gives the actions 35% of the page once they show. The width is on what is in it: with no actions (a competition) nothing is left open
    seen, frame = one(p, 'QuickActionsFrameVisible'), one(p, 'QuickActionsFrame'); put(p, seen, StyleClassToApplyOnVisible=''); p.style.put(seen, flex_shrink=0, align_items='stretch')
    drop(p, *dividers(p, frame), one(p, 'QuickActionsTitleText'))
    dress(p, frame, ['row-direction-normal'], width=acts, flex_grow=1, border_left_width=1.0, border_left_color=SEAM, **inset(16.0, 21.0))
    # as high as the page, so that what ends a contract can stand at the foot
    for n in ('Nation', 'Player', 'Person', 'Club'):
        side = _only([r for r in kids(p, one(p, 'IgeIndexToContentSwitch')) if _data(t, r).get('name') == n], n)
        for r in under(p, side): p.style.put(r, flex_grow=1)
    chip = one(p, 'EditingChip'); dress(p, chip, ['row-direction-normal'], align_items='center', height=36.0); drop(p, one(p, 'EditingIcon'))
    dress(p, one(p, 'EditingLabel'), ['body-md', 'global-text-secondary', 'content-no-wrap'], **outset(margin_right=6.0))
    for r in kids(p, one(p, 'EditingNameSwitch')): dress(p, r, ['body-md-strong', 'global-text-primary', 'content-no-wrap'])


@editor("a page's sections in a list at its left, the open one's name over its fields", 'IGEEditSectionsTabs')
def sections(p):
    t = p.t; side, *_ = sizes(p.ctx); content = one(p, 'Content'); both = _parent(t, content); tabs = _only([k for k in kids(p, both) if k != content], 'tabs')
    first, second = (_only([r for r in under(p, x) if _kind(t, r) == 'ButtonGroup'], 'buttons') for x in (tabs, one(p, 'TabGroupSecondLayer')))
    p.style.put(both, flex_direction='row', align_items='stretch', min_height=0.0)
    # the width is on the buttons: FM hides those of a page with one section, and the list's place goes with them
    p.style.put(tabs, flex_grow=0, flex_shrink=0, width=None, align_items='stretch')
    dress(p, first, ['olr-ige-side'], width=side, flex_grow=1, flex_direction='column', align_items='stretch', justify_content='flex-start', border_right_width=1.0, border_right_color=SEAM, background_color=NONE, **outset(), **inset(17.0, 12.0))
    p.style.put(_only([k for k in kids(p, tabs) if k != first], 'empty pages'), flex_grow=0, flex_shrink=0, height=0.0)
    dress(p, second, ['row-direction-normal'], flex_shrink=0, background_color=NONE, **outset(margin_bottom=14.0), **inset(0.0))
    dress(p, content, [], flex_direction='row', align_items='stretch', padding_top=16.0, padding_bottom=8.0, padding_left=32.0 if side > 210 else 22.0, padding_right=8.0, **EVEN, min_width=0.0, min_height=0.0)
    # its name, where the section has fields of its own. A section of groups has a name on each
    item = one(p, 'SubsectionDynamicItem'); holder = _parent(t, item)
    named_ = p.add(holder, 'SIVisible', 'OlrSectionNamed', 'IGERecordField', _only(p.tree('IGERecordField').named('SegmentedSectionsVisible'), 'switch'), props={'StyleClassToApplyOnVisible': ''})
    f = _data(t, named_)['Binding']['m_visualFunction']['m_inputs']['m_variable']; f['m_argumentBytes'] = list(retarget(bytes(f['m_argumentBytes']), 'field.Fields'))
    _move(t, named_, holder, 0); p.style.put(named_, flex_shrink=0, margin_right=sizes(p.ctx)[3]); heading(p, p.text(named_, 'field.Name', HEAD), margin_bottom=2.0)


# ---------------------------------------------------------------- the fields
@editor('fields in two columns', 'IGERecordField')
def record(p):
    t = p.t; old = one(p, 'FieldsStreamedObjectList'); root = _parent(t, old); row = _data(t, old)['RowTemplate']['m_AssetGUID']; drop(p, old); p.uid += 7
    new = _list(p.ctx, t, root, p.uid, 'field.Fields', (None, row), 'OlrEditorFields', 'field'); _move(t, new, root, 0)
    p.style.put(new, flex_direction='row', flex_wrap='wrap', align_items='flex-start', flex_shrink=0)


@editor('a group of fields under its name, no boxes round boxes', 'IGERecordGroup')
def group(p):
    t = p.t
    for r in kids(p, _only(kids(p, _only(kids(p, p.root), 'group')), 'kinds')):
        bare(p, r, padding_bottom=18.0, background_color=NONE); drop(p, *dividers(p, r))
        for w in kids(p, r):
            if _kind(t, w) != 'SIText': continue
            heading(p, w, margin_right=sizes(p.ctx)[3]) if _data(t, w)['name'] == 'GroupHeading' else soft(p, w, margin_top=4.0, margin_bottom=10.0)


@editor("a field's row", 'IGEStringField', 'IGEDatabaseRecordField', 'IGEDropdownField', 'IGEDateField', 'IGEIntegerField', 'IGEColourField')
def field(p):
    t = p.t; row, _, rest = field_row(p); whole = bool(of(p, row, 'BindableIntEditBox'))
    enabled = rest[0]; hint = next((r for r in rest[1:] if _kind(t, r) == 'SIText'), None)
    dates = [r for r in under(p, enabled) if alias(p, r) == 'DateSelectorWidget']
    if dates:                                            # with and without its year: FM shows one of the two
        both = _parent(t, _parent(t, dates[0]))
        for r in (enabled, both): bare(p, r, flex_shrink=0, width=None, align_items='stretch')
        for d in dates: boxed(p, _parent(t, d), LONG)
        return
    held = value(p, enabled, SHORT if whole else LONG, hint, centred=whole)
    for b in of(p, held, 'SIButton'):                    # a record is looked up in a window: its button is the box
        p.style.put(b, **inset(0.0, 12.0), border_top_width=0.0, border_right_width=0.0, border_bottom_width=0.0, border_left_width=0.0)      # it has a frame of its own
        for w in kids(p, b): p.style.put(w, **{**outset(), 'flex_grow': 1})


@editor('an amount, how far it may go under its name', 'IGECashField')
def cash(p):
    """how far an amount may go is long ("Between 0 and 1,000,000,000.") and so are the names of these: it stands under the name"""
    t = p.t; row, name, (enabled,) = field_row(p); said = _only([k for k in kids(p, enabled) if _kind(t, k) == 'SIText'], 'range'); money(p, name, enabled, said)


def money(p, name, enabled, said):
    t = p.t; row = _parent(t, name); left = p.box(row, 'OlrEditorAmount', **EVEN, min_width=0.0, justify_content='center'); _move(t, left, row, 0)
    for r in (name, said): _move(t, r, left)
    p.style.put(name, flex_grow=0, flex_shrink=0, flex_basis=None); soft(p, said, font_size=11.0)
    held = kids(p, enabled); bare(p, enabled, flex_direction='row', align_items='center', flex_grow=0, flex_shrink=0); boxed(p, _only(held, 'amount'), LONG)


@editor('a tick and its words', 'IGEBooleanField')
def tick(p):
    field_row(p)


@editor('a value that can only be read', 'IGELabel', 'IGEFallbackField')
def label(p):
    t = p.t; wide, gap = sizes(p.ctx)[2:4]; root = _only(kids(p, p.root), 'field'); lined(p, root, width=wide, margin_right=gap); r = root
    while _kind(t, kids(p, r)[0]) != 'SIText': r = kids(p, r)[0]; bare(p, r, flex_direction='row', align_items='center', flex_grow=1)
    name, says = kids(p, r); dress(p, name, NAME, **EVEN, white_space='normal', **outset()); dress(p, says, ['body-md-strong', 'global-text-primary'], flex_shrink=0, **outset(margin_left=14.0))


@editor('a list to pick from beside its fields', 'IGEListField')
def picked(p):
    """relationships, injuries, bans: the list at the left, the fields of the chosen line at the right, a column each"""
    t = p.t; wide, gap = sizes(p.ctx)[2:4]; root = _only(kids(p, p.root), 'page'); left = one(p, 'LHS'); right = _only([k for k in kids(p, root) if _kind(t, k) == 'SIScrollView'], 'fields')
    drop(p, *[k for k in kids(p, root) if alias(p, k).startswith('layout-divider')])
    p.style.put(left, **EVEN, min_width=0.0, margin_right=gap / 2); p.style.put(right, width=wide + gap / 2 + 14.0, flex_shrink=0, flex_grow=0, padding_left=gap / 2, border_left_width=1.0, border_left_color=SEAM)
    dress(p, one(p, 'FieldDetails_Visible'), []) if len(t.named('FieldDetails_Visible')) == 1 else None
    heading(p, _only([r for r in of(p, right, 'SIText') if _data(t, r)['TextBinding']['m_direct']['Path']['m_path'] == 'selectedfield.RowName'], 'chosen'), flex_grow=1)


# ---------------------------------------------------------------- attributes, ability, reputation
@editor('attributes in columns that fill the page', 'IGEAttributesRecordField')
def columns(p):
    r = one(p, 'SectionsList'); put(p, r, FixedElementSize=sizes(p.ctx)[4])


@editor('room between the columns of attributes', 'IGEAttributesRecordGroup')
def column(p): dress(p, kids(p, p.root)[0], [], **outset(margin_right=44.0 if p.ctx.aspect == '21:9' else 28.0))


@editor('attributes under the name of their group', 'IGEAttributesGroup')
def attributes(p):
    heading(p, one(p, 'GroupHeading'), 14.5, margin_top=2.0, margin_bottom=0.0); drop(p, *dividers(p, p.root))
    r = one(p, 'FieldList'); put(p, r, FixedElementSize=31.0, AlternateRows=0); dress(p, r, ['flex-no-shrink-class'], **outset(margin_bottom=16.0))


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
    p.style.put(kids(p, p.root)[0], max_width=None, align_items='stretch'); root = one(p, 'IGEIntegerField'); lined(p, root, 31.0); row = root
    while len(kids(p, row)) == 1: row = kids(p, row)[0]; bare(p, row, flex_direction='row', align_items='center', flex_grow=1)
    name, enabled = kids(p, row); named(p, name); r = enabled
    # the box is the outermost of the three; FM's class on it keeps the number whole and in the middle
    while r != setters[0]: bare(p, r, flex_shrink=0); r = _only(kids(p, r), 'number')
    dress(p, setters[0], ['ige-attributes-input-field'], width=52.0, height=25.0, flex_shrink=0, align_items='center', justify_content='center', background_color=FILL, **around(1.0, FIELD, 4.0), **outset(), **inset(0.0))
    for r in setters[1:]: bare(p, r, align_items='center', justify_content='center', background_color=NONE)
    p.style.put(_only(of(p, p.root, 'BindableIntEditBox'), 'number'), **outset(), min_height=0.0, height=23.0, align_items='center', justify_content='center', text_align='middle-center')


@editor('ability: the two numbers side by side, what FM recommends under them', 'IGEAbilityRecordField')
def abilities(p):
    t = p.t; r = one(p, 'SectionsList'); put(p, r, FixedElementSize=370.0); _move(t, r, _parent(t, r), 0)


@editor('ability and reputation: name, number, how far it may go', 'IGEAbilityIntegerField', 'IGEReputationIntegerField')
def ability(p):
    t = p.t; root = _only(kids(p, p.root), 'field'); bare(p, root, flex_direction='row', align_items='center', height=52.0, margin_right=40.0); row = root
    while len(kids(p, row)) == 1: row = kids(p, row)[0]; bare(p, row, flex_direction='row', align_items='center')
    name, enabled = kids(p, row); named(p, name); p.style.put(name, flex_grow=0, flex_basis=None, flex_shrink=0, margin_right=14.0)
    said = next((k for k in kids(p, enabled) if _kind(t, k) == 'SIText'), None); held = value(p, enabled, SHORT, centred=True)
    if said is not None: _move(t, said, enabled); p.style.put(said, margin_left=14.0, margin_right=0.0)
    p.style.put(held, height=38.0); p.style.put(kids(p, held)[0], font_size=17.0, height=30.0)
    for r in (x for x in under(p, enabled) if x not in (enabled, held, said) and _kind(t, x) == 'SIEnabled'): p.style.put(r, height=38.0)


@editor('ability: what FM recommends in plain words', 'IGEAbilityLabel')
def recommended(p):
    t = p.t; root = _only(kids(p, p.root), 'field'); drop(p, *dividers(p, root)); bare(p, root, margin_bottom=8.0)
    name, badge = kids(p, kids(p, one(p, 'IGELabelField'))[0]); bare(p, one(p, 'IGELabelField')); soft(p, name, margin_right=7.0); bare(p, badge, background_color=NONE)
    dress(p, kids(p, badge)[0], ['body-sm-strong', 'global-text-primary'], **outset(), **inset(0.0))


# ---------------------------------------------------------------- quick actions
@editor("a quick action's button, as wide as its place", 'IGEActionButtonWidget', 'IGEActionButtonPopupWidget')
def action(p):
    t = p.t; wide = sizes(p.ctx)[1] - 43.0; root = _only(kids(p, p.root), 'button'); p.style.put(root, padding_bottom=7.0)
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
        titled(p, root, title, margin_top=9.0 if n else 0.0, margin_bottom=10.0)
        for name in names: r = one(p, name) if isinstance(name, str) else name; _move(t, r, root); plain(p, r)
    if last:
        p.box(root, 'OlrEditorFoot', flex_grow=1, min_height=14.0); titled(p, root, last[0], margin_bottom=10.0)
        for name in last[1]: r = one(p, name); _move(t, r, root); plain(p, r); t.add_class(r, 'olr-ige-ends')


def plain(p, r):
    """no band behind every other action"""
    d = p.t.refs[r]['data']; d['m_Classes'] = [c for c in d.get('m_Classes') or [] if c != 'custom-alternate__item']


@editor("a player's quick actions in groups, Terminate Contract apart", 'IGEPlayerQuickActionsBlock')
def player_actions(p):
    t = p.t; root = _only(kids(p, p.root), 'actions'); share = _parent(t, one(p, 'ExportAttributeButtonFrame')); wide = sizes(p.ctx)[1] - 43.0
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
