"""Picking a player for a position: FM's pop-up on Tactics as one page (Nathan, 25 Dec 2026 15:50, on 0.32: "player selection screen needs
work"; drawing player-v3, 16:24 "It should use the cleaner outlier graphs but yes that's better").

The position and the two buttons are in the card's own bar. At the left the players, with everything about each in one row, ending in
"Pick". At the right the one selected: how well the role suits him, his figures for that role among the players of the position (a pizza of
the plugin's, PickData.cs), and what may keep him out.

Nathan on it in 0.34 (20:13): "Get rid of the assistant manager pop up that shifts the menu. Graphs need to load quicker between players. Add
data score to the columns. Highlight when a player is picked in another position, coloured per position. The bits of info on the right need
to be framed properly and shouldn't move." So everything at the right has a frame and a height of its own, whoever is selected.

FM selects a player with a click on his row and puts him in the team with "Confirm", a button in its panel of advice beside the card. That
stays the only thing that changes the tactic: the plugin presses it for "Pick" and hides the panel. Without the plugin the panel is there,
as in FM, "Pick" selects, and the blue button isn't shown.

FM's templates can't be added to. The cell with the name stands in the one that had a thumb for the player the staff recommend, which no
other table uses, the data score in one no view of FM's has."""
import copy

from engine import GAMEWORLD, TABLE_FACTORIES, TABLE_VIEWS
from negotiation import _kind, _move
from popup import Unexpected, _data, _only
from tactics import BIG, CARD_NO_GRID, CLOSE, EVEN, HEAD_HIGH, HEAD_UP, TYPES, WHO, Parts, ignored, inset, outset, unpicked, wide
from tacticsetup import PLAIN, panel

CARD, TABLE, PICK_CELL, NAME_CELL, SCORE_CELL = 'PlayerSelectionCard', 'TacticsPlayerSelectionTableBlock', 'PlayerPickedPositionCellPlayerSelectionTable', 'PlayerRecommendedCell', 'LastMatchMinutesCell'
FACTORY, NAME_ROW, SCORE_ROW, PICK_ROW = 'TacticTeamSelectionTableFactory', 'olr-pick-name', 'olr-pick-score', 'picked-position-player-selection-table'
TABLE_GUID, NAME_GUID, SCORE_GUID = '8abe13bb62040d64a8672bf14a96431c', 'a16433f6909c1884287a5b58d5880c1a', '5fc9f40b75f2b224388d007d1cfec479'
WHOSE = WHO[0]                                    # where tactics.py keeps FM's face, hover icon, stars and "nobody, or him": it takes FM's own block of them apart
FLAGS = ('PlayerStatusFlagsForTeamWidget', '83feedbbc1c3be044896813ca9af7a93')

LIST, ABOUT, GAP, PAD = 932.0, 404.0, 12.0, 16.0                 # the players; the one selected; between them; the card's margin
PAGE = LIST + GAP + ABOUT + 2 * PAD
BODY, FOOT = 612.0, 16.0                                         # both boxes; the room under them
HIGH = HEAD_HIGH - HEAD_UP + 6.0 + BODY + FOOT
ROW = 44.0                                                       # a player in the list
TOP, ROLE, GRAPH, FACT = 58.0, 60.0, 254.0, 40.0                 # the name's band; the role; the figures; a line about him
LABEL, ICON, SPACE = 96.0, 30.0, 8.0                             # the words before a line, its picture, and between two frames
FACE = ['fm-universe-small-16px-no-wrap', 'olr-su-word']
WORD, SOFT = ['body-md', 'global-text-primary'], ['body-md', 'global-text-secondary']
SELECTION, TACTIC, POSITION = 1380673909, 2003981122, TYPES['position']

