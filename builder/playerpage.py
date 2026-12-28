"""The player's Overview page under its header (owner 23 Dec 12:53: "Also needs some outlier polish"), as drawn and chosen the same
day ("Build it as drawn"). Imported at the end of patches.py, after the older patches of the same templates (patches.profile_*).
The header itself is overview.py. What each part does is in its patch below; in all of them:
 * nothing stands twice: what the header says isn't said again under it;
 * headings are the tiles' own (accent colour, capitals), and pairs of label and value are rows, as in the header;
 * sizes are written into the templates (pitch.Inline), which costs the skin's sheets nothing.
The Performance Data tile is the plugin's (ProfileFill.cs, Hover.cs), and so are the bars of the last matches' ratings
(RatingStrip.cs)."""
from engine import GAMEWORLD, GLOBAL, GP_T, Tree, patch, vs
from negotiation import _bare, _copy, _kind, _parent, _text_of
from overview import STARS, WHOLE, Build, loan_mark, _asked, _fn, _path, _swap_arg
from pitch import Inline
from popup import HEADING, RULE, Unexpected, _asks, _classes, _cut, _data, _dress, _heading, _instances, _only, _open, _set, _shown, _swap, _under
from rework import _move

LINE = (0.212, 0.259, 0.310, 1.0)          # --olr-border
SLATE, MARK = (0.106, 0.157, 0.212, 1.0), (0.239, 0.310, 0.388, 1.0)     # the small pitch and its lines
ROW = ['row-direction-normal', 'align-items-center', 'justify-content-space-between', 'align-self-stretch', 'flex-no-shrink-class']
SOFT, PLAIN = ['body-md', 'global-text-secondary', 'content-no-wrap'], ['body-md', 'global-text-primary', 'content-no-wrap']
BAND = 'olr-ov-band'                       # every other row, as in the header


def _free(t, *rids):
    """without what FM wrote straight into these elements, if anything"""
    for r in rids: t.refs[r]['data']['m_RuleIndex'] = -1


# ---------------------------------------------------------------- attributes panel
@patch(GLOBAL, 'Player overview: attributes under the tiles\' own headings')
def attributes(ctx):
    """The attribute table's columns stood in boxes inside the panel (owner 15 Dec 22:59: "box off the attributes properly"),
    under small grey headings. Now, as he chose on 23 Dec: headings as the tiles have
    them, a thin upright line between the columns, each foot a row like the attributes', and the one-line sections
    (goalkeeping, a goalkeeper's outfield rating) a row without a heading of their own."""
    t = _open(ctx, 'AttributesTableTemplate'); feet = Tree(ctx.other(GAMEWORLD)['PlayerReportFootednessBlock']); b = Build(ctx, t); ink = Inline(ctx, t)
    heads = [r for w in ('Technical', 'Set Pieces', 'Mental', 'Physical', 'Goalkeeping') for r in _shown(t, w)]
    if len(heads) != 10: raise Unexpected(f'{len(heads)} headings')
    for r in heads: _heading(t, r); ink.put(r, font_size=14.0, height=21.0, margin_left=9.0)
    for side in ('Outfielder', 'Goalkeeper'):
        row = _only((r for r in t.named(side) if any(c.startswith('frames-player-attributes') for c in _classes(t, r))), side); cols = t.children(row)
        if len(cols) != 3: raise Unexpected(f'{side}: {len(cols)} columns')
        ink.put(row, width=None, height=None, min_width=0.0, align_self='stretch', flex_shrink=1)      # FM's class has it 960 wide
        for i, c in enumerate(cols):
            ink.put(c, flex_shrink=1, min_width=0.0)
            for part in t.children(c):      # each part as high as its rows: what is put under them follows on
                if 'flex-grow-class' in _classes(t, part): _dress(t, part, [x for x in _classes(t, part) if x != 'flex-grow-class'])
            _dress(t, c, [x for x in _classes(t, c) if x not in ('margin-right-global-gap-large', 'justify-content-space-between')] + ['align-self-stretch'])
            ink.put(c, padding_left=10.0 if i else 0.0, padding_right=10.0, border_left_width=1.0 if i else 0.0, border_left_color=LINE)
        last = cols[2]; block = _only((r for r in _instances(t, 'PlayerReportFootednessBlock') if _parent(t, r) == last), 'feet')
        line = _only((r for r in t.children(last) if _data(t, r)['name'].startswith('divider-')), 'line over the feet')
        at = t.children(last).index(line); _cut(t, block); _cut(t, line)
        # the feet, a row each
        head = b.words(last, 'Feet', *HEADING); _move(t, head, last, at); _heading(t, head); ink.put(head, font_size=14.0, height=21.0, margin_left=9.0, margin_top=6.0 if side == 'Outfielder' else 2.0)
        rule = _copy(t, t, next(r for r in _instances(t, RULE) if 'margin-bottom-2' in _classes(t, r)), last, 1780000001, at=at + 1)
        whole = _copy(t, feet, _only(feet.named('FootednessExpect'), 'feet'), last, 1780000011, at=at + 2)
        _dress(t, whole, ['align-self-stretch']); frame = _only(t.children(whole), 'feet'); _dress(t, frame, ['align-self-stretch'])
        if len(t.children(frame)) != 2: raise Unexpected('two feet')
        for i, foot in enumerate(t.children(frame)):
            label, value = t.children(foot); _dress(t, foot, ROW + ([BAND] if i else [])); _cut(t, label); _dress(t, value, [])
            _move(t, b.words(foot, ('Left', 'Right')[i], *PLAIN), foot, 0)
            ink.put(foot, height=28.0, padding_left=11.0, padding_right=9.0)
        # goalkeeping (an outfielder's), outfield (a goalkeeper's): the row alone, last
        path = 'Person.GoalkeepingRating' if side == 'Outfielder' else 'Person.OutfieldRating'
        only = _only((r for r in t.refs if _kind(t, r) == 'SIVisible' and _path(t, r) == path), path); box = _only(t.children(only), path)
        head, line = t.children(box)[:2]; _cut(t, head); _cut(t, line); _move(t, only, last if side == 'Outfielder' else cols[0]); _dress(t, only, ['align-self-stretch'])      # a goalkeeper's first column is the shorter
        if _parent(t, rule) != last: raise Unexpected('line under the feet')
    ink.save(); t.save(); return '10 headings, feet and one-line sections as rows'


