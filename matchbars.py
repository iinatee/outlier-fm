"""The bars of a match (Nathan, 23 Dec 2026, on twelve match day pictures: "These menus aren't outlier throughout & could each
use an overhaul"; 19:10 "Build all as drawn": Fm Skin/screens/matchday-overhaul/v1, drawing 7).

* The squad bar: one bar for the eleven and the bench, each with the player's face, rating, position in its colour, name and one
  fitness bar. A mood shows only when there is one; goals and assists sit on the picture, cards beside the position.

SIZES. While a match is loaded FM's screen is 3237 x 1355 units on his 21:9 screen (1.063 dots each), not the 2257 x 945 of
the menus, so what is drawn for the menus is 1.434 times as large here (K). At 16:9 a match has about 2409 units.

Every value shown is FM's own, bound by FM; elements that act (the drop-down over a player, the button that folds the bar) are
FM's and keep their places in FM's order. All sizes are written into the templates (pitch.Inline): they cost the style budget
nothing.
"""
import copy
import struct

from engine import ASSET_T, DATA_COLLECTIONS, GAMEWORLD, GP_T, STR_T, patch, vs
from matchday import MATCH
from negotiation import _bare, _kind, _move, _parent, _texts
from overview import Build, _args, _fn, _swap_arg
from pitch import EDGES, GROUND, PICTURE, RING, Inline, _instance
from popup import Unexpected, _cut, _data, _only, _open, _set, _swap

K = 1.434                                                  # a match's units to one of the menus'
UID = 1812000001
CORNERS = ('top_left', 'top_right', 'bottom_left', 'bottom_right')
CLEAR = (0.0, 0.0, 0.0, 0.0)
CONDITION = 'ConditionRangesDataCollectionMatch', 'feacc82869a525744b7f8dfe6d58dcf8'   # FM's steps of a player's condition in a match
POSITIONS = '4e7f228c580c7864f83a2686d0a2e047'             # TacticalPositionAppearanceDataCollection: a position's colour class
RATINGS = b'811fb08fa30b5a94d9649e9000dbb878'                # AverageRatingDataCollection
SINGLE_T = b'SI.VisualScripting.SingleVisualArg'

