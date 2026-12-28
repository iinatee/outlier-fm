"""Shouts and Tweaks of a match, as drawn (Fm Skin/screens/matchday-overhaul/v11-menus; the owner, 26 Dec 2026 16:23: "Build as drawn", after
his "Shouts (reworked) and Tweaks (reworked)" on 0.37). The six shouts stand in two columns, each with what it does under its name. The
fifteen tweaks stand in three groups, and what the one under the mouse does is in a box in the room the third leaves. Both menus have a head
with their name and Team or Individual; Individual has the players at the left and what can be said or told to them at the right.
Rows of words only, close together (23 Dec 22:34, on the first ones: "why are they so big").

HOW. FM's own hover part (InteractionSetter, in every tweak's row) already writes the tweak under the mouse to `hoveredtweak`. The box is
FM's list of the same tweaks again, each one's words there only while it is the one under the mouse (SIVisible builds what it holds only
then). In the same way the tweaks of one player are a list of all the players again, with only the one picked at the left there. A tweak's
place comes from its number: FM's switch shows the side with that number, and the side stands where the tweak belongs.

Everything a click does is FM's. Sizes are the menus' units (matchbars.py).
"""
import copy

from engine import GAMEWORLD, GP_T, Tree, patch, vs
from matchbars import ASSET_T, CLEAR, LINE, POSITIONS, RATINGS, SEAM, SLATE, STR_T, UID, _edge, _gap, _pad, _payload, _round
from matchday import MATCH
from negotiation import _bare, _kind, _move, _parent
from overview import Build, _fn, _swap_arg
from pitch import PROPS, Inline, _instance
from popup import Unexpected, _cut, _data, _only, _open, _set, _swap
from tactics import Parts

PROPS.setdefault('flex-wrap', 131086)

# FM's templates for telephones that hold ours, with the number FM's catalogue knows them by (as in tactics.py)
MAN_TWEAKS = ('TacticsInstructionsOutOfPossessionTile_Phone_4x4', '9b0e870dd411b6b4caa182d9eed9b74d')
TWEAK_SAYS = ('TacticsInstructionsInPossessionTile_Phone_4x4', '10eddc65262b39d4db26941e384c6a2c')
SHOUTS = dict(wide=640.0, cell=74.0, head=42.0, band=28.0, one=404.0, acts=212.0)      # one: how high the page for single players is; acts: what can be said to them
TWEAKS = dict(columns=(234.0, 218.0, 284.0), wide=738.0, row=31.0, head=42.0, name=32.0, says=122.0, men=420.0, man=29.0)      # men, man: the players' column and one of them
# the tweaks by FM's numbers (its TacticalTweak), in the order they are drawn
GROUPS = (('With the ball', (5, 1, 6, 7, 9, 10, 20)), ('Without the ball', (13, 12, 8, 11, 0)), ('Late in the match', (2, 3, 4)))
MAN_ROW, TWEAK_LIST = 'e6b7e1d73a8946d9bbd40c542bddfac3', 'TacticalTweakPlayerRow'      # FM's row of one tweak of one player, and the template whose list of them is copied
SOFT, STRONG = 'global-text-secondary', 'global-text-primary'
HEADING = (0.663, 0.776, 0.918, 1.0)
PANE, WELL, PICKED = (0.114, 0.149, 0.200, 1.0), (0.071, 0.098, 0.133, 0.98), (0.165, 0.227, 0.314, 1.0)
PLAIN = dict(flex_grow=0, margin_left=0.0, margin_right=0.0, padding_left=0.0, padding_right=0.0)


def _left(g): return sum(TWEAKS['columns'][:g])


def _same(t, src, rid, a, b):
    """FM's test in element rid of src (SIVisible: are these two the same?), about paths a and b"""
    f = _fn(_data(t, rid)['Binding']); args = bytes(f['m_argumentBytes'])
    for n, path in enumerate((a, b)): args = _swap_arg(args, GP_T, b'\x01' + vs(path.encode()), n)
    f['m_argumentBytes'] = list(args); return rid