@patch(GLOBAL, 'Player overview: positions and roles in Outlier\'s look')
def roles(ctx):
    """The heading with the player's positions beside it, Compare as a quiet button, and a slate pitch in place of FM's green
    picture (its lines are FM's places; the dots are FM's own)."""
    t = _open(ctx, 'role_selector-large'); b = Build(ctx, t); ink = Inline(ctx, t)
    title, words = _only(t.named('player-pos-title-text'), 'title'), _only(t.named('player-pos-text'), 'positions'); frame = _parent(t, title)
    _dress(t, frame, ['row-direction-normal', 'align-items-center']); _heading(t, title); ink.put(title, font_size=14.0, margin_right=12.0)
    comp = _only(t.named('roles-positions-tables-visible-toggle-button'), 'Compare')
    ink.put(comp, height=27.0, border_left_width=1.0, border_right_width=1.0, border_top_width=1.0, border_bottom_width=1.0,
            **{f'border_{s}_color': (0.275, 0.337, 0.416, 1.0) for s in ('left', 'right', 'top', 'bottom')})
    # FM's picture: which one is a setting of the game's (its colour), so it goes and the slate one is drawn in its place
    pic = _only((r for r in t.refs if _kind(t, r) == 'SIImage'), 'pitch'); holder = _parent(t, pic); at = t.children(holder).index(pic); _cut(t, pic)
    def part(parent, x, y, w, h, line=1.0, round_=0.0, fill=None, at=None):
        r = b.box(parent, at=at); _set(t, r, pickingMode=1)
        ink.put(r, position='absolute', left=x, top=y, width=w, height=h, **{f'border_{s}_width': line for s in ('left', 'right', 'top', 'bottom')},
                **{f'border_{s}_color': MARK for s in ('left', 'right', 'top', 'bottom')},
                **{f'border_{c}_radius': round_ for c in ('top_left', 'top_right', 'bottom_left', 'bottom_right')}, **({'background_color': fill} if fill else {}))
        return r
    field = part(holder, 0.0, 0.0, 200.0, 140.0, round_=4.0, fill=SLATE, at=at)
    part(field, 98.5, 0.0, 1.0, 138.0, line=0.5); part(field, 79.0, 49.0, 40.0, 40.0, round_=20.0)
    part(field, -1.0, 34.0, 29.0, 70.0); part(field, 170.0, 34.0, 29.0, 70.0)
    ink.save(); t.save(); return 'heading, Compare, slate pitch'


# the panel's six slots across, in units (FM shows a slot only when all before it fit, so each asks for a little less; what they then measure is written into them
# here). 21:9 has 2,015 in all: the attributes had three quarters of what the positions leave ("Narrow the attributes and use the
# right hand side more", the owner 23 Dec 14:19; 14:26: "Don't change the attribute SIZE", so text and rows stay), and the last slot,
# which misses 50, never showed.
TABLE = 750.0                              # three columns of 250: "Rushing Out (Tendency)", the arrow and the number
STATE, SIDE = {'21:9': 352.0, '16:9': 340.0}, 446.0
BARS = {'21:9': 128.0, '16:9': 88.0}       # the ratings' chart with its scale; lower where the traits stand under the profile
PROS, CONS = ('border-green', 'scouting-pros-text'), ('border-red', 'scouting-cons-text')      # FM's classes for the line under the heading and the count: in the colours chosen (scale.uss)
PRO_ROW = ('data_display-string-list-item-pro-con', 'd6b5a3f852c7d8b40892e4489465bbc4')
SQUAD_ROW, SQUAD_H, RANK_W, STARS_W = ('BoardPerformanceHighlightEntryTextOnly', '058b058056861884a9bfd87ed44b4acf'), 23.0, 24.0, 84.0      # a player of "In your squad": height, rank, each of the two columns of stars
HALF_W, DISC, PRO_W, PRO_COLS = (SIDE - 29.0 - 16.0) / 2, 32.0, 39.0, 5            # half of the last column (its edges and the gap between the halves off), a disc, a disc and the gap to the next, and how many stand side by side
HALF_169 = (STATE['16:9'] - 14.0 - 16.0) / 2                                       # half of the profile's column at 16:9: four side by side


