"""Tactics during a match, as drawn (Fm Skin/screens/matchday-overhaul/v1, drawing 11; the owner, 23 Dec 2026 19:10: "Build all as drawn").

The Player column of the Team Shape table was half empty: this match goes there. The view FM shows in a match ("Selection Info") becomes
Match view: fitness, rating, passes, distance, goals, assists, what stands out, mood, form and season. FM has columns for few of these,
so the table gets some of our own; every figure is FM's, off the player as the match knows him. Views saved by the player are files of
FM's on the PC with columns of their own, and stay. The table's rows are 28 units high: FM's cells for a match,
which no other screen uses, are made larger in place, so a saved view reads as well too. The view's menu, substitutions and stoppages
left and the competition's rules share the foot. Under it, what waits for Confirm is written out beside Cancel, Undo and Confirm Changes.

FM finds a cell by a number in its catalog, so a new one can't be added: ours are written over cells of FM's that nothing
in its files uses (as in playerviews.py; taken.py checks it), and the table's page over one of its pages for telephones.
"""
import copy
import struct

from engine import ASSET_T, GAMEWORLD, GLOBAL, GP_T, TABLE_FACTORIES, TABLE_VIEWS, vs
from matchbars import CLEAR, CONDITION, SINGLE_T, _edge, _gap, _pad, _payload, _round
from matchdata import INT, Page, _on
from negotiation import _bare, _kind, _move, _parent
from overview import Build, _fn, _swap_arg
from pitch import FACE, GROUND, PICTURE, RING, WIDE, Inline, Share, _instance, _path
from popup import Unexpected, _classes, _cut, _data, _only, _open, _set

ROW, FIELD = 28.0, 23.0                             # a player's row in a match, and what is boxed in it
QUIET, PLAIN = ('body-lg-regular', 'global-text-secondary'), ('body-lg-regular', 'global-text-primary')
FACTORY, MATCH_PLAYER = 'TacticTeamSelectionTableFactoryInMatch', 1835103332

# our cells -> FM's unused ones that are written over
CELLS = {
    'text': ('DebugTacticalEffectivenessHistoryWeekRow', '508af8d56e5c4ee5b0bdcc75392d45c5'),
    'fitness': ('PlayerFitnessCell', 'b6f948e6e6a405b4aa10b011b821c0c4'),
    'rating': ('PlayerPositionAbilityCell', 'bb758309c8bfa2b47913cc32f7be602b'),
    'season': ('NationSiteClubsDivisionReputationCell', '41498875d2b8e6a4e9016416775284c8'),
    'passes': ('DebugTacticalEffectivenessHistoryMatchRow', 'b3b1a7b3399c42c4be89ba382bf4793a'),
    'distance': ('PlayerPortraitNamePriceCell', '34fc410c8f9e9744887fe535a1fe6792'),
    'count': ('PlayerHierarchyCell', '1a2ffd95bb45287429f32f46df9b6982'),
    'mood': ('ClubBigIconAndTextAndLeagueCell', '83d5df0914b2d05419b989661d23aa0a'),
    'form': ('SmallNationFlagAndTextTableCell', '8c26227fe1f93394cb8783146a8dda33'),
}
# id: (heading, FM's own column whose words are nearest, sorted by, best first, cell, {name in the cell: (path, FM's type)})
PLAYER = {'player': ('binding', MATCH_PLAYER)}
COLUMNS = {
    'olr-md-places': ('Can play', 'positions', 'binding.Person.PositionCombinedSortOrder', 0, 'text', {'words': ('binding.Person.PositionCombinedString', 0)}),
    'olr-md-fitness': ('Fitness', 'condition', 'binding.Condition', 0, 'fitness', PLAYER),
    'olr-md-rating': ('Rating', 'average-rating', 'binding.MatchRating', 0, 'rating', {'value': ('binding.MatchRating', 0)}),
    'olr-md-passes': ('Passes', 'performance', 'binding.Stats.PassCompleted', 0, 'passes', PLAYER),
    'olr-md-distance': ('Distance', 'performance', 'binding.Stats.DistanceRan', 0, 'distance', PLAYER),
    'olr-md-goals': ('Goals', 'goals', 'binding.Goals', 0, 'count', {'number': ('binding.Goals', 0), 'rating': ('binding.MatchRating', 0)}),
    'olr-md-assists': ('Assists', 'assists', 'binding.Assists', 0, 'count', {'number': ('binding.Assists', 0), 'rating': ('binding.MatchRating', 0)}),
    'olr-md-says': ('Key stats', 'performance', '', 0, 'text', {'words': ('binding.Performance', 0)}),
    'olr-md-mood': ('Mood', 'body-language', '', 0, 'mood', PLAYER),
    'olr-md-form': ('Form', 'form', 'binding.Person.LastFiveMatchesForm.LastFiveMatchesRating', 0, 'form', PLAYER),
    'olr-md-season': ('Season', 'last-five-matches-rating', 'binding.Person.averagerating', 0, 'season', {'value': ('binding.Person.averagerating', 0)}),
}
HEADS = {k: v[0] for k, v in COLUMNS.items()}       # what the plugin writes over FM's nearest words (playerviews.py puts them on its list)