# the squad bar, for his screen and for 16:9
SQUAD = {'21:9': dict(man=132, sub=104, side=132.0, high=126.0, face=48.0, left=9.0),
         '16:9': dict(man=112, sub=92, side=124.0, high=122.0, face=40.0, left=7.0)}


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
    ink.put(box, position='absolute', bottom=-5.0, width=None, flex_grow=0, **{side: -6.0})
    shown = t.children(box)[0]; inner = t.children(shown)[0]; icon, text = t.children(inner)
    ink.put(inner, flex_direction='row', align_items='center', background_color=(0.043, 0.063, 0.086, 0.92), **_round(9.0), **_pad(1, 4, 1, 3))
    ink.put(icon, width=15.0, height=15.0, margin_right=2.0, flex_shrink=0)
    ink.put(text, font_size=15.0, **_gap(), **_pad(0))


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
    ink.put(info, height=z['high'], background_color=CLEAR, align_items='stretch', justify_content='flex-start', **_pad(9, 6, 0, z['left']))

    # ---- the picture, in the place of FM's shirt. A shout still flashes over it
    top = b.box(info, 'row-direction-normal', name='OlrSquadTop'); ink.put(top, height=z['face'], flex_shrink=0, align_items='stretch', justify_content='flex-start')
    _move(t, faces, top); ink.put(faces, width=z['face'], height=z['face'], flex_shrink=0)
    ink.put(shirt, width=z['face'], height=z['face'])
    kit = _only((r for r in t.children(shirt) if _kind(t, r) == 'FMTacticsShirt'), 'kit')
    pic = _instance(t, shirt, _only((r for r in t.children(faces) if t.refs[r]['data'].get('m_TemplateAlias')), 'shout'), *PICTURE, b._id(), ['thumbnails-alt-person-picture-property-1-32px'])
    _move(t, pic, shirt, 0); _cut(t, kit)
    ink.put(pic, width=z['face'], height=z['face'], max_width=z['face'], max_height=z['face'], flex_shrink=0, background_color=GROUND, **_edge(1.5, RING), **_round(z['face'] / 2))
    for box, side in ((goals, 'right'), (assists, 'left')): _move(t, box, faces); _count(t, box, ink, side)

    # ---- beside it: the rating, a mood, an injury; under them the position, on for another, cards
    side = b.box(top, name='OlrSquadSide'); ink.put(side, flex_grow=1, flex_shrink=1, justify_content='center', margin_left=8.0)
    first, second = (b.box(side, 'row-direction-normal', name='OlrSquad' + n) for n in ('Rated', 'Placed'))
    for r in (first, second): ink.put(r, align_items='center', justify_content='flex-start', flex_shrink=0)
    ink.put(first, height=25.0); ink.put(second, height=23.0)
    def player(parent, name):
        """there for a player on the pitch, not for the bench"""
        r = _bare(t, t, on, parent, b._id(), [], name); _set(t, r, InvertDirectBinding=1)
        _data(t, r)['Binding']['m_direct']['Path']['m_path'] = 'playerinfo.IsSub'; return r
    played = player(first, 'OlrSquadRating'); _move(t, rating, played)
    ink.put(played, margin_right=3.0, flex_shrink=0)
    ink.put(rating, width=None, min_width=0.0, max_width=80.0, height=25.0, background_color=CLEAR, align_items='flex-start', **_edge(0.0), **_pad(0), **_gap())
    f = _fn(_data(t, rating)['BindFunction']); f['m_argumentBytes'] = list(_swap_arg(bytes(f['m_argumentBytes']), STR_T, b'\x01' + vs(b'OlrTextStyle')))
    figure = t.children(rating)[0]; _swap(t, figure, ['body-sm-strong'], ['condensed-sm-strong', 'olr-sq-rate']); ink.put(figure, font_size=24.0, **_gap(), **_pad(0))
    _move(t, mood, first); face = _only((r for r in t.children(mood) if _kind(t, r) == 'SIImage'), 'mood'); t.add_class(face, 'olr-sq-mood')
    ink.put(mood, margin_right=2.0, flex_shrink=0); ink.put(face, width=19.0, height=19.0)
    # FM's heart gives way to the bar; what it alone could say, that a player can't go on, stays
    _move(t, switch, first); ink.put(switch, flex_shrink=0)
    fit = b.box(switch, name='OlrSquadFit', at=0)
    _move(t, heart, fit); hurt = b.count(fit, 'playerinfo.Condition', 4, 0, 'flex-no-shrink-class', inner=())
    _move(t, heart, hurt[0])
    for r in (heart, _only(t.named('IncidentImage'), 'injury')): ink.put(r, width=19.0, height=19.0, **_gap())

    who = _bare(t, t, swapped, second, b._id(), [], 'OlrSquadPlace')
    pill = _bare(t, t, rating, player(who, 'OlrSquadPill'), b._id(), [], 'OlrSquadPillColour')
    f = _fn(_data(t, pill)['BindFunction']); a = bytes(f['m_argumentBytes'])
    a = _swap_arg(a, ASSET_T, _payload(a, ASSET_T).replace(RATINGS, POSITIONS.encode())); a = _swap_arg(a, STR_T, b'\x01' + vs(b'ColourOnlyBG'))
    f['m_argumentBytes'] = list(_swap_arg(a, GP_T, b'\x01' + vs(b'tactic.PositionFromTeamSelectionIndex.Position')))
    ink.put(pill, height=21.0, justify_content='center', align_items='center', margin_right=4.0, **_round(5.0), **_pad(0, 6))
    _move(t, place, pill); ink.put(place, font_size=16.0, flex_grow=0, **_gap(), **_pad(0))
    for r, wide in ((on, 17.0), (yellow, 15.0), (red, 15.0)):
        _move(t, r, second); ink.put(r, width=None, flex_grow=0, flex_shrink=0, margin_right=2.0); ink.put(t.children(r)[0], width=wide, height=wide)

    # ---- the name; a mood that changes shows in words in its place for a moment, as FM does it
    _move(t, named, info); ink.put(named, height=24.0, flex_shrink=0, margin_top=7.0, justify_content='flex-start')
    _move(t, name, named, 0); _swap(t, name, ['condensed-sm-strong', 'content-ellipsis'], ['body-language-morph-rest']); _set(t, name, SquashToFit=1)
    ink.put(name, font_size=19.5, flex_grow=1, flex_shrink=1, text_align='middle-left', **_gap(), **_pad(0)); t.add_class(name, 'condensed-sm-strong')

    # ---- how fit he is
    track = _bare(t, bar, _only((r for r in bar.refs if _kind(bar, r) == 'SIProgressBar'), 'bar'), info, b._id(), [], 'OlrSquadFitness')
    f = _fn(_data(t, track)['BindFunction']); a = bytes(f['m_argumentBytes'])
    a = _swap_arg(a, ASSET_T, _payload(a, ASSET_T).replace(b'af0079def5c62d04b9c1055e01f9512f', CONDITION[1].encode()))
    a = _swap_arg(a, SINGLE_T, struct.pack('<f', 100.0), 1); f['m_argumentBytes'] = list(_swap_arg(a, GP_T, b'\x01' + vs(b'playerinfo.Condition')))
    ink.put(track, width=None, height=8.0, align_self='stretch', flex_shrink=0, margin_top=6.0, margin_right=4.0)

    _cut(t, head); _cut(t, foot); ink.save(); t.save(); return True



