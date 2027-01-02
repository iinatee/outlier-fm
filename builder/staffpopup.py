"""The staff pop-up: FM's hover card of anyone who isn't a player, opened from the small icon beside the name. The owner 28 Dec 2026
04:22, with a picture of it: "Can I have better staff hovers throughout."; 04:26 he chose "Build it as drawn" for the drawing (one card for
all staff, every attribute at once, no choice of a job to make on a card that goes away with the mouse). 1 Jan 2027, on 0.55, he asked for the
choice after all: "You should be able to change the staff role the attributes are highlighted for". FM's card stays while the mouse is on it, so
its list of jobs can be pressed. 2 Jan, on 0.59.1, of the heading over that list and its four boxed tabs: "Can these headers also be cleaner."

One template of FM's, NonPlayerReportPreviewTooltip, is behind the icon in every list, page and message, so all of them change with it. Its
grid with one tile (attributes of one kind at a time, by the job chosen at its left, whose names were cut) gives way to a card of ours,
made of FM's own elements with FM's own data:
 * the banner: face, name with its badges, job, nation and age | club | wage and contract, on the club's colour as FM has it;
 * all attributes: coaching | mental, analysis and medical | knowledge, tendencies | the facts. The ones that count for the job the person
   has are lit, by FM's own rule, or for the job pressed in the list;
 * the jobs of a kind, in full, best first, with a tab for each of the four kinds, and the career;
 * directors have no attributes (FM gives every one as 0): facts and career only.
Nothing is left blank: what FM doesn't know has a stand-in or isn't there.

The template with the attributes is used by this card alone and now holds only the four kinds and their tables of jobs, for the names
it sets (which kind of jobs suits the person). A row of the career is written over a row of FM's that nothing uses (taken.py). Sizes are written into the templates and
colours are classes that were there, so the sheets grow by nothing. The card on Staff > Responsibilities is the plugin's (StaffCard.cs) and
stays. Imported after overview.py and before hands.py."""
import copy
import struct

from engine import GAMEWORLD, GP_T, INT_T, TABLE_VIEWS, Tree, int_class_args, patch, vs

import overview
import staffflags
from negotiation import _box, _copy, _kind, _parent
from overview import CREST, SOFT, _fn, _path, _swap_arg
from pitch import Inline
from popup import WHOLE, Unexpected, _cut, _data, _dress, _heading, _instances, _only, _open, _set
from rework import _move

UID = 1802500001
CARD = 'NonPlayerReportPreviewTooltip'
JOBS, HISTORY = ('NonPlayerAttributesBlock_Tooltip', 'cabc30ebfc7cf7649acc3b0c6b28e3f1'), ('PersonNameRow', '3d62e852f8eda98499366f705414f03e')
ATTRIBUTE, TENDENCY = ('NonPlayerAttributeCell', 'eb24dd6a3f8a1b741b5e2a6be5a3614a'), ('NonPlayerTendencyCell', '6d94174c80801ee4da3ea83d469ca95c')      # FM's rows
JOBS_VIEW = 'NonPlayerReportJobTooltipTableViewSettings'
SPELL = 1332036217      # FM's type number for an entry of Person.StaffHistory
# The job pressed in the list. FM kept it inside the template with the table; here it is a name of the whole card, for the attributes are beside
# it. Nothing at first and again each time the card comes: the attributes then go by the job the person has. FM's own first choice would be the
# job that suits them best, which isn't theirs
PICKED, ROLE = 'selectedstaff', 1970170164
HIS = 'person.ContextJob.JobType'

# the card's measures, in FM's units
PAD, GAP, LEFT, SIDE, BANNER = 14.0, 12.0, 906.0, 284.0, 118.0
ROW, HEAD, SPELL_ROW = 28.0, 26.0, 44.0
TITLE, TAB, UNDER = HEAD - 6.0, 26.0, 6.0   # the heading over the jobs, the tabs for their kinds with the line under them, and what is kept under that
WORD, BESIDE = 11.0, 6.0                    # a tab's letters; how far it goes on beside its word, to be pressed there too
COLUMNS = (250.0, 220.0, 244.0, 190.0)      # they fill the panel but for its edges; the longest names ("Working With Youngsters") are whole on the owner's PC,
                                            # where FM's letters are 1.16 times as wide as in its font (tools/fm-textwidth)