@patch(GAMEWORLD, 'Player overview: the right-hand side beside narrower attributes')
def state(ctx):
    """Morale, happiness, fitness, sharpness and the average rating stood in this column and in the header. Here now: the last 20
    matches' ratings as bars (the plugin's, in #OlrAvgRating) and the profile chart; beside them, at 21:9, as on the owner's old page
    (23 Dec 14:26), what the report says for and against the player, as icons alone (14:32), how they are as a person, and their traits.
    At 16:9 there is no room for the second column: the traits are under the chart.
    The hidden attributes (the owner 28 Dec 2026: "an option to toggle between pros/cons and the player's hidden attributes") are the
    plugin's, HiddenView.cs: an empty place for the switch and one for the list, neither shown. At 16:9 the pros and cons stand under the
    ratings too, not shown until they are picked: in the chart's place and as high as it."""
    t = _open(ctx, 'PlayerAttributesLargeBlock'); b = Build(ctx, t); ink = Inline(ctx, t); shape = ctx.aspect or '21:9'; wide = shape == '21:9'
    col, row, side = (_only(t.named(n), n) for n in ('OlrProfileState', 'OlrAvgRating', 'OlrProfileSide')); chart = _only(t.with_class('olr-pf-radar'), 'chart')
    traits = _only(_instances(t, 'PlayerTraitsFrameList'), 'traits'); under = next(r for r in t.children(_parent(t, traits)) if _instances(t, RULE).count(r))
    box = _parent(t, col); slots = _data(t, box)['Settings']['m_settings']; table = t.children(box)[2]
    if len(slots) != 6 or 'player-attributes-block-min-width' not in _classes(t, table): raise Unexpected('slots')
    def head(parent, words, uid, at=None, gap=0.0):
        """a heading and its line; at: its place, or last"""
        at = len(t.children(parent)) if at is None else at
        h = b.words(parent, words, *HEADING); _move(t, h, parent, at); _heading(t, h); ink.put(h, font_size=14.0, height=21.0, flex_shrink=0, margin_top=gap)
        ink.put(_copy(t, t, under, parent, uid, ['layout-layout-divider-solid-horizontal'], at=at + 1), flex_shrink=0)
    def halves(parent):
        """two parts of one width beside each other"""
        r = b.box(parent, 'row-direction-normal', 'align-self-stretch'); two = [b.box(r) for _ in range(2)]
        for i, h in enumerate(two): ink.put(h, flex_grow=1, flex_shrink=1, flex_basis=0.0, min_width=0.0, margin_left=16.0 if i else 0.0)
        return r, two
    # the widths
    ink.put(table, min_width=TABLE, flex_grow=1, flex_shrink=1, flex_basis=0.0); ink.put(_only(_instances(t, 'AttributesTableTemplate'), 'attributes'), min_width=0.0, max_width=None)      # FM: 850 at least
    for r, w, slot in ((table, TABLE, 2), (col, STATE[shape], 4), (side, SIDE, 5)):
        slots[slot].update({'PredefinedSize': w - 30.0, **({'Margin': 0.0} if slot > 2 else {})})
        if r != table: ink.put(r, width=w, min_width=w, max_width=w, flex_shrink=0, padding_top=0.0, padding_bottom=0.0, padding_right=14.0)
    ink.put(side, padding_left=14.0)
    # ratings and profile
    head(col, 'Ratings, last 20 matches', 1781000001, 0); head(col, 'Profile', 1781000031, 3, 6.0)
    for r, n in zip(t.children(col)[3:5], ('OlrProfileHead', 'OlrProfileLine')): _set(t, r, name=n)
    def hidden(parent, name, at=None, **css):
        r = b.box(parent, 'align-self-stretch', 'row-direction-normal', name=name, at=at); _set(t, r, name=name); ink.put(r, display='none', **css); return r
    instead = dict(flex_grow=1, flex_shrink=1, flex_basis=0.0, min_height=0.0, max_height=276.0)       # the room of the chart with its margins
    ink.put(row, height=BARS[shape], padding_left=0.0, padding_right=0.0, flex_shrink=0)
    # FM gives a name what is left from its slice to the chart's edge, and cut every one at 226 wide. Its wheel follows the height
    # (0.28 of it): "Distribution 16", the widest, needs 160 of the 185 there are now
    # its top and bottom names need 11 more than FM leaves them between figure and edge (0.15 cut the tail of "Defending"): they keep
    # their height (.olr-pf-radar, profile.uss) and the chart leaves room for it above and below
    ink.put(chart, margin_left=-10.0, margin_right=-12.0, max_height=252.0, margin_top=16.0 if shape == '16:9' else 10.0, margin_bottom=8.0)      # at 16:9 too since 0.47.0's run: "Defending" and "Attacking" were cut in half
    for r in list(t.children(side)):
        if r not in (traits, under): _cut(t, r)
    hidden(side if wide else col, 'OlrHiddenBar', None if wide else 3, flex_shrink=0, height=27.0, margin_top=0.0 if wide else 6.0, margin_bottom=7.0 if wide else 5.0)
    # for and against, as the report has it: a heading each, in its colour and with its count (owner 23 Dec 17:12: "tidy it up";
    # until then a heading over two filled bars)
    says = b.names(side if wide else col, 'align-self-stretch', *(['flex-no-shrink-class'] if wide else []), name='OlrProsCons', team='human.team', report='person.PlayerReportForContextTeam', player='person')
    _set(t, says, name='OlrProsCons')      # for the plugin's hint: with its flag
    if not wide: ink.put(says, display='none', **instead)
    hidden(side if wide else col, 'OlrHidden', **({'flex_shrink': 0} if wide else instead)); half_w, cols, each = (HALF_W, PRO_COLS, PRO_W) if wide else (HALF_169, 4, 38.0)
    many = Tree(ctx.other(GLOBAL)['ScoutedTacticalEffectiveness']); has = _only((r for r in many.refs if _kind(many, r) == 'BindableSwitchElement' and _asks(many, r, 'team.TopTacticalEffectivenessListForPlayer')), 'switch on a list')
    def listed(parent, path, none, *classes):
        """FM's switch on whether the list at path has anything in it; first what is said when not. Returns it and the list's place"""
        switch = _bare(t, many, has, parent, b._id(), list(classes)); f = _fn(_data(t, switch)['Binding']); f['m_argumentBytes'] = list(_swap_arg(bytes(f['m_argumentBytes']), GP_T, path))
        ink.put(b.words(switch, none, *SOFT), margin_left=6.0); return switch
    # FM's grid (its Performance Data tiles): rows of icons under each other, as high as they need to be, and nothing in it scrolls
    source = _open(ctx, 'PlayerPerformanceDataBlock_12x8'); grid = _only((r for r in source.refs if _kind(source, r) == 'GridSelector'), 'grid')
    both, sides = halves(says); ink.put(both, flex_shrink=0)
    for half, (line, ink_), kind in zip(sides, (PROS, CONS), ('Pros', 'Cons')):
        top = b.box(half, *ROW, line); h = b.words(top, kind, *HEADING); _heading(t, h); ink.put(h, font_size=14.0, height=21.0)
        ink.put(b.words(top, '[%number#1]', 'body-md-strong', 'content-no-wrap', ink_, values=[f'report.ScoutedProConsList.{kind}Count']), height=21.0, margin_right=2.0)
        ink.put(top, border_bottom_width=1.0, padding_bottom=2.0, margin_bottom=7.0, flex_shrink=0)
        path = b'\x01' + vs(f'report.ScoutedProConsList.{kind}List'.encode()); switch = listed(half, path, 'None known', 'align-self-stretch', 'flex-no-shrink-class')
        g = _copy(t, source, grid, switch, b._id(), ['align-self-stretch', 'olr-fc-list'] + (['olr-pc-cons'] if kind == 'Cons' else []))
        f = _fn(_data(t, g)['VisualFuncBinding']); f['m_argumentBytes'] = list(_swap_arg(bytes(f['m_argumentBytes']), GP_T, path))
        # _set: a value counts only with its flag. 0.15 set FM's list to lie flat without, so it stood upright, one icon in sight and a scroll bar
        _set(t, g, name=f'Olr{kind}List', ItemTemplate={**_data(t, g)['ItemTemplate'], 'm_AssetGUID': PRO_ROW[1]}, ItemParamName='binding', Columns=cols, FixedElementSize=each, DisableSelection=1, AlternateRows=0)
        ink.put(g, flex_shrink=0, margin_top=0.0, margin_right=0.0, margin_bottom=0.0, margin_left=(half_w - cols * each) / 2, padding_top=0.0, padding_right=0.0, padding_bottom=0.0, padding_left=0.0)
    # the person, and what they do of their own accord
    lower, (person, own) = halves(side); ink.put(lower, flex_shrink=0, margin_top=6.0); head(person, 'Person', 1781000091)
    for i, (label, path) in enumerate((('Media handling style', 'person.MediaHandling'), ('Personality', 'person.Personality'), ('Media description', 'person.MediaDescription'))):
        pair = b.box(person); ink.put(pair, margin_left=6.0, margin_top=3.0, flex_shrink=0); ink.put(b.words(pair, label, 'body-sm', 'global-text-secondary', 'content-no-wrap'), height=17.0)
        none, there = b.filled(pair, path, 'align-self-stretch', inner=()); b.words(none, 'Not known', *SOFT); ink.put(b.text(there, path, 'body-md', 'white', 'content-wrap'), min_height=20.0)
    # your squad's players for the position picked on the pitch, the best first, and where this one stands (owner chose it at 17:18,
    # "give me more"; his old page had it). FM's list, as behind Compare, which tells the report the position in the same way.
    # inpossession: FM never sends the ask for this list without it (0.17 had none: an empty box at every player). FM's own
    # comparisons all have it true
    if wide:
        roles_ = Tree(ctx.other(GLOBAL)['role_selector-large']); tell = _only(roles_.named('comparison-players-list-binding-setter'), 'position to the report')
        team = b.names(side, name='OlrSquad', team='human.team', report='person.PlayerReportForContextTeam', player='person', inpossession='const.True'); ink.put(team, flex_grow=1, flex_shrink=1, flex_basis=0.0, min_height=0.0, margin_top=10.0)
        told = _bare(t, roles_, tell, team, b._id(), []); ink.put(told, flex_grow=1, flex_shrink=1, flex_basis=0.0, min_height=0.0)
        top = b.box(told, 'row-direction-normal', 'align-items-center', 'align-self-stretch', 'flex-no-shrink-class')
        h = b.words(top, 'In your squad', *HEADING); _heading(t, h); ink.put(h, font_size=14.0, height=21.0, margin_right=10.0, flex_shrink=0)
        where = b.words(top, '[%position#1-short]', 'body-sm', 'global-text-secondary', 'content-no-wrap', values=[('positionmask', 'position')]); _set(t, where, name='OlrSquadPlace')      # "AM (C)": in full it ran into "Current" (0.17)
        ink.put(where, flex_grow=1, flex_shrink=1, flex_basis=0.0, min_width=0.0)
        for w in ('Current', 'Potential'): ink.put(b.words(top, w, 'body-sm', 'global-text-secondary', 'content-no-wrap'), width=STARS_W, padding_left=5.0, flex_shrink=0)
        ink.put(top, border_bottom_width=1.0, border_bottom_color=LINE, padding_bottom=2.0, margin_bottom=1.0)
        path = 'report.ScoutedSquadComparisonPlayersShort'; switch = listed(told, b'\x01' + vs(path.encode()), 'Nobody to compare with', 'align-self-stretch'); _set(t, switch, name='OlrSquadRoom')
        _set(t, team, name='OlrSquad')     # the plugin finds these by their names (ProCon.cs), and Unity reads a name only with its flag: b.names sets none
        ink.put(switch, flex_grow=1, flex_shrink=1, flex_basis=0.0, min_height=0.0)
        form_ = _open(ctx, 'PlayerFormTile_8x4'); lst = _copy(t, form_, _only((r for r in form_.refs if _kind(form_, r) == 'StreamedObjectList'), 'list'), switch, b._id(), ['virtualised-list--stretched', 'align-self-stretch', 'olr-fc-list'])
        _free(t, lst); _data(t, lst)['Binding']['m_direct']['Path']['m_path'] = path; _data(t, lst)['RowTemplate']['m_AssetGUID'] = SQUAD_ROW[1]
        # as high as the rows that fit whole: the plugin's part (ProCon.cs), as is keeping this player's own row in sight
        _set(t, lst, name='OlrSquadList', RowParamName='binding', Direction=0, ScrollViewMode=0, ItemUssClassName='', AlternateRows=1, FixedElementSize=SQUAD_H); ink.put(lst, flex_grow=1, flex_shrink=1, flex_basis=0.0, min_height=0.0)
    _dress(t, traits, ['align-self-stretch']); _move(t, traits, own if wide else col); ink.put(traits, **({'flex_grow': 1, 'flex_shrink': 1, 'flex_basis': 0.0, 'min_height': 0.0} if wide else {'height': 94.0, 'flex_shrink': 0, 'flex_grow': 0, 'margin_top': 4.0}))
    _cut(t, under)
    key = _only(t.named('AttributesKeyRemapper'), 'key'); _dress(t, key, ['olr-ov-key']); ink.put(key, position='absolute', bottom=0.0, left=TABLE / 3 + 26.0)      # under the mental ones, the shortest: a goalkeeper's third column is as high as the panel
    ink.save(); t.save(); return 'ratings, profile, pros and cons, person, traits'


