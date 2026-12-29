"""The paused match's data screen, as drawn (Fm Skin/screens/matchday-overhaul/v1, drawing 8; the owner, 23 Dec 2026 19:10: "Build all as
drawn"; before that: symmetrical, room for all of it on one screen, match stats once).

One page of ours stands where FM's grid of tiles was (OverviewPrototype, #MatchExperienceGridHuman): each team at its side with
its eleven, its passes and a heat map, and between them momentum with the events, the pitch, both teams' shots on one pitch, the live
table, the match's figures and the dugout. The grid shares its room out in columns of its own and can't stretch downwards; the page
is laid out in plain boxes, so it fills what is there and no tile can lie over another (B47).

Every figure and drawing is FM's own, by the paths FM's tiles use: pass map, heat map, momentum and pitch are FM's elements, copied with
what they ask for. FM knows shots by place, not one by one: a disc for each of its thirteen places, with how many and their expected goals.
The sizes are a match's units (see matchbars.py), and all of them are written into the templates.
"""
import copy

from engine import BOOL_T, GAMEWORLD, GLOBAL, GP_T, INT_T, PL_T, STR_T, Tree, patch, vs
from matchbars import CLEAR, _edge, _gap, _pad, _payload, _round, _while
from matchday import MATCH
from negotiation import _bare, _copy, _kind, _parent
from overview import Build, _args, _bytes, _fn, _swap_arg
from pitch import GROUND, PICTURE, RING, Inline, Share, _instance
from popup import Unexpected, _cut, _data, _only, _open, _set
from tactics import Parts, subtree

SIDE, BETWEEN, LEFT = 20.0, 14.0, 566.0            # beside the page; between two cards; a team's column
HEAD, LABELS, MAN = 42.0, 22.0, 28.0               # a card's title row; a table's column names; a player's row
CARD, TITLE, EDGE = (0.090, 0.118, 0.157, 0.97), (0.114, 0.149, 0.200, 1.0), (0.204, 0.251, 0.314, 1.0)
LINE, QUIET, HEADING = (0.165, 0.204, 0.259, 1.0), (0.545, 0.592, 0.655, 1.0), (0.620, 0.722, 0.859, 1.0)
GRASS, CHALK = (0.086, 0.133, 0.106, 1.0), (0.62, 0.70, 0.64, 0.30)
YES, NO = 'const.True', 'const.False'
INT = '[%number#1]'

# FM's templates for telephones that hold a row of this page, with the number FM's catalogue knows them by (as in tactics.py)
PLAYER_ROW = ('RecruitmentFocusToolTableBlockPhoneLayout', 'aaf938fd5cc48884f92da232066336ee')
EVENT_ROW = ('LoansBlockOutOnLoan_Phone', '810a87afefc35ee4b98495c2d6f2d705')
TABLE_ROW = ('LoansBlockSuggestions_Phone', '0183bee96a3bacd46b8cf4a68d84b9b5')
PICK_ROW = ('HallOfFameBlock-Phone', 'e4d625eada7f5494995fba53bdf50064')
PAGE = ('PassMaps_BlockPhone', 'e1464e7c18a5fab47b7ddbc32854c837')      # the page itself: FM's file of the match doesn't know pass maps and heat maps
DUGOUT = ('Dugout_4x2', 'a06437511db2d4c43a714c317442d40f')     # FM's own
BREAK = ('DebugNewsRow', '7ff681c74cf201743938ee26a042e544')      # what the plugin's report at half-time and full time reads

# a player's figures: heading, how wide, how it is written
FIGURES = (('Distance', 64.0), ('Passes', 62.0), ('Key', 39.0), ('Rating', 52.0))

# FM's places for shots: how far from the goal line and from the attacker's left, as shares of the pitch
PLACES = (('LocationSixYardBox', .050, .50), ('LocationPenaltyBoxLeftClose', .062, .315), ('LocationPenaltyBoxRightClose', .062, .685),
          ('LocationPenaltyBoxNearSpot', .125, .50), ('LocationPenaltyBoxLeftCorner', .130, .315), ('LocationPenaltyBoxRightCorner', .130, .685),
          ('LocationOutsideBoxLeftCornerFlag', .085, .12), ('LocationOutsideBoxRightCornerFlag', .085, .88),
          ('LocationOutsideBoxLeftCentral', .225, .36), ('LocationOutsideBoxRightCentral', .225, .64),
          ('LocationOutsideBoxWideLeft', .225, .13), ('LocationOutsideBoxWideRight', .225, .87), ('LocationOutsideBoxFarFromGoal', .345, .50))
PITCH, DISC = (496.0, 224.0), 29.0

# the match's figures, each once: FM's row of it in the match viewer, FM's name for the figure, our words where FM's are too long
STATS = (('xG', 'ExpectedGoals', 'Expected goals'), ('ShotsOnTarget', 'ShotsOnTarget', 'On target'), ('Possession', 'TotalPossession', 'Possession'),
         ('PassesCompleted', 'PassCompletionPercentage', 'Passes made'), ('Corners', 'Corners', 'Corners'), ('Tackles', 'TackleCompleted', 'Tackles won'),
         ('Fouls', 'FoulsMade', 'Fouls'), ('DistanceCovered', 'DistanceRan', 'Distance'))


# These patches stand at 16:9 too since the plugin's own pages do (MatchGrid.cs, MatchBreak.cs; the owner, 27 Dec 2026 22:19: "Build all as drawn"): they are what
# those pages read. The page of cards below, seen where the plugin's isn't, was laid out for 21:9; its middle is what is left between the teams
_on = patch


