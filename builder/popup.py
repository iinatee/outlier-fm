"""The player pop-up (FM's hover card, opened from the small icon beside a player's name), tidied: the thread "Tidy up the player
pop-up", the drawing the owner approved on 22 Dec 2026. Imported at the end of patches.py. The tiles' places are TIP_PLAN's
(patches.player_card_layouts); the form rows are patches.form_card's; styles are in cards.uss, though most of what is here is set
with FM's own layout classes, which cost the skin nothing. The data panel under the tiles is the plugin's (Hover.cs).

What each part does is in its patch below. Two rules run through all of them:
 * nothing is left blank: a line that has nothing to say for a player isn't there;
 * a UXML attribute only counts when its `_UxmlAttributeFlags` is 1, so every property set here gets its flag as well. And
   values FM wrote into the template itself (its inline sheet) beat every class: _plain takes them off.
"""
import copy

from engine import GAMEWORLD, GLOBAL, Tree, patch, path_vf_arg, retarget
from menus import _dash, _label
from negotiation import _bare, _box, _copy, _kind, _map, _parent, _text_of, _texts
from rework import _move

HEADING = ['tile-title-color', 'condensed-xs-regular']          # as the tiles' own titles: accent colour, in capitals
RULE = 'layout-divider-solid-horizontal'
LABEL_ROW = 'row-direction-normal align-items-center justify-content-space-between align-self-stretch'.split()
SMALL = ['body-sm', 'global-text-secondary', 'sitext-hover-cursor']
FIGURE = ['body-md-strong', 'white', 'sitext-hover-cursor']


class Unexpected(Exception):
    """the template isn't the one a patch was written for: engine.run logs a SKIP, and as nothing was saved, FM's stays"""


def _open(ctx, name):
    t = ctx.tree(name)
    if t is None: raise Unexpected(f'no {name}')
    return t


def _only(found, what):
    found = list(found)
    if len(found) != 1: raise Unexpected(f'{what} found {len(found)} times')
    return found[0]


def _data(t, rid): return t.sd(t.refs[rid])['data']
def _classes(t, rid): return t.refs[rid]['data'].get('m_Classes') or []
def _dress(t, rid, classes): t.refs[rid]['data']['m_Classes'] = list(classes)
def _shown(t, words): return [rid for rid, d in _texts(t) if d.get('DebugDisplay') == words]
def _instances(t, alias): return [rid for rid, r in t.refs.items() if (r.get('data') or {}).get('m_TemplateAlias') == alias]


def _swap(t, rid, old, new=()):
    """classes old off, new on"""
    have = _classes(t, rid)
    if any(c not in have for c in old): raise Unexpected(f'{have} without {old}')
    _dress(t, rid, [c for c in have if c not in old] + [c for c in new if c not in have])


def _set(t, rid, **props):
    d = _data(t, rid)
    for k, v in props.items():
        if k not in d: raise Unexpected(f'{_kind(t, rid)} has no {k}')
        d[k] = v; d[k + '_UxmlAttributeFlags'] = 1


def _plain(t, *rids):
    """without the values FM wrote straight into these elements, which no class can beat"""
    for r in rids:
        if t.refs[r]['data'].get('m_RuleIndex', -1) < 0: raise Unexpected(f'nothing written into {_data(t, r).get("name")}')
        t.refs[r]['data']['m_RuleIndex'] = -1


def _under(t, rid):
    out = [rid]
    for k in t.children(rid): out += _under(t, k)
    return out


def _bound_to(t, path):
    rid = _text_of(t, path)
    if rid is None: raise Unexpected(f'no text for {path}')
    return rid


def _asks(t, rid, path):
    """whether the element's own Binding is a function that reads path"""
    b = (_data(t, rid).get('Binding') or {}).get('m_visualFunction')
    return bool(b) and path.encode() in bytes(b['m_inputs']['m_variable']['m_argumentBytes'])


def _cut(t, rid):
    """take an element and everything in it out of the template"""
    kids = t.refs[_parent(t, rid)]['data']['m_Children']; kids.remove({'rid': rid})
    gone = set()
    for r in _under(t, rid):
        d = t.refs[r]['data']; gone.add(r)
        if 'm_SerializedData' in d: gone.add(d['m_SerializedData']['rid'])
        else: gone |= {x['rid'] for x in t.R if (x.get('data') or {}).get('uxmlAssetId') == d['m_Id']}      # one of a ComponentElement's components
        gone |= {o['m_SerializedData']['rid'] for o in d.get('m_SerializedDataOverride') or []}
    t.R[:] = [r for r in t.R if r['rid'] not in gone]
    for g in gone: t.refs.pop(g, None)


