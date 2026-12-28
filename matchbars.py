"""The bars of a match (Nathan, 23 Dec 2026, on twelve match day pictures: "These menus aren't outlier throughout & could each
use an overhaul"; 19:10 "Build all as drawn": Fm Skin/screens/matchday-overhaul/v1, drawing 7).

* The squad bar: one bar for the eleven and the bench, each with the player's face, rating, position in its colour, name and one
  fitness bar. A mood shows only when there is one; goals and assists sit on the picture, cards beside the position.

SIZES are the menus' units (2257 x 945 on his 21:9 screen, about 1680 at 16:9). By itself FM draws a match smaller, on 3237 x 1355
units; the plugin keeps it at the menus' size (MatchMode.cs; Nathan, 24 Dec 2026: "The scale of the UI should be the same as the out
of match menus").

Every value shown is FM's own, bound by FM; elements that act (the drop-down over a player, the button that folds the bar) are
FM's and keep their places in FM's order. All sizes are written into the templates (pitch.Inline): they cost the style budget
nothing.
"""
import copy
import struct

from engine import ASSET_T, DATA_COLLECTIONS, GAMEWORLD, GLOBAL, GP_T, STR_T, Tree, load, patch, vs
from matchday import MATCH
from negotiation import _bare, _copy, _kind, _move, _parent, _texts
from overview import Build, _args, _fn, _swap_arg
from pitch import EDGES, GROUND, PICTURE, RING, Inline, Share, _instance
from popup import Unexpected, _classes, _cut, _data, _only, _open, _set, _swap

UID = 1812000001
CORNERS = ('top_left', 'top_right', 'bottom_left', 'bottom_right')
CLEAR = (0.0, 0.0, 0.0, 0.0)
CONDITION = 'ConditionRangesDataCollectionMatch', 'feacc82869a525744b7f8dfe6d58dcf8'   # FM's steps of a player's condition in a match
POSITIONS = '4e7f228c580c7864f83a2686d0a2e047'             # TacticalPositionAppearanceDataCollection: a position's colour class
RATINGS = b'811fb08fa30b5a94d9649e9000dbb878'                # AverageRatingDataCollection
SINGLE_T = b'SI.VisualScripting.SingleVisualArg'

# the squad bar, for his screen and for 16:9
SQUAD = {'21:9': dict(man=92, sub=73, side=92.0, high=88.0, face=34.0, left=6.0),
         '16:9': dict(man=77, sub=60, side=86.0, high=85.0, face=28.0, left=5.0)}

TACTICS = dict(side=12.0, gap=6.0)                          # the Tactics button over a talk: its sides, and between icon and word

def _round(r): return {f'border_{c}_radius': r for c in CORNERS}
def _edge(w, colour=None): return {**{f'border_{e}_width': w for e in EDGES}, **({f'border_{e}_color': colour for e in EDGES} if colour else {})}
def _pad(top, right=None, bottom=None, left=None):
    right = top if right is None else right
    return dict(padding_top=float(top), padding_right=float(right), padding_bottom=float(top if bottom is None else bottom), padding_left=float(right if left is None else left))
def _gap(top=0.0, right=0.0, bottom=0.0, left=0.0): return dict(margin_top=float(top), margin_right=float(right), margin_bottom=float(bottom), margin_left=float(left))


def _by(t, path, kind='SIVisible'):
    """the one element of this kind bound straight to path"""
    def said(r):
        b = _data(t, r).get('Binding') or {}
        return b.get('m_kind') == 1 and b['m_direct']['Path']['m_path'].lower() == path.lower()
    return _only((r for r in t.refs if _kind(t, r) == kind and t.sd(t.refs[r]) and said(r)), f'{kind} for {path}')


def _reads(t, path, kind='SIText'):
    """the one element of this kind whose words or value come from path through a function of FM's"""
    def said(r):
        for k in ('TextBinding', 'Binding', 'BindFunction'):
            b = _data(t, r).get(k)
            if b and path.encode() in bytes(_fn(b)['m_argumentBytes'] or []): return True
        return False
    return _only((r for r in t.refs if _kind(t, r) == kind and t.sd(t.refs[r]) and said(r)), f'{kind} on {path}')


def _payload(b, tn): return next(p for t, p in _args(b) if t == tn)


# ---------------------------------------------------------------- the squad bar: a player
def _column(ctx, name, like, steps, new, rows):
    """another column in one of FM's value tables: a class for each of its steps"""
    o = ctx.objs[name]; tt = o.read_typetree(); refs = tt['references']['RefIds']
    cols = {r['data']['m_name']: r for r in refs}
    if cols['Key']['data']['m_rows'] != steps or new in cols: raise Unexpected(f'other steps in {name}')
    add = copy.deepcopy(cols[like]); add['rid'] = max(r['rid'] for r in refs) + 1; add['data'].update(m_name=new, m_rows=rows)
    refs.append(add); tt['m_columns'].append({'rid': add['rid']}); o.save_typetree(tt)


@patch(DATA_COLLECTIONS, 'Match > Squad bar: a colour for each step of condition and of a rating')
def value_colours(ctx):
    """FM's table of condition in a match says which heart to show. The bar needs a colour for the same steps, under the name FM's own bars
    ask for (ProgressStyleClass, as tactical familiarity has it). A rating's table holds FM's bubble; here the number itself is coloured"""
    _column(ctx, CONDITION[0], 'IconStyle', [-1, 50, 65, 75, 85, 95, 100], 'ProgressStyleClass',
            ['siprogress-' + c for c in ('red', 'red', 'orange', 'orange_yellow', 'yellow', 'light_green', 'green')])
    _column(ctx, 'AverageRatingDataCollection', 'StyleClass', [0, 5, 6, 7, 8, 10], 'OlrTextStyle',
            [''] + ['olr-verdict-text-' + c for c in ('worse1', 'even', 'better1', 'better2', 'better2')])
    return 'two tables'