# (column, width, share of the room that is left, dropped first when there is no room: 0 never)
WHO = (('name', 255, 1.0, 0), ('inf', 45, 0, 0))
REST = (('olr-md-places', 148, 0, 7), ('olr-md-fitness', 142, 0, 0), ('olr-md-rating', 59, 0, 0), ('olr-md-passes', 68, 0, 3), ('olr-md-distance', 75, 0, 4),
        ('olr-md-goals', 57, 0, 0), ('olr-md-assists', 61, 0, 1), ('olr-md-says', 230, 1.6, 6), ('olr-md-mood', 124, 0, 2), ('olr-md-form', 68, 0, 8),
        ('olr-md-season', 61, 0, 5))
VIEW = 'TacticTeamSelectionTableView%sSelectionInfoInMatch'
VIEWS = {
    VIEW % 'Overview': (('overview-position', 78, 0, 0), ('ip-role', 98, 0, 0), ('oop-role', 98, 0, 0)) + WHO + REST,
    VIEW % 'Possession': (('picked-position', 78, 0, 0), ('picked-role', 98, 0, 0)) + WHO + REST,
    VIEW % 'Both': (('ip-position', 78, 0, 0), ('oop-position', 78, 0, 0)) + WHO + REST,
}


# ---------------------------------------------------------------- the view and its columns
@_on(TABLE_FACTORIES, 'Match > Tactics: columns with this match\'s figures')
def columns(ctx):
    o = ctx.objs.get(FACTORY)
    if not o: raise Unexpected(f'no {FACTORY}')
    tt = o.read_typetree(); rows = tt['m_rowData']; by = {r['m_id']: r for r in rows}
    if set(COLUMNS) & set(by): raise Unexpected('the columns are there already')
    for cid, (_, near, sort, up, cell, values) in COLUMNS.items():
        r = copy.deepcopy(by[near]); like = r['m_valueBindings'][0]
        r.update({'m_id': cid, 'm_hintID': {'GameID': -1}, 'm_sortBinding': {'m_path': sort}, 'm_sortBindingPlugin': 0, 'm_sortAscending': up, 'm_defaultWidth': 90.0,
                  'm_minimumWidth': 44.0, 'm_allowWidthAutoResizing': 1, 'm_valueBindings': [], 'm_footerValueBindings': []})
        for name, (path, kind) in values.items():
            b = copy.deepcopy(like); b.update({'from': name, 'to': {'m_path': path}, 'type': {'id': kind}}); r['m_valueBindings'].append(b)
        r['m_uxmlRef'] = dict(r['m_uxmlRef'], m_AssetGUID=CELLS[cell][1]); rows.append(r)
    o.save_typetree(tt); return f'{len(COLUMNS)} columns'


