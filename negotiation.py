"""Contract and transfer talks as one sheet (thread "Rework the negotiation screens", 21 Dec 2026). Imported at the end of
patches.py; styles in skin/outlier/styles/negotiation.uss (classes olr-neg-*), figures drawn by the plugin's Negotiation.cs.

How FM picks a layout: each composition set lists two layouts per screen size, the "-FMC" one first. The -FMC ones carry a
validator that fails on PC, so FM falls through to the older one (seen in game, dumps of 21 Dec). Outlier's layout is
written into the -FMC object with the validator taken off: it then comes first, and FM's own layout stays whole behind it
for the pages that share it (staff contracts use the player page's older layout too).

Every tile is pinned (min = max = slot): the header spans the columns of the tiles under it, and two growing tiles over
the same columns crash FM (B47).
"""
from engine import GLOBAL, GAMEWORLD, TILE_LAYOUTS, Tree, Unused, patch
import copy
import struct

# The page beside the talks panel is 23 columns by 10 rows at 3440 x 1440 (pitch 82.03 UI units, gap 15.75).
COLS_21_9, ROWS = 23, 10
HEADER, TERMS, DATA = 'ContractNegotiationPlayerHeaderWithPatience', 'Contract Negotiation Contents Block', 'Contract Negotiation Other Info Block'
CONTRACT_PLAN = {HEADER: (0, 0, 23, 2), TERMS: (0, 2, 10, 8), DATA: (10, 2, 13, 8)}
PROMISES = 'Contract Negotiation Promises Block'
PROMISES_PLAN = {HEADER: (0, 0, 23, 2), PROMISES: (0, 2, 10, 8), DATA: (10, 2, 13, 8)}
STAFF_HEADER = 'Non-Player Header'
STAFF_PLAN = {STAFF_HEADER: (0, 0, 23, 2), TERMS: (0, 2, 10, 8), DATA: (10, 2, 13, 8)}


def _pin(component, slot):
    x, y, w, h = slot
    component['m_location'] = {'x': x, 'y': y, 'width': w, 'height': h}
    component['m_minSize'] = {'x': w, 'y': h}; component['m_maxSize'] = {'x': w, 'y': h}
    component['m_isOptional'] = 0


def _sizes(o, widths, h=2):
    """let a block fill slots of these widths and h rows (FM takes the largest template that fits a tile's slot)"""
    tt = o.read_typetree(); sizes = tt['<Configurations>k__BackingField']
    for w in widths:
        if not any(c['Size'] == {'x': w, 'y': h} for c in sizes): c = copy.deepcopy(sizes[0]); c['Size'] = {'x': w, 'y': h}; sizes.append(c)
    o.save_typetree(tt)


def _one_sheet(ctx, first, older, plan, more=None):
    """write plan into the layout FM tries first, from the tiles of that layout and of the older one behind it (and of a
    third one of the same page)"""
    a, b = ctx.objs.get(first), ctx.objs.get(older)
    if not a or not b: print('SKIP: no', first if not a else older); return False
    ta, tb = a.read_typetree(), b.read_typetree()
    if ta['m_gridElementSet'] != tb['m_gridElementSet'] or not ta['m_validator']['m_PathID'] or tb['m_validator']['m_PathID']:
        print(f'SKIP: {first} is not the layout this was written for'); return False
    have = {}
    third = ctx.objs[more].read_typetree()['m_gridComponents'] if more in ctx.objs else []
    for g in tb['m_gridComponents'] + ta['m_gridComponents'] + third: have.setdefault(g['m_elementID'], g)
    missing = [e for e in plan if e not in have]
    if missing: print(f'SKIP: {first} has no tile {missing}'); return False
    out = []
    for element, slot in plan.items():
        g = copy.deepcopy(have[element]); _pin(g, slot); out.append(g)
        if element == DATA:
            # this tile can also hold a clickable Club Vision tile, which has larger sizes: the plain block only
            keep = next(d for d in g['m_configDescriptions'] if d['m_PathID'] == ctx.objs['ContractNegotiationOtherInfoBlockDescription'].path_id)
            g['m_configDescriptions'] = [keep]
            g['m_gridElementConfigs'] = [c for c in g['m_gridElementConfigs'] if c['Description'] == keep]
    ta['m_gridComponents'] = out
    ta['m_layoutPreset'] = copy.deepcopy(tb['m_layoutPreset'])
    ta['m_validator'] = {'m_FileID': 0, 'm_PathID': 0}
    ta['m_placementBindings'] = []
    a.save_typetree(ta)
    return True