def _count(t, box, ink, side):
    """goals or assists on the picture's lower edge, where FM had them beside the shirt"""
    ink.put(box, position='absolute', bottom=-3.5, width=None, flex_grow=0, **{side: -4.0})
    shown = t.children(box)[0]; inner = t.children(shown)[0]; icon, text = t.children(inner)
    ink.put(inner, flex_direction='row', align_items='center', background_color=(0.043, 0.063, 0.086, 0.92), **_round(6.0), **_pad(0.5, 3, 0.5, 2))
    ink.put(icon, width=10.0, height=10.0, margin_right=1.5, flex_shrink=0)
    ink.put(text, font_size=11.0, **_gap(), **_pad(0))


@patch(GAMEWORLD, 'Match > Squad bar: a player with face, rating, position, name and fitness bar')
def squad_player(ctx):
    z = SQUAD[ctx.aspect]; t = _open(ctx, 'SquadOverviewPlayerBlock'); bar = _open(ctx, 'PlayerTacticalSuitabilityBarCell')
    b = Build(ctx, t); b.uid = UID; ink = Inline(ctx, t)
    button = _only(t.with_class('squad-overview-item'), 'button'); info = _only(t.named('Player Info'), 'player')
    head = _only(t.named('title area frame'), 'title row'); foot = _only((r for r in t.children(info) if r != head), 'lower part')
    faces = _parent(t, _only(t.named('Shirt'), 'shirt')); shirt = _only(t.named('Shirt'), 'shirt')
    goals, assists = _only(t.named('goalSpacer'), 'goals'), _only(t.named('assistSpacer'), 'assists')
    named = _parent(t, _only(t.named('ConditioninjurySwitch'), 'condition')); switch = _only(t.named('ConditioninjurySwitch'), 'condition')
    rating = _only(t.named('Background'), 'rating'); mood = _only(t.named('BodyLanguageMorphIcon'), 'mood'); words = _only(t.named('BodyLanguageMorphLabel'), 'mood in words')
    name = _only((r for r, d in _texts(t) if d['TextBinding']['m_direct']['Path']['m_path'] == 'person.ShirtName'), 'name')
    place = t.children(_only(t.named('PosTitleSwitch'), 'position'))[0]
    on, yellow, red = (_by(t, 'playerinfo.' + p) for p in ('MatchWasSubbedOn', 'YellowCardedInMatch', 'RedCardedInMatch'))
    swapped = _only((r for r in t.refs if _kind(t, r) == 'BindingRemapper' and any(m['from'] == 'teamselectionindex' for m in _data(t, r).get('Mappings') or [])), 'place in the team')
    heart = _only(t.named('Conditionicon'), 'heart')

    # as wide as its list gives it: the eleven and the bench share this template
    ink.put(button, width=None, flex_grow=1, align_self='stretch', height=z['high'], **_gap(), **_pad(0))
    ink.put(info, height=z['high'], background_color=CLEAR, align_items='stretch', justify_content='flex-start', **_pad(6, 4, 0, z['left']))

    # ---- the picture, in the place of FM's shirt. A shout still flashes over it
    top = b.box(info, 'row-direction-normal', name='OlrSquadTop'); ink.put(top, height=z['face'], flex_shrink=0, align_items='stretch', justify_content='flex-start')
    _move(t, faces, top); ink.put(faces, width=z['face'], height=z['face'], flex_shrink=0)
    ink.put(shirt, width=z['face'], height=z['face'])
    kit = _only((r for r in t.children(shirt) if _kind(t, r) == 'FMTacticsShirt'), 'kit')
    pic = _instance(t, shirt, _only((r for r in t.children(faces) if t.refs[r]['data'].get('m_TemplateAlias')), 'shout'), *PICTURE, b._id(), ['thumbnails-alt-person-picture-property-1-32px'])
    _move(t, pic, shirt, 0); _cut(t, kit)
    ink.put(pic, width=z['face'], height=z['face'], max_width=z['face'], max_height=z['face'], flex_shrink=0, background_color=GROUND, **_edge(1.0, RING), **_round(z['face'] / 2))
    for box, side in ((goals, 'right'), (assists, 'left')): _move(t, box, faces); _count(t, box, ink, side)

    # ---- beside it: the rating, a mood, an injury; under them the position, on for another, cards
    side = b.box(top, name='OlrSquadSide'); ink.put(side, flex_grow=1, flex_shrink=1, justify_content='center', margin_left=6.0)
    first, second = (b.box(side, 'row-direction-normal', name='OlrSquad' + n) for n in ('Rated', 'Placed'))
    for r in (first, second): ink.put(r, align_items='center', justify_content='flex-start', flex_shrink=0)
    ink.put(first, height=17.0); ink.put(second, height=16.0)
    def player(parent, name):
        """there for a player on the pitch, not for the bench"""
        r = _bare(t, t, on, parent, b._id(), [], name); _set(t, r, InvertDirectBinding=1)
        _data(t, r)['Binding']['m_direct']['Path']['m_path'] = 'playerinfo.IsSub'; return r
    played = player(first, 'OlrSquadRating'); _move(t, rating, played)
    ink.put(played, margin_right=2.0, flex_shrink=0)
    ink.put(rating, width=None, min_width=0.0, max_width=56.0, height=17.0, background_color=CLEAR, align_items='flex-start', **_edge(0.0), **_pad(0), **_gap())
    f = _fn(_data(t, rating)['BindFunction']); f['m_argumentBytes'] = list(_swap_arg(bytes(f['m_argumentBytes']), STR_T, b'\x01' + vs(b'OlrTextStyle')))
    figure = t.children(rating)[0]; _swap(t, figure, ['body-sm-strong'], ['condensed-sm-strong', 'olr-sq-rate']); ink.put(figure, font_size=17.0, **_gap(), **_pad(0))
    _move(t, mood, first); face = _only((r for r in t.children(mood) if _kind(t, r) == 'SIImage'), 'mood'); t.add_class(face, 'olr-sq-mood')
    ink.put(mood, margin_right=1.5, flex_shrink=0); ink.put(face, width=13.0, height=13.0)
    # FM's heart gives way to the bar; what it alone could say, that a player can't go on, stays
    _move(t, switch, first); ink.put(switch, flex_shrink=0)
    fit = b.box(switch, name='OlrSquadFit', at=0)
    _move(t, heart, fit); hurt = b.count(fit, 'playerinfo.Condition', 4, 0, 'flex-no-shrink-class', inner=())
    _move(t, heart, hurt[0])
    for r in (heart, _only(t.named('IncidentImage'), 'injury')): ink.put(r, width=13.0, height=13.0, **_gap())

    who = _bare(t, t, swapped, second, b._id(), [], 'OlrSquadPlace')
    pill = _bare(t, t, rating, player(who, 'OlrSquadPill'), b._id(), [], 'OlrSquadPillColour')
    f = _fn(_data(t, pill)['BindFunction']); a = bytes(f['m_argumentBytes'])
    a = _swap_arg(a, ASSET_T, _payload(a, ASSET_T).replace(RATINGS, POSITIONS.encode())); a = _swap_arg(a, STR_T, b'\x01' + vs(b'ColourOnlyBG'))
    f['m_argumentBytes'] = list(_swap_arg(a, GP_T, b'\x01' + vs(b'tactic.PositionFromTeamSelectionIndex.Position')))
    ink.put(pill, height=15.0, justify_content='center', align_items='center', margin_right=3.0, **_round(3.5), **_pad(0, 4))
    _move(t, place, pill); ink.put(place, font_size=11.0, flex_grow=0, **_gap(), **_pad(0))
    for r, wide in ((on, 12.0), (yellow, 10.0), (red, 10.0)):
        _move(t, r, second); ink.put(r, width=None, flex_grow=0, flex_shrink=0, margin_right=1.5); ink.put(t.children(r)[0], width=wide, height=wide)

    # ---- the name; a mood that changes shows in words in its place for a moment, as FM does it
    _move(t, named, info); ink.put(named, height=17.0, flex_shrink=0, margin_top=5.0, justify_content='flex-start')
    _move(t, name, named, 0); _swap(t, name, ['condensed-sm-strong', 'content-ellipsis'], ['body-language-morph-rest']); _set(t, name, SquashToFit=1)
    ink.put(name, font_size=14.0, flex_grow=1, flex_shrink=1, text_align='middle-left', **_gap(), **_pad(0)); t.add_class(name, 'condensed-sm-strong')
    if ctx.aspect == '16:9': ink.put(name, white_space='nowrap')      # "Bruno G." and "Lewis-Skelly" broke at the space and the hyphen, and only the last line showed
    t.add_class(name, 'olr-fin-whole')                      # FM squeezes a long one round its middle: it stood aside and lost its end

    # ---- how fit he is
    track = _bare(t, bar, _only((r for r in bar.refs if _kind(bar, r) == 'SIProgressBar'), 'bar'), info, b._id(), [], 'OlrSquadFitness')
    f = _fn(_data(t, track)['BindFunction']); a = bytes(f['m_argumentBytes'])
    a = _swap_arg(a, ASSET_T, _payload(a, ASSET_T).replace(b'af0079def5c62d04b9c1055e01f9512f', CONDITION[1].encode()))
    a = _swap_arg(a, SINGLE_T, struct.pack('<f', 100.0), 1); f['m_argumentBytes'] = list(_swap_arg(a, GP_T, b'\x01' + vs(b'playerinfo.Condition')))
    ink.put(track, width=None, height=6.0, align_self='stretch', flex_shrink=0, margin_top=4.0, margin_right=3.0)

    _cut(t, head); _cut(t, foot); ink.save(); t.save(); return True