def _heading(t, rid):
    _dress(t, rid, HEADING); _set(t, rid, TextCase=1)


# ---------------------------------------------------------------- the card itself
@patch(GAMEWORLD, 'Player pop-up: no tile menus')
def fixed_tiles(ctx):
    """Every tile's title carried FM's small arrow, the menu that swaps the tile for another: of no use on a card that goes
    away with the mouse. FM's own switch for it (IsCustomisable, off in 24 of its templates), on both of the card's grids."""
    t = _open(ctx, 'PlayerReportPreviewTooltipContent')
    grids = [r for r in t.refs if _kind(t, r) == 'ScalableBindableGridLayoutElement']
    if len(grids) != 2: raise Unexpected(f'{len(grids)} grids')
    for g in grids: _set(t, g, IsCustomisable=0)
    t.save(); return 'tile menus off'


@patch(GLOBAL, 'Player pop-up: the banner fills its tile, names in plain white')
def banner(ctx):
    """FM's banner is 138 units high in a slot of 146, and its tint ends 8 above its foot: a strip of the tile showed under it and
    the picture hung above that. The banner takes the slot's height and the picture stands on its lower edge. The player's name
    and club had the colours FM gives to links in running text (yellow and orange over a club's tint); FM's own switch turns
    those off here."""
    t = _open(ctx, 'report-player-banner-tooltip')
    root = _only((r for r in t.refs if _kind(t, r) == 'BindingExpect' and _parent(t, r) not in t.refs
                  or _kind(t, r) == 'BindingExpect' and _kind(t, _parent(t, r)) == 'UXML'), 'banner root')
    scope = _only(t.children(root), 'banner scope'); tint = _only(t.children(scope), 'banner tint')
    if _kind(t, tint) != 'SIGradient': raise Unexpected('no tint')
    row = _only((k for k in t.children(tint) if 'row-direction-normal' in _classes(t, k)), 'banner row')
    picture = _parent(t, _only(_instances(t, 'PersonPicture'), 'picture'))
    if _parent(t, picture) != row: raise Unexpected('picture elsewhere')
    for r in (root, scope, row): t.add_class(r, 'flex-grow-class')
    t.add_class(picture, 'justify-content-end'); _plain(t, tint)
    names = [_bound_to(t, 'person.Name')] + [r for r, d in _texts(t) if d['TextBinding']['m_direct']['Path']['m_path'] == 'club.Name']
    if len(names) != 3: raise Unexpected(f'{len(names)} names')
    for r in names: _set(t, r, IgnoreEmbeddedDataStyling=1)
    t.save(); return 'fills its tile, %d names' % len(names)


@patch(GLOBAL, 'Tiles that open a page: an arrow after the title')
def open_arrow(ctx):
    """The owner 22 Dec: "Tiles that you can interact with should be visually different than others". FM's own small arrow (the one
    after "See all news") stands behind the title in the one frame all of FM's tiles share. It is out of the layout, by a class
    of FM's, until a sheet shows it: so far the player pop-up's (cards.uss, .olr-tip .olr-go), where every tile opens a page and
    every panel that doesn't is a block, which has no such frame. For the rest of the game: 1,198 of FM's 1,250 uses of the
    frame give its button something to do; the 52 others (Top Fixtures, Data Hub, agent report ...) would need a class."""
    t = _open(ctx, 'tile-figma-base-template')
    title = _only(t.named('title-text'), 'title'); scroller = _parent(t, title); frame = _parent(t, scroller)
    if _kind(t, scroller) != 'AutoScroller' or 'tile-title-frame' not in _classes(t, frame) or t.children(frame)[-1] != scroller:
        raise Unexpected('title frame')
    _box(t, frame, ['ui-concepts-chevron-right_small', 'align-self-centre', 'no-icon', 'olr-go'], 'OlrGo', 1760005001)
    t.save(); return 'arrow ready'