class Page(Parts):
    """tactics.py's Parts with copies from FM's other files too, and overview.py's for texts and names"""

    def __init__(self, ctx, name, empty=False, start=1794000000):
        super().__init__(ctx, name, empty, start); self.b = Build(ctx, self.t); self.b.uid = start + 5000000; self.put = self.style.put

    def tree(self, name):
        if name not in self.src:
            files = [self.ctx.other(f) for f in (GLOBAL, GAMEWORLD, MATCH)]
            self.src[name] = Tree(next((f for f in files if name in f), {name: None})[name] or self._lost(name))
        return self.src[name]

    @staticmethod
    def _lost(name): raise Unexpected(f'no {name}')

    def named(self, src, name, kind=None): return _only([r for r in self.tree(src).named(name) if kind in (None, _kind(self.tree(src), r))], f'{src} #{name}')
    # a name counts for the plugin (and for Unity) only with its flag: without it the element has none in the game (0.17's first build)
    def _called(self, rid, name):
        if name: _set(self.t, rid, name=name)
        return rid
    def bare(self, parent, src, rid, name='', classes=(), **style): return self._styled(self._called(_bare(self.t, self.tree(src), rid, parent, self.b._id(), list(classes)), name), style)
    def copy(self, parent, src, rid, **style): return self._styled(_copy(self.t, self.tree(src), rid, parent, self.b._id()), style)
    def under(self, parent, name='', **paths): return self._called(self.b.names(parent, 'flex-grow-class', name=name, **paths), name)

    def _styled(self, rid, style):
        if style: self.put(rid, **style)
        return rid

    def row(self, parent, name='', **style): return self.box(parent, name, ['row-direction-normal'], **{'align_items': 'center', **style})

    def say(self, parent, path, size, classes=('body-lg-regular', 'global-text-primary'), **style):
        """FM's text at path"""
        r = self.b.text(parent, path, *classes); return self.put(r, font_size=float(size), white_space='nowrap', **{**_gap(), **style})

    def write(self, parent, fmt, size, *values, classes=('body-lg-regular', 'global-text-primary'), **style):
        """our words, with FM's values in them"""
        r = self.b.words(parent, fmt, *classes, values=values); return self.put(r, font_size=float(size), white_space='nowrap', **{**_gap(), **style})

    def ask(self, rid, key, **swaps):
        """other values in the arguments of FM's function: path=..., text=..., number=..., the first of each kind"""
        kinds = {'path': (GP_T, lambda v: b'\x01' + vs(v.encode())), 'text': (STR_T, lambda v: b'\x01' + vs(v.encode())),
                 'number': (INT_T, lambda v: int(v).to_bytes(4, 'little', signed=True))}
        f = _fn(_data(self.t, rid)[key]); a = bytes(f['m_argumentBytes'])
        for k, v in swaps.items(): a = _swap_arg(a, kinds[k][0], kinds[k][1](v))
        f['m_argumentBytes'] = list(a); return rid

    def card(self, parent, name, words=None, note=None, **style):
        """a card with its title row; (the card, the title row)"""
        c = self.box(parent, name, background_color=CARD, overflow='hidden', **_edge(1.0, EDGE), **_round(6.0), **{'flex_shrink': 1, **style})
        head = self.row(c, 'OlrCardHead', height=HEAD - 8.0, flex_shrink=0, background_color=TITLE, border_bottom_width=1.0, border_bottom_color=EDGE, **_pad(0, 13))
        if words: self.title(head, words)
        self.box(head, 'OlrSpace', flex_grow=1)
        if note: self.write(head, note, 13, classes=('body-lg-regular', 'global-text-secondary'))
        return c, head

    def title(self, parent, words): return self.write(parent, words, 17, classes=('thematic-lg',), color=HEADING, flex_shrink=0)

    def list(self, parent, name, src, rid, path, row, high, param='row'):
        """FM's list, its rows from a template of ours"""
        new = self.bare(parent, src, rid, name, ['flex-grow-class', 'non-alternating-list'], flex_basis=0.0, flex_shrink=1); d = _data(self.t, new)
        d['Binding'].update(m_kind=1, m_direct={**d['Binding']['m_direct'], 'Path': {'m_path': path}}); d['Binding_UxmlAttributeFlags'] = 1
        d['RowTemplate']['m_AssetGUID'] = row[1]; _set(self.t, new, FixedElementSize=float(high), RowParamName=param, AlternateRows=0); return new

    def coloured(self, parent, name, **style):
        """FM's element that gives what is in it the team's shirt: the first thing its first colour, texts of FM's class its second. It asks with
        `team` and `kittype`, as FM's coloured scoreboard does"""
        s = self.board(); return self._styled(_bare(self.t, s, _only(s.named('HomeTeam'), 'colours'), parent, self.b._id(), [], name), style)

    def board(self):
        if 'board' not in self.src:
            from engine import load
            self.src['board'] = _only([t for t in (Tree(o) for o in load(self.ctx.src, MATCH).objects if o.type.name == 'MonoBehaviour' and o.peek_name() == 'Scoreboard') if t.named('EFLShared')], 'coloured scoreboard')
        return self.src['board']

    def badge(self, parent, team, size, **style):
        """a club's badge, a nation's flag"""
        holder = self.box(parent, 'OlrBadge', width=size, height=size, flex_shrink=0, **style); names = self.b.names(holder, name='OlrBadgeOf', Team=team); s = self.tree('TeamIcon48px')
        for k in s.children(next(r for r in s.refs if _kind(s, r) == 'BindingExpect')): _copy(self.t, s, k, names, self.b._id())
        todo = [names]
        while todo:
            r = todo.pop(); todo += self.t.children(r)
            if self.t.refs[r]['data'].get('m_TemplateAlias'): self.put(r, width=size, height=size, align_self='center', **_gap(), **_pad(0))
        return holder

    def expect(self, *names):
        """the first element of a row: what its list hands it"""
        s = self.tree('TeamNameDropdownRow'); r = next(r for r in s.refs if _kind(s, r) == 'BindingExpect')
        new = self.bare(self.root, 'TeamNameDropdownRow', r, 'OlrRow', ['flex-grow-class']); d = _data(self.t, new)
        lists = [k for k, v in d.items() if isinstance(v, list) and v and isinstance(v[0], dict) and 'name' in v[0]]
        one = d[_only(lists, 'names')]; like = copy.deepcopy(one[0]); one.clear()
        # the row copied is a club's: 0 is FM's own number for "any kind of value"
        for n in names: one.append({**copy.deepcopy(like), 'name': n, 'type': {'id': 0}, 'isOptional': 0})
        return new