# ---------------------------------------------------------------- the squad bar: its left end, and the bar
@patch(GAMEWORLD, 'Match > Squad bar: subs and stops left in words')
def squad_side(ctx):
    z = SQUAD[ctx.aspect]; t = _open(ctx, 'SquadOverviewSidebar'); b = Build(ctx, t); b.uid = UID + 500; ink = Inline(ctx, t)
    side = _only(t.named('SquadInfoSidebar'), 'left end'); fold = _only(t.named('SIButton_Collapse'), 'fold button'); subs = _only(t.named('Subs'), 'subs')
    head, group = _parent(t, fold), t.children(subs)[0]
    ink.put(side, width=z['side'], height=z['high'], justify_content='flex-start')
    ink.put(head, height=25.0, max_height=25.0, background_color=CLEAR); _swap(t, head, ['background-color-layout-ui-tiles-interaction-surface-dark-default'])
    arrow, word = _only(t.named('ui-concepts-maximise_small'), 'arrow'), _only((r for r, d in _texts(t) if d['DebugDisplay'] == 'Squad'), 'heading')
    ink.put(fold, justify_content='flex-start', **_pad(4, 6, 0, 10)); _move(t, arrow, fold)
    ink.put(word, font_size=14.0, flex_grow=0, margin_left=0.0, margin_right=3.5); ink.put(arrow, width=11.0, height=11.0)
    ink.put(subs, justify_content='flex-start', flex_grow=0, **_pad(1.5, 8, 0, 10)); ink.put(group, align_items='stretch', justify_content='flex-start')
    for total, left, label, name in (('TotalSubsAllowed', 'SubsRemaining', 'Subs left', 'OlrSubsLeft'), ('TotalStoppagesAllowed', 'StoppagesRemaining', 'Stops left', 'OlrStopsLeft')):
        old = _reads(t, 'match.Tactic.' + left); line = _parent(t, old); cell = _parent(t, line)
        for k in t.children(cell):
            if k != line: _cut(t, k)                        # the dashes under it say the same number again
        _data(t, line)['name'] = name; ink.put(cell, height=None, min_height=0.0, **_pad(0), **_gap()); ink.put(line, height=19.0, align_items='center', justify_content='space-between', margin_bottom=0.0)
        said, count = b.words(line, label, 'condensed-sm-regular', 'global-text-secondary'), b.text(line, 'match.Tactic.' + left, 'condensed-sm-strong')
        for r in (said, count): ink.put(r, font_size=13.0, white_space='nowrap', flex_shrink=0)
        _cut(t, old)
    ink.put(_only(t.named('Space'), 'space'), height=0.0, margin_top=0.0)
    ink.put(_parent(t, _only(t.named('StoppageVisible'), 'stops')), height=None)
    _cut(t, _only((r for r in t.children(subs) if t.refs[r]['data'].get('m_TemplateAlias')), 'line'))
    ink.save(); t.save(); return True