# ---------------------------------------------------------------- attributes
@patch(GAMEWORLD, 'Player pop-up: attributes, traits and info as one panel')
def attributes(ctx):
    """FM's block: Technical and Set Pieces | Mental | Physical (a goalkeeper's: Goalkeeping | Mental | Physical, Technical) and
    the Info column. One panel, with FM's thin upright line between the parts instead of a box round each. All headings
    alike. The one-line sections "Goalkeeping" and "Outfield" lose their heading: "Goalkeeper Rating 3 / 10" is a row under the
    physical attributes. An outfielder's traits are listed by name in the space that leaves (a goalkeeper has no such space and
    keeps FM's count, in Info). Info's feet stand at the foot of the column, their bars as wide as it is (FM's 132 units)."""
    t = _open(ctx, 'PlayerAttributesTooltipBlock'); src = _open(ctx, 'PlayerTraitsTooltipBlock'); stats = _open(ctx, 'CareerStatsTile_2x2')
    upright = _only(_instances(t, 'layout-divider-solid-vertical'), 'upright line')
    rule = next(r for r in _instances(t, RULE) if 'margin-bottom-2' in _classes(t, r))
    # the panel had no space at its foot, and the lines ended 8 above it
    _swap(t, _only(t.named('Content'), 'panel'), ['padding-bottom-global-padding-none']); _swap(t, upright, ['margin-bottom-global-gap-regular'])
    # the columns
    for side in ('Outfielder', 'Goalkeeper'):
        row = _only((r for r in t.named(side) if 'row-direction-normal' in _classes(t, r)), side)
        cols = t.children(row)
        if len(cols) != 3: raise Unexpected(f'{side}: {len(cols)} columns')
        for c in cols: t.add_class(c, 'align-self-stretch')
        t.add_class(cols[0], 'justify-content-space-between')
        for at in (1, 3):
            _copy(t, t, upright, row, 1760000001, ['align-self-stretch', 'margin-right-global-gap-large'], at)
    # one-line sections: a row like the attributes'
    for path in ('player.GoalkeepingRating', 'player.OutfieldRating'):
        box = _only(t.children(_only((r for r in t.refs if _kind(t, r) == 'SIVisible' and _asks(t, r, path)), path)), path)
        head, line, row = t.children(box); label, value = t.children(row)
        _cut(t, head); _cut(t, line)
        _dress(t, row, ['attributes-row-number', 'row-direction-normal', 'align-items-center', 'justify-content-space-between', 'height-20px'])
        _dress(t, label, ['margin-left-4']); _dress(t, value, ['row-direction-normal', 'margin-right-4'])
        _dress(t, _only(t.children(value), 'rating'), ['body-md', 'content-no-wrap', 'align-self-center-class'])
        if path == 'player.GoalkeepingRating': physical = _parent(t, _parent(t, _parent(t, box)))
        else: _plain(t, row)
    heads = [r for w in ('Technical', 'Set Pieces', 'Mental', 'Physical', 'Goalkeeping', '[Info]', '[Footedness]') for r in _shown(t, w)]
    if len(heads) != 10: raise Unexpected(f'{len(heads)} headings')
    for r in heads: _heading(t, r)
    # an outfielder's traits
    if 'flex-basis-0' not in _classes(t, physical) or len(t.children(physical)) != 1: raise Unexpected('physical column')
    real = _only(t.named('SIVisible_IsNotFantasy'), 'not a fantasy draft')
    box = _bare(t, t, real, physical, 1760000011, ['flex-grow-class', 'flex-basis-0', 'align-self-stretch', 'overflow-hidden', 'margin-top-10'], 'OlrTipTraits')
    _heading(t, _copy(t, src, _only(src.named('title-text-hidden'), 'traits title'), box, 1760000021))
    _copy(t, t, rule, box, 1760000031)
    names = _copy(t, src, _only(src.named('TraitsVisibleSwitch'), 'traits list'), box, 1760000041)
    lists = _only((r for r in _under(t, names) if _kind(t, r) == 'StreamedObjectList'), 'traits list')
    if _data(t, lists)['Binding']['m_direct']['Path']['m_path'] != 'PlayerTraits': raise Unexpected('traits elsewhere')
    _data(t, lists)['Binding']['m_direct']['Path']['m_path'] = 'player.PlayerTraits'
    for r in _under(t, names):
        if _kind(t, r) == 'SIText': _swap(t, r, ['body-md'], ['body-sm', 'margin-left-8'])
    # Info
    info = _only(t.named('RightBlock'), 'Info'); _dress(t, info, ['column-direction-normal', 'flex-no-shrink-class', 'align-self-stretch'])
    title = _shown(t, '[Info]')[0]; _plain(t, title); _swap(t, _parent(t, title), ['margin-bottom-6'])
    facts, line, feet, rest = t.children(info)[1:]
    if _data(t, facts)['name'] != 'InfoBlock' or _data(t, feet)['name'] != 'FootednessBlock' or rest != real: raise Unexpected('Info')
    t.add_class(facts, 'flex-grow-class'); _cut(t, line)
    for w in ('[Height]', '[Reputation]', '[Personality]'): _swap(t, _only(_shown(t, w), w), ['margin-bottom-4'], ['margin-bottom-2'])
    title = _shown(t, '[Footedness]')[0]; frame = _parent(t, title)
    _dress(t, frame, ['align-self-stretch']); _copy(t, t, rule, frame, 1760000061, ['layout-layout-divider-solid-horizontal', 'margin-bottom-8'], 1)
    _swap(t, _only((r for r in t.children(frame) if _kind(t, r) == 'ComponentElement'), 'feet'), ['align-self-start'], ['align-self-stretch'])
    _swap(t, _parent(t, _only(t.named('SIStepper-LeftFoot'), 'left foot')), ['margin-bottom-global-gap-small'], ['margin-bottom-12'])
    # a goalkeeper's traits, as a count
    keeper = _bare(t, stats, _only(stats.named('VisibleCleanSheets'), 'goalkeepers only'), real, 1760000071, ['align-self-stretch'], 'OlrTipKeeperTraits')
    if _data(t, keeper)['Binding']['m_direct']['Path']['m_path'].lower() != 'player.isgoalkeeper': raise Unexpected('goalkeepers only')
    for r in t.children(real)[:2]: _move(t, r, keeper)
    _dress(t, _only(t.named('TraitsBlock'), 'traits count'), ['row-direction-normal', 'align-items-center', 'align-self-stretch'])
    t.save(); return 'one panel, traits by name'