# FM's columns: (id, width, share of the room that is left, FM's own words for the heading or 0)
COLUMNS = ((PICK_ROW, 74.0, 0.0, 0), (NAME_ROW, 212.0, 0.0, 0), ('role-ability-player-selection-card', 92.0, 0.0, 0), ('positions', 186.0, 0.0, 0), (SCORE_ROW, 74.0, 0.0, 0), ('condition', 64.0, 0.0, 44161),
           ('sharpness', 68.0, 0.0, 44166), ('apps', 40.0, 0.0, 0), ('overall-goals', 42.0, 0.0, 0), ('average-rating', 70.0, 0.0, 0))
WIDE = {c[0]: c[1] for c in COLUMNS}
IN_MATCH = {'role-ability-player-selection-card': 'role-ability-player-selection-card-match', 'condition': 'condition-in-match', 'sharpness': 'sharpness-in-match'}
VIEWS = {'PlayerSelectionTableView': {}, 'PlayerSelectionTableMatchView': IN_MATCH}


# ---------------------------------------------------------------- the card
def scope(p, parent):
    """the player selected, as FM's tiles about him had him, and the role he is picked for"""
    named = p.names(parent, ('player', 'person', TYPES['person']), ('binding', 'person', TYPES['person']), ('position', 'Tactic.PositionOrBestFit', POSITION),
                    ('rolemask', 'position.PositionRole'), ('role', 'position.PositionRole'), ('positionmask', 'position.Position'), name='OlrPickWho')
    p.style.put(named, **EVEN)
    src = 'PlayerSuitabilityBlock_4x4'; data = next(v for r in p.tree(src).R for v in (r.get('data') or {}).get('ValueVariables') or [] if v['m_name'] == 'roledata')
    role = p.setter(named, 'OlrPickRole'); _data(p.t, role)['ValueVariables'] = [copy.deepcopy(data)]; p.style.put(role, **EVEN); return role


def framed(p, parent, name, high, **style):
    """a part of the right side: a frame, and a height that no player changes"""
    return p.box(parent, name, ['olr-su-panel'], **{**dict(height=high, flex_shrink=0, margin_top=SPACE, overflow='hidden', padding_left=12.0, padding_right=12.0), **{'border_%s_width' % e: 1.0 for e in ('top', 'right', 'bottom', 'left')},
                 **{'border_%s_radius' % c: 6.0 for c in ('top_left', 'top_right', 'bottom_left', 'bottom_right')}, **style})


def fact(p, parent, words_, first=False):
    """one line about him: what it is about, the room for a picture, and the words, each at the same place in every line"""
    row = p.box(parent, 'OlrFact', ['row-direction-normal', 'olr-su-panel'], height=FACT, align_items='center', flex_shrink=0, overflow='hidden', border_top_width=0.0 if first else 1.0)
    p.words(row, words_, FACE, width=LABEL, flex_shrink=0, font_size=14.0, **PLAIN)
    picture = p.box(row, 'OlrFactPicture', ['row-direction-normal'], width=ICON, flex_shrink=0, align_items='center')
    return picture, p.box(row, 'OlrFactIs', justify_content='center', align_items='flex-start', **EVEN)


def said(p, rid, size='body-md'):
    """FM's texts in a line of ours: its colours stay, its sizes and its dots go"""
    sizes = {'tifo-h', 'tifo-p', 'heading-md', 'body-md', 'content-ellipsis', 'content-no-wrap', 'center'}
    if _kind(p.t, rid) == 'SIText': p.t.refs[rid]['data']['m_Classes'] = [size, *[c for c in p.t.refs[rid]['data']['m_Classes'] if c not in sizes]]; p.style.put(rid, white_space='normal', margin_left=0.0, margin_right=0.0)
    return rid


