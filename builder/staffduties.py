"""Staff > Responsibilities (owner, 25 Dec 2026 15:58, on 0.32: "The staff responsibilities screen also needs an echo of the same -
overview is AWFUL and so unclear"; drawings screens/staff-responsibilities/v1, "Build it as drawn").

Delegation is FM's own page set out anew: the areas down the left, the groups of the one picked as boxes in two columns, and in each row who
has it, with FM's list of who can, and You | Staff in place of FM's one button that said what it would do. Every list, button and switch in it
is FM's.
Overview is drawn by the plugin (StaffDuties.cs): who has what in every area, and everything one person has, by area. FM's page stays under it:
its list of who can take a responsibility is what Change opens, and it is what shows where the plugin is switched off."""
from engine import GAMEWORLD, GLOBAL, Tree
from negotiation import _kind, _move, _parent
from popup import _data, _only
from tactics import CORNERS, EDGES, EVEN, Parts, inset, line_round, outset, wide
from tacticsetup import BAR, FACE, GAP, PAGE, PLAIN, SMALL, SOFT, WORD, bar, ignore, panel, ruled, switch, yes

OVERVIEW, DELEGATION = 'StaffResponsibilitiesOverviewBlock', 'StaffResponsibilitiesDelegationBlock'
GROUP, DUTY, TAB, MINE = 'ResponsibilityGroupResponsibilitiesRow', 'ResponsibilityGroupResponsibilityInteractiveRow', 'StaffResponsibilityTabRow', 'StaffMemberResponsibilityRow'
GROUP_ID = '64e1038e825d0574eb5c27274bc372cd'
WHO, SESSION = ('ResponsibilityPersonSelectorRow', 'dc1582fd4819f93438e73528ad99e665'), ('TeamSettingsEditSessionActionsButtons', '2f62e39706d74d641998c4436070ba63')

AREAS, AREA_HIGH = 344.0, 60.0                         # the list at the left, as wide as the staff in Overview (StaffDutiesPlan.Left); an area in it
ROW, SIDE = 84.0, 14.0                                 # a responsibility: up to two lines of its name and two about it; free at its left and right
LIST, HALF, BETWEEN = 236.0, 58.0, 8.0                 # who has it; one half of You | Staff; between the two
CONTROL = 44.0                                         # a name and a job under each other, with room round them (34 until 0.35: both were cut)
SUNK = (0.043, 0.063, 0.086, 0.45)                     # the ground of one that can't be changed
ENDS = LIST + BETWEEN + 2 * HALF + 2.0
FOOT = 44.0
LINE = (0.890, 0.910, 0.933, 0.07)                     # between rows
BRIGHT = ['body-md-strong', 'global-text-primary']


CARD = 'StaffResponsibilitiesCard'


class Both(Parts):
    """Parts for a template in FM's global bundle: the elements it is filled with come from the other one"""
    def tree(self, name):
        if name not in self.src and self.ctx.tree(name) is None:
            if not hasattr(self.ctx, 'olr_other'): self.ctx.olr_other = self.ctx.other(GAMEWORLD)
            self.src[name] = Tree(self.ctx.olr_other[name])
        return super().tree(name)


def one(p, name, kind=None): return _only([r for r in p.t.named(name) if kind is None or _kind(p.t, r) == kind], name)
def put(p, rid, **values):
    d = _data(p.t, rid)
    for k, v in values.items(): d[k] = v; d[k + '_UxmlAttributeFlags'] = 1
    return rid


def dress(p, rid, classes=(), **style): p.t.refs[rid]['data']['m_Classes'] = list(classes); p.style.put(rid, **style); return rid


def person(p, parent, **style):
    """picture, name and job of who has it"""
    has = p.names(parent, ('person', 'individualresponsibility.StaffMemberInCharge')); p.style.put(has, flex_direction='row', align_items='center', **style)
    return p.instance(has, WHO, 'OlrDutyPerson', flex_direction='row', align_items='center', **EVEN)


CONFIRM = 1733778041                                   # EventFmxResponsibilitySettingsChangeConfirm


def confirms(t, rid):
    """the commands that an instance of FM's buttons sets in them"""
    own = [t.refs[o['m_SerializedData']['rid']]['data'].get('Events') for o in t.refs[rid]['data']['m_SerializedDataOverride']]
    return [int.from_bytes(bytes(e['m_bytes'][-4:]), 'little') for e in own if isinstance(e, dict) and len(e.get('m_bytes') or ()) > 40]