@patch(TILE_LAYOUTS, 'Contract talks: one sheet (header, terms, data)')
def contract_layouts(ctx):
    if ctx.aspect != '21:9': return Unused('21:9 only so far')
    older = 'ContractNegotiationGridComposition_Large'
    # the promises page's own set of tiles lacks the block the figures are drawn on; the staff header has no size two rows high
    known, block = ctx.objs.get('ContractNegotiationPromisesGridElementSet'), ctx.objs.get('ContractNegotiationOtherInfoBlockDescription')
    staff = ctx.objs.get('RecruitmentNonPlayerHeaderBlockDescription')
    if not known or not block or not staff: print('SKIP: contract layouts: tile sets not found'); return None
    st = known.read_typetree()
    if not any(d['m_PathID'] == block.path_id for d in st['m_gridElementDescriptions']):
        st['m_gridElementDescriptions'].append({'m_FileID': 0, 'm_PathID': block.path_id}); known.save_typetree(st)
    _sizes(staff, (12, 16, 23))
    done = [n for n, args in {
        'terms': ('ContractNegotiationGridComposition_Large-FMC', older, CONTRACT_PLAN),
        'promises': ('ContractNegotiationPromisesGridComposition_Large-FMC', 'ContractNegotiationPromisesGridComposition_Large', PROMISES_PLAN, older),
        'staff': ('ContractNegotiationGridComposition_Large-NonPlayer-FMC', older, STAFF_PLAN),
    }.items() if _one_sheet(ctx, *args)]
    return ', '.join(done) if len(done) == 3 else None


# ---------------------------------------------------------------- the header
def _use(t, src, alias):
    """let tree t place instances of the template tree src knows as alias"""
    if any(u['alias'] == alias for u in t.tt['m_Usings']): return
    t.tt['m_Usings'].append(copy.deepcopy(next(u for u in src.tt['m_Usings'] if u['alias'] == alias)))
    t.tt['m_Usings'].sort(key=lambda u: u['alias'])


def _copy(t, src, rid, parent, uid, classes=None):
    """clone an element and place it last under parent, with the overrides of template instances and their templates"""
    new = t.clone(src, rid, parent, uid, classes=classes)
    t.refs[parent]['data']['m_Children'].append({'rid': new})
    pairs = [(rid, new)]
    while pairs:
        a, b = pairs.pop()
        d = t.refs[b]['data']
        if d.get('m_TemplateAlias'):
            _use(t, src, d['m_TemplateAlias'])
            for o in d.get('m_SerializedDataOverride') or []:
                r = copy.deepcopy(src.refs[o['m_SerializedData']['rid']]); r['rid'] = t.rid()
                t.R.append(r); t.refs[r['rid']] = r; o['m_SerializedData'] = {'rid': r['rid']}
        pairs += list(zip(src.children(a), t.children(b)))
    return new


def _box(t, parent, classes, name, uid):
    rid, _ = t.add_ve(parent, classes, name, uid)
    t.refs[parent]['data']['m_Children'].append({'rid': rid})
    return rid


def _text_of(t, path):
    """the first text bound straight to path"""
    for rid, r in t.refs.items():
        if (r.get('data') or {}).get('m_FullTypeName') != 'SI.Bindable.SIText': continue
        b = t.sd(r)['data'].get('TextBinding') or {}
        if b.get('m_kind') == 1 and b['m_direct']['Path']['m_path'].lower() == path.lower(): return rid
    return None


def _label_of(t, shown):
    for rid, r in t.refs.items():
        if (r.get('data') or {}).get('m_FullTypeName') == 'SI.Bindable.SIText' and t.sd(r)['data'].get('DebugDisplay') == shown: return rid
    return None


UID, SUID = 1770000000, 1772000000