@patch(GLOBAL, 'Player overview: a pro or con as its icon')
def pro_con(ctx):
    """FM's rows have the whole sentence. On the player's page: FM's icon in a round ground, and under the mouse FM's short words and
    the sentence ("icons only that provide more detail when hovered", the owner 23 Dec 14:32). It stands in FM's own row, hidden
    (.olr-fc) but in the lists of the page, as a match of the Form list does (form_row).
    The hint is the plugin's (ProCon.cs): FM's stood over the headings and the other icons, its title out of its edge (0.16). Its
    words are the two texts here, there but not to be seen.
    Parts of FM's icons are faint (three tenths): on the green ground one hardly showed. Two of it over each other, on a darker one."""
    t = _open(ctx, PRO_ROW[0]); b = Build(ctx, t); ink = Inline(ctx, t); whole = dict(position='absolute', left=0.0, top=0.0, right=0.0, bottom=0.0)
    root = _only((r for r in t.refs if _kind(t, r) == 'BindingExpect'), 'row'); old = _only(t.children(root), 'row'); image = _only((r for r in t.refs if _kind(t, r) == 'SIImage'), 'icon')
    t.add_class(old, 'olr-fc-bar')
    holder = b.box(root, 'olr-fc', name='OlrProCon')
    disc = b.box(holder, 'olr-pc-disc', 'flex-no-shrink-class'); ink.put(disc, width=DISC, height=DISC, margin_left=(PRO_W - DISC) / 2, margin_bottom=PRO_W - DISC, **{f'border_{c}_radius': 16.0 for c in ('top_left', 'top_right', 'bottom_left', 'bottom_right')})
    for _ in range(2):
        layer = b.box(disc, 'align-items-center', 'justify-content-center'); _set(t, layer, pickingMode=1); ink.put(layer, **whole); _set(t, _copy(t, t, image, layer, b._id(), []), pickingMode=1)
    for name, path in (('OlrProShort', 'binding.ProConsShortString'), ('OlrProLong', 'binding.ProConsLongString')):
        r = b.text(holder, path, 'content-no-wrap'); _set(t, r, name=name, pickingMode=1); ink.put(r, position='absolute', left=0.0, top=0.0, width=1.0, height=1.0, opacity=0.0, overflow='hidden')
    ink.save(); t.save(); return 'icon, and its words for the hint'