def _hover(t, src, parent, path, value, uid):
    """FM's hover part, first in parent: writes `value` to `path` while the mouse is over parent"""
    rid = _bare(t, src, _only((r for r in src.refs if _kind(src, r) == 'InteractionSetter'), 'hover part'), parent, uid, [], 'focus-hover-state', 0); d = _data(t, rid)
    for k in ('Hover', 'Focus'): d[k + 'BindingPath'] = {'m_path': path}; d[k + 'ValueBinding']['m_direct']['Path']['m_path'] = value
    return rid


def _list(ctx, t, parent, uid, path, template, name, param='row'):
    """FM's list that builds all of its rows, one after the other (WrappedObjectList)"""
    src = Tree(ctx.other(GAMEWORLD)['SquadNumbersAssignedBlock']); like = _only((r for r in src.refs if _kind(src, r) == 'WrappedObjectList'), 'list')
    rid = _bare(t, src, like, parent, uid, [], name); d = _data(t, rid); f = _fn(d['VisualFuncBinding']); d['name_UxmlAttributeFlags'] = 1
    f['m_argumentBytes'] = list(_swap_arg(bytes(f['m_argumentBytes']), GP_T, b'\x01' + vs(path.encode())))
    d['ItemTemplate']['m_AssetGUID'] = template[1]; d['ItemParamName'] = param; d['pickingMode'] = 1; d['pickingMode_UxmlAttributeFlags'] = 1; return rid


def _guid(t, of): return next(u['path'] for u in t.tt['m_Usings'] if u['alias'] == of)
def _texts_of(t, box): return [r for r in _under(t, box) if _kind(t, r) == 'SIText']


def _under(t, r):
    out = []
    for k in t.children(r): out += [k] + _under(t, k)
    return out


# ---------------------------------------------------------------- a row, and what it says
@patch(GAMEWORLD, "Shouts: each with what it does under its name, no picture and no info icon")
def shout_row(ctx):
    z = SHOUTS; t = _open(ctx, 'TacticalShoutListRow'); b = Build(ctx, t); b.uid = UID + 2050; ink = Inline(ctx, t); hover = Tree(ctx.objs['TacticalTweakRowBody'])
    root = _only((r for r in t.refs if _kind(t, r) == 'BindingExpect'), 'row'); row = _only(t.named('shout-row'), 'row')
    _swap(t, root, ['tactical-shout-row', 'pane-container', 'align-self-stretch', 'flex-grow-class']); ink.put(root, width=z['wide'] / 2 - 3.0, height=z['cell'] - 1.0, flex_grow=0, flex_shrink=0, align_items='stretch', **_gap(0, 1, 1, 0), **_pad(0))
    t.add_class(row, 'olr-tw-row'); ink.put(row, border_left_width=3.0); _hover(t, hover, row, 'olrshout', 'row.TouchlineShoutIndex', UID + 2001)
    _cut(t, _only(t.named('tooltip-spacer'), 'room for the icon')); _cut(t, _only(t.named('VisualElement'), 'info icon')); _cut(t, _only(t.named('shoutIconVisible'), 'picture'))
    ink.put(_only(t.named('shout-button'), 'button'), justify_content='flex-start', **_pad(7, 12, 4, 10)); name = _only(t.named('title'), 'name'); box = _parent(t, name)
    ink.put(_parent(t, box), align_items='flex-start'); ink.put(box, flex_basis=0.0, min_width=0.0, align_items='stretch', **_pad(0)); ink.put(name, font_size=15.0, flex_shrink=0, **_gap(), **_pad(0))
    says = b.text(box, 'row.Description', SOFT); ink.put(says, font_size=12.5, white_space='normal', flex_shrink=1, text_align='upper-left', margin_top=1.0, **{k: v for k, v in PLAIN.items() if k != 'margin_top'})
    ink.save(); t.save(); return True


