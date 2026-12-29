"""The player overview, as the owner's old skin had it (22 Dec 2026 22:18: "I really like this overview from my old skin, in place of
what we've currently got. Just appropriated for what we're already using."; 22:25 he chose "Build both" for the drawing). Two places:
 * the head of a player's profile (FM's report-player-banner-max, the widest of its three; PlayerReportHeader holds it): the
   player with Actions, face and shirt | the facts in pairs, two columns of six rows | the coach's or scout's verdict, the badges;
 * the top of the player pop-up (report-player-banner-tooltip), across the whole card: the player | the facts | current and
   potential ability in words, which the Coach Report panel beside it had (patches.TIP_PLAN gives the banner its room).
The arrangement is a drawing of our own; every element is one of FM's, with FM's own data.

Rules:
 * no field is empty. FM leaves some facts out (another club's player has no condition, a free agent no contract, an academy
   player no last club): such a pair has a stand-in, and FM's switch shows one of the two. It makes a side only when that side is
   first shown, so the stand-ins cost nothing;
 * FM says what may be seen: `player.CanViewPlayerInjuryRisk` is its own test for one's own players;
 * a value never proves itself by being missing: "No" and "None" stand only where FM says so.

Styles: overview.uss (.olr-ov-*). Sizes of single elements are written into the templates (pitch.Inline), which costs the
sheets nothing. Imported by patches.py before bubbles.py (one size for the rating bubbles) and hands.py."""
import copy
import struct

from engine import BOOL_T, ENUM_T, GAMEWORLD, GLOBAL, GP_T, INT_T, STR_T, TL_T, Tree, arg, patch, vs
from negotiation import _bare, _box, _copy, _kind, _parent, _texts, _text_of
from pitch import Inline, Share, _instance, _twin
from popup import WHOLE, Unexpected, _classes, _cut, _data, _dress, _instances, _only, _open, _set
from rework import _move

UID = 1801000001
SINGLE_T = b'SI.VisualScripting.SingleVisualArg'
# FM's templates placed here: name, guid
STARS = ('data_display-cell-ability-regular', '1c6c8a603915545449e9c1bd5b0fe4b5')
REPUTATION = ('stats-star ratings', '5eeba5af816c3414b9fea75685b55852')
CREST = ('TeamIcon16px', 'd9b908477f5ff52439fe723da17affc4')
RATING = ('data_display-average_rating-default-default', 'dbe831f2ed7f2d1498569acdc084c280')
TRAINING = ('PlayerTrainingRatingCell', '78b3665b091e4254fb8596aa65153335')
# FM's type numbers for a name handed down
TYPES = {'team': 1145176088, 'localteam': 1145176088, 'report': 1315196500, 'player': 1145176065, 'person': 1145176065,
         'human': 1145176065, 'nation': 1145176074, 'starrating': 1398035015}


# ---------------------------------------------------------------- visual-function arguments
def _args(b):
    """[(type, payload)] of FM's argument bytes"""
    out, i = [], 1
    for _ in range(b[0]):
        n = int.from_bytes(b[i:i + 4], 'little'); body = b[i + 4:i + 4 + n]; i += 4 + n
        size = shift = k = 0
        while True:
            c = body[k]; k += 1; size |= (c & 0x7f) << shift; shift += 7
            if not c & 0x80: break
        out.append((body[k:k + size], body[k + size:]))
    if i != len(b): raise Unexpected('arguments')
    return out


def _bytes(args): return bytes([len(args)]) + b''.join(arg(tn, p) for tn, p in args)
def _said(d): return ((d.get('TextBinding') or {}).get('m_direct') or {}).get('Path', {}).get('m_path')
def _asked(t, rid): return bytes(_fn(_data(t, rid)['Binding'])['m_argumentBytes'] or [])
def _path(t, rid): return ((_data(t, rid).get('Binding') or {}).get('m_direct') or {}).get('Path', {}).get('m_path')
def _reads(t, rid): return bytes(_fn(_data(t, rid)['TextBinding'])['m_argumentBytes'] or []) if _kind(t, rid) == 'SIText' and t.sd(t.refs[rid]) else b''
def _fn(d): return d.get('m_visualFunction', d)['m_inputs']['m_variable']


def _swap_arg(b, tn, payload, nth=0):
    """argument bytes b with the nth argument of type tn given another payload"""
    args = _args(b); at = [i for i, (t, _) in enumerate(args) if t == tn]
    if nth >= len(at): raise Unexpected(f'no {tn.decode()}')
    args[at[nth]] = (tn, payload); return _bytes(args)


def _format(fmt, *values):
    """FM's format function: text with places for values, "[%date#1-short]"; a value is a path, or (path, FM's word for its kind)"""
    lot = bytes([len(values)])
    for i, v in enumerate(values):
        path, kind = v if isinstance(v, tuple) else (v, None)
        lot += b'\x01' + vs(path.encode()) + b'\x01' + vs(str(i + 1).encode()) + (b'\x01' + vs(kind.encode()) if kind else b'\x00') + b'\x00'
    return _bytes([(STR_T, b'\x01' + vs(fmt.encode())), (TL_T, lot)])


# ---------------------------------------------------------------- building
HALF, CELL, ROW, LABEL, VALUE = 'olr-ov-half', 'olr-ov-cell', 'olr-ov-row', 'olr-ov-label', 'olr-ov-value'