def foot(p, parent):
    """Undo, Redo, Reset, Confirm: FM's, which say themselves when there is nothing to do"""
    row = p.box(parent, 'OlrDutyFoot', flex_direction='row', align_items='center', justify_content='flex-end', height=FOOT, flex_shrink=0, padding_top=GAP)
    # a switch, for the plugin hears of the page by it (Fade's hook)
    turns = switch(p, row, 'teamsettings.CanRevert', 'OlrDutyChanges', flex_shrink=0, margin_right=SIDE)
    p.box(turns, 'OlrDutyNoChanges'); p.words(turns, 'Not in force until you press Confirm', BRIGHT, font_size=14.0, **PLAIN)
    return row


@wide('Responsibilities: opens on Overview')
def opens(ctx):
    """FM opens the page on what the game has for it (OverviewOrDelegation), which was Delegation every time (0.35). Without that the tabs open on their first"""
    p = Parts(ctx, CARD, start=1793070000); t = p.t
    tabs = [x['data'] for x in t.refs.values() if x['type']['class'].startswith('TabbedGridLayoutElement') and x['data'].get('SelectionBinding', {}).get('m_path') == 'teamsettings.OverviewOrDelegation']
    tabs = _only(tabs, "the page's tabs")
    if len(tabs['GridCompositionSets']) != 2: raise LookupError('the page has other tabs now')
    tabs['SelectionBinding']['m_path'] = ''; tabs['DefaultSelection'] = 0; tabs['DefaultSelection_UxmlAttributeFlags'] = 1
    p.save(); return 'its first tab'


# ---------------------------------------------------------------- Delegation
@wide('Responsibilities: Delegation')
def delegation(ctx):
    p = Parts(ctx, DELEGATION, start=1793000000); t = p.t
    content, frame, turns, buttons = one(p, 'Content'), one(p, 'FrameOverall'), one(p, 'BindableSwitchElement_SelectedTab'), one(p, SESSION[0])
    tabs = one(p, 'StaffResponsibilitiesRadioGroup'); view = _only([r for r in t.children(frame) if _kind(t, r) == 'SIScrollView'], 'the areas')
    dress(p, content, [], **outset(), **inset(0.0), **EVEN)
    dress(p, frame, [], flex_direction='row', align_items='stretch', **outset(), **inset(0.0), **EVEN)
    p.empty(frame, [r for r in t.children(frame) if r not in (view, turns)])
    left = panel(p, frame, 'OlrDutyAreas', width=AREAS, flex_shrink=0, **outset(margin_right=GAP)); _move(t, left, frame, 0)
    p.words(bar(p, left), 'AREAS', FACE + ['olr-su-word'], **PLAIN)
    _move(t, view, left); dress(p, view, [], **outset(), **inset(0.0), **EVEN); put(p, view, horizontalScrollerVisibility=2, verticalScrollerVisibility=2)     # nine areas always fit, and FM kept 8 free for a bar
    dress(p, tabs, ['olr-ti', 'olr-su'], width=AREAS - 2.0, max_width=AREAS - 2.0, flex_shrink=0, **outset(), **inset(0.0)); put(p, tabs, RadioButtonStyle='olr-ti-unseen', ButtonsLayout=2)
    # the area picked
    right = p.box(frame, 'OlrDutyRight', **EVEN); _move(t, turns, right); dress(p, turns, [], **EVEN)
    none, some = one(p, 'NotSelected'), one(p, 'Selected')
    dress(p, none, [], align_items='center', justify_content='center', **EVEN)
    dress(p, some, [], **EVEN); p.empty(some)
    scroll = p.add(some, 'SIScrollView', 'OlrDutyScroll', PAGE, p.find(PAGE, 'SIScrollView'), (), dict(**inset(0.0), **EVEN))
    # FM's list of the groups has one column and places its rows itself; as a list of choices with nothing to choose they stand beside each other
    p.add(scroll, 'SIRadioGroup', 'OlrDutyGroups', PAGE, p.find(PAGE, 'SIRadioGroup'), ['olr-ti', 'olr-su', 'olr-duty-two'], {**inset(0.0), **outset(), 'flex_shrink': 0},
          {'RadioButtonStyle': 'olr-ti-unseen', 'DefaultIndex': -1, 'ButtonsLayout': 2, 'ItemsBinding': {'m_path': 'teamsettings.SelectedResponsibilityTab.ResponsibilityGroupList'},
           'SelectionBinding': {'m_path': ''}, 'ItemParamName': 'responsibilitygroup', 'ItemTemplate': {**_data(t, tabs)['ItemTemplate'], 'm_AssetGUID': GROUP_ID}})
    _move(t, buttons, foot(p, right)); dress(p, buttons, [], flex_shrink=0)
    p.save(); return 'the areas, then their groups in two columns'