# ---------------------------------------------------------------- the rows
@_on(GAMEWORLD, "Match > Paused: a player's row, with face, position and figures")
def player_row(ctx):
    p = Page(ctx, PLAYER_ROW[0], True, 1794000000); t = p.t; s = 'AllPlayerStatsRow'; f = p.tree(s)
    line = p.row(p.expect('row'), 'OlrMan', height=MAN, border_bottom_width=1.0, border_bottom_color=LINE, **_pad(0, 10))
    pill = p.bare(line, s, 1029, 'OlrManPlace', [], width=52.0, height=18.0, flex_grow=0, flex_shrink=0, align_items='center', justify_content='center', **_round(3.5), **_gap(0, 8, 0, 0))
    p.bare(pill, s, 1047, '', ['condensed-sm-strong', 'global-text-primary'], font_size=13.0, white_space='nowrap', **_gap(), **_pad(0))
    face = p.b.names(line, name='OlrManFace', person='row.Player'); p.put(face, width=22.0, height=22.0, flex_shrink=0, **_gap(0, 7, 0, 0))
    p.instance(face, PICTURE, classes=['thumbnails-alt-person-picture-property-1-32px'], width=22.0, height=22.0, max_width=22.0, max_height=22.0, flex_shrink=0, background_color=GROUND, **_edge(1.0, RING), **_round(11.0))
    name = p.say(line, 'row.Player.ShirtName', 15, flex_shrink=1, flex_grow=0, min_width=0.0, text_align='middle-left'); _set(t, name, SquashToFit=1, DisableLinkStyling=1)
    # goals, assists, cards, on for another: each only where there is one
    marks = p.row(line, 'OlrManMarks', flex_shrink=0, margin_left=5.0); q = p.tree('SquadOverviewPlayerBlock')
    ball = p.bare(p.above(marks, 'row.Goals', 0, 'OlrManGoals'), s, 1020, '', []); p.put(p.bare(ball, s, 1041), width=13.0, height=13.0)
    _bigger(p, ball, 13.0)
    for path, colour in (('row.YellowCardedInMatch', (0.945, 0.769, 0.059, 1.0)), ('row.RedCardedInMatch', (0.851, 0.224, 0.224, 1.0))):
        seen = _only([r for r in q.refs if _kind(q, r) == 'SIVisible' and (_data(q, r)['Binding'].get('m_direct') or {}).get('Path', {}).get('m_path', '').lower() == path.replace('row.', 'playerinfo.').lower()], path)
        new = p.bare(marks, 'SquadOverviewPlayerBlock', seen, 'OlrManCard', [], margin_left=3.5, flex_shrink=0); _data(t, new)['Binding']['m_direct']['Path']['m_path'] = path
        p.box(new, 'OlrCardShape', width=8.0, height=12.0, background_color=colour, **_round(1.5))
    on = p.above(marks, 'row.IncidentType', None, 'OlrManOn'); p.box(on, 'OlrManOnPicture', ['game-concepts-sub-on_small'], width=13.0, height=13.0)
    p.box(line, 'OlrSpace', flex_grow=1, flex_basis=0.0)
    w = dict(FIGURES); at = dict(text_align='middle-right', flex_shrink=0, flex_grow=0); quiet = ('body-lg-regular', 'global-text-secondary')
    p.write(line, '[%distance#1]', 13, ('row.DistanceRan', 'distance (input in kilometres)'), classes=quiet, width=w['Distance'], **at)
    p.write(line, INT + '/[%number#2]', 13, 'row.PassCompleted', 'row.PassAttempts', classes=quiet, width=w['Passes'], **at)
    p.say(line, 'row.KeyPasses', 13, quiet, width=w['Key'], **at)
    # the rating in the colour the squad bar gives it (matchbars.py)
    old = _only(q.named('Background'), 'rating'); rate = p.bare(line, 'SquadOverviewPlayerBlock', old, 'OlrManRating', [], width=w['Rating'], flex_shrink=0, justify_content='center')
    p.ask(rate, 'BindFunction', text='OlrTextStyle', path='row.TotalRating')
    figure = p.bare(rate, 'SquadOverviewPlayerBlock', q.children(old)[0], '', ['condensed-sm-strong', 'olr-sq-rate'], font_size=18.0, text_align='middle-right', **_gap(), **_pad(0)); _reads_from(p, figure, 'row.TotalRating')
    p.save(); return f'{MAN:.0f} high'


def _bigger(p, setter, size):
    """FM's picture for a number of goals keeps its own size by class; ours is written on what holds it"""
    p.put(setter, flex_shrink=0, align_items='center', justify_content='center')


def _reads_from(p, text, path):
    """a text of FM's that writes a value its own way, for another value"""
    d = _data(p.t, text)['TextBinding']
    if d['m_kind'] == 1: d['m_direct']['Path']['m_path'] = path; return
    f = _fn(d); args = _args(bytes(f['m_argumentBytes'])); at = _only([i for i, (tn, v) in enumerate(args) if b'playerinfo.' in v], 'value')
    tn, v = args[at]; start = v.index(b'playerinfo.') - 1; n = v[start]; args[at] = (tn, v[:start] + vs(path.encode()) + v[start + 1 + n:]); f['m_argumentBytes'] = list(_bytes(args))


def _above(p, parent, path, than, name):
    """there while FM's number at path is more than this one; None: while it is one of FM's two kinds of change of players"""
    s = 'AllPlayerStatsRow'; sw = p.bare(parent, s, 1007 if than is not None else 1006, name, [], flex_shrink=0)
    if than is not None: p.ask(sw, 'Binding', path=path, number=than)
    p.box(sw, 'OlrNone', width=0.0, height=0.0); return p.box(sw, 'OlrSome', margin_left=3.5, flex_shrink=0)


Page.above = _above


@_on(GAMEWORLD, 'Match > Paused: an event of the match')
def event_row(ctx):
    p = Page(ctx, EVENT_ROW[0], True, 1794020000); s = 'MatchEvents2DPitchRow'
    line = p.row(p.expect('row'), 'OlrEvent', height=21.0, **_pad(0, 4))
    p.bare(line, s, 1037, '', [], width=13.0, height=13.0, flex_shrink=0, **_gap(0, 6, 0, 0))
    p.say(line, 'row.TimeString', 13, ('body-lg-regular', 'global-text-secondary'), width=32.0, flex_shrink=0)
    name = p.say(line, 'row.Player.ShirtName', 13, flex_shrink=1, min_width=0.0); _set(p.t, name, SquashToFit=1, DisableLinkStyling=1)
    p.save(); return True