@_on(TABLE_VIEWS, 'Match > Tactics: Match view, with this match in the room the names left')
def views(ctx):
    if FACTORY not in ctx.other(TABLE_FACTORIES): raise Unexpected('no table factory for its columns')      # both halves or neither
    done = 0
    for name, plan in VIEWS.items():
        o = ctx.objs.get(name)
        if not o: raise Unexpected(f'no {name}')
        tt = o.read_typetree(); old = {c['m_columnID']: c for c in tt['m_tableView']['m_tableConfig']}; plain = old['average-rating']; new = []
        for cid, w, grow, drop in plan:
            c = copy.deepcopy(old.get(cid, plain)); c['m_columnID'] = cid
            c['m_columnMetadata'].update({'m_widthOverride': float(w), 'm_minWidthOverride': float(w), 'm_growWeight': float(grow), 'm_priority': drop, 'm_required': 0,
                                          'm_applicableBreakpoints': -1, 'm_alternateGroup': '', 'm_sortingDisabled': int(cid in COLUMNS and not COLUMNS[cid][2])})
            new.append(c)
        tt['m_tableView']['m_tableConfig'] = new; o.save_typetree(tt); done += 1
    return f'{done} views, {len(REST)} columns of this match'


# ---------------------------------------------------------------- our cells
class Figures(Page):
    def there(self, parent, path, **at):
        """while FM's figure with decimals at path is more than nought"""
        s = 'data_display-average_rating-default-default'; r = self.bare(parent, s, _only(self.tree(s).named('ValidRating'), 'rating there'), 'OlrThere', [], flex_shrink=0, **at)
        return self.ask(r, 'Binding', path=path)

    def rated(self, path, fmt, size, parent=None, at=None, **style):
        """a rating in the colour of its band, as the squad bar and the paused match have it"""
        old = _only(self.tree('SquadOverviewPlayerBlock').named('Background'), 'rating')
        box = self.bare(self.there(parent or self.line, path, **(at or {})), 'SquadOverviewPlayerBlock', old, 'OlrRated', [], justify_content='center'); self.ask(box, 'BindFunction', text='OlrTextStyle', path=path)
        return self.write(box, fmt, size, path, classes=('condensed-sm-strong', 'olr-sq-rate'), **{'width': 68.0, **_pad(0), **style})

    def fitness(self, parent, path, **style):
        """how fit he is as a bar, in the colours the squad bar has for it"""
        s = 'PlayerTacticalSuitabilityBarCell'
        track = self.bare(parent, s, _only((r for r in self.tree(s).refs if _kind(self.tree(s), r) == 'SIProgressBar'), 'bar'), 'OlrFitness', [], **{'width': None, **style})
        f = _fn(_data(self.t, track)['BindFunction']); a = bytes(f['m_argumentBytes'])
        a = _swap_arg(a, ASSET_T, _payload(a, ASSET_T).replace(b'af0079def5c62d04b9c1055e01f9512f', CONDITION[1].encode()))
        a = _swap_arg(a, SINGLE_T, struct.pack('<f', 100.0), 1); f['m_argumentBytes'] = list(_swap_arg(a, GP_T, b'\x01' + vs(path.encode()))); return track


class Cell(Figures):
    def __init__(self, ctx, key, *values, start=0):
        super().__init__(ctx, CELLS[key][0], True, 1796000000 + 20000 * list(CELLS).index(key))
        self.line = self.row(self.expect(*values), 'OlrCell', height=ROW, justify_content='flex-start', **_pad(0, 6, 0, 4))