@patch(GAMEWORLD, 'Player overview: a player of the squad as one row')
def squad_row(ctx):
    """Rank, name, the other club of a player on loan (overview.loan_mark), ability now and to come, and FM's own mark on the player the page is about (from its comparison tables). It
    stands in a row of FM's that one tile has (the board's feedback), hidden there (.olr-fc)."""
    t = _open(ctx, SQUAD_ROW[0]); b = Build(ctx, t); ink = Inline(ctx, t); table, report = _open(ctx, 'ScoutedSquadComparisonRowElement'), _open(ctx, 'CoachReportBlock_8x10')
    root = _only((r for r in t.refs if _kind(t, r) == 'BindingExpect'), 'row'); t.add_class(_only(t.children(root), 'row'), 'olr-fc-bar')
    holder = b.box(root, 'olr-fc', name='OlrSquadRow'); ink.put(holder, height=SQUAD_H)
    row = _bare(t, table, _only((r for r in table.refs if _kind(table, r) == 'SIStyleSetter'), 'highlight'), holder, b._id(), ['row-direction-normal', 'align-items-center', 'olr-sq-row']); ink.put(row, flex_grow=1, padding_left=6.0, border_left_width=3.0)
    ink.put(b.words(row, '[%number#1]', *SOFT, values=['binding.Ranking']), width=RANK_W, flex_shrink=0)
    who = b.box(row, 'row-direction-normal', 'align-items-center'); ink.put(who, flex_grow=1, flex_shrink=1, flex_basis=0.0, min_width=0.0, margin_right=6.0)
    name = b.text(who, 'binding.Player.InitialSurname', *PLAIN, WHOLE); _set(t, name, SquashToFit=1); ink.put(name, flex_shrink=1, min_width=0.0)      # whole, also with the mark of a loan after it
    for which in ('Current', 'Potential'):
        cell = b.names(row, 'flex-no-shrink-class', starrating=f'binding.{which}AbilityStarRange'); ink.put(cell, width=STARS_W); _copy(t, report, _instances(report, STARS[0])[0], cell, b._id(), [])
    _, loan = b.when(who, 'binding.Player.LoanContract.IsValid', 'flex-no-shrink-class', inner=()); loan_mark(b, ink, loan, 'binding.Player')
    ink.save(); t.save(); return 'rank, name, loan, two columns of stars'


@patch(GLOBAL, 'Attributes: names with room for the tails of their letters')
def attribute_names(ctx):
    """FM's link round an attribute's name is 16 high: "Crossing", "Jumping Reach" and "Long Shots" lost the foot of their g and p."""
    t = _open(ctx, 'AttributesRow'); ink = Inline(ctx, t)
    links = [r for r in t.refs if _kind(t, r) == 'SIButton' and 'cell-medium' in _classes(t, r)]
    ink.put(_only(links, 'link'), height=21.0); ink.save(); t.save(); return 'names 21 high'


@patch(GAMEWORLD, 'Player overview: traits under a heading of their own')
def traits(ctx):
    """FM's list of traits is in the attributes panel alone: its title as the headings beside it."""
    t = _open(ctx, 'PlayerTraitsFrameList'); block = _open(ctx, 'PlayerAttributesLargeBlock'); ink = Inline(ctx, t)
    title = _only(t.named('TraitsTitleText'), 'title'); frame = _parent(t, title); _cut(t, _only(t.named('TraitsIcon'), 'icon')); _heading(t, title)
    ink.put(title, font_size=14.0, height=21.0); _dress(t, frame, ['align-self-stretch', 'flex-no-shrink-class'])
    _copy(t, block, _instances(block, RULE)[0], frame, 1782000001, ['layout-layout-divider-solid-horizontal'])
    none = _only(t.named('PlayerTraitsNoDataText'), 'no traits'); b = Build(ctx, t); _move(t, b.words(_parent(t, none), 'None', *SOFT), _parent(t, none), 0); _cut(t, none)      # FM: "N/A"
    ink.put(frame, margin_bottom=3.0); ink.save(); t.save(); return 'heading'