@_on(GAMEWORLD, 'Match > Paused: a club of the live table')
def table_row(ctx):
    p = Page(ctx, TABLE_ROW[0], True, 1794030000); s = 'MatchLeagueTableRow'; f = p.tree(s)
    row = p.expect('row', 'match'); line = p.row(row, 'OlrClub', height=CLUB, **_pad(0, 10, 0, 0))
    own = p.bare(line, s, _only(f.named('UserTeamHighlight'), 'own club'), 'OlrClubOwn', ['absolute-position-fill-container'])
    place = _only([r for r in f.refs if _kind(f, r) == 'SIVisible' and b'StageQualificationPlaceColorGroupId' in bytes(_fn(_data(f, r)['Binding'])['m_argumentBytes'] or [])], 'colour of the place')
    slot = p.box(line, 'OlrClubPlace', width=3.5, height=CLUB, flex_shrink=0)
    for r in f.children(place):
        seen = p.bare(slot, s, place, '', [], height=CLUB); colour = p.bare(seen, s, r, '', [], height=CLUB)
        p.put(p.bare(colour, s, _only(f.named('Rectangle'), 'colour'), '', []), width=3.5, height=CLUB)
    p.say(line, 'row.TablePosition', 13, width=24.0, flex_shrink=0, text_align='middle-center')
    p.badge(line, 'row.Team', 17.0, margin_right=6.0)
    name = p.say(line, 'row.Team.Name', 13, flex_shrink=1, flex_grow=1, flex_basis=0.0, min_width=0.0, text_align='middle-left'); _set(p.t, name, SquashToFit=1, DisableLinkStyling=1)
    for (_, w), path in zip(TABLE, ('row.LeagueGamesPlayed', 'row.LeagueGoalDifference', 'row.LeaguePoints')):
        p.say(line, path, 13, ('body-lg-regular', 'global-text-primary' if path.endswith('Points') else 'global-text-secondary'), width=w, flex_shrink=0, text_align='middle-right')
    p.save(); return True


CLUB = 24.0                                         # nine of them, and no part of a tenth
TABLE = (('P', 22.0), ('GD', 36.0), ('Pts', 34.0))


@_on(GAMEWORLD, 'Match > Paused: a player to see the heat map of')
def pick_row(ctx):
    p = Page(ctx, PICK_ROW[0], True, 1794040000)
    p.say(p.row(p.expect('row'), 'OlrPick'), 'row.Player.InitialSurname', 13, ('body-lg-regular', 'global-text-primary', 'sitext-hover-cursor'))
    p.save(); return True


# ---------------------------------------------------------------- the page
def _team(p, column, home):
    """a team's column: its eleven, its passes and a heat map, for the away team mirrored"""
    which = 'Home' if home else 'Away'; t = p.t
    side = p.under(column, f'Olr{which}', team=f'match.{which}Team', kittype='match.KitShirtStyle', isHomeTeam=YES if home else NO, tactic='match.Tactic')
    # ---- the eleven, under the club's colour
    c = p.box(side, 'OlrEleven', background_color=CARD, overflow='hidden', flex_grow=536, flex_basis=0.0, flex_shrink=1, **_edge(1.0, EDGE), **_round(6.0))
    head = p.row(c, 'OlrElevenHead', height=HEAD, flex_shrink=0, background_color=TITLE, **_pad(0, 13, 0, 17))
    wash = p.coloured(head, 'OlrElevenWash', position='absolute', left=0.0, top=0.0, bottom=0.0, right=0.0); p.box(wash, 'OlrWash', flex_grow=1, opacity=0.22)
    edge = p.coloured(head, 'OlrElevenEdge', position='absolute', left=0.0, top=0.0, bottom=0.0, width=6.0); p.box(edge, 'OlrEdge', flex_grow=1)
    p.badge(head, 'team', 28.0, margin_right=10.0)
    p.say(head, 'team.Name', 21, ('thematic-lg', 'global-text-primary'), flex_shrink=0, margin_right=11.0)
    p.say(head, 'tactic.FormationName', 15, ('body-lg-regular', 'global-text-secondary'), flex_shrink=1)
    names = p.row(c, 'OlrElevenNames', height=LABELS, flex_shrink=0, border_bottom_width=1.0, border_bottom_color=LINE, **_pad(0, 10)); p.box(names, 'OlrSpace', flex_grow=1)
    for word, w in FIGURES: p.write(names, word, 12, classes=('body-lg-regular', 'global-text-secondary'), width=w, flex_shrink=0, text_align='middle-right')
    p.list(c, 'OlrElevenList', 'AllPlayerStats', p.find('AllPlayerStats', 'StreamedObjectList'), 'match.PlayerMatchStatsOnPitch', PLAYER_ROW, MAN)
    # ---- where they stood and passed; where a player was
    low = p.box(side, 'OlrMaps', ['row-direction-normal'], flex_grow=463, flex_basis=0.0, flex_shrink=1, align_items='stretch', margin_top=BETWEEN)
    for n, what in enumerate((_passing, _heat) if home else (_heat, _passing)): what(p, low, dict(flex_grow=1, flex_basis=0.0, margin_left=BETWEEN if n else 0.0))


def _passing(p, low, at):
    c, _ = p.card(low, 'OlrPassing', 'Passing', 'Where they stood', **at); s = 'TeamPassMap_4x6'
    ask = p.bare(c, s, p.find(s, 'BindingSetter'), 'OlrPassingAsk', ['flex-grow-class'])
    there = p.bare(ask, s, p.named(s, 'DataAvailableSwitch'), 'OlrPassingThere', ['flex-grow-class'])
    p.bare(p.box(there, 'OlrPassingMap', flex_grow=1, **_pad(6, 7)), s, p.find(s, 'FMPassMapPanel'), 'OlrPassMap', ['colours-pass-maps-key', 'flex-grow-class'])
    _nothing(p, there, 'No passes yet')