def fitness(p, parent):
    src = 'PlayerFitnessTile_4x2'; s = p.tree(src); at, is_ = fact(p, parent, 'Fitness')
    icon = p.whole(at, src, _only(s.named('scaling-icons-condition-medium'), 'condition'), flex_shrink=0)
    row = next(r for r in s.refs if icon and _kind(s, r) == 'VisualElement' and _only(s.named('scaling-icons-condition-medium'), 'condition') in s.children(r))
    fit, hurt = s.children(row)[1:]
    for r in (fit, hurt):
        new = p.whole(is_, src, r, flex_shrink=1); texts = [k for k in _under(p, new) if _kind(p.t, k) == 'SIText']
        if len(texts) != 2: raise Unexpected('%d texts about the fitness' % len(texts))
        said(p, texts[0]); said(p, texts[1], 'body-sm')


def _under(p, rid):
    out = []
    for k in p.t.children(rid): out += [k, *_under(p, k)]
    return out


def discipline(p, parent):
    src = 'PlayerReportBansAndDisciplineTile_2x2'; s = p.tree(src); has = _only(s.named('HasTeam'), 'team')
    _, is_ = fact(p, parent, 'Discipline'); new = p.whole(is_, src, s.children(has)[0], flex_shrink=1)
    for r in _under(p, new):
        d = p.t.refs[r]['data']; name = (_data(p.t, r) or {}).get('name') if p.t.sd(p.t.refs[r]) else ''
        if name in ('YellowCards', 'RedCards'): d['m_Classes'] = ['row-direction-normal']; p.style.put(r, align_items='center', margin_left=-ICON)      # its card is in the same part as its words
        elif name.startswith('game-concepts'): d['m_Classes'] = [c for c in d['m_Classes'] if not c.startswith('margin')]; p.style.put(r, width=22.0, margin_right=ICON - 22.0, flex_shrink=0)
        said(p, r)


def feet(p, parent):
    src = 'FootednessTile_2x1'; s = p.tree(src); at, is_ = fact(p, parent, 'Footedness')
    for name in ('special-footedness-left-foot', 'special-footedness-right-foot'):
        pic = p.whole(at, src, _only([r for r in s.children(_only(s.named(name), name)) if _kind(s, r) == 'SIImage'], 'foot'), width=12.0, height=24.0, flex_shrink=0, margin_right=2.0)
        _data(p.t, pic)['ScaleMode'] = 2; _data(p.t, pic)['ScaleMode_UxmlAttributeFlags'] = 1
    p.text(is_, 'player.Footedness.PreferredFootString', WORD, **PLAIN)


def advice(p, parent):
    src = 'PlayerInstructions_2x2'; s = p.tree(src); _, is_ = fact(p, parent, 'Instructions')
    said(p, p.whole(is_, src, _only(s.named('SuggestedChangesString'), 'suggested changes'))); p.t.refs[p.t.children(is_)[0]]['data']['m_Classes'] += ['global-text-primary']


def suits(p, parent):
    """how well the role suits him, in FM's words"""
    src = 'PlayerSuitabilityBlock_4x4'; _, is_ = fact(p, parent, 'Role fit', first=True)
    named = p.names(is_, ('starrating', 'tactic.PlayerContextRoleAbility'), name='OlrPickFit'); fit = p.whole(named, src, _only(p.tree(src).named('text-0'), 'how well it suits him'), **PLAIN)
    p.t.refs[fit]['data']['m_Classes'] = list(WORD)


