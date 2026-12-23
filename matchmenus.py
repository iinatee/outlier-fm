"""Shouts and Tweaks of a match, as drawn (Fm Skin/screens/matchday-overhaul/v1, drawing 10; Nathan, 23 Dec 2026 19:10: "Build all
as drawn"): what a shout or a tweak does shows in the menu itself as the mouse passes over it, in place of 21 info icons, and the
fifteen tweaks stand in three groups.

HOW. FM's own hover part (InteractionSetter, in every tweak's row) already writes the tweak under the mouse to `hoveredtweak`; a row
of shouts gets the same part, writing to `olrshout`. The pane beside the rows is FM's list of the same shouts or tweaks again, each
one's words there only while it is the one under the mouse (SIVisible builds what it holds only then). A tweak's place comes from
its number: FM's switch shows the side with that number, and the side stands where the tweak belongs.

Everything a click does is FM's. Sizes are a match's (matchbars.K).
"""
import copy

from engine import GAMEWORLD, GP_T, Tree, patch, vs
from matchbars import CLEAR, LINE, SEAM, UID, _edge, _gap, _pad, _round
from matchday import MATCH
from negotiation import _bare, _kind, _move, _parent
from overview import Build, _fn, _swap_arg
from pitch import Inline, _instance
from popup import Unexpected, _cut, _data, _only, _open, _set, _swap
from tactics import Parts

# FM's templates for telephones that hold ours, with the number FM's catalogue knows them by (as in tactics.py)
SHOUT_SAYS = ('TacticsInstructionsOutOfPossessionTile_Phone_4x4', '9b0e870dd411b6b4caa182d9eed9b74d')
TWEAK_SAYS = ('TacticsInstructionsInPossessionTile_Phone_4x4', '10eddc65262b39d4db26941e384c6a2c')
SHOUTS = dict(wide=916.0, list=373.0, row=64.0, rows=6, head=66.0, one=566.0, acts=236.0)      # one: how high the page for single players is; acts: what can be said to them, before it is drawn larger
TWEAKS = dict(wide=1516.0, row=60.0, head=66.0, name=50.0, says=244.0)
# the tweaks by FM's numbers (its TacticalTweak), in the order they are drawn
GROUPS = (('With the ball', (5, 1, 6, 7, 9, 10, 20)), ('Without the ball', (13, 12, 8, 11, 0)), ('Late in the match', (2, 3, 4)))
SOFT, STRONG = 'global-text-secondary', 'global-text-primary'
PANE = (0.129, 0.169, 0.220, 1.0)
PLAIN = dict(flex_grow=0, margin_left=0.0, margin_right=0.0, padding_left=0.0, padding_right=0.0)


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
@patch(GAMEWORLD, "Shouts: a row with its picture and name, no info icon")
def shout_row(ctx):
    t = _open(ctx, 'TacticalShoutListRow'); ink = Inline(ctx, t); hover = Tree(ctx.objs['TacticalTweakRowBody'])
    root = _only((r for r in t.refs if _kind(t, r) == 'BindingExpect'), 'row'); row = _only(t.named('shout-row'), 'row')
    _swap(t, root, ['tactical-shout-row']); ink.put(root, height=SHOUTS['row'], flex_shrink=0)
    t.add_class(row, 'olr-tw-row'); _hover(t, hover, row, 'olrshout', 'row.TouchlineShoutIndex', UID + 2001)
    _cut(t, _only(t.named('tooltip-spacer'), 'room for the icon')); _cut(t, _only(t.named('VisualElement'), 'info icon'))
    ink.put(_only(t.named('shout-button'), 'button'), padding_left=17.0, padding_right=12.0)
    ink.put(_only(t.named('shoutIconVisible'), 'picture'), width=40.0, height=40.0, **_round(6.0)); ink.put(_only(t.named('shoutIcon'), 'picture'), width=28.0, height=28.0)
    ink.put(_only(t.named('title'), 'name'), font_size=22.0, margin_left=8.0)
    ink.save(); t.save(); return True