def _nothing(p, parent, words): p.write(p.box(parent, 'OlrNothing', flex_grow=1, align_items='center', justify_content='center'), words, 14, classes=('body-lg-regular', 'global-text-secondary'))


def _heat(p, low, at):
    c, head = p.card(low, 'OlrHeat', 'Heat map', **at); s = 'HeatMapsMatch_4x6'; f = p.tree(s); t = p.t
    mode = p.bare(None or c, s, p.find(s, 'BindingVariables'), 'OlrHeatMode', ['flex-grow-class']); ask = p.bare(mode, s, p.find(s, 'BindingSetter'), 'OlrHeatAsk', ['flex-grow-class'])
    # the title row goes in there too: the player's name in it is what the map asks for
    kids = t.refs[c]['data']['m_Children']; kids[:] = [k for k in kids if k['rid'] != head]; t.refs[ask]['data']['m_Children'].append({'rid': head}); t.refs[head]['data']['m_Parent'] = {'rid': ask}
    d = 'ClubHistoryBlock'; menu = p.bare(head, d, p.find(d, 'SIDropdown'), 'OlrHeatWho', ['tifo-dropdown', 'row-direction-normal'], align_items='center', max_width=160.0, flex_shrink=1, **_gap())
    m = _data(t, menu); m['SelectionValueBinding'] = {**m['SelectionValueBinding'], 'm_path': 'person'}; m['RowTemplate']['m_AssetGUID'] = PICK_ROW[1]
    p.ask(menu, 'BindChoicesFunction', path='match.HeatMapHomeTeamPlayerList'); p.box(menu, 'OlrHeatMore', ['ui-concepts-chevron-down_small'], width=12.0, height=12.0, flex_shrink=0, margin_left=4.0)
    there = p.bare(ask, s, p.named(s, 'BindableSwitchElement', 'BindableSwitchElement'), 'OlrHeatThere', ['flex-grow-class'])
    p.bare(p.box(there, 'OlrHeatMap', flex_grow=1, **_pad(6, 7)), s, p.find(s, 'FMHeatMap'), 'OlrHeatFigure', ['colours-heat-maps-key'], flex_grow=1)
    _nothing(p, there, 'Nothing to show yet'); return menu


def _momentum(p, column):
    c, head = p.card(column, 'OlrMomentum', 'Momentum', flex_grow=223, flex_basis=0.0)
    for side, up in (('Home', True), ('Away', False)):
        who = p.b.names(head, 'row-direction-normal', name=f'OlrMomentum{side}', team=f'match.{side}Team', kittype='match.KitShirtStyle'); p.put(who, align_items='center', margin_left=13.0, flex_shrink=0)
        dot = p.coloured(who, 'OlrMomentumDot', width=10.0, height=10.0, margin_right=6.0, flex_shrink=0); p.box(dot, 'OlrDot', flex_grow=1, **_edge(1.0, CHALK), **_round(5.0))
        p.say(who, 'team.AbbreviatedName', 13, ('body-lg-regular', 'global-text-secondary')); p.write(who, ' up' if up else ' down', 13, classes=('body-lg-regular', 'global-text-secondary'), margin_left=3.5)
    row = p.box(c, 'OlrMomentumRow', ['row-direction-normal'], flex_grow=1, flex_basis=0.0, align_items='stretch', **_pad(4, 8))
    s, m = 'MatchMomentumTile_4x6_4x8', 'MatchViewer_12x4'
    def events(side):
        box = p.box(row, f'OlrEvents{side}', width=183.0, flex_shrink=0)
        p.list(box, f'OlrEvents{side}List', 'AllPlayerStats', p.find('AllPlayerStats', 'StreamedObjectList'), f'match.Incidents{side}Team', EVENT_ROW, 21.0)
    events('Home')
    names = p.under(row, 'OlrMomentumAsk', matchMomentumObservation='match.MatchMomentum'); p.put(names, flex_grow=1, flex_basis=0.0, **_gap(0, 10, 0, 10))
    p.bare(names, s, p.find(s, 'FMMatchMomentumChart'), 'OlrMomentumChart', ['graph_datavis_accent_background'], flex_grow=1)
    events('Away')


def _pitch(p, row):
    c = p.box(row, 'OlrPitch', overflow='hidden', flex_grow=1, flex_basis=0.0, background_color=CARD, **_edge(1.0, EDGE), **_round(6.0)); s = 'MatchViewer_12x4'
    # its players ask whether their numbers are shown, and each without an answer is a fault in FM's log (80 of them in the owner's match on 0.19.0)
    named = p.under(c, 'OlrPitchNumbers', showKitNumber='const.True'); p.put(named, **_gap())
    p.bare(named, s, p.find(s, 'FMMatchSimulationWidget'), 'FMMatchSimulationWidget', ['tile-states-match-2d-pitch-12x4'], flex_grow=1)