MAIN = 10.0 + HEAD + 11 * ROW + 10.0        # eleven coaching attributes
JOB_ROWS, SPELLS = 7, 4
INFO = 88.0                                 # the facts in one row (directors)

COACHING, MENTAL, KNOWLEDGE = 'Person.AttributesCoaching', 'Person.AttributesCoachingMental', 'Person.AttributesCoachingKnowledge'
SCOUTING, MEDICAL = 'Person.AttributesScouting', 'Person.AttributesMedical'
ROWS = {COACHING: 11, MENTAL: 5, KNOWLEDGE: 5, SCOUTING: 1, MEDICAL: 2}      # how many FM has of each


class Staff(overview.Build):
    """overview.Build with what this card needs besides"""

    def __init__(self, ctx, t, uid):
        super().__init__(ctx, t); self.ctx = ctx; self.uid, self.ink = uid, Inline(ctx, t); gw = ctx.other(GAMEWORLD)
        def tree(name):
            if name not in gw: raise Unexpected(f'no {name}')
            return Tree(gw[name])
        self.tile, self.info, self.past, self.holder = tree('NonPlayerAttributesBlock'), tree('NonPlayerReportTile_4x4'), tree('NonPlayerReportOverviewHistoryTile_4x4'), tree('PortalMessagesTile-Small')

    def put(self, rid, **values): return self.ink.put(rid, **values)
    def save(self): self.ink.save(); self.t.save()

    def card(self, parent, name, **values):
        return self.put(self.box(parent, 'olr-ov-card', name=name), margin_right=0.0, flex_shrink=0, **values)

    def heading(self, parent, words, then=None, line=True):
        """a title with a line under it. then: FM's text at a path, after the words"""
        r = top = self.words(parent, words); _heading(self.t, r)
        if then:
            top = self.box(parent, 'row-direction-normal'); _move(self.t, r, top); self.put(r, margin_right=3.0, flex_shrink=0)
            _heading(self.t, name := self.text(top, then)); self.put(name, white_space='nowrap', flex_shrink=1)
        self.put(top, height=HEAD - 6.0, flex_shrink=0)
        if line: self.put(self.box(parent, 'olr-ov-last'), height=1.0, margin_bottom=5.0, flex_shrink=0)
        return top

    def list_of(self, parent, path, template, param, rows, size):
        """FM's list at path, its height fixed: a list has none of its own"""
        src = self.tile; like = next(r for r in src.refs if _kind(src, r) == 'StreamedObjectList' and _path(src, r) == 'Person.TendenciesTendsTo')
        rid = self._one((src, like), parent, []); d = _data(self.t, rid); d['Binding']['m_direct']['Path']['m_path'] = path
        _set(self.t, rid, RowTemplate={**d['RowTemplate'], 'm_AssetGUID': template}, RowParamName=param, AlternateRows=int(size == ROW), DynamicElements=0, FixedElementSize=size)
        self.t.refs[rid]['data']['m_RuleIndex'] = -1
        return self.put(rid, height=rows * size, flex_shrink=0)

    def attributes(self, parent, *paths):
        """lit by the job pressed in the list, else by the one the person has. `jobtype` is the name FM's rule for the lit ones asks for, and a
        name of FM's stands for one thing only, so there are two of each list, of which FM makes the one that shows"""
        for side, job in zip(self.when(parent, PICKED, 'flex-no-shrink-class', inner=()), (HIS, PICKED + '.JobType')):
            names = self.names(side, jobtype=job)
            for p in paths: self.list_of(names, p, ATTRIBUTE[1], 'attributebind', ROWS[p], ROW)

    def holds(self, parent, name, type_, *classes):
        """what is in it shares a name for something of FM's, which is nothing until it is given"""
        src = self.holder; like = _only((r for r in src.refs if _kind(src, r) == 'BindingVariables' and [v['m_initToNull'] for v in _data(src, r).get('ReferenceVariables') or []] == [1]), 'name')
        rid = self._one((src, like), parent, classes); v, = _data(self.t, rid)['ReferenceVariables']; v.update(m_name=name, m_type={'id': type_})
        self.t.refs[rid]['data']['m_RuleIndex'] = -1; return rid

    def there(self, parent, path, no=False):
        """FM's own test whether a list has entries (its career tile shows by it)"""
        src = self.past; like, other = (_only(src.named(n), n) for n in ('HasData', 'NoData'))
        rid = self._one((src, other if no else like), parent, []); f = _fn(_data(self.t, rid)['Binding'])
        f['m_argumentBytes'] = list(_swap_arg(bytes(f['m_argumentBytes']), GP_T, b'\x01' + vs(path.encode())))
        _set(self.t, rid, StyleClassToApplyOnVisible=''); self.t.refs[rid]['data']['m_RuleIndex'] = -1; return rid

    def fact(self, parent, label, path=None, none='Not known'):
        """a label with its value under it. none: what stands there when FM has nothing to say, None: then there is no fact"""
        def pair(p):
            c = self.box(p); self.put(c, height=43.0, flex_shrink=0)
            self.put(self.words(c, label, 'body-sm', SOFT), height=17.0); return c
        value = lambda r: self.put(r, height=20.0, white_space='nowrap')
        if path is None: return pair(parent)
        missing, says = self.filled(parent, path, 'flex-no-shrink-class', inner=())
        value(self.text(pair(says), path, 'body-md', 'white', 'content-ellipsis'))
        if none is not None: value(self.words(pair(missing), none, 'body-md', SOFT))

    def reputation(self, parent):
        src = self.info; c = self.fact(parent, 'Reputation')
        r = self._one((src, _only(src.named('RepString'), 'reputation')), c, ['body-md', 'white']); self.t.refs[r]['data']['m_RuleIndex'] = -1
        self.put(r, height=20.0, white_space='nowrap')


