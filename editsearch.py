"""Edit Search on one page (Nathan on 0.14, 23 Dec 2026: "Make the filter selection screen more intuitive, similarly for selecting
attributes"; he chose "Build it as drawn" for the drawing v3-edit-search). FM has two tabs, Search Criteria and Pick Attributes, and in
the first of them two more: setting an attribute took two of each. Now the position, the fields and the attributes to tick stand at the
top, and everything that is set is listed below, conditions and attributes side by side. Player and staff search share the page.

Every control is FM's own, moved: what it is bound to and what it sends are as FM wrote them. Not FM's:
 * the pitch is drawn flat and upright, as wide as three whole position names (FM's small one cuts "AM (L)"). Dark and calm since his
   test of 0.15 ("Position selection needs to be cleaner"): only what is picked stands out, and over it how many and a "Clear";
 * "and | or" shows both words with the chosen one lit, in place of a switch with one word beside it;
 * "Any" in a field FM leaves blank, and "Add condition" as a panel in FM's own groups: plugin, EditSearch.cs.

FM's rows for the conditions and for the pitch's positions are used on other screens too, so ours are written into two templates that
only a phone shows (FM can't be given new ones: its catalogue lists them). Styles: editsearch.uss. Imported at the end of patches.py."""
import copy
import functools

import engine
from engine import GAMEWORLD, GLOBAL, STR_T, Unused, drop_records, subtree, vs
from negotiation import _copy, _kind, _parent
from overview import Build, _fn, _format, _swap_arg
from pitch import Inline
from popup import Unexpected, _data, _dress, _instances, _only, _open, _set
from rework import _move
from tactics import CARD, EDGE, EVEN, GROUP, HEAD, around, inset, line_round, outset

# what holds ours: FM's name, and the number its catalogue knows it by
CONDITION = ('PlayerSearchConditionFilterItemPhone', '96f7c7a4cf2af124dad9bdab53218149')
POSITION = ('PlayerSearchConditionFiltersPhoneBlock', '1bd7238b06d693645b12d6786de4924d')

QUIET, PLAIN, STRONG = ['body-md', 'global-text-secondary'], ['body-md', 'global-text-primary'], ['body-md-strong', 'global-text-primary']
FIELD, FILL = (0.290, 0.353, 0.431, 1), (0.145, 0.188, 0.243, 1)      # a field's outline and ground (theme.uss --olr-border-strong, --olr-raised-2)
NONE = {'conditions': 'None yet. Set a field above, or add a condition.', 'attributes': 'None yet. Tick an attribute above, then set how good it has to be here.'}
GRASS, CHALK, ROUND = (0.090, 0.208, 0.173, 1.0), (0.784, 0.882, 0.843, 0.20), (0.784, 0.882, 0.843, 0.30)      # quieter than the pitch of Tactics: here it is only a map
ACROSS = dict(flex_direction='row', align_items='center')

AS_FM = False                                            # True, and a build: the whole page stays FM's own, two tabs and all


def patch(bundle, name):
    def reg(fn): engine.patch(bundle, name)(functools.wraps(fn)(lambda ctx: Unused("left as FM's") if AS_FM else fn(ctx))); return fn
    return reg


class Page(Build):
    """a template of FM's being rearranged: FM's elements by name, ours beside them, values written straight in"""

    def __init__(self, ctx, name):
        super().__init__(ctx, _open(ctx, name)); self.uid = 1821000001; self.ink = Inline(ctx, self.t)

    def __getitem__(self, name): return _only(self.t.named(name), name)

    def put(self, rid, **style): self.ink.put(rid, **style); return rid

    def new(self, parent, name='', classes=(), at=None, **style):
        """a plain box"""
        rid = self.box(parent, *classes, name=name, at=at)
        return self.put(rid, **style) if style else rid

    def says(self, parent, words, classes, **style): return self.put(self.words(parent, words, *classes), **{**outset(), **style})

    def to(self, parent, *rids, at=None, **style):
        for r in rids:
            _move(self.t, r, parent, at)
            if style: self.put(r, **style)
        return rids[0]

    def drop(self, *rids):
        """off the page, with all that is in them"""
        for r in rids:
            up = self.t.refs[_parent(self.t, r)]['data']; up['m_Children'] = [k for k in up['m_Children'] if k['rid'] != r]
            drop_records(self.t, subtree(self.t, r))

    def save(self): self.ink.save(); self.t.save()