def _shots(p, row):
    c, head = p.card(row, 'OlrShots', 'Shots', 'From where, with expected goals', flex_grow=1, flex_basis=0.0, margin_left=BETWEEN)
    room = p.box(c, 'OlrShotsRoom', flex_grow=1, align_items='center', justify_content='center'); w, h = PITCH
    pitch = p.box(room, 'OlrShotsPitch', width=w, height=h, flex_shrink=0, background_color=GRASS, **_edge(1.0, CHALK), **_round(2.0))
    p.box(pitch, 'OlrHalf', position='absolute', left=w / 2 - 1.0, top=0.0, bottom=0.0, width=1.0, background_color=CHALK)
    p.box(pitch, 'OlrCircle', position='absolute', left=w / 2 - 32.0, top=h / 2 - 33.0, width=64.0, height=64.0, **_edge(1.0, CHALK), **_round(32.0))
    for deep, wide in ((16.5 / 105, 40.3 / 68), (5.5 / 105, 18.3 / 68)):
        for at in ('left', 'right'): p.box(pitch, 'OlrBox', position='absolute', top=h * (1 - wide) / 2 - 1.0, width=w * deep, height=h * wide, **{at: -1.0}, **_edge(1.0, CHALK))
    for home in (True, False):
        which = 'Home' if home else 'Away'
        team = p.b.names(pitch, name=f'OlrShots{which}', team=f'match.{which}Team', kittype='match.KitShirtStyle', shots=f'match.{which}ShotMap.ShotLocationPitch')
        p.put(team, position='absolute', left=0.0, top=0.0, right=0.0, bottom=0.0); _set(p.t, team, pickingMode=1)
        for place, deep, left in PLACES:
            # the home team attacks to the right, so its left is up; the away team the other way round
            x, y = (w * (1 - deep), h * left) if home else (w * deep, h * (1 - left))
            zone = p.b.names(team, name='OlrShot', zone=f'shots.{place}'); p.put(zone, position='absolute', left=x - 28.0, top=y - DISC / 2 - 2.0, width=56.0, align_items='center')
            some = p.above(zone, 'zone.SubjectStatValue', 0, 'OlrShotThere'); p.put(some, margin_left=0.0, align_items='center')
            disc = p.coloured(some, 'OlrShotDisc', width=DISC, height=DISC, flex_shrink=0)
            fill = p.box(disc, 'OlrShotFill', flex_grow=1, align_items='center', justify_content='center', **_edge(1.0, (1.0, 1.0, 1.0, 0.55)), **_round(DISC / 2))
            p.say(fill, 'zone.SubjectStatValue', 15, ('condensed-sm-strong', 'fm-club-secondary-color'), text_align='middle-center')
            p.write(some, '[%fraction#1-.2]', 11, 'zone.XgValue', classes=('condensed-sm-strong', 'global-text-primary'), margin_top=0.5)


def _table(p, row):
    c, head = p.card(row, 'OlrTable', None, flex_grow=496, flex_basis=0.0)
    other, own = p.b.when(c, 'match.MatchHasLiveLeagueTable', 'flex-grow-class', inner=('flex-grow-class',), name='OlrTableOr')
    t = p.t; kids = t.refs[c]['data']['m_Children']; kids[:] = [k for k in kids if k['rid'] != head]; gone = [head] + t.children(head)     # each side has a title row of its own
    for r in gone: t.refs.pop(r)
    t.R[:] = [x for x in t.R if x['rid'] in t.refs]
    def top(side, words):
        h = p.row(side, 'OlrCardHead', height=HEAD - 8.0, flex_shrink=0, background_color=TITLE, border_bottom_width=1.0, border_bottom_color=EDGE, **_pad(0, 10, 0, 13)); p.title(h, words); p.box(h, 'OlrSpace', flex_grow=1); return h
    h = top(own, 'Live table')
    for word, w in TABLE: p.write(h, word, 12, classes=('body-lg-regular', 'global-text-secondary'), width=w, flex_shrink=0, text_align='middle-right')
    s = 'MatchLiveLeagueTableTile_2x4'; p.list(own, 'OlrTableList', s, p.find(s, 'StreamedObjectList'), 'match.MatchLiveLeagueTable', TABLE_ROW, CLUB)
    top(other, 'Latest scores'); s = 'LatestScoresTile'; p.bare(other, s, p.find(s, 'StreamedObjectList'), 'OlrScoresList', ['flex-grow-class'], flex_basis=0.0)


def _stats(p, row):
    c, _ = p.card(row, 'OlrStats', 'Match stats', flex_grow=510, flex_basis=0.0, margin_left=BETWEEN); body = p.box(c, 'OlrStatsRows', flex_grow=1, justify_content='space-around', **_pad(4, 13)); s, v = 'MatchStats_4x6', 'MatchViewer_12x4'
    f, g = p.tree(s), p.tree(v); bar = next(r for r in f.refs if _kind(f, r) == 'SIProgressBar'); parts = f.children(bar)
    viewer = set(subtree(g, _only(g.named('homestats'), 'home side of the match viewer')))
    for name, figure, words in STATS:
        line = p.row(body, 'OlrStat', height=22.0, flex_shrink=1); r = _only([x for x in g.named(name) if x in viewer], name)
        value = _only([x for x in g.named('Left-frame') if g.refs[x]['data']['m_Parent']['rid'] == r], 'value')
        for home in (True, False):
            if not home: p.write(line, words, 13, classes=('body-lg-regular', 'global-text-secondary'), width=110.0, flex_shrink=0, text_align='middle-center')
            cells = [lambda: _value(p, line, g, value, home), lambda: _bar(p, line, s, bar, parts, figure, home)]
            for cell in cells if home else reversed(cells): cell()


def _value(p, line, g, value, home):
    """FM's figure as the match viewer writes it, with FM's mark on the better side's"""
    new = p.box(line, 'OlrStatValue', width=54.0, flex_shrink=0, align_items='flex-start' if home else 'flex-end'); t = p.t
    first = _copy(t, g, g.children(value)[0], new, p.b._id()); todo = [first]
    while todo:
        r = todo.pop(); todo += t.children(r); d = _data(t, r)
        if not home:
            for k in ('Binding', 'BindFunction', 'TextBinding'):
                if not d.get(k): continue
                if 'm_direct' in d[k]: d[k]['m_direct']['Path']['m_path'] = _other(d[k]['m_direct']['Path']['m_path'])
                f_ = _fn(d[k]); f_['m_argumentBytes'] = list(_swapped(bytes(f_['m_argumentBytes'] or [])))
        if _kind(t, r) == 'SIText': p.put(r, font_size=14.0, white_space='nowrap', **_gap(), **_pad(0))
        else: p.put(r, align_items='flex-start' if home else 'flex-end', align_self='flex-start' if home else 'flex-end', flex_grow=0, width=None, min_width=0.0, **_pad(0))


def _other(s): return s.replace('HomeStats', 'AwayStats').replace('homestats', 'awaystats')


def _swapped(b):
    """the other team's figure: both names are as long as each other"""
    for a, z in ((b'HomeStats', b'AwayStats'), (b'homestats', b'awaystats')): b = b.replace(a, b'\0' * 9).replace(z, a).replace(b'\0' * 9, z)
    return b