# ---------------------------------------------------------------- the card
def _banner(b, left, tint, face, setter):
    t = b.t; card = b.card(left, 'OlrStaffBanner', height=BANNER); _move(t, tint, card)
    _dress(t, tint, []); b.put(tint, position='absolute', left=0.0, right=0.0, top=0.0, bottom=0.0)
    row = b.box(card, 'row-direction-normal', 'flex-grow-class', 'align-items-center')
    _move(t, face, row); b.put(face, width=92.0, height=117.0, margin_left=10.0, flex_shrink=0, align_self='flex-end')
    _cut(t, _only(_instances(t, 'report-non-player-banner-tooltip'), "FM's banner")); _move(t, setter, row); _dress(t, setter, ['row-direction-normal', 'flex-grow-class', 'align-items-center'])
    who = b.box(setter); b.put(who, flex_grow=1, flex_shrink=1, flex_basis=0.0, padding_left=14.0)
    line = b.box(who, 'row-direction-normal', 'align-items-center')
    b.put(b.text(line, 'person.Name', 'fm-universe-20px', 'white'), white_space='nowrap', flex_shrink=0)
    b.put(staffflags.row(b.ctx, t, b.ink, line, staffflags.PATHS[staffflags.ONE], b._id()), margin_left=10.0)
    none, has = b.when(who, 'contract.IsValid', 'flex-no-shrink-class', inner=())
    for side, path in ((none, 'person.PreferredJob.JobString'), (has, 'person.ContextJob.JobString')): b.put(b.text(side, path, 'body-md', 'white'), white_space='nowrap', margin_top=3.0)
    line = b.box(who, 'row-direction-normal', 'align-items-center'); b.put(line, margin_top=3.0)
    b.put(b.text(line, 'person.Nation.ThreeLetterName', 'body-md', SOFT), margin_right=10.0)
    b.words(line, '[%number#1] years old ([%date#2-short])', 'body-md', SOFT, values=['person.Age', 'person.DateOfBirth'])
    def part(parent, *classes):
        return b.put(b.box(parent, 'olr-ov-col-2', *classes), height=66.0, padding_left=18.0, padding_right=18.0, justify_content='center', flex_shrink=0)
    none, has = b.when(setter, 'contract.IsValid', 'flex-no-shrink-class', inner=('row-direction-normal',))
    b.words(part(none), 'No club', 'body-md', SOFT)
    c = part(has)
    def club(path, *tone):
        n = b.names(c, 'row-direction-normal', 'align-items-center', team=path, binding=path)
        b.place(n, CREST, 'flex-no-shrink-class'); b.put(b.text(n, 'team.Name', 'body-md', 'content-ellipsis', *tone), max_width=190.0, white_space='nowrap', overflow='hidden'); return n
    club('contract.MainTeam', 'white')
    # someone with a national team as well as a club: FM's banner had both
    _, two = b.when(c, 'hasDualContract', 'flex-no-shrink-class', inner=()); n = club('person.NationalTeamContract.MainTeam', SOFT); _move(t, n, two); b.put(n, margin_top=4.0)
    c = part(has); b.put(b.text(c, 'contract.Wage.DisplayValue', 'body-md', 'white'), white_space='nowrap')
    _, ends = b.filled(c, 'contract.EndDateDescription', 'flex-no-shrink-class', inner=('row-direction-normal',)); b.put(_parent(t, ends), margin_top=4.0)
    b.put(b.words(ends, 'Until', 'body-md', SOFT), margin_right=4.0); b.put(b.text(ends, 'contract.EndDateDescription', 'body-md', SOFT), white_space='nowrap')