def _says(p, a, b, asks, given=None):
    """the frame of what one shout or tweak says: there only while a and b are the same. asks: names it takes from around it"""
    root = p.add(p.root, 'BindingExpect', '', 'TacticalShoutTooltip', p.find('TacticalShoutTooltip', 'BindingExpect')); own = _data(p.t, root)['Parameters']; one = own[0]
    if given: own[:] = copy.deepcopy(given)
    for n in asks: own.append({**copy.deepcopy(one), 'name': n, 'type': {'id': 0}, 'isOptional': 1})
    src = 'FeedbackSquadBlock'; seen = p.add(root, 'SIVisible', 'OlrUnderMouse', src, _only(p.tree(src).named('board-feedback-visible'), 'test')); _same(p.t, None, seen, a, b)
    p.style.put(seen, position='absolute', left=0.0, top=0.0); return root, seen


# ---------------------------------------------------------------- the menu
def _tabs(t, b, ink, name, high):
    """the head of both menus: its name, and Team and Individual as one switch at the right, the one on show filled (its colour: sweep.uss)"""
    tabs = _only(t.named('TabButtons'), 'tabs')
    ink.put(tabs, height=high, border_bottom_width=1.0, border_bottom_color=SEAM, align_items='center', justify_content='flex-end', background_color=PANE, **_gap(), **_pad(0, 12, 0, 12))
    for n, left in (('TeamTab', True), ('IndividualTab', False)):
        ink.put(_only(t.named(n), n), height=26.0, flex_grow=0, flex_shrink=0, align_items='center', **{**_edge(1.0, LINE), **({'border_right_width': 0.0} if left else {})}, **_gap(), **_pad(0, 13),
                **{f'border_{c}_radius': 5.0 if ('left' in c) == left else 0.0 for c in ('top_left', 'top_right', 'bottom_left', 'bottom_right')})
    for r in t.named('TabText'): ink.put(r, font_size=14.0)
    said = b.words(_parent(t, tabs), name, 'fm-universe-20px'); ink.put(said, color=HEADING, position='absolute', left=14.0, top=10.0, font_size=16.0, **PLAIN)      # beside FM's group, which counts what is in it
    return tabs


def _panel(t, ink, box, wide, high):
    # its width is fixed: left to what holds it, Shouts came out little more than half as wide as its rows (the owner's 0.37: "encourages them to keep", cut off)
    ink.put(box, width=wide, min_width=wide, height=high, max_height=2000.0, flex_shrink=0, background_color=WELL, overflow='hidden', **_edge(1.0, LINE), **_round(7.0))
    ink.put(_only(t.named('TabsContent'), 'content'), background_color=CLEAR, max_height=2000.0)


def _room(t, b, ink, tab, wide, high):
    """what a tab holds, in a box of its own that has the size. Never on the tab itself: when another is opened, FM puts the one that is left in
    place with a size of its own and then takes width and height off it (TabGroup.RemoveClosingTab), so on return it had none and the menu was
    its head only (the owner's 0.38: "Clearly doesn't work")"""
    kids = list(t.children(tab)); box = b.box(tab, name='OlrTabRoom'); ink.put(box, width=wide, height=high, flex_grow=0, flex_shrink=0)
    for k in kids: _move(t, k, box)
    ink.put(tab, flex_grow=0, **_pad(0)); return box


def _band(b, ink, box, words, left, top, wide, high):
    """the heading of a column, as a bar over it"""
    bar = b.box(box, name='OlrBandOfMenu'); ink.put(bar, position='absolute', left=left, top=top, width=wide, height=high, background_color=PANE, border_bottom_width=1.0, border_bottom_color=SEAM)
    r = b.words(bar, words.upper(), 'fm-universe-20px'); ink.put(r, color=HEADING, position='absolute', left=11.0, top=5.0, font_size=14.5, **PLAIN); return bar


def _line(b, ink, box, left, top, wide, high): r = b.box(box, name='OlrLine'); ink.put(r, position='absolute', left=left, top=top, width=wide, height=high, background_color=SEAM); return r