@patch(GAMEWORLD, 'Shouts: a point for or against, larger')
def shout_point(ctx):
    t = _open(ctx, 'TacticalShoutConsiderationListRow'); ink = Inline(ctx, t)
    for r in t.refs:
        if _kind(t, r) == 'SIText': ink.put(r, font_size=20.0, white_space='normal', flex_shrink=1)
        elif any(c.endswith('_small') for c in (t.refs[r].get('data') or {}).get('m_Classes') or []): ink.put(r, width=22.0, height=22.0, flex_shrink=0)
    ink.save(); t.save(); return True


def _says(p, a, b, asks, given=None):
    """the frame of what one shout or tweak says: there only while a and b are the same. asks: names it takes from around it"""
    root = p.add(p.root, 'BindingExpect', '', 'TacticalShoutTooltip', p.find('TacticalShoutTooltip', 'BindingExpect')); own = _data(p.t, root)['Parameters']; one = own[0]
    if given: own[:] = copy.deepcopy(given)
    for n in asks: own.append({**copy.deepcopy(one), 'name': n, 'type': {'id': 0}, 'isOptional': 1})
    src = 'FeedbackSquadBlock'; seen = p.add(root, 'SIVisible', 'OlrUnderMouse', src, _only(p.tree(src).named('board-feedback-visible'), 'test')); _same(p.t, None, seen, a, b)
    p.style.put(seen, position='absolute', left=0.0, top=0.0); return root, seen


@patch(GAMEWORLD, 'Shouts: what the shout under the mouse is for')
def shout_says(ctx):
    p = Parts(ctx, SHOUT_SAYS[0], empty=True, start=UID + 20000); root, seen = _says(p, 'row.TouchlineShoutIndex', 'olrshout', ['olrshout']); z = SHOUTS
    box = p.box(seen, 'OlrShoutSays', width=z['wide'] - z['list'] - 5, height=z['row'] * z['rows'], background_color=PANE, **_pad(20, 24, 16, 24))
    p.text(box, 'row.Title', ['fm-universe-20px', STRONG], font_size=30.0, **PLAIN)
    p.text(box, 'row.Description', [SOFT], font_size=21.0, white_space='normal', margin_top=6.0, **PLAIN)
    p.box(box, 'OlrLine', height=1.5, background_color=SEAM, flex_shrink=0, margin_top=16.0, margin_bottom=14.0)
    src = 'TacticalShoutTooltip'
    points = p.add(box, 'StreamedObjectList', 'OlrPoints', src, p.find(src, 'StreamedObjectList'), ['flex-grow-class', 'non-alternating-list'])
    p.style.put(points, flex_grow=1); p.save(); return True


# ---------------------------------------------------------------- the menu
def _tabs(t, ink, head, wide):
    """the head of both menus: Team and Individual, the one on show underlined"""
    tabs = _only(t.named('TabButtons'), 'tabs')
    ink.put(tabs, height=head, border_bottom_width=1.5, border_bottom_color=SEAM, align_items='stretch', **_gap(), **_pad(0, 12, 0, 12))
    for n in ('TeamTab', 'IndividualTab'): ink.put(_only(t.named(n), n), height=head - 1.5, border_bottom_width=4.0, **_pad(0, 12), **_gap())
    for r in t.named('TabText'): ink.put(r, font_size=23.0)
    return tabs


def _panel(t, ink, box, wide, high):
    ink.put(box, width=wide, height=high, max_height=2000.0, background_color=PANE, overflow='hidden', **_edge(1.5, LINE), **_round(10.0))
    ink.put(_only(t.named('TabsContent'), 'content'), background_color=CLEAR, max_height=2000.0)


def _hint(b, ink, box, words):
    """what stands in the pane until the mouse has been on a row"""
    r = b.words(box, words, SOFT); ink.put(r, font_size=21.0, white_space='normal', position='absolute', left=24.0, right=24.0, top=22.0, **PLAIN); return r