def _attributes(b, side):
    """everything FM knows, in four columns"""
    t = b.t; card = b.card(side, 'OlrStaffAttributes', height=MAIN)
    row = b.box(card, 'row-direction-normal'); cols = []
    for k, w in enumerate(COLUMNS):
        cols.append(b.put(b.box(row, *(['olr-ov-col-2'] if k else [])), width=w, height=MAIN - 20.0, margin_top=9.0, padding_left=10.0, padding_right=10.0, flex_shrink=0))
    b.heading(cols[0], 'Coaching'); b.attributes(cols[0], COACHING)
    b.heading(cols[1], 'Mental'); b.attributes(cols[1], MENTAL)
    b.put(b.heading(cols[1], 'Analysis and medical'), margin_top=GAP); b.attributes(cols[1], SCOUTING, MEDICAL)
    b.heading(cols[2], 'Knowledge'); b.attributes(cols[2], KNOWLEDGE)
    b.put(b.heading(cols[2], 'Tendencies'), margin_top=GAP); some = b.there(cols[2], 'Person.TendenciesTendsTo')
    b.list_of(some, 'Person.TendenciesTendsTo', TENDENCY[1], 'tendency', 5, 24.0)
    b.put(b.words(b.there(cols[2], 'Person.TendenciesTendsTo', True), 'None known', 'body-md', SOFT), margin_left=8.0, height=24.0)
    b.heading(cols[3], 'Info'); b.reputation(cols[3])
    b.fact(cols[3], 'Qualification', 'Person.CoachingBadges.CoachingQualificationBadgeString', 'None')
    b.fact(cols[3], 'Personality', 'Person.Personality'); b.fact(cols[3], 'Media handling', 'Person.MediaHandling')
    b.fact(cols[3], 'Formation', 'Person.PreferredFormationString', None); b.fact(cols[3], 'Style', 'Person.MostLikelyTacticalStyle', None)


def _facts(b, side):
    """a director: the facts in one row"""
    card = b.card(side, 'OlrStaffFacts', height=INFO, padding_left=10.0, padding_right=10.0, padding_top=9.0); b.heading(card, 'Info')
    row = b.box(card, 'row-direction-normal')
    for make in (b.reputation, lambda c: b.fact(c, 'Personality', 'Person.Personality'), lambda c: b.fact(c, 'Media handling', 'Person.MediaHandling')):
        make(b.put(b.box(row), width=288.0, flex_shrink=0))