def _tree(ctx, name):
    """a fresh copy of a template to take parts from (never saved)"""
    objs, gw = ctx.objs, None
    if name not in objs: objs = ctx.other(GAMEWORLD)
    return Tree(objs[name]) if name in objs else None


class _Parts:
    """where the header's parts come from: FM's own templates"""
    NAMES = ('TransferOfferStatusBlock', 'RecruitmentPlayerHeader', 'ContractNegotiationOtherInfoBlock_4x2', 'PlayerReportTile_4x4',
             'ContractTermsBlock', 'PlayerInfoInterestExpectations', 'ContractNegotiationWageBudgetImpactBlock_4x2', 'RecruitmentBudgetsTile_4x2',
             'RecruitmentNonPlayerHeader')

    def __init__(self, ctx):
        self.t = {n: _tree(ctx, n) for n in self.NAMES}
        self.missing = [n for n, t in self.t.items() if t is None]
        if self.missing: return
        self.status, self.rec, self.info, self.tile = (self.t[n] for n in self.NAMES[:4]); self.staff = self.t[self.NAMES[-1]]

    def text(self, path):
        for t in self.t.values():
            r = _text_of(t, path) or next(iter(t.named(path)), None)
            if r: return t, r
        return None

    def label(self, shown):
        for t in self.t.values():
            r = _label_of(t, shown)
            if r: return t, r
        return None


def _figures(t, parent, parts, names, uid):
    """texts for the plugin (Negotiation.cs) to read: FM writes the amounts, in the player's own currency and pay period,
    into elements nobody sees. names: element name -> path of the text."""
    box = _box(t, parent, ['olr-neg-figures'], 'olr-neg-figures', uid)
    for i, (name, path) in enumerate(names):
        _, src = parts.text('negotiation.ContractNegotiationWageBudgetContribution')
        r = _copy(t, parts.t['ContractNegotiationWageBudgetImpactBlock_4x2'], src, box, uid + 5 + 5 * i, classes=['olr-neg-figure'])
        d = t.sd(t.refs[r])['data']; d['name'] = name; d['TextBinding']['m_direct']['Path']['m_path'] = path
    return box


def _header(t, root, parts, facts, uid, job=False):
    """Outlier's header under root (emptied): the club's colour behind the person's picture, name, position (or job), age
    and nation, then the facts (label, path or element name of the text). Everything is FM's own binding. Returns the
    band, for more."""
    info, status, tile, rec = parts.info, parts.status, parts.tile, parts.rec
    band, remap = status.named('Header'), info.named('block-remapper')
    pic = [r for r, x in tile.refs.items() if (x.get('data') or {}).get('m_TemplateAlias') == 'thumbnails-alt-person-picture']
    nation = status.named('NationalityRow')
    name, pos, age = _text_of(rec, 'player.name'), _text_of(tile, 'Person.PositionCombinedString'), _label_of(tile, '99 Years old ')
    first = (parts.staff, parts.staff.named('Text_Role')[0]) if job else (tile, pos)
    if not (len(band) == len(pic) == len(remap) == len(nation) == 1 and name and pos and age): return None
    t.refs[root]['data']['m_Children'] = []
    t.add_class(root, 'olr-neg-head-root')
    # names every part below reads: person, club, negotiation, binding (the value range)
    r = t.clone(info, remap[0], root, uid, classes=['olr-neg-scope'])
    t.refs[root]['data']['m_Children'].append({'rid': r}); t.refs[r]['data']['m_Children'] = []
    m = t.sd(t.refs[r])['data']['Mappings'][0]
    def to(name_, path, kind): x = copy.deepcopy(m); x['from'] = name_; x['to'] = {'m_path': path}; x['type'] = {'id': kind}; return x
    t.sd(t.refs[r])['data'].update({'name': 'olr-neg-scope', 'Mappings': [m, to('person', 'player', 1145176065), to('club', 'player.club', 1145176067),
                                                                        to('binding', 'Person.TransferValueRange', 1833455689)]})   # FM's own type ids
    b = t.clone(status, band[0], r, uid + 10, classes=['olr-neg-head']); t.refs[r]['data']['m_Children'].append({'rid': b})
    t.refs[b]['data']['m_Children'] = []; t.sd(t.refs[b])['data']['name'] = 'olr-neg-head'
    _copy(t, tile, pic[0], b, uid + 20, classes=['olr-neg-pic'])
    who = _box(t, b, ['olr-neg-who'], 'olr-neg-who', uid + 30)
    _copy(t, rec, name, who, uid + 40, classes=['olr-neg-name'])
    line = _box(t, who, ['olr-neg-line'], 'olr-neg-line', uid + 50)
    _copy(t, *first, line, uid + 60, classes=['olr-neg-sub'])
    _copy(t, tile, age, line, uid + 70, classes=['olr-neg-sub'])
    _copy(t, status, status.children(nation[0])[1], line, uid + 75, classes=['olr-neg-nation'])
    box = _box(t, b, ['olr-neg-facts'], 'olr-neg-facts', uid + 80)
    for i, (label, path) in enumerate(facts):
        lab, val = parts.label(label), parts.text(path)
        if not lab or not val: print(f'SKIP: header: no {label}'); continue
        cell = _box(t, box, ['olr-neg-fact'], 'olr-fact-' + label.replace(' ', '-').lower(), uid + 100 + 20 * i)
        _copy(t, *lab, cell, uid + 105 + 20 * i, classes=['olr-neg-label'])
        _copy(t, *val, cell, uid + 110 + 20 * i, classes=['olr-neg-value'])
    return b