@patch(GLOBAL, 'Player pop-up: trait names at 12 px')
def trait_row(ctx):
    """FM calls the row PlayerTraitsRow12px and writes it at 14: the longer names took two lines each. Only the trait lists of
    this card and of FM's own traits pop-up use it."""
    t = _open(ctx, 'PlayerTraitsRow12px'); _swap(t, _only(t.named('TraitsText'), 'trait name'), ['body-md'], ['body-sm'])
    t.save(); return 'body-sm'


# ---------------------------------------------------------------- positional ability
@patch(GAMEWORLD, 'Player pop-up: best roles always shown')
def roles_in_reach(ctx):
    """The two best roles were blank when the card was opened from Outlier's icon: FM's block asks for the manager and the team
    of the page it is on, and there they aren't handed down. It takes them from the game itself now, as the card's hidden role
    table does (patches.player_card_bindings), which works from both icons."""
    t = _open(ctx, 'PlayerPositionalAbilityTooltipBlock')
    scope = _only((r for r in t.refs if _kind(t, r) == 'BindingRemapper'), 'scope'); maps = _data(t, scope)['Mappings']
    team = _only((m for m in maps if m['from'] == 'team' and m['to']['m_path'] == 'human.team'), 'team')
    team['to']['m_path'] = 'game.GameCurrentManager.team'
    for name, path in (('human', 'game.GameCurrentManager'), ('report', 'Player.PlayerReportForContextTeam'),
                       ('selectedpositionmask', 'Player.BestPositionMask'), ('inpossession', 'const.True')):
        maps.append({'m_serialisedType': 0, 'from': name, 'to': {'m_path': path}, 'type': {'id': 0}})
    t.save(); return '%d names handed down' % len(maps)


PITCH_UP = 18.0          # how far the small pitch (42 high) stands above the position's two lines (24 and 18), to end over the second