def about(p, parent):
    """the player selected"""
    inside = scope(p, parent); s = p.tree(WHOSE)
    top = p.box(inside, 'OlrPickName', ['olr-su-bar', 'row-direction-normal'], min_height=TOP, flex_shrink=0, align_items='center', border_bottom_width=1.0, padding_left=12.0, padding_right=12.0, padding_top=4.0, padding_bottom=4.0)      # a long name takes two lines, the figures give way
    p.whole(top, WHOSE, _only(s.named('thumbnails-alt-person-picture'), 'face'), flex_shrink=0, margin_right=10.0)
    who = p.box(top, 'OlrPickNamed', justify_content='center', **EVEN)
    p.text(who, 'person.name', BIG, white_space='normal', margin_left=0.0, margin_right=0.0)
    p.text(who, 'person.PositionCombinedString', ['body-sm', 'global-text-secondary'], **PLAIN)
    page = p.box(inside, 'OlrPickPage', padding_left=10.0, padding_right=10.0, **EVEN)

    # the role, how well it suits him, and what it asks for
    src, tile = 'PlayerSuitabilityBlock_4x4', 'PlayerInstructionRoleTile_4x4'; q, r_ = p.tree(src), p.tree(tile)
    frame = framed(p, page, 'OlrPickRoleBox', ROLE, justify_content='center'); first = p.box(frame, 'OlrPickRoleRow', ['row-direction-normal'], align_items='center', flex_shrink=0, height=26.0)
    role = p.whole(first, src, _only(q.named('role-text'), 'role'), **PLAIN, flex_grow=1, flex_shrink=1, flex_basis=0.0, margin_bottom=0.0, align_self='center')
    p.t.refs[role]['data']['m_Classes'] = list(FACE)
    stars = p.whole(first, WHOSE, next(r for r in s.refs if (s.refs[r].get('data') or {}).get('m_TemplateAlias') == 'stats-star-ratings'), flex_shrink=0)
    rated = p.names(first, ('starrating', 'tactic.PlayerContextRoleAbility'), name='OlrPickStars'); p.style.put(rated, flex_shrink=0); _move(p.t, stars, rated)
    tags = p.whole(p.box(frame, 'OlrPickTags', ['row-direction-normal'], height=24.0, align_items='center', flex_shrink=0, overflow='hidden'), tile, _only(r_.named('RoleLabelsList'), 'what it asks for'), flex_shrink=1); p.t.refs[tags]['data']['m_Classes'] = ['row-direction-normal']

    # the plugin's figures; until it has them, or with too few minutes, the attributes the role asks for (FM's chart, the plugin draws it as a pizza)
    hold = framed(p, page, 'OlrPickData', GRAPH, flex_shrink=1, min_height=200.0, padding_top=6.0)      # what a name of two lines needs comes from here
    keys = p.names(hold, ('keyattributes', 'tactic.KeyAttributesForRole'), name='OlrPickKeys'); p.style.put(keys, **EVEN)
    p.words(keys, 'KEY ATTRIBUTES', FACE, flex_shrink=0, font_size=14.0, **PLAIN)
    chart = p.whole(keys, src, next(r for r in q.refs if _kind(q, r) == 'FMSpiderChart'), margin_top=12.0, margin_bottom=2.0, **EVEN); p.t.refs[chart]['data']['m_Classes'] = ['fmspiderchartlarge']
    facts = framed(p, page, 'OlrPickFacts', 5 * FACT + 2.0)
    for one in (suits, fitness, discipline, feet, advice): one(p, facts)