@_on(GAMEWORLD, 'Match > Tactics: the cells of this match\'s columns')
def cells(ctx):
    done = []
    # FM's own words: the places a player knows, what stands out in his game
    c = Cell(ctx, 'text', 'words'); r = c.say(c.line, 'words', 13, QUIET, flex_grow=1, flex_basis=0.0, flex_shrink=1, min_width=0.0, text_align='middle-left'); _set(c.t, r, SquashToFit=1); done.append(c)

    # how fit he is, as the squad bar has it, with the figure
    c = Cell(ctx, 'fitness', 'player'); c.fitness(c.line, 'player.Condition', height=6.0, flex_grow=1, flex_basis=0.0, margin_right=8.0)
    c.write(c.line, INT + '%', 13, 'player.Condition', classes=QUIET, width=35.0, flex_shrink=0, margin_right=7.0, text_align='middle-left'); done.append(c)

    for key, fmt in (('rating', '[%fraction#1-1.1]'), ('season', '[%fraction#1-1.2]')):
        c = Cell(ctx, key, 'value'); c.rated('value', fmt, 17 if key == 'rating' else 15); done.append(c)

    # passes and distance: nothing for a man on the bench
    c = Cell(ctx, 'passes', 'player'); box = c.there(c.line, 'player.MatchRating')
    c.write(box, INT + '/[%number#2]', 13, 'player.Stats.PassCompleted', 'player.Stats.PassAttempts'); done.append(c)
    c = Cell(ctx, 'distance', 'player'); box = c.there(c.line, 'player.MatchRating')
    c.write(box, '[%distance#1]', 13, ('player.Stats.DistanceRan', 'distance (input in kilometres)')); done.append(c)

    # goals, assists: the number, a dash for one who plays without, nothing on the bench
    c = Cell(ctx, 'count', 'number', 'rating'); none, some = c.b.count(c.there(c.line, 'rating'), 'number', 4, 0, 'flex-no-shrink-class', inner=())
    _set(c.t, _parent(c.t, some), name='OlrCount'); c.say(some, 'number', 14, ('body-lg-strong', 'global-text-primary')); c.write(none, '-', 13, classes=QUIET, opacity=0.6); done.append(c)

    # how he looks, where it is not simply normal or calm (steps 12 and 13 of FM's table)
    c = Cell(ctx, 'mood', 'player'); s = 'BodyLanguageCell'; f = c.tree(s); at = 'player.BodyLanguage.InteractionBodyLanguageLevel'
    names = c.under(c.line, 'OlrMood', binding='player.BodyLanguage'); c.put(names, flex_grow=0); host = names
    for step in (12, 13): host = c.b.count(host, at, 2, step, 'flex-no-shrink-class', inner=())[0]; _set(c.t, _parent(c.t, host), name=f'OlrNot{step}')
    pill = c.copy(host, s, _only((r for r in f.children(_only((r for r in f.refs if _kind(f, r) == 'BindingExpect'), 'mood'))), 'mood in its colour'))
    for r in _all(c.t, pill):
        if _kind(c.t, r) == 'SIImage': c.put(r, width=13.0, height=13.0, margin_right=5.0)
        elif _kind(c.t, r) == 'SIText': c.put(r, font_size=13.0, white_space='nowrap', **_gap(), **_pad(0))
    c.put(c.t.children(pill)[0], height=20.0, **_round(10.0), **_pad(0, 9, 0, 6)); done.append(c)

    # the last five matches, FM's bars, wider (.olr-mt in matchday.uss)
    c = Cell(ctx, 'form', 'player'); s = 'PlayerLastFiveMatchesChartFormCell'; f = c.tree(s)
    names = c.under(c.line, 'OlrForm', matchratinglist='player.Person.LastFiveMatchesForm.LastFiveMatchesList', player='player.Person')
    c.put(names, height=18.0, flex_grow=0); bars = c.bare(names, s, _only((r for r in f.refs if _kind(f, r) == 'StreamedObjectList'), 'bars'), 'OlrFormBars', ['player-form-fixed-bars'], width=49.0, height=18.0)
    _set(c.t, bars, FixedElementSize=13.0); done.append(c)
    for c in done: c.save()
    return f'{len(done)} cells'


def _all(t, rid):
    out = [rid]
    for k in t.children(rid): out += _all(t, k)
    return out