def _no_attributes(b, parent):
    """(someone with attributes, a director). FM has no word for it that a page can ask, but gives a director every attribute as 0, and
    1 is the least anyone else has. While FM hasn't answered, the first side stands"""
    return b.count(parent, 'person.DeterminationAttribute.PropertyValue', 2, 0, 'flex-no-shrink-class', inner=())


@patch(GAMEWORLD, 'Staff pop-up: one card with everything FM knows, for every hover icon beside a member of staff')
def card(ctx):
    t = _open(ctx, CARD); b = Staff(ctx, t, UID)
    grid = _only((r for r in t.refs if _kind(t, r) == 'ScalableBindableGridLayoutElement'), 'grid'); root = _parent(t, grid)
    tint = _only((r for r in t.children(root) if _kind(t, r) == 'SIGradient'), 'tint'); old, = t.children(tint)
    face, setter = _only(_instances(t, 'PersonPicture'), 'picture'), _only(t.named('ContractSetter'), 'contract')
    if _kind(t, _parent(t, root)) != 'BindingRemapper' or {_parent(t, face), _parent(t, setter)} != {old}: raise Unexpected('another card')
    _dress(t, root, ['row-direction-normal', 'align-items-stretch']); b.put(root, padding_left=PAD, padding_right=PAD, padding_top=PAD, padding_bottom=PAD)
    both = b.holds(root, PICKED, ROLE, 'row-direction-normal', 'align-items-stretch')
    left, side = b.box(both, name='OlrStaff'), b.box(both, name='OlrStaffSide')
    b.put(left, width=LEFT, flex_shrink=0); b.put(side, width=SIDE, margin_left=GAP, flex_shrink=0)
    _banner(b, left, tint, face, setter)
    some, none = _no_attributes(b, left); b.put(_parent(t, some), margin_top=GAP); _attributes(b, some); _facts(b, none)
    some, _ = _no_attributes(b, side)
    c = b.card(some, 'OlrStaffJobs', height=8.0 + TITLE + TAB + UNDER + JOB_ROWS * ROW + 6.0, margin_bottom=GAP, padding_top=8.0)
    own, picked = b.when(c, PICKED, 'flex-no-shrink-class', inner=())
    # heading and tabs are one: the line is under the tabs
    b.put(b.heading(own, 'Preferred jobs', line=False), margin_left=12.0); b.put(b.heading(picked, 'Role:', PICKED + '.JobString', line=False), margin_left=12.0)
    b.place(b.names(c, person='person'), JOBS)
    c = b.card(side, 'OlrStaffCareer', padding_top=8.0); b.put(c, flex_grow=1, flex_shrink=1, flex_basis=0.0, padding_left=12.0, padding_right=12.0)
    b.heading(c, 'Career'); some = b.there(c, 'Person.StaffHistory'); src = b.past
    rows = b.list_of(some, 'Person.StaffHistory', HISTORY[1], 'row', SPELLS, SPELL_ROW)
    # the first four: FM's own function for a list cut to a length, with which its career tile takes eight
    f = _data(t, rows)['Binding'] = copy.deepcopy(_data(src, _only((r for r in src.refs if _kind(src, r) == 'StreamedTable'), 'career'))['Binding'])
    _fn(f)['m_argumentBytes'] = list(_swap_arg(bytes(_fn(f)['m_argumentBytes']), INT_T, struct.pack('<i', SPELLS)))
    b.words(b.there(c, 'Person.StaffHistory', True), 'None known', 'body-md', SOFT)
    _cut(t, old); _cut(t, grid); b.save(); return 'banner, attributes, jobs and career'


# ---------------------------------------------------------------- the four kinds of jobs as tabs
KINDS = 'managerial', 'coaching', 'scouting', 'medical'
OPEN, SHUT, SAYS = 'navigation-secondary-text-portal-default-active-true', 'navigation-secondary-text-portal-default-active-false', 'secondary-navigation-tab-text'
BY_NUMBER = '140747f179a528b4b9e2447e9eb7122f'      # FM's function for one of two classes by a number
NO_BOX = dict(background_color=(0.0, 0.0, 0.0, 0.0), margin_left=0.0, margin_right=0.0, margin_top=0.0, margin_bottom=0.0, padding_top=0.0, padding_bottom=2.0,
              **{f'border_{e}_width': 0.0 for e in ('top', 'right', 'bottom', 'left')})