@wide('Picking a player: the card')
def card(ctx):
    p = Parts(ctx, CARD, start=1791060000); t = p.t
    root = _only([r for r in t.refs if _kind(t, r) == 'BindingRoot'], 'root'); inner = _only(t.children(root), 'names')
    old = _only([r for r in t.children(inner) if t.refs[r]['data'].get('m_TemplateAlias') == 'BaseCardTemplate'], "FM's tiles"); p.empty(inner, [old])
    t.tt['m_Usings'] = [u for u in t.tt['m_Usings'] if u['alias'] != 'BaseCardTemplate']
    _data(t, root)['ValueProperties'].append({'m_name': 'isfullscreencard', 'm_scopeValue': {'m_serializedData': 'Bool|0|'}})
    new = p.instance(inner, CARD_NO_GRID, 'OlrPickCard', ['base-template-grow']); _move(t, new, inner, 0)
    page = p.box(new, 'OlrPickBody', width=PAGE, height=HIGH, flex_grow=0, flex_shrink=0)

    # the position, and the two ways out
    head = unpicked(p, p.box(page, 'OlrPickHead', ['row-direction-normal'], align_items='center', height=HEAD_HIGH, margin_top=-HEAD_UP, margin_left=PAD, margin_right=PAD, flex_shrink=0))
    s = p.tree(TABLE); where = next(r for r in s.refs if _kind(s, r) == 'BindableSwitchElement' and any(_kind(s, k) == 'FMPitchPositionIcon' for k in _of(s, r)))
    place = p.whole(head, TABLE, where, flex_shrink=0, flex_grow=0, margin_right=16.0)
    p.t.refs[place]['data']['m_Classes'] = []
    for r in _under(p, place):
        if _kind(t, r) == 'SIText': t.refs[r]['data']['m_Classes'] = list(BIG); p.style.put(r, **{**PLAIN, 'margin_left': 10.0 if _data(t, r)['DebugDisplay'].startswith('Att') else 0.0})
        elif _kind(t, r) == 'VisualElement': t.refs[r]['data']['m_Classes'] = ['row-direction-normal']; p.style.put(r, align_items='center')
    unpicked(p, p.box(head, 'OlrRest', flex_grow=1))
    size = dict(height=30.0, flex_shrink=0, flex_direction='row', align_items='center', justify_content='center', **outset(margin_left=10.0), **inset(0.0, 16.0))
    word = ['body-md', 'global-text-primary', 'sitext-hover-cursor']
    for name, message, look, more in (('OlrPickCancel', CLOSE, [], {}), ('OlrPickMain', b'', ['olr-yes'], dict(visibility='hidden'))):
        b = p.button(head, name, message, ['buttons-controls-pc-default--active-true', *look], **{**size, **more})
        p.words(b, 'Cancel' if message else 'Pick', word, **PLAIN)
        if not message: p.text(b, 'person.name', word, name='OlrPickMainName', **{**PLAIN, 'margin_left': 4.0})

    body = p.box(page, 'OlrPickBoxes', ['row-direction-normal'], height=BODY, margin_left=PAD, margin_right=PAD, margin_top=6.0, flex_shrink=0, align_items='stretch')
    left = panel(p, body, 'OlrPickList', width=LIST, flex_shrink=0, margin_right=GAP)
    p.instance(left, (TABLE, TABLE_GUID), 'OlrPickTable', **EVEN)
    right = panel(p, body, 'OlrPickAbout', width=ABOUT, flex_shrink=0)
    two = p.add(right, 'BindableSwitchElement', 'OlrPickSwitch', WHOSE, _only(p.tree(WHOSE).named('OlrWhoSwitch'), 'switch'), (), dict(EVEN))      # by whether there is a `person`
    none = p.box(two, 'OlrPickNobody', align_items='center', justify_content='center', **EVEN); p.words(none, 'No player selected', SOFT, **PLAIN)
    about(p, p.box(two, 'OlrPickSomebody', **EVEN))

    p.box(head, 'OlrPickSaid', ['row-direction-normal'], align_items='center', flex_shrink=0); _move(t, _only(t.named('OlrPickSaid'), 'more'), head, t.children(head).index(_only(t.named('OlrPickCancel'), 'cancel')))      # anything more FM's assistant offers
    p.save(); return 'one page: the players, the one selected, two buttons'


def _of(t, rid):
    out = []
    for k in t.children(rid): out += [k, *_of(t, k)]
    return out