@patch(MATCH, 'Match > Squad bar: one bar for the eleven and the bench')
def squad_bar(ctx):
    z = SQUAD[ctx.aspect]; t = _open(ctx, 'SquadOverview'); ink = Inline(ctx, t)
    bar, bench = (_only(t.named(n), n) for n in ('ExpandableContainer', 'SubsPlayersList')); team = _only((r for r in t.children(bar) if r != bench), 'team'); eleven = _only(t.named('PlayersList'), 'eleven')
    for r, size in ((eleven, z['man']), (bench, z['sub'])):
        if _data(t, r)['FixedElementSize'] != 110.0: raise Unexpected('rows of another size')
        _set(t, r, FixedElementSize=float(size))
    # FM leaves the bench out when the two don't fit beside each other, by these sizes
    s = _data(t, bar)['Settings']['m_settings']
    if [x['PredefinedSize'] for x in s] != [1250.0, 400.0]: raise Unexpected('other sizes')
    s[0]['PredefinedSize'] = z['side'] + 11.0 * z['man'] + 3; s[1]['Margin'] = 0.0
    high = z['high'] + 2
    ink.put(team, height=high, border_top_right_radius=0.0, border_bottom_right_radius=0.0, border_right_width=0.0)
    ink.put(bench, height=high, margin_left=0.0, border_top_left_radius=0.0, border_bottom_left_radius=0.0, border_left_width=1.0)
    ink.put(_only(t.named('ListContainer'), 'list'), background_color=CLEAR)
    ink.save(); t.save(); return True


# ---------------------------------------------------------------- the top: one menu bar, the score, one group of buttons
BAR = 40.0                                                 # how high the bars at the top are
LINE, SEAM, SLATE = (0.227, 0.278, 0.341, 1.0), (0.890, 0.910, 0.933, 0.12), (0.071, 0.098, 0.133, 0.96)
SEGMENTS = [f'buttons-me-menu-controls-{k}' for k in ('base--position-leading', 'base--position-middle', 'base--position-trailing', 'active--position-trailing', 'base')]


TOP, CLUBS = 48.0, 2.0                                     # what the groups on top take of the page; the last 2 were the clubs' line to 0.22
# where a page of FM's lies under the bars: the match page, and those opened from it
BANDED = ('match.IsInOverview', 'match.Tactic.NeedsConfirmation')


def _frame(ink, box, high=BAR, radius=7.0, **more):
    """one edge round a row of parts, which are cut to its corners"""
    ink.put(box, height=high, align_items='stretch', flex_shrink=0, overflow='hidden', background_color=SLATE, **_edge(1.0, LINE), **_round(radius), **more)


def _while(ctx, t, b, ink, parent, path, there=True, at=None, name=''):
    """FM's element that shows what is in it while path is true (there=False: while it isn't); it takes no room itself"""
    like = Tree(ctx.other(MATCH)['OverviewHeader']); rid = _bare(t, like, _only(like.named('stats-visible'), 'while'), parent, b._id(), [], name, at)
    d = _data(t, rid); d['Binding']['m_direct']['Path']['m_path'] = path; d['InvertDirectBinding'] = 0 if there else 1
    ink.put(rid, position='absolute', left=0.0, right=0.0, top=0.0, **_gap()); return rid


def _framed(ctx, t, b, ink, box, high=BAR, radius=7.0, behind=None, **more):
    """the same edge round a group that stands on the match itself. behind: the frame goes there, before the box, where FM counts what is in the box"""
    ink.put(box, height=high, align_items='stretch', flex_shrink=0, overflow='hidden', background_color=CLEAR, **_edge(0.0), **_round(radius), **more)
    ink.put(b.box(box if behind is None else behind, name='OlrFrame', at=0), position='absolute', left=0.0, right=0.0, top=0.0, bottom=0.0, background_color=SLATE, **_edge(1.0, LINE), **_round(radius))


def _in_tip(t, r):
    while r in t.refs and (t.refs[r].get('data') or {}).get('m_Parent'):
        if _kind(t, r) == 'Tooltip': return True
        r = _parent(t, r)
    return False


def _segment(ink, r, last=False, wide=12.0):
    """a part of a bar: nothing behind it but the bar itself, FM's own hover colour, a thin line after it. FM's class for a part of a chosen row
    of buttons comes after the one these have, so its clear ground counts, and the first still dims them while they can't be pressed"""
    if {f'buttons-me-menu-controls-base--position-{k}' for k in ('leading', 'middle', 'trailing')} & set(_classes(ink.t, r)):
        ink.t.add_class(r, 'buttons-segmented-button-row-inactive-small-placement-middle'); ink.put(r, flex_grow=0, flex_basis=None)
    ink.put(r, height=None, min_height=0.0, max_height=2000.0, align_self='stretch', flex_shrink=0, justify_content='center', **{**_edge(0.0, SEAM), 'border_right_width': 0.0 if last else 1.5},
            **_round(0.0), **_pad(0, wide), **_gap())


def _segments(t, ink, size=15.0, icon=17.0, wide=12.0):
    """every part of a bar in template t, with its words and its icon larger"""
    parts = [r for r in t.refs if set((t.refs[r].get('data') or {}).get('m_Classes') or []) & set(SEGMENTS)]
    for r in parts: _segment(ink, r, any(c.endswith('trailing') for c in t.refs[r]['data']['m_Classes']), wide)
    for r in list(t.refs):
        cls = (t.refs[r].get('data') or {}).get('m_Classes') or []
        if _in_tip(t, r): continue
        if _kind(t, r) == 'SIText' and 'active-tactcial-tweak__notification' not in cls: ink.put(r, font_size=size, white_space='nowrap', flex_shrink=0)
        elif 'ui-concepts-chevron-down_small' in cls: ink.put(r, width=12.0, height=12.0, margin_left=5.0, margin_right=0.0, flex_shrink=0, align_self='center')
        elif any(c.endswith('_small') and c.startswith(('game-concepts-', 'ui-concepts-')) for c in cls) and _kind(t, r) == 'VisualElement':
            ink.put(r, width=icon, height=icon, min_width=icon, max_width=icon, flex_grow=0, flex_shrink=0, margin_left=0.0, align_self='center')
    return parts