def _hint(b, ink, box, words):
    """what stands in the pane until the mouse has been on a row"""
    r = b.words(box, words, SOFT); ink.put(r, font_size=13.0, white_space='normal', position='absolute', left=13.0, right=13.0, top=8.0, **PLAIN); return r


@patch(MATCH, 'Shouts: the menu, six in two columns with what each does')
def shouts(ctx):
    z = SHOUTS; t = _open(ctx, 'TacticalShoutsPanelContent'); b = Build(ctx, t); b.uid = UID + 2100; ink = Inline(ctx, t); high = 3 * z['cell'] + 1; wide = z['wide'] - 2
    box = _only((r for r in t.refs if _kind(t, r) == 'ComponentElement'), 'panel'); own = [x['data'] for x in t.R if 'BindingVariablesComponent/' in x['type']['class']]
    v = _only(own, 'names')['ValueVariables']; new = copy.deepcopy(v[0]); new['m_name'] = 'olrshout'; new['m_scopeValue']['m_serializedData'] = 'Int|-1|'; v.append(new)
    _panel(t, ink, box, z['wide'], None); _tabs(t, b, ink, 'SHOUTS', z['head'])
    team, old = _only(t.named('TeamTabContent'), 'team'), _only(t.named('TeamTweaksList'), 'shouts'); row = _data(t, old)['RowTemplate']['m_AssetGUID']; _cut(t, old); team = _room(t, b, ink, team, wide, high)
    _line(b, ink, team, wide / 2 - 0.5, 0.0, 1.0, high)
    for k in (1, 2): _line(b, ink, team, 0.0, k * z['cell'] - 1.0, wide, 1.0)
    ink.put(_list(ctx, t, team, b._id(), 'tactic.TouchlineShouts', (None, row), 'OlrShouts'), position='absolute', left=0.0, top=0.0, width=wide, height=high, flex_direction='row', flex_wrap='wrap', align_items='flex-start')
    # single players: all eleven in view, what can be said to them beside them instead of under the list, which it left three rows
    one = _only(t.named('IndividualTabContent'), 'individual'); _room(t, b, ink, one, wide, z['one'])
    table, acts = _only(t.named('InMatchTable'), 'players'), _only(t.named('ShoutActionsAvailable'), 'what can be said'); both = _parent(t, table)
    groups = _only(t.named('shout-group-pills'), 'groups')
    line = b.box(both, 'row-direction-normal', name='OlrShoutPlayers'); ink.put(line, flex_grow=1, flex_basis=0.0, align_items='stretch', min_height=0.0)
    left = b.box(line, name='OlrShoutMen'); ink.put(left, flex_grow=1, flex_basis=0.0, min_width=0.0); _move(t, groups, left); ink.put(groups, flex_shrink=0, **_gap(5, 8, 5, 8)); _move(t, table, left); ink.put(table, flex_basis=0.0, min_width=0.0, min_height=0.0)
    side = b.box(line, name='OlrShoutActs'); ink.put(side, width=z['acts'], flex_shrink=0, border_left_width=1.0, border_left_color=SEAM, padding_top=z['band'])
    _band(b, ink, side, 'What to say', 0.0, 0.0, z['acts'], z['band'])
    r = b.words(side, 'Pick one or more players first.', SOFT); ink.put(r, font_size=13.0, white_space='normal', position='absolute', left=12.0, right=12.0, top=z['band'] + 9.0, **PLAIN)
    _move(t, acts, side); ink.put(acts, flex_grow=1); ink.put(_only(t.named('HasSelectedPlayers'), 'players picked'), flex_grow=1)
    ink.put(_only(t.named('SpeakToRemapper'), 'names'), flex_grow=1, background_color=WELL, **_gap(), **_pad(4, 6))
    ink.save(); t.save(); return True