@wide('Responsibilities: an area in the list', GLOBAL)
def area(ctx):
    p = Both(ctx, TAB, start=1793010000); t = p.t; hold = one(p, 'IsClubRemapper'); icon, name = one(p, 'TabIcon'), one(p, 'text', 'SIText')
    old = t.children(hold); row = ignore(p, p.box(hold, 'OlrDutyArea', ['olr-su-card', 'olr-duty-row'], flex_direction='row', align_items='center', width=AREAS - 2.0, height=AREA_HIGH,
                                                    border_bottom_width=1.0, **inset(0.0, 12.0)))
    _move(t, icon, row); p.style.put(icon, margin_left=0.0, margin_right=10.0, flex_shrink=0)
    words = ignore(p, p.box(row, 'OlrDutyWords', height=AREA_HIGH - 1.0, **EVEN)); top = ignore(p, p.box(words, 'OlrDutyTop', height=22.0, margin_top=8.0, justify_content='center'))
    _move(t, name, top); dress(p, name, BRIGHT, font_size=15.0, flex_shrink=1, **PLAIN)
    ignore(p, p.box(words, 'OlrDutySplit', position='absolute', left=0.0, right=0.0, top=0.0, height=AREA_HIGH - 1.0))
    p.empty(hold, old); p.save(); return 'icon, name, room for how it is split'


def all_button(p, parent, holder, button):
    """one of FM's two buttons for a whole group, in the bar of its box"""
    t = p.t; edge = p.box(parent, 'OlrDutyAll', ['olr-su-bar'], height=26.0, margin_left=BETWEEN, flex_shrink=0, **ruled(4.0)); _move(t, holder, parent); _move(t, edge, holder)
    dress(p, holder, [], flex_shrink=0, **outset(), **inset(0.0)); _move(t, button, edge)
    dress(p, button, ['olr-press'], height=24.0, flex_shrink=0, align_items='center', justify_content='center', **inset(0.0, 10.0), **line_round(3.0), **outset())
    for r in t.children(button): dress(p, r, SMALL + ['global-text-primary', 'sitext-hover-cursor'], **PLAIN)


@wide('Responsibilities: a group with its responsibilities', GLOBAL)
def group(ctx):
    p = Both(ctx, GROUP, start=1793020000); t = p.t; expect = _only(t.children(p.root), 'what it is told')
    # FM's list of choices fills only a template with a root for bindings (SIRadioGroup.Build closes FM without: 0.34.0); FM's rows of a plain list do without
    root = p.add(p.root, 'BindingRoot', 'OlrDutyGroup', TAB, p.find(TAB, 'BindingRoot'), t.refs[expect]['data']['m_Classes'], None,
                 {'Parameters': [q for q in _data(t, expect)['Parameters'] if q['name'] == 'responsibilitygroup']}); _move(t, expect, root)
    content, head, name, rows, more = (one(p, n) for n in ('Content', 'Header', 'ResponsibilityGroupName', 'StreamedObjectList_IndividualResponsibilities', 'BindingRemapper-HumanPreferences'))
    can, take, give = one(p, 'CanHumanChange'), one(p, 'CanHumanTakeControl'), one(p, 'ResponsibilityGroupNotDelegated')
    old = [r for r in t.children(content) if r not in (head, rows, more)]
    dress(p, content, ['olr-su-panel'], flex_direction='column', align_self='stretch', overflow='hidden', **ruled(8.0), **inset(0.0), **outset())
    dress(p, head, ['olr-su-bar'], height=BAR, flex_shrink=0, flex_direction='row', align_items='center', justify_content='space-between', border_bottom_width=1.0, **outset(), **inset(0.0, SIDE))
    dress(p, name, FACE + ['olr-su-word'], flex_grow=1, flex_shrink=1, **PLAIN)
    holder = one(p, 'AssignAll'); dress(p, holder, [], flex_direction='row', align_items='center', flex_shrink=0, **outset())
    dress(p, can, [], flex_direction='row', align_items='center')
    all_button(p, can, take, one(p, 'TakeControlAll')); all_button(p, can, give, one(p, 'DelegateAll'))
    for r in (take, give): p.empty(r, [k for k in t.children(r) if _kind(t, k) == 'SIStyleSetter'])
    # as high as its rows, each as high as the row's own template says
    dress(p, rows, [], align_self='stretch', flex_shrink=0, **outset(), **inset(0.0)); put(p, rows, FixedElementSize=ROW, DynamicElements=0, AlternateRows=0)
    # what the manager has set besides who does it (friendlies, unfit players, training mails, shortlist): FM's own
    dress(p, more, [], align_self='stretch')
    for r in t.children(more): p.style.put(r, padding_bottom=SIDE)
    p.empty(content, old); p.save(); return 'a box, its two buttons in the bar'