def _tab(t, ink, one, k, uid, high, beside, size=None):
    """one of FM's four boxed buttons for a kind of job (the k-th, from 1) as a plain word, like the tabs of a page: FM's own classes for those say how
    bright the word is, open, shut and under the mouse, and the open one has a line under it, in an element FM's button shows while it is the
    open one. What a press does is FM's. FM lit a button by a comparison that says no until the first press (the page of 28 Dec: jobs of a coach, none of
    the four lit); here the number is compared as its tables of jobs compare it. Nothing is added to the sheets"""
    f = _data(t, one)['BindFunction']; f['m_target']['m_guid'] = BY_NUMBER; _fn(f)['m_argumentBytes'] = list(int_class_args('selectedtab', 2, k, OPEN, SHUT)); ink.put(one, flex_grow=0, flex_shrink=0)
    press, = t.children(one); kids = t.children(press)
    if _kind(t, press) != 'SIButton' or [_kind(t, r) for r in kids] != ['SIVisible', 'SIText']: raise Unexpected('another button')
    lit, words = kids; _dress(t, press, [])
    ink.put(press, height=high, padding_left=beside, padding_right=beside, flex_direction='row', align_items='center', justify_content='center', **NO_BOX)
    t.refs[lit]['data']['m_RuleIndex'] = -1; ink.put(lit, position='absolute', left=beside, right=beside, bottom=0.0, height=2.0)
    ink.put(_box(t, lit, ['border-bottom-color-violet'], '', uid), height=2.0, border_bottom_width=2.0)      # the accent colour (sweep.uss)
    t.add_class(words, SAYS); ink.put(words, white_space='nowrap', flex_shrink=0, **({'font_size': size} if size else {}))


@patch(GAMEWORLD, "Staff page: the kinds of jobs are plain tabs, as on the pop-up")
def page(ctx):
    """FM's page of a member of staff has the same four over the attributes, in boxes of which the open one wasn't to be told from the others"""
    t = _open(ctx, 'NonPlayerAttributesBlock'); ink = Inline(ctx, t); row = _only(t.named('buttons-segmented-button-row-regular-default'), 'tabs')
    if [_data(t, r)['name'] for r in t.children(row)] != ['button-' + k for k in KINDS]: raise Unexpected('other tabs')
    _dress(t, row, ['row-direction-normal']); ink.put(row, height=32.0, margin_bottom=4.0)
    for k, one in enumerate(t.children(row), 1): _tab(t, ink, one, k, UID + 400 + k, 32.0, 8.0)
    ink.save(); t.save(); return 'four words'