# ---------------------------------------------------------------- FM's own cells of a match, in rows of that height
def _pill(ctx):
    """the position in its colour, or a substitute's number"""
    t = _open(ctx, 'PlayerPickedPositionCellInMatch'); ink = Inline(ctx, t)
    ink.put(_only((r for r in t.refs if _kind(t, r) == 'BindingRemapper'), 'names'), height=ROW)
    ink.put(_only(t.with_class('buttons-button-tactics-picked-position'), 'pill'), height=FIELD, flex_shrink=1, **_gap((ROW - FIELD) / 2, 7, (ROW - FIELD) / 2, 3))
    for n in ('StartingXI', 'Pick', 'Sub'): ink.put(_only(t.named(n), n), font_size=13.0, white_space='nowrap')
    ink.save(); t.save()


def _role(ctx):
    """a role with the arrow that opens FM's list of them. It takes the width its column has: a saved view's is narrower"""
    t = _open(ctx, 'PlayerPickedRoleCellInMatch'); ink = Inline(ctx, t)
    ink.put(_only((r for r in t.children(_only((r for r in t.refs if _kind(t, r) == 'UXML'), 'root'))), 'cell'), height=ROW)
    split = _only(t.named('buttons-hybrid-split-button'), 'role and arrow'); left, right = t.children(split); button = _only(t.with_class('player-role-dropdown-left'), 'role')
    ink.put(split, align_items='center', height=FIELD, flex_grow=0, margin_top=(ROW - FIELD) / 2, **_pad(0, 6, 0, 0)); ink.put(left, flex_grow=1, flex_basis=0.0, min_width=0.0)
    ink.put(button, width=None, height=FIELD, align_self='stretch', **_pad(0, 1.5))
    ink.put(_only((r for r in _all(t, button) if _kind(t, r) == 'SIText'), 'role in letters'), font_size=12.0, white_space='nowrap')
    ink.put(_only(t.with_class('player-role-dropdown-right'), 'arrow'), height=FIELD, width=21.0); ink.put(right, flex_shrink=0)
    ink.save(); t.save()


def _man(ctx):
    """face, shirt number and name, an arrow for one who came on or went off, and at the end FM's arrow that lets another take his place"""
    t = _open(ctx, 'PlayerCellInMatch'); b = Build(ctx, t); b.uid = 1797000000; ink = Inline(ctx, t); q = _open(ctx, 'SquadOverviewPlayerBlock')
    row = _only((r for r in t.children(_only((r for r in t.refs if _kind(t, r) == 'UXML'), 'root'))), 'cell'); parts = t.children(row); shirt, split = parts[-2:]
    if _kind(t, shirt) != 'SIVisible' or 'buttons-hybrid-split-button' not in _classes(t, split): raise Unexpected('no shirt before the name')
    at = len(parts) - 2                                     # its components come first
    ink.put(row, height=ROW, padding_left=1.5)
    # FM shows or hides the shirt as the player set it; the number it held stays with the face
    _cut(t, shirt)
    face = b.names(row, name='OlrManFace', person='player'); _move(t, face, row, at); ink.put(face, width=23.0, height=23.0, flex_shrink=0, **_gap(0, 0, 0, 0))
    like = next(r for r in t.refs if (t.refs[r].get('data') or {}).get('m_TemplateAlias') and not t.children(r))
    pic = _instance(t, face, like, *PICTURE, b._id(), ['thumbnails-alt-person-picture-property-1-32px'])
    ink.put(pic, width=23.0, height=23.0, max_width=23.0, max_height=23.0, flex_shrink=0, background_color=GROUND, **_edge(1.0, RING), **_round(11.5))
    number = b.text(row, 'binding.SquadNumber', *QUIET); _move(t, number, row, at + 1); _set(t, number, name='OlrManNo')      # MatchShape.cs knows a row by it
    ink.put(number, font_size=13.0, width=26.0, flex_shrink=0, text_align='middle-right', white_space='nowrap', **_gap(0, 4, 0, 0), **_pad(0))
    at += 2
    for name, path, way in (('OlrManOn', 'binding.MatchWasSubbedOn', 'on'), ('OlrManOff', 'binding.MatchWasSubbedOff', 'off')):
        like_on = _only((r for r in q.refs if _kind(q, r) == 'SIVisible' and (_data(q, r)['Binding'].get('m_direct') or {}).get('Path', {}).get('m_path') == 'playerinfo.MatchWasSubbedOn'), 'came on')
        seen = _bare(t, q, like_on, row, b._id(), [], name); _data(t, seen)['Binding']['m_direct']['Path']['m_path'] = path
        _move(t, seen, row, at); at += 1; ink.put(seen, width=None, flex_grow=0, flex_shrink=0, margin_right=1.5)
        ink.put(b.box(seen, f'game-concepts-sub-{way}_small', name=name + 'Picture'), width=13.0, height=13.0)
    # the name without a box round it; the hover icon and the list of players are FM's
    ink.put(split, height=ROW - 3.0, flex_grow=1, flex_shrink=1, min_width=0.0, **_gap(0, 0, 0, 0))
    button = _only(t.with_class('player-cell-button'), 'name'); ink.put(button, height=ROW - 3.0, flex_shrink=1, background_color=CLEAR, **_edge(0.0, CLEAR), **_pad(0, 4, 0, 1.5))
    for r in _all(t, button):
        if _kind(t, r) == 'SIText': ink.put(r, font_size=14.0, white_space='nowrap', flex_grow=1, flex_shrink=1, **_gap()); _set(t, r, SquashToFit=1)
    arrow = _only((r for r in _all(t, split) if 'buttons-hybrid-split-button-right' in _classes(t, r)), 'arrow')
    ink.put(arrow, height=ROW - 3.0, width=21.0, background_color=CLEAR, opacity=0.65, **_edge(0.0, CLEAR))
    ink.save(); t.save()