@patch(MATCH, 'Match > Menu bar: Tactics, Mentality, Shouts and Tweaks in one bar')
def menu_bar(ctx):
    """in words alone. Instructions went (Nathan, 26 Dec 2026, of 0.37: "there's too much going on here and duplicated responsibilities. Take out instructions (it's
    already available just below). It should contain Tactics, Mentality, Shouts (reworked) and Tweaks (reworked)"): it is the panel under the pitch on the Tactics page"""
    t = _open(ctx, 'MatchUITacticalOptions'); ink = Inline(ctx, t); bar = _only(t.named('Left-part'), 'bar')
    parts = _segments(t, ink, wide={'21:9': 12.0, '16:9': 6.0}[ctx.aspect])          # 16:9: the score, in the middle, stands clear of it
    if len(parts) != 7: raise Unexpected(f'{len(parts)} parts')
    lead, orders = _only(t.named('tactic'), 'Tactics'), _only(t.named('instructions'), 'Instructions')
    if orders not in parts: raise Unexpected('Instructions is no part of the bar')
    for r in _all(t, orders): parts = [p for p in parts if p != r]
    _cut(t, orders); _cut(t, t.children(lead)[0]); ink.put(lead, padding_left=14.0)
    if ctx.aspect == '16:9':       # its word stood higher than the others': FM's own flex-wrap on this one button puts its line at the top (0.47.1)
        ink.put(lead, flex_wrap='nowrap', align_items='center'); ink.put(_only((r for r in t.children(lead) if _kind(t, r) == 'SIText'), 'its word'), align_self='center')
    # the pictures go but for a shout or a tweak on its way, which FM marks with a badge
    for c in ('game-concepts-team-talks_small', 'game-concepts-gets-crowd-going_small'):
        for r in list(t.with_class(c)):
            if set(_classes(t, _parent(t, r))) & {'tactical-tweaks-badge', 'pending-tweaks-badge'}: ink.put(r, margin_right=6.0)
            # beside the number of tweaks at work FM shows one of two children, the picture while there are none: it stays, empty (cut, FM asks for a child that isn't there)
            elif _kind(t, _parent(t, r)) == 'BindableSwitchElement': _swap(t, r, [c], []); ink.put(r, width=0.0, height=0.0, min_width=0.0, max_width=0.0, **_gap(0, 0)); ink.put(_parent(t, r), margin_right=0.0)
            else: _cut(t, r)
    # the mentality by itself, without the word before it (Nathan, 26 Dec 2026, of 0.39: "Doesn't need the "mentality" text")
    how = _only((r for r in t.refs if _kind(t, r) == 'SIDropdown'), 'mentality'); ink.put(how, flex_direction='row', align_items='center')
    n = _only(t.named('tweaks-count'), 'tweaks at work'); ink.put(n, width=18.0, height=18.0, font_size=12.0, margin_right=4.0, **_round(9.0))
    for c in ('tactical-tweaks-badge', 'pending-tweaks-badge'):
        for r in t.with_class(c): ink.put(r, height=25.0, align_self='center', **_round(13.0), **_pad(0, 8))
    for r in ('shouts-pending-switch', 'shouts-cooldown-switch', 'HasPendingTweaksSwitch', 'noPendingTweaks', 'tweakscountSwitch'):
        ink.put(_only(t.named(r), r), align_items='stretch' if r.startswith('shouts') else 'center')
    # wrappers that hold a part: as high as the bar
    for r in {_parent(t, p) for p in parts} - {bar}: ink.put(r, align_items='stretch', align_self='stretch')
    for p in parts:
        if 'row-direction-normal' not in _classes(t, _parent(t, p)): ink.put(p, flex_grow=1)
    for r in t.with_class('tile-title-color'): _swap(t, r, ['tile-title-color'], ['global-text-primary'])
    b = Build(ctx, t); b.uid = UID + 760; _framed(ctx, t, b, ink, bar)
    ink.save(); t.save(); return True


@patch(GAMEWORLD, 'Match > Menu bar: the mentality with larger words')
def mentality(ctx):
    t = _open(ctx, 'MatchMentalityDropdownRow'); ink = Inline(ctx, t)
    for n in ('StringValue', 'StringValueHighlighted'): ink.put(_only(t.named(n), n), font_size=15.0)
    _cut(t, _only((r for r in t.refs if _kind(t, r) == 'SIImage'), 'icon'))          # its name says it
    ink.save(); t.save(); return True


@patch(GAMEWORLD, 'Match > Playback buttons: one group')
def playback(ctx):
    t = _open(ctx, 'MatchPlaybackControls'); ink = Inline(ctx, t)
    _segments(t, ink, icon=17.0); root = _only(t.named('Controls'), 'controls')
    ink.put(root, height=None, min_height=0.0, max_height=2000.0, align_self='stretch', align_items='stretch', flex_grow=1)
    ink.put(_only(t.named('IsTacticsPanelForcedOpen'), 'row'), flex_grow=1, align_items='stretch')
    for r in t.refs:                                        # what holds a button: a column, so the button fills it
        if _kind(t, r) in ('SIEnabled', 'SIStyleSetter') and t.sd(t.refs[r]) and not _in_tip(t, r): ink.put(r, align_items='stretch', align_self='stretch')
        for k in t.children(r) if _kind(t, r) in ('SIEnabled', 'SIStyleSetter', 'SIVisible') and _data(t, r)['name'] not in ('IsTacticsPanelForcedOpen', 'SIVisible_CountdownTimer') and t.sd(t.refs[r]) and not _in_tip(t, r) else (): ink.put(k, flex_grow=1)
    face = _only((r for r in t.children(_only(t.named('playpause'), 'play')) if _kind(t, r) == 'SIImage'), 'play picture'); ink.put(face, width=17.0, height=17.0, align_self='center')
    ink.save(); t.save(); return True


@patch(MATCH, 'Match day > Team Talk, interview: room round the icon and the word of Tactics')
def tactics_button(ctx):
    """FM's rule for this button has no padding, and here its icon no margin (in TeamSquadBlock the same icon has one): the icon touched the word
    and the word the edge (0.46.1, 27 Dec 2026)"""
    t = _open(ctx, 'TeamTalkHeaderPanel'); ink = Inline(ctx, t); button = _only(t.named('tactic'), 'Tactics button'); kids = t.children(button)
    if [_kind(t, r) for r in kids] != ['VisualElement', 'SIText']: raise Unexpected('Tactics button: not an icon and a word')
    ink.put(button, padding_left=TACTICS['side'], padding_right=TACTICS['side']); ink.put(kids[0], margin_right=TACTICS['gap'], flex_shrink=0); ink.save(); t.save()
    return '{side:g} at the sides, {gap:g} between'.format(**TACTICS)