# ---------------------------------------------------------------- form
FORM_ROW, FORM_SMALL = 40.0, '34a42bf85e1e494409aa0fcf86ac7fe3'      # PlayerFormBarChartItemSmall: in no tile, block or table of FM's
FORM_COLS = (('Date', 80.0), ('Match', None), ('Result', 66.0), ('Inf', 82.0), ('xG', 56.0), ('Gls', 50.0), ('Ast', 50.0), ('Rating', 72.0))
KEEPER = {'xG': 'xGA', 'Gls': 'Svs', 'Ast': 'Con'}
MATCH, RATING = ('TeamFixtureCell', '186469ece9b400045bf2435ce5893fff'), ('SmallPlayerRatingCell', 'ea1fd3f918a96a048b7b079b5550bdaa')


def _wide(ink, rid, width):
    if width: ink.put(rid, width=width, flex_shrink=0)
    else: ink.put(rid, flex_grow=1, flex_shrink=1, flex_basis=0.0, min_width=0.0)
    return rid


@patch(GLOBAL, 'Player overview: a match of the Form list as one row')
def form_row(ctx):
    """Date, opponent, result, on or off, expected goals, goals, assists, rating (a goalkeeper: expected goals against, saves,
    conceded). The parts are FM's: the opponent is the cell its own table had here, the result and the date are the match
    pop-up's. It stands in FM's small form item, hidden (.olr-fc) but in the list below."""
    t = _open(ctx, 'PlayerFormBarChartItemSmall'); large = _open(ctx, 'PlayerFormBarChartItemLarge'); b = Build(ctx, t); ink = Inline(ctx, t)
    root = _only((r for r in t.refs if _kind(t, r) == 'BindingExpect'), 'item'); bar = _only(t.children(root), 'bar'); t.add_class(bar, 'olr-fc-bar')
    row = b.box(root, 'olr-fc', 'row-direction-normal', 'align-items-center', 'align-self-stretch', name='OlrFormRow', at=0); ink.put(row, height=FORM_ROW - 1.0)
    def middle(rid, w): _wide(ink, rid, w); return rid
    def figure(parent, fmt, path, w): return middle(b.words(parent, fmt, *PLAIN, 'text-align-center', values=[path]), w)
    for name, w in FORM_COLS:
        if name == 'Date': date = _copy(t, large, _only(large.named('Date'), 'date'), row, 1783000001, ['body-md', 'global-text-secondary', 'content-no-wrap']); ink.put(date, width=w - 8.0, margin_left=8.0, flex_shrink=0)
        elif name == 'Match': _wide(ink, b.names(row, fixture='playerform.Fixture'), None); b.place(t.children(row)[-1], MATCH)
        elif name == 'Result': middle(_copy(t, large, _only(large.named('ResultText'), 'result'), row, 1783000011, PLAIN + ['text-align-center']), w)
        elif name == 'Inf': middle(b.text(row, 'playerform.MatchIncidentString', *PLAIN, 'text-align-center'), w)
        elif name == 'xG':
            sides = b.when(row, 'player.IsGoalkeeper', 'flex-no-shrink-class', inner=('row-direction-normal', 'align-items-center'))
            for side, paths in zip(sides, (('ExpectedGoals', 'Goals', 'Assists'), ('ExpectedGoalsAgainst', 'TotalSaves', 'Conceded'))):
                for p, (_, cw) in zip(paths, FORM_COLS[4:7]): figure(side, '[%fraction#1-.2]' if p.startswith('Exp') else '[%number#1]', 'playerform.' + p, cw)
        elif name == 'Rating':
            cell = b.names(row, 'align-items-center', binding='playerform.MatchRating'); ink.put(cell, width=w, flex_shrink=0); b.place(cell, RATING)
    ink.save(); t.save(); return '%d columns' % len(FORM_COLS)


@patch(GLOBAL, 'Form rows: a match FM no longer has says so')
def form_older(ctx):
    """FM keeps a match's rating longer than the match (27 Dec: nothing before 17 October on 20 November), and the row had a rating and
    nothing else, here and in the pop-up. FM's own match pop-up has a side for that, with the rating only: its switch stands over
    the row's empty places, with two words on that side. The figures of such a match are gone too: the page's row shows none
    instead of noughts."""
    tip = Tree(ctx.other(GAMEWORLD)['PlayerFormTooltip']); done = 0
    like = _only((r for r in tip.refs if _kind(tip, r) == 'BindableSwitchElement' and b'playerform.Fixture' in _asked(tip, r)), 'switch on the match')
    if [_data(tip, k)['name'] for k in tip.children(like)] != ['data_display-tooltip-hover-player-form-default', 'BasicData']: raise Unexpected('sides')
    for name, row, left, size in (('PlayerFormBarChartItemLarge', 'OlrFormCard', 0.0, 'body-sm'), ('PlayerFormBarChartItemSmall', 'OlrFormRow', FORM_COLS[0][1] + 4.0, 'body-md')):
        t = _open(ctx, name); b = Build(ctx, t); b.uid += 5000; ink = Inline(ctx, t)
        switch = _bare(t, tip, like, _only(t.named(row), row), b._id(), [], 'OlrOlderMatch'); ink.put(switch, position='absolute', left=left, top=0.0, bottom=0.0, justify_content='center'); _set(t, switch, pickingMode=1)
        b.box(switch); none = b.box(switch); _set(t, b.words(none, 'Earlier match', size, 'global-text-secondary', 'content-no-wrap'), pickingMode=1)
        if row == 'OlrFormRow':
            at = _parent(t, switch); figures = _only((r for r in t.children(at) if _kind(t, r) == 'BindableSwitchElement' and _path(t, r) == 'player.IsGoalkeeper'), 'figures')
            known = _bare(t, tip, like, at, b._id(), ['flex-no-shrink-class'], 'OlrFormFigures', t.children(at).index(figures))
            _move(t, figures, b.box(known)); b.box(known)
        ink.save(); t.save(); done += 1
    return '%d rows' % done