def become(ctx, name, src):
    """the template called name with all that is in FM's template src (an object, of any bundle), its written values included"""
    o = ctx.objs.get(name)
    if o is None: raise Unexpected(f'no {name}')
    was, tt = o.read_typetree(), src.read_typetree()

    def sheet(of, tree):
        pid = tree['inlineSheet']['m_PathID']; return next((x for x in of.assets_file.objects.values() if x.path_id == pid), None) if pid else None
    mine, theirs = sheet(o, was), sheet(src, tt)
    if mine is None or theirs is None: raise Unexpected(f'{name}: no sheet of written values')
    own, rules = mine.read_typetree(), theirs.read_typetree()
    if any(p.get('m_FileID') for u in tt['m_Usings'] for p in [u['asset']]): raise Unexpected('a template of another file')
    for k in ('m_GameObject', 'm_Script', 'm_Name'): rules[k] = own[k]
    for k in ('m_GameObject', 'm_Script', 'm_Name', 'inlineSheet'): tt[k] = was[k]
    mine.save_typetree(rules); o.save_typetree(tt)


def sizes(ctx):
    """(the left panel, the pitch, a position's button) in units: the page is 2,034 wide at 21:9, some 1,456 at 16:9"""
    return (720.0, 254.0, 72.0) if ctx.aspect == '21:9' else (656.0, 236.0, 68.0)


def columns(ctx):
    """(the two words, the name, how it is compared, a value, "and" between two) of a row of what is set, and the room between them"""
    return ((88.0, 224.0, 164.0, 176.0, 36.0), 10.0) if ctx.aspect == '21:9' else ((72.0, 151.0, 118.0, 128.0, 28.0), 6.0)


def shares(ctx): return (118, 100) if ctx.aspect == '21:9' else (121, 100)     # conditions and attributes: each as wide as its longest row


# ---------------------------------------------------------------- the rows
@patch(GLOBAL, 'Edit Search: a position on the pitch, its name whole')
def position(ctx):
    """FM's position selector with one kind of button in place of two. FM's own small one is 50 x 20, and cuts names of six letters"""
    _, _, wide = sizes(ctx); gw = ctx.other(GAMEWORLD)
    if 'PlayerSearchFilterPositionSelector' not in gw: raise Unexpected('no position selector')
    become(ctx, POSITION[0], gw['PlayerSearchFilterPositionSelector'])
    p = Page(ctx, POSITION[0]); t = p.t; names = _only((r for r in t.refs if _kind(t, r) == 'BindingRemapper'), 'names')
    p.drop(*t.children(names)); t.tt['m_Usings'] = []
    src = _open(ctx, 'input-squad-planner-data-point-regular')
    setter = _copy(t, src, _only(src.named('ModeStyleSetter'), 'button'), names, p._id(), [])
    for n in ('SIVisible-Ability', 'SIVisible-Depth', 'SIVisible-Role'): p.drop(p[n])
    t.tt['m_Usings'] = []
    f = _fn(_data(t, setter)['BindFunction']); b = bytes(f['m_argumentBytes'])
    for n, c in enumerate(('olr-es-on', 'olr-es-off')): b = _swap_arg(b, STR_T, b'\x01' + vs(c.encode()), n)
    f['m_argumentBytes'] = list(b); _data(t, setter)['name'] = 'OlrPosition'
    # FM takes the press on the whole of it (FMTacticsPanel), but only the class HasSIClickable gives its hand cursor
    # FM puts the class for "picked" on what is in the setter, not on the setter: there its colours, line and round corners are. The
    # setter's own line round it lights under the mouse
    _dress(t, setter, ['HasSIClickable', 'olr-press']); p.put(setter, width=wide, height=31.0, flex_shrink=0, **line_round(6.0))
    inner = _only(t.children(setter), 'button'); frame = p['Frame']
    p.put(inner, flex_grow=1, **line_round(5.0)); _dress(t, frame, []); p.put(frame, height=None, flex_grow=1, justify_content='center')
    _dress(t, p['PositionText'], ['body-md', 'content-no-wrap', 'olr-es-name'])          # bold and white once picked: editsearch.uss
    p.put(p['PositionText'], font_size=13.0, text_align='middle-center', **outset()); p.save()
    return 'position names whole'