class Build:
    """puts FM's own elements together in template t. Elements are copied from FM's files as they came, which are never saved."""

    def __init__(self, ctx, t):
        self.t, self.uid = t, UID; gw, gl = ctx.other(GAMEWORLD), ctx.other(GLOBAL)
        def tree(objs, name):
            if name not in objs: raise Unexpected(f'no {name}')
            return Tree(objs[name])
        self.head, self.tip = tree(gl, 'report-player-banner-max'), tree(gl, 'report-player-banner-tooltip')
        self.scout, self.interest = tree(gl, 'PlayerReportHeaderScoutSection'), tree(gl, 'PlayerTransferInterestBlock')
        self.loan, self.risk = tree(gw, 'TransferStatusValueInfoItem'), tree(gw, 'PlayerConditionTooltipBlock')
        self.fit, self.sharp, self.morale = (tree(gw, 'Player%sCell' % n) for n in ('Fitness', 'Sharpness', 'Morale'))
        self.shirts, self.frame = tree(gw, 'PlayerKitSalesItemRow'), tree(gw, 'PlayerReportHeader')
        self.club_ground, self.logo = tree(gw, 'NewsStoryHeaderDynamicBackground'), tree(gw, 'TeamLogo')
        # one of each kind to copy
        self.like_text = (self.head, _only((r for r, d in _texts(self.head) if _said(d) == 'person.Name'), 'name'))
        self.like_words = (self.head, _only(self.head.named('DashedString'), 'fixed text'))
        self.like_map = (self.head, next(r for r in self.head.refs if _kind(self.head, r) == 'BindingRemapper'))
        self.like_switch = (self.head, _only((r for r in self.head.refs if _kind(self.head, r) == 'BindableSwitchElement'), 'switch'))
        self.like_filled = (self.tip, _only((r for r in self.tip.refs if _kind(self.tip, r) == 'BindableSwitchElement'
                                             and b'InternationalCapsAndGoalsString' in _asked(self.tip, r)), 'switch on a text'))
        self.like_count = (self.interest, _only(self.interest.named('InterestedClubcSwitchElement'), 'switch on a number'))

    def _id(self): self.uid += 1; return self.uid

    def box(self, parent, *classes, name='', at=None): return _box(self.t, parent, list(classes), name, self._id(), at)

    def _one(self, like, parent, classes, name=''):
        rid = _bare(self.t, *like, parent, self._id(), list(classes)); _data(self.t, rid)['name'] = name; return rid

    def text(self, parent, path, *classes):
        """FM's text at path"""
        rid = self._one(self.like_text, parent, classes); d = _data(self.t, rid)
        d['TextBinding']['m_direct']['Path']['m_path'] = path; d['DebugDisplay'] = path.split('.')[-1]
        _set(self.t, rid, IgnoreEmbeddedDataStyling=1); return rid

    def words(self, parent, fmt, *classes, values=()):
        """text of our own, with FM's values in it"""
        rid = self._one(self.like_words, parent, classes); d = _data(self.t, rid)
        _fn(d['TextBinding'])['m_argumentBytes'] = list(_format(fmt, *values)); d['DebugDisplay'] = fmt; return rid

    def names(self, parent, *classes, name='', **maps):
        """what is in it finds these names: team='localteam'"""
        rid = self._one(self.like_map, parent, classes, name); d = _data(self.t, rid); like = d['Mappings'][0]; d['Mappings'] = []
        for k, path in maps.items():
            m = copy.deepcopy(like); m['from'] = k; m['to'] = {'m_path': path}; m['type'] = {'id': TYPES.get(k, 0)}; d['Mappings'].append(m)
        return rid

    def _either(self, rid, inner):
        return tuple(self.box(rid, *inner) for _ in range(2))

    def when(self, parent, path, *classes, inner=(HALF,), name=''):
        """FM's switch: (what shows when path is false or missing, what shows when it is there)"""
        rid = self._one(self.like_switch, parent, classes or (HALF,), name)
        b = _data(self.t, rid)['Binding']; b['m_direct']['Path']['m_path'] = path; return self._either(rid, inner)

    def filled(self, parent, path, *classes, inner=(HALF,)):
        """the same, by whether FM's text at path says anything. FM's function asks the opposite, whether it is EMPTY: its first side
        is the text's own (caps and goals in the pop-up), its second the stand-in. 0.10.22 had them the wrong way round: "Not
        known" for every transfer status, no playing time"""
        rid = self._one(self.like_filled, parent, classes or (HALF,)); f = _fn(_data(self.t, rid)['Binding'])
        f['m_argumentBytes'] = list(_swap_arg(bytes(f['m_argumentBytes']), GP_T, b'\x01' + vs(path.encode()))); says, none = self._either(rid, inner); return none, says

    def count(self, parent, path, op, k, *classes, inner=(HALF,)):
        """the same, by a number: path op k (op: 2 equal, 4 more than)"""
        rid = self._one(self.like_count, parent, classes or (HALF,)); f = _fn(_data(self.t, rid)['Binding']); b = bytes(f['m_argumentBytes'])
        for tn, v in ((ENUM_T, struct.pack('<i', op)), (INT_T, struct.pack('<i', k)), (GP_T, b'\x01' + vs(path.encode()))): b = _swap_arg(b, tn, v)
        f['m_argumentBytes'] = list(b); return self._either(rid, inner)

    def place(self, parent, template, *classes):
        """one of FM's templates"""
        like = next(r for r, x in self.t.refs.items() if (x.get('data') or {}).get('m_TemplateAlias') and not self.t.children(r))
        return _instance(self.t, parent, like, *template, self._id(), classes)

    def cell(self, parent, label, value=None, *classes, values=None, second=False):
        """a pair: its label, and its value if that is plain text (FM's path, or with values words of our own). second: it stands
        second in its row, with the short line before it. Returns the pair's box"""
        c = self.box(parent, CELL)
        if second or self.t.children(parent)[0] != c: self.t.add_class(c, 'olr-ov-next')
        self.words(c, label, LABEL)
        if value: (self.words(c, value, VALUE, *classes, values=values) if values is not None else self.text(c, value, VALUE, *classes))
        return c

    def row(self, column):
        r = self.box(column, ROW)
        if self.t.children(column).index(r) % 2: self.t.add_class(r, 'olr-ov-band')
        return r

    def icon(self, parent, src, path, was, new):
        """FM's 16-unit icon for a value, before its words"""
        like = next(r for r in src.refs if _kind(src, r) == 'SIImage'); rid = self._one((src, like), parent, ['game-concepts-size-small', 'margin-right-4'])
        f = _fn(_data(self.t, rid)['Binding']); b = _swap_arg(bytes(f['m_argumentBytes']), GP_T, b'\x01' + vs(path.encode()))
        if was != new: b = _swap_arg(b, STR_T, b'\x01' + vs(new.encode()))
        f['m_argumentBytes'] = list(b); return rid

    def tone(self, rid, path, strength):
        """FM's gradient filled evenly with the club colour at path (its own news headers have a club's colour like this)"""
        src = self.club_ground
        like = _only((r for r in src.refs if _kind(src, r) == 'SIGradient' and b'club.TitlebarBackgroundColour' in bytes(_fn(_data(src, r)['BindGradientFunc'])['m_argumentBytes'])), 'club colour')
        f = _data(self.t, rid)['BindGradientFunc'] = copy.deepcopy(_data(src, like)['BindGradientFunc']); b = bytes(_fn(f)['m_argumentBytes'])
        for tn, v, nth in ((GP_T, b'\x01' + vs(path.encode()), 0), (SINGLE_T, struct.pack('<f', strength), 0), (SINGLE_T, struct.pack('<f', strength), 1)): b = _swap_arg(b, tn, v, nth)
        _fn(f)['m_argumentBytes'] = list(b); return rid

    def field(self, ink, card, team, size):
        """the club's field behind a card's words, as on Home (HomePlan.Fields; the owner 24 Dec 23:05, "Build all four as drawn"): its
        colour, soft, its badge large (size) and faint towards the end, and a line in the full colour at the edge. A free agent has none.
        All values are written into the template: they stand on these few elements only"""
        t = self.t; over = dict(position='absolute', top=0.0, bottom=0.0); all_of = dict(over, left=0.0, right=0.0)
        ink.put(card, background_color=tuple(c / 255 for c in (18, 26, 35)) + (1.0,))
        _, has = self.when(card, 'hasContract', '', inner=()); switch = _parent(t, has); _move(t, switch, card, 0); ink.put(switch, **all_of); ink.put(has, **all_of)
        ground = next(r for r in self.club_ground.refs if _kind(self.club_ground, r) == 'SIGradient'); colour = team + '.teamcontainer.TitlebarBackgroundColour'
        ink.put(self.tone(self._one((self.club_ground, ground), has, []), colour, 0.36), **all_of)
        mark = self._one((self.logo, _only((r for r in self.logo.refs if _kind(self.logo, r) == 'SIImage'), 'badge')), has, [])
        f = _fn(_data(t, mark)['Binding']); b = bytes(f['m_argumentBytes'])
        for k, path in enumerate(('ObjectLookupData', 'KitHome.BackgroundColour', 'KitHome.ForegroundColour', 'KitHome.outlinecolour')): b = _swap_arg(b, GP_T, b'\x01' + vs(f'{team}.{path}'.encode()), k)
        f['m_argumentBytes'] = list(b)
        ink.put(mark, position='absolute', width=size, height=size, right=float(round(4 - 0.38 * size)), top=Share(50), margin_top=-size / 2, opacity=0.16)
        ink.put(self.tone(self._one((self.club_ground, ground), has, []), colour, 1.0), **dict(over, right=0.0, width=4.0))

    def own(self, parent, src, like, path, *classes):
        """a copy of one of FM's texts whose words come through a function of FM's, for another value"""
        rid = self._one((src, like), parent, classes); f = _fn(_data(self.t, rid)['TextBinding'])
        f['m_argumentBytes'] = list(_swap_arg(bytes(f['m_argumentBytes']), GP_T, b'\x01' + vs(path.encode()))); return rid