def _bar(p, line, s, bar, parts, figure, home):
    """FM's bar of two sides, one for each team: its share of the two in its colour, from the words outwards"""
    new = p.bare(line, s, bar, 'OlrStatBar', ['left-right-progress-bar-track'], flex_grow=1, flex_basis=0.0, height=6.0, overflow='hidden', background_color=(0.043, 0.063, 0.086, 1.0), flex_direction='row-reverse' if home else 'row', **_round(3.0))
    d = _data(p.t, new); f = _fn(d['BindFunction']); own, other = ('HomeStats', 'AwayStats') if home else ('AwayStats', 'HomeStats')
    f['m_argumentBytes'] = list(_swap_arg(bytes(f['m_argumentBytes']), PL_T, b'\x02' + b''.join(b'\x01' + vs(f'{x}.{figure}'.encode()) for x in (own, other))))
    left = p.bare(new, s, parts[0], 'custom-slidable-bar-left', [], **_pad(0)); p.bare(new, s, parts[1], 'custom-slidable-bar-right', [], flex_grow=1)
    team = p.b.names(left, 'flex-grow-class', name='OlrStatTeam', team='match.' + ('Home' if home else 'Away') + 'Team', kittype='match.KitShirtStyle')
    p.box(p.coloured(team, 'OlrStatColour', flex_grow=1), 'OlrStatFill', flex_grow=1, **_round(3.0))


def _dugout(p, row):
    c = p.box(row, 'OlrDugout', background_color=CARD, overflow='hidden', flex_grow=470, flex_basis=0.0, flex_shrink=1, margin_left=BETWEEN, **_edge(1.0, EDGE), **_round(6.0))
    p.instance(c, DUGOUT, 'OlrDugoutFm', ['flex-grow-class'], flex_grow=1)


# where the plugin's page leaves room for the pitch while its own measure isn't there yet (MatchStage.Hole at 2,257 units)
NOW_PITCH = dict(left=216.0, top=265.0, width=680.0, height=441.0)
NOW_AWAY = -4000.0                                 # out of the screen: a press beside something on the page must never reach a button of FM's under it


def _now(p, side):
    """What the plugin's page of a running match (MatchNow.cs) needs of FM, by these names. The pitch is seen, through a hole in that page. The
    rest is read off FM's elements and stands out of the screen: both passing maps, the momentum, the dugout with its buttons"""
    now = p.box(side, 'OlrNow', flex_grow=1, overflow='hidden'); s = 'MatchViewer_12x4'
    named = p.under(now, 'OlrNowPitch', showKitNumber=YES); p.put(named, position='absolute', overflow='hidden', **NOW_PITCH, **_gap())
    p.bare(named, s, p.find(s, 'FMMatchSimulationWidget'), 'FMMatchSimulationWidget', ['tile-states-match-2d-pitch-12x4'], flex_grow=1)
    _read(p, now)


def _read(p, parent, of='match', dugout=True):
    """what the plugin reads off FM's own elements, out of the screen: both passing maps, the momentum, the dugout with its buttons.
    of: what FM calls the match on that page; one that is over has no dugout"""
    t = p.t; read = p.box(parent, 'OlrNowRead', position='absolute', left=NOW_AWAY, top=0.0, width=1200.0, height=760.0, opacity=0.0)
    s = 'TeamPassMap_4x6'
    for i, which in enumerate(('Home', 'Away')):
        # not through FM's own function (as in _passing): that keeps the map it was given at kick-off, an empty one, for the whole match (0.20, 0.21.1).
        # Nothing but the plugin's own ask may hold the map either, or FM doesn't work it out again: so no size of the pitch from it
        names = p.under(read, f'OlrNow{which}', team=f'{of}.{which}Team', kittype=f'{of}.KitShirtStyle', isHomeTeam=NO if i else YES, **({'tactic': 'match.Tactic'} if of == 'match' else {}), passmap=f'{of}.{which}PassMap')
        p.put(names, position='absolute', left=i * 560.0, top=0.0, width=525.0, height=340.0, **_gap())
        shown = p.bare(names, s, p.find(s, 'FMPassMapPanel'), f'OlrNowPass{i}', ['colours-pass-maps-key', 'flex-grow-class'], flex_grow=1, **_gap())
        d = t.sd(t.refs[shown])['data']
        for size, metres in (('PitchLength', 105.0), ('PitchWidth', 68.0)): d.update({size: metres, size + '_UxmlAttributeFlags': 1}); d.update({size + 'Binding_UxmlAttributeFlags': 0}); d[size + 'Binding']['m_path'] = ''
        _set(t, shown, Orientation=1)                 # lying down, as on Last Match
    s = 'MatchMomentumTile_4x6_4x8'; names = p.under(read, 'OlrNowMomentumAsk', matchMomentumObservation='match.MatchMomentum' if of == 'match' else f'{of}.AnalysisData.MatchMomentumVisual'); p.put(names, position='absolute', left=0.0, top=380.0, width=525.0, height=160.0, **_gap())
    p.bare(names, s, p.find(s, 'FMMatchMomentumChart'), 'OlrNowMomentum', ['graph_datavis_accent_background'], flex_grow=1)
    if not dugout: return read
    p.instance(p.box(read, 'OlrNowDugoutRoom', position='absolute', left=560.0, top=380.0, width=470.0, height=330.0), DUGOUT, 'OlrNowDugout', ['flex-grow-class'], flex_grow=1); return read


@_on(GAMEWORLD, "Match > Half-time and full time: what the plugin's report reads")
def breaks(ctx):
    """The report of a break is the plugin's (MatchBreak.cs); of FM it needs what _read has, and the chances added up through the match"""
    p = Page(ctx, BREAK[0], True, 1794400000); read = _read(p, p.box(p.root, 'OlrBreak', position='absolute', left=0.0, top=0.0, width=1.0, height=1.0, overflow='hidden')); s = 'xGStoryTile_4x4'
    # FM's tile gives its chart this under the name it asks with (its BindingSetter: match.XgValue where there is a match)
    names = p.under(read, 'OlrNowXgAsk', xgStoryReference='match.XgValue', team='match.MatchHumanTeam', TeamRequestingReport='match.MatchHumanTeam'); p.put(names, position='absolute', left=0.0, top=560.0, width=525.0, height=160.0, **_gap())
    p.bare(names, s, p.find(s, 'FMXGMatchStoryChart'), 'OlrNowXg', ['graph_datavis_accent_background'], flex_grow=1); p.save(); return 'five elements to be read'