@patch(GAMEWORLD, 'Player overview: Form as one list')
def form(ctx):
    """The wide Form tile showed the same five matches twice, as cards and in the table under them (owner chose the one list).
    What FM says of the five together stands over it in one line."""
    t = _open(ctx, 'PlayerFormTile_8x4'); b = Build(ctx, t); ink = Inline(ctx, t)
    lst = _only((r for r in t.refs if _kind(t, r) == 'StreamedObjectList'), 'list'); graph = _parent(t, lst); top = _parent(t, graph)
    seen = _only((r for r in t.refs if _kind(t, r) == 'SIVisible' and 'ListHasValidFixtures' in str(_path(t, r))), 'the matches')
    parts = t.children(seen); tables = [r for r in t.refs if _kind(t, r) == 'StreamedTable']
    if len(parts) != 2 or len(tables) != 2: raise Unexpected('table')
    # one line for the five together
    ink.put(top, height=30.0, flex_shrink=0); _dress(t, top, ['row-direction-normal', 'align-items-center', 'align-self-stretch'])
    ratings = {}
    for name in ('Outfielder', 'Goalkeeper'):
        line = _only(t.named(name), name); ratings[name] = _only((r for r in _under(t, line) if _kind(t, r) == 'BindingRemapper'), 'average')
        _dress(t, line, ['row-direction-normal', 'align-items-center', 'align-self-stretch'])
        ink.put(b.words(line, 'Last 5 club games', *SOFT), flex_grow=1, margin_left=8.0); say = t.children(line)[-1]
        for label, path in ((('goals', 'Goals'), ('assists', 'Assists')) if name == 'Outfielder' else (('clean sheets', 'CleanSheets'), ('conceded', 'GoalsConceded'))):
            ink.put(b.words(line, '[%number#1]', 'body-md-strong', 'white', values=['Player.LastFiveMatchesForm.LastFiveMatches' + path]), margin_right=5.0)
            ink.put(b.words(line, label, *SOFT), margin_right=24.0)
        _move(t, ratings[name], line); _dress(t, ratings[name], []); ink.put(ratings[name], margin_right=8.0); ink.put(b.words(line, 'average', *SOFT), margin_right=8.0)
        for r in t.children(line)[:t.children(line).index(say)]: _cut(t, r)
    # the list: headings, then the matches
    # FM hides its table when one of the five has lost its match (ListHasValidFixtures; Rice's box was empty in 0.46.2), and such a
    # row says so now (form_older): the list asks what the line over it asks, whether there is any match
    page = _parent(t, seen); any_ = _bare(t, t, _only(t.named('HasMatches'), 'any match'), page, b._id(), ['align-self-stretch'], 'OlrFormList', t.children(page).index(seen))
    b.box(any_); some = b.box(any_, 'align-self-stretch'); frame = parts[1]
    _move(t, frame, some); _move(t, lst, some); _cut(t, graph); _cut(t, seen); _dress(t, frame, ['align-self-stretch', 'flex-no-shrink-class'])
    for table in tables:
        keeper = _parent(t, table); _dress(t, keeper, ['align-self-stretch']); _cut(t, table)
        own = KEEPER if not _data(t, keeper).get('InvertDirectBinding') else {}
        row = b.box(keeper, 'row-direction-normal', 'align-items-center', 'align-self-stretch'); ink.put(row, height=22.0, border_bottom_width=1.0, border_bottom_color=LINE)
        for name, w in FORM_COLS:
            r = b.words(row, own.get(name, name), 'body-sm', 'global-text-secondary', 'content-no-wrap', *(['text-align-center'] if name not in ('Date', 'Match') else []))
            if name == 'Date': ink.put(r, width=w - 8.0, margin_left=8.0, flex_shrink=0)
            else: _wide(ink, r, w)
            if name == 'Match': ink.put(r, padding_left=4.0)
    _data(t, lst)['RowTemplate']['m_AssetGUID'] = FORM_SMALL; _set(t, lst, Direction=0, ScrollViewMode=0, ItemUssClassName='', AlternateRows=1, FixedElementSize=FORM_ROW)
    _dress(t, lst, ['virtualised-list--stretched', 'align-self-stretch', 'olr-fc-list']); _free(t, lst); ink.put(lst, height=5 * FORM_ROW, flex_shrink=0)
    ink.save(); t.save(); return 'one line and five rows'