# ---------------------------------------------------------------- the pairs, the same in both places
SOFT = 'global-text-secondary'
FLAG_ROW, FLAG_W = ('PlayerStatusFlagCell', '7103c94834d45b74eb6d9b818d543368'), {'21:9': 250.0, '16:9': 210.0}      # a badge's row in the verdict, and its width there
FEE = ('person.LastTransferFee', 'cash')
OWN = 'player.CanViewPlayerInjuryRisk'


def _born(b, row):
    b.cell(row, 'Age', '[%number#1] years old', values=['person.Age'])
    b.cell(row, 'Born', '[%date#1-short]', values=['person.DateOfBirth'])


def _caps(b, row):
    b.cell(row, 'Caps / goals', '[%number#1] / [%number#2]', values=['person.PlayerNationalTeamAppearances', 'person.PlayerNationalTeamGoals'])


def _value(b, row): return b.cell(row, 'Value', 'person.TransferValueRange.TransferValueRangeString')


def _goals(b, parent):
    b.cell(parent, 'Season goals', 'person.ClubGoalsThisSeason'); b.cell(parent, 'Season assists', 'person.ClubAssistsThisSeason')


def _contract(b, row, goals=False):
    """goals: what stands there for a player without a contract, where the season's goals have no row of their own"""
    none, has = b.when(row, 'person.FullContract.IsValid')
    if goals: _goals(b, none)
    else: b.cell(none, 'Contract', 'None', SOFT, values=())
    b.cell(has, 'Wage', 'person.FullContract.Wage.DisplayValue'); b.cell(has, 'Expires', 'person.FullContract.EndDateDescription')


def _status(b, row, time=False):
    """transfer and loan status, in the colour FM has for each; of a player on loan, when that ends and (time) the playing time agreed
    for it"""
    row, away = b.when(row, LOAN + '.IsValid'); b.cell(away, 'Loan ends', LOAN + '.EndDateDescription')
    if time:
        none, says = b.filled(away, LOAN + '.AgreedPlayingTime.DisplayValue')
        b.cell(none, 'Playing time', 'Not known', SOFT, values=(), second=True); b.cell(says, 'Playing time', LOAN + '.AgreedPlayingTime.DisplayValue', second=True)
    like = _only((r for r in b.loan.refs if _kind(b.loan, r) == 'SIStyleSetter'), 'status colour')
    for label, kind in (('Transfer', 'TransferStatusDetails'), ('Loan', 'LoanStatusDetails')):
        words = f'person.{kind}.TransferStatusDescription.Text'; second = label == 'Loan'
        none, says = b.filled(row, words); b.cell(none, label, 'Not known', SOFT, values=(), second=second)
        setter = b._one((b.loan, like), b.cell(says, label, second=second), ['flex-shrink-class']); f = _fn(_data(b.t, setter)['BindFunction'])
        f['m_argumentBytes'] = list(_swap_arg(bytes(f['m_argumentBytes']), GP_T, b'\x01' + vs(f'person.{kind}.TransferStatusCategory'.encode())))
        b.text(setter, words, VALUE)