@_on(GAMEWORLD, "Match > Tactics: position, roles and player in a row, the player with his face")
def fm_cells(ctx):
    for part in (_pill, _role, _man): part(ctx)
    return '3 cells'


# ---------------------------------------------------------------- the men on the pitch
MATE, FIT = 'position.MatchPlayer', 5.0              # there while a match is on, as FM's own mark of a yellow card asks; the bar under his name
WHOLE = dict(position='absolute', left=0.0, right=0.0, top=0.0, bottom=0.0)


def _mark(ctx, name):
    """In a match a man's stars and the ways he runs give way to how he does: his rating beside his face, and under his name how fit he is
    (Fm Skin/screens/matchday-overhaul/v2, drawing 4). Everywhere else the marker is as it was."""
    p = Figures(ctx, name, start=1799000000); t = p.t

    def also(parent, new, at=None, no=0, **style):
        """what is there only in a match (no: only without one. FM shows a row's arrows by such an element too, while nothing says 'locked')"""
        rid = p.bare(parent, 'TacticsPositionCombined', _only((r for r in p.tree('TacticsPositionCombined').refs if _kind(p.tree('TacticsPositionCombined'), r) == 'SIVisible'
                     and _path(p.tree('TacticsPositionCombined'), r) == 'position.matchplayer'), 'while a match is on'), new, **style)
        _set(t, rid, pickingMode=1, InvertDirectBinding=no)
        if at is not None: _move(t, rid, parent, at)
        return rid

    def instead(rid, new, **style):
        """what stands at rid is there only without a match"""
        row = _parent(t, rid); _move(t, rid, also(row, new, t.children(row).index(rid), 1, **(style or dict(flex_shrink=0))))

    for face in t.named('ShirtAndRoleMovements'):
        # FM's yellow card stands to the right of him, where his rating goes
        card = _only((r for r in t.children(face) if _kind(t, r) == 'SIVisible' and _path(t, r) == 'position.matchplayer'), 'card')
        # FM places the ways he runs from the edges of what they are in (4 from the left, 4 from the right), so that has to stay as
        # wide as the marker: in an element without a size of its own they came out over and behind his face (0.21 to 0.22)
        for way in ('IPRoleRemapper', 'OOPRoleRemapper'): instead(_only(t.named(way), way), 'OlrWay' + way[:3].rstrip('R'), **WHOLE)
        # his rating stands clear of FM's button for his instructions, which is 4 wider than the face on that side
        p.put(card, position='absolute', right=Share(50.0), top=15.0, margin_right=FACE / 2 + 1)
        p.rated(MATE + '.MatchRating', '[%fraction#1-1.1]', 16, face, dict(position='absolute', left=Share(50.0), top=11.0, margin_left=FACE / 2 + 5), width=34.0, height=20.0, text_align='middle-center',
                background_color=GROUND, **_edge(1.0, RING), **_round(10.0))      # framed: loose on the grass it was hard to read (owner 24 Dec 18:44)
    if not t.named('Stars'): p.save(); return
    stars = _only(t.named('Stars'), 'stars'); rows = _parent(t, stars); instead(stars, 'OlrStarsOf')
    foot = _only((r for r in t.with_class('tactics-visualiser-player-bottom') if _parent(t, r) in (rows, _parent(t, rows))), 'name bar'); under = _parent(t, foot)
    p.fitness(also(under, 'OlrMatchFit', t.children(under).index(foot) + 1, width=WIDE, height=FIT, flex_shrink=0, background_color=GROUND), MATE + '.Condition', height=FIT, flex_grow=1)
    # as high as its rows are: without the stars that is less
    for c in ('tactics-position-details-layout', 'navigatable-tactics-position'):
        for r in t.with_class(c): p.put(r, height=None)
    for r in t.with_class('layout-tile-interaction_border_tactics'): p.put(r, height=None, top=0.0, bottom=0.0)
    p.save()