@patch(GLOBAL, 'Edit Search: a condition in columns, "and | or" in words, every box one height and look')
def condition(ctx):
    """FM's row of a condition (an attribute has the same), in our order. FM's own row stays as it is for the recruitment focus.
    Every part has its own column, so the rows line up (Nathan, of 0.17: "Very nice, just needs some polish. Lay it out cleaner": FM has
    four kinds of box for a value, 32 to 44 high in a row of 40, each as wide as its words, and nothing before the first name)"""
    wide = ctx.aspect == '21:9'; (words, called, how, value, between), gap = columns(ctx)
    become(ctx, CONDITION[0], ctx.objs['PlayerSearchConditionFilterItem']); p = Page(ctx, CONDITION[0]); t = p.t
    p.put(p['binding_expect'], height=40.0); row = p['Frame-condition']
    p.put(row, margin_top=0.0, margin_bottom=0.0, height=40.0, padding_left=8.0, padding_right=2.0, flex_grow=1); t.add_class(row, 'olr-es-row')
    if not wide: t.add_class(row, 'olr-es-slim')
    p.put(p['enabled-checkbox'], margin_right=gap + 2, flex_shrink=0)
    # the first of the list has nothing before it: "Where", in the place of the two words the others have. Those are FM's switch, which it
    # still is, with no picture of one
    first = p['if-cell-visible']; p.drop(*t.children(first)); p.put(first, flex_shrink=0)
    said = p.says(first, 'Where', ['body-sm', 'global-text-secondary'], width=words, padding_left=10.0, text_align='middle-left'); p.put(said, margin_right=gap)
    old = _only(_instances(t, 'inputs-switch-toggle-label'), 'switch'); held = p['and-or-toggle-visible']
    said = _only((d for o in t.refs[old]['data']['m_SerializedDataOverride'] for d in [t.refs[o['m_SerializedData']['rid']]['data']]
                  if 'SelectionBinding' in d), 'what the switch sends')
    src = _open(ctx, 'inputs-switch-toggle-default')
    both = _copy(t, src, _only(src.named('inputs-switch-toggle-default'), 'switch'), held, p._id(), ['olr-es-either']); d = _data(t, both)
    for k in ('CheckedEvents', 'UncheckedEvents', 'SelectionBinding'): d[k] = copy.deepcopy(said[k]); d[k + '_UxmlAttributeFlags'] = 1
    d['name'] = 'OlrEither'; p.drop(old); p.put(held, width=None, flex_shrink=0)
    p.put(both, **ACROSS, width=words, height=26.0, padding_left=0.0, padding_right=0.0, **outset(margin_right=gap), **around(1.0, FIELD, 4.0))
    p.put(both, align_items='stretch', overflow='hidden')
    for word, c in (('And', 'olr-es-and'), ('Or', 'olr-es-or')):
        w = p.says(both, word, ['body-sm', 'global-text-secondary', c], **EVEN, text_align='middle-center'); _set(t, w, pickingMode=1)
    # its name whole, over two lines if it is long
    name = _only(t.children(p['condition-name-visible']), 'name'); _dress(t, name, []); p.put(name, width=called, **ACROSS, margin_right=gap)
    p.put(p['condition-name-visible'], flex_shrink=0); _dress(t, p['condition-name-text'], ['body-md-strong', 'global-text-primary'])
    p.put(p['condition-name-text'], flex_shrink=1, white_space='normal', max_height=36.0, overflow='hidden', **outset())
    if not wide: p.put(p['condition-name-text'], font_size=12.0)         # "Minimum Fee Release Clause (Domestic Clubs)" in two lines

    def fit(rid, least, most=None):
        """from what FM shows or hides down to the box itself: one width, one height, nothing of FM's between them"""
        chain = [rid]
        while len(kids := t.children(chain[-1])) == 1 and _kind(t, kids[0]) != 'BindableIntEditBox': chain.append(kids[0])
        for r in chain:
            _dress(t, r, []); p.put(r, **outset(), width=most, min_width=least, height=32.0, flex_direction='column', align_items='stretch', justify_content='center', flex_shrink=0 if most else 9999)
        p.put(chain[0], align_self='center'); return chain[-1]

    def boxed(rid):
        """the look FM's own drop-down has here, for the kinds that have another: what they draw themselves is taken off (editsearch.uss)"""
        p.put(rid, background_color=FILL, overflow='hidden', **around(1.0, FIELD, 5.0)); return rid
    # how it is compared; then with what: a choice may be as long as "D (LC), WB (RL), DM, M (C)", a number has one width
    fit(p['compare-flag-visible'], how, how); p.put(p['compare-flag-visible'], margin_right=gap - 2)
    fit(p['dropdown-value-visible'], value); p.put(p['dropdown-value-visible'], margin_right=gap)
    for n in ('star-range-min-value-visible', 'star-range-max-value-visible'): fit(p[n], value, value)
    for n in ('dropdown-value-min-visible', 'dropdown-value-max-visible', 'cash-value-visible', 'cash-value-min-visible', 'cash-value-max-visible',
              'attribute-combobox-value-min-visible', 'attribute-combobox-value-max-visible'): boxed(fit(p[n], value, value))
    p.put(boxed(fit(p['date-value-visible'], value, value)), background_color=(0.0, 0.0, 0.0, 0.0))      # a button of FM's, with a ground of its own
    text = p['text-field-visible']; p.put(text, height=32.0, width=value, flex_shrink=0, align_self='center')
    for r in t.children(text): boxed(fit(r, value, value))
    _dress(t, p['and-text'], ['body-md', 'global-text-secondary']); p.put(p['and-text'], width=between, text_align='middle-center', **outset()); p.put(p['and-text-visible'], flex_shrink=0)
    # at its end: the arrows, the bin, all three quiet until the mouse is over them
    end = p['divider-delete-container']; p.drop(*_instances(t, 'layout-divider-solid-vertical'))
    p.to(end, p['change-order-visible'], at=0, margin_right=4.0); p.put(end, align_items='center', flex_shrink=0)
    for n in ('change-order-visible', 'change-order-buttons'): p.put(p[n], width=None)
    for n in ('up', 'down'):
        b = p[f'change-order-{n}-button']; _dress(t, b, ['buttons-controls-pc-default--active-false', 'olr-es-move']); p.put(b, width=28.0, height=28.0, padding_left=0.0, padding_right=0.0)
        _dress(t, _parent(t, b), [])
    p.save(); return 'in columns'