def _club(b, parent, team, *classes):
    """crest and name"""
    n = b.names(parent, 'row-direction-normal', 'align-items-center', 'flex-shrink-class', team=team, binding=team)
    b.place(n, CREST, 'flex-no-shrink-class'); b.text(n, 'team.Name', *(classes or (VALUE,))); return n


PLAYS_FOR, KIT_OF = 'playsfor', 'kitof'
LOAN = 'person.LoanContract'


def _plays_for(t, team, other=None, name=PLAYS_FOR):
    """a name for the club a player is at now. FM hands the header the team it reports on (team), and for a player of one's own who
    is out on loan that is the club that lent them: "Club" and "Parent club" were the same (28 Dec 2026). Its own header takes the
    loan's club for this, by the same function: a choice between two teams, by whether there is a loan. other: who it is without
    one, where that isn't team (the shirt of a national side)"""
    ours, = [x['data'] for x in t.refs.values() if any(v['m_name'] == team for v in (x.get('data') or {}).get('ReferenceVariables') or [])]
    def fills(f): return [v for tn, v in _args(bytes(_fn(f)['m_argumentBytes'])) if tn == GP_T][2:3] == [b'\x01' + vs(team.encode())]
    like = _only((f for f in ours['BindFunction'] if fills(f)), 'choice of a team')
    new = copy.deepcopy(next(v for v in ours['ReferenceVariables'] if v['m_name'] == team)); new.update(m_name=name, m_initToNull=1); ours['ReferenceVariables'].append(new)
    f = copy.deepcopy(like); b = bytes(_fn(f)['m_argumentBytes'])
    for k, path in enumerate((LOAN + '.MainTeam', other or team, name, LOAN + '.IsValid')): b = _swap_arg(b, GP_T, b'\x01' + vs(path.encode()), k)
    # as FM chooses between a loan's contract and the full one (PlayingTimeStatusBlock). The last turns the choice round: FM has it on in the pop-up
    for k, v in enumerate((b'\x01', b'\x00')): b = _swap_arg(b, BOOL_T, v, k)
    _fn(f)['m_argumentBytes'] = list(b); ours['BindFunction'].append(f)
    return name


# ---------------------------------------------------------------- players on loan
# The owner 28 Dec 2026 03:50, of a player of the club out on loan: "Players on loan are really unclear."; 04:04, on the drawing, the
# card in the "Colours of the club they play for". Card and shirt are the loan's club's, a mark in the card says "On loan", and in a
# list the name has an arrow and the other club's badge after it: away to it, or back from it.
MARK, MARK_INK, WAY = (0.859, 0.910, 0.969, 1.0), (0.071, 0.161, 0.290, 1.0), (0.576, 0.733, 0.902, 1.0)


def _on_loan(b, ink, parent, top, *classes):
    """the mark in the card"""
    _, has = b.when(parent, LOAN + '.IsValid', *classes, inner=())
    ink.put(b.words(has, '\u2194 On loan', 'body-sm-strong', 'content-no-wrap'), align_self='flex-start', margin_top=top, padding_left=7.0, padding_right=7.0, padding_top=1.0, padding_bottom=1.0,
            background_color=MARK, color=MARK_INK, **{f'border_{side}_radius': 4.0 for side in ('top_left', 'top_right', 'bottom_left', 'bottom_right')})


def loan_mark(b, ink, parent, who):
    """after a name in a list, of a player on loan (who: the path to the player): where to or where from. FM's own question for the direction
    (PlayerPortraitNameJobCell): is it a loan to the manager's club"""
    out, back = b.when(parent, who + '.IsLoanIn', 'flex-no-shrink-class', 'row-direction-normal', inner=('row-direction-normal', 'align-items-center'))
    for side, arrow, club in ((out, '\u2192', '.LoanContract.MainTeam'), (back, '\u2190', '.FullContract.MainTeam')):
        ink.put(b.words(side, arrow, 'body-md', 'content-no-wrap', 'flex-no-shrink-class'), margin_left=6.0, color=WAY)
        b.place(b.names(side, 'flex-no-shrink-class', team=who + club, binding=who + club), CREST)


def _playing_time(b, parent, second=False):
    """agreed playing time; the parent club of a player on loan; the league when no playing time was agreed"""
    here, away = b.when(parent, 'person.IsAwayFromContractClub')
    for side, label in zip(b.when(away, LOAN + '.IsValid'), ('Parent club', 'On loan from')): _club(b, b.cell(side, label, second=second), 'person.FullContract.MainTeam')      # the first: on trial
    none, says = b.filled(here, 'person.FullContract.AgreedPlayingTime.DisplayValue')
    b.cell(none, 'League', 'teamtodisplay.MainDivision.Name', second=second)
    b.cell(says, 'Playing time', 'person.FullContract.AgreedPlayingTime.DisplayValue', second=second)


def _home_grown(b, row, team, words=True, small=None):
    """FM's own count (HomegrownCurrentRule: 0 done, 1 under way, 2 neither). Its words are asked for first; they
    are in FM's tables but in none of its templates, so they have a plain answer behind them. Its date (HomeGrownDueDateString)
    is not used: only a few players have one, so it was never seen running, and nothing in FM's files says what kind of value it is. In the pop-up the days stand
    without the word: it was cut there"""
    n = b.names(row, HALF, team=team); rule = 'person.HomegrownCurrentRule.'; label = 'Home-grown'
    def is_at(parent, k): return b.count(parent, rule + 'HomegrownCurrentProgressStatus', 2, k)
    rest, done = is_at(n, 0)
    if words:                                                                       # room for FM's words
        plain, says = b.filled(done, 'person.HomeGrownStatusText')
        c = b.cell(says, label, 'person.HomeGrownStatusText', second=True)
        if small:                                                                   # 16:9: "Trained in Country/Re..." beside its label: smaller, and narrower where that isn't enough
            says = b.t.children(c)[-1]; small.put(says, font_size=12.0, text_align='middle-left'); b.t.add_class(says, WHOLE); _set(b.t, says, SquashToFit=1)
    else: plain = done
    b.cell(plain, label, 'Yes', values=(), second=True)
    rest, soon = is_at(rest, 1)
    b.cell(soon, label, '[%number#1] / [%number#2]' + ' days' * words, values=[rule + 'NationEligibilityDaysGone', rule + 'DaysToNationEligibility'], second=True)
    rest, no = is_at(rest, 2)
    b.cell(no, label, 'No', values=(), second=True); b.cell(rest, label, 'Not known', SOFT, values=(), second=True)