# ---------------------------------------------------------------- training
@patch(GAMEWORLD, 'Player overview: Training in the header\'s rows')
def training(ctx):
    """How it goes and FM's chart at the left, without its green ground and thick white axes; at the right what they train, each
    with its label on one row. The traits FM listed under "Traits Training" are the player's own: they are in the attributes
    panel. An absence (holiday) keeps its line."""
    t = _open(ctx, 'TrainingOverviewTile_8x4'); graph = _open(ctx, 'TrainingOverviewTile_GraphTemplate'); b = Build(ctx, t); ink = Inline(ctx, t)
    left, right = _only(t.named('LeftPart'), 'left'), _only(t.named('RigthPart'), 'right')
    head, chart, rule, foot = t.children(left); pos, focus, weak, own, away = t.children(right)
    _free(t, left, right, head)
    for part, share in zip((left, right), (5, 7) if ctx.aspect == '16:9' else (11, 9)): ink.put(part, flex_grow=share, flex_shrink=1, flex_basis=0.0, min_width=0.0)
    ink.put(head, height=26.0, flex_shrink=0); ink.put(chart, flex_grow=1, flex_shrink=1, flex_basis=0.0, min_height=0.0)
    # FM's chart out of its template, to be without the ground (the template is in seven tiles)
    inst = _only(_instances(t, 'TrainingOverviewTile_GraphTemplate'), 'chart'); at = _parent(t, inst); _cut(t, inst)
    new = _copy(t, graph, _only((r for r in graph.refs if _kind(graph, r) == 'BindingExpect'), 'chart'), at, 1784000001, ['flex-grow-class', 'align-self-stretch'])
    ground = _only((r for r in _under(t, new) if _kind(t, r) == 'SIGradient'), 'ground'); line = _only(t.children(ground), 'line'); holder = _parent(t, ground)
    plain = b.box(holder, 'flex-grow-class', at=t.children(holder).index(ground)); _move(t, line, plain); _cut(t, ground); t.add_class(line, 'olr-ov-chart')
    for r in _under(t, new):
        if r == line: break
        if r != new and r != plain: t.add_class(r, 'flex-grow-class')
    # the rows
    rating = _only(t.named('data_display-average_rating-default-default-unpacked'), 'rating'); icon = _only((r for r in _under(t, foot) if _kind(t, r) == 'SIImage'), 'intensity')
    box = _parent(t, icon); how, name = t.children(box)[1:]; rows = [pos, focus, weak]
    long = _only((r for r in _under(t, pos) if _kind(t, r) == 'BindableSwitchElement'), 'position in full'); _cut(t, long)
    for r, words in zip(rows, ('Position', 'Individual focus', 'Weak foot')): _cut(t, t.children(r)[0]); _move(t, ink.put(b.words(r, words, *SOFT), flex_shrink=0), r, 0)
    _dress(t, t.children(focus)[1], ['row-direction-normal', 'align-items-center'])
    row = b.box(right, *ROW); b.words(row, "This week's rating", *SOFT); _move(t, rating, row); rows.append(row)
    row = b.box(right, *ROW); _move(t, name, row); _dress(t, name, SOFT); pair = b.box(row, 'row-direction-normal', 'align-items-center'); _move(t, icon, pair); _move(t, how, pair); rows.append(row)
    _dress(t, icon, []); ink.put(icon, width=20.0, height=20.0, margin_right=6.0)
    for i, r in enumerate(rows):
        _free(t, r); _dress(t, r, ROW + ([BAND] if i % 2 else [])); _move(t, r, right); ink.put(r, height=48.0, padding_left=12.0, padding_right=12.0)
        for x in _under(t, r):
            if _kind(t, x) == 'SIText' and x != t.children(r)[0] and _parent(t, x) not in _under(t, rating): _dress(t, x, PLAIN)
    _cut(t, own); _move(t, away, right); _cut(t, foot); _cut(t, rule)
    ink.save(); t.save(); return 'chart and %d rows' % len(rows)


# ---------------------------------------------------------------- happiness
@patch(GAMEWORLD, 'Player overview: Happiness, every reason in one list')
def happiness(ctx):
    """The face, the mood and the two counts in one line; under it the reasons, good ones first, with all the height there is.
    FM's headings, one over each list, cost two reasons' height and cut a line in half."""
    t = _open(ctx, 'PlayerHappinessTile_4x4'); b = Build(ctx, t); ink = Inline(ctx, t); HEAD = 36.0
    face = _only((r for r in t.refs if _kind(t, r) == 'SIImage'), 'face'); head = _parent(t, face); mood = _only((r for r in t.children(head) if _kind(t, r) == 'SIText'), 'mood')
    _cut(t, _only(_instances(t, RULE), 'line')); _dress(t, head, ['row-direction-normal', 'align-items-center', 'align-self-stretch', 'flex-no-shrink-class']); _free(t, head, face, mood)
    ink.put(head, height=HEAD, border_bottom_width=1.0, border_bottom_color=LINE); _dress(t, face, ['game-concepts-size-medium']); ink.put(face, margin_right=8.0)
    _dress(t, mood, ['body-md-strong', 'white', 'content-no-wrap'])
    for who in ('ClubVisible', 'NationalVisible'):
        only = _only(t.named(who), who); names = _only(t.children(only), who); good, goods, bad, bads = t.children(names)
        _dress(t, only, ['flex-grow-class']); _free(t, only, names, good, goods, bad, bads); ink.put(only, flex_shrink=1, flex_basis=0.0, min_height=0.0)
        _dress(t, names, ['flex-grow-class']); ink.put(names, flex_shrink=1, flex_basis=0.0, min_height=0.0)
        counts = b.box(names, 'row-direction-normal', 'align-items-center', 'align-self-flex-end', name='OlrCounts', at=0); ink.put(counts, height=HEAD, margin_top=-HEAD, flex_shrink=0, margin_bottom=6.0)
        for r, kind in ((good, 'positive'), (bad, 'negative')):
            _cut(t, r); ink.put(b.words(counts, f'[%number#1] {kind}', 'body-sm', 'content-no-wrap', 'tifo-text-communication-feedback-' + kind, values=[f'happiness{kind}scount']), margin_left=12.0)
        for r in (goods, bads): _dress(t, r, ['align-self-stretch']); ink.put(r, flex_shrink=1, min_height=0.0)
        t.add_class(bads, 'olr-ov-bad')
    ink.save(); t.save(); return 'one line and the lists'


@patch(GAMEWORLD, 'Player overview: a reason to be happy, on fewer lines')
def reason(ctx):
    """13 px in place of 14, FM's dot in the colour of its kind (overview.uss)."""
    t = _open(ctx, 'PlayerHappinessTileRow'); ink = Inline(ctx, t); words = _only(t.named('text'), 'reason'); dot = _only((r for r in t.children(_parent(t, words)) if r != words), 'dot')
    ink.put(words, font_size=13.0, flex_shrink=1); t.add_class(dot, 'olr-ov-dot'); _free(t, dot); ink.put(dot, flex_shrink=0, margin_top=0.0, margin_bottom=0.0, margin_right=7.0, padding_top=0.0, padding_bottom=0.0); ink.put(_parent(t, words), margin_bottom=5.0)
    ink.save(); t.save(); return 'row'