@patch(GAMEWORLD, 'Edit Search: an attribute to tick, lit once it is')
def tick(ctx):
    t = _open(ctx, 'FilterAttributeSelectionRow'); t.add_class(_only(t.named('CheckboxDefault'), 'tick'), 'olr-es-tick')
    ink = Inline(ctx, t); ink.put(_only(t.named('text'), 'name'), flex_grow=1, margin_left=7.0 if ctx.aspect == '21:9' else 4.0, margin_right=4.0); ink.save(); t.save()
    return 'the whole row'


# ---------------------------------------------------------------- the attributes to pick from
@patch(GLOBAL, 'Edit Search: the attributes in four columns, the role to pick them for beside their title')
def attributes(ctx):
    """FM's second page, now beside the first one's fields. What it had at its foot, one value for all that are ticked, is in the
    list below; "Add Attributes" only turned back to the first page"""
    wide = ctx.aspect == '21:9'
    p = Page(ctx, 'PersonSearchAttributeFiltersMainBlock'); t = p.t; top, lists = p['top-section'], p['attributes-list']; card = _parent(t, top)
    for r in (p['binding_expect'], _only((r for r in t.refs if _kind(t, r) == 'ComponentElement' and _parent(t, r) == p['binding_expect']), 'frame')):
        p.put(r, flex_grow=1)
    _dress(t, card, []); p.put(card, height=None, **EVEN, flex_direction='column', align_items='stretch', background_color=CARD, **inset(12.0, 16.0), **around(1.0, EDGE, 8.0))
    # its title, what the colours say, the role
    role = p['highlighted-role']; pick = _parent(t, role); key = p['highlighted-role-key-visible']; menu = _only(_instances(t, 'inputs-combobox-default-default-base'), 'role')
    p.put(top, height=32.0, flex_shrink=0, justify_content='flex-start', margin_bottom=6.0); _dress(t, top, ['row-direction-normal', 'align-items-center'])
    p.drop(*(r for r in t.children(top) if r != pick))
    p.to(top, p.says(top, 'Attributes', GROUP, flex_shrink=0), at=0)
    p.to(top, p.says(top, 'Tick the ones that matter' if wide else 'Tick what matters', QUIET, margin_left=12.0, flex_shrink=0), at=1)
    p.to(top, p.new(top, **EVEN), at=2)
    p.put(pick, **outset(), flex_grow=0, flex_shrink=1, flex_basis=None); _dress(t, menu, []); p.put(menu, margin_left=12.0, flex_shrink=0)
    p.to(pick, role, at=0); _dress(t, role, ['body-md', 'global-text-primary', 'content-no-wrap', 'content-ellipsis']); p.put(role, flex_shrink=1, **outset(margin_left=12.0))
    p.to(pick, key, at=0); _dress(t, key, []); p.put(key, align_self='center', flex_shrink=0)
    box = _only(_instances(t, 'AttributesKey'), 'key'); place = _parent(t, box); p.put(place, **ACROSS); src = _open(ctx, 'AttributesKey')      # FM draws a box round these
    for n in ('KeyFrame', 'PreferredFrame'): _copy(t, src, _only(src.named(n), n), place, p._id())
    p.drop(box)
    # its columns
    _set(t, _only(t.children(lists), 'switch'), name='OlrAttributesSwitch')                    # by which the plugin knows the page
    kept = _only((r for r in t.refs if 'olr-staff-filter-ranges-visible' == (t.sd(t.refs[r]) or {'data': {}})['data'].get('name')), 'ranges')
    p.put(lists, margin_bottom=0.0, flex_grow=1); goal, physical = p['player-attributes-goalkeeping'], p['player-attributes-physical']
    p.to(card, kept, flex_shrink=0); p.drop(p['conditions-visible'], _only((r for r in _instances(t, 'layout-divider-solid-horizontal')), 'line'))
    p.to(physical, p['set-pieces-heading'], p['set-pieces-list']); p.to(_parent(t, goal), goal)
    _dress(t, p['set-pieces-heading'], ['body-md-strong']); p.put(p['set-pieces-heading'], margin_top=8.0, margin_bottom=2.0)
    for held in ('non-player-attributes', 'player-attributes'):
        columns = t.children(p[held])
        for c in columns:
            _dress(t, c, ['align-items-start']); p.put(c, **EVEN, min_width=0.0, margin_right=0.0 if c == columns[-1] else 18.0 if wide else 6.0)
            for r in t.children(c):
                if _kind(t, r) == 'SIText' and r != p['set-pieces-heading']: p.put(r, margin_bottom=2.0)
    p.save(); return 'four columns'