# ---------------------------------------------------------------- the list
@wide('Picking a player: the list')
def table(ctx):
    p = Parts(ctx, TABLE, start=1791064000); t = p.t
    outer = _only([r for r in t.refs if _kind(t, r) == 'BindingExpect'], 'what it asks for'); t.refs[outer]['data']['m_Classes'] = ['flex-grow-class']
    top = t.children(outer)[0]; kids = t.children(top)
    if [_kind(t, k) for k in kids] != ['BindableSwitchElement', 'SIVisible']: raise Unexpected('another heading over the list')
    p.empty(top, [kids[0]])                                       # the position is in the card's bar
    t.refs[top]['data']['m_Classes'] = ['olr-su-bar', 'row-direction-normal']
    p.style.put(top, height=38.0, flex_shrink=0, align_items='center', border_bottom_width=1.0, justify_content='space-between', **outset(), **inset(0.0, 12.0))
    title = p.words(top, 'PLAYERS', FACE, **PLAIN); _move(t, title, top, 0)
    frame = _only(t.named('Frame'), 'filter'); t.refs[frame]['data']['m_Classes'] = []
    for r in t.refs:
        if _kind(t, r) == 'StreamedTable':
            d = _data(t, r); d['SelectionCellID'] = PICK_ROW; d['SelectionCellID_UxmlAttributeFlags'] = 1
            # FM puts a column for selecting before the others, one of round buttons where none is named (0.34). Where he is picked is that column here
            # (Nathan 26 Dec 2026 on 0.37: "move the pkd column to be the first"): from the factory, not in the view. Exactly one row stays selected (SelectionMode 2), so a second press on him can't take it away
    p.save(); return 'heading, no round buttons'


@wide('Picking a player: "Pick" at the start of a row')
def pick(ctx):
    """a click goes on to the row, which is FM's way to select a player; FM's own button here opened this same pop-up for the place he plays in"""
    p = Parts(ctx, PICK_CELL, start=1791066000); t = p.t; src = 'PlayerPickedPositionCell'; s = p.tree(src)
    outer = _only([r for r in t.refs if _kind(t, r) == 'BindingExpect'], 'what it asks for'); p.empty(outer); t.tt['m_Usings'] = []
    named = p.names(outer, ('teamselectionindex', 'binding.Index'), ('index', 'binding.PlayerIndex'), ('person', 'binding.Player', TYPES['person']), name='OlrPickRow')
    p.style.put(named, height=ROW, justify_content='center', padding_left=6.0, padding_right=6.0)
    box = p.box(named, 'OlrPickThis', ['buttons-controls-pc-default--active-true'], height=26.0, justify_content='center', align_items='center', **{'border_%s_width' % e: 1.0 for e in ('top', 'right', 'bottom', 'left')},
                **{'border_%s_radius' % c: 4.0 for c in ('top_left', 'top_right', 'bottom_left', 'bottom_right')})
    words_ = next(r for r in s.refs if _kind(s, r) == 'BindableSwitchElement' and any(p.t is not s and _data(s, k).get('name') == 'StartingXI' for k in s.children(r) if s.sd(s.refs[k])))
    new = p.whole(box, src, words_, flex_grow=0, flex_shrink=0, min_height=20.0, justify_content='center')
    for r in _under(p, new):
        if _kind(t, r) == 'SIText': t.refs[r]['data']['m_Classes'] = ['body-md', 'global-text-primary']; p.style.put(r, **PLAIN)
    ignored(p, new)
    p.save(); return 'Pick, or where he plays'


@wide('Picking a player: a player in the list')
def name(ctx):
    p = Parts(ctx, NAME_CELL, start=1791067000); t = p.t; s = p.tree(WHOSE)
    outer = _only([r for r in t.refs if _kind(t, r) == 'ComponentElement'], 'what it asks for'); p.empty(outer); t.refs[outer]['data']['m_Classes'] = []
    row = p.names(outer, ('person', 'binding.Player', TYPES['person']), name='OlrPickPlayer', classes=['row-direction-normal']); p.style.put(row, height=ROW, align_items='center', padding_left=4.0)
    src = 'PlayerPortraitNameCell'; f = p.tree(src)
    p.whole(row, src, next(r for r in f.refs if (f.refs[r].get('data') or {}).get('m_TemplateAlias') == 'thumbnails-alt-person-picture'), flex_shrink=0, margin_right=4.0)
    p.whole(row, WHOSE, _only(s.named('ShowPCReportTooltip'), 'hover icon'), flex_shrink=0)
    unpicked(p, p.text(row, 'person.name', WORD, white_space='normal', margin_left=2.0, margin_right=6.0, flex_shrink=1))        # a long one takes a second line
    p.instance(row, FLAGS, 'OlrPickFlags', flex_shrink=0)
    p.save(); return 'face, name, what there is to know'