def _uneven(b, column):
    """the first of each two pairs in the column takes less, the second more (olr-ov-a, -b)"""
    t = b.t; todo = [column]
    while todo:
        r = todo.pop(); kids = t.children(r); todo += kids
        if len(kids) == 2 and _kind(t, r) != 'BindableSwitchElement' and all({CELL, HALF} & set(_classes(t, k)) for k in kids):
            for k, c in zip(kids, 'ab'): t.add_class(k, 'olr-ov-' + c)


def _agent(b, parent, second=False):
    plain, says = b.when(parent, 'person.Agent')                   # as FM's own personal details ask it
    b.cell(plain, 'Agent', 'Not known', SOFT, values=(), second=second); b.cell(says, 'Agent', 'person.Agent.Name', second=second)


def _last_move(b, row):
    """last club and fee. Never moved: the day the player joined; a free agent: the agent, whom one would talk to"""
    none, club = b.when(row, 'person.LastClub')
    b.cell(none, 'Last club', 'None', SOFT, values=()); b.cell(club, 'Last club', 'person.LastClub.Name')
    none, paid = b.count(row, 'person.LastTransferFee', 4, 0)
    b.cell(paid, 'Last fee', '[%cash#1-roundsmall]', values=[FEE], second=True)
    free, has = b.when(none, 'person.FullContract.IsValid')
    _agent(b, free, True)
    b.cell(has, 'Joined', '[%date#1-short]', values=['person.ClubJoinDate'], second=True)


def _last_club(b, row):
    """the same as one pair, the fee behind the name: the longest club names need the whole row of the pop-up"""
    none, club = b.when(row, 'person.LastClub')
    b.cell(none, 'Last club', 'None', SOFT, values=())
    c = b.box(b.cell(club, 'Last club'), 'row-direction-normal', 'align-items-center', 'flex-shrink-class')
    b.text(c, 'person.LastClub.Name', VALUE)
    _, paid = b.count(c, 'person.LastTransferFee', 4, 0, 'flex-no-shrink-class', inner=())
    b.words(paid, '([%cash#1-roundsmall])', VALUE, SOFT, 'margin-left-4', values=[FEE])


def _ratings(b, row):
    """FM's bubbles, with FM's dash for a rating there isn't. Words in their place need a switch on a number with decimals, and FM has
    none: 0.10.23 made one, and FM closed at every player's profile and pop-up (bindings.py now fails such a build)"""
    others, own = b.when(row, OWN)
    b.cell(others, 'Season appearances', 'person.ClubAppearancesThisSeason')
    c = b.cell(own, 'Training rating'); b.place(b.names(c, team='localteam', binding='person'), TRAINING)
    c = b.cell(row, 'Average rating'); b.place(b.names(c, team='person.PrimaryClubTeam', binding='person.AverageRating'), RATING)


def _stars(b, half, labels=('Current ability', 'Potential ability')):
    for label, which in zip(labels, ('Current', 'Potential')): _star(b, b.cell(half, label), which)


def _star(b, parent, which):
    b.place(b.names(parent, 'flex-no-shrink-class', starrating=f'report.Scouted{which}AbilityInfo.StarRange'), STARS)


def _reported(b, parent, *classes, inner=(HALF,)):
    """FM's three cases: (not scouted, scouted, one of the club's own players, whom the coach reports on)"""
    scout, coach = b.when(parent, 'report.UseCoachReportLayout', *classes, inner=inner)
    not_yet, scouted = b.when(scout, 'report.HasScoutedInfo', *classes, inner=inner)
    return not_yet, scouted, coach


def _report_names(b, parent, *classes, name=''):
    return b.names(parent, *classes, name=name, team='human.team', report='person.PlayerReportForContextTeam', player='person')