# ---------------------------------------------------------------- all that is set
@patch(GLOBAL, 'Edit Search: what is set, conditions and attributes side by side')
def chosen(ctx):
    """FM has them on two tabs under its fields, with the buttons for the one that shows. Both show, each with its own"""
    p = Page(ctx, 'PersonSearchConditionsAndAttributes'); t = p.t; frame, tabs = p['Frame'], p['conditions-attributes-tab-group']
    root = _parent(t, frame); p.put(root, **EVEN); p.put(frame, **EVEN, flex_direction='column')
    more = p['extra-buttons-group']; names = _parent(t, more)       # which holds the names the buttons use
    said = {k: _only(t.children(p[k + '-tab-button']), k) for k in ('conditions', 'attributes')}
    p.to(frame, names); _dress(t, names, [])
    p.put(names, **EVEN, flex_direction='row', align_items='stretch', justify_content='flex-start', background_color=CARD, **around(1.0, EDGE, 8.0))
    heads = {}
    for k, share in zip(('conditions', 'attributes'), shares(ctx)):
        half = p.new(names, 'Olr' + k.capitalize(), flex_grow=share, flex_shrink=1, flex_basis=0.0, min_width=0.0, flex_direction='column', align_items='stretch', **inset(12.0, 8.0))
        heads[k] = h = p.new(half, **ACROSS, height=32.0, flex_shrink=0, padding_left=8.0, padding_right=8.0)
        p.to(h, said[k]); _dress(t, said[k], GROUP); p.put(said[k], flex_shrink=0, min_width=98.0, **outset(margin_right=8.0))      # "Conditions (10)": what is beside it stays put as it counts
        rows = p[k + '-content']; p.to(half, rows, flex_grow=1, flex_shrink=1, min_height=0.0, margin_top=6.0)
        lot = p[k + '-list']; p.put(lot, margin_top=0.0, margin_bottom=0.0); _data(t, lot)['RowTemplate']['m_AssetGUID'] = CONDITION[1]
        # nothing there yet: what to do. The plugin shows it (EditSearch.cs)
        _set(t, p.says(half, NONE[k], QUIET, position='absolute', left=16.0, top=56.0, visibility='hidden'), name='OlrNone', pickingMode=1)
        if k == 'attributes': p.put(half, border_left_width=1.0, border_left_color=EDGE)
    add = p['add-condition-variables']; p.to(heads['conditions'], add); _dress(t, _only(t.children(add), 'list of conditions'), [])
    # beside it, the box to find one by its name: the plugin puts it there (EditSearchPanel.cs), without it nothing is drawn
    p.new(heads['conditions'], 'OlrFind', width=250.0 if ctx.aspect == '21:9' else 220.0, height=32.0, margin_left=8.0, flex_shrink=0)
    h = heads['attributes']; match = p['match-attributes-dropdown']; p.to(h, match, flex_shrink=0); p.new(h, **EVEN)
    p.says(h, 'All up or down', QUIET, margin_right=9.0)
    for k in ('down', 'up'):
        b = p[f'adjust-attributes-{k}-button']; p.to(h, b, flex_shrink=0); _dress(t, b, ['buttons-controls-pc-default--active-true']); p.put(b, margin_right=0.0 if k == 'up' else 4.0)
    p.drop(more, p['TabButtons'], tabs); p.save(); return 'two lists in one panel'