def _grown(t, b, ink, holder, wide, high, by=1.434):
    """what FM laid out for its menus, drawn at a match's size: laid out in less room and drawn larger (.olr-match-grown)"""
    kids = t.children(holder); inner = b.box(holder, 'olr-match-grown', name='OlrGrown')
    for k in kids: _move(t, k, inner)
    ink.put(inner, position='absolute', left=0.0, top=0.0, width=wide / by, height=high / by); return inner


@patch(MATCH, 'Shouts: the menu, with what each shout is for beside them')
def shouts(ctx):
    z = SHOUTS; t = _open(ctx, 'TacticalShoutsPanelContent'); b = Build(ctx, t); b.uid = UID + 2100; ink = Inline(ctx, t); high = z['row'] * z['rows']
    box = _only((r for r in t.refs if _kind(t, r) == 'ComponentElement'), 'panel'); own = [x['data'] for x in t.R if 'BindingVariablesComponent/' in x['type']['class']]
    v = _only(own, 'names')['ValueVariables']; new = copy.deepcopy(v[0]); new['m_name'] = 'olrshout'; new['m_scopeValue']['m_serializedData'] = 'Int|-1|'; v.append(new)
    _panel(t, ink, box, z['wide'], None); _tabs(t, ink, z['head'], z['wide'])
    team, rows = _only(t.named('TeamTabContent'), 'team'), _only(t.named('TeamTweaksList'), 'shouts'); ink.put(team, flex_direction='row', align_items='stretch', height=high, flex_grow=0)
    _set(t, rows, FixedElementSize=z['row']); t.add_class(rows, 'non-alternating-list'); ink.put(rows, width=z['list'], flex_grow=0, flex_shrink=0)
    pane = b.box(team, name='OlrShoutPane'); ink.put(pane, flex_grow=1, border_left_width=1.5, border_left_color=SEAM)
    _hint(b, ink, pane, 'Point at a shout to see when it helps.')
    ink.put(_list(ctx, t, pane, b._id(), 'tactic.TouchlineShouts', SHOUT_SAYS, 'OlrShoutsAgain'), position='absolute', left=0.0, top=0.0, right=0.0, bottom=0.0)
    # single players: all eleven in view, what can be said to them beside them instead of under the list, which it left three rows
    one = _only(t.named('IndividualTabContent'), 'individual'); ink.put(one, height=z['one'], flex_grow=0, **_pad(0)); _grown(t, b, ink, one, z['wide'] - 3, z['one'])
    table, acts = _only(t.named('InMatchTable'), 'players'), _only(t.named('ShoutActionsAvailable'), 'what can be said'); both = _parent(t, table)
    line = b.box(both, 'row-direction-normal', name='OlrShoutPlayers'); ink.put(line, flex_grow=1, flex_basis=0.0, align_items='stretch', min_height=0.0)
    _move(t, table, line); ink.put(table, flex_basis=0.0, min_width=0.0)
    side = b.box(line, name='OlrShoutActs'); ink.put(side, width=z['acts'], flex_shrink=0, border_left_width=1.0, border_left_color=SEAM)
    r = b.words(side, 'Pick one or more players, then what to say to them.', SOFT); ink.put(r, font_size=14.5, white_space='normal', position='absolute', left=14.0, right=14.0, top=12.0, **PLAIN)
    _move(t, acts, side); ink.put(acts, flex_grow=1); ink.put(_only(t.named('HasSelectedPlayers'), 'players picked'), flex_grow=1)
    ink.put(_only(t.named('SpeakToRemapper'), 'names'), flex_grow=1, background_color=PANE, **_gap(), **_pad(6, 6))
    ink.save(); t.save(); return True