# ---------------------------------------------------------------- the profile
@patch(GLOBAL, 'Player profile header: the player, the facts in pairs, the verdict')
def profile(ctx):
    """FM's row of parts and dividers goes. Kept as FM's own: the name with its squad number, the nation (a link), the value with
    its explanation under the mouse, the badges, Actions, and the Scout button of a player who hasn't been scouted."""
    t = _open(ctx, 'report-player-banner-max'); b = Build(ctx, t)
    root = _only((r for r in t.named('report-player-banner-max') if t.children(r)), 'header'); old = t.children(root)
    if len(old) != 3: raise Unexpected(f'{len(old)} parts')
    ink = Inline(ctx, t); t.add_class(root, 'olr-ov-head')
    text = _text_of(t, 'person.Name'); name = _parent(t, text)
    nation = _parent(t, _only(_instances(t, 'nation-cell-medium-bold'), 'nation'))
    value = _parent(t, _parent(t, _text_of(t, 'person.transfervaluerange.TransferValueRangeString')))
    flags = _parent(t, _only(t.named('PlayerStatusFlagsForTeamVisible'), 'badges')); actions = _only(t.named('FrameActions'), 'Actions')
    # the player
    who = b.box(root, 'olr-ov-card', 'olr-ov-who', name='OlrPlayer')
    top = b.box(who, 'row-direction-normal', 'align-items-start', 'flex-no-shrink-class'); _move(t, name, top); _move(t, actions, top)      # The owner 23 Dec 04:45
    ink.put(actions, flex_shrink=0, margin_top=-3.0, margin_bottom=-4.0)      # 31 high: the face keeps its height
    _set(t, text, IgnoreEmbeddedDataStyling=1); _dress(t, text, ['global-text-primary', 'margin-right-global-gap-regular', 'fm-universe-20px', 'content-wrap']); t.refs[text]['data']['m_RuleIndex'] = -1
    t.refs[name]['data']['m_RuleIndex'] = -1; ink.put(name, flex_shrink=1, min_width=129.0, max_width=228.0, min_height=24.0)      # FM's was 24 high, one line; under 129 wide, Actions stands above the face
    t.add_class(_parent(t, _parent(t, _only(_instances(t, 'data_display-player-report-header-squad-number'), 'number'))), 'flex-no-shrink-class')
    body = b.box(who, 'row-direction-normal', 'flex-grow-class', 'flex-shrink-class', 'align-items-end')      # what a second line of name leaves
    about = b.box(body, 'olr-ov-about', 'align-self-stretch')
    ink.put(b.text(about, 'person.PositionCombinedString', 'body-md', 'white'), min_width=124.0, max_width=124.0, margin_top=4.0, **({'font_size': 13.0} if ctx.aspect == '16:9' else {}))      # a line without room goes past the card's edge, whole
    _on_loan(b, ink, about, 3.0, 'flex-no-shrink-class')
    for line in (b.text(about, 'person.Personality', 'body-md', SOFT, WHOLE), b.words(about, '[%height#1]', 'body-md', SOFT, values=[('person.Height', 'height')]),
                 b.text(about, 'person.Footedness.PreferredFootString', 'body-md', SOFT, WHOLE)): _set(t, line, SquashToFit=1); ink.put(line, max_width=124.0, margin_top=1.0, color=(0.863, 0.89, 0.922, 1.0))      # lighter than elsewhere, on the club's colour
    _copy(t, b.frame, _only(b.frame.named('PictureTeamRemapper'), 'picture'), body, b._id()); t.add_class(_only(t.named('PictureTeamRemapper'), 'picture'), 'olr-ov-fit')
    ink.put(_only(_instances(t, 'PersonPicture'), 'picture'), width=99.0, height=126.0)
    _, has = b.when(body, 'hasContract', 'flex-no-shrink-class', 'olr-ov-fit', inner=())
    shirt = b._one((b.shirts, _only((r for r in b.shirts.refs if _kind(b.shirts, r) == 'FMTacticsShirt'), 'shirt')), has, ())
    for k, path in (('OutfieldKitDataBinding', KIT_OF + '.KitHome'), ('GoalkeeperKitDataBinding', KIT_OF + '.KitHomeGK'), ('IsGoalkeeper', 'person.IsGoalkeeper'),
                    ('ShirtNumberBinding', 'person.SquadNumberBlankIfInvalid'), ('ShirtNameBinding', '')):       # the name is in the card already
        _data(t, shirt)[k]['m_path'] = path
    if ctx.aspect == '16:9': ink.put(shirt, width=90.0, height=93.0, margin_left=4.0, margin_bottom=8.0)      # the face stood over the end of "Right-Footed"
    else: ink.put(shirt, width=108.0, height=112.0, margin_left=10.0, margin_bottom=8.0)
    at = _plays_for(t, 'teamtodisplay'); _plays_for(t, 'teamtodisplay', 'localteam', KIT_OF); b.field(ink, who, at, 320.0)
    # the facts
    facts = b.names(root, 'olr-ov-card', 'olr-ov-facts', name='OlrFacts', player='person')
    left, right = (b.box(facts, 'olr-ov-col', *c) for c in ((), ('olr-ov-col-2',)))
    row = b.row(left); _move(t, nation, b.cell(row, 'Nationality')); _dress(t, nation, ['flex-shrink-class']); ink.put(nation, margin_right=-4.0); _caps(b, row)      # FM's cell has 4 at its side
    _born(b, b.row(left)); _contract(b, b.row(left))
    row = b.row(left); _move(t, value, b.cell(row, 'Value')); b.cell(row, 'Interested clubs', 'person.AllInterestedClubsCount')
    button, = t.children(value); icon, words, _ = t.children(button)
    _cut(t, icon); _dress(t, button, ['empty-button', 'row-direction-normal', 'align-items-center']); t.refs[button]['data']['m_RuleIndex'] = -1
    _dress(t, words, [VALUE]); _set(t, words, IgnoreEmbeddedDataStyling=1)
    _status(b, b.row(left), time=True)
    ability = _report_names(b, b.row(left), HALF); not_yet, scouted, coach = _reported(b, ability)
    for label in ('Current ability', 'Potential ability'): b.cell(not_yet, label, 'Not scouted', SOFT, values=())
    _stars(b, scouted); _stars(b, coach)
    row = b.row(right); free, has = b.when(row, 'hasContract')
    b.cell(free, 'Club', 'Free agent', values=()); _club(b, b.cell(has, 'Club'), at); _playing_time(b, has, True)
    row = b.row(right); c = b.cell(row, 'Reputation'); b.place(b.names(c, 'flex-no-shrink-class', starrating='person.PlayerWorldReputationStarRating'), REPUTATION)
    _home_grown(b, row, 'localteam', small=ink if ctx.aspect == '16:9' else None)
    _last_move(b, b.row(right)); _ratings(b, b.row(right))
    others, own = b.when(b.row(right), OWN)
    _goals(b, others)
    fit = _only((r for r, d in _texts(b.fit)), 'sharpness')
    c = b.cell(own, 'Condition'); c = b.box(c, 'row-direction-normal', 'align-items-center')
    b.icon(c, b.fit, 'person.Condition', 'IconLargeStyle', 'IconSmallStyle'); b.text(c, 'person.ConditionString', VALUE)
    c = b.cell(own, 'Sharpness'); c = b.box(c, 'row-direction-normal', 'align-items-center')
    b.icon(c, b.sharp, 'person.Sharpness', 'SmallIconStyle', 'SmallIconStyle'); b.own(c, b.fit, fit, 'person.SharpnessStatusDescription', VALUE)
    others, own = b.when(b.row(right), OWN)
    b.cell(others, 'Media description', 'person.MediaDescription')
    c = b.names(b.cell(own, 'Morale'), 'row-direction-normal', 'align-items-center', team='localteam')
    b.icon(c, b.morale, 'person.Morale', 'AssetStyle', 'Happiness'); b.text(c, 'person.MoraleString', VALUE)
    c = b.cell(own, 'Injury risk')
    _dress(t, _copy(t, b.risk, _only((r for r in b.risk.refs if b'Player.InjuryRiskLevel' in _reads(b.risk, r)), 'injury risk'), c, b._id()), [VALUE])
    _uneven(b, right)
    # the verdict
    says = b.box(root, 'olr-ov-card', 'olr-ov-says', name='OlrVerdict')
    if ctx.aspect == '16:9': ink.put(says, width=240.0)      # the name beside Actions has the difference
    r = _report_names(b, says, name='OlrReport')
    title = _only((x for x in b.scout.refs if b'report.ReportTitle' in _reads(b.scout, x)), 'heading')
    _set(t, b.own(r, b.scout, title, 'report.ReportTitle', 'tile-title-color', 'condensed-xs-regular'), TextCase=1)
    not_yet, scouted, coach = _reported(b, r, 'olr-ov-line', inner=('olr-ov-line',))
    # a sentence of three lines, not a verdict: small, or the badge under it stands on the Scout button (Isak, "Rst", 0.49.0)
    ink.put(b.text(not_yet, 'report.NoScoutedInfoString', 'olr-ov-verdict', SOFT), font_size=12.0, margin_top=2.0)
    for side in (scouted, coach): b.text(side, 'report.ScoutedGradeInfo.GradeString', 'olr-ov-verdict')
    # the badges with what they mean (owner 25 Dec 16:05: "Can the info icons under coach report be expanded - where there is space"): FM
    # showed one, and a sliver of the next that came out under the mouse. A row each, all of them; the plugin's part is FlagRows.cs
    _move(t, flags, says); _dress(t, flags, ['align-self-stretch']); _set(t, flags, name='OlrFlags'); listed = _only(t.named('PlayerStatusFlagsForTeamVisible'), 'badges'); _dress(t, listed, ['align-self-stretch'])
    ink.put(flags, flex_grow=1, flex_shrink=1, flex_basis=0.0, min_height=0.0, margin_top=4.0, margin_bottom=4.0, overflow='hidden')
    for part in t.children(listed): _cut(t, part)
    source = Tree(ctx.other(GAMEWORLD)['PlayerPerformanceDataBlock_12x8']); g = _copy(t, source, _only((r for r in source.refs if _kind(source, r) == 'GridSelector'), 'grid'), listed, b._id(), ['align-self-stretch', 'olr-fc-list'])
    f = _fn(_data(t, g)['VisualFuncBinding']); f['m_argumentBytes'] = list(_swap_arg(bytes(f['m_argumentBytes']), GP_T, b'\x01' + vs(b'Person.PlayerStatusFlagsForTeam')))
    _set(t, g, name='OlrFlagList', ItemTemplate={**_data(t, g)['ItemTemplate'], 'm_AssetGUID': FLAG_ROW[1]}, ItemParamName='statusflag', Columns=1, FixedElementSize=FLAG_W[ctx.aspect or '21:9'], DisableSelection=1, AlternateRows=0)
    ink.put(g, flex_shrink=0, **{f'{k}_{side}': 0.0 for k in ('margin', 'padding') for side in ('top', 'right', 'bottom', 'left')})
    end = b.box(says, 'row-direction-normal', 'align-items-center', 'olr-ov-end')
    _, may = b.when(end, 'person.CanViewCoachScoutReport', 'flex-no-shrink-class', inner=())
    ask, _, _ = _reported(b, _report_names(b, may), 'flex-no-shrink-class', inner=())
    club = _only((r for r in b.scout.refs if _kind(b.scout, r) == 'BindableSwitchElement' and _path(b.scout, r) == 'team.IsClub'), 'Scout button')
    _copy(t, b.scout, club, ask, b._id())
    for part in old: _cut(t, part)
    ink.save(); t.save(); return '3 cards'