# ---------------------------------------------------------------- the page
@patch(GLOBAL, 'Edit Search: criteria and attributes on one page')
def page(ctx):
    left, ground, _ = sizes(ctx); wide = ctx.aspect == '21:9'
    p = Page(ctx, 'PersonSearchConditionFiltersMainBlock'); t = p.t; tabs = p['tab-group']; held = _parent(t, tabs)
    whole = p.new(held, 'OlrEditSearch', **EVEN, min_height=0.0, flex_direction='column', align_items='stretch')
    head = p.new(whole, **ACROSS, height=36.0, flex_shrink=0, margin_bottom=10.0)
    p.says(head, 'Search criteria', HEAD); p.says(head, 'Pick at the top. Everything you have set is listed below it.', QUIET, margin_left=14.0)
    p.new(head, **EVEN); p.to(head, p['find-similar-player-button'])
    top = p.new(whole, flex_direction='row', align_items='stretch', height=404.0, flex_shrink=0, margin_bottom=10.0)
    who = p.new(top, 'OlrWho', width=left, flex_shrink=0, margin_right=10.0, background_color=CARD, **inset(14.0, 16.0), **around(1.0, EDGE, 8.0))
    p.to(who, p['player-default-rules-visible'], p['non-player-default-rules-visible'])
    p.to(top, p['attributes'], **EVEN, align_items='stretch', min_width=0.0)
    p.to(whole, p['PersonSearchConditionsAndAttributes'], **EVEN, min_height=0.0, height=None)
    p.to(whole, p['bottom-buttons'], flex_shrink=0, margin_top=10.0)

    # the pitch: seen from above, as wide as three names
    rules, pitch, side = p['player-default-rules'], p['pitch'], p['default-rules-left-block']; _dress(t, rules, ['row-direction-normal', 'align-items-start'])
    _dress(t, pitch, []); p.put(pitch, width=ground, height=None, flex_shrink=0, margin_right=22.0 if wide else 16.0, align_items='stretch')
    said = p['position-name']; _dress(t, said, ['row-direction-normal']); p.put(said, height=24.0, align_items='center', margin_bottom=6.0)
    _dress(t, p['position-title-text'], GROUP); p.put(p['position-title-text'], margin_right=10.0, flex_shrink=0)
    # FM's names of all that are picked are cut after two. How many, and a button to drop them, are the plugin's (EditSearchPitch.cs),
    # which still reads FM's words here: the condition's field below has the same
    p.put(p['position-text'], position='absolute', left=0.0, top=0.0, visibility='hidden')
    p.new(said, 'OlrPicked', **ACROSS, **EVEN, min_width=0.0)
    grass = _parent(t, p['pitch-expect']); _dress(t, grass, [])
    p.put(grass, width=ground, height=346.0, flex_grow=0, flex_shrink=0, background_color=GRASS, **around(1.0, ROUND, 5.0))
    box = {**around(1.0, CHALK), 'position': 'absolute'}; w = ground - 2; mid = w / 2
    for n, style in enumerate((dict(left=0.0, right=0.0, top=172.0, height=0.0, border_bottom_width=0.0), dict(left=mid - 36, width=72.0, top=136.0, height=72.0, **around(1.0, CHALK, 36.0)),
                               dict(left=mid - 62, width=124.0, top=-1.0, height=46.0), dict(left=mid - 62, width=124.0, bottom=-1.0, height=46.0))):
        line = p.new(grass, at=n, **{**box, **style}); _set(t, line, pickingMode=1)
    spot = p['TacticsPanel']; _dress(t, spot, []); p.put(spot, width=w, height=344.0, max_height=1000.0); d = _data(t, spot)
    d.update(PitchLength=100.0, PitchLength_UxmlAttributeFlags=1, PitchWidth=58.5 if wide else 55.0); d['PositionTemplateAsset']['m_AssetGUID'] = POSITION[1]

    # the fields: two and two
    room = p.new(rules, 'OlrFields', **EVEN, min_width=0.0, flex_direction='column', align_items='stretch'); gap = 12.0

    def pair(parent, a, b=None):
        row = p.new(parent, flex_direction='row', align_items='flex-start', margin_bottom=12.0)
        for r in (a, b):
            if r is None: r = p.new(row)
            else: p.to(row, r); _dress(t, r, [])
            p.put(r, **EVEN, min_width=0.0, flex_direction='column', align_items='stretch', width=None, **outset(margin_right=0.0 if t.children(row)[0] != r else gap))
            kids = t.children(r)
            if kids:
                label = kids[0] if _kind(t, kids[0]) == 'SIText' else _only(t.children(kids[0]), 'label')
                if label != kids[0]: _dress(t, kids[0], []); p.put(kids[0], margin_bottom=5.0)
                else: p.put(label, margin_bottom=5.0)
                _dress(t, label, ['body-md', 'content-no-wrap', 'global-text-secondary']); p.put(kids[-1], width=None, align_self='stretch')
        return row
    age = p['age-between']; p.to(room, age); _dress(t, age, []); p.put(age, align_items='stretch', margin_bottom=12.0)
    label, compare, values = t.children(age); _dress(t, _only(t.children(label), 'age'), ['body-md', 'content-no-wrap', 'global-text-secondary']); p.put(label, margin_bottom=5.0)
    p.to(values, compare, at=0); _dress(t, compare, []); p.put(compare, width=150.0 if wide else 126.0, flex_shrink=0, margin_right=8.0)
    each = 88.0 if wide else 80.0
    for n in ('age-value-visible', 'age-min-visible', 'age-max-visible'): p.put(_only(_instances_under(t, p[n]), n), width=each, align_self='flex-start')
    for r in t.children(p['age-and-visible']): _dress(t, r, ['body-md']); p.put(r, **outset(margin_left=8.0, margin_right=8.0))
    pair(room, p['role-ip'], p['role-oop'])
    ours = p['default-rules-right-block-visible']; p.to(room, ours); _dress(t, ours, []); p.put(ours, align_self='stretch')
    pair(ours, p['contract-status'], p['min-scouting-grade']); transfer, loan = p['transfer-status'], p['loan-status']
    pair(ours, transfer, loan); p.drop(side, p['transfer-loan-status'])
    # FM leaves these two empty while nothing is picked, as if they were broken; the others say "Any". The plugin shows ours then
    for r in (transfer, loan):
        a = p.says(r, 'Any', PLAIN, position='absolute', left=17.0, bottom=0.0, height=32.0, text_align='middle-left', visibility='hidden')
        _set(t, a, name='OlrAny', pickingMode=1)

    # the search of staff
    staff = p['non-player-default-rules']; _dress(t, staff, []); p.put(staff, flex_direction='column', align_items='stretch', margin_bottom=0.0)
    pair(staff, p['staff-role'], p['employed']); pair(staff, p['world-reputation-role'])

    # the foot: the gear with a name
    foot = p['rules-options']; gear = _only(_instances_under(t, foot, 'inputs-combobox-default-default-base-icon'), 'gear')
    p.gear = _open(ctx, 'inputs-combobox-default-default-base-icon'); _named(p, gear, 'Save or load')
    p.drop(tabs); p.save(); return 'one page'