@patch(MATCH, 'Match > Top: the bars in one line')
def header(ctx):
    t = _open(ctx, 'OverviewHeader'); b = Build(ctx, t); b.uid = UID + 700; ink = Inline(ctx, t)
    top = _only((r for r in t.named('ScoreBug') if _kind(t, r) == 'SICentreAvoidElement'), 'top')
    score = _only(t.named('SIVisible_MatchStatePeriod_ABSOLUTE'), 'score'); stats, dugout = _only(t.named('stats-visible'), 'stats'), _only(t.named('fmc-dugout-platform-visible'), 'dugout')
    play = _only((r for r in t.named('MatchPlaybackControls') if _parent(t, r) == top), 'playback')
    ink.put(top, margin_top=(TOP - CLUBS - BAR) / 2, margin_bottom=(TOP - CLUBS - BAR) / 2 + CLUBS, height=BAR, align_items='flex-start'); ink.put(score, top=0.0, bottom=0.0, justify_content='center')
    right = b.box(top, 'row-direction-normal', name='OlrMatchRight', at=t.children(top).index(stats) + 1)
    # the figures' button comes and goes with every highlight: in a frame of its own beside the others, which stay where they are
    for r in (dugout, play): _move(t, r, right)
    ink.put(play, margin_left=0.0, align_self='stretch', align_items='stretch', flex_shrink=0)
    for r in (stats, _only(t.named('stats-button-state'), 'stats state'), dugout): ink.put(r, align_items='stretch', align_self='stretch', flex_shrink=0, flex_grow=1, margin_left=0.0)
    # FM's class for a button that stands alone gives way to the one for a part of a bar, with its hover colour
    for n, c in (('stats-button', ['buttons-button-base-default', 'button-size-medium']), ('fmc-dugout-button', ['buttons-button-base-default', 'button-size-medium', 'buttons-me-menu-controls-base', 'margin-right-global-gap-small'])):
        r = _only(t.named(n), n); _swap(t, r, c, ['buttons-me-menu-controls-base--position-middle'])
    for r in (stats, right): _segments_of(t, ink, r)
    _frame(ink, stats, flex_grow=0, align_self='flex-start', margin_right=7.0); _segment(ink, _only(t.named('stats-button'), 'stats button'), last=True)
    for n in ('stats-button', 'fmc-dugout-button'): ink.put(_only(t.named(n), n), flex_grow=1)
    side = _only((r for r in t.refs if _kind(t, r) == 'SISafeAreaElement' and t.children(r) and _only_named(t, r, 'buttons-ME-event-banner-default')), 'what opens under the buttons')
    ink.put(side, top=TOP + 10.0)
    _framed(ctx, t, b, ink, right); _band(ctx, t, b, ink, _parent(t, top))
    # nothing can be changed during a replay: FM halves the bar and lays a grey box over it each time. The parts' words grow dim, no more
    _set(t, _only(t.named('CanModifyTacticsEnabled'), 'bar'), IgnoreDisabledOpacity=1)
    grey = t.children(_only(t.named('sivisible_displayedifshowreplay'), 'cover'))[0]; _swap(t, grey, ['match_disabled_not_live_background'])
    ink.save(); t.save(); return True


def _band(ctx, t, b, ink, host):
    """how far down the groups on top reach, for the pages under them (plugin: MatchLift.cs). To 0.22 a dark band stood here from side to side, with a line
    in both clubs' colours under it (Nathan, 24 Dec 2026 15:42: "I don't like the strip at the top. It boxes it off horribly like you aren't actually at
    the match"): nothing is drawn any more, the groups stand on the match in frames of their own"""
    for path in BANDED:
        band = b.box(_while(ctx, t, b, ink, host, path, at=0, name='OlrBandOf'), name='OlrBand'); ink.put(band, height=TOP); _set(t, band, pickingMode=1)


def _segments_of(t, ink, box):
    """the parts in this box only"""
    for r in _all(t, box):
        cls = (t.refs[r].get('data') or {}).get('m_Classes') or []
        if set(cls) & set(SEGMENTS): _segment(ink, r)
        elif any(c.endswith('_small') and c.startswith(('game-concepts-', 'ui-concepts-')) for c in cls): ink.put(r, width=17.0, height=17.0, flex_shrink=0, align_self='center')
        elif _kind(t, r) == 'SIText' and not _in_tip(t, r): ink.put(r, font_size=14.0)


def _all(t, rid):
    out = [rid]
    for k in t.children(rid): out += _all(t, k)
    return out


def _only_named(t, rid, alias): return any((t.refs[r]['data'].get('m_TemplateAlias') or '') == alias for r in _all(t, rid))


SAID = 950.0                                               # the commentary, in the middle of the screen (v7, drawings 1 and 2)


@patch(MATCH, "Match > Commentary: in the middle, all of it in the club's colour")
def commentary(ctx):
    t = _open(ctx, 'MatchCommentaryBar'); b = Build(ctx, t); b.uid = UID + 800; ink = Inline(ctx, t)
    bar = _only(t.named('CommentaryBar'), 'bar'); setter = _parent(t, bar); text = t.children(bar)[0]; seen = _parent(t, setter)
    if _kind(t, setter) != 'SIStyleSetter' or _kind(t, text) != 'SIText': raise Unexpected('bar put together differently')
    # The whole bar in the colour of the club it is about and the words in that club's second one, as FM has them, both given by its function (Nathan 26 Dec 2026, of 0.38:
    # "Commentary team colours should be more prevalent"; to 0.38 only a thin edge at the left had it). One plain colour, never stripes
    frame = b.box(seen, 'row-direction-normal', name='OlrCommentary'); _frame(ink, frame, 35.0, 17.5, align_self='center', width=SAID)
    # an oval (Nathan, of 0.40, which had a rectangle: "Preferred the oval."). The frame has no ground and no edge of its own: to 0.39 that was dark behind FM's round ends ("Needs to look sharper")
    ink.put(frame, background_color=CLEAR, **_edge(0.0))
    _move(t, setter, frame); ink.put(setter, flex_grow=1, flex_shrink=1, flex_basis=0.0, min_width=0.0, height=None, align_self='stretch')
    ink.put(bar, flex_grow=1, align_items='stretch', justify_content='center', **_gap(), **_pad(0, 20), **_round(17.5))
    _swap(t, text, ['tifo-text-neutral-black', 'height-34px'], ['body-lg-strong']); ink.put(text, font_size=15.0, text_align='middle-center', flex_grow=1, flex_shrink=1, height=None, align_self='stretch', **_gap())
    ink.save(); t.save(); return True