@patch(GAMEWORLD, 'Player profile header: a badge with its meaning')
def flag_row(ctx):
    """FM's badge in a cell of its own (in no template of FM's) gets the words FM has for it. They are hidden (.olr-fc) but in the
    header's list (.olr-fc-list). The reason is a list on lines of its own ("Wanted by:", "(Transfer - Rennes)"): the plugin
    writes it in one line, from the text here that isn't to be seen."""
    t = _open(ctx, FLAG_ROW[0]); b = Build(ctx, t)      # it has no inline sheet: classes only
    root = _only((r for r in t.refs if _kind(t, r) == 'BindingExpect'), 'row'); badge, = t.children(root)
    text = _only((r for r in t.refs if _kind(t, r) == 'SIText'), 'badge text'); t.add_class(text, 'body-sm-strong')       # as the badges elsewhere have it
    like = _bare(t, b.head, next(r for r in b.head.refs if _kind(b.head, r) == 'VisualElement'), root, b._id(), [])      # it has no plain box to copy either
    words = b.box(root, 'olr-fc', 'row-direction-normal', 'flex-grow-class', name='OlrFlag')
    title = b.text(words, 'StatusFlag.StatusTitleFull', 'body-md', 'white', 'content-no-wrap', 'flex-no-shrink-class'); _set(t, title, name='OlrFlagTitle')
    unseen = b.box(words, 'olr-neg-figures')       # the reason, and what FM knows besides: for the row or the hint
    for name, path in (('OlrFlagWhy', 'StatusFlag.StatusReason'), ('OlrFlagInjury', 'person.CurrentInjury.InjuryDescription'), ('OlrFlagOut', 'person.CurrentInjury.InjuryDurationShort'),
                       ('OlrFlagSpeaks', 'person.LanguagesSpokenText')): _set(t, b.text(unseen, path, 'content-no-wrap'), name=name, pickingMode=1)
    _cut(t, like); t.save(); return 'title and reason'


@patch(GAMEWORLD, 'Player profile header: its picture stands in the card, not beside it')
def profile_picture(ctx):
    """FM's header has the picture before the banner, for all three of its widths. The widest, whose banner has the picture in it
    now, goes without: FM's own switches for the width (the two around the banners), round the picture as well."""
    t = _open(ctx, 'PlayerReportHeader'); frame = _only(t.named('PersonPictureFrame'), 'picture'); row = _parent(t, frame)
    small, standard = (_only(t.named(n), n) for n in ('UseSmall', 'UseStandard'))
    if t.children(standard)[0] not in _instances(t, 'report-player-banner-max') or t.children(small)[0] != standard: raise Unexpected('widths')
    phone = _only(t.named('PhoneSwitch'), 'phone'); at = t.children(row).index(frame); uid = UID + 900
    ink = Inline(ctx, t); n = 0
    def level(like, parent, place=None):
        nonlocal n; n += 10
        return _bare(t, t, like, parent, uid + n, ['align-self-end'], 'OlrPicture', place)
    a = level(phone, row, at); c = level(small, a); d = level(standard, c)
    _box(t, d, [], 'OlrNoPicture', uid + 1)                                          # the widest
    _move(t, frame, d)
    for parent in (c, a): _twin(t, frame, parent, uid + 100 + parent)
    ink.save(); t.save(); return 'the two narrower widths keep it beside'