# ---------------------------------------------------------------- Tweaks
@patch(GAMEWORLD, "Tweaks: a row without an info icon")
def tweak_row(ctx):
    t = _open(ctx, 'TacticalTweakRowBody'); ink = Inline(ctx, t); row = _only(t.named('tweak-row'), 'row')
    # FM's tint behind each row goes (class tactical-tweak-row); what is on, waiting or under the mouse is told by classes beside it
    _swap(t, row, ['tactical-tweak-row'], ['olr-tw-row']); ink.put(row, min_height=31.0, flex_direction='column', align_self='stretch', justify_content='center', border_left_width=3.0, **_pad(0, 10, 0, 8))      # the edge is always there and only takes its colour, so nothing moves
    _cut(t, _only(t.named('tooltip'), 'info icon')); ink.put(_only(t.named('tweak-title'), 'name'), font_size=15.0, flex_shrink=0)
    # what a pill said ("Instruct", "Stop", "Instructing", "Stopping") is said by the row under the mouse, a tick and the cross that takes a waiting tweak back
    for n in ('instruct-pill', 'stop-pill', 'instructing-pill', 'stopping-pill'): _cut(t, _only(t.named(n), n))
    badge, head = _only(t.named('tweak-icon-badge'), 'picture'), _only(t.named('tweak-header'), 'row'); _cut(t, t.children(badge)[0])
    _move(t, badge, head, t.children(head).index(_only(t.named('cancel-apply-icon'), 'cross')))
    ink.put(badge, width=6.0, height=11.0, flex_shrink=0, background_color=CLEAR, border_top_width=0.0, border_left_width=0.0, border_right_width=2.0, border_bottom_width=2.0, **_round(0.0), **_gap(-3, 4, 0, 4))
    ink.put(_only(t.named('state-indicator'), 'edge'), width=3.0, left=-3.0)
    for n in ('cancel-apply-icon', 'cancel-remove-icon'): ink.put(_only(t.named(n), n), width=21.0, height=21.0, margin_left=4.0)
    for r in t.named('cancel-icon'): ink.put(r, width=14.0, height=14.0)
    ink.save(); t.save(); return True


@patch(GAMEWORLD, 'Tweaks: each at its place in one of three groups')
def tweak_place(ctx):
    z = TWEAKS; t = _open(ctx, 'TacticalTweakDropdownRow'); b = Build(ctx, t); b.uid = UID + 2300; ink = Inline(ctx, t)
    row = _only((r for r in t.refs if (t.refs[r].get('data') or {}).get('m_TemplateAlias') == 'TacticalTweakRowBody'), 'row'); box = _parent(t, row); guid = _guid(t, 'TacticalTweakRowBody')
    src = Tree(ctx.objs['TacticalTweakInstructionRow']); like = _only((r for r in src.refs if _kind(src, r) == 'BindableSwitchElement'), 'switch')
    plain = next(r for r in src.refs if _kind(src, r) == 'VisualElement')      # this template has none of its own to copy
    switch = _bare(t, src, like, box, b._id(), [], 'OlrTweakPlace'); _data(t, switch)['Binding']['m_direct']['Path']['m_path'] = 'tweak.UniqueId'
    place = {n: (g, k) for g, (_, those) in enumerate(GROUPS) for k, n in enumerate(those)}
    for n in range(max(place) + 1):
        side = _bare(t, src, plain, switch, b._id(), [], f'OlrTweak{n}')
        if n not in place: continue
        g, k = place[n]; ink.put(side, position='absolute', left=_left(g), top=z['name'] + k * z['row'], width=z['columns'][g] - 1.0, height=z['row'])
        ink.put(_instance(t, side, row, 'TacticalTweakRowBody', guid, b._id()), flex_grow=1)
    _cut(t, row); ink.save(); t.save(); return True