# ---------------------------------------------------------------- Tweaks
@patch(GAMEWORLD, "Tweaks: a row at a match's size, no info icon")
def tweak_row(ctx):
    t = _open(ctx, 'TacticalTweakRowBody'); ink = Inline(ctx, t); row = _only(t.named('tweak-row'), 'row')
    # FM's tint behind each row goes (class tactical-tweak-row); what is on, waiting or under the mouse is told by classes beside it
    _swap(t, row, ['tactical-tweak-row'], ['olr-tw-row']); ink.put(row, min_height=44.0, flex_direction='column', align_self='stretch', justify_content='center', **_pad(0, 14))
    _cut(t, _only(t.named('tooltip'), 'info icon')); badge = _only(t.named('tweak-icon-badge'), 'picture')
    ink.put(badge, width=40.0, height=40.0, margin_right=12.0, **_round(6.0)); ink.put(t.children(badge)[0], width=26.0, height=26.0); ink.put(_only(t.named('tweak-title'), 'name'), font_size=22.0)
    ink.put(_only(t.named('state-indicator'), 'edge'), width=5.0)
    for n in ('instruct-pill', 'stop-pill', 'instructing-pill', 'stopping-pill'):
        ink.put(_only(t.named(n), n), height=34.0, flex_shrink=0, margin_left=8.0, **_pad(0, 13), **_round(17.0)); ink.put(_only(t.named(n + '-label'), n), font_size=17.0)
    for n in ('cancel-apply-icon', 'cancel-remove-icon'): ink.put(_only(t.named(n), n), width=34.0, height=34.0, margin_left=6.0)
    for r in t.named('cancel-icon'): ink.put(r, width=22.0, height=22.0)
    ink.save(); t.save(); return True


@patch(GAMEWORLD, 'Tweaks: each at its place in one of three groups')
def tweak_place(ctx):
    z = TWEAKS; t = _open(ctx, 'TacticalTweakDropdownRow'); b = Build(ctx, t); b.uid = UID + 2300; ink = Inline(ctx, t)
    row = _only((r for r in t.refs if (t.refs[r].get('data') or {}).get('m_TemplateAlias') == 'TacticalTweakRowBody'), 'row'); box = _parent(t, row); guid = _guid(t, 'TacticalTweakRowBody')
    src = Tree(ctx.objs['TacticalTweakInstructionRow']); like = _only((r for r in src.refs if _kind(src, r) == 'BindableSwitchElement'), 'switch')
    plain = next(r for r in src.refs if _kind(src, r) == 'VisualElement')      # this template has none of its own to copy
    switch = _bare(t, src, like, box, b._id(), [], 'OlrTweakPlace'); _data(t, switch)['Binding']['m_direct']['Path']['m_path'] = 'tweak.UniqueId'
    place = {n: (g, k) for g, (_, those) in enumerate(GROUPS) for k, n in enumerate(those)}; wide = (z['wide'] - 3) / 3
    for n in range(max(place) + 1):
        side = _bare(t, src, plain, switch, b._id(), [], f'OlrTweak{n}')
        if n not in place: continue
        g, k = place[n]; ink.put(side, position='absolute', left=float(round(g * wide)), top=z['name'] + k * z['row'], width=round(wide) - 1.5, height=z['row'])
        ink.put(_instance(t, side, row, 'TacticalTweakRowBody', guid, b._id()), flex_grow=1)
    _cut(t, row); ink.save(); t.save(); return True


@patch(GAMEWORLD, 'Tweaks: an instruction it changes, larger')
def tweak_change(ctx):
    t = _open(ctx, 'TacticalTweakInstructionRow'); ink = Inline(ctx, t); root = _only((r for r in t.refs if _kind(t, r) == 'BindingExpect'), 'row')
    ink.put(root, min_width=310.0, height=27.0, margin_right=20.0, flex_shrink=0, flex_grow=0)
    ink.put(_only(t.named('instruction-text'), 'name'), font_size=18.0, margin_right=8.0); ink.put(_only(t.named('instruction-option-text'), 'choice'), font_size=18.0)
    ink.save(); t.save(); return True


@patch(GAMEWORLD, "Tweaks: the assistant's word on it, larger")
def tweak_advice(ctx):
    t = _open(ctx, 'TacticalTweakAssistantAdviceRow'); ink = Inline(ctx, t)
    ink.put(_only(t.named('advice-text'), 'words'), font_size=18.0, white_space='normal', flex_shrink=1); ink.put(_only(t.named('is-positive-icon-setter'), 'mark'), width=20.0, height=20.0, flex_shrink=0)
    ink.put(_only(t.named('is-positive-text-setter'), 'words'), flex_shrink=1, flex_grow=1); ink.save(); t.save(); return True