@patch(GAMEWORLD, 'Player pop-up: position in full')
def position_words(ctx):
    """ "Defender/Wing-Back (Rig... (+0)": the position's words get a line of their own at 12 px. The number of other positions
    stands beside the short form, and only when there are any. The words have the whole width: the small pitch, which they ran over
    ("Defensive Midfielder, Midfielder (Centre)", 27 Dec), stands above their line, up beside the heading. Longer ones still are
    drawn narrower."""
    from pitch import Inline      # which has this module's tools itself
    t = _open(ctx, 'PlayerPositionalAbilityTile_4x2_Content'); a = _open(ctx, 'PlayerAttributesTooltipBlock')
    short, words, more = (_only(_shown(t, w), w) for w in ('LM', 'Striker (C)', '(+3)'))
    top = _parent(t, short); row = _parent(t, _parent(t, _parent(t, top)))
    if _classes(t, row) != ['row-direction-normal']: raise Unexpected('position row')
    t.add_class(row, 'justify-content-space-between')
    _dress(t, words, SMALL + ['content-no-wrap'])
    some = _only((r for r in a.refs if _kind(a, r) == 'SIVisible' and _asks(a, r, 'player.GoalkeepingRating')), 'more than none')
    box = _bare(t, a, some, top, 1760001001, ['margin-left-8'], 'OlrMorePositions')
    v = _data(t, box)['Binding']['m_visualFunction']['m_inputs']['m_variable']
    v['m_argumentBytes'] = list(retarget(bytes(v['m_argumentBytes']), 'Player.CompetentPositionsListCount'))
    _move(t, more, box); _dress(t, more, SMALL)
    ink = Inline(ctx, t); said = _parent(t, top); small = _only((r for r in t.refs if _kind(t, r) and 'tactics-accent-pitch-container-positional-ability' in _classes(t, r)), 'small pitch')
    if _parent(t, small) != row or _parent(t, said) != t.children(row)[0]: raise Unexpected('beside the pitch')
    ink.put(small, position='absolute', right=0.0, top=-PITCH_UP)
    for r in (said, words): ink.put(r, flex_grow=1, flex_shrink=1, flex_basis=0.0, min_width=0.0)
    t.add_class(words, WHOLE); _set(t, words, SquashToFit=1); ink.save()
    t.save(); return 'words in full, other positions beside the short form'


# ---------------------------------------------------------------- the small tiles: icon and headline, a line, two rows
HEADLINE = ['row-direction-normal', 'align-items-center', 'align-self-stretch', 'flex-no-shrink-class']
WORDS = ['tifo-h', 'width-88px', 'sitext-hover-cursor']     # a set width, as UI Toolkit only breaks lines to one ("Very Unhappy")
LINE = ['tifo-dm']
WHOLE = 'olr-fin-whole'          # rework.uss: one line, drawn narrower from the left (with FM's SquashToFit)


@patch(GAMEWORLD, 'Player pop-up: Career Stats in the small tiles\' pattern')
def career(ctx):
    """Clubs beside their icon, then appearances and goals (a goalkeeper's clean sheets) as label and figure on a line each."""
    t = _open(ctx, 'CareerStatsTile_2x2'); dash, dr = _dash(ctx.other(GLOBAL))
    if not dash: raise Unexpected('no source for a label')
    icon = _only(t.named('ClubIcon'), 'club icon'); left = _parent(t, icon); head = _parent(t, left)
    if _parent(t, _parent(t, _bound_to(t, 'Player.PlayerCareerClubCount'))) != head: raise Unexpected('clubs elsewhere')
    _swap(t, icon, ['margin-bottom-global-gap-small']); _dress(t, left, ['margin-right-4']); _dress(t, head, HEADLINE)
    boxes = []
    for path in ('player.TotalCareerLeagueAppearances', 'player.TotalCareerLeagueGoals', 'Player.TotalCareerLeagueCleanSheets'):
        value = _bound_to(t, path); box = _parent(t, value); boxes.append(box)
        label = _only((k for k in t.children(box) if _kind(t, k) == 'SIText' and k != value), 'label of ' + path)
        _dress(t, box, LABEL_ROW); _dress(t, label, SMALL); _dress(t, value, FIGURE); _plain(t, box)
        if not path.endswith('CleanSheets'): _plain(t, label)
        if path.endswith('CleanSheets'):               # FM's label is "Cln"
            _cut(t, label); full = _label(t, dash, dr, box, 1760002001, 'Clean Sheets', SMALL); _move(t, full, box, 0)
    t.add_class(boxes[0], 'margin-bottom-4')
    rows = _parent(t, boxes[0])
    if _classes(t, rows) != ['row-direction-normal']: raise Unexpected('rows')
    _dress(t, rows, ['align-self-stretch']); _plain(t, rows, head, _parent(t, head))
    t.save(); return 'icon and clubs, two rows'