def _instances_under(t, rid, alias=None):
    """the templates placed in this element"""
    return [r for r in subtree(t, rid) if (a := (t.refs[r].get('data') or {}).get('m_TemplateAlias')) and alias in (None, a)]


def _named(p, gear, words):
    """FM's gear says what it holds, as its Exclude does beside it: the words on, the picture off"""
    t = p.t; inside = p.gear; like = {}
    for o in t.refs[_only(t.named('exclude-rules-dropdown'), 'exclude')]['data']['m_SerializedDataOverride']:
        d = t.refs[o['m_SerializedData']['rid']]['data']; like['text' if 'TextBinding' in d else 'on' if 'InvertDirectBinding' in d else ''] = o
    for part, k in (('fixed-text-visible', 'on'), ('fixed-icon-visible', 'on'), ('fixed-text', 'text')):
        o = copy.deepcopy(like[k]); r = copy.deepcopy(t.refs[o['m_SerializedData']['rid']]); r['rid'] = t.rid(); t.R.append(r); t.refs[r['rid']] = r
        uid = inside.refs[_only(inside.named(part), part)]['data']['m_Id']
        o['m_SerializedData'] = {'rid': r['rid']}; o['m_ElementId'], o['m_ElementIdsPath'] = uid, [uid]; r['data']['uxmlAssetId'] = uid
        if part == 'fixed-icon-visible': r['data']['Binding']['m_direct']['Path']['m_path'] = 'const.False'
        if k == 'text': r['data'].update(DebugDisplay=words, TextBinding=copy.deepcopy(_data(*p.like_words)['TextBinding'])); _fn(r['data']['TextBinding'])['m_argumentBytes'] = list(_format(words))
        t.refs[gear]['data']['m_SerializedDataOverride'].append(o)