@patch(GAMEWORLD, 'Tweaks: what the tweak under the mouse does')
def tweak_says(ctx):
    z = TWEAKS; p = Parts(ctx, TWEAK_SAYS[0], empty=True, start=UID + 60000); src = 'TacticalTweakTooltip'; s = p.tree(src)
    given = _only([x['data'] for x in p.tree('TacticalTweakDropdownRow').R if 'BindingExpectComponent/' in x['type']['class']], 'names')['Parameters']
    root, seen = _says(p, 'tweak.UniqueId', 'hoveredtweak', ['isteamtweak', 'teamselectionindex'], given)
    names = p.names(seen, ('team', 'tactic.Team'), ('id', 'tweak.UniqueId'))
    box = p.box(names, 'OlrTweakSays', width=z['columns'][2] - 24.0, height=z['says'] - 2.0, background_color=PANE, overflow='hidden', **_round(5.0), **_pad(8, 11, 4, 11))
    p.text(box, 'tweak.Name', [STRONG, 'body-sm-strong'], font_size=13.5, flex_shrink=0, text_align='upper-left', white_space='nowrap', **PLAIN)
    p.text(box, 'tweak.Description', [SOFT], font_size=12.5, white_space='normal', flex_shrink=0, text_align='upper-left', **PLAIN)
    # why it can't be chosen, where it can't
    for n in ('has-conflicts', 'is-redutant', 'is-player-redutant'):
        why = p.whole(box, src, _only(s.named(n), n), margin_top=3.0)
        for r in [k for k in _under(p.t, why) if p.t.refs[k]['data'].get('m_TemplateAlias')]: _cut(p.t, r)
        for r in _texts_of(p.t, why): p.style.put(r, font_size=12.5, white_space='normal', flex_shrink=1)
    p.save(); return True


@patch(GAMEWORLD, 'Tweaks for one player: those of the one picked')
def tweak_man(ctx):
    # before tweak_player, which takes the list out of his row
    z = TWEAKS; src = 'TacticalTweakPlayerRow'; plain = Tree(ctx.objs[src]); kids = [x['data'] for x in plain.R if 'BindingExpectComponent/' in x['type']['class']]
    p = Parts(ctx, MAN_TWEAKS[0], empty=True, start=UID + 90000); root, seen = _says(p, 'slot.Index', 'expandedplayer', ['hoveredtweak'], _only(kids, 'names')['Parameters'])
    like = p.tree(TWEAK_LIST)
    # the names FM's row of him gives its list. Without isgoalkeeper FM answers nothing at all: its list of one player's tweaks asks for it (StaticDataRequestHandler)
    names = p.names(seen, ('person', 'slot.Person'), ('isgoalkeeper', 'person.IsGoalkeeper'), ('teamselectionindex', 'slot.Index'), ('inpossession', 'const.True'))
    own = p.whole(names, TWEAK_LIST, _only((r for r in like.refs if _kind(like, r) == 'StreamedObjectList'), 'tweaks'), width=z['wide'] - 2 - z['men'], height=man_high(), flex_grow=0, background_color=(*WELL[:3], 1.0))
    d = _data(p.t, own); d['name'] = 'OlrManTweaks'; d['Binding']['m_direct']['Path']['m_path'] = 'data.TacticalTweakIndividualOptions'; d['RowTemplate']['m_AssetGUID'] = MAN_ROW
    for k, v in (('RowParamName', 'tweak'), ('FixedElementSize', z['row']), ('NumPreviewElements', 5)): d[k] = v; d[k + '_UxmlAttributeFlags'] = 1
    p.save(); return True