PRESS = 130628061                                                                                        # what a tile does when pressed, in all of FM's tiles
CAREER, CAREER_IN_MATCH = b'8f1483f0f4303f242aab1cbda0835b34', b'fd3ca97c96f347379f01c601d6f17438'       # CareerStatsCard, a page; CareerStatsInMatchCard, a card with a cross


def _pressed(t, name):                     # it is written over the frame's button, so no element of the tile's own holds it
    return _only((d for d in (r.get('data') or {} for r in t.R) if d.get('uxmlAssetId') == PRESS and 'Events' in d), 'the press of ' + name)


@patch(GAMEWORLD, 'Player pop-up: Career Stats opens its card in a match')
def career_in_match(ctx):
    """FM has two for a career: a page, and for a match a card with a cross. Its wide tile picks by game.IsViewingMatch, the small
one, which the pop-up holds, always opens the page, and that has no way out over a match. So the small one gets the wide one's press."""
    t, wide = _open(ctx, 'CareerStatsTile_2x2'), _open(ctx, 'CareerStatsTile_4x2')
    to, by = _pressed(t, 'the small tile'), _pressed(wide, 'the wide tile')
    was, new = bytes(to['Events']['m_bytes']), bytes(by['Events']['m_bytes'])
    if CAREER not in was or CAREER_IN_MATCH in was: raise Unexpected('the small tile opens something else')
    if not (b'game.IsViewingMatch' in new and 0 < new.find(CAREER_IN_MATCH) < new.find(CAREER)): raise Unexpected('the wide tile opens something else')
    to['Events'] = {'m_bytes': list(new)}; to['Events_UxmlAttributeFlags'] = 1
    t.save(); return "the wide tile's press"


SEASON_UP, SEASON_ROW = 8.0, 18.4      # the headings that much nearer the title; a row (20 before), at 21:9 and FM's usual size 28 dots. Of the 114 units: 20 headings, 74 four rows
# and no sliver of a fifth, 20 the total


@patch(GAMEWORLD, 'Player pop-up: Season Stats has room for four competitions')
def season(ctx):
    """FM's tile had 106 units for headings (24), rows and total (22), which is three rows of 20: a fourth competition stood behind the total, and the
rows didn't add up to it (owner's picture, 2 Jan 2027: 19 starts in three rows, 22 in the total). The tables are in a template of their
own that the profile's larger tiles hold too, so the small tile gets its own copy of it, a little closer set; the larger ones stay."""
    from pitch import Inline
    t, src = _open(ctx, 'PlayerSeasonStatsTile_4x2'), _open(ctx, 'PlayerSeasonStatsTileTables')
    top = _only((r for r in src.refs if _kind(src, r) == 'BindingExpect'), 'tables'); held = _instances(t, 'PlayerSeasonStatsTileTables')
    if len(held) != 2: raise Unexpected(f'the tables are held {len(held)} times')
    if any(src.refs[r]['data'].get('m_RuleIndex', -1) >= 0 for r in _under(src, top)): raise Unexpected('values written into the tables')      # a copy leaves those out
    ink = Inline(ctx, t)
    for n, inst in enumerate(held):
        parent = _parent(t, inst); at = t.children(parent).index(inst); new = _copy(t, src, top, parent, 1760002101 + 10 * n, at=at)
        _cut(t, inst); ink.put(new, margin_top=-SEASON_UP)
        tables = [r for r in _under(t, new) if _kind(t, r) == 'StreamedTable']
        if sorted(_data(t, r)['name'] for r in tables) != ['Goalkeeper', 'Outfield'] or any(_data(t, r)['FixedElementSize'] != 20.0 for r in tables): raise Unexpected('other tables')
        for r in tables: _set(t, r, FixedElementSize=SEASON_ROW); t.add_class(r, 'table-header-height-20px')      # FM's own class
    ink.save(); t.save(); return f'rows of {SEASON_ROW}, headings {SEASON_UP:.0f} up'