@patch(GAMEWORLD, 'Staff pop-up: the jobs of each kind, to be pressed')
def jobs(ctx):
    """FM's four tables of jobs, of which it first shows the kind that suits the person best, with the four buttons FM's page of the person has
    for the kinds, as tabs. A job is pressed on its whole row, as in FM's other lists, in place of a column with a mark to press. What was pressed is
    the card's to know (holds), so this template no longer has a name of its own for it"""
    t = _open(ctx, JOBS[0]); ink = Inline(ctx, t); main, tables = _only(t.named('main-block'), 'block'), _only(t.named('staff-role'), 'jobs')
    root = _parent(t, main); src = Tree(ctx.other(GAMEWORLD)['NonPlayerAttributesBlock']); uid = UID + 300
    row, _ = t.add_ve(root, ['row-direction-normal'], 'OlrStaffKinds', uid); t.refs[root]['data']['m_Children'].append({'rid': row})
    ink.put(row, height=TAB, margin_left=12.0 - BESIDE, margin_right=12.0 - BESIDE, margin_bottom=UNDER, justify_content='space-between')
    ink.put(_box(t, row, ['olr-ov-last'], '', uid + 10), position='absolute', left=BESIDE, right=BESIDE, bottom=0.0, height=1.0)
    for k, kind in enumerate(KINDS, 1): _tab(t, ink, _copy(t, src, _only(src.named('button-' + kind), kind), row, uid + 20 * k), k, uid + 20 * k + 15, TAB, BESIDE, WORD)
    _move(t, tables, root); _cut(t, main); _dress(t, tables, [])
    parts = {r['type']['class'].split('/')[0]: r['data'] for r in t.R if r['type']['class'].startswith(('BindingSetterComponent/', 'BindingRemapperComponent/'))}
    sets, maps = parts['BindingSetterComponent'], parts['BindingRemapperComponent']
    if [v['m_name'] for v in sets['ReferenceVariables']] != [PICKED] or [m['from'] for m in maps['Mappings']] != ['jobtype']: raise Unexpected('other names')
    keep = [f for f in sets['BindFunction'] if PICKED.encode() not in bytes(_fn(f)['m_argumentBytes'])]
    if len(keep) != 1 or len(sets['BindFunction']) != 2: raise Unexpected('another start')
    sets['ReferenceVariables'], sets['BindFunction'], maps['Mappings'] = [], keep, []
    found = [r for r in t.refs if _kind(t, r) == 'StreamedTable']
    if len(found) != 4: raise Unexpected(f'{len(found)} tables')
    for r in found:
        if (_data(t, r)['SelectionMode'], _data(t, r)['SelectedItemsBinding']['m_path']) != (2, PICKED): raise Unexpected('another choice')
        _dress(t, r, ['streamed-table__header-hide']); _set(t, r, SelectionCellID='')
        ink.put(r, height=JOB_ROWS * ROW + 1.0, width=SIDE - 2.0)
    ink.save(); t.save(); return '4 kinds'


@patch(TABLE_VIEWS, 'Staff pop-up: room for the names of the jobs')
def jobs_view(ctx):
    """130 wide, "Head of Youth..." and "Performance ..." had an end each"""
    if JOBS_VIEW not in ctx.objs: raise Unexpected(f'no {JOBS_VIEW}')
    o = ctx.objs[JOBS_VIEW]; tt = o.read_typetree(); c, = tt['m_tableView']['m_tableConfig']
    if c['m_columnID'] != 'role': raise Unexpected('another column')
    c['m_columnMetadata'].update(m_widthOverride=SIDE - 4.0, m_minWidthOverride=SIDE - 4.0); o.save_typetree(tt); return f'{SIDE - 4:.0f} wide'


@patch(GAMEWORLD, 'Staff pop-up: a row of the career')
def spell(ctx):
    """the club, under it the job and the years: beside the years the longer clubs had no room. Written over a row of FM's that nothing uses"""
    t = _open(ctx, HISTORY[0]); b = Staff(ctx, t, UID + 500); root = _only((r for r in t.refs if _kind(t, r) == 'BindingRoot'), 'row'); old = t.children(root)
    p, = _data(t, root)['Parameters']; p['type'] = {'id': SPELL}
    for q in t.refs[root]['data']['m_Properties']:
        if q['name'] == 'params': q['value'] = 'row:staffhistory:False'
    one = b.box(root); b.put(one, height=SPELL_ROW)
    b.put(b.text(one, 'row.Team.Name', 'body-md', 'white', 'content-ellipsis'), height=21.0)
    line = b.box(one, 'row-direction-normal', 'align-items-center')
    job = b.text(line, 'row.ContextJob.JobString', 'body-sm', SOFT, WHOLE); _set(t, job, SquashToFit=1); b.put(job, flex_grow=1, flex_shrink=1, flex_basis=0.0, height=18.0, white_space='nowrap')
    b.put(b.text(line, 'row.DateYearsRange', 'body-sm', SOFT), flex_shrink=0, margin_left=8.0, white_space='nowrap')
    for r in old: _cut(t, r)
    b.save(); return 'club, years and job'