def half(p, parent, words, button=None):
    """one half of You | Staff: lit where it is so, else FM's button that makes it so"""
    look = dict(width=HALF, height=CONTROL - 2.0, align_items='center', justify_content='center', **inset(0.0), **outset())
    if button is None: return p.words(ignore(p, p.box(parent, 'OlrDutyIs', ['olr-yes'], **look)), words, BRIGHT, **PLAIN)
    t = p.t; _move(t, button, parent); dress(p, button, ['olr-press'], **look, **line_round(3.0)); p.empty(button)
    p.words(button, words, WORD + ['global-text-secondary', 'sitext-hover-cursor'], **PLAIN)


@wide('Responsibilities: a responsibility and who has it', GLOBAL)
def duty(ctx):
    p = Both(ctx, DUTY, start=1793030000); t = p.t; root = t.children(p.root)[0]
    content, about, name, said, can = (one(p, n) for n in ('Content', 'ResponsMainBlock', 'RespNameText', 'RespDescription', 'SIEnabled_CanChange'))
    t.refs[root]['data']['m_Classes'] = []
    dress(p, content, [], flex_direction='row', align_items='center', height=ROW, border_bottom_width=1.0, border_bottom_color=LINE, **inset(0.0, SIDE), **outset())
    dress(p, about, [], align_items='stretch', justify_content='center', margin_right=SIDE, overflow='hidden', **inset(0.0), **EVEN)
    dress(p, name, BRIGHT, font_size=14.0, **{**PLAIN, 'white_space': 'normal'}); dress(p, said, SMALL, color=SOFT, font_size=12.0, white_space='normal', margin_left=0.0, margin_right=0.0, margin_top=1.0)
    # can't be changed: a dark row with a padlock, and who has it without a box
    p.style.put(yes(p, content, 'individualresponsibility.CanHumanChange', no=True, name='OlrDutySunk'), position='absolute', left=0.0, right=0.0, top=0.0, bottom=0.0, background_color=SUNK); _move(t, one(p, 'OlrDutySunk'), content, 0)
    fixed = yes(p, content, 'individualresponsibility.CanHumanChange', no=True, name='OlrDutyFixed', width=ENDS, flex_shrink=0, flex_direction='row', align_items='center')
    person(p, fixed, padding_left=8.0, **EVEN)
    p.box(fixed, 'OlrDutyLock', ['ui-concepts-padlock-closed_small'], width=14.0, height=14.0, flex_shrink=0, margin_right=6.0); p.words(fixed, "Can't be changed", SMALL, color=SOFT, **PLAIN)
    # can be
    free = yes(p, content, 'individualresponsibility.CanHumanChange', name='OlrDutyFree', width=ENDS, flex_shrink=0)
    _move(t, can, free); dress(p, can, []); line = one(p, 'Horizontal1'); dress(p, line, [], flex_direction='row', align_items='center', height=CONTROL, **inset(0.0), **outset())
    ours, buttons = t.children(line); dress(p, ours, [], width=LIST, height=CONTROL, flex_shrink=0, margin_right=BETWEEN, **inset(0.0)); listed(p, ours)
    dress(p, buttons, [], flex_shrink=0); may = one(p, 'SIEnabledd_CanTakeControl'); dress(p, may, [])
    edge = p.box(may, 'OlrDutyHalves', ['olr-su-bar'], height=CONTROL, overflow='hidden', **ruled(4.0))
    for name_, mine in (('SIVisible_TakeControl', False), ('SIVisible_DelegateControl', True)):
        r = one(p, name_); _move(t, r, edge); dress(p, r, [], flex_direction='row', flex_grow=1); b = _only(t.children(r), 'its button')
        if mine: half(p, r, 'You'); half(p, r, 'Staff', b)
        else: half(p, r, 'You', b); half(p, r, 'Staff')
    p.save(); return 'who has it, who can, You or Staff'