def _team(ctx, t, b, ink, side, like, icon):
    """a team of the score: its three letters and badge on its shirt's colour, the shirt's second colour along the outer edge"""
    home = side == 'Home'; where = _only(t.named(f'BindingRemapper_{side}Team'), side); second = _only(t.named(f'SIStyleSetter_{side[0]}ColourSecondary'), 'second colour')
    letters = [_only(t.named(f'{k}{side}TeamText'), 'letters') for k in ('Nation', 'Club')]; choice = _parent(t, letters[0]); cell = _parent(t, choice)
    cards = _only((r for r in t.children(cell) if _kind(t, r) == 'SIStepper'), 'red cards'); whose = _parent(t, cell)
    _swap(t, where, ['height-30px', 'border-width-global-border-regular'] + ([] if home else ['border-color-theme-core-overlay-border-selected']))
    ink.put(where, flex_grow=0, flex_shrink=0, align_self='stretch', **_edge(0.0))
    _cut(t, _only(t.named(f'SIStyleSetter_{side[0]}ColourPrimary'), 'first colour'))
    colour = _bare(t, like, _only(like.named(f'{side}Team'), 'colours'), where, b._id(), [], f'OlrScore{side}'); ink.put(colour, flex_grow=1, align_items='stretch')
    row = b.box(colour, 'row-direction-always-normal', name=f'OlrScore{side}Row'); ink.put(row, flex_grow=1, align_items='center', **(_pad(0, 9, 0, 14) if home else _pad(0, 14, 0, 9)))
    # the red cards ask with "ishometeam", which FM names in a place of its own
    _move(t, whose, row); ink.put(whose, align_items='center', justify_content='center'); ink.put(cell, min_width=0.0, min_height=0.0, **_pad(0), **_gap())
    for r in letters: ink.put(r, color=None, font_size=18.0, white_space='nowrap', **_pad(0), **_gap()); t.add_class(r, 'fm-club-secondary-color')
    ink.put(cards, position='absolute', top=-6.0, left=0.0, right=0.0, width=None, height=3.0)
    badge = b.box(row, name=f'OlrScore{side}Badge', at=1 if home else 0); ink.put(badge, width=29.0, height=29.0, flex_shrink=0, **_gap(0, 0 if home else 8, 0, 8 if home else 0))
    names = b.names(badge, name=f'OlrScore{side}Club', Team=f'match.{side}Team')
    for k in icon.children(next(r for r in icon.refs if _kind(icon, r) == 'BindingExpect')): _copy(t, icon, k, names, b._id())
    for r in _all(t, names):
        if t.refs[r]['data'].get('m_TemplateAlias'): ink.put(r, width=29.0, height=29.0, align_self='center', **_gap(), **_pad(0))
    edge = b.box(row, name=f'OlrScore{side}Edge'); ink.put(edge, position='absolute', top=0.0, bottom=0.0, width=6.0, align_items='stretch', **{'left' if home else 'right': 0.0})
    _move(t, second, edge); ink.put(second, flex_grow=1)
    return where


@patch(MATCH, 'Match > Score: one box, each team on its own colour with its badge')
def score(ctx):
    """FM's own scoreboard, for competitions without one of their own (Champions League, Premier League, Bundesliga and others keep theirs)"""
    found = [t for t in (Tree(o) for o in ctx.env.objects if o.type.name == 'MonoBehaviour' and o.peek_name() == 'Scoreboard')]
    t = _only((x for x in found if x.named('SIStyleSetter_HColourPrimary')), 'scoreboard'); like = _only((x for x in found if x.named('EFLShared')), 'coloured scoreboard')
    icon = Tree(ctx.other(GAMEWORLD if 'TeamIcon48px' in ctx.other(GAMEWORLD) else GLOBAL)['TeamIcon48px'])
    b = Build(ctx, t); b.uid = UID + 900; ink = Inline(ctx, t)
    bar = _only(t.named('scorebar'), 'bar'); root = _parent(t, bar); comp, time, teams = t.children(bar)[:3]
    ink.put(root, width=None, height=BAR + 3); _frame(ink, bar, BAR + 3, width=None, min_width=0.0, **_pad(0))
    ink.put(comp, min_width=0.0, min_height=0.0, flex_grow=0, background_color=CLEAR, justify_content='center', **_pad(0, 0, 0, 10), **_gap())
    ink.put(t.children(comp)[0], width=25.0, height=25.0, flex_grow=0, **_gap())
    ink.put(time, min_width=67.0, min_height=0.0, background_color=CLEAR, justify_content='center', align_items='center', overflow='visible', **_pad(0, 8), **_gap(), **_round(0.0))
    for n in ('playbacktime', 'time'): ink.put(_only(t.named(n), n), font_size=17.0)
    line = _only((r for r in t.children(time) if _kind(t, r) == 'SIProgressBar'), 'time as a line')
    _move(t, line, bar); ink.put(line, position='absolute', left=0.0, right=0.0, bottom=0.0, width=None, height=3.0, background_color=(0.043, 0.063, 0.086, 1.0))
    ink.put(teams, min_width=0.0, background_color=CLEAR, align_items='stretch', align_self='stretch', padding_bottom=3.0, **_gap(), **_round(0.0))
    for side in ('Home', 'Away'): _team(ctx, t, b, ink, side, like, icon)
    middle = _only(t.named('time-bar'), 'figures')
    ink.put(middle, width=None, height=None, min_width=70.0, min_height=0.0, background_color=(0.043, 0.063, 0.086, 1.0), **_pad(0, 8), **_gap(), **_round(0.0))
    for r in t.children(middle): _swap(t, r, ['heading-md'], ['thematic-lg']); ink.put(r, font_size=25.0, **_pad(0, 2), **_gap())
    legs = _only((r for r in t.children(bar) if _kind(t, r) == 'SIVisible'), 'both legs'); _move(t, line, bar)
    ink.put(legs, padding_bottom=3.0); box = t.children(legs)[0]; ink.put(box, background_color=CLEAR, flex_direction='row', align_items='center', **_pad(0, 8), **_round(0.0))
    figures, word = t.children(box); _move(t, word, box, 0); ink.put(word, height=None, margin_bottom=0.0, margin_right=4.0, font_size=11.0, color=(0.54, 0.58, 0.65, 1.0))
    ink.put(figures, height=None, margin_top=0.0, **_pad(0))
    for r in t.children(figures): ink.put(r, font_size=15.0, **_pad(0, 1.5), **_gap())
    ink.save(); t.save(); return True