@patch(GAMEWORLD, 'Tweaks for one player: his place in the team, his name and how many he has')
def tweak_player(ctx):
    z = TWEAKS; t = _open(ctx, 'TacticalTweakPlayerRow'); b = Build(ctx, t); b.uid = UID + 2350; ink = Inline(ctx, t); high = z['man']; row, head = _only(t.named('player-row'), 'row'), _only(t.named('player-header'), 'head')
    ink.put(row, min_height=high, border_bottom_width=1.0, border_bottom_color=SEAM); ink.put(head, min_height=high - 1.0, height=high - 1.0, background_color=CLEAR, **_pad(0, 12, 0, 12))
    # his tweaks stand at the right (tweak_man), and he is the one picked: FM opened them under his name
    _cut(t, _only(t.named('player-tweak-list'), 'his tweaks')); _cut(t, _only(t.named('expand-chevron'), 'arrow'))
    src = Tree(ctx.objs['FeedbackSquadBlock']); on = _bare(t, src, _only(src.named('board-feedback-visible'), 'test'), row, b._id(), [], 'OlrPicked', 0); _same(t, None, on, 'slot.Index', 'expandedplayer')
    ink.put(on, position='absolute', left=0.0, right=0.0, top=0.0, bottom=0.0); fill = b.box(on, name='OlrPickedFill'); ink.put(fill, position='absolute', left=0.0, right=0.0, top=0.0, bottom=0.0, background_color=PICKED, border_left_width=3.0, border_left_color=HEADING); _set(t, on, pickingMode=1); _set(t, fill, pickingMode=1)
    old = _only((r for r in t.refs if (t.refs[r].get('data') or {}).get('m_TemplateAlias') == 'PlayerNameCell'), 'name'); line = _parent(t, old); at = t.children(line).index(old)
    name = b.text(line, 'person.Name', 'body-md', STRONG); _move(t, name, line, at); _cut(t, old); ink.put(name, font_size=14.0, white_space='nowrap', flex_shrink=0, **PLAIN)
    # his position on its colour, as in the squad bar (matchbars.squad_player), in place of the shirt
    from_ = Tree(ctx.objs['SquadOverviewPlayerBlock']); pill = _bare(t, from_, _only(from_.named('Background'), 'colour'), line, b._id(), [], 'OlrTweakPlace', 0); f = _fn(_data(t, pill)['BindFunction']); a = bytes(f['m_argumentBytes'])
    if RATINGS in _payload(a, ASSET_T): a = _swap_arg(a, ASSET_T, _payload(a, ASSET_T).replace(RATINGS, POSITIONS.encode()))
    f['m_argumentBytes'] = list(_swap_arg(_swap_arg(a, STR_T, b'\x01' + vs(b'ColourOnlyBG')), GP_T, b'\x01' + vs(b'tactic.PositionFromTeamSelectionIndex.Position')))
    ink.put(pill, width=54.0, height=19.0, flex_shrink=0, justify_content='center', align_items='center', **_edge(0.0), **_gap(0, 10), **_round(4.0), **_pad(0)); ink.put(pill, margin_left=0.0)
    place = _only(t.named('player-position'), 'position'); _move(t, place, pill); _swap(t, place, ['global-text-secondary'], [STRONG]); ink.put(place, font_size=12.0, **_gap(), **_pad(0))
    _cut(t, _only(t.named('kit-for-player'), 'shirt')); ink.put(_only(t.named('active-tweak-count'), 'count'), font_size=13.0, position='absolute', right=0.0)
    ink.save(); t.save(); return True


def rows_high(): return TWEAKS['name'] + max(len(those) for _, those in GROUPS) * TWEAKS['row'] + 14.0
def men_high(): return TWEAKS['name'] + 11 * TWEAKS['man'] + 4.0
def man_high(): return men_high() - TWEAKS['name'] - TWEAKS['says'] - 20.0