CONTRACT_FACTS = (('Transfer Value', 'binding.TransferValueRangeString'), ('Wage', 'Person.FullContract.Wage.DisplayValue'),
                  ('Contract Expires', 'Person.FullContract.EndDateShortText'), ('Playing Time', 'player.FullContract.AgreedPlayingTime.DisplayValue'))
TRANSFER_FACTS = (('Club', 'club.name'),) + CONTRACT_FACTS + (('Transfer Status', 'Player.TransferStatusDetails.TransferStatusDescription.Text'),)


# what the deal does to the wage budget: its weekly cost, the present contract's, the average for the playing time offered,
# the budget left before and after it (FM's own names: its breakdown window calls them "Current" and "Remaining"), the rise
_N = 'negotiation.ContractNegotiation'
CONTRACT_FIGURES = (('olr-fig-cost', _N + 'WageBudgetContribution'), ('olr-fig-now', _N + 'ExistingWageContribution'),
                    ('olr-fig-average', _N + 'AverageWageForPlayingTime'), ('olr-fig-before', _N + 'RemainingWageBudget'),
                    ('olr-fig-after', _N + 'RemainingWageBudgetWithContract'), ('olr-fig-rise', _N + 'YearlyWageRise'))


@patch(GLOBAL, 'Contract talks: header with the player\'s picture and key facts')
def contract_header(ctx):
    """FM's -FMC contract header (never shown on PC) becomes Outlier's, with FM's warnings at its right end (promises
    made, contract length rules, wage rules...), each shown by FM only when it applies."""
    t, parts = ctx.tree('ContractNegotiationPlayerHeaderWithPatienceBlock'), _Parts(ctx)
    root = t.named('binding_expect') if t else []
    if parts.missing or len(root) != 1: print('SKIP: contract header:', parts.missing or 'no root'); return None
    b = _header(t, root[0], parts, CONTRACT_FACTS, UID)
    box = parts.info.named('contents')
    if b is None or len(box) != 1: print('SKIP: contract header is not the layout this was written for'); return None
    warn = _box(t, b, ['olr-neg-warnings'], 'olr-neg-warnings', UID + 300); w = 0
    for i, k in enumerate(parts.info.children(parts.info.children(box[0])[0])):
        _copy(t, parts.info, k, warn, UID + 310 + 30 * i, classes=['olr-neg-warning']); w += 1
    _figures(t, b, parts, CONTRACT_FIGURES, UID + 600)
    t.save()
    return f'picture, name, {len(CONTRACT_FACTS)} facts, {w} warnings'


STAFF_FACTS = (('Reputation', 'RepString'), ('Wage', 'Person.FullContract.Wage.DisplayValue'), ('Contract Expires', 'Person.FullContract.EndDateShortText'))


