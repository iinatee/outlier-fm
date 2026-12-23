"""The player's Overview page under its header (Nathan 23 Dec 12:53: "Also needs some outlier polish"), as drawn and chosen the same
day ("Build it as drawn"). Imported at the end of patches.py, after the older patches of the same templates (patches.profile_*).
The header itself is overview.py. What each part does is in its patch below; in all of them:
 * nothing stands twice: what the header says isn't said again under it;
 * headings are the tiles' own (accent colour, capitals), and pairs of label and value are rows, as in the header;
 * sizes are written into the templates (pitch.Inline), which costs the skin's sheets nothing.
The Performance Data tile is the plugin's (ProfileFill.cs, Hover.cs), and so are the bars of the last matches' ratings
(RatingStrip.cs)."""
from engine import GAMEWORLD, GLOBAL, Tree, patch
from negotiation import _bare, _copy, _kind, _parent, _text_of
from overview import Build, _path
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
    """The attribute table's columns stood in boxes inside the panel (Nathan 15 Dec 22:59: "box off the attributes properly"),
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
        for i, c in enumerate(cols):
            _dress(t, c, [x for x in _classes(t, c) if x not in ('margin-right-global-gap-large', 'justify-content-space-between')] + ['align-self-stretch'])
            ink.put(c, padding_left=10.0 if i else 0.0, padding_right=10.0, border_left_width=1.0 if i else 0.0, border_left_color=LINE)
        last = cols[2]; block = _only((r for r in _instances(t, 'PlayerReportFootednessBlock') if _parent(t, r) == last), 'feet')
        line = _only((r for r in t.children(last) if _data(t, r)['name'].startswith('divider-')), 'line over the feet')
        at = t.children(last).index(line); _cut(t, block); _cut(t, line)
        # the feet, a row each
        head = b.words(last, 'Feet', *HEADING); _move(t, head, last, at); _heading(t, head); ink.put(head, font_size=14.0, height=21.0, margin_left=9.0, margin_top=6.0)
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
        head, line = t.children(box)[:2]; _cut(t, head); _cut(t, line); _move(t, only, last); _dress(t, only, ['align-self-stretch'])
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


@patch(GAMEWORLD, 'Player overview: ratings, profile and traits beside the attributes')
def state(ctx):
    """Morale, happiness, fitness, sharpness and the average rating stood in this column and in the header. Here now: the last 20
    matches' ratings as bars (the plugin's, in #OlrAvgRating), the profile chart, and the player's traits by name."""
    t = _open(ctx, 'PlayerAttributesLargeBlock'); b = Build(ctx, t); ink = Inline(ctx, t)
    col, row = (_only(t.named(n), n) for n in ('OlrProfileState', 'OlrAvgRating')); chart = _only(t.with_class('olr-pf-radar'), 'chart')
    traits = _only(_instances(t, 'PlayerTraitsFrameList'), 'traits'); under = next(r for r in t.children(_parent(t, traits)) if _instances(t, RULE).count(r))
    ink.put(col, padding_top=0.0, padding_bottom=0.0)
    for at, words in ((0, 'Ratings, last 20 matches'), (3, 'Profile')):
        head = b.words(col, words, *HEADING); _move(t, head, col, at); _heading(t, head); ink.put(head, font_size=14.0, height=21.0, flex_shrink=0, margin_top=6.0 if at else 0.0)
        ink.put(_copy(t, t, under, col, 1781000001 + at * 10, ['layout-layout-divider-solid-horizontal'], at=at + 1), flex_shrink=0)
    ink.put(row, height=46.0, padding_left=0.0, padding_right=0.0)
    _cut(t, under); _move(t, traits, col); _dress(t, traits, ['align-self-stretch']); ink.put(traits, height=94.0, flex_shrink=0, flex_grow=0, margin_top=4.0)
    key = _only(t.named('AttributesKeyRemapper'), 'key'); _dress(t, key, ['align-self-flex-end', 'olr-ov-key']); ink.put(key, margin_right=10.0)
    ink.save(); t.save(); return 'ratings, profile, traits; nothing the header has'


@patch(GAMEWORLD, 'Player overview: traits under a heading of their own')
def traits(ctx):
    """FM's list of traits is in the attributes panel alone: its title as the headings beside it."""
    t = _open(ctx, 'PlayerTraitsFrameList'); block = _open(ctx, 'PlayerAttributesLargeBlock'); ink = Inline(ctx, t)
    title = _only(t.named('TraitsTitleText'), 'title'); frame = _parent(t, title); _cut(t, _only(t.named('TraitsIcon'), 'icon')); _heading(t, title)
    ink.put(title, font_size=14.0, height=21.0); _dress(t, frame, ['align-self-stretch', 'flex-no-shrink-class'])
    _copy(t, block, _instances(block, RULE)[0], frame, 1782000001, ['layout-layout-divider-solid-horizontal'])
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


@patch(GAMEWORLD, 'Player overview: Form as one list')
def form(ctx):
    """The wide Form tile showed the same five matches twice, as cards and in the table under them (Nathan chose the one list).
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
    _move(t, lst, seen); _cut(t, graph); _cut(t, parts[0]); frame = parts[1]; _dress(t, frame, ['align-self-stretch', 'flex-no-shrink-class'])
    for table in tables:
        keeper = _parent(t, table); _dress(t, keeper, ['align-self-stretch']); _cut(t, table)
        own = KEEPER if not _data(t, keeper).get('InvertDirectBinding') else {}
        row = b.box(keeper, 'row-direction-normal', 'align-items-center', 'align-self-stretch'); ink.put(row, height=22.0, border_bottom_width=1.0, border_bottom_color=LINE)
        for name, w in FORM_COLS:
            r = b.words(row, own.get(name, name), 'body-sm', 'global-text-secondary', 'content-no-wrap', *(['text-align-center'] if name not in ('Date', 'Match') else []))
            if name == 'Date': ink.put(r, width=w - 8.0, margin_left=8.0, flex_shrink=0)
            else: _wide(ink, r, w)
            if name == 'Match': ink.put(r, padding_left=4.0)
    d = _data(t, lst); d['RowTemplate']['m_AssetGUID'] = FORM_SMALL
    d.update({'Direction': 0, 'ScrollViewMode': 0, 'ItemUssClassName': '', 'AlternateRows': 1, 'FixedElementSize': FORM_ROW})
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