@patch(GAMEWORLD, 'Player pop-up: Happiness in the small tiles\' pattern')
def happiness(ctx):
    """The mood beside its face, then the numbers of positives and negatives, white at the right. (This one is a block, whose
    title stands 4 units higher than a tile's: the headline comes down by as much, level with its neighbours.)"""
    t = _open(ctx, 'PlayerHappinessTile_2x2_Content')
    face = _only((r for r in t.refs if _kind(t, r) == 'SIImage'), 'face'); head = _parent(t, face)
    mood = _only((k for k in t.children(head) if _kind(t, k) == 'SIText'), 'mood')
    line = _only(_instances(t, RULE), 'line')
    _dress(t, head, HEADLINE + ['margin-top-4']); _dress(t, face, ['game-concepts-size-medium', 'margin-right-8']); _dress(t, mood, WORDS); _dress(t, line, LINE)
    good, bad = (_parent(t, _only(_shown(t, w), w)) for w in ('Positives', 'Negatives'))
    for r in (good, bad): t.add_class(r, 'align-items-center')
    t.add_class(good, 'margin-bottom-4')
    if ctx.aspect == '16:9':      # "Very Happy" took two lines, and the last row ran out of the tile
        from pitch import Inline
        ink = Inline(ctx, t); ink.put(mood, font_size=15.0); ink.save()
    n = 0
    for rid, d in _texts(t):
        if d['TextBinding']['m_direct']['Path']['m_path'] in ('HappinessPositivesCount', 'HappinessNegativesCount'): _dress(t, rid, FIGURE); n += 1
    if n != 4: raise Unexpected(f'{n} counts')
    t.save(); return 'face and mood, two rows'


@patch(GAMEWORLD, 'Player pop-up: Happiness counts always shown')
def happiness_in_reach(ctx):
    """The two counts were blank when the card was opened from Outlier's icon, for the same reason as the best roles: FM looks
    at whether the page's team is a club. The manager's team is handed to the block here."""
    t = _open(ctx, 'PlayerHappinessTooltipBlock'); src = _open(ctx, 'PlayerPositionalAbilityTooltipBlock')
    block = _only(_instances(t, 'block-figma-base-template'), 'block'); root = _parent(t, block)
    team = next(m for m in _data(src, _only((r for r in src.refs if _kind(src, r) == 'BindingRemapper'), 'scope'))['Mappings'] if m['from'] == 'team')
    scope = _bare(t, src, _only((r for r in src.refs if _kind(src, r) == 'BindingRemapper'), 'scope'), root, 1760003001, ['flex-grow-class'], 'OlrTeam')
    _map(t, scope, 'team', 'game.GameCurrentManager.team', team['type']['id'])
    _move(t, block, scope)
    t.save(); return 'team handed down'


def _reads(t, rid, was, path):
    """the text shows another of FM's values, by the same function and with the same colour"""
    v = _data(t, rid)['TextBinding']['m_visualFunction']['m_inputs']['m_variable']; old, b = path_vf_arg(was), bytes(v['m_argumentBytes'])
    if b.count(old) != 1: raise Unexpected(f'{was} read {b.count(old)} times')
    v['m_argumentBytes'] = list(b.replace(old, path_vf_arg(path)))