@patch(MATCH, 'Tweaks: the menu, in three groups with what the one under the mouse does beside them')
def tweaks(ctx):
    z = TWEAKS; t = _open(ctx, 'TacticalTweaksPanelContent'); b = Build(ctx, t); b.uid = UID + 2400; ink = Inline(ctx, t); wide = z['wide'] - 2; rows, men = rows_high(), men_high()
    _panel(t, ink, _only((r for r in t.with_class('tactical-tweaks-panel')), 'panel'), z['wide'], None); _tabs(t, b, ink, 'TWEAKS', z['head'])
    for n in ('TeamTabCount', 'IndividualTabCount'): ink.put(_only(t.named(n), n), width=18.0, height=18.0, max_width=18.0, max_height=18.0, font_size=12.0, margin_left=6.0, **_round(9.0))
    reset = _only(t.named('reset-dropdown'), 'reset'); ink.put(_only(t.named('ResetEnabled'), 'reset'), position='absolute', left=90.0, top=7.0, width=95.0, flex_grow=0, justify_content='center', align_items='flex-start')
    ink.put(_parent(t, reset), width=95.0, flex_grow=0, margin_left=None); ink.put(reset, height=27.0, min_width=0.0, width=95.0, flex_grow=0, justify_content='space-between', align_items='center', **_pad(0, 10)); ink.put(_only(t.named('reset-label'), 'reset'), font_size=14.0)
    team, old = _only(t.named('TeamTabContent'), 'team'), _only(t.named('TeamTweaksList'), 'tweaks'); guid = _data(t, old)['RowTemplate']['m_AssetGUID']; _cut(t, old); team = _room(t, b, ink, team, wide, rows)
    for g, (name, _) in enumerate(GROUPS):
        _band(b, ink, team, name, _left(g), 0.0, z['columns'][g] + 2.0, z['name'] - 3.0)
        if g: _line(b, ink, team, _left(g) - 1.0, 0.0, 1.0, rows)
    ink.put(_list(ctx, t, team, b._id(), 'data.TacticalTweakTeamOptions', (None, guid), 'OlrTweaks', 'tweak'), position='absolute', left=0.0, top=0.0, right=0.0, height=rows)
    # single players: who, then his
    alone, players = _only(t.named('IndividualTabContent'), 'individual'), _only(t.named('IndividualPlayersList'), 'players'); alone = _room(t, b, ink, alone, wide, men)
    ink.put(players, position='absolute', left=0.0, top=z['name'] - 3.0, width=z['men'] - 1.0, height=men - z['name'] + 3.0, flex_grow=0)
    _band(b, ink, alone, 'Players', 0.0, 0.0, z['men'], z['name'] - 3.0); _band(b, ink, alone, 'Tweaks for this player', z['men'], 0.0, wide - z['men'], z['name'] - 3.0); _line(b, ink, alone, z['men'] - 1.0, 0.0, 1.0, men)
    r = b.words(alone, 'Pick a player first.', SOFT); ink.put(r, font_size=13.0, position='absolute', left=z['men'] + 12.0, top=z['name'] + 6.0, **PLAIN)
    ink.put(_list(ctx, t, alone, b._id(), 'tactic.FirstTeamPlayerSlots', MAN_TWEAKS, 'OlrManOf', 'slot'), position='absolute', left=z['men'], top=z['name'], width=wide - z['men'], height=man_high())
    size = z['columns'][2] - 22.0
    for tab, path, left, top in ((team, 'data.TacticalTweakTeamOptions', _left(2) + 9.0, rows - z['says'] - 9.0), (alone, 'data.TacticalTweakIndividualOptions', z['men'] + (wide - z['men'] - size) / 2, men - z['says'] - 10.0)):
        pane = b.box(tab, name='OlrTweakPane'); ink.put(pane, position='absolute', left=left, width=size, top=top, height=z['says'], background_color=PANE, overflow='hidden', **_edge(1.0, LINE), **_round(6.0)); _set(t, pane, pickingMode=1)
        _hint(b, ink, pane, 'Point at a tweak to see what it does.')
        # one player's: those of outfield players and of goalkeepers, one over the other (most are in both and say the same)
        for n, asks in enumerate(({'isteamtweak': 'const.True'},) if path.endswith('TeamOptions') else ({'isgoalkeeper': 'const.False'}, {'isgoalkeeper': 'const.True'})):
            within = b.names(pane, name=f'OlrTweakNames{n}', **asks); ink.put(within, position='absolute', left=0.0, top=0.0, right=0.0, bottom=0.0); _set(t, within, pickingMode=1)
            ink.put(_list(ctx, t, within, b._id(), path, TWEAK_SAYS, 'OlrTweaksAgain', 'tweak'), position='absolute', left=0.0, top=0.0, right=0.0, bottom=0.0)
    ink.save(); t.save(); return True