@_on(GAMEWORLD, "Match > Tactics: on the pitch each man's rating and how fit he is")
def on_the_pitch(ctx):
    for name in ('TacticsPositionCombined', 'TacticsPositionDetailed', 'PositionIndicatorDetails'): _mark(ctx, name)
    return '3 parts of a marker'


# ---------------------------------------------------------------- the table's page in a match
TABLE, TWIN = 'TacticalPlannerTeamShapeTableTemplate', ('StaffAllMembersPhoneTableBlock', '462a5540a306c8049b6af8927fd37d5f')


def _twin(ctx, name, over):
    """template `over` becomes a copy of `name`, components and written-in styles included, under its own name and number"""
    by = {o.path_id: o for o in ctx.env.objects}; src, dst = ctx.objs[name], ctx.objs[over]; a, b = src.read_typetree(), dst.read_typetree()
    if not b['inlineSheet']['m_PathID'] or not a['inlineSheet']['m_PathID']: raise Unexpected(f'{name} or {over}: no sheet of its own')
    s, d = by[a['inlineSheet']['m_PathID']], by[b['inlineSheet']['m_PathID']]; sheet = s.read_typetree(); sheet['m_Name'] = d.read_typetree()['m_Name']; d.save_typetree(sheet)
    new = copy.deepcopy(a); new.update(m_Name=b['m_Name'], inlineSheet=b['inlineSheet']); dst.save_typetree(new)
    return Page(ctx, over, start=1797500000)