@wide("Picking a player: a player's data score")
def score(ctx):
    """a place for it; the plugin has the figures (PickList.cs)"""
    p = Parts(ctx, SCORE_CELL, start=1791069000); t = p.t
    outer = _only([r for r in t.refs if _kind(t, r) == 'BindingExpect'], 'what it asks for'); p.empty(outer); t.refs[outer]['data']['m_Classes'] = []
    d = _data(t, outer); d['Parameters'] = [dict(d['Parameters'][0], name='binding')]
    p.box(outer, 'OlrPickScore', height=ROW, justify_content='center', align_items='center')
    p.save(); return 'its place'


@wide('Picking a player: the column with the name', TABLE_FACTORIES)
def column(ctx):
    o = ctx.objs[FACTORY]; tt = o.read_typetree(); rows = tt['m_rowData']; by = {r['m_id']: r for r in rows}
    if NAME_ROW in by: raise Unexpected('the column is there already')
    r = copy.deepcopy(by['portrait-name']); like = by['is-recommended']
    if like['m_uxmlRef']['m_AssetGUID'] != NAME_GUID: raise Unexpected('the thumb has another cell')
    team = next(b for b in by['inf-team']['m_valueBindings'] if b['from'] == 'team')
    r.update(m_id=NAME_ROW, m_uxmlRef=copy.deepcopy(like['m_uxmlRef']), m_valueBindings=copy.deepcopy([*like['m_valueBindings'], team]), m_defaultWidth=WIDE[NAME_ROW], m_minimumWidth=WIDE[NAME_ROW])
    score = copy.deepcopy(like); score.update(m_id=SCORE_ROW, m_uxmlRef=dict(like['m_uxmlRef'], m_AssetGUID=SCORE_GUID), m_valueBindings=copy.deepcopy(like['m_valueBindings'][:1]), m_defaultWidth=WIDE[SCORE_ROW], m_minimumWidth=60.0,
                                             m_sortBinding={'m_path': 'binding.Player.Appearances'}, m_sortAscending=0)      # FM sorts by nothing of the plugin's: it takes this figure, and PickList.cs puts the scores in its place
    by[PICK_ROW].update(m_defaultWidth=WIDE[PICK_ROW], m_minimumWidth=WIDE[PICK_ROW])      # the first column has no width in a view
    rows += [r, score]; o.save_typetree(tt); return 'name with the note beside it, data score'


@wide('Picking a player: the columns', TABLE_VIEWS)
def columns(ctx):
    if not {NAME_CELL, SCORE_CELL} <= set(ctx.other(GAMEWORLD)) or FACTORY not in ctx.other(TABLE_FACTORIES): raise Unexpected('no cell or no factory for the names')
    for view, other in VIEWS.items():
        o = ctx.objs[view]; tt = o.read_typetree(); old = {c['m_columnID']: c for c in tt['m_tableView']['m_tableConfig']}; new = []
        for cid, wide_, grow, title in COLUMNS[1:]:             # the first comes from the table itself (SelectionCellID)
            cid = other.get(cid, cid); like = {SCORE_ROW: 'portrait-name', NAME_ROW: 'portrait-name'}.get(cid, cid)
            if like not in old: raise Unexpected(f'{view} has no {like}')
            c = copy.deepcopy(old[like]); c['m_columnID'] = cid; m = c['m_columnMetadata']
            m.update(m_widthOverride=wide_, m_minWidthOverride=wide_, m_growWeight=grow, m_applicableBreakpoints=-1, m_priority=0)
            if title: m['m_titleTranslationIdOverride'] = {'GameID': title}
            new.append(c)
        tt['m_tableView']['m_tableConfig'] = new; o.save_typetree(tt)
    return f'{len(COLUMNS)} columns, before a match and in one'