def listed(p, ours):
    """FM's list of who can take it, in one field whoever has it. ours: FM's part with the words for nobody and the list"""
    t = p.t; turns = _only(t.children(ours), 'nobody, or the list'); dress(p, turns, [], **EVEN); nobody, setter = t.children(turns)
    dress(p, nobody, [], justify_content='center', **EVEN); first, *more = t.children(nobody); p.empty(nobody, more)
    dress(p, first, []); dress(p, _only(t.children(first), 'its words'), SMALL, color=SOFT, **PLAIN)
    field = p.box(turns, 'OlrDutyField', ['olr-su-bar'], **ruled(4.0), **EVEN); inner = _only(t.children(setter), 'the list'); _move(t, inner, field); p.empty(turns, [setter]); dress(p, inner, [], **EVEN)
    menu = _only([r for r in t.refs if _kind(t, r) == 'SIDropdown'], 'the list'); dress(p, menu, ['olr-press', 'olr-duty-list', 'selection-field-height-100-percent'], **{'border_%s_width' % e: 0.0 for e in EDGES}, **{'border_%s_radius' % c: 3.0 for c in CORNERS}, **EVEN)
    return menu


# ---------------------------------------------------------------- Overview
@wide('Responsibilities: Overview')
def overview(ctx):
    """FM's two parts under the page the plugin draws (StaffDuties.cs), and FM's Undo to Confirm below, which this tab did without"""
    p = Parts(ctx, OVERVIEW, start=1793040000); t = p.t; root = t.children(p.root)[0]; frame = _only([r for r in t.children(root) if _kind(t, r) == 'VisualElement'], 'the page'); fm = _only(t.children(frame), "FM's parts")
    dress(p, frame, [], **inset(0.0), **outset(), **EVEN)
    room = p.box(frame, 'OlrDutyRoom', **EVEN); _move(t, fm, room); put(p, fm, name='OlrDutyFm'); p.style.put(fm, margin_bottom=FOOT, **EVEN)
    p.box(room, 'OlrDutyPage', position='absolute', left=0.0, top=0.0, width=0.0, height=0.0)
    ends = foot(p, frame); p.style.put(ends, position='absolute', right=0.0, bottom=0.0)      # over the page's lower right corner, which it leaves free
    # the very buttons of Delegation, with what FM sets in them there: its Confirm is the one for responsibilities (EventFmxResponsibilitySettingsChangeConfirm), and the
    # template's own another (EventFmxConfirmTeamSettings, for advice and reports). Until 0.57 this tab had that one
    src = p.tree(DELEGATION); theirs = _only([r for r in src.named(SESSION[0]) if (src.refs[r].get('data') or {}).get('m_TemplateAlias')], "Delegation's buttons")
    ours = p.whole(ends, DELEGATION, theirs, []); put(p, ours, name='OlrDutySession'); p.style.put(ours, flex_shrink=0)
    if CONFIRM not in confirms(t, ours): raise LookupError("FM's Confirm for responsibilities is not among them")
    rows = _only([r for r in t.refs if _kind(t, r) == 'StreamedObjectList'], 'what one has'); put(p, rows, name='OlrDutyRows')
    p.save(); return "room for the plugin's page, FM's under it"


@wide('Responsibilities: what one of the staff has', GLOBAL)
def mine(ctx):
    """a row of FM's Overview: with FM's list of who can take it, which the row did without"""
    p = Both(ctx, MINE, start=1793050000); t = p.t; root = t.children(p.root)[0]; words = _only(t.children(root), 'the words')
    row = p.box(root, 'OlrDutyMine', flex_direction='row', align_items='center', flex_grow=1); _move(t, words, row); p.style.put(words, **EVEN)
    can = yes(p, row, 'individualresponsibility.CanHumanChange', width=LIST, height=CONTROL, flex_shrink=0, margin_right=SIDE)
    src = p.tree(DUTY); ours = src.children(_only(src.named('Horizontal1'), 'the list'))[0]
    listed(p, p.whole(can, DUTY, ours, [], **EVEN)); p.save(); return "with FM's list of who can take it"


COUNTS = 'StaffResponsibilitiesCountContainer'


@wide('Responsibilities: how many you have, in the header')
def counts(ctx):
    p = Parts(ctx, COUNTS, start=1793060000); t = p.t
    for path, words in (('teamsettings.ResponsibilitiesAssignedToHumanCount', 'under your control'), ('teamsettings.ResponsibilitiesAssignedToStaffCount', 'delegated to staff')):
        number = _only([r for r in t.refs if _kind(t, r) == 'SIText' and _data(t, r)['TextBinding']['m_direct']['Path']['m_path'] == path], path)
        box = _parent(t, number); p.empty(box, [r for r in t.children(box) if r != number]); p.words(box, words, WORD, color=SOFT, **PLAIN)
    p.save(); return 'under your control, delegated to staff'