@_on(GAMEWORLD, "Match > Paused: both teams' data on one page")
def page(ctx):
    p = Page(ctx, PAGE[0], True, 1794100000); t = p.t; at = p.root
    # what FM's own tiles of figures and momentum tell their contents: both teams' shirts and figures, by name
    s = 'MatchStats_4x6'
    for n, name in enumerate(('ReMapper-IsHomeTeam', 'ReMapper-IsAwayTeam')):
        at = p.bare(at, s, p.named(s, name), f'OlrData{n}', ['flex-grow-class', 'align-self-stretch-class'])
        for m in _data(t, at)['Mappings']: m['to']['m_path'] = m['to']['m_path'].replace('ActualFixture', 'match')
    # the plugin's page over FM's own parts; the page below only where the plugin asks for it (its setting off, no room, a fault). FM makes a
    # switch's side when it is first shown, so the one that is not seen costs nothing
    now, at = p.b.when(p.box(at, 'OlrNowRoom', flex_grow=1), NO, 'flex-grow-class', 'align-self-stretch-class', inner=('flex-grow-class',), name='OlrNowOr'); p._called(_only(t.named('OlrNowOr'), 'the choice'), 'OlrNowOr'); _now(p, now)
    # the page's class: what matchday.uss says about the match's screens goes for this one too
    whole = p.box(at, 'OlrMatchData', ['row-direction-normal', 'olr-matchscr'], flex_grow=1, align_items='stretch', **_pad(4, SIDE, 7))
    _team(p, p.box(whole, 'OlrDataHome', width=LEFT, flex_shrink=0), True)
    mid = p.box(whole, 'OlrDataMiddle', flex_grow=1, flex_basis=0.0, **_gap(0, BETWEEN, 0, BETWEEN))
    _team(p, p.box(whole, 'OlrDataAway', width=LEFT, flex_shrink=0), False)
    _momentum(p, mid)
    row = p.box(mid, 'OlrDataPlay', ['row-direction-normal'], flex_grow=398, flex_basis=0.0, flex_shrink=1, align_items='stretch', margin_top=BETWEEN); _pitch(p, row); _shots(p, row)
    row = p.box(mid, 'OlrDataLow', ['row-direction-normal'], flex_grow=361, flex_basis=0.0, flex_shrink=1, align_items='stretch', margin_top=BETWEEN); _table(p, row); _stats(p, row); _dugout(p, row)
    p.save(); return "the plugin's page, or eleven cards"


@_on(MATCH, "Match > Paused: that page in place of FM's grid")
def place(ctx):
    t = _open(ctx, 'OverviewPrototype'); ink = Inline(ctx, t); old = _only(t.named('MatchExperienceGridHuman'), 'grid')
    switch = t.refs[old]['data']['m_Parent']['rid']; like = next(r for r in t.refs if (t.refs[r].get('data') or {}).get('m_TemplateAlias'))
    if len(t.children(switch)) != 2: raise Unexpected('another choice of grids')
    _cut(t, old); new = _instance(t, switch, like, *PAGE, 1794900001, ['flex-grow-class', 'align-self-stretch-class']); _data(t, new)['name'] = 'OlrPaused'
    ink.put(new, flex_grow=1); ink.save(); t.save(); return True


@_on(MATCH, "Match > Half-time and full time: that beside FM's report")
def place_breaks(ctx):
    for i, (name, grid) in enumerate((('HalfTimeTeamReport', 'HalfTimeReport'), ('FullTimeTeamReport', 'FullTimeReport'))):
        t = _open(ctx, name); b = Build(ctx, t); b.uid = 1794950000 + 1000 * i; ink = Inline(ctx, t); at = _parent(t, _only(t.named(grid), "FM's report"))
        # the report of a match long over is this same page of FM's, outside a match: nothing is read there
        if i: at = _while(ctx, t, b, ink, at, 'match.IsViewablePastMatch', False, name='OlrBreakOf')
        like = next(r for r in t.refs if (t.refs[r].get('data') or {}).get('m_TemplateAlias')); new = _instance(t, at, like, *BREAK, 1794960001 + i, []); _data(t, new)['name'] = 'OlrBreakAt'
        ink.put(new, position='absolute', left=0.0, top=0.0, width=1.0, height=1.0, flex_grow=0, overflow='hidden', **_gap()); ink.save(); t.save()
    return 'both reports'


@_on(GLOBAL, "Match report of a finished match: what the plugin's page reads, beside FM's report")
def past(ctx):
    """The report of a match that is over, opened from Fixtures and the like (PastMatchTeamReport), is the plugin's (MatchPast.cs). FM calls the match `fixture` there,
    and that has no MatchMomentum and no XgValue: FM's own tiles take both from its AnalysisData (their BindingSetter). 0.52 and 0.53 asked for the first two, and had neither graph"""
    p = Page(ctx, 'PastMatchTeamReport', start=1794600000); at = _only([r for r in p.t.refs if _kind(p.t, r) == 'BindingRoot'], "the page's root")
    read = _read(p, p.box(at, 'OlrPast', position='absolute', left=0.0, top=0.0, width=1.0, height=1.0, overflow='hidden'), 'fixture', False); s = 'xGStoryTile_4x4'
    names = p.under(read, 'OlrNowXgAsk', xgStoryReference='fixture.AnalysisData.XgStoryVisual', team='fixture.HomeTeam', TeamRequestingReport='fixture.HomeTeam'); p.put(names, position='absolute', left=0.0, top=560.0, width=525.0, height=160.0, **_gap())
    p.bare(names, s, p.find(s, 'FMXGMatchStoryChart'), 'OlrNowXg', ['graph_datavis_accent_background'], flex_grow=1)
    # the thirds are read off FM's own tile: this bundle doesn't know the type of its panel
    p.save(); return 'four elements to be read'