@patch(GLOBAL, 'Staff contract talks: header with picture, job and key facts')
def staff_header(ctx):
    """FM's staff header for these pages (only its own -FMC layouts use it, never shown on PC): the player's header, with
    the job for the position."""
    if ctx.aspect != '21:9': return Unused('21:9 only so far')
    t, parts = ctx.tree('RecruitmentNonPlayerHeader'), _Parts(ctx)
    if t is None or parts.missing: print('SKIP: staff header:', parts.missing); return None
    root = t.with_class('siblock')
    if len(root) != 1: print('SKIP: staff header is not the layout this was written for'); return None
    b = _header(t, root[0], parts, STAFF_FACTS, SUID, job=True)
    if b is None: print('SKIP: staff header parts not found'); return None
    _figures(t, b, parts, CONTRACT_FIGURES, SUID + 600)
    t.refs[root[0]]['data']['m_Classes'] = ['olr-neg-head-root', 'flex-grow-class']
    t.save()
    return f'picture, name, job, {len(STAFF_FACTS)} facts'


# ---------------------------------------------------------------- the terms' own headings
def _heading(t, rid):
    """capitals (USS can't change case) and the class negotiation.uss sets the headings by"""
    d = t.sd(t.refs[rid])['data']
    if 'TextCase' not in d: return 0
    d['TextCase'] = 1; d['TextCase_UxmlAttributeFlags'] = 1
    t.add_class(rid, 'olr-neg-h')
    return 1


@patch(GLOBAL, 'Contract and transfer talks: section headings in capitals, footer in the sheet\'s colours')
def section_headings(ctx):
    from rework import STATIC_GRADIENT
    if ctx.aspect != '21:9': return Unused('21:9 only so far')
    done = []
    for name, shown in (('ContractTermsBlock', ('Bonuses & Clauses',)), ('ContractPromisesBlock', ('Promises', 'Additional Promises')),
                        ('TransferOfferInformationBlock', ('Director of Football Notes', 'Director of Football Key Considerations')),
                        ('TransferOfferTermsBlock', None)):
        t = ctx.tree(name)
        if not t: print(f'SKIP: headings: {name} not found'); return None
        n = 0
        for rid, r in list(t.refs.items()):
            if (r.get('data') or {}).get('m_FullTypeName') != 'SI.Bindable.SIText' or not t.sd(r): continue
            text, name_ = t.sd(r)['data'].get('DebugDisplay'), t.sd(r)['data'].get('name') or ''
            if text in shown if shown else ('heading-md' in r['data'].get('m_Classes', []) and name_.endswith('-title')): n += _heading(t, rid)
        # the purple band behind Undo and Revert: two colours written into the layout
        for r in t.R:
            f = (r.get('data') or {}).get('BindGradientFunc') if name == 'TransferOfferTermsBlock' else None
            if not isinstance(f, dict) or f['m_target']['m_guid'] != STATIC_GRADIENT: continue
            b = bytearray(f['m_inputs']['m_variable']['m_argumentBytes']); k = b'SI.VisualScripting.ColorVisualArg'
            at = [i + len(k) for i in range(len(b)) if b[i:i + len(k)] == k]
            for i in at: b[i:i + 16] = struct.pack('<4f', 0x1A / 255, 0x23 / 255, 0x2E / 255, 1.0)
            f['m_inputs']['m_variable']['m_argumentBytes'] = list(b); done.append(f'footer {len(at)} colours')
        t.save(); done.append(f'{name} {n}')
    return ', '.join(done)


# ---------------------------------------------------------------- the transfer page
OFFER, OFFER_TERMS, OFFER_DATA = 'Transfer Offer Status Block', 'Transfer Offer Terms Block', 'Transfer Offer Information Block'
TRANSFER_PLAN = {OFFER: (0, 0, 23, 2), OFFER_TERMS: (0, 2, 10, 8), OFFER_DATA: (10, 2, 13, 8)}
TUID = 1771000000