@patch(GAMEWORLD, 'Tweaks: what the tweak under the mouse changes')
def tweak_says(ctx):
    z = TWEAKS; p = Parts(ctx, TWEAK_SAYS[0], empty=True, start=UID + 60000); src = 'TacticalTweakTooltip'; s = p.tree(src)
    given = _only([x['data'] for x in p.tree('TacticalTweakDropdownRow').R if 'BindingExpectComponent/' in x['type']['class']], 'names')['Parameters']
    root, seen = _says(p, 'tweak.UniqueId', 'hoveredtweak', ['isteamtweak', 'teamselectionindex'], given)
    names = p.names(seen, ('team', 'tactic.Team'), ('id', 'tweak.UniqueId'))
    box = p.box(names, 'OlrTweakSays', width=z['wide'] - 3, height=z['says'] - 1.5, background_color=PANE, flex_direction='row', align_items='stretch', **_pad(16, 24, 12, 24))
    what, advice, does = (p.box(box, n, width=w, flex_shrink=0, margin_right=0.0 if n == 'OlrDoes' else 24.0) for n, w in (('OlrWhat', 400.0), ('OlrAdvice', 330.0), ('OlrDoes', 680.0)))
    p.text(what, 'tweak.Name', ['fm-universe-20px', STRONG], font_size=30.0, **PLAIN); p.text(what, 'tweak.Description', [SOFT], font_size=19.0, white_space='normal', margin_top=4.0, **PLAIN)
    for n in ('has-conflicts', 'is-redutant', 'is-player-redutant'):
        why = p.whole(what, src, _only(s.named(n), n), margin_top=8.0)
        for r in [k for k in _under(p.t, why) if p.t.refs[k]['data'].get('m_TemplateAlias')]: _cut(p.t, r)
        for r in _texts_of(p.t, why): p.style.put(r, font_size=18.0, white_space='normal', flex_shrink=1)
    said = p.whole(advice, src, _only(s.named('assistant-feedback-text'), 'heading')); p.style.put(said, font_size=19.0, margin_bottom=6.0, **PLAIN)
    p.add(advice, 'StreamedObjectList', 'OlrAdviceList', src, _only((r for r in s.refs if _kind(s, r) == 'StreamedObjectList' and 'Feedbacks' in str(_data(s, r)['Binding'])), 'advice'), ['non-alternating-list'], dict(flex_grow=1))
    changes = p.whole(does, src, _only(s.named('instruction-text'), 'heading')); _swap(p.t, changes, ['thematic-sm'], ['body-sm-strong']); p.style.put(changes, font_size=19.0, margin_bottom=6.0, **PLAIN)
    old = _only((r for r in s.refs if _kind(s, r) == 'StreamedObjectList' and 'InstructionOverrides' in str(_data(s, r)['Binding'])), 'changes')
    p.uid += 7; rows = _list(ctx, p.t, does, p.uid, 'tweak.TacticTweakTweakInstructionOverrides', (None, _data(s, old)['RowTemplate']['m_AssetGUID']), 'OlrChanges'); p.style.put(rows, flex_grow=1)
    p.save(); return True


@patch(GAMEWORLD, "Tweaks for one player: rows at a match's size")
def tweak_player(ctx):
    t = _open(ctx, 'TacticalTweakPlayerRow'); ink = Inline(ctx, t)
    ink.put(_only(t.named('player-row'), 'row'), min_height=42.0); ink.put(_only(t.named('player-header'), 'head'), min_height=42.0, **_pad(3, 16))
    ink.put(_only(t.named('shirt-badge'), 'shirt'), width=34.0, height=34.0, margin_right=12.0); ink.put(_only(t.named('shirt-number'), 'number'), font_size=18.0)
    b = Build(ctx, t); b.uid = UID + 2350; old = _only((r for r in t.refs if (t.refs[r].get('data') or {}).get('m_TemplateAlias') == 'PlayerNameCell'), 'name'); at = t.children(_parent(t, old)).index(old)
    name = b.text(_parent(t, old), 'person.Name', 'body-md', STRONG); _move(t, name, _parent(t, old), at); _cut(t, old); ink.put(name, font_size=20.0, white_space='nowrap', flex_shrink=0, **PLAIN)
    ink.put(_only(t.named('player-position'), 'position'), font_size=18.0, margin_left=10.0); ink.put(_only(t.named('active-tweak-count'), 'count'), font_size=18.0); ink.put(_only(t.named('expand-chevron'), 'arrow'), width=20.0, height=20.0)
    _set(t, _only(t.named('PlayerTweaksList'), 'tweaks'), FixedElementSize=48.0); ink.save(); t.save(); return True