# ---------------------------------------------------------------- the squad bar: its left end, and the bar
@patch(GAMEWORLD, 'Match > Squad bar: subs and stops left in words')
def squad_side(ctx):
    z = SQUAD[ctx.aspect]; t = _open(ctx, 'SquadOverviewSidebar'); b = Build(ctx, t); b.uid = UID + 500; ink = Inline(ctx, t)
    side = _only(t.named('SquadInfoSidebar'), 'left end'); fold = _only(t.named('SIButton_Collapse'), 'fold button'); subs = _only(t.named('Subs'), 'subs')
    head, group = _parent(t, fold), t.children(subs)[0]
    ink.put(side, width=z['side'], height=z['high'], justify_content='flex-start')
    ink.put(head, height=36.0, max_height=36.0, background_color=CLEAR); _swap(t, head, ['background-color-layout-ui-tiles-interaction-surface-dark-default'])
    arrow, word = _only(t.named('ui-concepts-maximise_small'), 'arrow'), _only((r for r, d in _texts(t) if d['DebugDisplay'] == 'Squad'), 'heading')
    ink.put(fold, justify_content='flex-start', **_pad(6, 8, 0, 14)); _move(t, arrow, fold)
    ink.put(word, font_size=20.0, flex_grow=0, margin_left=0.0, margin_right=5.0); ink.put(arrow, width=16.0, height=16.0)
    ink.put(subs, justify_content='flex-start', flex_grow=0, **_pad(2, 12, 0, 14)); ink.put(group, align_items='stretch', justify_content='flex-start')
    for total, left, label, name in (('TotalSubsAllowed', 'SubsRemaining', 'Subs left', 'OlrSubsLeft'), ('TotalStoppagesAllowed', 'StoppagesRemaining', 'Stops left', 'OlrStopsLeft')):
        old = _reads(t, 'match.Tactic.' + left); line = _parent(t, old); cell = _parent(t, line)
        for k in t.children(cell):
            if k != line: _cut(t, k)                        # the dashes under it say the same number again
        _data(t, line)['name'] = name; ink.put(cell, **_pad(0), **_gap()); ink.put(line, height=24.0, align_items='center', justify_content='space-between', margin_bottom=0.0)
        said, count = b.words(line, label, 'condensed-sm-regular', 'global-text-secondary'), b.text(line, 'match.Tactic.' + left, 'condensed-sm-strong')
        for r in (said, count): ink.put(r, font_size=18.0, white_space='nowrap', flex_shrink=0)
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
    s[0]['PredefinedSize'] = z['side'] + 11.0 * z['man'] + 4; s[1]['Margin'] = 0.0
    high = z['high'] + 2
    ink.put(team, height=high, border_top_right_radius=0.0, border_bottom_right_radius=0.0, border_right_width=0.0)
    ink.put(bench, height=high, margin_left=0.0, border_top_left_radius=0.0, border_bottom_left_radius=0.0, border_left_width=1.5)
    ink.put(_only(t.named('ListContainer'), 'list'), background_color=CLEAR)
    ink.save(); t.save(); return True