@patch(TILE_LAYOUTS, 'Transfer talks: one sheet (header, terms, data)')
def transfer_layouts(ctx):
    """a bid, a player offered or loaned out, and a player who needs no work permit: three layout sets, one page"""
    if ctx.aspect != '21:9': return Unused('21:9 only so far')
    older = 'TransferOfferToolGridComposition-Large'
    # FM takes the largest template that fits a tile's slot: the header's block has none lower than 8 rows
    d = ctx.objs.get('TransferOfferStatusBlockDescription')
    if not d: print('SKIP: no TransferOfferStatusBlockDescription'); return None
    _sizes(d, (12, 16, 23))
    done = [n for n in ('TransferOfferToolGridComposition-Large-FMC', 'TransferOfferToolLoanOutGridComposition-Large-FMC',
                        'TransferOfferToolNoWorkPermitGridComposition-Large') if _one_sheet(ctx, n, older, TRANSFER_PLAN, 'TransferOfferToolGridComposition-Standard')]
    return f'{len(done)} of 3 layouts' if len(done) == 3 else None


@patch(GLOBAL, 'Transfer talks: header with the player\'s picture, notes under the terms')
def transfer_header(ctx):
    """FM's column of player information (small round picture, status, facts, the Director of Football's notes) becomes the
    page's header; the notes move under the terms, above the buttons."""
    if ctx.aspect != '21:9': return Unused('21:9 only so far')
    t, terms, parts = ctx.tree('TransferOfferStatusBlock'), ctx.tree('TransferOfferTermsBlock'), _Parts(ctx)
    if t is None or terms is None or parts.missing: print('SKIP: transfer header:', parts.missing); return None
    frame, body, foot, notes = t.named('Frame'), terms.named('binding-variables'), terms.named('ContainerActions'), parts.status.named('TransferOfferInfoBlock')
    warn, clubs = parts.status.named('warning-visible'), parts.status.named('Frame_InterestedClubs')
    if not (frame and len(body) == len(foot) == len(notes) == len(warn) == len(clubs) == 1):
        print('SKIP: transfer page is not the layout this was written for'); return None
    t.refs[frame[0]]['data']['m_Classes'] = ['flex-grow-class']
    b = _header(t, frame[0], parts, TRANSFER_FACTS, TUID)
    if b is None: print('SKIP: transfer header parts not found'); return None
    # who else is interested, beside the transfer status
    cell = t.children(t.named('olr-neg-facts')[0])[-1]
    _copy(t, parts.status, clubs[0], cell, TUID + 280, classes=['olr-neg-interest'])
    side = _box(t, b, ['olr-neg-warnings'], 'olr-neg-warnings', TUID + 300)
    w = _copy(t, parts.status, warn[0], side, TUID + 310, classes=['olr-neg-warning'])
    t.refs[w]['data']['m_Children'].pop(0)   # the line above it
    # our transfer budget, for the plugin (the buying club's too, should the first not answer)
    box = _box(t, b, ['olr-neg-figures'], 'olr-neg-figures', TUID + 600)
    scope = t.refs[t.named('olr-neg-scope')[0]]
    for i, (name, path) in enumerate((('olr-fig-budget', 'human.Club'), ('olr-fig-budget-buyer', 'transferoffer.BuyingTeam.Club'))):
        r = t.clone(parts.info, parts.info.named('block-remapper')[0], box, TUID + 610 + 20 * i, classes=['olr-neg-figure'])
        t.refs[box]['data']['m_Children'].append({'rid': r}); t.refs[r]['data']['m_Children'] = []
        m = copy.deepcopy(next(x for x in t.sd(scope)['data']['Mappings'] if x['from'] == 'club')); m['to'] = {'m_path': path}
        t.sd(t.refs[r])['data'].update({'name': name, 'Mappings': [m]})
        _copy(t, parts.t['RecruitmentBudgetsTile_4x2'], _label_of(parts.t['RecruitmentBudgetsTile_4x2'], '\u00a3118.3M'), r, TUID + 615 + 20 * i, classes=['olr-neg-figure'])
    t.save()
    # the notes, last above the buttons
    n = _copy(terms, parts.status, notes[0], body[0], TUID + 400, classes=['olr-neg-notes'])
    kids = terms.refs[body[0]]['data']['m_Children']
    kids.insert([k['rid'] for k in kids].index(foot[0]), kids.pop())
    terms.save()
    return f'picture, name, {len(TRANSFER_FACTS)} facts; notes under the terms' if n else None