@patch(GAMEWORLD, 'Match > Tactics during a match: its pages as parts of the same bar')
def tactics_tabs(ctx):
    t = _open(ctx, 'TopBarTacticsButtonGroup'); ink = Inline(ctx, t); group = _only(t.named('ButtonGroup'), 'pages')
    if _data(t, group)['GroupStyle'] != 1: raise Unexpected('another style')
    _set(t, group, GroupStyle=2)                            # FM's row of joined buttons: the page on show filled, a hover on the rest
    _swap(t, group, ['largetabs'])
    pages = t.children(group)
    if len(pages) != 4: raise Unexpected(f'{len(pages)} pages')
    for r in pages: _segment(ink, r, last=r == pages[-1])
    for r in _all(t, group):
        cls = _classes(t, r)
        if _in_tip(t, r): continue
        if _kind(t, r) == 'SIText': ink.put(r, font_size=15.0, white_space='nowrap', flex_shrink=0)
        elif 'margin-right-4' in cls: ink.put(r, width=17.0, height=17.0, margin_right=6.0, flex_shrink=0)
    # FM counts the pages by their place in the group: the frame goes before it
    b = Build(ctx, t); b.uid = UID + 820; _framed(ctx, t, b, ink, group, behind=_parent(t, group), flex_direction='row', **_gap())
    ink.save(); t.save(); return True


@patch(GLOBAL, 'Match > Changes waiting for a break in play: in the bar')
def waiting(ctx):
    t = _open(ctx, 'MatchTacticPendingChanges'); ink = Inline(ctx, t); box = _only(t.named('notifications-toast-default-default'), 'box')
    ink.put(_parent(t, box), width=None, max_width=2000.0, align_items='flex-start')
    row, line, edit, undo = t.children(box)
    _cut(t, line); ink.put(row, padding_left=12.0, padding_right=14.0, border_right_width=1.0, border_right_color=SEAM)
    ink.put(_only(t.named('game-concepts-tactic-primary_medium'), 'icon'), width=20.0, height=20.0)
    what, when = t.named('text'); ink.put(what, font_size=13.0); ink.put(when, font_size=11.0)
    for r in (edit, undo): _segment(ink, r, last=r == undo); ink.put(t.children(r)[0], width=16.0, height=16.0)
    b = Build(ctx, t); b.uid = UID + 860; _framed(ctx, t, b, ink, box, flex_direction='row', width=None, max_width=2000.0, **_pad(0), **_gap())
    ink.save(); t.save(); return True


# ---------------------------------------------------------------- the pages round a match: one row, the club's colour under it
@patch(GAMEWORLD, "Match pages > Header: badge, club and page in one row, the club's colour under it")
def pages_head(ctx):
    t = _open(ctx, 'TopBarMatchFlow'); b = Build(ctx, t); b.uid = UID + 1000; ink = Inline(ctx, t)
    colours = _only((x for x in (Tree(o) for o in load(ctx.src, MATCH).objects if o.type.name == 'MonoBehaviour' and o.peek_name() == 'Scoreboard') if x.named('EFLShared')), 'coloured scoreboard')
    bar, info, back = (_only(t.named(n), n) for n in ('TopBar', 'TeamInfo', 'history-buttons-visible')); setter = t.children(info)[0]
    row, below = _only(t.named('non-phone'), 'words'), _only(t.named('BottomInfo'), 'line below'); title = _only((r for r in t.children(row) if _kind(t, r) == 'SIText'), 'title')
    ink.put(bar, height=45.0, align_items='center'); ink.put(info, height=45.0); ink.put(back, height=33.0, **_gap(0, 6, 0, 6))
    ink.put(setter, width=40.0, height=40.0, max_width=40.0, **_gap(0, 10, 0, 4)); ink.put(t.children(setter)[0], width=40.0, height=40.0)
    # who he plays and in which competition is on every one of these pages already
    _cut(t, below); ink.put(row, flex_direction='row', align_items='center')
    club = b.text(row, 'team.Name', 'body-lg-regular', 'global-text-secondary'); ink.put(club, font_size=18.0, white_space='nowrap', flex_shrink=0, **_gap()); _move(t, club, row, 0)
    line = b.box(row, name='OlrHeadLine', at=1); ink.put(line, width=1.0, height=28.0, background_color=LINE, flex_shrink=0, **_gap(0, 14, 0, 14))
    _swap(t, title, ['thematic-lg'], ['fm-universe-20px']); ink.put(title, font_size=24.0, white_space='nowrap', flex_shrink=0, **_gap())
    strip = _bare(t, colours, _only(colours.named('HomeTeam'), 'colours'), bar, b._id(), [], 'OlrHeadColour'); d = _data(t, strip); f = _fn(d['BindFunction'])
    f['m_argumentBytes'] = list(_swap_arg(bytes(f['m_argumentBytes']), GP_T, b'\x01' + vs(b'team.KitHome.BackgroundColour')))
    d['PrimaryColorDataLink'] = {'m_path': 'team.KitHome.BackgroundColour'}; d['SecondaryColorDataLink'] = {'m_path': 'team.KitHome.ForegroundColour'}
    ink.put(strip, position='absolute', left=-6.0, bottom=-7.0, width=2371.0, height=3.0); _set(t, strip, pickingMode=1)
    ink.put(b.box(strip, name='OlrHeadStrip'), flex_grow=1)
    ink.save(); t.save(); return True