@_on(GAMEWORLD, 'Match > Tactics: the table with its menu, subs, stoppages and rules at the foot')
def table(ctx):
    host = _open(ctx, 'TacticalPlannerTeamShape'); place = _only(host.named('InMatchExpanded'), 'the table in a match')
    if host.refs[place]['data']['m_TemplateAlias'] != TABLE: raise Unexpected('another table in a match')
    p = _twin(ctx, TABLE, TWIN[0]); t = p.t
    top, rows = _only(t.named('Top'), 'menu row'), _only(t.named('Table'), 'table'); column = _parent(t, top); rules = _only((r for r in t.children(column) if r not in (top, rows)), 'rules')
    menu = _only((r for r in t.children(top) if t.refs[r]['data'].get('m_TemplateAlias') == 'TableViewDropdown'), 'view menu')
    slim = ctx.aspect == '16:9'                    # beside two pitches "Rules - Premier League" and Expand have what these leave
    foot = p.box(column, 'OlrMatchFoot', ['row-direction-normal', 'olr-mf'], min_height=42.0, flex_shrink=0, border_top_width=1.0, border_top_color=(0.165, 0.204, 0.259, 1.0), align_items='center', **_pad(3, 13, 3, 10))
    _move(t, menu, foot)
    # FM's lines under each number say it a second time: the number and its word are enough
    for path, words, total in (('Tactic.SubsRemaining', 'substitutions left', 'Tactic.TotalSubsAllowed'), ('Tactic.StoppagesRemaining', 'stoppages left', 'Tactic.TotalStoppagesAllowed')):
        some = p.b.count(foot, total, 4, 0, 'flex-no-shrink-class', inner=())[1]; _set(t, _parent(t, some), name='OlrLeftOf'); line = p.row(some, 'OlrLeft', margin_left=8.0 if slim else 18.0)
        p.say(line, path, 14, ('body-lg-strong', 'global-text-primary'), margin_right=5.0); p.write(line, words, 12 if slim else 13, classes=QUIET)
    box = p.box(foot, 'OlrMatchRules', flex_grow=1, flex_basis=0.0, margin_left=10.0 if slim else 28.0); _move(t, rules, box); _cut(t, top)
    p.put(rows, padding_top=0.0); p.save()

    # in its place: the same element, so what FM gives it (this match's list of views, columns and rows) stays with it
    d = host.refs[place]['data']; d['m_TemplateAlias'] = TWIN[0]; d['m_Classes'] = list(d['m_Classes']) + ['olr-mt']
    given = host.sd(host.refs[place])['data']; given['templateId'] = TWIN[0]
    host.tt['m_Usings'].append(dict(copy.deepcopy(host.tt['m_Usings'][0]), alias=TWIN[0], path=TWIN[1]))
    host.tt['m_Usings'].sort(key=lambda u: u['alias'])         # FM looks a template up by halves: out of order it finds none
    over = _only((x['data'] for x in (host.refs[o['m_SerializedData']['rid']] for o in d['m_SerializedDataOverride']) if 'RowElementAsset' in x['data']), 'what the table is given')
    over['FixedElementSize'] = ROW; over['FixedElementSize_UxmlAttributeFlags'] = 1; host.save()
    return f'{ROW} a row'


# ---------------------------------------------------------------- the bar under it
@_on(GLOBAL, 'Match > Tactics: what waits for Confirm, beside the buttons')
def bar(ctx):
    t = _open(ctx, 'MatchCommentaryBarWithButtons'); b = Build(ctx, t); b.uid = 1798000000; ink = Inline(ctx, t)
    said = _only((r for r in t.refs if (t.refs[r].get('data') or {}).get('m_TemplateAlias') == 'MatchCommentaryBar'), 'commentary'); row = _parent(t, said); buttons = _only((r for r in t.children(row) if r != said), 'buttons')
    ink.put(row, min_height=43.0, **_round(6.0), **_pad(4, 10, 4, 14))
    waits = b.when(row, 'Tactic.CanRevert', 'flex-no-shrink-class', inner=()); switch = _parent(t, waits[1]); _move(t, switch, row, 0)
    _set(t, switch, name='OlrWaits')                   # MatchTool looks for it before anything waits; a name comes with its flag: without it it is none in the game
    line = b.box(waits[1], 'row-direction-normal', name='OlrWaitLine'); ink.put(line, align_items='center', margin_right=17.0)
    text = b.words(line, 'Changes waiting', 'body-lg-strong', 'global-text-primary'); _set(t, text, name='OlrWaitText'); ink.put(text, font_size=14.0, white_space='nowrap', **_gap())
    # the bar's left end stood empty until something waited (owner 25 Dec 2026: "They could each use the extra space at the bottom")
    ink.put(b.words(waits[0], 'No changes waiting', *QUIET), font_size=14.0, white_space='nowrap', **_gap())
    ink.put(said, flex_shrink=1, min_width=0.0)        # the commentary leaves FM's buttons their room
    ink.save(); t.save(); return True