@patch(MATCH, 'Tweaks: the menu, in three groups with what each one changes below')
def tweaks(ctx):
    z = TWEAKS; t = _open(ctx, 'TacticalTweaksPanelContent'); b = Build(ctx, t); b.uid = UID + 2400; ink = Inline(ctx, t)
    most = max(len(those) for _, those in GROUPS); rows = z['name'] + most * z['row'] + 12; high = z['head'] + rows + z['says'] + 3; wide = z['wide'] - 3
    _panel(t, ink, _only((r for r in t.with_class('tactical-tweaks-panel')), 'panel'), z['wide'], high); _tabs(t, ink, z['head'], z['wide'])
    for n in ('TeamTabCount', 'IndividualTabCount'): ink.put(_only(t.named(n), n), width=26.0, height=26.0, max_width=26.0, max_height=26.0, font_size=17.0, margin_left=8.0, **_round(13.0))
    reset = _only(t.named('reset-dropdown'), 'reset'); ink.put(_only(t.named('ResetEnabled'), 'reset'), justify_content='center', align_items='flex-end'); ink.put(_parent(t, reset), width=150.0, flex_grow=0, margin_left=None); ink.put(reset, height=42.0, min_width=0.0, width=150.0, flex_grow=0, justify_content='space-between', align_items='center', **_pad(0, 14))
    ink.put(_only(t.named('reset-label'), 'reset'), font_size=20.0)
    team, old = _only(t.named('TeamTabContent'), 'team'), _only(t.named('TeamTweaksList'), 'tweaks'); guid = _data(t, old)['RowTemplate']['m_AssetGUID']; _cut(t, old)
    for g, (name, _) in enumerate(GROUPS):
        head = b.words(team, name, 'fm-universe-20px', SOFT); ink.put(head, position='absolute', left=round(g * wide / 3) + 16.0, top=12.0, font_size=23.0, **PLAIN)
        if g: ink.put(b.box(team, name='OlrLine'), position='absolute', left=round(g * wide / 3) - 1.5, top=0.0, width=1.5, height=rows, background_color=SEAM)
    ink.put(_list(ctx, t, team, b._id(), 'data.TacticalTweakTeamOptions', (None, guid), 'OlrTweaks', 'tweak'), position='absolute', left=0.0, top=0.0, right=0.0, height=rows)
    alone, players = _only(t.named('IndividualTabContent'), 'individual'), _only(t.named('IndividualPlayersList'), 'players')
    ink.put(players, position='absolute', left=0.0, top=0.0, right=0.0, height=rows, flex_grow=0)
    for tab, path in ((team, 'data.TacticalTweakTeamOptions'), (alone, 'data.TacticalTweakIndividualOptions')):
        pane = b.box(tab, name='OlrTweakPane'); ink.put(pane, position='absolute', left=0.0, right=0.0, top=rows, height=z['says'], border_top_width=1.5, border_top_color=SEAM)
        _hint(b, ink, pane, 'Point at a tweak to see what it changes.'); within = b.names(pane, name='OlrTeamTweak', isteamtweak='const.True') if tab == team else pane
        if within != pane: ink.put(within, position='absolute', left=0.0, top=0.0, right=0.0, bottom=0.0)
        ink.put(_list(ctx, t, within, b._id(), path, TWEAK_SAYS, 'OlrTweaksAgain', 'tweak'), position='absolute', left=0.0, top=0.0, right=0.0, bottom=0.0)
    ink.save(); t.save(); return True