# ---------------------------------------------------------------- the pop-up
@patch(GLOBAL, 'Player pop-up: the player, the facts in pairs, the ability in words')
def tooltip(ctx):
    """The same pairs across the whole card. Opened from Outlier's icon the card isn't handed the manager (popup.roles_in_reach), so
    the banner takes manager and team from the game. For a player other than one's own the last row is the scout's: the verdict
    with the stars, or FM's words for why there is none."""
    t = _open(ctx, 'report-player-banner-tooltip'); b = Build(ctx, t)
    top = _only((r for r in t.refs if _kind(t, r) == 'BindingRemapper' and _kind(t, _parent(t, r)) == 'BindingExpect'), 'names')
    tint, = t.children(top)
    if _kind(t, tint) != 'SIGradient': raise Unexpected('no tint')
    maps = _data(t, top)['Mappings']; like = next(m for m in maps if m['from'] == 'localteam')
    for k, path in (('human', 'game.GameCurrentManager'), ('player', 'person')):
        m = copy.deepcopy(like); m['from'] = k; m['to'] = {'m_path': path}; m['type'] = {'id': TYPES[k]}; maps.append(m)
    ink = Inline(ctx, t)
    veil = t.with_class('olr-hdr-tone'); row = _only((k for k in t.children(tint) if k not in veil), 'banner row')
    picture, words = t.children(row); parts = [k for k in t.children(words) if _kind(t, k) == 'VisualElement']
    face = _only(_instances(t, 'PersonPicture'), 'picture')
    number = _parent(t, _parent(t, _only(_instances(t, 'data_display-player-report-header-squad-number'), 'squad number')))
    nation = _only((r for r in t.refs if _kind(t, r) == 'ComponentElement' and 'default-cell-start' in _classes(t, r)), 'nation')
    # what FM's team finder (words) covers now: the player's card and the facts
    _move(t, words, top); _move(t, tint, words)
    _dress(t, words, ['row-direction-normal', 'flex-grow-class', 'align-self-stretch'])
    _cut(t, _only(veil, 'veil'))
    # FM's tint gives way to a plain card with the club's field in it
    card = b.box(words, 'olr-ov-card', 'flex-no-shrink-class', name='OlrPlayer'); ink.put(card, width=300.0); _move(t, row, card); _cut(t, tint)
    _dress(t, row, ['row-direction-normal', 'flex-grow-class', 'align-items-end']); t.refs[row]['data']['m_RuleIndex'] = -1
    ink.put(face, width=99.0, height=126.0, margin_left=6.0, flex_shrink=0)
    about = b.box(row, 'align-self-stretch', 'justify-content-center'); ink.put(about, width=184.0, margin_left=4.0)
    name = b.text(about, 'person.Name', 'fm-universe-regular-18px', 'white', 'content-wrap'); ink.put(name, width=184.0)
    line = b.box(about, 'row-direction-normal', 'align-items-center'); ink.put(line, margin_top=3.0)
    _move(t, number, line); b.text(line, 'person.PositionCombinedString', 'body-sm', 'white')
    free, has = b.when(about, 'hasContract', 'align-self-stretch', inner=())
    b.words(free, 'Free agent', 'body-md', SOFT)
    at = _plays_for(t, 'TeamToDisplay'); club = _club(b, has, at, 'body-sm'); ink.put(club, margin_top=4.0); ink.put(t.children(club)[1], width=158.0)
    _on_loan(b, ink, about, 5.0, 'flex-no-shrink-class'); b.field(ink, card, at, 278.0)
    # the facts
    facts = b.box(words, 'olr-ov-card', 'flex-grow-class', name='OlrFacts'); ink.put(facts, margin_right=0.0, padding_top=4.0, padding_bottom=4.0)
    cols = b.box(facts, 'row-direction-normal'); ink.put(cols, flex_grow=4, flex_basis=0.0)
    left, right = (b.box(cols, 'olr-ov-col', *c) for c in ((), ('olr-ov-col-2',)))
    row = b.row(left); _move(t, nation, b.cell(row, 'Nationality')); _dress(t, nation, []); _dress(t, _only((r for r, d in _texts(t) if _said(d) == 'Nation.ThreeLetterName'), 'nation code'), [VALUE]); t.refs[nation]['data']['m_RuleIndex'] = -1
    _home_grown(b, row, 'localteam', False)
    _born(b, b.row(left)); _contract(b, b.row(left), goals=True); row = b.row(left); _value(b, row); _caps(b, row)
    free, has = b.when(b.row(right), 'hasContract'); _agent(b, free); _playing_time(b, has)
    _last_club(b, b.row(right)); _status(b, b.row(right)); _ratings(b, b.row(right)); _uneven(b, left); _uneven(b, right)
    # the last row, in the same two columns
    last = b.box(facts, ROW, 'olr-ov-last')
    def one(parent, *second): return b.box(parent, 'olr-ov-col', ROW, *second)
    r = _report_names(b, last, HALF); none, some = b.when(r, 'report'); short = ('Ability', 'Potential')
    b.cell(one(none), 'Report', 'No report on this player', SOFT, values=())
    not_yet, scouted, coach = _reported(b, some)
    b.cell(one(not_yet), 'Scout report', 'report.NoScoutedInfoString', SOFT)
    b.text(b.box(one(scouted), CELL), 'report.ScoutedGradeInfo.GradeString', VALUE); _stars(b, one(scouted, 'olr-ov-col-2'), short)
    for label, which, second in zip(short, ('Current', 'Potential'), ((), ('olr-ov-col-2',))):
        c = b.box(one(coach, *second), CELL)
        ink.put(b.words(c, label, LABEL), width=60.0); _star(b, c, which)                            # the stars at the same place in both
        b.text(c, f'report.Scouted{which}AbilityInfo.ShortString', VALUE, 'flex-grow-class', 'margin-left-4')
    for part in parts: _cut(t, part)
    ink.save(); t.save(); return 'the player and %d rows' % (len(t.with_class(ROW)))