@patch(GAMEWORLD, 'Player pop-up: Fitness in the small tiles\' pattern')
def fitness(ctx):
    """The condition beside its icon; under the line how fit the player is for a match and the risk of an injury, in FM's words and
    colour for it. For an injured player: how long they are out beside the icon, in FM's short form, and the injury under the line,
    as wide as the tile. How fit for a match is FM's word for the sharpness, on one line: FM's comment, which stood there, can be a
    sentence of four lines ("Needs match practice if is to be ready for the new season", as FM writes it), and ran over the risk
    and out of the tile. (Until 0.30 the injury was the headline: "A moderate knee ligament sprain" took five lines there, and
    "Expected to return in ..." ran out of the tile. The owner 25 Dec: "it should display the injury and duration out for".)"""
    t = _open(ctx, 'PlayerFitnessTile_2x2'); more = _open(ctx, 'PlayerConditionTooltipBlock'); port = _open(ctx, 'PortalPlayerReportFitnessBlock'); dash, dr = _dash(ctx.other(GLOBAL))
    if not dash: raise Unexpected('no source for a label')
    icon = _only(_instances(t, 'scaling-icons-condition-medium'), 'icon'); frame = _parent(t, icon)
    fit, hurt = (_only(t.named(n), n) for n in ('VisibleNoInjury', 'VisibleInjury'))
    if t.children(frame) != [icon, fit, hurt]: raise Unexpected('fitness frame')
    state, comment = _bound_to(t, 'Player.ConditionString'), _bound_to(t, 'Player.ConditionCommentTypeString')
    plain = copy.deepcopy(_data(t, comment)['TextBinding'])
    injury, out = [r for r in _under(t, hurt) if _kind(t, r) == 'SIText']
    _plain(t, *t.children(fit), *t.children(hurt))
    head = _box(t, frame, HEADLINE, 'OlrHeadline', 1760004001, 0)
    for r in (icon, fit, hurt): _move(t, r, head)
    _dress(t, frame, ['align-self-stretch']); _dress(t, icon, ['margin-right-8']); _dress(t, state, WORDS)
    line = next(r for r in _instances(more, RULE))
    fit2 = _bare(t, t, fit, frame, 1760004021, ['align-self-stretch'], 'OlrFit'); hurt2 = _bare(t, t, hurt, frame, 1760004031, ['align-self-stretch'], 'OlrInjured')
    _copy(t, more, line, fit2, 1760004011, LINE); _cut(t, comment)
    from pitch import Inline
    ink = Inline(ctx, t); one_line = SMALL + ['content-no-wrap', 'flex-no-shrink-class']
    ink.put(_label(t, dash, dr, fit2, 1760004091, 'Sharpness', one_line), font_size=13.0)
    sharp = _copy(t, port, _only((r for r, d in _texts(port) if b'player.SharpnessStatusDescription' in bytes(((d['TextBinding'].get('m_visualFunction') or {}).get('m_inputs') or {'m_variable': {'m_argumentBytes': []}})['m_variable']['m_argumentBytes'])), 'sharpness'), fit2, 1760004101,
                  ['body-sm-strong', 'white', 'sitext-hover-cursor', 'align-self-stretch', 'flex-no-shrink-class', WHOLE]); _set(t, sharp, SquashToFit=1)
    risk = _box(t, fit2, LABEL_ROW, 'OlrInjuryRisk', 1760004041)
    said = _copy(t, port, _only(_shown(port, 'Injury Risk'), 'Injury Risk'), risk, 1760004051, SMALL + [WHOLE]); _set(t, said, SquashToFit=1)
    ink.put(said, font_size=13.0, flex_grow=1, flex_shrink=1, flex_basis=0.0, min_width=0.0, margin_right=6.0)      # "Increased" beside it broke it in two
    risky = _copy(t, more, _only(more.named('RiskLevelTxt') or [r for r, d in _texts(more) if d.get('DebugDisplay') == 'Game concept string'], 'risk'),
          risk, 1760004061, ['body-sm-strong', 'content-no-wrap', 'sitext-hover-cursor']); ink.put(risky, font_size=13.0, flex_shrink=0)
    # injured: "Out for" over the time, which keeps FM's colour for how bad it is and one line ("3 weeks - 2 months" is drawn
    # narrower); less room round the line, so that an injury of three lines still ends in the tile
    _reads(t, out, 'Player.currentinjury.InjuryDurationLong', 'Player.currentinjury.InjuryDurationShort')
    _dress(t, out, ['body-md-strong', 'width-88px', 'sitext-hover-cursor', WHOLE]); _set(t, out, SquashToFit=1)
    _move(t, _label(t, dash, dr, _parent(t, out), 1760004071, 'Out for', SMALL), _parent(t, out), 0)
    _copy(t, more, line, hurt2, 1760004081, ['align-self-stretch', 'margin-vertical-global-gap-small', 'flex-no-shrink-class'])
    _move(t, injury, hurt2); _dress(t, injury, ['body-sm', 'white', 'sitext-hover-cursor', 'flex-no-shrink-class'])
    _data(t, injury)['TextBinding'] = copy.deepcopy(plain)      # as FM's own injury table reads it, without the colour
    _data(t, injury)['TextBinding']['m_direct']['Path']['m_path'] = 'Player.currentinjury.InjuryDescription'
    ink.save(); t.save(); return 'icon and condition, sharpness, injury risk; injured: time out, injury'
